using System.IO;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 5 round 3 (c5-look2-r3): the bridges' three states (BoulleeBridgeState.hlsl).</summary>
    public class BoulleeBridgeStateTests
    {
        [Test]
        public void Clock_PreviewUntilInForce_ThenActive_ThenJoinedWithAFlareThatSettles()
        {
            var c = new BridgeStateClock();
            c.Tick(false, 0.1f);
            Assert.That(c.State, Is.EqualTo(BridgeStateClock.Phase.Preview));
            Assert.That(c.Join, Is.EqualTo(0f));
            c.Tick(true, 0.02f);
            Assert.That(c.State, Is.EqualTo(BridgeStateClock.Phase.Active));
            Assert.That(c.Join, Is.EqualTo(0f));
            float peak = 0f;
            for (int i = 0; i < 200; i++) { c.Tick(true, 0.02f); peak = Mathf.Max(peak, c.Join); }
            Assert.That(c.State, Is.EqualTo(BridgeStateClock.Phase.Joined));
            Assert.That(peak, Is.EqualTo(1f).Within(0.02f));
            Assert.That(c.Join, Is.EqualTo(BridgeStateClock.JoinRest).Within(1e-3f));
            c.Tick(false, 0.02f);
            Assert.That(c.State, Is.EqualTo(BridgeStateClock.Phase.Preview));
            Assert.That(c.Join, Is.EqualTo(0f), "a bridge out of force drops its light at once");
        }

        [Test]
        public void Clock_SettleJoined_StartsAtRestWithoutAFlare()
        {
            var c = new BridgeStateClock();
            c.SettleJoined();
            c.Tick(true, 0.02f);
            Assert.That(c.State, Is.EqualTo(BridgeStateClock.Phase.Joined));
            Assert.That(c.Join, Is.EqualTo(BridgeStateClock.JoinRest).Within(1e-3f));
        }

        // 10 x 3 cells: bank A = column 0, bank B = column 9, chasm between
        static (bool[] chasm, bool[] solid) Grid(int fromCol, int toCol)
        {
            int nx = 10, nz = 3;
            var chasm = new bool[nx * nz];
            var solid = new bool[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                chasm[i + j * nx] = i > 0 && i < nx - 1;
                solid[i + j * nx] = chasm[i + j * nx] && j == 1 && i >= fromCol && i <= toCol;
            }
            return (chasm, solid);
        }

        static string Bank(int i, int j) => i == 0 ? "A" : "B";

        [Test]
        public void SpanMap_ASpanAcrossTwoBanks_IsInForce_AndBrightestNextToEachBank()
        {
            (bool[] chasm, bool[] solid) = Grid(1, 8);
            byte[] map = BoulleeBridgeState.SpanMap(10, 3, chasm, solid, Bank, out bool joins);
            Assert.That(joins, Is.True);
            for (int i = 1; i <= 8; i++) Assert.That(map[(i + 10) * 2], Is.EqualTo(255), $"span cell {i}");
            Assert.That(map[(1 + 10) * 2 + 1], Is.EqualTo(255), "next to bank A");
            Assert.That(map[(8 + 10) * 2 + 1], Is.EqualTo(255), "next to bank B");
            Assert.That(map[(4 + 10) * 2 + 1], Is.LessThan(map[(2 + 10) * 2 + 1]), "fades into the span");
            Assert.That(map[(4 + 0) * 2], Is.EqualTo(0), "a lit cell is no span");
        }

        [Test]
        public void SpanMap_APieceTouchingOneBankOnly_IsAFragment()
        {
            (bool[] chasm, bool[] solid) = Grid(1, 5);
            byte[] map = BoulleeBridgeState.SpanMap(10, 3, chasm, solid, Bank, out bool joins);
            Assert.That(joins, Is.False);
            for (int k = 0; k < 30; k++) Assert.That(map[k * 2], Is.EqualTo(0));
        }

        [Test]
        public void SpanMap_BanksOutsideTheArea_CountAtItsBorder()
        {
            // all chasm (the area lies between the banks, as in D2 / N5); the banks are beyond columns 0 and 9
            int nx = 10, nz = 3;
            var chasm = new bool[nx * nz];
            var solid = new bool[nx * nz];
            for (int k = 0; k < chasm.Length; k++) chasm[k] = true;
            for (int i = 0; i < nx; i++) solid[i + nx] = true;
            string Beyond(int i, int j) => i == 0 ? "A" : i == nx - 1 ? "B" : null;
            byte[] map = BoulleeBridgeState.SpanMap(nx, nz, chasm, solid, Bank, out bool joins, Beyond);
            Assert.That(joins, Is.True);
            Assert.That(map[(0 + nx) * 2 + 1], Is.EqualTo(255), "the border cell next to bank A");
            Assert.That(map[(9 + nx) * 2 + 1], Is.EqualTo(255), "the border cell next to bank B");
            BoulleeBridgeState.SpanMap(nx, nz, chasm, solid, Bank, out bool without);
            Assert.That(without, Is.False, "without the banks beyond, the same cells join nothing");
        }

        [Test]
        public void Shaders_ShareTheThreeStateInclude()
        {
            Assert.That(File.Exists("Assets/_Project/Art/Shaders/BoulleeBridgeState.hlsl"), Is.True);
            foreach (string s in new[] { "SHD_Boullee_Bridge", "SHD_Boullee_AnamorphPaint", "SHD_Boullee_AnamorphInlay", "SHD_Boullee_ShadowSurface" })
            {
                Assert.That(File.ReadAllText($"Assets/_Project/Art/Shaders/{s}.shader"), Does.Contain("#include \"BoulleeBridgeState.hlsl\""), s);
                Assert.That(Shader.Find($"NullSpace/{s}"), Is.Not.Null, s);
            }
        }

        [Test]
        public void JoinColours_KeepEachBridgesOwnLight()
        {
            Assert.That(BoulleeBridgeStateStyle.JoinColours("Room_D2").day, Is.EqualTo(BoulleeBridgeStateStyle.GoldJoin));
            Assert.That(BoulleeBridgeStateStyle.JoinColours("Room_N5").day, Is.EqualTo(BoulleeBridgeStateStyle.MoonJoin));
            Assert.That(BoulleeBridgeStateStyle.JoinColours("Room_S3"), Is.EqualTo((BoulleeBridgeStateStyle.WarmJoin, BoulleeBridgeStateStyle.MoonJoin)));
        }
    }
}
