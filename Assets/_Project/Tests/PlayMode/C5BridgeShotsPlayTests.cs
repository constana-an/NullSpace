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
    /// c5-bridge-flush evidence shots (not a gameplay test). Ignored unless env C5BRIDGE_OUT names an output folder;
    /// 1920 × 1080 jpgs plus _log_bridges.txt. For each sample figure: both plank ends seen from the bank (the joint
    /// with the floor) and the paint from just behind the eye, before (not real) and after (real) the figure is real;
    /// door figures from just behind the eye. Day figures by day, night figures at night with their stars counted lit.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5BridgeShots : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        const int W = 1920, H = 1080;
        readonly List<string> m_Log = new List<string>();

        static readonly string[] DayFigures = { "F_S2", "F_W1", "F_W2", "F_W4", "F_W5", "F_S1" };
        static readonly string[] NightFigures = { "F_S3", "F_HW_N", "F_N_N", "F_D_N", "F_N" };

        static string Out()
        {
            string outDir = System.Environment.GetEnvironmentVariable("C5BRIDGE_OUT");
            if (string.IsNullOrEmpty(outDir)) Assert.Ignore("evidence probe: set C5BRIDGE_OUT");
            Directory.CreateDirectory(outDir);
            return outDir;
        }

        static IEnumerator Wait(float s)
        {
            float t = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < t) yield return null;
        }

        [UnityTest, Timeout(1200000), AllowStuck("evidence probe teleports")]
        public IEnumerator Bridges()
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            yield return LoadAndSettle();
            Camera cam = PrepareCamera();
            var figures = Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .ToDictionary(f => f.Id);
            foreach (var (time, ids) in new[] { (TimeOfDay.Day, DayFigures), (TimeOfDay.Night, NightFigures) })
            {
                NightDirector.Active?.SetTimeForTest(time);
                yield return Wait(0.6f);
                foreach (string id in ids)
                {
                    if (!figures.TryGetValue(id, out AnamorphFigure f)) { m_Log.Add($"{id}: missing"); continue; }
                    if (time == TimeOfDay.Night) f.SetNightState(true, true);
                    foreach (bool real in new[] { false, true })
                    {
                        f.SetRealImmediate(real);
                        foreach (var (name, eye, look) in Views(f))
                        {
                            yield return Pose(cam, eye, look);
                            f.SetRealImmediate(real); // a timed figure lapses while the camera moves
                            yield return Wait(0.3f);
                            Write(cam, Path.Combine(outDir, $"{id}_{name}_{(real ? "after" : "before")}.jpg"));
                        }
                    }
                    if (f.IsBridge && f.Bridge != null)
                    {
                        var filter = f.Bridge.GetComponentInChildren<MeshFilter>(true);
                        m_Log.Add($"{id}: real={f.IsReal} mesh={(filter != null ? filter.sharedMesh.name : "-")} " +
                                  $"paint={string.Join(",", f.Paint.Where(r => r != null).Select(r => r.sharedMaterial != null ? r.sharedMaterial.name : "-").Distinct())}");
                    }
                    f.SetRealImmediate(false);
                }
            }
            File.WriteAllLines(Path.Combine(outDir, "_log_bridges.txt"), m_Log);
        }

        /// <summary>Bridges: each end from the bank beyond it (off to one side, looking back at the joint) and the paint
        /// from 1 m behind the eye. Doors: from 1 m behind the eye.</summary>
        static IEnumerable<(string, Vector3, Vector3)> Views(AnamorphFigure f)
        {
            Vector3 back = -f.ViewForward;
            back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
            Vector3 eye = f.Eye + back * 1.0f + Vector3.up * 0.15f;
            yield return ("eye", eye, eye + f.ViewForward * 6f);
            if (!f.IsBridge || f.Bridge == null) yield break;
            var box = f.Bridge.GetComponent<BoxCollider>();
            Transform t = f.Bridge.transform;
            float inner = box.size.z * 0.5f - 0.3f;
            Vector3 top = t.TransformPoint(new Vector3(0f, box.size.y * 0.5f, 0f));
            Vector3 flat = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flat).normalized;
            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 end = top + t.forward * (sign * inner);
                Vector3 cam = end + flat * (sign * 2.4f) + side * 1.3f + Vector3.up * 1.1f;
                yield return (sign < 0 ? "from" : "to", cam, end - flat * (sign * 0.6f));
                Vector3 low = end + flat * (sign * 1.6f) - side * 1.6f + Vector3.up * 0.45f;
                yield return (sign < 0 ? "from_low" : "to_low", low, end);
            }
        }

        Camera PrepareCamera()
        {
            var input = Motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false;
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;
            return Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
        }

        IEnumerator Pose(Camera cam, Vector3 eye, Vector3 look)
        {
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(eye - Vector3.up * 1.6f, Quaternion.identity); // the room under the camera (culling)
            Motor.EnterStasis();
            yield return null;
            cam.fieldOfView = 70f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            yield return null;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
        }

        static void Write(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var srgb = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, srgb);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            RenderTexture.active = srgb;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.Destroy(tex);
            rt.Release();
            srgb.Release();
        }
    }
}
