"""Patch only the disposable joint player. The camera path, level geometry and final pose stay intact."""
from pathlib import Path
import sys
root=Path(sys.argv[1]).resolve()
assert root==Path(__file__).resolve().parents[2]/'Builds/Visual25/StudyProject'
assert not (root/'.git').exists() and not (root/'Temp/UnityLockfile').exists()
assets=root/'Assets/_Project'
out={}
def patch(f,a,b,n=1):
    p=assets/f
    assert p.resolve().is_relative_to(assets) and not p.is_symlink()
    s=out[p] if p in out else p.read_text()
    assert s.count(a)==n,(f,a,s.count(a))
    out[p]=s.replace(a,b)

# A temporary cutaway in just the compiled exit shell. Keep colour, depth and ink in sync.
f='Art/Shaders/SHD_Comic_Compiled.shader'
patch(f,'        _LightMask (','        [HideInInspector] _V25Opening ("Exit cutaway", Float) = 0\n        _LightMask (')
patch(f,'            half _ReceiveWorldShadows;', '            half _ReceiveWorldShadows;\n            float _V25Opening;')
patch(f,'        TEXTURE2D(_LightMask);','''        void Cutaway25(float3 p)
        {
            #if defined(_EXIT_PAPER25)
            // Open diagonally across the top. Below the lamp preserve all of the walls.
            float2 delta = abs(p.xz - float2(36,10));
            float gap = max(max(delta.x,delta.y), (delta.x + delta.y) * .72);
            clip(max(7.27 - p.y, gap - _V25Opening));
            #endif
        }
        TEXTURE2D(_LightMask);''')
patch(f,'            #pragma multi_compile_instancing','            #pragma multi_compile_instancing\n            #pragma multi_compile_local _ _EXIT_PAPER25',3)
patch(f,'                half lit = 1.0;', '                Cutaway25(input.positionWS);\n                half lit = 1.0;')
patch(f,'float4 DepthVert(Attributes input) : SV_POSITION','''struct Depth25 { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            Depth25 DepthVert(Attributes input)''')
patch(f,'return TransformObjectToHClip(input.positionOS.xyz);','''Depth25 o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.pos = TransformObjectToHClip(input.positionOS.xyz);
                return o;''')
patch(f,'half DepthFrag() : SV_Target { return 0; }','half DepthFrag(Depth25 i) : SV_Target { Cutaway25(i.world); return 0; }')
patch(f,'nointerpolation float id : TEXCOORD1;', 'nointerpolation float id : TEXCOORD1;\n                float3 world : TEXCOORD2;')
patch(f,'o.id = input.uv1.x;', 'o.world = TransformObjectToWorld(input.positionOS.xyz);\n                o.id = input.uv1.x;')
patch(f,'return half4(NormalizeNormalPerPixel(input.normalWS), input.id);','Cutaway25(input.world);\n                return half4(NormalizeNormalPerPixel(input.normalWS), input.id);')
k='Scripts/Puzzles/ChapterOutroDirector.cs'
a='        Vector3 m_Start, m_Feet, m_Focus, m_Heading;'
patch(k,a,a+'''
        Renderer exitShell25;
        Material paper25, stock25;
        void StartPaper25()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Level_C3_F3_Origami"
                || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-v25Paper")<0) return;
            foreach (var room in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                if (room.RoomId!="Room_Z" || (room.transform.position-new Vector3(36,4,10)).sqrMagnitude>.01f) continue;
                var roof=room.transform.Find("Geometry/ComicShell");
                if (roof==null) break;
                foreach (Renderer r in roof.GetComponentsInChildren<Renderer>())
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_V25Opening")) continue;
                    exitShell25=r;
                    stock25=r.sharedMaterial;
                    paper25=new Material(stock25);
                    paper25.EnableKeyword("_EXIT_PAPER25");
                    r.sharedMaterial=paper25;
                    Debug.Log("[V25Paper] open "+r.name);
                    return;
                }
            }
            Debug.LogWarning("[V25Paper] missing exit shell");
        }
        void StopPaper25()
        {
            if (paper25==null) return;
            if (exitShell25 && exitShell25.sharedMaterial==paper25) exitShell25.sharedMaterial=stock25;
            Destroy(paper25);
            paper25=null;
            Debug.Log("[V25Paper] restored");
        }
''')
patch(k,'            m_Feet = player.FeetPosition;', '            m_Feet = player.FeetPosition;\n            StartPaper25();')
patch(k,'            IsPlaying = false;', '            IsPlaying = false;\n            StopPaper25();')
patch(k,'            Pose pose = PoseAt(m_Start,','''            if (paper25)
            {
                float open = Mathf.SmoothStep(0f, 1f, (Seconds-.55f)/.56f);
                float close = Mathf.SmoothStep(0f, 1f, (Seconds-2.42f)/.96f);
                paper25.SetFloat("_V25Opening",5f*open*(1f-close));
                if (Seconds>=3.4f) StopPaper25();
            }
            Pose pose = PoseAt(m_Start,''')
