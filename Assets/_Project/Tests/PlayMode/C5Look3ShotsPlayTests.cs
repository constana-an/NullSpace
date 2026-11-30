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
            string list = Path.Combine(Application.dataPath, "..", "AgentScripts", $"c5look3_{tag}.txt");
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
            foreach (string line in shots)
            {
                string[] a = line.Split('|');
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
                HideHud();
                Motor.MoveInput = Vector2.zero;
                Motor.Teleport(V(a[1]), Quaternion.Euler(0f, float.Parse(a[2]), 0f));
                Camera.SetPitch(float.Parse(a[3]));
                yield return WaitSeconds(1.2f);
                Camera.SetPitch(float.Parse(a[3]));
                yield return null;
                if (global == "sky0") Shader.SetGlobalVector("_BoulleeDomeSky", Vector4.zero);
                if (global == "moon0") Shader.SetGlobalVector("_BoulleeDomeMoon", Vector4.zero);
                Debug.Log($"[C5Look3Shots] pose {a[0]}: cam {cam.transform.position} fwd {cam.transform.forward} feet {Motor.FeetPosition}");
                var seat = Object.FindAnyObjectByType<BoulleeDomeSeat>();
                if (reveal != null)
                    Debug.Log($"[C5Look3Shots] state {a[0]}: phase {reveal.State} previewing {reveal.Previewing} t {reveal.Elapsed:F2} " +
                              $"dark {reveal.DarkTarget:F3}/{reveal.DarkWeight:F3} seat {(seat != null ? $"{seat.Shown} arc {seat.Arc:F2}" : "none")}");
                Shoot(cam, outDir, a[0], log);
            }
            Debug.Log($"[C5Look3Shots] {string.Join(" / ", log)}");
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
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            log.Add($"{name} ok feet={Motor.FeetPosition}");
        }
    }
}
