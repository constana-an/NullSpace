"""Add the V20 walkthrough to the disposable study player only."""
from pathlib import Path
import sys

root = Path(sys.argv[1]).resolve()
if root != Path(__file__).resolve().parents[2]/'Builds/Visual20/StudyProject':
    raise ValueError(root)
if (root/'.git').exists() or (root/'Temp/UnityLockfile').exists():
    raise ValueError('Need a closed study project')
p = root/'Assets/_Project/Scripts/Puzzles/BuildTourOpera.cs'
s = p.read_text()


def before(needle, extra):
    global s
    if s.count(needle) != 1:
        raise ValueError(needle)
    s = s.replace(needle, extra + '\n' + needle)


before('            int act = acts.Layout.acts.FindIndex', '''            bool review = photos && Array.IndexOf(Environment.GetCommandLineArgs(), "-v20Review") >= 0;
            bool resume = review && Array.IndexOf(Environment.GetCommandLineArgs(), "-v20Resume") >= 0;
            bool rapid = review && Array.IndexOf(Environment.GetCommandLineArgs(), "-v20Repeat") >= 0;

            IEnumerator ContinueAt(string scene)
            {
                LevelFlow.LoadMainMenu();
                yield return Until(() => FindAnyObjectByType<NullSpace.UI.MainMenuView>() != null, "return to menu");
                if (m_Failed) yield break;
                yield return Wait(.5f);
                GameProgress.Reload();
                var menu = FindAnyObjectByType<NullSpace.UI.MainMenuView>();
                if (!menu.ContinueAvailable) { yield return Fail("continue disabled"); yield break; }
                menu.ChooseContinue();
                yield return Until(() => SceneManager.GetActiveScene().name == scene, "continue target");
                if (m_Failed) yield break;
                yield return Wait(1.2f);
                m_Motor = FindAnyObjectByType<PlayerMotor>();
                m_Camera = m_Motor.GetComponentInChildren<PlayerCamera>();
                m_InputController = m_Motor.GetComponent<PlayerInputController>();
                Debug.Log($"[V20Continue] scene={scene} feet={m_Motor.FeetPosition}");
            }

            if (review && Array.IndexOf(Environment.GetCommandLineArgs(), "-v20Boxes") >= 0)
            {
                int first = acts.Layout.acts.FindIndex(a => a.id == "act1");
                if (first < 0 || !puzzle.RequestActSwitch(first,acts.Layout.acts[first].startVia))
                { yield return Fail("box act"); yield break; }
                yield return Until(() => acts.CurrentId=="act1" && puzzle.State==PuzzleState.Playing && puzzle.FadeAlpha<=0,"box reset");
                if (m_Failed) yield break;
                m_Motor.Teleport(new Vector3(-12.6f,3.24f,16.6f),Quaternion.identity);
                m_Camera.SetPitch(0);
                yield return Wait(.6f);
                yield return Shot("hall");
                foreach (var z in new float[]{20.5f,24f,25.72f,18.2f})
                {
                    yield return Walk(new Vector3(-12.6f,3.2f,z),false,8);
                    if (m_Failed) yield break;
                    float heading = z==20.5f ? 43 : z==24 ? 90 : z>25 ? 152 : 180;
                    m_Motor.transform.rotation=Quaternion.Euler(0,heading,0);
                    m_Camera.SetPitch(z==24 ? -15 : -6);
                    yield return Wait(.55f);
                    yield return Shot(z==20.5f ? "forward" : z==24 ? "plaque" : z>25 ? "back" : "home");
                    if (z==24)
                    {
                        m_Camera.SetPitch(0);
                        yield return Wait(.4f);
                        yield return Shot("threshold");
                    }
                }
                Probe("boxes");
                yield break;
            }
''')
before('                yield return Until(()=>!desk.Busy', '''                if (rapid)
                {
                    var repeat=desk.Go("Go_Desk");
                    Debug.Log($"[V20Repeat] pass={pass} second={repeat} busy={desk.Busy}");
                    if (repeat!=CueGoRejection.Busy && repeat!=CueGoRejection.NoChange)
                    { yield return Fail("repeat GO changed the stage"); yield break; }
                }''')
