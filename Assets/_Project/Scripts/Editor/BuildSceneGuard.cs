using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullSpace.Puzzles;
using NullSpace.Rendering;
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
            problems.AddRange(CheckSavedNightLight(MonumentScenePath));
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
        public static List<string> CheckSavedNightLight(string scenePath)
        {
            if (!File.Exists(scenePath)) return new List<string> { $"{scenePath}: the scene was not generated" };
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                return CheckNightLight(scene, scenePath);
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

        /// <summary>Invalid for null and for assets (a prefab asset's objects are in no scene).</summary>
        static Scene SceneOf(UnityEngine.Object o) =>
            o is Component c && c != null ? c.gameObject.scene : o is GameObject g && g != null ? g.scene : default;
    }
}
