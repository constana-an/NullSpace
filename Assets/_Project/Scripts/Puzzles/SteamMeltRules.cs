using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.1 / §1.4 pure steam-melting state machine (no UnityEngine types): tracks which sockets emit steam right
    /// now (<see cref="FlowingExits"/>), accumulates continuous melt time per ice block, clears progress on
    /// interruption, and keeps melting monotone until <see cref="SetMelted"/>, <see cref="Refreeze"/> or
    /// <see cref="Restore"/>.
    /// </summary>
    public sealed class SteamMeltRules
    {
        public const float MinMeltSeconds = 0.25f, MaxMeltSeconds = 5f;

        const float MeltEpsilon = 1e-5f;

        readonly HashSet<string> m_SteamSockets = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> m_IceIds = new List<string>();
        readonly Dictionary<string, HashSet<string>> m_MeltFrom = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        readonly HashSet<string> m_FlowingExits = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> m_Melted = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, float> m_Progress = new Dictionary<string, float>(StringComparer.Ordinal);

        public SteamMeltRules(IEnumerable<string> steamSockets, IEnumerable<(string id, IEnumerable<string> meltFrom)> ice,
            float meltSeconds)
        {
            MeltSeconds = Clamp(meltSeconds, MinMeltSeconds, MaxMeltSeconds);
            if (steamSockets != null)
                foreach (string socket in steamSockets)
                    if (!string.IsNullOrEmpty(socket))
                        m_SteamSockets.Add(socket);

            if (ice != null)
            {
                foreach ((string id, IEnumerable<string> meltFrom) in ice)
                {
                    if (string.IsNullOrEmpty(id))
                        throw new ArgumentException("Ice id must be non-empty.", nameof(ice));
                    if (m_MeltFrom.ContainsKey(id))
                        throw new ArgumentException($"Duplicate ice id '{id}'.", nameof(ice));

                    m_IceIds.Add(id);
                    var sources = new HashSet<string>(StringComparer.Ordinal);
                    if (meltFrom != null)
                        foreach (string socket in meltFrom)
                            if (!string.IsNullOrEmpty(socket))
                                sources.Add(socket);
                    m_MeltFrom.Add(id, sources);
                }
            }
        }

        public float MeltSeconds { get; }
        public IReadOnlyCollection<string> SteamSockets => m_SteamSockets;
        public IReadOnlyList<string> IceIds => m_IceIds;
        public IReadOnlyCollection<string> FlowingExits => m_FlowingExits;
        public IReadOnlyCollection<string> Melted => m_Melted;
        /// <summary>The exits whose steam melts this block (read-only; the art line draws where the steam goes).</summary>
        public IReadOnlyCollection<string> MeltSources(string iceId) =>
            iceId != null && m_MeltFrom.TryGetValue(iceId, out HashSet<string> sources) ? sources : (IReadOnlyCollection<string>)Array.Empty<string>();

        public bool Refresh(Func<string, string> openPartnerOf)
        {
            // Ch6 P2 §8.2: the shared one-hop flow; steam admits every open link.
            HashSet<string> next = ConnectionFlow.Exits(m_SteamSockets, openPartnerOf);

            bool changed = !m_FlowingExits.SetEquals(next);
            m_FlowingExits.Clear();
            foreach (string exit in next) m_FlowingExits.Add(exit);

            // Contract §1.1: any interruption of steam clears unmelted progress.
            foreach (string id in m_IceIds)
                if (!m_Melted.Contains(id) && !IsSteamed(id))
                    m_Progress.Remove(id);

            return changed;
        }

        public bool IsSteamed(string iceId)
        {
            if (iceId == null || m_Melted.Contains(iceId) || !m_MeltFrom.TryGetValue(iceId, out HashSet<string> sources))
                return false;
            foreach (string socket in sources)
                if (m_FlowingExits.Contains(socket)) return true;
            return false;
        }

        public bool IsMelted(string iceId) => iceId != null && m_Melted.Contains(iceId);

        public float Progress(string iceId) =>
            iceId != null && !m_Melted.Contains(iceId) && m_Progress.TryGetValue(iceId, out float seconds) ? seconds : 0f;

        public float Progress01(string iceId)
        {
            if (IsMelted(iceId)) return 1f;
            float ratio = Progress(iceId) / MeltSeconds;
            return ratio <= 0f ? 0f : ratio >= 1f ? 1f : ratio;
        }

        public List<string> Tick(float dt)
        {
            var meltedNow = new List<string>();
            if (dt <= 0f || float.IsNaN(dt)) return meltedNow;

            foreach (string id in m_IceIds)
            {
                if (!IsSteamed(id)) continue;
                float next = Progress(id) + dt;
                if (next >= MeltSeconds - MeltEpsilon)
                {
                    m_Melted.Add(id);
                    m_Progress.Remove(id);
                    meltedNow.Add(id);
                }
                else
                {
                    m_Progress[id] = next;
                }
            }
            return meltedNow;
        }

        public void SetMelted(IEnumerable<string> melted)
        {
            m_Melted.Clear();
            m_Progress.Clear();
            if (melted == null) return;
            foreach (string id in melted)
                if (id != null && m_MeltFrom.ContainsKey(id))
                    m_Melted.Add(id);
        }

        public List<string> Refreeze(Func<string, bool> filter = null)
        {
            var refrozen = new List<string>();
            foreach (string id in m_IceIds)
            {
                if (filter != null && !filter(id)) continue;
                m_Progress.Remove(id);
                if (m_Melted.Remove(id))
                    refrozen.Add(id);
            }
            return refrozen;
        }

        public State Snapshot()
        {
            var progress = new Dictionary<string, float>(m_IceIds.Count, StringComparer.Ordinal);
            foreach (string id in m_IceIds)
                progress[id] = Progress(id);
            return new State(m_Melted, progress);
        }

        public void Restore(State state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            m_Melted.Clear();
            m_Progress.Clear();
            if (state.Melted != null)
                foreach (string id in state.Melted)
                    if (id != null && m_MeltFrom.ContainsKey(id))
                        m_Melted.Add(id);

            if (state.Progress != null)
                foreach (KeyValuePair<string, float> kv in state.Progress)
                    if (kv.Key != null && m_MeltFrom.ContainsKey(kv.Key) && !m_Melted.Contains(kv.Key) && kv.Value > 0f)
                        m_Progress[kv.Key] = kv.Value;
        }

        public sealed class State
        {
            public readonly HashSet<string> Melted;
            public readonly Dictionary<string, float> Progress;

            public State(HashSet<string> melted, Dictionary<string, float> progress)
            {
                Melted = melted != null
                    ? new HashSet<string>(melted, StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);
                Progress = progress != null
                    ? new Dictionary<string, float>(progress, StringComparer.Ordinal)
                    : new Dictionary<string, float>(StringComparer.Ordinal);
            }
        }

        static float Clamp(float value, float min, float max) =>
            float.IsNaN(value) ? min : value < min ? min : value > max ? max : value;
    }
}
