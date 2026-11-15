using System;
using System.Collections.Generic;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    [Serializable]
    public struct RoomAperture
    {
        public string Id;
        public Vector3 LocalCenter, LocalOutwardNormal;
        public float Size;
    }

    [Serializable]
    public struct RoomSensor
    {
        public string Id;
        public Vector3 LocalCenter, LocalNormal;
        public List<string> Powers;
    }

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
        [SerializeField] List<RotationAxis> axes = new List<RotationAxis>();
        [SerializeField] int poseIndex;
        [SerializeField] int initialPoseIndex;
        [SerializeField] float safetyMargin = RoomRotationMath.DefaultSafetyMargin;
        [SerializeField] int quarterTurns;
        [SerializeField] int initialQuarterTurns;
        [SerializeField] Transform collisionRoot;
        [SerializeField] List<DoorOpening> doors = new List<DoorOpening>();
        [SerializeField] List<RoomFixture> fixtures = new List<RoomFixture>();
        [SerializeField] List<RoomAperture> apertures = new List<RoomAperture>();
        [SerializeField] List<RoomSensor> sensors = new List<RoomSensor>();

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
        public IReadOnlyList<RotationAxis> Axes => axes;
        public RoomPose Pose => RoomPose.All24[poseIndex];
        public RoomPose InitialPose => RoomPose.All24[initialPoseIndex];
        public Vector3 AxisWorld => RoomRotationMath.AxisVector(axis);
        public float SafetyMargin => safetyMargin;
        /// <summary>Single axis: legacy net +90° turns, 0..3. Dual axis: -1; use <see cref="Pose"/>.</summary>
        public int QuarterTurns => axes.Count > 1 ? -1 : quarterTurns;
        public Transform CollisionRoot => collisionRoot;
        public IReadOnlyList<DoorOpening> Doors => doors;
        /// <summary>SYS-13 fixtures fixed to this shell (Block and Tray), filled by GreyboxRoomBuilder.</summary>
        public IReadOnlyList<RoomFixture> Fixtures => fixtures;
        public IReadOnlyList<RoomAperture> Apertures => apertures;
        public IReadOnlyList<RoomSensor> Sensors => sensors;

        /// <summary>The room-local "down" right now: Q_room⁻¹ · G_cell (§1.2). This is what ROTATE changes.</summary>
        public Vector3 LocalDown => RoomRotationMath.LocalDown(transform.rotation, cellGravity);

        /// <summary>The in-flight rotation, if any. A shell runs at most one transaction at a time.</summary>
        public RoomRotationTransaction ActiveTransaction { get; internal set; }

        /// <summary>Raised after a rotation commits (never on rejection or rollback).</summary>
        public event Action<RoomShell> Rotated;

        /// <summary>Validated rotation, before either the shell or its passengers change state.</summary>
        public event Action<RoomShell> RotationStarting;

        public readonly struct Snapshot
        {
            internal readonly Vector3 Position;
            internal readonly Quaternion Rotation;
            internal readonly int Turns;
            internal Snapshot(RoomShell room)
            {
                Position = room.transform.position; Rotation = room.transform.rotation; Turns = room.quarterTurns;
            }
        }

        public Snapshot TakeSnapshot() => new Snapshot(this);

        /// <summary>Undo uses the same exact-pose application as a committed rotation.</summary>
        public void RestoreSnapshot(Snapshot snapshot)
        {
            if (ActiveTransaction != null && ActiveTransaction.IsOpen)
                throw new InvalidOperationException("Cannot restore a shell during a rotation.");
            ApplyPose(snapshot.Position, snapshot.Rotation, snapshot.Turns);
        }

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
            axes = rotatable ? new List<RotationAxis>(layout.rotation.Axes) : new List<RotationAxis>();
            if (rotatable)
            {
                axis = layout.rotation.Axis;
                safetyMargin = layout.rotation.safetyMargin;
            }
            collisionRoot = collision;
            doors = openings;
            fixtures = fixtureList ?? new List<RoomFixture>();
            apertures.Clear();
            foreach (ApertureLayout aperture in layout.apertures)
                apertures.Add(new RoomAperture { Id = aperture.id, LocalCenter = GreyboxRoomSolver.ApertureCenter(layout, aperture),
                    LocalOutwardNormal = FaceGeometry.Normal(aperture.Side), Size = aperture.size });
            sensors.Clear();
            foreach (FixtureLayout sensor in layout.fixtures)
                if (sensor.IsSensor) sensors.Add(new RoomSensor { Id = sensor.id, LocalCenter = sensor.center,
                    LocalNormal = -FaceGeometry.Normal(sensor.FaceSide), Powers = new List<string>(sensor.powers) });

            initialQuarterTurns = rotatable ? RoomRotationMath.WrapQuarterTurns(layout.rotation.initialQuarterTurns) : 0;
            RoomPose initial = rotatable ? layout.rotation.InitialPose : RoomPose.Identity;
            initialPoseIndex = initial.Index;
            if (axes.Count == 1 && layout.rotation.initialTurns != null && layout.rotation.initialTurns.Count > 0)
            {
                initialQuarterTurns = 0;
                foreach (string turn in layout.rotation.initialTurns)
                    initialQuarterTurns += turn[1] == '+' ? 1 : -1;
                initialQuarterTurns = RoomRotationMath.WrapQuarterTurns(initialQuarterTurns);
            }
            if (axes.Count > 1) PlaceAtPose(initial);
            else PlaceAtQuarterTurns(initialQuarterTurns);
        }

        /// <summary>The pose the level starts in (Reset Puzzle returns here).</summary>
        public int InitialQuarterTurns => axes.Count > 1 ? -1 : initialQuarterTurns;

        /// <summary>
        /// Reset Puzzle (GDD 7.11): snaps the shell straight back to its initial pose, no animation, and syncs physics.
        /// Refused while a rotation transaction is open.
        /// </summary>
        public bool ResetPose()
        {
            if (ActiveTransaction != null && ActiveTransaction.IsOpen) return false;
            if (axes.Count > 1) PlaceAtPose(InitialPose);
            else PlaceAtQuarterTurns(initialQuarterTurns);
            Physics.SyncTransforms();
            return true;
        }

        /// <summary>
        /// Ch4 §1 checkpoint load: snaps the shell to a saved pose, no animation, and syncs physics. Dual-axis rooms use
        /// <paramref name="poseIndex"/> (<see cref="RoomPose.Index"/>, 0–23); single-axis rooms use
        /// <paramref name="quarterTurns"/>. Refused (exception) while a rotation is open or for an out-of-range pose.
        /// </summary>
        public void PlaceSavedPose(int poseIndex, int quarterTurns)
        {
            if (ActiveTransaction != null && ActiveTransaction.IsOpen)
                throw new InvalidOperationException("Cannot place a shell during a rotation.");
            if (!rotatable)
            {
                if (poseIndex != RoomPose.Identity.Index)
                    throw new FormatException($"Room '{roomId}' is not rotatable but the saved pose is {poseIndex}.");
                return;
            }
            if (axes.Count > 1)
            {
                if (poseIndex < 0 || poseIndex >= RoomPose.All24.Count)
                    throw new FormatException($"Room '{roomId}': saved pose {poseIndex} is out of range.");
                PlaceAtPose(RoomPose.All24[poseIndex]);
            }
            else PlaceAtQuarterTurns(quarterTurns);
            Physics.SyncTransforms();
        }

        void PlaceAtQuarterTurns(int turns)
        {
            quarterTurns = RoomRotationMath.WrapQuarterTurns(turns);
            Quaternion rotation = Quaternion.identity;
            for (int i = 0; i < quarterTurns; i++)
                rotation = RoomRotationMath.QuarterTurn(axis, +1) * rotation;
            rotation = RoomRotationMath.SnapToAxisAligned(rotation);
            transform.SetPositionAndRotation(RoomRotationMath.RootPositionFor(cellCenter, LocalPivot, rotation), rotation);
            poseIndex = RoomPose.FromRotation(rotation).Index;
        }

        void PlaceAtPose(RoomPose pose)
        {
            poseIndex = pose.Index;
            transform.SetPositionAndRotation(RoomRotationMath.RootPositionFor(cellCenter, LocalPivot, pose.Rotation), pose.Rotation);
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
            poseIndex = RoomPose.FromRotation(rotation).Index;
        }

        internal void RaiseRotated() => Rotated?.Invoke(this);
        internal void RaiseRotationStarting() => RotationStarting?.Invoke(this);
    }
}
