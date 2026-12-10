using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static class ParadoxInteriorLighting
    {
        const string Folder = ParadoxWalkLookdev.Folder + "/InteriorLighting";
        const string SourceModel = ParadoxWalkLookdev.Folder + "/ParadoxV103_Lookdev.fbx";
        const string CisternVault = "SM_PS_V2_Cistern_Vaults_And_Carved_Stones";

        static readonly string[] Cistern = {
            "SM_PS_Cistern_Gallery_And_Central_Bay",
            "SM_PS_Cistern_Roof_Slabs",
            CisternVault,
            "SM_PS_V6_Cistern_Intake_Reveal_And_Watermarks"
        };

        static readonly string[] Tower = {
            "SM_PS_Tower_Landings_And_Stairs",
            "SM_PS_V2_Tower_Machinery_Gallery_And_Soffits",
            "SM_PS_V7_Tower_Open_Exit_Portal",
            "SM_PS_V7_Tower_Exit_Bronze_And_Beacons"
        };

        [MenuItem("NULL SPACE/Levels/Bake Paradox Sanctuary Interior Lighting")]
        public static void Bake() => BeginBake(false);

        public static void BakeAndVerify() => BeginBake(true);

        static void BeginBake(bool verifyAfter)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before baking.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.OpenScene(ParadoxWalkTestBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(item => item.name == "Paradox Sanctuary V10.3").transform;
            var art = root.Find("ParadoxV103");
            var receivers = FindReceivers(art);
            CreateFolder();
            SetLightmapMeshes(receivers);
            SetVaultStone(receivers.Single(r => r.name == CisternVault));
            ConfigureLights(root);
            ConfigureSettings();

            // The outer shaft shades the landings, while its exterior keeps probe lighting.
            var towerShell = art.GetComponentsInChildren<MeshRenderer>(true)
                .Single(r => r.name == "SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice");
            SetStaticGI(towerShell, false);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ParadoxWalkTestBuilder.ScenePath))
                throw new IOException("Could not save Sanctuary bake preparation.");

            Debug.Log($"[Paradox Interior] Baking {Cistern.Length} cistern and {Tower.Length} tower meshes.");
            if (!Lightmapping.BakeAsync())
                throw new InvalidOperationException("Unity could not start the Sanctuary lightmap bake.");

            var rootName = root.name;
            double nextReport = EditorApplication.timeSinceStartup + 15.0;
            void UpdateBake()
            {
                if (Lightmapping.isRunning)
                {
                    if (EditorApplication.timeSinceStartup >= nextReport)
                    {
                        Debug.Log($"[Paradox Interior] Bake {Lightmapping.buildProgress:P0}.");
                        nextReport = EditorApplication.timeSinceStartup + 15.0;
                    }
                    return;
                }

                EditorApplication.update -= UpdateBake;
                try
                {
                    CheckLightmaps(art);
                    ConfigureCisternExposure(root);
                    if (!EditorSceneManager.SaveScene(scene, ParadoxWalkTestBuilder.ScenePath))
                        throw new IOException("Could not save Sanctuary indoor lightmaps.");
                    AssetDatabase.SaveAssets();
                    var reopened = EditorSceneManager.OpenScene(ParadoxWalkTestBuilder.ScenePath, OpenSceneMode.Single);
                    var reopenedArt = reopened.GetRootGameObjects().Single(item => item.name == rootName)
                        .transform.Find("ParadoxV103");
                    CheckLightmaps(reopenedArt);
                    if (verifyAfter)
                        ParadoxWalkTestBuilder.VerifyBatch();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    if (Application.isBatchMode)
                        EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += UpdateBake;
        }

        public static void GradeAndVerify()
        {
            var scene = EditorSceneManager.OpenScene(ParadoxWalkTestBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(item => item.name == "Paradox Sanctuary V10.3").transform;
            CheckLightmaps(root.Find("ParadoxV103"));
            ConfigureCisternExposure(root);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ParadoxWalkTestBuilder.ScenePath))
                throw new IOException("Could not save the cistern exposure.");
            ParadoxWalkTestBuilder.VerifyBatch();
        }

        static void ConfigureCisternExposure(Transform root)
        {
            const string name = "Cistern lightmap exposure";
            var path = Folder + "/CisternExposure.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            if (!profile.TryGet<ColorAdjustments>(out var grade))
            {
                grade = profile.Add<ColorAdjustments>();
                AssetDatabase.AddObjectToAsset(grade, profile);
            }
            grade.postExposure.Override(2.43f);
            grade.contrast.Override(1f);
            EditorUtility.SetDirty(grade);
            EditorUtility.SetDirty(profile);

            var existing = root.Find(name);
            var go = existing ? existing.gameObject : new GameObject(name);
            go.layer = 2; // The Sanctuary camera uses the Ignore Raycast layer for Volumes.
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-41.6f, -3.03f, 6.15f);
            if (!go.TryGetComponent<BoxCollider>(out var box))
                box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(25.2f, 5.6f, 14.8f);
            if (!go.TryGetComponent<Volume>(out var volume))
                volume = go.AddComponent<Volume>();
            volume.isGlobal = false;
            volume.blendDistance = .9f;
            volume.priority = 6f;
            volume.sharedProfile = profile;
        }

        static void CreateFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(ParadoxWalkLookdev.Folder, "InteriorLighting");
        }

        static MeshRenderer[] FindReceivers(Transform art)
        {
            var renderers = art.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name);
            return Cistern.Concat(Tower).Select(name => renderers[name]).ToArray();
        }

        static void SetLightmapMeshes(IEnumerable<MeshRenderer> targets)
        {
            var targetsToUnwrap = targets.Where(r =>
                AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh) == SourceModel).ToArray();
            foreach (var target in targets)
                SetStaticGI(target, true);
            if (targetsToUnwrap.Length == 0)
                return;

            var importer = (ModelImporter)AssetImporter.GetAtPath(SourceModel);
            var wasReadable = importer.isReadable;
            if (!wasReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel);
                var source = prefab.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
                UnwrapParam.SetDefaults(out var parameters);
                parameters.packMargin = .004f;
                foreach (var target in targetsToUnwrap)
                {
                    var old = source[target.name].sharedMesh;
                    Debug.Log($"[Paradox Interior] Unwrapping {target.name} ({old.vertexCount} vertices).");
                    var mesh = Object.Instantiate(old);
                    mesh.name = target.name + "_Lightmap";
                    if (!Unwrapping.GenerateSecondaryUVSet(mesh, parameters) ||
                        !mesh.HasVertexAttribute(VertexAttribute.TexCoord1))
                        throw new InvalidOperationException($"Could not unwrap the lightmap UVs for {target.name}.");
                    var path = $"{Folder}/{mesh.name}.asset";
                    var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (asset)
                    {
                        EditorUtility.CopySerialized(mesh, asset);
                        Object.DestroyImmediate(mesh);
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(mesh, path);
                        asset = mesh;
                    }

                    var filter = target.GetComponent<MeshFilter>();
                    filter.sharedMesh = asset;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (!wasReadable)
                {
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
            }
        }

        static void SetStaticGI(MeshRenderer renderer, bool receivesLightmap)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.ContributeGI;
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
            renderer.receiveGI = receivesLightmap ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            var properties = new SerializedObject(renderer);
            var scale = properties.FindProperty("m_ScaleInLightmap");
            scale.floatValue = receivesLightmap ? 1f : 0f;
            properties.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
        }

        static void SetVaultStone(MeshRenderer vault)
        {
            // Fold the alternating ashlar and damp inserts toward one finish while retaining the trim.
            ColorUtility.TryParseHtmlString("#A2A69D", out var limestone);
            ColorUtility.TryParseHtmlString("#89928B", out var damp);
            var regular = ParadoxWalkLookdev.Stone("M_PS_Interior_Vault_Limestone", "limestone", limestone, .35f);
            var variation = ParadoxWalkLookdev.Stone("M_PS_Interior_Vault_Damp_Stone", "limestone", damp, .33f);
            var materials = vault.sharedMaterials;
            for (int i = 0; i < materials.Length; ++i)
            {
                var name = materials[i].name;
                if (name.StartsWith("M_PS_Limestone", StringComparison.Ordinal))
                    materials[i] = regular;
                else if (name is "M_PS_WaterMarkedStone" or "M_PS_BlueBasaltDoorway")
                    materials[i] = variation;
            }
            vault.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(vault);
        }

        static void ConfigureLights(Transform root)
        {
            foreach (var light in root.Find("Sanctuary lights").GetComponentsInChildren<Light>())
            {
                float intensity = light.name switch
                {
                    "Cistern_Entry" or "Cistern_Exit" => 2.45f,
                    "V2_Cistern_35.6" or "V2_Cistern_39.7" or "V2_Cistern_43.8" or "V2_Cistern_47.9" => 2.2f,
                    "Cistern_Slit" => 2.3f,
                    "V2_Cistern_Water_Bounce" => 1.2f,
                    "V6_Cistern_Intake_Cool" => 1.15f,
                    "Tower_Landing" or "Tower_Crown" or "V2_Tower_Service_Room" => 2.12f,
                    "V2_Tower_Mechanism_South" or "V2_Tower_Mechanism_North" => 1.62f,
                    "V7_Tower_Exit_Left_Warm" or "V7_Tower_Exit_Right_Warm" => .68f,
                    _ => -1f
                };
                if (intensity < 0)
                    continue;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.shadows = LightShadows.Soft;
                light.intensity = intensity;
                light.bounceIntensity = 1;
                // Soft fixtures keep the narrow ribs and portal ashlar from breaking into hard stripes.
                var settings = new SerializedObject(light);
                var radius = settings.FindProperty("m_ShadowRadius");
                if (radius != null)
                {
                    radius.floatValue = light.name.Contains("Tower_Exit") ? .18f : .28f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        static void ConfigureSettings()
        {
            var path = Folder + "/SanctuaryInteriors.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (!settings)
            {
                settings = new LightingSettings { name = "Sanctuary Interior Lighting" };
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            var appleSilicon = Application.platform == RuntimePlatform.OSXEditor &&
                SystemInfo.processorType.StartsWith("Apple", StringComparison.OrdinalIgnoreCase);
            settings.lightmapper = appleSilicon ? LightingSettings.Lightmapper.ProgressiveGPU
                : LightingSettings.Lightmapper.ProgressiveCPU;
            Debug.Log($"[Paradox Interior] Lightmapper: {settings.lightmapper} on {SystemInfo.processorType}.");
            settings.lightmapMaxSize = 1024;
            settings.lightmapResolution = 18f;
            settings.lightmapPadding = 4;
            settings.directSampleCount = 24;
            settings.indirectSampleCount = 48;
            settings.environmentSampleCount = 32;
            settings.maxBounces = 4;
            settings.ao = true;
            settings.aoMaxDistance = .65f;
            settings.aoExponentDirect = .32f;
            settings.aoExponentIndirect = 1.42f;
            Lightmapping.lightingSettings = settings;
            EditorUtility.SetDirty(settings);
        }

        internal static void CheckLightmaps(Transform art)
        {
            var maps = LightmapSettings.lightmaps;
            var receivers = FindReceivers(art);
            foreach (var r in receivers)
            {
                if (r.lightmapIndex < 0 || r.lightmapIndex >= maps.Length ||
                    !maps[r.lightmapIndex].lightmapColor || r.lightmapScaleOffset.x <= 0)
                    throw new InvalidDataException($"No baked interior lightmap on {r.name}.");
            }
            Debug.Log($"PARADOX_INTERIOR_LIGHTMAPS receivers={receivers.Length} atlases={maps.Length}");
        }
    }
}
