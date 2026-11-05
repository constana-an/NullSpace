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
    public class LevelLayout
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

    [Serializable]
    public class RoomLayout
    {
        public string roomId;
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

            rotation ??= new RotationLayout();
            if (IsRotatable) ValidateRotation();

            doors ??= new List<DoorLayout>();
            foreach (var door in doors)
                door.Validate(this);

            windows ??= new List<WindowLayout>();
            if (windows.Count > 0 && IsRotatable)
                throw new FormatException($"Room '{roomId}': a rotatable room cannot have windows (§1.3.4).");
            foreach (var window in windows)
                window.Validate(this);

            foreach (WallSide side in new[] { WallSide.Floor, WallSide.Ceiling })
            {
                int count = 0;
                foreach (var door in doors)
                    if (door.Side == side) count++;
                if (count > 1)
                    throw new FormatException($"Room '{roomId}' has {count} hatches in its {side}; at most one is supported.");
            }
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
        /// Ceiling/Floor hatches only: the door's "up" (from sill to lintel) as a wall name, e.g. "South" = −Z
        /// (§2.1). Wall doors always have up = +Y.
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

        /// <summary>Door "up" in room-local space: +Y for wall doors, the horizontal <see cref="up"/> for hatches.</summary>
        public Vector3 LocalUp
        {
            get
            {
                if (!IsHatch) return Vector3.up;
                if (Enum.TryParse(up, true, out WallSide side))
                {
                    switch (side)
                    {
                        case WallSide.North: return Vector3.forward;
                        case WallSide.South: return Vector3.back;
                        case WallSide.East: return Vector3.right;
                        case WallSide.West: return Vector3.left;
                    }
                }
                throw new FormatException($"Hatch '{socketId}' needs 'up' = North | South | East | West, got '{up}'.");
            }
        }

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(socketId))
                throw new FormatException($"A door in room '{room.roomId}' is missing 'socketId'.");
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Door '{socketId}' has invalid dimensions.");

            if (!string.Equals(kind, DoorKinds.Fixed, StringComparison.OrdinalIgnoreCase) && !IsReconfigurable)
                throw new FormatException($"Door '{socketId}' has unknown kind '{kind}' (Fixed | Reconfigurable).");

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

            float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            float halfOpening = width * 0.5f + frameThickness;
            if (Mathf.Abs(offset) + halfOpening > interiorLength * 0.5f)
                throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
            if (height + frameThickness > room.size.y)
                throw new FormatException($"Door '{socketId}' is taller than the walls of '{room.roomId}'.");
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
                float half = door.width * 0.5f + door.frameThickness;
                if (door.offset + half > Min && door.offset - half < Max)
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

    public static class DoorKinds
    {
        public const string Fixed = "Fixed";
        public const string Reconfigurable = "Reconfigurable";
    }
}
