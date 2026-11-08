using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Keeps the depth-tested lettering material (<c>NullSpace/SHD_WorldText</c>, assigned to every TextMesh by the
    /// generator) pointed at its font's live atlas. Dynamic fonts rebuild their atlas texture at runtime, so the
    /// texture serialized in the material cannot be trusted on its own.
    /// </summary>
    public static class WorldTextFont
    {
        public const string ShaderName = "NullSpace/SHD_WorldText";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Font.textureRebuilt -= OnFontRebuilt;
            Font.textureRebuilt += OnFontRebuilt;
            BindAll();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BindAll();

        static void OnFontRebuilt(Font font) => BindAll(font);

        /// <summary>Points each lettering material at its font's current atlas. Returns how many materials changed.</summary>
        public static int BindAll(Font only = null)
        {
            int changed = 0;
            foreach (TextMesh text in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text.font == null || (only != null && text.font != only)) continue;
                var renderer = text.GetComponent<MeshRenderer>();
                Material mat = renderer != null ? renderer.sharedMaterial : null;
                if (mat == null || mat.shader == null || mat.shader.name != ShaderName) continue;
                Texture atlas = text.font.material != null ? text.font.material.mainTexture : null;
                if (atlas == null || mat.mainTexture == atlas) continue;
                mat.mainTexture = atlas;
                changed++;
            }
            return changed;
        }
    }
}
