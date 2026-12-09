using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 big level <c>Level_C7_Opera</c> (concept v0.2 §4.0, P2b), act 0 序曲 (<c>-level Level_C7_Opera -autoplay</c>).
    /// P1: through the west lobby into the cloakroom, tag 07 from the counter onto locker 07's holder (its niche door
    /// slides up), the ticket from the niche, back to the foyer, the ticket into the gate (the stalls door gets power),
    /// into the stalls and up through the high west window: the box-level corridor's red door is discovered.
    /// P2: back to the foyer, up the east stair to the mezzanine (the passage to the box level is roped off), CONNECT the
    /// mezzanine's red door to the corridor's, through: act 1 starts (fade, the act card, back on its checkpoint).
    /// Act 1 第一幕 (2026-12-09). P3: into box 02 through corridor door 02, box 03's red back door through the partition
    /// window, back out, CONNECT door 02 to it, through into box 03, through its side door (the fire door from behind)
    /// into LCORRX, through door 13 into box 13: the FLY red door through the window, the Moon page; back the same way,
    /// the page onto the corridor's lectern clip. P4: the usher's stair up to the gallery, its follow spot past the floor
    /// onto the pit lintel (the pit door gets power), the baton from the usher's desk by the gallery door, down through the mezzanine, foyer
    /// and stalls into the pit, onto the lift, the baton into the podium rest: the lift rises to stage level, through
    /// door 108 onto the stage, EXIT (temporary act-1 goal). Generator: gen_c7_opera.py.
    /// <see cref="Segment"/> (tests): "P3" / "P4" start at act 1 and play only that part.
    /// </summary>
    public class LevelC7OperaAutoplay : AutoplayRunner
    {
        public const string Id = "Level_C7_Opera";
        public const string Tag = "Tag_07", Ticket = "Ticket_07";
        public const string Counter = "Counter_C", Locker = "Locker_07", Niche = "Locker07_Niche", Gate = "Gate_Foyer";
        public const string LockerDoor = "Locker07_Door";
        public const string StallsDoor = "Socket_FOY_N", MezzRed = "Socket_MEZZ_R", CorridorRed = "Socket_LC1_R";
        public override string LevelId => Id;
        public override float TimeoutSeconds => 600f;

        /// <summary>Tests: null = the whole run; "P3" / "P4" = switch to act 1 and play only that (P3 stops in box 13 with
        /// the page in hand; P4 ends on the goal).</summary>
        public string Segment;

        public const string Act1 = "act1";
        public const string Box02Door = "Socket_LC1_02", Box02Back = "Socket_L02_B", Box03Back = "Socket_L03_B";
        public const string FireDoor = "Socket_LC1_N", FlyRed = "Socket_FLY_R", PitDoor = "Socket_STALLS_PIT";
        public const string Page = "Page_Moon", Seat = "Seat_13", Clip = "Clip_LC1", Baton = "Baton", Desk = "UsherDesk", Podium = "Podium";
        public const string Lift = "PitLift", GallerySpot = "Spot_Gallery";
        public const int GalleryLintel = 2;

        /// <summary>Act 1 world points (gen_c7_opera.py: box level 3.2, LOGE13 floor 7.6, gallery 7.9, pit -2.15, stage 0.85).</summary>
        public static readonly Vector3
            AtDoor02 = new Vector3(-11.75f, 3.2f, 24.0f), InBox02 = new Vector3(-8.6f, 3.2f, 24.0f),
            Box02Peek = new Vector3(-8.5f, 3.2f, 25.4f), Box03BackPeek = new Vector3(-11.65f, 4.3f, 29.0f), Box02Back_ = new Vector3(-9.6f, 3.2f, 24.0f), OutOfBox02 = new Vector3(-13.0f, 3.2f, 24.0f),
            InCorridor02 = new Vector3(-12.8f, 3.2f, 24.0f), IntoBox03 = new Vector3(-8.0f, 3.2f, 24.0f),
            Box03Mid = new Vector3(-9.8f, 3.2f, 28.3f), Box03North = new Vector3(-9.8f, 3.2f, 29.0f), BeyondBox03N = new Vector3(-9.8f, 3.2f, 31.5f),
            XAt13 = new Vector3(-42.7f, 3.2f, 31.9f), BeyondX13 = new Vector3(-39.5f, 3.2f, 31.9f),
            In13 = new Vector3(14.3f, 7.6f, 49.4f), FlyRedPeek = new Vector3(-16.1f, 9.5f, 49.9f), AtSeat13 = new Vector3(14.1f, 7.6f, 50.65f), SeatAim13 = new Vector3(13.1f, 8.53f, 51.4f),
            Out13 = new Vector3(14.3f, 7.6f, 48.75f), Beyond13S = new Vector3(14.3f, 7.6f, 46.0f),
            XSouth = new Vector3(-43.5f, 3.2f, 27.6f), BeyondXS = new Vector3(-43.5f, 3.2f, 25.0f),
            Box03West = new Vector3(-10.9f, 3.2f, 28.3f), BeyondBox03W = new Vector3(-13.5f, 3.2f, 28.3f),
            AtLectern = new Vector3(-12.9f, 3.2f, 21.9f), ClipAim = new Vector3(-13.85f, 4.3f, 21.9f),
            AtDoor207 = new Vector3(-13.4f, 3.2f, 25.0f), BeyondDoor207 = new Vector3(-16.5f, 3.2f, 25.0f),
            UsherFloor = new Vector3(-16.0f, 3.2f, 25.0f), StairFootU = new Vector3(-18.6f, 3.2f, 24.6f), StairTopU = new Vector3(-18.6f, 7.9f, 16.2f),
            AtDoor301 = new Vector3(-15.8f, 7.9f, 15.75f), BeyondDoor301 = new Vector3(-12.0f, 7.9f, 15.75f),
            AtSpotG = new Vector3(-4.0f, 7.9f, 12.1f), SpotGAim = new Vector3(-4.0f, 9.5f, 13.25f),
            GalleryWest = new Vector3(-6.2f, 7.9f, 12.35f), BeyondGalW = new Vector3(-9.5f, 7.9f, 12.35f),
            AtDesk = new Vector3(-5.5f, 7.9f, 12.3f), DeskAim = new Vector3(-5.5f, 8.9f, 13.42f),
            StairTopU2 = new Vector3(-18.6f, 7.9f, 16.6f), UsherExit = new Vector3(-15.6f, 3.2f, 25.0f), BeyondUsherE = new Vector3(-11.5f, 3.2f, 25.0f),
            AtDoor203 = new Vector3(-12.6f, 3.2f, 15.4f), BeyondDoor203 = new Vector3(-12.6f, 3.2f, 11.0f),
            MezzWestWalk = new Vector3(-6.5f, 3.2f, 12.3f), BeyondMezzSW = new Vector3(-6.5f, 3.2f, 8.5f),
            StairFootW = new Vector3(-6.5f, 0f, 3.6f), FoyerWestFront = new Vector3(-1.3f, 0f, 4.5f), PastGateW = new Vector3(-1.3f, 0f, 8.6f),
            StallsAisleN = new Vector3(0f, 0f, 39.6f), BeyondPitDoor = new Vector3(0f, 0f, 42.5f),
            PitLanding = new Vector3(-0.9f, 0f, 41.4f), PitStairFoot = new Vector3(-4.8f, -2.15f, 41.4f),
            PitFloorWest = new Vector3(-3.5f, -2.15f, 42.8f), OnLift = new Vector3(2.1f, -1.95f, 43.1f), PodiumAim = new Vector3(0.8f, -1.1f, 43.9f),
            LiftAtDoor = new Vector3(4.25f, 0.85f, 43.8f), BeyondPitN = new Vector3(4.25f, 0.85f, 46.5f);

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
            if (Segment == "P3" || Segment == "P4")
            {
                yield return SwitchToAct1();
                if (Passed == false) yield break;
                if (Segment == "P3") yield return Act1Run();
                else { yield return P4(); if (Passed == null) Pass(); }
                yield break;
            }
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
            yield return WaitAct(Act1);
            if (Passed == false) yield break;
            if (!Check(InRoom("Room_LCORR1"), $"act 1 starts in the box-level corridor (in {PlayerRoomId})")) yield break;
            yield return Act1Run();
        }

        IEnumerator Act1Run()
        {
            yield return P3();
            if (Passed == false || Segment == "P3") { if (Passed == null) Pass(); yield break; }
            yield return P4();
            if (Passed == false) yield break;
            Pass();
        }

        IEnumerator WaitAct(string act)
        {
            yield return Until(() => ActDirector.Active != null && ActDirector.Active.CurrentId == act && m_Puzzle.State == PuzzleState.Playing
                                     && !m_Puzzle.ResetPending && m_Puzzle.FadeAlpha <= 0f, 10f);
            if (!Check(ActDirector.Active != null && ActDirector.Active.CurrentId == act, $"act {act} started (act {ActDirector.Active?.CurrentId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.3f);
        }

        /// <summary>Tests: jump straight to act 1's start (the same switch arriving through its startVia queues).</summary>
        IEnumerator SwitchToAct1()
        {
            var acts = ActDirector.Active;
            if (!Check(acts != null, "level has acts")) yield break;
            int index = acts.Layout.acts.FindIndex(a => a.id == Act1);
            if (!Check(m_Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia), "act 1 switch accepted")) yield break;
            yield return WaitAct(Act1);
        }

        IEnumerator Through(Vector3 at, Vector3 beyond, string room)
        {
            yield return WalkTo(at, 0.3f, 15f);
            yield return WalkThrough(beyond, m_Traversal.TraversalCount + 1, 10f);
            Check(InRoom(room), $"in {room} (in {PlayerRoomId})");
        }

        IEnumerator P3()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            Step("P3-1. The fire door (×) cuts the corridor; into box 02 through corridor door 02");
            if (!Check(!g.IsTraversable(FireDoor), "the fire door is shut")) yield break;
            yield return Through(AtDoor02, InBox02, "Room_LOGE02");
            if (Passed == false) yield break;
            Step("P3-2. Box 02: box 03's red back door through the partition window");
            yield return WalkTo(Box02Peek, 0.25f, 8f);
            // the north half of the door: the line through both partition panes (its centre grazes box 03's pane frame)
            yield return Aim(Box03BackPeek);
            yield return Until(() => g.Socket(Box03Back).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            if (!Check(g.Socket(Box03Back).IsDiscovered, "box 03's back door discovered from box 02")) yield break;
            Step("P3-3. Back out; CONNECT corridor door 02 to box 03's back door; through into box 03");
            yield return Through(Box02Back_, OutOfBox02, "Room_LCORR1");
            if (Passed == false) yield break;
            yield return WalkTo(InCorridor02, 0.25f, 8f);
            yield return ConnectFromAim(Box02Door, Box03Back);
            if (Passed == false) yield break;
            yield return Through(AtDoor02, IntoBox03, "Room_LOGE03");
            if (Passed == false) yield break;
            Step("P3-4. Box 03's side door: the fire door from behind, into the corridor whose boxes start at 13");
            yield return WalkTo(Box03Mid, 0.3f, 8f);
            yield return Through(Box03North, BeyondBox03N, "Room_LCORRX");
            if (Passed == false) yield break;
            yield return Through(XAt13, BeyondX13, "Room_LOGE13");
            if (Passed == false) yield break;
            Step("P3-5. Box 13: the FLY red door across the stage; the Moon page");
            yield return WalkTo(In13, 0.3f, 8f);
            // the upper part of the door: the fly gallery's window is high (from the stage floor the line passes over it)
            yield return Aim(FlyRedPeek);
            yield return Until(() => g.Socket(FlyRed).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            if (!Check(g.Socket(FlyRed).IsDiscovered, "the FLY red door discovered from box 13")) yield break;
            yield return Use(AtSeat13, SeatAim13, () => carry.Held == Page, "the Moon page taken");
            if (Passed == false || Segment == "P3") yield break;
            Step("P3-6. Back through LCORRX and box 03 to the corridor; the page onto the lectern clip");
            yield return Through(Out13, Beyond13S, "Room_LCORRX");
            if (Passed == false) yield break;
            yield return Through(XSouth, BeyondXS, "Room_LOGE03");
            if (Passed == false) yield break;
            yield return Through(Box03West, BeyondBox03W, "Room_LCORR1");
            if (Passed == false) yield break;
            yield return Use(AtLectern, ClipAim, () => carry.ItemIn(Clip) == Page, "the page on the lectern clip");
        }

        IEnumerator P4()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            if (!Check(!g.Socket(PitDoor).IsPowered, "the pit door starts without power")) yield break;
            Step("P4-1. The usher's stair up to the gallery");
            yield return Through(AtDoor207, BeyondDoor207, "Room_USHER");
            if (Passed == false) yield break;
            yield return WalkTo(StairFootU, 0.3f, 10f);
            yield return WalkTo(StairTopU, 0.3f, 15f);
            yield return Through(AtDoor301, BeyondDoor301, "Room_GALLERY");
            if (Passed == false) yield break;
            Step("P4-2. The gallery spot past the stalls floor onto the pit lintel: the pit door gets power");
            FollowSpot spot = null;
            foreach (FollowSpot s in FollowSpot.All) if (s != null && s.Id == GallerySpot) spot = s;
            if (!Check(spot != null, "the gallery spot")) yield break;
            for (int want = 1; want <= GalleryLintel; want++)
            {
                int w = want;
                yield return Use(AtSpotG, SpotGAim, () => spot.Aim == w, $"gallery spot turned to aim {w}");
                if (Passed == false) yield break;
            }
            yield return Until(() => g.Socket(PitDoor).IsPowered, 3f);
            if (!Check(g.Socket(PitDoor).IsPowered, "the pit door has power")) yield break;
            Step("P4-3. The baton from the usher's desk by the gallery door; down to the box level");
            yield return Use(AtDesk, DeskAim, () => carry.Held == Baton, "the baton taken");
            if (Passed == false) yield break;
            yield return Through(GalleryWest, BeyondGalW, "Room_USHER");
            if (Passed == false) yield break;
            yield return WalkTo(StairTopU2, 0.3f, 8f);
            yield return WalkTo(StairFootU, 0.3f, 15f);
            yield return Through(UsherExit, BeyondUsherE, "Room_LCORR1");
            if (Passed == false) yield break;
            Step("P4-4. Through the rope passage (203), down the foyer's west stair, into the stalls");
            yield return Through(AtDoor203, BeyondDoor203, "Room_MEZZ");
            if (Passed == false) yield break;
            yield return WalkTo(MezzWestWalk, 0.3f, 10f);
            yield return Through(MezzWestWalk, BeyondMezzSW, "Room_FOYER");
            if (Passed == false) yield break;
            yield return WalkTo(StairFootW, 0.3f, 12f);
            yield return WalkTo(FoyerWestFront, 0.3f, 10f);
            yield return WalkTo(PastGateW, 0.3f, 10f);
            yield return Through(BeforeStalls, BeyondStalls, "Room_STALLS");
            if (Passed == false) yield break;
            Step("P4-5. Down the aisle through the pit door; down the pit stair onto the lift");
            yield return Through(StallsAisleN, BeyondPitDoor, "Room_PIT");
            if (Passed == false) yield break;
            yield return WalkTo(PitLanding, 0.3f, 6f);
            yield return WalkTo(PitStairFoot, 0.3f, 10f);
            yield return WalkTo(PitFloorWest, 0.3f, 8f);
            Step("P4-6. On the lift: the baton into the podium rest; the lift rises to stage level");
            yield return Use(OnLift, PodiumAim, () => carry.ItemIn(Podium) == Baton, "the baton in the podium rest");
            if (Passed == false) yield break;
            PlatformSystem platforms = PlatformSystem.Find();
            yield return Until(() => platforms.Platform(Lift).Motion.Target == 1 && !platforms.Platform(Lift).IsMoving, 8f);
            if (!Check(platforms.Platform(Lift).Motion.Target == 1 && !platforms.Platform(Lift).IsMoving, "the lift is up")) yield break;
            if (!Check(Mathf.Abs(m_Motor.FeetPosition.y - 0.85f) < 0.1f, $"standing at stage level (feet y {m_Motor.FeetPosition.y:0.00})")) yield break;
            Step("P4-7. Through door 108 onto the stage; EXIT (temporary act-1 goal)");
            yield return Through(LiftAtDoor, BeyondPitN, "Room_STAGE");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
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
