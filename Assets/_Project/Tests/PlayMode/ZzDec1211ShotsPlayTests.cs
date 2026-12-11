using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Evidence shots for Documentation/Testing/Fix_decisions_2026-12-11.md (not gameplay tests). Ignored unless env
    /// DEC1211_OUT names an output folder (and DEC1211_TAG, e.g. before / after, names the files). Renders the player
    /// camera at 1280 × 720 in Play mode, so runtime-only presentation (fill lights, glows, films) is in the picture.
    /// </summary>
    static class Dec1211Shot
    {
        const int W = 1280, H = 720;

        public static string Out
        {
            get
            {
                string dir = System.Environment.GetEnvironmentVariable("DEC1211_OUT");
                if (string.IsNullOrEmpty(dir)) Assert.Ignore("evidence probe: set DEC1211_OUT");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        static string Tag => System.Environment.GetEnvironmentVariable("DEC1211_TAG") is string t && t.Length > 0 ? t : "shot";

        public static void Write(string dir, string name, Vector3 eye, Vector3 lookAt, float fov = 70f)
        {
            Camera cam = Object.FindAnyObjectByType<PlayerCamera>().GetComponent<Camera>();
            Vector3 p0 = cam.transform.position;
            Quaternion r0 = cam.transform.rotation;
            float f0 = cam.fieldOfView;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(lookAt - eye, Vector3.up));
            cam.fieldOfView = fov;
            Write(cam, Path.Combine(dir, $"{name}_{Tag}.jpg"));
            cam.transform.SetPositionAndRotation(p0, r0);
            cam.fieldOfView = f0;
        }

        public static void Write(Camera cam, string path)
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

    /// <summary>Task 1: 1-06 spawn view of the box through H's south window.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZzDec1211ShotsC1M05 : LevelRobotFixture
    {
        protected override string SceneName => LevelC1M05Autoplay.Id;

        [UnityTest, Timeout(300000)]
        public IEnumerator Shots()
        {
            string dir = Dec1211Shot.Out;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            MovableBody box = Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).Single(b => b.Id == "Box_01");
            yield return WaitUntil(() => box.IsGrounded, 3f);
            yield return WaitSeconds(1.5f);
            Camera cam = Camera.GetComponent<Camera>();
            Dec1211Shot.Write(cam, Path.Combine(dir, $"t1_spawn_{System.Environment.GetEnvironmentVariable("DEC1211_TAG")}.jpg"));
            Vector3 eye = cam.transform.position;
            Dec1211Shot.Write(dir, "t1_spawn_box", eye, box.transform.position, 28f);
            Dec1211Shot.Write(dir, "t1_window_close", new Vector3(box.transform.position.x - 0.6f, eye.y, -2.4f), box.transform.position, 60f);
        }
    }

    /// <summary>Task 2: the shed's two doors in 06's roof yard.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZzDec1211ShotsLevel06 : LevelRobotFixture
    {
        protected override string SceneName => "Level_06_Outside";

        [UnityTest, Timeout(300000), AllowStuck("evidence probe teleports into the yard")]
        public IEnumerator Shots()
        {
            string dir = Dec1211Shot.Out;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            RoomShell yard = Graph.Rooms.Single(r => r.RoomId == "Room_FY");
            Vector3 Y(float x, float y, float z) => yard.transform.TransformPoint(new Vector3(x, y, z));
            Motor.Teleport(Y(3.5f, 1.1f, -5f), Quaternion.identity);
            yield return WaitSeconds(1.5f);
            Dec1211Shot.Write(dir, "t2_south_door_from_pad", Y(0f, 1.65f, -7.4f), Y(0f, 1.2f, -1.7f), 60f);
            Dec1211Shot.Write(dir, "t2_south_door_wide", Y(5.5f, 1.65f, -7.5f), Y(0f, 1.3f, -1.0f), 70f);
            Dec1211Shot.Write(dir, "t2_north_door", Y(3.5f, 1.65f, 7.5f), Y(0f, 1.2f, 1.7f), 60f);
            Dec1211Shot.Write(dir, "t2_from_gate", Y(7.0f, 1.65f, 3.4f), Y(0f, 1.3f, 0f), 70f);
        }
    }

    /// <summary>Task 3: Snow Inn dawn, the brass plate on Inlet_A's stop lever before and after the D1 hint.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZzDec1211ShotsSnowInn : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        [UnityTest, Timeout(300000), AllowStuck("evidence probe teleports to the gallery")]
        public IEnumerator Shots()
        {
            string dir = Dec1211Shot.Out;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            Assert.IsTrue(Puzzle.RequestActSwitch(2, "Socket_BATH_01"));
            yield return WaitUntil(() => Puzzle.ActSwitchCount == 1 && Puzzle.State == PuzzleState.Playing
                                         && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 8f);
            foreach (ExteriorBounds b in Object.FindObjectsByType<ExteriorBounds>(FindObjectsSortMode.None)) b.enabled = false;
            RoomShell pond = Graph.Rooms.Single(r => r.RoomId == "Room_POND");
            Transform plaque = pond.transform.Find($"{GreyboxRoomBuilder.InteractionPointsName}/InletPlaque_Inlet_A_Valve");
            Assert.IsNotNull(plaque, "Inlet_A valve plaque");
            Vector3 at = plaque.position;
            Motor.Teleport(pond.transform.TransformPoint(new Vector3(5.5f, 2.52f, 5.6f)), Quaternion.identity);
            yield return WaitSeconds(1.0f);
            Vector3 near = at + new Vector3(-2.6f, 0.35f, -0.9f), far = at + new Vector3(-6.5f, 0.9f, -3.5f);
            Dec1211Shot.Write(dir, "t3_plate_near_0_idle", near, at, 55f);
            Dec1211Shot.Write(dir, "t3_plate_far_0_idle", far, at, 60f);
            WaterSystem water = WaterSystem.Find();
            Assert.IsTrue(water.Turn("Valve_POND"));
            yield return WaitUntil(() => !water.Rules.IsMoving("Valve_POND"), 8f);
            yield return null;
            Dec1211Shot.Write(dir, "t3_plate_near_1_hint", near, at, 55f);
            Dec1211Shot.Write(dir, "t3_plate_far_1_hint", far, at, 60f);
            yield return WaitSeconds(7f);
            Dec1211Shot.Write(dir, "t3_plate_near_2_gentle", near, at, 55f);
            if (water.Rules.IsOpen("Inlet_A")) water.Toggle("Inlet_A");
            yield return WaitSeconds(0.2f);
            Dec1211Shot.Write(dir, "t3_plate_near_3_closed", near, at, 55f);
        }
    }
}
