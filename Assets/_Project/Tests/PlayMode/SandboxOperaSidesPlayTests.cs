using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// <c>C7_SideQuests_Plan_v0.1</c> Q0 on <c>Sandbox_Opera_Sides_01</c> (the acts sandbox plus a side tag): zone-less
    /// side quests found by taking an item (<c>eggItem</c>) or filling a slot (<c>eggSlot</c>), no egg cube and no exit
    /// hint for them; the kept tag (<c>keep</c>, spare <c>Clip_S</c>) stays where it was put across the act start, in
    /// hand it goes to its spare, and Reset / reload return it to its act-start place.
    /// World: A at the origin (tag on Shelf_3, Locker_S, Clip_S), B at z 20 (egg box at B (2.5, -2.5)).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxOperaSidesPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Opera_Sides_01";

        const string Tag = "Tag_13", Locker = "Locker_S", Spare = "Clip_S", Shelf = "Shelf_3", Gel = "Gel_Amber";
        const string TakeEgg = "c7.side.sandtake", SlotEgg = "c7.side.sandtag", BoxEgg = "c7.side.sandbox";

        static ActDirector Acts => ActDirector.Active;
        static CarrySystem C => CarrySystem.Find();
        static SideQuestDirector Side => SideQuestDirector.Active;

        static void Place(Vector3 feet, float yaw = 0f) => Motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Acts, "acts director");
            Assert.IsNotNull(Side, "side quest director");
            Assert.AreEqual(ItemLocation.InSlot(Shelf), C.Location(Tag), "level start");
        }

        IEnumerator IntoActTwo()
        {
            Place(new Vector3(0f, 0f, 2.5f));
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.ActSwitchCount > 0, 4f);
            Release(m_Keyboard.wKey);
            yield return Settled();
        }

        IEnumerator Settled()
        {
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 4f);
            yield return WaitSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator Eggs_ThroughTheItem_NoCube_NoExitHint_BoxEggStillWorks()
        {
            yield return Begin();
            Assert.IsNull(GameObject.Find("Egg_" + TakeEgg), "an eggItem quest has no egg cube");
            Assert.IsNull(GameObject.Find("Egg_" + SlotEgg), "an eggSlot quest has no egg cube");
            Assert.IsNotNull(GameObject.Find("Egg_" + BoxEgg), "a box quest still has its cube");
            Assert.IsFalse(Side.IsDiscovered(TakeEgg), "a zone-less quest is never 'discovered'");

            Assert.IsTrue(C.Take(Tag));
            yield return WaitUntil(() => GameProgress.Current.HasEgg(TakeEgg), 1f);
            Assert.IsFalse(GameProgress.Current.HasEgg(SlotEgg), "the locker is still empty");
            Assert.AreEqual(UiText.Get("hud.egg.found", UiText.Get("c7.side.sandbox")), Hud.ToastText);

            Assert.IsTrue(C.Place(Locker));
            yield return WaitUntil(() => GameProgress.Current.HasEgg(SlotEgg), 1f);
            Assert.AreEqual(2, Side.FoundCount);
            Assert.IsTrue(GameObject.Find("EggDisplay_" + SlotEgg) != null, "its display shows once found");

            Place(new Vector3(0f, 0f, 2f));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, Acts.ExitHintCount, "zone-less quests never raise the exit hint");

            yield return IntoActTwo();
            Assert.AreEqual("two", Acts.CurrentId);
            Place(new Vector3(2.5f, 0f, 17.5f));
            yield return WaitUntil(() => GameProgress.Current.HasEgg(BoxEgg), 1f);
            Assert.AreEqual(3, Side.FoundCount);
        }

        [UnityTest]
        public IEnumerator KeptItem_StaysInItsSlotAcrossTheActStart_RestartAndReloadKeepIt()
        {
            yield return Begin();
            Assert.IsTrue(C.Take(Tag));
            Assert.IsTrue(C.Place(Locker));
            yield return IntoActTwo();
            Assert.AreEqual("two", Acts.CurrentId);
            Assert.AreEqual(ItemLocation.InSlot(Locker), C.Location(Tag), "kept where it was put");
            Assert.AreEqual(ItemLocation.InSlot(Locker), C.InitialLocation(Tag), "that is its act-start place");
            Assert.AreEqual(ItemLocation.InSlot("Shelf_2"), C.Location(Gel), "the act table still places the gel");

            yield return LoadAndSettle();
            Assert.AreEqual("two", Acts.CurrentId, "reloaded into act two");
            Assert.AreEqual(ItemLocation.InSlot(Locker), C.Location(Tag), "after the reload");
            Assert.AreEqual(ItemLocation.InSlot(Locker), C.InitialLocation(Tag), "and still its act-start place");

            Puzzle.RequestRestart(); // clears the checkpoint, so last: a reset inside act two
            yield return Settled();
            Assert.AreEqual("two", Acts.CurrentId);
            Assert.AreEqual(ItemLocation.InSlot(Locker), C.Location(Tag), "after the restart");
        }

        [UnityTest]
        public IEnumerator KeptItem_InHandAtTheActStart_GoesToItsSpare_UntouchedStays()
        {
            yield return Begin();
            Assert.IsTrue(C.Take(Tag));
            yield return IntoActTwo();
            Assert.IsNull(C.Held, "nothing in hand after the switch");
            Assert.AreEqual(ItemLocation.InSlot(Spare), C.Location(Tag), "in hand: to its spare");
            Assert.AreEqual(ItemLocation.InSlot(Spare), C.InitialLocation(Tag));

            yield return LoadAndSettle(); // a fresh act two from its checkpoint: the saved spare
            Assert.AreEqual(ItemLocation.InSlot(Spare), C.Location(Tag));
        }
    }
}
