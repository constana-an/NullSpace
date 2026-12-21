using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 playtest review 2026-12-21 (main line since P4-2): the gallery spot left on the pit lintel put a dense white pool
    /// (alpha 0.9, 1 m) over door 107's number; and the spot's shaft and pool, captured into door 104's through-view cube,
    /// showed in the foyer as a slanted rod with a round head. A pool on the sensor it lights is thin; through-view
    /// captures leave the follow spots' visuals out.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaSpotPoolTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";

        static Renderer Visual(string suffix) =>
            Object.FindAnyObjectByType<LightBeamSystem>().transform.Cast<Transform>()
                .Where(t => t.gameObject.activeSelf && t.name == $"LightBeam_{LevelC7OperaAutoplay.GallerySpot}{suffix}")
                .Select(t => t.GetComponent<Renderer>()).SingleOrDefault();

        static float Alpha(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetColor("_BaseColor").a;
        }

        [UnityTest]
        public IEnumerator PoolOnTheLintelItLights_LeavesDoor107sNumberReadable()
        {
            yield return LoadAndSettle();
            FollowSpot spot = FollowSpot.All.Single(s => s != null && s.Id == LevelC7OperaAutoplay.GallerySpot);
            spot.SetAim(1);
            yield return WaitSeconds(.4f);
            Renderer pool = Visual("_Hit");
            Assert.IsNotNull(pool, "the spot lands somewhere");
            Assert.AreEqual(LightBeamSystem.PoolColour("").a, Alpha(pool), .01f, "off the sensor: the dense pool, as before");
            spot.SetAim(LevelC7OperaAutoplay.GalleryLintel);
            yield return WaitUntil(() => G.IsPowered(LevelC7OperaAutoplay.PitDoor), 3f);
            yield return null;
            pool = Visual("_Hit");
            LightSensor lintel = Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == "Sensor_Pit");
            Assert.Less(Vector3.Distance(pool.transform.position, lintel.WorldCenter), .1f, "on the lintel, over 107's plate");
            Assert.LessOrEqual(Alpha(pool), .25f, "thin where it lights its sensor");
        }

        [UnityTest]
        public IEnumerator ThroughViewCaptures_LeaveTheSpotsShaftAndPoolOut()
        {
            yield return LoadAndSettle();
            FollowSpot.All.Single(s => s != null && s.Id == LevelC7OperaAutoplay.GallerySpot).SetAim(LevelC7OperaAutoplay.GalleryLintel);
            yield return WaitSeconds(.4f);
            Renderer pool = Visual("_Hit"), shaft = Visual("_0");
            Assert.IsNotNull(pool);
            Assert.IsNotNull(shaft);
            int captures = 0, shown = 0;
            void During(RoomShell room, Vector3 at)
            {
                captures++;
                if (!pool.forceRenderingOff || !shaft.forceRenderingOff) shown++;
            }
            MembraneThroughView.CaptureStarting += During;
            try
            {
                Object.FindAnyObjectByType<MembraneThroughView>().MarkAllStale();
                yield return WaitSeconds(1.5f);
            }
            finally { MembraneThroughView.CaptureStarting -= During; }
            Assert.Greater(captures, 0, "the cubes were captured again");
            Assert.AreEqual(0, shown, "no capture saw the spot's shaft or pool");
            Assert.IsFalse(pool.forceRenderingOff || shaft.forceRenderingOff, "seen directly they are as before");
        }
    }
}