# V19's measured street route starts before door 113's transition, not on arrival.
s='Scripts/Puzzles/BuildTourShots.cs'
patch(s,'foreach (string step in file.steps)','''yield return Route25(file);
        }

        IEnumerator Route25(ShotsFile file)
        {
            foreach (string step in file.steps)''')
k='Scripts/Puzzles/BuildTourOpera.cs'
a='m_Camera.SetPitch(id == door ? 10f : 0f);'
patch(k,a,a+'''
                if (Trace22.Active && id==door && light.Destination==OperaDoorLight.Landing.Street)
                    Trace22.Mark("window");''')
a='var path=FindAnyObjectByType<ParadoxStreetArrival>().Route;'
patch(k,a,'''if (Trace22.Active && m_ShotsPath!=null)
            {
                var steps=JsonUtility.FromJson<ShotsFile>(System.IO.File.ReadAllText(m_ShotsPath));
                if (ValidateSteps(steps.steps)!=null) { yield return Fail("invalid street"); yield break; }
                yield return Route25(steps);
                yield break;
            }
            '''+a)
k='Scripts/Player/PlayerInputController.cs'
a='        InputActionAsset m_Runtime;'
patch(k,a,a+'''
        internal string TestBinding25() => InputBindings.TryRebind(m_Runtime, "Interact", "<Keyboard>/pageDown", out _).ToString();
''')
patch(s,'["wait"] = (1, 1),','["bind25"] = (0,0), ["screen25"] = (3,3), ["check25"] = (0,0), ["wait"] = (1, 1),')
patch(s,'case "wait": yield return Wait(Num(w[1])); break;', '''case "bind25":
                    Debug.Log("[V25] bind="+m_InputController.TestBinding25()+" key="+m_InputController.InteractLabel);
                    break;
                case "screen25":
                    Screen.SetResolution((int)Num(w[1]),(int)Num(w[2]),w[3]=="full" ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
                    yield return Wait(1.5f);
                    break;
                case "check25":
                    Debug.Log($"[V25] paused={Core.GamePause.IsPaused} screen={Screen.width}x{Screen.height} mode={Screen.fullScreenMode} key={m_InputController.InteractLabel}");
                    break;
                case "wait": yield return Wait(Num(w[1])); break;''')
k='Scripts/Core/DisplaySettings.cs'
a='if (HasArg("-tour") && HasArg("-tourPerformance")) s_Detail = DetailMode.Performance;'
patch(k,a,a+'''
            if (HasArg("-v25Default")) s_Detail = DetailMode.Default;
            if (HasArg("-v25Performance")) s_Detail = DetailMode.Performance;''')
k='Scripts/Rendering/ScaleProbe25.cs'
assert not (assets/k).exists()
out[assets/k]=(Path(__file__).parent/'ScaleProbe25.cs.txt').read_text()
for p,text in out.items():
    p.write_text(text)
    print(p.relative_to(root))
