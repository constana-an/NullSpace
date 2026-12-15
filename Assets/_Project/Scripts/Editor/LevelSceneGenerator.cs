using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Generates one scene per level JSON in <see cref="LevelsFolder"/>, plus the shared generated assets
    /// (PF_Player prefab, HUD panel settings; the level style creates its own materials).
    /// Each scene is built in two layers: <see cref="LevelGameplayBuilder"/> (structure, collision, runtime) and the
    /// level's <see cref="ILevelStyle"/> from <see cref="LevelPresentationBuilder"/> (looks). The split lets the art and
    /// level tracks work in parallel without touching the same code (VerticalSlice_v0.2_Plan §3).
    /// Generated scenes, Build Settings and greybox materials are build output and not in git: never hand-edit them,
    /// change the data and regenerate. PF_Player is regenerated too but stays in git. The player tuning asset is
    /// created once and then left alone so feel tweaks survive regeneration.
    /// CLI: -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch
    /// </summary>
    public static class LevelSceneGenerator
    {
        public const string LevelsFolder = "Assets/_Project/Data/Levels";
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/PF_Player.prefab";
        public const string PlayerTuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";
        public const string InputActionsPath = "Assets/Settings/NullSpaceControls.inputactions";
        public const string HudUxmlPath = "Assets/_Project/UI/HUD.uxml";
        public const string HudThemePath = "Assets/_Project/UI/NullSpaceRuntimeTheme.tss";
        public const string HudPanelSettingsPath = "Assets/_Project/UI/PS_HUD.asset";
        public const string MainMenuUxmlPath = "Assets/_Project/UI/MainMenu.uxml";
        public static string MainMenuScenePath => $"{ScenesFolder}/{LevelSequence.MainMenuScene}.unity";

        [MenuItem("NULL SPACE/Generate All Level Scenes")]
        public static void GenerateAllMenu() => LogGenerated(GenerateAll(force: true));

        static void LogGenerated(List<string> scenes) =>
            Debug.Log($"[LevelSceneGenerator] Generated {scenes.Count} scene(s): {string.Join(", ", scenes)}");

        /// <summary>Batch-mode entry point (verify.sh); exits with code 1 on failure. Uses <see cref="GenerateCache"/>
        /// unless <c>NULLSPACE_GENERATE_FORCE=1</c> or <c>-forceGenerate</c>.</summary>
        public static void GenerateAllBatch()
        {
            try
            {
                LogGenerated(GenerateAll());
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Regenerates one level's scene (iteration aid for presentation work; Build Settings untouched, the
        /// player prefab and shared assets as last generated).</summary>
        public static string GenerateOne(string levelId)
        {
            if (levelId == TideCampaign.LevelId && File.Exists(TideCampaign.ScenePath)) return TideCampaign.ScenePath;
            var shared = new LevelGameplayBuilder.SharedAssets
            {
                PlayerPrefab = Load<GameObject>(PlayerPrefabPath),
                HudPanelSettings = GetOrCreatePanelSettings(),
                HudUxml = Load<VisualTreeAsset>(HudUxmlPath),
            };
            string path = GenerateScene($"{LevelsFolder}/{levelId}.json", shared, LevelPresentationBuilder.LoadStyles());
            AssetDatabase.SaveAssets();
            return path;
        }

        /// <summary>Generates every scene, or returns the last generation's scenes when <see cref="GenerateCache"/>
        /// says nothing it reads has changed (Build Settings are rewritten either way).</summary>
        public static List<string> GenerateAll() => GenerateAll(force: GenerateCache.ForcedByEnvironment);

        public static List<string> GenerateAll(bool force)
        {
            if (!force && GenerateCache.TryHit(out List<string> cached))
            {
                Debug.Log($"[LevelSceneGenerator] cache hit: {cached.Count} scene(s) unchanged since the last generation "
                          + $"({GenerateCache.StampPath}; {GenerateCache.ForceEnvVar}=1 forces)");
                EditorBuildSettings.scenes = BuildOrder(cached).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
                // A real generation in a fresh batch process leaves a saved scene open in place of the untitled one;
                // tests that save and restore the scene setup (ExteriorArtTests) need that, so a hit does the same.
                if (Application.isBatchMode && !Application.isPlaying && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                    EditorSceneManager.OpenScene(cached[0], OpenSceneMode.Single);
                return cached;
            }
            GenerateCache.Clear(); // a generation that throws half-way must not leave the old stamp standing
            ChaptersValidation.Validate(); // chapter data is config: a bad file must fail generation, never ship a fallback
            SoundBankBuilder.Build(); // S8C: the bank is checked in, but a clean clone must survive generate → test → build
            var shared = new LevelGameplayBuilder.SharedAssets
            {
                PlayerPrefab = GeneratePlayerPrefab(),
                HudPanelSettings = GetOrCreatePanelSettings(),
                HudUxml = Load<VisualTreeAsset>(HudUxmlPath),
            };
            Func<string, ILevelStyle> styleFor = LevelPresentationBuilder.LoadStyles();

            var generated = new List<string>();
            foreach (string jsonPath in Directory.GetFiles(LevelsFolder, "*.json").OrderBy(p => p))
                generated.Add(GenerateScene(jsonPath.Replace('\\', '/'), shared, styleFor));
            foreach (string levelId in LevelSequence.Levels)
                if (levelId == TideCampaign.LevelId ? !File.Exists(TideCampaign.ScenePath)
                    : levelId == OperaSanctuaryProgress.Street ? !File.Exists(OperaFinaleLook.StreetScene)
                    : !generated.Contains($"{ScenesFolder}/{levelId}.unity"))
                    throw new FileNotFoundException($"LevelSequence lists '{levelId}' but there is no {LevelsFolder}/{levelId}.json.");
            generated.Insert(0, GenerateMainMenu(shared.HudPanelSettings));
            generated.AddRange(MenuBackdropScenes.GenerateAll(shared, styleFor)); // per-chapter menu backdrops

            EditorBuildSettings.scenes = BuildOrder(generated).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();
            GenerateCache.Save(generated);
            return generated;
        }

        /// <summary>
        /// SYS-01 Build Settings order: MainMenu first (what a plain launch opens), then the player-facing sequence,
        /// then every other level (Prototype_01, sandboxes: reachable with <c>-level</c> and from tests only).
        /// </summary>
        public static List<string> BuildOrder(IEnumerable<string> scenePaths)
        {
            var all = scenePaths.ToList();
            if (all.Contains($"{ScenesFolder}/Level_C7_Opera.unity") && !all.Contains(OperaFinaleLook.StreetScene))
            {
                if (!File.Exists(OperaFinaleLook.StreetScene)) throw new FileNotFoundException(OperaFinaleLook.StreetScene);
                all.Add(OperaFinaleLook.StreetScene);
            }
            if (LevelSequence.Contains(TideCampaign.LevelId) && !all.Contains(TideCampaign.ScenePath)
                && all.Contains($"{ScenesFolder}/{Playtests.C8Trial.LevelId}.unity"))
            {
                if (!File.Exists(TideCampaign.ScenePath)) throw new FileNotFoundException(TideCampaign.ScenePath);
                all.Add(TideCampaign.ScenePath);
            }
            var ordered = new List<string>();
            void Take(string path)
            {
                if (all.Remove(path)) ordered.Add(path);
            }
            Take(MainMenuScenePath);
            foreach (string levelId in LevelSequence.Levels)
            {
                Take(levelId == TideCampaign.LevelId ? TideCampaign.ScenePath :
                    levelId == OperaSanctuaryProgress.Street ? OperaFinaleLook.StreetScene : $"{ScenesFolder}/{levelId}.unity");
            }
            ordered.AddRange(all.OrderBy(p => p, StringComparer.Ordinal));
            return ordered;
        }

        /// <summary>The MainMenu scene: a camera and the UI Toolkit menu. Not a level (no JSON).</summary>
        static string GenerateMainMenu(PanelSettings panelSettings)
        {
            Scene previous = SceneManager.GetActiveScene();
            bool additive = previous.IsValid() && !string.IsNullOrEmpty(previous.path);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            try
            {
                var cameraGo = new GameObject("MenuCamera");
                var camera = cameraGo.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = NullSpacePalette.Navy;
                cameraGo.AddComponent<AudioListener>();
                GameObject hall = ArtMenuBackdrop.Build(camera); // step 1: live Art_v2 backdrop + camera drift (art-owned)
                // global front: chapters with their own look swap the hall for their MenuBackdrop_ch<n> scene
                cameraGo.AddComponent<NullSpace.Rendering.MenuBackdropSelector>().hall = hall;

                var menu = new GameObject("MainMenu");
                var document = menu.AddComponent<UIDocument>();
                document.panelSettings = panelSettings;
                document.visualTreeAsset = Load<VisualTreeAsset>(MainMenuUxmlPath);
                menu.AddComponent<NullSpace.UI.MainMenuView>().Actions =
                    Load<UnityEngine.InputSystem.InputActionAsset>(InputActionsPath); // step 5: key rebinding in the menu

                Directory.CreateDirectory(ScenesFolder);
                if (!EditorSceneManager.SaveScene(scene, MainMenuScenePath))
                    throw new IOException($"Failed to save scene '{MainMenuScenePath}'.");
            }
            finally
            {
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, removeScene: true);
                }
            }
            return MainMenuScenePath;
        }

        /// <summary>Scene paths <see cref="GenerateAll"/> would write, one per level JSON.</summary>
        public static IEnumerable<string> ExpectedScenePaths() =>
            new[] { MainMenuScenePath }.Concat(Directory.GetFiles(LevelsFolder, "*.json").OrderBy(p => p)
                .Select(p => $"{ScenesFolder}/{LevelLayout.FromJson(File.ReadAllText(p)).levelId}.unity"))
                .Concat(MenuBackdropScenes.ScenePaths());

        static string GenerateScene(string jsonPath, LevelGameplayBuilder.SharedAssets shared, Func<string, ILevelStyle> styleFor)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(jsonPath));
            string scenePath = $"{ScenesFolder}/{level.levelId}.unity";
            if (scenePath == C8P0aBuilder.CampaignPath)
            {
                C8P0aBuilder.GenerateCampaign();
                return scenePath;
            }
            ILevelStyle style = styleFor(level.levelId);

            // Leave whatever is open alone when we can: the PlayMode test runner regenerates scenes from its own
            // bootstrap scene (GeneratedScenesSetup), and replacing that scene stalls the run in Play mode forever.
            // An untitled scene (batch startup) cannot sit next to another new scene, so there we replace it.
            Scene previous = SceneManager.GetActiveScene();
            bool additive = previous.IsValid() && !string.IsNullOrEmpty(previous.path);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene); // new objects and RenderSettings go to the level scene
            try
            {
                LevelBuildContext ctx = LevelGameplayBuilder.Build(level, Load<TextAsset>(jsonPath), shared, style.PartRenderer);
                LevelPresentationBuilder.Decorate(style, ctx);
                if (level.levelId == "Level_C7_Opera")
                {
                    OperaFinaleLook.Build(ctx);
                    OperaBackstage.Build(ctx);
                }
                if (style is OperaLevelStyle && OperaPropCollision.Build(ctx) is string opera) Debug.Log(opera); // compiled furniture
                AnamorphGameplayBuilder.BakePaint(ctx); // Ch5 §2.3: onto the final render meshes (no-op without figures)
                GlyphFillBake.Bake(ctx); // Ch5 flow marks: the compiled walls' light at each mark (no-op without marks)
                if (style is SchoolLevelStyle && SchoolProps.Build(ctx) is string props) Debug.Log(props); // ch4 interactive props (own colliders)
                RoomVisibilityBake.Bake(level);

                Directory.CreateDirectory(ScenesFolder);
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new IOException($"Failed to save scene '{scenePath}'.");
            }
            finally
            {
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, removeScene: true);
                }
            }
            return scenePath;
        }

        static GameObject GeneratePlayerPrefab()
        {
            PlayerTuning tuning = GetOrCreateTuning();
            var actions = Load<InputActionAsset>(InputActionsPath);
            GameObject rig = PlayerRigBuilder.Build(tuning, actions);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PlayerPrefabPath));
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rig, PlayerPrefabPath, out bool success);
                if (!success) throw new IOException($"Failed to save '{PlayerPrefabPath}'.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        static PlayerTuning GetOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(PlayerTuningPath);
            if (tuning != null) return tuning;
            tuning = ScriptableObject.CreateInstance<PlayerTuning>();
            AssetDatabase.CreateAsset(tuning, PlayerTuningPath);
            return tuning;
        }

        static PanelSettings GetOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(HudPanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, HudPanelSettingsPath);
            }
            settings.themeStyleSheet = Load<ThemeStyleSheet>(HudThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException($"Required asset missing: {path}");
            return asset;
        }
    }
}
