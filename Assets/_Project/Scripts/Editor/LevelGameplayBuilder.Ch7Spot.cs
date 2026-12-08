using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        /// <summary>
        /// Ch7 stage machinery §3: per follow spot <c>InteractionPoints/FollowSpot_&lt;id&gt;</c> (BoxCollider + <see cref="FollowSpot"/>;
        /// renderers <c>_Base</c>, pivot <c>_Head</c> with <c>_Lamp</c> / <c>_Lens</c>), the sensors' required colours, and a
        /// <see cref="LightBeamSystem"/> when the level has none (no sun). Only in levels with follow spots or coloured
        /// sensors: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh7Spots(LevelLayout level, LevelBuildContext ctx)
        {
            bool coloured = level.rooms.Any(r => r.fixtures != null && r.fixtures.Any(f => f != null && f.IsSensor && !string.IsNullOrEmpty(f.color)));
            if (!level.HasFollowSpots && !coloured) return;
            foreach (LightSensor sensor in Object.FindObjectsByType<LightSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (RoomLayout room in level.rooms)
                    foreach (FixtureLayout f in room.fixtures ?? new List<FixtureLayout>())
                        if (f != null && f.IsSensor && f.id == sensor.Id)
                        {
                            sensor.SetRequiredColor(f.color);
                            if (string.IsNullOrEmpty(f.color) || sensor.Room == null) continue;
                            // concept §5.2 / §6: a sensor that wants a colour shows it while dark (greybox: the gel's own
                            // colour, paled), so the player can match the gel to it; lit keeps the common bright look.
                            RoomSensor data = sensor.Room.Sensors.FirstOrDefault(s => s.Id == sensor.Id);
                            sensor.Configure(sensor.Room, data,
                                GreyboxLevelStyle.GetOrCreateUnlitMaterial($"MAT_Greybox_SensorOff_{f.color}",
                                    Color.Lerp(ItemColor("gel", f.color), NullSpacePalette.Ivory, 0.25f)),
                                GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_SensorLit", NullSpacePalette.Peach * 3f));
                        }
            if (!level.HasFollowSpots) return;

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material body = FootprintLit("MAT_Greybox_Ch7_SpotBody", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.15f));
            Material lens = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch7_SpotLens", new Color(1f, 0.95f, 0.85f));
            foreach (RoomLayout room in level.rooms)
            {
                if (room.followSpots == null || room.followSpots.Count == 0) continue;
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (FollowSpotLayout s in room.followSpots)
                {
                    var go = new GameObject("FollowSpot_" + s.id);
                    go.transform.SetParent(points != null ? points : roomRoot, false);
                    go.transform.localPosition = s.position;
                    var box = go.AddComponent<BoxCollider>();
                    box.size = LevelLayout.FollowSpotSize;
                    LanternPart(go.transform, $"FollowSpot_{s.id}_Base", new Vector3(0f, -0.2f, 0f), new Vector3(0.3f, 0.1f, 0.3f), cube, body, true);
                    var head = new GameObject($"FollowSpot_{s.id}_Head").transform;
                    head.SetParent(go.transform, false);
                    LanternPart(head, $"FollowSpot_{s.id}_Lamp", Vector3.zero, new Vector3(0.22f, 0.22f, 0.42f), cube, body, true);
                    LanternPart(head, $"FollowSpot_{s.id}_Lens", new Vector3(0f, 0f, 0.215f), new Vector3(0.16f, 0.16f, 0.01f), cube, lens, false);
                    head.localRotation = Quaternion.LookRotation(s.aims[s.initialAim].LocalDirection, Vector3.up);
                    go.AddComponent<FollowSpot>().Configure(s.id, s.aims.Select(a => a.LocalDirection).ToList(), s.initialAim, s.gelSlot, head);
                }
            }
            if (Object.FindAnyObjectByType<LightBeamSystem>() == null)
            {
                Material material = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Greybox_LightBeam", "NullSpace/SHD_LightBeam");
                material.SetColor("_BaseColor", new Color(NullSpacePalette.Peach.r, NullSpacePalette.Peach.g, NullSpacePalette.Peach.b, 0.22f));
                new GameObject("LightBeams").AddComponent<LightBeamSystem>().Configure(ctx.Graph, Vector3.down, material);
            }
        }
    }
}
