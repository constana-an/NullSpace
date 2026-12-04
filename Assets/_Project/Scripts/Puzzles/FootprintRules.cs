using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §6.1 where a footprint trail is.</summary>
    public enum FootprintPhase
    {
        /// <summary>No prints in the snow.</summary>
        Empty,
        /// <summary>The player walked out of the start circle and is leaving prints.</summary>
        Recording,
        /// <summary>Complete: the last print is on the end plate; the bell replays it.</summary>
        Recorded,
        /// <summary>Incomplete (interrupted): the bell replays it up to its last print, which presses nothing.</summary>
        Broken,
        /// <summary>The bell was rung: the prints sink one by one.</summary>
        Replaying,
        /// <summary>A complete replay reached the plate: the ghost holds it down until Reset / Undo / load.</summary>
        Held,
    }

    /// <summary>Ch6 P2 §6.1 why a recording stopped short.</summary>
    public enum FootprintBreak
    {
        None,
        /// <summary>The feet touched ground outside the snow rectangle (a veranda, a box top, …).</summary>
        LeftSnow,
        /// <summary>The player left the trail's room (door, fall, respawn elsewhere).</summary>
        LeftRoom,
        /// <summary>The player walked back into the start circle.</summary>
        BackAtLantern,
        /// <summary>More than <see cref="FootprintRules.MaxPrints"/> prints.</summary>
        TooLong,
        /// <summary>Reset / Undo / load caught it mid-recording.</summary>
        Interrupted,
    }

    /// <summary>Ch6 P2 §6.1 what pulling the bell did.</summary>
    public enum FootprintRingResult
    {
        /// <summary>The replay started.</summary>
        Replaying,
        /// <summary>No prints to replay (a dull clank).</summary>
        NoTrail,
        /// <summary>A replay is already running.</summary>
        Busy,
        /// <summary>The plate is already held.</summary>
        Held,
        /// <summary>Still recording.</summary>
        Recording,
    }

    /// <summary>One print: path centre (room-local x / z), walking direction, foot, sunk by the replay.</summary>
    [Serializable]
    public struct FootprintPrint
    {
        public Vector2 Position;
        public Vector2 Forward;
        public bool Left;
        public bool Sunk;
    }

    /// <summary>
    /// Ch6 P2 §6 footprints in the snow, one trail (pure logic, no GameObjects; EditMode-tested). All positions are the
    /// trail room's local floor plane (x, z): the room never turns or scales (validation), so this is exact.
    /// <para>Recording: the trail starts when the grounded feet walk out of the start circle (radius
    /// <see cref="StartRadius"/> round the lantern) onto the snow, with a print right there; then a print every
    /// <see cref="Stride"/> m of path (arc length, interpolated, so the spacing does not depend on the frame rate) and one
    /// at every landing after a jump. Stepping on the end plate drops the last print and completes the trail; touching
    /// ground off the snow, leaving the room, walking back into the circle (with <see cref="StartHysteresis"/>) or more
    /// than <see cref="MaxPrints"/> prints breaks it (incomplete). A broken trail is re-recorded by walking out of the
    /// circle again; a complete one is kept (it can only be cleared by <see cref="Clear"/>).</para>
    /// <para>Replay (<see cref="Ring"/>): print i sinks at <see cref="RingDelay"/> + (path length to it) /
    /// <see cref="Speed"/> — constant pace, the recording's pauses are gone. A complete replay ends <see cref="FootprintPhase.Held"/>
    /// (the ghost holds the plate); an incomplete one ends <see cref="FootprintPhase.Broken"/> (all sunk, nothing pressed,
    /// can be rung again).</para>
    /// </summary>
    public sealed class FootprintRules
    {
        public const float Stride = 0.7f;
        /// <summary>Sideways offset of a print from the path centre (left −, right +).</summary>
        public const float SideOffset = 0.13f;
        /// <summary>Seconds from the bell to the first print sinking.</summary>
        public const float RingDelay = 0.6f;
        public const int MaxPrints = 200;
        /// <summary>Walking back in only counts this far inside the circle (no flicker at the edge).</summary>
        public const float StartHysteresis = 0.25f;
        /// <summary>The last print on the plate replaces the previous one when they would be closer than this.</summary>
        public const float MinEndGap = 0.25f;
        const float MinSampleMove = 1e-3f;

        readonly List<FootprintPrint> m_Prints = new List<FootprintPrint>();
        float[] m_Times = Array.Empty<float>();
        Vector2 m_LastSample;
        float m_SinceLast;
        bool m_Airborne;
        bool m_WasInStart;
        bool m_ReplayComplete;
        float m_ReplayTime;

        public FootprintRules(string id, Vector2 lantern, Rect snow, Rect plate, float speed, float startRadius = 1.5f,
            IReadOnlyList<Rect> ice = null)
        {
            Id = id;
            Lantern = lantern;
            Snow = snow;
            Ice = ice ?? Array.Empty<Rect>();
            Plate = plate;
            Speed = Mathf.Max(0.1f, speed);
            StartRadius = startRadius;
            m_WasInStart = true; // the player is assumed to start at the lantern; recording needs a walk out of it anyway
        }

        public string Id { get; }
        public Vector2 Lantern { get; }
        public Rect Snow { get; }
        /// <summary>Ice rectangles inside the snow: no prints there (Ch6 §6.1, ice is not snow).</summary>
        public IReadOnlyList<Rect> Ice { get; }
        public Rect Plate { get; }
        public float Speed { get; }
        public float StartRadius { get; }

        public FootprintPhase Phase { get; private set; } = FootprintPhase.Empty;
        public IReadOnlyList<FootprintPrint> Prints => m_Prints;
        public int SunkCount { get; private set; }
        public FootprintBreak LastBreak { get; private set; }
        /// <summary>The ghost holds the end plate.</summary>
        public bool Pressing => Phase == FootprintPhase.Held;
        /// <summary>Recording or replaying (not a settled moment: no checkpoint save, no stuck check).</summary>
        public bool Active => Phase == FootprintPhase.Recording || Phase == FootprintPhase.Replaying;
        /// <summary>The trail being replayed ends on the plate.</summary>
        public bool ReplayComplete => m_ReplayComplete;
        /// <summary>Seconds since the bell (while replaying).</summary>
        public float ReplayTime => m_ReplayTime;
        /// <summary>When print i sinks (seconds after the bell), for the current prints.</summary>
        public IReadOnlyList<float> Timeline => m_Times;

        public bool InStartCircle(Vector2 p) => (p - Lantern).sqrMagnitude <= StartRadius * StartRadius;
        public bool InSnow(Vector2 p)
        {
            if (!Snow.Contains(p)) return false;
            for (int i = 0; i < Ice.Count; i++)
                if (Ice[i].Contains(p)) return false;
            return true;
        }
        public bool OnPlate(Vector2 p) => Plate.Contains(p);

        // ---------------------------------------------------------------- recording

        /// <summary>A recording step: the feet in room-local x / z. Events go to <paramref name="events"/> (may be null).</summary>
        /// <param name="grounded">On the ground (any ground; the caller passes false while airborne).</param>
        /// <param name="onSnowLevel">The ground is the room floor (false: standing on a box / block top, which is not snow).</param>
        /// <param name="inRoom">The player is in the trail's room.</param>
        public void Sample(Vector2 feet, bool grounded, bool onSnowLevel, bool inRoom, List<FootprintEvent> events)
        {
            switch (Phase)
            {
                case FootprintPhase.Empty:
                case FootprintPhase.Broken:
                    if (!inRoom || !grounded) return;
                    bool inStart = InStartCircle(feet);
                    if (m_WasInStart && !inStart && onSnowLevel && InSnow(feet))
                        StartRecording(feet, events);
                    m_WasInStart = inStart;
                    return;
                case FootprintPhase.Recording:
                    Record(feet, grounded, onSnowLevel, inRoom, events);
                    return;
                default:
                    if (inRoom && grounded) m_WasInStart = InStartCircle(feet);
                    return;
            }
        }

        void StartRecording(Vector2 feet, List<FootprintEvent> events)
        {
            m_Prints.Clear();
            SunkCount = 0;
            m_Times = Array.Empty<float>();
            LastBreak = FootprintBreak.None;
            Phase = FootprintPhase.Recording;
            m_Airborne = false;
            m_SinceLast = 0f;
            m_LastSample = feet;
            Vector2 away = feet - Lantern;
            events?.Add(new FootprintEvent(FootprintEventKind.Started, -1));
            AddPrint(feet, away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up, events);
        }

        void Record(Vector2 feet, bool grounded, bool onSnowLevel, bool inRoom, List<FootprintEvent> events)
        {
            if (!inRoom) { Break(FootprintBreak.LeftRoom, events); return; }
            if (!grounded) { m_Airborne = true; return; }
            if (!onSnowLevel || !InSnow(feet)) { Break(FootprintBreak.LeftSnow, events); return; }
            if ((feet - Lantern).sqrMagnitude <= (StartRadius - StartHysteresis) * (StartRadius - StartHysteresis))
            {
                m_WasInStart = true;
                Break(FootprintBreak.BackAtLantern, events);
                return;
            }
            if (OnPlate(feet))
            {
                Vector2 dir = feet - LastPrintPosition;
                if (dir.sqrMagnitude < MinEndGap * MinEndGap && m_Prints.Count > 1)
                {
                    // too close to the previous print: move that one onto the plate instead of crowding two
                    FootprintPrint last = m_Prints[m_Prints.Count - 1];
                    Vector2 before = m_Prints[m_Prints.Count - 2].Position;
                    last.Position = feet;
                    if ((feet - before).sqrMagnitude > 1e-6f) last.Forward = (feet - before).normalized;
                    m_Prints[m_Prints.Count - 1] = last;
                }
                else
                    AddPrint(feet, dir.sqrMagnitude > 1e-6f ? dir.normalized : LastForward, events);
                Phase = FootprintPhase.Recorded;
                RebuildTimeline();
                events?.Add(new FootprintEvent(FootprintEventKind.Completed, m_Prints.Count - 1));
                return;
            }
            if (m_Airborne)
            {
                m_Airborne = false;
                Vector2 dir = feet - LastPrintPosition;
                AddPrint(feet, dir.sqrMagnitude > 1e-6f ? dir.normalized : LastForward, events); // landing print
                m_SinceLast = 0f;
                m_LastSample = feet;
            }
            else
            {
                Vector2 from = m_LastSample;
                float seg = Vector2.Distance(from, feet);
                if (seg < MinSampleMove) return;
                Vector2 dir = (feet - from) / seg;
                while (m_SinceLast + seg >= Stride)
                {
                    float t = Stride - m_SinceLast;
                    Vector2 p = from + dir * t;
                    AddPrint(p, dir, events);
                    if (Phase != FootprintPhase.Recording) return; // too long
                    from = p;
                    seg -= t;
                    m_SinceLast = 0f;
                }
                m_SinceLast += seg;
                m_LastSample = feet;
            }
            if (m_Prints.Count > MaxPrints) Break(FootprintBreak.TooLong, events);
        }

        Vector2 LastPrintPosition => m_Prints.Count > 0 ? m_Prints[m_Prints.Count - 1].Position : m_LastSample;

        Vector2 LastForward => m_Prints.Count > 0 ? m_Prints[m_Prints.Count - 1].Forward : Vector2.up;

        void AddPrint(Vector2 p, Vector2 forward, List<FootprintEvent> events)
        {
            if (m_Prints.Count >= MaxPrints) { Break(FootprintBreak.TooLong, events); return; }
            m_Prints.Add(new FootprintPrint { Position = p, Forward = forward, Left = m_Prints.Count % 2 == 0 });
            events?.Add(new FootprintEvent(FootprintEventKind.Printed, m_Prints.Count - 1));
        }

        void Break(FootprintBreak reason, List<FootprintEvent> events)
        {
            if (Phase != FootprintPhase.Recording) return;
            Phase = FootprintPhase.Broken;
            LastBreak = reason;
            RebuildTimeline();
            events?.Add(new FootprintEvent(FootprintEventKind.Broken, m_Prints.Count - 1, reason));
        }

        /// <summary>Stops a recording as incomplete (the caller saw a reason the sampler cannot: respawn, mode change).</summary>
        public void Interrupt(FootprintBreak reason, List<FootprintEvent> events = null) => Break(reason, events);

        // ---------------------------------------------------------------- replay

        /// <summary>The bell: starts the replay of a complete or incomplete trail, or says why not (nothing changes then).</summary>
        public FootprintRingResult Ring()
        {
            switch (Phase)
            {
                case FootprintPhase.Replaying: return FootprintRingResult.Busy;
                case FootprintPhase.Held: return FootprintRingResult.Held;
                case FootprintPhase.Recording: return FootprintRingResult.Recording;
                case FootprintPhase.Empty: return FootprintRingResult.NoTrail;
            }
            if (m_Prints.Count == 0) return FootprintRingResult.NoTrail;
            m_ReplayComplete = Phase == FootprintPhase.Recorded;
            Phase = FootprintPhase.Replaying;
            m_ReplayTime = 0f;
            SunkCount = 0;
            for (int i = 0; i < m_Prints.Count; i++) SetSunk(i, false);
            RebuildTimeline();
            return FootprintRingResult.Replaying;
        }

        /// <summary>What <see cref="Ring"/> would answer, without ringing.</summary>
        public FootprintRingResult WouldRing() => Phase switch
        {
            FootprintPhase.Replaying => FootprintRingResult.Busy,
            FootprintPhase.Held => FootprintRingResult.Held,
            FootprintPhase.Recording => FootprintRingResult.Recording,
            _ => m_Prints.Count > 0 && Phase != FootprintPhase.Empty ? FootprintRingResult.Replaying : FootprintRingResult.NoTrail,
        };

        /// <summary>Advances the replay. Newly sunk print indices go to <paramref name="sunk"/>; true when it just ended.</summary>
        public bool Tick(float dt, List<int> sunk)
        {
            if (Phase != FootprintPhase.Replaying || dt <= 0f) return false;
            m_ReplayTime += dt;
            while (SunkCount < m_Prints.Count && m_ReplayTime >= m_Times[SunkCount])
            {
                SetSunk(SunkCount, true);
                sunk?.Add(SunkCount);
                SunkCount++;
            }
            if (SunkCount < m_Prints.Count) return false;
            Phase = m_ReplayComplete ? FootprintPhase.Held : FootprintPhase.Broken;
            return true;
        }

        void SetSunk(int i, bool sunk)
        {
            FootprintPrint p = m_Prints[i];
            p.Sunk = sunk;
            m_Prints[i] = p;
        }

        void RebuildTimeline()
        {
            var positions = new Vector2[m_Prints.Count];
            for (int i = 0; i < positions.Length; i++) positions[i] = m_Prints[i].Position;
            m_Times = ReplayTimes(positions, Speed);
        }

        /// <summary>When each print sinks: <see cref="RingDelay"/> + path length from the first print / speed.</summary>
        public static float[] ReplayTimes(IReadOnlyList<Vector2> positions, float speed)
        {
            var times = new float[positions?.Count ?? 0];
            float s = 0f;
            for (int i = 0; i < times.Length; i++)
            {
                if (i > 0) s += Vector2.Distance(positions[i - 1], positions[i]);
                times[i] = RingDelay + s / Mathf.Max(0.1f, speed);
            }
            return times;
        }

        /// <summary>Seconds from the bell to the end of the replay (0 without prints).</summary>
        public float ReplayDuration => m_Times.Length > 0 ? m_Times[m_Times.Length - 1] : 0f;

        // ---------------------------------------------------------------- reset / undo / save

        /// <summary>Reset Puzzle / zone reset: no prints, plate free.</summary>
        public void Clear()
        {
            m_Prints.Clear();
            m_Times = Array.Empty<float>();
            SunkCount = 0;
            Phase = FootprintPhase.Empty;
            LastBreak = FootprintBreak.None;
            m_ReplayComplete = false;
            m_ReplayTime = 0f;
            m_Airborne = false;
            m_SinceLast = 0f;
            m_WasInStart = false;
        }

        /// <summary>A settled copy of the trail (§6.5): replaying → its outcome, recording → incomplete.</summary>
        public sealed class State
        {
            public FootprintPhase Phase;
            public List<FootprintPrint> Prints = new List<FootprintPrint>();
            public FootprintBreak LastBreak;
        }

        public State Snapshot()
        {
            var state = new State { Phase = Phase, LastBreak = LastBreak, Prints = new List<FootprintPrint>(m_Prints) };
            if (Phase == FootprintPhase.Replaying)
            {
                state.Phase = m_ReplayComplete ? FootprintPhase.Held : FootprintPhase.Broken;
                for (int i = 0; i < state.Prints.Count; i++) { FootprintPrint p = state.Prints[i]; p.Sunk = true; state.Prints[i] = p; }
            }
            else if (Phase == FootprintPhase.Recording)
            {
                state.Phase = FootprintPhase.Broken;
                state.LastBreak = FootprintBreak.Interrupted;
            }
            return state;
        }

        /// <summary>Back to a snapshot (null = cleared). A Held / Recorded state without prints becomes Empty.</summary>
        public void Restore(State state)
        {
            Clear();
            if (state == null) return;
            m_Prints.AddRange(state.Prints ?? new List<FootprintPrint>());
            Phase = state.Phase;
            LastBreak = state.LastBreak;
            if (Phase == FootprintPhase.Replaying) Phase = FootprintPhase.Held; // never stored, but be safe
            if (Phase == FootprintPhase.Recording) Phase = FootprintPhase.Broken;
            if (m_Prints.Count == 0) Phase = FootprintPhase.Empty;
            if (Phase == FootprintPhase.Held)
                for (int i = 0; i < m_Prints.Count; i++) SetSunk(i, true);
            SunkCount = 0;
            foreach (FootprintPrint p in m_Prints) if (p.Sunk) SunkCount++;
            RebuildTimeline();
        }

        /// <summary>
        /// Prints from saved path centres (checkpoint load): foot alternates from the left, forward = towards the next
        /// print (the last keeps its predecessor's direction).
        /// </summary>
        public static List<FootprintPrint> FromPositions(IReadOnlyList<Vector2> positions, bool sunk)
        {
            var prints = new List<FootprintPrint>(positions?.Count ?? 0);
            if (positions == null) return prints;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector2 d = i > 0 ? positions[i] - positions[i - 1] : positions.Count > 1 ? positions[1] - positions[0] : Vector2.up;
                prints.Add(new FootprintPrint
                {
                    Position = positions[i], Forward = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.up,
                    Left = i % 2 == 0, Sunk = sunk,
                });
            }
            return prints;
        }

        /// <summary>Where a print is drawn (room-local x / z): its path centre moved sideways by its foot.</summary>
        public static Vector2 DrawPosition(FootprintPrint print)
        {
            var right = new Vector2(print.Forward.y, -print.Forward.x);
            return print.Position + right * (print.Left ? -SideOffset : SideOffset);
        }
    }

    public enum FootprintEventKind { Started, Printed, Completed, Broken }

    public readonly struct FootprintEvent
    {
        public readonly FootprintEventKind Kind;
        public readonly int Index;
        public readonly FootprintBreak Reason;

        public FootprintEvent(FootprintEventKind kind, int index, FootprintBreak reason = FootprintBreak.None)
        {
            Kind = kind;
            Index = index;
            Reason = reason;
        }
    }
}
