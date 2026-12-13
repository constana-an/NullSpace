using System.IO;
using System.Text.RegularExpressions;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    public class IceDiagnosticsTests
    {
        [Test]
        public void Parse_ReadsDecimalAndHex_DefaultsToZero()
        {
            Assert.AreEqual(0, IceDiagnostics.Parse(new[] { "NULL SPACE", "-level", "Level_C6_SnowInn" }));
            Assert.AreEqual(0, IceDiagnostics.Parse(null));
            Assert.AreEqual(32, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "32" }));
            Assert.AreEqual(5, IceDiagnostics.Parse(new[] { "x", "-ICEDIAG", "0x5" }));
        }

        [Test]
        public void FloorGrainAndRim_AreIndependentAndCombinable()
        {
            Assert.AreEqual(IceDiagnostics.FilterFloorGrain, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "1024" }));
            Assert.AreEqual(IceDiagnostics.FeatherFloorRim, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "2048" }));
            Assert.AreEqual(IceDiagnostics.FilterFloorGrain | IceDiagnostics.FeatherFloorRim,
                IceDiagnostics.Parse(new[] { "x", "-iceDiag", "0xC00" }));
            Assert.AreEqual(4095, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "4095" }));
            Assert.AreEqual(IceDiagnostics.LiftFloorRim, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "32768" }));
            Assert.AreEqual(IceDiagnostics.LiftFloorRimWide | IceDiagnostics.FilterFloorGrain,
                IceDiagnostics.Parse(new[] { "x", "-iceDiag", "0x10400" }));
        }

        [Test]
        public void Parse_RejectsOutOfRangeOrMissing()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[IceDiag\] ignoring"));
            Assert.AreEqual(0, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "-1" }));
            LogAssert.Expect(LogType.Warning, new Regex(@"\[IceDiag\] ignoring"));
            Assert.AreEqual(0, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "4096" }));
            LogAssert.Expect(LogType.Warning, new Regex(@"\[IceDiag\] ignoring"));
            Assert.AreEqual(0, IceDiagnostics.Parse(new[] { "x", "-iceDiag", "0x20000" }));
            LogAssert.Expect(LogType.Warning, new Regex(@"\[IceDiag\] ignoring"));
            Assert.AreEqual(0, IceDiagnostics.Parse(new[] { "x", "-iceDiag" }));
        }

        [Test]
        public void Shader_DeclaresTheGlobalOutsideTheMaterialBuffer_AndNoKeyword()
        {
            string text = File.ReadAllText("Assets/_Project/Art/Shaders/SHD_SnowInn_Ice.shader");
            int end = text.IndexOf("CBUFFER_END", System.StringComparison.Ordinal);
            int global = text.IndexOf("float _NS_IceDiag;", System.StringComparison.Ordinal);
            Assert.Greater(global, end, "_NS_IceDiag must stay outside UnityPerMaterial (SRP Batcher)");
            StringAssert.DoesNotContain("ICE_DIAG_", text, "diagnostics must not add keywords");
        }
    }
}
