using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A15 (Ch5_A15_Plan §1) measurement switches for the chapter 5 halls: only in Development builds (or with
    /// <c>-devtools</c>). <c>-perfoff a,b,…</c> turns candidate costs off one by one so their share of the frame can be
    /// read from <see cref="FrameTimeProbe"/> / the build tour: <c>mirror</c> (planar reflection), <c>shaft</c>,
    /// <c>beam</c>, <c>shadows</c> (main light), <c>post</c> (camera post-processing), <c>pithaze</c> (the shell's pit
    /// floor gain + haze), <c>shell</c> (compiled shell renderers: overdraw floor), <c>stars</c>, <c>probes</c> (reflection probes);
    /// <c>prepass</c>, <c>bloomlq</c> and <c>withssao</c> (the default renderer), <c>ssaoon</c> (SSAO feature re-activated, A15.3 before) are A/B switches; <c>opaquetex</c>, <c>depthtex</c>, <c>hdr</c> turn off the cameras' opaque / depth copies and HDR: depth priming forced on, bloom at quarter size without HQ filtering. <c>-renderscale s</c> sets
    /// the URP render scale. Never touches gameplay; logs what it changed as <c>[Perf]</c>.
    /// </summary>
    public sealed class BoulleePerfToggles : MonoBehaviour
    {
        string[] m_Off = Array.Empty<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild && !args.Contains("-devtools")) return;
            int i = Array.IndexOf(args, "-perfoff"), r = Array.IndexOf(args, "-renderscale");
            if (i < 0 && r < 0) return;
            var go = new GameObject(nameof(BoulleePerfToggles));
            DontDestroyOnLoad(go);
            var t = go.AddComponent<BoulleePerfToggles>();
            if (i >= 0 && i + 1 < args.Length) t.m_Off = args[i + 1].Split(',');
            if (r >= 0 && r + 1 < args.Length && float.TryParse(args[r + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float scale)
                && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = scale;
                Debug.Log($"[Perf] renderScale={scale}");
            }
            SceneManager.sceneLoaded += (_, _) => t.m_Applied = 0;
        }

        int m_Applied;

        bool Off(string key) => m_Off.Contains(key);

        void LateUpdate()
        {
            // re-applied for a few frames after each scene load (the style's runtime parts switch on late)
            if (m_Applied > 30 || m_Off.Length == 0) return;
            m_Applied++;
            int n = 0;
            if (Off("mirror"))
                foreach (BoulleeMirrorReflection m in FindObjectsByType<BoulleeMirrorReflection>(FindObjectsSortMode.None))
                    if (m.enabled) { m.enabled = false; n++; }
            foreach (Renderer rd in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Material mat = rd.sharedMaterial;
                if (mat == null || !rd.enabled) continue;
                string s = mat.shader.name;
                if ((Off("shaft") && s == "NullSpace/SHD_Boullee_Shaft") || (Off("beam") && s == "NullSpace/SHD_Boullee_Beam")
                    || (Off("stars") && s == "NullSpace/SHD_Boullee_Stars") || (Off("shell") && s == "NullSpace/SHD_Boullee_Compiled"))
                { rd.enabled = false; n++; }
                if (Off("pithaze") && s == "NullSpace/SHD_Boullee_Compiled" && mat.HasProperty("_PitFloor"))
                    mat.SetVector("_PitFloor", Vector4.zero);
            }
            // strip:<bits> (SHD_Boullee_Compiled's measurement switches, see _BoulleePerfStrip)
            string strip = m_Off.FirstOrDefault(k => k.StartsWith("strip:"));
            if (strip != null && int.TryParse(strip.Substring(6), out int bits) && Shader.GetGlobalFloat("_BoulleePerfStrip") != bits)
            { Shader.SetGlobalFloat("_BoulleePerfStrip", bits); n++; }
            if (Off("probes"))
                foreach (ReflectionProbe p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                    if (p.enabled) { p.enabled = false; n++; }
            if (Off("bloomlq"))
                foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                    if (v.sharedProfile != null && v.sharedProfile.TryGet(out Bloom bloom) && bloom.highQualityFiltering.value)
                    {
                        bloom.highQualityFiltering.Override(false);
                        bloom.downscale.Override(BloomDownscaleMode.Quarter);
                        n++;
                    }
            // ssaoon (A/B of A15.3): URP SSAO back on in every renderer that has it (PC_Renderer's is inactive since A15.3)
            if (Off("ssaoon") && m_Applied == 1
                && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset ssaoAsset
                && typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                       System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(ssaoAsset)
                   is ScriptableRendererData[] ssaoList)
                foreach (ScriptableRendererData d in ssaoList)
                    if (d != null)
                        foreach (ScriptableRendererFeature f in d.rendererFeatures)
                            if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion" && !f.isActive) { f.SetActive(true); n++; }
            if (Off("prepass") && m_Applied == 1
                && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset
                && typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                       System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(asset)
                   is ScriptableRendererData[] list)
                foreach (ScriptableRendererData d in list)
                    if (d is UniversalRendererData u && u.depthPrimingMode != DepthPrimingMode.Forced)
                    { u.depthPrimingMode = DepthPrimingMode.Forced; n++; }
            if (Off("shadows"))
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.shadows != LightShadows.None) { l.shadows = LightShadows.None; n++; }
            // withssao (A/B of A15.2): every camera back on the pipeline's default renderer (PC_Renderer, URP SSAO)
            if (Off("withssao"))
                foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    c.GetUniversalAdditionalCameraData().SetRenderer(0);
                    n++;
                }
            // full-screen chain (A15 batch 6): the pipeline's opaque / depth copies and HDR, per camera
            if (Off("opaquetex") || Off("depthtex") || Off("hdr"))
                foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    var data = c.GetUniversalAdditionalCameraData();
                    if (Off("opaquetex") && data.requiresColorOption != CameraOverrideOption.Off) { data.requiresColorOption = CameraOverrideOption.Off; n++; }
                    if (Off("depthtex") && data.requiresDepthOption != CameraOverrideOption.Off) { data.requiresDepthOption = CameraOverrideOption.Off; n++; }
                    if (Off("hdr") && c.allowHDR) { c.allowHDR = false; n++; }
                }
            if (Off("post"))
                foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    var data = c.GetUniversalAdditionalCameraData();
                    if (data.renderPostProcessing) { data.renderPostProcessing = false; n++; }
                }
            if (n > 0) Debug.Log($"[Perf] off={string.Join(",", m_Off)} changed={n}");
        }
    }
}