before('                m_Motor.Teleport(new Vector3(0,.87f,50.72f)', '''                if (review)
                {
                    var frame = graph.FrameOf(door);
                    m_Motor.Teleport(new Vector3(3.05f,.87f,50.72f),Quaternion.identity);
                    yield return LookAt(frame.Center + Vector3.up*.78f);
                    yield return Wait(.6f);
                    yield return Shot("angle"+pass);
                    m_Motor.Teleport(new Vector3(.82f,.87f,54.32f),Quaternion.identity);
                    yield return LookAt(frame.Center);
                    yield return Wait(.7f);
                    yield return Shot("jamb"+pass);
                    var cart = graph.transform.Find("Street cart").GetComponent<AudioSource>();
                    var spill = light.transform.Find("Light at 113").GetComponent<MeshRenderer>();
                    var dust = light.transform.Find("Dust in the rake").GetComponent<MeshRenderer>();
                    var partner = graph.Graph.PartnerOf(door);
                    Debug.Log($"[V20Door] pass={pass} partner={partner} light={light.Destination} spill={spill.enabled} dust={dust.enabled} sound={cart.isPlaying} volume={cart.volume:F4}");
                    if (partner!=(pass==1 ? "Socket_FOY_Main" : "Socket_STREET_S") ||
                        !graph.IsTraversable(door) || !spill.enabled || dust.enabled==m_Reduced ||
                        (cart.isPlaying && cart.volume>0f)!=(pass==2))
                    { yield return Fail("door cues disagree"); yield break; }
                }''')
before('                    if (photos) yield return Shot("front");','''                    if (resume)
                    {
                        yield return ContinueAt(OperaSanctuaryProgress.Opera);
                        if (m_Failed) yield break;
                        puzzle=FindAnyObjectByType<PuzzleDirector>();
                        acts=ActDirector.Active;
                        graph=puzzle.Graph;
                        carry=CarrySystem.Find();
                        desk=CueSystem.Find();
                        light=FindAnyObjectByType<OperaDoorLight>();
                        if (acts.CurrentId!="finale" || graph.Graph.PartnerOf(door)!="Socket_FOY_Main" ||
                            light.Destination!=OperaDoorLight.Landing.Foyer || carry.ItemIn("CueSlot_2")!="Page_Door")
                        { yield return Fail("foyer restore"); yield break; }
                    }''')
before('                yield return Walk(path.main[i],false,12);','''                if (review && i==1)
                {
                    yield return Walk(new Vector3(3.3f,0,22.3f),false,8);
                    if (m_Failed) yield break;
                    m_Motor.transform.rotation=Quaternion.Euler(0,234,0);
                    m_Camera.SetPitch(-2f);
                    yield return Wait(.65f);
                    yield return Shot("ticket");
                    m_Motor.transform.rotation=Quaternion.Euler(0,0,0);
                    m_Camera.SetPitch(-9f);
                    yield return Wait(.5f);
                    yield return Shot("marquee");
                }''')
before('            // Optional film tail only.', '''            if (resume)
            {
                yield return Until(()=>OperaSanctuaryProgress.Load()?.landing=="Watercourt floor","no court save");
                if (m_Failed) yield break;
                yield return ContinueAt(OperaSanctuaryProgress.Street);
                if (m_Failed) yield break;
                var err = Vector3.Distance(m_Motor.FeetPosition,path.main[5]);
                int meshes = FindObjectsByType<SanctuaryStudy>(FindObjectsSortMode.None).Length;
                Debug.Log($"[V20Restore] error={err:F3} districts={meshes} grounded={m_Motor.IsGrounded}");
                if (err>.65f || meshes!=1 || !m_Motor.IsGrounded) { yield return Fail("watercourt restore"); yield break; }
                yield return Shot("restore");
                yield return Walk(path.main[6],false,10);
                if (m_Failed) yield break;
                yield return LookAt(path.main[3]+Vector3.up*1.6f);
                yield return Wait(.5f);
                yield return Shot("afterContinue");
            }''')
p.write_text(s)
