using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S3 material audit (VerticalSlice_v0.2_Plan §4.3, ArtBible_v0.2 §2): every art-style material colour is a palette
    /// colour or a ramp between two palette colours (incl. the Navy-violet shadow target), and Signal Red appears only on
    /// materials whose role is interactive or anomaly.
    /// CLI: -executeMethod NullSpace.EditorTools.ArtMaterialAudit.AuditBatch (generate first; exit 1 on violations).
    /// </summary>
    public static class ArtMaterialAudit
    {
        /// <summary>Roles allowed to carry Signal Red (reconfigurable door frames, rotation axis discs).</summary>
        public static readonly string[] SignalRedRoles = { "Frame_SignalRed", "AxisDisc_SignalRed" };

        static readonly string[] ColourProperties = { "_BaseColor", "_ShadeColor", "_ShadeTarget", "_HighlightColor", "_RimColor", "_StreakColor" };

        public static void AuditBatch()
        {
            List<string> problems = Audit(out List<string> report);
            foreach (string line in report) Debug.Log("[ArtMaterialAudit] " + line);
            foreach (string p in problems) Debug.LogError("[ArtMaterialAudit] " + p);
            Debug.Log($"[ArtMaterialAudit] {(problems.Count == 0 ? "PASS" : "FAIL")} ({report.Count} materials, {problems.Count} problems)");
            EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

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
