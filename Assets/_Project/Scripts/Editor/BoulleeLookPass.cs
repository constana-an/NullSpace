using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5 look pass (user 2026-11-29): the run-time lights that answer the puzzle's state, added after
    /// <see cref="BoulleeLevelStyle"/>: night bridges lit at their ends, E5's light behind the plate, N5's star map, and
    /// the box passing from E3 into E4. The stone itself is modelled in Blender. Renderers only, never a collider.
    /// </summary>
    public static class BoulleeLookPass
    {
        public const string GlowShader = "NullSpace/SHD_Boullee_Glow";
        public const string PassageShader = "NullSpace/SHD_Boullee_BoxPassage";
        public const string PlateGlowName = "BoulleePlateGlow", StarChartName = "BoulleeStarChart";

        /// <summary>A night bridge's moon-white is spent where the player steps off and lands (SHD_Boullee_Bridge
        /// _NightEnds: head m, landing m, middle level, the landing's cool share).</summary>
        public static readonly Vector4 NightBridgeEndsLook = new Vector4(1.7f, 1.5f, 0.38f, 0.9f);

        /// <summary>E5: the back panel's west face (room-local x) and half width; the same numbers as Room_E5's
        /// backPanel entry in BoulleeRooms.json.</summary>
        public const float BackPanelX = -2.6f, BackPanelHalf = 1.5f;

        public static void Decorate(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            NightBridgeEnds(ctx);
            PlateGlow(ctx, compiled);
            StarChart(ctx, compiled);
            BoxPassage(ctx);
            HatchGlow(ctx, compiled);
            NightFinale(ctx, compiled);
            MoonWells(ctx);
        }

        /// <summary>Zone_D_Night_MoonRelay §1.3: the cold light of a lit moon well (linear radiance).</summary>
        public static readonly Color WellColour = new Color(0.78f, 0.9f, 1.35f, 1f);
        public static readonly Color WellFrameColour = new Color(0.16f, 0.13f, 0.1f, 1f);
        /// <summary>The well's shaft from the crypt ceiling to the fed mirror (SHD_Boullee_Shaft).</summary>
        public const float WellShaftRadius = 0.42f, WellShaftIntensity = 0.9f;

        /// <summary>
        /// Zone_D_Night_MoonRelay §1.3 / §2.3: each moon well's look (<see cref="BoulleeMoonWell"/>): a frosted grate with a
        /// bronze frame in the catch room's floor, the well's mouth in the fed room's ceiling where the axis meets it, the
        /// shaft from the mouth to the fed mirror's plate, the moon disc on that plate, and the night star of the fed room's
        /// zone (a trigger star) floating 1.2 m over its box. Renderers only.
        /// </summary>
        static void MoonWells(LevelBuildContext ctx)
        {
            if (ctx.Level.moonWells == null || ctx.Level.moonWells.Count == 0 || Shader.Find(GlowShader) == null) return;
            Material pane = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_WellPane", GlowShader);
            pane.SetFloat("_Radial", 0f);
            pane.SetFloat("_Falloff", 0.8f);
            pane.SetColor("_Color", WellColour);
            EditorUtility.SetDirty(pane);
            Material halo = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_WellHalo", GlowShader);
            halo.SetFloat("_Radial", 1f);
            halo.SetFloat("_Falloff", 3f);
            halo.SetColor("_Color", WellColour * 0.8f);
            EditorUtility.SetDirty(halo);
            Material frame = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Art_Boullee_WellFrame", WellFrameColour);
            foreach (MoonWellLayout w in ctx.Level.moonWells)
            {
                if (w?.@catch == null || !ctx.Rooms.TryGetValue(w.@catch.roomId, out Transform catchRoom)) continue;
                MirrorController fed = InScene<MirrorController>(ctx).FirstOrDefault(m => m.Id == w.feeds);
                MirrorLayout fedLayout = ctx.Level.mirrors.FirstOrDefault(m => m.id == w.feeds);
                if (fed == null || fedLayout == null || fed.PlatePivot == null || !ctx.Rooms.TryGetValue(fedLayout.roomId, out Transform fedRoom)) continue;
                RoomLayout fedRoomLayout = ctx.Level.Room(fedLayout.roomId);
                var root = new GameObject(BoulleeMoonWell.ObjectName + "_" + w.id);
                root.transform.SetParent(catchRoom, false);
                Vector3 dir = w.direction.normalized;
                float size = w.@catch.size;
                var grate = new Vector3(w.@catch.center.x, catchRoom.position.y, w.@catch.center.z);

                // the grate: frosted pane, soft halo on the moat floor, a bronze frame proud of the floor
                var grateRoot = new GameObject("Grate").transform;
                grateRoot.SetParent(root.transform, true);
                grateRoot.SetPositionAndRotation(grate + Vector3.up * 0.02f, Quaternion.Euler(90f, 0f, 0f));
                Renderer gPane = Draw("Pane", grateRoot, "Quad.fbx", pane);
                gPane.transform.localScale = new Vector3(size, size, 1f);
                Renderer gHalo = Draw("Halo", grateRoot, "Quad.fbx", halo);
                gHalo.transform.localScale = new Vector3(size * 3.2f, size * 3.2f, 1f);
                gHalo.transform.localPosition = new Vector3(0f, 0f, -0.005f);
                Frame(grateRoot, size, frame);

                // the mouth: where the axis meets the fed room's ceiling (inner face)
                float ceiling = fedRoom.position.y + fedRoomLayout.size.y;
                Vector3 mouthAt = grate + dir * ((ceiling - grate.y) / dir.y);
                var mouthRoot = new GameObject("Mouth").transform;
                mouthRoot.SetParent(root.transform, true);
                mouthRoot.SetPositionAndRotation(mouthAt + Vector3.down * 0.02f, Quaternion.Euler(-90f, 0f, 0f));
                Renderer mPane = Draw("Pane", mouthRoot, "Quad.fbx", pane);
                mPane.transform.localScale = new Vector3(size, size, 1f);
                Renderer mHalo = Draw("Halo", mouthRoot, "Quad.fbx", halo);
                mHalo.transform.localScale = new Vector3(size * 2.6f, size * 2.6f, 1f);
                mHalo.transform.localPosition = new Vector3(0f, 0f, 0.005f);
                Frame(mouthRoot, size, frame);

                // the shaft down to the plate, and the moon disc on the plate (it turns with the plate)
                Vector3 plate = fed.PlatePivot.position;
                float length = Vector3.Dot(plate - mouthAt, dir);
                MeshRenderer shaft = BoulleeLevelStyle.AddShaft(root.transform, "Shaft", "MAT_Art_Boullee_WellShaft", mouthAt, dir,
                    Mathf.Max(0.5f, length), WellShaftRadius, WellShaftIntensity, 0.08f);
                shaft.sharedMaterial.SetColor("_Color", BoulleeLevelStyle.NightShaftColour);
                EditorUtility.SetDirty(shaft.sharedMaterial);
                shaft.enabled = false;
                Renderer moon = Draw("MoonDisc_" + w.feeds, fed.PlatePivot, "Quad.fbx", halo);
                moon.transform.localPosition = new Vector3(0f, 0f, 0.04f);
                moon.transform.localScale = new Vector3(1.1f, 1.1f, 1f);

                // the night star of the fed room's zone, floating over its trigger box
                NightStarLayout star = ctx.Level.nightStars?.FirstOrDefault(st => st != null && st.HasTrigger && st.trigger.roomId == fedLayout.roomId);
                Renderer starGlow = null;
                if (star != null)
                {
                    starGlow = Draw("Star_" + star.id, root.transform, "Quad.fbx", halo);
                    starGlow.transform.position = fedRoom.TransformPoint(star.trigger.center) + Vector3.up * 1.2f;
                    starGlow.transform.rotation = Quaternion.identity;
                    starGlow.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
                }
                foreach (Renderer r in new[] { gPane, gHalo, mPane, mHalo, moon, starGlow }) if (r != null) r.enabled = false;
                root.AddComponent<BoulleeMoonWell>().Configure(w.id, new[] { gPane, gHalo }, new[] { mPane, mHalo }, new[] { moon },
                    shaft, WellShaftIntensity, star?.id, starGlow);
                Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: moon well {w.id} grate {grate}, mouth {mouthAt}, shaft {length:F2} m to {w.feeds}");
            }
        }

        /// <summary>Four bronze bars round a square opening of side <paramref name="size"/> (in the parent's xy plane).</summary>
        static void Frame(Transform parent, float size, Material material)
        {
            const float bar = 0.08f, depth = 0.06f;
            float h = size * 0.5f + bar * 0.5f;
            var bars = new[] { (new Vector3(0f, h, 0f), new Vector3(size + 2f * bar, bar, depth)), (new Vector3(0f, -h, 0f), new Vector3(size + 2f * bar, bar, depth)),
                               (new Vector3(h, 0f, 0f), new Vector3(bar, size, depth)), (new Vector3(-h, 0f, 0f), new Vector3(bar, size, depth)) };
            for (int i = 0; i < bars.Length; i++)
            {
                Renderer r = Draw("Frame" + i, parent, "Cube.fbx", material);
                r.transform.localPosition = bars[i].Item1;
                r.transform.localScale = bars[i].Item2;
            }
        }

        /// <summary>W3: the hatch the beam falls through, the light's figure, </summary>
        public const string HatchRoom = "Room_W3", HatchFigure = "F_W5", HatchGlowName = "BoulleeHatchGlow";

        static void HatchGlow(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!compiled.ContainsKey(HatchRoom) || !ctx.Rooms.TryGetValue(HatchRoom, out Transform room) || Shader.Find(GlowShader) == null) return;
            AnamorphFigure fig = InScene<AnamorphFigure>(ctx).FirstOrDefault(f => f.Id == HatchFigure);
            RoomShell shell = room.GetComponent<RoomShell>();
            if (fig == null || shell == null || ctx.Level.sun == null) return;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_HatchGlow", GlowShader);
            mat.SetFloat("_Radial", 0f);
            mat.SetFloat("_Falloff", 3.2f);
            mat.SetFloat("_Level", 1f);
            // r3 (user): the brightest point is the hatch's far inner lip, brighter than the white lectern beside it
            mat.SetColor("_Color", new Color(1.3f, 0.9f, 0.45f, 1f));
            EditorUtility.SetDirty(mat);
            Material sideMat = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_HatchGlowSide", GlowShader);
            sideMat.SetFloat("_Radial", 0f);
            sideMat.SetFloat("_Falloff", 2.2f);
            sideMat.SetFloat("_Level", 1f);
            sideMat.SetColor("_Color", new Color(0.95f, 0.74f, 0.46f, 1f));
            EditorUtility.SetDirty(sideMat);
            var root = new GameObject(HatchGlowName);
            root.transform.SetParent(room, false);
            Renderer wall = Draw("Wall", root.transform, "Quad.fbx", mat), lip = Draw("Lip", root.transform, "Quad.fbx", mat),
                side = Draw("Side", root.transform, "Quad.fbx", sideMat);
            wall.enabled = lip.enabled = side.enabled = false;
            Vector3 sun = ctx.Level.sun.direction;
            FigureLayout figLayout = ctx.Level.figures.First(f => f.id == HatchFigure);
            root.AddComponent<BoulleeHatchGlow>().Configure(fig, shell, wall, lip, new Vector3(sun.x, 0f, sun.z).normalized,
                ctx.Level.Room(HatchRoom).wallThickness, side, figLayout.eye);
            Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: {HatchFigure} lights its far lip when it lies in the floor");
        }

        /// <summary>r3 (N5 night ending): the star map becomes the sphere hall's lamp (BoulleeNightFinale).</summary>
        static void NightFinale(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!compiled.ContainsKey("Room_N5") || !ctx.Rooms.TryGetValue("Room_N5", out Transform room) || !ctx.Level.HasNightGoal) return;
            RoomLayout n5 = ctx.Level.Room("Room_N5");
            Vector3 disc = room.TransformPoint(ctx.Level.nightGoal.center);
            Vector3 lamp = disc + Vector3.up * 0.6f;
            // far enough to reach the hall's farthest wall from the lamp (the room box's far corner)
            Vector3 c = room.position + Vector3.up * (n5.size.y * 0.5f);
            Vector3 h = n5.size * 0.5f;
            float wall = (new Vector3(Mathf.Abs(lamp.x - c.x) + h.x, Mathf.Abs(lamp.y - c.y) + h.y, Mathf.Abs(lamp.z - c.z) + h.z)).magnitude;
            var go = new GameObject(BoulleeNightFinale.ObjectName);
            go.transform.SetParent(room, false);
            // c5-night-polish: the night look's star holes (SHD_Boullee_Compiled mode 1) brighten with the lamp
            Renderer[] holes = room.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.EndsWith(BoulleeLevelStyle.VariantSeparator + "Night", StringComparison.Ordinal)
                            && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BoulleeNightFinale.EmissiveName))
                .ToArray();
            go.AddComponent<BoulleeNightFinale>().Configure(lamp, wall, holes);
            Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: night finale lamp at {lamp}, reach {wall:F1} m, {holes.Length} star-hole renderer(s)");
        }

        static T[] InScene<T>(LevelBuildContext ctx) where T : Component =>
            UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.gameObject.scene == ctx.Graph.gameObject.scene).ToArray();

        static MeshRenderer Draw(string name, Transform parent, string mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static void NightBridgeEnds(LevelBuildContext ctx)
        {
            if (ctx.Level.figures == null) return;
            var night = new HashSet<string>(ctx.Level.figures
                .Where(f => f.shape == FigureLayout.BridgeShape && f.time == "night").Select(f => f.id));
            int n = 0;
            foreach (MeshRenderer r in InScene<MeshRenderer>(ctx))
            {
                const string prefix = AnamorphGameplayBuilder.BridgePrefix, suffix = "_Visual";
                if (!r.name.StartsWith(prefix, StringComparison.Ordinal) || !r.name.EndsWith(suffix, StringComparison.Ordinal)) continue;
                string id = r.name.Substring(prefix.Length, r.name.Length - prefix.Length - suffix.Length);
                Material m = r.sharedMaterial;
                if (!night.Contains(id) || m == null || !m.HasProperty("_NightEnds")) continue;
                m.SetVector("_NightEnds", NightBridgeEndsLook);
                EditorUtility.SetDirty(m);
                n++;
            }
            if (n > 0) Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: {n} night bridge(s) lit at the head and the landing");
        }

        static void PlateGlow(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!compiled.ContainsKey("Room_E5") || !ctx.Rooms.TryGetValue("Room_E5", out Transform room)) return;
            PressurePlate plate = InScene<PressurePlate>(ctx).FirstOrDefault(p => p.Id == "Plate_E5");
            if (plate == null || Shader.Find(GlowShader) == null) return;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_PlateGlow", GlowShader);
            mat.SetFloat("_Radial", 0f);
            mat.SetFloat("_Falloff", 4f);
            mat.SetFloat("_Level", 0f);
            mat.SetColor("_Color", new Color(1.9f, 1.05f, 0.42f, 1f));
            EditorUtility.SetDirty(mat);
            var root = new GameObject(PlateGlowName);
            root.transform.SetParent(room, false);
            float w = BackPanelHalf * 2f;
            Renderer panel = Draw("Panel", root.transform, "Quad.fbx", mat);
            panel.transform.localPosition = new Vector3(BackPanelX - 0.012f, 0.03f + 0.4f, 0f);
            panel.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            panel.transform.localScale = new Vector3(w, 0.8f, 1f);
            Renderer floor = Draw("Floor", root.transform, "Quad.fbx", mat);
            floor.transform.localPosition = new Vector3(BackPanelX - 0.3f, 0.012f, 0f);
            floor.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.left);
            floor.transform.localScale = new Vector3(w, 0.6f, 1f);
            root.AddComponent<BoulleePlateGlow>().Configure(plate, ctx.Graph, new[] { panel, floor });
            Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: Plate_E5 lights the back panel");
        }

        static void StarChart(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!compiled.TryGetValue("Room_N5", out BoulleeCompiledRoom asset) || !ctx.Rooms.TryGetValue("Room_N5", out Transform room)) return;
            BoulleeCompiledRoom.ReportData.StarChart chart = asset.Manifest.report.starChart;
            int count = chart?.points != null ? chart.points.Length / 3 : 0;
            if (count == 0 || chart.normal == null || chart.normal.Length < 3 || Shader.Find(GlowShader) == null) return;
            if (ctx.Level.nightStars == null || ctx.Level.nightStars.Count != count || !ctx.Level.HasNightGoal)
                throw new InvalidOperationException($"{ctx.Level.levelId}: the star map has {count} stars, the level {ctx.Level.nightStars?.Count ?? 0}.");
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_Boullee_StarChart", GlowShader);
            mat.SetFloat("_Radial", 1f);
            mat.SetFloat("_Level", 0f);
            mat.SetColor("_Color", new Color(2.4f, 2.1f, 1.5f, 1f));
            EditorUtility.SetDirty(mat);
            var root = new GameObject(StarChartName);
            root.transform.SetParent(room, false);
            var normal = new Vector3(chart.normal[0], chart.normal[1], chart.normal[2]);
            var renderers = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                renderers[i] = Draw($"Star_{ctx.Level.nightStars[i].id}", root.transform, "Quad.fbx", mat);
                renderers[i].transform.localPosition =
                    new Vector3(chart.points[3 * i], chart.points[3 * i + 1], chart.points[3 * i + 2]) + normal * 0.02f;
                renderers[i].transform.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
                renderers[i].transform.localScale = Vector3.one * 0.6f;
            }
            Vector3 disc = room.TransformPoint(ctx.Level.nightGoal.center);
            FigureLayout bridge = ctx.Level.figures.First(f => f.id == "F_N_N");
            root.AddComponent<BoulleeStarChart>().Configure(ctx.Level.nightStars.Select(s => s.id).ToArray(), renderers,
                disc, Mathf.Min(bridge.from.y, bridge.to.y), 7.5f);
            Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: star map with {count} stars");
        }

        static void BoxPassage(LevelBuildContext ctx)
        {
            if (Shader.Find(PassageShader) == null) return;
            foreach (var (layout, go) in ctx.Objects)
            {
                if (layout.id != "Box_E" || !go.TryGetComponent(out MovableBody _) || !go.TryGetComponent(out MeshFilter mesh)) continue;
                Material Make(string name, bool through, bool sweeping)
                {
                    Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"MAT_Art_Boullee_BoxPassage{name}", PassageShader);
                    m.SetColor("_BaseColor", BoulleeLevelStyle.BoxStoneColour);
                    m.SetFloat("_Through", through ? 1f : 0f);
                    m.SetFloat("_Sweep", sweeping ? 1f : 0f);
                    m.SetFloat("_ZTest", (float)(through ? CompareFunction.Always : CompareFunction.LessEqual));
                    m.SetFloat("_DstBlend", (float)(sweeping ? BlendMode.One : BlendMode.Zero));
                    EditorUtility.SetDirty(m);
                    return m;
                }
                // children of the box (MovableBodyVisuals may tint them too: the parts own block is set again every frame)
                var root = new GameObject($"BoulleeBoxPassage_{layout.id}");
                root.transform.SetParent(go.transform, false);
                Renderer Part(string name, Material m)
                {
                    MeshRenderer r = Draw(name, root.transform, "Cube.fbx", m);
                    r.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                    r.enabled = false;
                    return r;
                }
                go.AddComponent<BoulleeBoxPassage>().Configure(
                    Part("Near", Make("Near", true, false)), Part("Far", Make("Far", false, false)), Part("Sweep", Make("Sweep", false, true)));
                Debug.Log($"[BoulleeLookPass] {ctx.Level.levelId}: {layout.id} shows the far room's light while it passes a door");
            }
        }
    }
}
