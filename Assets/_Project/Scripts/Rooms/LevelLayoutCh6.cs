using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Chapter 6 level data (<c>Ch6_Mechanics_Contract.md</c> §1.3 / §2.3 / §3.3). P0 skeleton: the data classes and
    /// the validation hooks only; each work package (W1 ice / W2 ice floors / W3 standing doors) fills its own hook.
    /// Every field is optional and defaults to "absent", so levels that do not use it parse, validate and generate
    /// exactly as before. Room-level arrays live on <see cref="RoomLayout"/> (<c>ice</c>, <c>iceFloors</c>,
    /// <c>standingDoors</c>) and the steam flag on <see cref="DoorLayout.steam"/>; coordinates are room-local.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>Ch6 §1.3: seconds of continuous steam that melt an ice block. Range [0.25, 5].</summary>
        public float meltSeconds = DefaultMeltSeconds;
        /// <summary>Ch6 §2.3: speed of a box sliding on an ice floor (m/s). Range [1, 6].</summary>
        public float slideSpeed = DefaultSlideSpeed;

        public const float DefaultMeltSeconds = 1.5f;
        public const float DefaultSlideSpeed = 3f;

        /// <summary>The level uses any chapter 6 data (steam doors, ice blocks, ice floors, standing doors).</summary>
        public bool HasCh6Data
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                {
                    if (room == null) continue;
                    if (room.ice?.Count > 0 || room.iceFloors?.Count > 0 || room.standingDoors?.Count > 0) return true;
                    if (room.doors != null)
                        foreach (DoorLayout door in room.doors)
                            if (door != null && door.steam) return true;
                }
                return false;
            }
        }

        void ValidateCh6(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (rooms != null)
                foreach (RoomLayout room in rooms)
                {
                    if (room == null) continue;
                    room.ice ??= new List<IceLayout>();
                    room.iceFloors ??= new List<IceFloorLayout>();
                    room.standingDoors ??= new List<StandingDoorLayout>();
                }
            ValidateSteamAndIce(sockets);
            ValidateIceFloors(sockets);
            ValidateStandingDoors(sockets);
        }

        // ---------------------------------------------------------------- §1.3 steam + ice (W1)

        /// <summary>P0: empty hook. W1 fills in §1.3 (steam doors, ice ids, seal / box, meltFrom, meltSeconds range).</summary>
        void ValidateSteamAndIce(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
        }

        // ---------------------------------------------------------------- §2.3 ice floors (W2)

        /// <summary>P0: empty hook. W2 fills in §2.3 (rect on the face, door overlap, non-Floor faces, slideSpeed range).</summary>
        void ValidateIceFloors(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
        }

        // ---------------------------------------------------------------- §3.3 standing doors (W3)

        /// <summary>P0: empty hook. W3 fills in §3.3 (room rules, clearance, socket ids, no sun).</summary>
        void ValidateStandingDoors(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
        }
    }

    /// <summary>
    /// Ch6 §1.3 an ice block (<c>rooms[].ice[]</c>): solid until steam from one of its <see cref="meltFrom"/> doors
    /// melts it. Either a door seal (<see cref="seal"/>) or an axis-aligned box (<see cref="center"/> / <see cref="size"/>).
    /// </summary>
    [Serializable]
    public class IceLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Socket id of a door of this room the ice fills flush; empty = a box block.</summary>
        public string seal;
        /// <summary>Box blocks: room-local bottom-face centre (same convention as <see cref="GoalLayout.center"/>).</summary>
        public Vector3 center;
        /// <summary>Box blocks: size in metres.</summary>
        public Vector3 size;
        /// <summary>Doors of this room: steam coming out of any of them melts the block (required, non-empty).</summary>
        public List<string> meltFrom = new List<string>();

        /// <summary>The block seals a door rather than standing as a box.</summary>
        public bool IsSeal => !string.IsNullOrEmpty(seal);
    }

    /// <summary>
    /// Ch6 §2.3 an ice floor (<c>rooms[].iceFloors[]</c>): a rectangle on one face of the room where boxes (and the
    /// player) slide. Visual only: the face's collision is unchanged; <c>Puzzles/IceSurface</c> registers the rectangle.
    /// </summary>
    [Serializable]
    public class IceFloorLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>The face it lies on: "Floor" (default) | "Ceiling" | "North" | "South" | "East" | "West".</summary>
        public string face = "Floor";
        /// <summary>Room-local centre of the rectangle; the component along the face normal is ignored (snapped to the face).</summary>
        public Vector3 center;
        /// <summary>Rectangle size; the component along the face normal is ignored.</summary>
        public Vector3 size;

        /// <summary><see cref="face"/> parsed; missing / empty = Floor. Unknown values throw (naming the ice floor).</summary>
        public WallSide FaceSide
        {
            get
            {
                if (string.IsNullOrEmpty(face)) return WallSide.Floor;
                if (Enum.TryParse(face, true, out WallSide side) && Enum.IsDefined(typeof(WallSide), side)) return side;
                throw new FormatException($"Ice floor '{id}' has unknown face '{face}' (Floor | Ceiling | North | South | East | West).");
            }
        }
    }

    /// <summary>
    /// Ch6 §3.3 a free-standing two-faced door (<c>rooms[].standingDoors[]</c>): two back-to-back ordinary sockets on
    /// one 2.2 m opening, each with its own link, nameplate and membrane.
    /// </summary>
    [Serializable]
    public class StandingDoorLayout
    {
        /// <summary>Door-panel thickness in metres (§3.3); the two membranes sit ±0.01 m either side of the centre plane.</summary>
        public const float PanelThickness = 0.2f;

        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Room-local midpoint of the sill (on the floor).</summary>
        public Vector3 center;
        /// <summary>"North" | "South" | "East" | "West": the side the front face looks at.</summary>
        public string facing;
        public StandingDoorFaceLayout front = new StandingDoorFaceLayout();
        public StandingDoorFaceLayout back = new StandingDoorFaceLayout();
    }

    /// <summary>Ch6 §3.3 one face of a standing door: a trimmed <see cref="DoorLayout"/> (size fixed at 2.2 m).</summary>
    [Serializable]
    public class StandingDoorFaceLayout
    {
        public string socketId;
        /// <summary>"Fixed" (default) | "Reconfigurable" (Fold / Cut are rejected by the W3 validation).</summary>
        public string kind = DoorKinds.Fixed;
        public string type = "Standard";
        public bool enabled = true;
        public bool discovered;
        public bool powered = true;
        public string passes = nameof(DoorPasses.Both);
        public float maxObjectSize;
    }
}
