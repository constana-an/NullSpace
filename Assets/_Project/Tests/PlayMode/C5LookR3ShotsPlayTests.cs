using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-look r3 evidence shots, run on the integration branch (not a gameplay test). Ignored unless env C5LOOK_R3_OUT
    /// names an output folder; writes one jpg per shot plus _log.txt (feet, room, BoulleeNightLight.mainLight per shot).
    /// Fails if the player's body is not in the room a shot is about, or a shot has no main light.
    /// W3 (day): concealed from inside, mid-turn, turned (hatch real), concealed from outside the hatch.
    /// N5 (day): threshold, halfway, gap.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5LookR3Shots : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        const string Cube = "Room_W3", Hatch = "Socket_W3_S", Figure = "F_W5";
        static readonly Vector3 W3Feet = new Vector3(-124.5f, 12.9f, -2.5f);
        static readonly Vector3 W3Eye = new Vector3(-124.5f, 13.65f, -2.0f), W3Look = new Vector3(-126f, 12f, 2.9f);

        string m_Out;
        readonly List<string> m_Log = new List<string>();
        readonly List<string> m_Wrong = new List<string>();

        static IEnumerator Wait(float s)
        {
            float t = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < t) yield return null;
        }

        [UnityTest, Timeout(1200000), AllowStuck("evidence probe teleports and poses the cube")]
        public IEnumerator Shots()
        {
            m_Out = System.Environment.GetEnvironmentVariable("C5LOOK_R3_OUT");
            if (string.IsNullOrEmpty(m_Out)) Assert.Ignore("evidence probe: set C5LOOK_R3_OUT");
            LogAssert.ignoreFailingMessages = true;
            Directory.CreateDirectory(m_Out);
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            yield return LoadAndSettle();
            if (NullSpace.Core.LevelTime.Level != null) NullSpace.Core.LevelTime.Level.ResetToDay();

            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            var input = motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false;
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            Camera cam = motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
            var view = motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;
            RoomShell cube = Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).First(s => s.RoomId == Cube);

            // ---- W3: the reading cube in its solving pose (11, south wall down), the hatch still drawn
            cube.PlaceSavedPose(0, 3);
            yield return Teleport(motor, W3Feet);
            Assert.IsTrue(G.IsConcealed(Hatch), "W3's hatch starts concealed");
            yield return Shoot(cam, motor, "r3_w3_concealed_day", Cube, W3Eye, W3Look);

            // outside the hatch, looking back at it (concealed): the threshold's outer end must not show
            DoorFrame f = cube.GetDoorFrame(Hatch);
            yield return Shoot(cam, motor, "r3_w3_outside_concealed_day", Cube, f.Center + f.Normal * 2.4f + f.Up * 0.6f, f.Center);

            // mid-turn: one pose back, then the shell swung 45 degrees about its pivot (presentation only; the exact
            // pose is put back afterwards). The player stays in the cube.
            cube.PlaceSavedPose(0, 2);
            Transform pivot = cube.transform.Find("RotationPivot");
            Vector3 centre = pivot != null ? pivot.position : cube.transform.position + cube.transform.up * 4f;
            cube.transform.RotateAround(centre, Vector3.right, 45f);
            Physics.SyncTransforms();
            yield return Shoot(cam, motor, "r3_w3_midturn_day", Cube, W3Eye, W3Look);
            cube.PlaceSavedPose(0, 3);
            yield return Teleport(motor, W3Feet);

            // turned and solved: the figure made real reveals the hatch (as AnamorphSystem.SyncGraph does in play)
            var fig = Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.Id == Figure);
            fig.SetRealImmediate(true);
            G.Reveal(Hatch);
            yield return Wait(0.5f);
            m_Log.Add($"W3 pose {cube.Pose.Index} hatch concealed={G.IsConcealed(Hatch)} figure solid={fig.IsSolid}");
            yield return Shoot(cam, motor, "r3_w3_turned_day", Cube, W3Eye, W3Look);

            // ---- N5: the cenotaph entrance, by day
            yield return Teleport(motor, new Vector3(0f, 0.9f, 82f));
            yield return Shoot(cam, motor, "r3_n5_threshold_day", "Room_N5", new Vector3(0f, 1.65f, 80.8f), new Vector3(0f, 2.2f, 100f));
            yield return Teleport(motor, new Vector3(-3f, 0.9f, 83.6f));
            yield return Shoot(cam, motor, "r3_n5_halfway_day", "Room_N5", new Vector3(-3f, 1.65f, 83.6f), new Vector3(-4.5f, 2f, 95f));
            yield return Teleport(motor, new Vector3(-4f, 0.9f, 86.5f));
            yield return Shoot(cam, motor, "r3_n5_gap_day", "Room_N5", new Vector3(-4f, 1.65f, 86.5f), new Vector3(-2f, 2.5f, 100f));

            File.WriteAllLines(Path.Combine(m_Out, "_log.txt"), m_Log);
            Assert.IsEmpty(m_Wrong, string.Join("; ", m_Wrong));
        }

        static IEnumerator Teleport(PlayerMotor motor, Vector3 at)
        {
            motor.MoveInput = Vector2.zero;
            motor.Teleport(at, motor.transform.rotation);
            yield return Wait(1f);
        }

        IEnumerator Shoot(Camera cam, PlayerMotor motor, string name, string room, Vector3 eye, Vector3 look)
        {
            yield return Wait(0.5f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            cam.fieldOfView = 70f;
            string light = MainLight(out bool hasLight);
            bool inRoom = RoomName == room;
            m_Log.Add($"{name} {(inRoom && hasLight ? "ok" : "FAIL")} feet={motor.FeetPosition} room={RoomName} want={room} {light}");
            if (!inRoom) m_Wrong.Add($"{name}: player in {RoomName}, not {room}");
            if (!hasLight) m_Wrong.Add($"{name}: BoulleeNightLight.mainLight is null");
            Write(cam, Path.Combine(m_Out, name + ".jpg"));
            yield return null;
        }

        /// <summary>BoulleeNightLight's main light (private field, read for the log): null is a failure.</summary>
        static string MainLight(out bool present)
        {
            present = false;
            var nl = Object.FindAnyObjectByType<NullSpace.Rendering.BoulleeNightLight>(FindObjectsInactive.Include);
            if (nl == null) return "nightLight=none";
            var field = nl.GetType().GetField("mainLight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var l = field?.GetValue(nl) as Light;
            present = l != null;
            return $"night={nl.Night} mainLight={(l != null ? $"{l.name} {l.color} i={l.intensity}" : "NULL")}";
        }

        static void Write(Camera cam, string path)
        {
            const int W = 1920, H = 1080;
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
