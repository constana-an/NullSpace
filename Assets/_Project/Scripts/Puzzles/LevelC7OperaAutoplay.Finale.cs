using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.Puzzles
{
    public partial class LevelC7OperaAutoplay
    {
        const string Paint = "Socket_STAGE_Paint", FoyerDoor = "Socket_FOY_Main", BoxRed = "Socket_L13_R";
        static string ChapterRoutePath
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-operaChapterRoute");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
        }

        static bool RecordTurningPoints => Array.IndexOf(Environment.GetCommandLineArgs(), "-operaTurningPoints") >= 0;

        static void TakeMarker(string name) => Debug.Log($"[Opera take] {name} frame={Time.frameCount}");

        IEnumerator FinishChapter()
        {
            DontDestroyOnLoad(gameObject);
            foreach (var action in FinaleActions())
            {
                yield return action;
                if (Passed == false) yield break;
            }
            var route = ChapterRoutePath == null ? FindAnyObjectByType<ParadoxStreetArrival>().Route
                : JsonUtility.FromJson<ParadoxWalkRoute>(File.ReadAllText(ChapterRoutePath));
            yield return WalkSanctuary(route, VisitDetours);
            if (!Passed.HasValue) Pass();
        }

        IEnumerator Cross(string socket, string room)
        {
            var f = m_Graph.FrameOf(socket);
            yield return Through(f.Center - f.Normal * 1.2f, f.Center + f.Normal * 2f, room);
        }

        IEnumerator Slot(string slot, string item, Vector3 stand, bool take)
        {
            var carry = CarrySystem.Find();
            var seat = carry.SlotView(slot).transform.position;
            yield return Use(stand, seat + Vector3.up * .055f,
                () => take ? carry.Held == item : carry.ItemIn(slot) == item, (take ? "take " : "place ") + item + " at " + slot);
        }

        IEnumerator Light(string id, int aim, Vector3 stand)
        {
            var spot = FollowSpot.All.Single(s => s.Id == id);
            for (int i = 0; i < 4 && spot.Aim != aim; i++)
            {
                int prior = spot.Aim;
                yield return Use(stand, spot.transform.position, () => spot.Aim != prior, id + " turned");
                if (Passed == false) yield break;
            }
            Check(spot.Aim == aim, id + " reached correct aim");
        }

        IEnumerator PullGo(string destination)
        {
            var desk = CueSystem.Find();
            var lever = FindAnyObjectByType<CueGo>();
            var stand = new Vector3(14.92f,.85f,46.15f);
            if (RecordTurningPoints)
            {
                TakeMarker(destination == FoyerDoor ? "first-approach" : "second-approach");
                yield return WalkTo(stand,.18f,10f);
                yield return Aim(lever.transform.position + Vector3.up * .9f);
                yield return Wait(.8f);
            }
            yield return Use(stand, lever.transform.position + Vector3.up * .8f, () => desk.Busy, "pull GO");
            if (Passed == false) yield break;
            if (RecordTurningPoints) yield return Wait(.5f);
            yield return Aim(m_Graph.FrameOf("Socket_WR_W").Center);
            yield return Until(() => !desk.Busy, 12f);
            Check(!desk.Busy && m_Graph.Graph.PartnerOf(Paint) == destination && m_Graph.IsTraversable(Paint),
                "GO opened painted door to " + destination);
        }

        IEnumerator CrossPaint(bool street)
        {
            yield return WalkTo(new Vector3(0,.85f,51), .2f, 12f);
            var f = m_Graph.FrameOf(Paint);
            yield return WalkTo(f.Center - f.Normal * 1.4f,.12f,12f);
            yield return Aim(f.Center);
            yield return Wait(RecordTurningPoints ? 2.4f : 1.6f);
            Step(street ? "enter street" : "enter foyer");
            m_Motor.MoveInput = Vector2.up;
            yield return Until(() => street ? SceneManager.GetActiveScene().name == "Level_ParadoxSanctuary" :
                ActDirector.Active != null && ActDirector.Active.CurrentId == "finale", 12f);
            if (m_Motor) m_Motor.MoveInput = Vector2.zero;
            if (street) Check(SceneManager.GetActiveScene().name == "Level_ParadoxSanctuary", "entered the night street");
            else yield return WaitAct("finale");
        }

        IEnumerable<IEnumerator> FinaleActions()
        {
            Step("P7. Connect the fly gallery to box 13 and light the moon flat");
            yield return WalkTo(new Vector3(-14.25f,7.6f,49.9f),.15f,8f);
            yield return Discover(BoxRed);
            yield return ConnectFromAim(FlyRed, BoxRed);
            yield return Cross(FlyRed, "Room_LOGE13");
            var rack = new Vector3(14.3f,7.6f,50.25f);
            var port = new Vector3(14.35f,7.6f,49.7f);
            yield return Slot("GelRack_1","Gel_Moon",rack,true);
            yield return Slot("GelPort_13","Gel_Moon",port,false);
            yield return Light("Spot_13",3,port);
            yield return Cross(BoxRed,"Room_FLY");
            yield return Cross("Socket_FLY_S","Room_FLYST");
            yield return Cross("Socket_FS_E","Room_WINGL");
            yield return Cross("Socket_WL_N","Room_XCORR");
            yield return Cross("Socket_XC_WR","Room_WINGR");
            yield return Cross("Socket_WR_W","Room_STAGE");
            yield return Slot(MoonHolder,Page,AtMoonHolder,true);
            yield return Cross(WorkDoor,"Room_WINGR");
            var first = new Vector3(17.0f,.85f,47.05f);
            var second = new Vector3(17.0f,.85f,47.6f);
            var third = new Vector3(17.0f,.85f,48.15f);
            var clips = new Vector3(17.0f,.85f,51.35f);
            Step("P8. Moon and door pages at the prompt desk");
            yield return Slot("CueSlot_1",Page,first,false);
            if (VisitDetours) yield return VisitBox13(second);
            yield return Slot(ClipDoor,DoorPage,clips,true);
            yield return Slot("CueSlot_2",DoorPage,second,false);
            yield return PullGo(FoyerDoor);
            yield return Cross("Socket_WR_W","Room_STAGE");
            yield return CrossPaint(false);
            yield return Aim(new Vector3(0,2.6f,10.5f));
            yield return Wait(1.5f);
            if (RecordTurningPoints) TakeMarker("first-return");
            yield return Cross(FoyerDoor,"Room_STAGE");
            yield return WalkTo(new Vector3(7,.85f,53.5f),.25f,10f);
            yield return Cross(WorkDoor,"Room_WINGR");
            Step("P9. Replace the door page, fetch the amber gel, release the winch");
            yield return Slot("CueSlot_2",DoorPage,second,true);
            yield return Slot(ClipDoor,DoorPage,clips,false);
            yield return Slot(ClipStreet,Street,clips,true);
            yield return Slot("CueSlot_2",Street,second,false);
            yield return Cross("Socket_WR_N","Room_XCORR");
            yield return Cross("Socket_XC_WL","Room_WINGL");
            yield return Cross("Socket_WL_W","Room_FLYST");
            yield return Cross("Socket_FS_N","Room_FLY");
            yield return Cross(FlyRed,"Room_LOGE13");
            yield return Slot("GelRack_2","Gel_Amber",rack,true);
            yield return Cross(BoxRed,"Room_FLY");
            yield return Cross("Socket_FLY_S","Room_FLYST");
            yield return Cross("Socket_FS_E","Room_WINGL");
            var wingSpot = new Vector3(-14.3f,.85f,52.5f);
            yield return Slot("GelPort_Wing","Gel_Amber",wingSpot,false);
            yield return Light("Spot_Wing",1,wingSpot);
            var cover = PlatformSystem.Find().Platform("WinchCover");
            yield return Until(() => cover.Motion.Target == 1 && !cover.IsMoving,6f);
            yield return Slot("WinchShelf","Page_Curtain",new Vector3(-15.5f,.85f,46.5f),true);
            yield return Cross("Socket_WL_N","Room_XCORR");
            yield return Cross("Socket_XC_WR","Room_WINGR");
            Step("P10. Raise the curtain and walk through the painted door");
            yield return Slot("CueSlot_3","Page_Curtain",third,false);
            yield return PullGo("Socket_STREET_S");
            yield return Cross("Socket_WR_W","Room_STAGE");
            yield return CrossPaint(true);
        }

        IEnumerator WalkSanctuary(ParadoxWalkRoute route, bool detours)
        {
            yield return null;
            m_Motor = FindAnyObjectByType<PlayerMotor>();
            m_Camera = m_Motor.GetComponentInChildren<PlayerCamera>();
            m_Motor.GetComponent<PlayerInputController>().enabled = false;
            var ending = FindAnyObjectByType<ParadoxStreetArrival>();
            if (!ending.CurtainOpen)
            {
                if (!Check(ending.TryPullCurtain(), "pull the sanctuary curtain")) yield break;
                yield return Until(() => ending.CurtainOpen, 4f);
            }
            yield return Wait(1.2f);
            int count = 0;
            foreach (var (name, point) in route.Points(detours))
            {
                count++;
                // The exit pauses scaled time as soon as its volume is entered.
                if (name == "Exit threshold")
                {
                    m_Camera.SetPitch(0);
                    TurnToward(point - m_Motor.FeetPosition);
                    m_Motor.MoveInput = Vector2.up;
                    float limit = Time.unscaledTime + 8f;
                    while (!ending.ChoicesVisible && Time.unscaledTime < limit) yield return null;
                    m_Motor.MoveInput = Vector2.zero;
                    if (!Check(ending.ReachedSummit && ending.ChoicesVisible, "tower bell and choices")) yield break;
                    yield return GameClock.WaitUnscaled(2f);
                    if (RecordTurningPoints)
                    {
                        var button = ending.GetComponent<UIDocument>().rootVisualElement
                            .Q<Button>("summit-explore");
                        using (var submit = NavigationSubmitEvent.GetPooled())
                        {
                            submit.target = button;
                            button.SendEvent(submit);
                        }
                        yield return null;
                        if (!Check(!GamePause.IsPaused && !ending.ChoicesVisible,"continued exploring the roof")) yield break;
                        yield return WalkTo(route.main[42],.18f,8f);
                        var goal = FindAnyObjectByType<GoalZone>();
                        if (!Check(!goal.Contains(m_Motor.FeetPosition),"walked back outside the summit trigger")) yield break;
                        yield return WalkTo(point,.18f,8f);
                        yield return GameClock.WaitUnscaled(2.3f);
                        if (!Check(goal.Contains(m_Motor.FeetPosition) && !GamePause.IsPaused && !ending.ChoicesVisible,
                            "walked through the summit a second time, still exploring")) yield break;
                        TakeMarker("roof-return");
                    }
                }
                else
                {
                    yield return WalkTo(point,.18f,18f);
                    if (!Check(Vector3.Distance(m_Motor.FeetPosition,point) < .6f, name + " feet=" + m_Motor.FeetPosition)) yield break;
                    if (RecordTurningPoints && (name == "Court turn" || name == "Aqueduct turn"))
                    {
                        if (name == "Court turn") TakeMarker("watercourt");
                        yield return Aim(ParadoxStreetArrival.HeadgateWheel);
                        yield return Wait(2f);
                        if (name == "Aqueduct turn")
                        {
                            yield return Aim(new Vector3(-55f,7.26f,-11.68f));
                            yield return Wait(1.1f);
                        }
                        m_Camera.SetPitch(0);
                    }
                    else if (name == "Night street" || name == "Aqueduct turn" || name == "Roof east")
                    {
                        Vector3 target = name == "Night street" ? point + Vector3.forward * 12f + Vector3.up * 4f :
                            name == "Aqueduct turn" ? route.main[7] + Vector3.up * 2f :
                            RecordTurningPoints ? new Vector3(-34.3f,13.7f,-33.1f) : route.main[29] + Vector3.up * 2f;
                        yield return Aim(target);
                        yield return Wait(RecordTurningPoints ? 2.5f : 1.5f);
                        if (name == "Night street" && RecordTurningPoints) TakeMarker("street-arrival");
                        m_Camera.SetPitch(0);
                    }
                }
            }
            Step($"Sanctuary completed {count} waypoints, detours={detours}");
        }
    }
}
