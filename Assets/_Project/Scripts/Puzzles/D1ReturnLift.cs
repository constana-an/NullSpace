using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 I6: powered return plinth inside Room_D1's central open shaft (x in [-1.2, 1.2], z in [-1.0, 1.6]),
    /// completely clear of the 20 outer spiral steps. Dormant on first entry; unlocks once D3_Sensor latches
    /// Socket_N3_N so returning from the crypt (in Day or Night) takes ~2.4 s instead of climbing all 20 hops,
    /// while still routing the player through Socket_D1_N -> Socket_H1_D.
    /// </summary>
    public sealed class D1ReturnLift : MonoBehaviour, IInteractable
    {
        public const float BottomTopY = 0.02f;
        public const float TopY = 20.0f;
        public const float HalfThickness = 0.12f;
        public const float TravelSeconds = 2.4f;
        /// <summary>Slab footprint in Room_D1's frame (centre x 0, z 0.3; 2.4 x 2.6 m).</summary>
        public static readonly Rect Footprint = new Rect(-1.2f, -1.0f, 2.4f, 2.6f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color DormantColour = new Color(0.14f, 0.14f, 0.15f, 1f);
        static readonly Color ReadyColour = new Color(1.45f, 1.18f, 0.68f, 1f);

        [SerializeField] Renderer beaconRenderer;
        [SerializeField] RoomShell room;

        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        MaterialPropertyBlock m_Block;
        bool m_AtTop;
        bool m_Moving;
        float m_Elapsed;
        float m_StartY, m_TargetY;
        Vector3 m_RideOffsetXZ;
        bool? m_LastReady;

        public bool IsUnlocked => m_Graph != null && ((m_Graph.Graph != null && m_Graph.Graph.IsPowered("Socket_N3_N"))
            || (m_Graph.Latch != null && m_Graph.Latch.IsLatched("D3_Sensor")));
        public bool IsMoving => m_Moving;
        public bool IsAtTop => m_AtTop;

        public string Verb => UiText.Get(m_AtTop ? "verb.d1Descend" : "verb.d1Ascend");
        public bool CanInteract => !m_Moving && IsUnlocked && m_Player != null && !m_Player.InStasis && PlayerOnSlab()
                                   && (m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending));

        /// <summary>The player stands on the slab (rides only from on top of it; never pulls a player in from the floor).</summary>
        bool PlayerOnSlab()
        {
            if (room == null || m_Player == null) return false;
            Vector3 lp = room.transform.InverseTransformPoint(m_Player.FeetPosition);
            const float margin = 0.15f;
            return lp.x >= Footprint.xMin - margin && lp.x <= Footprint.xMax + margin
                && lp.z >= Footprint.yMin - margin && lp.z <= Footprint.yMax + margin
                && Mathf.Abs(lp.y - CurrentTopY()) < 0.4f;
        }

        public void Configure(RoomShell d1Room, Renderer beacon)
        {
            room = d1Room;
            beaconRenderer = beacon;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += SnapToBottom;
                m_Puzzle.ZoneReset += OnZoneReset;
            }
            if (room == null) room = GetComponentInParent<RoomShell>();
            SetLocalTopY(BottomTopY);
            RefreshVisual(force: true);
        }

        void OnDestroy()
        {
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset -= SnapToBottom;
            m_Puzzle.ZoneReset -= OnZoneReset;
        }

        void OnZoneReset(string _) => SnapToBottom();

        /// <summary>The world jumped (reset / zone reset): no ride, slab back at the well floor, dormant look follows the latch.</summary>
        void SnapToBottom()
        {
            m_Moving = false;
            m_AtTop = false;
            SetLocalTopY(BottomTopY);
            Physics.SyncTransforms();
            RefreshVisual(force: true);
        }

        public void Interact()
        {
            if (!CanInteract) return;
            m_StartY = CurrentTopY();
            m_TargetY = m_AtTop ? BottomTopY : TopY;
            m_Elapsed = 0f;
            m_Moving = true;

            // Keep player cleanly centered above the slab while rising so wall/step edges never snag.
            Vector3 lp = room.transform.InverseTransformPoint(m_Player.FeetPosition);
            float cx = Mathf.Clamp(lp.x, -0.8f, 0.8f);
            float cz = Mathf.Clamp(lp.z, -0.7f, 1.2f);
            m_RideOffsetXZ = new Vector3(cx, 0f, cz);
            m_Player.EnterStasis();
        }

        void Update()
        {
            RefreshVisual();
            if (m_Moving && m_Puzzle != null && (m_Puzzle.ResetPending || m_Puzzle.State != PuzzleState.Playing))
            {
                // a reset (or the level ending) takes the player away: stop riding; the reset owns stasis and placement
                m_Moving = false;
                if (m_Puzzle.State != PuzzleState.Resetting) m_Player?.ExitStasis(); // a running reset keeps its own stasis
                return;
            }
            if (m_Moving)
            {
                m_Elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(m_Elapsed / TravelSeconds);
                float s = u * u * (3f - 2f * u);
                float topY = Mathf.Lerp(m_StartY, m_TargetY, s);
                SetLocalTopY(topY);
                Physics.SyncTransforms();

                if (m_Player != null)
                {
                    Vector3 feet = room.transform.TransformPoint(new Vector3(m_RideOffsetXZ.x, topY + 0.02f, m_RideOffsetXZ.z));
                    m_Player.Teleport(feet, m_Player.transform.rotation);
                }
                if (u >= 1f)
                {
                    m_Moving = false;
                    m_AtTop = m_TargetY > (BottomTopY + TopY) * 0.5f;
                    m_Player?.ExitStasis();
                }
                return;
            }

            // Reset silently to well bottom once the player leaves Room_D1 so next descent finds it clear.
            if (m_AtTop && m_Graph != null && m_Graph.PlayerRoom != room) SnapToBottom();
        }

        float CurrentTopY() => transform.localPosition.y + HalfThickness;

        void SetLocalTopY(float topY)
        {
            Vector3 p = transform.localPosition;
            p.y = topY - HalfThickness;
            transform.localPosition = p;
        }

        void RefreshVisual(bool force = false)
        {
            if (beaconRenderer == null) return;
            bool ready = IsUnlocked;
            if (!force && m_LastReady == ready) return;
            m_LastReady = ready;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(BaseColorId, ready ? ReadyColour : DormantColour);
            beaconRenderer.SetPropertyBlock(m_Block);
        }
    }
}
