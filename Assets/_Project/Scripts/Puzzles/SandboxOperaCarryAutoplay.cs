using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry §7 sandbox main solution (<c>-level Sandbox_Opera_Carry_01 -autoplay</c>, Development builds: Release
    /// has no sandboxes): take tag 03 off the counter, place it in locker 03 (east door A_02 gets power), walk through
    /// A_02 into B, EXIT. World: A 8×4×8 at the origin (counter z 1.2–1.8 top 1.05, lockers along the north wall top
    /// 1.2), B east (EXIT pad), R an 8 m cube at x −20 behind the red west door (shelf with a ticket).
    /// </summary>
    public class SandboxOperaCarryAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_Opera_Carry_01";
        public const string Tag = "Tag_03", Ticket = "Ticket_1";
        public const string Counter = "Counter_A", Locker = "Locker_03", WrongLocker = "Locker_01", Gate = "Gate_A", Shelf = "Shelf_R";
        public const string PoweredDoor = "Socket_A_02", RedDoor = "Socket_A_01", BoxHere = "Box_A_1";
        public override string LevelId => Id;

        /// <summary>World points of the sandbox.</summary>
        public static readonly Vector3 CounterTop = new Vector3(0f, 1.08f, 1.5f),
            AtCounter = new Vector3(0f, 0f, 0.5f),
            EastAisle = new Vector3(2.2f, 0f, 0.5f),
            BehindCounterEast = new Vector3(2.2f, 0f, 2.65f),
            AtLocker03 = new Vector3(0f, 0f, 2.65f),
            Locker03 = new Vector3(0f, 1.3f, 3.75f),
            AtLocker01 = new Vector3(-3f, 0f, 2.65f),
            Locker01 = new Vector3(-3f, 1.3f, 3.75f),
            GateAim = new Vector3(-2.5f, 0.5f, -3f),
            AtGate = new Vector3(-2.5f, 0f, -1.8f),
            BeforeA02 = new Vector3(3.2f, 0f, 0f),
            BeyondA02 = new Vector3(6f, 0f, 0f),
            BeforeA01 = new Vector3(-3.2f, 0f, 0f),
            BeyondA01 = new Vector3(-6f, 0f, 0f),
            InR = new Vector3(-18f, 0f, 0f),
            AtShelf = new Vector3(-20f, 0f, -2.2f),
            ShelfAim = new Vector3(-20f, 0.05f, -3.3f);

        protected override IEnumerator Run()
        {
            CarrySystem carry = CarrySystem.Find();
            if (!Check(carry != null, "level has the Carry system")) yield break;
            if (!Check(!carry.Holding && carry.ItemIn(Counter) == Tag, "tag 03 starts on the counter")) yield break;
            if (!Check(!m_Graph.Graph.Socket(PoweredDoor).IsPowered, "A_02 unpowered at the start")) yield break;

            Step("1. Take tag 03 off the counter");
            yield return Use(AtCounter, CounterTop, () => carry.Held == Tag, "tag taken");
            if (Passed == false) yield break;

            Step("2. Round the counter, place it in locker 03: A_02 gets power");
            yield return WalkTo(EastAisle, 0.3f, 8f);
            yield return WalkTo(BehindCounterEast, 0.3f, 8f);
            yield return Use(AtLocker03, Locker03, () => carry.ItemIn(Locker) == Tag, "tag in locker 03");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.Socket(PoweredDoor).IsPowered, "A_02 powered")) yield break;

            Step("3. Through A_02 into B, EXIT");
            yield return WalkTo(BehindCounterEast, 0.3f, 8f);
            yield return WalkTo(EastAisle, 0.3f, 8f);
            yield return WalkTo(BeforeA02, 0.3f, 8f);
            yield return WalkThrough(BeyondA02, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_B"), $"player in Room_B (in {PlayerRoomId})")) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>Walks to <paramref name="from"/>, puts the crosshair on <paramref name="aim"/> and presses interact through the player's ray.</summary>
        protected IEnumerator Use(Vector3 from, Vector3 aim, System.Func<bool> done, string what)
        {
            yield return WalkTo(from, 0.25f, 10f);
            yield return Aim(aim);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            if (!Check(interaction != null, "player has an InteractionController")) yield break;
            interaction.RefreshTarget();
            IInteractable target = interaction.CurrentTarget;
            if (!Check(target != null, $"{what}: something offered (aim {aim})")) yield break;
            interaction.TryInteract();
            m_Camera.SetPitch(0f);
            Check(done(), $"{what} (target {target.Verb})");
        }
    }
}
