using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace NullSpace.Rendering
{
    /// <summary>
    /// V12 step 01/02: pipeline-state (PSO) tracing and prewarming with Unity's <see cref="GraphicsStateCollection"/>.
    /// The long frames on entering a level (C5 → C6 snow inn, opera door 113 → night street) sit on the new scene's first
    /// rendered frame, where Metal creates every shader-variant × render-state combination the scene uses.
    /// <list type="bullet">
    /// <item><c>-psotrace &lt;dir&gt;</c>: record the states each scene uses and save <c>&lt;scene&gt;_&lt;device&gt;.graphicsstate</c>
    /// into the directory whenever a scene is replaced (and on quit). Copy them to <c>Resources/PSO/</c>.</item>
    /// <item><see cref="Prewarm"/>: when a level is about to hand over to <paramref name="levelId"/>, load that level's
    /// collection (which pulls its shaders in) and warm it on a worker job while the current scene is still showing
    /// (results screen, the 113 changeover). Never waits on the main thread.</item>
    /// <item><c>-nopsowarm</c>: turn prewarming off (A/B and rollback without a rebuild).</item>
    /// </list>
    /// Collections are per graphics API (a Metal trace does nothing on D3D: <see cref="DeviceSuffix"/>); a level without
    /// a collection simply skips the warmup.
    /// </summary>
    public sealed class PsoWarmup : MonoBehaviour
    {
        public const string ResourceFolder = "PSO";
        public const string TraceArgument = "-psotrace";
        public const string DisableArgument = "-nopsowarm";

        static PsoWarmup s_Instance;
        static readonly HashSet<string> s_Warmed = new HashSet<string>();
        static GraphicsStateCollection s_Held;

        // Trace
        string m_TraceDir;
        GraphicsStateCollection m_Trace;
        string m_TraceScene;

        // Warm
        GraphicsStateCollection m_Warming;
        string m_WarmingLevel;
        JobHandle m_Handle;
        Stopwatch m_Clock;
        int m_StartFrame;

        public static string DeviceSuffix => SystemInfo.graphicsDeviceType.ToString();

        public static string ResourcePath(string levelId) => $"{ResourceFolder}/{levelId}_{DeviceSuffix}";

        public static bool Disabled =>
            Environment.GetCommandLineArgs().Contains(DisableArgument) || Application.isEditor;

        /// <summary>True once <paramref name="levelId"/>'s collection finished warming in this process (tests, logs).</summary>
        public static bool IsWarmed(string levelId) => s_Warmed.Contains(levelId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            s_Held = null;
            s_Warmed.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InstallTrace()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args.Contains("-logshadercompile"))
                UnityEngine.Rendering.GraphicsSettings.logWhenShaderIsCompiled = true; // V12 diagnosis: one log line per first compile
            if (args.Contains("-frametimes") || args.Contains(TraceArgument))
                Debug.Log($"[PsoWarmup] device={DeviceSuffix} parallelPSO={SystemInfo.supportsParallelPSOCreation} " +
                          $"renderingThreadingMode={SystemInfo.renderingThreadingMode}");
            int i = Array.IndexOf(args, TraceArgument);
            if (i < 0 || i + 1 >= args.Length) return;
            var self = Ensure();
            self.m_TraceDir = args[i + 1];
            Directory.CreateDirectory(self.m_TraceDir);
            SceneManager.sceneLoaded += self.OnSceneLoadedTrace;
            Debug.Log($"[PsoWarmup] trace on dir={self.m_TraceDir} device={DeviceSuffix}");
        }

        static PsoWarmup Ensure()
        {
            if (s_Instance != null) return s_Instance;
            var go = new GameObject(nameof(PsoWarmup));
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<PsoWarmup>();
            return s_Instance;
        }

        /// <summary>
        /// Start warming <paramref name="levelId"/>'s recorded pipeline states in the background. Safe to call more than
        /// once and for levels without a collection.
        /// </summary>
        public static void Prewarm(string levelId)
        {
            if (string.IsNullOrEmpty(levelId) || Disabled || s_Warmed.Contains(levelId)) return;
            var self = Ensure();
            if (self.m_TraceDir != null) return; // tracing must see the cold first use
            if (self.m_WarmingLevel == levelId) return;
            if (self.m_Warming != null) self.Finish(false);
            self.m_Request = null;
            self.m_WarmingLevel = levelId;
            self.m_Clock = Stopwatch.StartNew();
            self.m_StartFrame = Time.frameCount;
            // Async: the collection pulls in the next level's shaders; loading them synchronously would itself hitch.
            self.m_Request = Resources.LoadAsync<GraphicsStateCollection>(ResourcePath(levelId));
        }

        ResourceRequest m_Request;

        void BeginWarm()
        {
            var request = m_Request;
            m_Request = null;
            double loadMs = m_Clock.Elapsed.TotalMilliseconds;
            var collection = request.asset as GraphicsStateCollection;
            if (collection == null || collection.graphicsDeviceType != SystemInfo.graphicsDeviceType)
            {
                Debug.Log($"[PsoWarmup] none level={m_WarmingLevel} device={DeviceSuffix}" +
                          (collection != null ? $" recorded={collection.graphicsDeviceType}" : ""));
                m_WarmingLevel = null;
                return;
            }
            m_Warming = collection;
            s_Held = collection;
            var schedule = Stopwatch.StartNew();
            m_Handle = collection.WarmUp();
            JobHandle.ScheduleBatchedJobs();
            Debug.Log($"[PsoWarmup] begin level={m_WarmingLevel} variants={collection.variantCount} " +
                      $"states={collection.totalGraphicsStateCount} loadMs={loadMs:F1} loadFrames={Time.frameCount - m_StartFrame} " +
                      $"scheduleMs={schedule.Elapsed.TotalMilliseconds:F2} frame={Time.frameCount}");
        }

        void Update()
        {
            if (m_Request != null && m_Request.isDone) BeginWarm();
            if (m_Warming != null && m_Handle.IsCompleted) Finish(true);
        }

        void Finish(bool done)
        {
            m_Handle.Complete();
            Debug.Log($"[PsoWarmup] {(done ? "done" : "superseded")} level={m_WarmingLevel} " +
                      $"warmed={m_Warming.completedWarmupCount}/{m_Warming.totalGraphicsStateCount} " +
                      $"ms={m_Clock.Elapsed.TotalMilliseconds:F1} frames={Time.frameCount - m_StartFrame}");
            s_Warmed.Add(m_WarmingLevel);
            // Hold the collection (and through it its shaders) across the scene switch: the Single load runs
            // UnloadUnusedAssets, and an unloaded shader would drop the pipeline states just created for it.
            s_Held = m_Warming;
            m_Warming = null;
            m_WarmingLevel = null;
        }

        void OnSceneLoadedTrace(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            SaveTrace();
            m_Trace = new GraphicsStateCollection();
            m_TraceScene = scene.name;
            bool ok = m_Trace.BeginTrace();
            Debug.Log($"[PsoWarmup] trace begin scene={scene.name} ok={ok}");
        }

        void SaveTrace()
        {
            if (m_Trace == null || string.IsNullOrEmpty(m_TraceScene)) return;
            m_Trace.EndTrace();
            string path = Path.Combine(m_TraceDir, $"{m_TraceScene}_{DeviceSuffix}.graphicsstate");
            // Several runs (different routes) through one scene: keep the union in one file.
            if (File.Exists(path))
            {
                var previous = new GraphicsStateCollection();
                previous.LoadFromFile(path);
                var variants = new List<GraphicsStateCollection.ShaderVariant>();
                var states = new List<GraphicsStateCollection.GraphicsState>();
                previous.GetVariants(variants);
                foreach (var v in variants)
                {
                    states.Clear();
                    previous.GetGraphicsStatesForVariant(v, states);
                    foreach (var s in states) m_Trace.AddGraphicsStateForVariant(v, s);
                }
            }
            bool ok = m_Trace.SaveToFile(path);
            Debug.Log($"[PsoWarmup] trace saved scene={m_TraceScene} variants={m_Trace.variantCount} " +
                      $"states={m_Trace.totalGraphicsStateCount} ok={ok} path={path}");
            m_Trace = null;
            m_TraceScene = null;
        }

        void OnApplicationQuit()
        {
            if (m_TraceDir != null) SaveTrace();
            if (m_Warming != null) Finish(false);
        }
    }
}
