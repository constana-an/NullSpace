using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Playtests;
using NullSpace.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    static class ParadoxWalkLookdev
    {
        internal const string Folder = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev";
        const string OperaTextures = "Assets/_Project/Art/Chapter7/OperaReference/Textures";
        const string WaterShader = "NullSpace/Paradox Walk/Water";

        [Serializable] sealed class SurfaceStyles { public SurfaceStyle[] materials; }
        [Serializable] sealed class SurfaceStyle { public string name, style; }

        internal static Dictionary<string, string> ReadStyles() =>
            JsonUtility.FromJson<SurfaceStyles>(File.ReadAllText(Folder + "/SurfaceStyles.json")).materials
                .ToDictionary(s => s.name, s => s.style, StringComparer.Ordinal);

        static Color ColorOf(string hex) =>
            ColorUtility.TryParseHtmlString("#" + hex, out var value) ? value : Color.grey;

        static Material MaterialAt(string name, string shaderName)
        {
            var path = Folder + "/Materials/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (!shader)
                throw new InvalidOperationException("Missing shader " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) {name = name};
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static bool IsWater(string name) => name is "M_PS_DeepWater" or "M_PS_FallingWater"
            or "M_PS_V10_3_Cascade_Lip_Thin_Edges_And_Impact" or "M_PS_V6_Courtyard_Basin"
            or "M_PS_V6_Impact_Mixed_Water" or "M_PS_V6_Linked_Open_Channel" or "M_PS_V9_Pooled_Water";

        internal static Material Water(string name)
        {
            var m = MaterialAt(name, WaterShader);
            var fall = name.Contains("Cascade");
            var thinStream = name == "M_PS_FallingWater";
            var pooled = name.Contains("Pooled");
            m.SetColor("_Shallow", ColorOf(fall ? "8CBFBE" : pooled ? "526762" : "507F83"));
            m.SetColor("_Deep", ColorOf(fall ? "2B5361" : pooled ? "1A2927" : "133449"));
            m.SetFloat("_Mode", fall ? 1 : thinStream ? 4 : 0);
            m.SetFloat("_Opacity", fall ? .94f : pooled ? .70f : .94f);
            m.SetFloat("_DepthScale", pooled ? .14f : .78f);
            m.SetVector("_Bounds", name == "M_PS_V6_Courtyard_Basin" ? new Vector4(-3.925f,-8.26f,0,2.8f) : Vector4.zero);
            m.SetVector("_Motion", new Vector4(name.Contains("Channel") ? .28f : .045f, .035f, 0, 0));
            bool channel = name == "M_PS_V6_Linked_Open_Channel";
            m.SetFloat("_ChannelFlow", channel ? 1f : 0f);
            if (channel)
            {
                m.SetColor("_Deep", ColorOf("143B41"));
                m.SetColor("_Shallow", ColorOf("426762"));
                m.SetFloat("_DepthScale", .39f);
                m.SetFloat("_Opacity", .98f);
            }
            return m;
        }

        internal static void FinishCisternWater(Transform art, Vector3 impact)
        {
            var pool = art.Find("SM_PS_Cistern_Water").GetComponent<MeshRenderer>();
            var water = MaterialAt("Cistern_Pool", WaterShader);
            water.SetFloat("_Mode", 0);
            water.SetFloat("_IndoorWater", 1);
            water.SetFloat("_DepthScale", .84f);
            water.SetColor("_Deep", ColorOf("112F31"));
            water.SetColor("_Shallow", ColorOf("415D58"));
            water.SetVector("_Bounds", new Vector4(impact.x,impact.z,0,1.05f));
            pool.sharedMaterial = water;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pool);

            var inlet = art.Find("SM_PS_Cistern_Bronze_Inlet_And_Lamps").GetComponent<MeshRenderer>();
            var jet = MaterialAt("Cistern_InletJet", WaterShader);
            jet.SetFloat("_Mode", 4);
            jet.SetFloat("_IndoorWater", 1);
            var slots = inlet.sharedMaterials;
            int slot = Array.FindIndex(slots, m => m.name is "M_PS_FallingWater" or "Cistern_InletJet");
            if (slot < 0) throw new InvalidDataException("Missing cistern inlet water slot.");
            slots[slot] = jet;
            inlet.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(inlet);
        }

        internal static void FinishAqueduct(Transform art)
        {
            var water = art.Find("SM_PS_V6_Continuous_Aqueduct_Water").GetComponent<MeshRenderer>();
            var material = Water("M_PS_V6_Linked_Open_Channel");
            water.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(water);
            AddReflection(water, new Vector3(water.bounds.center.x,water.bounds.max.y,water.bounds.center.z), .34f);
        }

        internal static Material Stone(string name, string style, Color tint, float smoothness)
        {
            var m = MaterialAt(name, "Universal Render Pipeline/Lit");
            var map = style switch
            {
                "wet" => "LandingLimestone",
                "slate" => "BoxFasciaStone",
                _ => "LandingLimestone"
            };
            Texture2D Texture(string suffix) =>
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{OperaTextures}/T_Opera_{map}{suffix}.png");
            var normal = Texture("_N");
            var mask = Texture("_Mask");
            var albedo = Texture("");
            if (!normal || !mask || !albedo)
                throw new InvalidOperationException("Missing surface texture set " + map);
            // Reuse the opera's measured grain and packed mask, tinted to the sanctuary's stone palette.
            Color c = Color.Lerp(tint, tint.grayscale * Color.white, style == "brick" ? .39f : .22f);
            if (style == "brick")
                c *= 1.02f;
            else if (style == "slate")
                c *= new Color(.96f, 1.05f, 1.18f);
            else if (style == "limestone")
                c = Color.Lerp(c, ColorOf("B3AA98"), .24f);
            c *= style == "slate" ? 1.22f : 1.16f;
            c.a = 1;
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_BumpMap", normal);
            m.SetTexture("_OcclusionMap", mask);
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetFloat("_BumpScale", style == "brick" ? 1.48f : 1.09f);
            m.SetFloat("_OcclusionStrength", .68f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", style == "wet" ? 1f : Mathf.Lerp(.54f, .86f, smoothness));
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            return m;
        }

        internal static void Configure(Transform root, Camera camera, Matrix4x4 basis, MeshRenderer[] art)
        {
            var pipeline = CreatePipeline();
            root.gameObject.AddComponent<ParadoxLookdevPipeline>().Configure(pipeline);
            var camData = camera.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.requiresColorTexture = true;
            camData.requiresDepthTexture = true;
            camData.volumeLayerMask = 1 << 2;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = CreateSky();
            CreateVolume(root);
            Vector3 Map(float x, float y, float z) => basis.MultiplyPoint3x4(new Vector3(x, y, z));
            AddDampStreet(root, Map(-3.27f,-22.51f,.017f));
            AddImpactSpray(root, Map(3.925f,8.26f,-4.96f));
            AddCloudBank(root, Map(34f,10f,-23f));
            var basin = art.Single(r => r.name == "SM_PS_Cistern_Water");
            AddReflection(basin, new Vector3(basin.bounds.center.x, basin.bounds.max.y, basin.bounds.center.z), .34f);
        }

        static UniversalRendererData BuildRenderer(string file, bool downsample)
        {
            var baseRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var rendererPath = Folder + "/" + file + ".asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (!renderer)
            {
                renderer = Object.Instantiate(baseRenderer);
                renderer.name = file;
                renderer.rendererFeatures.Clear();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            var ao = renderer.rendererFeatures.FirstOrDefault(feature => feature && feature.name == "ScreenSpaceAmbientOcclusion");
            if (!ao)
            {
                ao = Object.Instantiate(baseRenderer.rendererFeatures.Single(f => f.name == "ScreenSpaceAmbientOcclusion"));
                ao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ao, renderer);
                renderer.rendererFeatures.Add(ao);
            }
            ao.SetActive(true);
            var settings = new SerializedObject(ao);
            var values = settings.FindProperty("m_Settings");
            values.FindPropertyRelative("Downsample").boolValue = downsample;
            values.FindPropertyRelative("Intensity").floatValue = .58f;
            values.FindPropertyRelative("DirectLightingStrength").floatValue = .26f;
            values.FindPropertyRelative("Radius").floatValue = .42f;
            values.FindPropertyRelative("Falloff").floatValue = 54f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var data = new SerializedObject(renderer);
            var featureMap = data.FindProperty("m_RendererFeatureMap");
            featureMap.arraySize = 1;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id);
            featureMap.GetArrayElementAtIndex(0).longValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
            return renderer;
        }

        static UniversalRenderPipelineAsset CreatePipeline()
        {
            var basePipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");

            var path = Folder + "/SanctuaryPipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!pipeline)
            {
                pipeline = Object.Instantiate(basePipeline);
                pipeline.name = "Sanctuary Pipeline";
                AssetDatabase.CreateAsset(pipeline, path);
            }
            var serialized = new SerializedObject(pipeline);
            var renderers = serialized.FindProperty("m_RendererDataList");
            renderers.arraySize = 2;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = BuildRenderer("SanctuaryRenderer", false);
            renderers.GetArrayElementAtIndex(1).objectReferenceValue = BuildRenderer("SanctuaryHighDpi", true);
            serialized.FindProperty("m_DefaultRendererIndex").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        static void CreateVolume(Transform root)
        {
            var path = Folder + "/SanctuaryVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                AssetDatabase.AddObjectToAsset(profile.Add<Tonemapping>(true), profile);
                AssetDatabase.AddObjectToAsset(profile.Add<Bloom>(true), profile);
                AssetDatabase.AddObjectToAsset(profile.Add<ColorAdjustments>(true), profile);
            }
            profile.TryGet<Tonemapping>(out var tone);
            profile.TryGet<Bloom>(out var bloom);
            profile.TryGet<ColorAdjustments>(out var color);
            tone.mode.Override(TonemappingMode.ACES);
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(.26f);
            bloom.scatter.Override(.63f);
            color.postExposure.Override(.68f);
            color.contrast.Override(5f);
            color.saturation.Override(-5f);
            foreach (var component in profile.components)
                EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            var go = new GameObject("Sanctuary color and bloom") { layer = 2 };
            go.transform.SetParent(root, false);
            var volume = go.AddComponent<Volume>();
            volume.sharedProfile = profile;
            volume.isGlobal = true;
            volume.priority = 5f;
        }

        static Material CreateSky()
        {
            var sky = MaterialAt("Sanctuary_Horizon", "NullSpace/SHD_Sky");
            sky.SetColor("_ZenithColor", ColorOf("233B54"));
            sky.SetColor("_HorizonColor", ColorOf("7E8190"));
            sky.SetColor("_GroundColor", ColorOf("304657"));
            sky.SetColor("_SunColor", new Color(1.65f, .96f, .54f));
            sky.SetVector("_SunDirection", new Vector4(-.045f,.083f,-.995f,0));
            sky.SetFloat("_SunSize",.99965f);
            sky.SetFloat("_HaloSize",.998f);
            sky.SetFloat("_HaloStrength",.12f);
            sky.SetFloat("_HorizonHeight",.41f);
            sky.SetFloat("_GroundBlend",.31f);
            sky.SetFloat("_CloudCoverA", 0f);
            sky.SetFloat("_CloudCoverB", 0f);
            return sky;
        }

        static MeshRenderer LayerPlane(string name, Transform parent, Vector3 center, Vector2 size, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(90,0,0);
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static void AddReflection(MeshRenderer renderer, Vector3 surface, float resolution)
        {
            if (!renderer.TryGetComponent<PlanarMirror>(out var mirror))
                mirror = renderer.gameObject.AddComponent<PlanarMirror>();
            mirror.Configure(renderer, renderer.transform.InverseTransformDirection(Vector3.up),
                renderer.transform.InverseTransformPoint(surface));
            mirror.Hdr = true;
            mirror.ResolutionScale = resolution;
            if (PrefabUtility.IsPartOfPrefabInstance(mirror))
                PrefabUtility.RecordPrefabInstancePropertyModifications(mirror);
        }

        static void AddDampStreet(Transform root, Vector3 center)
        {
            var m = MaterialAt("Wet_Night_Street", WaterShader);
            m.SetFloat("_Mode", 2);
            m.SetFloat("_Opacity", 1f);
            m.SetVector("_Bounds", new Vector4(center.x,center.z,5.22f,7.3f));
            m.SetColor("_Deep", ColorOf("292D31"));
            var plane = LayerPlane("Night street damp reflections", root, center, new Vector2(10.44f,14.6f), m);
            AddReflection(plane, center, .45f);
        }

        static void AddCloudBank(Transform root, Vector3 center)
        {
            var m = MaterialAt("Canyon_Cloud_Bank", WaterShader);
            m.SetFloat("_Mode", 3);
            m.SetFloat("_Opacity", .82f);
            m.SetColor("_Deep", ColorOf("3B5267"));
            m.SetColor("_Shallow", ColorOf("8297A7"));
            m.SetVector("_Bounds", new Vector4(center.x,center.z,160f,170f));
            m.renderQueue = 2940;
            LayerPlane("Low canyon cloud bank", root, center, new Vector2(320f,340f), m);
        }

        static void AddImpactSpray(Transform root, Vector3 position)
        {
            var m = MaterialAt("Waterfall_Spray", "NullSpace/SHD_SnowInn_Particle");
            const string texturePath = Folder + "/SpraySprite.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (!sprite)
            {
                const int size = 96;
                var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
                var pixels = new Color32[size*size];
                for (int y=0; y<size; ++y)
                for (int x=0; x<size; ++x)
                {
                    float u = (x+.5f)/size, v = (y+.5f)/size;
                    float radius = new Vector2(2*u-1,2*v-1).magnitude;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1-radius), 1.45f) *
                        (.63f+.37f*Mathf.PerlinNoise(u*7,v*7));
                    pixels[y*size+x] = new Color32(255,255,255,(byte)Mathf.RoundToInt(255*alpha));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
                sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }
            m.SetTexture("_BaseMap",sprite);
            m.SetColor("_BaseColor", new Color(.66f,.85f,.89f,.56f));
            m.SetFloat("_SoftFade", .19f);
            var go = new GameObject("Waterfall impact spray");
            go.transform.SetParent(root,false);
            go.transform.position = position;
            var particle = go.AddComponent<ParticleSystem>();
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.59f, 1.19f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.39f, 1.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(.19f,.48f);
            main.maxParticles = 180;
            main.gravityModifier = .18f;
            var emission = particle.emission;
            emission.rateOverTime = 105;
            var shape = particle.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.13f,.12f,.66f);
            var motion = particle.velocityOverLifetime;
            motion.enabled = true;
            motion.y = new ParticleSystem.MinMaxCurve(.33f,1.2f);
            motion.x = new ParticleSystem.MinMaxCurve(-.35f,.35f);
            motion.z = new ParticleSystem.MinMaxCurve(-.29f,.29f);
            var color = particle.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(.81f,.19f), new GradientAlphaKey(0,1) });
            color.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal static void WarmCapture(Camera camera, int width, int height)
        {
            foreach (var particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                particles.Simulate(1.75f, true, true);
            foreach (var mirror in Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None))
            {
                if (mirror.ShouldRender(camera))
                    mirror.RenderFor(camera, Mathf.RoundToInt(width * mirror.ResolutionScale),
                        Mathf.RoundToInt(height * mirror.ResolutionScale));
            }
        }
    }
}
