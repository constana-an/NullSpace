using System;
using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NullSpace.Puzzles
{
    public sealed partial class BuildTour
    {
        // -tour opera -level Level_C7_Opera -tourInput straight|angle|stop|trailer [-tourReduced]
        // Skip the scavenger hunt, not the puzzle. Both GO calls and both crossings are real.
        // -tourPhotos writes stills. Leave it off (and omit -record) for timing.
        long peakAllocated;
        void SampleMemory()
        {
            peakAllocated = Math.Max(peakAllocated, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
        }

        IEnumerator OperaTakes()
        {
            float start = Time.realtimeSinceStartup;
            int.TryParse(Arg(Environment.GetCommandLineArgs(),"-tourMinutes"), out int minutes);
            int take=0;
            do
            {
                if (take>0)
                {
                    CheckpointStore.Clear();
                    GameProgress.Current.Clear();
                    LevelFlow.LoadLevel(OperaSanctuaryProgress.Opera);
                    yield return null;
                }
                ++take;
                peakAllocated=0;
                yield return OperaPassage();
                if (m_Failed) yield break;
                Debug.Log($"[Passage] take={take} elapsed={Time.realtimeSinceStartup-start:F1}s allocatedMiB={peakAllocated/1048576f:F1}");
                if (Time.realtimeSinceStartup-start < minutes*60f)
                {
                    Report();
                    m_Frames.Clear();
                }
            } while (Time.realtimeSinceStartup-start < minutes*60f);
        }

        IEnumerator OperaPassage()
        {
            bool photos = Array.IndexOf(Environment.GetCommandLineArgs(),"-tourPhotos") >= 0;
            bool trailer = m_Input == "trailer" && FrameRecorder.CleanView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (Mouse.current != null) InputSystem.DisableDevice(Mouse.current);
            yield return WaitForLevel();
            var puzzle = FindAnyObjectByType<PuzzleDirector>();
            var acts = ActDirector.Active;
            if (!puzzle || !acts || SceneManager.GetActiveScene().name != OperaSanctuaryProgress.Opera)
            { yield return Fail("start opera tour in Level_C7_Opera"); yield break; }
            var graph = puzzle.Graph;
            var carry = CarrySystem.Find();
            var desk = CueSystem.Find();
            var light = FindAnyObjectByType<OperaDoorLight>();
            const string door = "Socket_STAGE_Paint";
            m_Motor = puzzle.Player;
            m_Camera = m_Motor.GetComponentInChildren<PlayerCamera>();
            m_InputController = m_Motor.GetComponent<PlayerInputController>();
            bool Put(string item,string where) => carry.Take(item) && carry.Place(where);
            IEnumerator Until(Func<bool> done,string why)
            {
                float end = Time.realtimeSinceStartup+16f;
                while (!done() && Time.realtimeSinceStartup<end) yield return null;
                if (!done()) yield return Fail(why);
            }
            IEnumerator Cross(string id, Func<bool> crossed, float offset, float yaw)
            {
                var f = graph.FrameOf(id);
                var point = f.Center + Vector3.Project(f.FloorPoint-f.Center,Vector3.up);
                m_Motor.Teleport(point - f.Normal*1.47f + Vector3.up*.02f + Vector3.right*offset,
                    Quaternion.AngleAxis(yaw,Vector3.up)*Quaternion.LookRotation(f.Normal));
                m_Camera.SetPitch(id == door ? 10f : 0f);
                yield return Wait(.55f);
                m_Held.Add(Key.W); QueueKeys();
                if (id==door && m_Input=="stop")
                {
                    yield return Wait(.19f);
                    m_Held.Clear(); QueueKeys();
                    yield return Wait(.78f);
                    m_Held.Add(Key.W); QueueKeys();
                }
                yield return Until(crossed,"did not cross " + id);
                m_Held.Clear(); QueueKeys();
            }
            int act = acts.Layout.acts.FindIndex(a=>a.id=="intermission");
            if (act<0 || !puzzle.RequestActSwitch(act,acts.Layout.acts[act].startVia))
            { yield return Fail("intermission"); yield break; }
            yield return Until(()=>acts.CurrentId=="intermission" && puzzle.State==PuzzleState.Playing && puzzle.FadeAlpha<=0,"act reset");
            if (m_Failed) yield break;
            if (!Put("Page_Street","Clip_Street") || !Put("Page_Door","Clip_Door"))
            { yield return Fail("clip pages"); yield break; }
            yield return Cross("Socket_FS_N",()=>acts.CurrentId=="act2",0,0);
            if (m_Failed) yield break;
            yield return Until(()=>puzzle.State==PuzzleState.Playing && puzzle.FadeAlpha<=0,"act 2");
            if (m_Failed) yield break;
            if (!Put("Gel_Moon","GelPort_13") || !Put("Page_Moon","CueSlot_1") || !Put("Page_Door","CueSlot_2"))
            { yield return Fail("moon and door"); yield break; }
            FollowSpot.All.Single(s=>s.Id=="Spot_13").SetAim(3);
            yield return Until(()=>graph.Graph.IsPowered(door),"moon spot");
            if (m_Failed) yield break;
            for (int pass=1; pass<=2; ++pass)
            {
                if (pass==2)
                {
                    if (!Put("Page_Door","Clip_Door") || !Put("Page_Street","CueSlot_2") || !Put("Gel_Amber","GelPort_Wing"))
                    { yield return Fail("street cues"); yield break; }
                    FollowSpot.All.Single(s=>s.Id=="Spot_Wing").SetAim(1);
                    var cover=PlatformSystem.Find().Platform("WinchCover");
                    yield return Until(()=>cover.Motion.Target==1 && !cover.IsMoving,"winch");
                    if (m_Failed) yield break;
                    if (!Put("Page_Curtain","CueSlot_3")) { yield return Fail("curtain cue"); yield break; }
                }
                m_Motor.Teleport(new Vector3(14.92f,.88f,46.15f),Quaternion.identity);
                yield return LookAt(new Vector3(12.64f,1.76f,46.3f));
                if (trailer) yield return new WaitForSeconds(1.2f);
                else yield return Wait(.75f);
                m_Phase="go"+pass;
                if (desk.Go("Go_Desk") != CueGoRejection.None) { yield return Fail("GO"); yield break; }
                yield return Until(()=>!desk.Busy,"cue did not settle");
                if (m_Failed) yield break;
                if (trailer) yield return new WaitForSeconds(2f);
                else yield return Wait(.8f);
                m_Phase=null;
                if (light.Destination!=(pass==1 ? OperaDoorLight.Landing.Foyer : OperaDoorLight.Landing.Street))
                { yield return Fail("wrong spill at 113"); yield break; }
                if (photos) yield return Shot("desk"+pass);
                m_Motor.Teleport(new Vector3(0,.87f,50.72f),Quaternion.identity);
                var target = graph.FrameOf(door).Center;
                if (trailer)
                {
                    // Approach the same mark twice, with the 113 plate and the sill inside the crop.
                    yield return LookAt(target + Vector3.up * .39f);
                    yield return new WaitForSeconds(2.4f);
                    m_Held.Add(Key.W); QueueKeys();
                    yield return new WaitForSeconds(.4f);
                    m_Held.Clear(); QueueKeys();
                    yield return new WaitForSeconds(1.25f);
                }
                else
                {
                    yield return LookAt(target);
                    yield return Wait(.85f);
                }
                if (photos) yield return Shot("stage"+pass);
                if (pass==1)
                {
                    yield return Cross(door,()=>acts.CurrentId=="finale",0,0);
                    if (m_Failed) yield break;
                    yield return Until(()=>puzzle.State==PuzzleState.Playing && puzzle.FadeAlpha<=0,"foyer fade");
                    if (m_Failed) yield break;
                    if (photos) yield return Shot("front");
                }
            }
            bool angle=m_Input=="angle";
            float start = -1;
            bool HasArrived()
            {
                if (SceneManager.GetActiveScene().name==OperaSanctuaryProgress.Street) return true;
                if (start<0 && puzzle.State==PuzzleState.Completing) start=Time.realtimeSinceStartup;
                return false;
            }
            m_Phase="crossing";
            yield return Cross(door,HasArrived,angle ? -.48f : 0,angle ? 17 : 0);
            if (m_Failed) yield break;
            yield return null;
            m_Phase=null;
            m_Motor=FindAnyObjectByType<PlayerMotor>();
            m_Camera=m_Motor.GetComponentInChildren<PlayerCamera>();
            m_InputController=m_Motor.GetComponent<PlayerInputController>();
            float yaw=Vector3.SignedAngle(Vector3.back,m_Motor.transform.forward,Vector3.up);
            Debug.Log($"[Passage] route={m_Input} reduced={m_Reduced} sceneMs={(Time.realtimeSinceStartup-start)*1000:F1} yaw={yaw:F1} pitch={m_Camera.Pitch:F1}");
            if (start<0 || Mathf.Abs(yaw-(angle?17:0))>1 || Mathf.Abs(m_Camera.Pitch-10)>1)
            { yield return Fail("handoff orientation"); yield break; }
            Vector3 feet=m_Motor.FeetPosition;
            m_Held.Add(Key.W); QueueKeys();
            yield return Until(()=>Vector3.Distance(m_Motor.FeetPosition,feet)>.05f,"input after cut");
            m_Held.Clear(); QueueKeys();
            if (m_Failed) yield break;
            Debug.Log($"[Passage] inputMs={(Time.realtimeSinceStartup-start)*1000:F1}");
            yield return Wait(.75f);
            var arrival = FindAnyObjectByType<ParadoxStreetArrival>();
            if (!arrival.CurtainOpen)
            {
                if (photos) yield return Shot("curtain");
                m_Phase="curtain";
                m_Held.Add(Key.E); QueueKeys();
                yield return null;
                m_Held.Clear(); QueueKeys();
                yield return Until(() => arrival.CurtainOpen, "pull curtain");
                m_Phase=null;
                if (m_Failed) yield break;
            }
            if (photos) yield return Shot("street");
            var path=FindAnyObjectByType<ParadoxStreetArrival>().Route;
            m_Phase="street";
            for (int i=1;i<=5;++i)
            {
                yield return Walk(path.main[i],false,12);
                if (m_Failed) yield break;
                if (i==3)
                {
                    m_Phase=null;
                    if (photos) yield return Shot("arch");
                    m_Phase="court";
                }
            }
            yield return Wait(.7f);
            m_Phase=null;
            if (photos) yield return Shot("court");
            // Optional film tail only. Leave all timings and the original trailer route alone.
            if (trailer && Array.IndexOf(Environment.GetCommandLineArgs(), "-tourLookBack") >= 0)
            {
                yield return Walk(new Vector3(-18.88f, -4.5f, 8.24f), false, 10);
                if (m_Failed) yield break;
                Vector3 direction = path.main[2] + Vector3.up * 1.65f - m_Camera.transform.position;
                Vector3 level = Vector3.ProjectOnPlane(direction, m_Motor.Up);
                Quaternion from = m_Motor.transform.rotation;
                Quaternion to = Quaternion.LookRotation(level, m_Motor.Up);
                float pitch = -Mathf.Atan2(Vector3.Dot(direction, m_Motor.Up), level.magnitude) * Mathf.Rad2Deg;
                for (float elapsed = 0; elapsed < 3f; elapsed += Time.deltaTime)
                {
                    float t = Mathf.SmoothStep(0, 1, elapsed / 3f);
                    m_Motor.transform.rotation = Quaternion.Slerp(from, to, t);
                    m_Camera.SetPitch(t * pitch);
                    yield return null;
                }
                m_Motor.transform.rotation = to;
                m_Camera.SetPitch(pitch);
                yield return new WaitForSeconds(1.5f);
                if (photos) yield return Shot("return");
            }
        }
    }
}
