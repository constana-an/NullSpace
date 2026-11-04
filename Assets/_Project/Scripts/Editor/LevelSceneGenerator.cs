using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Generates one scene per level JSON in <see cref="LevelsFolder"/>, plus the shared generated assets
    /// (PF_Player prefab, greybox materials, HUD panel settings).
    /// Generated scenes and PF_Player are build output: never hand-edit them, change the data and regenerate.
    /// The player tuning asset is created once and then left alone so feel tweaks survive regeneration.
    /// CLI: -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch
    /// </summary>
    public static class LevelSceneGenerator
    {
        public const string LevelsFolder = "Assets/_Project/Data/Levels";
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string MaterialsFolder = "Assets/_Project/Art/Materials";
        public const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/PF_Player.prefab";
        public const string PlayerTuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";
        public const string InputActionsPath = "Assets/Settings/NullSpaceControls.inputactions";
        public const string HudUxmlPath = "Assets/_Project/UI/HUD.uxml";
        public const string HudThemePath = "Assets/_Project/UI/NullSpaceRuntimeTheme.tss";
        public const string HudPanelSettingsPath = "Assets/_Project/UI/PS_HUD.asset";
        public const string LevelRootName = "Level";
        public const string InteractablesRootName = "Interactables";
        public const string PlayerSpawnName = "PlayerSpawn";
        public const string RotationControllerName = "RoomRotation";
        public const string PreviewLineShader = "NullSpace/SHD_PreviewLine";
        public const string GlassShader = "NullSpace/SHD_Glass";
        public const string PuzzleDirectorName = "PuzzleDirector";
        public const string SignsRootName = "Signs";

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
            var shared = new SharedAssets
            {
                Materials = GetOrCreateMaterials(),
                PlayerPrefab = GeneratePlayerPrefab(),
                HudPanelSettings = GetOrCreatePanelSettings(),
                HudUxml = Load<VisualTreeAsset>(HudUxmlPath),
                PreviewLineMaterial = GetOrCreatePreviewLineMaterial(),
            };

            var generated = new List<string>();
            foreach (string jsonPath in Directory.GetFiles(LevelsFolder, "*.json").OrderBy(p => p))
                generated.Add(GenerateScene(jsonPath.Replace('\\', '/'), shared));

            EditorBuildSettings.scenes = generated.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();
            return generated;
        }

        struct SharedAssets
        {
            public GreyboxMaterials Materials;
            public GameObject PlayerPrefab;
            public PanelSettings HudPanelSettings;
            public VisualTreeAsset HudUxml;
            public Material PreviewLineMaterial;
        }

        static string GenerateScene(string jsonPath, SharedAssets shared)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(jsonPath));
            string scenePath = $"{ScenesFolder}/{level.levelId}.unity";

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLevelContents(level, Load<TextAsset>(jsonPath), shared);

            Directory.CreateDirectory(ScenesFolder);
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new IOException($"Failed to save scene '{scenePath}'.");
            return scenePath;
        }

        static void BuildLevelContents(LevelLayout level, TextAsset levelJson, SharedAssets shared)
        {
            var levelRoot = new GameObject(LevelRootName).transform;
            float eyeHeight = shared.PlayerPrefab.GetComponent<PlayerMotor>().Tuning.eyeHeight;
            var connected = new HashSet<string>(level.connections.SelectMany(c => new[] { c.a, c.b }));
            foreach (var room in level.rooms)
            {
                GameObject roomGo = GreyboxRoomBuilder.Build(room, shared.Materials, levelRoot, eyeHeight, connected);
                if (room.ceiling) AddRoomLight(roomGo.transform, room);
                if (level.HasGoal && level.goal.roomId == room.roomId) BuildGoal(level.goal, room, roomGo.transform);
            }

            if (level.signs.Count > 0)
            {
                var signsRoot = new GameObject(SignsRootName).transform;
                foreach (SignLayout sign in level.signs) BuildSign(sign, signsRoot);
            }

            var interactablesRoot = new GameObject(InteractablesRootName).transform;
            foreach (var item in level.interactables)
                BuildInteractable(item, shared.Materials, interactablesRoot);

            Quaternion spawnRotation = Quaternion.Euler(0f, level.playerSpawn.yawDegrees, 0f);
            var spawn = new GameObject(PlayerSpawnName);
            spawn.transform.SetPositionAndRotation(level.playerSpawn.position, spawnRotation);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(shared.PlayerPrefab);
            var tuning = player.GetComponent<PlayerMotor>().Tuning;
            player.transform.SetPositionAndRotation(
                level.playerSpawn.position + Vector3.up * (tuning.height * 0.5f), spawnRotation);
            var playerCamera = player.GetComponentInChildren<Camera>();
            playerCamera.clearFlags = CameraClearFlags.SolidColor;
            playerCamera.backgroundColor = NullSpacePalette.Peach;

            if (level.rooms.Any(r => r.IsRotatable))
                BuildRotationController(player.GetComponent<PlayerMotor>(), shared.PreviewLineMaterial);

            BuildGraphRuntime(levelJson, player.GetComponent<PlayerMotor>(), shared.Materials);

            var hud = new GameObject("HUD");
            var document = hud.AddComponent<UIDocument>();
            document.panelSettings = shared.HudPanelSettings;
            document.visualTreeAsset = shared.HudUxml;
            hud.AddComponent<HUDController>();
            hud.AddComponent<ScannerView>();
            hud.AddComponent<GameMenuView>();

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

        /// <summary>
        /// CONNECT and door traversal: the runtime graph reads the same level JSON the scene was generated from.
        /// </summary>
        static void BuildGraphRuntime(TextAsset levelJson, PlayerMotor player, GreyboxMaterials materials)
        {
            var graph = new GameObject("RoomGraph").AddComponent<RoomGraphManager>();
            graph.LevelJson = levelJson;
            graph.MembraneSealed = materials.Membrane;
            graph.MembraneOpen = materials.MembraneOpen;
            graph.Player = player;

            var feedback = new GameObject("SpatialFeedback").AddComponent<SpatialFeedbackAudio>();

            var traversal = new GameObject("DoorTraversal").AddComponent<DoorTraversalController>();
            traversal.Graph = graph;
            traversal.FeedbackAudio = feedback;

            var connect = new GameObject("Connect").AddComponent<ConnectController>();
            connect.Graph = graph;
            connect.FeedbackAudio = feedback;

            new GameObject("GazeDiscovery").AddComponent<SocketGazeDiscovery>().Graph = graph;

            // Every level gets Reset Puzzle; completion only when the level has a goal.
            var puzzle = new GameObject(PuzzleDirectorName).AddComponent<PuzzleDirector>();
            puzzle.Graph = graph;
            puzzle.Player = player;
            puzzle.FeedbackAudio = feedback;
        }

        /// <summary>
        /// v1.1 §4.3 Goal_C: the EXIT floor pad (Unlit, glowing), its trigger box and the warm "skylight" above it.
        /// Lives under the room's InteractionPoints, so it belongs to the shell like any fixture.
        /// </summary>
        static void BuildGoal(GoalLayout goal, RoomLayout room, Transform roomRoot)
        {
            Transform parent = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
            var go = new GameObject($"{goal.id}_{room.roomId.Replace("Room_", "")}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = goal.center;
            var zone = go.AddComponent<GoalZone>();
            zone.GoalId = go.name;
            zone.Size = goal.size;

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(pad.GetComponent<Collider>()); // paint on the floor, not a step
            pad.name = "ExitPad";
            pad.transform.SetParent(go.transform, false);
            pad.transform.localPosition = Vector3.up * 0.004f;
            pad.transform.localScale = new Vector3(goal.size.x, 0.006f, goal.size.z);
            pad.GetComponent<Renderer>().sharedMaterial =
                GetOrCreateUnlitMaterial("MAT_Greybox_ExitPad", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.55f));
            pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var label = new GameObject("ExitLabel");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = Vector3.up * 0.012f;
            // Lying on the pad, upright for someone coming from the east looking west (you enter C through C_01 on its
            // east wall, facing west).
            label.transform.localRotation = Quaternion.Euler(90f, -90f, 0f);
            AddText(label, "EXIT", 0.5f, NullSpacePalette.Navy);

            var skylight = new GameObject("Skylight");
            skylight.transform.SetParent(go.transform, false);
            skylight.transform.localPosition = Vector3.up * (room.size.y - 0.05f);
            skylight.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = skylight.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = NullSpacePalette.Peach;
            light.intensity = 6f;
            light.range = room.size.y * 2.5f;
            light.spotAngle = 70f;
            light.innerSpotAngle = 35f;
            light.shadows = LightShadows.None;
        }

        static void BuildSign(SignLayout sign, Transform parent)
        {
            var go = new GameObject($"Sign_{sign.text.Replace(' ', '_')}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(sign.position, Quaternion.Euler(0f, sign.yawDegrees, 0f));
            AddText(go, sign.text, sign.letterHeight, NullSpacePalette.Navy);
        }

        /// <summary>
        /// Greybox lettering: a legacy TextMesh (3D, not uGUI) with the built-in font. Readable from local −Z, i.e. by
        /// a viewer looking along the object's +Z.
        /// </summary>
        static void AddText(GameObject go, string text, float letterHeight, Color color)
        {
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = letterHeight / 6.4f; // ~ 1 unit per 10 font-size points
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>ROTATE verb for this scene: controller, preview lines and the placeholder rumble.</summary>
        static void BuildRotationController(PlayerMotor player, Material lineMaterial)
        {
            var go = new GameObject(RotationControllerName);
            var preview = new GameObject("Preview").AddComponent<RoomRotationPreview>();
            preview.transform.SetParent(go.transform, false);
            preview.LineMaterial = lineMaterial;
            var controller = go.AddComponent<RoomRotationController>();
            controller.Player = player;
            controller.Preview = preview;
            controller.RotationAudio = go.AddComponent<RoomRotationAudio>();
        }

        static Material GetOrCreatePreviewLineMaterial() => GetOrCreateShaderMaterial("MAT_Preview_Line", PreviewLineShader);

        /// <summary>A material on one of our hand-written shaders, keeping any values tweaked on the asset.</summary>
        static Material GetOrCreateShaderMaterial(string name, string shaderName)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{shaderName}' not found.");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddRoomLight(Transform roomRoot, RoomLayout room)
        {
            var go = new GameObject("RoomLight");
            go.transform.SetParent(roomRoot, false);
            // Mid-height and soft: a light right under the ceiling blows out into a hotspot.
            // Rotatable rooms: hangs under the shell's lamp, so after a turn it lights from the side (GDD v1.1 §4.3, a
            // cue to which way the room went). Real-time only: shells move (§1.7).
            go.transform.localPosition = Vector3.up * (room.size.y * (room.IsRotatable ? 0.8f : 0.6f));
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.9f, 0.82f);
            light.range = Mathf.Max(room.size.x, room.size.z) * 1.5f;
            light.intensity = 1.5f;
            light.shadows = LightShadows.None;
        }

        static void BuildInteractable(InteractableLayout item, GreyboxMaterials materials, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); // keeps its BoxCollider: devices are solid
            go.name = item.id;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = item.position + Vector3.up * (item.size.y * 0.5f);
            go.transform.localScale = item.size;
            go.GetComponent<Renderer>().sharedMaterial = materials.Wall;
            go.AddComponent<DebugToggleInteractable>();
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

        static GreyboxMaterials GetOrCreateMaterials()
        {
            return new GreyboxMaterials
            {
                Floor = GetOrCreateMaterial("MAT_Greybox_Salmon", NullSpacePalette.Salmon),
                Wall = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                DoorFrame = GetOrCreateMaterial("MAT_Greybox_SignalRed", NullSpacePalette.SignalRed),
                DoorFrameFixed = GetOrCreateMaterial("MAT_Greybox_Navy", NullSpacePalette.Navy),
                // Unlit so the linked film reads as light against the lit warm walls (a lit Peach blended into them).
                MembraneOpen = GetOrCreateUnlitMaterial("MAT_Greybox_MembraneOpen", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.4f)),
                Membrane = GetOrCreateMaterial("MAT_Greybox_Membrane", NullSpacePalette.Membrane),
                Band = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                BandLine = GetOrCreateMaterial("MAT_Greybox_Navy", NullSpacePalette.Navy),
                AxisDisc = GetOrCreateMaterial("MAT_Greybox_SignalRed", NullSpacePalette.SignalRed),
                Lamp = GetOrCreateUnlitMaterial("MAT_Greybox_Lamp", NullSpacePalette.Ivory),
                Glass = GetOrCreateShaderMaterial("MAT_Greybox_Glass", GlassShader),
            };
        }

        /// <summary>Flat colour, unaffected by lighting: for things that should read as light sources.</summary>
        static Material GetOrCreateUnlitMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                throw new InvalidOperationException("URP Unlit shader not found; is URP the active pipeline?");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.shaderKeywords = Array.Empty<string>();
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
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

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException($"Required asset missing: {path}");
            return asset;
        }
    }
}
