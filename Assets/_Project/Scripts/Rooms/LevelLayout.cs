using System;
using System.Collections.Generic;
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

            interactables ??= new List<InteractableLayout>();
            foreach (var item in interactables)
            {
                if (string.IsNullOrEmpty(item.id))
                    throw new FormatException("Interactable is missing 'id'.");
                if (item.type != InteractableLayout.DebugToggleType)
                    throw new FormatException($"Interactable '{item.id}' has unknown type '{item.type}'.");
            }
        }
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
        /// <summary>World position of the room pivot (centre of the floor's top surface).</summary>
        public Vector3 position;
        /// <summary>Interior dimensions in metres: x = width, y = wall height, z = depth.</summary>
        public Vector3 size;
        public float wallThickness = 0.25f;
        /// <summary>Close the top of the room. Needed for walking on any surface once gravity can change.</summary>
        public bool ceiling;
        public List<DoorLayout> doors = new List<DoorLayout>();

        public void Validate()
        {
            if (string.IsNullOrEmpty(roomId))
                throw new FormatException("Room is missing 'roomId'.");
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive size {size}.");
            if (wallThickness <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive wallThickness.");

            doors ??= new List<DoorLayout>();
            foreach (var door in doors)
                door.Validate(this);
        }
    }

    public enum WallSide
    {
        North, // +Z
        South, // -Z
        East,  // +X
        West   // -X
    }

    [Serializable]
    public class DoorLayout
    {
        public const float StandardOpening = 2.2f;

        public string socketId;
        /// <summary>"North" | "South" | "East" | "West".</summary>
        public string wall;
        /// <summary>Offset of the door centre along the wall: along +X for North/South, along +Z for East/West.</summary>
        public float offset;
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

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(socketId))
                throw new FormatException($"A door in room '{room.roomId}' is missing 'socketId'.");
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Door '{socketId}' has invalid dimensions.");

            var side = Side;
            float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            float halfOpening = width * 0.5f + frameThickness;
            if (Mathf.Abs(offset) + halfOpening > interiorLength * 0.5f)
                throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
            if (height + frameThickness > room.size.y)
                throw new FormatException($"Door '{socketId}' is taller than the walls of '{room.roomId}'.");
        }
    }
}
