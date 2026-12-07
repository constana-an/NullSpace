using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    public static class C7OperaReferenceBuilder
    {
        const string AssetFolder = "Assets/_Project/Art/Chapter7/OperaReference";
        const string ScenePath = "Assets/_Project/Scenes/Level_C7_OperaReference.unity";
        const string PrefabPath = AssetFolder + "/PF_C7_OperaReference.prefab";
        const string PlayerPath = "Assets/_Project/Prefabs/Player/PF_Player.prefab";

        [Serializable]
        sealed class SceneData
        {
            public Finish[] materials;
            public Fixture[] lights;
            public Vector3[] foyerStair;
        }

        [Serializable]
        sealed class Finish
        {
            public string name;
            public string color;
            public string baseMap, normalMap, maskMap;
            public float metallic, smoothness, emission, normalStrength;
        }

        [Serializable]
        sealed class Fixture
        {
            public string name, kind, bake;
            public float[] position, color, target;
            public float intensity, range, angle;
            public bool shadows;
        }

        [MenuItem("NULL SPACE/Levels/Build C7 Opera Reference")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = JsonUtility.FromJson<SceneData>(File.ReadAllText(AssetFolder + "/SceneData.json"));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("URP Lit shader unavailable.");

            Directory.CreateDirectory(AssetFolder + "/Materials");
            var materials = data.materials.ToDictionary(finish => finish.name, finish => MakeMaterial(finish, shader));
            var building = new GameObject("C7 Opera Reference");
            var visual = InstantiateModel("C7_OperaReference", building.transform);
            var landings = InstantiateModel("C7_OperaReference_Landings", visual.transform, lightmapUV: true);
            var landingRenderers = landings.GetComponentsInChildren<MeshRenderer>().ToHashSet();
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var materialName = "M_C7R_" + renderer.gameObject.name.Split('_').Last();
                renderer.sharedMaterial = materials[materialName];
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic
                    | StaticEditorFlags.ReflectionProbeStatic;
                if (landingRenderers.Contains(renderer))
                {
                    flags |= StaticEditorFlags.ContributeGI;
                    renderer.receiveGI = ReceiveGI.Lightmaps;
                }
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
            }

            var collision = InstantiateModel("C7_OperaReference_Collision", building.transform);
            PrefabUtility.UnpackPrefabInstance(collision, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var filter in collision.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer)
                    UnityEngine.Object.DestroyImmediate(renderer);
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                UnityEngine.Object.DestroyImmediate(filter);
            }

            float lateralSign = Mathf.Sign(visual.GetComponentsInChildren<MeshRenderer>()
                .Single(r => r.name.Contains("_SalonEnd_")).bounds.center.x);
            var lighting = new GameObject("Opera fixtures").transform;
            lighting.SetParent(building.transform, false);
            Vector3 ToUnity(float[] xyz) => new Vector3(lateralSign * xyz[0], xyz[2], xyz[1]);
            foreach (var fixture in data.lights)
            {
                var obj = new GameObject(fixture.name);
                obj.transform.SetParent(lighting, false);
                obj.transform.localPosition = ToUnity(fixture.position);
                var light = obj.AddComponent<Light>();
                light.color = new Color(fixture.color[0], fixture.color[1], fixture.color[2]);
                light.intensity = fixture.intensity;
                light.range = fixture.range;
                if (fixture.kind == "spot")
                {
                    light.type = LightType.Spot;
                    light.spotAngle = fixture.angle;
                    light.innerSpotAngle = fixture.angle * .67f;
                    obj.transform.localRotation = Quaternion.LookRotation(
                        ToUnity(fixture.target) - obj.transform.localPosition, Vector3.up);
                }
                else
                {
                    light.type = LightType.Point;
                }
                light.shadows = fixture.shadows ? LightShadows.Soft : LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                light.lightmapBakeType = fixture.bake switch
                {
                    "mixed" => LightmapBakeType.Mixed,
                    "baked" => LightmapBakeType.Baked,
                    _ => LightmapBakeType.Realtime
                };
                if (fixture.bake == "mixed")
                    light.shadowBias = .12f;
                if (fixture.shadows && (fixture.bake == "mixed" || fixture.name == "NicheSculptureKey"))
                {
                    var lightData = new SerializedObject(light.GetUniversalAdditionalLightData());
                    lightData.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    lightData.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var probes = AddLandingReflectionProbes(building.transform, lateralSign);
            PrefabUtility.SaveAsPrefabAssetAndConnect(building, PrefabPath, InteractionMode.AutomatedAction);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PlayerPath), scene);
            var body = player.GetComponent<CapsuleCollider>();
            player.transform.position = new Vector3(0, body.height * .5f - body.center.y + .045f, 1.65f);
            var camera = player.GetComponentInChildren<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.082f, .109f, .166f);

            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            AddOperaVolume();

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.33f, .276f, .23f);
            var moon = new GameObject("Exterior moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(.62f, .75f, 1f);
            moon.intensity = .18f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(37f, -21f, 0);

            ConfigureLandingBake();
            Validate(visual, collision, body.radius, body.height, lateralSign, data.foyerStair);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            if (!Lightmapping.Bake())
                throw new InvalidOperationException("Could not bake the landing lightmaps.");
            var lightmappedCount = landingRenderers.Count(r => r.lightmapIndex >= 0
                && r.lightmapIndex < LightmapSettings.lightmaps.Length);
            if (lightmappedCount == 0)
                throw new InvalidOperationException("The landing bake produced no assigned lightmaps.");
            foreach (var probe in probes)
            {
                if (probe.bakedTexture)
                    continue;
                var path = AssetFolder + "/" + probe.name + ".exr";
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    throw new IOException("Could not bake " + probe.name);
            }
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save baked lighting for " + ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"C7_LANDING_BAKED {lightmappedCount} renderers, "
                + $"{LightmapSettings.lightmaps.Length} atlases, {probes.Count(p => p.bakedTexture)} reflection cubemaps");

            var saved = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!saved.GetRootGameObjects().Any(root => root.GetComponentInChildren<Camera>()))
                throw new InvalidOperationException("Saved scene is missing the player camera.");
            Debug.Log("C7_REFERENCE_SCENE_SAVED " + ScenePath);
        }

        static ReflectionProbe[] AddLandingReflectionProbes(Transform building, float lateralSign)
        {
            var probes = new ReflectionProbe[2];
            for (int i = 0; i < probes.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var obj = new GameObject(i == 0 ? "LandingReflectionWest" : "LandingReflectionEast");
                obj.transform.SetParent(building, false);
                obj.transform.localPosition = new Vector3(lateralSign * side * 7.95f, 4.8f, 12.25f);
                var probe = obj.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Baked;
                probe.boxProjection = true;
                probe.size = new Vector3(6.28f, 4.5f, 4.25f);
                probe.center = new Vector3(0, -.14f, .14f);
                probe.blendDistance = .70f;
                probe.importance = 3;
                probe.resolution = 128;
                probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = new Color(.082f, .075f, .064f, 1f);
                probe.intensity = .62f;
                probe.farClipPlane = 28f;
                probes[i] = probe;
            }
            return probes;
        }

        static void ConfigureLandingBake()
        {
            const string path = AssetFolder + "/LandingLighting.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (!settings)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapMaxSize = 1024;
            settings.lightmapResolution = 31f;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 192;
            settings.environmentSampleCount = 64;
            settings.maxBounces = 3;
            Lightmapping.lightingSettings = settings;
            EditorUtility.SetDirty(settings);
        }

        static void AddOperaVolume()
        {
            const string profilePath = AssetFolder + "/OperaVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            var tone = VolumeOverride<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var color = VolumeOverride<ColorAdjustments>(profile);
            color.postExposure.Override(.20f);
            color.contrast.Override(9f);
            color.saturation.Override(5f);

            var bloom = VolumeOverride<Bloom>(profile);
            bloom.threshold.Override(1.16f);
            bloom.intensity.Override(.127f);
            bloom.scatter.Override(.55f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Opera color and bloom").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 12;
            volume.sharedProfile = profile;
        }

        static T VolumeOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var component))
            {
                component = profile.Add<T>();
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(component);
            return component;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path)
                ?? throw new FileNotFoundException("Missing Unity asset", path);
        }

        static GameObject InstantiateModel(string name, Transform parent, bool lightmapUV = false)
        {
            var path = AssetFolder + "/" + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.bakeAxisConversion
                || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.importTangents != ModelImporterTangents.CalculateMikk
                || importer.generateSecondaryUV != lightmapUV)
            {
                importer.bakeAxisConversion = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.generateSecondaryUV = lightmapUV;
                importer.SaveAndReimport();
            }
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);
            obj.name = name;
            return obj;
        }

        static Material MakeMaterial(Finish finish, Shader shader)
        {
            var path = AssetFolder + "/Materials/" + finish.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (!ColorUtility.TryParseHtmlString("#" + finish.color, out var color))
                throw new InvalidDataException(finish.name + " has an invalid color.");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", finish.metallic);
            material.SetFloat("_Smoothness", finish.smoothness);
            var baseMap = string.IsNullOrEmpty(finish.baseMap) ? null : Load<Texture2D>(TexturePath(finish.baseMap));
            material.SetTexture("_BaseMap", baseMap);
            if (!string.IsNullOrEmpty(finish.normalMap))
            {
                var normalPath = TexturePath(finish.normalMap);
                var importer = (TextureImporter)AssetImporter.GetAtPath(normalPath);
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                material.SetTexture("_BumpMap", Load<Texture2D>(normalPath));
                material.SetFloat("_BumpScale", finish.normalStrength);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
                material.SetTexture("_BumpMap", null);
            }
            if (!string.IsNullOrEmpty(finish.maskMap))
            {
                var maskPath = TexturePath(finish.maskMap);
                var importer = (TextureImporter)AssetImporter.GetAtPath(maskPath);
                if (importer.sRGBTexture || importer.alphaSource != TextureImporterAlphaSource.FromInput
                    || importer.alphaIsTransparency)
                {
                    importer.sRGBTexture = false;
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.alphaIsTransparency = false;
                    importer.SaveAndReimport();
                }
                var mask = Load<Texture2D>(maskPath);
                material.SetTexture("_MetallicGlossMap", mask);
                material.SetTexture("_OcclusionMap", mask);
                material.SetFloat("_OcclusionStrength", .77f);
                material.SetFloat("_Smoothness", 1f);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                material.SetTexture("_MetallicGlossMap", null);
                material.SetTexture("_OcclusionMap", null);
                material.DisableKeyword("_METALLICSPECGLOSSMAP");
                material.DisableKeyword("_OCCLUSIONMAP");
            }

            if (finish.emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * finish.emission);
                material.SetTexture("_EmissionMap", baseMap);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
                material.SetTexture("_EmissionMap", null);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static string TexturePath(string path) => path.StartsWith("Assets/", StringComparison.Ordinal)
            ? path
            : AssetFolder + "/Textures/" + path;

        static Vector3 Point(float x, float forward, float height = 0) => new Vector3(x, height, forward);

        static void Validate(GameObject visual, GameObject collision, float radius, float height, float lateralSign, Vector3[] foyerStair)
        {
            var renderers = visual.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0 || renderers.Any(r => !r.sharedMaterial))
                throw new InvalidOperationException("Visible meshes or URP materials are missing.");
            var theatreRenderers = renderers.Where(r => !r.name.StartsWith("SM_09_")).ToArray();
            if (theatreRenderers.Length == renderers.Length)
                throw new InvalidOperationException("The street scenery was not imported.");
            var box = theatreRenderers[0].bounds;
            foreach (var renderer in theatreRenderers)
                box.Encapsulate(renderer.bounds);
            if (box.size.x < 50.6f || box.size.x > 52.7f || box.size.y < 13f || box.size.y > 15.5f
                || box.size.z < 62f || box.size.z > 65f)
                throw new InvalidOperationException("Unexpected imported size: " + box.size);

            Physics.SyncTransforms();
            int count = CheckRoute(collision, radius, height, "foyer and stalls",
                Point(0, -1.55f), Point(0, 16.16f), Point(0, 39.56f));
            count += CheckRoute(collision, radius, height, "foyer to green salon",
                Point(0, 9.32f), Point(lateralSign * 12.35f, 9.32f));
            float orchestraEntry = -8.70f * lateralSign;
            count += CheckRoute(collision, radius, height, "orchestra entrance and pit",
                Point(-10.75f * lateralSign, 34.70f), Point(-10.75f * lateralSign, 36.38f),
                Point(orchestraEntry, 36.38f), Point(orchestraEntry, 37.13f),
                Point(orchestraEntry, 40.34f, -2.13f), Point(orchestraEntry, 41.45f, -2.13f),
                Point(-5.70f * lateralSign, 41.45f, -2.13f), Point(-.92f * lateralSign, 41.45f, -2.13f));
            count += CheckRoute(collision, radius, height, "dressing room through stage call to wing",
                Point(3.27f * lateralSign, 53.80f, .85f), Point(5.28f * lateralSign, 54.34f, .85f),
                Point(5.28f * lateralSign, 58.79f, .85f), Point(9.15f * lateralSign, 58.79f, .85f),
                Point(9.15f * lateralSign, 51.06f, .85f), Point(10.76f * lateralSign, 50.32f, .85f),
                Point(10.76f * lateralSign, 46.65f, .85f));
            Vector3 Lobby(float x, float forward) => Point(x * lateralSign, forward);
            count += CheckRoute(collision, radius, height, "foyer to cloakroom counter",
                Lobby(-6.35f, 3.48f), Lobby(-13.18f, 3.48f), Lobby(-13.18f, 6.48f));
            count += CheckRoute(collision, radius, height, "west lobby to washroom and stall",
                Lobby(-12.40f, 3.48f), Lobby(-18.51f, 3.48f), Lobby(-18.51f, 6.91f),
                Lobby(-19.26f, 7.82f), Lobby(-19.26f, 9.17f));
            count += CheckRoute(collision, radius, height, "west lobby side exit",
                Lobby(-12.40f, 3.48f), Lobby(-23.15f, 3.48f));
            count += CheckRoute(collision, radius, height, "side landing to courtyard",
                Lobby(-23.15f, 3.53f), Lobby(-24.062f, 3.53f),
                Point(-25.277f * lateralSign, 3.53f, -.48f),
                Point(-27.42f * lateralSign, 3.53f, -.48f));
            var eastEntry = Lobby(10.86f, 3.59f);
            count += CheckRoute(collision, radius, height, "east lobby to box office",
                Lobby(0, 3.59f), eastEntry, Lobby(12.65f, 4.06f), Lobby(12.65f, 2.26f));
            count += CheckRoute(collision, radius, height, "east lobby to washroom cubicles",
                eastEntry, Lobby(11.40f, 4.04f), Lobby(18.34f, 4.04f),
                Lobby(18.34f, 2.23f), Lobby(21.10f, 2.23f), Lobby(18.34f, 2.23f),
                Lobby(18.34f, .73f), Lobby(21.10f, .73f));
            count += CheckRoute(collision, radius, height, "east lobby to interval buffet",
                eastEntry, Lobby(11.40f, 4.04f), Lobby(18.39f, 4.04f),
                Lobby(18.39f, 6.29f), Lobby(19.13f, 8.55f));
            count += CheckRoute(collision, radius, height, "crossover to scenery store",
                Point(0, 53.83f, .85f), Point(-9.21f * lateralSign, 53.83f, .85f),
                Point(-9.21f * lateralSign, 58.13f, .85f), Point(-7.15f * lateralSign, 58.61f, .85f));
            count += CheckRoute(collision, radius, height, "box gallery to shared anteroom and back",
                Point(7.25f * lateralSign, 15.70f, 3.20f),
                Point(11.30f * lateralSign, 15.70f, 3.20f),
                Point(11.30f * lateralSign, 18.445f, 3.20f),
                Point(8.21f * lateralSign, 18.445f, 3.20f),
                Point(11.30f * lateralSign, 18.445f, 3.20f),
                Point(11.30f * lateralSign, 21.30f, 3.20f));
            count += CheckRoute(collision, radius, height, "upper gallery return to usher recess",
                Point(11.25f * lateralSign, 18.55f, 6.24f),
                Point(11.25f * lateralSign, 16.08f, 6.24f),
                Point(9.31f * lateralSign, 15.70f, 6.24f),
                Point(11.25f * lateralSign, 16.08f, 6.24f));
            foreach (var side in new[] {-1, 1})
            {
                count += CheckRoute(collision, radius, height, "stalls and stage wing",
                    Point(0, 16.12f), Point(side * 10.76f, 16.12f), Point(side * 10.76f, 39.45f),
                    Point(side * 10.76f, 42.13f, .85f), Point(side * 10.76f, 50.08f, .85f),
                    Point(side * 9.15f, 50.82f, .85f), Point(side * 9.15f, 53.77f, .85f),
                    Point(0, 53.77f, .85f));
                count += CheckRoute(collision, radius, height, "foyer staircase",
                    new[] { Point(0, 5.48f), Point(side * 3.61f, 5.48f) }
                    .Concat(foyerStair.Select(p => Point(side * p.x, p.z, p.y)))
                    .Concat(new[] { Point(side * 7.29f, 11.44f, 3.20f),
                                    Point(side * 7.25f, 12.42f, 3.20f),
                                    Point(side * 7.25f, 15.69f, 3.20f) }).ToArray());
                count += CheckRoute(collision, radius, height, "upper gallery staircase and return",
                    Point(side * 7.25f, 15.70f, 3.20f), Point(side * 11.30f, 15.70f, 3.20f),
                    Point(side * 11.30f, 35.12f, 3.20f), Point(side * 11.30f, 41.39f, 6.24f),
                    Point(side * 11.30f, 41.84f, 6.24f), Point(side * 9.68f, 41.84f, 6.24f),
                    Point(side * 9.68f, 34.66f, 6.24f), Point(side * 11.25f, 34.66f, 6.24f),
                    Point(side * 11.25f, 15.72f, 6.24f));
            }

            foreach (var mesh in collision.GetComponentsInChildren<MeshCollider>())
                if (!mesh.sharedMesh || mesh.convex)
                    throw new InvalidOperationException("Invalid static collision mesh " + mesh.name);
            Debug.Log($"C7_REFERENCE_VALIDATED {renderers.Length} renderers; " +
                      $"{collision.GetComponentsInChildren<MeshCollider>().Length} colliders; " +
                      $"{count} floor and player-capsule samples; bounds {box.size}");
        }

        static int CheckRoute(GameObject collision, float radius, float height, string name, params Vector3[] points)
        {
            int total = 0;
            for (int i = 1; i < points.Length; i++)
            {
                int samples = Mathf.CeilToInt(Vector3.Distance(points[i - 1], points[i]) / .14f);
                for (int sample = 0; sample <= samples; sample++)
                {
                    var expected = Vector3.Lerp(points[i - 1], points[i], sample / (float)samples);
                    if (!Physics.Raycast(expected + Vector3.up * .18f, Vector3.down, out var hit, .36f)
                        || !hit.transform.IsChildOf(collision.transform)
                        || Vector3.Angle(Vector3.up, hit.normal) > 45f)
                        throw new InvalidOperationException($"Missing walkable floor for {name} at {expected}.");

                    // Start slightly above the floor to avoid counting the walking surface as an obstruction.
                    var low = hit.point + Vector3.up * (radius + .19f);
                    var high = hit.point + Vector3.up * (height - radius + .03f);
                    var obstruction = Physics.OverlapCapsule(low, high, radius - .015f)
                        .FirstOrDefault(c => c.transform.IsChildOf(collision.transform));
                    if (obstruction)
                        throw new InvalidOperationException($"Player blocked by {obstruction.name} on {name} at {expected}.");
                    total++;
                }
            }
            return total;
        }
    }
}
