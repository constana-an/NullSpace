using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S3 material audit (VerticalSlice_v0.2_Plan §4.3, ArtBible_v0.2 §2): every art-style material colour is a palette
    /// colour or a ramp between two palette colours (incl. the Navy-violet shadow target), and Signal Red appears only on
    /// materials whose role is interactive or anomaly.
    /// S7A: also scans every generated level that uses an Art style for greybox fallbacks (<see cref="AuditScenes"/>).
    /// CLI: -executeMethod NullSpace.EditorTools.ArtMaterialAudit.AuditBatch (generate first; exit 1 on violations).
    /// </summary>
    public static class ArtMaterialAudit
    {
        /// <summary>Roles allowed to carry Signal Red (reconfigurable door frames, rotation axis discs).</summary>
        /// S7A: plus the power cable (Signal Red marks the circuit a plate drives, contract S7_Art_I18n_Design §S7A).
        public static readonly string[] SignalRedRoles = { "Frame_SignalRed", "AxisDisc_SignalRed", "PowerCable_SignalRed" };

        static readonly string[] ColourProperties =
            { "_BaseColor", "_ShadeColor", "_ShadeTarget", "_HighlightColor", "_RimColor", "_StreakColor", "_StripeColor" };

        /// <summary>Materials an art scene may use besides MAT_Art_* (the ROTATE preview overlay).</summary>
        public static readonly string[] AllowedOtherMaterials = { "MAT_Preview_Line" };

        static readonly string[] BuiltinMeshes = { "Cube", "Sphere", "Cylinder", "Capsule", "Plane", "Quad" };

        public static void AuditBatch()
        {
            List<string> problems = Audit(out List<string> report);
            foreach (string line in report) Debug.Log("[ArtMaterialAudit] " + line);
            int materials = report.Count;
            List<string> sceneProblems = AuditScenes(out List<string> sceneReport);
            foreach (string line in sceneReport) Debug.Log("[ArtMaterialAudit] " + line);
            problems.AddRange(sceneProblems);
            foreach (string p in problems) Debug.LogError("[ArtMaterialAudit] " + p);
            Debug.Log($"[ArtMaterialAudit] {(problems.Count == 0 ? "PASS" : "FAIL")} ({materials} materials, " +
                      $"{sceneReport.Count} art scenes, {problems.Count} problems, {sceneProblems.Count} greybox fallbacks)");
            EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

        [System.Serializable]
        class StyleTable
        {
            public string defaultStyle;
            public List<Entry> levels = new List<Entry>();

            [System.Serializable]
            public class Entry
            {
                public string levelId;
                public string style;
            }
        }

        /// <summary>Level ids whose style is Art_v1 / Art_v2 (from LevelStyles.json).</summary>
        public static List<string> ArtLevels()
        {
            var table = JsonUtility.FromJson<StyleTable>(File.ReadAllText(LevelPresentationBuilder.StylesPath));
            return table.levels.Where(e => e.style == ArtLevelStyle.StyleName || e.style == ArtLevelStyle.StyleNameV2)
                .Select(e => e.levelId).ToList();
        }

        /// <summary>
        /// S7A "no greybox fallback": in every generated art-style scene, each renderer uses only MAT_Art_* materials
        /// (or <see cref="AllowedOtherMaterials"/>), no built-in primitive mesh, no art placeholder mesh
        /// (<see cref="ArtPartRenderer.FallbackMeshSuffix"/>) and no TextMesh; the room graph's membrane materials and
        /// every power indicator's lit / unlit materials are MAT_Art_*. Opens the scenes (call from batch / a clean editor).
        /// </summary>
        public static List<string> AuditScenes(out List<string> report)
        {
            var problems = new List<string>();
            report = new List<string>();
            foreach (string levelId in ArtLevels())
            {
                string path = $"{LevelSceneGenerator.ScenesFolder}/{levelId}.unity";
                if (!File.Exists(path))
                {
                    problems.Add($"{levelId}: scene {path} not generated");
                    continue;
                }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int renderers = 0, before = problems.Count;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        renderers++;
                        if (IsNameplate(r.transform)) continue;
                        string where = $"{levelId}: {PathOf(r.transform)}";
                        foreach (Material m in r.sharedMaterials)
                            if (!IsArtMaterial(m)) problems.Add($"{where} uses {(m == null ? "no material" : m.name)}");
                        var filter = r.GetComponent<MeshFilter>();
                        Mesh mesh = filter != null ? filter.sharedMesh : null;
                        if (filter != null && mesh == null) problems.Add($"{where} has no mesh");
                        else if (mesh != null && BuiltinMeshes.Contains(mesh.name)) problems.Add($"{where} is a built-in {mesh.name}");
                        else if (mesh != null && mesh.name.EndsWith(ArtPartRenderer.FallbackMeshSuffix)) problems.Add($"{where} is a placeholder ({mesh.name})");
                    }
                    foreach (TextMesh t in root.GetComponentsInChildren<TextMesh>(true))
                        if (!IsNameplate(t.transform)) problems.Add($"{levelId}: {PathOf(t.transform)} is a greybox TextMesh");
                    foreach (RoomGraphManager g in root.GetComponentsInChildren<RoomGraphManager>(true))
                        foreach (var (name, m) in new[] { ("Sealed", g.MembraneSealed), ("Open", g.MembraneOpen),
                                     ("Offline", g.MembraneOffline), ("Recursive", g.MembraneRecursive) })
                            if (!IsArtMaterial(m)) problems.Add($"{levelId}: RoomGraph.Membrane{name} is {(m == null ? "unset" : m.name)}");
                    foreach (PowerIndicator p in root.GetComponentsInChildren<PowerIndicator>(true))
                    {
                        var so = new SerializedObject(p);
                        foreach (string prop in new[] { "litMaterial", "unlitMaterial" })
                        {
                            var m = so.FindProperty(prop).objectReferenceValue as Material;
                            if (!IsArtMaterial(m)) problems.Add($"{levelId}: {PathOf(p.transform)}.{prop} is {(m == null ? "unset" : m.name)}");
                        }
                    }
                }
                report.Add($"{levelId}: {renderers} renderers, {problems.Count - before} greybox fallbacks");
            }
            return problems;
        }

        /// <summary>
        /// Door nameplates (2026-11-10 user request: every door shows its name and partner, in every style) are a
        /// legibility layer, not a greybox fallback; they keep the shared depth-tested lettering until the art line
        /// gives them a styled look.
        /// </summary>
        static bool IsNameplate(Transform t) => t.GetComponentInParent<DoorNameplate>(true) != null;

        static bool IsArtMaterial(Material m) =>
            m != null && (m.name.StartsWith(ArtLevelStyle.MaterialPrefix) || AllowedOtherMaterials.Contains(m.name));

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        public static List<string> Audit(out List<string> report)
        {
            var palette = new[]
            {
                NullSpacePalette.Navy, NullSpacePalette.Peach, NullSpacePalette.Salmon, NullSpacePalette.Ivory,
                NullSpacePalette.SignalRed, NullSpacePalette.NavyViolet,
            };
            var problems = new List<string>();
            report = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material " + ArtLevelStyle.MaterialPrefix, new[] { GreyboxLevelStyle.MaterialsFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || !mat.name.StartsWith(ArtLevelStyle.MaterialPrefix)) continue;
                string role = mat.name.Substring(ArtLevelStyle.MaterialPrefix.Length);
                var parts = new List<string>();
                foreach (string prop in ColourProperties)
                {
                    if (!mat.HasProperty(prop)) continue;
                    Color c = mat.GetColor(prop);
                    c.a = 1f;
                    if (!OnRamp(c, palette, out string ramp)) problems.Add($"{mat.name}.{prop} {Hex(c)} is not on a palette ramp");
                    parts.Add($"{prop}={Hex(c)} ({ramp})");
                    if (prop == "_BaseColor" && Distance(c, NullSpacePalette.SignalRed) < 0.03f && !SignalRedRoles.Contains(role))
                        problems.Add($"{mat.name} is Signal Red but its role '{role}' is not interactive / anomaly");
                }
                report.Add($"{mat.name}: {string.Join(", ", parts)}");
            }
            return problems;
        }

        /// <summary>Is <paramref name="c"/> on the straight sRGB segment between two palette colours (or one of them)?</summary>
        static bool OnRamp(Color c, Color[] palette, out string ramp)
        {
            const float tolerance = 0.012f;
            for (int i = 0; i < palette.Length; i++)
            for (int j = i; j < palette.Length; j++)
            {
                Vector3 a = V(palette[i]), b = V(palette[j]), p = V(c);
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                if ((a + ab * t - p).magnitude < tolerance)
                {
                    ramp = i == j ? Name(i) : $"{Name(i)}→{Name(j)} {t:0.00}";
                    return true;
                }
            }
            ramp = "off-palette";
            return false;
        }

        static string Name(int i) => new[] { "Navy", "Peach", "Salmon", "Ivory", "SignalRed", "NavyViolet" }[i];
        static Vector3 V(Color c) => new Vector3(c.r, c.g, c.b);
        static float Distance(Color a, Color b) => (V(a) - V(b)).magnitude;
        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
