using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static ATT.Route4;

namespace ATT {
public partial class ATTP4 {
    internal void DetailTip6(string msg){if(!paused)Tip(msg);}
    internal int District=>zone;
    internal ChapterSave Story=>w;
    internal void Open6(bool auto){
        Init4();folder=Path.Combine(Application.persistentDataPath,"ATT_P6");
        review=batch=auto;
        Continue6();
        if(!auto)Pause4(false);
    }
    internal void Continue6(){
        replay=false;
        if(!review&&File.Exists(PathOf(false)))Load4();else Restore4(Sample(2));
    }
    internal static ChapterSave Sample(int stage){
        var v=new ChapterSave{open=stage>=2};
        if(stage==0)return v;
        v.yaw=0;v.pitch=7;v.point="Review"+stage;
        if(stage==1){v.feet=Meridian.Entry;v.yaw=90;v.pitch=5;return v;}
        v.dock=new LockSave{place="helm",level=2,free=true,rail=true,ladder=true,side=true,z=stage==2?8:LockState.End};
        v.feet=Balcony+P(0,.3f,10);v.landed=stage>=3;
        if(stage<=2)return v;
        v.feet=Pool+P(0,0,-2.73f);
        if(stage==3)return v;
        var b=v.states[0];b.filled=b.tied=b.lifted=b.box=true;
        v.feet=Port+P(-2.45f,0,-6.1f);v.yaw=18;v.pitch=-16;
        if(stage==4)return v;
        b=v.states[1];b.turns=2;b.raised=b.launched=b.port=true;
        v.feet=Bay+P(0,0,-3.7f);v.yaw=0;v.pitch=8;
        if(stage==5)return v;
        b=v.states[2];b.tide=1;b.ring=0;b.left=b.right=b.bridge=b.crossed=true;
        v.feet=Canal;
        if(stage==6)return v;
        b=v.states[3];b.tabs=7;b.next=3;b.towerRoute=true;
        v.feet=Landing;v.yaw=Direction(Axis);v.pitch=12;
        return v;
    }
    internal void Preview6(int n){
        replay=true;Restore4(Sample(n));Pause4(false);
    }
    internal void Frame6(){
        var k=Keyboard.current;
        if(k!=null&&k.f5Key.wasPressedThisFrame){Continue6();Pause4(false);return;}
        if(!Campaign12&&k!=null&&paused){
            for(int i=0;i<=7;i++)if(k[(Key)((int)Key.Digit1+(i==0?9:i-1))].wasPressedThisFrame){Preview6(i);return;}
        }
        Update();
    }
    internal void Test6(ChapterSave s){Restore4(s);}
    internal IEnumerable<int> Visit6()=>Journey(true);
    internal string Segment6=>section;
    internal string[] Actions6()=>actions.ToArray();
    internal string[] Times6()=>timings.ToArray();
}
public partial class ATTP3 {
    internal float Ripple=>still;
    internal void HideMirrorPass(){lowCost=true;}
}
public partial class Meridian {
    internal void Setup6(bool test){
        automatic=test;chapter.Open6(test);
        liquid=new MaterialPropertyBlock();
        remote=new GameObject("J01 | sea view").AddComponent<Camera>();remote.enabled=false;remote.transform.SetParent(transform);
        BeginSound();BeginHud();
        flash=null;until=0;
    }
    internal void Frame6(){chapter.Frame6();Controls5();}
    internal void Paint6(float time){elapsed=time;Render5();}
    internal void Sound6(){Play5();}
    internal void Gui6(string text){
        DrawHud();
        if(chapter.Paused5)menu.text=Menu5().Replace(Tr(chapter.Simple5?"low":"high"),text)+"\n"+
            (English?"0-7  Preview   /   F5  Return":"0-7  预览     F5  返回");
    }
    internal void Close6(){OnDisable();}
}
public partial class Archipelago:MonoBehaviour {
    public Meridian west;
    public TextAsset survey;
    public Transform ropeL,ropeR;
    public Transform[] schools;
    public Material mirror,sky;
    public GameObject[] models;
    ATTP4 C=>west.chapter;
    ATTP3 Sea=>C.space;
    Camera Eye=>Sea.eye;
    Camera reflection;
    RenderTexture film;
    MaterialPropertyBlock glass;
    bool auto,ready;
    float time6;
    int quality=2;
    void Start(){
        var args=Environment.GetCommandLineArgs();
        int k=Array.IndexOf(args,"-attP6");
        auto=Application.isBatchMode&&k>=0&&k+1<args.Length;
        west.Setup6(auto);
        glass=new MaterialPropertyBlock();
        reflection=new GameObject("J06 | mirrored quay").AddComponent<Camera>();
        reflection.enabled=false;reflection.transform.SetParent(transform);
        quality=auto?2:Mathf.Clamp(PlayerPrefs.GetInt("ATT6.Detail",2),0,2);
        StartSound6();ready=true;
        if(auto)StartCoroutine(Record6(args[k+1],Array.IndexOf(args,"-attP6Route")>=0));
    }
    void OnDisable(){
        if(!ready)return;
        ready=false;StopSound6();west.Close6();
        if(reflection)Destroy(reflection.gameObject);
        if(film){film.Release();Destroy(film);}
    }
    void OnApplicationFocus(bool active){if(ready&&!auto)C.Focus5(active);}
    void Update(){
        if(auto||!ready)return;
        west.Frame6();
        if(Keyboard.current!=null&&Keyboard.current.vKey.wasPressedThisFrame){
            quality=(quality+1)%3;PlayerPrefs.SetInt("ATT6.Detail",quality);C.DetailTip6(Detail6());
        }
        C.Cost5(quality==0);
    }
    void LateUpdate(){
        if(auto||!ready)return;
        if(!C.Paused5){
            if(!C.Quiet5)time6+=Time.deltaTime;
            Draw6();
        }
        west.Sound6();RegionSound6();
        west.Gui6(Detail6());
    }
    string Detail6(){
        bool en=NullSpace.Core.UiText.Language==NullSpace.Core.UiLanguage.English;
        string q=(quality==0?(en?"Low":"低"):quality==1?(en?"Medium":"中"):(en?"High":"高"));
        return en?"Detail "+q:"画质 "+q;
    }
    void Tie(Transform rope,int sign,bool docked){
        if(rope.gameObject.activeSelf!=docked)rope.gameObject.SetActive(docked);
        if(!docked)return;
        Vector3 from=C.ship.boat.position+P(sign*.546f,.123f,1.34f);
        Vector3 d=Balcony+P(sign*1.26f,.817f,11.848f)-from;
        rope.SetPositionAndRotation(from,Quaternion.LookRotation(d));rope.localScale=P(1,1,d.magnitude);
    }
    void Draw6(){
        var w=C.Story;
        bool moored=!w.alley&&(w.landed||C.ship.BerthHigh);
        Tie(ropeL,-1,moored);Tie(ropeR,1,moored);
        var pos=Eye.transform.position;
        float day=w.completed?1:w.states[4].dry?.07f:C.District==7?.22f:w.states[3].towerRoute?.3f:
            w.states[2].crossed?Mathf.Lerp(.052f,.376f,Mathf.InverseLerp(27,164,pos.x)):
            C.District==5?.49f:C.District==4?.53f:pos.x< -85?1:.86f;
        Shader.SetGlobalFloat("_Time6",time6);
        Shader.SetGlobalFloat("_Day6",day);
        Shader.SetGlobalFloat("_Vault6",C.District==4?1:0);
        for(int i=0;i<4;i++){
            var t=schools[i];var v=t.localPosition;
            v.x=.98f*Mathf.Sin(.52f*time6+i);
            v.y=(i==3?7.63f:Sea.pools[i].localPosition.y+Sea.pools[i].localScale.y*.5f-.59f)+.11f*Mathf.Sin(time6+i);
            t.localPosition=v;
        }
        Sea.HideMirrorPass();west.Paint6(time6);
        Eye.cullingMask&=~(1<<17);
        if(!auto)Eye.fieldOfView=C.District==1||C.District==10?57:66;
        if((pos-Bay).sqrMagnitude<59*59&&Sea.lake.enabled)Mirror6(w.states[2].crossed);
    }
    void Mirror6(bool crossed){
        int width=quality==2?1280:quality==1?896:512;
        if(film==null||film.width!=width){
            if(film){film.Release();Destroy(film);}
            film=new RenderTexture(width,width*9/16,24,RenderTextureFormat.ARGB32);
            film.Create();
        }
        reflection.CopyFrom(Eye);reflection.enabled=false;
        reflection.targetTexture=film;reflection.aspect=Eye.aspect;
        reflection.transform.SetPositionAndRotation(Eye.transform.position,Eye.transform.rotation);
        reflection.cullingMask=1<<17;
        reflection.clearFlags=CameraClearFlags.SolidColor;
        reflection.backgroundColor=crossed?new Color(.36f,.34f,.62f):new Color(.116f,.237f,.383f);
        bool active=Sea.under.gameObject.activeSelf;
        if(!active)Sea.under.gameObject.SetActive(true);
        try{reflection.Render();}finally{if(!active)Sea.under.gameObject.SetActive(false);}
        glass.SetTexture("_View",film);glass.SetFloat("_Amplitude",Sea.Ripple);
        Sea.lake.SetPropertyBlock(glass);
    }
    partial void StartSound6();
    partial void StopSound6();
    partial void RegionSound6();
}
}
