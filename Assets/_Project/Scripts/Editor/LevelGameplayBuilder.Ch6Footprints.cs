using System.Linq;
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
        const string FootprintMaterialName = "MAT_Greybox_Ch6_Footprint";
        const string LanternStoneMaterialName = "MAT_Greybox_Ch6_LanternStone";
        const string LanternFireMaterialName = "MAT_Greybox_Ch6_LanternFire";
        const string LanternBellMaterialName = "MAT_Greybox_Ch6_LanternBell";
        const string StartCircleMaterialName = "MAT_Greybox_Ch6_StartCircle";

        /// <summary>Segments of the start circle drawn on the snow.</summary>
        public const int StartCircleSegments = 32;

        /// <summary>
        /// Ch6 P2 §6.4: per trail a stone lantern <c>InteractionPoints/Lantern_&lt;id&gt;</c> (BoxCollider +
        /// <see cref="FootprintBell"/>, child renderers <c>_Base</c>, <c>_Post</c>, <c>_Fire</c>, <c>_Cap</c>, <c>_Bell</c>)
        /// and its start circle (<c>Lantern_&lt;id&gt;/StartCircle</c>, flat segments, no colliders), plus the
        /// <c>Footprints</c> scene object. Only in levels with <c>footprints</c>: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh6Footprints(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasFootprints) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material stone = FootprintLit(LanternStoneMaterialName, Color.Lerp(NullSpacePalette.Ivory, NullSpacePalette.Navy, 0.45f));
            Material bell = FootprintLit(LanternBellMaterialName, new Color(0.72f, 0.45f, 0.24f)); // copper
            Material fire = GreyboxLevelStyle.GetOrCreateShaderMaterial(LanternFireMaterialName, "Universal Render Pipeline/Unlit");
            fire.SetColor("_BaseColor", new Color(1f, 0.76f, 0.48f)); // amber #FFC27A (ArtBible ch6 §2: light sources only)
            EditorUtility.SetDirty(fire);
            Material circle = GreyboxLevelStyle.GetOrCreateShaderMaterial(StartCircleMaterialName, "Universal Render Pipeline/Unlit");
            circle.SetColor("_BaseColor", NullSpacePalette.Navy);
            EditorUtility.SetDirty(circle);

            foreach (RoomLayout room in level.rooms)
            {
                if (room.footprints == null || room.footprints.Count == 0 || !ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot))
                    continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (FootprintLayout f in room.footprints)
                    BuildLantern(f, points != null ? points : roomRoot, cube, stone, fire, bell, circle);
            }

            var system = new GameObject(FootprintSystem.ObjectName).AddComponent<FootprintSystem>();
            system.Graph = ctx.Graph;
            system.PrintMaterial = FootprintMaterial();
        }

        static void BuildLantern(FootprintLayout f, Transform parent, Mesh cube, Material stone, Material fire, Material bellMat, Material circleMat)
        {
            var go = new GameObject("Lantern_" + f.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = f.lantern;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.65f, 0f);
            box.size = new Vector3(LevelLayout.LanternBase, 1.3f, LevelLayout.LanternBase);

            LanternPart(go.transform, $"Lantern_{f.id}_Base", new Vector3(0f, 0.12f, 0f), new Vector3(0.6f, 0.24f, 0.6f), cube, stone, true);
            LanternPart(go.transform, $"Lantern_{f.id}_Post", new Vector3(0f, 0.5f, 0f), new Vector3(0.24f, 0.52f, 0.24f), cube, stone, true);
            LanternPart(go.transform, $"Lantern_{f.id}_Fire", new Vector3(0f, 0.9f, 0f), new Vector3(0.36f, 0.28f, 0.36f), cube, fire, false);
            LanternPart(go.transform, $"Lantern_{f.id}_Cap", new Vector3(0f, 1.14f, 0f), new Vector3(0.7f, 0.2f, 0.7f), cube, stone, true);
            // the bell hangs from the cap's corner that faces the room centre (its pivot at the top, so it swings)
            Vector3 toward = new Vector3(-f.lantern.x, 0f, -f.lantern.z);
            toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.forward;
            var pivot = new GameObject($"Lantern_{f.id}_BellPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1.04f, 0f) + toward * 0.3f;
            pivot.localRotation = Quaternion.LookRotation(toward, Vector3.up);
            LanternPart(pivot, $"Lantern_{f.id}_Bell", new Vector3(0f, -0.1f, 0f), new Vector3(0.14f, 0.18f, 0.14f), cube, bellMat, true);
            go.AddComponent<FootprintBell>().Configure(f.id, pivot);

            var ring = new GameObject("StartCircle").transform;
            ring.SetParent(go.transform, false);
            float r = LevelLayout.FootprintStartRadius;
            float segment = 2f * Mathf.PI * r / StartCircleSegments;
            for (int i = 0; i < StartCircleSegments; i++)
            {
                float a = (i + 0.5f) * 2f * Mathf.PI / StartCircleSegments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Renderer seg = LanternPart(ring, $"StartCircle_{i:00}", dir * r + Vector3.up * 0.003f,
                    new Vector3(0.05f, 0.004f, segment * 0.55f), cube, circleMat, false);
                seg.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir), Vector3.up);
            }
        }

        static Renderer LanternPart(Transform parent, string name, Vector3 localPosition, Vector3 scale, Mesh mesh, Material material, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        static Material FootprintLit(string name, Color color)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material FootprintMaterial()
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(FootprintMaterialName, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", new Color(0.173f, 0.145f, 0.275f, 0.9f));
            MakeTransparent(mat);
            return mat;
        }
    }
}
