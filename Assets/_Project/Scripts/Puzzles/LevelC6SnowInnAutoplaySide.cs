using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 6 side quests (concept v0.2 §3.4; layouts in Tools/LevelSolver/gen_c6_snowinn.py): one robot per side
    /// zone, started on the zone's checkpoint (just inside its entrance) after the act switch to its act. Each ends on
    /// the egg (<see cref="SideQuestDirector"/>). Not part of -autoplay's main line.
    /// </summary>
    public partial class LevelC6SnowInnAutoplay
    {
        /// <summary>Side zone to play instead of the main line (A1S, A2S7, A2S4, A3S1, A3S6); null = main line.</summary>
        public string Side { get; set; }

        public static readonly string[] SideZones = { "A1S", "A2S7", "A2S4", "A3S1", "A3S6" };

        IEnumerator RunSide()
        {
            ZoneLayout zone = m_Graph.Layout.zones.FirstOrDefault(z => z.id == Side);
            if (!Check(zone != null && zone.checkpoints.Count > 0, $"side zone {Side} with a checkpoint")) yield break;
            CheckpointLayout cp = zone.checkpoints[0];
            int act = m_Graph.Layout.acts.FindIndex(a => a.id == cp.act);
            if (act > 0)
            {
                yield return SwitchTo(act);
                if (Passed == false) yield break;
            }
            m_Puzzle.PlaceAtCheckpoint(cp);
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.4f);
            if (!Check(m_Graph.ZoneOfRoom(PlayerRoomId) == Side, $"in side zone {Side} (room {PlayerRoomId})")) yield break;
            Step("== side " + Side);
            switch (Side)
            {
                case "A3S6": yield return SideBellB(); break;
                case "A3S1": yield return SideSteam(); break;
                case "A2S7": yield return SideShoji(); break;
                case "A2S4": yield return SideSnow(); break;
                default: Fail("no robot for side zone " + Side); yield break;
            }
            if (Passed == false) yield break;
            SideQuestLayout quest = m_Graph.Layout.sideQuests.FirstOrDefault(q => q.zone == Side);
            if (!Check(quest != null, $"side quest of zone {Side}")) yield break;
            yield return Until(() => GameProgress.Current.HasEgg(quest.id), 4f);
            Check(GameProgress.Current.HasEgg(quest.id), $"egg {quest.id} found (feet {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        // ------------------------------------------------------------------------------------------- shared

        /// <summary>CONNECT with the crosshair on <paramref name="aim"/> (a point inside <paramref name="source"/>'s opening).</summary>
        IEnumerator ConnectAt(string source, string target, Vector3 aim)
        {
            yield return Aim(aim);
            if (!Check(m_Connect.Enter(), "entered CONNECT")) yield break;
            yield return null;
            if (!Check(m_Connect.AimedSocket == source, $"aiming at {source} (got {m_Connect.AimedSocket})")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Connect.SelectTarget(target), $"{target} offered as a target")) yield break;
            m_Connect.Confirm();
            Check(G.PartnerOf(source) == target, $"{source} linked to {target}");
            m_Camera.SetPitch(0f);
        }

        /// <summary>Looks at a point (through windows) until gaze discovery marks <paramref name="socketId"/>.</summary>
        IEnumerator DiscoverAt(string socketId, Vector3 aim)
        {
            yield return Aim(aim);
            yield return Until(() => G.Socket(socketId).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            Check(G.Socket(socketId).IsDiscovered, $"{socketId} discovered (from {m_Motor.FeetPosition})");
        }

        static MovableBody BodyOf(string id) => MovableBody.All.FirstOrDefault(b => b != null && b.Id == id);

        // ------------------------------------------------------------------------------------------- 无门之间

        const string Lamp = "Lamp_GUESTC";

        static Vector3 ColliderCenter(Component c) => c != null && c.TryGetComponent(out Collider col) ? col.bounds.center : Vector3.zero;

        /// <summary>Walks to <paramref name="standLocal"/>, crosshair on the stand, interact: picks the lantern up off it,
        /// or sets the carried lantern on it.</summary>
        IEnumerator LampAt(string room, Vector3 standLocal, string stand, bool take)
        {
            ShojiSystem shoji = ShojiSystem.Find();
            yield return Nav(W(room, standLocal.x, 0f, standLocal.z), 0.2f);
            if (Passed == false) yield break;
            Vector3 aim = take ? ColliderCenter(shoji.LampView(Lamp)) : ColliderCenter(shoji.SocketView(stand)) + Vector3.up * 0.05f;
            yield return Use(aim, (take ? "take the lantern from " : "set the lantern on ") + stand);
            if (Passed == false) yield break;
            yield return null;
            if (take) Check(shoji.Carrying, $"carrying the lantern ({shoji.Location(Lamp).Place})");
            else Check(shoji.LampOn(stand) == Lamp, $"lantern on {stand} ({shoji.Location(Lamp).Place} {shoji.Location(Lamp).SocketId})");
        }

        /// <summary>From <paramref name="viewLocal"/>, gazes at <paramref name="socketId"/>'s outline on the lit paper
        /// (the door's centre projected along the wall normal <paramref name="normal"/> onto the paper plane).</summary>
        IEnumerator GazeOnPaper(string room, Vector3 viewLocal, string shojiId, string socketId, Vector3 normal)
        {
            ShojiSystem shoji = ShojiSystem.Find();
            if (!Check(shoji.IsLit(shojiId) && shoji.Outlines(shojiId).Any(o => o.Kind == ShojiOutlineKind.Door && o.TargetId == socketId),
                    $"{shojiId} lit, showing {socketId}")) yield break;
            yield return Nav(W(room, viewLocal.x, 0f, viewLocal.z), 0.2f);
            if (Passed == false) yield break;
            Vector3 door = m_Graph.FrameOf(socketId).Center, paper = shoji.PanelTransform(shojiId).position;
            Vector3 aim = door - normal * Vector3.Dot(door - paper, normal);
            yield return Aim(aim);
            yield return Until(() => G.Socket(socketId).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            Check(G.Socket(socketId).IsDiscovered, $"{socketId} discovered through {shojiId} ({m_Graph.SourceOf(socketId)})");
        }

        /// <summary>
        /// A2S7 「无门之间」: ① the lantern from the entrance stand to the east stand shows the next room's door; ② the
        /// next room's north paper shows only a box, the east one a door; ③ read the hidden room on the north paper (an
        /// old box blocks the lane the box would take), re-link, send the box, then find 无门之间's door on the east paper.
        /// </summary>
        IEnumerator SideShoji()
        {
            ShojiSystem shoji = ShojiSystem.Find();
            if (!Check(shoji != null && shoji.LampOn("LS_GUESTC_N") == Lamp, "the lantern on the entrance stand")) yield break;
            const string c = "Room_GUESTC", d = "Room_GUESTD", e = "Room_GUESTE";

            Step("① the lantern to the east stand: the next room's door on the paper; CONNECT, carry the lantern through");
            yield return LampAt(c, new Vector3(-0.7f, 0f, 2.0f), "LS_GUESTC_N", true);
            if (Passed == false) yield break;
            yield return LampAt(c, new Vector3(2.0f, 0f, -1.4f), "LS_GUESTC_E", false);
            if (Passed == false) yield break;
            yield return GazeOnPaper(c, new Vector3(1.0f, 0f, 0f), "Shoji_GUESTC_E", "Socket_GUESTD_01", Vector3.right);
            if (Passed == false) yield break;
            yield return LampAt(c, new Vector3(2.0f, 0f, -1.4f), "LS_GUESTC_E", true);
            if (Passed == false) yield break;
            yield return Nav(W(c, 0f, 0f, -1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_GUESTC_01", "Socket_GUESTD_01");
            if (Passed == false) yield break;
            yield return Door("Socket_GUESTC_01", d);
            if (Passed == false) yield break;

            Step("② the north stand shows a box and no door; the east stand shows GUESTE_01");
            yield return LampAt(d, new Vector3(-0.7f, 0f, 2.0f), "LS_GUESTD_N", false);
            if (Passed == false) yield break;
            if (!Check(shoji.Outlines("Shoji_GUESTD_N").Any(o => o.Kind == ShojiOutlineKind.Box && o.TargetId == "Box_CLOSET")
                       && shoji.Outlines("Shoji_GUESTD_N").All(o => o.Kind != ShojiOutlineKind.Door), "north paper: the closet box, no door")) yield break;
            yield return LampAt(d, new Vector3(-0.7f, 0f, 2.0f), "LS_GUESTD_N", true);
            if (Passed == false) yield break;
            yield return LampAt(d, new Vector3(2.0f, 0f, -1.4f), "LS_GUESTD_E", false);
            if (Passed == false) yield break;
            yield return GazeOnPaper(d, new Vector3(1.0f, 0f, 0f), "Shoji_GUESTD_E", "Socket_GUESTE_01", Vector3.right);
            if (Passed == false) yield break;
            yield return LampAt(d, new Vector3(2.0f, 0f, -1.4f), "LS_GUESTD_E", true);
            if (Passed == false) yield break;
            yield return Nav(W(d, 0f, 0f, -1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_GUESTD_02", "Socket_GUESTE_01");
            if (Passed == false) yield break;
            yield return Door("Socket_GUESTD_02", e);
            if (Passed == false) yield break;

            Step("③ the north paper: the old box sits in HIDE_01's lane; re-link the send door to HIDE_02");
            yield return LampAt(e, new Vector3(-2.5f, 0f, 2.4f), "LS_GUESTE_N", false);
            if (Passed == false) yield break;
            if (!Check(shoji.Outlines("Shoji_GUESTE_N").Any(o => o.Kind == ShojiOutlineKind.Box && o.TargetId == "Box_HIDE"),
                    "north paper: the old box in the hidden room")) yield break;
            yield return GazeOnPaper(e, new Vector3(1.5f, 0f, 1.0f), "Shoji_GUESTE_N", "Socket_HIDE_02", Vector3.forward);
            if (Passed == false) yield break;
            yield return Nav(W(e, 1.5f, 0f, 0.5f), 0.2f);
            if (Passed == false) yield break;
            DoorFrame send = m_Graph.FrameOf("Socket_GUESTE_02");
            yield return ConnectAt("Socket_GUESTE_02", "Socket_HIDE_02", send.Center + send.Up * 0.7f);
            if (Passed == false) yield break;

            Step("③ push the box onto the ice: through HIDE_02, up the clear lane onto the plate (NOMON_01 powered)");
            MovableBody box = BodyOf("Box_GUESTE");
            if (!Check(box != null, "the box to send")) yield break;
            yield return Nav(W(e, -0.95f, 0f, -2.0f), 0.08f);
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_HIDE" && !box.IsSliding && box.IsGrounded, 12f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_HIDE", $"box in the hidden room ({box.Room?.RoomId}, {box.transform.position})")) yield break;
            yield return WaitForPower("Socket_NOMON_01", true);
            if (Passed == false) yield break;

            Step("③ the lantern to the east stand: 无门之间's door; CONNECT GUESTE_03 -> NOMON_01 and in");
            yield return IceWalk(W(e, 0f, 0f, 0.5f), 0.3f);
            yield return LampAt(e, new Vector3(-2.5f, 0f, 2.4f), "LS_GUESTE_N", true);
            if (Passed == false) yield break;
            yield return LampAt(e, new Vector3(2.4f, 0f, 0.8f), "LS_GUESTE_E", false);
            if (Passed == false) yield break;
            yield return GazeOnPaper(e, new Vector3(1.0f, 0f, 2.0f), "Shoji_GUESTE_E", "Socket_NOMON_01", Vector3.right);
            if (Passed == false) yield break;
            yield return Nav(W(e, 1.5f, 0f, -1.0f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_GUESTE_03", "Socket_NOMON_01");
            if (Passed == false) yield break;
            yield return Door("Socket_GUESTE_03", "Room_NOMON");
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_NOMON", 1.5f, 0f, 0f), 0.3f, 6f);
        }

        // ------------------------------------------------------------------------------------------- 汤之仓库

        /// <summary>
        /// A3S1 「汤之仓库」: ① steam into the store melts its sealed entrance; ② steam re-linked melts the box's seat, the
        /// box drops onto the plate (the cellar hatch); ③ link the tunnel's end into the egg room first, steam the second
        /// seat, push the box into the tunnel, then steam the egg room's sealed door.
        /// </summary>
        IEnumerator SideSteam()
        {
            const string fore = "Room_STOREF", store = "Room_STORE", cellar = "Room_STOREIN", keep = "Room_STOREK";
            const string outlet = "Socket_STOREF_01";

            Step("① through both windows: the store's red door; steam into it melts the sealed entrance");
            yield return Nav(W(fore, 0.4f, 0f, 1.5f), 0.15f);
            if (Passed == false) yield break;
            yield return DiscoverAt("Socket_STORE_01", m_Graph.FrameOf("Socket_STORE_01").Center);
            if (Passed == false) yield break;
            yield return ConnectFromAim(outlet, "Socket_STORE_01");
            if (Passed == false) yield break;
            yield return Until(() => m_Graph.IsTraversable("Socket_STOREF_02"), 8f);
            if (!Check(m_Graph.IsTraversable("Socket_STOREF_02"), "the store's entrance melted")) yield break;
            yield return Door("Socket_STOREF_02", store);
            if (Passed == false) yield break;

            Step("② steam re-linked to STORE_03: the seat melts, the box drops onto the plate, the cellar hatch opens");
            yield return Nav(W(store, 0f, 0f, -1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_STORE_03", outlet);
            if (Passed == false) yield break;
            yield return Until(() => G.IsPowered("Socket_STORE_02"), 10f);
            if (!Check(G.IsPowered("Socket_STORE_02"), $"box on the plate: hatch powered (box at {BodyOf("Box_STORE")?.transform.position})")) yield break;
            yield return WalkTo(W(store, 1.5f, 0f, 1.5f), 0.2f, 8f, () => m_Traversal.IsTransitioning || InRoom(cellar));
            yield return Until(() => InRoom(cellar) && !m_Traversal.IsTransitioning && m_Motor.IsGrounded, 4f);
            if (!Check(InRoom(cellar), $"down the hatch into the cellar ({PlayerRoomId})")) yield break;
            yield return Wait(0.3f);

            Step("③ through the east windows: the egg room's red door; link the tunnel's end to it first");
            yield return Nav(W(cellar, 2.5f, 0f, 2.5f), 0.15f);
            if (Passed == false) yield break;
            yield return DiscoverAt("Socket_STOREK_01", m_Graph.FrameOf("Socket_STOREK_01").Center);
            if (Passed == false) yield break;
            DoorFrame end = m_Graph.FrameOf("Socket_STOREIN_03");
            yield return ConnectAt("Socket_STOREIN_03", "Socket_STOREK_01", end.Center + end.Up * 0.8f);
            if (Passed == false) yield break;

            Step("③ steam to the second seat; push the box down the tunnel into the egg room's tray");
            MovableBody box = BodyOf("Box_STOREIN");
            if (!Check(box != null, "the cellar box")) yield break;
            yield return Nav(W(cellar, -3.0f, 0f, 1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_STOREIN_02", outlet);
            if (Passed == false) yield break;
            float seat = box.transform.position.y;
            yield return Until(() => box.transform.position.y < seat - 1.5f && box.IsGrounded, 10f);
            if (!Check(box.transform.position.y < seat - 1.5f, $"the seat melted, the box dropped ({box.transform.position})")) yield break;
            yield return Nav(W(cellar, -3.62f, 0f, -2.5f), 0.08f);
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return Until(() => box.Room != null && box.Room.RoomId == keep && !box.IsSliding && box.IsGrounded, 12f);
            if (!Check(box.Room != null && box.Room.RoomId == keep, $"box in the egg room ({box.Room?.RoomId}, {box.transform.position})")) yield break;
            yield return WaitForPower("Socket_STOREIN_04", true);
            if (Passed == false) yield break;

            Step("③ steam re-linked to STOREIN_05: the egg room's door melts");
            yield return IceWalk(W(cellar, -2.0f, 0f, 0.5f), 0.3f);
            yield return ConnectFromAim("Socket_STOREIN_05", outlet);
            if (Passed == false) yield break;
            yield return Until(() => m_Graph.IsTraversable("Socket_STOREIN_04"), 8f);
            if (!Check(m_Graph.IsTraversable("Socket_STOREIN_04"), "the egg room's door open")) yield break;
            yield return Door("Socket_STOREIN_04", keep);
            if (Passed == false) yield break;
            yield return WalkTo(W(keep, 1.6f, 0f, -2.0f), 0.3f, 6f);
        }

        // ------------------------------------------------------------------------------------------- 屋根裏

        /// <summary>Waits for <paramref name="bucket"/> to fill and its lift to stop at the top.</summary>
        IEnumerator FillAndRise(SnowSystem snow, string bucket)
        {
            MovingPlatform lift = snow.PlatformOf(bucket);
            yield return Until(() => snow.IsFull(bucket), snow.LayoutOf(bucket).fillSeconds + 2f);
            if (!Check(snow.IsFull(bucket), $"{bucket} at the mark (fill {snow.Fill(bucket):F2})")) yield break;
            yield return Until(() => lift.IsMoving, 1f);
            yield return Until(() => !lift.IsMoving, 6f);
            Check(lift.Motion.StopIndex == 1, $"{bucket}'s lift at the top (feet {m_Motor.FeetPosition})");
        }

        /// <summary>
        /// A2S4 「屋根裏」: ① the snow mouth on the eave to LOFT's hatch: the lift carries the player to the ledge;
        /// ② the mouth re-linked to ATTIC's hatch (lift A to the shelf), then to UPPER's (lift B to the high shelf, where
        /// the nook's door shows through two windows), the snow staying in each bucket; ③ lift A, still up, blocks the
        /// tunnel to ATTIC_04: pull its rope, walk over it, link ATTIC_04 to the nook.
        /// </summary>
        IEnumerator SideSnow()
        {
            const string loft = "Room_LOFT", eaves = "Room_EAVES", attic = "Room_ATTIC", upper = "Room_UPPER", nook = "Room_NOOK";
            const string mouth = "Socket_EAVES_01";
            SnowSystem snow = SnowSystem.Find();
            if (!Check(snow != null, "the Snow system")) yield break;
            MovingPlatform liftL = snow.PlatformOf("Bucket_LOFT_1"), liftA = snow.PlatformOf("Bucket_ATTIC_A"),
                liftB = snow.PlatformOf("Bucket_UPPER_B");
            if (!Check(liftL != null && liftA != null && liftB != null, "three buckets with lifts")) yield break;

            Step("① the eave: the snow mouth is discovered");
            yield return Door("Socket_LOFT_03", eaves);
            if (Passed == false) yield break;
            if (!Check(G.Socket(mouth).IsDiscovered, "the snow mouth discovered")) yield break;
            yield return Door("Socket_EAVES_02", loft);
            if (Passed == false) yield break;

            Step("① on LOFT's lift: the mouth to the hatch over the bucket; up to the ledge");
            yield return WalkTo(W(loft, -2.2f, 0.2f, 2.6f), 0.25f, 12f);
            if (!Check(ReferenceEquals(m_Motor.GroundSurface, liftL), $"on LOFT's lift (feet {m_Motor.FeetPosition})")) yield break;
            yield return ConnectFromAim("Socket_LOFT_01", mouth);
            if (Passed == false) yield break;
            yield return FillAndRise(snow, "Bucket_LOFT_1");
            if (Passed == false) yield break;
            yield return WalkTo(W(loft, -2.5f, 2.0f, 5.0f), 0.25f, 6f);
            yield return WalkTo(W(loft, 2.5f, 2.0f, 4.6f), 0.2f, 8f);
            if (!Check(m_Motor.FeetPosition.y > W(loft, 0f, 1.9f, 0f).y, $"on the ledge (feet {m_Motor.FeetPosition})")) yield break;
            yield return Through(W(loft, 2.5f, 2.0f, 8f), attic);   // a point beyond LOFT_04 (portal: aim on this side)
            if (Passed == false) yield break;

            Step("② on lift A: the mouth re-linked to ATTIC's hatch; LOFT's bucket keeps its snow");
            yield return Nav(W(attic, 0f, 0.2f, -0.3f), 0.2f);
            if (Passed == false) yield break;
            if (!Check(ReferenceEquals(m_Motor.GroundSurface, liftA), $"on lift A (feet {m_Motor.FeetPosition})")) yield break;
            yield return ConnectFromAim("Socket_ATTIC_02", mouth);
            if (Passed == false) yield break;
            yield return FillAndRise(snow, "Bucket_ATTIC_A");
            if (Passed == false) yield break;
            if (!Check(snow.IsFull("Bucket_LOFT_1") && liftL.Motion.StopIndex == 1, "LOFT's bucket still full, its lift up")) yield break;
            yield return Hop(W(attic, 0f, 2.6f, 2.0f));
            if (!Check(m_Motor.FeetPosition.y > W(attic, 0f, 2.5f, 0f).y, $"on the shelf over the tunnel (feet {m_Motor.FeetPosition})")) yield break;
            yield return WalkTo(W(attic, 3.4f, 2.6f, 3f), 0.2f, 8f);
            yield return Through(W(attic, 7f, 2.6f, 3f), upper);    // beyond ATTIC_03
            if (Passed == false) yield break;

            Step("② on lift B: the mouth re-linked to UPPER's hatch; up to the high shelf, the nook's door through the windows");
            yield return Nav(W(upper, 0.5f, 0.2f, 1.5f), 0.2f);
            if (Passed == false) yield break;
            if (!Check(ReferenceEquals(m_Motor.GroundSurface, liftB), $"on lift B (feet {m_Motor.FeetPosition})")) yield break;
            if (!Check(!G.Socket("Socket_NOOK_01").IsDiscovered, "the nook's door not seen from below")) yield break;
            yield return ConnectFromAim("Socket_UPPER_02", mouth);
            if (Passed == false) yield break;
            yield return FillAndRise(snow, "Bucket_UPPER_B");
            if (Passed == false) yield break;
            if (!Check(snow.IsFull("Bucket_ATTIC_A") && liftA.Motion.StopIndex == 1, "ATTIC's bucket still full, lift A up")) yield break;
            yield return WalkTo(W(upper, 3.2f, 2.0f, 1.5f), 0.15f, 6f);
            yield return DiscoverAt("Socket_NOOK_01", m_Graph.FrameOf("Socket_NOOK_01").Center);
            if (Passed == false) yield break;

            Step("③ back down to ATTIC; lift A blocks the tunnel: pull its rope");
            yield return WalkTo(W(upper, -2.5f, 0f, 1.5f), 0.3f, 8f);
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Door("Socket_UPPER_01", attic);
            if (Passed == false) yield break;
            yield return WalkTo(W(attic, 3.2f, 0f, -1.5f), 0.3f, 8f);
            yield return Until(() => m_Motor.IsGrounded, 2f);
            if (!Check(m_Motor.FeetPosition.y < W(attic, 0f, 0.3f, 0f).y, $"down on ATTIC's floor (feet {m_Motor.FeetPosition})")) yield break;
            yield return Nav(W(attic, -2.4f, 0f, -1.6f), 0.15f);
            if (Passed == false) yield break;
            yield return Use(W(attic, -2.4f, 2.6f, -0.5f), "lift A's rope");
            if (Passed == false) yield break;
            yield return Until(() => !snow.IsFull("Bucket_ATTIC_A") && liftA.Motion.StopIndex == 0 && !liftA.IsMoving, 6f);
            if (!Check(liftA.Motion.StopIndex == 0 && !liftA.IsMoving, "lift A down")) yield break;

            Step("③ over lift A into the tunnel: ATTIC_04 to the nook");
            yield return Nav(W(attic, 0f, 0f, -2.6f), 0.15f);
            if (Passed == false) yield break;
            yield return ConnectAt("Socket_ATTIC_04", "Socket_NOOK_01", m_Graph.FrameOf("Socket_ATTIC_04").Center);
            if (Passed == false) yield break;
            yield return Door("Socket_ATTIC_04", nook);
            if (Passed == false) yield break;
            yield return WalkTo(W(nook, -1.5f, 0f, -1.5f), 0.3f, 6f);
        }

        // ------------------------------------------------------------------------------------------- 石灯之铃（下）

        /// <summary>Walks into the start circle and rings the bell of <paramref name="trail"/>.</summary>
        IEnumerator Ring(string room, string trail, Vector3 standLocal)
        {
            FootprintSystem fp = FootprintSystem.Find();
            yield return Nav(W(room, standLocal.x, 0f, standLocal.z), 0.2f);
            if (Passed == false) yield break;
            yield return Use(fp.BellOf(trail).BellPart.position, "bell " + trail);
            if (Passed == false) yield break;
            yield return Until(() => fp.Phase(trail) == FootprintPhase.Held || fp.Phase(trail) == FootprintPhase.Broken, 20f);
            Check(fp.Phase(trail) == FootprintPhase.Held, $"{trail}: the ghost holds the plate ({fp.Phase(trail)})");
        }

        /// <summary>Walks a recorded route (room-local x / z waypoints, Nav between them) ending on the trail's plate.</summary>
        IEnumerator Record(string room, string trail, params Vector2[] route)
        {
            FootprintSystem fp = FootprintSystem.Find();
            foreach (Vector2 p in route)
            {
                yield return WalkTo(W(room, p.x, 0f, p.y), 0.25f, 10f);
                if (fp.Phase(trail) == FootprintPhase.Broken) break;
            }
            yield return Until(() => fp.Phase(trail) != FootprintPhase.Recording, 1f);
            Check(fp.Phase(trail) == FootprintPhase.Recorded, $"{trail} recorded ({fp.Phase(trail)}, last break {fp.Rules(trail).LastBreak})");
        }

        /// <summary>
        /// A3S6 「石灯之铃（下）」: ① the front yard (ice between lantern and plate: the straight line breaks, the walk round
        /// records); ② the back yard (two lanterns, two plates, the gates in series).
        /// </summary>
        IEnumerator SideBellB()
        {
            FootprintSystem fp = FootprintSystem.Find();
            const string front = "Room_BFRONT", t1 = "FP_BFRONT_1";

            Step("① front yard: straight at the plate across the ice — the trail breaks at the ice");
            yield return Nav(W(front, -4.0f, 0f, -4.6f), 0.2f);   // in the start circle
            if (Passed == false) yield break;
            yield return WalkTo(W(front, 0f, 0f, 0f), 0.4f, 6f, () => m_Motor.OnIce);
            yield return IceStop();
            if (!Check(fp.Phase(t1) == FootprintPhase.Broken && fp.Rules(t1).LastBreak == FootprintBreak.LeftSnow,
                    $"trail broken on the ice ({fp.Phase(t1)}, {fp.Rules(t1).LastBreak})")) yield break;
            yield return IceWalk(W(front, -3.0f, 0f, -4.6f), 0.3f);

            Step("① round the ice: south, then up the east side onto the plate");
            yield return Nav(W(front, -4.0f, 0f, -4.6f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(front, t1, new Vector2(-2.5f, -4.8f), new Vector2(4.6f, -4.8f), new Vector2(5f, 4f));
            if (Passed == false) yield break;

            Step("① back to the lantern, ring: the ghost holds the plate, the far gate opens");
            yield return Nav(W(front, 5f, 0f, -4.6f), 0.3f);
            if (Passed == false) yield break;
            yield return Ring(front, t1, new Vector3(-4.0f, 0f, -4.6f));
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_BFRONT_02", true);
            if (Passed == false) yield break;
            yield return Nav(W(front, -5.5f, 0f, 3.5f), 0.25f);
            if (Passed == false) yield break;
            yield return Cross("Socket_BFRONT_02", "Room_BYARD");
            if (Passed == false) yield break;

            Step("② back yard: record and ring the west lantern, then the east one");
            const string yard = "Room_BYARD";
            yield return Nav(W(yard, -5.0f, 0f, -4.5f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(yard, "FP_BYARD_1", new Vector2(-5f, 2.5f));
            if (Passed == false) yield break;
            yield return Ring(yard, "FP_BYARD_1", new Vector3(-5.0f, 0f, -4.5f));
            if (Passed == false) yield break;
            yield return Nav(W(yard, 5.0f, 0f, -4.5f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(yard, "FP_BYARD_2", new Vector2(5f, 2.5f));
            if (Passed == false) yield break;
            yield return Ring(yard, "FP_BYARD_2", new Vector3(5.0f, 0f, -4.5f));
            if (Passed == false) yield break;

            Step("② through both gates to the hut");
            yield return WaitForPower("Socket_BYARD_02", true);
            if (Passed == false) yield break;
            yield return Door("Socket_BYARD_02", "Room_BVEST");
            if (Passed == false) yield break;
            yield return Door("Socket_BVEST_02", "Room_BHUT");
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_BHUT", 0f, 0f, 0f), 0.3f, 6f);
        }
    }
}
