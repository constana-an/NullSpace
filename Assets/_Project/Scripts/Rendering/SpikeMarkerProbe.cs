using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Diagnostic for one-off long frames (Issues #23 / #27 / #68, 2026-12-14): with <c>-spikemarkers</c> (Development
    /// builds, where the engine and script markers are recorded) every main-thread time marker is recorded with a
    /// <see cref="ProfilerRecorder"/>, and for each frame longer than <c>-spikemarkersMs</c> (default 30) the frame's
    /// slowest markers are logged as <c>[SpikeMarkers] frame=… dtMs=… top: name=ms …</c>. Markers nest, so the list
    /// holds both the containers (PlayerLoop, Update.ScriptRunBehaviourUpdate) and the leaves that explain them.
    /// Read-only; dormant without the flag.
    /// </summary>
    public sealed class SpikeMarkerProbe : MonoBehaviour
    {
        const string Argument = "-spikemarkers";
        const float WarmupSeconds = 1.5f;
        const int Top = 28;

        readonly List<ProfilerRecorder> m_Recorders = new List<ProfilerRecorder>();
        readonly List<string> m_Names = new List<string>();
        float m_ThresholdSeconds = 0.03f;
        float m_Started;
        int m_Logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains(Argument)) return;
            var go = new GameObject(nameof(SpikeMarkerProbe));
            DontDestroyOnLoad(go);
            var probe = go.AddComponent<SpikeMarkerProbe>();
            int i = Array.IndexOf(args, Argument + "Ms");
            if (i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float ms))
                probe.m_ThresholdSeconds = ms / 1000f;
        }

        void Start()
        {
            m_Started = Time.realtimeSinceStartup;
            Attach();
        }

        // Markers register lazily (a script's Update marker appears with its first instance), so attach again on each
        // scene load and pick up the new ones.
        void OnEnable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        void OnDisable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
        void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Attach();

        readonly HashSet<string> m_Known = new HashSet<string>();

        void Attach()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            int added = 0;
            foreach (ProfilerRecorderHandle h in handles)
            {
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                string key = d.Category.Name + "/" + d.Name;
                if (!m_Known.Add(key)) continue;
                m_Recorders.Add(ProfilerRecorder.StartNew(d.Category, d.Name, 1));
                m_Names.Add(d.Name);
                added++;
            }
            Debug.Log($"[SpikeMarkers] recording {m_Recorders.Count} markers (+{added}), threshold {m_ThresholdSeconds * 1000f:F0} ms");
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt < m_ThresholdSeconds || Time.realtimeSinceStartup - m_Started < WarmupSeconds || m_Logged >= 200) return;
            m_Logged++;
            var top = new List<(long ns, int i)>(m_Recorders.Count);
            for (int i = 0; i < m_Recorders.Count; i++)
            {
                if (!m_Recorders[i].Valid) continue;
                long v = m_Recorders[i].LastValue;
                if (v > 500_000) top.Add((v, i));       // ≥ 0.5 ms
            }
            var sb = new StringBuilder();
            sb.Append($"[SpikeMarkers] frame={Time.frameCount - 1} dtMs={dt * 1000f:F1} t={Time.realtimeSinceStartup - m_Started:F2}s top:");
            foreach (var (ns, i) in top.OrderByDescending(p => p.ns).Take(Top))
                sb.Append($" {m_Names[i]}={ns / 1e6:F2}");
            Debug.Log(sb.ToString());
        }

        void OnDestroy()
        {
            foreach (ProfilerRecorder r in m_Recorders) r.Dispose();
            m_Recorders.Clear();
        }
    }
}
