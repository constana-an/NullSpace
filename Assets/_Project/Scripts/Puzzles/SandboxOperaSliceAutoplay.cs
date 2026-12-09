using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 vertical slice (concept v0.2 §7 P2a; <c>-level Sandbox_Opera_Slice_01 -autoplay</c>, Development builds).
    /// Box corridor LCORR → seamless into the "second lap" LCORRX → box 13, which hangs over the stage. Batch 2: the gel
    /// rack and the spot's gel port are in the box, so it is one trip down: the moon-blue gel into the spot's port, turn
    /// the spot past the badge and the floor onto the moon (the painted door gets power), take the Moon page, look
    /// through the box window and spot the stage's red door, CONNECT box 13 ↔ stage, down to the wing: Moon page in slot
    /// 1, the Door page from the clip into slot 2, GO (the moon flats come down, the painted door appears and is set to
    /// the foyer), walk through the painted door into the foyer, EXIT.
    /// </summary>
    public class SandboxOperaSliceAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_Opera_Slice_01";
        public const string PageMoon = "Page_Moon", PageDoor = "Page_Door", GelMoon = "Gel_Moon", GelAmber = "Gel_Amber";
        public const string Seat13 = "Seat_13", GelPort = "GelPort_13", Cue1 = "CueSlot_1", Cue2 = "CueSlot_2", Clip = "PageClip";
        public const string Rack1 = "GelRack_1", Rack2 = "GelRack_2", Spot = "Spot_13", Sensor = "Sensor_Moon", Badge = "Sensor_Badge";
        public const string BoxRed = "Socket_L13_R", StageRed = "Socket_STAGE_R", Painted = "Socket_STAGE_Paint", Foyer = "Socket_FOY_Main";
        public const string FlyL = "Fly_MoonL", FlyR = "Fly_MoonR";
        /// <summary>Spot_13's aims in the JSON's order (batch 2): the shelf page, the proscenium badge, the stage floor, the moon.</summary>
        public const int AimRest = 0, AimBadge = 1, AimFloor = 2, AimMoon = 3;
        public override string LevelId => Id;

        /// <summary>World points of the slice (box 13's room origin is (9.3, 5, 2)).</summary>
        public static readonly Vector3
            CorridorEnd = new Vector3(22f, 0f, 4f), BeyondLcN = new Vector3(22f, 0f, 9f),
            BeforeLx13 = new Vector3(27.6f, 0f, -2.5f), BeyondLx13 = new Vector3(32f, 0f, -2.5f),
            // one stand in the box reaches the gel rack, the spot's port and the spot itself
            AtSpot = new Vector3(9.6f, 5f, 2.6f),
            Rack1Aim = new Vector3(9.4f, 6.05f, 3.5f), Rack2Aim = new Vector3(9.95f, 6.05f, 3.5f),
            GelPortAim = new Vector3(8.5f, 6.6f, 2.6f), SpotAim = new Vector3(8.1f, 7.3f, 2.6f),
            AtSeat = new Vector3(9.1f, 5f, 2.75f), SeatAim = new Vector3(8.1f, 5.93f, 3.5f),
            BoxLookout = new Vector3(8.4f, 5f, 1.7f),
            BeforeBoxRed = new Vector3(10.0f, 5f, 2f), BeyondBoxRed = new Vector3(13.5f, 5f, 2f),
            OnStageAtRed = new Vector3(-5.6f, 0f, -3.5f), BeyondStageRed = new Vector3(-9f, 0f, -3.5f),
            OnStageAtWing = new Vector3(-5.6f, 0f, 0f), BeyondStageW = new Vector3(-9f, 0f, 0f),
            AtCue1 = new Vector3(-18.85f, 0f, -1.2f), Cue1Aim = new Vector3(-20.20f, 0.95f, -1.2f),
            AtCue2 = new Vector3(-18.85f, 0f, -0.4f), Cue2Aim = new Vector3(-20.20f, 0.95f, -0.4f),
            AtClip = new Vector3(-18.85f, 0f, 1.2f), ClipAim = new Vector3(-20.20f, 0.95f, 1.2f),
            // slice fix 2026-12-08: the lever stands by the stage door, so pulling it you face the door and see the flats come in
            AtGo = new Vector3(-16.7f, 0f, -2.7f), GoAim = new Vector3(-15.8f, 0.95f, -1.9f),
            WingDoorInside = new Vector3(-16.35f, 0f, 0f), BeyondWrE = new Vector3(-4f, 0f, 0f),
            BeforePainted = new Vector3(0f, 0f, 3.4f), BeyondPainted = new Vector3(0f, 0f, 8f);

        /// <summary>World points the spot's beam should end at, per aim (tests compare the trace's last point).</summary>
        public static readonly Vector3 BadgePoint = new Vector3(0f, 6.5f, -5f), FloorPoint = new Vector3(0f, 0f, 0f),
            MoonPoint = new Vector3(3.5f, 6.5f, 5f), RestPoint = new Vector3(8.1f, 5.9f, 3.5f);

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

            Step("2. Box 13: moon-blue gel from the rack into the spot's port, turn the spot past the badge and the floor onto the moon");
            yield return Use(AtSpot, Rack1Aim, () => carry.Held == GelMoon, "moon-blue gel taken from the rack");
            if (Passed == false) yield break;
            yield return Use(AtSpot, GelPortAim, () => carry.ItemIn(GelPort) == GelMoon, "gel in the spot's port");
            if (Passed == false) yield break;
            FollowSpot spot = FindSpot();
            for (int aim = AimBadge; aim <= AimMoon; aim++)
            {
                int want = aim;
                yield return Use(AtSpot, SpotAim, () => spot.Aim == want, $"spot turned to aim {want}");
                if (Passed == false) yield break;
            }
            yield return Until(() => m_Graph.Graph.Socket(Painted).IsPowered, 3f);
            if (!Check(m_Graph.Graph.Socket(Painted).IsPowered, "moon lit: the painted door has power")) yield break;

            Step("3. Take the Moon page, spot the stage's red door through the box window, CONNECT");
            yield return Use(AtSeat, SeatAim, () => carry.Held == PageMoon, "Moon page taken");
            if (Passed == false) yield break;
            yield return WalkTo(BoxLookout, 0.2f, 6f);
            yield return Discover(StageRed);
            if (!Check(m_Graph.Graph.Socket(StageRed).IsDiscovered, "stage red door discovered through the box window")) yield break;
            yield return ConnectFromAim(BoxRed, StageRed);
            if (Passed == false) yield break;

            Step("4. Down to the stage and into the wing: Moon in slot 1, Door from the clip into slot 2, GO");
            yield return WalkTo(BeforeBoxRed, 0.25f, 6f);
            yield return WalkThrough(BeyondBoxRed, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_STAGE"), $"on the stage (in {PlayerRoomId})")) yield break;
            yield return ToWing();
            if (Passed == false) yield break;
            yield return Use(AtCue1, Cue1Aim, () => carry.ItemIn(Cue1) == PageMoon, "Moon page in slot 1");
            if (Passed == false) yield break;
            yield return Use(AtClip, ClipAim, () => carry.Held == PageDoor, "Door page taken from the clip");
            if (Passed == false) yield break;
            yield return Use(AtCue2, Cue2Aim, () => carry.ItemIn(Cue2) == PageDoor, "Door page in slot 2");
            if (Passed == false) yield break;
            yield return Use(AtGo, GoAim, () => cue.Gos == 1, "GO");
            if (Passed == false) yield break;
            yield return Until(() => !cue.Busy, 15f);
            if (!Check(!m_Graph.Graph.IsConcealed(Painted), "the painted door appears")) yield break;
            if (!Check(m_Graph.Graph.PartnerOf(Painted) == Foyer, "painted door linked to the foyer")) yield break;

            Step("5. Through the painted door: the foyer, EXIT");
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
