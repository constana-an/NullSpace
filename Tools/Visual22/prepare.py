"""Instrument a disposable playtest build only. No replacement Assets in the source project."""
from pathlib import Path
import sys

root=Path(sys.argv[1]).resolve()
assert root.name=='StudyProject' and root.parent.name in ('Visual22','Visual25') and not (root/'.git').exists()
src=root/'Assets/_Project/Scripts'
changes={}
def patch(name,anchor,replacement):
    p=src/(name+'.cs')
    s=changes.get(p) or p.read_text()
    if s.count(anchor)!=1:raise ValueError((p,anchor,s.count(anchor)))
    changes[p]=s.replace(anchor,replacement)
def after(name,anchor,add):
    patch(name,anchor,anchor+'\n'+add)

t='Puzzles/BuildTour'
after(t,'tour.m_Mode = args[i + 1];','''            Trace22.Active=args.Contains("-v22Trace");
            s_Tour22=tour;''')
after(t,'string m_Phase;', '''        static BuildTour s_Tour22;
        internal static void Frame22(string room)
        {
            if (s_Tour22) Trace22.Frame(room,s_Tour22.m_Motor,s_Tour22.m_Camera);
        }''')
after(t,'yield return run;', '            Trace22.Save(m_Out);')
changes[src/(t+'.cs')]+="""
namespace NullSpace
{
    internal static class Trace22
    {
        internal static readonly bool Study=Environment.GetCommandLineArgs().Contains("-v22Study");
        internal static readonly bool LateRelease=Environment.GetCommandLineArgs().Contains("-v22LateRelease");
        internal static bool Active;
        static readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        static readonly List<(int frame,double time,float ms,bool focused,Vector3 pos,float yaw,float pitch,string room)> frames=new(15000);
        static readonly List<(int frame,double time,string label,string detail)> marks=new(2048);
        internal static void Mark(string label,string detail="")
        {
            if (Active) marks.Add((Time.frameCount,clock.Elapsed.TotalMilliseconds,label,detail));
        }
        internal static void Frame(string room,PlayerMotor player,PlayerCamera camera)
        {
            frames.Add((Time.frameCount,clock.Elapsed.TotalMilliseconds,Time.unscaledDeltaTime*1000f,Application.isFocused,
                        player ? player.FeetPosition : Vector3.zero, player ? player.transform.eulerAngles.y : 0f,
                        camera ? camera.Pitch : 0f, room));
        }
        internal static void Save(string path)
        {
            if (!Active) return;
            Active=false;
            using var f=new StreamWriter(Path.Combine(path,"trace22.csv"));
            f.WriteLine("frame,t,ms,focus,x,y,z,yaw,pitch,room");
            foreach(var r in frames)
                f.WriteLine(FormattableString.Invariant($"{r.frame},{r.time:F4},{r.ms:F5},{r.focused},{r.pos.x:F4},{r.pos.y:F4},{r.pos.z:F4},{r.yaw:F3},{r.pitch:F3},{r.room}"));
            using var e=new StreamWriter(Path.Combine(path,"events22.csv"));
            e.WriteLine("frame,t,event,detail");
            foreach(var m in marks)
                e.WriteLine(FormattableString.Invariant($"{m.frame},{m.time:F4},{m.label},{m.detail?.Replace(',',' ')}"));
        }
    }
}
"""
after('Rendering/FrameTimeProbe','string segment = Segment();','            if (Trace22.Active) NullSpace.Puzzles.BuildTour.Frame22(segment);')
s='Puzzles/BuildTourShots'
patch(s,'["wait"] = (1, 1),','["pan22"] = (3, 3), ["start22"] = (0, 0), ["wait"] = (1, 1),')
after(s,'Debug.Log($"[Tour] step {step}");','                Trace22.Mark("step",step);')
patch(s,'case "feet":','''case "start22": Trace22.Mark("window"); break;
                case "pan22":
                {
                    Quaternion start=m_Motor.transform.rotation;
                    Quaternion end=Quaternion.AngleAxis(Num(w[1]),m_Motor.Up)*Quaternion.FromToRotation(Vector3.up,m_Motor.Up);
                    float pitch=m_Camera.Pitch;
                    double t=Time.realtimeSinceStartupAsDouble;
                    float seconds=Num(w[3]);
                    do
                    {
                        float f=Mathf.SmoothStep(0f,1f,(float)(Time.realtimeSinceStartupAsDouble-t)/seconds);
                        m_Motor.transform.rotation=Quaternion.Slerp(start,end,f);
                        m_Camera.SetPitch(Mathf.Lerp(pitch,-Num(w[2]),f));
                        yield return null;
                    } while (Time.realtimeSinceStartupAsDouble-t<seconds);
                    m_Motor.transform.rotation=end;
                    m_Camera.SetPitch(-Num(w[2]));
                    break;
                }
                case "feet":''')
