using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    internal static class ParadoxArcadeLamp
    {
        internal const string Name = "North arcade double lamp";
        const string Materials = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Materials/M_PS_";
        const string Folder = ParadoxWalkLookdev.Folder + "/";

        internal static void Place(Scene scene)
        {
            ParadoxHeadgateWheel.Place(scene, Material("V8_Warm_Route_Bronze"), Material("BlackenedIron"), Material("AmberLanternGlass"));
            Dress(scene);
        }

        static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(Folder + path) ?? throw new FileNotFoundException(path);

        static void Mount(Transform parent, string name, Material mat)
        {
            var node = parent.Find(name);
            if (!node)
            {
                node = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                node.SetParent(parent, false);
            }
            var source = Load<GameObject>(name + ".fbx").GetComponentInChildren<MeshFilter>();
            node.localPosition = source.transform.position;
            node.localRotation = source.transform.rotation;
            node.localScale = source.transform.lossyScale;
            node.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            node.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        internal static void Dress(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var root = roots.Single(go => go.name == "Paradox Sanctuary V10.3").transform;
            var art = root.Find("ParadoxV103");
            var bridge = Load<Mesh>("North.arcadebed");
            var tower = AssetDatabase.LoadAllAssetsAtPath(Folder + "North.arcadebed")
                .OfType<Mesh>().Single(m => m != bridge);
            void Replace(string name, Mesh bed)
            {
                var filter = art.Find(name).GetComponent<MeshFilter>();
                filter.sharedMesh = bed;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            }
            Replace(NorthBedImporter.Bridge, bridge);
            Replace(NorthBedImporter.Tower, tower);

            var mat = Load<Material>("Materials/NorthGallery.mat");
            Mount(root, "ServiceFlights", mat);
            Mount(root, "StreetArrival", mat);
            Mount(root, "TowerUndercroft", mat);
            Mount(root, "PassageLanterns", mat);
            Mount(root, "CourtBearing", mat);
            Mount(root, "UpperCanal", mat);
            Mount(root, "NaveReturn", mat);
            Mount(root, "TowerInlay", mat);
            Mount(root, "NorthBridge", mat);
            Mount(root, "NorthDoor", mat);
            Mount(root, "TowerFlight", mat);
            Mount(root, "TowerCrown", mat);
            Mount(root, "TowerSunset", mat);
            var cistern = Load<Material>("Materials/CisternDetail.mat");
            Mount(root, "InspectionWorks", cistern);
            Mount(root, "CisternRim", cistern);
            Mount(root, "CisternArcade", cistern);
            Mount(root, "CisternIntake", cistern);

            Mount(root, "CisternGlaze", Load<Material>("Materials/CisternGlaze.mat"));
            var film = root.Find("CisternGlaze").GetComponent<MeshRenderer>();
            film.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            film.receiveShadows = false;

            // The two hooded lamps are fixed to existing posts. Offset the point sources
            // toward the path to keep the rail and the back of the mechanism in shade.
            void PostLight(string name, Vector3 position, float intensity)
            {
                var node = root.Find(name);
                if (!node)
                {
                    node = new GameObject(name, typeof(Light)).transform;
                    node.SetParent(root, false);
                }
                node.position = position;
                var light = node.GetComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .739f, .449f);
                light.intensity = intensity;
                light.range = 4.6f;
                light.shadows = LightShadows.None;
            }
            var lights = root.Find("Sanctuary lights");
            Light ExistingLight(string name) => lights.Find(name).GetComponent<Light>();
            // Move the filament off the masonry. Keep the point on the aisle side
            // of its diffuser, including both cheeks of the north arch.
            foreach (var name in new[] { "V2_Passage_20.85", "V2_Passage_24.56", "V2_Passage_27.72" })
            {
                var light = ExistingLight(name);
                light.transform.position = new Vector3(light.transform.position.x, -2.63f, 9.48f);
                light.intensity = 1.65f;
            }
            foreach (var name in new[] { "V4_Nave_High_Gallery_32.19", "V4_Nave_High_Gallery_35.2" })
            {
                var light = ExistingLight(name);
                light.intensity = 1.21f;
                light.transform.position = new Vector3(-67.91f, 12.2f, name.EndsWith("32.19") ? -32.42f : -34.95f);
            }
            ExistingLight("Service_0.3").intensity = 1.31f;
            ExistingLight("Service_4.33").intensity = 1.34f;
            ExistingLight("V2_Service_0").intensity = 1.27f;
            ExistingLight("V2_Service_1").intensity = 1.25f;
            ExistingLight("V2_Service_2").intensity = 1.29f;
            // Leave room for the animated highlights on the two spillway drops.
            ExistingLight("V10_3_Overflow_Sill_Graze").intensity = .48f;
            ExistingLight("V10_1_Overflow_Coping_Skim").intensity = 1.28f;
            // Reuse the two slit spots to catch the rib edges and the inner stair return.
            // Centre the source inside the open bay, clear of the glowing mortar joint.
            ExistingLight("Nave_Slit_Rim").transform.position = new Vector3(-89.98f, 18.72f, -24.53f);
            ExistingLight("Nave pipe reflected slit").intensity = 12.6f;
            ExistingLight("Nave stair slit bounce").intensity = 11.8f;
            PostLight("Inspection outlet light", new Vector3(-23.93f, -3.238f, -2.43f), .89f);
            PostLight("Inspection grille light", new Vector3(-22.32667f, -3.238f, 4.86f), 2.68f);

            var lamp = roots.SingleOrDefault(go => go.name == Name);
            if (!lamp)
            {
                lamp = new GameObject(Name);
                SceneManager.MoveGameObjectToScene(lamp, scene);
                lamp.transform.position = new Vector3(-34.3f, 10.5f, -33.12f);
                var collider = lamp.AddComponent<BoxCollider>();
                collider.size = new Vector3(.36f, 2.75f, .36f);
                collider.center = Vector3.up * 1.375f;
            }
            // Migrate only the fourteen original cube renderers. Retain the campaign anchor and box.
            foreach (var part in lamp.transform.Cast<Transform>().ToArray())
                if (part.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                    filter.sharedMesh.name == "Cube")
                    UnityEngine.Object.DestroyImmediate(part.gameObject);
            Mount(lamp.transform, "NorthLamp", mat);
            ParadoxCinematicLook.Apply(root);
        }

        static Material Material(string suffix) =>
            AssetDatabase.LoadAssetAtPath<Material>(Materials + suffix + ".mat") ?? throw new InvalidOperationException(suffix);

        static void Save(string file, bool campaign)
        {
            var scene = EditorSceneManager.OpenScene(file, OpenSceneMode.Single);
            if (campaign) PlaceCampaign(scene); else Dress(scene);
            var art = scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform.Find("ParadoxV103");
            ParadoxInteriorLighting.CheckLightmaps(art);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(file);
        }

        /// <summary>The lamp pass for the saved campaign scene (also run by every opera review build).</summary>
        internal static void PlaceCampaign(Scene scene)
        {
            Place(scene);
            // Place re-mounts the tower fittings; keep the approved R7 cuts on top of them.
            ParadoxCinematicR7.Apply(scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform);
        }

        public static void UpdateCampaign() => Save(ParadoxCampaignScene.Path, true);

        public static void UpdateScenes()
        {
            Save(ParadoxWalkTestBuilder.ScenePath, false);
            UpdateCampaign();
        }
    }
}
