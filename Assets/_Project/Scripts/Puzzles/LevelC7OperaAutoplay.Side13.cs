using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NullSpace.Puzzles
{
    /// <summary><c>-operaDetours</c>: the box-13 line, N2 (page 13, the painted door's third landing), N1 (tag 13, the
    /// cloakroom's hidden compartment) and N3 (seat 13). The main route without the flag does not come here.</summary>
    public partial class LevelC7OperaAutoplay
    {
        const string Page13 = "Page_13", Clip13 = "Clip_13", Tag13 = "Tag_13", Ticket13 = "Ticket_13", Door14 = "Socket_LX_14";
        static readonly Vector3 AtClip13 = new Vector3(17.05f, .85f, 50.23f);

        static bool Egg(string id) => GameProgress.Current.HasEgg("c7.side." + id);

        /// <summary>Intermission, in the cube with empty hands: upside down, page 13 off the ceiling, onto its clip at the
        /// prompt desk, and back into the cube (the main route needs the hand for the street page).</summary>
        IEnumerator VisitPage13()
        {
            Step("N2-1. The cube upside down: page 13 from its ceiling");
            var slot = CarrySystem.Find().SlotView("Ceil_13").transform;
            yield return WalkTo(CubeCentre, .3f, 8f);
            for (int i = 0; i < 2; i++)
            {
                yield return Rotate(1);
                if (Passed == false) yield break;
            }
            yield return Slot("Ceil_13", Page13, slot.position + new Vector3(-1.1f, 0f, -.9f), true);
            if (Passed == false) yield break;
            yield return WalkTo(CubeCentre, .3f, 8f);
            for (int i = 0; i < 2; i++)
            {
                yield return Rotate(-1);
                if (Passed == false) yield break;
            }
            if (!Check(m_Graph.IsTraversable("Socket_CUBE_S"), "cube back at its entrance with the page")) yield break;
            foreach (var (socket, room) in new[] { ("Socket_CUBE_S", "Room_STORE"), ("Socket_ST_S", "Room_XCORR"), ("Socket_XC_WR", "Room_WINGR") })
            {
                yield return Cross(socket, room);
                if (Passed == false) yield break;
            }
            yield return Slot(Clip13, Page13, AtClip13, false);
            if (Passed == false) yield break;
            yield return Through(WingRNorth, BeyondWingRN, "Room_XCORR");
            if (Passed == false) yield break;
            yield return Through(CorridorAtStore, BeyondStoreS, "Room_STORE");
            if (Passed == false) yield break;
            yield return Through(StoreNorth, BeyondCubeS, Cube);
        }

        /// <summary>Act 2, at the prompt desk with 「月」 in the first slot and empty hands; ends there the same way.</summary>
        IEnumerator VisitBox13(Vector3 secondSlot)
        {
            var platforms = PlatformSystem.Find();
            Step("N2-2. 「月」「13」: the painted door comes out at door 14");
            yield return Slot(Clip13, Page13, AtClip13, true);
            if (Passed == false) yield break;
            yield return Slot("CueSlot_2", Page13, secondSlot, false);
            if (Passed == false) yield break;
            yield return PullGo(Door14);
            if (Passed == false) yield break;
            if (!Check(Egg("page13"), "the page 13 egg")) yield break;
            yield return Cross("Socket_WR_W", "Room_STAGE");
            if (Passed == false) yield break;
            yield return WalkTo(new Vector3(0f, .85f, 51f), .2f, 12f);
            yield return Cross(Paint, "Room_LCORRX");
            if (Passed == false) yield break;

            Step("N1-1. Box 13's wall case is open: the tag");
            yield return Cross("Socket_LX_13", "Room_LOGE13");
            if (Passed == false) yield break;
            if (!Check(platforms.Platform("Case13_Door").Motion.Target == 1, "the cue raised the case's door")) yield break;
            yield return Slot("Case_13", Tag13, new Vector3(15.15f, 7.6f, 50f), true);
            if (Passed == false) yield break;
            yield return Cross("Socket_L13_S", "Room_LCORRX");
            if (Passed == false) yield break;
            yield return Cross(Door14, "Room_STAGE");
            if (Passed == false) yield break;

            Step("N1-2. With the tag down through the house to the cloakroom");
            yield return WalkTo(new Vector3(7f, .85f, 53f), .3f, 10f);
            yield return Through(StageAtPitDoor, BeyondStageS, "Room_PIT");
            if (Passed == false) yield break;
            yield return WalkTo(OffLiftWest, .3f, 6f);
            yield return WalkTo(LandingEast, .3f, 6f);
            yield return Through(LandingDoor, BeyondPitS, "Room_STALLS");
            if (Passed == false) yield break;
            yield return Through(StallsToFoyer, BeyondStallsS2, "Room_FOYER");
            if (Passed == false) yield break;
            yield return WalkTo(PastGateW, .3f, 8f);
            yield return WalkTo(FoyerSouthWest, .3f, 8f);
            yield return WalkTo(StairFootE, .3f, 8f);
            yield return Through(BeforeFoyerW, BeyondFoyerW, "Room_WCORR");
            if (Passed == false) yield break;
            yield return Through(BeforeCloak, BeyondCloak, "Room_CLOAK");
            if (Passed == false) yield break;
            yield return WalkTo(CounterEnd, .3f, 8f);
            yield return WalkTo(BehindCounter, .3f, 8f);
            var holder = BehindCounter; // compartment 13 is the row's last cell, just in front of this point
            yield return Slot("Locker_13", Tag13, holder, false);
            if (Passed == false) yield break;
            yield return Until(() => platforms.Platform("Locker13_Door").Motion.Target == 1 && !platforms.Platform("Locker13_Door").IsMoving, 4f);
            yield return Slot("Locker13_Niche", Ticket13, holder, true);
            if (Passed == false) yield break;
            yield return Until(() => Egg("ticket13"), 1f);
            if (!Check(Egg("ticket13"), "the ticket 13 egg")) yield break;

            Step("N3. Ticket 13 in seat 13's clip: the stage from the audience's side");
            yield return WalkTo(BehindCounter, .3f, 8f);
            yield return WalkTo(CounterEnd, .3f, 8f);
            yield return Through(CloakInside, BeyondCloakS, "Room_WCORR");
            if (Passed == false) yield break;
            yield return Through(LobbyEast, BeyondWcE, "Room_FOYER");
            if (Passed == false) yield break;
            yield return WalkTo(StairFootE, .3f, 8f);
            yield return WalkTo(FoyerWestFront, .3f, 8f);
            yield return WalkTo(PastGateW, .3f, 8f);
            yield return Through(BeforeStalls, BeyondStalls, "Room_STALLS");
            if (Passed == false) yield break;
            yield return Slot("Seat13_Clip", Ticket13, new Vector3(-.2f, 0f, 27.6f), false);
            if (Passed == false) yield break;
            yield return WatchFromSeat();
            if (Passed == false) yield break;

            Step("N3-2. Back to the prompt desk; page 13 back on its clip");
            yield return OntoThePitLanding();
            if (Passed == false) yield break;
            yield return UpOntoTheStage();
            if (Passed == false) yield break;
            yield return Through(AtWorkDoor, BeyondWorkDoor, "Room_WINGR");
            if (Passed == false) yield break;
            yield return Slot("CueSlot_2", Page13, secondSlot, true);
            if (Passed == false) yield break;
            yield return Slot(Clip13, Page13, AtClip13, false);
        }

        IEnumerator WatchFromSeat()
        {
            var seat = FindAnyObjectByType<AudienceSeat>();
            yield return Until(() => seat.Phase == AudienceSeat.View.Stage && m_Puzzle.FadeAlpha <= 0f, 8f);
            if (!Check(seat.Phase == AudienceSeat.View.Stage, $"the stage from seat 13 ({seat.Phase})")) yield break;
            if (!Check(Egg("seat13") && InRoom("Room_STALLS"), "the seat 13 egg; the body stays in the stalls")) yield break;
            yield return Wait(1.5f);
            // Leave as the player does, with a key: the reader is off during an autoplay, so it is back on just for this.
            var input = m_Motor.GetComponent<PlayerInputController>();
            bool reading = input.enabled;
            var focus = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Keyboard keys = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            input.enabled = true;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return Wait(.15f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Until(() => seat.Phase == AudienceSeat.View.None && m_Puzzle.FadeAlpha <= 0f, 3f);
            yield return null;
            input.enabled = reading;
            InputSystem.settings.backgroundBehavior = focus;
            float off = Vector3.Distance(m_Camera.ViewCamera.transform.position, m_Motor.FeetPosition + m_Motor.Up * 1.65f);
            Check(seat.Phase == AudienceSeat.View.None && off < .3f, $"left the seat with Space; the view is back on the body ({off:0.00} m)");
        }
    }
}
