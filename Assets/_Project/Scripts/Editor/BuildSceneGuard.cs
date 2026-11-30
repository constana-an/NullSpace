using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// What <see cref="BuildScript"/> refuses to build (2026-11-30). Unity only logs a reference into another scene and
    /// saves it as null: the 02:37 Release build logged one from BoulleeNightLight to Level_01_Entry's Sun and still
    /// succeeded. Reports only: nothing here repairs a scene.
    /// </summary>
    public static class BuildSceneGuard
    {
        static readonly Regex CrossScene = new Regex(
            @"'(?<owner>[^']*)' in scene .*has an invalid reference to '(?<target>[^']*)' in scene (?<scene>.*?)\. This reference will not be saved");

        public static string MonumentScenePath => $"{LevelSceneGenerator.ScenesFolder}/{LevelC5MonumentAutoplay.Id}.unity";

        /// <summary>Regenerates every scene, then throws with every problem found in what was saved.</summary>
        public static void GenerateAndCheck()
        {
            var problems = new List<string>();
            var pending = new List<string>();
            void OnLog(string message, string stackTrace, LogType type)
            {
                if (IsCrossSceneMessage(message)) pending.Add(message);
            }
            // Generated scenes are unsaved until now, so the message has no scene name. Saving is what logs it: what is
            // pending here belongs to this scene, which is still open with its references live.
            void OnSaved(Scene scene)
            {
                foreach (string message in pending) problems.Add(DescribeCrossScene(message, scene));
                pending.Clear();
            }

            Application.logMessageReceived += OnLog;
            EditorSceneManager.sceneSaved += OnSaved;
            try
            {
                LevelSceneGenerator.GenerateAll();
            }
            finally
            {
                EditorSceneManager.sceneSaved -= OnSaved;
                Application.logMessageReceived -= OnLog;
            }
            problems.AddRange(pending.Select(m => $"(scene unknown) {m}"));
            problems.AddRange(CheckSavedMonument(MonumentScenePath));
            ThrowIfAny(problems);
        }

        public static void ThrowIfAny(IReadOnlyCollection<string> problems)
        {
            if (problems.Count > 0)
                throw new InvalidOperationException(
                    $"[BuildSceneGuard] {problems.Count} problem(s) in the generated scenes, not building:\n- {string.Join("\n- ", problems)}");
        }

        public static bool IsCrossSceneMessage(string message) => message != null && CrossScene.IsMatch(message);

        /// <summary>One line: the saved scene, each component and field behind the message, and where it points.</summary>
        public static string DescribeCrossScene(string message, Scene scene)
        {
            string owner = CrossScene.Match(message).Groups["owner"].Value;
            List<string> fields = CrossSceneFields(scene, owner);
            return $"{scene.path}: " + (fields.Count > 0
                ? $"reference into another scene, saved as null: {string.Join("; ", fields)}"
                : $"component not found on '{owner}': {message}");
        }

        /// <summary>Fields of the components on the objects called <paramref name="owner"/> that point into another scene.</summary>
        public static List<string> CrossSceneFields(Scene scene, string owner)
        {
            var found = new List<string>();
            foreach (Component c in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)))
            {
                if (c == null || c.name != owner) continue; // null: missing script
                SerializedProperty p = new SerializedObject(c).GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Scene target = SceneOf(p.objectReferenceValue);
                    if (target.IsValid() && target != scene)
                        found.Add($"{c.name}/{c.GetType().Name}.{p.propertyPath} -> '{p.objectReferenceValue.name}' in {target.name}");
                }
            }
            return found;
        }

        /// <summary>The saved scene file, opened as a preview scene: what a player build would contain.</summary>
        public static List<string> CheckSavedMonument(string scenePath)
        {
            if (!File.Exists(scenePath)) return new List<string> { $"{scenePath}: the scene was not generated" };
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                string levelId = Path.GetFileNameWithoutExtension(scenePath);
                return CheckNightLight(scene, scenePath)
                    .Concat(CheckGlyphFills(scene, levelId, ExpectedGlyphs(scene, levelId))).ToList();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>Every BoulleeNightLight (at least one) has a main light, and it is in the same scene.</summary>
        public static List<string> CheckNightLight(Scene scene, string label)
        {
            var problems = new List<string>();
            BoulleeNightLight[] nights = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<BoulleeNightLight>(true)).ToArray();
            if (nights.Length == 0) problems.Add($"{label}: no BoulleeNightLight");
            foreach (BoulleeNightLight night in nights)
            {
                string field = $"{label}: {night.name}/{nameof(BoulleeNightLight)}.mainLight";
                SerializedProperty p = new SerializedObject(night).FindProperty("mainLight");
                if (p == null) problems.Add($"{field} does not exist any more (update BuildSceneGuard)");
                else if (p.objectReferenceValue == null) problems.Add($"{field} is null");
                else if (SceneOf(p.objectReferenceValue) != scene)
                    problems.Add($"{field} -> '{p.objectReferenceValue.name}' is not in this scene ('{SceneOf(p.objectReferenceValue).name}')");
            }
            return problems;
        }

        public const string RemeasureHint = "measure on a machine with a graphics device: "
            + "NULLSPACE_GLYPH_FILLS=remeasure Tools/verify.sh edit, then commit Assets/_Project/Data/Styles/GlyphFills.json and its .meta";

        /// <summary>
        /// The marks the generator measures, from the level JSON and the saved rooms (initial pose, as generated): the
        /// lists <c>GlyphFillBake.Bake</c> asks for. INCOMPLETE until c5-flow is merged: the night star map's parts
        /// (<c>NightStarMap.Spots</c>) are not on this branch, so they are not required yet and an entry that is not in
        /// this list is not reported. After the merge, GlyphFillBake and this read one shared list (with a test).
        /// </summary>
        public static List<string> ExpectedGlyphs(Scene scene, string levelId)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));
            List<RoomShell> rooms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true)).ToList();
            var spots = new List<MonumentGlyphs.Spot>();
            spots.AddRange(NightLockMarkers.Spots(level, rooms));
            spots.AddRange(EclipseGlyphs.Spots(level.levelId, rooms));
            return spots.Select(s => s.Glyph).ToList();
        }

        /// <summary>One serialized GlyphFillTable entry (null: the field does not exist).</summary>
        public struct GlyphFillRow
        {
            public string Glyph, Hash, Key;
            public int? Source;
        }

        /// <summary>
        /// Exactly one GlyphFillTable in the saved scene, read as serialized data (<c>fallback</c> is not saved,
        /// <c>source</c> is; a scene without that field fails), then <see cref="GlyphFillProblems"/>.
        /// </summary>
        public static List<string> CheckGlyphFills(Scene scene, string levelId, IReadOnlyCollection<string> expected)
        {
            string at = $"{levelId} {nameof(GlyphFillTable)}";
            GlyphFillTable[] tables = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<GlyphFillTable>(true)).ToArray();
            if (tables.Length != 1) return new List<string> { $"{at}: {tables.Length} tables, expected 1" };
            SerializedProperty entries = new SerializedObject(tables[0]).FindProperty("entries");
            if (entries == null || !entries.isArray)
                return new List<string> { $"{at}.entries does not exist any more (update BuildSceneGuard)" };
            var rows = new List<GlyphFillRow>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty e = entries.GetArrayElementAtIndex(i);
                SerializedProperty source = e.FindPropertyRelative("source");
                rows.Add(new GlyphFillRow
                {
                    Glyph = e.FindPropertyRelative("glyph")?.stringValue ?? "", Hash = e.FindPropertyRelative("hash")?.stringValue,
                    Key = e.FindPropertyRelative("key")?.stringValue,
                    Source = source == null ? (int?)null : source.propertyType == SerializedPropertyType.Enum ? source.intValue
                        : source.propertyType == SerializedPropertyType.Integer ? source.intValue : -1,
                });
            }
            return GlyphFillProblems(levelId, rows, expected);
        }

        /// <summary>
        /// A release build uses the checked-in light only: not empty, every <paramref name="expected"/> mark present,
        /// none twice, each <see cref="GlyphFillProblem"/> free; every line names the level and the mark. An empty
        /// <paramref name="expected"/> fails (this level has marks).
        /// </summary>
        public static List<string> GlyphFillProblems(string levelId, IReadOnlyList<GlyphFillRow> rows, IReadOnlyCollection<string> expected)
        {
            string at = $"{levelId} {nameof(GlyphFillTable)}";
            var problems = new List<string>();
            if (expected == null || expected.Count == 0) problems.Add($"{levelId}: the level data gives no marks to check");
            if (rows.Count == 0) problems.Add($"{at} is empty");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (GlyphFillRow row in rows)
            {
                if (!seen.Add(row.Glyph)) problems.Add($"{at}: mark '{row.Glyph}' appears twice");
                string problem = GlyphFillProblem(row.Source, row.Hash, row.Key);
                if (problem != null) problems.Add($"{at}: mark '{row.Glyph}': {problem}");
            }
            foreach (string glyph in expected ?? new string[0])
                if (!seen.Contains(glyph)) problems.Add($"{at}: mark '{glyph}' is missing");
            if (problems.Count > 0) problems.Add($"{at}: {RemeasureHint}");
            return problems;
        }

        /// <summary>Null when fine. Only Stored (2) passes: GlyphFillTable.Source is 0 fallback, 1 measured (in this
        /// generation, in memory: the checked-in file lacks it or is out of date), 2 stored. A missing field fails too.</summary>
        public static string GlyphFillProblem(int? source, string hash, string key)
        {
            if (source == null) return "no 'source' field";
            if (source == 0) return "FALLBACK wall light";
            if (source == 1) return "MEASURED in this generation, not read from the checked-in file";
            if (source != 2) return $"unknown source {source} (update BuildSceneGuard)";
            if (string.IsNullOrEmpty(hash)) return "no hash";
            return string.IsNullOrEmpty(key) ? "no key" : null;
        }

        /// <summary>Invalid for null and for assets (a prefab asset's objects are in no scene).</summary>
        static Scene SceneOf(UnityEngine.Object o) =>
            o is Component c && c != null ? c.gameObject.scene : o is GameObject g && g != null ? g.scene : default;
    }
}
