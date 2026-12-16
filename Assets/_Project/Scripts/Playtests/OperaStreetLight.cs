using System.Collections.Generic;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.Playtests
{
    // Only the campaign copy of the sanctuary gets the theatre's matching street grade.
    // Keep the lightmaps, shared materials and the walk-test scene intact.
    internal static class OperaStreetLight
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        // V12-04 trial, off by default: change only indirect light and stone roughness, nothing else.
        // Start the player with -v12StreetIndirect to see it. Baked lightmaps hold most of the bounce,
        // so the runtime knobs are the environment reflection strength and the gloss of the masonry copies.
        static readonly bool IndirectTrial =
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v12StreetIndirect") >= 0;
        const float TrialReflectionScale = 1.35f;
        const float TrialSmoothnessScale = .78f;

        // The courtyard meshes share many of the same limestone slots. Keep a single
        // runtime copy of each finish so all matching draws can still batch together.
        static bool Masonry(string name) => name switch
        {
            "M_PS_LimestonePale" or "M_PS_LimestoneCool" or "M_PS_LimestoneHoney"
            or "M_PS_LimestoneGrey" or "M_PS_LimestoneIvory" or "M_PS_HonedTravertine"
            or "M_PS_Honed_Threshold_Stone" or "M_PS_BlueBasaltDoorway" or "M_PS_CopingStone"
            or "M_PS_DarkSubstructure" or "M_PS_V10_1_Court_Shaded_Ashlar"
            or "M_PS_V10_Fine_Grey_Limestone" or "M_PS_V6_Waterline_Basalt"
            or "M_PS_StreetBrickA" or "M_PS_StreetBrickB" or "M_PS_StreetBrickC"
            or "M_PS_Opera_Rose_Brick" or "M_PS_WetPaving" or "M_PS_WetPavingPale"
            or "M_PS_WetPavingSlate" or "Tower_DistantAshlar" => true,
            _ => name.StartsWith("CourtHoned_M_PS_WetPaving", System.StringComparison.Ordinal)
              || name.StartsWith("TowerMatt_M_PS_Limestone", System.StringComparison.Ordinal)
        };

        // V12 step 02 diagnostics. Filled only when the caller passes one (-frametimes);
        // a null Stats keeps Apply free of any timing or counting work.
        internal sealed class Stats
        {
            public double ShaderMs, LightsMs, VolumesMs, RenderersMs, CopyMs, TotalMs;
            public int Roots, Lights, LightsChanged, Volumes, Renderers, RenderersSwapped, Slots, Copies, Tinted;
            public bool Ready, Swap;

            public override string ToString() =>
                $"totalMs={TotalMs:F2} shaderMs={ShaderMs:F2} ready={Ready} swap={Swap} roots={Roots} " +
                $"lights={Lights}/{LightsChanged} lightsMs={LightsMs:F2} volumes={Volumes} volumesMs={VolumesMs:F2} " +
                $"renderers={Renderers} swapped={RenderersSwapped} slots={Slots} copies={Copies} copyMs={CopyMs:F2} " +
                $"tinted={Tinted} renderersMs={RenderersMs:F2}";
        }

        public static void Apply(Scene scene, List<Material> owned) => Apply(scene, owned, null, true);

        // swapMasonry=false is the V12 diagnostic (-v12operaNoMasonry): lights, grade and
        // tints stay identical, only the stone keeps its URP/Lit source material. It changes
        // the picture and exists only to separate the masonry shader's first-draw cost.
        internal static PlanarMirror Apply(Scene scene, List<Material> owned, Stats stats, bool swapMasonry)
        {
            PlanarMirror pavement = null;
            var watch = stats != null ? System.Diagnostics.Stopwatch.StartNew() : null;
            double mark = 0;
            double Lap() { double now = watch.Elapsed.TotalMilliseconds, d = now - mark; mark = now; return d; }
            var finish = Resources.Load<Shader>("SHD_OperaMasonry");
            bool ready = swapMasonry && finish && finish.isSupported;
            if (stats != null) { stats.ShaderMs = Lap(); stats.Ready = finish && finish.isSupported; stats.Swap = swapMasonry; }
            var copies = new Dictionary<Material,Material>();
            var properties = new MaterialPropertyBlock();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (stats != null) stats.Roots++;
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    string id = light.name;
                    float intensityBefore = light.intensity;
                    Color colorBefore = light.color;
                    if (id.StartsWith("Street_Lamp_") || id.StartsWith("Street_East_Lamp_"))
                    {
                        light.color = new Color(1f,.717f,.47f);
                        light.intensity *= .56f;
                    }
                    else if (id == "Court_Soft_Fill" || id == "V10_Court_Sky_Bounce")
                    {
                        light.color = new Color(.64f,.83f,1f);
                        // Let the high openings read against the shaded lower arcades.
                        light.intensity *= id == "V10_Court_Sky_Bounce" ? 1.69f : .86f;
                    }
                    else if (id == "V7_Roof_Court_Rim")
                    {
                        light.color = new Color(.64f,.81f,1f);
                        light.intensity *= 1.42f;
                    }
                    else if (id == "V3_Portal_Coping_Rim")
                    {
                        light.color = new Color(1f,.74f,.48f);
                        light.intensity *= 1.26f;
                    }
                    // Separate the pool from the cool architecture with turquoise
                    // reflected light, keeping the stair landing warm for navigation.
                    else if (id == "V4_Court_Pool_Soft")
                    {
                        light.color = new Color(.45f,.85f,.88f);
                        light.intensity *= 1.70f;
                        if (light.type == LightType.Spot)
                            light.transform.LookAt(new Vector3(-3.925f, -5.11f, -8.26f));
                    }
                    else if (id == "V8_Court_Descent_Side_Light")
                    {
                        light.color = new Color(1f,.77f,.52f);
                        light.intensity *= 1.12f;
                    }
                    else if (id == "V10_Aqueduct_Threshold" || id == "Aqueduct_Rim" ||
                             id == "V10_1_Inverted_Arch_Stone_Graze" || id == "Nave_Slit_Rim")
                    {
                        light.color = new Color(.58f,.81f,.96f);
                        light.intensity *= 1.25f;
                    }
                    else if (id == "V9_Return_Amber") light.intensity *= .72f;
                    if (stats != null)
                    {
                        stats.Lights++;
                        if (light.intensity != intensityBefore || light.color != colorBefore) stats.LightsChanged++;
                    }
                }
                if (stats != null) stats.LightsMs += Lap();

                foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                {
                    if (stats != null) stats.Volumes++;
                    if (volume.name != "Sanctuary color and bloom" || !volume.sharedProfile) continue;
                    if (volume.profile.TryGet<Bloom>(out var bloom))
                    {
                        bloom.threshold.Override(1.32f);
                        bloom.clamp.Override(3.5f);
                        bloom.intensity.Override(.115f);
                    }
                    if (volume.profile.TryGet<ColorAdjustments>(out var grade))
                    {
                        grade.colorFilter.Override(new Color(.974f,.99f,1f));
                        grade.contrast.Override(6f);
                    }
                }
                if (stats != null) stats.VolumesMs += Lap();

                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // The pavement filters its reflections into broad streaks. Keep the
                    // 1080p reflection detail on larger displays, without scaling the eye
                    // camera, slowing updates or changing the water in the court.
                    if (r.name == "Night street damp reflections" && r.TryGetComponent<PlanarMirror>(out var mirror))
                    {
                        mirror.MaxTextureHeight = 486; // 1080 x the authored 0.45 scale
                        pavement = mirror;
                    }
                    Bounds b = r.bounds;
                    bool nearStreet = b.max.z >= 13f && b.min.z <= 29f && b.min.x <= 10 && b.max.x >= -4;
                    bool stonework = ready && (nearStreet ||
                        (b.max.x > -14 && b.min.x < 19 && b.max.z > -32 && b.min.z < 14) ||
                        r.name == "SM_PS_Lower_Passage_And_Piers" ||
                        r.name == "SM_PS_V2_Rock_Passage_Barrel_Vault");
                    bool changed = false;
                    var materials = r.sharedMaterials;
                    if (stats != null) { stats.Renderers++; stats.Slots += materials.Length; }
                    for (int i=0; i<materials.Length; ++i)
                    {
                        var m = materials[i];
                        if (!m) continue;
                        if (stonework && Masonry(m.name) && m.shader.name == "Universal Render Pipeline/Lit"
                            && m.GetTexture("_BumpMap") && m.GetTexture("_MetallicGlossMap") && m.GetTexture("_OcclusionMap"))
                        {
                            if (!copies.TryGetValue(m, out Material copy))
                            {
                                double before = stats != null ? watch.Elapsed.TotalMilliseconds : 0;
                                copy = new Material(m) { name = m.name, shader = finish };
                                copies.Add(m,copy);
                                owned.Add(copy);
                                if (stats != null) { stats.Copies++; stats.CopyMs += watch.Elapsed.TotalMilliseconds - before; }
                            }
                            materials[i] = copy;
                            changed = true;
                            continue;
                        }
                        int tint = BaseColor;
                        Color value;
                        switch (m.name)
                        {
                            case "M_PS_AmberLanternGlass" when nearStreet:
                                tint = Emission;
                                value = new Color(1.32f,.86f,.4f,1);
                                break;
                            case "M_PS_Verdigris":
                            case "M_PS_V9_Glazed_Verdigris":
                                value = new Color(.78f,1.05f,1.19f);
                                break;
                            case "M_PS_V10_Oxidized_Copper_Handrail":
                                value = new Color(.34f,.55f,.52f);
                                break;
                            case "M_PS_V10_Hammered_Copper_Binding":
                                value = new Color(.79f,.53f,.32f);
                                break;
                            default: continue;
                        }
                        r.GetPropertyBlock(properties,i);
                        properties.SetColor(tint,value);
                        r.SetPropertyBlock(properties,i);
                        if (stats != null) stats.Tinted++;
                    }
                    if (changed) r.sharedMaterials = materials;
                    if (changed && stats != null) stats.RenderersSwapped++;
                }
                if (stats != null) stats.RenderersMs += Lap();
            }

            // As with the stone copies, only dress the campaign instance, never its shared bake.
            var booth = Resources.Load<GameObject>("OperaBoxOffice");
            var paintShader = Resources.Load<Shader>("SHD_OperaBoxOffice");
            if (booth && paintShader && paintShader.isSupported)
            {
                var detail = Object.Instantiate(booth);
                SceneManager.MoveGameObjectToScene(detail, scene);
                var paint = new Material(paintShader);
                owned.Add(paint);
                foreach (var part in detail.GetComponentsInChildren<MeshRenderer>())
                {
                    part.sharedMaterial = paint;
                    part.shadowCastingMode = ShadowCastingMode.Off;
                    if (stats != null)
                        Debug.Log($"[Opera] OperaBoxOffice {part.name} bounds={part.bounds.ToString("F3")}");
                }
            }
            else Debug.LogError("[Opera] Missing box office mesh or shader");

            if (IndirectTrial)
            {
                RenderSettings.reflectionIntensity *= TrialReflectionScale;
                foreach (var copy in copies.Values)
                    if (copy.HasProperty(Smoothness))
                        copy.SetFloat(Smoothness, copy.GetFloat(Smoothness) * TrialSmoothnessScale);
                Debug.Log($"[V12 Street] indirect trial: reflection x{TrialReflectionScale}, masonry gloss x{TrialSmoothnessScale} on {copies.Count} materials");
            }

            // A cold rim at the far end of the warm street. Short, shadowless and confined
            // to the inside of the arch, so it doesn't bleach the stone steps.
            var go = new GameObject("Watercourt reflected light");
            SceneManager.MoveGameObjectToScene(go,scene);
            go.transform.position = new Vector3(3.3f,3.8f,10.8f);
            var rim = go.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(.43f,.73f,1f);
            rim.range = 5.9f;
            rim.intensity = 3.6f;
            rim.shadows = LightShadows.None;
            if (stats != null) stats.TotalMs = watch.Elapsed.TotalMilliseconds;
            return pavement;
        }
    }
}
