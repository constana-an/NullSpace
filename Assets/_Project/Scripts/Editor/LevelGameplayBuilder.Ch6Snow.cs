using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        const string SnowMaterialName = "MAT_Greybox_Ch6_Snow";
        const string BucketWoodMaterialName = "MAT_Greybox_Ch6_BucketWood";
        const string BucketSnowMaterialName = "MAT_Greybox_Ch6_BucketSnow";
        const string BucketMarkMaterialName = "MAT_Greybox_Ch6_BucketMark";
        const string RopeMaterialName = "MAT_Greybox_Ch6_Rope";

        /// <summary>Rope thickness (m) of the greybox rig.</summary>
        public const float RopeThickness = 0.035f;
        /// <summary>How far below the ceiling the pulleys hang (m).</summary>
        public const float PulleyBelowCeiling = 0.35f;

        /// <summary>
        /// Ch6 P2 §8.5: per bucket the rig <c>InteractionPoints/SnowBucket_&lt;id&gt;</c> (no colliders: <c>_Body</c> with walls,
        /// <c>_Snow</c> and the red <c>_Mark</c>; <c>_PulleyA</c> over the bucket, <c>_PulleyB</c> over the platform hook, a
        /// <c>_Beam</c> between them under the ceiling, ropes <c>_RopeA</c> / <c>_RopeB</c> / <c>_RopeC</c>) and its pull handle
        /// <c>InteractionPoints/SnowLever_&lt;id&gt;</c> (BoxCollider + <see cref="SnowLever"/>, <c>_Handle</c>, <c>_Cord</c>); plus the
        /// <c>Snow</c> scene object. Only in levels with snow: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh6Snow(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasSnow) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material wood = FootprintLit(BucketWoodMaterialName, new Color(0.45f, 0.31f, 0.2f));
            Material snow = FootprintLit(BucketSnowMaterialName, new Color(0.95f, 0.97f, 1f));
            Material mark = GreyboxLevelStyle.GetOrCreateShaderMaterial(BucketMarkMaterialName, "Universal Render Pipeline/Unlit");
            mark.SetColor("_BaseColor", NullSpacePalette.SignalRed);
            EditorUtility.SetDirty(mark);
            Material rope = FootprintLit(RopeMaterialName, new Color(0.72f, 0.62f, 0.45f));

            foreach (RoomLayout room in level.rooms)
            {
                if (room.snowBuckets == null || room.snowBuckets.Count == 0 || !ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot))
                    continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (SnowBucketLayout b in room.snowBuckets)
                    BuildBucket(room, b, points != null ? points : roomRoot, cube, wood, snow, mark, rope);
            }

            var system = new GameObject(SnowSystem.ObjectName).AddComponent<SnowSystem>();
            system.Graph = ctx.Graph;
            system.SnowMaterial = SnowParticleMaterial();
        }

        static void BuildBucket(RoomLayout room, SnowBucketLayout b, Transform parent, Mesh cube, Material wood, Material snow,
            Material mark, Material rope)
        {
            string p = "SnowBucket_" + b.id;
            var root = new GameObject(p).transform;
            root.SetParent(parent, false);
            root.localPosition = b.position;

            var body = new GameObject(p + "_Body").transform;
            body.SetParent(root, false);
            float side = LevelLayout.BucketSide, h = LevelLayout.BucketHeight, t = 0.06f;
            LanternPart(body, p + "_Bottom", new Vector3(0f, t * 0.5f, 0f), new Vector3(side, t, side), cube, wood, true);
            LanternPart(body, p + "_WallN", new Vector3(0f, h * 0.5f, side * 0.5f - t * 0.5f), new Vector3(side, h, t), cube, wood, true);
            LanternPart(body, p + "_WallS", new Vector3(0f, h * 0.5f, -side * 0.5f + t * 0.5f), new Vector3(side, h, t), cube, wood, true);
            LanternPart(body, p + "_WallE", new Vector3(side * 0.5f - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, side - 2f * t), cube, wood, true);
            LanternPart(body, p + "_WallW", new Vector3(-side * 0.5f + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, side - 2f * t), cube, wood, true);
            Renderer snowFill = LanternPart(body, p + "_Snow", new Vector3(0f, t, 0f), new Vector3(side - 2f * t - 0.01f, 0.001f, side - 2f * t - 0.01f), cube, snow, false);
            snowFill.gameObject.SetActive(false);
            // The mark: a red band round the outside at the fill line (the snow reaches it exactly when the bucket is full).
            var markRoot = new GameObject(p + "_Mark").transform;
            markRoot.SetParent(body, false);
            float markY = t + (h - 0.12f) + 0.0f;
            const float band = 0.04f, outset = 0.006f;
            LanternPart(markRoot, p + "_MarkN", new Vector3(0f, markY, side * 0.5f + outset), new Vector3(side, band, 0.01f), cube, mark, false);
            LanternPart(markRoot, p + "_MarkS", new Vector3(0f, markY, -side * 0.5f - outset), new Vector3(side, band, 0.01f), cube, mark, false);
            LanternPart(markRoot, p + "_MarkE", new Vector3(side * 0.5f + outset, markY, 0f), new Vector3(0.01f, band, side), cube, mark, false);
            LanternPart(markRoot, p + "_MarkW", new Vector3(-side * 0.5f - outset, markY, 0f), new Vector3(0.01f, band, side), cube, mark, false);
            LanternPart(body, p + "_Bail", new Vector3(0f, h + 0.08f, 0f), new Vector3(side * 0.9f, 0.03f, 0.03f), cube, rope, false);

            // Pulleys under the ceiling: one over the bucket, one over the platform's hook; a beam between them.
            float pulleyY = room.size.y - PulleyBelowCeiling;
            PlatformLayout platform = room.platforms?.Find(x => x != null && x.id == b.platform);
            Vector3 hook = platform != null
                ? platform.center + Vector3.up * (platform.size.y * 0.5f) + PlatformHookLocal(platform) // room-local at stop 0
                : b.position;
            Vector3 pulleyA = new Vector3(b.position.x, pulleyY, b.position.z);
            Vector3 pulleyB = new Vector3(hook.x, pulleyY, hook.z);
            LanternPart(root, p + "_PulleyA", pulleyA - b.position, new Vector3(0.22f, 0.22f, 0.08f), cube, wood, false);
            LanternPart(root, p + "_PulleyB", pulleyB - b.position, new Vector3(0.22f, 0.22f, 0.08f), cube, wood, false);
            Renderer beam = LanternPart(root, p + "_Beam", Vector3.zero, new Vector3(0.1f, 0.1f, 1f), cube, wood, true);
            StretchLocal(beam.transform, pulleyA - b.position + Vector3.up * 0.17f, pulleyB - b.position + Vector3.up * 0.17f, 0.12f);
            Renderer ropeA = LanternPart(root, p + "_RopeA", Vector3.zero, new Vector3(RopeThickness, RopeThickness, 1f), cube, rope, false);
            StretchLocal(ropeA.transform, pulleyA - b.position, new Vector3(0f, h + 0.08f, 0f), 0f);
            Renderer ropeB = LanternPart(root, p + "_RopeB", Vector3.zero, new Vector3(RopeThickness, RopeThickness, 1f), cube, rope, false);
            StretchLocal(ropeB.transform, pulleyA - b.position + Vector3.up * 0.11f, pulleyB - b.position + Vector3.up * 0.11f, 0f);
            Renderer ropeC = LanternPart(root, p + "_RopeC", Vector3.zero, new Vector3(RopeThickness, RopeThickness, 1f), cube, rope, false);
            StretchLocal(ropeC.transform, pulleyB - b.position, hook - b.position, 0f);

            // The pull handle on its cord.
            var lever = new GameObject("SnowLever_" + b.id);
            lever.transform.SetParent(parent, false);
            lever.transform.localPosition = b.lever;
            var collider = lever.AddComponent<BoxCollider>();
            collider.size = Vector3.one * LevelLayout.SnowLeverSize;
            var handle = new GameObject($"SnowLever_{b.id}_Grip").transform;
            handle.SetParent(lever.transform, false);
            LanternPart(handle, $"SnowLever_{b.id}_Handle", Vector3.zero, new Vector3(0.22f, 0.05f, 0.05f), cube, mark, false);
            LanternPart(handle, $"SnowLever_{b.id}_Knot", new Vector3(0f, 0.06f, 0f), new Vector3(0.05f, 0.08f, 0.05f), cube, rope, false);
            float cord = room.size.y - b.lever.y - 0.1f;
            LanternPart(lever.transform, $"SnowLever_{b.id}_Cord", new Vector3(0f, 0.1f + cord * 0.5f, 0f),
                new Vector3(RopeThickness * 0.7f, cord, RopeThickness * 0.7f), cube, rope, false);
            lever.AddComponent<SnowLever>().Configure(b.id, handle);
        }

        /// <summary>A unit-Z box stretched from <paramref name="a"/> to <paramref name="b"/> (parent-local), plus <paramref name="extra"/> at each end.</summary>
        static void StretchLocal(Transform part, Vector3 a, Vector3 b, float extra)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) { part.localScale = new Vector3(part.localScale.x, part.localScale.y, 0.001f); return; }
            part.localPosition = (a + b) * 0.5f;
            part.localRotation = Quaternion.LookRotation(d / length, Mathf.Abs(d.y) > 0.9f * length ? Vector3.forward : Vector3.up);
            part.localScale = new Vector3(part.localScale.x, part.localScale.y, length + 2f * extra);
        }

        static Material SnowParticleMaterial()
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(SnowMaterialName, "Universal Render Pipeline/Particles/Unlit");
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.9f));
            MakeTransparent(mat);
            return mat;
        }
    }
}
