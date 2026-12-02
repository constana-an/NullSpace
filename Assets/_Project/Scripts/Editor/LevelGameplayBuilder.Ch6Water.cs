using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        const string WaterSurfaceMaterialName = "MAT_Greybox_Ch6_WaterSurface";
        const string WaterDeepMaterialName = "MAT_Greybox_Ch6_WaterDeep";
        const string WaterMirrorMaterialName = "MAT_Greybox_Ch6_WaterMirror";
        const string WaterRippleMaterialName = "MAT_Greybox_Ch6_WaterRipple";
        const string WaterLineMaterialName = "MAT_Greybox_Ch6_WaterLine";
        const string WaterMetalMaterialName = "MAT_Greybox_Ch6_WaterMetal";
        const string WaterHandleMaterialName = "MAT_Greybox_Ch6_WaterHandle";
        const string WaterEdgeMaterialName = "MAT_Greybox_Ch6_WaterEdge";
        const int RippleStrips = 7;

        /// <summary>
        /// Ch6 P2 §9.7: per pool <c>InteractionPoints/Pool_&lt;id&gt;</c> (<c>_Solid</c> = <see cref="PoolWater"/>, the only
        /// collider; the rest are renderers: <c>_Deep</c>, <c>_Surface</c>, <c>_Ripples</c>, <c>_Mirror</c>, <c>_Line</c>), per
        /// valve <c>PoolValve_&lt;id&gt;</c> and per inlet <c>PoolInlet_&lt;id&gt;</c> (BoxCollider + component) with its
        /// <c>_Spout</c>; plus the <c>Water</c> scene object. Only in levels with pools: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh6Water(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasWater) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);

            Material surface = WaterUnlit(WaterSurfaceMaterialName, new Color(0.28f, 0.5f, 0.6f, 0.62f), true);
            Material ripple = WaterUnlit(WaterRippleMaterialName, new Color(0.86f, 0.95f, 1f, 0.75f), true);
            Material line = WaterUnlit(WaterLineMaterialName, new Color(0.12f, 0.32f, 0.42f), false);
            Material deep = WaterUnlit(WaterDeepMaterialName, new Color(0.03f, 0.09f, 0.14f, 0.55f), true);
            Material metal = FootprintLit(WaterMetalMaterialName, new Color(0.3f, 0.33f, 0.36f));
            Material handle = FootprintLit(WaterHandleMaterialName, NullSpacePalette.SignalRed);
            Material mirror = GreyboxLevelStyle.GetOrCreateShaderMaterial(WaterMirrorMaterialName, "NullSpace/SHD_School_Mirror");
            mirror.SetColor("_Tint", new Color(0.62f, 0.76f, 0.82f, 1f));
            mirror.SetColor("_FallbackColor", new Color(0.2f, 0.36f, 0.44f, 1f));
            mirror.SetColor("_SheenColor", new Color(1f, 1f, 1f, 0f));
            EditorUtility.SetDirty(mirror);
            Material edge = WaterUnlit(WaterEdgeMaterialName, NullSpacePalette.Navy, false);

            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                Transform parent = points != null ? points : roomRoot;
                foreach (PoolLayout pool in room.pools)
                    BuildPool(pool, parent, cube, surface, deep, ripple, mirror, line);
                if (room.pools.Count > 0)
                    foreach (FixtureLayout fixture in room.fixtures)
                        if (fixture.type == FixtureLayout.BlockType)
                            BuildFixtureEdge(fixture, parent, cube, edge);
                foreach (PoolValveLayout valve in room.poolValves)
                {
                    Transform root = WaterHandle("PoolValve_" + valve.id, valve.position, parent);
                    root.gameObject.AddComponent<PoolValve>().Configure(valve.id);
                    Transform wheel = new GameObject($"PoolValve_{valve.id}_Wheel").transform;
                    wheel.SetParent(root, false);
                    for (int i = 0; i < 3; i++)
                    {
                        Renderer spoke = LanternPart(wheel, $"PoolValve_{valve.id}_Spoke{i}", Vector3.zero,
                            new Vector3(0.4f, 0.06f, 0.06f), cube, handle, true);
                        spoke.transform.localRotation = Quaternion.Euler(0f, 0f, 60f * i);
                    }
                    LanternPart(root, $"PoolValve_{valve.id}_Hub", Vector3.zero, new Vector3(0.12f, 0.12f, 0.3f), cube, metal, true);
                }
                foreach (PoolInletLayout inlet in room.poolInlets)
                {
                    string p = "PoolInlet_" + inlet.id;
                    Transform root = WaterHandle(p, inlet.position, parent);
                    root.gameObject.AddComponent<PoolInlet>().Configure(inlet.id);
                    LanternPart(root, p + "_Plate", Vector3.zero, new Vector3(0.22f, 0.22f, 0.1f), cube, metal, true);
                    LanternPart(root, p + "_Lever", Vector3.back * 0.1f, new Vector3(0.34f, 0.06f, 0.06f), cube, handle, true);
                    Transform spout = new GameObject(p + "_Spout").transform;
                    spout.SetParent(parent, false);
                    spout.localPosition = inlet.spout;
                    LanternPart(spout, p + "_Pipe", Vector3.up * 0.1f, new Vector3(0.2f, 0.2f, 0.2f), cube, metal, true);
                    LanternPart(spout, p + "_Stream", Vector3.down * 0.2f, new Vector3(0.12f, 0.4f, 0.12f), cube, ripple, false)
                        .gameObject.SetActive(inlet.open);
                }
            }

            var system = new GameObject(WaterSystem.ObjectName).AddComponent<WaterSystem>();
            system.Graph = ctx.Graph;
        }

        static void BuildPool(PoolLayout pool, Transform parent, Mesh cube, Material surface, Material deep, Material ripple,
            Material mirror, Material line)
        {
            string p = "Pool_" + pool.id;
            Transform root = new GameObject(p).transform;
            root.SetParent(parent, false);
            root.localPosition = pool.center;
            float w = pool.size.x, l = pool.size.z;
            const float inset = 0.02f; // clear of the walls (z-fighting)

            var solid = new GameObject(p + "_Solid");
            solid.transform.SetParent(root, false);
            var box = solid.AddComponent<BoxCollider>();
            box.size = new Vector3(w, 0.1f, l);
            box.center = new Vector3(0f, 0.05f, 0f);
            solid.AddComponent<PoolWater>().Configure(pool.id);
            solid.SetActive(false); // WaterSystem sizes it and switches it on

            var flat = new Vector3(w - inset, 0.002f, l - inset);
            LanternPart(root, p + "_Deep", Vector3.zero, flat, cube, deep, false).gameObject.SetActive(false);
            LanternPart(root, p + "_Surface", Vector3.zero, flat, cube, surface, false).gameObject.SetActive(false);
            Renderer pane = LanternPart(root, p + "_Mirror", Vector3.zero, flat, cube, mirror, false);
            pane.gameObject.AddComponent<PlanarMirror>().Configure(pane, Vector3.up, Vector3.zero);
            pane.gameObject.SetActive(false);
            Transform ripples = new GameObject(p + "_Ripples").transform;
            ripples.SetParent(root, false);
            for (int i = 0; i < RippleStrips; i++)
                LanternPart(ripples, $"{p}_Ripple{i}", Vector3.zero, new Vector3(w * 0.5f, 0.004f, 0.05f), cube, ripple, false);
            ripples.gameObject.SetActive(false);

            // The waterline: a dark band round the pool at the full level, visible when the pool is empty too.
            Transform lines = new GameObject(p + "_Line").transform;
            lines.SetParent(root, false);
            const float band = 0.05f, t = 0.01f;
            float y = pool.fullLevel;
            LanternPart(lines, p + "_LineN", new Vector3(0f, y, l * 0.5f - t), new Vector3(w, band, t), cube, line, false);
            LanternPart(lines, p + "_LineS", new Vector3(0f, y, -l * 0.5f + t), new Vector3(w, band, t), cube, line, false);
            LanternPart(lines, p + "_LineE", new Vector3(w * 0.5f - t, y, 0f), new Vector3(t, band, l), cube, line, false);
            LanternPart(lines, p + "_LineW", new Vector3(-w * 0.5f + t, y, 0f), new Vector3(t, band, l), cube, line, false);
        }

        /// <summary>
        /// §9.7 readability (lead review): in a room with pools every block's top edge and upright corners get a Navy trim, so the ivory
        /// gallery, decks and pool rims read apart against the ivory walls. Renderers only (no collider); 5 mm proud of the
        /// faces and 4 mm over the top, never inside the walkable volume beyond that.
        /// </summary>
        static void BuildFixtureEdge(FixtureLayout fixture, Transform parent, Mesh cube, Material edge)
        {
            string p = "FixtureEdge_" + fixture.id;
            Transform root = new GameObject(p).transform;
            root.SetParent(parent, false);
            root.localPosition = fixture.center + Vector3.up * (fixture.size.y * 0.5f);
            const float inside = 0.045f, outside = 0.005f, below = 0.06f, above = 0.004f;
            float width = inside + outside, height = below + above, y = (above - below) * 0.5f;
            float hx = fixture.size.x * 0.5f, hz = fixture.size.z * 0.5f, c = (outside - inside) * 0.5f;
            float lx = fixture.size.x + 2f * outside, lz = fixture.size.z + 2f * outside;
            LanternPart(root, p + "_N", new Vector3(0f, y, hz + c), new Vector3(lx, height, width), cube, edge, false);
            LanternPart(root, p + "_S", new Vector3(0f, y, -hz - c), new Vector3(lx, height, width), cube, edge, false);
            LanternPart(root, p + "_E", new Vector3(hx + c, y, 0f), new Vector3(width, height, lz), cube, edge, false);
            LanternPart(root, p + "_W", new Vector3(-hx - c, y, 0f), new Vector3(width, height, lz), cube, edge, false);
            // The four upright corners, so a block reads as a block from across the room, not as a floating line.
            float h = fixture.size.y, cy = -h * 0.5f + above * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? 1f : -1f, sz = (i & 2) == 0 ? 1f : -1f;
                LanternPart(root, $"{p}_Corner{i}", new Vector3(sx * (hx + c), cy, sz * (hz + c)),
                    new Vector3(width, h + above, width), cube, edge, false);
            }
        }

        static Transform WaterHandle(string name, Vector3 position, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<BoxCollider>().size = Vector3.one * LevelLayout.PoolHandleSize;
            return go.transform;
        }

        static Material WaterUnlit(string name, Color color, bool transparent)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            if (transparent) MakeTransparent(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
