using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A chapter's main-menu backdrop (global front, 2026-11-18). Each <c>MenuBackdrop_ch&lt;n&gt;</c> scene is generated
    /// from one of that chapter's levels with every gameplay object stripped (renderers, lights, volume and lighting
    /// settings only); this component, the scene's one root behaviour, carries what the menu camera needs to look at it
    /// the way the level's own camera would: the drift pose and the level camera's clear / renderer / AA settings.
    /// <see cref="MenuBackdropSelector"/> loads the scene of the chapter the save is in and applies it.
    /// </summary>
    public sealed class MenuBackdropAnchor : MonoBehaviour
    {
        public const string ObjectName = "MenuBackdropAnchor";

        [Header("Camera pose (world) and drift")]
        public Vector3 eyePosition;
        public float yaw, pitch;
        public Vector3 dolly;

        [Header("The level camera's settings")]
        public CameraClearFlags clearFlags = CameraClearFlags.Skybox;
        public Color background = Color.black;
        public float farClip = 1000f;
        public int rendererIndex = -1;
        public int antialiasing;

        [Header("The level scene's lighting settings (the menu scene stays the active scene, so they are copied)")]
        public UnityEngine.Rendering.AmbientMode ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        public Color ambientSky = Color.gray, ambientEquator = Color.gray, ambientGround = Color.gray;
        public float ambientIntensity = 1f;
        public Material skybox;
        public bool fog;
        public FogMode fogMode = FogMode.Linear;
        public Color fogColor = Color.gray;
        public float fogDensity, fogStart, fogEnd = 300f;

        /// <summary>Records the active scene's lighting settings (generation time).</summary>
        public void CaptureLighting()
        {
            ambientMode = RenderSettings.ambientMode;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            ambientIntensity = RenderSettings.ambientIntensity;
            skybox = RenderSettings.skybox;
            fog = RenderSettings.fog;
            fogMode = RenderSettings.fogMode;
            fogColor = RenderSettings.fogColor;
            fogDensity = RenderSettings.fogDensity;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
        }

        /// <summary>Applies them to the active scene (the menu).</summary>
        public void ApplyLighting()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.skybox = skybox;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            if (ambientMode == UnityEngine.Rendering.AmbientMode.Skybox) DynamicGI.UpdateEnvironment();
        }

        [Tooltip("The scene is in the Boullée night look: sets its shader global while the menu shows it.")]
        public bool night;

        [Header("Menu")]
        [Tooltip("Navy scrim behind the menu column (0..1); bright chapters need one for the Ivory title.")]
        [Range(0f, 1f)] public float scrim = 0.5f;
        [Tooltip("Alpha of the light Navy veil over the whole frame (the hall uses 0.16; a pale chapter wants less).")]
        [Range(0f, 1f)] public float veil = 0.16f;
    }
}
