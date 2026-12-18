using System;
using UnityEngine;

public sealed class ModelCityDesk : MonoBehaviour
{
    [Serializable] public sealed class Record { public int crease; public bool passed; }
    public ModelCityQ056 link;
    public Transform sideDoor, catchGate, endingGate, controlFoot, goodFlap, wrongFlap, paperDeck, roomWalls;
    public Collider floor;
    public Record State { get; private set; }=new Record();
    public bool ReadyFloor { get; private set; }
    public bool Moving { get; private set; }
    public int Falls { get; private set; }
    public string Notice { get; private set; }="";
    const float FoldSeconds=.72f;
    float phase, grav;
    int target;
    public const int DoorAnchor=7, PrinterAnchor=8, FoldAnchor=9;
    public static Vector3 DoorFeet=>new Vector3(114.02f,4.2f,73.69f);
    public static Vector3 PrinterFeet=>new Vector3(123.68f,6.35f,63.73f);
    public static Vector3 InsideFeet=>new Vector3(133.45f,6.35f,63.73f);
    public bool Unlocked=>link.northGallery.State.crossed;
    public bool Active {
        get {var p=link.Body.position;return p.y<7.16f&&p.x>112.73f&&p.x<137.16f&&p.z>62.45f&&p.z<76.2f&&(p.z>70.7f||p.x>120.85f);}
    }
    public int Anchor {
        get {var p=link.Body.position;
             if(!Active)return -1;
             if(p.x>=132.9f&&p.y>=6.15f&&State.passed&&ReadyFloor)return FoldAnchor;
             if(p.x>=122.4f&&p.x<127.52f&&p.y>=6.17f&&p.z<66.72f)return PrinterAnchor;
             if(p.x<=114.6f&&p.y>=4.0f)return DoorAnchor;
             return -1;}
    }
    public bool BridgeOccupied {
        get {var p=link.Body.position;return Active&&p.x>=127.48f&&p.x<=132.93f&&Math.Abs(p.z-63.73f)<1.22f&&p.y>=6.10f;}
    }
    public bool OnFarSide => ReadyFloor&&Active&&link.Body.position.x>132.88f;
    public static bool Valid(Record s,int anchor,bool unlocked)
    {
        if(s==null||s.crease<0||s.crease>2)return false;
        if((s.crease!=0||s.passed||anchor>=DoorAnchor)&&!unlocked)return false;
        return anchor!=FoldAnchor||(s.passed&&s.crease==2);
    }
    public int Mask=>State.crease|(State.passed?4:0);
    public void Restore(Record s)
    {
        State=s??new Record();phase=0;grav=0;Falls=0;target=State.crease;
        Moving=false;Notice="";Pose();
    }
    bool NearControl() => (link.Body.position-controlFoot.position).sqrMagnitude<1.22f*1.22f;
    public string Prompt()
    {
        if(NearControl())return "[ E ] Fold the red crease · [ F ] Test the other fold / flatten";
        if(OnFarSide&&State.passed)return link.cargo?"Folded room / continue through the cargo hatch":"Folded room / double trim marks the future cargo hatch";
        return "";
    }
    public bool Operate(bool reverse)
    {
        if(!NearControl()||!Unlocked||Moving||BridgeOccupied||OnFarSide)return false;
        // Two deliberate directions, no blind cycling: E correct fold, F other fold, either reverses to flat first.
        target=State.crease==0?(reverse?1:2):0;
        phase=0;Moving=true;Pose();
        Notice=target==0?"Returning the sheet to the board.":target==1?
              "The other crease raises the wrong side.":"Following the registration mark.";
        return true;
    }
    static void Pitch(Transform t,float angle){t.localRotation=Quaternion.Euler(angle,0,0);}
    void Pose()
    {
        var p=Moving?Mathf.SmoothStep(0,1,phase):1f;
        float weight(int k) => !Moving?(State.crease==k?1:0):target==k?p:State.crease==k?1-p:0;
        float match=weight(2), wrong=weight(1);
        Pitch(goodFlap,90f*match);Pitch(wrongFlap,90f*wrong);
        var t=paperDeck.localPosition;t.y=-.83f*(1-match);paperDeck.localPosition=t;
        paperDeck.localRotation=Quaternion.Euler(0,0,-13f*(1-match));
        var u=roomWalls.localPosition;u.y=-1.8f*(1-match);roomWalls.localPosition=u;
        ReadyFloor=!Moving&&State.crease==2&&Mathf.Abs(t.y)<.013f;
        floor.enabled=ReadyFloor;
        catchGate.gameObject.SetActive(!ReadyFloor);
        endingGate.gameObject.SetActive(!State.passed);
        sideDoor.gameObject.SetActive(!Unlocked);
        Physics.SyncTransforms();
    }
    public void Advance(float dt)
    {
        if(sideDoor.gameObject.activeSelf==Unlocked)sideDoor.gameObject.SetActive(!Unlocked);
        if(!Moving)return;
        phase=Mathf.Min(1,phase+dt/FoldSeconds);
        if(phase>=1){Moving=false;State.crease=target;Notice=ReadyMessage();}
        Pose();
    }
    string ReadyMessage()=>State.crease==2?"The red line is now the wall. The paper floor is seated.":
         State.crease==1?"The outside edge is still in the wrong pocket. Flatten and try the other crease.":"The drawing is flat again.";
    public void Step(Vector3 world,float dt)
    {
        if(link.glass.player.isGrounded)grav=-1.5f;
        grav=Mathf.Max(-12,grav-dt*18f);
        link.glass.player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1f)*3.2f+Vector3.up*grav)*dt);
        var p=link.Body.position;
        if(p.y<3.38f||(p.x>127.75f&&p.z<66.48f&&p.y<5.69f)){Falls++;link.Recover();return;}
        if(ReadyFloor&&Active&&p.x>=133.1f&&p.y>6.18f&&Math.Abs(p.z-63.73f)<1.13f&&!State.passed)
        {State.passed=true;Notice="Walk through the cargo-hatch frame to the current end.";Pose();}
    }
}
