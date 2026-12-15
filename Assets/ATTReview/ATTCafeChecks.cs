using System;
using System.IO;
using UnityEngine;
using System.Collections;

namespace ATT {
public partial class ATTCafe {
    void Aim(Vector3 direction) {
        var r=Quaternion.LookRotation(direction).eulerAngles;
        yaw=r.y; pitch=Mathf.DeltaAngle(0,r.x); Pose();
    }
    void Require(bool ok,string key) {
        if(!ok)throw new Exception("ATT_CAFE_FAIL "+key+" feet="+Feet.ToString("F3")+" phase="+phase+" grounded="+motor.IsGrounded+" wheel="+Focus);
    }
    void Hold(Vector2 d,int n) {
        for(int i=0;i<n;i++)Step(d,1f/60);
    }
    void Stage(float x,float z=0) {
        yaw=90; pitch=0;
        motor.Teleport(frame.position+new Vector3(x,.025f,z),Quaternion.Euler(0,yaw,0));
        Physics.SyncTransforms();Hold(Vector2.zero,12);
    }
    public void CheckRoom() {
        Init();
        Hold(Vector2.zero,20);
        Require(Vector3.Distance(eye.transform.position,startEye)<.08f,"V02");
        var g=Physics.gravity; var home=room.localToWorldMatrix; var tower=beacon.localToWorldMatrix;
        for(int i=-1;i<=1;i++){
            Stage(-2,.77f*i);Hold(Vector2.up,75);
            Require(Feet.x<0 && Feet.x>-.95f,"wall "+i);
        }
        Stage(-5,-2);Hold(Vector2.down,90);
        Require(Feet.x>-8,"west");
        Stage(-2);Require(!TryTurn(),"off target");
        Aim(wheel.position-eye.transform.position);
        var look=eye.transform.rotation;
        for(int i=0;i<20;i++) {
            Require(TryTurn(),"start "+i);
            for(int j=0;j<120;j++) {
                if(j<100)Require(!TryTurn(),"repeat");
                if(j==47) {
                    float p=phase;
                    paused=true;Hold(Vector2.up,15);
                    Require(p==phase&&!TryTurn(),"pause");paused=false;
                }
                Step(Vector2.zero,1f/60);
                Require(room.localToWorldMatrix==home && beacon.localToWorldMatrix==tower && Physics.gravity==g &&
                    motor.Up==Vector3.up && Quaternion.Angle(look,eye.transform.rotation)<.1f,"fixed frame");
                Require(deck.enabled!=stop.enabled && (!turning||stop.enabled),"interlock");
            }
            Require(deck.enabled==(i%2==0)&&!turning,"settled "+i);
        }
        Debug.Log("ATT_CAFE 10 round trips; wall, jambs, pause, repeated use, view, gravity OK");
        Require(TryTurn(),"reset start");Hold(Vector2.zero,60);
        Require(phase>.3f&&phase<.8f,"midpoint");
        Restart();Hold(Vector2.zero,20);
        Require(phase==0&&!turning&&!deck.enabled&&stop.enabled && Vector3.Distance(eye.transform.position,startEye)<.08f,"reset");
        for(int run=0;run<2;run++) {
            quiet=run==1;
            Stage(-2);Aim(wheel.position-eye.transform.position);
            Require(TryTurn(),"use"); Hold(Vector2.zero,120);
            Aim(Vector3.right);
            for(int i=0;i<240&&Feet.x<7.85f;i++) {
                Step(Vector2.up,1f/60);
                Require(Mathf.Abs(Feet.y)<.08f,"bridge seam");
                if(Feet.x>Dry)Require(!TryTurn()&&deck.enabled,"unsafe retract");
            }
            Require(arrived&&!returned,"arch");Hold(Vector2.zero,10);
            for(int i=0;i<240&&Feet.x> -2;i++)Step(Vector2.down,1f/60);
            Hold(Vector2.zero,10);
            Require(returned&&Feet.x> -2.4f,"backward");
            Aim(wheel.position-eye.transform.position);
            Require(TryTurn(),"close");Hold(Vector2.zero,120);
            Require(phase==0 && !deck.enabled,"closed");
            Debug.Log("ATT_CAFE walked to arch + backward return + close, reducedMotion="+quiet);
            Restart();
        }
        quiet=false;
    }
    public void CheckApproach() {
        Init();
        for(int i=0;i<70;i++) {
            if(i>=30 && i<49) { yaw=142; pitch=5; }
            if(i>=49)Aim(wheel.position-eye.transform.position);
            Step(i>=30&&i<49&&Feet.z>.03f?Vector2.up:Vector2.zero,.05f);
        }
        Require(TryTurn(),"walk from V02 to wheel");
        Debug.Log("ATT_CAFE approach from V02 "+Feet.ToString("F3"));
    }
    IEnumerator Record(string path) {
        Directory.CreateDirectory(path);
        var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
        rt.Create();eye.enabled=false;eye.targetTexture=rt;eye.aspect=16f/9;
        var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        int error=0;
        yield return null;
        var log=new System.Collections.Generic.List<string>{"clip,frame,x,y,z,phase,grounded,bridge,arrived,returned"};
        for(int run=0;run<2;run++) {
            string clip=run==0?"Walk":"Reset";
            Restart();
            for(int i=0;i<(run==0?322:115);i++) {
                try {
                    // 20 fps, three motor steps per frame. Change only input, never the player's position.
                    Vector2 d=Vector2.zero;
                    void TurnTo(float y,float p,int start,int length) {
                        yaw=Mathf.LerpAngle(yaw,y,1f/Mathf.Max(1,length-(i-start)));
                        pitch=Mathf.LerpAngle(pitch,p,1f/Mathf.Max(1,length-(i-start)));
                        Pose();
                    }
                    if(i>=13&&i<30)TurnTo(142,5,13,17);
                    if(i>=30&&i<49&&Feet.z>.03f)d=Vector2.up;
                    if(i>=49&&i<65) {
                        var look=Quaternion.LookRotation(wheel.position-eye.transform.position).eulerAngles;
                        TurnTo(look.y,look.x,49,16);
                    }
                    if(i==69)Require(TryTurn(),"movie open");
                    if(run==1 && i==87) {
                        Require(turning,"movie mid");Restart();
                    }
                    if(run==0) {
                        if(i>=70&&i<91)TurnTo(90,11,70,21);
                        if(i>=118&&Feet.x<7.86f&&i<177)d=Vector2.up;
                        if(i==177)Require(arrived,"movie arch");
                        if(i>=181&&i<221)TurnTo(270,8,181,40);
                        if(i>=226&&i<286&&Feet.x> -2.28f)d=Vector2.up;
                        if(i>=286&&i<318)TurnTo(80,6,286,32);
                        if(i==320)Require(returned,"movie return");
                    }
                    Step(d,.05f);
                    eye.Render();
                    var old=RenderTexture.active;RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();
                    RenderTexture.active=old;
                    File.WriteAllBytes(Path.Combine(path,clip+i.ToString("D4")+".jpg"),tex.EncodeToJPG(93));
                    var f=Feet;
                    log.Add(FormattableString.Invariant($"{clip},{i},{f.x:F3},{f.y:F3},{f.z:F3},{phase:F3},{motor.IsGrounded},{deck.enabled},{arrived},{returned}"));
                } catch(Exception ex) {Debug.LogError(ex.ToString());error++;break;}
                yield return null;
            }
            Debug.Log("ATT_CAFE_CLIP "+clip+" errors="+error);
        }
        File.WriteAllLines(Path.Combine(path,"Replay.csv"),log);
        eye.targetTexture=null;rt.Release();Destroy(tex);
        Debug.Log("ATT_CAFE_RECORD errors="+error);
        Application.Quit(error);
    }
}
}
