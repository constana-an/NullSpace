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
                LevelSceneGenerator.GenerateAll(force: true); // the guard listens to the generation itself
            }
            finally
            {
                EditorSceneManager.sceneSaved -= OnSaved;
                Application.logMessageReceived -= OnLog;
            }
            problems.AddRange(pending.Select(m => $"(scene unknown) {m}"));
            problems.AddRange(CheckSavedMonument(MonumentScenePath));
            problems.AddRange(CheckSavedNightBackdrops());
            problems.AddRange(CheckSavedDayBackdrops());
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
                    .Concat(CheckMirrorLights(scene, scenePath))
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

        /// <summary>
        /// #64: every BoulleeMirrorLight drives this scene's main light (the night light's); the through-view rig
        /// evaluates every mirror light of the scene (a film of a mirror hall is captured in that hall's light), each in
        /// this scene; a hall variant that leaves the main light to its mirror at night has a mirror light, in this scene,
        /// whose hall holds the variant's.
        /// </summary>
        public static List<string> CheckMirrorLights(Scene scene, string label)
        {
            var problems = new List<string>();
            T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
            BoulleeMirrorLight[] mirrors = All<BoulleeMirrorLight>();
            UnityEngine.Object nightMain = All<BoulleeNightLight>().Select(n => new SerializedObject(n).FindProperty("mainLight")?.objectReferenceValue)
                .FirstOrDefault(o => o != null);
            foreach (BoulleeMirrorLight m in mirrors)
            {
                string field = $"{label}: {m.name}/{nameof(BoulleeMirrorLight)}.mainLight";
                SerializedProperty p = new SerializedObject(m).FindProperty("mainLight");
                if (p == null) problems.Add($"{field} does not exist any more (update BuildSceneGuard)");
                else if (p.objectReferenceValue == null) problems.Add($"{field} is null");
                else if (SceneOf(p.objectReferenceValue) != scene)
                    problems.Add($"{field} -> '{p.objectReferenceValue.name}' is not in this scene ('{SceneOf(p.objectReferenceValue).name}')");
                else if (nightMain != null && p.objectReferenceValue != nightMain)
                    problems.Add($"{field} -> '{p.objectReferenceValue.name}' is not the night light's main light '{nightMain.name}'");
            }
            foreach (BoulleeThroughViewRig rig in All<BoulleeThroughViewRig>())
            {
                string field = $"{label}: {rig.name}/{nameof(BoulleeThroughViewRig)}.mirrorLights";
                SerializedProperty p = new SerializedObject(rig).FindProperty("mirrorLights");
                if (p == null || !p.isArray) { problems.Add($"{field} does not exist any more (update BuildSceneGuard)"); continue; }
                var referenced = new List<UnityEngine.Object>();
                for (int i = 0; i < p.arraySize; i++)
                {
                    UnityEngine.Object o = p.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o == null) problems.Add($"{field}[{i}] is null");
                    else if (SceneOf(o) != scene) problems.Add($"{field}[{i}] -> '{o.name}' is not in this scene ('{SceneOf(o).name}')");
                    else referenced.Add(o);
                }
                foreach (BoulleeMirrorLight m in mirrors)
                    if (!referenced.Contains(m))
                        problems.Add($"{field} misses the mirror light of the hall at {m.Hall.center:0.#} (its films would be captured without it)");
            }
            foreach (BoulleeHallVariant v in All<BoulleeHallVariant>())
            {
                var so = new SerializedObject(v);
                if (so.FindProperty("ambientOnlyNight")?.boolValue != true) continue;
                var mirror = so.FindProperty("mirrorLight")?.objectReferenceValue as BoulleeMirrorLight;
                string field = $"{label}: {v.transform.parent?.name}/{nameof(BoulleeHallVariant)}";
                if (mirror == null) problems.Add($"{field} leaves the night's main light to a mirror light it does not have (the moon would never reach it)");
                else if (SceneOf(mirror) != scene) problems.Add($"{field}.mirrorLight -> '{mirror.name}' is not in this scene");
                else if (!mirror.Hall.Contains(v.Hall.center)) problems.Add($"{field}.mirrorLight belongs to the hall at {mirror.Hall.center:0.#}, not this one");
            }
            return problems;
        }

        public const string RemeasureHint = "measure on a machine with a graphics device: "
            + "NULLSPACE_GLYPH_FILLS=remeasure Tools/verify.sh edit, then commit Assets/_Project/Data/Styles/GlyphFills.json and its .meta";

        /// <summary>
        /// The marks the generator measures: <see cref="GlyphFillBake.Spots"/>, the same list <c>GlyphFillBake.Bake</c>
        /// uses, from the level JSON and every RoomShell of the SAVED scene, inactive ones included (initial pose, as
        /// generated). Never a running scene: scaled or turned rooms move the marks. An empty list (bad JSON, rooms not
        /// found) fails the build in <see cref="GlyphFillProblems"/>.
        /// </summary>
        public static List<string> ExpectedGlyphs(Scene scene, string levelId)
        {
            if (Application.isPlaying) throw new InvalidOperationException("[BuildSceneGuard] the mark list is read from a saved scene, not in Play mode");
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));
            List<RoomShell> rooms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true)).ToList();
            return GlyphFillBake.Spots(level, rooms).Select(s => s.Glyph).ToList();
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
        /// A release build uses the checked-in light only: not empty, exactly the <paramref name="expected"/> marks (none
        /// missing, none extra, none twice), each <see cref="GlyphFillProblem"/> free; every line names the level and the mark. An empty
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
                else if (expected != null && expected.Count > 0 && !expected.Contains(row.Glyph))
                    problems.Add($"{at}: mark '{row.Glyph}' is not one of this level's marks");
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

        // ---- night menu backdrops (c5-look2 f453520d, BoulleeMainLightTests.Backdrop_Night_HasTheMoon) ----------------

        /// <summary>Tolerances of BoulleeMainLightTests.AssertLight: colour (sum of |dr|+|dg|+|db|), intensity, degrees.</summary>
        const float ColourTolerance = 0.01f, IntensityTolerance = 1e-3f, AngleTolerance = 0.1f;

        /// <summary>Every night variant of <see cref="MenuBackdropScenes.Variants"/>, opened from its saved file.</summary>
        public static List<string> CheckSavedNightBackdrops()
        {
            var problems = new List<string>();
            foreach (MenuBackdropScenes.Variant v in MenuBackdropScenes.Variants.Where(v => v.Night))
            {
                string path = MenuBackdropScenes.ScenePath(v);
                if (!File.Exists(path)) { problems.Add($"{path}: the scene was not generated"); continue; }
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{v.LevelId}.json"));
                if (level.sun?.night == null || level.sun.night.direction.sqrMagnitude < 1e-6f)
                {
                    problems.Add($"{path}: {v.LevelId} has no sun.night direction to check the moon against");
                    continue;
                }
                Scene scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    problems.AddRange(CheckNightBackdrop(scene, path, NightMoonColour(), BoulleeLevelStyle.TimeMoonIntensity,
                        level.sun.night.direction));
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            return problems;
        }

        /// <summary>The moon the night look gives the main light: <see cref="BoulleeNightLight"/>'s own default colour (the
        /// rig is stripped from the saved backdrop, so it is read from the code, not repeated here).</summary>
        public static Color NightMoonColour()
        {
            var go = new GameObject("BuildSceneGuard_Moon") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                return new SerializedObject(go.AddComponent<BoulleeNightLight>()).FindProperty("moonColour").colorValue;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// The scene's main light (its only root directional light: the rule of BoulleeLevelStyle.MainLight) is on and
        /// is the moon: colour, intensity, direction. A day light here is what the unsorted search used to leave.
        /// </summary>
        public static List<string> CheckNightBackdrop(Scene scene, string label, Color colour, float intensity, Vector3 travel)
        {
            Light main = MainLightOf(scene, label, out string missing);
            if (main == null) return new List<string> { missing };
            var problems = new List<string>();
            string at = $"{label}: main light '{main.name}'";
            if (!main.enabled || !main.gameObject.activeSelf) problems.Add($"{at} is off");
            float dc = Mathf.Abs(main.color.r - colour.r) + Mathf.Abs(main.color.g - colour.g) + Mathf.Abs(main.color.b - colour.b);
            if (!(dc < ColourTolerance)) problems.Add($"{at} colour {main.color}, the night moon is {colour}");
            if (!(Mathf.Abs(main.intensity - intensity) <= IntensityTolerance)) problems.Add($"{at} intensity {main.intensity}, the night moon is {intensity}");
            float angle = Vector3.Angle(main.transform.forward, travel);
            if (!(angle < AngleTolerance)) problems.Add($"{at} points {main.transform.forward}, {angle:F2} degrees off the night direction {travel.normalized}");
            return problems;
        }

        /// <summary>The scene's main light (<see cref="BoulleeLevelStyle.MainLight"/>), or null with
        /// <paramref name="problem"/> set.</summary>
        static Light MainLightOf(Scene scene, string label, out string problem)
        {
            try
            {
                problem = null;
                return BoulleeLevelStyle.MainLight(scene);
            }
            catch (InvalidOperationException e)
            {
                problem = $"{label}: no single main light in this scene ({e.Message})";
                return null;
            }
        }

        /// <summary>
        /// The day scene of every backdrop that has a night variant (MenuBackdrop_ch5): its main light is the day sun
        /// (<see cref="BoulleeLevelStyle.SunColour"/>), on, and at exactly the day sun's intensity
        /// (<see cref="BoulleeLevelStyle.SunIntensity"/>, the constant Relight writes), so the day backdrop cannot be left
        /// in the moon. The direction is not checked (the compiled room's manifest).
        /// </summary>
        public static List<string> CheckSavedDayBackdrops()
        {
            var problems = new List<string>();
            foreach (MenuBackdropScenes.Variant v in MenuBackdropScenes.Variants.Where(d => !d.Night
                         && MenuBackdropScenes.Variants.Any(n => n.Night && n.Chapter == d.Chapter && n.LevelId == d.LevelId)))
            {
                string path = MenuBackdropScenes.ScenePath(v);
                if (!File.Exists(path)) { problems.Add($"{path}: the scene was not generated"); continue; }
                Scene scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    problems.AddRange(CheckDayBackdrop(scene, path, BoulleeLevelStyle.SunColour, BoulleeLevelStyle.SunIntensity, BoulleeLevelStyle.TimeMoonIntensity));
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            return problems;
        }

        public static List<string> CheckDayBackdrop(Scene scene, string label, Color sun, float sunIntensity, float moonIntensity)
        {
            Light main = MainLightOf(scene, label, out string missing);
            if (main == null) return new List<string> { missing };
            var problems = new List<string>();
            string at = $"{label}: main light '{main.name}'";
            bool off = !main.enabled || !main.gameObject.activeSelf || main.intensity <= 0f;
            if (off) problems.Add($"{at} is off");
            float dc = Mathf.Abs(main.color.r - sun.r) + Mathf.Abs(main.color.g - sun.g) + Mathf.Abs(main.color.b - sun.b);
            if (!(dc < ColourTolerance)) problems.Add($"{at} colour {main.color}, the day sun is {sun}");
            if (!off && Mathf.Abs(main.intensity - moonIntensity) <= IntensityTolerance) problems.Add($"{at} intensity {main.intensity} is the moon's");
            else if (!off && !(Mathf.Abs(main.intensity - sunIntensity) <= IntensityTolerance)) problems.Add($"{at} intensity {main.intensity}, the day sun is {sunIntensity}");
            return problems;
        }

        /// <summary>Invalid for null and for assets (a prefab asset's objects are in no scene).</summary>
        static Scene SceneOf(UnityEngine.Object o) =>
            o is Component c && c != null ? c.gameObject.scene : o is GameObject g && g != null ? g.scene : default;
    }
}
