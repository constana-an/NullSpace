using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 3 paper polish (2026-11-19 playtest, finale F3: the player CONNECTed a folded panel three times and stood
    /// on a lit crease for two and a half minutes; the cut progress was only the crosshair ring). Comic_v2 levels:
    /// a folded panel keeps its paper look (cream frame, crease, dog-ears; no Signal Red frame), CONNECT on it names
    /// FOLD and explains on the second try, the beam rim flashes once when light reaches a panel, and the cut sheet
    /// shows the hold on the paper (slit + scissors), undone on release and kept full once cut.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3PaperFoldPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C3_T1_FirstCrease";
        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        static Renderer Part(string id, string suffix) => Graph.RoomOf(id).transform.Find("Geometry/FoldFrame_" + id + "_" + suffix).GetComponent<Renderer>();

        [UnityTest]
        public IEnumerator FoldedPanel_StaysPaper_NotARedDoor()
        {
            yield return LoadAndSettle();
            const string h = "Socket_H_f1", p = "Socket_P_f1";
            Assert.IsFalse(Part(h, "Ears").enabled, "sealed: the open look is hidden");
            Assert.IsFalse(Part(h, "Crease").enabled);
            foreach (string bar in new[] { "Left", "Right", "Top", "Bottom" })
                StringAssert.DoesNotContain("FrameRed", Part(h, bar).sharedMaterial.name, "fold frame bars are paper, not a red door frame");

            G.Discover(h); G.Discover(p);
            FoldResult result = G.Fold(h, p, _ => false);
            Assert.AreEqual(FoldRejection.None, result.Rejection);
            Assert.IsTrue(result.Succeeded);
            yield return null;
            foreach (string piece in new[] { "Ears", "EarRed", "Crease", "Left", "Top" })
                Assert.IsTrue(Part(h, piece).enabled, piece + " shows while folded");
            Assert.IsTrue(Part(p, "Ears").enabled, "both ends");
            Assert.IsEmpty(Graph.RoomOf(h).transform.Find("Geometry").GetComponentsInChildren<Collider>(true), "presentation only");
            var glow = Object.FindObjectsByType<ComicFoldGlow>(FindObjectsSortMode.None).Where(g => g.socketId == h).ToArray();
            Assert.AreEqual(1, glow.Length, "every fold panel has a beam rim");
            Assert.IsFalse(glow[0].IsLit, "no sun in T1");
            Assert.IsFalse(glow[0].rim.enabled);
        }
    }

    /// <summary>Beam rim: Level_C3_B2_ShadowPlay, the sun through H's skylight crosses H_f1 (folded to T_f1 at start);
    /// folding H_f1 to B_f1 brings the light to B_f1, whose rim flashes once and then stays soft.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3PaperBeamPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C3_B2_ShadowPlay";

        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Connect_OnFoldPanel_NamesFold_SecondTryExplains()
        {
            yield return LoadAndSettle();
            const string h = "Socket_H_f1";
            DoorFrame f = Graph.FrameOf(h);
            Vector3 n = Vector3.ProjectOnPlane(f.Normal, Vector3.up).normalized;
            Motor.Teleport(f.LowestPoint - n * 2.5f, Quaternion.LookRotation(n, Vector3.up));
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            yield return AimAt(f.Center);
            yield return Tap(m_Keyboard.cKey);
            yield return null;
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Assert.AreEqual(h, Connect.AimedSocket);
            Assert.AreEqual(SocketKind.Fold, Connect.AimedKind);
            Assert.IsFalse(Connect.AimedIsFixed, "a crease is not a fixed door");
            string fold = Motor.GetComponent<PlayerInputController>().BindingLabel("FoldMode");
            StringAssert.Contains(UiText.Get("connect.aimFold", RoomGraphManager.ShortName(h), fold,
                Motor.GetComponent<PlayerInputController>().BindingLabel("Cancel")), Hud.ModeHintText);

            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(UiText.Get("connect.reject.foldPanel", fold), Hud.ToastText);
            StringAssert.Contains("FOLD", Hud.ToastText);
            Assert.IsFalse(Hud.RejectionExplained);
            yield return WaitSeconds(0.5f);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsTrue(Hud.RejectionExplained);
            Assert.AreEqual(UiText.Get("connect.reject.foldPanel.more", fold), Hud.ToastText);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode, "nothing selected");
        }

        static ComicFoldGlow Glow(string id) => Object.FindObjectsByType<ComicFoldGlow>(FindObjectsSortMode.None).Single(g => g.socketId == id);

        [UnityTest, AllowStuck("this lighting fixture intentionally performs B2's fatal premature fold")]
        public IEnumerator LightReachingAPanel_FlashesItsRimOnce()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(Glow("Socket_H_f1").IsLit, "the start beam crosses H_f1");
            Assert.AreEqual(0, Glow("Socket_H_f1").FlashCount, "no flash for light already there at level start");
            Assert.IsTrue(Glow("Socket_H_f1").rim.enabled);
            Assert.IsFalse(Glow("Socket_B_f1").IsLit);
            Assert.IsFalse(Glow("Socket_B_f1").rim.enabled);

            G.Discover("Socket_H_f1"); G.Discover("Socket_B_f1");
            Assert.AreEqual(FoldRejection.None, G.Fold("Socket_H_f1", "Socket_B_f1", _ => false).Rejection);
            yield return WaitUntil(() => Glow("Socket_B_f1").IsLit, 1f);
            Assert.AreEqual(1, Glow("Socket_B_f1").FlashCount);
            yield return WaitSeconds(0.2f);
            Assert.Greater(Glow("Socket_B_f1").RimAlpha, ComicFoldGlow.SteadyAlpha + 0.1f, "flashing");
            yield return WaitSeconds(ComicFoldGlow.FlashSeconds);
            Assert.AreEqual(ComicFoldGlow.SteadyAlpha, Glow("Socket_B_f1").RimAlpha, 1e-3f, "then a soft rim while lit");
            Assert.AreEqual(1, Glow("Socket_B_f1").FlashCount, "one flash");
            Assert.IsEmpty(Glow("Socket_B_f1").GetComponentsInChildren<Collider>(true));
        }
    }

    /// <summary>Cut progress on the paper: Level_C3_F2_LightCut, H_c on H's east wall (the start room).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3PaperCutPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C3_F2_LightCut";
        const string HC = "Socket_H_c";

        static ComicCutProgress Sheet(string id) => Object.FindObjectsByType<ComicCutProgress>(FindObjectsSortMode.None).Single(c => c.socketId == id);
        static CutInteraction Cut => Motor.GetComponent<CutInteraction>();
        static int SlitVerts(string id) => Sheet(id).slit.sharedMesh.vertexCount;

        [UnityTest]
        public IEnumerator HoldDrawsTheCutOnThePaper_ReleaseRestores_DoneKeepsFullSlit()
        {
            yield return LoadAndSettle();
            DoorFrame f = Graph.FrameOf(HC);
            Vector3 n = Vector3.ProjectOnPlane(f.Normal, Vector3.up).normalized;
            Motor.Teleport(f.LowestPoint - n * 1.6f, Quaternion.LookRotation(n, Vector3.up));
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            ComicCutProgress sheet = Sheet(HC);
            Vector3 rest = sheet.ScissorsLocal;
            int restDashes = sheet.dashes.sharedMesh.vertexCount;
            Assert.AreEqual(0f, sheet.Progress);
            Assert.AreEqual(0, SlitVerts(HC), "no slit before cutting");

            yield return AimAt(f.Center);
            Assert.AreEqual(HC, Cut.AimedCut);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return WaitUntil(() => Cut.HoldProgress >= 0.45f, 1f);
            Assert.AreEqual(HC, Cut.HeldSocket);
            yield return null;
            Assert.Greater(sheet.Progress, 0.3f);
            Assert.Less(sheet.Progress, 1f);
            Assert.Greater(SlitVerts(HC), 0, "the cut part is a slit");
            Assert.Less(sheet.dashes.sharedMesh.vertexCount, restDashes, "dashes behind the scissors are gone");
            Assert.Greater(Vector3.Distance(sheet.ScissorsLocal, rest), 1f, "the scissors ride the line");
            // ... on the sheet itself, in the world (they once landed at the room origin, out of sight)
            Vector3 onSheet = Vector3.ProjectOnPlane(sheet.scissors.position - f.Center, f.Normal);
            Assert.Less(onSheet.magnitude, 0.75f * Mathf.Max(f.Width, f.Height), "scissors drawn on the panel");
            Assert.Less(Mathf.Abs(Vector3.Dot(sheet.scissors.position - f.Center, f.Normal)), f.Thickness, "scissors on the panel's face");
            Release(m_Keyboard.eKey);
            yield return null;
            yield return null;
            Assert.IsFalse(G.IsCut(HC));
            Assert.AreEqual(0f, sheet.Progress, "release: back to the start");
            Assert.AreEqual(0, SlitVerts(HC));
            Assert.AreEqual(restDashes, sheet.dashes.sharedMesh.vertexCount);
            Assert.Less(Vector3.Distance(sheet.ScissorsLocal, rest), 1e-3f);

            yield return AimAt(f.Center);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return WaitUntil(() => G.IsCut(HC), 1.5f);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.IsTrue(G.IsCut(HC));
            Assert.AreEqual(1f, sheet.Progress, "cut: the full slit stays while the sheet fades");
            Assert.AreEqual(1f, Sheet("Socket_G_c").Progress, "the other side too");
            Assert.AreEqual(0, sheet.dashes.sharedMesh.vertexCount);
            Assert.IsEmpty(sheet.GetComponentsInChildren<Collider>(true));
        }
    }
}
