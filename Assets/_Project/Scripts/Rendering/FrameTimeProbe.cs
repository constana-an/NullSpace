using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Frame-time log for the S7 performance criterion (VerticalSlice_v0.2_Plan §4.3): active in builds started with
    /// <c>-frametimes</c> (or <c>-autoplay</c>). Samples are grouped by segment — the room the player camera is in, or
    /// "Rotating" while a room shell turns — and summarised on quit as average fps and 1 % low.
    /// <c>-novsync</c> turns vSync and the frame cap off so the numbers show headroom rather than the display rate.
    /// <c>-aa none|fxaa|smaa-low|smaa-medium|smaa-high</c> (step 1) overrides the post AA of every camera in each loaded
    /// scene, so AA cost can be measured inside one build.
    /// Read-only towards gameplay: it only looks at <see cref="RoomShell"/> poses and the camera.
    /// </summary>
    public sealed class FrameTimeProbe : MonoBehaviour
    {
        const float WarmupSeconds = 1.5f;

        readonly Dictionary<string, List<float>> m_Samples = new Dictionary<string, List<float>>();
        readonly List<float> m_All = new List<float>();
        float m_Started;
        bool m_Reported;
        RoomShell[] m_Rooms = Array.Empty<RoomShell>();
        int m_SceneHandle = -1;
        int m_Spikes;
        int m_Second;
        float m_SecSum, m_SecMax;
        int m_SecFrames;
        string m_AaOverride;
        // A15: the GPU's own frame time (FrameTimingManager; always on in Development builds, needs "Frame Timing
        // Stats" in a Release build). Total frame time on a fanless machine mixes CPU, vSync and throttling.
        readonly Dictionary<string, List<float>> m_Gpu = new Dictionary<string, List<float>>();
        readonly List<float> m_GpuAll = new List<float>();
        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        float m_SecGpuSum;
        int m_SecGpuFrames;

        /// <summary>Latest GPU frame time in ms (0 when the platform does not report it).</summary>
        public static float LatestGpuMs { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains("-frametimes") && !args.Contains("-autoplay")) return;
            if (args.Contains("-novsync"))
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            var go = new GameObject(nameof(FrameTimeProbe));
            DontDestroyOnLoad(go);
            go.AddComponent<FrameTimeProbe>();
        }

        // Keep these probes dormant in normal play. Report the first accepted movement
        // update independently of the first rendered frame and of the fade animation.
        static FrameTimeProbe s_Active;
        string m_Target;
        double m_Begin, m_Activation, m_Loaded, m_LastUnload;
        int m_FromHandle = -1;
        // Scene handles are opaque. A negative value can designate a loaded scene.
        Scene? m_PendingCamera;
        int m_TargetHandle = -1;

        void OnEnable()
        {
            s_Active = this;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.sceneUnloaded += OnUnloaded;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneUnloaded -= OnUnloaded;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnCamera;
            if (s_Active == this) s_Active = null;
        }

        internal static void Handoff(string target, bool activate)
        {
            var probe = s_Active;
            if (probe == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!activate || probe.m_Target != target)
            {
                probe.m_Target = target;
                probe.m_TargetHandle = -1;
                probe.m_Begin = now;
                probe.m_FromHandle = SceneManager.GetActiveScene().handle;
                probe.m_PendingCamera = null;
                probe.m_LastUnload = -1;
            }
            if (activate) probe.m_Activation = now;
        }

        void OnUnloaded(Scene scene)
        {
            if (scene.handle != m_FromHandle) return;
            m_FromHandle = -1;
            m_LastUnload = Time.realtimeSinceStartupAsDouble;
        }

        // RenderTexture captures of partner rooms precede the player's first image.
        // Time the primary camera separately to distinguish setup from actual rendering.
        void OnCamera(UnityEngine.Rendering.ScriptableRenderContext _, Camera camera)
        {
            if (!m_PendingCamera.HasValue || camera == null || !camera.isActiveAndEnabled ||
                camera.cameraType != CameraType.Game || camera.targetTexture != null ||
                camera.gameObject.scene != m_PendingCamera.Value || !camera.CompareTag("MainCamera")) return;
            m_PendingCamera = null;
            double now = Time.realtimeSinceStartupAsDouble;
            Debug.Log($"[FrameTimes] firstCamera scene={camera.gameObject.scene.name} " +
                      $"handle={camera.gameObject.scene.handle} loadedToCameraMs={(now - m_Loaded) * 1000:F1} sinceRequestMs={(now - m_Begin) * 1000:F1}");
        }

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != m_Target || mode == LoadSceneMode.Additive) return;
            m_TargetHandle = scene.handle;
            m_PendingCamera = scene;
            m_Loaded = Time.realtimeSinceStartupAsDouble;
            // These are callback boundaries, not isolated CPU costs of Unload or Awake.
            if (m_LastUnload >= m_Activation && m_LastUnload <= m_Loaded)
                Debug.Log($"[FrameTimes] unload scene={scene.name} activationToUnloadMs={(m_LastUnload - m_Activation) * 1000:F1} " +
                          $"unloadToLoadedMs={(m_Loaded - m_LastUnload) * 1000:F1}");
            Debug.Log($"[FrameTimes] handoff scene={scene.name} prepareMs={(m_Activation - m_Begin) * 1000:F1} " +
                      $"activationToLoadMs={(m_Loaded - m_Activation) * 1000:F1}");
            StartCoroutine(FirstFrame(scene, m_Begin));
        }

        System.Collections.IEnumerator FirstFrame(Scene scene, double begin)
        {
            yield return new WaitForEndOfFrame();
            if (!scene.isLoaded) yield break;
            if (m_PendingCamera.HasValue && m_PendingCamera.Value == scene)
            {
                m_PendingCamera = null;
                Debug.Log($"[FrameTimes] no primary camera at first frame scene={scene.name} handle={scene.handle}");
            }
            double elapsed = Time.realtimeSinceStartupAsDouble - begin;
            Debug.Log($"[FrameTimes] handoff scene={scene.name} firstFrameMs={elapsed * 1000:F1} " +
                      $"unityAllocatedMiB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F1}");
        }

        internal static void MovementReady(Scene scene)
        {
            var probe = s_Active;
            if (probe == null || probe.m_TargetHandle != scene.handle) return;
            double elapsed = Time.realtimeSinceStartupAsDouble - probe.m_Begin;
            Debug.Log($"[FrameTimes] handoff scene={scene.name} movementReadyMs={elapsed * 1000:F1}");
            probe.m_TargetHandle = -1;
            probe.m_Target = null;
        }

        internal static void DoorCapture(string socket, int cubes, double ms)
        {
            if (s_Active != null && cubes > 0)
                Debug.Log($"[FrameTimes] through={socket} cubes={cubes} cpuMs={ms:F2} frame={Time.frameCount}");
        }

        void Start()
        {
            m_Started = Time.realtimeSinceStartup;
            string[] args = Environment.GetCommandLineArgs();
            int aa = Array.IndexOf(args, "-aa");
            if (aa >= 0 && aa + 1 < args.Length)
            {
                string requested = args[aa + 1];
                if (requested == "none" || requested == "fxaa" || requested == "smaa-low"
                    || requested == "smaa-medium" || requested == "smaa-high") m_AaOverride = requested;
                else Debug.LogWarning($"[FrameTimes] unsupported -aa {requested}, leaving the scene AA unchanged");
            }
            // V12 step 03 diagnostic: -msaa 2|4 turns on hardware MSAA in the active URP asset for this run (the shipped
            // asset has it off; post AA stays as it is). Measures whether the ice-slab rim crawl is geometric aliasing.
            int msaa = Array.IndexOf(args, "-msaa");
            if (msaa >= 0 && msaa + 1 < args.Length && int.TryParse(args[msaa + 1], out int samples)
                && (samples == 2 || samples == 4 || samples == 8)
                && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.msaaSampleCount = samples;
                Debug.LogWarning($"[FrameTimes] -msaa {samples}: diagnostic run, MSAA forced on ({urp.name})");
            }
            Debug.Log($"[FrameTimes] start {Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount} " +
                      $"target={Application.targetFrameRate} gpu={SystemInfo.graphicsDeviceName}");
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - m_Started < WarmupSeconds) return;
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != m_SceneHandle)
            {
                m_SceneHandle = scene;
                m_Rooms = FindObjectsByType<RoomShell>(FindObjectsSortMode.None);
                ApplyAaOverride();
            }
            float dt = Time.unscaledDeltaTime;
            m_All.Add(dt);
            string segment = Segment();
            if (!m_Samples.TryGetValue(segment, out List<float> list)) m_Samples[segment] = list = new List<float>();
            list.Add(dt);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timing) > 0 && m_Timing[0].gpuFrameTime > 0.0)
            {
                float gpu = (float)m_Timing[0].gpuFrameTime / 1000f;     // stored in seconds like the frame times
                LatestGpuMs = gpu * 1000f;
                m_GpuAll.Add(gpu);
                if (!m_Gpu.TryGetValue(segment, out List<float> g)) m_Gpu[segment] = g = new List<float>();
                g.Add(gpu);
                m_SecGpuSum += gpu;
                m_SecGpuFrames++;
            }
            int sec = Mathf.FloorToInt(Time.realtimeSinceStartup - m_Started);
            if (sec != m_Second && m_SecFrames > 0)
            {
                // one line per second: shows whether slow frames are a burst (loading, focus) or sustained (GPU cost)
                Debug.Log($"[FrameTimes] sec={m_Second} frames={m_SecFrames} avgMs={m_SecSum / m_SecFrames * 1000f:F2} maxMs={m_SecMax * 1000f:F1} " +
                          $"gpuMs={(m_SecGpuFrames > 0 ? m_SecGpuSum / m_SecGpuFrames * 1000f : 0f):F2} focus={Application.isFocused}");
                m_SecSum = m_SecMax = m_SecGpuSum = 0f;
                m_SecGpuFrames = 0;
                m_SecFrames = 0;
            }
            m_Second = sec;
            m_SecSum += dt;
            m_SecMax = Mathf.Max(m_SecMax, dt);
            m_SecFrames++;
            if (dt > 0.025f && (m_Spikes++ < 20 || dt >= 0.05f))
                Debug.Log($"[FrameTimes] spike {dt * 1000f:F1}ms segment={segment} t={Time.realtimeSinceStartup - m_Started:F2}s frame={Time.frameCount}");
        }

        void ApplyAaOverride()
        {
            if (string.IsNullOrEmpty(m_AaOverride)) return;
            AntialiasingMode mode = m_AaOverride == "none" ? AntialiasingMode.None
                : m_AaOverride == "fxaa" ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            AntialiasingQuality quality = m_AaOverride == "smaa-low" ? AntialiasingQuality.Low
                : m_AaOverride == "smaa-medium" ? AntialiasingQuality.Medium : AntialiasingQuality.High;
            foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = mode;
                data.antialiasingQuality = quality;
            }
            Debug.Log($"[FrameTimes] aa override {m_AaOverride} -> {mode}/{quality}");
        }

        string Segment()
        {
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.ActiveTransaction != null) return "Rotating";
            Camera cam = Camera.main;
            if (cam == null) return "NoCamera";
            Vector3 p = cam.transform.position;
            foreach (RoomShell room in m_Rooms)
                if (room != null && new Bounds(room.PivotWorld, room.Size + Vector3.one * 0.5f).Contains(p)) return room.RoomId;
            return "Outside";
        }

        void OnApplicationQuit() => Report();
        void OnDestroy() => Report();

        void Report()
        {
            if (m_Reported) return;
            m_Reported = true;
            foreach (var pair in m_Samples.OrderBy(p => p.Key, StringComparer.Ordinal))
                Debug.Log(Line(pair.Key, pair.Value));
            Debug.Log(Line("ALL", m_All));
            foreach (var pair in m_Gpu.OrderBy(p => p.Key, StringComparer.Ordinal))
                Debug.Log(Line(pair.Key, pair.Value).Replace("[FrameTimes] segment=", "[FrameTimes] gpu segment="));
            if (m_GpuAll.Count > 0) Debug.Log(Line("ALL", m_GpuAll).Replace("[FrameTimes] segment=", "[FrameTimes] gpu segment="));
            else Debug.Log("[FrameTimes] gpu unavailable (FrameTimingManager reported no GPU time)");
        }

        static string Line(string segment, List<float> samples)
        {
            if (samples.Count == 0) return $"[FrameTimes] segment={segment} frames=0";
            float avg = samples.Average();
            var sorted = samples.OrderByDescending(s => s).ToList();
            int worst = Mathf.Max(1, sorted.Count / 100);
            float low = sorted.Take(worst).Average();
            float p95 = sorted[Mathf.Min(sorted.Count - 1, sorted.Count / 20)];
            float p50 = sorted[sorted.Count / 2];
            return $"[FrameTimes] segment={segment} frames={samples.Count} avgMs={avg * 1000f:F2} avgFps={1f / avg:F1} " +
                   $"p50Ms={p50 * 1000f:F2} p95Ms={p95 * 1000f:F2} low1%Fps={1f / low:F1} maxMs={sorted[0] * 1000f:F2} " +
                   $"p99Ms={sorted[sorted.Count / 100] * 1000f:F2} over33={sorted.Count(s => s > 1f / 30f)}";
        }
    }
}
