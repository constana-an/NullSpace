using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 big level <c>Level_C7_Opera</c> (concept v0.2 §4.0, P2b), act 0 序曲 (<c>-level Level_C7_Opera -autoplay</c>).
    /// P1: through the west lobby into the cloakroom, tag 07 from the counter onto locker 07's holder (its niche door
    /// slides up), the ticket from the niche, back to the foyer, the ticket into the gate (the stalls door gets power),
    /// into the stalls and up through the high west window: the box-level corridor's red door is discovered.
    /// P2: back to the foyer, up the east stair to the mezzanine (the passage to the box level is roped off), CONNECT the
    /// mezzanine's red door to the corridor's, through, EXIT (temporary act-0 goal). Generator: gen_c7_opera.py.
    /// </summary>
    public class LevelC7OperaAutoplay : AutoplayRunner
    {
        public const string Id = "Level_C7_Opera";
        public const string Tag = "Tag_07", Ticket = "Ticket_07";
        public const string Counter = "Counter_C", Locker = "Locker_07", Niche = "Locker07_Niche", Gate = "Gate_Foyer";
        public const string LockerDoor = "Locker07_Door";
        public const string StallsDoor = "Socket_FOY_N", MezzRed = "Socket_MEZZ_R", CorridorRed = "Socket_LC1_R";
        public override string LevelId => Id;
        public override float TimeoutSeconds => 240f;

        /// <summary>World points (gen_c7_opera.py: foyer centre (0, 0, 5.3), cloakroom (-13.4, 0, 7.85), mezzanine floor 3.2).</summary>
        public static readonly Vector3
            BeforeFoyerW = new Vector3(-9.3f, 0f, 3.48f), BeyondFoyerW = new Vector3(-12.5f, 0f, 3.48f),
            BeforeCloak = new Vector3(-13.18f, 0f, 3.6f), BeyondCloak = new Vector3(-13.18f, 0f, 6.5f),
            AtCounter = new Vector3(-14.2f, 0f, 6.5f), CounterAim = new Vector3(-14.2f, 1.05f, 7.56f),
            CounterEnd = new Vector3(-11.6f, 0f, 6.5f), BehindCounter = new Vector3(-11.6f, 0f, 8.7f),
            AtLocker = new Vector3(-13.19f, 0f, 8.7f), LockerAim = new Vector3(-13.19f, 0.98f, 9.65f),
            NicheAim = new Vector3(-13.19f, 1.42f, 10.05f),
            CloakInside = new Vector3(-13.18f, 0f, 6.0f), BeyondCloakS = new Vector3(-13.18f, 0f, 2.6f),
            LobbyEast = new Vector3(-12.0f, 0f, 3.48f), BeyondWcE = new Vector3(-8.5f, 0f, 3.48f),
            AtGate = new Vector3(0f, 0f, 6.6f), GateAim = new Vector3(0f, 1.05f, 7.6f),
            PastGate = new Vector3(1.3f, 0f, 8.6f), BeforeStalls = new Vector3(0f, 0f, 9.5f), BeyondStalls = new Vector3(0f, 0f, 15.5f),
            StallsLookout = new Vector3(2f, 0f, 16.9f),
            StallsInside = new Vector3(0f, 0f, 15.4f), BeyondStallsS = new Vector3(0f, 0f, 9.0f),
            FoyerEastWalk = new Vector3(3.5f, 0f, 9.0f), FoyerEastFront = new Vector3(3.5f, 0f, 3.6f),
            StairFoot = new Vector3(6.5f, 0f, 3.6f), StairTop = new Vector3(6.5f, 3.2f, 9.7f), BeyondStairTop = new Vector3(6.5f, 3.2f, 12.5f),
            MezzMid = new Vector3(6.5f, 3.2f, 12.3f), AtMezzRed = new Vector3(-9.5f, 3.2f, 12.3f), BeyondMezzRed = new Vector3(-9.5f, 3.2f, 15.5f);

        protected override IEnumerator Run()
        {
            CarrySystem carry = CarrySystem.Find();
            if (!Check(carry != null, "level has Carry")) yield break;
            if (!Check(!m_Graph.Graph.Socket(StallsDoor).IsPowered, "the stalls door starts without power")) yield break;

            Step("P1-1. Foyer -> west lobby -> cloakroom");
            yield return WalkTo(BeforeFoyerW, 0.3f, 15f);
            yield return WalkThrough(BeyondFoyerW, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_WCORR"), $"in the west lobby (in {PlayerRoomId})")) yield break;
            yield return WalkTo(BeforeCloak, 0.3f, 10f);
            yield return WalkThrough(BeyondCloak, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_CLOAK"), $"in the cloakroom (in {PlayerRoomId})")) yield break;

            Step("P1-2. Tag 07 from the counter onto locker 07's holder: the niche door slides up, the ticket");
            yield return Use(AtCounter, CounterAim, () => carry.Held == Tag, "tag 07 taken from the counter");
            if (Passed == false) yield break;
            yield return WalkTo(CounterEnd, 0.3f, 8f);
            yield return WalkTo(BehindCounter, 0.3f, 8f);
            yield return Use(AtLocker, LockerAim, () => carry.ItemIn(Locker) == Tag, "tag 07 on locker 07's holder");
            if (Passed == false) yield break;
            PlatformSystem platforms = PlatformSystem.Find();
            yield return Until(() => platforms != null && !platforms.Platform(LockerDoor).IsMoving
                                     && platforms.Platform(LockerDoor).Motion.Target == 1, 3f);
            yield return Use(AtLocker, NicheAim, () => carry.Held == Ticket, "ticket taken from locker 07's niche");
            if (Passed == false) yield break;

            Step("P1-3. Back to the foyer: the ticket into the gate, the stalls door gets power");
            yield return WalkTo(BehindCounter, 0.3f, 8f);
            yield return WalkTo(CounterEnd, 0.3f, 8f);
            yield return WalkTo(CloakInside, 0.3f, 8f);
            yield return WalkThrough(BeyondCloakS, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_WCORR"), $"back in the west lobby (in {PlayerRoomId})")) yield break;
            yield return WalkTo(LobbyEast, 0.3f, 8f);
            yield return WalkThrough(BeyondWcE, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_FOYER"), $"back in the foyer (in {PlayerRoomId})")) yield break;
            yield return Use(AtGate, GateAim, () => carry.ItemIn(Gate) == Ticket, "ticket in the gate");
            if (Passed == false) yield break;
            yield return Until(() => m_Graph.Graph.Socket(StallsDoor).IsPowered, 2f);
            if (!Check(m_Graph.Graph.Socket(StallsDoor).IsPowered, "the stalls door has power")) yield break;

            Step("P1-4. Into the stalls; up through the high west window: the box-level corridor's red door");
            yield return WalkTo(PastGate, 0.3f, 8f);
            yield return WalkTo(BeforeStalls, 0.3f, 8f);
            yield return WalkThrough(BeyondStalls, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_STALLS"), $"in the stalls (in {PlayerRoomId})")) yield break;
            yield return WalkTo(StallsLookout, 0.3f, 8f);
            yield return Discover(CorridorRed);
            if (!Check(m_Graph.Graph.Socket(CorridorRed).IsDiscovered, "corridor red door discovered through the windows")) yield break;

            Step("P2-1. Back to the foyer, up the east stair to the mezzanine");
            yield return WalkTo(StallsInside, 0.3f, 8f);
            yield return WalkThrough(BeyondStallsS, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_FOYER"), $"back in the foyer (in {PlayerRoomId})")) yield break;
            yield return WalkTo(FoyerEastWalk, 0.3f, 8f);
            yield return WalkTo(FoyerEastFront, 0.3f, 8f);
            yield return WalkTo(StairFoot, 0.3f, 8f);
            yield return WalkTo(StairTop, 0.3f, 10f);
            yield return WalkThrough(BeyondStairTop, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_MEZZ"), $"on the mezzanine (in {PlayerRoomId})")) yield break;

            Step("P2-2. CONNECT the mezzanine's red door to the corridor's; through; EXIT");
            yield return WalkTo(MezzMid, 0.3f, 6f);
            yield return WalkTo(AtMezzRed, 0.3f, 12f);
            yield return ConnectFromAim(MezzRed, CorridorRed);
            if (Passed == false) yield break;
            yield return WalkThrough(BeyondMezzRed, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_LCORR1"), $"in the box-level corridor (in {PlayerRoomId})")) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>Walks to <paramref name="from"/>, puts the crosshair on <paramref name="aim"/> and presses interact through the player's ray.</summary>
        protected IEnumerator Use(Vector3 from, Vector3 aim, System.Func<bool> done, string what)
        {
            yield return WalkTo(from, 0.25f, 12f);
            yield return Aim(aim);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            IInteractable target = interaction.CurrentTarget;
            if (!Check(target != null, $"{what}: something offered (aim {aim}, at {m_Motor.FeetPosition})")) yield break;
            interaction.TryInteract();
            yield return null;
            m_Camera.SetPitch(0f);
            Check(done(), $"{what} (target {target.Verb})");
        }
    }
}
