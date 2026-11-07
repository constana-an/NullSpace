using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S12 chapter-3 style direction samples (ArtBible §14). An in-memory restyle of the scene that is open in the editor:
    /// every MAT_Art_* material on a renderer is replaced by a recoloured clone, the sky, the volume profile (outline) and
    /// the light values are swapped for clones / new values. Nothing is written to disk and no asset is changed, so the
    /// generated scenes and every level's output stay exactly as they are; the scene is discarded after the capture.
    /// Reachable only through <c>ArtCapture -captureSet styles</c> (optionally <c>-sampleStyle A|B|C</c>).
    /// Gameplay colour language kept in every direction: Signal Red = reconfigurable frames, axis discs and power cable;
    /// a dark frame colour for Fixed doors; safety band = light band + dark lines; open membrane = brightest glow
    /// besides EXIT; EXIT keeps its own glow colour.
    /// </summary>
    public static class StyleSamples
    {
        public sealed class Direction
        {
            public char Id;
            public string Name;
            /// <summary>Five-colour palette (hex), darkest first; Signal Red is kept on top of it.</summary>
            public string[] Palette;
            public Color Shade;               // shadow target
            public Color Highlight;           // sunlit target
            public Color Warm;                // warm-light colour (lit / mid band tint)
            public float WarmMid, WarmHigh;
            public float ShadeScale = 1f;     // multiplies every material's shadow amount (C: flat, almost no bands)
            public float AmbientUp = -1f, AmbientSide = -1f;
            public readonly Dictionary<string, Color> Roles = new Dictionary<string, Color>();
            public Color SkyZenith, SkyHorizon, SkyGround, SkySun, CloudA, CloudB;
            public Color SunColor;
            public float SunIntensity;
            public Color LampColor;
            public float LampScale = 1f;
            public Color AmbientLight;
            public Color Outline;
            public float OutlineWidth = 2f;
            public Color GlassTint;
            public float GlassAlpha = 0.05f;
        }

        static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.magenta;

        public static readonly Direction NightWorks = Make('A', "Night Works", new[] { "0E1B24", "1E4B57", "6F8584", "F2A541", "EADFC8" }, d =>
        {
            d.Shade = Hex("0A151C");
            d.Highlight = Hex("EADFC8");
            d.Warm = Hex("F2A541");
            d.WarmMid = 0.08f;   // concrete stays teal-grey; amber comes from the lamps' light colour and lit windows
            d.WarmHigh = 0.28f;
            d.AmbientUp = 0.06f;
            d.AmbientSide = 0.03f;
            Role(d, "Floor_Salmon", "4F6466"); Role(d, "Wall_Ivory", "7D9291"); Role(d, "Ceiling_Ivory", "1E4B57");
            Role(d, "Exterior_Peach", "3A5860"); Role(d, "Frame_Navy", "0E1B24"); Role(d, "Lamp_Navy", "0E1B24");
            Role(d, "BandLine_Navy", "0E1B24"); Role(d, "Sign_Navy", "0E1B24"); Role(d, "Band_Ivory", "EADFC8");
            Role(d, "Sign_Letters", "EADFC8"); Role(d, "Lamp_Glow", "F2A541"); Role(d, "Exit_Glow", "F8EBCB");
            Role(d, "Membrane_Sealed", "47595D"); Role(d, "Membrane_Open", "F6D59A"); Role(d, "Crate_Peach", "A9814C");
            Role(d, "Plate_Peach", "F2A541"); Role(d, "PowerLamp_On", "F2A541"); Role(d, "PowerLamp_Off", "33464B");
            Role(d, "Path_Glow", "F2A541"); Role(d, "Facade_Window", "F2A541");
            Role(d, "Vista_Near", "1D3740"); Role(d, "Vista_Mid", "172E37"); Role(d, "Vista_MidBand", "F2A541");
            Role(d, "Vista_Far", "12252D"); Role(d, "Vista_Ground", "0A141A");
            Role(d, "Cloud_Ivory", "2A4852"); Role(d, "Cloud_Salmon", "1D3640");
            d.SkyZenith = Hex("07111A"); d.SkyHorizon = Hex("1C3A44"); d.SkyGround = Hex("0A141A");
            d.SkySun = Hex("9FB8BC"); d.CloudA = Hex("22404A"); d.CloudB = Hex("152A33");
            d.SunColor = Hex("8FB3BA"); d.SunIntensity = 0.6f;
            d.LampColor = Hex("F2A541"); d.LampScale = 1.6f;
            d.AmbientLight = Hex("0E1B24");
            d.Outline = Hex("070F14"); d.OutlineWidth = 2f;
            d.GlassTint = Hex("1E4B57"); d.GlassAlpha = 0.10f;
        });

        public static readonly Direction Greenhouse = Make('B', "Greenhouse", new[] { "1F2E24", "4F6B4A", "9CB59A", "E3ECE4", "F4EFE2" }, d =>
        {
            d.Shade = Hex("2A3D30");
            d.Highlight = Hex("FBF8EE");
            d.Warm = Hex("F4E7B8");
            d.WarmMid = 0.12f;
            d.WarmHigh = 0.18f;
            Role(d, "Floor_Salmon", "7E9B79"); Role(d, "Wall_Ivory", "F4EFE2"); Role(d, "Ceiling_Ivory", "E3ECE4");
            Role(d, "Exterior_Peach", "9CB59A"); Role(d, "Frame_Navy", "1F2E24"); Role(d, "Lamp_Navy", "1F2E24");
            Role(d, "BandLine_Navy", "1F2E24"); Role(d, "Sign_Navy", "1F2E24"); Role(d, "Band_Ivory", "F4EFE2");
            Role(d, "Sign_Letters", "F4EFE2"); Role(d, "Lamp_Glow", "FFF8E6"); Role(d, "Exit_Glow", "FFF1BF");
            Role(d, "Membrane_Sealed", "8C9C8B"); Role(d, "Membrane_Open", "F9F3D6"); Role(d, "Crate_Peach", "B9A47A");
            Role(d, "Plate_Peach", "D9C27E"); Role(d, "PowerLamp_On", "FFF1BF"); Role(d, "PowerLamp_Off", "4F6B4A");
            Role(d, "Path_Glow", "FFF1BF"); Role(d, "Facade_Window", "3E5A44");
            Role(d, "Vista_Near", "9CB59A"); Role(d, "Vista_Mid", "86A386"); Role(d, "Vista_MidBand", "4F6B4A");
            Role(d, "Vista_Far", "A9C1AE"); Role(d, "Vista_Ground", "6E8A68");
            Role(d, "Cloud_Ivory", "FBF8EE"); Role(d, "Cloud_Salmon", "E3ECE4");
            d.SkyZenith = Hex("A9CCC6"); d.SkyHorizon = Hex("EEF2E4"); d.SkyGround = Hex("4F6B4A");
            d.SkySun = Hex("FFFBEA"); d.CloudA = Hex("FBF8EE"); d.CloudB = Hex("D5E3DA");
            d.SunColor = Hex("FFF6E0"); d.SunIntensity = 6f;
            d.LampColor = Hex("FFF6E0"); d.LampScale = 0.9f;
            d.AmbientLight = Hex("2A3D30");
            d.Outline = Hex("1A271F"); d.OutlineWidth = 2f;
            d.GlassTint = Hex("9CB59A"); d.GlassAlpha = 0.12f;
        });

        public static readonly Direction Gallery = Make('C', "Gallery / Blueprint", new[] { "2B3038", "8C939E", "C9CED6", "F7F8FA", "3FB6D9" }, d =>
        {
            d.Shade = Hex("A3AAB4");
            d.Highlight = Hex("FFFFFF");
            d.Warm = Hex("FFFFFF");
            d.WarmMid = 0f;
            d.WarmHigh = 0f;
            d.ShadeScale = 0.45f;
            d.AmbientUp = 0.3f;
            d.AmbientSide = 0.2f;
            Role(d, "Floor_Salmon", "D7DCE2"); Role(d, "Wall_Ivory", "F7F8FA"); Role(d, "Ceiling_Ivory", "ECEFF2");
            Role(d, "Exterior_Peach", "E2E6EA"); Role(d, "Frame_Navy", "2B3038"); Role(d, "Lamp_Navy", "2B3038");
            Role(d, "BandLine_Navy", "3FB6D9"); Role(d, "Sign_Navy", "2B3038"); Role(d, "Band_Ivory", "F7F8FA");
            Role(d, "Sign_Letters", "F7F8FA"); Role(d, "Lamp_Glow", "FFFFFF"); Role(d, "Exit_Glow", "3FB6D9");
            Role(d, "Membrane_Sealed", "B5BBC4"); Role(d, "Membrane_Open", "D3F1FA"); Role(d, "Crate_Peach", "C9CED6");
            Role(d, "Plate_Peach", "8CD3E8"); Role(d, "PowerLamp_On", "3FB6D9"); Role(d, "PowerLamp_Off", "8C939E");
            Role(d, "Path_Glow", "3FB6D9"); Role(d, "Facade_Window", "8C939E");
            Role(d, "Vista_Near", "DDE1E6"); Role(d, "Vista_Mid", "D0D5DB"); Role(d, "Vista_MidBand", "C9CED6");
            Role(d, "Vista_Far", "E6E9ED"); Role(d, "Vista_Ground", "C9CED6");
            Role(d, "Cloud_Ivory", "FFFFFF"); Role(d, "Cloud_Salmon", "EEF1F4");
            d.SkyZenith = Hex("E9EEF3"); d.SkyHorizon = Hex("FAFBFC"); d.SkyGround = Hex("C9CED6");
            d.SkySun = Hex("FFFFFF"); d.CloudA = Hex("FFFFFF"); d.CloudB = Hex("EEF1F4");
            d.SunColor = Hex("FFFFFF"); d.SunIntensity = 4.5f;
            d.LampColor = Hex("FFFFFF"); d.LampScale = 1f;
            d.AmbientLight = Hex("C9CED6");
            d.Outline = Hex("3FB6D9"); d.OutlineWidth = 1.25f;
            d.GlassTint = Hex("C9CED6"); d.GlassAlpha = 0.06f;
        });

        public static readonly Direction[] All = { NightWorks, Greenhouse, Gallery };

        public static Direction Get(char id) => All.FirstOrDefault(d => d.Id == char.ToUpperInvariant(id));

        static Direction Make(char id, string name, string[] palette, System.Action<Direction> fill)
        {
            var d = new Direction { Id = id, Name = name, Palette = palette };
            fill(d);
            return d;
        }

        static void Role(Direction d, string role, string hex) => d.Roles[role] = Hex(hex);

        /// <summary>The material role ("Wall_Ivory") of a generated MAT_Art_* name, without a level suffix.</summary>
        public static string RoleOf(string materialName)
        {
            if (!materialName.StartsWith(ArtLevelStyle.MaterialPrefix)) return null;
            string role = materialName.Substring(ArtLevelStyle.MaterialPrefix.Length);
            int level = role.IndexOf("_Level_", System.StringComparison.Ordinal);
            if (level < 0) level = role.IndexOf("_Prototype_", System.StringComparison.Ordinal);
            return level >= 0 ? role.Substring(0, level) : role;
        }

        /// <summary>Restyles the open scene in memory (see class summary).</summary>
        public static void Apply(Direction d)
        {
            var clones = new Dictionary<Material, Material>();
            Material Clone(Material m)
            {
                if (m == null) return null;
                if (clones.TryGetValue(m, out Material c)) return c;
                c = new Material(m) { name = m.name + "_S12" + d.Id };
                Recolour(c, RoleOf(m.name), d);
                clones[m] = c;
                return c;
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                r.sharedMaterials = r.sharedMaterials.Select(Clone).ToArray();

            if (RenderSettings.skybox != null)
            {
                Material sky = Clone(RenderSettings.skybox);
                SetIf(sky, "_ZenithColor", d.SkyZenith);
                SetIf(sky, "_HorizonColor", d.SkyHorizon);
                SetIf(sky, "_GroundColor", d.SkyGround);
                SetIf(sky, "_SunColor", d.SkySun);
                SetIf(sky, "_CloudColorA", d.CloudA);
                SetIf(sky, "_CloudColorB", d.CloudB);
                RenderSettings.skybox = sky;
            }
            RenderSettings.ambientLight = d.AmbientLight;

            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    l.color = d.SunColor;
                    l.intensity = d.SunIntensity;
                }
                else
                {
                    l.color = d.LampColor;
                    l.intensity *= d.LampScale;
                }
            }

            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v.sharedProfile == null) continue;
                VolumeProfile profile = Object.Instantiate(v.sharedProfile);
                if (profile.TryGet(out NullSpaceOutline outline))
                {
                    outline.color.Override(d.Outline);
                    outline.width.Override(d.OutlineWidth);
                }
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Vignette vignette)) vignette.color.Override(d.Palette.Length > 0 ? Hex(d.Palette[0]) : Color.black);
                v.sharedProfile = profile;
            }
        }

        static void SetIf(Material m, string prop, Color c)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, c);
        }

        static void Recolour(Material m, string role, Direction d)
        {
            if (m.shader.name == ArtLevelStyle.FlatShader)
            {
                bool interactive = role != null && (role.Contains("SignalRed"));
                Color baseColor = role != null && d.Roles.TryGetValue(role, out Color c) ? c
                    : interactive ? NullSpacePalette.SignalRed : m.GetColor("_BaseColor");
                float shade = m.GetFloat("_ShadeAmount") * d.ShadeScale;
                m.SetColor("_BaseColor", baseColor);
                m.SetColor("_HighlightColor", d.Highlight);
                m.SetColor("_ShadeTarget", d.Shade);
                m.SetFloat("_ShadeAmount", shade);
                m.SetColor("_ShadeColor", Color.Lerp(baseColor, d.Shade, shade));
                m.SetColor("_WarmColor", d.Warm);
                if (m.GetFloat("_WarmMid") > 0f || m.GetFloat("_WarmHigh") > 0f || m.GetFloat("_WarmShade") > 0f)
                {
                    m.SetFloat("_WarmMid", d.WarmMid);
                    m.SetFloat("_WarmHigh", d.WarmHigh);
                    m.SetFloat("_WarmShade", Mathf.Min(m.GetFloat("_WarmShade"), d.WarmMid * 0.5f));
                }
                if (d.AmbientUp >= 0f && m.GetFloat("_EmissionStrength") <= 0f)
                {
                    m.SetFloat("_AmbientUp", d.AmbientUp);
                    m.SetFloat("_AmbientSide", d.AmbientSide);
                }
                return;
            }
            if (m.shader.name == GreyboxLevelStyle.GlassShader)
            {
                Color t = d.GlassTint, rim = Color.Lerp(d.GlassTint, d.Highlight, 0.5f);
                SetIf(m, "_BaseColor", new Color(t.r, t.g, t.b, d.GlassAlpha));
                SetIf(m, "_RimColor", new Color(rim.r, rim.g, rim.b, 0.3f));
                SetIf(m, "_StreakColor", new Color(d.Highlight.r, d.Highlight.g, d.Highlight.b, 0.3f));
                return;
            }
            if (m.shader.name == ArtLevelStyle.MembraneOfflineShader)
            {
                Color dark = Hex(d.Palette[0]);
                SetIf(m, "_BaseColor", dark);
                SetIf(m, "_StripeColor", Color.Lerp(dark, d.Highlight, 0.16f));
                SetIf(m, "_RimColor", d.Roles.TryGetValue("Membrane_Sealed", out Color s) ? s : dark);
            }
        }
    }
}
