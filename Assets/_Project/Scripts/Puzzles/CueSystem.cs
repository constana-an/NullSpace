using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Why GO did nothing (Ch7 stage machinery §1.1.5).</summary>
    public enum CueGoRejection { None, Busy, Requires, NoChange, Empty }

    /// <summary>
    /// Ch7 stage machinery §1 the prompt book (scene object <c>Cue</c>, only in levels with <c>cueDesk</c>). Declarative:
    /// GO makes the stage = the level's defaults + the pages in the cue slots (slot order, later overrides earlier). GO is
    /// atomic: a page whose precondition fails, or a stage still moving, refuses the whole GO and changes nothing. While
    /// a GO's platforms travel the system is Busy. The stage itself lives in the graph (Stage links, enabled flags) and in
    /// the platforms, so Reset / Undo / checkpoints restore it through those systems; this keeps no state of its own
    /// beyond the desk lamps. Log: <c>[Playtest] cue level= …</c>.
    /// </summary>
    [DefaultExecutionOrder(62)]
    public sealed class CueSystem : MonoBehaviour
    {
        public const string ObjectName = "Cue";

        public RoomGraphManager Graph;

        /// <summary>A UiText key (with its format arguments) to show as a HUD toast.</summary>
        public static event Action<string, object[]> Notice;
        /// <summary>A GO was applied (after it starts moving things).</summary>
        public event Action<CueResolution> Went;

        LevelLayout m_Layout;
        CarrySystem m_Carry;
        PlatformSystem m_Platforms;
        PuzzleDirector m_Puzzle;
        CueStage m_Defaults;
        ActLayout m_Act;
        List<ConnectionLayout> m_ActLinks;
        readonly List<MovingPlatform> m_Moving = new List<MovingPlatform>();
        readonly Dictionary<string, Renderer> m_Lamps = new Dictionary<string, Renderer>(StringComparer.Ordinal);
        MaterialPropertyBlock m_Block;
        bool m_Ready;
        static CueSystem s_Active;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static CueSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<CueSystem>();

        public int Gos { get; private set; }
        public int Refusals { get; private set; }
        public CueGoRejection LastRejection { get; private set; }
        public IReadOnlyList<string> SlotIds => m_Layout?.cueDesk?.slots ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>A GO's platforms are still travelling.</summary>
        public bool Busy
        {
            get
            {
                for (int i = m_Moving.Count - 1; i >= 0; i--)
                    if (m_Moving[i] == null || !m_Moving[i].IsMoving) m_Moving.RemoveAt(i);
                return m_Moving.Count > 0;
            }
        }

        void Awake() => s_Active = this;

        void OnDestroy()
        {
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null || Graph.Layout == null) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            m_Layout = Graph.Layout;
            m_Carry = CarrySystem.Find();
            m_Platforms = PlatformSystem.Find();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Defaults = Defaults(m_Layout, m_Act, m_ActLinks);
            foreach (string slot in m_Layout.cueDesk.slots)
            {
                ItemSlot view = m_Carry != null ? m_Carry.SlotView(slot) : null;
                Transform lamp = view != null ? view.transform.Find($"CueLamp_{slot}") : null;
                if (lamp != null && lamp.TryGetComponent(out Renderer r)) m_Lamps[slot] = r;
            }
            if (m_Carry != null) m_Carry.Changed += _ => RefreshLamps();
            Graph.Graph.PoweredChanged += (_, __) => RefreshLamps();
            RefreshLamps();
        }

        /// <summary>
        /// Ch7 stage machinery §5: the act that just started (null = the level itself) and its connections; the default
        /// stage (what an empty book returns to) becomes that act's start.
        /// </summary>
        public void ApplyAct(ActLayout act, List<ConnectionLayout> links)
        {
            m_Act = act;
            m_ActLinks = links;
            if (!m_Ready) return;
            m_Defaults = Defaults(m_Layout, m_Act, m_ActLinks);
            RefreshLamps();
        }

        /// <summary>The level's default stage: initial stops of cue platforms, authored enabled flags, authored Stage links.</summary>
        public static CueStage Defaults(LevelLayout layout) => Defaults(layout, null, null);

        /// <summary>
        /// The default stage at the start of <paramref name="act"/> (null = the level itself): its platform stops, door
        /// enabled / revealed overrides and connections (<paramref name="links"/>; null = the level's) over the level's.
        /// </summary>
        public static CueStage Defaults(LevelLayout layout, ActLayout act, List<ConnectionLayout> links)
        {
            var stage = new CueStage();
            foreach (string id in layout.CuePlatformIds())
            {
                PlatformLayout p = layout.FindPlatform(id).platform;
                if (p != null) stage.Platforms[id] = act?.Platform(id)?.stop ?? p.initialStop;
            }
            foreach (RoomLayout room in layout.rooms)
                foreach (DoorLayout door in room.doors)
                {
                    if (door == null) continue;
                    ActSocketLayout over = act?.Socket(door.socketId);
                    stage.Enabled[door.socketId] = over?.enabled ?? door.enabled;
                    if (door.concealed && layout.CueReveals(door.socketId)) stage.Concealed[door.socketId] = !(over?.revealed ?? false);
                    if (door.IsStage) stage.Links[door.socketId] = null;
                }
            foreach (ConnectionLayout c in links ?? layout.connections)
                if (stage.Links.ContainsKey(c.a) && stage.Links.ContainsKey(c.b))
                {
                    stage.Links[c.a] = c.b;
                    stage.Links[c.b] = c.a;
                }
            return stage;
        }

        /// <summary>Page code in each cue slot now (null = empty or not a cue page).</summary>
        public List<string> SlotCodes()
        {
            EnsureReady();
            var codes = new List<string>();
            foreach (string slot in SlotIds)
            {
                string item = m_Carry != null ? m_Carry.ItemIn(slot) : null;
                codes.Add(item != null && m_Carry.KindOf(item) == "score" ? m_Carry.CodeOf(item) : null);
            }
            return codes;
        }

        public CueResolution Read()
        {
            EnsureReady();
            return CueRules.Resolve(SlotCodes(), m_Layout.Cue, m_Defaults, Met);
        }

        bool Met(CueRequireLayout r, CueStage soFar)
        {
            if (!string.IsNullOrEmpty(r.revealed)) return CueRules.Revealed(r.revealed, soFar, Graph.Graph.IsConcealed);
            if (!string.IsNullOrEmpty(r.powered)) return Graph.Graph.Socket(r.powered)?.IsPowered == true;
            if (!string.IsNullOrEmpty(r.active))
            {
                foreach (PressurePlate p in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None)) if (p.Id == r.active) return p.IsActive;
                foreach (LightSensor s in FindObjectsByType<LightSensor>(FindObjectsSortMode.None)) if (s.Id == r.active) return s.IsActive;
                if (m_Carry != null && m_Carry.SlotView(r.active) is ItemSlot slot) return slot.IsActive;
            }
            return false;
        }

        bool Paused => m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending);

        public bool CanGo => m_Ready && !Paused && !Busy;

        /// <summary>Pull GO: check the whole change, then apply it, or refuse it whole.</summary>
        public CueGoRejection Go(string leverId)
        {
            EnsureReady();
            if (!m_Ready || Paused) return CueGoRejection.Busy;
            CueResolution read = Read();
            string slots = string.Join(",", SlotCodes().Select(c => c ?? "-"));
            CueGoRejection why = CueGoRejection.None;
            if (Busy || (m_Platforms != null && m_Layout.CuePlatformIds().Any(id => m_Platforms.Platform(id)?.IsMoving == true)))
                why = CueGoRejection.Busy;
            else if (read.Blocked) why = CueGoRejection.Requires;
            else if (!Differs(read.Stage))
                why = SlotIds.All(id => m_Carry == null || m_Carry.ItemIn(id) == null)
                    ? CueGoRejection.Empty : CueGoRejection.NoChange; // batch 1: an empty book says so
            // (an empty book that differs from the stage still runs: pulling every page and GO restores the defaults)
            if (why != CueGoRejection.None)
            {
                LastRejection = why;
                Refusals++;
                Log($"event=go lever={leverId} slots={slots} result=rejected reason={why}{(why == CueGoRejection.Requires ? ":" + read.BlockedCode : "")}");
                string key = why == CueGoRejection.Busy ? "toast.cueBusy" : why == CueGoRejection.Empty ? "toast.cueEmpty" : "toast.cueNoChange", name = "";
                if (why == CueGoRejection.Requires)
                {
                    // say what is missing: "the painted door has no power yet" (slice debug 2026-12-08)
                    CueRequireLayout missing = read.BlockedRequire;
                    if (missing != null && !string.IsNullOrEmpty(missing.revealed))
                    {
                        key = "toast.cueNotRevealed"; // batch 1: "GO refused: the painted door has not appeared yet"
                        name = !string.IsNullOrEmpty(missing.nameKey) ? UiText.Get(missing.nameKey) : RoomGraphManager.ShortName(missing.revealed);
                    }
                    else if (missing != null && !string.IsNullOrEmpty(missing.powered))
                    {
                        key = "toast.cueNoPower";
                        name = !string.IsNullOrEmpty(missing.nameKey) ? UiText.Get(missing.nameKey) : RoomGraphManager.ShortName(missing.powered);
                    }
                    else
                    {
                        key = "toast.cueNotActive";
                        name = !string.IsNullOrEmpty(missing?.nameKey) ? UiText.Get(missing.nameKey) : missing?.active ?? "";
                    }
                }
                Notice?.Invoke(key, new object[] { name });
                RefreshLamps();
                return why;
            }
            m_Puzzle?.PushRestorePoint("cue");
            Apply(read.Stage);
            Gos++;
            LastRejection = CueGoRejection.None;
            Log($"event=go lever={leverId} slots={slots} result=ok");
            Went?.Invoke(read);
            RefreshLamps();
            return CueGoRejection.None;
        }

        bool Differs(CueStage target)
        {
            foreach (var p in target.Platforms)
            {
                MovingPlatform platform = m_Platforms != null ? m_Platforms.Platform(p.Key) : null;
                if (platform != null && platform.Motion.Target != p.Value) return true;
            }
            foreach (var e in target.Enabled)
                if (Graph.Graph.Socket(e.Key) is DoorSocketInfo info && info.IsEnabled != e.Value) return true;
            foreach (var c in target.Concealed)
                if (Graph.Graph.IsConcealed(c.Key) != c.Value) return true;
            foreach (var l in target.Links)
                if (Graph.Graph.PartnerOf(l.Key) != l.Value) return true;
            return false;
        }

        void Apply(CueStage target)
        {
            bool graphChanged = false;
            foreach (var e in target.Enabled.OrderBy(p => p.Key, StringComparer.Ordinal))
                graphChanged |= Graph.Graph.SetEnabled(e.Key, e.Value);
            foreach (var l in target.Links.OrderBy(p => p.Key, StringComparer.Ordinal))
                if (Graph.Graph.PartnerOf(l.Key) != l.Value)
                {
                    if (l.Value != null) Graph.SetStageLink(l.Key, l.Value);
                    else Graph.SetStageLink(l.Key, null);
                    graphChanged = true;
                }
            foreach (var c in target.Concealed.OrderBy(p => p.Key, StringComparer.Ordinal))
                if (Graph.Graph.IsConcealed(c.Key) != c.Value)
                    graphChanged |= c.Value ? Graph.Graph.Conceal(c.Key) : Graph.Graph.Reveal(c.Key); // ConcealedChanged swaps the wall panel
            if (graphChanged) Graph.RefreshMembranes();
            foreach (var p in target.Platforms.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                MovingPlatform platform = m_Platforms != null ? m_Platforms.Platform(p.Key) : null;
                if (platform == null || platform.Motion.Target == p.Value) continue;
                platform.SetTarget(p.Value);
                if (platform.IsMoving) m_Moving.Add(platform);
            }
        }

        /// <summary>Desk lamps: one per cue slot, coloured by the slot's state (greybox: Unlit block via a property block).</summary>
        public void RefreshLamps()
        {
            if (!m_Ready || m_Lamps.Count == 0) return;
            CueResolution read = Read();
            m_Block ??= new MaterialPropertyBlock();
            for (int i = 0; i < SlotIds.Count; i++)
            {
                if (!m_Lamps.TryGetValue(SlotIds[i], out Renderer r) || r == null) continue;
                CuePageState state = read.Slots[i];
                r.enabled = state != CuePageState.Empty;
                m_Block.SetColor(BaseColorId, LampColor(state));
                r.SetPropertyBlock(m_Block);
            }
        }

        /// <summary>Never red (red is the reconfigurable door's).</summary>
        public static Color LampColor(CuePageState state) => state switch
        {
            CuePageState.Active => NullSpacePalette.Ivory,
            CuePageState.Overridden => new Color(1f, 0.82f, 0.3f),
            CuePageState.Blocked => new Color(0.95f, 0.45f, 0.1f),
            _ => Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.35f),
        };

        public CuePageState SlotState(string slotId)
        {
            int i = SlotIds.ToList().IndexOf(slotId);
            return i < 0 ? CuePageState.Empty : Read().Slots[i];
        }

        void Log(string what) => Debug.Log($"{PlaytestLog.Prefix} cue level={m_Layout?.levelId} {what}");
    }
}