patch(s,'if (done && door) { float on = Time.realtimeSinceStartup + 0.3f;', 'if (done && door) { float on = Time.realtimeSinceStartup + (Trace22.LateRelease ? .54f : .30f);')
after(s,'m_Held.Remove(Key.W); QueueKeys();','            Trace22.Mark("releaseW");')
after('Rooms/DoorTraversalController','TraversalCount++;','            Trace22.Mark("traverse",m_Target);')
after('Rooms/CutInteraction','m_HeldSocket = AimedCut;','                Trace22.Mark("hold",m_HeldSocket);')
after('Rooms/CutInteraction','string a = m_HeldSocket, b = Graph.Graph.CutPartnerOf(a);','            Trace22.Mark("threshold",a);')
after('Rooms/CutInteraction','public void CancelHold()\n        {','            if (m_HeldSocket != null) Trace22.Mark("holdEnd",m_HeldSocket);')
after('Rooms/CutInteraction','CutDone?.Invoke(a, b);','            Trace22.Mark("confirmed",a);')
after('Rooms/RoomGraphManager','foreach (Renderer r in view.CutEdge) if (r != null) r.enabled = true;', '''            Trace22.Mark("animationEnd",id);
            if (view.CutEdge.Length>0) Trace22.Mark("edgeEnabled",id);''')
# Keep just the two faces of the H/R fold at the player-room resolution. The normal
# dirty tests, capture poses, wanted set, lifetime, collision and updates stay in charge.
m='Rendering/MembraneThroughView'
after(m,'int SizeFor(string partnerSocket)\n        {','''            if (Trace22.Study && (partnerSocket=="Socket_H_f1" || partnerSocket=="Socket_R_f1")
                && gameObject.scene.name=="Level_C3_T3_TwoTickets") return cubeSize;''')
after(m,'m_JobSize = SizeFor(socketId);','            if (Trace22.Active) Trace22.Mark("beginJob",socketId+"-"+m_JobSize);')
after(m,'if (first) FilmGotView(done);','            Trace22.Mark("refresh",done);')
after(m,'int size = SizeFor(socketId);','            if (Trace22.Active) Trace22.Mark("captureBegin",socketId+"-"+size);')
after(m,'if (first) FilmGotView(socketId);','            Trace22.Mark("captureEnd",socketId);')
patch(m,'try { m_Capture.RenderToCubemap(target, faceMask); }','''try {
                Trace22.Mark("renderBegin",m_CaptureSocket);
                m_Capture.RenderToCubemap(target, faceMask);
                Trace22.Mark("renderEnd",m_CaptureSocket);
            }''')
# Only reflow the ground hatch prompt. Never move the progress ring or the warning.
u='UI/HUDController'
after(u,'Label m_Prompt, m_Hint, m_ToastText, m_Tutorial, m_StuckText;','        bool m_HatchLabel22;')
after(u,'UpdateTutorial(mode);','''            if (Trace22.Study && m_Prompt!=null)
            {
                bool ground = showCutPrompt && level!=null && level.LevelId=="Level_C3_C1_MeasureTwice"
                    && m_Cut!=null && m_Cut.Graph!=null && m_Cut.AimedCut!=null
                    && Vector3.Dot(m_Cut.Graph.FrameOf(m_Cut.AimedCut).Normal,Vector3.down)>.8f;
                if (ground!=m_HatchLabel22)
                {
                    m_HatchLabel22=ground;
                    if (ground)
                    {
                        m_Prompt.style.marginTop=-154f;
                        m_Prompt.style.backgroundColor=new Color(.105f,.125f,.21f,.95f);
                    }
                    else
                    {
                        m_Prompt.style.marginTop=StyleKeyword.Null;
                        m_Prompt.style.backgroundColor=StyleKeyword.Null;
                    }
                    Trace22.Mark(ground ? "hatchAbove" : "restorePrompt");
                }
            }''')
patch("Puzzles/AutoplaySession",'string directory = Application.persistentDataPath;','int index22 = Array.IndexOf(args,"-operaCandidateProfile");\n            string directory = index22>=0 && index22+1<args.Length ? args[index22+1] : Application.persistentDataPath;')
for p,data in changes.items():
    p.write_text(data)
    print(p.relative_to(root))
