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
        // Ch5 §1.3 room scale. Non-scalable rooms keep the defaults (factor 1), so every answer below is exactly the old one.
        [SerializeField] bool scalable;
        [SerializeField] List<ScaleLevel> scaleLevels = new List<ScaleLevel>();
        [SerializeField] ScaleLevel initialScale = ScaleLevel.One;
        [SerializeField] ScaleLevel currentScale = ScaleLevel.One;
        [SerializeField] float scaleFactor = 1f;

        // Bound at graph Awake before the room's plaques start. Never shared between scenes.
        internal RoomGraphManager GraphOwner { get; set; }
        public string RoomId => roomId;
        /// <summary>
        /// Interior size (x, y, z) along the shell's axes, in world metres: the authored size × <see cref="ScaleFactor"/>
        /// (Ch5 §1.3; exactly the authored size for rooms that do not scale).
        /// </summary>
        public Vector3 Size => scaleFactor == 1f ? size : size * scaleFactor;
        /// <summary>The authored (×1) interior size, in the shell's unscaled local frame.</summary>
        public Vector3 AuthoredSize => size;
        /// <summary>Cube edge for rotatable rooms.</summary>
        public float Edge => size.x;
        /// <summary>Wall / slab thickness in world metres (scales with the room, Ch5 §1.3).</summary>
        public float WallThickness => scaleFactor == 1f ? wallThickness : wallThickness * scaleFactor;
        /// <summary>CellGravity direction (world, unit). Never changes when the shell turns.</summary>
        public Vector3 CellGravity => cellGravity;
        /// <summary>
        /// World position of the cell centre = rotation pivot. Fixed for rooms that do not scale; a scalable room (never
        /// rotatable, O2) scales about its floor centre (the root), so its interior centre is root + up · height/2.
        /// </summary>
        public Vector3 PivotWorld => scaleFactor == 1f ? cellCenter
            : transform.position + transform.rotation * (LocalPivot * scaleFactor);
        /// <summary>The interior centre in the shell's unscaled local frame (authored size).</summary>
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
        /// <summary>
        /// The door openings as they are in the world right now: width and height × <see cref="ScaleFactor"/>
        /// (Ch5 §1.3). Rooms that do not scale return the authored list itself.
        /// </summary>
        public IReadOnlyList<DoorOpening> Doors
        {
            get
            {
                if (scaleFactor == 1f) return doors;
                if (m_WorldDoors == null || m_WorldDoorsFactor != scaleFactor || m_WorldDoors.Count != doors.Count)
                {
                    m_WorldDoors ??= new List<DoorOpening>(doors.Count);
                    m_WorldDoors.Clear();
                    foreach (DoorOpening d in doors)
                        m_WorldDoors.Add(new DoorOpening { socketId = d.socketId, socket = d.socket, width = d.width * scaleFactor, height = d.height * scaleFactor });
                    m_WorldDoorsFactor = scaleFactor;
                }
                return m_WorldDoors;
            }
        }

        List<DoorOpening> m_WorldDoors;
        float m_WorldDoorsFactor;

        /// <summary>Ch5 §1.3: door <paramref name="doorIndex"/> (index into <see cref="Doors"/>) at its current world size.</summary>
        public DoorOpening WorldOpening(int doorIndex) => Doors[doorIndex];

        // ---------------------------------------------------------------- Ch5 §1 room scale

        /// <summary>Ch5 §1: the room lists scale levels (never rotatable, O2).</summary>
        public bool IsScalable => scalable;
        /// <summary>The level the room is at (its last committed / restored level; ×1 for rooms that do not scale).</summary>
        public ScaleLevel CurrentScale => currentScale;
        public ScaleLevel InitialScale => initialScale;
        /// <summary>The factor the shell shows right now (animates between levels while a scale transaction runs).</summary>
        public float ScaleFactor => scaleFactor;
        /// <summary>Allowed levels, smallest first (empty for rooms that do not scale).</summary>
        public IReadOnlyList<ScaleLevel> ScaleLevels => scaleLevels;

        /// <summary>The in-flight scale change, if any (at most one per shell; never together with a rotation).</summary>
        public RoomScaleTransaction ActiveScale { get; internal set; }

        /// <summary>A scale or rotation transaction is open on this shell.</summary>
        public bool IsBusy => (ActiveTransaction != null && ActiveTransaction.IsOpen) || (ActiveScale != null && ActiveScale.IsOpen);

        /// <summary>Ch5: a validated scale change, before anything moves (undo records here).</summary>
        public event Action<RoomShell> ScaleStarting;
        /// <summary>Ch5: a scale transaction committed (never on rejection or rollback).</summary>
        public event Action<RoomShell> ScaleCommitted;
        /// <summary>
        /// Ch5: <see cref="CurrentScale"/> changed for any reason (commit, Reset, Undo, checkpoint load). The graph's size
        /// locks follow it (<see cref="RoomGraphManager"/>).
        /// </summary>
        public event Action<RoomShell> ScaleChanged;
        /// <summary>Ch5 §1.1.5: a scale animation started (true) or ended (false); the room's connections close meanwhile.</summary>
        public event Action<RoomShell, bool> ScalingChanged;

        /// <summary>Shows the shell at <paramref name="factor"/> about its floor centre (the root). Animation only; syncs nothing.</summary>
        internal void ShowScaleFactor(float factor)
        {
            scaleFactor = factor;
            transform.localScale = Vector3.one * factor;
        }

        /// <summary>Puts the shell exactly at <paramref name="level"/>, syncs physics and raises <see cref="ScaleChanged"/>.</summary>
        internal void ApplyScale(ScaleLevel level)
        {
            if (!scalable) return;
            bool changed = currentScale != level || scaleFactor != RoomScaleMath.Factor(level);
            currentScale = level;
            ShowScaleFactor(RoomScaleMath.Factor(level));
            Physics.SyncTransforms();
            if (changed) RaiseScaleChanged();
        }

        /// <summary>
        /// Ch4 §1 / Ch5 checkpoint load: puts a scalable room at a saved level, no animation, physics synced. Refused
        /// (exception) while a transaction is open or for a level the room does not allow.
        /// </summary>
        public void PlaceSavedScale(ScaleLevel level)
        {
            if (!scalable)
            {
                if (level != ScaleLevel.One) throw new FormatException($"Room '{roomId}' does not scale but the saved level is {level}.");
                return;
            }
            if (IsBusy) throw new InvalidOperationException($"Cannot place a shell's scale during a transaction ('{roomId}').");
            if (!scaleLevels.Contains(level)) throw new FormatException($"Room '{roomId}' does not allow scale level {level}.");
            ApplyScale(level);
        }

        internal void RaiseScaleStarting() => ScaleStarting?.Invoke(this);
        internal void RaiseScaleCommitted() => ScaleCommitted?.Invoke(this);
        internal void RaiseScalingChanged(bool scaling) => ScalingChanged?.Invoke(this, scaling);
        void RaiseScaleChanged()
        {
            try { ScaleChanged?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
        }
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
            internal readonly ScaleLevel Scale;
            internal Snapshot(RoomShell room)
            {
                Position = room.transform.position; Rotation = room.transform.rotation; Turns = room.quarterTurns;
                Scale = room.currentScale;
            }
        }

        public Snapshot TakeSnapshot() => new Snapshot(this);

        /// <summary>Undo uses the same exact-pose application as a committed rotation.</summary>
        public void RestoreSnapshot(Snapshot snapshot)
        {
            if (IsBusy)
                throw new InvalidOperationException("Cannot restore a shell during a rotation or scale change.");
            ApplyPose(snapshot.Position, snapshot.Rotation, snapshot.Turns);
            if (scalable) ApplyScale(snapshot.Scale);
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

            scalable = layout.IsScalable;
            scaleLevels = new List<ScaleLevel>();
            initialScale = currentScale = ScaleLevel.One;
            if (scalable)
            {
                scaleLevels.AddRange(layout.scale.Levels);
                scaleLevels.Sort();
                initialScale = currentScale = layout.scale.Initial;
            }
            ShowScaleFactor(RoomScaleMath.Factor(currentScale));
        }

        /// <summary>The pose the level starts in (Reset Puzzle returns here).</summary>
        public int InitialQuarterTurns => axes.Count > 1 ? -1 : initialQuarterTurns;

        /// <summary>
        /// Reset Puzzle (GDD 7.11): snaps the shell straight back to its initial pose, no animation, and syncs physics.
        /// Refused while a rotation transaction is open.
        /// </summary>
        public bool ResetPose()
        {
            if (IsBusy) return false;
            if (axes.Count > 1) PlaceAtPose(InitialPose);
            else PlaceAtQuarterTurns(initialQuarterTurns);
            Physics.SyncTransforms();
            if (scalable) ApplyScale(initialScale); // Ch5 §1.1.9: Reset returns to the initial level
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
                Vector3 extent = Size;
                float half = 0.5f * (Mathf.Abs(d.x) * extent.x + Mathf.Abs(d.y) * extent.y + Mathf.Abs(d.z) * extent.z);
                return PivotWorld + cellGravity * half;
            }
        }

        /// <summary>The door at its current world size (see <see cref="Doors"/>).</summary>
        public bool TryGetDoor(string socketId, out DoorOpening door)
        {
            foreach (DoorOpening d in Doors)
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
            return new DoorFrame(door.Center, door.socket.rotation, door.width, door.height, WallThickness,
                cellGravity, FloorPoint);
        }

        /// <summary>
        /// True if <paramref name="worldPoint"/> is inside the interior volume (shell frame), grown by
        /// <paramref name="margin"/> on every side.
        /// </summary>
        public bool Contains(Vector3 worldPoint, float margin = 0f)
        {
            Vector3 local = InteriorOffset(worldPoint);
            Vector3 half = Size * 0.5f + Vector3.one * margin;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>
        /// <paramref name="worldPoint"/> relative to the interior centre, along the shell's axes, in world metres
        /// (Ch5: the shell's local frame is unscaled, so a scaled room multiplies back by <see cref="ScaleFactor"/>).
        /// Compare with <see cref="Size"/> / 2.
        /// </summary>
        public Vector3 InteriorOffset(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - LocalPivot;
            return scaleFactor == 1f ? local : local * scaleFactor;
        }

        /// <summary>The inverse direction of <see cref="InteriorOffset"/> for a displacement: shell axes (world metres) → world.</summary>
        public Vector3 InteriorVectorToWorld(Vector3 interiorDelta) =>
            transform.TransformVector(scaleFactor == 1f ? interiorDelta : interiorDelta / scaleFactor);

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
