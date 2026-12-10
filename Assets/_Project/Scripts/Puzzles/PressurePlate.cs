using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// SYS-14 pressure plate (S7B Phase 2A): lives on the tray plate anchor under the room's InteractionPoints, so it
    /// turns with the shell. It is pressed while it faces "up" (its inward normal opposes the room's CellGravity) and
    /// a MovableBody (or the player's feet unless object-only) is inside the sensing volume above the plate surface
    /// (inner × inner × <see cref="SenseDepth"/> m along the normal). Changes are debounced by
    /// <see cref="PressurePlateMath.Debounce"/>. Plates power sockets through RoomGraphManager (OR per socket).
    /// </summary>
    [DefaultExecutionOrder(40)] // after the motor (0) and movable bodies (10); traversal (50) and HUD read the result
    public class PressurePlate : MonoBehaviour, IPowerSource
    {
        /// <summary>Sensing reach along the inward normal, from the wall surface into the room.</summary>
        public const float SenseDepth = 0.4f;

        [SerializeField] string id;
        [SerializeField] List<string> powers = new List<string>();
        [SerializeField] float inner = 1.6f;
        [SerializeField] bool objectOnly;

        public string Id => id;
        /// <summary>Socket ids this plate powers (RoomGraphManager ORs every plate targeting the same socket).</summary>
        public IReadOnlyList<string> Powers => powers;
        public bool IsPressed { get; private set; }
        /// <summary>Inner square side (the sensing area), metres.</summary>
        public float InnerSize => inner;

        /// <summary>
        /// Ch6 P2 §6.4: held down by a footprint replay (the "ghost"; <see cref="FootprintSystem"/>). While true and the
        /// plate faces up its raw state is pressed (still debounced). Never set in levels without footprints.
        /// </summary>
        public bool GhostPressed { get; set; }
        public bool IsActive => IsPressed;
        public event Action<IPowerSource, bool> ActiveChanged;

        /// <summary>Raised whenever IsPressed changes (after the debounce).</summary>
        public event Action<PressurePlate, bool> Changed;

        static readonly Collider[] s_Overlaps = new Collider[16];

        float m_Timer;
        RoomShell m_Room;
        PlayerMotor m_Player;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string plateId, IList<string> powersSockets, float innerSize, PlayerMotor player, bool requiresObject = false)
        {
            id = plateId;
            powers = new List<string>(powersSockets);
            inner = innerSize;
            objectOnly = requiresObject;
            m_Player = player;
        }

        void Start()
        {
            m_Room = GetComponentInParent<RoomShell>();
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
        }

        void Update()
        {
            bool raw = ComputeRaw();
            (bool state, float timer) = PressurePlateMath.Debounced(IsPressed, raw, m_Timer, Time.deltaTime);
            m_Timer = timer;
            if (state == IsPressed) return;
            IsPressed = state;
            ActiveChanged?.Invoke(this, state);
            Changed?.Invoke(this, state);
        }

        /// <summary>
        /// Takes the current raw state without the debounce (full restart: the world was just put back). Raises the
        /// change events like a debounced change. Needs the physics transforms synced first.
        /// </summary>
        public void ResyncImmediate()
        {
            if (m_Room == null) m_Room = GetComponentInParent<RoomShell>();
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Timer = 0f;
            bool raw = ComputeRaw();
            if (raw == IsPressed) return;
            IsPressed = raw;
            ActiveChanged?.Invoke(this, raw);
            Changed?.Invoke(this, raw);
        }

        bool ComputeRaw()
        {
            if (m_Room == null || m_Player == null)
                return false;
            if (!PressurePlateMath.IsFloorFacing(transform.forward, m_Room.CellGravity))
                return false;
            if (!objectOnly && GhostPressed) return true;

            Vector3 center = transform.position + transform.forward * (SenseDepth * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(inner * 0.5f, inner * 0.5f, SenseDepth * 0.5f),
                s_Overlaps, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var body = s_Overlaps[i].GetComponent<MovableBody>();
                if (body != null)
                {
                    if (!body.InStasis) return true;
                    continue;
                }
                if (!objectOnly && s_Overlaps[i].GetComponent<PlayerMotor>() != null && IsAbovePlate(m_Player.FeetPosition))
                    return true;
            }
            return false;
        }

        /// <summary>Feet inside the inner square, up to SenseDepth above the plate surface (plate-local space).</summary>
        public bool IsFeetAbove(Vector3 feet) => IsAbovePlate(feet);

        bool IsAbovePlate(Vector3 feet)
        {
            Vector3 local = transform.InverseTransformPoint(feet);
            return Mathf.Abs(local.x) <= inner * 0.5f && Mathf.Abs(local.y) <= inner * 0.5f
                   && local.z >= -0.05f && local.z <= SenseDepth;
        }
    }
}
