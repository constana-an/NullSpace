using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    internal static class ParadoxArcadeLamp
    {
        const string Name = "North arcade double lamp";
        const string Materials = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Materials/M_PS_";

        // The two heads sit across the direction of travel, so both read from the bridge and from the roof.
        internal static void Place(Scene scene)
        {
            ParadoxHeadgateWheel.Place(scene, Material("V8_Warm_Route_Bronze"), Material("BlackenedIron"), Material("AmberLanternGlass"));
            if (scene.GetRootGameObjects().Any(go => go.name == Name)) return;
            var root = new GameObject(Name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(-34.3f, 10.5f, -33.12f);
            var iron = Material("BlackenedIron");
            var brass = Material("V8_Warm_Route_Bronze");
            var glass = Material("AmberLanternGlass");
            Part("Foot", 0, .10f, .42f, .20f, .42f, brass);
            Part("Standard", 0, 1.40f, .15f, 2.60f, .15f, iron);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(.36f, 2.75f, .36f);
            collider.center = Vector3.up * 1.375f;
            Part("Collar", 0, 2.64f, .23f, .14f, .23f, brass);
            Part("Cross arm", 0, 2.79f, .13f, .11f, 1.26f, iron);
            Lantern(-.54f, .09f);
            Lantern(.54f, .46f);

            void Lantern(float z, float stem)
            {
                string side = z < 0 ? "Inner " : "Outer ";
                float baseY = 2.84f + stem;
                Part(side + "neck", z, 2.84f + stem*.5f, .10f, stem, .10f, brass);
                Part(side + "sill", z, baseY + .06f, .36f, .12f, .36f, iron);
                Part(side + "glass", z, baseY + .35f, .28f, .48f, .28f, glass);
                Part(side + "hood", z, baseY + .62f, .40f, .12f, .40f, iron);
                Part(side + "finial", z, baseY + .74f, .13f, .13f, .13f, brass);
            }

            void Part(string name, float z, float y, float width, float height, float depth, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0, y, z);
                go.transform.localScale = new Vector3(width, height, depth);
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        static Material Material(string suffix) =>
            AssetDatabase.LoadAssetAtPath<Material>(Materials + suffix + ".mat") ?? throw new InvalidOperationException(suffix);

        public static void UpdateCampaign()
        {
            var scene = EditorSceneManager.OpenScene(ParadoxCampaignScene.Path, OpenSceneMode.Single);
            Place(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(scene.path);
        }
    }
}
