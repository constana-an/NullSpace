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
    /// active look; dome:end = closed), wait:&lt;s&gt;.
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
                        reveal.PreviewAt(p[1] == "end" ? 10000f : float.Parse(p[1]));
                        yield return null;
                    }
                    else if (p[0] == "wait") yield return WaitSeconds(float.Parse(p[1]));
                }
                foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
                Motor.MoveInput = Vector2.zero;
                Motor.Teleport(V(a[1]), Quaternion.Euler(0f, float.Parse(a[2]), 0f));
                Camera.SetPitch(float.Parse(a[3]));
                yield return WaitSeconds(1.2f);
                Camera.SetPitch(float.Parse(a[3]));
                yield return null;
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                RenderTexture keep = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = keep;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, a[0] + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex);
                rt.Release();
                Object.Destroy(rt);
                log.Add($"{a[0]} ok feet={Motor.FeetPosition}");
            }
            Debug.Log($"[C5Look3Shots] {string.Join(" / ", log)}");
        }
    }
}
