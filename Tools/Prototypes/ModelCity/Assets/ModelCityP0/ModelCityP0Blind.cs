using System;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed partial class ModelCityP0 {
    public bool blindPlaytest;
    bool blindWaiting;
    int blindPressOn;
    ModelCityBlindLocalRecord blindRecord;
    void PrepareBlind() {
       if(!blindPlaytest||silent)return;
       blindRecord=null;
       ResetFirstPlayHints();
       blindPressOn=0;
       blindWaiting=true;
    }
    void BeginBlind(bool record) {
       if(!blindWaiting)return;
       blindWaiting=false;
       if(!record)return;
       try {
          blindRecord=new ModelCityBlindLocalRecord(reportFolder??Path.Combine(Application.persistentDataPath,"Playtest Records"),true);
          if(blindRecord.Broken){blindRecord=null;Announce("Local notes unavailable; continuing without them.");}
       }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException) {
          blindRecord=null;Announce("Local notes unavailable; continuing without them.");
       }
    }
    void RecordBlindInteraction(string id){
       blindRecord?.Progress.Use(id,State.stage,Body.position,Zone);
    }
    void SampleBlind(float dt){
       if(blindRecord==null)return;
       blindRecord.Progress.Sample(dt,Application.isFocused,Zone,State.stage,Body.position,playerCamera.transform.position,playerCamera.transform.forward);
    }
    void ResetBlind(){
       if(silent||!blindPlaytest)return;
       blindRecord?.Progress.End("restart");
       blindRecord=null;
       ResetFirstPlayHints();
       blindPressOn=0;
       blindWaiting=true;
       Cursor.lockState=CursorLockMode.None;
    }
    void OnApplicationQuit(){blindRecord?.Progress.End("application_quit");}
    void BlindRects(out Rect yes,out Rect no) {
       float w=Mathf.Min(690,Screen.width-42),x=(Screen.width-w)/2,y=Mathf.Max(25,(Screen.height-340)/2)+267;
       yes=new Rect(x,y,(w-12)/2,46);
       no=new Rect(x+(w+12)/2,y,(w-12)/2,46);
    }
    void PollBlindEntry() {
       if(!Application.isFocused)return;
       bool yes=false,no=false,down=false,up=false;
       Vector2 pointer=Vector2.zero;
#if ENABLE_INPUT_SYSTEM
       var k=Keyboard.current;
       if(k!=null){yes=k.digit1Key.wasPressedThisFrame||k.numpad1Key.wasPressedThisFrame;
                   no=k.digit2Key.wasPressedThisFrame||k.numpad2Key.wasPressedThisFrame;}
       var m=Mouse.current;
       if(m!=null){down=m.leftButton.wasPressedThisFrame;up=m.leftButton.wasReleasedThisFrame;pointer=m.position.ReadValue();}
#elif ENABLE_LEGACY_INPUT_MANAGER
       yes=Input.GetKeyDown(KeyCode.Alpha1)||Input.GetKeyDown(KeyCode.Keypad1);
       no=Input.GetKeyDown(KeyCode.Alpha2)||Input.GetKeyDown(KeyCode.Keypad2);
       down=Input.GetMouseButtonDown(0);up=Input.GetMouseButtonUp(0);pointer=Input.mousePosition;
#endif
       if(no||yes){BeginBlind(yes&&!no);return;}
       if(!down&&!up)return;
       pointer.y=Screen.height-pointer.y;
       BlindRects(out var yesRect,out var noRect);
       int spot=yesRect.Contains(pointer)?(spoilerFree?2:1):noRect.Contains(pointer)?(spoilerFree?1:2):0;
       if(down)blindPressOn=spot;
       if(up){if(spot>0&&spot==blindPressOn)BeginBlind(spot==1);blindPressOn=0;}
    }
    void DrawBlindEntry(){
       var old=GUI.color;
       GUI.color=new Color(.102f,.117f,.126f,.96f);
       GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
       float w=Mathf.Min(690,Screen.width-42),cx=(Screen.width-w)/2;
       float y=Mathf.Max(25,(Screen.height-340)/2);
       var headline=new GUIStyle(GUI.skin.label){fontSize=31,fontStyle=FontStyle.Bold};
       var body=new GUIStyle(GUI.skin.label){fontSize=16,wordWrap=true};
       headline.normal.textColor=new Color(.96f,.90f,.80f);
       body.normal.textColor=new Color(.93f,.91f,.88f);
       GUI.color=old;
       GUI.Label(new Rect(cx,y,w,55),"The Model City",headline);
       GUI.Label(new Rect(cx,y+71,w,66),"Try this short first-person puzzle game. Play at your own pace. You can stop at any time.",body);
       GUI.Label(new Rect(cx,y+137,w,73),"Optional notes: this build can keep anonymous level progress and a few in-game view milestones on this Mac. It does not record your screen, raw input, voice or identity. Nothing is sent automatically.",body);
       GUI.Label(new Rect(cx,y+212,w,46),"WASD to move   •   Arrows or mouse to look   •   E to interact"+(spoilerFree?"   •   H hints":""),body);
       var bs=new GUIStyle(GUI.skin.button){fontSize=15};
       BlindRects(out var yesRect,out var noRect);
       if(spoilerFree){
          if(GUI.Button(yesRect,"[2] Play without recording",bs))BeginBlind(false);
          if(GUI.Button(noRect,"[1] Opt in to local notes",bs))BeginBlind(true);
       }else{
          if(GUI.Button(yesRect,"[1] Start with local notes",bs))BeginBlind(true);
          if(GUI.Button(noRect,"[2] Start without notes",bs))BeginBlind(false);
       }
    }
}
