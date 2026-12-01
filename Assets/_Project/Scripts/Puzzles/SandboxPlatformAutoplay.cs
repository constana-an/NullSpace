using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.0 platform sandbox main solution (<c>-level Sandbox_Platform_01 -autoplay</c>, Development builds):
    /// push the 0.4 m box north onto the plate (the lift rises to the 1.6 m ledge height), climb the 0.9 m step south of
    /// the lift, jump onto the raised lift, walk north onto the ledge to the EXIT.
    /// </summary>
    public class SandboxPlatformAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_Platform_01";
        public const string Lift = "Plat_P_1", BoxId = "Box_P_1";
        public override string LevelId => Id;

        /// <summary>World points (room P at the origin).</summary>
        public static readonly Vector3 OnLift = new Vector3(2.6f, 0f, 2.4f),
            OnPlate = new Vector3(-3f, 0f, -1f),
            BeforeStep = new Vector3(2.4f, 0f, -1.6f),
            OnStep = new Vector3(2.4f, 0.9f, -0.15f),
            OnRaisedLift = new Vector3(2.4f, 1.6f, 1.6f),
            OnLedge = new Vector3(2.4f, 1.6f, 4.8f);

        protected override IEnumerator Run()
        {
            PlatformSystem platforms = PlatformSystem.Find();
            if (!Check(platforms != null, "level has the Platforms system")) yield break;
            MovingPlatform lift = platforms.Platform(Lift);
            MovableBody box = FindObjectsByType<MovableBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.Id == BoxId);
            if (!Check(lift != null && box != null, "lift and box present")) yield break;

            Step("1. Push the box north onto the plate: the lift rises");
            yield return C2AAutoplay.PushTo(m_Motor, m_Camera, box, Vector3.forward,
                new Vector3(OnPlate.x, box.transform.position.y, OnPlate.z), (ok, why) => Check(ok, why));
            if (Passed == false) yield break;
            yield return Until(() => lift.IsMoving, 2f);
            yield return Until(() => !lift.IsMoving, 5f);
            if (!Check(lift.Motion.StopIndex == 1, $"lift on its top stop (offset {lift.Motion.Offset:F2})")) yield break;

            Step("2. Onto the 0.9 m step, then jump onto the raised lift");
            yield return WalkTo(BeforeStep, 0.3f, 15f);
            yield return ClimbTo(OnStep, 0.85f, 6f);
            if (!Check(m_Motor.FeetPosition.y > 0.85f, $"on the step (feet {m_Motor.FeetPosition})")) yield break;
            yield return ClimbTo(OnRaisedLift, 1.55f, 6f);
            if (!Check(ReferenceEquals(m_Motor.GroundSurface, lift), $"on the raised lift (feet {m_Motor.FeetPosition})")) yield break;

            Step("3. North onto the ledge: EXIT");
            yield return WalkTo(OnLedge, 0.3f, 8f);
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>Walks toward <paramref name="target"/>, jumping while grounded below <paramref name="height"/>, until on it.</summary>
        protected IEnumerator ClimbTo(Vector3 target, float height, float timeout)
        {
            float end = Time.time + timeout, nextJump = 0f;
            while (Time.time < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                if (m_Motor.IsGrounded && m_Motor.FeetPosition.y >= height && to.magnitude < 0.35f) break;
                float angle = TurnToward(to);
                m_Motor.MoveInput = Mathf.Abs(angle) < 20f ? new Vector2(0f, Mathf.Clamp(to.magnitude / 0.8f, 0.3f, 1f)) : Vector2.zero;
                if (m_Motor.IsGrounded && m_Motor.FeetPosition.y < height && Time.time >= nextJump && Mathf.Abs(angle) < 10f)
                {
                    m_Motor.RequestJump();
                    nextJump = Time.time + 0.7f;
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 1.5f);
        }
    }
}
