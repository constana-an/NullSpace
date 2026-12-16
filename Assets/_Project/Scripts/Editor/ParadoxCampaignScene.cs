using System;
using System.IO;
using System.Linq;
using NullSpace.Playtests;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.UI;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    public static class ParadoxCampaignScene
    {
        public const string Path = "Assets/_Project/Art/ParadoxSanctuary/Level_ParadoxSanctuary.unity";

        static long LocalId(UnityEngine.Object asset)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long id);
            return id;
        }

        /// <summary>Gives the saved street scene the detail colliders <see cref="ParadoxWalkFinish"/> now mounts, without a
        /// rebuild (same lighting, same everything else). Idempotent. Batch: -executeMethod ...ParadoxCampaignScene.AddSolidDetails</summary>
        [MenuItem("NULL SPACE/Levels/Add street detail colliders to the Paradox Sanctuary scene")]
        public static void AddSolidDetails()
        {
            var scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform;
            int added = ParadoxWalkFinish.SolidDetails(root.Find("Walk details"), record: true)
                + ParadoxWalkFinish.SolidArt(root.Find("ParadoxV103"), record: true);
            if (added > 0 && !EditorSceneManager.SaveScene(scene)) throw new IOException(Path);
            Debug.Log($"[ParadoxCampaignScene] street detail colliders added: {added}");
        }

        [MenuItem("NULL SPACE/Levels/Update Paradox Sanctuary campaign scene")]
        public static void Build()
        {
            const string source = ParadoxWalkTestBuilder.ScenePath;
            var open = SceneManager.GetSceneByPath(source);
            if (open.IsValid() && open.isDirty) throw new InvalidOperationException("Save the walk scene before updating the campaign scene.");
            if (SceneManager.GetSceneByPath(Path).IsValid()) throw new InvalidOperationException("Close the campaign scene before updating it.");
            var scene = open.IsValid() ? open : EditorSceneManager.OpenScene(source, OpenSceneMode.Additive);
            try
            {
                // Save a copy first. All presentation, lighting and spawn references come from the finished walk.
                if (!EditorSceneManager.SaveScene(scene, Path, true)) throw new IOException(Path);
            }
            finally { if (!open.IsValid()) EditorSceneManager.CloseScene(scene, true); }
            var campaign = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            try
            {
                // A shared bake remembers the scene it came from. Reuse the lightmaps and probe textures,
                // but bind their renderer table to this scene so a player build never pulls in the walk test.
                var original = Lightmapping.GetLightingDataAssetForScene(campaign);
                if (!original) throw new InvalidOperationException("The source scene has no baked lighting.");
                const string bakePath = "Assets/_Project/Art/ParadoxSanctuary/OperaStreetLighting.asset";
                if (!File.Exists(bakePath) && !AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), bakePath))
                    throw new IOException(bakePath);
                var bake = AssetDatabase.LoadAssetAtPath<LightingDataAsset>(bakePath);
                EditorUtility.CopySerialized(original, bake);
                var serialized = new SerializedObject(bake);
                var originalPath = AssetDatabase.GetAssetPath(original);
                var copies = AssetDatabase.LoadAllAssetsAtPath(bakePath).ToDictionary(LocalId);
                var field = serialized.GetIterator();
                while (field.Next(true))
                {
                    if (field.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var value = field.objectReferenceValue;
                    if (!value || AssetDatabase.GetAssetPath(value) != originalPath) continue;
                    field.objectReferenceValue = copies[LocalId(value)];
                }
                var owner = serialized.FindProperty("m_Scene");
                if (owner == null) throw new InvalidOperationException("Missing scene reference in the lighting data.");
                owner.objectReferenceValue = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Lightmapping.SetLightingDataAssetForScene(campaign, bake);
                var walk = campaign.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ParadoxWalkTest>(true)).Single();
                walk.enabled = false;
                var menu = new GameObject("Sanctuary menu");
                SceneManager.MoveGameObjectToScene(menu, campaign);
                var document = menu.AddComponent<UIDocument>();
                document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(LevelSceneGenerator.HudPanelSettingsPath);
                const string layout = "Assets/_Project/UI/ParadoxSanctuary.uxml";
                document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(layout) ?? throw new FileNotFoundException(layout);
                menu.AddComponent<GameMenuView>();
                var motor = campaign.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlayerMotor>()).Single();
                var goal = campaign.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<GoalZone>()).Single();
                menu.AddComponent<ParadoxStreetArrival>().Configure(motor, goal, document,
                    AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/ParadoxSanctuary/V10_3/UnityRoute.json"));
                ParadoxArcadeLamp.Place(campaign);
                ParadoxCinematicR7.Apply(campaign.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform);
                if (!EditorSceneManager.SaveScene(campaign)) throw new IOException(Path);
            }
            finally { EditorSceneManager.CloseScene(campaign, true); }
            AssetDatabase.SaveAssets();
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-paradoxDependencies");
            if (i >= 0) File.WriteAllLines(args[i + 1], AssetDatabase.GetDependencies(Path, true));
        }
    }
}
