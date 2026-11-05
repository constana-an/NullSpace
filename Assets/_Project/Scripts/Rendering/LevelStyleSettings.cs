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
        [Range(0f, 1f)] public float shadowAmount = 0.9f;
        [Tooltip("Floors keep a lighter shadow (bounce from the sunlit floor patches, C-6).")]
        [Range(0f, 1f)] public float floorShadowAmount = 0.72f;
        [Tooltip("Signal Red parts (interactive / anomaly) keep their saturation: a lighter shadow.")]
        [Range(0f, 1f)] public float interactiveShadowAmount = 0.3f;
        [Tooltip("Room exteriors (seen through windows) catch the sky: this much ambient energy on their walls.")]
        [Range(0f, 1f)] public float exteriorAmbient = 0.35f;
        [Tooltip("Shadow target: 0 = Navy, 1 = Navy-violet (Navy shifted towards violet).")]
        [Range(0f, 1f)] public float shadowViolet = 1f;
        [Range(0f, 1f)] public float highlightAmount = 0.65f;
        [Range(0f, 2f)] public float bandMid = 0.22f;
        [Range(0f, 3f)] public float bandHigh = 0.85f;
        [Range(0.001f, 0.2f)] public float bandSoftness = 0.015f;
        [Range(0f, 1f)] public float ambientUp = 0.12f;
        [Range(0f, 1f)] public float ambientSide = 0.05f;
        [Range(0f, 1f)] public float ambientDown = 0f;
        [Range(0f, 0.03f)] public float tintStrength = 0.025f;
        [Tooltip("Bevel facets (panel seams, frame bevels) pulled towards the shadow target by this much.")]
        [Range(0f, 0.6f)] public float facetDarken = 0.65f;
        [Tooltip("Ceiling = Ivory one step darker (towards Navy by this much).")]
        [Range(0f, 0.5f)] public float ceilingDarken = 0.12f;

        [Header("Sky fill (planar lighting)")]
        [Tooltip("Energy added to planes facing the sun's side of the sky (horizontal sun direction, slightly raised).")]
        [Range(0f, 1f)] public float fillStrength = 0.5f;
        [Range(-1f, 1f)] public float fillUp = 0f;

        [Header("Sun (Peach directional, through the windows)")]
        public float sunElevation = 47f;
        [Tooltip("Degrees from +X (east) towards -Z (south).")]
        public float sunAzimuthFromEast = 38f;
        public float sunIntensity = 5f;

        [Header("Warm light (lit bands pulled towards Peach, C-6 / C-13)")]
        [Range(0f, 0.6f)] public float warmMid = 0.2f;
        [Range(0f, 0.6f)] public float warmHigh = 0.12f;

        [Header("Window shafts (sunlight through sun-facing windows, C-6 / C-13)")]
        [Tooltip("Fake sun spots outside sun-facing windows; off when the real sun gets in (skylights, Art_v1 r2).")]
        public bool windowShafts = false;
        [Tooltip("Shaft direction seen from the window: elevation and azimuth off the window normal (towards -Z).")]
        public float shaftElevation = 30f;
        public float shaftAzimuth = 35f;
        public float shaftIntensity = 14f;
        public float shaftDistance = 1.5f;

        [Header("Interior lights")]
        [Tooltip("Down-facing ceiling lamp (spot) in every closed room: lights floor and lower walls, ceilings stay dark.")]
        public float roomLampIntensity = 20f;
        [Tooltip("Lamp factor for rooms the sun already enters through a window.")]
        [Range(0f, 1f)] public float sunRoomLampFactor = 0.6f;
        public float rotatingLampIntensity = 22f;
        public float lampSpotAngle = 80f;
        [Tooltip("Max lighting energy lamps add (SHD_Stylized_Flat _LampCap): just above the light band threshold.")]
        public float lampCap = 1.1f;
        public float skylightIntensity = 14f;

        [Header("Outline (NullSpaceOutline volume)")]
        [Range(0.5f, 4f)] public float outlineWidth = 2f;
        [Range(0.005f, 0.5f)] public float outlineDepthThreshold = 0.06f;
        [Range(10f, 89f)] public float outlineNormalThreshold = 55f;
        public float outlineFadeStart = 12f;
        public float outlineFadeEnd = 45f;
        [Range(0f, 1f)] public float outlineFarStrength = 0.45f;

        [Header("Post")]
        [Range(0f, 1f)] public float vignette = 0.18f;

        // Art_v2 (S6D "architectural feel", ArtBible_v0.2 §10). Defaults keep Art_v1 exactly as approved; a negative
        // value means "use the shared value above".
        [Header("Art_v2: architecture, vista, value rebalance")]
        [Tooltip("Pilasters, cornice, belt course, door / window surrounds, ceiling beams, facade bands (presentation only).")]
        public bool architecture = false;
        [Tooltip("Distant brutalist blocks round the level, seen through windows and skylights.")]
        public bool vista = false;
        [Tooltip("Coffered glass roof over (almost) the whole ceiling of every closed, non-rotating room without a hatch.")]
        public bool largeSkylights = false;
        [Tooltip("Skylight edge margin (m) in rooms up to 6 m across; wider rooms add 0.5 m.")]
        public float skylightMargin = 1f;
        [Range(-1f, 1f)] public float wallShadowAmount = -1f;
        [Range(-1f, 1f)] public float ceilingShadowAmount = -1f;
        [Range(-1f, 1f)] public float floorHighlightAmount = -1f;
        [Range(-1f, 0.6f)] public float wallWarmMid = -1f;
        [Tooltip("Shadow band pulled towards Peach on walls / ceilings / floors (0 = Art_v1: shadows stay Navy-violet).")]
        [Range(0f, 0.6f)] public float wallWarmShade = 0f;
        [Range(0f, 0.6f)] public float ceilingWarmShade = 0f;
        [Range(0f, 0.6f)] public float floorWarmShade = 0f;
        [Range(-1f, 0.6f)] public float floorWarmHigh = -1f;
        [Tooltip("Ambient energy on floors (<0: ambientUp). Above bandMid the unlit floor sits in the mid (base) band.")]
        [Range(-1f, 1f)] public float floorAmbient = -1f;
        [Tooltip("Floor base colour: Salmon pulled towards Ivory by this much (0 = Salmon, Art_v1).")]
        [Range(0f, 1f)] public float floorIvory = 0f;
    }
}
