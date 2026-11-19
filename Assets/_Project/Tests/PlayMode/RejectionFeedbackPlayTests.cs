using System.Collections;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Polish 2026-11-19 (playtest log: 55 "fixed door" CONNECT rejections in chapter 4, mostly on the open classroom
    /// door under the crosshair while the room's red door was a hatch). CONNECT names the aimed fixed door before the
    /// player confirms and lists the room's red doors with where they are; the same rejection again explains itself;
    /// Settings → UI scale scales the HUD panel without touching the PanelSettings asset.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class RejectionFeedbackPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Prototype_01";

        [UnityTest]
        public IEnumerator Connect_AimedFixedDoor_IsNamed_RedHatchListed_SecondTryExplains()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(0f, 0f, 19f), Quaternion.Euler(0f, 180f, 0f)); // room B, facing its fixed south door
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_B", 3f);
            yield return AimAt(Graph.FrameOf("Socket_B_01").Center);
            yield return Tap(m_Keyboard.cKey);
            yield return null;
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Assert.AreEqual("Socket_B_01", Connect.AimedSocket);
            Assert.IsTrue(Connect.AimedIsFixed);
            CollectionAssert.AreEqual(new[] { "Socket_B_02" }, Connect.RedDoorsInRoom());
            string red = UiText.Get("connect.place.ceiling", RoomGraphManager.ShortName("Socket_B_02"));
            StringAssert.Contains(UiText.Get("connect.roomRed", red), Hud.ModeHintText);
            StringAssert.Contains(RoomGraphManager.ShortName("Socket_B_01"), Hud.ModeHintText);

            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(UiText.Get("connect.reject.notReconfigurable"), Hud.ToastText, "first try: the short toast");
            Assert.IsFalse(Hud.RejectionExplained);
            yield return WaitSeconds(0.5f);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsTrue(Hud.RejectionExplained, "second try: the explanation");
            Assert.AreEqual(UiText.Get("connect.reject.notReconfigurable.more", red), Hud.ToastText);
        }

        [UnityTest]
        public IEnumerator UiScale_ScalesTheHudPanel_LeavesTheAssetAlone()
        {
            yield return LoadAndSettle();
            UIDocument hud = Hud.GetComponent<UIDocument>();
            PanelSettings asset = hud.panelSettings;
            float baseScale = asset.scale;
            try
            {
                GameSettings.SetUiScale(1.25f);
                yield return null;
                Assert.AreNotSame(asset, hud.panelSettings, "a runtime copy, not the asset");
                Assert.AreEqual(baseScale * 1.25f, hud.panelSettings.scale, 1e-4f);
                Assert.AreEqual(baseScale, asset.scale, 1e-6f, "the asset is untouched");
                GameSettings.SetUiScale(1f);
                yield return null;
                Assert.AreEqual(baseScale, hud.panelSettings.scale, 1e-4f);
            }
            finally
            {
                GameSettings.ResetToDefaults(includeComfort: false);
            }
        }
    }
}
