using System;
using System.Collections.Generic;
using NullSpace.Rooms;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §9.1 / §9.5 pure water state (no scene access). A valve owns one body of water shared by two pools:
    /// <c>progress</c> 0 = all in its first pool, 1 = all in its second, moving at constant speed (1 / seconds) toward the
    /// target. Turning it while the water moves is refused; while the transfer <b>waits</b> (something stands where the
    /// water would rise) turning sends it back, so nothing left in a pool can jam the valve for good. Pools without a
    /// valve are always full. A pool is <b>calm</b> (a mirror) once it is full, at rest and without a running inlet for
    /// <see cref="CalmSeconds"/>.
    /// </summary>
    public sealed class WaterRules
    {
        /// <summary>Still time (s) before the ripples have died down.</summary>
        public const float CalmSeconds = 1.5f;

        sealed class Pool
        {
            public string Id;
            public float FullLevel;
            public Valve Valve;
            public bool Second;
            public float Still;
        }

        sealed class Valve
        {
            public string Id;
            public Pool[] Pools;
            public float Seconds;
            public int Initial, Target, Authored;
            public float Progress;
            public string BlockedBy;
            public float BlockedDepth;
            public bool Moving => Progress != Target;
        }

        sealed class Inlet
        {
            public string Id;
            public Pool Pool;
            public bool Initial, Open, Authored;
        }

        /// <summary>What <see cref="Turn"/> did.</summary>
        public enum TurnResult { Unknown, Refused, Turned }

        /// <summary>An immutable copy of everything a restore needs (real progress, so nobody is drowned by a snap).</summary>
        public sealed class State
        {
            /// <summary>valve id → (the pool the water is in or heads for, progress 0–1 toward the second pool).</summary>
            public readonly Dictionary<string, (string full, float progress)> Valves =
                new Dictionary<string, (string, float)>(StringComparer.Ordinal);
            public readonly Dictionary<string, bool> Inlets = new Dictionary<string, bool>(StringComparer.Ordinal);
        }

        readonly List<Pool> m_Pools = new List<Pool>();
        readonly List<Valve> m_Valves = new List<Valve>();
        readonly List<Inlet> m_Inlets = new List<Inlet>();

        public WaterRules(IEnumerable<PoolLayout> pools, IEnumerable<PoolValveLayout> valves, IEnumerable<PoolInletLayout> inlets)
        {
            foreach (PoolLayout p in pools ?? Array.Empty<PoolLayout>())
                m_Pools.Add(new Pool { Id = p.id, FullLevel = p.fullLevel });
            foreach (PoolValveLayout v in valves ?? Array.Empty<PoolValveLayout>())
            {
                Pool first = FindPool(v.pools[0]), second = FindPool(v.pools[1]);
                if (first == null || second == null) throw new ArgumentException($"Valve '{v.id}' names an unknown pool.", nameof(valves));
                if (!(v.seconds > 0f)) throw new ArgumentException($"Valve '{v.id}' needs seconds > 0.", nameof(valves));
                int initial = v.full == second.Id ? 1 : 0;
                var valve = new Valve { Id = v.id, Pools = new[] { first, second }, Seconds = v.seconds, Initial = initial, Target = initial, Progress = initial, Authored = initial };
                first.Valve = second.Valve = valve;
                second.Second = true;
                m_Valves.Add(valve);
            }
            foreach (PoolInletLayout n in inlets ?? Array.Empty<PoolInletLayout>())
            {
                Pool pool = FindPool(n.pool);
                if (pool == null) throw new ArgumentException($"Inlet '{n.id}' names an unknown pool.", nameof(inlets));
                m_Inlets.Add(new Inlet { Id = n.id, Pool = pool, Initial = n.open, Open = n.open, Authored = n.open });
            }
            SettleSurfaces();
        }

        Pool FindPool(string id) => m_Pools.Find(p => p.Id == id);
        Valve FindValve(string id) => m_Valves.Find(v => v.Id == id);
        Inlet FindInlet(string id) => m_Inlets.Find(n => n.Id == id);

        /// <summary>A hatch on the bottom is under water at this depth.</summary>
        public static bool Submerges(float depth) => depth > LevelLayout.SubmergedDepth;
        /// <summary>Water this deep is solid to the player and boxes.</summary>
        public static bool IsDeep(float depth) => depth > LevelLayout.DeepWaterDepth;

        /// <summary>Water depth of a pool (m; 0 for an unknown id).</summary>
        public float Level(string poolId)
        {
            Pool pool = FindPool(poolId);
            return pool == null ? 0f : Level(pool);
        }

        static float Level(Pool pool)
        {
            if (pool.Valve == null) return pool.FullLevel;
            return pool.FullLevel * (pool.Second ? pool.Valve.Progress : 1f - pool.Valve.Progress);
        }

        /// <summary>The pool is full and its water is at rest.</summary>
        public bool IsFull(string poolId) => IsFull(FindPool(poolId));

        static bool IsFull(Pool pool) => pool != null && (pool.Valve == null
            || (!pool.Valve.Moving && pool.Valve.Pools[pool.Valve.Target] == pool));

        /// <summary>The water is in this pool or on its way there (its floats head for stop 1). Always true without a valve.</summary>
        public bool IsFilling(string poolId)
        {
            Pool pool = FindPool(poolId);
            return pool != null && (pool.Valve == null || pool.Valve.Pools[pool.Valve.Target] == pool);
        }

        /// <summary>Ch6 phase 2: no water moves into or out of this pool (no valve, or its valve is at rest).</summary>
        public bool IsSettled(string poolId)
        {
            Pool pool = FindPool(poolId);
            return pool != null && (pool.Valve == null || !pool.Valve.Moving);
        }

        /// <summary>An inlet pours into this pool.</summary>
        public bool IsFed(string poolId) => m_Inlets.Exists(n => n.Open && n.Pool.Id == poolId);

        /// <summary>Full, and still long enough: the surface is a mirror.</summary>
        public bool IsCalm(string poolId)
        {
            Pool pool = FindPool(poolId);
            return IsFull(pool) && !IsFed(poolId) && pool.Still >= CalmSeconds;
        }

        public bool IsMoving(string valveId) => FindValve(valveId)?.Moving ?? false;
        public bool AnyMoving => m_Valves.Exists(v => v.Moving);
        /// <summary>What the transfer waits for (null = it does not wait).</summary>
        public string BlockedBy(string valveId) => FindValve(valveId)?.BlockedBy;
        /// <summary>The pool the valve's water is in, or heads for.</summary>
        public string FullPool(string valveId)
        {
            Valve valve = FindValve(valveId);
            return valve?.Pools[valve.Target].Id;
        }
        public float Progress(string valveId) => FindValve(valveId)?.Progress ?? 0f;
        public bool IsOpen(string inletId) => FindInlet(inletId)?.Open ?? false;

        /// <summary>The valve would turn now (at rest, or its transfer waits).</summary>
        public bool CanTurn(string valveId)
        {
            Valve valve = FindValve(valveId);
            return valve != null && (!valve.Moving || valve.BlockedBy != null);
        }

        /// <summary>Sends the water to the other pool; refused while it moves.</summary>
        public TurnResult Turn(string valveId)
        {
            Valve valve = FindValve(valveId);
            if (valve == null) return TurnResult.Unknown;
            if (!CanTurn(valveId)) return TurnResult.Refused;
            valve.Target = 1 - valve.Target;
            valve.BlockedBy = null;
            return TurnResult.Turned;
        }

        /// <summary>Opens / closes an inlet. Returns false for an unknown id.</summary>
        public bool Toggle(string inletId)
        {
            Inlet inlet = FindInlet(inletId);
            if (inlet == null) return false;
            inlet.Open = !inlet.Open;
            return true;
        }

        /// <summary>
        /// One step. <paramref name="blocked"/> (pool that rises, its next depth) returns what stands in the way, or null;
        /// then the whole transfer waits (both levels hold) and tries again next step. Returns the valves whose water arrived.
        /// </summary>
        public List<string> Tick(float dt, Func<string, float, string> blocked = null)
        {
            var arrived = new List<string>();
            if (!(dt > 0f)) return arrived;
            foreach (Valve valve in m_Valves)
            {
                if (!valve.Moving) continue;
                float step = dt / valve.Seconds;
                float gap = valve.Target - valve.Progress;
                float next = Math.Abs(gap) <= step ? valve.Target : valve.Progress + Math.Sign(gap) * step;
                Pool rising = valve.Pools[valve.Target];
                float depth = rising.FullLevel * (rising.Second ? next : 1f - next);
                // A shorter frame must not clear a contact just because its proposed rise is smaller.
                // Recheck that contact, but advance by this frame's step only when clear.
                float probe = valve.BlockedBy == null ? depth : Math.Max(depth, valve.BlockedDepth);
                string obstacle = blocked?.Invoke(rising.Id, probe);
                if (obstacle != null && valve.BlockedBy == null) valve.BlockedDepth = depth;
                valve.BlockedBy = obstacle;
                if (valve.BlockedBy != null) continue;
                valve.Progress = next;
                if (!valve.Moving) arrived.Add(valve.Id);
            }
            foreach (Pool pool in m_Pools)
                pool.Still = IsFull(pool) && !IsFed(pool.Id) && !arrived.Contains(pool.Valve?.Id)
                    ? Math.Min(CalmSeconds, pool.Still + dt) : 0f;
            return arrived;
        }

        /// <summary>After a reset / restore the surfaces are as still as they will get (no waiting for ripples).</summary>
        void SettleSurfaces()
        {
            foreach (Pool pool in m_Pools) pool.Still = IsFull(pool) && !IsFed(pool.Id) ? CalmSeconds : 0f;
        }

        /// <summary>Level start for the ids the filters accept (null = all).</summary>
        /// <summary>
        /// Ch6 phase 2 §1.3.1: the state Reset returns to for this act: valve <paramref name="valveId"/> starts with
        /// <paramref name="fullPool"/> full (null = as authored). Takes effect at the next <see cref="Reset"/>.
        /// </summary>
        public bool SetInitialFull(string valveId, string fullPool)
        {
            Valve valve = FindValve(valveId);
            if (valve == null) return false;
            valve.Initial = fullPool == null ? valve.Authored : fullPool == valve.Pools[1].Id ? 1 : 0;
            return true;
        }

        /// <summary>Ch6 phase 2 §1.3.1: inlet <paramref name="inletId"/> starts open / closed (null = as authored).</summary>
        public bool SetInitialOpen(string inletId, bool? open)
        {
            Inlet inlet = FindInlet(inletId);
            if (inlet == null) return false;
            inlet.Initial = open ?? inlet.Authored;
            return true;
        }

        public void Reset(Func<string, bool> valveFilter = null, Func<string, bool> inletFilter = null)
        {
            foreach (Valve valve in m_Valves)
            {
                if (valveFilter != null && !valveFilter(valve.Id)) continue;
                valve.Target = valve.Initial;
                valve.Progress = valve.Initial;
                valve.BlockedBy = null;
            }
            foreach (Inlet inlet in m_Inlets)
                if (inletFilter == null || inletFilter(inlet.Id)) inlet.Open = inlet.Initial;
            SettleSurfaces();
        }

        public State Snapshot()
        {
            var state = new State();
            foreach (Valve valve in m_Valves) state.Valves[valve.Id] = (valve.Pools[valve.Target].Id, valve.Progress);
            foreach (Inlet inlet in m_Inlets) state.Inlets[inlet.Id] = inlet.Open;
            return state;
        }

        /// <summary>Exactly this state (ids it does not list, or null = level start). An unfinished transfer goes on.</summary>
        public void Restore(State state)
        {
            Reset();
            if (state == null) return;
            foreach (Valve valve in m_Valves)
                if (state.Valves.TryGetValue(valve.Id, out (string full, float progress) saved))
                {
                    if (saved.full == valve.Pools[0].Id) valve.Target = 0;
                    else if (saved.full == valve.Pools[1].Id) valve.Target = 1;
                    else continue;
                    valve.Progress = Math.Max(0f, Math.Min(1f, saved.progress));
                }
            foreach (Inlet inlet in m_Inlets)
                if (state.Inlets.TryGetValue(inlet.Id, out bool open)) inlet.Open = open;
            SettleSurfaces();
        }
    }
}
