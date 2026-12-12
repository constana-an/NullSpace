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

        public static void Apply(Scene scene)
        {
            var properties = new MaterialPropertyBlock();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    string id = light.name;
                    if (id.StartsWith("Street_Lamp_") || id.StartsWith("Street_East_Lamp_"))
                        light.intensity *= .61f;
                    else if (id == "Court_Soft_Fill" || id == "V10_Court_Sky_Bounce")
                    {
                        light.color = new Color(.64f,.83f,1f);
                        light.intensity *= 1.24f;
                    }
                    else if (id == "V10_Aqueduct_Threshold" || id == "Aqueduct_Rim" ||
                             id == "V10_1_Inverted_Arch_Stone_Graze" || id == "Nave_Slit_Rim")
                    {
                        light.color = new Color(.58f,.81f,.96f);
                        light.intensity *= 1.25f;
                    }
                    else if (id == "V9_Return_Amber") light.intensity *= .72f;
                }

                foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                {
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

                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // The pavement filters its reflections into broad streaks. Keep the
                    // 1080p reflection detail on larger displays, without scaling the eye
                    // camera, slowing updates or changing the water in the court.
                    if (r.name == "Night street damp reflections" && r.TryGetComponent<PlanarMirror>(out var mirror))
                        mirror.MaxTextureHeight = 486; // 1080 x the authored 0.45 scale
                    Bounds b = r.bounds;
                    bool nearStreet = b.max.z >= 13f && b.min.z <= 29f && b.min.x <= 10 && b.max.x >= -4;
                    var materials = r.sharedMaterials;
                    for (int i=0; i<materials.Length; ++i)
                    {
                        var m = materials[i];
                        if (!m) continue;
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
                    }
                }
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
        }
    }
}
