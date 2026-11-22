using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 nameplate lettering (A4, Editor/BoulleeDoorStyle): puts the gilt-with-relief letter material
    /// (SHD_Boullee_Letter) on this TextMesh line at run time and keeps it pointed at the font's live atlas (dynamic
    /// fonts rebuild it; the generator gives every TextMesh the plain depth-tested material last, so the style's choice
    /// is applied here). Presentation only: the text, its colour and the line object are the gameplay's.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class BoulleeTextShadow : MonoBehaviour
    {
        [SerializeField] Material letters;

        public Material Letters => letters;

        public void Configure(Material material) => letters = material;

        void Awake()
        {
            Apply();
            Font.textureRebuilt += OnRebuilt;
        }

        void OnDestroy() => Font.textureRebuilt -= OnRebuilt;

        void OnRebuilt(Font font) => Apply();

        void Apply()
        {
            if (letters == null || !TryGetComponent(out TextMesh text) || !TryGetComponent(out MeshRenderer r)) return;
            if (r.sharedMaterial != letters) r.sharedMaterial = letters;
            Texture atlas = text.font != null && text.font.material != null ? text.font.material.mainTexture : null;
            if (atlas != null && letters.mainTexture != atlas) letters.mainTexture = atlas;
        }
    }
}
