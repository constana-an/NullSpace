using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.IO;
namespace ATT {
public partial class ATTP3 {
    MaterialPropertyBlock skyData,lakeData;
    RenderTexture reflection;
    Camera beyond;
    float reset;
    float[] sound;
    void SetLight(){
        float day=Level==3?1:Level==4?.62f:Level==5?s.crossed?.08f:.56f:Level==6?.35f:
            s.dry?0:.24f*Mathf.Clamp01(1-Mathf.Max(0,ebb)/32);
        if(skyData==null)skyData=new MaterialPropertyBlock();
        skyData.SetFloat("_Day",day);sky.SetPropertyBlock(skyData);
        sun.transform.rotation=Quaternion.Euler(19+26*day,32+40*(1-day),0);
        sun.color=Color.Lerp(new Color(1,.69f,.52f),new Color(1,.96f,.87f),day);
        sun.intensity=Level==4?.7f:1.16f+.34f*day;
        RenderSettings.ambientLight=Color.Lerp(new Color(.67f,.57f,.74f),new Color(.72f,.81f,.88f),day);
        eye.backgroundColor=RenderSettings.fogColor=Color.Lerp(new Color(1,.73f,.68f),new Color(.78f,.9f,.99f),day);
    }
    void Mirror(){
        if(Level!=5||s.crossed||lowCost||!lake.enabled)return;
        if(!beyond){
            beyond=new GameObject("Reflection").AddComponent<Camera>();beyond.transform.SetParent(transform);
            reflection=new RenderTexture(1280,720,24);reflection.Create();
            lakeData=new MaterialPropertyBlock();
        }
        beyond.CopyFrom(eye);beyond.enabled=false;beyond.targetTexture=reflection;beyond.aspect=eye.aspect;
        beyond.transform.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
        beyond.cullingMask=1<<17;beyond.backgroundColor=new Color(.18f,.53f,.62f);
        beyond.Render();
        lakeData.SetTexture("_View",reflection);lakeData.SetFloat("_Amplitude",still);
        lake.SetPropertyBlock(lakeData);
    }
    void LateUpdate(){if(!recording&&!testing&&motor)Mirror();}
    void MakeHorn(){
        if(!Application.isPlaying)return;
        int hz=44100;sound=new float[hz*4];
        for(int i=0;i<sound.Length;i++){
            float t=i/(float)hz;
            float phase=2*Mathf.PI*(91*t+.32f*Mathf.Exp(-12*t));
            float env=Mathf.Min(1,t*6)*Mathf.Clamp01((4-t)*.51f);
            sound[i]=env*(.25f*Mathf.Sin(phase)+.12f*Mathf.Sin(phase*2.02f)+.055f*Mathf.Sin(phase*3));
        }
        horn.clip=AudioClip.Create("Last ferry",sound.Length,1,hz,false);horn.clip.SetData(sound,0);
    }
    void Start(){
        Init();
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-attP3Record"),j=Array.IndexOf(args,"-attP3Probe");
        if(Application.isBatchMode&&i>=0){recording=true;StartCoroutine(Record(args[i+1]));return;}
        if(Application.isBatchMode&&j>=0){Probe(args[j+1],args[j+2]);return;}
        if(!FindFirstObjectByType<P3Review>()){
            var menu=new GameObject("P3 | review");menu.AddComponent<P3Review>();DontDestroyOnLoad(menu);
        }
        Jump(P3Review.target);
    }
    public void Jump(int n){Select(n);Pause(false);}
    void Pause(bool state){
        paused=state;reset=0;Time.timeScale=state?0:1;
        if(state)horn.Pause();else horn.UnPause();
        Cursor.visible=state;Cursor.lockState=state?CursorLockMode.None:CursorLockMode.Locked;
        motor.ClearInput();
        if(Keyboard.current!=null){InputSystem.ResetDevice(Keyboard.current);if(!state)Keyboard.current.SetIMEEnabled(false);}
    }
    void OnApplicationFocus(bool focus){if(!focus&&motor&&!recording&&!testing)Pause(true);}
    void Update(){
        if(recording||testing||s==null)return;
        var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
        if(k.escapeKey.wasPressedThisFrame){Pause(!paused);return;}
        if(paused){if(m.leftButton.wasPressedThisFrame)Pause(false);return;}
        if(k.hKey.wasPressedThisFrame)hide=!hide;
        if(k.mKey.wasPressedThisFrame&&fold<=0){quiet=!quiet;Say(quiet?"低动态已开启":"低动态已关闭");}
        if(k.vKey.wasPressedThisFrame&&Level==5){lowCost=!lowCost;Say(lowCost?"简化倒影":"完整倒影");}
        if(k.f5Key.wasPressedThisFrame){Select(Level);return;}
        if(k.f6Key.wasPressedThisFrame){Select(7,false,true);return;}
        if(k.zKey.wasPressedThisFrame&&Level==7&&!s.street){
            detail=!detail;Face(dir+Vector3.down*(detail?.37f:.22f));
        }
        reset=k.rKey.isPressed?reset+Time.deltaTime:0;
        if(reset>1.1f){reset=0;Select(Level,true);Pause(false);return;}
        var d=m.delta.ReadValue();yaw+=.095f*d.x;pitch=Mathf.Clamp(pitch-.095f*d.y,-82,82);
        if(k.eKey.wasPressedThisFrame||m.leftButton.wasPressedThisFrame)Act();
        else if(k.qKey.wasPressedThisFrame||m.rightButton.wasPressedThisFrame)Act(Key.Back);
        else if(k.fKey.wasPressedThisFrame)Act(Key.Alt);
        else if(k.spaceKey.wasPressedThisFrame)Act(Key.Space);
        else if(k.gKey.wasPressedThisFrame)Act(Key.Master);
        Step(new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0)),Mathf.Min(Time.deltaTime,.1f));
    }
    string Status(){
        if(jam)return "上方有障碍   Q 降回原位";
        if(ebb>=0)return $"退潮   {ebb:00.0} / 32 秒     Z 近看悬船";
        if(task!=0)return Level==3?$"甲 {AHeight:0.00} m   乙 {1.5f+Transfer:0.00} m   丙 3.00 m":"转舱与放船时请留在原地";
        switch(Level){
            case 3:
                if(Feet.z>15)return "E 进入倒港";
                if(!s.tied)return "回到岸边，按 E 系缆";
                if(!s.filled)return "走到甲池浮桥中央，按 E 补水";
                if(!s.lifted)return "走到乙池中央，按 E 将甲池的水送入乙池";
                if(!s.box)return "F 拉来浮箱     Q 把水送回甲池";
                return "沿浮箱走到丙池     F 收回浮箱";
            case 4:
                if(s.raised)return Feet.x>5.4f?"E 进入镜湾":"走上右侧高廊";
                if(s.launched)return "沿左廊登船，站到中央按 E 升高地池";
                return $"转舱 {90*s.turns}°    E 转舱    Q 换出口（{(s.port?"地池":"侧墙")}）    F 放船";
            case 5:
                if(s.bridge)return Feet.z>22?"E 进入引水渠":"桥已锁定，可以折返    M 低动态    V 切换倒影";
                return $"E {new[]{"低潮","中潮","满潮"}[s.tide]}{(still>0?" · 水在动":"")}    Q 铜环{new[]{"偏左","居中","偏右"}[s.ring+1]}    F 左拱{(s.left?" ✓":"")}    空格 右拱{(s.right?" ✓":"")}    V 倒影";
            case 6:
                if(Near(Corner(4),2.25f))return $"F 改接出口    E 前往{(s.towerRoute?"岸塔":"白线")}";
                return $"顺着花瓣走    铜舌 {s.next}/3    已绕行 {s.laps} 圈"+(s.laps>0&&Near(Corner(0),3.5f)?"    Q 回到第四弯":"");
            default:
                if(s.dry)return s.street?"旧城已露出海面    F6 回到退潮前":"E 前往旧城    F6 回到退潮前";
                string Beam(int index,bool locked,bool gate)=>new[]{"西","中","东"}[index]+(gate?" · 开闸":locked?" · 已锁":"");
                return $"岸塔 {Beam(s.aimA,s.lockA,s.gateA)}     海塔 {Beam(s.aimB,s.lockB,s.gateB)}     E 调焦   Q 锁定   空格{(s.atB&&!s.split?"分离":"开闸")}   F 换塔   G 总闸";
        }
    }
    GUIStyle label;
    static readonly string[] names={"水利站","倒置的港口","镜湾","引水渠","双生灯塔"};
    void OnGUI(){
        if(recording||testing||s==null)return;
        if(label==null){
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
            label.font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Arial Unicode MS"},28);
            label.normal.textColor=Color.white;
        }
        int w=Screen.width,h=Screen.height;
        label.fontSize=Mathf.Clamp(Mathf.Min(h/38,w/52),12,36);
        void Panel(string value,float y,float height){
            float width=Mathf.Min(w-16,label.CalcSize(new GUIContent(value)).x+label.fontSize*2.4f);
            Rect box=new Rect((w-width)*.5f,y,width,height);
            GUI.color=new Color(.024f,.088f,.123f,.89f);GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(box,value,label);
        }
        if(fold>0){
            GUI.color=new Color(.04f,.18f,.23f,Mathf.Clamp01(2*Mathf.Sin(Mathf.PI*fold/(quiet?.32f:1.25f))));
            GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
        }
        if(paused){
            Panel("退潮之后   /   暂停\n\n1 咖啡馆     2 船闸     3 水利站     4 倒港     5 镜湾     6 引水渠     7 双塔\n\nWASD 行走     鼠标转头     H 提示     M 低动态\nF5 读档     按住 R 重来     Esc 继续",h*.31f,h*.38f);return;
        }
        if(hide)return;
        Panel($"0{Level}    /    {names[Level-3]}"+(Level==7?(s.atB?"   海塔":"   岸塔"):"")+"      1–7 选关    Esc 暂停",h*.042f,label.fontSize*2);
        Panel(reset>0?"按住 R 重新开始本题":noticeTime>0?notice:Status(),h*.88f,label.fontSize*2.34f);
    }
}
}
