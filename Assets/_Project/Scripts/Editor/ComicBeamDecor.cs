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
    /// Comic_v4 light-beam levels (chapter 3 wing B; ArtBible/Chapter3_Comic_Direction.md rule 4). Presentation only.
    /// <list type="bullet">
    /// <item>The gameplay beam (the level's <c>sun</c> through the shells' <c>apertures</c>, LightBeamSystem's traces)
    /// is drawn by <see cref="ComicBeamShaft"/>: the aperture's square as an outlined pale-yellow prism, its landing
    /// patch flat yellow. Levels with apertures get no decorative skylight shaft anywhere (ComicLevelStyle and the room
    /// compiler skip it), so the real beam is the only shaft in the level.</item>
    /// <item>Light sensors (<c>Sensor_&lt;id&gt;</c>, LightSensor swaps the material) become the concept G_2 floor ring:
    /// a yellow outer ring, a pale band, a yellow eye, inked between; lit = the whole ring glows pale.</item>
    /// </list>
    /// </summary>
    public static class ComicBeamDecor
    {
        public const string SensorMeshName = "Comic_SensorRing";

        /// <summary>
        /// Gameplay beam tints (2026-11-17, chapter 3 review item 5: the old #FFF09A at 0.55 nearly vanished against
        /// the cream walls). A saturated sun yellow outside, a near-white core inside.
        /// </summary>
        public static readonly Color BeamTint = ComicLevelStyle.Hex("#FFC93C"), CoreTint = ComicLevelStyle.Hex("#FFFCEB");
        public const float BeamAlpha = 0.62f, CoreAlpha = 0.7f;

        /// <summary>A light-beam level: the level JSON names a <c>sun</c> (LevelLayout defaults a missing one to straight
        /// down, so the file is read) and some room has apertures. Sight-only apertures without a sun don't count.</summary>
        public static bool HasBeams(LevelLayout level)
        {
            if (!level.rooms.Any(r => r.apertures != null && r.apertures.Count > 0)) return false;
            string path = $"{LevelSceneGenerator.LevelsFolder}/{level.levelId}.json";
            return System.IO.File.Exists(path) && System.Text.RegularExpressions.Regex.IsMatch(System.IO.File.ReadAllText(path), "\"sun\"\\s*:");
        }

        public static (int shafts, int sensors) Apply(LevelBuildContext ctx, ComicLevelStyle style)
        {
            int shafts = 0, sensors = 0;
            // only this level's scene (the generator may still have the previous level's scene open)
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            foreach (LightBeamSystem system in Object.FindObjectsByType<LightBeamSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (system.gameObject.scene != scene) continue;
                Material shaft = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "BeamShaft", ComicLevelStyle.ShaftShader);
                shaft.SetColor("_Color", new Color(BeamTint.r, BeamTint.g, BeamTint.b, BeamAlpha));
                shaft.SetShaderPassEnabled("NullSpaceInkMask", true);
                // 2026-11-17 polish: a near-white core drawn over the yellow (no ink of its own: one outline per beam)
                Material core = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "BeamCore", ComicLevelStyle.ShaftShader);
                core.SetColor("_Color", new Color(CoreTint.r, CoreTint.g, CoreTint.b, CoreAlpha));
                core.SetShaderPassEnabled("NullSpaceInkMask", false);
                core.renderQueue = shaft.shader.renderQueue + 1;
                var c = system.gameObject.GetComponent<ComicBeamShaft>() ?? system.gameObject.AddComponent<ComicBeamShaft>();
                c.shaftMaterial = shaft;
                c.patchMaterial = style.Mat("Patch");
                c.coreMaterial = core;
                shafts++;
            }

            Material off = Toon(style, "SensorOff", ComicLevelStyle.SensorRing, ComicLevelStyle.Hex("#FBF0C8"), unlit: false);
            Material on = Toon(style, "SensorOn", ComicLevelStyle.Hex("#FFE36E"), ComicLevelStyle.Hex("#FFFFF4"), unlit: true);
            foreach (LightSensor sensor in Object.FindObjectsByType<LightSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sensor.gameObject.scene != scene) continue;
                if (!sensor.TryGetComponent(out MeshFilter mf) || !sensor.TryGetComponent(out MeshRenderer mr)) continue;
                Vector3 s = sensor.transform.localScale;
                int thin = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
                mf.sharedMesh = RingMesh(thin);
                var so = new SerializedObject(sensor);
                so.FindProperty("unlit").objectReferenceValue = off;
                so.FindProperty("lit").objectReferenceValue = on;
                so.ApplyModifiedPropertiesWithoutUndo();
                mr.sharedMaterial = off;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                // 2026-11-17: petals unfold round the ring when it lights (ComicSensorBloom, presentation only)
                var bloom = sensor.GetComponent<ComicSensorBloom>() ?? sensor.gameObject.AddComponent<ComicSensorBloom>();
                bloom.thin = thin;
                bloom.petalMaterial = Toon(style, "SensorPetal", ComicLevelStyle.Hex("#FFD24A"), ComicLevelStyle.Hex("#FFF6D6"), unlit: true);
                sensors++;
            }
            return (shafts, sensors);
        }

        static Material Toon(ComicLevelStyle style, string key, Color baseColor, Color alt, bool unlit)
        {
            Material ring = style.Mat("SensorRing");
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + key, ComicLevelStyle.ToonShader);
            mat.CopyPropertiesFromMaterial(ring);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_AltColor", alt);
            mat.SetFloat("_Mode", 0f);
            mat.SetFloat("_Unlit", unlit ? 1f : 0f);
            // the eye / band (alt) gets the eye material's outline id so a line is inked between the rings
            mat.SetFloat("_AltId", style.Mat("SensorEye").GetFloat("_ComicId"));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static readonly Dictionary<int, Mesh> s_Rings = new Dictionary<int, Mesh>();

        /// <summary>
        /// Concentric rings in a unit cube's face plane normal to axis <paramref name="thin"/> (both faces, so it reads
        /// whichever way the cube points), reaching twice the sensor's radius: gold / pale / gold / pale / gold eye.
        /// </summary>
        static Mesh RingMesh(int thin)
        {
            if (s_Rings.TryGetValue(thin, out Mesh cached) && cached != null) return cached;
            int a = (thin + 1) % 3, b = (thin + 2) % 3;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var col = new List<Color>();
            var tris = new List<int>();
            const int seg = 48;
            // Comic_v4 gap 3: a G_2-sized target (1.6 m across: two gold rings and a gold eye with pale bands between)
            // round the 0.8 m sensor; the sensor itself is the inner pale band and eye (radius 0.5 in this mesh)
            var bands = new[] { (1f, 0.86f, false), (0.86f, 0.62f, true), (0.62f, 0.5f, false), (0.5f, 0.22f, true), (0.22f, 0f, false) };
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 normal = Vector3.zero;
                normal[thin] = side;
                foreach (var (r0, r1, alt) in bands)
                    for (int i = 0; i < seg; i++)
                    {
                        float t0 = 2f * Mathf.PI * i / seg, t1 = 2f * Mathf.PI * (i + 1) / seg;
                        Vector3 P(float r, float t)
                        {
                            Vector3 p = Vector3.zero;
                            p[a] = Mathf.Cos(t) * r;
                            p[b] = Mathf.Sin(t) * r;
                            p[thin] = side * 0.5f;
                            return p;
                        }
                        Vector3 q0 = P(r0, t0), q1 = P(r0, t1), q2 = P(r1, t1), q3 = P(r1, t0);
                        int s = v.Count;
                        v.AddRange(new[] { q0, q1, q2, q3 });
                        Color c = alt ? new Color(1f, 0f, 0f, 1f) : new Color(0f, 0f, 0f, 1f);
                        for (int k = 0; k < 4; k++) { n.Add(normal); col.Add(c); }
                        bool front = Vector3.Dot(Vector3.Cross(q1 - q0, q2 - q0), normal) > 0f;
                        tris.AddRange(front ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                    }
            }
            var mesh = new Mesh { name = $"{SensorMeshName}_{thin}" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(col);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_Rings[thin] = mesh;
            return mesh;
        }
    }
}
