using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Core
{
    /// <summary>
    /// Playtest helper for standalone builds: <c>-level &lt;levelId&gt;</c> opens that generated scene instead of the
    /// first one in Build Settings, e.g. <c>open -n NullSpace.app --args -level Prototype_01</c>. Sandbox_* scenes are only
    /// in Development players (<c>-developmentBuild</c>); Release leaves them out.
    /// Ignored in the Editor.
    /// </summary>
    public static class LevelCommandLine
    {
        public const string Argument = "-level";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void LoadRequestedLevel()
        {
            if (Application.isEditor) return;
            string level = Find(Environment.GetCommandLineArgs());
            if (string.IsNullOrEmpty(level) || SceneManager.GetActiveScene().name == level) return;
            if (!Application.CanStreamedLevelBeLoaded(level))
            {
                Debug.LogWarning($"[LevelCommandLine] No scene '{level}' in the build.");
                return;
            }
            Debug.Log($"[LevelCommandLine] Loading {level}");
            SceneManager.LoadScene(level);
        }

        public static string Find(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], Argument, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
