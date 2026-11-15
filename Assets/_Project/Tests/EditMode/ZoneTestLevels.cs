using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch4 §0 test level: four 6×4×6 rooms on a touching 2×2 grid (outer boxes share faces, X3 allows that).
    /// Zone A = A1 (0,0,0) + A2 (0,0,−6.5); zone B = B1 (6.5,0,0) + B2 (6.5,0,−6.5).
    /// Doors per room: <c>_R</c> red (South −1.5), <c>_R2</c> red (South +1.5), <c>_F</c> fold (North −1.5),
    /// <c>_X</c> fixed (North +1.5), <c>_F2</c> fold (A: West, B: East). A1_Cut (East) ↔ B1_Cut (West) is a cut
    /// pair through the shared wall, owned by zone A. Initial links: A1_R↔A2_R, A1_X↔B1_X (fixed, crosses zones),
    /// folds B1_F↔B2_F then A1_F↔A2_F (JSON order). Zone A caps folds at 1, zone B at 2; the level-wide cap is 1.
    /// Sensor S_A (A1 floor) powers B2_X: the only cross-zone power edge (A → B).
    /// </summary>
    static class ZoneTestLevels
    {
        public const string LevelId = "Test_Zones";

        static RoomLayout Room(string id, float x, float z, bool westFold)
        {
            var room = new RoomLayout { roomId = id, position = new Vector3(x, 0f, z), size = new Vector3(6f, 4f, 6f) };
            string p = id.Substring("Room_".Length);
            room.doors.Add(new DoorLayout { socketId = p + "_R", wall = "South", offset = -1.5f, kind = DoorKinds.Reconfigurable });
            room.doors.Add(new DoorLayout { socketId = p + "_R2", wall = "South", offset = 1.5f, kind = DoorKinds.Reconfigurable });
            room.doors.Add(new DoorLayout { socketId = p + "_F", wall = "North", offset = -1.5f, kind = DoorKinds.Fold });
            room.doors.Add(new DoorLayout { socketId = p + "_X", wall = "North", offset = 1.5f });
            room.doors.Add(new DoorLayout { socketId = p + "_F2", wall = westFold ? "West" : "East", offset = 1.5f, kind = DoorKinds.Fold });
            return room;
        }

        public static LevelLayout Level()
        {
            RoomLayout a1 = Room("Room_A1", 0f, 0f, true), a2 = Room("Room_A2", 0f, -6.5f, true);
            RoomLayout b1 = Room("Room_B1", 6.5f, 0f, false), b2 = Room("Room_B2", 6.5f, -6.5f, false);
            a1.doors.Add(new DoorLayout { socketId = "A1_Cut", wall = "East", offset = -1.5f, kind = DoorKinds.Cut });
            b1.doors.Add(new DoorLayout { socketId = "B1_Cut", wall = "West", offset = -1.5f, kind = DoorKinds.Cut });
            a1.fixtures.Add(new FixtureLayout
            {
                id = "S_A", type = FixtureLayout.SensorType, face = "Floor", center = new Vector3(1.5f, 0f, 1.5f),
                powers = new List<string> { "B2_X" }
            });
            var level = new LevelLayout
            {
                levelId = LevelId,
                maxActiveFolds = 1,
                rooms = new List<RoomLayout> { a1, a2, b1, b2 },
                zones = new List<ZoneLayout>
                {
                    new ZoneLayout
                    {
                        id = "A", nameKey = "zone.test.a", rooms = new List<string> { "Room_A1", "Room_A2" }, maxActiveFolds = 1,
                        checkpoints = new List<CheckpointLayout>
                        {
                            new CheckpointLayout { id = "cp_a", roomId = "Room_A1", center = new Vector3(0f, 0f, -1f),
                                size = new Vector3(2f, 2f, 2f), spawn = new Vector3(0f, 0f, -1f), yaw = 90f }
                        }
                    },
                    new ZoneLayout
                    {
                        id = "B", rooms = new List<string> { "Room_B1", "Room_B2" }, maxActiveFolds = 2,
                        checkpoints = new List<CheckpointLayout>
                        {
                            new CheckpointLayout { id = "cp_b", roomId = "Room_B1", center = Vector3.zero,
                                size = new Vector3(2f, 2f, 2f), spawn = Vector3.zero }
                        }
                    }
                }
            };
            level.connections.Add(new ConnectionLayout { a = "A1_R", b = "A2_R" });
            level.connections.Add(new ConnectionLayout { a = "A1_X", b = "B1_X" });
            level.connections.Add(new ConnectionLayout { a = "B1_F", b = "B2_F" });
            level.connections.Add(new ConnectionLayout { a = "A1_F", b = "A2_F" });
            level.cuts.Add(new ConnectionLayout { a = "A1_Cut", b = "B1_Cut", zone = "A" });
            return level;
        }

        public static RoomLayout RoomById(LevelLayout level, string id) => level.rooms.Find(r => r.roomId == id);
        public static DoorLayout Door(LevelLayout level, string socketId)
        {
            foreach (RoomLayout room in level.rooms)
                foreach (DoorLayout door in room.doors)
                    if (door.socketId == socketId) return door;
            return null;
        }

        /// <summary>A validated graph of <see cref="Level"/> with every socket discovered.</summary>
        public static RoomGraph DiscoveredGraph(LevelLayout level = null)
        {
            level ??= Level();
            level.Validate();
            RoomGraph graph = RoomGraph.FromLayout(level);
            foreach (RoomNode room in graph.Rooms) graph.DiscoverRoom(room.RoomId);
            return graph;
        }
    }
}
