using System.Collections;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 outdoor props (Editor/SchoolExterior.cs, 2026-11-19): the playground football is kicked by walking into
    /// it, is never something to stand on, stays on the playground and goes back to its spot on Reset; the goal nets
    /// catch it; the flag rope moves; the lobby's high-window sun follows its sensor.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4ExteriorPropsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";
        const float GroundY = -0.15f;   // = SchoolExterior.GroundY
        const float NetDepth = 1.25f;   // = SchoolExterior.NetDepthBottom

        static SchoolFootball Ball => Object.FindAnyObjectByType<SchoolFootball>();

        [UnityTest, Timeout(300000)]
        public IEnumerator Football_WalkIntoIt_Kicked_NeverAStep_StaysOnPlayground_ResetPutsItBack()
        {
            yield return LoadAndSettle();
            SchoolFootball ball = Ball;
            Assert.IsNotNull(ball, "football in the scene");
            Assert.IsEmpty(ball.GetComponentsInChildren<Collider>(true), "the football has no collider");
            Vector3 home = ball.Home;
            Vector3 dir = new Vector3(-1f, 0f, -0.6f).normalized;          // toward the centre circle
            Vector3 start = new Vector3(home.x, GroundY, home.z) - dir * 3f;
            Motor.Teleport(start, Quaternion.LookRotation(dir, Vector3.up));
            yield return WaitSeconds(0.5f);
            float groundFeet = Motor.FeetPosition.y;
            float highest = groundFeet;
            int kicks = ball.KickCount;
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 3f;
            while (RobotTime < end)
            {
                FaceToward(start + dir * 12f);
                highest = Mathf.Max(highest, Motor.FeetPosition.y);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(2f);
            Assert.Greater(ball.KickCount, kicks, "walking into the ball kicks it");
            Vector3 flat = ball.transform.position - home;
            flat.y = 0f;
            Assert.Greater(flat.magnitude, 1.5f, "the kick sent the ball along");
            Assert.Greater(Vector3.Dot(flat, dir), 0f, "forward, the way the player walked");
            Assert.Less(highest - groundFeet, 0.03f, "the player never rose onto the ball (it is not a step)");
            Assert.Zero(ball.RespawnCount, "it stayed in the playground");

            // a hard kick toward the east goal: the net (no collider) stops it inside the playground
            SchoolGoalNet east = null;
            foreach (SchoolGoalNet n in Object.FindObjectsByType<SchoolGoalNet>(FindObjectsSortMode.None))
                if (n.outward.x > 0f) east = n;
            Assert.IsNotNull(east, "east goal net");
            ball.transform.position = east.mouth + Vector3.up * 0.4f - east.outward * 1.5f;
            ball.Launch(east.outward * 14f + Vector3.up * 1.5f);
            yield return WaitSeconds(2.5f);
            Assert.Greater(east.Catches, 0, "the net caught the ball");
            Assert.Less(Vector3.Dot(ball.transform.position - east.mouth, east.outward), NetDepth + 0.2f, "and held it in the goal");
            Assert.Zero(ball.RespawnCount, "it stayed in the playground");

            // flung at the perimeter wall: it bounces back and stays inside
            ball.transform.position = new Vector3(19f, 0.3f, -36f);
            ball.Launch(new Vector3(0f, 6f, -25f));
            yield return WaitSeconds(3f);
            Assert.Greater(ball.transform.position.z, -39.45f, "inside the south wall");
            Assert.Greater(ball.transform.position.y, GroundY - 0.05f, "on the ground, not under it");

            Puzzle.RequestRestart();
            yield return WaitUntil(() => Vector3.Distance(Ball.transform.position, Ball.Home) < 0.01f, 6f);
            Assert.Less(Vector3.Distance(Ball.transform.position, Ball.Home), 0.01f, "Reset puts the ball back on its spot");
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 38 s (2026-12-07)
        public IEnumerator FlagRope_Sways_LobbySun_FollowsItsSensor()
        {
            yield return LoadAndSettle();
            var rope = Object.FindAnyObjectByType<SchoolFlagRope>();
            Assert.IsNotNull(rope, "flag rope");
            LineRenderer line = rope.GetComponentInChildren<LineRenderer>();
            Vector3 a = line.GetPosition(SchoolFlagRope.Points / 2);
            yield return WaitSeconds(0.7f);
            Vector3 b = line.GetPosition(SchoolFlagRope.Points / 2);
            Assert.Greater(Vector3.Distance(a, b), 1e-4f, "the halyard moves in the wind");
            Assert.Less(rope.Swing, 0.08f, "but stays taut (a few centimetres)");

            var sun = Object.FindAnyObjectByType<SchoolLobbySun>();
            Assert.IsNotNull(sun, "lobby sun");
            Assert.IsTrue(sun.HasSensor, "found Sensor_LOBBY");
            Assert.IsFalse(sun.SensorLit, "the lobby sensor is dark at the start");
            Assert.Less(sun.Level, 0.01f, "blinds shut, no sun at the start");
            sun.Notify(true);
            yield return WaitSeconds(3f);
            Assert.Greater(sun.Level, 0.99f, "sensor lit: blinds open, the sun comes in");
            sun.Notify(false);
            yield return WaitSeconds(3f);
            Assert.Less(sun.Level, 0.01f, "and goes again when it goes dark");
        }
    }
}
