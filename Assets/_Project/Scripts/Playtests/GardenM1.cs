using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using NullSpace.Player;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1 : MonoBehaviour
    {
        [Serializable] public class Data { public Piece[] geometry; public Block[] boxes; public Route[] paths; }
        [Serializable] public class Piece { public string group,name,tone,atlas; public float[] center; }
        [Serializable] public class Block { public string group,name; public float[] center,size; }
        [Serializable] public class Route { public string id; public int scene; public Vector3[] points; }
        [Serializable] public class Frames { public Shot[] shots; }
        [Serializable] public class Shot { public string name; public Vector3 eye; public float yaw,pitch; public int scene; }
        public TextAsset layout,frames;
        public GameObject[] groups;
        public PlayerMotor motor;
        public Camera cam;
        public UIDocument hud;
        public Light sun;
        Dictionary<string,GameObject> parts;
        Shot[] shots;
        Label hint;
        int checkpoint,zone=1;
        float slide,slideGoal,angle,angleGoal;
        bool joined,summit;
        public string reviewVersion="M1";
        int[] stops={0,2,6,3,7,8,14,15,16};
        readonly Vector3 station=new(-1.77f,1.65f,-14.6f), pivot=new(21.2f,5.1f,12);
        Color daylight,sky,ambient;

        bool Detailed=>reviewVersion=="M9";
        bool Refined=>Detailed || reviewVersion=="M8";
        bool Polished=>Refined || reviewVersion=="M7";
        bool Integrated=>reviewVersion=="M6" || Polished;
        bool Finale=>reviewVersion=="M5" || Integrated;
        bool HiddenGardens=>reviewVersion=="M4" || Finale;
        bool HasPerimeter=>reviewVersion=="M3" || HiddenGardens;
        void Start()
        {
            shots=JsonUtility.FromJson<Frames>(frames.text).shots;
            if(reviewVersion=="M2" || HasPerimeter)
            {
                string[] names=HiddenGardens
                    ?new[]{"glimpse","landing","paper","veranda","inset","ridge","notch","karst","lookback","index"}
                    :HasPerimeter
                    ?new[]{"arrival","fret","borrow","grove","passage","turn","teahouse","bench","walkway","willow"}
                    :new[]{"court","arch","loft","screen"};
                if(Finale)names=new[]{"study","writing","mini","pine","lock","crossing","terrace","approach","base","inside"}.Concat(names).ToArray();
                stops=stops.Concat(names.Select(id=>Array.FindIndex(shots,v=>v.name==id))).ToArray();
                if(stops.Any(i=>i<0))throw new InvalidOperationException("Missing garden review shot");
            }
            parts=groups.ToDictionary(g=>g.name);
            daylight=sun.color;sky=cam.backgroundColor;ambient=RenderSettings.ambientSkyColor;
            hint=new Label();
            hint.style.position=Position.Absolute;hint.style.left=22;hint.style.bottom=20;
            hint.style.backgroundColor=new Color(.04f,.08f,.1f,.81f);
            hint.style.color=new Color(1,.95f,.80f);hint.style.fontSize=17;
            hint.style.paddingLeft=hint.style.paddingRight=16;
            hint.style.paddingBottom=hint.style.paddingTop=9;
            hud.rootVisualElement.Add(hint);
            if(HiddenGardens)PreparePool();
            if(Integrated)InstallLightmaps();
            if(Refined)PrepareBorrow();
            Go(Integrated?8:HasPerimeter?9:0);
            string[] argv=Environment.GetCommandLineArgs();
            int n=Array.IndexOf(argv,"-gardenProbe");
            if(n>=0 && Integrated && argv.Contains("-perf"))StartCoroutine(Perf(argv[n+1]));
            else if(n>=0)StartCoroutine(Probe(argv[n+1],argv.Contains("-clips")));
        }

        void Refresh()
        {
            bool main=zone<=3;
            foreach(var g in groups)g.SetActive(g.name switch{
                "PineGarden"=>main&&summit,"Crags"=>zone==4,"Lanterns"=>zone==5,"Far"=>main&&!summit,"Peak"=>main&&summit,"Summit"=>main&&summit,"Joined"=>main&&joined,"Broken"=>main&&!joined,
                "Moon"=>zone==5,"Glow"=>zone==5,"Stone"=>zone==4,"Night"=>zone==5,"Outer" or "Foregate"=>zone==6,_=>main
            });
            bool night=zone==5;
            sun.color=night?new Color(.34f,.53f,.99f):daylight;
            RenderSettings.fogColor=cam.backgroundColor=night?new Color(.09f,.16f,.29f):sky;
            RenderSettings.ambientSkyColor=night?new Color(.13f,.22f,.4f):ambient;
            if(HiddenGardens)LightWorld();
            Pose();
        }

        void Pose()
        {
            parts["Slider"].transform.position=Vector3.right*slide;
            var rot=Quaternion.AngleAxis(-angle,Vector3.forward);
            parts["Ring"].transform.SetPositionAndRotation(pivot-rot*pivot,rot);
            Physics.SyncTransforms();
        }

        void Go(int i)
        {
            checkpoint=i;
            var v=shots[stops[i]];
            zone=v.scene;
            if(Finale)summit=zone==3;
            if(HasPerimeter && zone==2 && (!Integrated || i<19))joined=true;
            Refresh();
            motor.Teleport(v.eye-1.63f*Vector3.up,Quaternion.Euler(0,v.yaw,0));
            motor.GetComponentInChildren<PlayerCamera>().SetPitch(-v.pitch);
            lastFeet=motor.FeetPosition;
        }

        Vector3 lastFeet;
        bool CrossGate()
        {
            Vector3 p=motor.FeetPosition;
            bool enter=zone==6 && lastFeet.z< -48 && p.z>=-48 && Mathf.Abs(p.x)<1.3f;
            bool leave=zone<=3 && lastFeet.z> -16 && p.z<=-16 && Mathf.Abs(p.x+21)<1.3f;
            lastFeet=p;
            if(!enter && !leave)return false;
            zone=enter?1:6;checkpoint=enter?0:HiddenGardens?8:9;Refresh();
            var delta=new Vector3(-21,0,32)*(enter?1:-1);
            motor.Place(motor.transform.position+delta,motor.transform.rotation,motor.Velocity);
            lastFeet=motor.FeetPosition;
            return true;
        }

        bool Aligned(Vector3 eye,Vector3 look)
        {
            Vector3 a=new Vector3(-1.32f,1.704f,-11)-eye,b=new Vector3(-.52f,1.8f,-4.6f)-eye;
            return Vector3.Distance(eye,station)<1 && Vector3.Angle(a,b)<1.7f && Vector3.Angle(a,look)<12;
        }

        string Act(Vector3 eye,Vector3 look,bool press)
        {
            if(HiddenGardens){
                var link=WorldLink(eye,look,press);
                if(link!=null)return link;
                if(zone==6 && Finale)return "Perimeter    /    Walk through the gate    F1   Study";
                if(zone==6)return "Perimeter    /    Walk through the gate    F1   Lake";
            }
            if(HasPerimeter && zone==6)return "Garden   /   M3     Walk through the gate     F1–F10   Views     H   Hide     Q   Quit";
            if(zone>3)return zone==4?"07    Stone valley":zone==5?"08    Night landing":"09    Perimeter";
            if(Vector3.Distance(eye,new Vector3(-19.91f+slide,1.12f,-4.17f))<2.56f)
            {
                if(press){
                    if(Mathf.Abs(slideGoal-slide)>.005f)slideGoal=slide;
                    else slideGoal=slide>=1.59f?0:1.6f;
                }
                return "E    Slide / stop     "+slide.ToString("0.00")+" m";
            }
            if(Vector3.Distance(eye,station)<3.9f && !joined)
            {
                if(Aligned(eye,look)){
                    if(press){joined=true;Refresh();}
                    return "E    Join the bridge";
                }
                return "Stand on the brass plate and line up the two red marks";
            }
            if(Vector3.Distance(eye,pivot)<3.15f)
            {
                if(press && angle==angleGoal)angleGoal+=90;
                return "E    Turn moon gate     "+Mathf.RoundToInt(angle%360)+"°";
            }
            if(Finale){
                if(eye.z>17 && eye.y>8.5f && eye.x>18){
                    UpdateVista(eye,press);
                    return reviewVersion+"    /    "+(summit?"Summit":"Walk to the window")+"     K   Save     L   Load     F1–F10   Views     H   Hide";
                }
                return reviewVersion+"    /    6   Study     F1–F10   Views     H   Hide     Q   Quit";
            }
            if(!summit && Vector3.Distance(eye,new Vector3(23.4f,9.65f,22))<2.65f)
            {
                if(press || (eye.z>21.83f && Mathf.Abs(eye.x-23.4f)<1)){summit=true;Refresh();}
                return "E    Bring the tower closer";
            }
            return "C8    /    "+reviewVersion+(reviewVersion=="M2"?"    F1–F4   Details":HasPerimeter?"    F1–F10   Views":"")+"      WASD   Move      1–9   Views      R   Return      H   Hide      Q   Quit";
        }

        void Update()
        {
            var k=Keyboard.current;
            if(k==null || (Integrated && probeOnly))return;
            if(k.qKey.wasPressedThisFrame)Application.Quit();
            if(NullSpace.Core.GamePause.IsPaused){hint.text="Paused    /    Esc    Resume";return;}
            if(k.hKey.wasPressedThisFrame)hint.visible=!hint.visible;
            for(int i=0;i<9;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)Go(i);
            for(int i=9;i<(Finale?19:stops.Length);i++)if(k[(Key)((int)Key.F1+i-9)].wasPressedThisFrame)Go(i);
            if(k.rKey.wasPressedThisFrame || motor.FeetPosition.y<-.68f || (zone<=3 && motor.FeetPosition.z>22.45f && motor.FeetPosition.x>21.5f && motor.FeetPosition.y>1 && motor.FeetPosition.y<7.55f))Go(checkpoint);
            if(k.backspaceKey.wasPressedThisFrame){
                joined=summit=false;slide=slideGoal=angle=angleGoal=0;Go(checkpoint);
            }
            if(Finale){
                if(k.kKey.wasPressedThisFrame){if(Integrated)SaveGarden(gardenFile);else SaveSill(savePath);}
                if(k.lKey.wasPressedThisFrame){if(Integrated)LoadGarden(gardenFile);else LoadSill(savePath);}
            }
            if(HasPerimeter)CrossGate();
            hint.text=Act(cam.transform.position,cam.transform.forward,k.eKey.wasPressedThisFrame);
            if(Integrated && zone>3)hint.text+="     K   Save     L   Load";
            if(Finale && Time.unscaledTime<noticeUntil)hint.text=notice;
            if(slide!=slideGoal || angle!=angleGoal){
                float next=Mathf.MoveTowards(slide,slideGoal,Time.deltaTime*1.2f);
                var p=motor.FeetPosition;
                if(Mathf.Abs(p.z+4)<.45f && Mathf.Abs(p.x+21-next)<1.56f && zone<=3)slideGoal=slide;
                else slide=next;
                angle=Mathf.MoveTowards(angle,angleGoal,Time.deltaTime*110);Pose();
            }
        }
    }
}
