using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Ch6LandmarkReview
{
    const string Id = "Sandbox_SnowInn_LandmarkReview";
    const string AssetsRoot = "Assets/Ch6LandmarkReview";

    public static string Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Environment.SetEnvironmentVariable("NULLSPACE_STYLE_OVERRIDE", Id + "=SnowInn_v1");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        string scene = LevelSceneGenerator.GenerateOne(Id);
        Environment.SetEnvironmentVariable("NULLSPACE_STYLE_OVERRIDE", null);
        EditorSceneManager.OpenScene(scene);
        var replaced = new[] { "Room_GATE", "Room_YARD", "Room_POND", "Room_LEDGE", "Room_DESCENT" };
        foreach (string room in replaced)
        {
            var root = GameObject.Find(room).transform;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n == "Floor" || n.StartsWith("Floor_") || n.StartsWith("Wall_") || n.StartsWith("Gatehouse_")
                    || n.StartsWith("DoorFrame_") || n.StartsWith("StandingFrame_") || n.Contains("_Frame")
                    || n.StartsWith("Fixture_Curb_") || n.StartsWith("Fixture_Deck_") || n.StartsWith("Fixture_Gallery")
                    || n.StartsWith("Fixture_Screen") || n.StartsWith("FixtureEdge_")) r.enabled = false;
            }
            if (room == "Room_LEDGE" || room == "Room_DESCENT")
            {
                foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                    if (collider.name.StartsWith("Gatehouse_")) collider.enabled = false;
            }
        }
        Directory.CreateDirectory(AssetsRoot + "/Materials");
        var materialCache = new Dictionary<string, Material>();
        var manifest = JObject.Parse(File.ReadAllText(AssetsRoot + "/Review.json"));
        foreach (JToken part in manifest["parts"])
        {
            string file = (string)part["file"];
            string room = (string)part["room"];
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetsRoot + "/" + file);
            if (!model) throw new FileNotFoundException(file);
            Transform root = GameObject.Find(room).transform;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.Find("Geometry"));
            instance.transform.localPosition = Vector3.zero;
            // Blender exports X and Z with the opposite sign in the Unity importer.
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.localScale = Vector3.one;
            if (part["displayLook"] != null)
            {
                instance.name = (string)part["displayLook"];
                instance.transform.localPosition = new Vector3((float)part["displayPosition"][0],
                    (float)part["displayPosition"][1], (float)part["displayPosition"][2]);
                instance.transform.localRotation *= Quaternion.Euler(0f, 209f, 0f);
            }
            foreach (MeshRenderer r in instance.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(slot => MakeMaterial(slot, part["materials"], file, materialCache)).ToArray();
                if (r.name == "LEDGE_Retaining_Core" || r.name.StartsWith("LEDGE_Rock_") || r.name.StartsWith("DESCENT_") && (file.EndsWith("DescentTrail.fbx") || r.name == "DESCENT_Arrival_Pavers"))
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            }
            if (part["eggLook"] != null)
            {
                var pickup = Object.Instantiate(instance, GameObject.Find((string)part["pickupRoom"]).transform.Find("Geometry"), false);
                pickup.name = (string)part["eggLook"];
                pickup.transform.localPosition = new Vector3(0f, .13f, 0f);
            }
        }
        var pipe = GameObject.Find("PoolInlet_Inlet_A_Pipe");
        if (pipe != null) pipe.GetComponent<Renderer>().enabled = false;
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (var light in lights.Where(l => l.type == LightType.Directional)) light.intensity = 0.85f;
        RenderSettings.fogDensity = 0.013f;
        AddFill("Room_GATE", new Vector3(-3, 4, 1), new Color(.70f, .79f, 1f), 12f, 15f);
        AddFill("Room_HALL", new Vector3(-3, 2.5f, 0), new Color(1f, .59f, .28f), 9f, 11f);
        AddFill("Room_LANE", new Vector3(-4, 2.3f, 0), new Color(.45f, .77f, 1f), 11f, 10f);
        AddFill("Room_LEDGE", new Vector3(.4f, 3f, -1.9f), new Color(.97f, .88f, .82f), 3f, 10f);
        AddFill("Room_LEDGE", new Vector3(4.5f, 1.5f, -1.2f), new Color(.88f, .93f, 1f), 8f, 5f);
        foreach (var r in GameObject.Find("Room_DESCENT").transform.Find("Collision").GetComponentsInChildren<BoxCollider>())
            if (r.name == "Floor") r.enabled = false;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        return scene;
    }

    static void AddFill(string room, Vector3 local, Color color, float intensity, float range)
    {
        var go = new GameObject(room + "_ReviewFill");
        go.transform.SetParent(GameObject.Find(room).transform, false);
        go.transform.localPosition = local;
        var light = go.AddComponent<Light>();
        light.color = color;
        light.intensity = intensity;
        light.range = range;
    }

    static Material MakeMaterial(Material slot, JToken palette, string file, Dictionary<string, Material> cache)
    {
        if (!slot || palette[slot.name] is not JToken recipe) return slot;
        string pack = file.Split('/')[0];
        string key = pack + "_" + slot.name;
        if (cache.TryGetValue(key, out Material result)) return result;
        string path = AssetsRoot + "/Materials/" + key + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        if (ColorUtility.TryParseHtmlString((string)recipe["baseColorSRGB"], out Color color))
        {
            material.SetColor("_BaseColor", color);
            float emission = (float?)recipe["emissionMultiplier"] ?? 0f;
            if (emission > 0) { material.SetColor("_EmissionColor", color * emission); material.EnableKeyword("_EMISSION"); }
        }
        material.SetFloat("_Smoothness", (float?)recipe["smoothness"] ?? .2f);
        material.SetFloat("_Metallic", (float?)recipe["metallic"] ?? 0f);
        if (recipe["baseMap"]?.Type == JTokenType.String)
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(AssetsRoot + "/" + pack + "/" + (string)recipe["baseMap"]));
        EditorUtility.SetDirty(material);
        return cache[key] = material;
    }
}
