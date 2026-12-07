using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    public static class C7LanternOperaBuilder
    {
        const string AssetFolder = "Assets/_Project/Art/Chapter7/LanternOpera";
        const string ScenePath = "Assets/_Project/Scenes/Level_C7_LanternOpera.unity";
        const string PrefabPath = AssetFolder + "/PF_C7_LanternOpera.prefab";
        const string PlayerPath = "Assets/_Project/Prefabs/Player/PF_Player.prefab";

        [Serializable]
        sealed class SceneData
        {
            public Finish[] materials;
            public Fixture[] lights;
        }

        [Serializable]
        sealed class Finish
        {
            public string name;
            public string color;
            public string baseMap, normalMap;
            public float metallic, smoothness, emission, normalStrength;
        }

        [Serializable]
        sealed class Fixture
        {
            public string name;
            public float[] position, color;
            public float intensity, range;
        }

        [MenuItem("NULL SPACE/Levels/Build C7 Lantern Opera")]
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
            var building = new GameObject("C7 Lantern Opera");
            var visual = InstantiateModel("C7_LanternOpera", building.transform);
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var materialName = "M_C7_" + renderer.gameObject.name.Split('_').Last();
                renderer.sharedMaterial = materials[materialName];
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            var collision = InstantiateModel("C7_LanternOpera_Collision", building.transform);
            PrefabUtility.UnpackPrefabInstance(collision, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var filter in collision.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer)
                    UnityEngine.Object.DestroyImmediate(renderer);
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                UnityEngine.Object.DestroyImmediate(filter);
            }

            var lighting = new GameObject("Opera fixtures").transform;
            lighting.SetParent(building.transform, false);
            foreach (var fixture in data.lights)
            {
                var obj = new GameObject(fixture.name);
                obj.transform.SetParent(lighting, false);
                obj.transform.localPosition = new Vector3(fixture.position[0], fixture.position[2], fixture.position[1]);
                var light = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(fixture.color[0], fixture.color[1], fixture.color[2]);
                light.intensity = fixture.intensity;
                light.range = fixture.range;
                light.renderMode = LightRenderMode.Auto;
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(building, PrefabPath, InteractionMode.AutomatedAction);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PlayerPath), scene);
            var body = player.GetComponent<CapsuleCollider>();
            player.transform.position = new Vector3(0, body.height * .5f - body.center.y + .045f, 2.55f);
            var camera = player.GetComponentInChildren<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .075f, .12f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.37f, .42f, .50f);
            RenderSettings.ambientEquatorColor = new Color(.28f, .27f, .27f);
            RenderSettings.ambientGroundColor = new Color(.18f, .17f, .18f);
            var moon = new GameObject("Exterior moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(.62f, .75f, 1f);
            moon.intensity = .65f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(37f, -21f, 0);

            Validate(visual, collision, body.radius, body.height);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();

            var saved = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!saved.GetRootGameObjects().Any(root => root.GetComponentInChildren<Camera>()))
                throw new InvalidOperationException("Saved scene is missing the player camera.");
            Debug.Log("C7_OPERA_SCENE_SAVED " + ScenePath);
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path)
                ?? throw new FileNotFoundException("Missing Unity asset", path);
        }

        static GameObject InstantiateModel(string name, Transform parent)
        {
            var path = AssetFolder + "/" + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.bakeAxisConversion
                || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.importTangents != ModelImporterTangents.CalculateMikk)
            {
                importer.bakeAxisConversion = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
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
            if (!string.IsNullOrEmpty(finish.baseMap))
                material.SetTexture("_BaseMap", Load<Texture2D>(TexturePath(finish.baseMap)));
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
            if (finish.emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * finish.emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static string TexturePath(string path) => path.StartsWith("Assets/", StringComparison.Ordinal)
            ? path
            : AssetFolder + "/Textures/" + path;

        static Vector3 Point(float x, float forward, float height = 0) => new Vector3(x, height, forward);

        static void Validate(GameObject visual, GameObject collision, float radius, float height)
        {
            var renderers = visual.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0 || renderers.Any(r => !r.sharedMaterial))
                throw new InvalidOperationException("Visible meshes or URP materials are missing.");
            var box = renderers[0].bounds;
            foreach (var renderer in renderers)
                box.Encapsulate(renderer.bounds);
            if (Vector3.Distance(box.size, new Vector3(22.44f, 12.34f, 66.71f)) > .08f)
                throw new InvalidOperationException("Unexpected imported size: " + box.size);

            Physics.SyncTransforms();
            int count = 0;
            count += CheckRoute(collision, radius, height, "entry to stalls",
                Point(0, -2.55f), Point(0, 10.72f), Point(0, 40.1f));
            foreach (var side in new[] {-1, 1})
            {
                count += CheckRoute(collision, radius, height, "stage wing and dressing room",
                    Point(0, 40.1f), Point(side * 9.64f, 40.1f), Point(side * 9.64f, 40.8f),
                    Point(side * 9.64f, 44.4f, .72f), Point(side * 9.64f, 49.67f, .72f),
                    Point(side * 8.45f, 50.45f, .72f), Point(side * 8.45f, 54.11f, .72f),
                    Point(side * 6.05f, 54.37f, .72f), Point(side * 6.05f, 59.25f, .72f));
                count += CheckRoute(collision, radius, height, "atrium stair to lower gallery",
                    Point(0, 10.18f), Point(side * 7.27f, 10.18f), Point(side * 7.27f, 11.15f),
                    Point(side * 7.27f, 17.75f, 3), Point(side * 7.27f, 23.28f, 3),
                    Point(0, 23.28f, 3));
                count += CheckRoute(collision, radius, height, "lower to upper gallery",
                    Point(side * 9.83f, 33.80f, 3), Point(side * 9.83f, 34.53f, 3),
                    Point(side * 9.83f, 41.16f, 6), Point(side * 9.83f, 41.86f, 6),
                    Point(side * 8.02f, 41.86f, 6), Point(side * 8.02f, 23.26f, 6), Point(0, 23.26f, 6));
            }

            foreach (var mesh in collision.GetComponentsInChildren<MeshCollider>())
                if (!mesh.sharedMesh || mesh.convex)
                    throw new InvalidOperationException("Invalid static collision mesh " + mesh.name);
            Debug.Log($"C7_OPERA_VALIDATED {renderers.Length} renderers; " +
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
