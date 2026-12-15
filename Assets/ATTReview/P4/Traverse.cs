using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class ATTP4 {
    internal Action<string> Shot9;
    int tick,ebbStart;
    string section;
    bool visit;
    RenderTexture viewRT;
    readonly Dictionary<string,string> spots=new Dictionary<string,string>();
    readonly List<string> timings=new List<string>{"route,step,tick,seconds,x,y,z,point,falls,hints"};
    readonly List<string> actions=new List<string>{"route,tick,section,input,expected,point"};
    string RouteName=>visit?"Visit":"Main";
    void Evidence(string id,string json,bool before){
        if(!review)return;
        spots[RouteName+"-"+id]=json;
    }
    void Require(bool ok,string label){
        if(!ok)throw new Exception("ATT_P4_FAIL "+section+" "+label+" z="+zone+" t="+tick+" p="+Feet.ToString("F2")+" g="+actor.GroundCollider+" point="+w.point+" notice="+notice);
    }
    void Log(string label){
        section=label;
        var p=Feet;
        timings.Add(FormattableString.Invariant($"{RouteName},{label},{tick},{tick/60f:F2},{p.x:F3},{p.y:F3},{p.z:F3},{w.point},{falls},0"));
        Debug.Log("ATT_P4_STEP "+RouteName+" "+label+" "+tick+" "+p.ToString("F2")+" "+w.point);
    }
    void Tick4(Vector2 d){
        tick++;Sim(d,1f/60);
        Require(falls==0&&ship.Recoveries==0&&space.Recoveries==0,"rescue");
    }
    int previous9=-30;
    void Hit(Press k=Press.E,bool expected=true){
        if(nine){
            while(tick>=previous9&&tick-previous9<13)Tick4(Vector2.zero);
            previous9=tick;
        }
        bool ok=Action4(k);actions.Add($"{RouteName},{tick},{section},{k},{expected},{w.point}");
        Require(expected==ok,"key "+k+" want="+expected);
    }
    IEnumerable<int> Journey(bool side){
        visit=side;tick=falls=0;replay=false;Restore4(Fresh9());if(nine){quiet=visit;previous9=-30;}
        var E=Press.E;var Q=Press.Q;var F=Press.F;var G=Press.G;var Space=Press.Space;
        IEnumerable<int> Hold(float t,float? angle=null,float? tilt=null,float run=0){
            for(int j=0;j<Mathf.RoundToInt(t*60);j++){
                if(angle.HasValue)yaw=Mathf.MoveTowardsAngle(yaw,angle.Value,3);
                if(tilt.HasValue)pitch=Mathf.MoveTowards(pitch,tilt.Value,1.5f);
                Tick4(new Vector2(0,run));yield return tick;
            }
        }
        IEnumerable<int> Walk(Vector3 p,float? look=null,float tilt=10,bool ease=true){
            float heading=look??Direction(p-Feet);
            float prev=10000;int blocked=0,foldSteps=0;
            for(int j=0;j<3700;j++){
                var d=p-Feet;d.y=0;
                if(d.magnitude<(ease?.083f:.2f))break;
                yaw=Mathf.MoveTowardsAngle(yaw,heading,3.25f);pitch=Mathf.MoveTowards(pitch,tilt,1.7f);
                var local=Quaternion.Euler(0,-yaw,0)*d;
                Tick4(new Vector2(local.x,local.z)*(ease?1.52f:3));yield return tick;
                blocked=d.magnitude>prev-.001f?blocked+1:0;prev=d.magnitude;
                if(nine&&space.Folding9){Require(++foldSteps<=80,"fold timeout");blocked=0;continue;}
                if(blocked>=48){
                    string nearby="";
                    foreach(var col in Physics.OverlapSphere(Feet+Vector3.up*.74f,1.24f))nearby+=col.name+",";
                    Require(false,"blocked "+p+" near "+nearby);
                }
            }
            if(!ease)yield break;
            foreach(int n in Hold(.27f,heading,tilt))yield return n;
            Vector3 gap=Feet-p;gap.y=0;
            Require(gap.magnitude<.24f,"target "+p);
        }
        IEnumerable<int> Path(params Vector3[] points){
            foreach(var p in points)foreach(int t in Walk(p))yield return t;
        }
        IEnumerable<int> Local(Vector3 origin,params Vector3[] points){
            foreach(var p in points)foreach(int t in Walk(origin+p))yield return t;
        }
        Log("Home");foreach(int t in Hold(.65f))yield return t;
        var route=Promenade();
        for(int j=2;j<route.Length;j++)foreach(int t in Walk(route[j]))yield return t;
        foreach(int t in Path(P(-203,3.3f,2),P(-200,3.3f,4)))yield return t;
        Log("Cafe");
        var a=Quaternion.LookRotation(cafe.wheel.position-eye.transform.position).eulerAngles;
        foreach(int t in Hold(1.4f,a.y,Mathf.DeltaAngle(0,a.x)))yield return t;
        Hit();foreach(int t in Hold(2.3f,90,11))yield return t;
        Require(cafe.Raised,"cafe");
        foreach(int t in Path(P(-190,3.3f,4),P(-128,3.3f,4),P(-128,1.8f,38.6f)))yield return t;
        Log("Lock");
        foreach(int t in Local(Dock,P(-1.11f,1.8f,-7.82f)))yield return t;
        Hit(Q);foreach(int t in Hold(2.8f,0,15))yield return t;
        foreach(int t in Local(Dock,P(-3.11f,0,-7.16f),P(-3.11f,0,3.45f),P(-1.01f,0,4.58f),P(-1.05f,0,7.57f)))yield return t;
        Hit();foreach(int t in Hold(.6f,-78,24))yield return t;
        if(visit){
            Log("Salt");
            foreach(int t in Local(Dock,P(-1,0,12.91f)))yield return t;
            Hit();foreach(int t in Local(Dock,P(-1,0,16)))yield return t;
            Require(w.salt,"garden");
        }
        Log("Winch");
        foreach(int t in Local(Dock,P(-1,0,3.53f),P(-3.1f,0,3.48f),P(-3.1f,0,-7.57f),P(-1.12f,0,-7.74f)))yield return t;
        Hit();foreach(int t in Hold(2.8f,0,16))yield return t;
        foreach(int t in Local(Dock,P(1.01f,0,-7.71f)))yield return t;
        Hit();foreach(int t in Hold(2.6f,4,20))yield return t;
        foreach(int t in Local(Dock,P(2.32f,0,-7.36f),P(2.32f,0,-1.45f)))yield return t;
        Hit();foreach(int t in Hold(2.85f,83,10))yield return t;
        foreach(int t in Local(Dock,P(5.57f,0,-1.37f),P(5.6f,0,-2.73f)))yield return t;
        Hit();foreach(int t in Hold(.62f,180,26))yield return t;
        if(visit){
            Log("Ladder");Hit();foreach(int t in Hold(1.6f))yield return t;
            Require(Feet.y<2,"ladder down");Hit();foreach(int t in Hold(1.6f))yield return t;
        }
        foreach(int t in Local(Dock,P(5.32f,0,-.06f)))yield return t;
        IEnumerable<int> Join(){
            foreach(int t in Hold(.7f,0,2))yield return t;
            if(ship.Gate9){Hit();foreach(int t in Hold(.3f))yield return t;}
            Log("Waterline");Shot9?.Invoke("01-Low");Hit(F,false);
            Hit(Q);foreach(int t in Hold(.4f))yield return t;
            Shot9?.Invoke("01-Level");
            Hit(F);foreach(int t in Hold(.45f))yield return t;
            Shot9?.Invoke("02-Aligned");Hit();
        }
        if(!nine){Hit();if(visit)Hit(F);}
        else if(visit){Hit();Hit(F,false);}
        else foreach(int t in Join())yield return t;
        int identity=ship.hull.GetInstanceID();
        for(int k=0;k<(visit?2:1);k++){
            Log(visit&&k==0?"Alley":"Canal");
            foreach(int t in Local(Dock,P(5.41f,0,-1.3f),P(2.32f,0,-1.3f)))yield return t;
            Hit();foreach(int t in Hold(9,0,5,1))yield return t;
            Require(ship.BerthHigh&&identity==ship.hull.GetInstanceID(),"one boat");
            if(visit&&k==0){
                Require(w.alley&&Near(Wrong+P(0,.82f,10),1),"wrong port");
                Hit(E,false);foreach(int t in Hold(9,180,5,-1))yield return t;
                Hit();foreach(int t in Local(Dock,P(5.41f,0,-1.3f),P(5.32f,0,-.06f)))yield return t;
                if(nine){foreach(int t in Join())yield return t;}else Hit(F);
            }
        }
        Require(!w.alley&&Near(Balcony+P(0,.82f,10),1),"fourth floor");
        if(nine)Shot9?.Invoke("02-Berth");
        Hit();foreach(int t in Hold(.44f,0,9))yield return t;
        foreach(int t in Path(P(-80,12.3f,76),P(-80,12.3f,85.25f)))yield return t;
        Log("Pools");
        Hit();foreach(int t in Walk(Pool+P(0,0,3)))yield return t;
        Hit();foreach(int t in Hold(2.6f,0,16))yield return t;
        foreach(int t in Walk(Pool+P(0,0,9)))yield return t;
        Hit();foreach(int t in Hold(2.65f,13,24))yield return t;
        Hit(F);foreach(int t in Hold(1.6f))yield return t;
        foreach(int t in Path(P(-80,15.3f,107),P(-68,15.3f,107),P(-44,3.3f,107),P(-40,3.3f,107)))yield return t;
        if(visit){
            Log("Lift");
            foreach(int t in Walk(Lift))yield return t;
            Hit();Hit();foreach(int t in Hold(4.42f,270,3))yield return t;
            Require(w.up&&Feet.y>15,"lift up");
            foreach(int t in Path(P(-47,15.3f,99),Lift+Vector3.up*12))yield return t;
            Hit();foreach(int t in Hold(4.42f,0,5))yield return t;
            Require(!w.up&&State(3).box,"lift down");
            foreach(int t in Walk(P(-40,3.3f,107)))yield return t;
        }
        Log("Port");
        foreach(int t in Walk(Port+P(-2.45f,0,-6.1f),19,-18))yield return t;
        foreach(int t in Hold(.65f,20,-18))yield return t;
        Hit();foreach(int t in Hold(1.98f,38,-11))yield return t;
        Hit();foreach(int t in Hold(1.94f,16,5))yield return t;
        Hit(Q);Hit(F);foreach(int t in Hold(3,10,9))yield return t;
        foreach(int t in Local(Port,P(-5.62f,0,-6),P(-5.62f,0,6),P(0,0,6)))yield return t;
        Hit();foreach(int t in Hold(3.3f,90,9))yield return t;
        foreach(int t in Path(Port+P(6.62f,3,6),P(0,6.3f,121),Bay+P(0,0,-3.7f)))yield return t;
        Log("Bay");Hit();Hit(Q);Hit(F);
        foreach(int t in Hold(1.65f,0,12))yield return t;
        if(nine){
            foreach(int t in Hold(.55f,44,10))yield return t;
            Hit(Space);foreach(int t in Hold(.86f))yield return t;
            Require(!State(5).bridge,"bridge out of view");
            foreach(int t in Hold(.62f,0,11))yield return t;
            Shot9?.Invoke("03-Sight");
            foreach(int t in Hold(.73f,0,11))yield return t;
            Require(State(5).bridge,"bridge in sight");Shot9?.Invoke("04-Bridge");
        }else {Hit(Space);foreach(int t in Hold(1.25f,0,10))yield return t;}
        if(visit){
            foreach(int t in Walk(Bay+P(0,0,12)))yield return t;
            foreach(int t in Hold(1.5f))yield return t;
            foreach(int t in Walk(Bay+P(0,0,6)))yield return t;
            foreach(int t in Hold(.5f))yield return t;
            Require(!State(5).crossed&&State(5).bridge,"return");
        }
        foreach(int t in Walk(P(0,6.3f,164)))yield return t;
        Require(State(5).crossed,"church");
        if(visit){
            Log("Laundry");
            foreach(int t in Path(P(-14,6.3f,164),P(-14,6.3f,163.2f)))yield return t;
            Hit();foreach(int t in Hold(1.5f,180,2))yield return t;
            foreach(int t in Path(P(-14,6.3f,164),P(0,6.3f,164)))yield return t;
        }
        Log("Church");
        foreach(int t in Path(P(30,6.3f,164),P(30,6.3f,84),P(95,6.3f,84),P(148,24,84),Canal))yield return t;
        Log("Loop");
        if(nine){
            foreach(int t in Hold(.8f,37,-5))yield return t;
            Shot9?.Invoke("05-Inlet");
        }
        for(int j=1;j<=4;j++)foreach(int t in Walk(Canal+ATTP3.Corner(j)+P(j==4?.67f:0,0,0)))yield return t;
        Require(State(6).tabs==7,"plates");
        if(nine){
            foreach(int t in Hold(.67f,291,-21))yield return t;
            foreach(int t in Hold(Mathf.Repeat(2f-space.Time9,4f)))yield return t;
            Shot9?.Invoke("05-Return");
            foreach(int t in Hold(.66f,291,-39))yield return t;
            Shot9?.Invoke("05-Pier");
            foreach(int t in Hold(2.7f,285,-33))yield return t;
        }
        if(visit){
            Hit();foreach(int t in Hold(.65f))yield return t;
            Hit(Q);foreach(int t in Hold(.65f))yield return t;
        }
        Hit(F);foreach(int t in Hold(.55f))yield return t;
        Hit();foreach(int t in Hold(.57f))yield return t;
        Log("Tower");Hit();Hit(Q);Hit(Space);
        IEnumerable<int> Stairs(int a,int b){
            int sign=a<b?1:-1;
            for(int j=a;j!=b+sign;j+=sign)foreach(int t in Walk(Turn(j),null,13,j==b))yield return t;
        }
        foreach(int t in Stairs(0,Count/2))yield return t;
        Log("Link");
        if(nine){
            Hit(F,false);
            foreach(int t in Walk(Coast(10,23),Direction(Axis),-9))yield return t;
            Shot9?.Invoke("06-Up");
            foreach(int t in Walk(Tideglass.ShoreDoor))yield return t;
            Require(Mathf.Abs(Feet.y-25.4f)<.12f,"shore rise");Log("ShoreDoor");
        }
        Hit(F);foreach(int t in Hold(.7f,Direction(-Axis),nine?21:1))yield return t;
        if(nine){
            Shot9?.Invoke("07-Down");Hit(Space,false);
            foreach(int t in Path(Coast(381.1f,-3),Tideglass.SeaWheel))yield return t;
            Log("SeaLens");Require(Mathf.Abs(Feet.y+5.4f)<.12f,"sea slope");
            foreach(int t in Hold(.38f,Direction(-Axis),-15))yield return t;
            Shot9?.Invoke("08-Lens");
        }
        Hit(Space);Hit();Hit(Q);Hit(Space);
        if(nine)Shot9?.Invoke("09-Match");
        foreach(int t in Hold(.84f))yield return t;
        if(nine){
            Hit(F,false);
            foreach(int t in Path(Coast(374,-5.4f),Tideglass.SeaStart))yield return t;
            Log("SeaReturn");
        }
        Hit(F);foreach(int t in Hold(.5f))yield return t;
        if(nine)foreach(int t in Path(Coast(10,23),Turn(Count/2)))yield return t;
        foreach(int t in Stairs(Count/2,0))yield return t;
        foreach(int t in Walk(Landing,Direction(Axis),12))yield return t;
        foreach(int t in Hold(1.38f,Direction(Axis),12))yield return t;
        Log("Ebb");ebbStart=tick;Hit(G);
        foreach(int t in Hold(32.2f))yield return t;
        Require(Tower.dry&&!flood.gameObject.activeSelf,"ebb");
        Log("Descent");
        foreach(int t in Stairs(0,Count))yield return t;
        foreach(int t in Walk(Coast(12,10)))yield return t;
        foreach(int t in Walk(Coast(94,-29)))yield return t;
        Log("Town");
        foreach(int t in Walk(Coast(200,-29)))yield return t;
        foreach(int t in Walk(Coast(383.85f,-30)))yield return t;
        Log("Last");Hit();foreach(int t in Hold(2.4f))yield return t;
        Require(w.completed&&w.point=="End"&&w.salt==side&&w.laundry==side&&w.cage==side,"ending");
        Log("Done");
    }
    public void Check4(){
        review=true;Init4();
        try{
            foreach(bool side in new[]{false,true})foreach(int t in Journey(side)){}
            Debug.Log("ATT_P4_ROUTES PASS spots="+spots.Count);
        }finally{OnDisable();}
    }
}
}
