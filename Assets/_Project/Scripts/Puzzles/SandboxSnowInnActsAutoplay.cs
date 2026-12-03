using System.Collections;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 phase 2 sandbox main solution (<c>-level Sandbox_SnowInn_Acts_01 -autoplay</c>, Development builds): at dusk the
    /// side room S and its egg, then north through A_X into B (night starts: the pool is frozen, the box waits in B's
    /// corner, the side door is snowed in), across the ice to B_X (pinned on at night) into C (dawn: the pool thaws,
    /// B_01 is forgotten), and down to the walk-out goal. World: A at the origin, S at x −12, B at z 20 (decks top 0.9,
    /// pool x −3…3), C at z 40.
    /// </summary>
    public class SandboxSnowInnActsAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Acts_01";
        public override string LevelId => Id;

        public const string Egg = "c6.side.sandbox", Pool = "Pool_P";
        public static readonly Vector3 BeyondAS = new Vector3(-7f, 0f, 0f), EggFeet = new Vector3(-13.5f, 0f, 0f),
            BeyondS01 = new Vector3(-6f, 0f, 0f), BeyondAX = new Vector3(0f, 0f, 7f),
            IceMiddle = new Vector3(0f, 0.8f, 20f), EastDeck = new Vector3(4.5f, 0.9f, 21f), BeyondBX = new Vector3(5.5f, 0.9f, 27f);

        protected override IEnumerator Run()
        {
            ActDirector acts = ActDirector.Active;
            WaterSystem water = WaterSystem.Find();
            if (!Check(acts != null && acts.CurrentId == "dusk", "the level starts at dusk")) yield break;
            if (!Check(water != null && !water.IsFrozen(Pool), "the pool is water at dusk")) yield break;

            Step("1. Side room S: the egg");
            yield return WalkThrough(BeyondAS, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_S"), $"player in Room_S (in {PlayerRoomId})")) yield break;
            yield return WalkTo(EggFeet, 0.3f, 6f, () => GameProgress.Current.HasEgg(Egg));
            yield return Until(() => GameProgress.Current.HasEgg(Egg), 1f);
            if (!Check(GameProgress.Current.HasEgg(Egg), "egg found")) yield break;
            yield return WalkThrough(BeyondS01, m_Traversal.TraversalCount + 1, 10f);

            Step("2. North through A_X: night");
            yield return WalkThrough(BeyondAX, m_Traversal.TraversalCount + 1, 10f);
            yield return Until(() => acts.CurrentId == "night" && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending, 6f);
            if (!Check(acts.CurrentId == "night", $"night started (act {acts.CurrentId})")) yield break;
            if (!Check(water.IsFrozen(Pool), "the pool froze")) yield break;
            if (!Check(InRoom("Room_B"), $"player in Room_B (in {PlayerRoomId})")) yield break;

            Step("3. Across the ice to B_X: dawn");
            yield return WalkTo(IceMiddle, 0.6f, 8f);
            yield return WalkTo(EastDeck, 0.6f, 8f);
            if (!Check(water.ReturnCount == 0, "nobody was put back from the ice")) yield break;
            yield return WalkThrough(BeyondBX, m_Traversal.TraversalCount + 1, 10f);
            yield return Until(() => acts.CurrentId == "dawn" && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending, 6f);
            if (!Check(acts.CurrentId == "dawn", $"dawn started (act {acts.CurrentId})")) yield break;
            if (!Check(!water.IsFrozen(Pool), "the pool thawed")) yield break;

            Step("4. Walk out");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            if (!Check(m_Puzzle.WalkOutro, "walk-down outro")) yield break;
            Pass();
        }
    }
}
