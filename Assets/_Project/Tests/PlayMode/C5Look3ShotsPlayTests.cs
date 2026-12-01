using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Capture tool for the chapter 5 H1 look pass (c5-look3; not a regression test, ignored unless
    /// NULLSPACE_C5LOOK3_SHOTS = &lt;out dir&gt;). Loads Level_C5_Monument, closes the dome (preview end state), hides the
    /// HUD and renders the player camera (its renderer, post, real-time light) for each line of
    /// AgentScripts/c5look3_&lt;NULLSPACE_C5LOOK3_LIST&gt;.txt: "name|feet x,y,z|yaw|pitch|actions", actions (cumulative,
    /// run before the shot): night / day, mirror:&lt;id&gt;:&lt;yaw&gt;, dome:&lt;t&gt; (hold the dome timeline at t s of the
    /// active look; dome:end = closed; dome:waiting = open, as before the moment), wait:&lt;s&gt;, global:sky0 / moon0 / none
    /// (zero one of the dome's light globals for the shots that follow: isolates what it lights), live:&lt;t1,t2..&gt; (play
    /// the moment for real with a live input controller, its own camera, from the shot's feet; one frame per time,
    /// "name_t"). Each shot's displayed luminance (mean, p50, p95) goes to stats.csv.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5Look3ShotsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static Vector3 V(string s)
        {
            string[] p = s.Split(',');
            return new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2]));
        }

        [UnityTest, Timeout(1200000), AllowStuck("capture tool teleports")]
        public IEnumerator Capture()
        {
            string outDir = Environment.GetEnvironmentVariable("NULLSPACE_C5LOOK3_SHOTS");
            if (string.IsNullOrEmpty(outDir)) Assert.Ignore("capture tool: set NULLSPACE_C5LOOK3_SHOTS");
            string tag = Environment.GetEnvironmentVariable("NULLSPACE_C5LOOK3_LIST") ?? "base";
            // committed probes: Tools/c5look3/shots_<tag>.txt (run by Tools/c5look3/run_shots.sh); scratch lists in AgentScripts
            string list = Path.Combine(Application.dataPath, "..", "Tools", "c5look3", $"shots_{tag}.txt");
            if (!File.Exists(list)) list = Path.Combine(Application.dataPath, "..", "AgentScripts", $"c5look3_{tag}.txt");
            string[] shots = File.ReadAllLines(list).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")).ToArray();
            Directory.CreateDirectory(outDir);
            yield return LoadAndSettle();
            var reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            if (reveal != null) reveal.PreviewAt(10000f);
            var input = Motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false;
            Camera cam = Camera.GetComponent<Camera>();
            var log = new List<string>();
            string global = "none";
            RotationComfort comfort = ComfortSettings.Rotation;
            try {
            foreach (string line in shots)
            {
                string[] a = line.Split('|');
                m_Expect = (a.Length > 4 ? a[4] : "").Split(';').FirstOrDefault(x => x.StartsWith("room:"))?.Substring(5);
                m_NeedMain = (a.Length > 4 ? a[4] : "").Split(';').Contains("night");
                // noguide = the crank's guided look off for "before" sweeps (reduced motion: the guide's own off switch)
                ComfortSettings.Rotation = (a.Length > 4 ? a[4] : "").Split(';').Contains("noguide") ? RotationComfort.ReducedMotion : RotationComfort.Smooth;
                foreach (string act in (a.Length > 4 ? a[4] : "").Split(';').Where(x => x.Length > 0))
                {
                    string[] p = act.Split(':');
                    if (p[0] == "night" || p[0] == "day")
                    {
                        NightDirector.Active.SetTimeForTest(p[0] == "night" ? TimeOfDay.Night : TimeOfDay.Day);
                        yield return null;
                        yield return null;
                        if (reveal != null && reveal.State != BoulleeDomeReveal.Phase.Playing) reveal.PreviewAt(10000f);
                        yield return WaitSeconds(0.5f);
                    }
                    else if (p[0] == "mirror")
                    {
                        MirrorController m = Object.FindObjectsByType<MirrorController>(FindObjectsSortMode.None).First(x => x.Id == p[1]);
                        m.SetYawImmediate(float.Parse(p[2]));
                        yield return WaitSeconds(0.4f);
                    }
                    else if (p[0] == "dome" && reveal != null)
                    {
                        if (p[1] == "waiting") reveal.Replay();
                        else reveal.PreviewAt(p[1] == "end" ? 10000f : float.Parse(p[1]));
                        yield return null;
                    }
                    else if (p[0] == "global")
                    {
                        global = p[1];
                        if (reveal != null && reveal.State == BoulleeDomeReveal.Phase.Waiting) reveal.Replay();   // the real values again
                    }
                    else if (p[0] == "live" && reveal != null)
                    {
                        HideHud();
                        reveal.Replay();
                        if (input != null) input.enabled = true;
                        Motor.Teleport(V(a[1]), Quaternion.Euler(0f, float.Parse(a[2]), 0f));
                        Camera.SetPitch(float.Parse(a[3]));
                        while (reveal.State != BoulleeDomeReveal.Phase.Playing) yield return null;
                        foreach (string at in p[1].Split(','))
                        {
                            while (reveal.State == BoulleeDomeReveal.Phase.Playing && reveal.Elapsed < float.Parse(at)) yield return null;
                            yield return null;
                            Shoot(cam, outDir, $"{a[0]}_{at}", log);
                        }
                        while (reveal.State == BoulleeDomeReveal.Phase.Playing) yield return null;
                        if (input != null) input.enabled = false;
                        reveal.PreviewAt(10000f);
                    }
                    else if (p[0] == "wait") yield return WaitSeconds(float.Parse(p[1]));
                    else if (p[0] == "latch")   // latch:N = the first N night locks latched (0 = none)
                    {
                        var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>();
                        graph.RestoreLatches(NullSpace.Puzzles.LevelC5NightAutoplay.Locks.Take(int.Parse(p[1])));
                        yield return WaitSeconds(0.3f);
                    }
                    else if (p[0] == "nodark")
                        foreach (var b in Object.FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                            if (b.gameObject.name == "BoulleeDomeDark") b.enabled = false;
                }
                if ((a.Length > 4 ? a[4] : "").Contains("live:")) continue;
                string grabAct = (a.Length > 4 ? a[4] : "").Split(';').FirstOrDefault(x => x.StartsWith("grab:"));
                if (grabAct != null)
                {
                    yield return GrabSweep(cam, outDir, a[0], V(a[1]), grabAct.Split(':'), log);
                    continue;
                }
                HideHud();
                Motor.MoveInput = Vector2.zero;
                Motor.Teleport(V(a[1]), Quaternion.Euler(0f, float.Parse(a[2]), 0f));
                Camera.SetPitch(float.Parse(a[3]));
                yield return WaitSeconds(1.2f);
                Camera.SetPitch(float.Parse(a[3]));
                yield return null;
                if (global == "sky0") Shader.SetGlobalVector("_BoulleeDomeSky", Vector4.zero);
                if (global == "moon0") Shader.SetGlobalVector("_BoulleeDomeMoon", Vector4.zero);
                LogPose(cam, a[0]);
                Assert.Less((Motor.FeetPosition - V(a[1])).magnitude, 0.15f, $"{a[0]}: the player stands where the shot asks (feet {Motor.FeetPosition})");
                var seat = Object.FindAnyObjectByType<BoulleeDomeSeat>();
                if (reveal != null)
                    Debug.Log($"[C5Look3Shots] state {a[0]}: phase {reveal.State} previewing {reveal.Previewing} t {reveal.Elapsed:F2} " +
                              $"dark {reveal.DarkTarget:F3}/{reveal.DarkWeight:F3} seat {(seat != null ? $"{seat.Shown} arc {seat.Arc:F2}" : "none")}");
                Shoot(cam, outDir, a[0], log);
            }
            } finally { ComfortSettings.Rotation = comfort; }
            Debug.Log($"[C5Look3Shots] {string.Join(" / ", log)}");
        }

        /// <summary>grab:&lt;mirror&gt;:&lt;crank&gt;:&lt;frames&gt; from the line's feet: aims at the crank, takes hold of it through the
        /// interaction ray as a player does (fails when the ray does not hit it), then turns across the whole window
        /// without touching the view: "name_k" at evenly spaced yaws.</summary>
        IEnumerator GrabSweep(Camera cam, string outDir, string name, Vector3 feet, string[] p, List<string> log)
        {
            HideHud();
            MirrorController mirror = Object.FindObjectsByType<MirrorController>(FindObjectsSortMode.None).Single(m => m.Id == p[1]);
            MirrorCrank crank = mirror.Cranks.Single(c => c.Id == p[2]);
            int frames = int.Parse(p[3]);
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(feet, Quaternion.identity);
            yield return WaitSeconds(0.6f);
            Assert.Less((Motor.FeetPosition - feet).magnitude, 0.15f, $"{name}: the player stands where the shot asks (feet {Motor.FeetPosition})");
            Vector3 d = crank.transform.position - cam.transform.position;
            Motor.Teleport(Motor.FeetPosition, Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f));
            Camera.SetPitch(Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            yield return WaitSeconds(0.6f);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.AreSame(crank, interaction.CurrentTarget, $"{name}: the crosshair is on {p[2]}");
            MirrorCrankGuide guide = mirror.GetComponent<MirrorCrankGuide>();
            int guidesBefore = guide != null ? guide.GuidesStarted : 0;
            MirrorCrankGuide.Forget("Level_C5_Monument", mirror.Id); // P0-2: once per mirror; every sweep shows the grab's guide
            Assert.IsTrue(interaction.TryInteract() && crank.IsGrabbed, $"{name}: {p[2]} grabbed ({mirror.LastResult})");
            yield return WaitSeconds(0.2f);
            for (float t = 0f; Camera.Guiding && t < 3f; t += 0.1f) yield return WaitSeconds(0.1f);   // the grab's guided look ran
            yield return WaitSeconds(0.5f);
            Debug.Log($"[C5Look3Shots] {name}: guide completed {Camera.GuideCompleted} pitch {Camera.Pitch:F1}");
            bool look = p.Length > 4 && p[4] == "look";
            MirrorCrankGuide.Row row = MirrorCrankGuide.Find("Level_C5_Monument", mirror.Id, crank.Id);
            float floorY = row != null ? row.landing[1] : Motor.FeetPosition.y;
            // noguide: this grab started no guide (Camera.GuideCompleted is left over from an earlier grab's guide)
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion)
                Assert.AreEqual(guidesBefore, guide != null ? guide.GuidesStarted : 0, $"{name}: noguide");
            else if (row != null) Assert.IsTrue(Camera.GuideCompleted, $"{name}: the guided look ran to its end");
            else Assert.IsFalse(Camera.GuideCompleted, $"{name}: no guide row, no guide");
            for (int k = 0; k < frames; k++)
            {
                mirror.TurnBy(Mathf.Lerp(mirror.YawMin, mirror.YawMax, k / (frames - 1f)) - mirror.Yaw);
                yield return WaitSeconds(0.3f);
                if (look && mirror.PlatePivot != null)
                {
                    // the player turns the head to where the light lands now (the reflected ray meets the landing's level)
                    Vector3 o = mirror.PlatePivot.position, l = mirror.CurrentLight;
                    Vector3 hit = l.y < -0.05f ? o + l * ((floorY - o.y) / l.y) : o;
                    Vector3 to = hit - cam.transform.position;
                    float yawTurn = Vector3.SignedAngle(Vector3.ProjectOnPlane(Motor.transform.forward, Motor.Up), Vector3.ProjectOnPlane(to, Motor.Up), Motor.Up);
                    float pitch = -Mathf.Atan2(Vector3.Dot(to, Motor.Up), Vector3.ProjectOnPlane(to, Motor.Up).magnitude) * Mathf.Rad2Deg;
                    Camera.AddLookDegrees(new Vector2(yawTurn, 0f));   // look input: the guide (if still running) ends here
                    Camera.SetPitch(pitch);
                    yield return WaitSeconds(0.2f);
                }
                Assert.IsTrue(crank.IsGrabbed, $"{name}: still held");
                LogPose(cam, $"{name}_{k} mirror {mirror.Id} yaw {mirror.Yaw:F1} of [{mirror.YawMin}, {mirror.YawMax}] light {mirror.HasLight}");
                Shoot(cam, outDir, $"{name}_{k}", log);
            }
            crank.Release();
            yield return WaitSeconds(0.2f);
        }

        string m_Expect;
        bool m_NeedMain;

        /// <summary>Logs the pose and asserts what every shot must show: the player's body in the room the line names
        /// (room:Room_X, required) and, at night, BoulleeNightLight with its main light.</summary>
        void LogPose(Camera cam, string what)
        {
            string rooms = string.Join(",", Object.FindObjectsByType<NullSpace.Rooms.RoomShell>(FindObjectsSortMode.None)
                .Where(r => r.Contains(Motor.FeetPosition + Vector3.up)).Select(r => r.RoomId));
            var night = Object.FindAnyObjectByType<BoulleeNightLight>();
            string main = night == null ? "no BoulleeNightLight" : ((Light)typeof(BoulleeNightLight).GetField("mainLight",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(night)) != null ? "set" : "NULL";
            Debug.Log($"[C5Look3Shots] pose {what}: cam {cam.transform.position} fwd {cam.transform.forward} feet {Motor.FeetPosition} " +
                      $"room [{rooms}] mainLight {main} night {(night != null && night.Night)}");
            Assert.IsFalse(string.IsNullOrEmpty(m_Expect), $"{what}: the shot line names its room (room:Room_X)");
            Assert.AreEqual(m_Expect, rooms, $"{what}: the player's body is in {m_Expect}");
            if (m_NeedMain) Assert.AreEqual("set", main, $"{what}: BoulleeNightLight.mainLight at night");
        }

        static void HideHud()
        {
            foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
        }

        void Shoot(Camera cam, string outDir, string name, List<string> log)
        {
            // URP renders a camera with a target texture in that texture's format: an 8-bit target clamps the HDR scene
            // (the day dome's glow under its -7 EV grade reads black). NULLSPACE_C5LOOK3_HDR=1: render into a half-float
            // target, then blit to 8-bit sRGB for the file (the game itself renders HDR to the screen)
            bool hdr = Environment.GetEnvironmentVariable("NULLSPACE_C5LOOK3_HDR") == "1";
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            RenderTexture src = hdr ? new RenderTexture(1600, 900, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 1 } : rt;
            RenderTexture keep = cam.targetTexture;
            cam.targetTexture = src;
            cam.Render();
            cam.targetTexture = keep;
            if (hdr)
            {
                Graphics.Blit(src, rt);
                src.Release();
                Object.Destroy(src);
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            float[] lum = tex.GetPixels32().Select(c => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f).OrderBy(x => x).ToArray();
            File.AppendAllText(Path.Combine(outDir, "stats.csv"),
                $"{name},{lum.Average():F4},{lum[lum.Length / 2]:F4},{lum[(int)(lum.Length * 0.95f)]:F4}\n");
            File.WriteAllBytes(Path.Combine(outDir, name + ".jpg"), tex.EncodeToJPG(92));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            log.Add($"{name} ok feet={Motor.FeetPosition}");
        }
    }
}
