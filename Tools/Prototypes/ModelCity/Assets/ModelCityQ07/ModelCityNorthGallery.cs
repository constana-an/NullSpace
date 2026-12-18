using System;
using UnityEngine;

public sealed class ModelCityNorthGallery : MonoBehaviour
{
    [Serializable] public sealed class Record {
        public bool visited, released, crossed;
        public int notch;
    }
    public ModelCityQ056 link;
    public Transform clamp, witness, scaleBeam, upperBeam, trackGate, farGate, sideGate;
    public Collider bridge;
    public Transform latchFoot, modelFoot, outerDoor, innerDoor;
    public Record State { get; private set; } = new Record();
    public bool Moving { get; private set; }
    public bool Seated { get; private set; }
    public string Notice { get; private set; }="";
    public int Falls { get; private set; }
    int goal;
    float picture, from, blend, grav, jam;
    public bool Inner => link.Body.position.x>119&&!(link.desk&&link.desk.Active);
    public bool Active => Inner || link.Body.position.z>=65.12f;
    public bool BridgeOccupied {
        get {var p=link.Body.position;return Inner&&p.y>=8.00f&&p.x>122.60f&&p.x<125.40f&&p.z>69.78f&&p.z<75.24f;}
    }
    public const int YardAnchor=4, InnerAnchor=5, FarAnchor=6;
    public static Vector3 L1Yard=>new Vector3(109f,4.2f,67.25f);
    public static Vector3 L1Return=>new Vector3(109f,4.2f,75.05f);
    public static Vector3 L2Entry=>new Vector3(124f,8.4f,66.50f);
    public static Vector3 L2ExitBank=>new Vector3(124f,8.4f,76.3f);
    public int CurrentAnchor => Inner?(State.crossed&&link.Body.position.z>=75.24f&&link.Body.position.y>=8.15f?FarAnchor:
          link.Body.position.z<=69.75f&&link.Body.position.y>=8.15f?InnerAnchor:-1):
          Active&&link.Body.position.y>=4.0f?YardAnchor:-1;

    public static bool Valid(Record r,int anchor,bool sunCrossed)
    {
        if(r==null||r.notch<0||r.notch>2||(!r.released&&r.notch!=0)||(!r.released&&r.crossed)
           ||(!r.visited&&r.released)||(!sunCrossed&&r.visited))return false;
        if(anchor>=YardAnchor&&!sunCrossed)return false;
        if(anchor>=InnerAnchor&&!r.visited)return false;
        if(anchor==FarAnchor&&(!r.crossed||r.notch!=1))return false;
        return true;
    }

    public void Restore(Record r)
    {
        State=r??new Record();
        Falls=0;Moving=false;grav=0;blend=0;jam=0;goal=State.notch;picture=State.notch;Notice="";
        Paint();
    }
    public int Mask => (State.visited?1:0)|(State.released?2:0)|(State.crossed?4:0)|(State.notch<<3);
    bool Near(Transform where,float r=1.04f)
    {
        return (where.position-link.Body.position).sqrMagnitude<=r*r;
    }
    public string Prompt()
    {
        if(Near(Inner?innerDoor:outerDoor,1.05f))return Inner?"[ E ] Return to north museum":"[ E ] G12 / Enter inner gallery";
        if(Inner&&Near(latchFoot,1.14f)&&!State.released)return "[ E ] Release the inner clamp";
        if(!Inner&&Near(modelFoot,1.27f))return "[ E / F ] Slide the model beam one notch";
        if(State.crossed&&link.desk){
            if(Inner&&link.Body.position.z>=77.75f)return "The tabletop’s side gate is open back in the north museum.";
            if(!Inner&&link.Body.position.x>110.5f)return "G1S / tabletop side gate";
        }else if(Inner&&State.crossed&&link.Body.position.z>=77.75f)return "G1S opened / the tabletop is not in this build";
        return "";
    }

    public bool Operate(bool back)
    {
        if(Near(Inner?innerDoor:outerDoor,1.05f))
        {
            if(back)return false;
            if(Inner){link.NorthWarp(YardAnchor,L1Return,180f);return true;}
            if(!link.sun.State.crossed){Notice="Walk through the north gate first.";return false;}
            State.visited=true;link.NorthWarp(InnerAnchor,L2Entry,0f);return true;
        }
        if(Inner&&Near(latchFoot,1.14f))
        {
            if(back||State.released)return false;
            State.released=true;Notice="The clamp lifted. Its matching jaw is visible from the model table.";
            Paint();return true;
        }
        if(!Inner&&Near(modelFoot,1.27f))
        {
            if(!State.released){jam=.37f;Notice="The far jaw still holds the beam.";return false;}
            if(Moving||BridgeOccupied)return false;
            int n=State.notch+(back?-1:1);
            if(n<0||n>2){Notice="End of the guide. Try the other direction.";return false;}
            from=picture;goal=n;blend=0;Moving=true;
            Notice="The timber follows the same guide in both galleries.";
            Paint();return true;
        }
        return false;
    }
    public void Animate(float dt)
    {
        if(jam>0){jam=Mathf.Max(0,jam-dt);Paint();}
        if(!Moving)return;
        blend=Mathf.Clamp01(blend+dt/.55f);
        picture=Mathf.Lerp(from,goal,Mathf.SmoothStep(0,1,blend));
        if(blend>=1f){Moving=false;State.notch=goal;Notice=goal==1?
             "Both seats caught the timber.":"The beam overran the seat; the guard is still shut.";}
        Paint();
    }
    void Paint()
    {
        float maladjust=Mathf.Abs(picture-1);
        float lockOpen=State.released?1:0;
        clamp.localRotation=Quaternion.Euler(0,0,lockOpen*51f);
        witness.localRotation=clamp.localRotation;
        float bump=Mathf.Sin(jam/.37f*Mathf.PI)*.045f;
        var s=scaleBeam.localPosition;s.x=.68f*(picture-1)+bump;scaleBeam.localPosition=s;
        var t=upperBeam.localPosition;t.x=(picture-1)*1.33f;t.y=-.50f*maladjust;upperBeam.localPosition=t;
        upperBeam.localRotation=Quaternion.Euler(0,maladjust*13f,0);
        Seated=State.released&&!Moving&&State.notch==1&&Mathf.Abs(t.x)<.025f&&Mathf.Abs(t.y)<.025f;
        bridge.enabled=Seated;
        trackGate.gameObject.SetActive(!Seated);
        farGate.gameObject.SetActive(!Seated);
        sideGate.gameObject.SetActive(!State.crossed);
        Physics.SyncTransforms();
    }
    public void Step(Vector3 world,float dt)
    {
        if(link.glass.player.isGrounded)grav=-1.5f;
        grav=Mathf.Max(-12,grav-18*dt);
        link.glass.player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1)*3.2f+Vector3.up*grav)*dt);
        var p=link.Body.position;
        if((Inner&&p.y<7.36f)||(!Inner&&p.y<3.48f)){Falls++;link.Recover();return;}
        // Count only a supported crossing into the far bank, never a restored checkpoint or door entry.
        if(Inner&&Seated&&p.z>=75.27f&&p.y>8.16f&&Mathf.Abs(p.x-124f)<1.12f&&!State.crossed)
        {State.crossed=true;Notice=link.desk?"The tabletop’s side gate has opened back in the north museum.":"The short side door is free.";Paint();}
    }
}
