using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static class CourtSteps
    {
        const string Folder = ParadoxWalkLookdev.Folder + "/";
        const string Part = "Watercourt stair and vaults";

        static T Read<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(Folder + path) ?? throw new FileNotFoundException(path);

        internal static void Apply(Transform root)
        {
            var floor = root.Find("ParadoxV103/" + CourtBedImporter.Floor).GetComponent<MeshFilter>();
            floor.sharedMesh = Read<Mesh>("Court.courtbed");
            var passage = root.Find("ParadoxV103/" + CourtBedImporter.Passage).GetComponent<MeshFilter>();
            passage.sharedMesh = AssetDatabase.LoadAllAssetsAtPath(Folder + "Court.courtbed")
                .OfType<Mesh>().Single(m => m.name == CourtBedImporter.PassageMesh);
            PrefabUtility.RecordPrefabInstancePropertyModifications(passage);
            PrefabUtility.RecordPrefabInstancePropertyModifications(floor);

            const string path = Folder + "Materials/CourtSteps.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Read<Shader>("CourtSteps.shader");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            var stone = Read<Material>("Materials/CourtHoned_M_PS_WetPaving.mat");
            foreach (string prop in new[] {"_BaseMap", "_BumpMap", "_MetallicGlossMap"})
                mat.SetTexture(prop, stone.GetTexture(prop));
            EditorUtility.SetDirty(mat);

            var item = root.Find(Part) ?? root.Find("Watercourt lower four courses");
            if (item) item.name = Part;
            if (!item)
            {
                item = new GameObject(Part, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                item.SetParent(root, false);
            }
            var detail = Read<GameObject>("CourtSteps.fbx").GetComponentInChildren<MeshFilter>();
            item.SetPositionAndRotation(detail.transform.position, detail.transform.rotation);
            item.localScale = detail.transform.lossyScale;
            item.GetComponent<MeshFilter>().sharedMesh = detail.sharedMesh;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            if ((renderer.bounds.center-new Vector3(-11.3255f, 1.094f, 8.9375f)).magnitude > .01f)
                throw new InvalidDataException("Court detail transform: " + renderer.bounds);
        }

        // Patch only the visible mesh on existing baked scenes. Preserve all campaign-only objects.
        public static void UpdateScenes()
        {
            foreach (var file in new[] {ParadoxWalkTestBuilder.ScenePath, ParadoxCampaignScene.Path})
            {
                var scene = EditorSceneManager.OpenScene(file);
                Apply(scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException(file);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
