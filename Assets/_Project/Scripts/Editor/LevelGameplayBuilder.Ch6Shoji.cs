using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        const string ShojiPaperLitName = "MAT_Greybox_Ch6_ShojiLit";
        const string ShojiPaperDarkName = "MAT_Greybox_Ch6_ShojiDark";
        const string ShojiInkName = "MAT_Greybox_Ch6_ShojiInk";
        const string ShojiWoodName = "MAT_Greybox_Ch6_ShojiWood";
        const string LampPaperName = "MAT_Greybox_Ch6_LampPaper";

        /// <summary>
        /// Ch6 P2 §7.4: per shoji a paper panel <c>InteractionPoints/Shoji_&lt;id&gt;</c> (BoxCollider = the paper +
        /// <see cref="ShojiPanel"/>; renderers <c>_Paper</c>, <c>_Frame_L/R/T/B</c>, <c>_Kumiko_*</c>), per lamp socket a
        /// stand <c>InteractionPoints/LampSocket_&lt;id&gt;</c> (BoxCollider + <see cref="LampSocket"/>, renderer
        /// <c>_Stand</c>), per lamp <c>Lamp_&lt;id&gt;</c> on its stand or on its room's floor (BoxCollider +
        /// <see cref="ShojiLamp"/>, renderers <c>_Base</c>, <c>_Paper</c>, <c>_Top</c>, <c>_Handle</c>, a warm point
        /// light), and the <c>Shoji</c> scene object. Only in levels with lamps / sockets / shoji: other scenes stay
        /// byte-identical.
        /// </summary>
        static void BuildCh6Shoji(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasShoji) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material dark = ShojiUnlit(ShojiPaperDarkName, Color.Lerp(NullSpacePalette.Ivory, NullSpacePalette.Navy, 0.35f));
            Material lit = ShojiUnlit(ShojiPaperLitName, new Color(1f, 0.82f, 0.56f));
            Material ink = ShojiUnlit(ShojiInkName, new Color(0.16f, 0.12f, 0.2f));
            Material wood = FootprintLit(ShojiWoodName, new Color(0.45f, 0.3f, 0.2f));
            Material lampPaper = ShojiUnlit(LampPaperName, new Color(1f, 0.76f, 0.48f)); // amber #FFC27A: light sources only

            var stands = new Dictionary<string, Transform>();
            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                Transform parent = points != null ? points : roomRoot;
                foreach (ShojiLayout s in room.shoji ?? new List<ShojiLayout>())
                    BuildShojiPanel(room, s, parent, cube, dark, wood);
                foreach (LampSocketLayout s in room.lampSockets ?? new List<LampSocketLayout>())
                    stands[s.id] = BuildLampStand(s, parent, cube, wood);
            }
            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (LampLayout l in room.lamps ?? new List<LampLayout>())
                {
                    Transform lamp = BuildLamp(l, cube, wood, lampPaper);
                    if (!string.IsNullOrEmpty(l.socket) && stands.TryGetValue(l.socket, out Transform stand))
                    {
                        lamp.SetParent(stand, false);
                        lamp.localPosition = Vector3.up * LampSocket.TopHeight;
                    }
                    else
                    {
                        lamp.SetParent(points != null ? points : roomRoot, false);
                        lamp.localPosition = l.position;
                        lamp.localRotation = Quaternion.Euler(0f, l.yaw, 0f);
                    }
                }
            }

            var system = new GameObject(ShojiSystem.ObjectName).AddComponent<ShojiSystem>();
            system.Graph = ctx.Graph;
            system.PaperLit = lit;
            system.PaperDark = dark;
            system.Ink = ink;
        }

        static void BuildShojiPanel(RoomLayout room, ShojiLayout s, Transform parent, Mesh cube, Material paper, Material wood)
        {
            s.LocalFrame(room, out Vector3 center, out Vector3 normal, out _, out Vector3 up);
            var go = new GameObject("Shoji_" + s.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.LookRotation(normal, up);
            float proud = LevelLayout.ShojiProud;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, -proud * 0.5f);
            box.size = new Vector3(s.width, s.height, proud);
            go.AddComponent<ShojiPanel>().Configure(s.id, s.width, s.height, s.depth);

            Transform t = go.transform;
            LanternPart(t, $"Shoji_{s.id}_Paper", new Vector3(0f, 0f, -proud * 0.5f), new Vector3(s.width, s.height, proud * 0.5f), cube, paper, false);
            const float bar = 0.07f;
            float fz = -proud - 0.005f;
            LanternPart(t, $"Shoji_{s.id}_Frame_L", new Vector3(-s.width * 0.5f + bar * 0.5f, 0f, fz), new Vector3(bar, s.height, 0.03f), cube, wood, false);
            LanternPart(t, $"Shoji_{s.id}_Frame_R", new Vector3(s.width * 0.5f - bar * 0.5f, 0f, fz), new Vector3(bar, s.height, 0.03f), cube, wood, false);
            LanternPart(t, $"Shoji_{s.id}_Frame_T", new Vector3(0f, s.height * 0.5f - bar * 0.5f, fz), new Vector3(s.width, bar, 0.03f), cube, wood, false);
            LanternPart(t, $"Shoji_{s.id}_Frame_B", new Vector3(0f, -s.height * 0.5f + bar * 0.5f, fz), new Vector3(s.width, bar, 0.03f), cube, wood, false);
            // a sparse kumiko grid: one horizontal rail at two thirds, so the paper reads as shoji even in greybox
            LanternPart(t, $"Shoji_{s.id}_Kumiko_H", new Vector3(0f, s.height * (2f / 3f - 0.5f), fz), new Vector3(s.width, 0.025f, 0.02f), cube, wood, false);
        }

        static Transform BuildLampStand(LampSocketLayout s, Transform parent, Mesh cube, Material wood)
        {
            var go = new GameObject("LampSocket_" + s.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = s.position;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, LampSocket.TopHeight * 0.5f, 0f);
            box.size = new Vector3(LevelLayout.LampSocketSide, LampSocket.TopHeight, LevelLayout.LampSocketSide);
            go.AddComponent<LampSocket>().Configure(s.id);
            LanternPart(go.transform, $"LampSocket_{s.id}_Stand", new Vector3(0f, LampSocket.TopHeight * 0.5f, 0f),
                new Vector3(LevelLayout.LampSocketSide, LampSocket.TopHeight, LevelLayout.LampSocketSide), cube, wood, true);
            return go.transform;
        }

        static Transform BuildLamp(LampLayout l, Mesh cube, Material wood, Material paper)
        {
            var go = new GameObject("Lamp_" + l.id);
            float side = LevelLayout.LampSide, h = LevelLayout.LampHeight;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, h * 0.5f, 0f);
            box.size = new Vector3(side, h, side);
            go.AddComponent<ShojiLamp>().Configure(l.id);
            Transform t = go.transform;
            LanternPart(t, $"Lamp_{l.id}_Base", new Vector3(0f, 0.03f, 0f), new Vector3(side, 0.06f, side), cube, wood, true);
            LanternPart(t, $"Lamp_{l.id}_Paper", new Vector3(0f, 0.22f, 0f), new Vector3(side * 0.82f, 0.32f, side * 0.82f), cube, paper, false);
            LanternPart(t, $"Lamp_{l.id}_Top", new Vector3(0f, 0.41f, 0f), new Vector3(side, 0.05f, side), cube, wood, true);
            LanternPart(t, $"Lamp_{l.id}_Handle", new Vector3(0f, 0.47f, 0f), new Vector3(side * 0.7f, 0.04f, 0.03f), cube, wood, true);
            var lightGo = new GameObject($"Lamp_{l.id}_Light");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.76f, 0.48f);
            light.range = 3f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;
            return t;
        }

        static Material ShojiUnlit(string name, Color color)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
