using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// V12 batch helpers. Generated levels and the hand-maintained Paradox Sanctuary scene in one fingerprint run,
    /// so art changes (05 shed skyline, 04 street corner) can be diffed before / after, collision lines included.
    /// CLI: -executeMethod NullSpace.EditorTools.V12SceneTools.FingerprintBatch -fingerprintOut &lt;dir&gt;
    ///      [-rebuildSanctuary] (runs ParadoxCampaignScene.Build first) [-skipLevels]
    /// </summary>
    public static class V12SceneTools
    {
        public static void FingerprintBatch()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-fingerprintOut");
                string folder = i >= 0 && i + 1 < args.Length ? args[i + 1] : LevelSceneFingerprint.DefaultOutputFolder;
                var scenes = new List<string>();
                if (Array.IndexOf(args, "-skipLevels") < 0) scenes.AddRange(LevelSceneGenerator.GenerateAll(force: true));
                if (Array.IndexOf(args, "-rebuildSanctuary") >= 0) ParadoxCampaignScene.Build();
                scenes.Add(ParadoxCampaignScene.Path);
                LevelSceneFingerprint.DumpScenes(scenes, folder);
                Debug.Log($"[V12SceneTools] Wrote {scenes.Count} fingerprint(s) to {folder}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
