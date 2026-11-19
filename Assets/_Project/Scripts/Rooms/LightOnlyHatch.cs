using System;
using System.Collections.Generic;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// A floor hatch nobody can drop through because another room's shell sits right under it (Issue #43's
    /// "light-only" doors, e.g. chapter 4's <c>Socket_403_rF</c> on 303's ceiling). It still links and carries light,
    /// but a connected one used to look like any red door: the membrane opened, the player sank into the recess and
    /// nothing happened (polish, 2026-11-18). LevelGameplayBuilder puts a collider-only plate with this component in
    /// the opening, flush with the floor (the beam ignores it, like <see cref="ApertureGrate"/>); the style covers it
    /// with glass; stepping onto it raises <see cref="SteppedOn"/> (HUD toast "light only"). Found from geometry
    /// (<see cref="Find"/>), not from the level JSON, so the compiled rooms' input hashes stay unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    public class LightOnlyHatch : MonoBehaviour
    {
        public const string NamePrefix = "LightOnlyHatch_";
        /// <summary>Depth below the slab that must be free for a body to drop through (capsule height ≈ 1.8 m; any
        /// shell in the first metre already stops it).</summary>
        const float ClearDepth = 1f;
        /// <summary>The footprint tested under the opening is shrunk by this on each side (frame / wall tolerance).</summary>
        const float Inset = 0.2f;

        [SerializeField] string m_SocketId;
        public string SocketId => m_SocketId;

        /// <summary>Socket id; fired once each time the grounded player steps onto the plate.</summary>
        public static event Action<string> SteppedOn;
        public static int StepCount { get; private set; }

        BoxCollider m_Box;
        PlayerMotor m_Motor;
        bool m_On;

        public void Configure(string socketId) => m_SocketId = socketId;

        public static bool Is(Collider collider) => collider != null && collider.GetComponent<LightOnlyHatch>() != null;

        void Awake() => m_Box = GetComponent<BoxCollider>();

        void Update()
        {
            if (m_Motor == null) m_Motor = FindAnyObjectByType<PlayerMotor>();
            if (m_Motor == null || m_Box == null) return;
            bool on = m_Motor.IsGrounded && Over(m_Motor.FeetPosition);
            if (on && !m_On)
            {
                StepCount++;
                Debug.Log($"[Playtest] lightonly socket={m_SocketId}");
                SteppedOn?.Invoke(m_SocketId);
            }
            m_On = on;
        }

        /// <summary>Feet within the plate's footprint and within 0.3 m of its top face.</summary>
        bool Over(Vector3 feet)
        {
            Vector3 local = transform.InverseTransformPoint(feet) - m_Box.center;
            Vector3 half = m_Box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && local.y >= -half.y && local.y <= half.y + 0.3f;
        }

        /// <summary>
        /// Floor hatches of non-rotatable rooms whose opening backs onto another room's shell within
        /// <see cref="ClearDepth"/> (unless that room has a ceiling hatch right there). Pure layout math.
        /// </summary>
        public static List<(RoomLayout room, DoorLayout door)> Find(LevelLayout level)
        {
            var found = new List<(RoomLayout, DoorLayout)>();
            foreach (RoomLayout room in level.rooms)
            {
                if (room.IsRotatable || room.IsExterior) continue;
                foreach (DoorLayout door in room.doors)
                {
                    if (door.Side != WallSide.Floor) continue;
                    Vector3 half = HalfExtents(door);
                    Vector3 c = room.position + new Vector3(door.offset, 0f, door.offsetZ);
                    float bottom = room.position.y - room.wallThickness;
                    var region = new Bounds();
                    region.SetMinMax(new Vector3(c.x - half.x + Inset, bottom - ClearDepth, c.z - half.z + Inset),
                                     new Vector3(c.x + half.x - Inset, bottom - 0.02f, c.z + half.z - Inset));
                    foreach (RoomLayout other in level.rooms)
                    {
                        if (other == room || !LevelLayout.OuterBounds(other).Intersects(region)) continue;
                        if (HasCeilingHatchAt(other, c)) continue;
                        found.Add((room, door));
                        break;
                    }
                }
            }
            return found;
        }

        /// <summary>Half the clear opening along world X / Z (hatches lie flat; their up names the Z or X edge).</summary>
        public static Vector3 HalfExtents(DoorLayout door)
        {
            bool upAlongZ = Mathf.Abs(door.LocalUp.z) > 0.5f;
            return new Vector3((upAlongZ ? door.width : door.height) * 0.5f, 0f, (upAlongZ ? door.height : door.width) * 0.5f);
        }

        static bool HasCeilingHatchAt(RoomLayout room, Vector3 world)
        {
            foreach (DoorLayout d in room.doors)
            {
                if (d.Side != WallSide.Ceiling) continue;
                Vector3 h = HalfExtents(d);
                Vector3 c = room.position + new Vector3(d.offset, 0f, d.offsetZ);
                if (Mathf.Abs(world.x - c.x) <= h.x && Mathf.Abs(world.z - c.z) <= h.z) return true;
            }
            return false;
        }
    }
}
