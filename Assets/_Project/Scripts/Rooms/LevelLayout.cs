using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    // Serializable level description loaded from Assets/_Project/Data/Levels/*.json via JsonUtility.
    // Field names are the JSON keys; keep them camelCase and stable.

    [Serializable]
    public partial class LevelLayout
    {
        public string levelId;
        public SpawnPoint playerSpawn = new SpawnPoint();
        public List<RoomLayout> rooms = new List<RoomLayout>();
        public List<InteractableLayout> interactables = new List<InteractableLayout>();
        /// <summary>Initial DoorConnections (GDD 7.6). Sockets not listed start sealed.</summary>
        public List<ConnectionLayout> connections = new List<ConnectionLayout>();
        /// <summary>Completion trigger (GDD 3.7: the puzzle checks the goal state, not the steps). Optional.</summary>
        public GoalLayout goal = new GoalLayout();
        /// <summary>Flat greybox signs (environment cues, GDD 4.2).</summary>
        public List<SignLayout> signs = new List<SignLayout>();
        /// <summary>
        /// SYS-02: which verbs this level allows. Missing = all enabled (existing levels unchanged). Disabled verbs
        /// show a lock icon when pressed.
        /// </summary>
        public LevelAbilities abilities = new LevelAbilities();
        /// <summary>SYS-02 first-time HUD hints. Empty / missing = <see cref="LevelHint.Defaults"/>.</summary>
        public List<LevelHint> hints = new List<LevelHint>();
        /// <summary>SYS-10 movable objects (S7B Phase 1: data + validation only; Phase 2 spawns them).</summary>
        public List<ObjectLayout> objects = new List<ObjectLayout>();
        /// <summary>
        /// Ch2 §1: boxes may go through connected doors (and doors may use <see cref="DoorLayout.passes"/> /
        /// <see cref="DoorLayout.maxObjectSize"/>). Default false = SYS-15: membranes are always solid to objects.
        /// </summary>
        public bool objectTraversal;

        public bool HasGoal => goal != null && !string.IsNullOrEmpty(goal.roomId);

        public static LevelLayout FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Level JSON is empty.");

            var layout = JsonUtility.FromJson<LevelLayout>(json);
            layout.Validate();
            return layout;
        }

        public void Validate()
        {
            if (string.IsNullOrEmpty(levelId))
                throw new FormatException("Level is missing 'levelId'.");
            if (rooms == null || rooms.Count == 0)
                throw new FormatException($"Level '{levelId}' has no rooms.");

            var roomIds = new HashSet<string>();
            var socketIds = new HashSet<string>();
            foreach (var room in rooms)
            {
                room.Validate();
                if (!roomIds.Add(room.roomId))
                    throw new FormatException($"Duplicate roomId '{room.roomId}'.");
                foreach (var door in room.doors)
                {
                    if (!socketIds.Add(door.socketId))
                        throw new FormatException($"Duplicate socketId '{door.socketId}'.");
                    if (!objectTraversal && (door.PassRule != DoorPasses.Both || door.maxObjectSize != 0f))
                        throw new FormatException(
                            $"Door '{door.socketId}' sets passes / maxObjectSize, which need \"objectTraversal\": true on the level.");
                }
            }

            connections ??= new List<ConnectionLayout>();
            var connected = new HashSet<string>();
            foreach (var c in connections)
            {
                if (!socketIds.Contains(c.a) || !socketIds.Contains(c.b))
                    throw new FormatException($"Connection {c.a} <-> {c.b} names an unknown socket.");
                if (c.a == c.b)
                    throw new FormatException($"Connection {c.a} <-> {c.b} connects a socket to itself.");
                if (!connected.Add(c.a) || !connected.Add(c.b))
                    throw new FormatException($"Connection {c.a} <-> {c.b}: a socket can only have one connection.");
            }

            // SYS-14: plates power sockets (cross-room allowed, SYS-35); ids must be unique — they name scene objects.
            var plateIds = new HashSet<string>();
            foreach (var room in rooms)
            {
                foreach (var fixture in room.fixtures)
                {
                    if (!fixture.HasPlate) continue;
                    if (!plateIds.Add(fixture.plate.id))
                        throw new FormatException($"Level '{levelId}' has duplicate plate id '{fixture.plate.id}'.");
                    fixture.plate.powers ??= new List<string>();
                    foreach (string socketId in fixture.plate.powers)
                    {
                        if (!socketIds.Contains(socketId))
                            throw new FormatException($"Plate '{fixture.plate.id}' powers unknown socket '{socketId}'.");
                    }
                }
            }

            objects ??= new List<ObjectLayout>();
            var objectIds = new HashSet<string>();
            foreach (var obj in objects)
            {
                obj.Validate(this);
                if (!objectIds.Add(obj.id))
                    throw new FormatException($"Level '{levelId}' has duplicate object id '{obj.id}'.");
            }

            interactables ??= new List<InteractableLayout>();
            foreach (var item in interactables)
            {
                if (string.IsNullOrEmpty(item.id))
                    throw new FormatException("Interactable is missing 'id'.");
                if (item.type != InteractableLayout.DebugToggleType)
                    throw new FormatException($"Interactable '{item.id}' has unknown type '{item.type}'.");
            }

            if (HasGoal)
            {
                RoomLayout goalRoom = rooms.Find(r => r.roomId == goal.roomId);
                if (goalRoom == null)
                    throw new FormatException($"Goal names unknown room '{goal.roomId}'.");
                if (goalRoom.IsRotatable)
                    throw new FormatException($"Goal room '{goal.roomId}' must not be rotatable.");
                if (goal.size.x <= 0f || goal.size.y <= 0f || goal.size.z <= 0f)
                    throw new FormatException("Goal has non-positive size.");
            }

            WarnObjectOnlySpawnExit();

            signs ??= new List<SignLayout>();
            foreach (SignLayout sign in signs)
                if (string.IsNullOrEmpty(sign.text))
                    throw new FormatException("Sign is missing 'text'.");

            abilities ??= new LevelAbilities();
            hints ??= new List<LevelHint>();
            foreach (LevelHint hint in hints)
            {
                _ = hint.Trigger; // throws on unknown values
                if (hint.Verb == HintVerb.Rotate && !abilities.rotate || hint.Verb == HintVerb.Scan && !abilities.scan
                    || hint.Verb == HintVerb.Connect && !abilities.connect)
                    throw new FormatException($"Level '{levelId}' hints {hint.show}, which its abilities disable.");
            }
        }
    }

    public partial class LevelLayout
    {
        /// <summary>
        /// Ch2 §1 (Editor warning, not an error): an ObjectOnly door must not be the only way out of the player's
        /// spawn room. Returns the warning text, or null.
        /// </summary>
        public string ObjectOnlySpawnExitWarning()
        {
            RoomLayout spawn = rooms?.Find(r => r != null && !r.IsRotatable && IsInside(r, playerSpawn.position))
                               ?? rooms?.Find(r => r != null && IsInside(r, playerSpawn.position));
            if (spawn == null || spawn.doors == null || spawn.doors.Count == 0) return null;
            bool anyObjectOnly = false;
            foreach (DoorLayout door in spawn.doors)
            {
                if (door.PassRule == DoorPasses.ObjectOnly) anyObjectOnly = true;
                else return null; // another door can take the player out
            }
            return anyObjectOnly
                ? $"Level '{levelId}': every door of spawn room '{spawn.roomId}' is ObjectOnly - the player cannot leave it."
                : null;
        }

        static bool IsInside(RoomLayout room, Vector3 world)
        {
            Vector3 local = world - room.position;
            return Mathf.Abs(local.x) <= room.size.x * 0.5f && local.y >= -0.01f && local.y <= room.size.y
                   && Mathf.Abs(local.z) <= room.size.z * 0.5f;
        }

        void WarnObjectOnlySpawnExit()
        {
#if UNITY_EDITOR
            string warning = ObjectOnlySpawnExitWarning();
            if (warning != null) Debug.LogWarning(warning);
#endif
        }
    }

    /// <summary>The level's completion trigger: a box in a (non-rotatable) room. Stepping into it completes the puzzle.</summary>
    [Serializable]
    public class GoalLayout
    {
        public const string DefaultId = "Goal";

        public string id = DefaultId;
        public string roomId;
        /// <summary>Bottom centre of the box in room-local space (origin = floor centre).</summary>
        public Vector3 center;
        public Vector3 size = new Vector3(2f, 2f, 2f);
        /// <summary>
        /// S10B / SYS-33: completing this goal starts the ending sequence (EndingDirector) instead of the completion
        /// screen. Default false. An exterior room may be the goal room.
        /// </summary>
        public bool ending;
    }

    /// <summary>A flat text sign (greybox placeholder for environment signage).</summary>
    [Serializable]
    public class SignLayout
    {
        public string text;
        /// <summary>World position of the sign's centre.</summary>
        public Vector3 position;
        /// <summary>Yaw of the reader's view direction: 0 = read by someone looking toward +Z.</summary>
        public float yawDegrees;
        /// <summary>Approximate letter height in metres.</summary>
        public float letterHeight = 0.18f;
    }

    [Serializable]
    public class ConnectionLayout
    {
        public string a;
        public string b;
    }

    [Serializable]
    public class InteractableLayout
    {
        public const string DebugToggleType = "DebugToggle";

        public string id;
        /// <summary>Currently only "DebugToggle".</summary>
        public string type;
        /// <summary>World position of the bottom-centre of the box.</summary>
        public Vector3 position;
        public Vector3 size = Vector3.one;
    }

    [Serializable]
    public class SpawnPoint
    {
        public Vector3 position;
        public float yawDegrees;
    }

    /// <summary>Values of <see cref="RoomLayout.type"/>.</summary>
    public static class RoomTypes
    {
        public const string Room = "Room";
        /// <summary>SYS-30: an outdoor cell — only the slab on the gravity side, a gatehouse behind every door.</summary>
        public const string Exterior = "Exterior";
    }

    [Serializable]
    public class RoomLayout
    {
        public string roomId;
        /// <summary>
        /// "Room" (default: six surfaces, walls with doors / windows) | "Exterior" (SYS-30: described in world axes like
        /// any room, but only the slab on the face <see cref="gravity"/> points at is built; every door gets a gatehouse
        /// outside the volume). Exterior rooms have no ceiling, rotation or windows.
        /// </summary>
        public string type = RoomTypes.Room;
        /// <summary>World position of the room pivot (centre of the floor's top surface) in its unrotated pose.</summary>
        public Vector3 position;
        /// <summary>Interior dimensions in metres: x = width, y = wall height, z = depth.</summary>
        public Vector3 size;
        public float wallThickness = 0.25f;
        /// <summary>Close the top of the room. Needed for walking on any surface once gravity can change.</summary>
        public bool ceiling;
        /// <summary>CellGravity (GDD v1.1 §1.1): world-space gravity of the cell the room sits in. Never rotates.</summary>
        public Vector3 gravity = Vector3.down;
        /// <summary>ROTATE settings. The room is rotatable when <see cref="RotationLayout.allowedAxes"/> is non-empty.</summary>
        public RotationLayout rotation = new RotationLayout();
        public List<DoorLayout> doors = new List<DoorLayout>();
        /// <summary>Glazed wall openings (v1.1 Q7): block the player, not the view. Never in rotatable rooms (§1.3.4).</summary>
        public List<WindowLayout> windows = new List<WindowLayout>();
        /// <summary>SYS-13 fixtures fixed to the shell (Block | Tray). Empty / missing = no fixtures (existing levels).</summary>
        public List<FixtureLayout> fixtures = new List<FixtureLayout>();
        /// <summary>
        /// Exterior rooms only: glowing tile paths on the gravity slab (decor, no collision). Empty / missing = none.
        /// </summary>
        public List<PathLayout> paths = new List<PathLayout>();

        /// <summary>SYS-30: <see cref="type"/> is "Exterior".</summary>
        public bool IsExterior => string.Equals(type, RoomTypes.Exterior, StringComparison.OrdinalIgnoreCase);

        /// <summary>Unit gravity snapped to its axis (validated to be one of the six axis directions).</summary>
        public Vector3 GravityAxisDirection => GravityAxis.Snap(gravity);

        public bool IsRotatable => rotation != null && rotation.allowedAxes != null && rotation.allowedAxes.Count > 0;

        /// <summary>Volume centre in room-local space: where RotationPivot sits (§1.3.2).</summary>
        public Vector3 LocalPivot => new Vector3(0f, size.y * 0.5f, 0f);

        /// <summary>World position of the cell centre, i.e. the rotation pivot. Fixed for the lifetime of the room.</summary>
        public Vector3 CellCenter => position + LocalPivot;

        public void Validate()
        {
            if (string.IsNullOrEmpty(roomId))
                throw new FormatException("Room is missing 'roomId'.");
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive size {size}.");
            if (wallThickness <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive wallThickness.");
            if (gravity.sqrMagnitude < 1e-6f || GravityAxis.Snap(gravity) != gravity.normalized)
                throw new FormatException($"Room '{roomId}' gravity {gravity} must be one of the six axis directions.");

            if (!string.IsNullOrEmpty(type) && !IsExterior
                && !string.Equals(type, RoomTypes.Room, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Room '{roomId}' has unknown type '{type}' (Room | Exterior).");

            rotation ??= new RotationLayout();
            windows ??= new List<WindowLayout>();
            doors ??= new List<DoorLayout>();
            paths ??= new List<PathLayout>();
            if (IsExterior) ValidateExterior();
            else if (paths.Count > 0)
                throw new FormatException($"Room '{roomId}': paths are only supported in exterior rooms.");
            if (IsRotatable) ValidateRotation();

            foreach (var door in doors)
                door.Validate(this);

            if (windows.Count > 0 && IsRotatable)
                throw new FormatException($"Room '{roomId}': a rotatable room cannot have windows (§1.3.4).");
            foreach (var window in windows)
                window.Validate(this);

            // SYS-24: two doors on the same wall must not overlap (same offset at different elevations is fine).
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].IsHatch) continue;
                for (int j = i + 1; j < doors.Count; j++)
                {
                    if (doors[j].IsHatch || doors[j].Side != doors[i].Side) continue;
                    var a = doors[i].WallOpeningBox(this);
                    var b = doors[j].WallOpeningBox(this);
                    if (a.minAlong < b.maxAlong && a.maxAlong > b.minAlong
                        && a.minVert < b.maxVert && a.maxVert > b.minVert)
                        throw new FormatException(
                            $"Room '{roomId}': doors '{doors[i].socketId}' and '{doors[j].socketId}' overlap on the {doors[i].Side} wall.");
                }
            }

            fixtures ??= new List<FixtureLayout>();
            var fixtureIds = new HashSet<string>();
            foreach (var fixture in fixtures)
            {
                fixture.Validate(this);
                if (!fixtureIds.Add(fixture.id))
                    throw new FormatException($"Room '{roomId}' has duplicate fixture id '{fixture.id}'.");
            }

            foreach (WallSide side in new[] { WallSide.Floor, WallSide.Ceiling })
            {
                int count = 0;
                foreach (var door in doors)
                    if (door.Side == side) count++;
                if (count > 1)
                    throw new FormatException($"Room '{roomId}' has {count} hatches in its {side}; at most one is supported.");
            }
        }

        // S10B SYS-30: an exterior cell is a slab on the gravity face plus gatehouses; doors sit on the faces beside it.
        void ValidateExterior()
        {
            if (ceiling)
                throw new FormatException($"Exterior room '{roomId}' cannot have a ceiling.");
            if (IsRotatable)
                throw new FormatException($"Exterior room '{roomId}' cannot be rotatable.");
            if (windows.Count > 0)
                throw new FormatException($"Exterior room '{roomId}' cannot have windows.");
            Vector3 g = GravityAxisDirection;
            foreach (DoorLayout door in doors)
            {
                if (door.IsHatch)
                    throw new FormatException(
                        $"Door '{door.socketId}' in exterior room '{roomId}': only wall doors (North | South | East | West) are allowed.");
                if (Mathf.Abs(Vector3.Dot(GreyboxRoomSolver.OutwardNormal(door), g)) > 0.5f)
                    throw new FormatException(
                        $"Door '{door.socketId}' in exterior room '{roomId}' is on the gravity face or the face opposite it.");
            }
            foreach (PathLayout path in paths)
                path.Validate(this);
        }

        // GDD v1.1 §1.3 hard constraints for rotatable rooms.
        void ValidateRotation()
        {
            if (rotation.allowedAxes.Count != 1)
                throw new FormatException($"Room '{roomId}': exactly one rotation axis is allowed in this version (§1.3.3).");
            RotationAxis axis = rotation.Axis;
            if (!RoomRotationMath.IsPerpendicularToGravity(axis, gravity))
                throw new FormatException($"Room '{roomId}': rotation axis {axis} must be perpendicular to gravity {gravity} (§1.3.1).");
            if (!Mathf.Approximately(size.x, size.y) || !Mathf.Approximately(size.y, size.z))
                throw new FormatException($"Room '{roomId}': a rotatable room must be a cube, got {size} (§1.3.2).");
            if (!ceiling)
                throw new FormatException($"Room '{roomId}': a rotatable room needs a ceiling.");
            if (rotation.safetyMargin < 0f || rotation.safetyMargin >= size.x * 0.5f)
                throw new FormatException($"Room '{roomId}': safetyMargin {rotation.safetyMargin} is out of range.");
        }
    }

    [Serializable]
    public class RotationLayout
    {
        /// <summary>World (cell) axes the shell may turn about: "X" | "Y" | "Z". Exactly one in this version.</summary>
        public List<string> allowedAxes = new List<string>();
        /// <summary>Starting pose: this many +90° turns about the allowed axis.</summary>
        public int initialQuarterTurns;
        /// <summary>
        /// Rotation safety band (§1.5.2): the eye must be within <c>edge/2 − safetyMargin</c> of the axis.
        /// 0.4 m keeps the swept walls clear of the camera.
        /// </summary>
        public float safetyMargin = RoomRotationMath.DefaultSafetyMargin;

        public RotationAxis Axis
        {
            get
            {
                if (allowedAxes == null || allowedAxes.Count == 0)
                    throw new FormatException("Room has no rotation axis.");
                if (Enum.TryParse(allowedAxes[0], true, out RotationAxis axis))
                    return axis;
                throw new FormatException($"Unknown rotation axis '{allowedAxes[0]}'.");
            }
        }
    }

    public enum WallSide
    {
        North, // +Z
        South, // -Z
        East,  // +X
        West,  // -X
        Ceiling, // +Y, hatch in the ceiling slab
        Floor    // -Y, hatch in the floor slab
    }

    [Serializable]
    public class DoorLayout
    {
        public const float StandardOpening = 2.2f;

        public string socketId;
        /// <summary>"North" | "South" | "East" | "West" | "Ceiling" | "Floor".</summary>
        public string wall;
        /// <summary>
        /// Offset of the door centre along the wall: along +X for North/South, along +Z for East/West.
        /// For Ceiling/Floor hatches: along +X.
        /// </summary>
        public float offset;
        /// <summary>Ceiling/Floor hatches only: offset of the hatch centre along +Z.</summary>
        public float offsetZ;
        /// <summary>
        /// SYS-24, wall doors only: height of the opening bounding box's lower edge above the floor (for an upright
        /// door, the sill height). Default 0, the only pose existing levels use.
        /// </summary>
        public float elevation;
        /// <summary>
        /// The door's "up" (from sill to lintel) as a wall name, e.g. "South" = −Z. Hatches (Ceiling/Floor) require a
        /// horizontal up (§2.1). Wall doors (SYS-24) may also use "Ceiling" (upright, default), "Floor" (inverted) or
        /// an in-wall horizontal direction (side-lying): North/South walls use East/West, East/West walls use
        /// North/South. Missing / empty = upright, exactly as before this field applied to wall doors.
        /// </summary>
        public string up;
        /// <summary>
        /// "Fixed" (Navy frame, its connection never changes) or "Reconfigurable" (Signal Red frame, CONNECT may
        /// rewire it). GDD v1.1 B2.
        /// </summary>
        public string kind = DoorKinds.Fixed;
        /// <summary>SocketType (GDD 7.6): only equal types can be connected. All prototype doors are "Standard".</summary>
        public string type = "Standard";
        /// <summary>IsEnabled (GDD 7.6): a disabled socket cannot be connected.</summary>
        public bool enabled = true;
        /// <summary>Starts in the scanner's "discovered" list (B2/B5). Otherwise discovered on entering its room.</summary>
        public bool discovered;
        /// <summary>
        /// SYS-14 initial power state. Phase 2 (RoomGraph.SetPowered) consumes it; Phase 1 only parses and validates
        /// it. Default true = every existing door stays powered.
        /// </summary>
        public bool powered = true;
        /// <summary>
        /// Ch2 §1: which bodies may pass — "Both" (default), "PlayerOnly" or "ObjectOnly". Independent of
        /// <see cref="type"/> (which decides what can be linked).
        /// </summary>
        public string passes = nameof(DoorPasses.Both);
        /// <summary>Ch2 §1: largest object edge in metres that may pass; 0 (default) = no limit. Valid range (0, 2.2].</summary>
        public float maxObjectSize;

        /// <summary><see cref="passes"/> parsed; missing / empty = Both. Unknown values throw.</summary>
        public DoorPasses PassRule
        {
            get
            {
                if (string.IsNullOrEmpty(passes)) return DoorPasses.Both;
                if (Enum.TryParse(passes, true, out DoorPasses rule) && Enum.IsDefined(typeof(DoorPasses), rule)) return rule;
                throw new FormatException($"Door '{socketId}' has unknown passes '{passes}' (Both | PlayerOnly | ObjectOnly).");
            }
        }

        public bool IsReconfigurable => string.Equals(kind, DoorKinds.Reconfigurable, StringComparison.OrdinalIgnoreCase);
        /// <summary>Clear opening width inside the frame. GDD v1.1 Q3: doors are a 2.2 m square so they stay passable in any 90° pose.</summary>
        public float width = StandardOpening;
        /// <summary>Clear opening height inside the frame.</summary>
        public float height = StandardOpening;
        public float frameThickness = 0.15f;

        public WallSide Side
        {
            get
            {
                if (Enum.TryParse(wall, true, out WallSide side))
                    return side;
                throw new FormatException($"Door '{socketId}' has unknown wall '{wall}'.");
            }
        }

        public bool IsHatch => Side == WallSide.Ceiling || Side == WallSide.Floor;

        /// <summary>
        /// A wall door standing upright on the floor: elevation 0 and up +Y. Every door in levels that predate SYS-24
        /// is one; the solver keeps them on the legacy path so their scenes stay byte-identical.
        /// </summary>
        public bool IsUprightFloorDoor => !IsHatch && elevation == 0f && LocalUp == Vector3.up;

        /// <summary>
        /// Door "up" in room-local space (sill → lintel). Upright wall doors return +Y (the default when
        /// <see cref="up"/> is missing); rotated wall doors (SYS-24) return their named direction; hatches return
        /// their required horizontal direction.
        /// </summary>
        public Vector3 LocalUp
        {
            get
            {
                if (IsHatch)
                {
                    if (Enum.TryParse(up, true, out WallSide hatchSide))
                    {
                        switch (hatchSide)
                        {
                            case WallSide.North: return Vector3.forward;
                            case WallSide.South: return Vector3.back;
                            case WallSide.East: return Vector3.right;
                            case WallSide.West: return Vector3.left;
                        }
                    }
                    throw new FormatException($"Hatch '{socketId}' needs 'up' = North | South | East | West, got '{up}'.");
                }
                if (string.IsNullOrEmpty(up)) return Vector3.up;
                if (Enum.TryParse(up, true, out WallSide side))
                {
                    switch (side)
                    {
                        case WallSide.North: return Vector3.forward;
                        case WallSide.South: return Vector3.back;
                        case WallSide.East: return Vector3.right;
                        case WallSide.West: return Vector3.left;
                        case WallSide.Ceiling: return Vector3.up;
                        case WallSide.Floor: return Vector3.down;
                    }
                }
                throw new FormatException(
                    $"Door '{socketId}' has invalid up '{up}' (North | South | East | West | Ceiling | Floor).");
            }
        }

        /// <summary>
        /// Wall doors only: the opening's bounding box in the wall plane, including the frame — the box the wall cuts
        /// away and paint avoids. Along = the offset axis (+X on North/South, +Z on East/West); vert = height above
        /// the floor. Wall doors have no sill bar, so the frame does not extend to the −<see cref="LocalUp"/> side.
        /// </summary>
        public (float minAlong, float maxAlong, float minVert, float maxVert) WallOpeningBox(RoomLayout room)
        {
            if (IsHatch)
                throw new FormatException($"Hatch '{socketId}' has no wall opening box; use the slab cut instead.");
            Vector3 u = LocalUp;
            Vector3 tangent = Side == WallSide.North || Side == WallSide.South ? Vector3.right : Vector3.forward;
            bool verticalUp = Mathf.Abs(u.y) > 0.5f;
            float along = verticalUp ? width : height;
            float vert = verticalUp ? height : width;
            float f = frameThickness;
            float minAlong = offset - along * 0.5f - f;
            float maxAlong = offset + along * 0.5f + f;
            float minVert = elevation - f;
            float maxVert = elevation + vert + f;
            if (u.y > 0.5f) minVert += f;                            // upright: no bar below the sill
            else if (u.y < -0.5f) maxVert -= f;                      // inverted: no bar above the top edge
            else if (Vector3.Dot(u, tangent) > 0.5f) minAlong += f;  // side-lying: no bar on the −up side
            else maxAlong -= f;
            return (minAlong, maxAlong, minVert, maxVert);
        }

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(socketId))
                throw new FormatException($"A door in room '{room.roomId}' is missing 'socketId'.");
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Door '{socketId}' has invalid dimensions.");

            if (!string.Equals(kind, DoorKinds.Fixed, StringComparison.OrdinalIgnoreCase) && !IsReconfigurable)
                throw new FormatException($"Door '{socketId}' has unknown kind '{kind}' (Fixed | Reconfigurable).");
            _ = PassRule; // Ch2: throws on unknown values
            if (maxObjectSize < 0f || maxObjectSize > StandardOpening)
                throw new FormatException(
                    $"Door '{socketId}' has maxObjectSize {maxObjectSize} (0 = no limit, otherwise (0, {StandardOpening}]).");

            var side = Side;
            if (side == WallSide.Ceiling && !room.ceiling)
                throw new FormatException($"Door '{socketId}' is in the ceiling of '{room.roomId}', which has none.");

            if (IsHatch)
            {
                // The hatch "width" runs across up, "height" along it.
                Vector3 u = LocalUp;
                float halfAlongX = (Mathf.Abs(u.x) > 0.5f ? height : width) * 0.5f + frameThickness;
                float halfAlongZ = (Mathf.Abs(u.z) > 0.5f ? height : width) * 0.5f + frameThickness;
                if (Mathf.Abs(offset) + halfAlongX > room.size.x * 0.5f || Mathf.Abs(offsetZ) + halfAlongZ > room.size.z * 0.5f)
                    throw new FormatException($"Hatch '{socketId}' does not fit in the {side} of '{room.roomId}'.");
                return;
            }

            // SYS-24: a wall door's up must lie in the wall plane (vertical, or along the wall).
            if (!string.IsNullOrEmpty(up) && Enum.TryParse(up, true, out WallSide upSide))
            {
                bool inPlane = side == WallSide.North || side == WallSide.South
                    ? upSide == WallSide.East || upSide == WallSide.West
                      || upSide == WallSide.Ceiling || upSide == WallSide.Floor
                    : upSide == WallSide.North || upSide == WallSide.South
                      || upSide == WallSide.Ceiling || upSide == WallSide.Floor;
                if (!inPlane)
                    throw new FormatException(
                        $"Door '{socketId}' on the {side} wall has up '{up}', which is not in the wall plane.");
            }

            if (IsUprightFloorDoor)
            {
                float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
                float halfOpening = width * 0.5f + frameThickness;
                if (Mathf.Abs(offset) + halfOpening > interiorLength * 0.5f)
                    throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
                if (height + frameThickness > room.size.y)
                    throw new FormatException($"Door '{socketId}' is taller than the walls of '{room.roomId}'.");
                return;
            }

            var (minAlong, maxAlong, minVert, maxVert) = WallOpeningBox(room);
            float wallLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            if (minAlong < -wallLength * 0.5f || maxAlong > wallLength * 0.5f)
                throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
            if (minVert < 0f || maxVert > room.size.y)
                throw new FormatException(
                    $"Door '{socketId}' (elevation {elevation}) does not fit between floor and ceiling of '{room.roomId}'.");
        }
    }

    /// <summary>A glazed opening in one of the four walls. Offsets follow the door convention.</summary>
    [Serializable]
    public class WindowLayout
    {
        /// <summary>"North" | "South" | "East" | "West".</summary>
        public string wall;
        /// <summary>Offset of the window centre along the wall (+X for North/South, +Z for East/West).</summary>
        public float offset;
        /// <summary>Sill height above the floor.</summary>
        public float elevation = 1f;
        /// <summary>Clear glass size inside the frame.</summary>
        public float width = 3f;
        public float height = 1.6f;
        public float frameThickness = 0.1f;

        public WallSide Side
        {
            get
            {
                if (Enum.TryParse(wall, true, out WallSide side) && side != WallSide.Ceiling && side != WallSide.Floor)
                    return side;
                throw new FormatException($"Window has invalid wall '{wall}' (North | South | East | West).");
            }
        }

        /// <summary>Along-wall extent including the frame.</summary>
        public float Min => offset - width * 0.5f - frameThickness;
        public float Max => offset + width * 0.5f + frameThickness;
        public float Bottom => elevation - frameThickness;
        public float Top => elevation + height + frameThickness;

        public void Validate(RoomLayout room)
        {
            WallSide side = Side;
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' has invalid dimensions.");
            float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            if (Mathf.Abs(offset) + width * 0.5f + frameThickness > interiorLength * 0.5f)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' does not fit along the wall.");
            if (Bottom < 0f || Top > room.size.y)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' does not fit between floor and ceiling.");
            foreach (DoorLayout door in room.doors)
            {
                if (door.IsHatch || door.Side != side) continue;
                if (door.IsUprightFloorDoor)
                {
                    float half = door.width * 0.5f + door.frameThickness;
                    if (door.offset + half > Min && door.offset - half < Max)
                        throw new FormatException($"Window on the {side} wall of '{room.roomId}' overlaps door '{door.socketId}'.");
                    continue;
                }
                // SYS-24: elevated / rotated doors check the full wall-plane box (opening plus frame, both axes).
                var (minAlong, maxAlong, minVert, maxVert) = door.WallOpeningBox(room);
                if (maxAlong > Min && minAlong < Max && maxVert > Bottom && minVert < Top)
                    throw new FormatException($"Window on the {side} wall of '{room.roomId}' overlaps door '{door.socketId}'.");
            }
            foreach (WindowLayout other in room.windows)
            {
                if (other == this || other.Side != side) continue;
                if (other.Min < Max && other.Max > Min)
                    throw new FormatException($"Two windows overlap on the {side} wall of '{room.roomId}'.");
            }
        }
    }

    /// <summary>
    /// SYS-13: a fixture fixed to the room shell (turns with it). "Block" is a solid box (a ridge, a platform);
    /// "Tray" is a square frame mounted on a wall's inner surface that can hold a pressure plate. Geometry lives in
    /// <see cref="GreyboxRoomSolver"/>; this class is the JSON-facing data plus validation.
    /// </summary>
    [Serializable]
    public class FixtureLayout
    {
        public const string BlockType = "Block";
        public const string TrayType = "Tray";

        public string id;
        /// <summary>"Block" | "Tray".</summary>
        public string type;
        /// <summary>Block: box centre in room-local space (origin = floor top surface centre).</summary>
        public Vector3 center;
        /// <summary>Block: full extents in metres.</summary>
        public Vector3 size;
        /// <summary>
        /// Tray only: the surface the tray is mounted on, "North" | "South" | "East" | "West" | "Ceiling" | "Floor".
        /// Walls: <see cref="center"/>.x is the offset along the wall (North/South: +X, East/West: +Z), center.y the
        /// inner frame's centre height above the floor (center.z ignored). Ceiling / Floor (S10B): center.x and
        /// center.z are the inner frame centre (center.y ignored); Top/Bottom bars are on the +Z/−Z sides.
        /// </summary>
        public string face;
        /// <summary>Tray only: inner frame side length (square).</summary>
        public float inner = 1.6f;
        /// <summary>Tray only: frame bar thickness.</summary>
        public float rim = 0.2f;
        /// <summary>Tray only: how far the frame reaches into the room from the wall's inner surface.</summary>
        public float depth = 0.6f;
        /// <summary>Tray only, optional: pressure plate at the tray's inner bottom, flush with the wall (SYS-14).</summary>
        public PlateLayout plate;
        /// <summary>True for a Tray that really has a plate. JsonUtility instantiates a missing <see cref="plate"/> as a non-null empty object, so test this, not null.</summary>
        public bool HasPlate => IsTray && plate != null && !string.IsNullOrEmpty(plate.id);

        public bool IsTray => string.Equals(type, TrayType, StringComparison.OrdinalIgnoreCase);
        public bool IsBlock => string.Equals(type, BlockType, StringComparison.OrdinalIgnoreCase);

        /// <summary>The tray's mounting surface; throws for blocks and unknown faces.</summary>
        public WallSide FaceSide
        {
            get
            {
                if (!IsTray)
                    throw new FormatException($"Fixture '{id}' is a Block and has no face.");
                if (Enum.TryParse(face, true, out WallSide side))
                    return side;
                throw new FormatException(
                    $"Tray '{id}' has invalid face '{face}' (North | South | East | West | Ceiling | Floor).");
            }
        }

        /// <summary>S10B: mounted on the ceiling or the floor slab rather than a wall.</summary>
        public bool IsHorizontalTray => IsTray && (FaceSide == WallSide.Ceiling || FaceSide == WallSide.Floor);

        /// <summary>Room-local AABB of the whole fixture (block box / tray frame).</summary>
        public Bounds GetBounds(RoomLayout room)
            => IsBlock ? new Bounds(center, size) : GreyboxRoomSolver.GetTrayGeometry(room, this).TrayBounds;

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException($"A fixture in room '{room.roomId}' is missing 'id'.");
            if (!IsBlock && !IsTray)
                throw new FormatException($"Fixture '{id}' has unknown type '{type}' (Block | Tray).");
            if (IsTray)
            {
                if (FaceSide == WallSide.Ceiling && !room.ceiling)
                    throw new FormatException($"Tray '{id}' is on the ceiling of '{room.roomId}', which has none.");
                if (inner <= 0f || rim <= 0f || depth <= 0f)
                    throw new FormatException($"Tray '{id}' has invalid dimensions (inner {inner}, rim {rim}, depth {depth}).");
                // plate presence is judged by HasPlate: a missing plate may arrive as an empty object (clarification 5).
            }
            else if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
            {
                throw new FormatException($"Fixture '{id}' has non-positive size {size}.");
            }

            // Must be entirely inside the interior, so a rotatable cube's outer bounds never change.
            Bounds bounds = GetBounds(room);
            if (bounds.min.x < -room.size.x * 0.5f || bounds.max.x > room.size.x * 0.5f
                || bounds.min.y < 0f || bounds.max.y > room.size.y
                || bounds.min.z < -room.size.z * 0.5f || bounds.max.z > room.size.z * 0.5f)
                throw new FormatException($"Fixture '{id}' must be entirely inside room '{room.roomId}'.");

            foreach (DoorLayout door in room.doors)
            {
                Bounds zone = GreyboxRoomSolver.DoorTriggerZone(room, door);
                if (bounds.min.x < zone.max.x && bounds.max.x > zone.min.x
                    && bounds.min.y < zone.max.y && bounds.max.y > zone.min.y
                    && bounds.min.z < zone.max.z && bounds.max.z > zone.min.z)
                    throw new FormatException(
                        $"Fixture '{id}' overlaps door '{door.socketId}' or its " +
                        $"{GreyboxRoomSolver.DoorTriggerZoneDepth:0.##} m trigger zone in room '{room.roomId}'.");
            }
        }
    }

    /// <summary>SYS-14: a pressure plate in a tray; powers one or more sockets (cross-room allowed, SYS-35).</summary>
    [Serializable]
    public class PlateLayout
    {
        public string id;
        /// <summary>Socket ids powered by this plate. Targets are validated against the whole level.</summary>
        public List<string> powers = new List<string>();
    }

    /// <summary>
    /// SYS-10 movable object (S7B Phase 1: data + validation only; Phase 2 spawns the MovableBody).
    /// Currently only the cube "Box".
    /// </summary>
    [Serializable]
    public class ObjectLayout
    {
        public const string BoxType = "Box";

        public string id;
        /// <summary>Currently only "Box".</summary>
        public string type;
        /// <summary>Room the object starts in.</summary>
        public string roomId;
        /// <summary>Room-local bottom centre (same convention as <see cref="GoalLayout.center"/>).</summary>
        public Vector3 position;
        /// <summary>Cube edge length in metres.</summary>
        public float size = 1f;

        public void Validate(LevelLayout level)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException("An object is missing 'id'.");
            if (!string.Equals(type, BoxType, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Object '{id}' has unknown type '{type}' (Box).");
            RoomLayout room = level.rooms.Find(r => r.roomId == roomId);
            if (room == null)
                throw new FormatException($"Object '{id}' names unknown room '{roomId}'.");
            if (size <= 0f)
                throw new FormatException($"Object '{id}' has non-positive size {size}.");

            // Box must sit inside the interior (touching walls is fine) and clear of every fixture.
            if (position.x - size * 0.5f < -room.size.x * 0.5f || position.x + size * 0.5f > room.size.x * 0.5f
                || position.y < 0f || position.y + size > room.size.y
                || position.z - size * 0.5f < -room.size.z * 0.5f || position.z + size * 0.5f > room.size.z * 0.5f)
                throw new FormatException($"Object '{id}' must be entirely inside room '{roomId}'.");

            var box = new Bounds(position + Vector3.up * (size * 0.5f), Vector3.one * size);
            foreach (FixtureLayout fixture in room.fixtures)
            {
                Bounds fb = fixture.GetBounds(room);
                if (box.min.x < fb.max.x && box.max.x > fb.min.x
                    && box.min.y < fb.max.y && box.max.y > fb.min.y
                    && box.min.z < fb.max.z && box.max.z > fb.min.z)
                    throw new FormatException($"Object '{id}' overlaps fixture '{fixture.id}' in room '{roomId}'.");
            }
        }
    }

    /// <summary>
    /// S10B: a straight path of glowing square tiles on an exterior room's gravity slab (decor: no collider).
    /// <see cref="from"/> / <see cref="to"/> are room-local points on the slab's inner surface; the path runs along
    /// one room axis.
    /// </summary>
    [Serializable]
    public class PathLayout
    {
        public string id;
        public Vector3 from;
        public Vector3 to;
        /// <summary>Tile edge (and path width) in metres.</summary>
        public float width = 1.2f;
        /// <summary>Gap between tiles along the path.</summary>
        public float gap = 0.3f;

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException($"A path in room '{room.roomId}' is missing 'id'.");
            if (width <= 0f || gap < 0f)
                throw new FormatException($"Path '{id}' has invalid width {width} / gap {gap}.");
            Vector3 g = room.GravityAxisDirection;
            Vector3 d = to - from;
            if (d.magnitude < width)
                throw new FormatException($"Path '{id}' is shorter than one tile.");
            if (Mathf.Abs(Vector3.Dot(d.normalized, g)) > 1e-4f || GravityAxis.Snap(d) != d.normalized)
                throw new FormatException($"Path '{id}' must run along one room axis on the gravity face.");
            float surface = Vector3.Dot(room.LocalPivot, g) + 0.5f * Vector3.Dot(room.size, new Vector3(
                Mathf.Abs(g.x), Mathf.Abs(g.y), Mathf.Abs(g.z)));
            Vector3 half = room.size * 0.5f;
            foreach (Vector3 p in new[] { from, to })
            {
                if (Mathf.Abs(Vector3.Dot(p, g) - surface) > 1e-3f)
                    throw new FormatException($"Path '{id}': point {p} is not on the gravity face of '{room.roomId}'.");
                Vector3 q = p - room.LocalPivot;
                if (Mathf.Abs(q.x) > half.x + 1e-3f || Mathf.Abs(q.y) > half.y + 1e-3f || Mathf.Abs(q.z) > half.z + 1e-3f)
                    throw new FormatException($"Path '{id}': point {p} is outside room '{room.roomId}'.");
            }
        }
    }

    public static class DoorKinds
    {
        public const string Fixed = "Fixed";
        public const string Reconfigurable = "Reconfigurable";
    }
}
