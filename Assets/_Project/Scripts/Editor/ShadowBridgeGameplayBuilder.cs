using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch5 §3 gameplay generation for mirrors, shadow surfaces, casters and pits (called by
    /// <see cref="LevelGameplayBuilder"/>; levels without that data get nothing, so their scenes stay byte-identical).
    ///
    /// Every visual is a greybox placeholder with a stable name, separate from the collider it belongs to, so the art line
    /// can swap in Blender FBX by name without touching gameplay (§7.1):
    /// <list type="bullet">
    /// <item><c>Caster_&lt;id&gt;</c> (BoxCollider) / <c>Caster_&lt;id&gt;_Visual</c></item>
    /// <item><c>Mirror_&lt;id&gt;</c> (MirrorController) / <c>_Pivot/_Plate</c>, <c>_Pedestal</c> + <c>_PedestalCollider</c>,
    /// <c>_Dais</c> / <c>_DaisB</c> + <c>_DaisCollider</c> / <c>_DaisColliderB</c> (the mirror's drum footprint, octagon),
    /// <c>_SunShaft</c>, <c>_Oculus</c>, <c>_ReflectedShaft</c></item>
    /// <item><c>Crank_&lt;id&gt;</c> (BoxCollider + MirrorCrank) / <c>Crank_&lt;id&gt;_Base</c>, <c>Crank_&lt;id&gt;_Wheel</c></item>
    /// <item><c>ShadowSurface_&lt;id&gt;</c> (ShadowSurface) / <c>_Surface</c> (mask shader), <c>_Fog_&lt;k&gt;</c>, <c>Collision</c>
    /// (runtime floor colliders), <c>Kerbs/Kerb_&lt;k&gt;</c> + <c>Kerb_&lt;k&gt;_Visual</c> (levels with boxes)</item>
    /// <item><c>Pit_&lt;id&gt;</c> (PitZone) / <c>Pit_&lt;id&gt;_Floor</c></item>
    /// </list>
    /// All live under their room's root (rooms with these are never rotatable or scalable), so room culling hides them.
    /// </summary>
    public static class ShadowBridgeGameplayBuilder
    {
        /// <summary>Kerb at a platform's chasm edge: boxes cannot be pushed over it (> MovableBody.MaxStepOver), the player steps over (≤ 0.3 m).</summary>
        public const float KerbHeight = 0.2f, KerbWidth = 0.15f;
        /// <summary>
        /// The mirror's dais: an octagonal drum (two square boxes, one turned 45°; apothem <see cref="DaisApothem"/>) from
        /// the floor under the mirror up to <see cref="DaisTopBelowCentre"/> below the mirror centre. It matches the art
        /// mirror's base (Tools/Blender/ch5/props/build_props.py: drum radius 1.0 m, top 1.12 m above a root 2.90 m below
        /// the centre), so the player cannot walk into it (playtest 2026-11-27).
        /// </summary>
        public const float DaisApothem = 1.0f, DaisTopBelowCentre = 1.78f;
        public const int FogLayers = 6;
        const float FogSpacing = 1.0f;
        const float FogTop = 0.4f;

        public static bool Uses(LevelLayout level) =>
            level.mirrors.Count > 0 || level.shadowSurfaces.Count > 0 || level.casters.Count > 0 || level.pits.Count > 0;

        public static void Build(LevelLayout level, TextAsset levelJson, LevelBuildContext ctx, PlayerMotor player)
        {
            if (!Uses(level)) return;
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Material caster = Lit("MAT_Greybox_Ch5_Caster", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.3f));
            Material pedestal = Lit("MAT_Greybox_Ch5_Pedestal", NullSpacePalette.Navy);
            Material crankBase = Lit("MAT_Greybox_Ch5_CrankBase", NullSpacePalette.Navy);
            Material crankWheel = Lit("MAT_Greybox_Ch5_CrankWheel", NullSpacePalette.Peach);
            Material kerb = Lit("MAT_Greybox_Ch5_Kerb", Color.Lerp(NullSpacePalette.Ivory, NullSpacePalette.Navy, 0.15f));
            Material mirrorPlate = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch5_Mirror", new Color(0.86f, 0.93f, 1f));
            Material oculus = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch5_Oculus", Color.Lerp(NullSpacePalette.Peach, Color.white, 0.6f));
            Material pitFloor = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch5_PitFloor", new Color(0.012f, 0.012f, 0.025f));
            Material beam = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Greybox_Ch5_Beam", "NullSpace/SHD_LightBeam");
            beam.SetColor("_BaseColor", new Color(1f, 0.86f, 0.66f, 0.16f));
            Material surface = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Greybox_ShadowSurface", "NullSpace/SHD_ShadowSurface");
            Material fog = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Greybox_ShadowPitFog", "NullSpace/SHD_ShadowSurface");
            fog.SetFloat("_FogLayer", 1f);
            fog.SetColor("_FogColor", new Color(0.02f, 0.02f, 0.05f, 0.3f));
            surface.SetColor("_VoidColor", new Color(0.05f, 0.05f, 0.12f, 0.22f)); // void: a dark veil, the pit reads deep

            foreach (CasterLayout c in level.casters)
            {
                var go = new GameObject($"Caster_{c.id}");
                go.transform.SetParent(ctx.Rooms[c.roomId], false);
                go.transform.position = c.center;
                go.AddComponent<BoxCollider>().size = c.size;
                Part(go.transform, $"Caster_{c.id}_Visual", Vector3.zero, c.size, cube, caster, shadows: true);
            }

            var surfaces = new Dictionary<string, ShadowSurface>();
            foreach (ShadowSurfaceLayout s in level.shadowSurfaces)
                surfaces[s.id] = BuildSurface(level, s, ctx, cube, surface, fog, kerb);

            foreach (MirrorLayout m in level.mirrors)
                BuildMirror(level, m, ctx, cube, pedestal, mirrorPlate, oculus, beam, crankBase, crankWheel);

            foreach (PitLayout pit in level.pits)
            {
                var go = new GameObject($"Pit_{pit.id}");
                go.transform.SetParent(ctx.Rooms[pit.roomId], false);
                go.transform.position = pit.center;
                go.AddComponent<PitZone>().Configure(pit.id, pit.center, pit.size, pit.returnTo);
                Vector3 floor = new Vector3(pit.center.x, pit.center.y - pit.size.y * 0.5f + 0.01f, pit.center.z);
                Part(go.transform, $"Pit_{pit.id}_Floor", go.transform.InverseTransformPoint(floor),
                    new Vector3(pit.size.x, 0.02f, pit.size.z), cube, pitFloor, shadows: false);
            }

            var system = new GameObject(MirrorSystem.ObjectName).AddComponent<MirrorSystem>();
            system.Configure(levelJson, player);
            Debug.Log($"[ShadowBridgeGameplayBuilder] {level.levelId}: {level.mirrors.Count} mirror(s), {level.shadowSurfaces.Count} surface(s), " +
                      $"{level.casters.Count} caster(s), {level.pits.Count} pit(s)");
        }

        static ShadowSurface BuildSurface(LevelLayout level, ShadowSurfaceLayout layout, LevelBuildContext ctx, Mesh cube,
            Material surfaceMat, Material fogMat, Material kerbMat)
        {
            var model = new ShadowSurfaceModel(level, layout);
            var root = new GameObject($"ShadowSurface_{layout.id}");
            root.transform.SetParent(ctx.Rooms[layout.roomId], false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // world frame: cells are world x / z

            var surfaceGo = new GameObject($"ShadowSurface_{layout.id}_Surface");
            surfaceGo.transform.SetParent(root.transform, false);
            surfaceGo.AddComponent<MeshFilter>().sharedMesh = ChasmMesh(model.Grid, model.Y + 0.004f, $"ShadowSurface_{layout.id}");
            var renderer = surfaceGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surfaceMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Depth fog: a few dark sheets under the surface, over the chasm only, so the pit reads deep (§3.4).
            var fog = new List<Renderer>();
            for (int k = 0; k < FogLayers; k++)
            {
                var sheet = new GameObject($"ShadowSurface_{layout.id}_Fog_{k}");
                sheet.transform.SetParent(root.transform, false);
                sheet.AddComponent<MeshFilter>().sharedMesh = ChasmMesh(model.Grid, model.Y - FogTop - FogSpacing * k, $"ShadowFog_{layout.id}_{k}");
                var r = sheet.AddComponent<MeshRenderer>();
                r.sharedMaterial = fogMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                fog.Add(r);
            }

            var collision = new GameObject(ShadowSurface.CollisionName).transform;
            collision.SetParent(root.transform, false);
            root.AddComponent<ShadowSurface>().Configure(layout.id, renderer, collision, fog.ToArray());

            if (level.objects.Count > 0) BuildKerbs(model, root.transform, cube, kerbMat);
            return root.GetComponent<ShadowSurface>();
        }

        /// <summary>
        /// §3.1.8: boxes are never pushed onto a shadow surface. A low kerb along every platform edge that borders the
        /// chasm stops a pushed box (taller than <see cref="MovableBody.MaxStepOver"/>) and is a step for the player.
        /// </summary>
        static void BuildKerbs(ShadowSurfaceModel model, Transform root, Mesh cube, Material mat)
        {
            var kerbs = new GameObject("Kerbs").transform;
            kerbs.SetParent(root, false);
            ShadowGrid grid = model.Grid;
            float step = grid.Cell, probe = grid.Cell * 0.5f;
            int index = 0;
            bool Chasm(Vector2 p) => grid.Contains(p) && grid.PlatformAt(p) == null;
            foreach (var (_, rect) in model.Platforms)
            {
                // (start, direction along the side, outward normal, length)
                var sides = new[]
                {
                    (new Vector2(rect.xMin, rect.yMin), Vector2.right, Vector2.down, rect.width),
                    (new Vector2(rect.xMin, rect.yMax), Vector2.right, Vector2.up, rect.width),
                    (new Vector2(rect.xMin, rect.yMin), Vector2.up, Vector2.left, rect.height),
                    (new Vector2(rect.xMax, rect.yMin), Vector2.up, Vector2.right, rect.height),
                };
                foreach (var (start, along, outward, length) in sides)
                {
                    int n = Mathf.RoundToInt(length / step);
                    int run = -1;
                    for (int k = 0; k <= n; k++)
                    {
                        bool edge = k < n && Chasm(start + along * ((k + 0.5f) * step) + outward * probe);
                        if (edge && run < 0) run = k;
                        if (edge || run < 0) continue;
                        float a = run * step, b = k * step;
                        Vector2 mid = start + along * ((a + b) * 0.5f) - outward * (KerbWidth * 0.5f);
                        Vector3 size = along.x != 0f ? new Vector3(b - a, KerbHeight, KerbWidth) : new Vector3(KerbWidth, KerbHeight, b - a);
                        var go = new GameObject($"Kerb_{index}");
                        go.transform.SetParent(kerbs, false);
                        go.transform.position = new Vector3(mid.x, model.Y + KerbHeight * 0.5f, mid.y);
                        go.AddComponent<BoxCollider>().size = size;
                        Part(go.transform, $"Kerb_{index}_Visual", Vector3.zero, size, cube, mat, shadows: false);
                        index++;
                        run = -1;
                    }
                }
            }
        }

        static void BuildMirror(LevelLayout level, MirrorLayout m, LevelBuildContext ctx, Mesh cube, Material pedestalMat,
            Material plateMat, Material oculusMat, Material beamMat, Material crankBaseMat, Material crankWheelMat)
        {
            RoomLayout room = level.Room(m.roomId);
            var root = new GameObject($"Mirror_{m.id}");
            root.transform.SetParent(ctx.Rooms[m.roomId], false);
            root.transform.SetPositionAndRotation(m.position, Quaternion.identity);

            var pivot = new GameObject($"Mirror_{m.id}_Pivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.rotation = Quaternion.LookRotation(ShadowBridgeMath.MirrorNormal(m.tilt, m.StartYaw), Vector3.up);
            Part(pivot, $"Mirror_{m.id}_Plate", Vector3.zero, new Vector3(2.4f, 1.6f, 0.08f), cube, plateMat, shadows: false);

            // Pedestal down to whatever is below (a platform top or the floor).
            float baseY = room.position.y;
            foreach (FixtureLayout f in room.fixtures)
            {
                if (!f.IsBlock) continue;
                Vector3 c = room.position + f.center;
                float top = c.y + f.size.y * 0.5f;
                if (top <= m.position.y && Mathf.Abs(m.position.x - c.x) <= f.size.x * 0.5f
                    && Mathf.Abs(m.position.z - c.z) <= f.size.z * 0.5f) baseY = Mathf.Max(baseY, top);
            }
            float height = m.position.y - 0.8f - baseY;
            if (height > 0.05f)
            {
                var center = new Vector3(0f, -0.8f - height * 0.5f, 0f);
                Part(root.transform, $"Mirror_{m.id}_Pedestal", center, new Vector3(0.7f, height, 0.7f), cube, pedestalMat, shadows: true);
                var col = new GameObject($"Mirror_{m.id}_PedestalCollider");
                col.transform.SetParent(root.transform, false);
                col.transform.localPosition = center;
                col.AddComponent<BoxCollider>().size = new Vector3(0.7f, height, 0.7f);
            }

            // The dais stands on the highest platform top below its own top (not on the mirror's post Block, which reaches
            // up into the drum).
            float daisTop = m.position.y - DaisTopBelowCentre, daisBase = room.position.y;
            foreach (FixtureLayout f in room.fixtures)
            {
                if (!f.IsBlock) continue;
                Vector3 c = room.position + f.center;
                float top = c.y + f.size.y * 0.5f;
                if (top <= daisTop && Mathf.Abs(m.position.x - c.x) <= f.size.x * 0.5f
                    && Mathf.Abs(m.position.z - c.z) <= f.size.z * 0.5f) daisBase = Mathf.Max(daisBase, top);
            }
            float daisHeight = daisTop - daisBase;
            if (daisHeight > 0.05f)
            {
                var center = new Vector3(0f, daisBase + daisHeight * 0.5f - m.position.y, 0f);
                var size = new Vector3(DaisApothem * 2f, daisHeight, DaisApothem * 2f);
                for (int k = 0; k < 2; k++)
                {
                    string suffix = k == 0 ? "" : "B";
                    Quaternion turn = Quaternion.Euler(0f, k * 45f, 0f);
                    Renderer r = Part(root.transform, $"Mirror_{m.id}_Dais{suffix}", center, size, cube, pedestalMat, shadows: true);
                    r.transform.localRotation = turn;
                    var col = new GameObject($"Mirror_{m.id}_DaisCollider{suffix}");
                    col.transform.SetParent(root.transform, false);
                    col.transform.localPosition = center;
                    col.transform.localRotation = turn;
                    col.AddComponent<BoxCollider>().size = size;
                }
            }

            // The sun's way in (fixed: the level sun never moves) and its reflection (placed by the controller).
            Vector3 sun = level.sun != null && level.sun.direction.sqrMagnitude > 0f ? level.sun.direction.normalized : Vector3.down;
            float ceiling = room.position.y + room.size.y;
            float rise = (ceiling - m.position.y) / Mathf.Max(0.05f, -sun.y);
            Vector3 entry = m.position - sun * rise;
            Vector3 mid = (entry + m.position) * 0.5f;
            var shaft = Part(root.transform, $"Mirror_{m.id}_SunShaft", root.transform.InverseTransformPoint(mid), new Vector3(1.2f, 1.2f, rise),
                cube, beamMat, shadows: false);
            shaft.transform.rotation = Quaternion.LookRotation(sun, Mathf.Abs(sun.y) > 0.99f ? Vector3.forward : Vector3.up);
            if (room.ceiling)
                Part(root.transform, $"Mirror_{m.id}_Oculus", root.transform.InverseTransformPoint(new Vector3(entry.x, ceiling - 0.02f, entry.z)),
                    new Vector3(2f, 0.02f, 2f), cube, oculusMat, shadows: false);
            var reflected = Part(root.transform, $"Mirror_{m.id}_ReflectedShaft", Vector3.zero, Vector3.one, cube, beamMat, shadows: false);

            var controller = root.AddComponent<MirrorController>();
            controller.Configure(m.id, pivot, reflected.transform);

            foreach (CrankLayout k in m.cranks)
            {
                RoomLayout crankRoom = level.RoomContaining(k.position);
                var go = new GameObject($"Crank_{k.id}");
                go.transform.SetParent(ctx.Rooms[crankRoom.roomId], false);
                go.transform.SetPositionAndRotation(k.position + Vector3.up * 0.55f, Quaternion.identity);
                go.AddComponent<BoxCollider>().size = new Vector3(0.6f, 1.1f, 0.6f);
                Renderer b = Part(go.transform, $"Crank_{k.id}_Base", Vector3.zero, new Vector3(0.6f, 1.1f, 0.6f), cube, crankBaseMat, shadows: true);
                Renderer w = Part(go.transform, $"Crank_{k.id}_Wheel", new Vector3(0f, 0.6f, 0f), new Vector3(0.75f, 0.12f, 0.75f), cube, crankWheelMat, shadows: false);
                go.AddComponent<MirrorCrank>().Configure(k.id, controller, new[] { b, w });
            }
        }

        static Material Lit(string name, Color color)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Renderer Part(Transform parent, string name, Vector3 localPosition, Vector3 scale, Mesh mesh, Material material, bool shadows)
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

        /// <summary>One quad per merged rectangle of chasm cells at height <paramref name="y"/> (world; the root is at the origin).</summary>
        static Mesh ChasmMesh(ShadowGrid grid, float y, string name)
        {
            List<RectInt> rects = ShadowBridgeMath.MergeRects(grid.IsChasm, grid.Nx, grid.Nz);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (RectInt r in rects)
            {
                float x0 = grid.X0 + r.x * grid.Cell, x1 = grid.X0 + r.xMax * grid.Cell;
                float z0 = grid.Z0 + r.y * grid.Cell, z1 = grid.Z0 + r.yMax * grid.Cell;
                int b = verts.Count;
                verts.Add(new Vector3(x0, y, z0)); verts.Add(new Vector3(x0, y, z1));
                verts.Add(new Vector3(x1, y, z1)); verts.Add(new Vector3(x1, y, z0));
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
