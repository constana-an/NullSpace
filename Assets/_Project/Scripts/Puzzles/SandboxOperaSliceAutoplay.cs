using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 vertical slice (concept v0.2 §7 P2a; <c>-level Sandbox_Opera_Slice_01 -autoplay</c>, Development builds).
    /// Box corridor LCORR → seamless into the "second lap" LCORRX → box 13, which hangs over the stage: take the Moon page,
    /// look through the box window and spot the stage's red door, CONNECT box 13 ↔ stage, carry the page to the wing,
    /// prompt book slot 1 + GO (the moon flats come down, the painted door is set), fetch the moon-blue gel, back up to
    /// box 13, gel in the spot, turn it onto the moon (the painted door gets power), back to the desk: Door page in slot 2
    /// + GO (painted door ↔ foyer), walk through the painted door into the foyer, EXIT.
    /// </summary>
    public class SandboxOperaSliceAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_Opera_Slice_01";
        public const string PageMoon = "Page_Moon", PageDoor = "Page_Door", GelMoon = "Gel_Moon", GelAmber = "Gel_Amber";
        public const string Seat13 = "Seat_13", GelPort = "GelPort_13", Cue1 = "CueSlot_1", Cue2 = "CueSlot_2", Clip = "PageClip";
        public const string Rack1 = "GelRack_1", Rack2 = "GelRack_2", Spot = "Spot_13", Sensor = "Sensor_Moon";
        public const string BoxRed = "Socket_L13_R", StageRed = "Socket_STAGE_R", Painted = "Socket_STAGE_Paint", Foyer = "Socket_FOY_Main";
        public const string FlyL = "Fly_MoonL", FlyR = "Fly_MoonR";
        public override string LevelId => Id;

        /// <summary>World points of the slice.</summary>
        public static readonly Vector3
            CorridorEnd = new Vector3(22f, 0f, 4f), BeyondLcN = new Vector3(22f, 0f, 9f),
            BeforeLx13 = new Vector3(27.6f, 0f, -2.5f), BeyondLx13 = new Vector3(32f, 0f, -2.5f),
            InBox = new Vector3(9.3f, 5f, 2.0f), SeatAim = new Vector3(8f, 5.96f, 3.25f),
            BoxLookout = new Vector3(8.6f, 5f, 2.0f),
            BeforeBoxRed = new Vector3(9.7f, 5f, 2f), BeyondBoxRed = new Vector3(13f, 5f, 2f),
            OnStageAtRed = new Vector3(-5.6f, 0f, -3.5f), BeyondStageRed = new Vector3(-9f, 0f, -3.5f),
            OnStageAtWing = new Vector3(-5.6f, 0f, 0f), BeyondStageW = new Vector3(-9f, 0f, 0f),
            AtCue1 = new Vector3(-18.85f, 0f, -1.2f), Cue1Aim = new Vector3(-20.20f, 0.95f, -1.2f),
            AtCue2 = new Vector3(-18.85f, 0f, -0.4f), Cue2Aim = new Vector3(-20.20f, 0.95f, -0.4f),
            AtClip = new Vector3(-18.85f, 0f, 1.2f), ClipAim = new Vector3(-20.20f, 0.95f, 1.2f),
            AtGo = new Vector3(-18.25f, 0f, -2.0f), GoAim = new Vector3(-19.20f, 0.95f, -2.8f),
            AtRack = new Vector3(-15.90f, 0f, -2.0f), Rack1Aim = new Vector3(-15.90f, 1.05f, -3.5f), Rack2Aim = new Vector3(-15.30f, 1.05f, -3.5f),
            WingDoorInside = new Vector3(-16.35f, 0f, 0f), BeyondWrE = new Vector3(-4f, 0f, 0f),
            AtGelPort = new Vector3(9.5f, 5f, 2.0f), GelPortAim = new Vector3(9.1f, 5.96f, 3.25f),
            SpotAim = new Vector3(8.1f, 7.2f, 2.6f),
            BeforePainted = new Vector3(0f, 0f, 3.4f), BeyondPainted = new Vector3(0f, 0f, 8f);

        protected override IEnumerator Run()
        {
            CarrySystem carry = CarrySystem.Find();
            CueSystem cue = CueSystem.Find();
            if (!Check(carry != null && cue != null, "level has Carry and Cue")) yield break;
            if (!Check(m_Graph.Graph.IsConcealed(Painted), "the painted door starts hidden (reads as wall)")) yield break;

            Step("1. Box corridor: the end door leads on into the second lap (13–24)");
            yield return WalkTo(CorridorEnd, 0.3f, 10f);
            yield return WalkThrough(BeyondLcN, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_LCORRX"), $"in the second lap (in {PlayerRoomId})")) yield break;
            yield return WalkTo(BeforeLx13, 0.3f, 10f);
            yield return WalkThrough(BeyondLx13, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_LOGE13"), $"in box 13 (in {PlayerRoomId})")) yield break;

            Step("2. Box 13: take the Moon page, spot the stage's red door through the box window, CONNECT");
            yield return Use(InBox, SeatAim, () => carry.Held == PageMoon, "Moon page taken");
            if (Passed == false) yield break;
            yield return WalkTo(BoxLookout, 0.2f, 6f);
            yield return Discover(StageRed);
            if (!Check(m_Graph.Graph.Socket(StageRed).IsDiscovered, "stage red door discovered through the box window")) yield break;
            yield return ConnectFromAim(BoxRed, StageRed);
            if (Passed == false) yield break;

            Step("3. Down to the stage and into the wing: Moon in slot 1, GO");
            yield return WalkTo(BeforeBoxRed, 0.25f, 6f);
            yield return WalkThrough(BeyondBoxRed, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_STAGE"), $"on the stage (in {PlayerRoomId})")) yield break;
            yield return ToWing();
            yield return Use(AtCue1, Cue1Aim, () => carry.ItemIn(Cue1) == PageMoon, "Moon page in slot 1");
            if (Passed == false) yield break;
            yield return Use(AtGo, GoAim, () => cue.Gos == 1, "GO");
            if (Passed == false) yield break;
            yield return Until(() => !cue.Busy, 15f);
            if (!Check(!m_Graph.Graph.IsConcealed(Painted), "the painted door appears")) yield break;

            Step("4. The moon-blue gel up to box 13's spot; turn it onto the moon");
            yield return Use(AtRack, Rack1Aim, () => carry.Held == GelMoon, "moon-blue gel taken");
            if (Passed == false) yield break;
            yield return WalkTo(WingDoorInside, 0.3f, 8f);
            yield return WalkThrough(BeyondWrE, m_Traversal.TraversalCount + 1, 10f);
            yield return WalkTo(OnStageAtRed, 0.3f, 10f);
            if (!Check(Vector3.Distance(m_Motor.FeetPosition, OnStageAtRed) < 0.6f, $"at the stage's red door (at {m_Motor.FeetPosition})")) yield break;
            yield return WalkThrough(BeyondStageRed, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_LOGE13"), $"back in box 13 (in {PlayerRoomId} at {m_Motor.FeetPosition}, red door partner {m_Graph.Graph.PartnerOf(StageRed)}, traversable {m_Graph.IsTraversable(StageRed)})")) yield break;
            yield return Use(AtGelPort, GelPortAim, () => carry.ItemIn(GelPort) == GelMoon, "gel in the spot's port");
            if (Passed == false) yield break;
            yield return Use(AtGelPort, SpotAim, () => FindSpot()?.Aim == 1, "spot turned onto the moon");
            if (Passed == false) yield break;
            yield return Until(() => m_Graph.Graph.Socket(Painted).IsPowered, 3f);
            if (!Check(m_Graph.Graph.Socket(Painted).IsPowered, "moon lit: the painted door has power")) yield break;

            Step("5. Back to the desk: Door page in slot 2, GO");
            yield return WalkTo(BeforeBoxRed, 0.25f, 6f);
            yield return WalkThrough(BeyondBoxRed, m_Traversal.TraversalCount + 1, 10f);
            yield return ToWing();
            yield return Use(AtClip, ClipAim, () => carry.Held == PageDoor, "Door page taken from the clip");
            if (Passed == false) yield break;
            yield return Use(AtCue2, Cue2Aim, () => carry.ItemIn(Cue2) == PageDoor, "Door page in slot 2");
            if (Passed == false) yield break;
            yield return Use(AtGo, GoAim, () => cue.Gos == 2, "GO");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf(Painted) == Foyer, "painted door linked to the foyer")) yield break;

            Step("6. Through the painted door: the foyer, EXIT");
            yield return WalkTo(WingDoorInside, 0.3f, 8f);
            yield return WalkThrough(BeyondWrE, m_Traversal.TraversalCount + 1, 10f);
            yield return WalkTo(BeforePainted, 0.3f, 10f);
            yield return WalkThrough(BeyondPainted, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_FOYER"), $"in the foyer (in {PlayerRoomId})")) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        protected IEnumerator ToWing()
        {
            yield return WalkTo(OnStageAtWing, 0.3f, 12f);
            yield return WalkThrough(BeyondStageW, m_Traversal.TraversalCount + 1, 10f);
            Check(InRoom("Room_WINGR"), $"in the wing (in {PlayerRoomId})");
        }

        public static FollowSpot FindSpot()
        {
            foreach (FollowSpot s in FollowSpot.All) if (s != null && s.Id == Spot) return s;
            return null;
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
