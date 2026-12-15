using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static ATT.Route4;

namespace ATT {
public partial class ATTP4 {
    Camera sight;
    bool tips=true,batch;
    float reset;
    void DrawWorld(){
        if(zone==2)ship.Draw4();
        else if(zone==5)space.Draw4();
        else if(zone==9&&w.laundry){
            if(!sight){
                sight=new GameObject("Laundry | sea tower").AddComponent<Camera>();sight.enabled=false;
                sight.transform.SetParent(transform);
                viewRT=new RenderTexture(640,640,24);viewRT.Create();
                var block=new MaterialPropertyBlock();block.SetTexture("_Across",viewRT);lens.SetPropertyBlock(block);
            }
            sight.CopyFrom(eye);sight.enabled=false;sight.targetTexture=viewRT;
            var pos=Coast(398,-2.3f,42);
            sight.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(Coast(391,-4.65f)-pos));
            sight.fieldOfView=48;sight.aspect=1;sight.Render();
        }
    }
    void LateUpdate(){if(!batch&&actor&&!paused)DrawWorld();}
    void Start(){
        Init4();
        var args=Environment.GetCommandLineArgs();
        int k=Array.IndexOf(args,"-attP4Run");
        if(Application.isBatchMode&&k>=0){batch=review=true;StartCoroutine(Record4(args[k+1],args[k+2]));return;}
        Load4();Pause4(false);
    }
    void Pause4(bool flag){
        if(Campaign12){if(flag)NullSpace.Core.GamePause.Pause();else NullSpace.Core.GamePause.Resume();}
        paused=flag;Time.timeScale=paused?0:1;
        if(paused)space.horn.Pause();else space.horn.UnPause();
        Cursor.lockState=flag?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=flag;
        actor.ClearInput();reset=0;
        if(Keyboard.current!=null&&!Application.isBatchMode){
            if(!Campaign12)InputSystem.ResetDevice(Keyboard.current);
            if(!flag)Keyboard.current.SetIMEEnabled(false);
        }
    }
    void OnApplicationFocus(bool focused){if(!focused&&actor&&!batch)Pause4(true);}
    void Update(){
        if(batch||!actor)return;
        var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
        if(k.escapeKey.wasPressedThisFrame){Pause4(!paused);return;}
        if(k.f5Key.wasPressedThisFrame||k.f6Key.wasPressedThisFrame){
            Load4(k.f6Key.wasPressedThisFrame);Pause4(false);return;
        }
        if(paused){
            reset=k.rKey.isPressed?reset+Time.unscaledDeltaTime:0;
            if(reset>2){
                if(Campaign12){Restart12();return;}
                if(nine){Restart9();return;}
                replay=false;Restore4(new ChapterSave());Pause4(false);
                Sim(Vector2.zero,.32f);last=null;Save4("Home");return;
            }
            if(m.leftButton.wasPressedThisFrame)Pause4(false);return;
        }
        if(k.hKey.wasPressedThisFrame)tips=!tips;
        if(k.mKey.wasPressedThisFrame){quiet=!quiet;Tip(quiet?"低动态已开启":"低动态已关闭");}
        if(k.vKey.wasPressedThisFrame){simple=!simple;Tip(simple?"简化倒影":"完整倒影");}
        Vector2 d=m.delta.ReadValue();
        yaw+=.095f*d.x;pitch=Mathf.Clamp(pitch-.095f*d.y,-82,82);
        if(k.eKey.wasPressedThisFrame||m.leftButton.wasPressedThisFrame)Action4();
        else if(k.qKey.wasPressedThisFrame||m.rightButton.wasPressedThisFrame)Action4(Press.Q);
        else if(k.fKey.wasPressedThisFrame)Action4(Press.F);
        else if(k.spaceKey.wasPressedThisFrame)Action4(Press.Space);
        else if(k.gKey.wasPressedThisFrame)Action4(Press.G);
        Sim(new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0)),Mathf.Min(.1f,Time.deltaTime));
    }
    string Tip4(){
        if(noticeFor>0)return notice;
        if(nine){var hint=Hint9();if(hint!=null)return hint;}
        if(w.completed)return "退潮之后     /     已通关       F6 回到退潮前";
        if(travel>0)return "升降笼正在移动";
        if(zone==0)return "沿白色石阶下到海边，穿过左侧的门";
        if(zone==1)return cafe.Moving?"水墙正在翻转":cafe.Raised?"穿过红框和白拱，沿码头去船闸":cafe.AtWheel?"E 转动手轮":"站在铜线后，看向红框旁的手轮";
        if(zone==2){
            if(ship.BerthHigh)return w.alley?"后巷没有泊位    S 倒回仓库":"E 离座    沿船头上岸";
            if(ship.InWarehouse)return (w.alley?"后巷":"四楼阳台")+"    F 改接红框    E 开关侧闸";
            if(ship.InGarden)return "桌上少了一只杯子    沿原路返回闸台";
            string v=ship.Prompt4;
            return v!=""?v:"铜轮调潮，红轮牵船。去仓库要先解开低拱下的短缆";
        }
        if(zone==3&&Feet.z>103)return "穿过红框，右转下坡去倒港";
        if(zone==4&&Feet.x> -32.15f)return "沿高廊直行，到尽头左转";
        if(zone==5&&Feet.z>152)return "走出红门。右边是教堂，左边是洗衣房";
        if(zone>=3&&zone<=6)return space.Prompt4;
        if(zone==9)return w.laundry?"床单后面还有一座塔。沿原路回教堂":"E 推开百叶窗";
        if(zone==7){
            if(During)return "海面正在下降";
            if(Tower.dry)return Near(Coast(384,-30),2.6f)?"E 推开红门":"沿外梯下海堤，穿过旧城去海塔";
            if(w.seaTower)return "海塔    "+(!Tower.split?"空格 分离传动":$"目标 {Tower.aimB+1}    E 调焦    Q 锁定    空格 开闸")+"    F 返回";
            if(Near(Turn(Count/2),3.32f))return "F 穿过中层门去海塔";
            if(Near(Landing,2.35f))return Tower.Intersect?"G 拉下总闸":$"岸塔    目标 {Tower.aimA+1}    E 调焦    Q 锁定    空格 开闸    中层门通往海塔";
            return Tower.Intersect?"沿楼梯上行，回到岸塔总闸":"顺外梯下行一圈，寻找红门";
        }
        if(Near(Lift,2.7f)||Near(Lift+Vector3.up*12,2.7f))
            return w.cage?"E 呼叫或乘坐升降笼":Feet.y>10?"从倒港一侧开锁":"E 解锁钟楼升降笼";
        if(w.landed&&Near(Balcony+P(0,.3f,10),1.55f))return "向前上岸    E 回船";
        if(Feet.x< -100)return "码头尽头左转，前往船闸";
        if(Feet.x< -72&&Feet.z<90)return "沿屋顶去水利站";
        if(Feet.x< -35)return Feet.y>9?"右转沿坡道下到倒港，钟楼下有回程升降笼":"向下方的红拱走，进入倒港";
        if(Feet.z>156&&Feet.x<12)return "左边是洗衣房，右边通往教堂后阶";
        if(Feet.z>118&&Feet.x<6)return "回廊尽头左转，前往镜湾";
        return "沿白拱和铜边石阶走到引水渠";
    }
    GUIStyle label;
    void OnGUI(){
        if(batch||w==null||!actor)return;
        if(label==null){
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};
            label.font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Arial Unicode MS"},28);label.normal.textColor=Color.white;
        }
        int sw=Screen.width,sh=Screen.height;
        label.fontSize=Mathf.Clamp(Mathf.Min(sw/49,sh/37),12,34);
        void Panel(string text,float y,float h){
            var width=Mathf.Min(sw-12,label.CalcSize(new GUIContent(text)).x+label.fontSize*2.6f);
            Rect box=new Rect((sw-width)/2,y,width,h);
            GUI.color=new Color(.02f,.087f,.12f,.89f);GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(box,text,label);
        }
        if(paused){
            Panel("退潮之后   /   暂停\n\nWASD 行走    鼠标转头    E 操作    Q 备用操作\nH 提示    M 低动态    V 倒影    Esc 继续\nF5 继续主线    F6 回到退潮前\n\n"+(reset>0?"继续按住 R 将重开章节":"按住 R 两秒重开章节"),sh*.29f,sh*.42f);return;
        }
        if(tips||w.completed)Panel(Tip4(),sh*.88f,label.fontSize*2.2f);
        if(zone==1&&tips)GUI.DrawTexture(new Rect(sw/2-2,sh/2-2,4,4),Texture2D.whiteTexture);
    }
}
}
