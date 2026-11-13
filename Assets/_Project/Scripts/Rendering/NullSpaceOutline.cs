using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Volume settings for the screen-space Navy outline (<see cref="OutlineRendererFeature"/>). Off unless a level's
    /// Volume enables it, so greybox levels render exactly as before and pay nothing.
    /// Widths are in pixels at 1080p and scale with the target height.
    /// </summary>
    [Serializable, VolumeComponentMenu("NULL SPACE/Outline")]
    public sealed class NullSpaceOutline : VolumeComponent
    {
        public BoolParameter enabled = new BoolParameter(false);
        [Tooltip("Line width in pixels at 1080p (Art Bible: 1.5–2).")]
        public ClampedFloatParameter width = new ClampedFloatParameter(1.75f, 0.5f, 4f);
        public ColorParameter color = new ColorParameter(new Color(0.125f, 0.141f, 0.227f, 1f), false, false, true);
        [Tooltip("Depth crease / silhouette threshold, relative to the eye depth.")]
        public ClampedFloatParameter depthThreshold = new ClampedFloatParameter(0.06f, 0.005f, 0.5f);
        [Tooltip("Normal edge threshold in degrees; above the 45° panel bevels so coplanar seams stay unlined.")]
        public ClampedFloatParameter normalThreshold = new ClampedFloatParameter(55f, 10f, 89f);
        [Tooltip("Eye depth (m) where lines start to thin and fade.")]
        public MinFloatParameter fadeStart = new MinFloatParameter(12f, 0f);
        public MinFloatParameter fadeEnd = new MinFloatParameter(45f, 0f);
        [Tooltip("Opacity and width factor reached at fadeEnd.")]
        public ClampedFloatParameter farStrength = new ClampedFloatParameter(0.45f, 0f, 1f);
        [Tooltip("Chapter 3 comic (Comic_v1): line every crease, every id (colour) boundary and the ink mask (light shaft).")]
        public BoolParameter comicEdges = new BoolParameter(false);

        public bool IsActive() => active && enabled.value && width.value > 0f;
    }
}
