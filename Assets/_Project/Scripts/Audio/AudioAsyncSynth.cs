using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Audio
{
    // One pure PCM calculation during an already committed scene load. The job has
    // no scene objects, audio sources or Unity callbacks. Main-thread owners still
    // create and destroy their own clips, including on a direct level load.
    internal sealed class HandoffPcm<T>
    {
        Task<T> m_Pending;

        public void Begin(AsyncOperation load, Func<T> synthesize)
        {
            var job = Task.Run(synthesize);
            m_Pending = job;
            load.completed += _ =>
            {
                if (m_Pending == job) m_Pending = null; // no receiver, or a cache hit
                if (job.IsFaulted) Debug.LogException(job.Exception);
            };
        }

        public T Take(string name, Func<T> synthesize)
        {
            var job = m_Pending;
            if (job == null) return synthesize();
            m_Pending = null;
            bool ready = job.IsCompleted;
            double start = Time.realtimeSinceStartupAsDouble;
            // A very short load can beat the worker. Finish the same calculation
            // once, before any sounds can play, never on a later gameplay frame.
            T data;
            try { data = job.GetAwaiter().GetResult(); }
            catch (Exception) when (job.IsFaulted) { return synthesize(); }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-frametimes") >= 0)
                Debug.Log($"[HandoffAudio] {name} ready={ready} waitMs={(Time.realtimeSinceStartupAsDouble - start) * 1000:F2}");
            return data;
        }
    }

    /// <summary>
    /// Background PCM pre-synthesis pool for long stereo music beds and atmospheric loops.
    /// Heavy floating-point synthesis runs off the main thread in <see cref="Task"/>;
    /// at most one completed clip per frame calls <see cref="AudioClip.Create"/> / <c>SetData</c>
    /// on the main thread (&lt; 2 ms), eliminating zone/act switch frame hitches.
    /// </summary>
    internal sealed class AsyncClipPool<TKey>
    {
        readonly struct PendingJob
        {
            public readonly TKey Key;
            public readonly string Name;
            public readonly int Channels;
            public readonly int SampleRate;
            public readonly Task<float[]> Task;

            public PendingJob(TKey key, string name, int channels, int sampleRate, Task<float[]> task)
            {
                Key = key;
                Name = name;
                Channels = channels;
                SampleRate = sampleRate;
                Task = task;
            }
        }

        readonly Dictionary<TKey, AudioClip> m_Ready = new Dictionary<TKey, AudioClip>();
        readonly List<PendingJob> m_Pending = new List<PendingJob>();
        readonly IEqualityComparer<TKey> m_Comparer;
        bool m_Disposed;

        public AsyncClipPool(IEqualityComparer<TKey> comparer = null)
        {
            m_Comparer = comparer ?? EqualityComparer<TKey>.Default;
            m_Ready = new Dictionary<TKey, AudioClip>(m_Comparer);
        }

        public bool HasReady(TKey key) =>
            m_Ready.TryGetValue(key, out AudioClip clip) && clip != null;

        public void Enqueue(TKey key, string name, int channels, int sampleRate, Func<float[]> buildData)
        {
            if (m_Disposed || buildData == null) return;
            if (HasReady(key)) return;
            for (int i = 0; i < m_Pending.Count; i++)
                if (m_Comparer.Equals(m_Pending[i].Key, key)) return;
            m_Pending.Add(new PendingJob(key, name, channels, sampleRate, Task.Run(buildData)));
        }

        /// <summary>Uploads at most one completed background PCM buffer onto the main thread per frame.</summary>
        public bool PumpOne()
        {
            if (m_Disposed || m_Pending.Count == 0) return false;
            for (int i = 0; i < m_Pending.Count; i++)
            {
                PendingJob job = m_Pending[i];
                if (!job.Task.IsCompleted) continue;
                m_Pending.RemoveAt(i);
                FinishJob(job);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Non-blocking in real gameplay (<paramref name="waitIfPending"/> = false) so zone/act switches never stall
        /// the main thread; in fixed-step test runs where game time runs faster than wall clock, awaits the worker task.
        /// </summary>
        public bool TryGetReadyOrCompleted(TKey key, out AudioClip clip, bool waitIfPending = false)
        {
            if (m_Ready.TryGetValue(key, out clip) && clip != null) return true;
            for (int i = 0; i < m_Pending.Count; i++)
            {
                if (!m_Comparer.Equals(m_Pending[i].Key, key)) continue;
                PendingJob job = m_Pending[i];
                if (!job.Task.IsCompleted && !waitIfPending) { clip = null; return false; }
                m_Pending.RemoveAt(i);
                clip = FinishJob(job);
                return clip != null;
            }
            clip = null;
            return false;
        }

        public AudioClip GetOrBuild(TKey key, string name, int channels, int sampleRate, Func<float[]> buildData)
        {
            if (m_Ready.TryGetValue(key, out AudioClip existing) && existing != null)
                return existing;

            for (int i = 0; i < m_Pending.Count; i++)
            {
                if (!m_Comparer.Equals(m_Pending[i].Key, key)) continue;
                PendingJob job = m_Pending[i];
                m_Pending.RemoveAt(i);
                AudioClip uploaded = FinishJob(job);
                if (uploaded != null) return uploaded;
                break;
            }

            if (buildData == null) return null;
            float[] data = buildData();
            AudioClip clip = BuildClip(name, channels, sampleRate, data);
            if (!m_Disposed && clip != null) m_Ready[key] = clip;
            return clip;
        }

        public void DisposeAll()
        {
            m_Disposed = true;
            m_Pending.Clear();
            foreach (AudioClip c in m_Ready.Values)
                if (c != null) Object.Destroy(c);
            m_Ready.Clear();
        }

        AudioClip FinishJob(PendingJob job)
        {
            if (m_Disposed || job.Task.IsFaulted) return null;
            float[] data = job.Task.Result;
            if (data == null) return null;
            long t0 = Debug.isDebugBuild ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            AudioClip clip = BuildClip(job.Name, job.Channels, job.SampleRate, data);
            if (Debug.isDebugBuild)
            {
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Debug.Log($"[AudioPerf] upload {job.Name} ms={ms:F2}");
            }
            if (clip != null) m_Ready[job.Key] = clip;
            return clip;
        }

        internal static AudioClip BuildClip(string name, int channels, int sampleRate, float[] data)
        {
            if (data == null || data.Length == 0 || channels <= 0) return null;
            var clip = AudioClip.Create(name, data.Length / channels, channels, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        internal static void NormalizePeak(float[] data, float targetPeak)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float a = data[i] < 0f ? -data[i] : data[i];
                if (a > peak) peak = a;
            }
            float norm = peak > 0f ? targetPeak / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= norm;
        }
    }
}
