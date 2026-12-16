using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>The Sanctuary film pass only re-aims existing lights and gives the tower its own joint finish.
    /// Keep the camera, architecture, collision, and baked GI fixed.</summary>
    public static class ParadoxCinematicLook
    {
        internal static void Apply(Transform root)
        {
            var bank = root.Find("Sanctuary lights");
            // Lead from the bright arcade to the door recess, then up the first flight.
            Tune(bank, "V4_Nave_High_Gallery_32.19", 0.79f);
            Tune(bank, "V4_Nave_High_Gallery_35.2", 0.76f);
            Tune(bank, "Tower arcade threshold bounce", 14.5f,
                position: new Vector3(-16.21f, 14.45f, -30.93f), target: new Vector3(-13.43f, 13.46f, -33.61f),
                color: new Color(0.95f, 0.92f, 0.85f), range: 9.7f, angle: 67f, inner: 42f);
            Tune(bank, "V2_Tower_Landing_Bounce", 7.7f, target: new Vector3(-6.6f, 13.71f, -43.15f), range: 8.1f, angle: 66f, inner: 42f);
            // Let the exit arch frame the canal daylight without washing the near reveal.
            Tune(bank, "V10_Exit_Sky", 4.1f, target: new Vector3(-58.35f, 7.76f, 2.66f), range: 8.9f, angle: 60f, inner: 39f);
            // This clone is bound only to the shaft. Keep the common mortar used by the rest of the chapter.
            var shaft = root.Find("ParadoxV103/SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice").GetComponent<MeshRenderer>();
            SetMortar(shaft, 0, "TowerNorth_Mortar", new Color(1.65f, 1.5f, 1.29f), 0.13f, 0.2f);
            ParadoxGalleryWallImporter.Apply(root);
        }

        static void Tune(Transform bank, string name, float intensity, Vector3? position = null, Vector3? target = null,
            Color? color = null, float range = 0, float angle = 0, float inner = 0)
        {
            var anchor = bank.Find(name);
            if (!anchor || !anchor.TryGetComponent<Light>(out var light)) throw new InvalidDataException(name);
            if (position.HasValue) anchor.position = position.Value;
            if (target.HasValue) anchor.rotation = Quaternion.LookRotation(target.Value - anchor.position, Vector3.up);
            if (color.HasValue) light.color = color.Value;
            light.intensity = intensity;
            if (range > 0) light.range = range;
            if (angle > 0) light.spotAngle = angle;
            if (inner > 0) light.innerSpotAngle = inner;
        }

        static void SetMortar(MeshRenderer renderer, int slot, string name, Color tint, float smoothness, float bump)
        {
            string folder = ParadoxWalkLookdev.Folder + "/Materials/";
            var colors = renderer.sharedMaterials;
            var existing = colors[slot];
            // The parent is the established lookdev mortar, not whatever was on an earlier authored instance.
            var mortar = AssetDatabase.LoadAssetAtPath<Material>(folder + "M_PS_MortarShadow.mat");
            if (!mortar || !existing || (existing.name != mortar.name && existing.name != name))
                throw new InvalidDataException($"Unexpected mortar slot on {renderer.name}");
            var path = folder + name + ".mat";
            var clone = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!clone)
            {
                clone = new Material(mortar) { name = name };
                AssetDatabase.CreateAsset(clone, path);
            }
            clone.CopyPropertiesFromMaterial(mortar);
            clone.SetColor("_BaseColor", mortar.GetColor("_BaseColor") * tint);
            clone.SetFloat("_Smoothness", smoothness);
            clone.SetFloat("_BumpScale", bump);
            EditorUtility.SetDirty(clone);
            colors[slot] = clone;
            renderer.sharedMaterials = colors;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        // Update only the art-lighting slice of the stored campaign and sandbox scenes. Do not rebake the interiors.
        // -executeMethod NullSpace.EditorTools.ParadoxCinematicLook.UpdateScenes
        public static void UpdateScenes()
        {
            foreach (var path in new[] { ParadoxWalkTestBuilder.ScenePath, ParadoxCampaignScene.Path })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var root = scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform;
                Apply(root);
                ParadoxInteriorLighting.CheckLightmaps(root.Find("ParadoxV103"));
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException(path);
                Debug.Log($"[ParadoxCinematicLook] Updated {path}.");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
