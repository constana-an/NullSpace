using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.1 / §8.4 pure snow-counterweight state (no UnityEngine types): where snow falls right now
    /// (<see cref="FallingExits"/>, via <see cref="ConnectionFlow"/>), and per bucket a fill 0–1 that grows by
    /// <c>dt / fillSeconds</c> while snow falls out of one of its doors. Snow that stops falling stays in the bucket
    /// (unlike steam's melt progress, §8.1); a bucket at 1 is <b>full</b> (it sank: its platform goes up) until it is
    /// dumped (<see cref="Dump"/>), reset or restored.
    /// </summary>
    public sealed class SnowRules
    {
        const float FullEpsilon = 1e-5f;

        sealed class Bucket
        {
            public string Id;
            public HashSet<string> From;
            public float FillSeconds;
            public float Fill;
        }

        readonly HashSet<string> m_Sources = new HashSet<string>(StringComparer.Ordinal);
        readonly List<Bucket> m_Buckets = new List<Bucket>();
        readonly Dictionary<string, Bucket> m_ById = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        readonly HashSet<string> m_Falling = new HashSet<string>(StringComparer.Ordinal);

        public SnowRules(IEnumerable<string> sources, IEnumerable<(string id, IEnumerable<string> from, float fillSeconds)> buckets)
        {
            if (sources != null)
                foreach (string s in sources)
                    if (!string.IsNullOrEmpty(s)) m_Sources.Add(s);
            if (buckets == null) return;
            foreach ((string id, IEnumerable<string> from, float fillSeconds) in buckets)
            {
                if (string.IsNullOrEmpty(id)) throw new ArgumentException("Bucket id must be non-empty.", nameof(buckets));
                if (m_ById.ContainsKey(id)) throw new ArgumentException($"Duplicate bucket id '{id}'.", nameof(buckets));
                if (!(fillSeconds > 0f)) throw new ArgumentException($"Bucket '{id}' needs fillSeconds > 0.", nameof(buckets));
                var b = new Bucket { Id = id, From = new HashSet<string>(StringComparer.Ordinal), FillSeconds = fillSeconds };
                if (from != null) foreach (string f in from) if (!string.IsNullOrEmpty(f)) b.From.Add(f);
                m_Buckets.Add(b);
                m_ById.Add(id, b);
            }
        }

        public IReadOnlyCollection<string> Sources => m_Sources;
        /// <summary>Sockets snow falls out of right now (into their rooms).</summary>
        public IReadOnlyCollection<string> FallingExits => m_Falling;
        public IEnumerable<string> BucketIds { get { foreach (Bucket b in m_Buckets) yield return b.Id; } }

        /// <summary>
        /// Re-reads the links: <paramref name="openPartnerOf"/> (null = closed / unlinked) and <paramref name="falls"/>
        /// (source, exit) = the snow can fall that way (§8.2). Returns whether the falling set changed. Fill is untouched.
        /// </summary>
        public bool Refresh(Func<string, string> openPartnerOf, Func<string, string, bool> falls)
        {
            HashSet<string> next = ConnectionFlow.Exits(m_Sources, openPartnerOf, falls);
            bool changed = !m_Falling.SetEquals(next);
            m_Falling.Clear();
            foreach (string e in next) m_Falling.Add(e);
            return changed;
        }

        /// <summary>Snow falls into the bucket right now (out of one of its doors) and it is not full yet.</summary>
        public bool IsFed(string id)
        {
            if (!m_ById.TryGetValue(id ?? "", out Bucket b) || b.Fill >= 1f) return false;
            foreach (string f in b.From) if (m_Falling.Contains(f)) return true;
            return false;
        }

        /// <summary>Some snow falls out of a door listed by the bucket (full or not).</summary>
        public bool IsSnowing(string id)
        {
            if (!m_ById.TryGetValue(id ?? "", out Bucket b)) return false;
            foreach (string f in b.From) if (m_Falling.Contains(f)) return true;
            return false;
        }

        public float Fill(string id) => m_ById.TryGetValue(id ?? "", out Bucket b) ? b.Fill : 0f;
        public bool IsFull(string id) => m_ById.TryGetValue(id ?? "", out Bucket b) && b.Fill >= 1f;
        public float FillSeconds(string id) => m_ById.TryGetValue(id ?? "", out Bucket b) ? b.FillSeconds : 0f;

        /// <summary>Advances every fed bucket; returns the ids that reached the mark this tick.</summary>
        public List<string> Tick(float dt)
        {
            var full = new List<string>();
            if (!(dt > 0f)) return full;
            foreach (Bucket b in m_Buckets)
            {
                if (!IsFed(b.Id)) continue;
                b.Fill += dt / b.FillSeconds;
                if (b.Fill >= 1f - FullEpsilon)
                {
                    b.Fill = 1f;
                    full.Add(b.Id);
                }
            }
            return full;
        }

        /// <summary>The pull handle: the bucket is emptied. Returns whether it held any snow.</summary>
        public bool Dump(string id)
        {
            if (!m_ById.TryGetValue(id ?? "", out Bucket b) || b.Fill <= 0f) return false;
            b.Fill = 0f;
            return true;
        }

        /// <summary>Empties the buckets matching <paramref name="filter"/> (null = all; Reset, zone reset).</summary>
        public void Empty(Func<string, bool> filter = null)
        {
            foreach (Bucket b in m_Buckets)
                if (filter == null || filter(b.Id)) b.Fill = 0f;
        }

        public State Snapshot()
        {
            var fill = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (Bucket b in m_Buckets) fill[b.Id] = b.Fill;
            return new State(fill);
        }

        /// <summary>Exactly the fills of <paramref name="state"/> (buckets missing from it are empty; values clamped to 0–1).</summary>
        public void Restore(State state)
        {
            foreach (Bucket b in m_Buckets)
            {
                float f = state != null && state.Fill.TryGetValue(b.Id, out float v) ? v : 0f;
                b.Fill = float.IsNaN(f) ? 0f : f < 0f ? 0f : f > 1f ? 1f : f;
            }
        }

        public sealed class State
        {
            public readonly Dictionary<string, float> Fill;
            public State(Dictionary<string, float> fill) =>
                Fill = fill != null ? new Dictionary<string, float>(fill, StringComparer.Ordinal) : new Dictionary<string, float>(StringComparer.Ordinal);
        }
    }
}
