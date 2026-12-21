using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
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
    /// into LCORRX, through door 13 into box 13: the FLY red door through the window, the Moon page. P4: the usher's
    /// stair up to the gallery, its follow spot past the floor onto the pit lintel (the pit door gets power and latches),
    /// the baton from the usher's desk by the gallery door, down through the mezzanine, foyer and stalls into the pit,
    /// onto the lift, the baton into the podium rest: the lift rises to stage level. The robot plays P4 first (as the
    /// solver), then P3, then carries the page down to the pit, jumps from the stair landing onto the raised lift, through
    /// door 108 onto the stage, the page into its holder by the work door (2026-12-09 decision 1: it powers the door),
    /// through the work door into WINGR: the intermission starts.
    /// Intermission 幕间 (2026-12-09). P5: back corridor -> scenery store -> the cube, ROTATE +90° about X (its high north
    /// door rolls down into a floor hatch), drop through into the under-stage, the 「街」 page; out through 501 into the pit,
    /// onto the lift, the stage, WINGR: the page on its clip. P6: down the pit to the stalls and the foyer, the programme
    /// from the rack, into the green salon, the programme into the painting's middle holder (◐★★): the hidden door, the
    /// 「门」 page in the alcove; back to WINGR, the page on its clip: door 406 opens, the fly stair (temporary goal).
    /// Generator: gen_c7_opera.py. <see cref="Segment"/> (tests): "P3" / "P4" start at act 1 and play only that part;
    /// "P5" / "P6" / "Inter" start at the intermission (P5 stops with the 「街」 page in hand, P6 with the 「门」 page).
    /// </summary>
    public partial class LevelC7OperaAutoplay : AutoplayRunner
    {
        public const string Id = "Level_C7_Opera";
        public const string Tag = "Tag_07", Ticket = "Ticket_07";
        public const string Counter = "Counter_C", Locker = "Locker_07", Niche = "Locker07_Niche", Gate = "Gate_Foyer";
        public const string LockerDoor = "Locker07_Door";
        public const string StallsDoor = "Socket_FOY_N", MezzRed = "Socket_MEZZ_R", CorridorRed = "Socket_LC1_R";
        internal bool SanctuaryOnly;
        public override string LevelId => SanctuaryOnly ? OperaSanctuaryProgress.Street : Id;
        // recording (-record) runs on a fixed step at about two thirds of real time: the whole opera line then takes
        // longer than 900 s of real time (review recording 2026-12-21 timed out in P9)
        public override float TimeoutSeconds => FrameRecorder.Recording ? 1800f : 900f;

        /// <summary>Tests: null = the whole run; "P3" / "P4" = switch to act 1 and play only that (P3 stops in box 13 with
        /// the page in hand; P4 stops on the raised lift); "P5" / "P6" / "Inter" = switch to the intermission (P5 stops
        /// with the 「街」 page in hand, P6 with the 「门」 page; "Inter" plays the act to the goal).</summary>
        public string Segment;

        public const string Act1 = "act1";
        public const string Box02Door = "Socket_LC1_02", Box02Back = "Socket_L02_B", Box03Back = "Socket_L03_B";
        public const string FireDoor = "Socket_LC1_N", FlyRed = "Socket_FLY_R", PitDoor = "Socket_STALLS_PIT";
        public const string Page = "Page_Moon", Seat = "Seat_13", Clip = "Clip_LC1", Baton = "Baton", Desk = "UsherDesk", Podium = "Podium";
        public const string Lift = "PitLift", GallerySpot = "Spot_Gallery";
        public const int GalleryLintel = 2;
        public const string MoonHolder = "MoonHolder", WorkDoor = "Socket_STAGE_E";

        public const string Intermission = "intermission";
        public const string Cube = "Room_CUBE", CubeHatch = "Socket_CUBE_H", Street = "Page_Street", Shelf = "Shelf_U";
        public const string Programme = "Programme", Rack = "Rack_FOY", PaintingHolder = "Holder_2", HiddenDoor = "Socket_GR_P";
        public const string DoorPage = "Page_Door", AlcoveShelf = "Shelf_A", ClipStreet = "Clip_Street", ClipDoor = "Clip_Door";
        public const string FlyStairDoor = "Socket_WL_W";

        /// <summary>Act 1 -> intermission and intermission world points (gen_c7_opera.py: stage / wings / corridor 0.85,
        /// under-stage -3.4, green salon 0).</summary>
        public static readonly Vector3
            OffLiftWest = new Vector3(1.9f, 0.85f, 41.5f), LandingEast = new Vector3(0.3f, 0f, 41.4f),
            LandingDoor = new Vector3(0f, 0f, 41.3f), BeyondPitS = new Vector3(0f, 0f, 38.6f),
            StallsToFoyer = new Vector3(0f, 0f, 15.4f), BeyondStallsS2 = new Vector3(0f, 0f, 9.0f),
            MezzEastEnd = new Vector3(6.5f, 3.2f, 12.5f), AtMezzNW = new Vector3(-12.6f, 3.2f, 12.6f), BeyondMezzNW = new Vector3(-12.6f, 3.2f, 16.6f),
            CorridorMid = new Vector3(-12.0f, 3.2f, 26.0f),
            LiftTop = new Vector3(2.6f, 0.85f, 41.5f),
            AtMoonHolder = new Vector3(11.0f, 0.85f, 46.25f), MoonHolderAim = new Vector3(11.0f, 1.95f, 45.2f),
            AtWorkDoor = new Vector3(10.8f, 0.85f, 46.9f), BeyondWorkDoor = new Vector3(14.0f, 0.85f, 46.9f),
            WingRNorth = new Vector3(15.5f, 0.85f, 53.6f), BeyondWingRN = new Vector3(15.5f, 0.85f, 56.8f),
            CorridorAtStore = new Vector3(-7.25f, 0.85f, 57.6f), BeyondStoreS = new Vector3(-7.25f, 0.85f, 60.6f),
            StoreNorth = new Vector3(-7.25f, 0.85f, 63.6f), BeyondCubeS = new Vector3(-7.25f, 0.85f, 66.4f),
            CubeCentre = new Vector3(-7.25f, 0.85f, 68.4f), OverHatch = new Vector3(-7.25f, 0.85f, 72.0f),
            AtShelfU = new Vector3(-1.2f, -3.4f, 53.75f), ShelfUAim = new Vector3(-1.2f, -2.33f, 54.6f),
            UnderWest = new Vector3(-8.6f, -3.4f, 49.9f), BeyondUnderW = new Vector3(-11.5f, -3.4f, 49.9f),
            PitFloorFromUnder = new Vector3(-5.6f, -2.15f, 42.4f),
            AtClipStreet = new Vector3(17.05f, 0.85f, 51.1f), ClipStreetAim = new Vector3(18.1f, 1.8f, 51.1f),
            AtClipDoor = new Vector3(17.05f, 0.85f, 51.6f), ClipDoorAim = new Vector3(18.1f, 1.8f, 51.6f),
            WingRAtWorkDoor = new Vector3(14.0f, 0.85f, 46.9f), BeyondWorkDoorW = new Vector3(10.8f, 0.85f, 46.9f),
            StageAtPitDoor = new Vector3(4.25f, 0.85f, 46.0f), BeyondStageS = new Vector3(4.25f, 0.85f, 43.4f),
            FoyerSouthWest = new Vector3(-1.3f, 0f, 3.6f), RackApproach = new Vector3(-8.4f, 0f, 2.7f), AtRack = new Vector3(-9.2f, 0f, 1.3f), RackAim = new Vector3(-10.1f, 1.2f, 1.3f),
            FoyerSouthEast = new Vector3(9.0f, 0f, 3.6f), AtGreenDoor = new Vector3(9.3f, 0f, 7.85f), BeyondGreenDoor = new Vector3(12.4f, 0f, 7.85f),
            AtHolder2 = new Vector3(14.25f, 0f, 9.95f), Holder2Aim = new Vector3(15.2f, 1.86f, 9.95f),
            AtHiddenDoor = new Vector3(14.3f, 0f, 6.85f), BeyondHiddenDoor = new Vector3(16.9f, 0f, 6.85f),
            AtShelfA = new Vector3(17.3f, 0f, 6.85f), ShelfAAim = new Vector3(18.1f, 1.06f, 6.85f),
            AlcoveOut = new Vector3(16.4f, 0f, 6.85f), BeyondAlcoveW = new Vector3(14.0f, 0f, 6.85f),
            GreenOut = new Vector3(11.4f, 0f, 7.85f), BeyondGreenW = new Vector3(9.0f, 0f, 7.85f),
            CorridorAtWingL = new Vector3(-15.5f, 0.85f, 56.4f), BeyondWingLN = new Vector3(-15.5f, 0.85f, 53.4f),
            AtFlyStairDoor = new Vector3(-17.3f, 0.85f, 49.9f), BeyondFlyStairDoor = new Vector3(-20.6f, 0.85f, 49.9f);

        /// <summary>Act 1 world points (gen_c7_opera.py: box level 3.2, LOGE13 floor 7.6, gallery 7.9, pit -2.15, stage 0.85).</summary>
        public static readonly Vector3
            AtDoor02 = new Vector3(-11.75f, 3.2f, 24.0f), InBox02 = new Vector3(-8.6f, 3.2f, 24.0f),
            Box02Peek = new Vector3(-9.35f, 3.2f, 25.9f), Box03BackPeek = new Vector3(-11.65f, 4.3f, 29.11f), Box02Back_ = new Vector3(-9.6f, 3.2f, 24.0f), OutOfBox02 = new Vector3(-13.0f, 3.2f, 24.0f),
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
            AtLocker = new Vector3(-13.4f, 0f, 8.7f), LockerAim = new Vector3(-13.4f, 0.98f, 9.65f),
            NicheAim = new Vector3(-13.4f, 1.42f, 10.05f),
            CloakInside = new Vector3(-13.18f, 0f, 6.0f), BeyondCloakS = new Vector3(-13.18f, 0f, 2.6f),
            LobbyEast = new Vector3(-12.0f, 0f, 3.48f), BeyondWcE = new Vector3(-8.5f, 0f, 3.48f),
            StairFootE = new Vector3(-4.0f, 0f, 3.6f), AtGate = new Vector3(0f, 0f, 6.6f), GateAim = new Vector3(0f, 1.05f, 7.6f),
            PastGate = new Vector3(1.3f, 0f, 8.6f), BeforeStalls = new Vector3(0f, 0f, 9.5f), BeyondStalls = new Vector3(0f, 0f, 15.5f),
            StallsLookout = new Vector3(2f, 0f, 16.9f),
            StallsInside = new Vector3(0f, 0f, 15.4f), BeyondStallsS = new Vector3(0f, 0f, 9.0f),
            FoyerEastWalk = new Vector3(3.5f, 0f, 9.0f), FoyerEastFront = new Vector3(3.5f, 0f, 3.6f),
            StairFoot = new Vector3(6.5f, 0f, 3.6f), StairTop = new Vector3(6.5f, 3.2f, 9.7f), BeyondStairTop = new Vector3(6.5f, 3.2f, 12.5f),
            MezzMid = new Vector3(6.5f, 3.2f, 12.3f), AtMezzRed = new Vector3(-9.5f, 3.2f, 12.3f), BeyondMezzRed = new Vector3(-9.5f, 3.2f, 15.5f);

        protected override IEnumerator Run()
        {
            if (SanctuaryOnly)
            {
                yield return WalkSanctuary(FindAnyObjectByType<Playtests.ParadoxStreetArrival>().Route, VisitDetours);
                if (!Passed.HasValue) Pass();
                yield break;
            }
            CarrySystem carry = CarrySystem.Find();
            if (!Check(carry != null, "level has Carry")) yield break;
            if (ChapterRoutePath != null && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-operaLateOnly") >= 0)
            {
                yield return SwitchToAct("act2");
                if (Passed == null) yield return FinishChapter();
                yield break;
            }
            if (Segment == "P3" || Segment == "P4")
            {
                yield return SwitchToAct(Act1);
                if (Passed == false) yield break;
                if (Segment == "P3") yield return P3();
                else yield return P4();
                if (Passed == null) Pass();
                yield break;
            }
            if (Segment == "P5" || Segment == "P6" || Segment == "Inter")
            {
                yield return SwitchToAct(Intermission);
                if (Passed == false) yield break;
                yield return IntermissionRun();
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
            // Round the foot of the west stair: its balustrade is solid (walk clip fix 2026-12-15).
            yield return WalkTo(StairFootE, 0.3f, 8f);
            yield return Use(AtGate, GateAim, () => carry.ItemIn(Gate) == Ticket, "ticket in the gate");
            if (Passed == false) yield break;
            yield return Until(() => m_Graph.Graph.Socket(StallsDoor).IsPowered, 2f);
            if (!Check(m_Graph.Graph.Socket(StallsDoor).IsPowered, "the stalls door has power")) yield break;

            Step("P1-4. Into the stalls; up through the high west window: the box-level corridor's red door");
            yield return WalkTo(PastGate, 0.3f, 8f);
            yield return WalkTo(BeforeStalls, 0.3f, 8f);
            yield return WalkThrough(BeyondStalls, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_STALLS"), $"in the stalls (in {PlayerRoomId})")) yield break;
            if (VisitDetours)
            {
                yield return VisitDome();
                if (Passed == false) yield break;
            }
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
            yield return P4();
            if (Passed == false) yield break;
            yield return BackToTheBoxLevel();
            if (Passed == false) yield break;
            yield return P3();
            if (Passed == false) yield break;
            yield return PageToTheStage();
            if (Passed == false) yield break;
            yield return IntermissionRun();
        }

        /// <summary>From the raised lift back up to the box-level corridor (stalls, foyer, east stair, rope passage 203).</summary>
        IEnumerator BackToTheBoxLevel()
        {
            Step("A1-1. Off the lift onto the pit stair's landing; up to the stalls, the foyer, the mezzanine");
            yield return WalkTo(OffLiftWest, 0.3f, 6f);
            yield return WalkTo(LandingEast, 0.3f, 6f);
            yield return Through(LandingDoor, BeyondPitS, "Room_STALLS");
            if (Passed == false) yield break;
            yield return Through(StallsToFoyer, BeyondStallsS2, "Room_FOYER");
            if (Passed == false) yield break;
            yield return WalkTo(FoyerEastWalk, 0.3f, 8f);
            yield return WalkTo(FoyerEastFront, 0.3f, 8f);
            yield return WalkTo(StairFoot, 0.3f, 8f);
            yield return WalkTo(StairTop, 0.3f, 10f);
            yield return WalkThrough(BeyondStairTop, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_MEZZ"), $"on the mezzanine (in {PlayerRoomId})")) yield break;
            Step("A1-2. Along the mezzanine to the rope passage (203), into the box-level corridor");
            yield return WalkTo(MezzEastEnd, 0.3f, 6f);
            yield return Through(AtMezzNW, BeyondMezzNW, "Room_LCORR1");
        }

        /// <summary>P3's page down to the stage: the rope passage, the foyer's west stair, the stalls, the pit, a jump onto
        /// the raised lift, door 108; the page into its holder (the work door gets power); through the work door.</summary>
        IEnumerator PageToTheStage()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            Step("A1-3. Back through LCORRX and box 03 to the corridor with the 「月」 page");
            yield return Through(Out13, Beyond13S, "Room_LCORRX");
            if (Passed == false) yield break;
            yield return Through(XSouth, BeyondXS, "Room_LOGE03");
            if (Passed == false) yield break;
            yield return Through(Box03West, BeyondBox03W, "Room_LCORR1");
            if (Passed == false) yield break;
            Step("A1-4. Down to the pit: rope passage 203, the foyer's west stair, the stalls, the pit door");
            yield return WalkTo(CorridorMid, 0.3f, 8f);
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
            yield return OntoThePitLanding();
            if (Passed == false) yield break;
            yield return UpOntoTheStage();
            if (Passed == false) yield break;
            Step("A1-5. The 「月」 page into its holder by the work door: the work door gets power");
            if (!Check(!g.Socket(WorkDoor).IsPowered, "the work door starts without power")) yield break;
            yield return Use(AtMoonHolder, MoonHolderAim, () => carry.ItemIn(MoonHolder) == Page, "the 「月」 page in its holder");
            if (Passed == false) yield break;
            yield return Until(() => g.Socket(WorkDoor).IsPowered, 2f);
            if (!Check(g.Socket(WorkDoor).IsPowered, "the work door has power")) yield break;
            Step("A1-6. Through the work door (110) into the prompt side: the intermission starts");
            yield return WalkTo(AtWorkDoor, 0.3f, 10f);
            yield return WalkThrough(BeyondWorkDoor, m_Traversal.TraversalCount + 1, 10f);
            yield return WaitAct(Intermission);
            if (Passed == false) yield break;
            Check(InRoom("Room_WINGR"), $"the intermission starts in the prompt side (in {PlayerRoomId})");
        }

        /// <summary>From the stalls aisle through door 107, stopping on the pit stair's 1 m landing (WalkThrough's run-on
        /// would carry the body off its north edge onto the pit floor).</summary>
        IEnumerator OntoThePitLanding()
        {
            yield return WalkTo(StallsAisleN, 0.3f, 15f);
            int count = m_Traversal.TraversalCount + 1;
            float end = Time.time + 10f;
            while (m_Traversal.TraversalCount < count && Time.time < end)
            {
                float angle = TurnToward(Vector3.ProjectOnPlane(LandingDoor + Vector3.forward * 1.0f - m_Motor.FeetPosition, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? new Vector2(0f, 0.5f) : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return WalkTo(LandingDoor + Vector3.forward * 0.3f, 0.2f, 4f);
            yield return WalkTo(PitLanding, 0.3f, 6f);
            if (!Check(InRoom("Room_PIT"), $"in Room_PIT (in {PlayerRoomId})")) yield break;
            Check(m_Motor.FeetPosition.y > -0.1f, $"standing on the pit stair's landing (feet {m_Motor.FeetPosition})");
        }

        /// <summary>From the pit stair's landing (just inside door 107): jump onto the raised lift, through door 108.</summary>
        IEnumerator UpOntoTheStage()
        {
            yield return WalkTo(PitLanding, 0.3f, 6f);
            yield return JumpUpTo(LiftTop, 2.9f, "onto the raised lift"); // the capsule meets the lift face 0.35 m early
            if (Passed == false) yield break;
            yield return Through(LiftAtDoor, BeyondPitN, "Room_STAGE");
        }

        /// <summary>Runs at <paramref name="target"/> (higher than the feet) and jumps once within <paramref name="jumpWithin"/>
        /// metres of it (horizontally); passes when standing at its height.</summary>
        IEnumerator JumpUpTo(Vector3 target, float jumpWithin, string what)
        {
            float end = Time.time + 6f, next = 0f;
            while (Time.time < end)
            {
                if (m_Motor.IsGrounded && m_Motor.FeetPosition.y > target.y - 0.1f) break;
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                bool facing = Mathf.Abs(angle) < 12f;
                m_Motor.MoveInput = facing ? Vector2.up : Vector2.zero;
                if (facing && m_Motor.IsGrounded && Time.time >= next && to.magnitude < jumpWithin)
                {
                    m_Motor.RequestJump();
                    next = Time.time + 0.8f;
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f, 1f);
            Check(m_Motor.IsGrounded && m_Motor.FeetPosition.y > target.y - 0.1f, $"{what} (feet {m_Motor.FeetPosition})");
        }

        IEnumerator IntermissionRun()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            if (!Check(carry.ItemIn(MoonHolder) == Page, $"the 「月」 page is in its holder ({carry.ItemIn(MoonHolder)})")) yield break;
            if (!Check(g.Socket(WorkDoor).IsPowered, "the work door is powered")) yield break;
            if (!Check(!g.IsTraversable(FlyStairDoor), "door 406 (the fly stair) is shut")) yield break;
            if (Segment != "P6")
            {
                yield return P5();
                if (Passed == false || Segment == "P5") { if (Passed == null) Pass(); yield break; }
                yield return StreetPageToTheClip();
                if (Passed == false) yield break;
            }
            yield return P6();
            if (Passed == false || Segment == "P6") { if (Passed == null) Pass(); yield break; }
            yield return DoorPageToTheClip();
            if (Passed == false) yield break;
            Step("I-9. Both pages clipped: door 406 opens; up the fly stair to act 2");
            yield return Until(() => g.IsTraversable(FlyStairDoor), 2f);
            if (!Check(g.IsTraversable(FlyStairDoor), "door 406 is open")) yield break;
            yield return Through(WingRNorth, BeyondWingRN, "Room_XCORR");
            if (Passed == false) yield break;
            yield return Through(CorridorAtWingL, BeyondWingLN, "Room_WINGL");
            if (Passed == false) yield break;
            if (VisitDetours)
            {
                yield return VisitFlyLines();
                if (Passed == false) yield break;
            }
            yield return Through(AtFlyStairDoor, BeyondFlyStairDoor, "Room_FLYST");
            if (Passed == false) yield break;
            var flyDoor = m_Graph.FrameOf("Socket_FS_N");
            yield return WalkTo(flyDoor.Center - flyDoor.Normal * 1.4f, 0.3f, 10f);
            yield return WalkThrough(flyDoor.Center + flyDoor.Normal * 2f, m_Traversal.TraversalCount + 1, 10f);
            yield return WaitAct("act2");
            if (Passed == false) yield break;
            if (Segment != "ThroughIntermission" && (ChapterRoutePath != null || LevelSequence.Contains(Id))) yield return FinishChapter();
            else Pass();
        }

        IEnumerator P5()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            if (VisitDetours)
            {
                yield return VisitMask();
                if (Passed == false) yield break;
            }
            Step("I-1. Prompt side -> back corridor -> scenery store -> the cube");
            yield return Through(WingRNorth, BeyondWingRN, "Room_XCORR");
            if (Passed == false) yield break;
            yield return Through(CorridorAtStore, BeyondStoreS, "Room_STORE");
            if (Passed == false) yield break;
            yield return Through(StoreNorth, BeyondCubeS, Cube);
            if (Passed == false) yield break;
            if (VisitDetours)
            {
                yield return VisitPrints();
                if (Passed == false) yield break;
                yield return VisitPage13();
                if (Passed == false) yield break;
            }
            Step("I-2. ROTATE the cube +90° about X: its high north door rolls down into a floor hatch");
            DoorFrame hatch = m_Graph.FrameOf(CubeHatch);
            if (!Check(hatch.Class == DoorClass.HighWall, $"door 405 starts high in the wall ({hatch.Class})")) yield break;
            yield return WalkTo(CubeCentre, 0.3f, 8f);
            yield return Rotate(+1);
            if (Passed == false) yield break;
            hatch = m_Graph.FrameOf(CubeHatch);
            if (!Check(hatch.Class == DoorClass.FloorHatch, $"door 405 is a floor hatch now ({hatch.Class})")) yield break;
            Step("I-3. Down through the hatch into the under-stage; the 「街」 page");
            Vector3 over = hatch.Center;
            over.y = m_Motor.FeetPosition.y;
            yield return WalkThrough(over + (over - m_Motor.FeetPosition).normalized * 0.5f, m_Traversal.TraversalCount + 1, 10f);
            yield return Until(() => m_Motor.IsGrounded && !m_Traversal.IsTransitioning, 5f);
            if (!Check(InRoom("Room_UNDER"), $"dropped into the under-stage (in {PlayerRoomId})")) yield break;
            yield return Use(AtShelfU, ShelfUAim, () => carry.Held == Street, "the 「街」 page taken");
        }

        IEnumerator StreetPageToTheClip()
        {
            CarrySystem carry = CarrySystem.Find();
            Step("I-4. Out through 501 into the pit (a drop from the west wall), up onto the lift, the stage, the prompt side");
            yield return Through(UnderWest, BeyondUnderW, "Room_PIT");
            if (Passed == false) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);
            yield return WalkTo(PitFloorFromUnder, 0.3f, 6f);
            yield return WalkTo(PitStairFoot, 0.3f, 8f);
            yield return UpOntoTheStage();
            if (Passed == false) yield break;
            yield return Through(AtWorkDoor, BeyondWorkDoor, "Room_WINGR");
            if (Passed == false) yield break;
            Step("I-5. The 「街」 page on its clip");
            yield return Use(AtClipStreet, ClipStreetAim, () => carry.ItemIn(ClipStreet) == Street, "the 「街」 page on its clip");
        }

        IEnumerator P6()
        {
            CarrySystem carry = CarrySystem.Find();
            RoomGraph g = m_Graph.Graph;
            Step("I-6. Prompt side -> stage -> down the pit (off the lift) -> stalls -> foyer");
            yield return Through(WingRAtWorkDoor, BeyondWorkDoorW, "Room_STAGE");
            if (Passed == false) yield break;
            yield return Through(StageAtPitDoor, BeyondStageS, "Room_PIT");
            if (Passed == false) yield break;
            yield return WalkTo(OffLiftWest, 0.3f, 6f);
            yield return WalkTo(LandingEast, 0.3f, 6f);
            yield return Through(LandingDoor, BeyondPitS, "Room_STALLS");
            if (Passed == false) yield break;
            yield return Through(StallsToFoyer, BeyondStallsS2, "Room_FOYER");
            if (Passed == false) yield break;
            Step("I-7. The programme from the rack by the entrance; into the green salon; the programme into the middle holder");
            yield return WalkTo(PastGateW, 0.3f, 8f);
            yield return WalkTo(FoyerSouthWest, 0.3f, 8f);
            // North of the sign stand by the rack (solid since the walk clip fix 2026-12-15).
            yield return WalkTo(RackApproach, 0.3f, 8f);
            yield return Use(AtRack, RackAim, () => carry.Held == Programme, "the programme taken");
            if (Passed == false) yield break;
            yield return WalkTo(RackApproach, 0.3f, 8f);
            yield return WalkTo(FoyerSouthWest, 0.3f, 10f);
            yield return WalkTo(FoyerSouthEast, 0.3f, 10f);
            yield return Through(AtGreenDoor, BeyondGreenDoor, "Room_GREEN");
            if (Passed == false) yield break;
            if (!Check(!g.Socket(HiddenDoor).IsPowered, "the hidden door starts without power")) yield break;
            yield return Use(AtHolder2, Holder2Aim, () => carry.ItemIn(PaintingHolder) == Programme, "the programme in the middle holder");
            if (Passed == false) yield break;
            yield return Until(() => g.Socket(HiddenDoor).IsPowered, 2f);
            if (!Check(g.Socket(HiddenDoor).IsPowered, "the hidden door beside the painting has power")) yield break;
            Step("I-8. Through the hidden door into the alcove; the 「门」 page");
            yield return Through(AtHiddenDoor, BeyondHiddenDoor, "Room_ALCOVE");
            if (Passed == false) yield break;
            yield return Use(AtShelfA, ShelfAAim, () => carry.Held == DoorPage, "the 「门」 page taken");
        }

        IEnumerator DoorPageToTheClip()
        {
            CarrySystem carry = CarrySystem.Find();
            Step("I-8b. Back to the foyer, the stalls, the pit, onto the lift, the stage, the prompt side; the 「门」 page on its clip");
            yield return Through(AlcoveOut, BeyondAlcoveW, "Room_GREEN");
            if (Passed == false) yield break;
            yield return Through(GreenOut, BeyondGreenW, "Room_FOYER");
            if (Passed == false) yield break;
            // round the east stair's foot (it fills x 5-8 from z 4.25 north)
            yield return WalkTo(FoyerSouthEast, 0.3f, 8f);
            yield return WalkTo(FoyerEastFront, 0.3f, 8f);
            yield return WalkTo(FoyerEastWalk, 0.3f, 8f);
            yield return WalkTo(PastGate, 0.3f, 10f);
            yield return Through(BeforeStalls, BeyondStalls, "Room_STALLS");
            if (Passed == false) yield break;
            yield return OntoThePitLanding();
            if (Passed == false) yield break;
            yield return UpOntoTheStage();
            if (Passed == false) yield break;
            yield return Through(AtWorkDoor, BeyondWorkDoor, "Room_WINGR");
            if (Passed == false) yield break;
            yield return Use(AtClipDoor, ClipDoorAim, () => carry.ItemIn(ClipDoor) == DoorPage, "the 「门」 page on its clip");
        }

        IEnumerator WaitAct(string act)
        {
            yield return Until(() => ActDirector.Active != null && ActDirector.Active.CurrentId == act && m_Puzzle.State == PuzzleState.Playing
                                     && !m_Puzzle.ResetPending && m_Puzzle.FadeAlpha <= 0f, 10f);
            if (!Check(ActDirector.Active != null && ActDirector.Active.CurrentId == act, $"act {act} started (act {ActDirector.Active?.CurrentId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.3f);
        }

        /// <summary>Tests: jump straight to an act's start (the same switch arriving through its startVia queues).</summary>
        IEnumerator SwitchToAct(string act)
        {
            var acts = ActDirector.Active;
            if (!Check(acts != null, "level has acts")) yield break;
            int index = acts.Layout.acts.FindIndex(a => a.id == act);
            if (!Check(m_Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia), $"act {act} switch accepted")) yield break;
            yield return WaitAct(act);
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
            // the north half of the door: the line through both partition panes (its centre grazes box 03's pane frame).
            // Stand west of the loge chairs (solid since the walk clip fix 2026-12-15), close to the north pane.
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
