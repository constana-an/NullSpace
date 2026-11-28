using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        /// <summary>Name of the runtime anchor of a standing door under its room's InteractionPoints.</summary>
        public const string StandingDoorPrefix = "StandingDoor_";

        /// <summary>
        /// Ch6 §3.4 (W3): standing doors, only in levels with <c>standingDoors</c>. The frame halves, the two back-to-back
        /// membranes and both sockets come from <see cref="GreyboxRoomBuilder"/> (they are ordinary room parts); this adds
        /// one <see cref="StandingDoor"/> per door at <c>InteractionPoints/StandingDoor_&lt;id&gt;</c> (sill midpoint,
        /// forward = +facing) wired to the two membranes' colliders and renderers.
        /// </summary>
        static void BuildCh6StandingDoors(LevelLayout level, LevelBuildContext ctx)
        {
            foreach (RoomLayout room in level.rooms)
            {
                if (room.standingDoors == null || room.standingDoors.Count == 0) continue;
                Transform root = ctx.Rooms[room.roomId];
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                Transform collision = root.Find(GreyboxRoomBuilder.CollisionName);
                Transform interaction = root.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (StandingDoorLayout sd in room.standingDoors)
                {
                    var go = new GameObject(StandingDoorPrefix + sd.id);
                    go.transform.SetParent(interaction, false);
                    go.transform.localPosition = sd.center;
                    go.transform.localRotation = Quaternion.LookRotation(sd.FacingVector, Vector3.up);
                    string front = sd.FaceDoor(false).socketId, back = sd.FaceDoor(true).socketId;
                    string fm = GreyboxRoomBuilder.MembranePrefix + front, bm = GreyboxRoomBuilder.MembranePrefix + back;
                    go.AddComponent<StandingDoor>().Configure(sd.id, front, back,
                        collision.Find(fm).GetComponent<Collider>(), collision.Find(bm).GetComponent<Collider>(),
                        geometry.Find(fm).GetComponent<Renderer>(), geometry.Find(bm).GetComponent<Renderer>());
                }
            }
        }
    }
}
