using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issue #64 scan: every room of the chapter 5 scenes, evaluated by the light rigs as if the eye had just arrived
    /// there (a load / respawn / checkpoint: the rigs' remembered state cleared first), in their frame order (night light
    /// 60, mirror lights 70). At night a room's main light is the moon (colour, intensity, direction) unless the room is a
    /// mirror hall, where it is that hall's mirror light; by day it is the day light. Each room's values are logged as a
    /// table (<c>[NightScan]</c>). The through-view rig captures each mirror hall in its own mirror light.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeNightRoomsPlayTests : LevelRobotFixture
    {
        string m_Scene = "Level_C5_Monument";
        protected override string SceneName => m_Scene;

        static BoulleeNightLight Night => Object.FindAnyObjectByType<BoulleeNightLight>();
        static BoulleeMirrorLight[] Mirrors => Object.FindObjectsByType<BoulleeMirrorLight>(FindObjectsSortMode.None)
            .OrderBy(m => m.name).ThenBy(m => m.Hall.center.x).ToArray();
        static BoulleeHallVariant[] Variants => Object.FindObjectsByType<BoulleeHallVariant>(FindObjectsSortMode.None);
        static BoulleeThroughViewRig Rig => Object.FindAnyObjectByType<BoulleeThroughViewRig>();

        static float ColourDelta(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        /// <summary>Clears the rigs' remembered state (each puts back what it changed), then evaluates them for
        /// <paramref name="eye"/> in frame order. Returns the active mirror light, if any.</summary>
        static BoulleeMirrorLight EvaluateFresh(BoulleeNightLight night, BoulleeMirrorLight[] mirrors, Vector3 eye)
        {
            foreach (BoulleeMirrorLight m in mirrors) { m.enabled = false; m.enabled = true; }
            if (night != null) { night.enabled = false; night.enabled = true; night.EvaluateFor(eye); }
            foreach (BoulleeMirrorLight m in mirrors) m.EvaluateFor(eye);
            return mirrors.FirstOrDefault(m => m.Active);
        }

        IEnumerator Scan(bool night, List<string> failures, StringBuilder table)
        {
            BoulleeNightLight rig = Night;
            Assert.IsNotNull(rig, "night light");
            Light main = rig.MainLight;
            Assert.IsNotNull(main, "the night light's main light");
            BoulleeMirrorLight[] mirrors = Mirrors;
            RoomShell[] rooms = Graph.Rooms.OrderBy(r => r.RoomId, System.StringComparer.Ordinal).ToArray();
            table.AppendLine($"[NightScan] {m_Scene} {(night ? "NIGHT" : "DAY")}: room | look | ambientOnly | mirror | main colour | intensity | angle to moon | ambient sky | verdict");
            foreach (RoomShell room in rooms)
            {
                Vector3 eye = room.PivotWorld;
                BoulleeMirrorLight active = EvaluateFresh(rig, mirrors, eye);
                BoulleeHallVariant variant = Variants.FirstOrDefault(v => v.RoomId == room.RoomId);
                float angle = rig.MoonTravel.sqrMagnitude > 1e-6f ? Vector3.Angle(main.transform.forward, rig.MoonTravel) : -1f;
                string problem = null;
                if (active != null)
                {
                    if (ColourDelta(main.color, active.Colour) > 0.01f) problem = $"mirror hall but main colour {main.color} is not the mirror's {active.Colour}";
                }
                else if (rig.Night)
                {
                    // night rooms by the level's time, by the rig's bounds (the always-night rooms) or a hall's night look
                    if (ColourDelta(main.color, rig.MoonColour) > 0.01f) problem = $"main colour {main.color} is not the moon {rig.MoonColour}";
                    else if (Mathf.Abs(main.intensity - rig.MoonIntensity) > 1e-3f) problem = $"main intensity {main.intensity} is not the moon's {rig.MoonIntensity}";
                    // the moon's direction only by the level's night (BoulleeNightLight turns the light only then; the
                    // always-night rooms keep the day's direction by day)
                    else if (night && LevelTime.Level != null && angle > 0.5f) problem = $"main light {angle:0.0}° off the moon";
                    else if (ColourDelta(RenderSettings.ambientSkyColor, rig.NightAmbientSky) > 0.01f) problem = $"ambient {RenderSettings.ambientSkyColor} is not the night's";
                }
                else if (night && LevelTime.Level != null)
                    problem = "the level is night but the night light is in its day state";
                else
                {
                    if (ColourDelta(main.color, rig.DayColour) > 0.01f || Mathf.Abs(main.intensity - rig.DayIntensity) > 1e-3f)
                        problem = $"day: main {main.color} × {main.intensity} is not the day light {rig.DayColour} × {rig.DayIntensity}";
                }
                string look = (variant == null ? "-" : variant.Night ? "night look" : "day look") + (rig.Night ? " / night rig" : " / day rig");
                table.AppendLine($"[NightScan] {m_Scene} {(night ? "N" : "D")} {room.RoomId} | {look} | {(variant != null && variant.AmbientOnlyNight ? "yes" : "no")} | " +
                                 $"{(active != null ? active.name + "@" + active.Hall.center.ToString("0") : "-")} | " +
                                 $"{main.color.r:0.00},{main.color.g:0.00},{main.color.b:0.00} | {main.intensity:0.000} | {angle:0.0} | " +
                                 $"{RenderSettings.ambientSkyColor.r:0.000},{RenderSettings.ambientSkyColor.g:0.000},{RenderSettings.ambientSkyColor.b:0.000} | {problem ?? "ok"}");
                if (problem != null) failures.Add($"{m_Scene} {(night ? "night" : "day")} {room.RoomId}: {problem}");
            }
            yield return null;   // the camera's own evaluation again
        }

        IEnumerator SetTime(TimeOfDay time)
        {
            Assert.IsNotNull(LevelTime.Level, "the level's time");
            LevelTime.Level.Set(time);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(time, LevelTime.LevelCurrent);
        }

        [UnityTest, Timeout(300000), AllowStuck("evaluates the light rigs for every room; the player stands still")]
        [Exhaustive] // 22 s (2026-12-03)
        public IEnumerator Monument_EveryRoom_MoonAtNight_DayLightByDay()
        {
            m_Scene = "Level_C5_Monument";
            yield return LoadAndSettle();
            Assert.AreEqual(3, Mirrors.Length, "the level's three mirror halls");
            var failures = new List<string>();
            var table = new StringBuilder();
            yield return SetTime(TimeOfDay.Night);
            yield return Scan(true, failures, table);
            yield return SetTime(TimeOfDay.Day);
            yield return Scan(false, failures, table);
            Debug.Log(table.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>The sandbox has no level time: night rooms by the rig's bounds and the hall variants' looks.</summary>
        [UnityTest, Timeout(300000), AllowStuck("evaluates the light rigs for every room; the player stands still")]
        [Exhaustive] // 26 s (2026-12-07)
        public IEnumerator SandboxBoullee02_EveryRoom_MainLightMatchesItsState()
        {
            m_Scene = "Sandbox_Boullee_02";
            yield return LoadAndSettle();
            var failures = new List<string>();
            var table = new StringBuilder();
            yield return Scan(true, failures, table);
            foreach (BoulleeHallVariant v in Variants)
            {
                BoulleeHallVariant.ForceNightRoom = v.RoomId;
                yield return null;
                try { yield return Scan(true, failures, table); }
                finally { BoulleeHallVariant.ForceNightRoom = null; }
            }
            Debug.Log(table.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// The through-view rig captures each mirror hall in that hall's own mirror light (not one hall's light for all
        /// three), and putting the camera's light back afterwards leaves no mirror light on; a capture straight from one
        /// mirror hall into the next hands the saved outside light over.
        /// </summary>
        [UnityTest, Timeout(300000), AllowStuck("calls the through-view rig's capture hooks; the player stands still")]
        [Exhaustive] // 41 s (2026-12-03)
        public IEnumerator Monument_ThroughView_EachMirrorHallCapturedInItsOwnMirrorLight([Values(TimeOfDay.Day, TimeOfDay.Night)] TimeOfDay time)
        {
            m_Scene = "Level_C5_Monument";
            yield return LoadAndSettle();
            yield return SetTime(time);
            BoulleeThroughViewRig rig = Rig;
            Assert.IsNotNull(rig);
            BoulleeMirrorLight[] mirrors = Mirrors;
            CollectionAssert.AreEquivalent(mirrors, rig.MirrorLights, "the rig evaluates every mirror hall's light");
            Light main = rig.NightLight.MainLight;
            Assert.IsTrue(mirrors.All(m => m.MainLight == main), "every mirror light drives the night light's main light");
            Assert.IsTrue(mirrors.All(m => !m.Active), "the player starts outside the mirror halls");
            Color outsideColour = main.color;
            float outsideIntensity = main.intensity;
            Quaternion outsideRotation = main.transform.rotation;
            LightShadows outsideShadows = main.shadows;

            RoomShell HallOf(BoulleeMirrorLight m) => Graph.Rooms.First(r => m.Hall.Contains(r.PivotWorld));
            var failures = new List<string>();
            foreach (BoulleeMirrorLight m in mirrors)
            {
                RoomShell hall = HallOf(m);
                rig.BeginCapture(hall, hall.PivotWorld);
                string on = string.Join(",", mirrors.Where(x => x.Active).Select(x => HallOf(x).RoomId));
                Debug.Log($"[NightScan] {time} capture {hall.RoomId}: active mirror(s) [{on}], main {main.color} × {main.intensity:0.000}");
                if (!m.Active || mirrors.Count(x => x.Active) != 1) failures.Add($"{time} capture of {hall.RoomId}: active mirror lights [{on}]");
                else if (ColourDelta(main.color, m.Colour) > 0.01f) failures.Add($"{time} capture of {hall.RoomId}: main {main.color} is not its mirror light's {m.Colour}");
                rig.EndCapture(hall);
                if (mirrors.Any(x => x.Active)) failures.Add($"{time} after the capture of {hall.RoomId}: a mirror light is still on");
                if (ColourDelta(main.color, outsideColour) > 0.01f || Mathf.Abs(main.intensity - outsideIntensity) > 1e-3f)
                    failures.Add($"{time} after the capture of {hall.RoomId}: main {main.color} × {main.intensity} not back to {outsideColour} × {outsideIntensity}");
            }
            // two mirror halls back to back (no camera evaluation between): the second takes the first's saved light over
            RoomShell a = HallOf(mirrors[0]), b = HallOf(mirrors[1]);
            rig.BeginCapture(a, a.PivotWorld);
            rig.BeginCapture(b, b.PivotWorld);
            if (!mirrors[1].Active || mirrors[0].Active) failures.Add($"{time} {a.RoomId} -> {b.RoomId}: the second hall's light is not the one on");
            rig.EndCapture(b);
            if (mirrors.Any(x => x.Active)) failures.Add($"{time} {a.RoomId} -> {b.RoomId}: a mirror light is still on");
            if (Quaternion.Angle(main.transform.rotation, outsideRotation) > 0.1f || main.shadows != outsideShadows
                || Mathf.Abs(main.intensity - outsideIntensity) > 1e-3f)
                failures.Add($"{time} {a.RoomId} -> {b.RoomId}: the outside light was not put back (rotation off " +
                             $"{Quaternion.Angle(main.transform.rotation, outsideRotation):0.0}°, shadows {main.shadows}, intensity {main.intensity})");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
