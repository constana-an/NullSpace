using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 5 night line (Ch5_Night_Amendment §6, Level_C5_Night_v0.1 §3): runs only with <c>-autoplay -night</c>
    /// (<see cref="AutoplaySession.NightArgument"/>), never in the default chain. Driven through the player's own
    /// components like <see cref="LevelC5MonumentAutoplay"/>, whose segments it reuses.
    /// <para>Segments (<see cref="NightSegments"/>):</para>
    /// <list type="bullet">
    /// <item><c>Day</c>: the day line S → HW → W → HE → E → HD → D exactly as the day run plays it. D ends in the hall
    /// through the crypt door with all three locks latched, so the hall is night (§10 rule C): the "day line done,
    /// standing in the hall at night" start state, reached by play.</item>
    /// <item><c>ND</c>: M_H to −114 lights the moon well; down the crypt, M_D to 213.75 lays the moon strip through the
    /// slit, over it to Star_D at M_D's foot, back over and up the well into the hall (still night: the crypt door).</item>
    /// <item><c>NW</c> / <c>NE</c>: to the wing at night over its painted bridge (F_HW_N / F_HE_N), the night task (W: W3 flipped to 180° lights Moon_W3 = Star_W; E: E4 ×2 eclipses Moon_E1 = Star_E, back
    /// to ×1), home through the wing door: still night (c5-p0 P0-1, user 2026-11-30: the wing doors keep the time), back
    /// over the wing's night bridge to the island and the south platform.</item>
    /// <item><c>NH</c>: Star_H — M_H to −114, over the NW shadow onto H1_LandingNW and back.</item>
    /// <item><c>NN</c>: M_H to 56, over S_HN_N to the north platform, into N1.</item>
    /// <item><c>NS</c>: out the south door into the entrance (still night), through S4 / S3 / S2 into the yard, F_S3 from
    /// just inside S1's north door, up the ramp onto S1_MoonLedge (Star_S), back to the hall (= day), crypt dip = night.</item>
    /// <item><c>N</c>, <c>NEnd</c>: TODO — zone N and the night ending are still being designed (P3); log only.</item>
    /// </list>
    /// <para>Robots: <see cref="LevelC5MonumentAutoplay.StartAt"/> = "ND" / "NW" / "NE" starts there instead of the day
    /// line (also "NH", "NN"). The caller must have latched the three locks (a robot restores them as a checkpoint load would); the run
    /// then gets the night by play: from the top of the crypt well through the crypt door into the hall.</para>
    /// </summary>
    public class LevelC5NightAutoplay : LevelC5MonumentAutoplay
    {
        public override float TimeoutSeconds => 3600f;

        public static readonly string[] NightSegments = { "Day", "ND", "NH", "NW", "NE", "NS", "NN", "N", "NEnd" };
        public static readonly string[] Locks = { "Sensor_W4", "Plate_E5", "D3_Sensor" };

        /// <summary>Robot start "NW": first play the day's W segment from cp_w (by day), so W is in the real post-day state
        /// (W3 south-wall-down, W3_S open, Sensor_W4 latched by play); then night by the crypt door.</summary>
        public bool PlayDayWFirst { get; set; }
        /// <summary>Robot start "NS": first the day's S segment from the spawn (F_S1 / F_S2 revealed by play, ends in the
        /// hall through Socket_H1_S), then night by the crypt door.</summary>
        public bool PlayDaySFirst { get; set; }
        /// <summary>NS: the ramp walk measurements (speed, grounding, lateral drift), one line per direction.</summary>
        public readonly List<string> RampReport = new List<string>();
        /// <summary>W wrong route: after one X− turn (the day's pose) wait and check Moon_W3 stays dark, no star.</summary>
        public bool WrongXMinusOnlyInW3 { get; set; }
        /// <summary>E wrong route: E4 at ×1 and at ×½ give no star (Moon_E1 still lit), before the ×2 eclipse.</summary>
        public bool WrongScalesInE4 { get; set; }

        /// <summary>T1: lateral offsets (m, along +x) of the two slit crossings (there, back); 0 = the slit's centre line.</summary>
        public float[] SlitOffsets { get; set; } = { 0f, 0f };
        /// <summary>T1: a sideways input pulse of this length (s) in the middle of each crossing (sign = direction, 0 = none).</summary>
        public float[] SlitNudges { get; set; } = { 0f, 0f };
        /// <summary>T1 measurements, one line per crossing.</summary>
        public readonly List<string> SlitReport = new List<string>();

        /// <summary>T3 probe, called in E4 at each scale the E task visits (×1, ×½ only on the wrong route, ×2).</summary>
        public Action<LevelC5NightAutoplay, ScaleLevel> OnE4Scale { get; set; }

        NightDirector Night => NightDirector.Active;
        bool IsNight => LevelTime.LevelCurrent == TimeOfDay.Night;
        bool AllLatched => m_Graph.Latch != null && Locks.All(m_Graph.Latch.IsLatched);

        static LightSensor Sensor(string id) =>
            FindObjectsByType<LightSensor>(FindObjectsSortMode.None).FirstOrDefault(s => s.Id == id);

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            NavFloorMargin = 0.3f;
            int first = 0;
            if (StartAt != null)
            {
                first = Array.IndexOf(NightSegments, StartAt);
                if (!Check(first > 0, "known night start segment " + StartAt)) yield break;
                if (PlayDaySFirst)
                {
                    yield return SegS();
                    if (Passed == false) yield break;
                    if (!Check(InRoom("Room_H1") && LevelTime.LevelCurrent == TimeOfDay.Day, "day S done: in the hall by day")) yield break;
                }
                if (PlayDayWFirst)
                {
                    yield return DayWFromCheckpoint();
                    if (Passed == false) yield break;
                }
                yield return NightByTheCryptDoor();
                if (Passed == false) yield break;
            }
            var steps = new Dictionary<string, Func<IEnumerator>>
            {
                ["Day"] = SegDay, ["ND"] = SegND, ["NH"] = SegNH, ["NW"] = SegNW, ["NE"] = SegNE, ["NS"] = SegNS, ["NN"] = SegNN,
                ["N"] = SegNightN, ["NEnd"] = SegNEnd,
            };
            for (int i = first; i < NightSegments.Length; i++)
            {
                string seg = NightSegments[i];
                Step("== night segment " + seg);
                yield return steps[seg]();
                if (Passed.HasValue) yield break;
                SegmentTimes.Add((seg, RunSeconds));
                Step($"== night segment {seg} done at {RunSeconds:F1}s (time {LevelTime.LevelCurrent}, stars " +
                     $"{(Night != null ? string.Join(",", Night.Stars.Sorted()) : "-")}, falls {Mirrors.FallCount})");
                if (StopAfter == seg) { Pass(); yield break; }
            }
            Pass();
        }

        // ------------------------------------------------------------------------------------- N at night (hidden ending)

        /// <summary>The five night stars F_N_N requires (zone_n.py STARS).</summary>
        public static readonly string[] NightStarIds = { "Star_S", "Star_H", "Star_W", "Star_E", "Star_D" };
        /// <summary>M_N's yaw for the night (zone N solver: the only moon window is [38.25, 51.5]).</summary>
        public const float MoonSphere = 46.5f;
        /// <summary>F_N_N (zone_n.py, N5 at (0, −12, 100); data fix 25880b7): from the cenotaph top (4.0, 16, 6.6) up to
        /// the star disc's south edge (1.3, 19.3, 1.0), 28.0°, width 1.6; the disc's top centre (0, 19.3, −0.5), 3 × 3 =
        /// nightGoal. The eye (4.4, 17.65, 7.4) clears the top's north / east kerbs.</summary>
        static readonly Vector3 NBridgeFoot = new Vector3(4.0f, 4f, 106.6f), NBridgeTop = new Vector3(1.3f, 7.3f, 101.0f);
        static readonly Vector3 NDisc = new Vector3(0f, 7.3f, 99.5f);

        /// <summary>N wrong route: started with a star missing; at F_N_N's eye spot, aimed, the bridge never appears and
        /// the disc is not reached (then the run passes without a goal).</summary>
        public bool WrongMissingStar { get; set; }
        /// <summary>N: F_N_N alignment, the bridge walk (as the NS ramp), the S_NL strip at the night hour.</summary>
        public readonly List<string> NightNReport = new List<string>();
        void ReportN(string line) { NightNReport.Add(line); Step(line); }

        /// <summary>
        /// Zone N at night (zone_n.py; solver: N1→N2→N3→N4, ×½, ×2, N4_N→N5_S, M_N −74 → 46.5 at Crank_N_S, reveal
        /// F_N_N): from the hall first the night route north (NN) if not in N1 yet, then N1 → N4 → the sphere as by day,
        /// the mirror into the night window, over the strip to the cenotaph, up its stairs, F_N_N from the top's
        /// north-east corner, up the bridge onto the star disc = nightGoal.
        /// </summary>
        IEnumerator SegNightN()
        {
            if (InRoom("Room_H1"))
            {
                yield return SegNN();
                if (Passed == false) yield break;
            }
            if (!Check(IsNight && InRoom("Room_N1"), "in N1 at night")) yield break;
            bool allStars = Night.Stars.ContainsAll(NightStarIds);
            if (WrongMissingStar) { if (!Check(!allStars, "wrong route: a star is missing")) yield break; }
            else if (!Check(allStars, $"all five night stars lit ({string.Join(",", Night.Stars.Sorted())})")) yield break;
            int switches = Night.SwitchCount;
            yield return NToSphere();
            if (Passed == false) yield break;
            if (!Check(IsNight && Night.SwitchCount == switches, "on the sphere's landing, still night")) yield break;

            MirrorController mirror = Mirrors.Mirror("M_N");
            yield return TurnMirror("M_N", "Crank_N_S", new Vector3(3f, 0f, 81.8f), MoonSphere);
            if (Passed == false) yield break;
            ShadowSurface strip = Mirrors.Surface("S_NL"), north = Mirrors.Surface("S_NN");
            int solid = 0;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            if (strip != null)
                for (float x = -8f; x < 8f; x += 0.1f)
                    for (float z = 84f; z < 94f; z += 0.1f)
                        if (strip.IsSolidAt(new Vector3(x, 0f, z)))
                        {
                            solid++;
                            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
                        }
            ReportN($"N: M_N at {MoonSphere} by night: light {mirror.HasLight}; S_NL {solid} solid 0.1 m cells, x {x0:0.00}..{x1:0.00}, z {z0:0.00}..{z1:0.00}");
            if (!Check(mirror.HasLight && strip != null && solid > 0, "46.5 at night: the moon strip lies over the south moat")) yield break;
            Check(north == null || !north.IsSolidAt(new Vector3(5f, 4f, 113.5f)), "night: the sarcophagus' shadow misses the gallery (no day exit)");
            yield return OverBridge(new Vector3(0f, 0f, 92.3f));
            if (Passed == false) yield break;
            yield return RunPath(20f, new Vector3(0f, 4f, 101.8f));
            if (Passed == false) yield break;

            AnamorphFigure bridge = Figures.Figure("F_N_N");
            if (!Check(bridge != null, "figure F_N_N")) yield break;
            if (WrongMissingStar)
            {
                float eyeH = Vector3.Dot(m_Camera.transform.position - m_Motor.FeetPosition, m_Motor.Up);
                yield return WalkTo(bridge.Eye - m_Motor.Up * eyeH, 0.08f, 25f);
                yield return Aim(bridge.LookPoint);
                yield return Wait(3f);
                m_Camera.SetPitch(0f);
                ReportN($"N wrong: stars {Night.Stars.Count}/5, F_N_N requires met {bridge.RequiresMet}, real {bridge.IsReal}, solid {bridge.IsSolid}");
                if (!Check(!bridge.RequiresMet && !bridge.IsSolid, "a star missing: F_N_N never appears")) yield break;
                // walk the bridge's line: no plank, the feet stay on the cenotaph top, no ending
                Vector3 dir = Vector3.ProjectOnPlane(NBridgeTop - NBridgeFoot, Vector3.up).normalized;
                yield return WalkTo(NBridgeFoot + dir * 1.5f, 0.2f, 6f);
                ReportN($"N wrong: walked onto the bridge's line, feet {m_Motor.FeetPosition}, state {m_Puzzle.State}");
                Check(m_Motor.FeetPosition.y < 4.2f && m_Puzzle.State == PuzzleState.Playing, "no bridge: the disc stays out of reach");
                Pass();
                yield break;
            }
            yield return Align("F_N_N");
            if (Passed == false) yield break;
            ReportN($"N: F_N_N aligned at feet {m_Motor.FeetPosition}, distance {bridge.LastDistance:0.000} m, angle {bridge.LastAngle:0.00}°, solid {bridge.IsSolid}; under the feet: {Under(m_Motor.FeetPosition)}");
            if (!Check(bridge.IsSolid, "F_N_N stands")) yield break;
            Vector3 axis = Vector3.ProjectOnPlane(NBridgeTop - NBridgeFoot, Vector3.up).normalized;
            Vector3 approach = NBridgeFoot - axis * 0.8f; // 0.8: the capsule stays clear of the north kerb (z 107.85)
            yield return WalkTo(approach, 0.1f, 6f);
            if (Passed == false) yield break;
            yield return RampWalk(approach, NBridgeTop + axis * 1.2f, "N bridge up", NBridgeFoot, NBridgeTop,
                () => m_Puzzle.State != PuzzleState.Playing);
            if (Passed == false) yield break;
            if (m_Puzzle.State == PuzzleState.Playing) yield return WalkTo(NDisc, 0.3f, 6f, () => m_Puzzle.State != PuzzleState.Playing);
            yield return Until(() => m_Puzzle.State != PuzzleState.Playing, 3f);
            ReportN($"N: on the disc at {m_Motor.FeetPosition}, state {m_Puzzle.State}, night ending {m_Puzzle.NightEnding}, " +
                    $"moves {m_Puzzle.Moves} (scales {m_Puzzle.Scales}, mirror turns {m_Puzzle.MirrorTurns}), time {RunSeconds:F1}s");
            Check(m_Puzzle.State != PuzzleState.Playing && m_Puzzle.NightEnding, "the star disc ends the level the night way");
        }

        /// <summary>The night ending (P2 runtime): the level completes on nightGoal with <c>NightEnding</c>, the save flag
        /// c5NightEnding is set, and the chapter-complete screen comes up with the night line.</summary>
        /// <summary>Diagnostics: the colliders straight under a point (name and hit height), top first.</summary>
        string Under(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 1.0f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.attachedRigidbody == null || h.collider.attachedRigidbody.gameObject != m_Motor.gameObject)
                .OrderByDescending(h => h.point.y).Take(3);
            return string.Join(" | ", hits.Select(h => $"{h.collider.name} y {h.point.y:0.000}"));
        }

        IEnumerator SegNEnd()
        {
            if (!Check(m_Puzzle.NightEnding && m_Puzzle.State != PuzzleState.Playing, "completed on the night goal")) yield break;
            if (!Check(GameProgress.Current.C5NightEnding, "save flag c5NightEnding")) yield break;
            float t0 = Time.unscaledTime;
            GameMenuView view = null;
            float end = Time.unscaledTime + 8f + ChapterOutroDirector.MoveSeconds;
            while (Time.unscaledTime < end)
            {
                view = FindAnyObjectByType<GameMenuView>();
                if (view != null && view.ChapterCompleteVisible) break;
                yield return null;
            }
            bool shown = view != null && view.ChapterCompleteVisible;
            float shownAt = Time.unscaledTime - t0;
            // the texts follow the screen's own Update: wait for the night title (UXML placeholder until then)
            string title = UiText.Get("ending.night.title");
            float textEnd = Time.unscaledTime + 2f;
            while (shown && Time.unscaledTime < textEnd && view.ChapterCompleteTitle != title) yield return null;
            ReportN($"NEnd: chapter-complete {(shown ? "shown" : "NOT shown")} after {shownAt:0.0} s, title \"{view?.ChapterCompleteTitle}\", " +
                    $"puzzle state {m_Puzzle.State}, outro {(FindAnyObjectByType<ChapterOutroDirector>()?.IsPlaying ?? false)}");
            if (!Check(shown, "the chapter-complete screen after the night ending")) yield break;
            Check(view.ChapterCompleteTitle == title, $"the night title \"{title}\" (got \"{view.ChapterCompleteTitle}\")");
        }

        // ------------------------------------------------------------------------------------------- start

        /// <summary>The day line through D (no HS detour): back in the hall by the crypt door, every lock latched = night.</summary>
        IEnumerator SegDay()
        {
            string[] day = { "S", "HW", "W", "HE", "E", "HD", "D" };
            var steps = new Dictionary<string, Func<IEnumerator>>
            {
                ["S"] = SegS, ["HW"] = SegHW, ["W"] = SegW, ["HE"] = SegHE, ["E"] = SegE, ["HD"] = SegHD, ["D"] = SegD,
            };
            foreach (string seg in day)
            {
                Step("== day segment " + seg);
                if (!Check(LevelTime.LevelCurrent == TimeOfDay.Day, $"day before {seg}")) yield break;
                yield return steps[seg]();
                if (Passed == false) yield break;
            }
            if (!Check(AllLatched, "the day line latched all three locks")) yield break;
            if (!Check(InRoom("Room_H1") && IsNight, $"day line done: in the hall at night (room {PlayerRoomId}, {LevelTime.LevelCurrent})")) yield break;
            Check(Night.SwitchCount == 1 && Night.LastSwitchVia == "Socket_H1_D", "the only switch so far: the crypt door");
        }

        /// <summary>The day's W segment from cp_w as LevelC5MonumentAutoplay's StartAt "W" plays it (hub mirror at the west hour).</summary>
        IEnumerator DayWFromCheckpoint()
        {
            Mirrors.Mirror("M_H").SetYawImmediate(HubWest);
            m_Motor.Teleport(new Vector3(-44f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
            yield return Wait(0.5f);
            if (!Check(m_Motor.IsGrounded && InRoom("Room_W2"), "on cp_w by day")) yield break;
            yield return SegW();
            if (Passed == false) yield break;
            Check(m_Graph.Latch.IsLatched("Sensor_W4") && Shell("Room_W3").Pose.Index == 11, "day W done: Sensor_W4 latched by play, W3 in pose 11");
        }

        /// <summary>
        /// Robot starts: from the top of the crypt well (slab 20, by the crypt door) through Socket_D1_N into the hall.
        /// With every lock latched that is night (rule C).
        /// </summary>
        IEnumerator NightByTheCryptDoor()
        {
            if (!Check(AllLatched, "night start: the three locks are latched (" +
                                   string.Join(",", m_Graph.Latch != null ? m_Graph.Latch.Sorted() : new List<string>()) + ")")) yield break;
            if (IsNight) yield break;
            m_Motor.Teleport(Slab(20), Quaternion.identity);
            yield return Wait(0.5f);
            if (!Check(InRoom("Room_D1") && m_Motor.IsGrounded, $"on the well's top slab (room {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            yield return Go("Socket_D1_N", "Room_H1");
            if (Passed == false) yield break;
            Check(IsNight, "through the crypt door with all locks latched: night");
        }

        // --------------------------------------------------------------------------------------- D at night

        /// <summary>Over the slit's light strip: from the near bank's end to the far bank (z −7 .. 7 is chasm).</summary>
        static readonly Vector3 SlitNear = new Vector3(SlitX, -16f, -8.6f), SlitFar = new Vector3(SlitX, -16f, 9.0f);
        /// <summary>Star_D: the trigger on D2's far bank south of M_D's post (D2-local (−4.6, 4, 11.0), D2 at (0, −20, 0)).</summary>
        static readonly Vector3 StarDSpot = new Vector3(SlitX, -16f, 11.0f);
        /// <summary>Zone_D_Night_MoonRelay §2.5: M_D's night bridge window with the well lit is [206.25, 221]; the body
        /// sub-window [213.5, 214.25] (solver), the robot stops in it.</summary>
        public const float MoonWellBridge = 213.75f;
        /// <summary>§2.4: in M_H's north bridge window but the obelisk's long shadow lies on the grate ([45.25, 53.5]).</summary>
        public const float MoonNorthShadowedGrate = 50f;
        public const string WellId = "Well_HD";
        static readonly Vector3 CryptCrankStand = new Vector3(SlitX + 2.2f, -16f, -9.6f);

        /// <summary>D wrong route (the playtest's first try): down to the crypt with the well dark, turn M_D both ways —
        /// no light at any yaw, S_D stays fog, the one-time hint after the second release; a step into the dark chasm is a
        /// fall (night kept); back up into the hall.</summary>
        public bool WrongCryptBeforeWell { get; set; }
        /// <summary>D wrong route in the hall: M_H to 50 — the north bridge is there but the obelisk's shadow covers the
        /// grate, the well stays dark.</summary>
        public bool WrongShadowOnGrate { get; set; }
        /// <summary>D: the well / mirror / strip checks, one line each.</summary>
        public readonly List<string> WellReport = new List<string>();
        void ReportD(string line) { WellReport.Add(line); Step(line); }

        bool WellLit => Mirrors.WellLit(WellId);

        /// <summary>
        /// Zone D at night, "moon in the mirror" (Zone_D_Night_MoonRelay_v0.1.md, user 2026-12-02): M_H to −114 lights the
        /// grate in the moat (the north-west run), the well throws its fixed beam onto M_D; down the crypt, M_D from the
        /// day's 177.5 (light, no bridge) to 213.75: the cold strip through the slit; over it to Star_D at M_D's foot, back
        /// over and up the well into the hall (still night: the crypt door).
        /// </summary>
        IEnumerator SegND()
        {
            if (!Check(IsNight && InRoom("Room_H1"), "in the hall at night")) yield break;
            int switches = Night.SwitchCount;
            ShadowSurface strip = Mirrors.Surface("S_D");
            MirrorController md = Mirrors.Mirror("M_D");
            if (!Check(md != null && md.IsFed && strip != null, "M_D is fed by the moon well")) yield break;

            if (WrongCryptBeforeWell)
            {
                if (!Check(!WellLit, "the well is dark at nightfall (M_H where the day left it)")) yield break;
                yield return HallToCrypt();
                if (Passed == false) yield break;
                if (!Check(!md.HasLight && strip.IsFog, "well dark: M_D has no light, S_D is fog")) yield break;
                yield return TurnMirror("M_D", "Crank_D_Near", CryptCrankStand, MoonWellBridge);
                if (Passed == false) yield break;
                if (!Check(!md.HasLight && strip.IsFog && !Mirrors.NoMoonHintShown, "M_D at the night bridge hour without the well: still fog, no hint yet")) yield break;
                yield return TurnMirror("M_D", "Crank_D_Near", CryptCrankStand, CryptSlit);
                if (Passed == false) yield break;
                ReportD($"ND wrong: two turns on the dark mirror, hint shown {Mirrors.NoMoonHintShown}");
                if (!Check(Mirrors.NoMoonHintShown, "the no-moon hint after the second release")) yield break;
                for (float z = -6.5f; z <= 6.5f; z += 1f)
                    if (!Check(!strip.IsSolidAt(new Vector3(SlitX, -16f, z)), $"no strip over the chasm at z {z:0.0}")) yield break;
                yield return Nav(SlitNear);
                if (Passed == false) yield break;
                int falls = Mirrors.FallCount;
                // walk on along the slit's line until the chasm takes the player, then let go (a held key would walk
                // straight back off the pit's return spot)
                float until = Time.time + 4f;
                while (Time.time < until && Mirrors.FallCount == falls)
                {
                    float angle = TurnToward(Vector3.forward);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                m_Motor.MoveInput = Vector2.zero;
                yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 6f);
                if (!Check(Mirrors.FallCount == falls + 1, $"no strip: one fall (falls {Mirrors.FallCount - falls}, feet {m_Motor.FeetPosition})")) yield break;
                yield return Wait(0.5f);
                if (!Check(IsNight && Night.SwitchCount == switches, "the pit return keeps the night")) yield break;
                Step($"put back at {m_Motor.FeetPosition} (room {PlayerRoomId})");
                yield return Nav(new Vector3(-1.5f, -16f, -12.5f));
                if (Passed == false) yield break;
                yield return DAscend();
                if (Passed == false) yield break;
                if (!Check(InRoom("Room_H1") && IsNight, "back in the hall at night")) yield break;
            }

            // the hall: M_H into the north-west run (the grate in the moat lights up)
            if (WrongShadowOnGrate || !WellLit)
            {
                yield return ToIslandAnywhere();
                if (Passed == false) yield break;
            }
            if (WrongShadowOnGrate)
            {
                yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, MoonNorthShadowedGrate);
                if (Passed == false) yield break;
                ReportD($"ND wrong: M_H {MoonNorthShadowedGrate}: light {Mirrors.Mirror("M_H").HasLight}, well {WellLit}");
                if (!Check(Mirrors.Mirror("M_H").HasLight && !WellLit && !md.WellLit,
                        "M_H on the north bridge's first half: the obelisk's shadow keeps the grate dark")) yield break;
            }
            if (!WellLit)
            {
                yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, MoonNorthWest);
                if (Passed == false) yield break;
            }
            ReportD($"ND: M_H {Mirrors.Mirror("M_H").CommittedYaw:0.00}: well {WellLit}, M_D fed {md.WellLit}");
            if (!Check(WellLit && md.WellLit, "M_H in the north-west run: the well is lit and feeds M_D")) yield break;

            yield return HallToCrypt();
            if (Passed == false) yield break;
            // the day left M_D on the slit hour: the well's beam lights it, but the strip runs off south-east
            bool gap = false;
            for (float z = -6.5f; z <= 6.5f && !gap; z += 1f) gap = !strip.IsSolidAt(new Vector3(SlitX, -16f, z));
            ReportD($"ND: M_D {md.CommittedYaw:0.00} with the well: light {md.HasLight}, fog {strip.IsFog}, strip broken {gap}");
            if (!Check(md.HasLight && !strip.IsFog && (!AtYaw(md, CryptSlit) || gap), "M_D lit by the well; no bridge at the day's hour")) yield break;
            yield return TurnMirror("M_D", "Crank_D_Near", CryptCrankStand, MoonWellBridge);
            if (Passed == false) yield break;
            for (float z = -6.5f; z <= 6.5f; z += 1f)
                if (!Check(strip.IsSolidAt(new Vector3(SlitX, -16f, z)), $"the moon strip is lit at z {z:0.0}")) yield break;
            yield return Nav(SlitNear);
            if (Passed == false) yield break;
            yield return WalkSlit(SlitFar, 0);
            if (Passed == false) yield break;
            yield return Nav(StarDSpot, 0.2f);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_D"), 2f);
            if (!Check(Night.Stars.Contains("Star_D"), $"at M_D's foot at night: Star_D (feet {m_Motor.FeetPosition})")) yield break;

            yield return Nav(SlitFar);
            if (Passed == false) yield break;
            yield return WalkSlit(SlitNear, 1);
            if (Passed == false) yield break;
            yield return DAscend();
            if (Passed == false) yield break;
            Check(InRoom("Room_H1") && IsNight && Night.SwitchCount == switches && WellLit,
                "back in the hall by the crypt door: still night, no switch, the well still lit");
        }

        /// <summary>From anywhere in the hall (island or south platform) over the south bridge, through the crypt door
        /// and down the spiral to the near bank's crank.</summary>
        IEnumerator HallToCrypt()
        {
            Vector3 feet = m_Motor.FeetPosition;
            if (Mathf.Abs(feet.x) <= 5f && Mathf.Abs(feet.z) <= 5f)
                yield return RunPath(20f, new Vector3(0f, 0f, -5.5f), new Vector3(0f, 0f, -11.5f), new Vector3(11f, 0f, -13.5f)); // as SegHD: (0, −4.5) runs into M_H's plinth
            else if (feet.z > -12.5f)
                yield return RunPath(20f, new Vector3(11f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_D", "Room_D1");
            if (Passed == false) yield break;
            if (!Check(IsNight, "the crypt at night")) yield break;
            yield return DDescend();
        }

        /// <summary>The screen piers beside the slit: D2_Pier05 ends at x −5.0, D2_Pier06 starts at x −4.2, both z 2.25 .. 7.0.</summary>
        public const float PierZMin = 2.25f, PierZMax = 7.0f;
        /// <summary>T1: where (world z) the sideways pulse starts, on the open stretch over the chasm by default.</summary>
        public float SlitNudgeZ { get; set; } = -2f;
        /// <summary>T1: feet x extremes on the open plank (z −7 .. 2.25) and between the piers (z 2.25 .. 7).</summary>
        public float OpenMinX { get; private set; } = float.PositiveInfinity;
        public float OpenMaxX { get; private set; } = float.NegativeInfinity;
        public float PierMinX { get; private set; } = float.PositiveInfinity;
        public float PierMaxX { get; private set; } = float.NegativeInfinity;
        /// <summary>The player's capsule radius (T1 clearance against the pier faces).</summary>
        public float CapsuleRadius => m_Motor.GetComponent<CapsuleCollider>().radius;

        /// <summary>
        /// T1 (contract §10): straight along the 0.8 m slit plank at walking speed (full forward input, 4 m/s),
        /// <see cref="SlitOffsets"/> off the centre line, with an optional sideways input pulse at <see cref="SlitNudgeZ"/>
        /// (<see cref="SlitNudges"/>: seconds, sign = +x / −x), steering back onto the line afterwards as a player would.
        /// Records the lateral extremes on the open plank and between the piers.
        /// </summary>
        IEnumerator WalkSlit(Vector3 target, int crossing)
        {
            float offset = SlitOffsets != null && crossing < SlitOffsets.Length ? SlitOffsets[crossing] : 0f;
            float nudge = SlitNudges != null && crossing < SlitNudges.Length ? SlitNudges[crossing] : 0f;
            int falls = Mirrors.FallCount;
            Vector3 start = m_Motor.FeetPosition;
            target.x += offset;
            if (Mathf.Abs(offset) > 1e-3f)
            {
                // step sideways onto the offset line before the plank (still on the bank)
                yield return WalkTo(new Vector3(SlitX + offset, start.y, start.z), 0.05f, 4f);
                start = m_Motor.FeetPosition;
            }
            float t0 = Time.time, end = Time.time + 14f;
            float oMin = float.PositiveInfinity, oMax = float.NegativeInfinity, pMin = float.PositiveInfinity, pMax = float.NegativeInfinity;
            float nudgeLeft = Mathf.Abs(nudge), topSpeed = 0f;
            bool nudging = false;
            Vector3 forward = Vector3.ProjectOnPlane(target - start, Vector3.up).normalized;
            float side = Mathf.Sign(forward.z); // strafe right = +x when walking north, −x walking south
            while (Time.time < end && Mirrors.FallCount == falls)
            {
                Vector3 feet = m_Motor.FeetPosition;
                Vector3 to = Vector3.ProjectOnPlane(target - feet, Vector3.up);
                if (to.magnitude < 0.25f) break;
                if (feet.z > -7.0f && feet.z < PierZMin) { oMin = Mathf.Min(oMin, feet.x); oMax = Mathf.Max(oMax, feet.x); }
                else if (feet.z >= PierZMin && feet.z <= PierZMax) { pMin = Mathf.Min(pMin, feet.x); pMax = Mathf.Max(pMax, feet.x); }
                topSpeed = Mathf.Max(topSpeed, Vector3.ProjectOnPlane(m_Motor.Velocity, Vector3.up).magnitude);
                float angle = TurnToward(forward); // face along the slit, as a player walking the line
                Vector2 input = Mathf.Abs(angle) < 20f ? Vector2.up : Vector2.zero;
                if (nudgeLeft > 0f && (feet.z - SlitNudgeZ) * side > 0f) nudging = true;
                if (nudging && nudgeLeft > 0f)
                {
                    input.x = Mathf.Sign(nudge) * side;
                    nudgeLeft -= Time.deltaTime;
                }
                else
                {
                    float err = SlitX + offset - feet.x; // back onto the line
                    input.x = Mathf.Clamp(err / 0.3f, -1f, 1f) * side;
                }
                m_Motor.MoveInput = input;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 2f);
            OpenMinX = Mathf.Min(OpenMinX, oMin); OpenMaxX = Mathf.Max(OpenMaxX, oMax);
            PierMinX = Mathf.Min(PierMinX, pMin); PierMaxX = Mathf.Max(PierMaxX, pMax);
            float r = CapsuleRadius;
            string line = $"slit crossing {crossing}: offset {offset:+0.00;-0.00;0.00} m, nudge {nudge:+0.00;-0.00;0.00} s at z {SlitNudgeZ:0.0}; " +
                          $"open plank feet x {oMin:0.000}..{oMax:0.000} (plank {SlitX - 0.4f:0.0}..{SlitX + 0.4f:0.0}), " +
                          $"between piers x {pMin:0.000}..{pMax:0.000} (capsule r {r:0.000}: body {pMin - r:0.000}..{pMax + r:0.000} vs faces -5.000/-4.200); " +
                          $"{Time.time - t0:0.00} s, top speed {topSpeed:0.00} m/s, falls {Mirrors.FallCount - falls}, end {m_Motor.FeetPosition}";
            SlitReport.Add(line);
            Step(line);
            Vector3 miss = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, Vector3.up);
            Check(Mirrors.FallCount == falls && miss.magnitude < 0.5f, $"walked the night plank from {start} to {target}: {line}");
        }

        /// <summary>Nav to 1.5 m in front of a door on the player's level (around the stone), then through it.</summary>
        IEnumerator NavGo(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            Vector3 approach = frame.Center - frame.Normal * 1.5f;
            approach += m_Motor.Up * Vector3.Dot(m_Motor.FeetPosition - approach, m_Motor.Up);
            yield return Nav(approach);
            if (Passed == false) yield break;
            yield return Go(source, room);
        }

        // --------------------------------------------------------------------------------- wings at night

        /// <summary>
        /// From the hall at night to a wing over its painted night bridge (zone H night, Level_C5_Night_v0.1 §3.2): onto
        /// the island, the emblem on its west / east edge (F_HW_N / F_HE_N), over the plank to the wing's platform, through
        /// the wing door (not the hall: still night). No zone reset: W after the day line goes back up the day's shortcut
        /// (W1_S → W4 → W3_S, see <see cref="SegNW"/>), E's pavilions end ×1 / ×2 / ×1 with E4 reachable.
        /// </summary>
        IEnumerator HallToWingAtNight(string zone)
        {
            if (!Check(IsNight && InRoom("Room_H1"), $"to zone {zone} from the hall at night (room {PlayerRoomId})")) yield break;
            bool west = zone == "W";
            AnamorphFigure bridge = Figures.Figure(west ? "F_HW_N" : "F_HE_N");
            if (!Check(bridge != null, "night bridge for " + zone)) yield break;
            yield return ToIslandAnywhere();
            if (Passed == false) yield break;
            if (!bridge.IsSolid)
            {
                yield return Nav(new Vector3(west ? -4.5f : 4.5f, 0f, 2.5f));
                if (Passed == false) yield break;
                yield return Align(bridge.Id);
                if (Passed == false) yield break;
            }
            if (!Check(bridge.IsSolid, $"{bridge.Id} solid at night")) yield break;
            yield return OverBridge(new Vector3(west ? -13.5f : 13.5f, 0f, -2f));
            if (Passed == false) yield break;
            int switches = Night.SwitchCount;
            yield return Go(west ? "Socket_H1_W" : "Socket_H1_E", west ? "Room_W1" : "Room_E1");
            if (Passed == false) yield break;
            if (!Check(IsNight && Night.SwitchCount == switches, "in the wing at night")) yield break;
        }

        /// <summary>Onto the island from the south platform (stone bridge) or from anywhere already on it.</summary>
        IEnumerator ToIslandAnywhere()
        {
            Vector3 f = m_Motor.FeetPosition;
            if (Mathf.Abs(f.x) <= 5f && Mathf.Abs(f.z) <= 5f) yield break;
            if (f.z < -10.5f && Mathf.Abs(f.x) > 1f) yield return RunPath(20f, new Vector3(0f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return ToIsland();
        }

        IEnumerator HomeThroughWingDoor(string wingDoor)
        {
            int switches = Night.SwitchCount;
            yield return Go(wingDoor, "Room_H1");
            if (Passed == false) yield break;
            // c5-p0 P0-1 (user 2026-11-30): the wing doors keep the time: home at night, no switch
            Check(IsNight && Night.SwitchCount == switches,
                $"home through {wingDoor}: still night ({LevelTime.LevelCurrent}, switches {Night.SwitchCount - switches})");
        }

        /// <summary>
        /// c5-p0 P0-1: home from a wing at night (on its hall platform): back over the wing's night bridge (still solid) to
        /// the island and on to the south platform, where the crypt-door route used to leave the robot. No crypt dip.
        /// </summary>
        IEnumerator HomeAtNight(string zone)
        {
            bool west = zone == "W";
            AnamorphFigure bridge = Figures.Figure(west ? "F_HW_N" : "F_HE_N");
            if (!Check(IsNight && bridge != null && bridge.IsSolid, $"{zone}: the night bridge still stands")) yield break;
            int switches = Night.SwitchCount;
            yield return OverBridge(new Vector3(west ? -2.5f : 2.5f, 0f, west ? -0.5f : 0.5f));
            if (Passed == false) yield break;
            // off the island over the fixed stone bridge, the way SegHD runs it (the nav grid does not take the bridge)
            yield return RunPath(20f, new Vector3(0f, 0f, -5.5f), new Vector3(0f, 0f, -11.5f), new Vector3(0f, 0f, -13.5f));
            if (Passed == false) yield break;
            Check(IsNight && Night.SwitchCount == switches && InRoom("Room_H1"), $"{zone}: on the south platform at night");
        }

        // ---------------------------------------------------------------------------------------- H at night

        /// <summary>Zone H's two moon windows (zone_h.py / test_c5_night_zone_h.py): NW [−120.25, −107.5], north [45.25, 60].</summary>
        public const float MoonNorthWest = -114f, MoonNorth = 56f;
        /// <summary>Star_H's trigger on H1_LandingNW (x −16..−10, z 10..16): centre (−13, 0, 13), 3 × 3 m.</summary>
        static readonly Vector3 StarHSpot = new Vector3(-13f, 0f, 13f);
        /// <summary>NH measurements (shadow extent at −114, gaps, jumps), one line each.</summary>
        public readonly List<string> NightHReport = new List<string>();
        /// <summary>NH: running jumps needed (and attempts made) island → S_HNW → LandingNW and back.</summary>
        public int NightHJumps { get; private set; }
        public int NightHJumpAttempts { get; private set; }

        void ReportH(string line) { NightHReport.Add(line); Step(line); }

        /// <summary>
        /// Star_H: the island crank to −114 (NW moon window), the obelisk's shadow lies across S_HNW in the NW moat corner;
        /// over it onto H1_LandingNW, back the same way. The solver connects this window under the support + 2 m jump
        /// model: the island (to (−5, 5)), S_HNW (x −9..−6, z 6..9) and the landing (from (−10, 10)) are 1 m apart on both
        /// axes, so a body walks where the shadow lets it and jumps the corner gaps (the lead's Unity check).
        /// </summary>
        IEnumerator SegNH()
        {
            if (!Check(IsNight && InRoom("Room_H1"), "in the hall at night")) yield break;
            int switches = Night.SwitchCount;
            yield return ToIslandAnywhere();
            if (Passed == false) yield break;
            // ND (the moon well) already leaves M_H at −114: no second turn then
            if (!AtYaw(Mirrors.Mirror("M_H"), MoonNorthWest))
            {
                yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, MoonNorthWest);
                if (Passed == false) yield break;
            }
            ShadowSurface nw = Mirrors.Surface("S_HNW");
            if (!Check(nw != null && Mirrors.Mirror("M_H").HasLight && !nw.IsFog, "−114: M_H catches the moon, S_HNW is not fog")) yield break;

            // where the shadow is (0.1 m scan) and how wide the gaps are along the diagonal
            int solid = 0;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            Vector3 nearIsland = Vector3.zero, nearLanding = Vector3.zero;
            float bestI = float.MaxValue, bestL = float.MaxValue;
            for (float x = -8.95f; x < -6f; x += 0.1f)
                for (float z = 6.05f; z < 9f; z += 0.1f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!nw.IsSolidAt(p)) continue;
                    solid++;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
                    // keep 0.5 m inside the shadow's own edge so the whole foot lands on it
                    bool inner = nw.IsSolidAt(p + new Vector3(0.5f, 0f, 0f)) && nw.IsSolidAt(p - new Vector3(0.5f, 0f, 0f))
                                 && nw.IsSolidAt(p + new Vector3(0f, 0f, 0.5f)) && nw.IsSolidAt(p - new Vector3(0f, 0f, 0.5f));
                    if (!inner) continue;
                    float dI = Vector2.Distance(new Vector2(x, z), new Vector2(-5f, 5f));
                    float dL = Vector2.Distance(new Vector2(x, z), new Vector2(-10f, 10f));
                    if (dI < bestI) { bestI = dI; nearIsland = p; }
                    if (dL < bestL) { bestL = dL; nearLanding = p; }
                }
            ReportH($"NH: S_HNW at {MoonNorthWest}: {solid} solid 0.1 m cells, x {x0:0.00}..{x1:0.00}, z {z0:0.00}..{z1:0.00}; " +
                    $"safe spot nearest the island corner {nearIsland} ({bestI:0.00} m), nearest the landing corner {nearLanding} ({bestL:0.00} m)");
            if (!Check(solid > 0 && bestI < float.MaxValue && bestL < float.MaxValue, "the NW shadow has room to stand")) yield break;
            ReportH($"NH: gaps along island→shadow {Gap(new Vector3(-4.7f, 0f, 4.7f), nearIsland):0.00} m, shadow→landing {Gap(nearLanding, new Vector3(-10.3f, 0f, 10.3f)):0.00} m (straight line, no floor)");

            int falls = Mirrors.FallCount;
            yield return Leap(new Vector3(-4.6f, 0f, 4.6f), nearIsland, "island → S_HNW");
            if (Passed == false) yield break;
            bool run = Vector3.Distance(nearIsland, nearLanding) > 1f;
            yield return Leap(nearLanding, new Vector3(-10.8f, 0f, 10.8f), "S_HNW → LandingNW", run ? nearIsland : (Vector3?)null);
            if (Passed == false) yield break;
            yield return Nav(StarHSpot, 0.3f);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_H"), 2f);
            if (!Check(Night.Stars.Contains("Star_H"), $"on H1_LandingNW at night: Star_H (feet {m_Motor.FeetPosition})")) yield break;

            // back over the same shadow (no crank on the landing; nobody turned the mirror)
            yield return Nav(new Vector3(-10.6f, 0f, 10.6f), 0.15f);
            if (Passed == false) yield break;
            yield return Leap(new Vector3(-10.4f, 0f, 10.4f), nearLanding, "LandingNW → S_HNW");
            if (Passed == false) yield break;
            yield return Leap(nearIsland, new Vector3(-4.2f, 0f, 4.2f), "S_HNW → island", run ? nearLanding : (Vector3?)null);
            if (Passed == false) yield break;
            ReportH($"NH: {NightHJumps} jumps landed in {NightHJumpAttempts} attempts, falls {Mirrors.FallCount - falls}");
            Check(IsNight && Night.SwitchCount == switches && Mathf.Abs(m_Motor.FeetPosition.x) <= 5f && Mathf.Abs(m_Motor.FeetPosition.z) <= 5f,
                $"back on the island at night (feet {m_Motor.FeetPosition})");
        }

        /// <summary>Metres of the straight line a → b without floor under it (0.05 m steps, any collider counts).</summary>
        static float Gap(Vector3 a, Vector3 b)
        {
            float gap = 0f;
            const float step = 0.05f;
            int n = Mathf.CeilToInt(Vector3.Distance(a, b) / step);
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                if (!Physics.Raycast(p + Vector3.up * 0.45f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)) gap += step;
            }
            return gap;
        }

        /// <summary>
        /// From <paramref name="from"/> a running jump toward <paramref name="to"/> (same height): 1.2 m run-up, full
        /// forward input, jump at the take-off point, let go on landing. A fall puts the player back on the island (Pit_H's
        /// return spot): the first leg (from the island) is tried again, up to three times; a fall on a later leg fails.
        /// </summary>
        IEnumerator Leap(Vector3 from, Vector3 to, string what, Vector3? runUpAt = null)
        {
            bool fromIsland = Mathf.Abs(from.x) <= 5f && Mathf.Abs(from.z) <= 5f;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                NightHJumpAttempts++;
                int falls = Mirrors.FallCount;
                Vector3 dir = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
                // a run-up on the shadow itself (it may be too narrow 1.2 m behind the take-off across its width)
                Vector3 runUp = runUpAt ?? from - dir * 1.2f;
                if (runUpAt.HasValue) dir = Vector3.ProjectOnPlane(to - runUp, Vector3.up).normalized;
                yield return WalkTo(runUp, 0.12f, 8f);
                bool jumped = false;
                float end = Time.time + 4f;
                while (Time.time < end && Mirrors.FallCount == falls)
                {
                    if (jumped && m_Motor.IsGrounded) break;
                    float angle = TurnToward(dir);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 15f ? Vector2.up : Vector2.zero;
                    if (!jumped && m_Motor.IsGrounded && Vector3.Dot(m_Motor.FeetPosition - from, dir) > -0.05f)
                    {
                        m_Motor.RequestJump();
                        jumped = true;
                        yield return Wait(0.15f); // off the ground before looking for the landing
                        continue;
                    }
                    yield return null;
                }
                m_Motor.MoveInput = Vector2.zero;
                yield return Until(() => Mirrors.FallCount > falls || (m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f), 4f);
                bool fell = Mirrors.FallCount > falls;
                if (fell) yield return Until(() => m_Motor.IsGrounded, 4f);
                float miss = Vector3.ProjectOnPlane(to - m_Motor.FeetPosition, Vector3.up).magnitude;
                ReportH($"NH jump {what} attempt {attempt}: {(fell ? "FELL, put back" : "landed")} at {m_Motor.FeetPosition} " +
                        $"({miss:0.00} m from the aim {to}), run-up {runUp}, take-off {from}");
                if (!fell && Mathf.Abs(m_Motor.FeetPosition.y) < 0.1f)
                {
                    NightHJumps++;
                    yield return WalkTo(to, 0.12f, 4f);
                    yield break;
                }
                if (!fromIsland) { Check(false, $"{what}: fell on attempt {attempt}"); yield break; }
                yield return Wait(0.5f);
            }
            Check(false, $"{what}: no landing in three attempts");
        }

        /// <summary>Night route north (zone_h.py): the island crank to 56 (north moon window, S_HN_N), over to the north
        /// platform and through Socket_H1_N into N1 (not the hall: still night). Zone N's night is TODO.</summary>
        IEnumerator SegNN()
        {
            if (!Check(IsNight && InRoom("Room_H1"), "in the hall at night")) yield break;
            int switches = Night.SwitchCount;
            yield return ToIslandAnywhere();
            if (Passed == false) yield break;
            yield return TurnMirror("M_H", "Crank_H_Island", IslandCrankStand, MoonNorth);
            if (Passed == false) yield break;
            ShadowSurface north = Mirrors.Surface("S_HN_N");
            int solid = 0;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            if (north != null)
                for (float x = -3.45f; x < 4f; x += 0.1f)
                    for (float z = 5.05f; z < 11f; z += 0.1f)
                        if (north.IsSolidAt(new Vector3(x, 0f, z)))
                        {
                            solid++;
                            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
                        }
            ReportH($"NN: S_HN_N at {MoonNorth}: fog {north?.IsFog}, light {Mirrors.Mirror("M_H").HasLight}, {solid} solid 0.1 m cells, x {x0:0.00}..{x1:0.00}, z {z0:0.00}..{z1:0.00}");
            if (!Check(north != null && !north.IsFog && solid > 0, "56: the shadow lies over S_HN_N")) yield break;
            yield return OverBridge(new Vector3(0f, 0f, 12.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_N", "Room_N1");
            if (Passed == false) yield break;
            foreach (string lockDoor in new[] { "Socket_N1_N", "Socket_N2_N", "Socket_N3_N" })
                if (!Check(G.IsPowered(lockDoor), lockDoor + " open at night (latched)")) yield break;
            Check(IsNight && Night.SwitchCount == switches, "N1 at night");
        }

        // ---------------------------------------------------------------------------------------- S at night

        /// <summary>F_S3's ramp (zone_s.py, reworked 2026-11-27): across the view, S1-local (3, 0, −10) → (−4, 6, −10),
        /// width 1.6, 40.60°, onto S1_MoonLedge (x −6..−4, z −11.5..−8.5, top 6); S1 at (0, −6, −84).</summary>
        static readonly Vector3 RampFoot = new Vector3(3f, -6f, -94f), RampTop = new Vector3(-4f, 0f, -94f);
        /// <summary>Where the walk up starts / the walk down ends: on the floor 1.5 m before the ramp's foot, on its line.</summary>
        static readonly Vector3 RampApproach = new Vector3(4.5f, -6f, -94f);
        /// <summary>Star_S's trigger on S1_MoonLedge (S1-local (−5, 6, −10), 1.5 × 1.5).</summary>
        static readonly Vector3 StarSSpot = new Vector3(-5f, 0f, -94f);

        IEnumerator SegNS()
        {
            if (!Check(IsNight && InRoom("Room_H1"), "in the hall at night")) yield break;
            int switches = Night.SwitchCount;
            AnamorphFigure ramp = Figures.Figure("F_S3");
            if (!Check(ramp != null && !ramp.IsReal, "F_S3 not revealed yet")) yield break;
            if (!Check(Figures.Figure("F_S1").IsReal && Figures.Figure("F_S2").IsReal, "the entrance's day figures are revealed (day line)")) yield break;
            yield return RunPath(20f, new Vector3(0f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_S", "Room_S4");
            if (Passed == false) yield break;
            if (!Check(IsNight && Night.SwitchCount == switches, "S4 is not the hall: still night")) yield break;
            yield return Go("Socket_S4_1", "Room_S3");
            if (Passed == false) yield break;
            // down the stair and over F_S2 (a day figure: solid by night too) to the well's floor
            yield return RunPath(25f, new Vector3(0f, 0f, -31.4f), new Vector3(0f, -3f, -39.1f), new Vector3(0f, -3f, -45.1f),
                new Vector3(0f, -6f, -53f));
            if (Passed == false) yield break;
            yield return Go("Socket_S3_1", "Room_S2");
            if (Passed == false) yield break;
            yield return Go("Socket_S2_1", "Room_S1");
            if (Passed == false) yield break;
            if (!Check(IsNight, "the yard at night")) yield break;

            // just inside the north door, looking south: the night pieces close into the ramp
            yield return Align("F_S3");
            if (Passed == false) yield break;
            if (!Check(ramp.IsSolid, $"F_S3 real and solid (distance {ramp.LastDistance:0.00} m, angle {ramp.LastAngle:0.0}°)")) yield break;
            ReportRamp($"NS: F_S3 aligned at feet {m_Motor.FeetPosition}, distance {ramp.LastDistance:0.000} m, angle {ramp.LastAngle:0.00}°");
            yield return Nav(RampApproach);
            if (Passed == false) yield break;
            yield return RampWalk(RampApproach, StarSSpot, "NS ramp up", RampFoot, RampTop);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_S"), 2f);
            if (!Check(Night.Stars.Contains("Star_S"), $"on S1_MoonLedge at night: Star_S (feet {m_Motor.FeetPosition})")) yield break;
            yield return RampWalk(StarSSpot, RampApproach, "NS ramp down", RampFoot, RampTop);
            if (Passed == false) yield break;

            // home: back through the entrance (F_S2 up the well), into the hall by the south door = day, crypt dip = night
            yield return Nav(new Vector3(0f, -6f, -71.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_S1_1", "Room_S2");
            if (Passed == false) yield break;
            yield return Go("Socket_S2_2", "Room_S3");
            if (Passed == false) yield break;
            yield return RunPath(25f, new Vector3(0f, -6f, -53f), new Vector3(0f, -3f, -45.1f), new Vector3(0f, -3f, -39.1f),
                new Vector3(0f, 0f, -31.4f));
            if (Passed == false) yield break;
            yield return Go("Socket_S3_2", "Room_S4");
            if (Passed == false) yield break;
            yield return Go("Socket_S4_2", "Room_H1");
            if (Passed == false) yield break;
            if (!Check(LevelTime.LevelCurrent == TimeOfDay.Day && Night.LastSwitchVia == "Socket_H1_S", "into the hall by the south door: day")) yield break;
            yield return CryptDip();
        }

        void ReportRamp(string line) { RampReport.Add(line); Step(line); }

        /// <summary>
        /// Straight up / down the F_S3 ramp at walking speed, measuring what a player would feel on the plank (between its
        /// foot and top): frames not grounded, horizontal speed, climb rate from the feet's height, lateral drift from the
        /// ramp's centre line (half-width 0.8), and whether the step from the plank's top onto the ledge is clean.
        /// </summary>
        IEnumerator RampWalk(Vector3 from, Vector3 to, string what, Vector3 rampFoot, Vector3 rampTop, Func<bool> stop = null, float halfWidth = 0.8f)
        {
            int falls = Mirrors.FallCount;
            float t0 = Time.time, end = Time.time + 15f;
            int frames = 0, airborne = 0, airRun = 0, longestAir = 0, stalls = 0;
            float minH = float.MaxValue, maxH = 0f, minClimb = float.MaxValue, maxClimb = float.MinValue, maxLat = 0f;
            string spike = "";
            Vector3 axis = Vector3.ProjectOnPlane(rampTop - rampFoot, Vector3.up);
            float length = axis.magnitude;
            axis /= length;
            Vector3 side = Vector3.Cross(Vector3.up, axis); // + = right when walking up
            Vector3 dir = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float lastY = m_Motor.FeetPosition.y;
            while (Time.time < end && Mirrors.FallCount == falls)
            {
                Vector3 feet = m_Motor.FeetPosition;
                Vector3 left = Vector3.ProjectOnPlane(to - feet, Vector3.up);
                if (left.magnitude < 0.2f || (stop != null && stop())) break;
                float angle = TurnToward(dir);
                float lateral = Vector3.Dot(feet - rampFoot, side); // off the centre line
                Vector2 input = Mathf.Abs(angle) < 20f ? Vector2.up : Vector2.zero;
                input.x = Mathf.Clamp(-lateral / 0.3f, -1f, 1f) * Mathf.Sign(Vector3.Dot(side, right));
                m_Motor.MoveInput = left.magnitude < 0.8f ? input * Mathf.Clamp(left.magnitude / 0.8f, 0.25f, 1f) : input;
                yield return null;
                Vector3 now = m_Motor.FeetPosition;
                float along = Vector3.Dot(now - rampFoot, axis);
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                float climb = (now.y - lastY) / dt;
                lastY = now.y;
                if (along < 0.2f || along > length - 0.2f) continue;
                frames++;
                if (!m_Motor.IsGrounded) { airborne++; airRun++; longestAir = Mathf.Max(longestAir, airRun); } else airRun = 0;
                float h = Vector3.ProjectOnPlane(m_Motor.Velocity, Vector3.up).magnitude;
                if (h < 1f) stalls++;
                minH = Mathf.Min(minH, h); maxH = Mathf.Max(maxH, h);
                if (Mathf.Abs(climb) > Mathf.Max(Mathf.Abs(maxClimb), Mathf.Abs(minClimb)) && Mathf.Abs(climb) > 4f)
                    spike = $"; largest climb {climb:0.00} m/s at {along:0.00} m along (feet {now}, dy {climb * dt:0.000} m, under: {Under(now)})";
                minClimb = Mathf.Min(minClimb, climb); maxClimb = Mathf.Max(maxClimb, climb);
                maxLat = Mathf.Max(maxLat, Mathf.Abs(Vector3.Dot(now - rampFoot, side)));
            }
            m_Motor.MoveInput = Vector2.zero;
            bool stopped = stop != null && stop();
            if (!stopped) yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 2f);
            float slope = Mathf.Atan2(rampTop.y - rampFoot.y, length) * Mathf.Rad2Deg;
            ReportRamp($"{what} ({slope:0.00}°){(stopped ? " [stopped: goal]" : "")}: {Time.time - t0:0.00} s, plank frames {frames}, not grounded {airborne} (longest run {longestAir}), " +
                       $"slow (< 1 m/s) {stalls}, horizontal speed {minH:0.00}..{maxH:0.00} m/s, climb rate {minClimb:0.00}..{maxClimb:0.00} m/s, " +
                       $"lateral drift ≤ {maxLat:0.000} m (half-width {halfWidth:0.0}, capsule r {CapsuleRadius:0.00}), falls {Mirrors.FallCount - falls}, end {m_Motor.FeetPosition}{spike}");
            Vector3 miss = Vector3.ProjectOnPlane(to - m_Motor.FeetPosition, Vector3.up);
            if (stopped) { Check(Mirrors.FallCount == falls, $"{what}: no fall before the goal"); yield break; }
            Check(Mirrors.FallCount == falls && miss.magnitude < 0.5f && Mathf.Abs(m_Motor.FeetPosition.y - to.y) < 0.15f,
                $"walked the ramp {what} to {to} (at {m_Motor.FeetPosition})");
        }

        /// <summary>From the hall's south platform (by day): into D1 through the crypt door and straight back = night.</summary>
        IEnumerator CryptDip()
        {
            yield return RunPath(20f, new Vector3(11f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_D", "Room_D1");
            if (Passed == false) yield break;
            yield return Go("Socket_D1_N", "Room_H1");
            if (Passed == false) yield break;
            Check(IsNight && Night.LastSwitchVia == "Socket_H1_D", "in again by the crypt door: night");
        }

        // ---------------------------------------------------------------------------------------- W at night

        static readonly Vector3 CubeStand = new Vector3(-125.5f, 12f, -0.5f);

        IEnumerator SegNW()
        {
            yield return HallToWingAtNight("W");
            if (Passed == false) yield break;
            RoomShell cube = Shell("Room_W3");
            LightSensor moon = Sensor("Moon_W3");
            if (!Check(moon != null, "W3 has Moon_W3")) yield break;
            if (cube.Pose.Index == 0)
            {
                // the wing as the level starts it (a robot start, or a player who reset it): up the terraces into W3
                yield return WUpToCube();
                if (Passed == false) yield break;
                if (!Check(InRoom("Room_W3") && !moon.IsActive, "W3 at its start pose, Moon_W3 dark")) yield break;
                // the day's answer (X−, skylight up): the moon hits the north wall, not the inverted moon disc
                yield return RotateAbout(RotationAxis.X, -1, CubeStand);
                if (Passed == false) yield break;
            }
            else
            {
                // after the day line (W3 left south-wall-down, W3_S open, the first lock latched): the day's shortcut
                // backwards (solver, lead 2026-11-26): W1_S → W4, W4_N → W3_S, up out of W3's floor hatch
                if (!Check(cube.Pose.Index == 11 && !G.IsConcealed("Socket_W3_S"), $"W3 as the day line left it (pose {cube.Pose.Index}, W3_S open)")) yield break;
                yield return Door("Socket_W1_S", "Room_W4");
                if (Passed == false) yield break;
                if (!Check(G.IsPowered("Socket_W4_E"), "W4_E stays powered at night (Sensor_W4 latched)")) yield break;
                DoorFrame hatch = m_Graph.FrameOf("Socket_W3_S");
                Vector3 c = hatch.Center;
                RoomLayout cubeLayout = m_Graph.Layout.Room("Room_W3");
                Vector3 centre = cubeLayout.position + Vector3.up * (cubeLayout.size.y * 0.5f); // the rotation pivot
                Vector3 inward = Vector3.ProjectOnPlane(centre - c, Vector3.up);
                inward.y = 0f;
                Vector3 land = new Vector3(c.x, 12f, c.z) + (inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward) * 1.6f;
                Step($"W3_S in pose 11: {hatch.Class} at {c}; landing aim {land}");
                DoorFrame w4n = m_Graph.FrameOf("Socket_W4_N");
                Vector3 approach = w4n.Center - w4n.Normal * 1.5f;
                approach.y = m_Motor.FeetPosition.y;
                yield return Nav(approach);
                if (Passed == false) yield break;
                yield return Cross("Socket_W4_N", "Room_W3", land);
                if (Passed == false) yield break;
                yield return Wait(0.5f);
                Step($"up through W3_S: feet {m_Motor.FeetPosition}, grounded {m_Motor.IsGrounded}, room {PlayerRoomId}");
                if (!Check(InRoom("Room_W3") && m_Motor.IsGrounded && Mathf.Abs(m_Motor.FeetPosition.y - 12f) < 0.1f,
                        $"up out of W3's floor hatch onto its floor (feet {m_Motor.FeetPosition}, room {PlayerRoomId})")) yield break;
            }
            // pose 11 = the day's X−: the moon lands on the north wall, not on the disc
            if (WrongXMinusOnlyInW3)
            {
                yield return Wait(1.5f);
                if (!Check(!moon.IsActive && !Night.Stars.Contains("Star_W"), $"X− alone (pose {cube.Pose.Index}): Moon_W3 dark, no star")) yield break;
            }
            // flip it over: the skylight looks at the low moon and lands on the disc
            yield return RotateAbout(RotationAxis.X, -1, CubeStand);
            if (Passed == false) yield break;
            yield return WaitForBeam("Moon_W3", true);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_W"), 2f);
            if (!Check(Night.Stars.Contains("Star_W"), $"W3 upside down (pose {cube.Pose.Index}): Moon_W3 lit = Star_W")) yield break;

            // home: one X+ back to south-wall-down, the pose figure opens the hatch, the day's shortcut to the hall
            yield return RotateAbout(RotationAxis.X, +1, CubeStand);
            if (Passed == false) yield break;
            if (!Check(cube.Pose.Index == 11, $"W3 back to pose 11, got {cube.Pose.Index}")) yield break;
            if (!Check(Night.Stars.Contains("Star_W"), "the star stays lit")) yield break;
            if (G.IsConcealed("Socket_W3_S")) yield return Align("F_W5");
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_W4_E", true); // the first lock's latch: Sensor_W4 is dark at night
            if (Passed == false) yield break;
            yield return RunPath(10f, new Vector3(-126.5f, 12f, -1f));
            if (Passed == false) yield break;
            yield return Go("Socket_W3_S", "Room_W4", new Vector3(-126f, 12f, -8.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_W4_E", "Room_W1");
            if (Passed == false) yield break;
            yield return HomeThroughWingDoor("Socket_W1_E");
            if (Passed == false) yield break;
            yield return HomeAtNight("W");
        }

        // ---------------------------------------------------------------------------------------- E at night

        /// <summary>E4 mid-room: ≥ 1.6 m from every wall even at ×½ (doorway zones), as the day run stands to scale.</summary>
        static readonly Vector3 E4Stand = new Vector3(56f, 0f, -23.6f);

        IEnumerator SegNE()
        {
            yield return HallToWingAtNight("E");
            if (Passed == false) yield break;
            RoomShell e4 = Shell("Room_E4");
            LightSensor disc = Sensor("Sensor_E1_Moon");
            if (!Check(disc != null && disc.IsActive, "at night the moon through Moon_E1 lights the disc")) yield break;
            yield return Go("Socket_E1_E", "Room_E2");
            if (Passed == false) yield break;
            yield return Go("Socket_E2_S", "Room_E4");
            if (Passed == false) yield break;
            yield return Nav(E4Stand);
            if (Passed == false) yield break;
            OnE4Scale?.Invoke(this, ScaleLevel.One);
            if (WrongScalesInE4)
            {
                yield return Wait(1f);
                if (!Check(disc.IsActive && !Night.Stars.Contains("Star_E"), "E4 ×1: the disc stays lit, no star")) yield break;
                yield return ScaleTo(ScaleLevel.Half);
                if (Passed == false) yield break;
                OnE4Scale?.Invoke(this, ScaleLevel.Half);
                yield return Wait(1f);
                if (!Check(disc.IsActive && !Night.Stars.Contains("Star_E"), "E4 ×½: the disc stays lit, no star")) yield break;
                yield return ScaleTo(ScaleLevel.One);
                if (Passed == false) yield break;
            }
            yield return ScaleTo(ScaleLevel.Double);
            if (Passed == false) yield break;
            OnE4Scale?.Invoke(this, ScaleLevel.Double);
            yield return WaitForBeam("Sensor_E1_Moon", false);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_E"), 2f);
            if (!Check(Night.Stars.Contains("Star_E"), "E4 ×2 eclipses the moon: Star_E")) yield break;
            yield return ScaleTo(ScaleLevel.One);
            if (Passed == false) yield break;
            yield return WaitForBeam("Sensor_E1_Moon", true);
            if (Passed == false) yield break;
            if (!Check(Night.Stars.Contains("Star_E") && e4.CurrentScale == ScaleLevel.One, "back to ×1: the disc is lit again, the star stays")) yield break;
            yield return Door("Socket_E4_N", "Room_E2");
            if (Passed == false) yield break;
            yield return Door("Socket_E2_W", "Room_E1");
            if (Passed == false) yield break;
            yield return HomeThroughWingDoor("Socket_E1_W");
            if (Passed == false) yield break;
            yield return HomeAtNight("E");
        }
    }
}
