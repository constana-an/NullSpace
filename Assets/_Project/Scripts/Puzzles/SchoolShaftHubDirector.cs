using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 vertical hub cues (<c>Room_SHAFT</c> + early <c>Room_LOBBY</c> target preview), elevating Zone D from
    /// a one-way elevator corridor to a Chapter-5-style readable hub:
    /// <list type="bullet">
    /// <item>Sideways floor-tier optical strips (<c>5F..1F</c>) on <c>Room_SHAFT</c>'s west floor skirt, tracking
    /// <see cref="ZoneProgress"/> live so the player reads where sunlight has descended and which branches (<c>3F</c>
    /// bridge / <c>2F</c> lecture cube) can be tackled in parallel.</item>
    /// <item>First arrival in <c>Room_SHAFT</c> while <c>3F (E)</c> and <c>2F (C)</c> remain incomplete gently notes
    /// both wings can be approached in either order.</item>
    /// <item>Inside <c>Room_LOBBY</c>, a subtle brass halo marks <c>Sensor_LOBBY</c>, and arriving early from <c>Q1</c>
    /// before sunlight crosses the lecture cube reveals the destination instead of feeling like a dead end.</item>
    /// </list>
    /// Runtime only, zero colliders, zero changes to compiled room meshes.
    /// </summary>
    public sealed class SchoolShaftHubDirector : MonoBehaviour
    {
        public struct TierSpec
        {
            public string Zone;
            public string RequiredBefore;
            public float ShaftY;
            public int Storey;
        }

        public static readonly TierSpec[] Tiers =
        {
            new TierSpec { Zone = "B", RequiredBefore = "A", ShaftY = 18.75f, Storey = 5 },
            new TierSpec { Zone = "E", RequiredBefore = "B", ShaftY = 13.25f, Storey = 4 },
            new TierSpec { Zone = "C", RequiredBefore = "E", ShaftY = 9.25f, Storey = 3 },
            new TierSpec { Zone = "L", RequiredBefore = "C", ShaftY = 5.25f, Storey = 2 },
            new TierSpec { Zone = "L", RequiredBefore = "L", ShaftY = 1.25f, Storey = 1 },
        };

        static readonly Color TierDim = new Color(0.28f, 0.25f, 0.22f, 1f);
        static readonly Color TierReady = new Color(0.95f, 0.52f, 0.16f, 1f);
        static readonly Color TierLit = new Color(1.55f, 1.26f, 0.64f, 1f);
        static readonly Color LobbyAwait = new Color(0.92f, 0.62f, 0.24f, 1f);

        RoomGraphManager m_Graph;
        ZoneProgress m_Progress;
        PuzzleDirector m_Puzzle;
        HUDController m_Hud;
        GameObject m_ShaftRig, m_LobbyRig;
        Material m_Mat;
        MaterialPropertyBlock m_Block;
        MeshRenderer[] m_NorthBars;
        MeshRenderer[] m_SouthBars;
        MeshRenderer[] m_LobbyHalo;
        LightSensor m_LobbySensor;
        string m_LastRoom;
        bool m_ShaftHintShown, m_LobbyPreviewShown;

        public bool ShaftHintShown => m_ShaftHintShown;
        public bool LobbyPreviewShown => m_LobbyPreviewShown;

        /// <summary>Classifies a shaft storey strip given reached zones: 0 = unlit/locked, 1 = next active wing, 2 = beam passed through.</summary>
        public static int TierState(TierSpec tier, System.Func<string, bool> lightReached)
        {
            if (lightReached == null) return 0;
            bool done;
            switch (tier.Storey)
            {
                case 5: done = lightReached("B"); break;
                case 4: done = lightReached("E"); break;
                case 3: done = lightReached("C"); break;
                default: done = lightReached("L"); break;
            }
            if (done) return 2;
            bool prev = tier.Storey >= 4 || lightReached(tier.RequiredBefore) || (tier.Storey == 2 && lightReached("E"));
            return prev ? 1 : 0;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Mat = SchoolRuntimeMesh.CreateUnlitMaterial(TierDim);
            BuildShaftMarkers();
            BuildLobbyHalo();
            if (m_Progress != null) m_Progress.Changed += Refresh;
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnReset;
            Refresh();
        }

        void OnDestroy()
        {
            if (m_Progress != null) m_Progress.Changed -= Refresh;
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnReset;
            if (m_ShaftRig != null) Destroy(m_ShaftRig);
            if (m_LobbyRig != null) Destroy(m_LobbyRig);
            if (m_Mat != null) Destroy(m_Mat);
        }

        void OnReset()
        {
            m_ShaftHintShown = false;
            m_LobbyPreviewShown = false;
            m_LastRoom = null;
            Refresh();
        }

        void BuildShaftMarkers()
        {
            if (m_Graph == null || m_Mat == null) return;
            RoomShell shaft = FindRoom("Room_SHAFT");
            if (shaft == null) return;
            m_ShaftRig = new GameObject("SchoolShaftHubMarkers");
            m_ShaftRig.transform.SetParent(shaft.transform, false);
            // West floor inner face sits at x = -2.0; strips sit along north (z = +1.86) and south (z = -1.86) skirts,
            // rotated cleanly for the shaft's -X gravity frame so walking north/south reads the optical status on the floor.
            m_NorthBars = new MeshRenderer[Tiers.Length];
            m_SouthBars = new MeshRenderer[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                float y = Tiers[i].ShaftY;
                m_NorthBars[i] = SchoolRuntimeMesh.AddBox(m_ShaftRig.transform, $"TierBar_N_{Tiers[i].Storey}F",
                    new Vector3(-1.97f, y, 1.86f), new Vector3(0.04f, 1.15f, 0.12f), m_Mat);
                m_SouthBars[i] = SchoolRuntimeMesh.AddBox(m_ShaftRig.transform, $"TierBar_S_{Tiers[i].Storey}F",
                    new Vector3(-1.97f, y, -1.86f), new Vector3(0.04f, 1.15f, 0.12f), m_Mat);
            }
        }

        void BuildLobbyHalo()
        {
            if (m_Graph == null || m_Mat == null) return;
            RoomShell lobby = FindRoom("Room_LOBBY");
            if (lobby == null) return;
            foreach (LightSensor s in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                if (s != null && s.Id == "Sensor_LOBBY") { m_LobbySensor = s; break; }
            Vector3 center = lobby.Sensors.Count > 0 ? lobby.Sensors[0].LocalCenter : new Vector3(-4.125f, 0f, 2.3125f);
            m_LobbyRig = new GameObject("SchoolLobbySensorHalo");
            m_LobbyRig.transform.SetParent(lobby.transform, false);
            m_LobbyHalo = SchoolRuntimeMesh.AddFrame(m_LobbyRig.transform, "LobbyHalo",
                new Vector3(center.x, 0.015f, center.z), Vector3.right, Vector3.forward, Vector3.up,
                1.05f, 1.05f, 0.055f, 0.018f, m_Mat);
        }

        RoomShell FindRoom(string id)
        {
            foreach (RoomShell r in m_Graph.Rooms)
                if (r != null && r.RoomId == id) return r;
            return null;
        }

        void Update()
        {
            if (m_Graph == null || m_Graph.PlayerRoom == null) return;
            string current = m_Graph.PlayerRoom.RoomId;
            if (current != m_LastRoom)
            {
                OnEnteredRoom(current);
                m_LastRoom = current;
            }
            PulseActiveTiers();
        }

        void OnEnteredRoom(string roomId)
        {
            bool reachedC = m_Progress != null && m_Progress.LightReached("C");
            bool reachedL = m_Progress != null && m_Progress.LightReached("L");
            if (roomId == "Room_SHAFT" && !m_ShaftHintShown && (!reachedC || !reachedL))
            {
                m_ShaftHintShown = true;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.shaft.hub"), 4.2f);
            }
            else if (roomId == "Room_LOBBY" && !m_LobbyPreviewShown && !reachedL)
            {
                m_LobbyPreviewShown = true;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.lobby.awaitingLight"), 4.2f);
            }
        }

        void Refresh()
        {
            if (m_Mat == null) return;
            bool Has(string z) => m_Progress != null && m_Progress.LightReached(z);
            if (m_NorthBars != null)
            {
                for (int i = 0; i < Tiers.Length; i++)
                {
                    int state = TierState(Tiers[i], Has);
                    Color c = state == 2 ? TierLit : state == 1 ? TierReady : TierDim;
                    SchoolRuntimeMesh.SetColor(m_NorthBars[i], c, ref m_Block);
                    SchoolRuntimeMesh.SetColor(m_SouthBars[i], c, ref m_Block);
                }
            }
            RefreshLobbyHalo();
        }

        void PulseActiveTiers()
        {
            bool Has(string z) => m_Progress != null && m_Progress.LightReached(z);
            float wave = 0.72f + 0.28f * Mathf.Sin(Time.time * 2.4f);
            if (m_NorthBars != null)
            {
                for (int i = 0; i < Tiers.Length; i++)
                {
                    if (TierState(Tiers[i], Has) != 1) continue;
                    Color c = TierReady * wave;
                    c.a = 1f;
                    SchoolRuntimeMesh.SetColor(m_NorthBars[i], c, ref m_Block);
                    SchoolRuntimeMesh.SetColor(m_SouthBars[i], c, ref m_Block);
                }
            }
            if (m_LobbyHalo != null && !Has("L") && (m_LobbySensor == null || !m_LobbySensor.IsActive))
            {
                Color c = LobbyAwait * wave;
                c.a = 1f;
                SchoolRuntimeMesh.SetColor(m_LobbyHalo, c, ref m_Block);
            }
        }

        void RefreshLobbyHalo()
        {
            if (m_LobbyHalo == null) return;
            bool lit = (m_LobbySensor != null && m_LobbySensor.IsActive) || (m_Progress != null && m_Progress.LightReached("L"));
            SchoolRuntimeMesh.SetColor(m_LobbyHalo, lit ? TierLit : LobbyAwait, ref m_Block);
        }
    }
}
