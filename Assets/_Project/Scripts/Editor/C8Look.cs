using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// 借景 P8 lighting sample (Documentation/GDD/c8/Latest/P8_Review.md §4): one time of day for the chapter,
    /// "after rain, late afternoon". A lower, warmer sun gives long shadows and grazing light on the wet flags; a
    /// darker, cooler sky fill lets the lanterns read as the warm source (High-gallery-study-baseline: warmth must
    /// have a visible source, no global brightening). A chapter-only volume grades lightly: Neutral tonemapping as
    /// before, cool shadows / warm highlights, bloom kept to lantern-bright pixels, a soft vignette.
    /// NULLSPACE_C8_LOOK=0 restores the previous look for before/after captures.
    /// </summary>
    static class C8Look
    {
        public const string ProfilePath = "Assets/_Project/Art/GardenP8/C8_Look_Volume.asset";

        public static bool Enabled => System.Environment.GetEnvironmentVariable("NULLSPACE_C8_LOOK") != "0";

        /// <summary>Warm lantern multiplier for the point lights the campaign art adds.</summary>
        public static float Lantern => Enabled ? 1.45f : 1f;
        public static float LanternRange => Enabled ? 1.25f : 1f;

        public static void Apply(Light sun, Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (!Enabled)
            {
                RenderSettings.ambientSkyColor = new(.53f,.65f,.798f);
                RenderSettings.ambientEquatorColor = new(.371f,.456f,.56f);
                RenderSettings.ambientGroundColor = new(.285f,.25f,.221f);
                sun.transform.rotation = Quaternion.Euler(32,-48,0);
                sun.color = new(1,.88f,.72f);
                sun.intensity = 2.04f;
                RenderSettings.fogDensity = .016f;
                RenderSettings.fogColor = new(.668f,.776f,.82f);
                // A/B only: the glow follows the sun by the shader's default; turn it back in memory, never saved.
                if (RenderSettings.skybox && RenderSettings.skybox.HasProperty("_FollowSun"))
                    RenderSettings.skybox.SetFloat("_FollowSun", 0);
                return;
            }
            RenderSettings.ambientSkyColor = new(.50f,.60f,.75f);
            RenderSettings.ambientEquatorColor = new(.36f,.42f,.50f);
            RenderSettings.ambientGroundColor = new(.27f,.24f,.21f);
            // Low warm sun from the south-east of the garden; it rakes the route's main facades. The sky's warm
            // band and glow are turned to sit under it (MorningSky _FollowSun) so sky and light agree.
            sun.transform.rotation = Quaternion.Euler(21,-58,0);
            sun.color = new(1,.76f,.52f);
            sun.intensity = 2.45f;
            RenderSettings.fogDensity = .019f;
            RenderSettings.fogColor = new(.64f,.69f,.72f);

            var go = new GameObject("C8 look volume");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = Profile();
        }

        static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var colour = Get<ColorAdjustments>(profile);
            colour.postExposure.Override(.22f);
            colour.contrast.Override(12f);
            colour.saturation.Override(-6f);
            var white = Get<WhiteBalance>(profile);
            white.temperature.Override(5f);
            white.tint.Override(0f);
            var split = Get<SplitToning>(profile);
            split.shadows.Override(new Color(.42f,.49f,.57f));
            split.highlights.Override(new Color(.63f,.55f,.44f));
            split.balance.Override(-12f);
            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(.55f);
            bloom.scatter.Override(.62f);
            bloom.tint.Override(new Color(1f,.86f,.68f));
            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(.24f);
            vignette.smoothness.Override(.5f);
            vignette.color.Override(new Color(.05f,.06f,.08f));
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
