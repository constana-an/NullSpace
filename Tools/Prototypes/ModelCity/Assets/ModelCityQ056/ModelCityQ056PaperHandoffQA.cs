using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4HRhythmFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4h-film")>=0;
    ModelCityPaperHandoffVisual P4HVisual()=>beyond.exactStudio.parent.GetComponentsInChildren<ModelCityPaperHandoffVisual>(true).Single();
    (MeshRenderer seat,MeshRenderer chair,MeshRenderer floor,MeshRenderer paper,MeshRenderer[] door,MeshRenderer[] desk) P4HProps()
    {
        var p=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
        var in0=beyond.exactStudio.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer R(string n)=>p.Single(x=>x.name==n);
        var desk=in0.Where(r=>r.name.StartsWith("Same spun brass lamp at workshop scale",StringComparison.Ordinal)||
            r.name is "L0 mast" or "L0 hinged arm" or "L0 weighted lamp foot" or "The actual reachable edge of the solid working table" or
            "Work-worn stretcher ends inside actual supports" or "Solid end bearer gives workbench real obstruction" or
            "Real wider lower shoe follows the foot" or "Square oak apron beneath the top" or "One drawer front, intentionally closed").ToArray();
        return (R("Deep turned seat below the table height"),R("P3V bent oak back joins the single original turned seat"),
            R("P3V visible lower walking surface continues below the actual outside bench"),
            R("One complete drawing folds over the actual worktable"),p.Where(r=>r.name is
                "Original red lintel remains the way back" or "The same red gate casing alongside the original hinge" or
                "Moving door leaf, not a camera effect").ToArray(),desk);
    }
    void P4HOriginalEdgePair(string qa,P3LSheetProofFrames f){
        var visual=P4HVisual();var p=P4HProps();Vector3 actual=Eyes.transform.position;Quaternion rot=Eyes.transform.rotation;
        (int chair,int floor,int paper) Read()=>(f.MaskTogether(new[]{p.seat,p.chair}),f.Mask(p.floor),f.Mask(p.paper));
        (int chair,int floor,int paper) before;
        try{
            visual.ForReview(false);before=Read();f.Still(Path.Combine(qa,"p4h-old-edge-before.jpg"));
        }finally{visual.ForReview(true);}
        var after=Read();f.Still(Path.Combine(qa,"p4h-old-edge-after.jpg"));
        EndNeed(Vector3.Distance(actual,Eyes.transform.position)<.0001f&&Quaternion.Angle(rot,Eyes.transform.rotation)<.002f&&f.Fov==64,
           "comparison at the original edge has the exact same actual eye");
        EndNeed(after.chair>=before.chair*.975f&&after.floor>=before.floor*.975f&&after.paper>=before.paper*.965f,
           "new drawing join cannot steal or cover the first scale view");
        File.WriteAllText(Path.Combine(qa,"p4h-two-beats.txt"),FormattableString.Invariant(
             $"FIRST SAME EYE (no controller replay substitution) {actual:F5}, lens {f.Fov}. P4G actual chair/lower floor/page {before.chair}/{before.floor}/{before.paper}; P4H {after.chair}/{after.floor}/{after.paper} px.\n"));
    }
    void P4HPhysicalTwoBeatWalk(string qa)
    {
        if(!P4HRhythmFilm)return;
        var visual=P4HVisual();var p=P4HProps();
        EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(VEnd(-1.62f,-.24f,-7.02f));EndTo(VEnd(-1.62f,0,-4.29f));
        using var film=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p4h-rhythm"));
        int originalDeaths=beyond.Falls;int crossed=0;float max=0f,span=0f,turnSpeed=0f;
        Vector3 firstEdge=Vector3.zero;
        const float dt=1f/48f;
        var trace=new System.Collections.Generic.List<string>{"frame,body,heading,pitch,max_trial_speed"};
        void Record(){
           trace.Add(FormattableString.Invariant($"{film.Count},\"{Body.position:F4}\",{Body.eulerAngles.y:F3},{pitch:F3},{max:F5}"));film.Frame();
        }
        void At(float yaw,float down){
            float y=Mathf.MoveTowardsAngle(Body.eulerAngles.y,yaw,96*dt);
            turnSpeed=Mathf.Max(turnSpeed,Mathf.Abs(Mathf.DeltaAngle(Body.eulerAngles.y,y))/dt);
            RegisterAim(y,Mathf.MoveTowards(pitch,down,62*dt));
        }
        void Hold(int n,float yaw,float down){
            for(int i=0;i<n*2;i++){At(yaw,down);Step(Vector3.zero,dt);if(i%2==0)Record();}
        }
        bool GroundedOnOldMat()=>Physics.Raycast(Body.position+Vector3.up*.70f,Vector3.down,out var hit,.87f,
            1<<ModelCityBeyond.ArtLayer)&&hit.transform==beyond.mat;
        void Walk(Vector3 to,float yaw,float down,float pace,bool returnLeg){
            int i;
            for(i=0;i<1100;i++){
                var d=to-Body.position;d.y=0;if(d.magnitude<.048f)break;
                var a=Body.position;At(yaw,down);
                Step(d.normalized*Mathf.Min(pace,d.magnitude*8.7f),dt);
                float adv=Vector3.Distance(a,Body.position);max=Mathf.Max(max,adv);
                if(returnLeg){span+=adv;crossed++;EndNeed(GroundedOnOldMat(),"both beats use the continuous old table mat, not the drawn crease");}
                if(i%2==0)Record();
                if(returnLeg&&P4IFilm&&film.Count%17==0&&i%2==0&&Body.eulerAngles.y>57&&Body.eulerAngles.y<88)
                    P4IAnglePair(qa,film,"walk-"+film.Count);
            }
            EndNeed(i<1100&&max<.12f&&Mathf.Abs(Body.position.y-to.y)<.15f&&beyond.Falls==originalDeaths,"the continuous old supported route keeps exact safe level");
        }
        RegisterAim(180,7);ModelCitySound.Begin("p4h-rhythm",24f);
        try{
            Hold(7,180,7);
            Walk(VEnd(-1.57f,-.24f,-7.62f),180,10,.93f,false);
            int preChair=film.MaskTogether(new[]{p.seat,p.chair});
            Hold(7,180,10);
            Walk(VEnd(-1.91f,-.24f,-16.14f),175,21.6f,.96f,false);
            Hold(12,175,21.6f);
            Walk(VEnd(-7.21f,-.24f,-15.95f),153.6f,23.9f,.86f,false);
            Hold(17,153.6f,23.9f);
            firstEdge=Body.position;P4IAnglePair(qa,film,"first");int chair=film.MaskTogether(new[]{p.seat,p.chair}),floor=film.Mask(p.floor);
            int firstDesk=film.MaskTogether(p.desk);
            film.Still(Path.Combine(qa,"p4h-beat-1-lower-chair-and-floor.jpg"));
            P4RWorkingView(qa,film,"original-first-chair-and-floor");P4SReadExterior(qa,film,"old-first-chair-and-floor");
            EndNeed(preChair<80&&chair>=4000&&floor>=11000&&GroundedOnOldMat(),
               "this is a complete first reveal of the real scale before asking for any return glance");
            // This capture uses an ordinary player-like turn while taking successive actual steps;
            // the ordinary game has no transition or aim code here.
            Walk(VEnd(-7.13f,-.24f,-15.58f),126,21,.55f,true);
            Walk(VEnd(-6.88f,-.24f,-14.87f),83,18,.65f,true);
            P4IAnglePair(qa,film,"m1");
            if(P4IFilm){
                var ori=Body.rotation;var local=Eyes.transform.localRotation;float oldDown=pitch;
                try{
                    RegisterAim(ori.eulerAngles.y-7f,oldDown);P4IAnglePair(qa,film,"m1-left");
                    RegisterAim(ori.eulerAngles.y+7f,oldDown);P4IAnglePair(qa,film,"m1-right");
                }finally{Body.rotation=ori;Eyes.transform.localRotation=local;pitch=oldDown;}
            }
            int join0=film.Mask(visual.registration);
            film.Still(Path.Combine(qa,"p4h-transition-the-actual-paper-join.jpg"));
            Walk(VEnd(-6.45f,-.24f,-13.83f),42,11,.71f,true);
            P4IAnglePair(qa,film,"m2");
            int join1=film.Mask(visual.registration);
            film.Still(Path.Combine(qa,"p4h-transition-late-ordinary-step.jpg"));
            P4RWorkingView(qa,film,"ordinary-late-step-before-second");
            Walk(VEnd(-6.08f,-.24f,-12.99f),20,5,.70f,true);
            Vector3 second=Body.position;
            var aim=VEnd(-1.37f,1.04f,-1.7f)-Eyes.transform.position;
            float yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,down=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
            Hold(20,yaw,down);
            P4IAnglePair(qa,film,"second");
            int desk=film.MaskTogether(p.desk),red=film.MaskTogether(p.door),secondFloor=film.Mask(p.floor);
            film.Still(Path.Combine(qa,"p4h-beat-2-the-original-desk-and-lamp.jpg"));
            var backing=Body.rotation;var eye=Eyes.transform.localRotation;
            int angles=0;
            foreach(float delta in new[]{-7f,7f}){
                RegisterAim(yaw+delta,down);
                if(film.MaskTogether(p.desk)>=570)angles++;
            }
            Body.rotation=backing;Eyes.transform.localRotation=eye;pitch=down;
            var cueGate=Math.Max(join0,join1)>=90?"visible real seam without UI":"review: registration not sufficiently apparent in two movement views";
            File.AppendAllText(Path.Combine(qa,"p4h-two-beats.txt"),FormattableString.Invariant(
                $"Joined real-walking capture: pre-edge chair {preChair}px; beat 1 {firstEdge:F4} chair/floor/desk {chair}/{floor}/{firstDesk}; beat 2 {second:F4} original desk/red frame/lower floor {desk}/{red}/{secondFloor}. Actual walking between {span:F3}m, {crossed} supported simulation steps, max physical step {max:F5}m and max head yaw increment speed {turnSpeed:F2} deg/s. Two off-aim check angles {angles}/2.\n"));
            File.AppendAllText(Path.Combine(qa,"p4h-two-beats.txt"),$"Middle old paper join masks {join0}/{join1}px: {cueGate}. This shows a viable route, not that any user chose to turn. No automatic camera/action in play.\n");
            File.WriteAllLines(Path.Combine(qa,"p4h-continuous-frame-trace.csv"),trace);
            EndNeed(crossed>=47&&span>2.85f&&span<3.85f&&turnSpeed<97f&&GroundedOnOldMat()&&
               firstDesk<desk*.34f&&desk>=620&&red>2400&&p.door.Length==4&&angles>=1&&originalDeaths==beyond.Falls,
               "the two established feet, walking turns and real workshop must remain intact; no fake guide or pose cut");
            P4RPhysicalContinuations(qa,film);
        }finally{ModelCitySound.End();}
    }
}
