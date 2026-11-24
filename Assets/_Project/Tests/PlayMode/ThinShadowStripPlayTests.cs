using System.Collections;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// User decision 2026-11-24 (continuous mirrors, option a): a visible shadow can be stepped on — the runtime does
    /// not filter thin strips — and the solver judges them with the support model (Tools/LevelSolver/ch5_geometry.py
    /// SUPPORT_RADIUS = 0.34: the capsule's bottom sphere rests on any floor edge within 0.34 m of the body axis).
    /// These cases pin the motor to that model with shadow-floor-like colliders (0.3 m slabs, top at the surface) over
    /// the Sandbox_Shadow_02 chasm; tests/test_ch5_geometry.py ThinStripTests gives the solver the same strips and expects
    /// the same answers.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ThinShadowStripPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Shadow_02";

        /// <summary>Same value as ch5_geometry.SUPPORT_RADIUS (the solver side).</summary>
        public const float SupportRadius = 0.34f;
        const float Cell = 0.0625f;   // one shadow cell: the narrowest strip a mask can produce
        const float X = 7.03125f;     // a cell centre in the lit chasm (no shadow there at the start; see FallingIntoThePit)
        const float BankEdge = -6f;   // near bank z -16..-6
        const float End = -2f;

        static MirrorSystem System => MirrorSystem.Find();
        static Vector3 W(float x, float z) => new Vector3(x, 12f, z);

        GameObject m_Strips;

        public override void TearDown()
        {
            if (m_Strips != null) Object.Destroy(m_Strips);
            base.TearDown();
        }

        void Strip(float x, float width, float z0, float z1)
        {
            if (m_Strips == null) m_Strips = new GameObject("ThinStripProbe");
            var go = new GameObject($"Strip_{x:0.00}_{z0:0.00}");
            go.transform.SetParent(m_Strips.transform, false);
            go.transform.position = new Vector3(x, 12f - ShadowSurface.FloorThickness * 0.5f, (z0 + z1) * 0.5f);
            go.AddComponent<BoxCollider>().size = new Vector3(width, ShadowSurface.FloorThickness, z1 - z0);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// From the bank walks the line x = <paramref name="line"/> out over the chasm to z = −2.6 (stops early on a
        /// fall: the pit puts the player back on the bank) and checks the outcome against the support model.
        /// </summary>
        IEnumerator Run(float line, bool expectAcross, string what, float jumpAtZ = float.NaN)
        {
            for (float z = BankEdge + 0.1f; z < End; z += 0.2f)
                Assert.IsFalse(System.Surface("S_Chasm").IsSolidAt(W(line, z)), $"no mask shadow on the test line at z {z}");
            yield return WalkTo(W(line, -8f), 0.1f);
            Vector3 target = W(line, -2.6f);
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 6f;
            bool jumped = false;
            while (RobotTime < end && System.FallCount == 0 && Motor.FeetPosition.z < target.z)
            {
                FaceToward(target);
                if (!jumped && !float.IsNaN(jumpAtZ) && Motor.FeetPosition.z >= jumpAtZ)
                {
                    jumped = true;
                    Press(m_Keyboard.spaceKey);
                    yield return null;
                    Release(m_Keyboard.spaceKey);
                }
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            bool across = System.FallCount == 0 && Motor.FeetPosition.z > -3f && Mathf.Abs(Motor.FeetPosition.y - 12f) < 0.4f;
            Assert.AreEqual(expectAcross, across,
                $"{what}: feet {Motor.FeetPosition}, falls {System.FallCount} (support model says {(expectAcross ? "across" : "falls")})");
        }

        [UnityTest]
        public IEnumerator OneCellStrip_CarriesThePlayer()
        {
            yield return LoadAndSettle();
            Strip(X, Cell, BankEdge - 0.2f, End);
            yield return Run(X, true, "one-cell (6 cm) strip, walking on its axis");
        }

        [UnityTest]
        public IEnumerator OffsetWithinTheSupportRadius_StillCarries()
        {
            yield return LoadAndSettle();
            Strip(X, Cell, BankEdge - 0.2f, End);
            // body axis 0.25 m beside the strip: the strip is 0.22 m from the axis (< 0.34) — the body model (a 0.35 m
            // disc on shadow) says no, the support model says yes.
            yield return Run(X + 0.25f, true, "0.25 m beside a one-cell strip");
        }

        [UnityTest]
        public IEnumerator OffsetBeyondTheSupportRadius_Falls()
        {
            yield return LoadAndSettle();
            Strip(X, Cell, BankEdge - 0.2f, End);
            yield return Run(X + 0.45f, false, "0.45 m beside a one-cell strip (edge 0.42 m away)");
        }

        [UnityTest]
        public IEnumerator GapNarrowerThanTwiceTheSupport_IsSteppedAcross()
        {
            yield return LoadAndSettle();
            Strip(X, 0.5f, BankEdge - 0.2f, -4.3f);
            Strip(X, 0.5f, -3.7f, End);
            yield return Run(X, true, "0.6 m lit gap between two strips");
        }

        /// <summary>Wider than 2 x the support, but walking pace carries the body over (solver: JUMP_GAP joins it).</summary>
        [UnityTest]
        public IEnumerator GapWiderThanTwiceTheSupport_IsWalkedAcross()
        {
            yield return LoadAndSettle();
            Strip(X, 0.5f, BankEdge - 0.2f, -4.4f);
            Strip(X, 0.5f, -3.6f, End);
            yield return Run(X, true, "0.8 m lit gap between two strips");
        }

        /// <summary>ch5_geometry.JUMP_GAP 2.0: held centres 0.92 m apart across a 1.6 m lit gap are jumped.</summary>
        [UnityTest]
        public IEnumerator GapWithinTheJump_IsJumped()
        {
            yield return LoadAndSettle();
            Strip(X, 0.5f, BankEdge - 0.2f, -4.8f);
            Strip(X, 0.5f, -3.2f, 0.5f);   // long: a running jump flies about 3.8 m (lands near z -1.2)
            yield return Run(X, true, "1.6 m lit gap, jumped from the strip's end", -5.0f);
        }

        /// <summary>A 2.8 m lit gap (held centres 2.12 m apart, beyond JUMP_GAP), walked: into the pit.</summary>
        [UnityTest]
        public IEnumerator GapBeyondTheJump_WalkedInto_Falls()
        {
            yield return LoadAndSettle();
            Strip(X, 0.5f, BankEdge - 0.2f, -5.7f);
            Strip(X, 0.5f, -2.9f, End);
            yield return Run(X, false, "2.8 m lit gap between two strips");
        }
    }
}
