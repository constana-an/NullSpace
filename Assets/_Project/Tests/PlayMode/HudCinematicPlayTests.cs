using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// 2026-11-29: once play stops (completion, chapter outro, completion screen, ending) no gameplay panel (scanner,
    /// crosshair, prompts, toasts, banners, mode lines) is drawn over the picture; the scanner is closed. One level per
    /// chapter (and chapter 1's ending); chapter 5's return to the hall is in <see cref="LevelC5FlowPlayTests"/>.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public abstract class HudCinematicPlayTests : LevelRobotFixture
    {
        static readonly string[] Layers =
            { "crosshair-layer", "prompt-layer", "lock-layer", "toast-layer", "verb-layer", "zone-banner-layer", "stuck-layer", "rotate-layer", "scanner-layer" };

        public static void AssertHidden(HUDController hud, bool hidden, string when)
        {
            Assert.AreEqual(hidden, hud.GameplayHidden, when);
            VisualElement root = hud.GetComponent<UIDocument>().rootVisualElement;
            if (hidden && root.Q("save-notice") is VisualElement notice)
                Assert.AreEqual(DisplayStyle.None, notice.resolvedStyle.display, $"save-notice {when}");
            foreach (string name in Layers)
            {
                VisualElement layer = root.Q(name);
                if (layer == null) continue;
                Assert.AreEqual(hidden ? DisplayStyle.None : DisplayStyle.Flex, layer.resolvedStyle.display, $"{name} {when}");
            }
        }

        static bool Advancing(PuzzleDirector level)
        {
            LevelFlowDirector flow = Object.FindObjectsByType<LevelFlowDirector>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.gameObject.scene == level.gameObject.scene);
            return flow != null && flow.Advancing;
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator Completion_HidesTheGameplayPanels_AndClosesTheScanner()
        {
            yield return LoadAndSettle();
            var scanner = Object.FindAnyObjectByType<ScannerView>();
            scanner.Open = true;
            yield return WaitSeconds(0.3f);
            AssertHidden(Hud, false, "while playing");
            Assert.IsTrue(scanner.IsVisible);

            GoalZone goal = Object.FindObjectsByType<GoalZone>(FindObjectsSortMode.None).OrderBy(g => g.GoalId).First();
            Motor.Teleport(goal.transform.position + goal.transform.up * 0.05f, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 4f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State);
            yield return WaitSeconds(0.3f);
            AssertHidden(Hud, true, "after the goal (" + Puzzle.State + ")");
            Assert.IsFalse(scanner.Open);
            Assert.IsFalse(scanner.IsVisible);
            // the last level of a chapter shows the completion band (or the ending); any other level flows straight
            // into the next one, whose HUD is back to normal play
            PuzzleDirector level = Puzzle;
            HUDController hud = Hud; // this level's HUD (FindAny may already see the next level's while it loads)
            yield return WaitUntil(() => level == null || level.State == PuzzleState.Complete || level.State == PuzzleState.Ending,
                ChapterOutroDirector.MoveSeconds + 8f);
            if (level != null && !Advancing(level))
            {
                Assert.That(level.State, NUnit.Framework.Is.EqualTo(PuzzleState.Complete).Or.EqualTo(PuzzleState.Ending));
                yield return WaitSeconds(0.3f);
                AssertHidden(hud, true, "on " + level.State);
            }
            else
            {
                yield return WaitUntil(() => Puzzle != null && Puzzle.State == PuzzleState.Playing && Hud != null, 6f);
                yield return WaitSeconds(0.5f);
                Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "next level");
                AssertHidden(Hud, false, "in the next level");
                Assert.IsFalse(Object.FindAnyObjectByType<ScannerView>().Open, "the next level starts with the scanner closed");
            }
        }
    }

    public class HudCinematicCh1PlayTests : HudCinematicPlayTests
    {
        protected override string SceneName => "Level_01_Entry";

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator Completion_ShowsFailureAboveCinematic_WhenOldSaveIsReadable()
        {
            yield return LoadAndSettle();
            var root = Hud.GetComponent<UIDocument>().rootVisualElement;
            string temp = NullSpace.Core.GameProgress.FilePath + ".tmp";
            System.IO.Directory.CreateDirectory(temp);
            try
            {
                GoalZone goal = Object.FindObjectsByType<GoalZone>(FindObjectsSortMode.None).OrderBy(g => g.GoalId).First();
                Motor.Teleport(goal.transform.position + goal.transform.up * 0.05f, Quaternion.identity);
                yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 4f);
                yield return WaitSeconds(.15f);
                Assert.IsTrue(NullSpace.Core.GameProgress.Current.WriteFailed);
                AssertHidden(Hud, true, "failed completion");
                Button error = root.Q<Button>("save-failure");
                Assert.AreEqual(DisplayStyle.Flex, error.resolvedStyle.display);
                Assert.Greater(error.worldBound.width, 0f);
                Assert.Greater(error.worldBound.height, 0f);
                StringAssert.Contains(NullSpace.Core.UiText.Get("save.progressError"), error.text);
            }
            finally { System.IO.Directory.Delete(temp); }
        }
    }
    public class HudCinematicCh1EndingPlayTests : HudCinematicPlayTests { protected override string SceneName => "Level_06_Outside"; }
    public class HudCinematicCh2PlayTests : HudCinematicPlayTests { protected override string SceneName => "Level_C1M_05_Parcel"; } // old ch2 merged into ch1 (2026-12-02)
    public class HudCinematicCh3PlayTests : HudCinematicPlayTests { protected override string SceneName => "Level_C3_T1_FirstCrease"; }
    public class HudCinematicCh4PlayTests : HudCinematicPlayTests { protected override string SceneName => "Level_C4_School"; }
}
