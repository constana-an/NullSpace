using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Applies <see cref="GameSettings.UiScale"/> (Settings → Display → UI scale) to every UIDocument. The shared
    /// PanelSettings assets are never edited (they are in the repository): when the scale is not 1 each one is
    /// replaced by a runtime copy, one copy per asset so documents that shared a panel keep sharing it. At scale 1
    /// nothing is touched (tests and existing scenes behave exactly as before).
    /// </summary>
    public static class UiScaleApplier
    {
        static readonly Dictionary<PanelSettings, PanelSettings> s_Copies = new Dictionary<PanelSettings, PanelSettings>();
        static readonly Dictionary<PanelSettings, float> s_BaseScale = new Dictionary<PanelSettings, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            s_Copies.Clear();
            s_BaseScale.Clear();
            GameSettings.Changed -= Apply;
            GameSettings.Changed += Apply;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Apply();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();

        public static void Apply()
        {
            float scale = GameSettings.UiScale;
            foreach (UIDocument document in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                PanelSettings current = document.panelSettings;
                if (current == null) continue;
                if (!s_BaseScale.ContainsKey(current))
                {
                    if (Mathf.Approximately(scale, 1f)) continue;
                    if (!s_Copies.TryGetValue(current, out PanelSettings copy))
                    {
                        copy = Object.Instantiate(current);
                        copy.name = current.name + " (UI scale)";
                        s_Copies[current] = copy;
                        s_BaseScale[copy] = current.scale;
                    }
                    document.panelSettings = copy;
                    current = copy;
                }
                current.scale = s_BaseScale[current] * scale;
            }
        }
    }
}
