using System;
using System.IO;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Ch6ReviewSave
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Initialize()
    {
        if (SceneManager.GetActiveScene().name != "Sandbox_SnowInn_LandmarkReview") return;
        string folder = Path.Combine(Application.dataPath, "..", "Temp", "LandmarkReviewProgress", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        GameProgress.FilePathOverride = Path.Combine(folder, "progress.json");
        GameProgress.Reload();
    }
}
