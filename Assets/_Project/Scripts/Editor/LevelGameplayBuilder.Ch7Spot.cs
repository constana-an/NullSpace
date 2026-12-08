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
                    BuildSpotMounts(room, s, go.transform, cube, body);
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

        /// <summary>
        /// Slice batch 2 ("put the gel port on the lamp"): a hanger rod from the base up to the ceiling
        /// (<c>FollowSpot_&lt;id&gt;_Hanger</c>), and for a gel port in the same room a brass bracket from the lamp's base
        /// down to the port (<c>_PortArm</c>, <c>_PortArmTop</c>) with a rim round the place point (<c>_PortRim_*</c>), so
        /// the gel reads as going into the lamp. Renderers only, no colliders (the slot keeps only its own box).
        /// </summary>
        static void BuildSpotMounts(RoomLayout room, FollowSpotLayout s, Transform spot, Mesh cube, Material body)
        {
            const float rod = 0.04f, baseY = -0.2f;
            if (room.ceiling)
            {
                float from = baseY + 0.05f, length = room.size.y - s.position.y - from;
                if (length > 0.05f)
                    LanternPart(spot, $"FollowSpot_{s.id}_Hanger", new Vector3(0f, from + length * 0.5f, 0f), new Vector3(rod, length, rod), cube, body, true);
            }
            ItemSlotLayout port = (room.itemSlots ?? new List<ItemSlotLayout>()).FirstOrDefault(x => x != null && x.id == s.gelSlot);
            if (port == null) return;
            Material brass = FootprintLit("MAT_Greybox_Ch7_StageFrame", StageFrameColor);
            Vector3 rel = port.position - s.position;
            Vector3 size = port.Size;
            float half = Mathf.Min(size.x, size.z) * 0.4f, rim = 0.015f; // lower than a gel, so the colour shows
            Vector3 rimCenter = rel + Vector3.up * (rim * 0.5f);
            LanternPart(spot, $"FollowSpot_{s.id}_PortRim_N", rimCenter + new Vector3(0f, 0f, half), new Vector3(half * 2f + 0.02f, rim, 0.02f), cube, brass, true);
            LanternPart(spot, $"FollowSpot_{s.id}_PortRim_S", rimCenter + new Vector3(0f, 0f, -half), new Vector3(half * 2f + 0.02f, rim, 0.02f), cube, brass, true);
            LanternPart(spot, $"FollowSpot_{s.id}_PortRim_E", rimCenter + new Vector3(half, 0f, 0f), new Vector3(0.02f, rim, half * 2f), cube, brass, true);
            LanternPart(spot, $"FollowSpot_{s.id}_PortRim_W", rimCenter + new Vector3(-half, 0f, 0f), new Vector3(0.02f, rim, half * 2f), cube, brass, true);
            // the arm rises from the rim edge nearest the lamp to the base's height, then runs in under the base
            var flat = new Vector2(rel.x, rel.z);
            if (flat.magnitude < 1e-3f) return;
            Vector2 toLamp = -flat.normalized;
            Vector2 edge = flat + toLamp * half;
            float rise = baseY - rel.y;
            if (rise > 0.02f)
                LanternPart(spot, $"FollowSpot_{s.id}_PortArm", new Vector3(edge.x, rel.y + rise * 0.5f, edge.y), new Vector3(0.03f, rise, 0.03f), cube, brass, true);
            Renderer top = LanternPart(spot, $"FollowSpot_{s.id}_PortArmTop", new Vector3(edge.x * 0.5f, baseY, edge.y * 0.5f),
                new Vector3(0.03f, 0.03f, edge.magnitude), cube, brass, true);
            top.transform.localRotation = Quaternion.LookRotation(new Vector3(edge.x, 0f, edge.y), Vector3.up);
        }
    }
}
