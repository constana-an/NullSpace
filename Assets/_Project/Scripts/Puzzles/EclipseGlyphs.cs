using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// The east wing's eclipse clue (user 2026-11-29). E1's moon disc (<c>Sensor_E1_Moon</c>) earns its night star only
    /// when E4, two rooms away, is scaled up into the moonlight's path; where the player looks and where they act are
    /// far apart. The same crescent, cut into the stone, is set beside the disc in E1 and on E4's wall that faces E1's moon window, and
    /// the E4 crescent's groove flashes moon white when the disc goes dark at night while E4 is at ×2 (not on the
    /// immediate recompute of a time switch, load or restore). It repeats on every eclipse, also once the star is lit. The player still has to work out how to block the light; doing it
    /// right is now visible on the spot.
    /// c5-p0 P0-5 (user 2026-11-30): at night the E4 crescent is also a steady remote readout of the disc: it glows moon
    /// white (<see cref="ReadoutLit"/>) while the moon reaches the disc and is dark while the disc is dark, easing between
    /// the two (<see cref="ReadoutEaseSeconds"/>). While E4 is scaling it follows the room's live size: growing past ×1
    /// toward ×2 dims it (the eclipse closing in), shrinking back from ×2 brightens it; ×1 and ×½ stay lit, so the player
    /// sees on the spot why those sizes give no star. Display only: the sensor, its debounce and the star rule are
    /// untouched; the success flash plays over the readout.
    /// Runtime only (added by <see cref="PuzzleDirector"/> for the levels in <see cref="For"/>): renderers without
    /// colliders, children of their room shells (E4's scales with the room), nothing in scene data, JSON or compiled
    /// rooms.
    /// </summary>
    public sealed class EclipseGlyphs : MonoBehaviour
    {
        /// <summary>One crescent: a room, a point on an interior wall face (room-local, metres), the face's inward normal.</summary>
        public struct Glyph
        {
            public string RoomId;
            public Vector3 Position, Normal;
            public float Radius;
        }

        public sealed class Setup
        {
            public string SensorId;
            /// <summary>Beside the watched disc.</summary>
            public Glyph Watch;
            /// <summary>Where the eclipse is made: flashes on success.</summary>
            public Glyph Act;
        }

        /// <summary>
        /// Chapter 5: E1 is 20 × 7 × 9 m, its east wall at x = +10 holds <c>Moon_E1</c> (z = −3.6) and the disc lies on the
        /// floor at (9.23, 0, −2.05); the crescent is on that wall behind the disc,
        /// under the window's sill (y 1.4), between the frame of the door at z = 0 and the moon window. E4 is 8 × 6 × 8 m; the moon ray
        /// that ×2 cuts reaches E4 from the west (toward E1), so the crescent is on E4's west wall, clear of its red door
        /// (z −2.6 … −0.4).
        /// </summary>
        public static readonly Setup Monument = new Setup
        {
            SensorId = "Sensor_E1_Moon",
            Watch = new Glyph { RoomId = "Room_E1", Position = new Vector3(10f, 0.75f, -2.4f), Normal = Vector3.left, Radius = 0.3f },
            Act = new Glyph { RoomId = "Room_E4", Position = new Vector3(-4f, 3.1f, 2.0f), Normal = Vector3.right, Radius = 0.45f },
        };

        public static Setup For(string levelId) => levelId == "Level_C5_Monument" ? Monument : null;

        /// <summary>Length of the flash: two pulses.</summary>
        public const float FlashSeconds = 1.4f;

        /// <summary>The disc went dark at night through play (tests).</summary>
        public static event Action Flashed;

        public MeshRenderer WatchGlyph { get; private set; }
        public MeshRenderer ActGlyph { get; private set; }
        public int FlashCount { get; private set; }
        public bool Flashing => m_FlashLeft > 0f;
        /// <summary>0..1 brightness of the E4 crescent right now.</summary>
        public float FlashLevel { get; private set; }
        /// <summary>The crescent's steady readout glow when the moon reaches the disc.</summary>
        public const float ReadoutLit = 0.4f;
        /// <summary>How fast the readout eases to a new state (s for a full swing).</summary>
        public const float ReadoutEaseSeconds = 0.5f;
        /// <summary>After a scale ends the sensor settles (debounce): hold the size-driven value this long at most.</summary>
        public const float ReadoutHoldSeconds = 0.6f;
        /// <summary>0..<see cref="ReadoutLit"/>: the readout right now (0 by day).</summary>
        public float ReadoutLevel { get; private set; }
        /// <summary>The readout's target right now (tests).</summary>
        public float ReadoutTarget { get; private set; }
        bool m_WasBusy, m_BusyCouldLight;
        float m_HoldLeft, m_HoldTarget;

        LightSensor m_Sensor;
        NullSpace.Rendering.BoulleeHallVariant m_WatchHall, m_ActHall;
        RoomShell m_Act;
        float m_FlashLeft;

        public static EclipseGlyphs Attach(GameObject host, RoomGraphManager graph, string levelId)
        {
            Setup setup = For(levelId);
            if (setup == null || graph == null) return null;
            LightSensor sensor = null;
            foreach (LightSensor s in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                if (s != null && s.Id == setup.SensorId) sensor = s;
            RoomShell watch = null, act = null;
            foreach (RoomShell r in graph.Rooms)
            {
                if (r == null) continue;
                if (r.RoomId == setup.Watch.RoomId) watch = r;
                if (r.RoomId == setup.Act.RoomId) act = r;
            }
            if (sensor == null || watch == null || act == null) return null;
            var glyphs = host.AddComponent<EclipseGlyphs>();
            glyphs.m_Sensor = sensor;
            glyphs.m_Act = act;
            glyphs.WatchGlyph = Make(watch, setup.Watch, WatchName);
            glyphs.ActGlyph = Make(act, setup.Act, ActName);
            glyphs.m_WatchHall = NightLockMarkers.FindHall(watch);
            glyphs.m_ActHall = NightLockMarkers.FindHall(act);
            sensor.ActiveChanged += glyphs.OnSensorChanged;
            return glyphs;
        }

        public const string WatchName = "EclipseGlyph_Watch", ActName = "EclipseGlyph_Act";

        /// <summary>The crescents' places in world space (scene generation measures the wall light there).</summary>
        public static List<MonumentGlyphs.Spot> Spots(string levelId, IEnumerable<RoomShell> rooms)
        {
            var spots = new List<MonumentGlyphs.Spot>();
            Setup setup = For(levelId);
            if (setup == null || rooms == null) return spots;
            foreach (RoomShell r in rooms)
            {
                if (r == null) continue;
                foreach ((Glyph g, string name) in new[] { (setup.Watch, WatchName), (setup.Act, ActName) })
                    if (r.RoomId == g.RoomId)
                        spots.Add(new MonumentGlyphs.Spot
                        {
                            Glyph = name, RoomId = r.RoomId,
                            Position = r.transform.TransformPoint(g.Position), Normal = r.transform.TransformDirection(g.Normal).normalized,
                        });
            }
            return spots;
        }

        static MeshRenderer Make(RoomShell room, Glyph glyph, string name)
        {
            Transform parent = room.transform.Find("Geometry") ?? room.transform;
            // The parent is the unscaled room frame's child; positions are authored in the room's local (×1) metres.
            Vector3 local = parent.InverseTransformPoint(room.transform.TransformPoint(glyph.Position));
            Vector3 normal = parent.InverseTransformDirection(room.transform.TransformDirection(glyph.Normal));
            Vector3 up = parent.InverseTransformDirection(room.transform.up);
            return MonumentGlyphs.Crescent(parent, name, glyph.Radius, local, normal, up, room.transform);
        }

        void OnDestroy()
        {
            if (m_Sensor != null) m_Sensor.ActiveChanged -= OnSensorChanged;
        }

        void OnSensorChanged(IPowerSource source, bool active)
        {
            m_HoldLeft = 0f; // the readout follows the settled sensor from now on
            if (active || m_Sensor == null || m_Sensor.LastChangeImmediate) return;
            if (LevelTime.LevelCurrent != TimeOfDay.Night) return;
            if (m_Act == null || m_Act.CurrentScale != ScaleLevel.Double) return; // dark for another reason (a box on the disc)
            FlashCount++;
            m_FlashLeft = FlashSeconds;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} eclipse_glyph level={(LevelInfo.Find() != null ? LevelInfo.Find().LevelId : "")} flash={FlashCount}");
            Flashed?.Invoke();
        }

        void Update()
        {
            MonumentGlyphs.SetNight(WatchGlyph, NightLockMarkers.WallNight(m_WatchHall));
            MonumentGlyphs.SetNight(ActGlyph, NightLockMarkers.WallNight(m_ActHall));
            float dt = Time.deltaTime;
            ReadoutTarget = Target(dt);
            ReadoutLevel = Mathf.MoveTowards(ReadoutLevel, ReadoutTarget, dt * ReadoutLit / ReadoutEaseSeconds);
            if (m_FlashLeft > 0f)
            {
                m_FlashLeft = Mathf.Max(0f, m_FlashLeft - dt);
                FlashLevel = Pulse(1f - m_FlashLeft / FlashSeconds);
            }
            else FlashLevel = 0f;
            float glow = Mathf.Max(ReadoutLevel, FlashLevel);
            if (!Mathf.Approximately(glow, MonumentGlyphs.GlowOf(ActGlyph))) MonumentGlyphs.SetGlow(ActGlyph, glow);
        }

        /// <summary>
        /// The readout's target: 0 by day; at night the settled disc (lit = <see cref="ReadoutLit"/>); while E4 scales,
        /// its live size (×1 or less = lit, ×2 = dark, in between = in between), when the disc was lit before the scale or
        /// the scale starts from ×2; just after the scale, that size-driven value until the sensor settles.
        /// </summary>
        float Target(float dt)
        {
            if (LevelTime.LevelCurrent != TimeOfDay.Night || m_Sensor == null || m_Act == null) { m_WasBusy = false; m_HoldLeft = 0f; return 0f; }
            if (m_Act.IsBusy)
            {
                if (!m_WasBusy) m_BusyCouldLight = m_Sensor.IsActive || m_Act.CurrentScale == ScaleLevel.Double;
                m_WasBusy = true;
                m_HoldTarget = m_BusyCouldLight ? SizeReadout(m_Act.transform.localScale.x) : 0f;
                return m_HoldTarget;
            }
            if (m_WasBusy) { m_WasBusy = false; m_HoldLeft = ReadoutHoldSeconds; }
            if (m_HoldLeft > 0f) { m_HoldLeft -= dt; return m_HoldTarget; }
            return m_Sensor.IsActive ? ReadoutLit : 0f;
        }

        /// <summary>The size-driven readout: lit up to ×1, dark at ×2, linear in between.</summary>
        public static float SizeReadout(float factor) => ReadoutLit * (1f - Mathf.Clamp01(factor - 1f));

        /// <summary>Two pulses over 0..1 (the second a little weaker), 0 at both ends.</summary>
        public static float Pulse(float x)
        {
            x = Mathf.Clamp01(x);
            float s = Mathf.Sin(x * 2f * Mathf.PI);
            return s * s * (x < 0.5f ? 1f : 0.7f);
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Flashed = null;
    }
}
