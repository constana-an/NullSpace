using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static ATT.Route4;

namespace ATT {
public partial class ATTP4 {
    internal void Init7(bool test,string path){
        Init4();batch=test;review=false;folder=path;
        Restore4(Sample(1));
    }
    internal static ChapterSave Site7(int id){
        var v=Sample(7);var t=v.states[4];
        t.aimA=t.aimB=1;t.split=t.lockA=t.lockB=t.gateA=t.gateB=true;
        v.point="Aligned";v.pitch=16;
        if(id==9){v.point="Last";t.dry=t.street=true;v.feet=Coast(380.68f,-29.708f);v.pitch=2;}
        return v;
    }
    internal void Load7(int id=-1){
        replay=id>=0;
        if(id<0&&File.Exists(PathOf(false)))Load4();
        else Restore4(Site7(id));
        if(!batch)Pause4(false);
    }
    internal void Tick7(float delta){Sim(Vector2.zero,delta);}
    internal void Pause7(bool value)=>Pause4(value);
    internal void Turn7(float bearing,float elevation){
        yaw=Direction(Axis)+bearing;pitch=elevation;Pose();
    }
    internal bool Door7=>zone==7&&!w.completed&&Tower.dry&&Near(Coast(384,-30),3.8f);
    internal bool Gate7()=>Action4(Press.G);
    internal bool End7(){
        if(!Door7)return false;
        if(!Near(Coast(384,-30),2.6f)){
            Place(Coast(383,-29.86f),Direction(Axis),1);
            Sim(Vector2.zero,.27f);
        }
        if(!Action4())return false;
        if(!lastLight)Place(Meridian.Entry,90,5);
        Sim(Vector2.zero,.26f);
        return true;
    }
    internal void NoonShot7(){Restore4(Sample(1));Pose();}
    internal void StartDoor7(){Tip("W  进入咖啡馆");}
    internal void Walk7(float y,float pitch7,Vector2 d){pitch=pitch7;yaw=Direction(Axis)+y;Sim(d,1f/60);}
    internal bool Armed7=>Tower.Intersect&&!Tower.dry;
    internal bool Locked7=>flood.gameObject.activeSelf&&!space.streetFloor.gameObject.activeSelf;
    internal int Rescue7=>falls+space.Recoveries+ship.Recoveries;
    internal void Recover7(){Load4(true);Pause4(false);}
    internal void Rehearse7(bool stage){review=stage;}
}
public partial class Meridian {
    internal void Init7(bool test,string directory){
        automatic=test;chapter.Init7(test,directory);liquid=new MaterialPropertyBlock();
        remote=new GameObject("Noon | deep").AddComponent<Camera>();remote.enabled=false;
        remote.transform.SetParent(transform);BeginSound();BeginHud();flash=null;until=0;
    }
    internal void DoorHint7(bool open){
        if(!chapter.Paused5&&chapter.Hints5&&chapter.space.TideTime>=0)
            prompt.text=English?"Z  Hold for a closer view":"海面正在下降    Z  近看悬船";
        if(!chapter.Paused5&&chapter.Hints5&&chapter.Door7)
            prompt.text=English?(open?"W  Enter the cafe":"E  Open the door"):(open?"W  进入咖啡馆":"E  推开红门");
    }
    internal void Title7(){
        if(chapter.Paused5)menu.text+=English?"    8  Ebb    9  Door":"    8  退潮    9  红门";
    }
    internal void Quiet7(){wind.volume=0;flow.volume=0;spray.volume=0;}
}
public partial class Archipelago {
    internal void Setup7(bool test,string path){
        auto=test;west.Init7(test,path);
        glass=new MaterialPropertyBlock();
        reflection=new GameObject("Mirror | quay").AddComponent<Camera>();
        reflection.enabled=false;reflection.transform.SetParent(transform);
        quality=test?2:Mathf.Clamp(PlayerPrefs.GetInt("ATT6.Detail",2),0,2);
        C.Cost5(quality==0);StartSound6();ready=true;
    }
    internal int Detail7=>quality;
    internal void Stop7()=>OnDisable();
    internal void Step7()=>Update();
    internal void Draw7(float t){time6=t;Draw6();}
    internal void Audio7(){
        west.Sound6();RegionSound6();
        if(C.Story.completed){
            foreach(var a in beds)a.volume=0;
            west.Quiet7();
        }
        west.Gui6(Detail6());west.Title7();
    }
    internal void Cue7(Vector3 pos,int k,float gain)=>Cue6(pos,k,gain);
}
public partial class Afterlight:MonoBehaviour {
    public Archipelago coast;
    public Material water,dusk;
    public Renderer[] sea;
    public Renderer solar;
    public Transform left,right,noon,boat,glow;
    public Transform[] cables;
    ATTP4 C=>coast.west.chapter;
    ATTP3 S=>C.space;
    Camera Eye=>S.eye;
    Material originalSky;
    Material[][] surfaces;
    Camera reverse;
    RenderTexture noonRT,glassRT;
    Quaternion bearing;
    bool running,testing,late,previouslyDry,dropped,tight;
    float time,opened=-1;
    float Tide=>C.Story.states[4].dry?32:Mathf.Max(0,S.TideTime);
    float Height=>S.sea.position.y+.12f;
    bool Dusk=>!C.Story.completed&&(C.Story.states[4].dry||C.Story.seaTower||C.District==7);
    void Start(){
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-attP7");
        testing=Application.isBatchMode&&i>=0&&i+2<args.Length;
        string dir=testing?Path.GetFullPath(args[i+1]):Application.persistentDataPath;
        var path=Path.Combine(dir,testing?"ProofSave":"ATT_P7");
        coast.Setup7(testing,path);
        originalSky=solar.sharedMaterial;
        surfaces=Array.ConvertAll(sea,r=>r.sharedMaterials);
        bearing=Quaternion.LookRotation(Axis);
        reverse=new GameObject("Pools | reflected façades").AddComponent<Camera>();reverse.enabled=false;
        reverse.transform.SetParent(transform);
        Shader.SetGlobalFloat("_Cut7",-500);
        CaptureNoon();
        C.Load7();running=true;
        if(testing)StartCoroutine(Inspect(dir,args[i+2],path));
    }
    void CaptureNoon(){
        // Resolve the original noon scene once for the outside of the doorway.
        Shader.SetGlobalFloat("_NoonAdapt",0);
        C.NoonShot7();
        int w=C.lastLight?1280:1200;
        noonRT=new RenderTexture(w,w*4/5,24,RenderTextureFormat.ARGB32);
        noonRT.Create();
        Eye.transform.rotation=Quaternion.Euler(7,77,0);
        Eye.targetTexture=noonRT;Eye.aspect=1.25f;
        Eye.fieldOfView=63;
        coast.Draw7(1.7f);Eye.fieldOfView=63;Eye.Render();
        Eye.targetTexture=null;Eye.ResetAspect();
        Shader.SetGlobalTexture("_Noon7",noonRT);
    }
    void OnDisable(){
        if(!running)return;
        running=false;coast.Stop7();
        if(reverse)Destroy(reverse.gameObject);
        foreach(var r in new[]{noonRT,glassRT})if(r){r.Release();Destroy(r);}
    }
    void OnApplicationFocus(bool active){if(running&&!testing)C.Focus5(active);}
    void BeginDoor(){
        opened=0;C.StartDoor7();coast.Cue7(left.position,4,.53f);
    }
    void Update(){
        if(!running||testing)return;
        var k=Keyboard.current;var m=Mouse.current;
        if(k==null||m==null)return;
        if(k.f5Key.wasPressedThisFrame){opened=-1;C.Load7();return;}
        if(k.f6Key.wasPressedThisFrame)opened=-1;
        if(!C.Campaign12&&C.Paused5&&(k.digit8Key.wasPressedThisFrame||k.digit9Key.wasPressedThisFrame)){
            opened=-1;C.Load7(k.digit8Key.wasPressedThisFrame?8:9);return;
        }
        if(!C.Paused5&&C.Door7&&!k.escapeKey.wasPressedThisFrame){
            bool press=k.eKey.wasPressedThisFrame||m.leftButton.wasPressedThisFrame;
            if(opened<0&&press){BeginDoor();return;}
            if(opened>=0&&(press||k.wKey.isPressed)&&!k.f6Key.wasPressedThisFrame){
                if(opened>=1.34f&&C.End7())opened=-1;
                return;
            }
        }
        float before=S.TideTime;
        coast.Step7();
        if(before<0&&S.TideTime>=0)C.Turn7(C.lastLight?LastLight.Yaw:0,C.lastLight?LastLight.Pitch:16);
        if(!C.Door7)opened=-1;
    }
    void LateUpdate(){
        if(!running||testing)return;
        if(!C.Paused5){
            if(!C.Quiet5)time+=Time.deltaTime;
            if(opened>=0)opened+=Time.deltaTime;
            Paint();
        }
        coast.Audio7();coast.west.DoorHint7(opened>=0);
    }
    void Switch(bool value){
        if(late==value)return;
        late=value;solar.sharedMaterial=value?dusk:originalSky;
        for(int i=0;i<sea.Length;i++)
            sea[i].sharedMaterials=value?Array.ConvertAll(surfaces[i],m=>water):surfaces[i];
    }
    void Present(){
        var t=Tide;
        var y=Height;
        bool dry=C.Story.states[4].dry;
        float u=opened<0?0:Mathf.SmoothStep(0,1,opened/1.34f);
        left.rotation=bearing*Quaternion.Euler(0,109*u,0);
        right.rotation=bearing*Quaternion.Euler(0,-109*u,0);
        noon.gameObject.SetActive(opened>=0&&Dusk);
        if(C.lastLight)C.lastLight.Move(this,y,time,C.Quiet5);
        else LegacyBoat(t,y);
        if(Dusk){
            if(!tight&&t>=12&&!dry)coast.Cue7(Eye.transform.position+Axis,6,.62f);
            if(!dropped&&t>=21&&!dry)coast.Cue7(Eye.transform.position+Axis,4,.47f);
            if(!previouslyDry&&dry&&tight)coast.Cue7(Eye.transform.position+Axis,4,.43f);
            if(S.halo.gameObject.activeSelf)S.halo.localScale=Vector3.one*(1+Mathf.Min(t,1)*1.54f);
        }
        tight=t>=12;dropped=t>=21;previouslyDry=dry;
        Shader.SetGlobalFloat("_Water7",y);Shader.SetGlobalFloat("_Ebb7",t/32);
        Shader.SetGlobalFloat("_Cut7",-500);
    }
    void LegacyBoat(float t,float y){
        float bottom=Mathf.Max(-19.67f,y+.03f);
        boat.position=Coast(117.54f,bottom,-5.32f);
        float slack=Mathf.Clamp01((12-t)/12f);
        for(int i=0;i<2;i++){
            int side=i*2-1;
            var start=Coast(117.54f+side*3,-14.98f,-6.03f);
            var end=Coast(117.54f+side*2.3f,bottom+.085f,-5.38f);
            var v=end-start;
            var line=cables[i];line.SetPositionAndRotation(start,Quaternion.LookRotation(v));
            line.localScale=P(3.73f,3.73f,v.magnitude);
            line.gameObject.SetActive(slack<.36f);
        }
    }
    void Reflections(){
        int width=coast.Detail7==2?1024:coast.Detail7==1?768:480;
        if(!glassRT||glassRT.width!=width){
            if(glassRT){glassRT.Release();Destroy(glassRT);}
            glassRT=new RenderTexture(width,width*9/16,24,RenderTextureFormat.ARGB32);glassRT.Create();
        }
        var plane=Mathf.Max(-29,Height);
        var matrix=Matrix4x4.identity;matrix.m11=-1;matrix.m13=2*plane;
        reverse.CopyFrom(Eye);reverse.enabled=false;reverse.targetTexture=glassRT;
        reverse.aspect=Eye.aspect;reverse.cullingMask=1<<18;
        reverse.clearFlags=CameraClearFlags.SolidColor;reverse.backgroundColor=Color.clear;
        reverse.transform.position=matrix.MultiplyPoint(Eye.transform.position);
        reverse.worldToCameraMatrix=Eye.worldToCameraMatrix*matrix;
        reverse.projectionMatrix=Eye.projectionMatrix;
        Shader.SetGlobalFloat("_Cut7",plane+.023f);
        try{reverse.Render();}finally{Shader.SetGlobalFloat("_Cut7",-500);}
        Shader.SetGlobalTexture("_Glass7",glassRT);
    }
    bool lens;
    void Paint(){
        Switch(Dusk);
        coast.Draw7(time);
        Present();
        if(late){
            float d=Vector3.Distance(Eye.transform.position,Landing);
            float wide=Mathf.SmoothStep(31,65,Mathf.Clamp01((d-2.5f)/6));
            Eye.fieldOfView=C.Story.seaTower?62:wide;
            if(d<2.48f&&(lens||!testing&&Keyboard.current!=null&&Keyboard.current.zKey.isPressed)){
                Eye.transform.position=Coast(79,.25f,1.23f);
                Eye.fieldOfView=43;
            }
            Shader.SetGlobalFloat("_Day6",Mathf.Lerp(.23f,.052f,Tide/32));
            Reflections();
        }else if(testing)Eye.fieldOfView=57;
    }
}
}
