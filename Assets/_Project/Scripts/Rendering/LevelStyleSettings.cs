using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Tunable parameters of a level style (asset <c>SO_LevelStyle_Art_v1</c>, read by the art style at generation
    /// time). Colours are not stored here: every base colour comes from <see cref="Core.NullSpacePalette"/>; these values
    /// only say how far each surface is pulled towards Navy (shadow) or Ivory (sun). See ArtBible_v0.2.
    /// </summary>
    [CreateAssetMenu(menuName = "NULL SPACE/Level Style Settings", fileName = "SO_LevelStyle_Art_v1")]
    public sealed class LevelStyleSettings : ScriptableObject
    {
        [Header("Banding (SHD_Stylized_Flat)")]
        [Tooltip("Shadow band = palette colour pulled towards the shadow target by this much.")]
        [Range(0f, 1f)] public float shadowAmount = 0.62f;
        [Tooltip("Shadow target: 0 = Navy, 1 = Navy-violet (Navy shifted towards violet).")]
        [Range(0f, 1f)] public float shadowViolet = 0f;
        [Range(0f, 1f)] public float highlightAmount = 0.45f;
        [Range(0f, 2f)] public float bandMid = 0.22f;
        [Range(0f, 3f)] public float bandHigh = 0.85f;
        [Range(0.001f, 0.2f)] public float bandSoftness = 0.015f;
        [Range(0f, 1f)] public float ambientUp = 0.12f;
        [Range(0f, 1f)] public float ambientSide = 0.05f;
        [Range(0f, 1f)] public float ambientDown = 0f;
        [Range(0f, 0.03f)] public float tintStrength = 0.025f;
        [Tooltip("Ceiling = Ivory one step darker (towards Navy by this much).")]
        [Range(0f, 0.5f)] public float ceilingDarken = 0.12f;

        [Header("Sun (Peach directional, through the windows)")]
        public float sunElevation = 28f;
        [Tooltip("Degrees from +X (east) towards -Z (south).")]
        public float sunAzimuthFromEast = 70f;
        public float sunIntensity = 2.6f;

        [Header("Interior lights")]
        public float roomLampIntensity = 2.2f;
        public float rotatingLampIntensity = 3.2f;
        public float skylightIntensity = 14f;

        [Header("Outline (NullSpaceOutline volume)")]
        [Range(0.5f, 4f)] public float outlineWidth = 1.75f;
        [Range(0.005f, 0.5f)] public float outlineDepthThreshold = 0.06f;
        [Range(10f, 89f)] public float outlineNormalThreshold = 55f;
        public float outlineFadeStart = 12f;
        public float outlineFadeEnd = 45f;
        [Range(0f, 1f)] public float outlineFarStrength = 0.45f;

        [Header("Post")]
        [Range(0f, 1f)] public float vignette = 0.18f;
    }
}
