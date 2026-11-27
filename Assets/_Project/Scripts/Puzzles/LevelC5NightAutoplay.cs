using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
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
    /// <item><c>ND</c>: from the hall at night down the crypt, reveal the night bridge F_D_N, over the 0.8 m slit, stand
    /// under D3's moon patch (Star_D), back over the bridge and up the well into the hall (still night: the crypt door).</item>
    /// <item><c>NW</c> / <c>NE</c>: to the wing at night, zone reset (the wing back to its level start; time and latches
    /// kept), the night task (W: W3 flipped to 180° lights Moon_W3 = Star_W; E: E4 ×2 eclipses Moon_E1 = Star_E, back
    /// to ×1), home through the wing door (= day), then night again by the crypt door.</item>
    /// <item><c>NS</c>, <c>NH</c>, <c>NN</c>, <c>NEnd</c>: TODO — zones S, H, N and the night ending are still being
    /// designed (P3); the segments only log.</item>
    /// </list>
    /// <para>TODO(H night): the hall's night routes to the wings (F_HW_N / F_HE_N, Level_C5_Night_v0.1 §3.2) are not in
    /// the level yet, so <see cref="ToWingAtNight"/> teleports to the wing's checkpoint (a teleport never switches the
    /// time, §1.3). Replace it with the walk once zone H's night geometry lands.</para>
    /// <para>Robots: <see cref="LevelC5MonumentAutoplay.StartAt"/> = "ND" / "NW" / "NE" starts there instead of the day
    /// line. The caller must have latched the three locks (a robot restores them as a checkpoint load would); the run
    /// then gets the night by play: from the top of the crypt well through the crypt door into the hall.</para>
    /// </summary>
    public class LevelC5NightAutoplay : LevelC5MonumentAutoplay
    {
        public override float TimeoutSeconds => 3600f;

        public static readonly string[] NightSegments = { "Day", "ND", "NW", "NE", "NS", "NH", "NN", "NEnd" };
        public static readonly string[] Locks = { "Sensor_W4", "Plate_E5", "D3_Sensor" };

        /// <summary>W wrong route: after one X− turn (the day's pose) wait and check Moon_W3 stays dark, no star.</summary>
        public bool WrongXMinusOnlyInW3 { get; set; }
        /// <summary>E wrong route: E4 at ×1 and at ×½ give no star (Moon_E1 still lit), before the ×2 eclipse.</summary>
        public bool WrongScalesInE4 { get; set; }
        /// <summary>D wrong route: without revealing F_D_N, walk off the near bank into the dark chasm (no bridge: a fall).</summary>
        public bool WrongStepIntoDarkChasm { get; set; }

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
                yield return NightByTheCryptDoor();
                if (Passed == false) yield break;
            }
            var steps = new Dictionary<string, Func<IEnumerator>>
            {
                ["Day"] = SegDay, ["ND"] = SegND, ["NW"] = SegNW, ["NE"] = SegNE,
                ["NS"] = () => Todo("NS", "zone S night (F_S3, Star_S) not designed yet"),
                ["NH"] = () => Todo("NH", "zone H night (H1_LandingNW, S_HNW, Star_H) not designed yet"),
                ["NN"] = () => Todo("NN", "zone N night (F_N_N, the star dial) not designed yet"),
                ["NEnd"] = () => Todo("NEnd", "night ending (nightGoal) not in the level yet"),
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

        IEnumerator Todo(string segment, string why)
        {
            Step($"TODO {segment}: {why}");
            yield break;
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

        /// <summary>The crypt's 0.8 m slit plank F_D_N runs z −7 .. 6.8 (+0.3 overhang each end) along x = SlitX.</summary>
        static readonly Vector3 SlitNear = new Vector3(SlitX, -16f, -8.6f), SlitFar = new Vector3(SlitX, -16f, 9.0f);
        /// <summary>Star_D: the trigger under D3's moon patch (D3-local (0.4, 0, 2.3), D3 at (0, −20, 22)).</summary>
        static readonly Vector3 StarDSpot = new Vector3(0.4f, -20f, 24.3f);

        IEnumerator SegND()
        {
            if (!Check(IsNight && InRoom("Room_H1"), "in the hall at night")) yield break;
            int switches = Night.SwitchCount;
            AnamorphFigure bridge = Figures.Figure("F_D_N");
            ShadowSurface strip = Mirrors.Surface("S_D");
            if (!Check(bridge != null && !bridge.IsReal, "F_D_N not revealed yet")) yield break;
            if (m_Motor.FeetPosition.z > -12.5f) // not on the south platform (robot start lands there anyway)
                yield return RunPath(20f, new Vector3(11f, 0f, -13.5f));
            if (Passed == false) yield break;
            yield return Go("Socket_H1_D", "Room_D1");
            if (Passed == false) yield break;
            if (!Check(IsNight, "the crypt at night")) yield break;
            yield return DDescend();
            if (Passed == false) yield break;

            // no moon reaches M_D at any hour: the light-rule surface is fog, the day's strip is gone
            if (!Check(!Mirrors.Mirror("M_D").HasLight && strip.IsFog, "night: the crypt mirror catches no moonlight, S_D is fog")) yield break;
            for (float z = -6.5f; z <= 6.5f; z += 1f)
                if (!Check(!strip.IsSolidAt(new Vector3(SlitX, -16f, z)), $"no strip over the chasm at z {z:0.0}")) yield break;
            yield return Nav(SlitNear);
            if (Passed == false) yield break;
            if (WrongStepIntoDarkChasm)
            {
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
                if (!Check(Mirrors.FallCount == falls + 1 && !bridge.IsReal,
                        $"without F_D_N there is no bridge: one fall (falls {Mirrors.FallCount - falls}, feet {m_Motor.FeetPosition})")) yield break;
                yield return Wait(0.5f);
                if (!Check(IsNight && Night.SwitchCount == switches, "the pit return keeps the night")) yield break;
                Step($"put back at {m_Motor.FeetPosition} (room {PlayerRoomId})");
                yield return Nav(SlitNear);
                if (Passed == false) yield break;
            }
            yield return Align("F_D_N");
            if (Passed == false) yield break;
            if (!Check(bridge.IsSolid, "F_D_N real and solid at night")) yield break;
            yield return Nav(SlitNear);
            if (Passed == false) yield break;
            yield return WalkSlit(SlitFar, 0);
            if (Passed == false) yield break;
            yield return NavGo("Socket_D2_N", "Room_D3");
            if (Passed == false) yield break;
            yield return Nav(StarDSpot, 0.2f);
            if (Passed == false) yield break;
            yield return Until(() => Night.Stars.Contains("Star_D"), 2f);
            if (!Check(Night.Stars.Contains("Star_D"), $"under D3's moon patch at night: Star_D (feet {m_Motor.FeetPosition})")) yield break;

            yield return Go("Socket_D3_S", "Room_D2");
            if (Passed == false) yield break;
            yield return Nav(SlitFar);
            if (Passed == false) yield break;
            yield return WalkSlit(SlitNear, 1);
            if (Passed == false) yield break;
            yield return DAscend();
            if (Passed == false) yield break;
            Check(InRoom("Room_H1") && IsNight && Night.SwitchCount == switches, "back in the hall by the crypt door: still night, no switch");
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
        /// TODO(H night): until zone H's night bridges F_HW_N / F_HE_N exist, a teleport to the wing's checkpoint stands in
        /// for the walk (a teleport never switches the time). Then a zone reset puts the wing back to its level start, as a
        /// player who comes back for the star would (time and latches are kept, §4.8).
        /// </summary>
        IEnumerator ToWingAtNight(string zone)
        {
            if (!Check(IsNight, $"to zone {zone} at night")) yield break;
            (Vector3 feet, float yaw, string room) = zone == "W" ? (new Vector3(-44f, 0f, 0f), -90f, "Room_W2") : (new Vector3(34f, 0f, 0f), 90f, "Room_E1");
            Step($"TODO(H night): teleport to cp_{zone.ToLowerInvariant()} instead of the hall's night route");
            m_Motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));
            yield return Wait(0.5f);
            if (!Check(InRoom(room) && m_Motor.IsGrounded, $"on cp_{zone.ToLowerInvariant()} (room {PlayerRoomId}, feet {m_Motor.FeetPosition})")) yield break;
            int resets = m_Puzzle.ZoneResetCount, switches = Night.SwitchCount;
            m_Puzzle.RequestZoneReset();
            yield return Until(() => m_Puzzle.ZoneResetCount > resets && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending, 5f);
            yield return Wait(0.5f);
            if (!Check(m_Puzzle.ZoneResetCount == resets + 1 && InRoom(room), $"zone {zone} reset (room {PlayerRoomId})")) yield break;
            Check(IsNight && Night.SwitchCount == switches && AllLatched, "a zone reset keeps the night and the latches");
        }

        /// <summary>
        /// Home from a wing (in the hall by day, on that wing's platform): its crank sets the hub mirror to the wing's hour
        /// if needed, over the shadow bridge to the island, south to the crypt door, into D1 and straight back = night.
        /// </summary>
        IEnumerator BackToNight(string zone)
        {
            bool west = zone == "W";
            string crank = west ? "Crank_H_W" : "Crank_H_E";
            Vector3 stand = west ? new Vector3(-13.5f, 0f, 1.2f) : new Vector3(13.5f, 0f, -1.2f);
            float yaw = west ? HubWest : HubEast;
            Vector3 island = west ? new Vector3(-2.5f, 0f, -0.5f) : new Vector3(2.5f, 0f, 0.5f);
            if (!AtYaw(Mirrors.Mirror("M_H"), yaw)) yield return TurnMirror("M_H", crank, stand, yaw);
            if (Passed == false) yield break;
            yield return OverBridge(island);
            if (Passed == false) yield break;
            yield return SegHD();
            if (Passed == false) yield break;
            if (!Check(IsNight == false, "D1 is not the hall: still day")) yield break;
            yield return Go("Socket_D1_N", "Room_H1");
            if (Passed == false) yield break;
            Check(IsNight && Night.LastSwitchVia == "Socket_H1_D", "in again by the crypt door: night");
        }

        IEnumerator HomeThroughWingDoor(string wingDoor)
        {
            int switches = Night.SwitchCount;
            yield return Go(wingDoor, "Room_H1");
            if (Passed == false) yield break;
            string arrival = G.PartnerOf(wingDoor); // the switch is logged with the hall-side socket
            Check(LevelTime.LevelCurrent == TimeOfDay.Day && Night.SwitchCount == switches + 1 && Night.LastSwitchVia == arrival,
                $"home through {wingDoor}: day ({LevelTime.LevelCurrent}, via {Night.LastSwitchVia})");
        }

        // ---------------------------------------------------------------------------------------- W at night

        static readonly Vector3 CubeStand = new Vector3(-125.5f, 12f, -0.5f);

        IEnumerator SegNW()
        {
            yield return ToWingAtNight("W");
            if (Passed == false) yield break;
            yield return WUpToCube();
            if (Passed == false) yield break;
            RoomShell cube = m_Graph.PlayerRoom;
            LightSensor moon = Sensor("Moon_W3");
            if (!Check(cube.RoomId == "Room_W3" && cube.Pose.Index == 0 && moon != null && !moon.IsActive, "W3 at its start pose, Moon_W3 dark")) yield break;

            // the day's answer (X−, skylight up): the moon hits the north wall, not the inverted moon disc
            yield return RotateAbout(RotationAxis.X, -1, CubeStand);
            if (Passed == false) yield break;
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
            yield return Align("F_W5");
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
            yield return BackToNight("W");
        }

        // ---------------------------------------------------------------------------------------- E at night

        /// <summary>E4 mid-room: ≥ 1.6 m from every wall even at ×½ (doorway zones), as the day run stands to scale.</summary>
        static readonly Vector3 E4Stand = new Vector3(56f, 0f, -23.6f);

        IEnumerator SegNE()
        {
            yield return ToWingAtNight("E");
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
            yield return BackToNight("E");
        }
    }
}
