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
    /// far apart. The same carved crescent is set beside the disc in E1 and on E4's wall that faces E1's moon window, and
    /// the E4 crescent flashes moon white when the disc goes dark at night while E4 is at ×2 (not on the
    /// immediate recompute of a time switch, load or restore). It repeats on every eclipse, also once the star is lit. The player still has to work out how to block the light; doing it
    /// right is now visible on the spot.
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

        LightSensor m_Sensor;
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
            glyphs.WatchGlyph = Make(watch, setup.Watch, "EclipseGlyph_Watch");
            glyphs.ActGlyph = Make(act, setup.Act, "EclipseGlyph_Act");
            sensor.ActiveChanged += glyphs.OnSensorChanged;
            return glyphs;
        }

        static MeshRenderer Make(RoomShell room, Glyph glyph, string name)
        {
            Transform parent = room.transform.Find("Geometry") ?? room.transform;
            // The parent is the unscaled room frame's child; positions are authored in the room's local (×1) metres.
            Vector3 local = parent.InverseTransformPoint(room.transform.TransformPoint(glyph.Position + glyph.Normal * MonumentGlyphs.Lift));
            Vector3 normal = parent.InverseTransformDirection(room.transform.TransformDirection(glyph.Normal));
            Vector3 up = parent.InverseTransformDirection(room.transform.up);
            return MonumentGlyphs.Place(parent, name, MonumentGlyphs.Crescent(glyph.Radius),
                MonumentGlyphs.Unlit("MAT_" + name, MonumentGlyphs.Carved), local, normal, up);
        }

        void OnDestroy()
        {
            if (m_Sensor != null) m_Sensor.ActiveChanged -= OnSensorChanged;
        }

        void OnSensorChanged(IPowerSource source, bool active)
        {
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
            if (m_FlashLeft <= 0f)
            {
                if (FlashLevel != 0f) { FlashLevel = 0f; MonumentGlyphs.SetColor(ActGlyph, MonumentGlyphs.Carved); }
                return;
            }
            m_FlashLeft = Mathf.Max(0f, m_FlashLeft - Time.deltaTime);
            FlashLevel = Pulse(1f - m_FlashLeft / FlashSeconds);
            MonumentGlyphs.SetColor(ActGlyph, Color.Lerp(MonumentGlyphs.Carved, MonumentGlyphs.MoonLit, FlashLevel));
        }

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
