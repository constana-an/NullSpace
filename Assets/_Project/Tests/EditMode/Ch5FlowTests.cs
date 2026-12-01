using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 5 flow hints (user 2026-11-29): the pure parts of the post-game return and the glyphs.</summary>
    public class Ch5FlowTests
    {
        [Test]
        public void PostGameReturn_SupportedChapters_ReturnToHubCheckpoint()
        {
            Assert.AreEqual("cp_h", PostGameReturn.CheckpointFor("Level_C5_Monument"));
            Assert.AreEqual("cp_l", PostGameReturn.CheckpointFor("Level_C4_School"));
            Assert.IsNull(PostGameReturn.CheckpointFor("Level_01_Intro"));
            Assert.IsNull(PostGameReturn.CheckpointFor(null));
        }

        [Test]
        public void Crescent_IsADiscWithABite_HornsTowardsPlusX()
        {
            const float r = 1f;
            Assert.Less(MonumentGlyphs.CrescentDistance(new Vector2(-0.9f, 0f), r), 0f, "the full curve on -X is inside");
            Assert.Greater(MonumentGlyphs.CrescentDistance(new Vector2(0.6f, 0f), r), 0f, "the bite is outside");
            Assert.Greater(MonumentGlyphs.CrescentDistance(new Vector2(-1.1f, 0f), r), 0f, "beyond the outer disc");
            Assert.Less(MonumentGlyphs.CrescentDistance(new Vector2(0.1f, 0.95f), r), 0f, "a horn reaches towards +X");
            Assert.AreEqual(-0.05f, MonumentGlyphs.CrescentDistance(new Vector2(-0.95f, 0f), r), 1e-4f, "a distance, not just a sign");
        }

        [Test]
        public void EclipsePulse_TwoPulses_DarkAtTheEnds()
        {
            Assert.AreEqual(0f, EclipseGlyphs.Pulse(0f), 1e-5f);
            Assert.AreEqual(0f, EclipseGlyphs.Pulse(0.5f), 1e-5f);
            Assert.AreEqual(0f, EclipseGlyphs.Pulse(1f), 1e-5f);
            Assert.AreEqual(1f, EclipseGlyphs.Pulse(0.25f), 1e-4f);
            Assert.AreEqual(0.7f, EclipseGlyphs.Pulse(0.75f), 1e-4f);
        }

        [Test]
        public void EclipseSetup_Chapter5Only_GlyphsOnInteriorWallFaces()
        {
            Assert.IsNull(EclipseGlyphs.For("Level_C4_School"));
            EclipseGlyphs.Setup s = EclipseGlyphs.For("Level_C5_Monument");
            Assert.AreEqual("Sensor_E1_Moon", s.SensorId);
            Assert.AreEqual(10f, s.Watch.Position.x, 1e-4f, "E1 (20 m wide) east wall face");
            Assert.AreEqual(Vector3.left, s.Watch.Normal);
            Assert.AreEqual(-4f, s.Act.Position.x, 1e-4f, "E4 (8 m) west wall face");
            Assert.AreEqual(Vector3.right, s.Act.Normal);
        }

        /// <summary>
        /// The crescents are placed in code, the openings in the level JSON: a door, window or light aperture that moves
        /// under one (E1's windows did) must fail here, not be drawn over.
        /// </summary>
        [Test]
        public void EclipseGlyphs_AreClearOfEveryOpeningInTheLevel()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Level_C5_Monument.json"));
            EclipseGlyphs.Setup s = EclipseGlyphs.For(level.levelId);
            foreach (EclipseGlyphs.Glyph g in new[] { s.Watch, s.Act })
            {
                RoomLayout room = level.Room(g.RoomId);
                string wall = g.Normal.x < 0f ? "East" : "West";
                Assert.AreEqual(room.size.x * 0.5f, Mathf.Abs(g.Position.x), 1e-4f, $"{g.RoomId}: on the wall face");
                int openings = 0;
                foreach (DoorLayout d in room.doors)
                    if (d.wall == wall) { openings++; Clear(g, d.offset, d.elevation, d.width, d.height, 0.45f, d.socketId); }
                foreach (WindowLayout w in room.windows)
                    if (w.wall == wall) { openings++; Clear(g, w.offset, w.elevation, w.width, w.height, 0.1f, "window"); }
                foreach (ApertureLayout a in room.apertures)
                    if (a.wall == wall) { openings++; Clear(g, a.offset, a.elevation, a.size, a.size, 0.1f, a.id); }
                Assert.Greater(openings, 0, $"{g.RoomId} {wall}: the check saw that wall's openings");
            }
        }

        static void Clear(EclipseGlyphs.Glyph g, float offset, float bottom, float width, float height, float frame, string what)
        {
            // Offsets run along +Z on East / West walls; elevation is taken as the opening's bottom edge.
            bool apart = Mathf.Abs(g.Position.z - offset) >= width * 0.5f + g.Radius + frame
                         || g.Position.y + g.Radius + frame <= bottom
                         || g.Position.y - g.Radius - frame >= bottom + height;
            Assert.IsTrue(apart, $"{g.RoomId}: the crescent at {g.Position} (r {g.Radius}) overlaps {what}");
        }
    }
}
