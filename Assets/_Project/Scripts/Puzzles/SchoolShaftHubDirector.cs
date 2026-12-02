using System;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 vertical hub cues (<c>Room_SHAFT</c> + <c>Room_LOBBY</c>): every indicator strictly reads only the single
    /// state it represents:
    /// <list type="bullet">
    /// <item><b>Light column bars</b> (south skirt of <c>Room_SHAFT</c>): reads <see cref="ZoneProgress.LightReached"/>
    /// (dark = unreached, pulsing amber = beam currently stopped at this floor, sunlit gold = beam cleared past it).</item>
    /// <item><b>Door traversability pips</b> (north landing side of <c>Room_SHAFT</c>): reads live
    /// <see cref="RoomGraph"/> socket link/power state (<c>q5/q4/q3/r2/r1</c>) — dim when sealed, bright open-teal when walk-throughable.</item>
    /// <item><b>Lobby sensor halo</b>: reads <c>Sensor_LOBBY</c> illumination state directly.</item>
    /// </list>
    /// Runtime only, zero colliders.
    /// </summary>
    public sealed class SchoolShaftHubDirector : MonoBehaviour
    {
        public struct TierSpec
        {
            public string Zone;
            public string ShaftDoorSocketId;
            public float ShaftY;
            public int Storey;
        }

        public static readonly TierSpec[] Tiers =
        {
            new TierSpec { Zone = "A", ShaftDoorSocketId = "Socket_SHAFT_q5", ShaftY = 18.75f, Storey = 5 },
            new TierSpec { Zone = "B", ShaftDoorSocketId = "Socket_SHAFT_q4", ShaftY = 13.25f, Storey = 4 },
            new TierSpec { Zone = "E", ShaftDoorSocketId = "Socket_SHAFT_q3", ShaftY = 9.25f, Storey = 3 },
            new TierSpec { Zone = "C", ShaftDoorSocketId = "Socket_SHAFT_r2", ShaftY = 5.25f, Storey = 2 },
            new TierSpec { Zone = "L", ShaftDoorSocketId = "Socket_SHAFT_r1", ShaftY = 1.25f, Storey = 1 },
        };

        static readonly Color LightUnlit = new Color(0.24f, 0.22f, 0.20f, 1f);
        static readonly Color LightStoppedHere = new Color(1.05f, 0.56f, 0.16f, 1f);
        static readonly Color LightCleared = new Color(1.55f, 1.26f, 0.64f, 1f);
        static readonly Color DoorSealed = new Color(0.35f, 0.22f, 0.22f, 1f);
        static readonly Color DoorOpen = new Color(0.62f, 1.15f, 0.96f, 1f);
        static readonly Color LobbyAwait = new Color(0.92f, 0.62f, 0.24f, 1f);

        RoomGraphManager m_Graph;
        ZoneProgress m_Progress;
        PuzzleDirector m_Puzzle;
        HUDController m_Hud;
        GameObject m_ShaftRig, m_LobbyRig;
        Material m_Mat;
        MaterialPropertyBlock m_Block;
        MeshRenderer[] m_DoorPips;
        MeshRenderer[] m_LightBars;
        MeshRenderer[] m_LobbyHalo;
        LightSensor m_LobbySensor;
        string m_LastRoom;
        bool m_ShaftHintShown, m_LobbyPreviewShown;

        public bool ShaftHintShown => m_ShaftHintShown;
        public bool LobbyPreviewShown => m_LobbyPreviewShown;

        /// <summary>
        /// Light progression state at <paramref name="tier"/>:
        /// 2 = sunlight has passed down past this floor, 1 = sunlight currently arrives/stops at this floor, 0 = dark.
        /// </summary>
        public static int LightTierState(TierSpec tier, Func<string, bool> lightReached)
        {
            if (lightReached == null) return 0;
            bool cleared;
            switch (tier.Storey)
            {
                case 5: cleared = lightReached("B"); break;
                case 4: cleared = lightReached("E"); break;
                case 3: cleared = lightReached("C"); break;
                default: cleared = lightReached("L"); break;
            }
            if (cleared) return 2;
            return lightReached(tier.Zone) ? 1 : 0;
        }

        /// <summary>True strictly when the shaft socket on that floor currently leads through an active, powered link.</summary>
        public static bool IsShaftDoorPassable(RoomGraph graph, string socketId)
        {
            if (graph == null || string.IsNullOrEmpty(socketId)) return false;
            string partner = graph.PartnerOf(socketId);
            if (partner == null) return false;
            return graph.IsPowered(socketId) && graph.IsPowered(partner);
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Mat = SchoolRuntimeMesh.CreateUnlitMaterial(LightUnlit);
            BuildShaftMarkers();
            BuildLobbyHalo();
            if (m_Progress != null) m_Progress.Changed += Refresh;
            if (m_Graph != null && m_Graph.Graph != null)
            {
                m_Graph.Graph.ConnectionsChanged += OnGraphChanged;
                m_Graph.Graph.PoweredChanged += OnPowerChanged;
            }
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnReset;
            Refresh();
        }

        void OnDestroy()
        {
            if (m_Progress != null) m_Progress.Changed -= Refresh;
            if (m_Graph != null && m_Graph.Graph != null)
            {
                m_Graph.Graph.ConnectionsChanged -= OnGraphChanged;
                m_Graph.Graph.PoweredChanged -= OnPowerChanged;
            }
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnReset;
            if (m_ShaftRig != null) Destroy(m_ShaftRig);
            if (m_LobbyRig != null) Destroy(m_LobbyRig);
            if (m_Mat != null) Destroy(m_Mat);
        }

        void OnGraphChanged(ConnectResult _) => Refresh();
        void OnPowerChanged(string _, bool __) => Refresh();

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
            m_DoorPips = new MeshRenderer[Tiers.Length];
            m_LightBars = new MeshRenderer[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                float y = Tiers[i].ShaftY;
                // North side: crisp square pip showing strictly door walkability (q5..r1)
                m_DoorPips[i] = SchoolRuntimeMesh.AddBox(m_ShaftRig.transform, $"DoorPip_{Tiers[i].Storey}F",
                    new Vector3(-1.97f, y, 1.86f), new Vector3(0.04f, 0.34f, 0.14f), m_Mat);
                // South side: long optical bar showing strictly where sunlight reached (5F..1F). A hand-made light box
                // placed by the generator (ArtParts.json: its diffuser named LightBarDiffuser_<n>F) takes the bar's place.
                MeshRenderer diffuser = FindPartRenderer(shaft.transform, $"{LightBarDiffuserName}_{Tiers[i].Storey}F");
                if (diffuser != null)
                {
                    diffuser.sharedMaterial = m_Mat;
                    m_LightBars[i] = diffuser;
                }
                else
                    m_LightBars[i] = SchoolRuntimeMesh.AddBox(m_ShaftRig.transform, $"LightBar_{Tiers[i].Storey}F",
                        new Vector3(-1.97f, y, -1.86f), new Vector3(0.04f, 1.25f, 0.12f), m_Mat);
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

        /// <summary>Name of the light box part's diffuser mesh, suffixed with the storey (<c>LightBarDiffuser_3F</c>).</summary>
        public const string LightBarDiffuserName = "LightBarDiffuser";

        /// <summary>The light bar renderer of <paramref name="storey"/> (the part's diffuser or the runtime box).</summary>
        public MeshRenderer LightBar(int storey)
        {
            if (m_LightBars == null) return null;
            for (int i = 0; i < Tiers.Length; i++) if (Tiers[i].Storey == storey) return m_LightBars[i];
            return null;
        }

        static MeshRenderer FindPartRenderer(Transform room, string name)
        {
            foreach (MeshRenderer r in room.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == name) return r;
            return null;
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
            PulseBlockedFloor();
        }

        void OnEnteredRoom(string roomId)
        {
            bool reachedL = m_Progress != null && m_Progress.LightReached("L");
            if (roomId == "Room_SHAFT" && !m_ShaftHintShown && !reachedL)
            {
                m_ShaftHintShown = true;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.shaft.hub"), 4.0f);
            }
            else if (roomId == "Room_LOBBY" && !m_LobbyPreviewShown && !reachedL)
            {
                m_LobbyPreviewShown = true;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.lobby.awaitingLight"), 4.0f);
            }
        }

        void Refresh()
        {
            if (m_Mat == null) return;
            bool Has(string z) => m_Progress != null && m_Progress.LightReached(z);
            for (int i = 0; i < Tiers.Length; i++)
            {
                if (m_DoorPips != null && m_DoorPips[i] != null)
                {
                    bool open = IsShaftDoorPassable(m_Graph?.Graph, Tiers[i].ShaftDoorSocketId);
                    SchoolRuntimeMesh.SetColor(m_DoorPips[i], open ? DoorOpen : DoorSealed, ref m_Block);
                }
                if (m_LightBars != null && m_LightBars[i] != null)
                {
                    int state = LightTierState(Tiers[i], Has);
                    Color c = state == 2 ? LightCleared : state == 1 ? LightStoppedHere : LightUnlit;
                    SchoolRuntimeMesh.SetColor(m_LightBars[i], c, ref m_Block);
                }
            }
            RefreshLobbyHalo();
        }

        void PulseBlockedFloor()
        {
            bool Has(string z) => m_Progress != null && m_Progress.LightReached(z);
            float wave = 0.72f + 0.28f * Mathf.Sin(Time.time * 2.4f);
            if (m_LightBars != null)
            {
                for (int i = 0; i < Tiers.Length; i++)
                {
                    if (LightTierState(Tiers[i], Has) != 1 || m_LightBars[i] == null) continue;
                    Color c = LightStoppedHere * wave;
                    c.a = 1f;
                    SchoolRuntimeMesh.SetColor(m_LightBars[i], c, ref m_Block);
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
            SchoolRuntimeMesh.SetColor(m_LobbyHalo, lit ? LightCleared : LobbyAwait, ref m_Block);
        }
    }
}
