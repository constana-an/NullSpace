using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4FFacadeFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4f-film")>=0;
    void P4FFacadeView(string qa,P3LSheetProofFrames f,string stage)
    {
        var room=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer One(string n)=>room.Single(r=>r.name==n);
        var drawn=One("One complete drawing folds over the actual worktable");
        var desk=One("The actual reachable edge of the solid working table");
        var lamp=One("Same spun brass lamp at workshop scale");
        var heel=One("P4F folded heel meets the actually drawn base edge");
        var hardware=One("P4E return working negative-space latch");
        var actual=room.Where(r=>r.name is "Original red lintel remains the way back" or
            "The same red gate casing alongside the original hinge" or "Moving door leaf, not a camera effect").ToArray();
        var sides=room.Where(r=>r.name is "Left hardwood model sill frames old furniture" or "Left roof header shows old plywood grain" or
            "East roof undercut interrupts the plain facade" or "Heavy cream roof strip still belongs to the door" or
            "Partial original long canopy, left side laid open" or "Exposed oblique west wing retains a continuous roof edge").ToArray();
        var candidate=room.Where(r=>r.name.StartsWith("P4F ",StringComparison.Ordinal)).ToArray();
        var leftInteriorDoor=room.Where(r=>r.name.StartsWith("SM_MC_L0_G01_A_",StringComparison.Ordinal)&&!r.name.Contains("Stud")||
            r.name.StartsWith("L0 G01 split lacquer post",StringComparison.Ordinal)||r.name=="L0 G01 head raised edge").ToArray();
        var rightInteriorDoor=room.Where(r=>r.name.StartsWith("SM_MC_L0_G1E_B_",StringComparison.Ordinal)&&!r.name.Contains("Stud")).ToArray();
        EndNeed(candidate.Length==5&&sides.Length==6&&actual.Length==4&&leftInteriorDoor.Length==6&&rightInteriorDoor.Length==3&&
            sides.All(r=>!r.enabled)&&candidate.All(r=>r.enabled),"same audited three actual portals and five folded skin pieces; not moving original camera");
        (int primary,int left,int right,int light,int table,int oldPaper) Read()=>(f.MaskTogether(actual),f.MaskTogether(leftInteriorDoor),
            f.MaskTogether(rightInteriorDoor),f.Mask(lamp),f.Mask(desk),f.Mask(drawn));
        string p=Path.Combine(qa,stage);
        (int primary,int left,int right,int light,int table,int oldPaper) before;
        var settings=Eyes.transform.rotation;var here=Eyes.transform.position;var feet=Body.position;
        try{
            foreach(var r in candidate)r.enabled=false;foreach(var r in sides)r.enabled=true;
            before=Read();
            f.Still(p+"-p4e-exact-same-eye.jpg");
        }finally{
            foreach(var r in candidate)r.enabled=true;foreach(var r in sides)r.enabled=false;
        }
        var after=Read();int join=f.Mask(heel),grip=f.Mask(hardware);
        f.Still(p+"-p4f-exact-same-eye.jpg");
        bool compare=stage[0]=='0'&&stage[1]=='1';
        string line=FormattableString.Invariant(
             $"{stage} eyes {here:F4}, feet {feet:F4}, yaw {Body.eulerAngles.y:F3}; exact native lens {f.Fov}. P4E actual exit/inner left/inner right/lamp/table/page {before.primary}/{before.left}/{before.right}/{before.light}/{before.table}/{before.oldPaper}; P4F {after.primary}/{after.left}/{after.right}/{after.light}/{after.table}/{after.oldPaper}; folded board heel {join}px, small original door latch {grip}px.\n");
        if(compare){
            bool framing=after.primary>=Math.Max(900,before.primary*.88f)&&
                after.left+after.right<.36f*(before.left+before.right)&&
                join>=100&&after.oldPaper>=before.oldPaper*.91f;
            bool retained=after.light>=before.light*.92f&&after.table>=before.table*.92f;
            bool nearIdentification=after.light>=30&&after.table>=30;
            line+="FIRST WIDE OUTLINE GATE: "+(framing?"PASS: only the intended doorway dominates; original drawing still visible.":"REVIEW FAIL: the old outline or window doors still compete.")+
               (retained?" The former desk/lamp sight remains.":" Former desk/lamp sight was weakened.")+"\n";
            line+="STRICT WORKSHOP RECOGNITION FROM FIRST TURN: "+(nearIdentification?"candidate hardware measures above minimum (not attention evidence).":"REVIEW FAIL: retained old lamp/table are still tiny, so the viewer has not necessarily recognized the old workshop at this distance.")+"\n";
        }
        File.AppendAllText(Path.Combine(qa,"p4f-facade-proof.txt"),line);
        EndNeed(f.Fov==64&&Vector3.Distance(here,Eyes.transform.position)<.0001f&&
           Quaternion.Angle(settings,Eyes.transform.rotation)<.002f&&Vector3.Distance(feet,Body.position)<.0001f,
           "no camera position or route manipulation in the three exact native A/B pairs");
        if(stage.StartsWith("03",StringComparison.Ordinal)){
            EndNeed(after.primary>=1000&&grip>=950&&after.oldPaper>=before.oldPaper*.86f&&after.light>=30,
              "outside redesign cannot hide the original returning workspace and known actual latch at the old close eye");
        }
    }
}
