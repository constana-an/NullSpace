using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 §1.4 the steam look: one emitter per exit socket (art line replaces the greybox one later).</summary>
    public interface ISteamPresenter
    {
        void SetFlowing(string exitSocketId, bool on);
    }

    /// <summary>
    /// Ch6 §1 hot steam through doors melts ice (scene object <c>Steam</c>, only in levels with <c>ice</c>). The rules
    /// are <see cref="SteamMeltRules"/>; this component feeds them the live graph (a steam door's open link = steam out
    /// of its partner), advances them every frame while the puzzle is playing and no room is turning, and drives the
    /// <see cref="IceBlock"/>s and the <see cref="ISteamPresenter"/>. Reset / zone reset / Undo / checkpoint load go
    /// through <see cref="ResetAll"/>, <see cref="ResetZone"/>, <see cref="RestoreState"/>, <see cref="ApplyMelted"/>.
    /// Log: <c>[Playtest] steam level= from= to= on=1|0</c>, <c>[Playtest] melt level= ice=</c>.
    /// </summary>
    [DefaultExecutionOrder(55)] // after door traversal (50), before the PuzzleDirector (60)
    public sealed class SteamSystem : MonoBehaviour
    {
        public const string ObjectName = "Steam";

        public RoomGraphManager Graph;
        /// <summary>Particle material for the greybox presenter (generated, <c>MAT_Greybox_Ch6_Steam</c>).</summary>
        public Material SteamMaterial;

        SteamMeltRules m_Rules;
        readonly Dictionary<string, IceBlock> m_Blocks = new Dictionary<string, IceBlock>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_IceRoom = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<string> m_Flowing = new HashSet<string>(StringComparer.Ordinal);
        PuzzleDirector m_Puzzle;
        string m_LevelId;
        bool m_Ready;

        public ISteamPresenter Presenter { get; set; }

        /// <summary>An ice block melted (after the rules decided; the block's fade may still be running).</summary>
        public event Action<string> IceMelted;
        /// <summary>Ice came back (Reset, zone reset, Undo, checkpoint load).</summary>
        public event Action Refrozen;

        public static SteamSystem Find() => FindAnyObjectByType<SteamSystem>();

        public SteamMeltRules Rules { get { EnsureReady(); return m_Rules; } }
        public IReadOnlyCollection<string> FlowingExits => m_Flowing;
        public int MeltCount { get; private set; }
        public IceBlock Block(string iceId) { EnsureReady(); return m_Blocks.TryGetValue(iceId ?? "", out IceBlock b) ? b : null; }
        public IEnumerable<IceBlock> Blocks { get { EnsureReady(); return m_Blocks.Values; } }
        public bool IsMelted(string iceId) { EnsureReady(); return m_Rules != null && m_Rules.IsMelted(iceId); }
        public float Progress01(string iceId) { EnsureReady(); return m_Rules != null ? m_Rules.Progress01(iceId) : 0f; }
        /// <summary>Room id of an ice block (null = unknown).</summary>
        public string RoomOfIce(string iceId) => m_IceRoom.TryGetValue(iceId ?? "", out string r) ? r : null;

        /// <summary>Rooms holding ice that is not melted yet (the stuck check treats them as changeable).</summary>
        public IEnumerable<string> RoomsWithFrozenIce()
        {
            EnsureReady();
            if (m_Rules == null) yield break;
            foreach (string id in m_Rules.IceIds)
                if (!m_Rules.IsMelted(id) && m_IceRoom.TryGetValue(id, out string room)) yield return room;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null || Graph.Graph == null) return;
            LevelLayout layout = Graph.Layout ?? (Graph.LevelJson != null ? LevelLayout.FromJson(Graph.LevelJson.text) : null);
            if (layout == null) return;
            m_Ready = true;
            m_LevelId = layout.levelId;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();

            var steam = new List<string>();
            var ice = new List<(string, IEnumerable<string>)>();
            foreach (RoomLayout room in layout.rooms)
            {
                foreach (DoorLayout door in room.doors)
                    if (door.steam) steam.Add(door.socketId);
                if (room.ice == null) continue;
                foreach (IceLayout block in room.ice)
                {
                    ice.Add((block.id, block.meltFrom ?? new List<string>()));
                    m_IceRoom[block.id] = room.roomId;
                }
            }
            m_Rules = new SteamMeltRules(steam, ice, layout.meltSeconds);
            // The four store blocks are solid and out of sight at the inn gate. Their
            // rules, colliders and the steam presenter must still be ready immediately.
            bool spread = m_LevelId == SnowInnGraphHandoff.Target && isActiveAndEnabled
                          && Array.IndexOf(Environment.GetCommandLineArgs(), "-eagerinnfx") < 0;
            foreach (IceBlock block in FindObjectsByType<IceBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (block != null && !string.IsNullOrEmpty(block.Id))
                {
                    m_Blocks[block.Id] = block;
                    if (spread) block.DeferEffects(SteamMaterial);
                    else block.SetEffectsMaterial(SteamMaterial);
                }
            if (spread) StartCoroutine(PrepareIceEffects());
            foreach (string id in m_Rules.IceIds)
                if (!m_Blocks.ContainsKey(id)) Debug.LogWarning($"[Steam] ice '{id}' has no IceBlock in the scene.");

            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxSteamPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxSteamPresenter>();
                presenter.Init(Graph, SteamMaterial);
                Presenter = presenter;
            }
            Graph.Graph.ConnectionsChanged += OnConnections;
            Graph.Graph.PoweredChanged += OnPowered;
            Graph.Graph.CutsChanged += OnCuts;
            Refresh();
        }

        System.Collections.IEnumerator PrepareIceEffects()
        {
            // Leave the first part of the fade for the secondary doorway captures.
            yield return new WaitForSeconds(0.15f);
            foreach (IceBlock block in m_Blocks.Values)
            {
                if (block != null) block.SetEffectsMaterial(SteamMaterial);
                yield return null;
            }
        }

        void OnDestroy()
        {
            if (!m_Ready || Graph == null || Graph.Graph == null) return;
            Graph.Graph.ConnectionsChanged -= OnConnections;
            Graph.Graph.PoweredChanged -= OnPowered;
            Graph.Graph.CutsChanged -= OnCuts;
        }

        void OnConnections(ConnectResult _) => Refresh();
        void OnPowered(string socketId, bool powered) => Refresh();
        void OnCuts(string a, string b) => Refresh();

        /// <summary>The partner of a steam door when its link is open right now (linked, enabled, powered both ends).</summary>
        string OpenPartnerOf(string socketId)
        {
            RoomGraph graph = Graph.Graph;
            string partner = graph.PartnerOf(socketId);
            if (partner == null) return null;
            DoorSocketInfo a = graph.Socket(socketId), b = graph.Socket(partner);
            return a != null && b != null && a.IsEnabled && b.IsEnabled && graph.IsTraversable(socketId) ? partner : null;
        }

        /// <summary>Re-reads the graph: where steam comes out now; interrupted melting starts over.</summary>
        public void Refresh()
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.Refresh(OpenPartnerOf);
            var now = new HashSet<string>(m_Rules.FlowingExits, StringComparer.Ordinal);
            foreach (string exit in m_Flowing.Where(e => !now.Contains(e)).OrderBy(e => e, StringComparer.Ordinal).ToList())
            {
                m_Flowing.Remove(exit);
                Presenter?.SetFlowing(exit, false);
                Debug.Log($"{PlaytestLog.Prefix} steam level={m_LevelId} from={SourceOf(exit)} to={exit} on=0");
            }
            foreach (string exit in now.Where(e => !m_Flowing.Contains(e)).OrderBy(e => e, StringComparer.Ordinal).ToList())
            {
                m_Flowing.Add(exit);
                Presenter?.SetFlowing(exit, true);
                Debug.Log($"{PlaytestLog.Prefix} steam level={m_LevelId} from={SourceOf(exit)} to={exit} on=1");
            }
            UpdateBlockLooks();
        }

        string SourceOf(string exit)
        {
            string partner = Graph.Graph.PartnerOf(exit);
            return partner != null && m_Rules.SteamSockets.Contains(partner) ? partner : "-";
        }

        /// <summary>Steam advances only while playing and while no room is turning (§1.5: ROTATE pauses the clock).</summary>
        bool Paused =>
            (m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending))
            || Graph.Rooms.Any(r => r != null && r.IsBusy);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            if (m_Rules == null || Paused) return;
            List<string> melted = m_Rules.Tick(Time.deltaTime);
            foreach (string id in melted)
            {
                MeltCount++;
                if (m_Blocks.TryGetValue(id, out IceBlock block)) block.Melt();
                Debug.Log($"{PlaytestLog.Prefix} melt level={m_LevelId} ice={id}");
                IceMelted?.Invoke(id);
            }
            UpdateBlockLooks();
        }

        void UpdateBlockLooks()
        {
            foreach (KeyValuePair<string, IceBlock> pair in m_Blocks)
                if (pair.Value != null && !m_Rules.IsMelted(pair.Key)) pair.Value.SetProgress(m_Rules.Progress01(pair.Key));
        }

        // ---------------------------------------------------------------- Reset / Undo / checkpoints

        /// <summary>Reset Puzzle: every block solid, all progress 0.</summary>
        public void ResetAll() => RefreezeWhere(null);

        /// <summary>Ch4 zone reset: only the ice in rooms matching <paramref name="roomInZone"/>.</summary>
        public void ResetZone(Func<string, bool> roomInZone) =>
            RefreezeWhere(id => roomInZone == null || (m_IceRoom.TryGetValue(id, out string room) && roomInZone(room)));

        void RefreezeWhere(Func<string, bool> filter)
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.Refreeze(filter);
            SyncBlocks();
            Refresh();
            Refrozen?.Invoke();
        }

        /// <summary>Melted set + progress, for an Undo restore point.</summary>
        public SteamMeltRules.State CaptureState() { EnsureReady(); return m_Rules?.Snapshot(); }

        /// <summary>Undo: the melted set (and progress) of the restore point; null = nothing melted.</summary>
        public void RestoreState(SteamMeltRules.State state)
        {
            EnsureReady();
            if (m_Rules == null) return;
            if (state != null) m_Rules.Restore(state);
            else m_Rules.SetMelted(null);
            SyncBlocks();
            Refresh();
            Refrozen?.Invoke();
        }

        /// <summary>The melted ice ids, sorted (checkpoint save).</summary>
        public List<string> CaptureMelted()
        {
            EnsureReady();
            var list = m_Rules != null ? m_Rules.Melted.ToList() : new List<string>();
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        /// <summary>Checkpoint load: exactly these blocks melted (instantly), the rest solid, no progress.</summary>
        public void ApplyMelted(IEnumerable<string> melted)
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.SetMelted(melted);
            SyncBlocks();
            Refresh();
            Refrozen?.Invoke();
        }

        /// <summary>Blocks follow the rules at once (no fade): melted = collider off, otherwise solid.</summary>
        void SyncBlocks()
        {
            foreach (KeyValuePair<string, IceBlock> pair in m_Blocks)
            {
                if (pair.Value == null) continue;
                if (m_Rules.IsMelted(pair.Key)) { pair.Value.Refreeze(); pair.Value.Melt(instant: true); }
                else pair.Value.Refreeze();
            }
        }
    }
}
