using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Replay the authored P0 art operations without running their old screenshot jobs.
public static class ModelCityP0RebuildFinish
{
    public static void Apply()
    {
        try {
            var scene=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
            var p=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityP0>(true)).Single();
            var results=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","p0-finish");
            Directory.CreateDirectory(results);
            ModelCityHeroArt.CanyonHero(p,Path.Combine(results,"canyon.txt"));
            ModelCityHeroArt.RoofHero(p,Path.Combine(results,"roof.txt"));
            ModelCityHeroArt.ThresholdHero(p,Path.Combine(results,"threshold.txt"));
            ModelCityHeroArt.ArchiveFinish(p,results);
            // The released P0 first-play candidate hides solution-bearing HUD copy.
            // Retain that serialized setting and the original choice to opt in to recording.
            var settings=new SerializedObject(p);
            settings.FindProperty("spoilerFree").boolValue=true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new Exception("Cannot save rebuilt P0.");
            EditorApplication.Exit(0);
        } catch(Exception e) {
            Debug.LogException(e);
            EditorApplication.Exit(78);
        }
    }
}
