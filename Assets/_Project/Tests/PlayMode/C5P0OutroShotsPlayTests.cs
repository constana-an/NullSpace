using System.Collections;
using System.Collections.Generic;
using System.IO;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-p0 P1-1 evidence shots (not a gameplay test). Ignored unless env C5P0_OUT names an output folder. Plays the real
    /// night ending (teleport onto the star disc at night: the N5 finale lights the sphere, then the staged outro) and
    /// renders the outro camera at 1920 × 1080: the N5 shot at its cut, mid-glide and held, the hall coda held. Each frame
    /// is written twice: as rendered, and with the chapter 5 lower-third result bar's place darkened (its UI is not in a
    /// camera render), to check that the bar does not cover the disc / sarcophagus. _log.txt has the times and poses.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5P0OutroShots : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static readonly Vector3 NightGoal = new Vector3(0f, 7.3f, 99.5f);
        const int W = 1920, H = 1080;
        /// <summary>The lower-third bar (LevelFlow.uss .chapter-complete-layer--lower): 40 px margin, about 120 px tall at 1080.</summary>
        const int BarBottom = 40, BarTop = 160;

        readonly List<string> m_Log = new List<string>();

        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports to the goal")]
        public IEnumerator Shots()
        {
            string outDir = System.Environment.GetEnvironmentVariable("C5P0_OUT");
            if (string.IsNullOrEmpty(outDir)) Assert.Ignore("evidence probe: set C5P0_OUT");
            LogAssert.ignoreFailingMessages = true;
            Directory.CreateDirectory(outDir);
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            ComfortSettings.Rotation = RotationComfort.Smooth;
            yield return LoadAndSettle();
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return WaitSeconds(0.5f);
            Motor.Teleport(NightGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            Assert.IsTrue(Puzzle.NightEnding);
            yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 2f);
            StagedOutroShot shot = StagedOutroShot.MonumentNight;
            ChapterOutroDirector outro = Puzzle.Outro;
            Assert.AreSame(shot, outro.Shot);

            var marks = new (string name, float t)[]
            {
                ("c5p0_n5_cut", StagedOutroShot.CutSeconds + StagedOutroShot.FadeInSeconds + 0.1f),
                ("c5p0_n5_mid", StagedOutroShot.CutSeconds + shot.Glide * 0.5f),
                ("c5p0_n5_held", StagedOutroShot.CutSeconds + shot.Glide + 0.2f),
                ("c5p0_h1_coda_held", shot.EndSeconds + 0.3f),
            };
            foreach ((string name, float t) in marks)
            {
                yield return WaitUntil(() => outro.Seconds >= t, 25f);
                // the pose this frame, as the outro's LateUpdate sets it (the probe renders before that runs)
                Camera cam = outro.OutroCamera;
                Pose p = shot.PoseAt(outro.Seconds);
                cam.transform.SetPositionAndRotation(p.position, p.rotation);
                cam.fieldOfView = shot.FieldOfViewAt(outro.Seconds);
                Vector3 disc = cam.WorldToViewportPoint(NightGoal);
                m_Log.Add($"{name} t={outro.Seconds:F2} eye={p.position} fov={cam.fieldOfView} fade={Puzzle.FadeAlpha:F2} disc vp={disc}");
                Write(cam, Path.Combine(outDir, name + ".jpg"), bar: false);
                Write(cam, Path.Combine(outDir, name + "_bar.jpg"), bar: true);
            }
            File.WriteAllLines(Path.Combine(outDir, "_log.txt"), m_Log);
        }

        static void Write(Camera cam, string path, bool bar)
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
            if (bar)
            {
                // ReadPixels rows start at the bottom: rows BarBottom..BarTop are the bar (rgba 32, 36, 58, 0.72)
                var bg = new Color(32f / 255f, 36f / 255f, 58f / 255f);
                for (int y = BarBottom; y < BarTop; y++)
                for (int x = 0; x < W; x++)
                    tex.SetPixel(x, y, Color.Lerp(tex.GetPixel(x, y), bg, 0.72f));
                tex.Apply();
            }
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            srgb.Release();
            Object.Destroy(srgb);
        }
    }
}
