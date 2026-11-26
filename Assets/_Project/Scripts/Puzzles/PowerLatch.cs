using System;
using System.Collections.Generic;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5_Night_Amendment §4.4 (ch5_model.settle): a <c>latch: true</c> source that has been active once keeps
    /// outputting power until a full restart (<see cref="Clear"/>). Sources not listed as latchable pass straight through.
    /// Pure state; <see cref="LatchingPowerSource"/> applies it to an <see cref="IPowerSource"/>.
    /// </summary>
    public sealed class PowerLatch
    {
        readonly HashSet<string> m_Latchable;
        readonly HashSet<string> m_Latched = new HashSet<string>(StringComparer.Ordinal);

        public PowerLatch(IEnumerable<string> latchableIds) =>
            m_Latchable = new HashSet<string>(latchableIds ?? Array.Empty<string>(), StringComparer.Ordinal);

        public bool IsLatchable(string id) => id != null && m_Latchable.Contains(id);
        public bool IsLatched(string id) => id != null && m_Latched.Contains(id);
        public int LatchedCount => m_Latched.Count;

        /// <summary>Records a source's own state; true when this latches it (a latchable source active for the first time).</summary>
        public bool Observe(string id, bool active) => active && IsLatchable(id) && m_Latched.Add(id);

        /// <summary>What the source outputs: its own state, or power once latched.</summary>
        public bool Output(string id, bool active) => active || IsLatched(id);

        /// <summary>§1.4 full restart.</summary>
        public void Clear() => m_Latched.Clear();

        /// <summary>Snapshot load: exactly these (latchable) sources latched; unknown ids are ignored.</summary>
        public void Restore(IEnumerable<string> ids)
        {
            m_Latched.Clear();
            if (ids != null) foreach (string id in ids) if (IsLatchable(id)) m_Latched.Add(id);
        }

        /// <summary>The latched ids, sorted.</summary>
        public List<string> Sorted()
        {
            var ids = new List<string>(m_Latched);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }
    }

    /// <summary>
    /// An <see cref="IPowerSource"/> seen through a <see cref="PowerLatch"/>: same id and targets; active while the inner
    /// source is active or latched; <see cref="ActiveChanged"/> only when that output changes. The inner source is not
    /// changed (its own <see cref="IPowerSource.IsActive"/> still reports its sensor / plate state).
    /// </summary>
    public sealed class LatchingPowerSource : IPowerSource, IDisposable
    {
        readonly IPowerSource m_Inner;
        readonly PowerLatch m_Latch;
        bool m_Output;

        public LatchingPowerSource(IPowerSource inner, PowerLatch latch)
        {
            m_Inner = inner ?? throw new ArgumentNullException(nameof(inner));
            m_Latch = latch ?? throw new ArgumentNullException(nameof(latch));
            m_Latch.Observe(inner.Id, inner.IsActive);
            m_Output = m_Latch.Output(inner.Id, inner.IsActive);
            m_Inner.ActiveChanged += OnInnerChanged;
        }

        public IPowerSource Inner => m_Inner;
        public string Id => m_Inner.Id;
        public IReadOnlyList<string> Powers => m_Inner.Powers;
        public bool IsActive => m_Output;
        public event Action<IPowerSource, bool> ActiveChanged;

        /// <summary>Re-reads the inner source and the latch (after <see cref="PowerLatch.Clear"/> / Restore); raises on change.</summary>
        public void Refresh()
        {
            m_Latch.Observe(m_Inner.Id, m_Inner.IsActive);
            bool output = m_Latch.Output(m_Inner.Id, m_Inner.IsActive);
            if (output == m_Output) return;
            m_Output = output;
            ActiveChanged?.Invoke(this, output);
        }

        void OnInnerChanged(IPowerSource _, bool __) => Refresh();

        public void Dispose() => m_Inner.ActiveChanged -= OnInnerChanged;
    }
}
