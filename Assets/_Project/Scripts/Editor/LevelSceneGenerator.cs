using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Generates one scene per level JSON in <see cref="LevelsFolder"/>.
    /// Generated scenes are build output of the data: never hand-edit them, change the JSON and regenerate.
    /// CLI: -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch
    /// </summary>
    public static class LevelSceneGenerator
    {
        public const string LevelsFolder = "Assets/_Project/Data/Levels";
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string MaterialsFolder = "Assets/_Project/Art/Materials";
        public const string LevelRootName = "Level";
        public const string PlayerSpawnName = "PlayerSpawn";
        public const float EyeHeight = 1.7f;

        [MenuItem("NULL SPACE/Generate All Level Scenes")]
        public static void GenerateAllMenu()
        {
            var scenes = GenerateAll();
            Debug.Log($"[LevelSceneGenerator] Generated {scenes.Count} scene(s): {string.Join(", ", scenes)}");
        }

        /// <summary>Batch-mode entry point; exits with code 1 on failure.</summary>
        public static void GenerateAllBatch()
        {
            try
            {
                GenerateAllMenu();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static List<string> GenerateAll()
        {
            var generated = new List<string>();
            foreach (string jsonPath in Directory.GetFiles(LevelsFolder, "*.json").OrderBy(p => p))
                generated.Add(GenerateScene(jsonPath.Replace('\\', '/')));

            var buildScenes = generated.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            EditorBuildSettings.scenes = buildScenes;
            AssetDatabase.SaveAssets();
            return generated;
        }

        /// <summary>Generates (overwrites) the scene for one level JSON and returns its asset path.</summary>
        public static string GenerateScene(string jsonPath)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(jsonPath));
            string scenePath = $"{ScenesFolder}/{level.levelId}.unity";

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLevelContents(level, GetOrCreateMaterials());

            Directory.CreateDirectory(ScenesFolder);
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new IOException($"Failed to save scene '{scenePath}'.");
            return scenePath;
        }

        static void BuildLevelContents(LevelLayout level, GreyboxMaterials materials)
        {
            var levelRoot = new GameObject(LevelRootName).transform;
            foreach (var room in level.rooms)
                GreyboxRoomBuilder.Build(room, materials, levelRoot);

            Quaternion spawnRotation = Quaternion.Euler(0f, level.playerSpawn.yawDegrees, 0f);
            var spawn = new GameObject(PlayerSpawnName);
            spawn.transform.SetPositionAndRotation(level.playerSpawn.position, spawnRotation);

            // Placeholder viewpoint until Sprint 1's player rig replaces it.
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.SetPositionAndRotation(level.playerSpawn.position + Vector3.up * EyeHeight, spawnRotation);
            var camera = cameraGo.AddComponent<Camera>();
            camera.fieldOfView = 70f;
            camera.nearClipPlane = 0.05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = NullSpacePalette.Peach;
            cameraGo.AddComponent<AudioListener>();

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.93f, 0.86f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = NullSpacePalette.Peach;
            RenderSettings.ambientEquatorColor = NullSpacePalette.Salmon;
            RenderSettings.ambientGroundColor = NullSpacePalette.Navy;
        }

        static GreyboxMaterials GetOrCreateMaterials()
        {
            return new GreyboxMaterials
            {
                Floor = GetOrCreateMaterial("MAT_Greybox_Salmon", NullSpacePalette.Salmon),
                Wall = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                DoorFrame = GetOrCreateMaterial("MAT_Greybox_SignalRed", NullSpacePalette.SignalRed),
            };
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    throw new InvalidOperationException("URP Lit shader not found; is URP the active pipeline?");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
