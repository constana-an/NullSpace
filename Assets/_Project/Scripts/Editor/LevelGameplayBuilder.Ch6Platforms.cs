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
        const string PlatformDeckMaterialName = "MAT_Greybox_Ch6_PlatformDeck";
        const string PlatformRimMaterialName = "MAT_Greybox_Ch6_PlatformRim";

        /// <summary>
        /// Ch6 P2 §8.0: per platform <c>InteractionPoints/Platform_&lt;id&gt;</c> (BoxCollider + kinematic Rigidbody +
        /// <see cref="MovingPlatform"/>, at its initial stop) with child renderers <c>_Deck</c> and four <c>_Rim*</c> bars, and
        /// <c>_Hook</c> when a snow bucket's rope ends on it; plus the <c>Platforms</c> scene object. Only in levels with
        /// <c>platforms</c>: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh6Platforms(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasPlatforms) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material deck = FootprintLit(PlatformDeckMaterialName, Color.Lerp(NullSpacePalette.Ivory, new Color(0.55f, 0.4f, 0.26f), 0.55f)); // planks
            Material rim = FootprintLit(PlatformRimMaterialName, NullSpacePalette.Navy);

            foreach (RoomLayout room in level.rooms)
            {
                if (room.platforms == null || room.platforms.Count == 0 || !ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot))
                    continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                foreach (PlatformLayout p in room.platforms)
                {
                    bool hooked = room.snowBuckets != null && room.snowBuckets.Exists(b => b != null && b.platform == p.id);
                    BuildPlatform(room, p, points != null ? points : roomRoot, cube, deck, rim, hooked);
                }
            }

            var system = new GameObject(PlatformSystem.ObjectName).AddComponent<PlatformSystem>();
            system.Graph = ctx.Graph;
        }

        static void BuildPlatform(RoomLayout room, PlatformLayout p, Transform parent, Mesh cube, Material deck, Material rim, bool hooked)
        {
            var go = new GameObject("Platform_" + p.id);
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<BoxCollider>();
            box.size = p.size;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var platform = go.AddComponent<MovingPlatform>();
            Vector3 zero = p.center + Vector3.up * (p.size.y * 0.5f);
            platform.Configure(p.id, room.roomId, zero, p.AxisVector, p.stops, p.initialStop, p.speed, p.drivenBy);

            Vector3 s = p.size;
            LanternPart(go.transform, $"Platform_{p.id}_Deck", Vector3.zero, s - new Vector3(0.002f, 0.002f, 0.002f), cube, deck, true);
            const float r = 0.06f;
            float y = s.y * 0.5f + 0.004f;
            LanternPart(go.transform, $"Platform_{p.id}_RimN", new Vector3(0f, y, s.z * 0.5f - r * 0.5f), new Vector3(s.x, 0.008f, r), cube, rim, false);
            LanternPart(go.transform, $"Platform_{p.id}_RimS", new Vector3(0f, y, -s.z * 0.5f + r * 0.5f), new Vector3(s.x, 0.008f, r), cube, rim, false);
            LanternPart(go.transform, $"Platform_{p.id}_RimE", new Vector3(s.x * 0.5f - r * 0.5f, y, 0f), new Vector3(r, 0.008f, s.z), cube, rim, false);
            LanternPart(go.transform, $"Platform_{p.id}_RimW", new Vector3(-s.x * 0.5f + r * 0.5f, y, 0f), new Vector3(r, 0.008f, s.z), cube, rim, false);
            if (hooked)
                LanternPart(go.transform, $"Platform_{p.id}_Hook", PlatformHookLocal(p), new Vector3(0.12f, 0.12f, 0.12f), cube, rim, false);
        }

        /// <summary>Where a bucket's rope ends on the platform (platform-local): the −X / −Z top corner, inset.</summary>
        public static Vector3 PlatformHookLocal(PlatformLayout p) =>
            new Vector3(-p.size.x * 0.5f + 0.15f, p.size.y * 0.5f + 0.06f, -p.size.z * 0.5f + 0.15f);
    }
}
