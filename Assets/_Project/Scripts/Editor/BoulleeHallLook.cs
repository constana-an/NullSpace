using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5, c5-look3 (user 2026-11-29): the star hall H1 of Level_C5_Monument and the three mirrors. Called by
    /// <see cref="BoulleeShadowHallStyle"/> (which Blender model each mirror, dais, crank and caster uses) and by
    /// <see cref="BoulleeLevelStyle"/> (<see cref="PrepareRings"/> before the hall variants, <see cref="Install"/> after
    /// the dome is wired). Presentation only: every gameplay object, collider, crank and shadow rule is untouched.
    /// </summary>
    public static class BoulleeHallLook
    {
        public const string LevelId = "Level_C5_Monument", HallId = "Room_H1";
        /// <summary>= build_props.py D_TILT: the crypt seat is cut round the disc at this tilt.</summary>
        public const float SeatTilt = 33.5f;

        // ---------------------------------------------------------------------------------- which model (items 1, 2)

        /// <summary>Captures only: <c>NULLSPACE_C5LOOK3_OFF=1</c> generates the level without this pass (the shared models,
        /// no hall accents), for before / after frames of framings that did not exist at the start.</summary>
        public static bool Off => System.Environment.GetEnvironmentVariable("NULLSPACE_C5LOOK3_OFF") == "1";

        static bool Ours(LevelLayout level) => level.levelId == LevelId && !Off;

        static string Pick(string wanted, string shared)
        {
            if (BoulleeShadowHallStyle.Load(wanted) != null) return wanted;
            Debug.LogWarning($"[BoulleeHallLook] {wanted}.fbx missing (Tools/Blender/ch5/props/build_all.sh); {shared} kept.");
            return shared;
        }

        /// <summary>One mechanism, three instruments: the same drum, scale, disc and axis, another yoke.</summary>
        public static string MirrorModel(LevelLayout level, MirrorLayout m)
        {
            const string shared = "SM_Ch5_Mirror";
            if (!Ours(level)) return shared;
            switch (m.id)
            {
                case "M_H": return Pick(shared + "_H", shared);
                case "M_N": return Pick(shared + "_N", shared);
                case "M_D":
                    if (Mathf.Abs(m.tilt - SeatTilt) < 0.5f) return Pick(shared + "_D", shared);
                    Debug.LogWarning($"[BoulleeHallLook] M_D is tilted {m.tilt}, its stone seat is cut for {SeatTilt} " +
                                     "(build_props.py D_TILT); the shared mirror is kept.");
                    return shared;
                default: return shared;
            }
        }

        /// <summary>The cranks share one handle; H1's are the worn copy (same geometry).</summary>
        public static string CrankModel(LevelLayout level, MirrorLayout m) =>
            Ours(level) && m.id == "M_H" ? Pick("SM_Ch5_Crank_Low_Worn", "SM_Ch5_Crank_Low") : "SM_Ch5_Crank_Low";

        public static string DaisModel(MirrorLayout m, string shared) =>
            !Off && m.id == "M_H" && m.roomId == HallId && BoulleeShadowHallStyle.Load(shared + "_Rough") != null ? shared + "_Rough" : shared;

        /// <summary>The obelisk's model has one polished vertical arris (local +x, -z); a square pier may turn by quarter
        /// turns without changing its outline, so that corner faces the mirror.</summary>
        public static string CasterModel(LevelLayout level, CasterLayout c, string shared, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            MirrorLayout m = level.mirrors.FirstOrDefault(x => x.roomId == c.roomId);
            if (!Ours(level) || c.roomId != HallId || m == null || !Mathf.Approximately(c.size.x, c.size.z)) return shared;
            if (BoulleeShadowHallStyle.Load(shared + "_Arris") == null) return shared;
            Vector3 toward = m.position - c.center;
            toward.y = 0f;
            float best = float.NegativeInfinity;
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0f, 90f * k, 0f);
                float d = Vector3.Dot(q * new Vector3(1f, 0f, -1f), toward);
                if (d <= best + 1e-3f) continue;
                best = d;
                rotation = q;
            }
            return shared + "_Arris";
        }

        // ---------------------------------------------------------------------------------- the day coffers (item 3)

        /// <summary>The coffer rows that get the depth (user, 2026-11-29: every row, deepest at the sky's opening,
        /// fading outward to the plain pale stone so no single dark band reads). 0 = the springing, 8 = the top row.</summary>
        public static readonly int[] CofferRings = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        /// <summary>The row at the sky's opening, the deepest; every row below it a step shallower.</summary>
        public const int CofferDeepestRow = 8;
        const float CofferFalloff = 1.4f;
        static readonly Color CofferWell = new Color(0.62f, 0.59f, 0.55f);   // warm grey (0.40 read black on the baked backs, 0.70 / 0.62 / 0.53 read as wood)
        static readonly Color CofferGlint = new Color(2.6f, 2.25f, 1.75f);
        const float CofferGlintAngle = 24f;

        /// <summary>How deep row <paramref name="ring"/> reads: 0 = the plain stone, 1 = the warm-grey backs.</summary>
        public static float CofferAmount(int ring) =>
            Mathf.Pow(Mathf.Clamp01(ring / (float)CofferDeepestRow), CofferFalloff);

        /// <summary>The day look's coffer rows each get a copy of the hall's material with their depth (before
        /// BoulleeLevelStyle.HallVariants, which remembers the rings' day material for its day / night swap; the night
        /// bake's own ring material replaces it at night, so the stars are untouched).</summary>
        public static void PrepareRings(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!Hall(ctx, compiled, out Transform root, out BoulleeCompiledRoom asset)) return;
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            var dome = asset.Manifest.report.dome;
            var shaft = asset.Manifest.report.shaft;
            string env = System.Environment.GetEnvironmentVariable("NULLSPACE_COFFER_RINGS");   // captures: "6" style trials
            int[] wanted = string.IsNullOrEmpty(env) ? CofferRings : env.Split(',').Select(int.Parse).ToArray();
            foreach (int i in wanted)
            {
                Transform ring = geometry.Find($"{BoulleeLevelStyle.DomeRingPrefix}{i:00}");
                if (ring == null || !ring.TryGetComponent(out MeshRenderer r)) continue;
                float amount = CofferAmount(i);
                if (amount <= 1e-3f) continue;
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(
                    $"{BoulleeLevelStyle.MaterialPrefix}Coffers_{LevelId}_{HallId}_{i:00}", r.sharedMaterial.shader.name);
                mat.CopyPropertiesFromMaterial(r.sharedMaterial);
                float k = Mathf.Max(1e-4f, Mathf.Abs(ring.lossyScale.x));
                Vector3 toSun = ring.InverseTransformDirection(
                    root.TransformPoint(new Vector3(shaft.x, shaft.y, shaft.z)) - ring.position).normalized;
                mat.SetVector("_Coffer", new Vector4(dome.radius / k, 0.6f / k, amount, 0f));
                mat.SetColor("_CofferWell", CofferWell);
                mat.SetVector("_CofferKey", new Vector4(toSun.x, toSun.y, toSun.z, Mathf.Cos(CofferGlintAngle * Mathf.Deg2Rad)));
                mat.SetColor("_CofferGlint", CofferGlint);
                EditorUtility.SetDirty(mat);
                r.sharedMaterial = mat;
            }
        }

        static bool Hall(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled, out Transform root,
            out BoulleeCompiledRoom asset)
        {
            root = null;
            asset = null;
            return Ours(ctx.Level) && compiled.TryGetValue(HallId, out asset) && ctx.Rooms.TryGetValue(HallId, out root);
        }

        // ---------------------------------------------------------------------------------- the hall (items 4 - 8)

        public static void Install(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (ctx.Level.levelId == LevelId && Off && ctx.Rooms.TryGetValue(HallId, out Transform offRoot))
            {
                SetSkyHalo(offRoot, Color.black);    // the generated material persists: put the start's look back
                return;
            }
            if (!Hall(ctx, compiled, out Transform root, out BoulleeCompiledRoom asset)) return;
            RoomLayout room = ctx.Level.Room(HallId);
            SkyFocus(root);
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            float walk = room.position.y + asset.Manifest.report.pit.surface;
            LandingMarker(root, room, walk);
            SouthApproach(geometry, room, walk);

            var reveal = root.GetComponentInChildren<BoulleeDomeReveal>(true);
            if (reveal == null) return;
            var dome = asset.Manifest.report.dome;
            Vector3 centre = geometry.TransformPoint(new Vector3(0f, dome.centre, 0f));
            var seat = new GameObject("BoulleeDomeSeat");
            seat.transform.SetParent(reveal.transform, false);
            seat.transform.position = centre;
            seat.AddComponent<BoulleeDomeSeat>().Configure(reveal,
                GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}DomeSeam", "NullSpace/SHD_Boullee_DomeSeam"),
                dome.radius, dome.rings[dome.rings.Length - 1].phiLo);
            int anchors = Anchors(reveal, geometry, dome, centre, walk);
            Debug.Log($"[BoulleeHallLook] {LevelId}/{HallId}: coffer rings [{string.Join(",", CofferRings)}], dome seat, {anchors} star anchor(s), NW landing");
        }

        /// <summary>
        /// Ch5_Study_v1 §1 (H1 open, first look-up): the sky was one flat blue-grey with no bright focus (p95 .65). A wide
        /// warm glow round the sun (SHD_Boullee_OpenSky _Halo; the sun stands near the zenith behind a player entering
        /// from the south, so the glow, not the disc, reaches the top of that frame), from the sun toward the zenith.
        /// </summary>
        public static readonly Color SkyHalo = new Color(0.60f, 0.50f, 0.34f);   // 1.25 at 46 deg washed the whole opening white
        public const float SkyHaloDeg = 34f;

        static void SkyFocus(Transform root) => SetSkyHalo(root, SkyHalo);

        static void SetSkyHalo(Transform root, Color halo)
        {
            Renderer day = root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == BoulleeLevelStyle.OpenSkyName + "_Day");
            if (day == null) { Debug.LogWarning("[BoulleeHallLook] no day open sky; no sky focus."); return; }
            day.sharedMaterial.SetColor("_Halo", halo);
            day.sharedMaterial.SetFloat("_HaloDeg", SkyHaloDeg);
            EditorUtility.SetDirty(day.sharedMaterial);
        }

        // Only the night shell has this material. Use the solid bridge bounds, not the temporary light paths.
        static void SouthApproach(Transform geometry, RoomLayout room, float walk)
        {
            Transform shell = geometry.Find(BoulleeLevelStyle.ShellName + "@Night");
            if (!shell) return;
            var bridge = room.fixtures.First(f => f.id == "H1_BridgeS");
            var south = room.doors.First(d => d.socketId == "Socket_H1_S");
            var crypt = room.doors.First(d => d.socketId == "Socket_H1_D");
            Material stone = shell.GetComponent<MeshRenderer>().sharedMaterial;
            stone.SetVector("_SouthWalk", new Vector4(bridge.size.x * .5f, bridge.center.z + bridge.size.z * .5f,
                -room.size.z * .5f, walk));
            stone.SetVector("_SouthDoors", new Vector4(south.offset, crypt.offset, south.width * .5f, south.height));
            EditorUtility.SetDirty(stone);
        }

        /// <summary>Moonlight on the north-west landing (received linear light on the shell).</summary>
        static readonly Color PoolColour = new Color(0.62f, 0.80f, 1.25f) * 0.42f;
        const float PoolRadius = 9f;   // wide, with a falloff over the whole cone (SHD_Boullee_Compiled): no visible edge

        /// <summary>The north-west landing (bare, no door, reached only at night): a pale edge and a round relief high on
        /// the wall make it a place to remember by day; at night the moon's coffer lights the same outline.</summary>
        static void LandingMarker(Transform root, RoomLayout room, float walk)
        {
            FixtureLayout landing = room.fixtures.FirstOrDefault(f => f.id == "H1_LandingNW");
            GameObject model = BoulleeShadowHallStyle.Load("SM_Ch5_H1_NWMarker");
            if (landing == null || model == null) { Debug.LogWarning("[BoulleeHallLook] no H1_LandingNW or SM_Ch5_H1_NWMarker.fbx; no marker."); return; }
            Vector3 c = room.position + landing.center;
            c.y = walk;
            BoulleeShadowHallStyle.Place(model, root, root.InverseTransformPoint(c), Quaternion.identity,
                BoulleeShadowHallStyle.PropMaterial(), ShadowCastingMode.Off);

            Vector3 from = new Vector3(8.2f, 11.8f, -15.6f);            // the moon's coffer, low in the south-east of the dome
            Vector3 to = c + new Vector3(-1f, 2.2f, 2f);
            var lightGo = new GameObject("BoulleeLandingMoon");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = to + (from - to).normalized * 11f;
            lightGo.transform.rotation = Quaternion.LookRotation(to - from);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 66f;
            light.innerSpotAngle = 18f;
            light.range = 17f;
            light.intensity = 55f;
            light.color = new Color(0.60f, 0.76f, 1f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            var bounds = new Bounds(room.position + Vector3.up * (room.size.y * 0.5f), room.size + Vector3.one * 0.4f);
            lightGo.AddComponent<BoulleeHallAccents>().Configure(bounds, from, to, PoolRadius, PoolColour, light);
        }

        // ---------------------------------------------------------------------------------- star anchors (item 5)

        public const int AnchorCount = 4;

        /// <summary>
        /// The brightest sky stars in view through the whole look-up (from where the night moment starts: the south
        /// bridge), each set on its own line of sight into the coffer it crosses (moved inside the coffer's back when the
        /// line meets a rib). Returns how many were placed.
        /// </summary>
        static int Anchors(BoulleeDomeReveal reveal, Transform geometry, BoulleeCompiledRoom.ReportData.Dome dome, Vector3 centre, float walk)
        {
            MeshFilter sky = geometry.Find("BoulleeSkyStars@Night")?.GetComponent<MeshFilter>();
            if (sky == null || sky.sharedMesh == null) { Debug.LogWarning("[BoulleeHallLook] no night sky stars; no anchors."); return 0; }
            Mesh mesh = sky.sharedMesh;
            Vector3[] verts = mesh.vertices;
            Color[] colours = mesh.colors;
            var flux = new List<Vector2>();
            mesh.GetUVs(1, flux);
            if (flux.Count != verts.Length || colours.Length != verts.Length) { Debug.LogWarning("[BoulleeHallLook] night sky stars have no flux; no anchors."); return 0; }

            Vector3 eye = new Vector3(centre.x, walk + 1.65f, centre.z - reveal.TriggerRadius);
            float e = BoulleeDomeReveal.LookElevation * Mathf.Deg2Rad;
            Vector3 first = new Vector3(0f, Mathf.Sin(e), Mathf.Cos(e));
            Vector3 pole = ((Vector3)BoulleeLevelStyle.MilkyWayPole).normalized;
            Vector3 a = Quaternion.AngleAxis(BoulleeDomeReveal.GazeSweep, pole) * first, b = Quaternion.AngleAxis(-BoulleeDomeReveal.GazeSweep, pole) * first;
            Vector3 last = Mathf.Abs(a.y - first.y) <= Mathf.Abs(b.y - first.y) ? a : b;

            float top = dome.rings[dome.rings.Length - 1].phiLo;
            var places = new List<(Vector3 dir, Vector3 at, float flux, float phase, Color colour)>();
            foreach (int i in Enumerable.Range(0, verts.Length).Where(i => flux[i].x > 0.25f).OrderByDescending(i => flux[i].x))
            {
                Vector3 d = (sky.transform.TransformPoint(verts[i]) - centre).normalized;
                if (Vector3.Angle(d, first) > 40f && Vector3.Angle(d, last) > 40f) continue;   // in view at some point of the gaze
                if (places.Any(p => Vector3.Angle(p.dir, d) < 7f)) continue;
                Vector3 hit = Hit(eye, d, centre, dome.radius) - centre;
                float phi = Mathf.Asin(Mathf.Clamp(hit.y / dome.radius, -1f, 1f)) * Mathf.Rad2Deg;
                var row = dome.rings.FirstOrDefault(r => phi >= r.phiLo && phi < r.phiHi);
                if (row == null || phi >= top) continue;                // on the plain crown: no coffer there
                const float col = 360f / 40f;                           // = BoulleeRooms.json columns
                float theta = Mathf.Repeat(Mathf.Atan2(hit.z, hit.x) * Mathf.Rad2Deg, 360f);
                float cell = Mathf.Floor(theta / col);
                theta = (cell + Mathf.Clamp(theta / col - cell, 0.33f, 0.67f)) * col;
                phi = Mathf.Lerp(row.phiLo, row.phiHi, Mathf.Clamp(Mathf.InverseLerp(row.phiLo, row.phiHi, phi), 0.33f, 0.67f));
                float ph = phi * Mathf.Deg2Rad, th = theta * Mathf.Deg2Rad;
                // a little in front of the coffer's back (dome radius + 0.6)
                Vector3 at = centre + new Vector3(Mathf.Cos(ph) * Mathf.Cos(th), Mathf.Sin(ph), Mathf.Cos(ph) * Mathf.Sin(th)) * (dome.radius + 0.45f);
                places.Add((d, at, flux[i].x, flux[i].y, colours[i]));
                Debug.Log($"[BoulleeHallLook] star anchor: flux {flux[i].x:F2}, {Vector3.Angle(at - eye, d):F1} deg off its star, ring phi {phi:F1}");
                if (places.Count == AnchorCount) break;
            }
            if (places.Count == 0) return 0;

            var v = new List<Vector3>();
            var c = new List<Color>();
            List<Vector2> uv0 = new List<Vector2>(), uv1 = new List<Vector2>(), uv2 = new List<Vector2>(), uv3 = new List<Vector2>();
            var tris = new List<int>();
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            for (int n = 0; n < places.Count; n++)
            {
                int s = v.Count;
                foreach (Vector2 k in corners)
                {
                    v.Add(geometry.InverseTransformPoint(places[n].at));
                    c.Add(places[n].colour);
                    uv0.Add(k);
                    uv1.Add(new Vector2(Mathf.Max(places[n].flux, 1.6f), places[n].phase));
                    uv2.Add(new Vector2(7f, 5f));
                    uv3.Add(new Vector2(0f, 0.12f * n));
                }
                tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            var anchors = new Mesh { name = "BoulleeStarAnchors" };
            anchors.SetVertices(v);
            anchors.SetColors(c);
            anchors.SetUVs(0, uv0);
            anchors.SetUVs(1, uv1);
            anchors.SetUVs(2, uv2);
            anchors.SetUVs(3, uv3);
            anchors.SetTriangles(tris, 0);
            anchors.RecalculateBounds();
            Transform t = BoulleeLevelStyle.AddStars(geometry, Matrix4x4.identity, anchors, BoulleeLevelStyle.StarsName, $"StarAnchors_{LevelId}");
            t.name = "BoulleeStarAnchors";
            var r2 = t.GetComponent<Renderer>();
            r2.enabled = false;
            t.gameObject.AddComponent<BoulleeStarAnchors>().Configure(reveal, r2, places.Count);
            return places.Count;
        }

        static Vector3 Hit(Vector3 eye, Vector3 dir, Vector3 centre, float radius)
        {
            Vector3 o = eye - centre;
            float b = Vector3.Dot(o, dir);
            return eye + dir * (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - o.sqrMagnitude + radius * radius)));
        }
    }
}
