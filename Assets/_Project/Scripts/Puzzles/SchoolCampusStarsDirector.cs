using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 optional 5-Star Campus Constellation (<see cref="SchoolCampusStarRules"/>): turns 5 previously idle
    /// classrooms (<c>101</c>, <c>202</c>, <c>302</c>, <c>N301</c>, <c>501</c>) into compact spatial puzzles and displays
    /// live progress on an etched brass-and-light constellation board (<c>SchoolStarMap</c>) mounted cleanly on
    /// <c>Room_LOBBY</c>'s east wall above the bench (<c>x=+5.94, y=3.05, z=-0.5</c>). Stars persist across zone resets,
    /// post-game return, and checkpoint saves (<see cref="WorldSnapshot.schoolStars"/>), clearing only on full restart.
    /// </summary>
    public sealed class SchoolCampusStarsDirector : MonoBehaviour
    {
        static readonly Vector3 Star101ReceptorLocal = new Vector3(-3.32f, 1.35f, -1.0f);
        static readonly Color SlotDark = new Color(0.24f, 0.22f, 0.20f, 1f);
        static readonly Color CrestLocked = new Color(0.28f, 0.26f, 0.24f, 1f);
        static readonly Color CrestLit = new Color(1.65f, 1.38f, 0.72f, 1f);
        static readonly Color StarLitColor = new Color(1.60f, 1.34f, 0.68f, 1f);
        static readonly Color FloorRingIdle = new Color(0.88f, 0.60f, 0.24f, 1f);
        static readonly Color FloorRingCharging = new Color(1.30f, 1.05f, 0.45f, 1f);

        public static event Action<string, int, int> StarEarned;

        readonly HashSet<string> m_Earned = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, MeshRenderer> m_MapSlots = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal);
        readonly Dictionary<string, float> m_StanceTimers = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly Dictionary<string, MeshRenderer[]> m_FloorRings = new Dictionary<string, MeshRenderer[]>(StringComparer.Ordinal);
        readonly List<SchoolCampusStarInteractable> m_Interactables = new List<SchoolCampusStarInteractable>();
        readonly List<GameObject> m_Spawned = new List<GameObject>();

        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        PlayerCamera m_Camera;
        PuzzleDirector m_Puzzle;
        HUDController m_Hud;
        Material m_Mat;
        MaterialPropertyBlock m_Block;
        MeshRenderer[] m_CrestFrame;
        MeshRenderer m_Backbone;
        MeshRenderer m_Receptor101;
        AudioSource m_Audio;
        AudioClip m_StarClip, m_CompleteClip;
        bool m_Started;
        List<string> m_PendingSaved;

        public int EarnedCount => m_Earned.Count;
        public bool IsEarned(string starId) => m_Earned.Contains(starId);
        public bool AllEarned => m_Earned.Count >= SchoolCampusStarRules.TotalStars;

        public List<string> CaptureEarned()
        {
            var list = new List<string>(m_Earned);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        public void ApplySaved(IEnumerable<string> savedIds)
        {
            if (!m_Started)
            {
                // CheckpointDirector (order 65) can load before this component (added in PuzzleDirector.Start) has built
                // its stars and rings: apply at the end of Start.
                m_PendingSaved = savedIds != null ? new List<string>(savedIds) : new List<string>();
                return;
            }
            m_Earned.Clear();
            m_StanceTimers.Clear();
            foreach (SchoolCampusStarInteractable prop in m_Interactables)
                if (prop != null) prop.FullResetStar();
            if (savedIds != null)
            {
                foreach (string id in savedIds)
                {
                    if (!SchoolCampusStarRules.Find(id, out _)) continue;
                    m_Earned.Add(id);
                    if (m_FloorRings.TryGetValue(id, out MeshRenderer[] ring))
                        SchoolRuntimeMesh.SetColor(ring, StarLitColor, ref m_Block);
                    foreach (SchoolCampusStarInteractable prop in m_Interactables)
                        if (prop != null && prop.StarId == id) prop.ForceSolveVisual();
                }
            }
            RefreshConstellation();
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Player = m_Graph != null && m_Graph.Player != null ? m_Graph.Player : FindAnyObjectByType<PlayerMotor>();
            m_Camera = m_Player != null ? m_Player.GetComponentInChildren<PlayerCamera>() : null;
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Mat = SchoolRuntimeMesh.CreateUnlitMaterial(SlotDark);
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0f;
            AudioBus.Register(m_Audio, AudioBusId.Sfx, 0.42f);
            m_StarClip = SchoolRuntimeMesh.SynthBellTone(587.33f, 880f, 1.05f);
            m_CompleteClip = SchoolRuntimeMesh.SynthBellTone(783.99f, 1174.66f, 1.6f);

            BuildPuzzles();
            BuildLobbyConstellation();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnFullReset;
            RefreshConstellation();
            m_Started = true;
            if (m_PendingSaved != null)
            {
                List<string> pending = m_PendingSaved;
                m_PendingSaved = null;
                ApplySaved(pending);
            }
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnFullReset;
            if (m_Audio != null) AudioBus.Unregister(m_Audio);
            if (m_StarClip != null) Destroy(m_StarClip);
            if (m_CompleteClip != null) Destroy(m_CompleteClip);
            foreach (GameObject go in m_Spawned)
                if (go != null) Destroy(go);
            if (m_Mat != null) Destroy(m_Mat);
        }

        void OnFullReset()
        {
            m_Earned.Clear();
            m_StanceTimers.Clear();
            foreach (SchoolCampusStarInteractable prop in m_Interactables)
                if (prop != null) prop.FullResetStar();
            RefreshConstellation();
        }

        RoomShell FindRoom(string id)
        {
            if (m_Graph == null) return null;
            foreach (RoomShell r in m_Graph.Rooms)
                if (r != null && r.RoomId == id) return r;
            return null;
        }

        void BuildPuzzles()
        {
            if (m_Graph == null || m_Mat == null) return;
            foreach (SchoolCampusStarRules.StarSpec spec in SchoolCampusStarRules.Specs)
            {
                RoomShell room = FindRoom(spec.RoomId);
                if (room == null) continue;
                if (spec.Kind == SchoolCampusStarRules.StarKind.StepInteract)
                {
                    var host = new GameObject($"CampusStar_{spec.Id}");
                    host.transform.SetParent(room.transform, false);
                    host.transform.localPosition = spec.LocalPos;
                    var col = host.AddComponent<BoxCollider>();
                    col.center = Vector3.zero;
                    col.size = new Vector3(0.36f, 0.34f, 0.36f);
                    var item = host.AddComponent<SchoolCampusStarInteractable>();
                    Vector3? beamTarget = spec.Id == "star_101" ? Star101ReceptorLocal : (Vector3?)null;
                    item.Configure(spec.Id, spec.RoomId, spec.TargetSteps, id => EarnStar(id), beamTarget);
                    m_Interactables.Add(item);
                    m_Spawned.Add(host);

                    if (spec.Id == "star_101")
                    {
                        m_Receptor101 = SchoolRuntimeMesh.AddBox(room.transform, "ShelfReceptor_101",
                            Star101ReceptorLocal, new Vector3(0.05f, 0.22f, 0.22f), m_Mat);
                        m_Spawned.Add(m_Receptor101.gameObject);
                    }
                }
                else
                {
                    var rig = new GameObject($"CampusStarStance_{spec.Id}");
                    rig.transform.SetParent(room.transform, false);
                    m_Spawned.Add(rig);
                    m_StanceTimers[spec.Id] = 0f;
                    MeshRenderer[] ring = SchoolRuntimeMesh.AddFrame(rig.transform, "SpotRing",
                        spec.LocalPos, Vector3.right, Vector3.forward, Vector3.up,
                        1.05f, 1.05f, 0.05f, 0.015f, m_Mat);
                    m_FloorRings[spec.Id] = ring;

                    if (spec.Id == "star_202")
                    {
                        SchoolRuntimeMesh.AddFrame(rig.transform, "BoardTarget_W",
                            new Vector3(-3.92f, 1.65f, 0f), Vector3.forward, Vector3.up, Vector3.right,
                            0.65f, 0.65f, 0.045f, 0.018f, m_Mat);
                        SchoolRuntimeMesh.AddFrame(rig.transform, "LecternSight_W",
                            new Vector3(-2.55f, 1.65f, 0f), Vector3.forward, Vector3.up, Vector3.right,
                            0.42f, 0.42f, 0.04f, 0.018f, m_Mat);
                    }
                }
            }
        }

        void BuildLobbyConstellation()
        {
            RoomShell lobby = FindRoom("Room_LOBBY");
            if (lobby == null || m_Mat == null) return;
            var root = new GameObject("SchoolStarMap");
            root.transform.SetParent(lobby.transform, false);
            root.transform.localPosition = new Vector3(5.94f, 3.05f, -0.50f);
            m_Spawned.Add(root);

            Vector3 inward = Vector3.left;
            m_CrestFrame = SchoolRuntimeMesh.AddFrame(root.transform, "Crest", Vector3.zero,
                Vector3.forward, Vector3.up, inward, 1.50f, 1.95f, 0.05f, 0.02f, m_Mat);
            m_Backbone = SchoolRuntimeMesh.AddBox(root.transform, "Backbone", Vector3.zero,
                new Vector3(0.018f, 1.50f, 0.045f), m_Mat);

            float[] heights = { -0.58f, -0.29f, 0.0f, 0.29f, 0.58f };
            float[] zOffsets = { -0.26f, 0.26f, -0.26f, 0.34f, 0.0f };
            for (int i = 0; i < SchoolCampusStarRules.Specs.Length; i++)
            {
                SchoolCampusStarRules.StarSpec spec = SchoolCampusStarRules.Specs[i];
                MeshRenderer slot = SchoolRuntimeMesh.AddBox(root.transform, "Slot_" + spec.Id,
                    new Vector3(-0.01f, heights[i], zOffsets[i]), new Vector3(0.028f, 0.16f, 0.16f), m_Mat);
                m_MapSlots[spec.Id] = slot;
                if (Mathf.Abs(zOffsets[i]) > 0.01f)
                {
                    SchoolRuntimeMesh.AddBox(root.transform, "Spoke_" + spec.Id,
                        new Vector3(0f, heights[i], zOffsets[i] * 0.5f),
                        new Vector3(0.016f, 0.035f, Mathf.Abs(zOffsets[i])), m_Mat);
                }
            }
        }

        void Update()
        {
            if (m_Graph == null || m_Player == null || m_Graph.PlayerRoom == null) return;
            string roomId = m_Graph.PlayerRoom.RoomId;
            RoomShell room = m_Graph.PlayerRoom;
            float speed = Vector3.ProjectOnPlane(m_Player.Velocity, m_Player.Up).magnitude;
            Vector3 localFeet = room.transform.InverseTransformPoint(m_Player.FeetPosition);
            Vector3 camWorldFwd = m_Camera != null ? m_Camera.transform.forward : m_Player.transform.forward;
            Vector3 localFwd = room.transform.InverseTransformDirection(camWorldFwd);

            foreach (SchoolCampusStarRules.StarSpec spec in SchoolCampusStarRules.Specs)
            {
                if (spec.Kind == SchoolCampusStarRules.StarKind.StepInteract || m_Earned.Contains(spec.Id)) continue;
                bool active = roomId == spec.RoomId && SchoolCampusStarRules.EvaluateStance(spec, localFeet, localFwd, speed);
                float next = active ? m_StanceTimers[spec.Id] + Time.deltaTime : 0f;
                m_StanceTimers[spec.Id] = next;
                if (m_FloorRings.TryGetValue(spec.Id, out MeshRenderer[] ring))
                {
                    Color c = active ? Color.Lerp(FloorRingIdle, FloorRingCharging, Mathf.Clamp01(next / spec.HoldSeconds)) : FloorRingIdle;
                    SchoolRuntimeMesh.SetColor(ring, c, ref m_Block);
                }
                if (active && next >= spec.HoldSeconds)
                    EarnStar(spec.Id);
            }
        }

        public bool EarnStar(string starId)
        {
            if (!SchoolCampusStarRules.Find(starId, out SchoolCampusStarRules.StarSpec spec)) return false;
            if (!m_Earned.Add(starId)) return false;

            if (m_FloorRings.TryGetValue(starId, out MeshRenderer[] ring))
                SchoolRuntimeMesh.SetColor(ring, StarLitColor, ref m_Block);
            foreach (SchoolCampusStarInteractable prop in m_Interactables)
                if (prop != null && prop.StarId == starId && !prop.IsSolved) prop.ForceSolveVisual();

            RefreshConstellation();
            FindAnyObjectByType<CheckpointDirector>()?.ResaveCurrentIfAny();

            int count = m_Earned.Count;
            if (m_Audio != null)
            {
                AudioClip clip = count >= SchoolCampusStarRules.TotalStars ? m_CompleteClip : m_StarClip;
                if (clip != null) m_Audio.PlayOneShot(clip, 1f);
            }
            if (count >= SchoolCampusStarRules.TotalStars)
                m_Hud?.ShowInfoToast(() => UiText.Get("school.star.complete", SchoolCampusStarRules.TotalStars), 4.2f);
            else
            {
                string key = spec.LabelKey;
                int c = count;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.star.found", UiText.Get(key), c, SchoolCampusStarRules.TotalStars), 3.2f);
            }
            StarEarned?.Invoke(starId, count, SchoolCampusStarRules.TotalStars);
            Debug.Log($"[SchoolStars] earned={starId} ({count}/{SchoolCampusStarRules.TotalStars})");
            return true;
        }

        void RefreshConstellation()
        {
            if (m_Mat == null) return;
            foreach (KeyValuePair<string, MeshRenderer> kv in m_MapSlots)
                SchoolRuntimeMesh.SetColor(kv.Value, m_Earned.Contains(kv.Key) ? StarLitColor : SlotDark, ref m_Block);
            if (m_Receptor101 != null)
                SchoolRuntimeMesh.SetColor(m_Receptor101, m_Earned.Contains("star_101") ? StarLitColor : SlotDark, ref m_Block);
            Color frameColor = AllEarned ? CrestLit : CrestLocked;
            if (m_CrestFrame != null) SchoolRuntimeMesh.SetColor(m_CrestFrame, frameColor, ref m_Block);
            if (m_Backbone != null) SchoolRuntimeMesh.SetColor(m_Backbone, AllEarned ? StarLitColor : CrestLocked, ref m_Block);
        }
    }
}
