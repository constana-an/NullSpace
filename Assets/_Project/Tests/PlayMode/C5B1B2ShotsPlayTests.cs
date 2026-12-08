using System.Collections;
using System.Collections.Generic;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Expert review v1 B1 / B2 evidence shots (not a gameplay test). Ignored unless env C5B1B2_OUT names an output
    /// folder; writes 1920 × 1080 jpgs plus _log_*.txt.
    /// Night surfaces (B2): D2 / H1 / N5 at night from the night bridges' own eyes and from wider bank views, where the
    /// fog (not walkable) and the night bridges / moon slabs (walkable) share the frame.
    /// Endings (B1): the real day and night endings, the outro camera at the cut, mid-glide, held (and the night coda).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5B1B2Shots : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static readonly Vector3 DayGoal = new Vector3(0f, 8f, 126f), NightGoal = new Vector3(0f, 7.3f, 99.5f);
        const int W = 1920, H = 1080;

        readonly List<string> m_Log = new List<string>();

        static string Out()
        {
            string outDir = System.Environment.GetEnvironmentVariable("C5B1B2_OUT");
            if (string.IsNullOrEmpty(outDir)) Assert.Ignore("evidence probe: set C5B1B2_OUT");
            Directory.CreateDirectory(outDir);
            return outDir;
        }

        static IEnumerator Wait(float s)
        {
            float t = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < t) yield return null;
        }

        [UnityTest, Timeout(900000), AllowStuck("evidence probe teleports")]
        public IEnumerator NightSurfaces()
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            yield return LoadAndSettle();
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return Wait(0.5f);

            var input = Motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false;
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            Camera cam = Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;

            // D2 (world: floor of the bank y = -16, pit -20..-16.2, z -7..7): the moon strip runs x = -4.6, z -7..7
            var d2 = new (string, Vector3, Vector3, Vector3)[]
            {
                ("d2_bridge_eye", new Vector3(-4.6f, -15.1f, -8.75f), new Vector3(-4.6f, -14.35f, -8.75f), new Vector3(-4.6f, -16f, 0f)),
                ("d2_bank_wide", new Vector3(4f, -15.1f, -9.5f), new Vector3(4f, -14.35f, -9.5f), new Vector3(-2f, -17f, 2f)),
                ("d2_bank_down", new Vector3(-8f, -15.1f, -8.5f), new Vector3(-8f, -14.35f, -8.5f), new Vector3(-5f, -18.5f, -2f)),
                ("d2_on_bridge", new Vector3(-4.6f, -15.1f, -1f), new Vector3(-4.6f, -14.35f, -1f), new Vector3(-3f, -17.5f, 5f)),
            };
            foreach (var s in d2) yield return Shoot(cam, outDir, s.Item1 + "_cue", s.Item2, s.Item3, s.Item4);
            MirrorSystem.Find().Mirror("M_H").SetYawImmediate(LevelC5NightAutoplay.MoonNorthWest);   // the moon well lit
            MirrorSystem.Find().Mirror("M_D").SetYawImmediate(LevelC5NightAutoplay.MoonWellBridge);
            yield return Wait(0.3f);
            foreach (var s in d2) yield return Shoot(cam, outDir, s.Item1, s.Item2, s.Item3, s.Item4);

            // H1 night (islands y = 0, pit -9..-0.2): F_HW_N / F_HE_N at z = -2, the S_HN_N / S_HNW moon slabs north
            var h1 = new (string, Vector3, Vector3, Vector3)[]
            {
                ("h1_fhwn_eye", new Vector3(-4.5f, 0.9f, 2.5f), new Vector3(-4.5f, 1.65f, 2.5f), new Vector3(-8f, 0f, -2f)),
                ("h1_fhen_eye", new Vector3(4.5f, 0.9f, 2.5f), new Vector3(4.5f, 1.65f, 2.5f), new Vector3(8f, 0f, -2f)),
                ("h1_south_wide", new Vector3(0f, 0.9f, -3.5f), new Vector3(0f, 1.65f, -3.5f), new Vector3(0f, -1.5f, 7f)),
                ("h1_north_slabs", new Vector3(0f, 0.9f, 3.5f), new Vector3(0f, 1.65f, 3.5f), new Vector3(-3f, -1f, 9f)),
            };
            Reveal("F_HW_N");
            Reveal("F_HE_N");
            foreach (var s in h1) yield return Shoot(cam, outDir, s.Item1, s.Item2, s.Item3, s.Item4);
            // the moon on M_H: north (56: S_HN_N real) and north-west (-114: S_HNW real)
            MirrorSystem.Find().Mirror("M_H").SetYawImmediate(LevelC5NightAutoplay.MoonNorth);
            yield return Shoot(cam, outDir, "h1_moon_north", new Vector3(0f, 0.9f, 3.5f), new Vector3(0f, 1.65f, 3.5f), new Vector3(0f, -1f, 9f));
            yield return Shoot(cam, outDir, "h1_moon_north_side", new Vector3(5.5f, 0.9f, 3.5f), new Vector3(5.5f, 1.65f, 3.5f), new Vector3(0f, -0.5f, 8f));
            MirrorSystem.Find().Mirror("M_H").SetYawImmediate(LevelC5NightAutoplay.MoonNorthWest);
            yield return Shoot(cam, outDir, "h1_moon_nw", new Vector3(-4.5f, 0.9f, 3.5f), new Vector3(-4.5f, 1.65f, 3.5f), new Vector3(-7.5f, -0.5f, 7.5f));
            yield return Shoot(cam, outDir, "h1_moon_nw_corner", new Vector3(-4.6f, 0.9f, 4.6f), new Vector3(-4.6f, 1.65f, 4.6f), new Vector3(-8f, -0.3f, 8f));
            yield return Shoot(cam, outDir, "h1_moon_nw_top", new Vector3(-4.6f, 0.9f, 4.6f), new Vector3(-4f, 9f, 4f), new Vector3(-8f, 0f, 8f));
            LogSurface("S_HNW", -9f, -6f, 6f, 9f, 0f);

            // N5 night (pits NS / NN top y = -1; S_NL light rule y = 0 at z 87..92)
            var n5 = new (string, Vector3, Vector3, Vector3)[]
            {
                ("n5_threshold", new Vector3(0f, 0.9f, 82f), new Vector3(0f, 1.65f, 80.8f), new Vector3(0f, 2.2f, 100f)),
                ("n5_down", new Vector3(0f, 0.9f, 84f), new Vector3(0f, 1.65f, 84f), new Vector3(0f, -1f, 92f)),
                ("n5_gap", new Vector3(-4f, 0.9f, 86.5f), new Vector3(-4f, 1.65f, 86.5f), new Vector3(-2f, 0f, 96f)),
            };
            foreach (var s in n5) yield return Shoot(cam, outDir, s.Item1, s.Item2, s.Item3, s.Item4);
            // the moon on M_N (46.5: S_NL real)
            MirrorSystem.Find().Mirror("M_N").SetYawImmediate(LevelC5NightAutoplay.MoonSphere);
            yield return Shoot(cam, outDir, "n5_moon_gap", new Vector3(-4f, 0.9f, 86.5f), new Vector3(-4f, 1.65f, 86.5f), new Vector3(0f, -0.5f, 92f));
            LogSurface("S_NL", -9f, 9f, 87f, 92f, 0f);
            yield return Shoot(cam, outDir, "n5_moon_low", new Vector3(-4f, 0.9f, 86.5f), new Vector3(-4f, 1.65f, 86.5f), new Vector3(1f, -0.2f, 89.5f));
            yield return Shoot(cam, outDir, "n5_moon_top", new Vector3(-4f, 0.9f, 86.5f), new Vector3(0f, 9f, 84f), new Vector3(0f, 0f, 89.5f));
            yield return Shoot(cam, outDir, "n5_moon_crank", new Vector3(3f, 0.9f, 81.8f), new Vector3(3f, 1.65f, 81.8f), new Vector3(-2f, -0.5f, 90f));
            File.WriteAllLines(Path.Combine(outDir, "_log_night.txt"), m_Log);
        }

        void LogSurface(string id, float x0, float x1, float z0, float z1, float y)
        {
            ShadowSurface surf = MirrorSystem.Find().Surface(id);
            if (surf == null) { m_Log.Add($"{id}: none"); return; }
            var sb = new System.Text.StringBuilder($"{id} fog={surf.IsFog} solid map (0.5 m, rows z {z1}..{z0}):");
            for (float z = z1 - 0.25f; z > z0; z -= 0.5f)
            {
                sb.Append("\n  ");
                for (float x = x0 + 0.25f; x < x1; x += 0.5f) sb.Append(surf.IsSolidAt(new Vector3(x, y, z)) ? '#' : '.');
            }
            m_Log.Add(sb.ToString());
        }

        void Reveal(string id)
        {
            foreach (var f in Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (f.Id == id) { f.SetRealImmediate(true); m_Log.Add($"revealed {id} solid={f.IsSolid}"); }
        }

        IEnumerator Shoot(Camera cam, string outDir, string name, Vector3 feet, Vector3 eye, Vector3 look)
        {
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(feet, Quaternion.identity);
            yield return Wait(1.2f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            cam.fieldOfView = 70f;
            yield return null;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            m_Log.Add($"{name} feet={Motor.FeetPosition} room={RoomName} eye={eye} look={look}");
            Write(cam, Path.Combine(outDir, name + ".jpg"));
        }

        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports to the goal")]
        public IEnumerator DayEnding() => Ending(false);

        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports to the goal")]
        public IEnumerator NightEnding() => Ending(true);

        IEnumerator Ending(bool night)
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            ComfortSettings.Rotation = RotationComfort.Smooth;
            yield return LoadAndSettle();
            if (night) NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return Wait(0.5f);
            Motor.Teleport(night ? NightGoal : DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            if (night) yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 2f);
            ChapterOutroDirector outro = Puzzle.Outro;
            StagedOutroShot shot = outro.Shot;
            Assert.IsNotNull(shot, "a staged shot");
            string p = night ? "end_night_" : "end_day_";
            var marks = new List<(string, float)>
            {
                (p + "a_cut", StagedOutroShot.CutSeconds + StagedOutroShot.FadeInSeconds + 0.1f),
                (p + "b_mid", StagedOutroShot.CutSeconds + shot.Glide * 0.5f),
                (p + "c_held", StagedOutroShot.CutSeconds + shot.Glide + 0.2f),
            };
            if (shot.Coda != null)
            {
                marks.Add((p + "d_coda_mid", shot.CodaCutAt + StagedOutroShot.FadeInSeconds + 0.3f));
                marks.Add((p + "e_coda_held", shot.EndSeconds + 0.3f));
            }
            foreach ((string name, float t) in marks)
            {
                yield return WaitUntil(() => outro.Seconds >= t, 25f);
                Camera cam = outro.OutroCamera;
                Pose pose = shot.PoseAt(outro.Seconds);
                cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
                cam.fieldOfView = shot.FieldOfViewAt(outro.Seconds);
                m_Log.Add($"{name} shot={shot.ShotAt(outro.Seconds).Name} t={outro.Seconds:F2} eye={pose.position} fov={cam.fieldOfView} fade={Puzzle.FadeAlpha:F2} far={cam.farClipPlane}");
                Write(cam, Path.Combine(outDir, name + ".jpg"));
            }
            File.WriteAllLines(Path.Combine(outDir, night ? "_log_end_night.txt" : "_log_end_day.txt"), m_Log);
        }

        static void Write(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var srgb = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, srgb);
            RenderTexture.active = srgb;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            srgb.Release();
            Object.Destroy(srgb);
        }
    }
}
