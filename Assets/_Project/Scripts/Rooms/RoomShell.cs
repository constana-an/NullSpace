using System;
using System.Collections.Generic;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>A door opening on the shell, for doorway checks. The socket transform turns with the shell.</summary>
    [Serializable]
    public struct DoorOpening
    {
        public string socketId;
        public Transform socket;
        public float width;
        public float height;

        /// <summary>World centre of the opening (socket origin is the sill centre, see GreyboxRoomSolver.SolveSockets).</summary>
        public Vector3 Center => socket.position + socket.up * (height * 0.5f);
    }

    /// <summary>A fixture attached to the shell (SYS-13). Phase 2 (rotation × objects) reads these.</summary>
    [Serializable]
    public struct RoomFixture
    {
        public string Id;
        public bool IsTray;
        /// <summary>
        /// Block: the fixture's collision box. Tray: the _Top bar's transform — the other bars are its siblings,
        /// named Fixture_&lt;id&gt;_Bottom / _Left / _Right under the same Collision root. Everything turns with the shell.
        /// </summary>
        public Transform Transform;
    }

    /// <summary>
    /// GDD v1.1 §1.1: the room root is the <b>shell</b> (geometry, collision, sockets, fixtures — all children turn
    /// together); the <b>cell</b> it sits in is fixed in the world and owns gravity and the rotation pivot.
    /// This component stores both, so cell data is kept in world space and never follows the shell's transform.
    ///
    /// Only <see cref="RoomRotationTransaction"/> changes the pose of a rotatable shell.
    /// </summary>
    [DisallowMultipleComponent]
    public class RoomShell : MonoBehaviour
    {
        [SerializeField] string roomId;
        [SerializeField] Vector3 size;
        [SerializeField] float wallThickness;
        [SerializeField] Vector3 cellGravity = Vector3.down;
        [SerializeField] Vector3 cellCenter;
        [SerializeField] bool rotatable;
        [SerializeField] bool exterior;
        [SerializeField] RotationAxis axis;
        [SerializeField] float safetyMargin = RoomRotationMath.DefaultSafetyMargin;
        [SerializeField] int quarterTurns;
        [SerializeField] int initialQuarterTurns;
        [SerializeField] Transform collisionRoot;
        [SerializeField] List<DoorOpening> doors = new List<DoorOpening>();
        [SerializeField] List<RoomFixture> fixtures = new List<RoomFixture>();

        public string RoomId => roomId;
        /// <summary>Interior size (x, y, z) in the shell's own frame.</summary>
        public Vector3 Size => size;
        /// <summary>Cube edge for rotatable rooms.</summary>
        public float Edge => size.x;
        public float WallThickness => wallThickness;
        /// <summary>CellGravity direction (world, unit). Never changes when the shell turns.</summary>
        public Vector3 CellGravity => cellGravity;
        /// <summary>World position of the cell centre = rotation pivot. Fixed.</summary>
        public Vector3 PivotWorld => cellCenter;
        public Vector3 LocalPivot => new Vector3(0f, size.y * 0.5f, 0f);
        public bool IsRotatable => rotatable;
        /// <summary>S10B SYS-30: an exterior cell (slab on the gravity face only, gatehouses behind its doors).</summary>
        public bool IsExterior => exterior;
        public RotationAxis Axis => axis;
        public Vector3 AxisWorld => RoomRotationMath.AxisVector(axis);
        public float SafetyMargin => safetyMargin;
        /// <summary>Net +90° turns about <see cref="Axis"/> from the unrotated pose, 0..3.</summary>
        public int QuarterTurns => quarterTurns;
        public Transform CollisionRoot => collisionRoot;
        public IReadOnlyList<DoorOpening> Doors => doors;
        /// <summary>SYS-13 fixtures fixed to this shell (Block and Tray), filled by GreyboxRoomBuilder.</summary>
        public IReadOnlyList<RoomFixture> Fixtures => fixtures;

        /// <summary>The room-local "down" right now: Q_room⁻¹ · G_cell (§1.2). This is what ROTATE changes.</summary>
        public Vector3 LocalDown => RoomRotationMath.LocalDown(transform.rotation, cellGravity);

        /// <summary>The in-flight rotation, if any. A shell runs at most one transaction at a time.</summary>
        public RoomRotationTransaction ActiveTransaction { get; internal set; }

        /// <summary>Raised after a rotation commits (never on rejection or rollback).</summary>
        public event Action<RoomShell> Rotated;

        /// <summary>
        /// Called by GreyboxRoomBuilder. Places the shell in its initial pose around <paramref name="cellCenterWorld"/>.
        /// Rooms are laid out unrotated in the level, so world axes are the cell axes.
        /// </summary>
        public void Configure(RoomLayout layout, Vector3 cellCenterWorld, Transform collision, List<DoorOpening> openings,
            List<RoomFixture> fixtureList = null)
        {
            roomId = layout.roomId;
            size = layout.size;
            wallThickness = layout.wallThickness;
            cellGravity = layout.gravity.normalized;
            cellCenter = cellCenterWorld;
            rotatable = layout.IsRotatable;
            exterior = layout.IsExterior;
            if (rotatable)
            {
                axis = layout.rotation.Axis;
                safetyMargin = layout.rotation.safetyMargin;
            }
            collisionRoot = collision;
            doors = openings;
            fixtures = fixtureList ?? new List<RoomFixture>();

            initialQuarterTurns = rotatable ? RoomRotationMath.WrapQuarterTurns(layout.rotation.initialQuarterTurns) : 0;
            PlaceAtQuarterTurns(initialQuarterTurns);
        }

        /// <summary>The pose the level starts in (Reset Puzzle returns here).</summary>
        public int InitialQuarterTurns => initialQuarterTurns;

        /// <summary>
        /// Reset Puzzle (GDD 7.11): snaps the shell straight back to its initial pose, no animation, and syncs physics.
        /// Refused while a rotation transaction is open.
        /// </summary>
        public bool ResetPose()
        {
            if (ActiveTransaction != null && ActiveTransaction.IsOpen) return false;
            PlaceAtQuarterTurns(initialQuarterTurns);
            Physics.SyncTransforms();
            return true;
        }

        void PlaceAtQuarterTurns(int turns)
        {
            quarterTurns = RoomRotationMath.WrapQuarterTurns(turns);
            Quaternion rotation = Quaternion.identity;
            for (int i = 0; i < quarterTurns; i++)
                rotation = RoomRotationMath.QuarterTurn(axis, +1) * rotation;
            rotation = RoomRotationMath.SnapToAxisAligned(rotation);
            transform.SetPositionAndRotation(RoomRotationMath.RootPositionFor(cellCenter, LocalPivot, rotation), rotation);
        }

        /// <summary>A point on the current floor: the interior face the cell gravity points at.</summary>
        public Vector3 FloorPoint
        {
            get
            {
                Vector3 d = LocalDown;
                float half = 0.5f * (Mathf.Abs(d.x) * size.x + Mathf.Abs(d.y) * size.y + Mathf.Abs(d.z) * size.z);
                return PivotWorld + cellGravity * half;
            }
        }

        public bool TryGetDoor(string socketId, out DoorOpening door)
        {
            foreach (DoorOpening d in doors)
            {
                if (d.socketId != socketId) continue;
                door = d;
                return true;
            }
            door = default;
            return false;
        }

        /// <summary>The door as it is in the world right now (category and threshold follow any ROTATE).</summary>
        public DoorFrame GetDoorFrame(string socketId)
        {
            if (!TryGetDoor(socketId, out DoorOpening door))
                throw new ArgumentException($"Room '{roomId}' has no socket '{socketId}'.");
            return new DoorFrame(door.Center, door.socket.rotation, door.width, door.height, wallThickness,
                cellGravity, FloorPoint);
        }

        /// <summary>
        /// True if <paramref name="worldPoint"/> is inside the interior volume (shell frame), grown by
        /// <paramref name="margin"/> on every side.
        /// </summary>
        public bool Contains(Vector3 worldPoint, float margin = 0f)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - LocalPivot;
            Vector3 half = size * 0.5f + Vector3.one * margin;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>True if <paramref name="collider"/> belongs to this shell's static collision.</summary>
        public bool OwnsCollider(Collider collider)
        {
            return collisionRoot != null && collider != null && collider.transform.IsChildOf(collisionRoot);
        }

        internal void ApplyPose(Vector3 position, Quaternion rotation, int turns)
        {
            transform.SetPositionAndRotation(position, rotation);
            quarterTurns = RoomRotationMath.WrapQuarterTurns(turns);
        }

        internal void RaiseRotated() => Rotated?.Invoke(this);
    }
}
