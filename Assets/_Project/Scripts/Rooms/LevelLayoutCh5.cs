using System;
using System.Collections.Generic;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Chapter 5 level data (<c>Ch5_Mechanics_Contract.md</c> §1.2 / §2.2 / §3.2) and its validation. Every field is
    /// optional and defaults to "absent", so levels that do not use it parse, validate and generate exactly as before.
    /// All coordinates of the level-level arrays below are <b>world</b> space (§2.2; the rooms they name never move:
    /// rotatable / scalable rooms are rejected where it matters), like the chapter 3 <c>sun</c>.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>Ch5 §2.2 anamorph figures (doors and bridges that become real when seen from their eye point).</summary>
        public List<FigureLayout> figures = new List<FigureLayout>();
        /// <summary>Ch5 §2.2 / §3.1.7 pits: falling into one puts the player back on its near bank instead of a Reset.</summary>
        public List<PitLayout> pits = new List<PitLayout>();
        /// <summary>Ch5 §3.2 mirrors that reflect the level <see cref="sun"/> onto shadow surfaces.</summary>
        public List<MirrorLayout> mirrors = new List<MirrorLayout>();
        /// <summary>Ch5 §3.2 shadow surfaces: walkable where a caster's shadow (or, rule Light, the light) lies.</summary>
        public List<ShadowSurfaceLayout> shadowSurfaces = new List<ShadowSurfaceLayout>();
        /// <summary>Ch5 §3.2 shadow casters (axis-aligned boxes; boxes the player pushes cast too, at runtime).</summary>
        public List<CasterLayout> casters = new List<CasterLayout>();

        /// <summary>The level uses any chapter 5 data.</summary>
        public bool HasCh5Data
        {
            get
            {
                if (figures?.Count > 0 || pits?.Count > 0 || mirrors?.Count > 0 || shadowSurfaces?.Count > 0 || casters?.Count > 0)
                    return true;
                if (rooms != null)
                    foreach (RoomLayout room in rooms)
                        if (room != null && room.IsScalable) return true;
                return false;
            }
        }

        /// <summary>
        /// The room whose authored interior contains <paramref name="world"/> (fixed rooms win over rotatable ones, as
        /// for the spawn room), or null.
        /// </summary>
        public RoomLayout RoomContaining(Vector3 world)
        {
            if (rooms == null) return null;
            return rooms.Find(r => r != null && !r.IsRotatable && IsInside(r, world))
                   ?? rooms.Find(r => r != null && IsInside(r, world));
        }

        /// <summary>
        /// The room a figure belongs to for zone membership and snapshots: a door figure's socket room, otherwise the
        /// room containing its eye point. Null if none.
        /// </summary>
        public string FigureRoomId(FigureLayout figure)
        {
            if (figure == null) return null;
            if (figure.IsDoor && figure.socket != null)
                foreach (RoomLayout room in rooms)
                    foreach (DoorLayout door in room.doors)
                        if (door.socketId == figure.socket) return room.roomId;
            return RoomContaining(figure.eye)?.roomId;
        }

        void ValidateCh5(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            figures ??= new List<FigureLayout>();
            pits ??= new List<PitLayout>();
            mirrors ??= new List<MirrorLayout>();
            shadowSurfaces ??= new List<ShadowSurfaceLayout>();
            casters ??= new List<CasterLayout>();
            ValidateScalableRooms(sockets);
            ValidatePits();
            ValidateFigures(sockets);
            ValidateMirrors();
            ValidateShadowSurfaces();
        }

        // ---------------------------------------------------------------- §1.2 room scale

        void ValidateScalableRooms(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            foreach (RoomLayout room in rooms)
            {
                if (!room.IsScalable) continue;
                string label = $"Level '{levelId}': scalable room '{room.roomId}'";
                foreach (ConnectionLayout pair in cuts)
                    if (sockets[pair.a].room == room || sockets[pair.b].room == room)
                        throw new FormatException($"{label} cannot be part of a cuts pair ('{pair.a}' <-> '{pair.b}').");

                // ×2 envelope: the largest pose (walls included) never meets another room, a Block or an exterior slab.
                Bounds envelope = ScaledOuterBounds(room, room.scale.MaxFactor);
                foreach (RoomLayout other in rooms)
                {
                    if (other == room) continue;
                    foreach ((Bounds box, string what) in Obstacles(other))
                        if (Intersects(envelope, box))
                            throw new FormatException(
                                $"{label}: its x{room.scale.MaxFactor:0.##} envelope {envelope.min}-{envelope.max} meets {what} {box.min}-{box.max}.");
                }

                // Every door at every level needs the space a leaving player's capsule pokes beyond the wall.
                foreach (DoorLayout door in room.doors)
                    foreach (ScaleLevel level in room.scale.Levels)
                    {
                        float f = RoomScaleMath.Factor(level);
                        Bounds exit = DoorClearanceBox(room, door, f);
                        string partnerRoom = PermanentPartnerRoom(door, sockets);
                        foreach (RoomLayout other in rooms)
                        {
                            if (other == room || other.roomId == partnerRoom) continue;
                            foreach ((Bounds box, string what) in Obstacles(other))
                                if (Intersects(exit, box))
                                    throw new FormatException(
                                        $"{label}: door '{door.socketId}' at {level} has no exit clearance; {what} is in the way.");
                        }
                    }
            }
        }

        /// <summary>How far a leaving player's capsule reaches past the outer wall face (portal_clearance.py: r − t/2 + skin).</summary>
        public const float PlayerClearanceRadius = 0.35f, PlayerClearanceSkin = 0.01f;

        /// <summary>
        /// World box behind a door of <paramref name="room"/> at scale <paramref name="factor"/> that a leaving player's
        /// capsule occupies at the moment it crosses the trigger plane (the opening, scaled, by the reach past the outer face).
        /// </summary>
        public static Bounds DoorClearanceBox(RoomLayout room, DoorLayout door, float factor)
        {
            float t = room.wallThickness * factor;
            Vector3 n = GreyboxRoomSolver.OutwardNormal(door);
            Vector3 centre = RoomScaleMath.Carry(room.position, room.position + GreyboxRoomSolver.OpeningCenter(room, door), factor);
            float depth = Mathf.Max(0f, PlayerClearanceRadius - t * 0.5f) + PlayerClearanceSkin;
            Vector3 up = door.LocalUp;
            Vector3 right = Vector3.Cross(n, up);
            Vector3 size = FaceGeometry.Abs(n) * depth + FaceGeometry.Abs(up) * (door.height * factor)
                           + FaceGeometry.Abs(right) * (door.width * factor);
            return new Bounds(centre + n * (t * 0.5f + depth * 0.5f), size);
        }

        /// <summary><see cref="OuterBounds"/> scaled about the room's floor centre (walls scale too).</summary>
        public static Bounds ScaledOuterBounds(RoomLayout room, float factor) =>
            RoomScaleMath.ScaleBounds(OuterBounds(room), room.position, factor);

        /// <summary>The room of a door's permanent partner (Fixed ↔ Fixed initial link), whose wall the door may abut.</summary>
        string PermanentPartnerRoom(DoorLayout door, Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            foreach (ConnectionLayout c in connections)
            {
                string other = c.a == door.socketId ? c.b : c.b == door.socketId ? c.a : null;
                if (other == null) continue;
                var partner = sockets[other];
                bool fixedA = !door.IsReconfigurable && !door.IsFold && !door.IsCut;
                bool fixedB = !partner.door.IsReconfigurable && !partner.door.IsFold && !partner.door.IsCut;
                return fixedA && fixedB ? partner.room.roomId : null;
            }
            return null;
        }

        /// <summary>What a scalable room must keep clear of: a room's shell (scalable rooms at their largest), an
        /// exterior room's slab and its Blocks.</summary>
        static IEnumerable<(Bounds box, string what)> Obstacles(RoomLayout other)
        {
            if (other.IsExterior)
            {
                yield return (ExteriorSlabBounds(other), $"the slab of exterior room '{other.roomId}'");
                foreach (FixtureLayout fixture in other.fixtures)
                    if (fixture.IsBlock)
                        yield return (new Bounds(other.position + fixture.center, fixture.size),
                            $"block '{fixture.id}' of room '{other.roomId}'");
                yield break;
            }
            yield return (other.IsScalable ? ScaledOuterBounds(other, other.scale.MaxFactor) : OuterBounds(other),
                $"room '{other.roomId}'");
        }

        static Bounds ExteriorSlabBounds(RoomLayout room)
        {
            float t = room.wallThickness;
            Vector3 g = room.GravityAxisDirection;
            Vector3 ag = FaceGeometry.Abs(g);
            Vector3 size = Vector3.Scale(Vector3.one - ag, room.size + Vector3.one * (2f * t)) + ag * t;
            Vector3 centre = room.CellCenter + Vector3.Scale(g, room.size) * 0.5f + g * (t * 0.5f);
            return new Bounds(centre, size);
        }

        static bool Intersects(Bounds a, Bounds b)
        {
            const float tol = RoomOverlapTolerance;
            return a.min.x < b.max.x - tol && b.min.x < a.max.x - tol
                   && a.min.y < b.max.y - tol && b.min.y < a.max.y - tol
                   && a.min.z < b.max.z - tol && b.min.z < a.max.z - tol;
        }

        // ---------------------------------------------------------------- §2.2 figures and pits

        void ValidatePits()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PitLayout pit in pits)
            {
                if (pit == null || string.IsNullOrEmpty(pit.id))
                    throw new FormatException($"Level '{levelId}': a pit is missing 'id'.");
                string label = $"Level '{levelId}': pit '{pit.id}'";
                if (!ids.Add(pit.id)) throw new FormatException($"Level '{levelId}': duplicate pit id '{pit.id}'.");
                RoomLayout room = Room(pit.roomId)
                                  ?? throw new FormatException($"{label} names unknown room '{pit.roomId}'.");
                if (room.IsRotatable || room.IsScalable)
                    throw new FormatException($"{label} is in room '{room.roomId}', which must be neither rotatable nor scalable.");
                if (pit.size.x <= 0f || pit.size.y <= 0f || pit.size.z <= 0f)
                    throw new FormatException($"{label} has non-positive size {pit.size}.");
                if (!IsInside(room, pit.center))
                    throw new FormatException($"{label}: its center {pit.center} must be inside room '{room.roomId}'.");
                if (!IsInside(room, pit.returnTo))
                    throw new FormatException($"{label}: its returnTo {pit.returnTo} must be inside room '{room.roomId}'.");
            }
        }

        void ValidateFigures(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var figureOfSocket = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (FigureLayout figure in figures)
            {
                if (figure == null || string.IsNullOrEmpty(figure.id))
                    throw new FormatException($"Level '{levelId}': a figure is missing 'id'.");
                string label = $"Level '{levelId}': figure '{figure.id}'";
                if (!ids.Add(figure.id)) throw new FormatException($"Level '{levelId}': duplicate figure id '{figure.id}'.");
                if (!figure.IsDoor && !figure.IsBridge)
                    throw new FormatException($"{label} has unknown shape '{figure.shape}' (Door | Bridge).");
                if (figure.posTolerance < AnamorphMath.MinPosTolerance - 1e-4f || figure.posTolerance > AnamorphMath.MaxPosTolerance + 1e-4f)
                    throw new FormatException(
                        $"{label}: posTolerance {figure.posTolerance} must be in [{AnamorphMath.MinPosTolerance}, {AnamorphMath.MaxPosTolerance}].");
                if (figure.angleTolerance < AnamorphMath.MinAngleTolerance - 1e-4f || figure.angleTolerance > AnamorphMath.MaxAngleTolerance + 1e-4f)
                    throw new FormatException(
                        $"{label}: angleTolerance {figure.angleTolerance} must be in [{AnamorphMath.MinAngleTolerance}, {AnamorphMath.MaxAngleTolerance}].");
                if (figure.hold <= 0f || figure.hold > 10f)
                    throw new FormatException($"{label}: hold {figure.hold} must be in (0, 10] seconds.");
                if ((figure.lookAt - figure.eye).magnitude < 0.1f)
                    throw new FormatException($"{label}: lookAt must be at least 0.1 m from eye.");

                // Pose binding: a rotatable room, a pose its allowed axes can reach from its initial pose.
                RoomLayout poseRoom = null;
                RoomPose pose = RoomPose.Identity;
                if (figure.HasPose)
                {
                    poseRoom = Room(figure.pose.roomId)
                               ?? throw new FormatException($"{label}: pose names unknown room '{figure.pose.roomId}'.");
                    if (!poseRoom.IsRotatable)
                        throw new FormatException($"{label}: pose room '{poseRoom.roomId}' is not rotatable.");
                    if (figure.pose.pose < 0 || figure.pose.pose >= RoomPose.All24.Count)
                        throw new FormatException($"{label}: pose {figure.pose.pose} of room '{poseRoom.roomId}' is out of range (0-23).");
                    pose = RoomPose.All24[figure.pose.pose];
                    if (!ReachablePoses(poseRoom).Contains(pose))
                        throw new FormatException(
                            $"{label}: pose {figure.pose.pose} cannot be reached by room '{poseRoom.roomId}' with axes {string.Join(", ", poseRoom.rotation.allowedAxes)}.");
                }

                // Standpoint: the eye is inside a room and its ground point is not in a doorway zone.
                RoomLayout stand = RoomContaining(figure.eye)
                                   ?? throw new FormatException($"{label}: its eye {figure.eye} is not inside any room.");
                RoomPose standPose = stand == poseRoom ? pose : stand.IsRotatable ? stand.rotation.InitialPose : RoomPose.Identity;
                Vector3 down = GravityAxis.Snap(Quaternion.Inverse(standPose.Rotation) * stand.GravityAxisDirection);
                Vector3 ground = GroundPoint(stand, AuthoredLocal(stand, figure.eye, standPose), down);
                foreach (DoorLayout door in stand.doors)
                    if (GreyboxRoomSolver.DoorTriggerZone(stand, door).Contains(ground))
                        throw new FormatException(
                            $"{label}: its standpoint in room '{stand.roomId}' is inside the doorway zone of '{door.socketId}'.");

                // §4: a figure's painted surfaces are never in a scalable room (first version).
                RoomLayout seen = RoomContaining(figure.lookAt);
                foreach (RoomLayout r in new[] { stand, seen, poseRoom })
                    if (r != null && r.IsScalable)
                        throw new FormatException($"{label} involves scalable room '{r.roomId}'; figures and scale do not combine (§4).");

                if (figure.IsDoor)
                {
                    if (string.IsNullOrEmpty(figure.socket) || !sockets.TryGetValue(figure.socket, out var socket))
                        throw new FormatException($"{label}: door figure names unknown socket '{figure.socket}'.");
                    if (!socket.door.concealed)
                        throw new FormatException($"{label}: socket '{figure.socket}' must set \"concealed\": true.");
                    if (socket.room.IsScalable)
                        throw new FormatException($"{label}: socket '{figure.socket}' is in scalable room '{socket.room.roomId}' (§4).");
                    if (figureOfSocket.TryGetValue(figure.socket, out string other))
                        throw new FormatException($"{label}: socket '{figure.socket}' is already revealed by figure '{other}'.");
                    figureOfSocket.Add(figure.socket, figure.id);
                }
                else
                {
                    if (!string.IsNullOrEmpty(figure.socket))
                        throw new FormatException($"{label}: a Bridge figure cannot name a socket.");
                    if ((figure.to - figure.from).magnitude < 0.1f)
                        throw new FormatException($"{label}: bridge 'from' and 'to' must be at least 0.1 m apart.");
                    if (figure.width <= 0f || figure.width > 4f)
                        throw new FormatException($"{label}: bridge width {figure.width} must be in (0, 4].");
                    if (!string.IsNullOrEmpty(figure.pit) && pits.Find(p => p.id == figure.pit) == null)
                        throw new FormatException($"{label} names unknown pit '{figure.pit}'.");
                }
            }

            // Every concealed socket is revealed by exactly one door figure (otherwise it would stay a wall forever).
            foreach (var pair in sockets)
                if (pair.Value.door.concealed && !figureOfSocket.ContainsKey(pair.Key))
                    throw new FormatException($"Level '{levelId}': concealed socket '{pair.Key}' (room '{pair.Value.room.roomId}') has no door figure.");
        }

        /// <summary>The poses a rotatable room can reach from its initial pose with its allowed axes.</summary>
        static HashSet<RoomPose> ReachablePoses(RoomLayout room)
        {
            var seen = new HashSet<RoomPose> { room.rotation.InitialPose };
            var todo = new Stack<RoomPose>(seen);
            IReadOnlyList<RotationAxis> axes = room.rotation.Axes;
            while (todo.Count > 0)
            {
                RoomPose p = todo.Pop();
                foreach (RotationAxis axis in axes)
                    foreach (int direction in new[] { 1, -1 })
                    {
                        RoomPose q = p.Turn(axis, direction);
                        if (seen.Add(q)) todo.Push(q);
                    }
            }
            return seen;
        }

        /// <summary>A world point as room-local (floor-centre origin) coordinates of the shell in <paramref name="pose"/>.</summary>
        static Vector3 AuthoredLocal(RoomLayout room, Vector3 world, RoomPose pose) =>
            room.LocalPivot + Quaternion.Inverse(pose.Rotation) * (world - room.CellCenter);

        /// <summary>Projects a room-local point along <paramref name="down"/> (an axis) onto that interior face.</summary>
        static Vector3 GroundPoint(RoomLayout room, Vector3 local, Vector3 down)
        {
            Vector3 c = local - room.LocalPivot;
            Vector3 a = FaceGeometry.Abs(down);
            float half = Vector3.Dot(a, room.size) * 0.5f;
            Vector3 onFace = c - Vector3.Scale(a, c) + down * half;
            return room.LocalPivot + onFace;
        }

        // ---------------------------------------------------------------- §3.2 mirrors, shadow surfaces, casters

        void ValidateMirrors()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var crankIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (MirrorLayout mirror in mirrors)
            {
                if (mirror == null || string.IsNullOrEmpty(mirror.id))
                    throw new FormatException($"Level '{levelId}': a mirror is missing 'id'.");
                string label = $"Level '{levelId}': mirror '{mirror.id}'";
                if (!ids.Add(mirror.id)) throw new FormatException($"Level '{levelId}': duplicate mirror id '{mirror.id}'.");
                RoomLayout room = Room(mirror.roomId) ?? throw new FormatException($"{label} names unknown room '{mirror.roomId}'.");
                if (room.IsRotatable || room.IsScalable)
                    throw new FormatException($"{label} is in room '{room.roomId}', which must be neither rotatable nor scalable.");
                if (!IsInside(room, mirror.position))
                    throw new FormatException($"{label}: its position {mirror.position} must be inside room '{room.roomId}'.");
                if (mirror.tilt <= 0f || mirror.tilt >= 90f)
                    throw new FormatException($"{label}: tilt {mirror.tilt} must be in (0, 90) degrees.");
                mirror.yawSteps ??= new List<float>();
                mirror.yawRange ??= new List<float>();
                if (mirror.IsContinuous)
                {
                    // Python check_ch5.py has the same rules and messages.
                    if (mirror.yawSteps.Count > 0)
                        throw new FormatException($"{label} has both yawRange and yawSteps; use one.");
                    if (mirror.yawRange.Count != 2)
                        throw new FormatException($"{label}: yawRange must be [min, max].");
                    float lo = mirror.YawMin, hi = mirror.YawMax;
                    if (!(lo < hi))
                        throw new FormatException($"{label}: yawRange [{F(lo)}, {F(hi)}] needs min < max.");
                    float span = mirror.wideRange ? 360f : 180f; // amendment §2 (user, 2026-11-24): <= 180 unless wideRange
                    if (hi - lo > span + 1e-4f)
                        throw new FormatException($"{label}: yawRange [{F(lo)}, {F(hi)}] spans more than {F(span)} degrees"
                                                  + (mirror.wideRange ? "." : " (set wideRange for up to 360)."));
                    if (mirror.initialYaw < lo - 1e-4f || mirror.initialYaw > hi + 1e-4f)
                        throw new FormatException($"{label}: initialYaw {F(mirror.initialYaw)} is outside yawRange [{F(lo)}, {F(hi)}].");
                }
                else
                {
                    if (mirror.initialYaw != 0f)
                        throw new FormatException($"{label}: initialYaw needs yawRange.");
                    if (mirror.wideRange)
                        throw new FormatException($"{label}: wideRange needs yawRange.");
                    if (mirror.yawSteps.Count < 2)
                        throw new FormatException($"{label} needs at least two yawSteps (or a yawRange).");
                    for (int i = 0; i < mirror.yawSteps.Count; i++)
                        for (int j = i + 1; j < mirror.yawSteps.Count; j++)
                            if (Mathf.Abs(mirror.yawSteps[i] - mirror.yawSteps[j]) < 1e-3f)
                                throw new FormatException($"{label} lists yaw step {mirror.yawSteps[i]} twice.");
                    if (mirror.initial < 0 || mirror.initial >= mirror.yawSteps.Count)
                        throw new FormatException($"{label}: initial step {mirror.initial} is out of range (0-{mirror.yawSteps.Count - 1}).");
                }
                mirror.cranks ??= new List<CrankLayout>();
                if (mirror.cranks.Count == 0)
                    throw new FormatException($"{label} needs at least one crank.");
                foreach (CrankLayout crank in mirror.cranks)
                {
                    if (crank == null || string.IsNullOrEmpty(crank.id))
                        throw new FormatException($"{label} has a crank without 'id'.");
                    if (!crankIds.Add(crank.id))
                        throw new FormatException($"{label}: duplicate crank id '{crank.id}'.");
                    if (RoomContaining(crank.position) == null)
                        throw new FormatException($"{label}: crank '{crank.id}' at {crank.position} is not inside any room.");
                }
            }
        }

        void ValidateShadowSurfaces()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var surfaceRooms = new HashSet<string>(StringComparer.Ordinal);
            foreach (ShadowSurfaceLayout surface in shadowSurfaces)
            {
                if (surface == null || string.IsNullOrEmpty(surface.id))
                    throw new FormatException($"Level '{levelId}': a shadow surface is missing 'id'.");
                string label = $"Level '{levelId}': shadow surface '{surface.id}'";
                if (!ids.Add(surface.id)) throw new FormatException($"Level '{levelId}': duplicate shadow surface id '{surface.id}'.");
                RoomLayout room = Room(surface.roomId) ?? throw new FormatException($"{label} names unknown room '{surface.roomId}'.");
                if (room.IsRotatable || room.IsScalable)
                    throw new FormatException($"{label} is in room '{room.roomId}', which must be neither rotatable nor scalable (§3.2).");
                if (!surface.IsShadowRule && !surface.IsLightRule)
                    throw new FormatException($"{label} has unknown rule '{surface.rule}' (Shadow | Light).");
                AreaLayout a = surface.area ?? new AreaLayout();
                if (a.xMax <= a.xMin || a.zMax <= a.zMin)
                    throw new FormatException($"{label}: area must be non-empty (xMin < xMax, zMin < zMax).");
                foreach (float v in new[] { a.xMin, a.xMax, a.zMin, a.zMax })
                    if (Mathf.Abs(v / ShadowBridgeMath.CellSize - Mathf.Round(v / ShadowBridgeMath.CellSize)) > 1e-3f)
                        throw new FormatException($"{label}: area edge {v} is not on the {ShadowBridgeMath.CellSize} m grid.");
                float localY = surface.y - room.position.y;
                if (localY <= 0f || localY >= room.size.y)
                    throw new FormatException($"{label}: y {surface.y} must be strictly between the floor and the top of room '{room.roomId}'.");
                Vector3 h = room.size * 0.5f;
                const float eps = 1e-3f;
                if (a.xMin < room.position.x - h.x - eps || a.xMax > room.position.x + h.x + eps
                    || a.zMin < room.position.z - h.z - eps || a.zMax > room.position.z + h.z + eps)
                    throw new FormatException($"{label}: area must lie inside room '{room.roomId}'.");
                if (!string.IsNullOrEmpty(surface.pitReturn))
                {
                    PitLayout pit = pits.Find(p => p.id == surface.pitReturn)
                                    ?? throw new FormatException($"{label}: pitReturn names unknown pit '{surface.pitReturn}'.");
                    if (pit.roomId != room.roomId)
                        throw new FormatException($"{label}: pit '{pit.id}' is in room '{pit.roomId}', not '{room.roomId}'.");
                }
                MirrorLayout mirror = MirrorOf(surface)
                                      ?? throw new FormatException(string.IsNullOrEmpty(surface.mirror)
                                          ? $"{label}: room '{room.roomId}' must hold exactly one mirror, or the surface must name one ('mirror')."
                                          : $"{label} names unknown mirror '{surface.mirror}'.");
                List<float> yaws = mirror.YawSamples();
                for (int k = 0; k < yaws.Count; k++)
                    if (LightAt(mirror, yaws[k]).y > -0.2f)
                        throw new FormatException(
                            $"{label}: mirror '{mirror.id}' {(mirror.IsContinuous ? "yaw " + F(yaws[k]) : "step " + k)} sends the sun (nearly) flat or upward; the light must fall onto the surface.");
                surfaceRooms.Add(room.roomId);
                WarnUnlitSteps(surface, mirror);
            }

            var casterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (CasterLayout caster in casters)
            {
                if (caster == null || string.IsNullOrEmpty(caster.id))
                    throw new FormatException($"Level '{levelId}': a caster is missing 'id'.");
                string label = $"Level '{levelId}': caster '{caster.id}'";
                if (!casterIds.Add(caster.id)) throw new FormatException($"Level '{levelId}': duplicate caster id '{caster.id}'.");
                RoomLayout room = Room(caster.roomId) ?? throw new FormatException($"{label} names unknown room '{caster.roomId}'.");
                if (!surfaceRooms.Contains(room.roomId))
                    throw new FormatException($"{label} is in room '{room.roomId}', which has no shadow surface.");
                if (caster.size.x <= 0f || caster.size.y <= 0f || caster.size.z <= 0f)
                    throw new FormatException($"{label} has non-positive size {caster.size}.");
                Vector3 lo = caster.center - caster.size * 0.5f - room.position, hi = caster.center + caster.size * 0.5f - room.position;
                Vector3 h = room.size * 0.5f;
                const float eps = 1e-3f;
                if (lo.x < -h.x - eps || hi.x > h.x + eps || lo.z < -h.z - eps || hi.z > h.z + eps || lo.y < -eps || hi.y > room.size.y + eps)
                    throw new FormatException($"{label} must be entirely inside room '{room.roomId}'.");
            }
        }

        /// <summary>§3.2: the mirror a surface uses: its <c>mirror</c> field, or the only mirror in its room. Null if neither.</summary>
        public MirrorLayout MirrorOf(ShadowSurfaceLayout surface)
        {
            if (surface == null || mirrors == null) return null;
            if (!string.IsNullOrEmpty(surface.mirror)) return mirrors.Find(m => m != null && m.id == surface.mirror);
            MirrorLayout only = null;
            foreach (MirrorLayout m in mirrors)
            {
                if (m == null || m.roomId != surface.roomId) continue;
                if (only != null) return null;
                only = m;
            }
            return only;
        }

        /// <summary>§3.2: the light falling on a surface at mirror <paramref name="step"/> (the <see cref="sun"/> reflected).</summary>
        public Vector3 LightOf(MirrorLayout mirror, int step) => LightAt(mirror, mirror.yawSteps[step]);

        /// <summary>The light falling on a surface with the mirror normal at <paramref name="yaw"/> degrees.</summary>
        public Vector3 LightAt(MirrorLayout mirror, float yaw)
        {
            Vector3 s = sun != null && sun.direction.sqrMagnitude > 0f ? sun.direction : Vector3.down;
            return ShadowBridgeMath.StepLight(s, mirror.tilt, yaw);
        }

        /// <summary>float.ToString() as check_ch5.fnum prints it (shortest round-trip, invariant culture).</summary>
        static string F(float v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The surface's grid (all chasm) in world x / z.</summary>
        public static ShadowGrid GridOf(ShadowSurfaceLayout surface) =>
            new ShadowGrid(surface.area.xMin, surface.area.zMin, surface.area.xMax, surface.area.zMax);

        /// <summary>Shadow polygons of the authored casters of the surface's room at mirror <paramref name="step"/>.</summary>
        public List<Vector2[]> CasterShadows(ShadowSurfaceLayout surface, int step) =>
            CasterShadowsAt(surface, MirrorOf(surface).yawSteps[step]);

        /// <summary>Shadow polygons of the authored casters of the surface's room with the mirror at <paramref name="yaw"/>.</summary>
        public List<Vector2[]> CasterShadowsAt(ShadowSurfaceLayout surface, float yaw)
        {
            MirrorLayout mirror = MirrorOf(surface);
            Vector3 light = LightAt(mirror, yaw);
            var shadows = new List<Vector2[]>();
            foreach (CasterLayout caster in casters)
                if (caster.roomId == surface.roomId)
                    shadows.Add(ShadowBridgeMath.ShadowPolygon(new Vector2(caster.center.x, caster.center.z),
                        new Vector2(caster.size.x, caster.size.z) * 0.5f, caster.center.y - caster.size.y * 0.5f,
                        caster.center.y + caster.size.y * 0.5f, light, surface.y));
            return shadows;
        }

        /// <summary>§3.2 warning (Editor only): a mirror step in which no light at all reaches the surface is pointless.</summary>
        void WarnUnlitSteps(ShadowSurfaceLayout surface, MirrorLayout mirror)
        {
#if UNITY_EDITOR
            ShadowGrid grid = GridOf(surface);
            if (mirror.IsContinuous)
            {
                // a warning only: every 4th sample (1 degree) and the far end keep a level load cheap
                var unlit = new List<float>();
                List<float> yaws = mirror.YawSamples();
                for (int k = 0; k < yaws.Count; k++)
                    if ((k % 4 == 0 || k == yaws.Count - 1) && !ShadowBridgeMath.AnyLitCell(grid, CasterShadowsAt(surface, yaws[k])))
                        unlit.Add(yaws[k]);
                if (unlit.Count > 0)
                    Debug.LogWarning($"Level '{levelId}': shadow surface '{surface.id}': mirror '{mirror.id}' lets no light onto it " +
                                     $"at {unlit.Count} sampled yaws ({F(unlit[0])} .. {F(unlit[unlit.Count - 1])}).");
                return;
            }
            for (int step = 0; step < mirror.yawSteps.Count; step++)
                if (!ShadowBridgeMath.AnyLitCell(grid, CasterShadows(surface, step)))
                    Debug.LogWarning($"Level '{levelId}': shadow surface '{surface.id}': mirror '{mirror.id}' step {step} lets no light onto it.");
#endif
        }
    }

    /// <summary>Ch5 §1.2 room-level <c>"scale": { "levels": ["Half", "One", "Double"], "initial": "One" }</c>.</summary>
    [Serializable]
    public class RoomScaleLayout
    {
        /// <summary>Allowed levels (<c>Half | One | Double</c>), at least two, no repeats. Empty = the room does not scale.</summary>
        public List<string> levels = new List<string>();
        /// <summary>Starting level; must be one of <see cref="levels"/>.</summary>
        public string initial = nameof(ScaleLevel.One);

        /// <summary>
        /// The room scales. JsonUtility turns a missing <c>scale</c> into an all-default instance (never null), so presence
        /// is "levels listed", not "not null".
        /// </summary>
        public bool IsPresent => levels != null && levels.Count > 0;

        /// <summary>Parsed <see cref="levels"/> in JSON order (validated by <see cref="RoomLayout.Validate"/>).</summary>
        public List<ScaleLevel> Levels
        {
            get
            {
                var list = new List<ScaleLevel>();
                if (levels != null)
                    foreach (string name in levels)
                        list.Add(RoomScaleMath.TryParse(name, out ScaleLevel level)
                            ? level : throw new FormatException($"Unknown scale level '{name}' (Half | One | Double)."));
                return list;
            }
        }

        public ScaleLevel Initial => RoomScaleMath.TryParse(string.IsNullOrEmpty(initial) ? nameof(ScaleLevel.One) : initial, out ScaleLevel level)
            ? level : throw new FormatException($"Unknown scale level '{initial}' (Half | One | Double).");

        public float MaxFactor
        {
            get
            {
                float max = 1f;
                foreach (ScaleLevel level in Levels) max = Mathf.Max(max, RoomScaleMath.Factor(level));
                return max;
            }
        }

        public float MinFactor
        {
            get
            {
                float min = 1f;
                foreach (ScaleLevel level in Levels) min = Mathf.Min(min, RoomScaleMath.Factor(level));
                return min;
            }
        }

        internal void Validate(RoomLayout room)
        {
            if (!IsPresent)
            {
                if (!string.IsNullOrEmpty(initial) && !string.Equals(initial, nameof(ScaleLevel.One), StringComparison.OrdinalIgnoreCase))
                    throw new FormatException($"Room '{room.roomId}': scale.initial '{initial}' needs scale.levels.");
                return;
            }
            List<ScaleLevel> parsed;
            try { parsed = Levels; }
            catch (FormatException e) { throw new FormatException($"Room '{room.roomId}': scale: {e.Message}"); }
            if (parsed.Count < 2)
                throw new FormatException($"Room '{room.roomId}': scale.levels needs at least two levels.");
            if (new HashSet<ScaleLevel>(parsed).Count != parsed.Count)
                throw new FormatException($"Room '{room.roomId}': scale.levels lists a level twice.");
            ScaleLevel start;
            try { start = Initial; }
            catch (FormatException e) { throw new FormatException($"Room '{room.roomId}': scale.initial: {e.Message}"); }
            if (!parsed.Contains(start))
                throw new FormatException($"Room '{room.roomId}': scale.initial '{start}' is not one of scale.levels.");
            if (room.IsRotatable)
                throw new FormatException($"Room '{room.roomId}': a scalable room cannot have rotation (O2).");
            if (room.IsExterior)
                throw new FormatException($"Room '{room.roomId}': an exterior room cannot scale.");
            if (room.windows != null && room.windows.Count > 0)
                throw new FormatException($"Room '{room.roomId}': a scalable room cannot have windows.");
            foreach (DoorLayout door in room.doors)
                if (door.IsCut)
                    throw new FormatException($"Room '{room.roomId}': a scalable room cannot have Cut socket '{door.socketId}'.");
        }
    }

    /// <summary>
    /// Ch5 §2.2 anamorph figure. World space. <c>shape</c> "Door" reveals a concealed <see cref="socket"/>; "Bridge" makes a
    /// walkable plank from <see cref="from"/> to <see cref="to"/>.
    /// </summary>
    [Serializable]
    public class FigureLayout
    {
        public const string DoorShape = "Door", BridgeShape = "Bridge";

        public string id;
        public string shape;
        /// <summary>Door figures: the concealed socket it reveals.</summary>
        public string socket;
        /// <summary>The authored eye (camera) position, world.</summary>
        public Vector3 eye;
        /// <summary>A world point the authored view looks at (view direction = lookAt − eye).</summary>
        public Vector3 lookAt;
        public float posTolerance = AnamorphMath.DefaultPosTolerance;
        public float angleTolerance = AnamorphMath.DefaultAngleTolerance;
        public float hold = AnamorphMath.DefaultHold;
        /// <summary>Optional room pose the figure only assembles in. Absent = <c>pose.roomId</c> empty.</summary>
        public FigurePoseLayout pose = new FigurePoseLayout();
        /// <summary>O3 "only while aligned" material: disappears 2.5 s after leaving the tolerance. Default false = permanent.</summary>
        public bool timed;
        /// <summary>Bridge figures: top centre line ends, world.</summary>
        public Vector3 from;
        public Vector3 to;
        public float width = 1.6f;
        /// <summary>Bridge figures, optional: the pit below (falling in returns the player to its near bank).</summary>
        public string pit;

        public bool IsDoor => string.Equals(shape, DoorShape, StringComparison.OrdinalIgnoreCase);
        public bool IsBridge => string.Equals(shape, BridgeShape, StringComparison.OrdinalIgnoreCase);
        public bool HasPose => pose != null && !string.IsNullOrEmpty(pose.roomId);
        public Vector3 ViewDirection => (lookAt - eye).normalized;
    }

    /// <summary>Ch5 §2.1.5: <c>"pose": { "roomId": "Room_R", "pose": 6 }</c>, a <see cref="RoomPose.Index"/> (0–23).</summary>
    [Serializable]
    public class FigurePoseLayout
    {
        public string roomId;
        public int pose;
    }

    /// <summary>Ch5 §2.2 pit, world space: <see cref="center"/> is the bottom centre of the fall volume.</summary>
    [Serializable]
    public class PitLayout
    {
        public string id;
        public string roomId;
        public Vector3 center;
        public Vector3 size;
        /// <summary>Where a player who falls in is put back (feet), world.</summary>
        public Vector3 returnTo;
    }

    /// <summary>
    /// Ch5 §3.2 mirror, world space. Continuous (Ch5_Mirror_Continuous_Amendment, 2026-11-24): <see cref="yawRange"/>
    /// [min, max] + <see cref="initialYaw"/>; holding a crank turns it anywhere inside the range. Transitional: a mirror
    /// with <see cref="yawSteps"/> instead still turns one step per crank interaction (cyclic).
    /// </summary>
    [Serializable]
    public class MirrorLayout
    {
        /// <summary>Continuous mirrors: the validation and the stuck map sample the range this finely (degrees).</summary>
        public const float YawSample = 0.25f;

        public string id;
        public string roomId;
        public Vector3 position;
        /// <summary>Elevation of the mirror normal above horizontal, degrees.</summary>
        public float tilt = 25f;
        /// <summary>Yaw of the normal per step, degrees (0 = facing +Z).</summary>
        public List<float> yawSteps = new List<float>();
        /// <summary>Starting step index.</summary>
        public int initial;
        /// <summary>Continuous: [min, max] yaw of the normal, degrees (min &lt; max, span ≤ 180, ≤ 360 with <see cref="wideRange"/>). Empty = a stepped mirror.</summary>
        public List<float> yawRange = new List<float>();
        /// <summary>Continuous: starting yaw, inside <see cref="yawRange"/> (a missing value reads as 0).</summary>
        public float initialYaw;
        /// <summary>Continuous: allow a span up to 360° instead of 180° (still with stops at both ends; zone H only).</summary>
        public bool wideRange;
        public List<CrankLayout> cranks = new List<CrankLayout>();

        public bool IsContinuous => yawRange != null && yawRange.Count > 0;
        public float YawMin => IsContinuous ? yawRange[0] : 0f;
        public float YawMax => IsContinuous && yawRange.Count > 1 ? yawRange[1] : 0f;
        /// <summary>The yaw the mirror starts at (continuous: <see cref="initialYaw"/>; stepped: its initial step's yaw).</summary>
        public float StartYaw => IsContinuous ? initialYaw : yawSteps[initial];

        /// <summary>Every yaw the checks look at: the steps, or the range every <see cref="YawSample"/>° (both ends included).</summary>
        public List<float> YawSamples()
        {
            if (!IsContinuous) return new List<float>(yawSteps);
            var samples = new List<float>();
            float lo = YawMin, hi = YawMax;
            int n = Mathf.FloorToInt((hi - lo) / YawSample + 1e-4f);
            for (int k = 0; k <= n; k++) samples.Add(lo + k * YawSample);
            if (hi - samples[samples.Count - 1] > 1e-4f) samples.Add(hi);
            return samples;
        }

        /// <summary>Clamps a yaw into the range (continuous mirrors).</summary>
        public float ClampYaw(float yaw) => IsContinuous ? Mathf.Clamp(yaw, YawMin, YawMax) : yaw;

        /// <summary>Stepped mirrors: the step whose yaw is nearest (old checkpoints, Undo points).</summary>
        public int NearestStep(float yaw)
        {
            int best = 0;
            for (int k = 1; k < yawSteps.Count; k++)
                if (Mathf.Abs(Mathf.DeltaAngle(yawSteps[k], yaw)) < Mathf.Abs(Mathf.DeltaAngle(yawSteps[best], yaw))) best = k;
            return best;
        }
    }

    [Serializable]
    public class CrankLayout
    {
        public string id;
        public Vector3 position;
    }

    /// <summary>Ch5 §3.2 shadow surface: a horizontal plane at world <see cref="y"/> over <see cref="area"/> (world x / z).</summary>
    [Serializable]
    public class ShadowSurfaceLayout
    {
        public const string ShadowRule = "Shadow", LightRule = "Light";

        public string id;
        public string roomId;
        /// <summary>"Shadow" (default: shadow is floor) or "Light" (the second material, O4).</summary>
        public string rule = ShadowRule;
        public float y;
        public AreaLayout area = new AreaLayout();
        /// <summary>Optional pit (same room) whose returnTo is the fallback landing spot.</summary>
        public string pitReturn;
        /// <summary>Optional mirror id; default = the only mirror in the room.</summary>
        public string mirror;

        public bool IsShadowRule => string.IsNullOrEmpty(rule) || string.Equals(rule, ShadowRule, StringComparison.OrdinalIgnoreCase);
        public bool IsLightRule => string.Equals(rule, LightRule, StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public class AreaLayout
    {
        public float xMin, xMax, zMin, zMax;
    }

    /// <summary>Ch5 §3.2 shadow caster: an axis-aligned box, world <see cref="center"/> (box centre) and <see cref="size"/>.</summary>
    [Serializable]
    public class CasterLayout
    {
        public string id;
        public string roomId;
        public Vector3 center;
        public Vector3 size;
    }
}
