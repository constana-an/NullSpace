using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4GDeskFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4g-film")>=0;
    // Test-only evaluation of two actual alternate places the current controller can walk to.
    // This is not an automated cue or camera transition in the actual playable chapter and
    // never enters the footage of the approved original route.
    void P4GStudyOrdinaryTablePositions(string qa)
    {
        var res=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
        var inside=beyond.exactStudio.GetComponentsInChildren<MeshRenderer>(true);
        var workspace=inside.Where(r=>r.name.StartsWith("Same spun brass lamp at workshop scale",StringComparison.Ordinal)||
            r.name is "L0 mast" or "L0 hinged arm" or "L0 weighted lamp foot" or "The actual reachable edge of the solid working table" or
            "Work-worn stretcher ends inside actual supports" or "Solid end bearer gives workbench real obstruction" or
            "Real wider lower shoe follows the foot" or "Square oak apron beneath the top" or "One drawer front, intentionally closed").ToArray();
        var chair=res.Single(r=>r.name=="Deep turned seat below the table height");
        var back=res.Single(r=>r.name=="P3V bent oak back joins the single original turned seat");
        var lower=res.Single(r=>r.name=="P3V visible lower walking surface continues below the actual outside bench");
        var exit=res.Where(r=>r.name is "Original red lintel remains the way back" or "The same red gate casing alongside the original hinge" or
            "Moving door leaf, not a camera effect").ToArray();
        var note=new System.Collections.Generic.List<string>();
        using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"p4g-extra-test-not-in-the-playable-sequence"));
        int n=0;
        foreach(var pos in new[]{VEnd(-6.10f,-.24f,-13.02f),VEnd(-4.8f,-.24f,-11.70f)}){
            EndTo(pos);n++;
            EndNeed(Physics.Raycast(Body.position+Vector3.up*.63f,Vector3.down,out var under,.82f,1<<ModelCityBeyond.ArtLayer)&&
                under.transform==beyond.mat&&beyond.State.finished,"ordinary mat and no scene warp at alternate review feet");
            RegisterAim(153.6f,23.9f);
            int stool=f.MaskTogether(new[]{chair,back}),bottom=f.Mask(lower);
            f.Still(Path.Combine(qa,$"p4g-study-{n}-same-eye-forward.jpg"));
            var towards=VEnd(-1.37f,1.04f,-1.7f)-Eyes.transform.position;
            RegisterAim(Mathf.Atan2(towards.x,towards.z)*Mathf.Rad2Deg,-Mathf.Atan2(towards.y,new Vector2(towards.x,towards.z).magnitude)*Mathf.Rad2Deg);
            int figure=f.MaskTogether(workspace),door=f.MaskTogether(exit);
            f.Still(Path.Combine(qa,$"p4g-study-{n}-same-eye-turn.jpg"));
            note.Add(FormattableString.Invariant($"Unshipped walking-angle experiment {n}, actual feet {Body.position:F4} and existing mat; forward chair/floor {stool}/{bottom}px, then ordinary turn to the SAME room aim, true workstation/door {figure}/{door}px. FOV {f.Fov}. No new trigger or move in the ordinary route."));
        }
        File.WriteAllLines(Path.Combine(qa,"p4g-alternative-walk-study.txt"),note);
    }

    void P4GDeskSilhouette(string qa,P3LSheetProofFrames f,string stage)
    {
        var model=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
        var o=beyond.exactStudio.GetComponentsInChildren<MeshRenderer>(true);
        var current=model.Where(r=>r.name.StartsWith("P4G ",StringComparison.Ordinal)).ToArray();
        var old=model.Where(r=>r.name.StartsWith("Model face west true endgrain strip ",StringComparison.Ordinal)||r.name is
          "Lower model cut at seated desk height on the left" or "Full inner left door pier of the south model wall" or
          "P4F shortened real sill and header on the old shelf"||r.name=="Revealed thick blade edge, darker than the cut sheet"&&r.bounds.center.x>227.05f&&r.bounds.center.x<227.18f).ToArray();
        var lamp=o.Where(r=>r.name.StartsWith("Same spun brass lamp at workshop scale",StringComparison.Ordinal)||r.name is
          "L0 mast" or "L0 hinged arm" or "L0 weighted lamp foot" or "Copper lamp hinge tab shared scale").ToArray();
        var desk=o.Where(r=>r.name is "The actual reachable edge of the solid working table" or
          "Work-worn stretcher ends inside actual supports" or "Solid end bearer gives workbench real obstruction" or
          "Real wider lower shoe follows the foot" or "Square oak apron beneath the top" or "One drawer front, intentionally closed" or
          "Rail pull set into the actual drawer" or "Raked colour on the true cut, not on the open floor").ToArray();
        var otherFrames=o.Where(r=>r.name.StartsWith("SM_MC_L0_G01_A_",StringComparison.Ordinal)&&!r.name.Contains("Stud")||
          r.name.StartsWith("SM_MC_L0_G1E_B_",StringComparison.Ordinal)&&!r.name.Contains("Stud")||
          r.name.StartsWith("L0 G01 split lacquer post",StringComparison.Ordinal)||r.name=="L0 G01 head raised edge").ToArray();
        var real=model.Where(r=>r.name is "Original red lintel remains the way back" or "The same red gate casing alongside the original hinge" or
          "Moving door leaf, not a camera effect").ToArray();
        var laidDrawing=model.Single(r=>r.name=="One complete drawing folds over the actual worktable");
        var mast=lamp.Single(r=>r.name=="L0 mast");
        var arm=lamp.Single(r=>r.name=="L0 hinged arm");
        var shade=lamp.Single(r=>r.name=="Same spun brass lamp at workshop scale");
        var legs=desk.Where(r=>r.name=="Solid end bearer gives workbench real obstruction").ToArray();
        var latch=model.Single(r=>r.name=="P4E return working negative-space latch");
        EndNeed(current.Length==3&&old.Length==8&&current.All(r=>r.enabled)&&old.All(r=>!r.enabled)&&
          real.Length==4&&otherFrames.Length==9&&lamp.Length>=7&&desk.Length>=8&&legs.Length==2,
          "original connected studio furniture and architectural scene, not proxies");
        var savedFeet=Body.position;var savedEye=Eyes.transform.position;var savedHeading=Eyes.transform.rotation;
        (int together,int lamp,int table,int legs,int shade,int mast,int trueDoor,int others,int drawing,int latch) Read()=>
          (f.MaskTogether(lamp.Concat(desk).ToArray()),f.MaskTogether(lamp),f.MaskTogether(desk),f.MaskTogether(legs),f.Mask(shade),f.Mask(mast),
          f.MaskTogether(real),f.MaskTogether(otherFrames),f.Mask(laidDrawing),f.Mask(latch));
        (int together,int lamp,int table,int legs,int shade,int mast,int trueDoor,int others,int drawing,int latch) before;
        var thinParts=new[]{mast,arm};
        (int faint,int definite) beforeArm;
        string p=Path.Combine(qa,"p4g-"+stage);
        try{
            foreach(var r in current)r.enabled=false;foreach(var r in old)r.enabled=true;
            before=Read();
            beforeArm=f.NativeAppearanceDifference(thinParts);
            f.Still(p+"-p4f-exact.jpg");
        }finally{foreach(var r in old)r.enabled=false;foreach(var r in current)r.enabled=true;}
        var after=Read();var afterArm=f.NativeAppearanceDifference(thinParts);f.Still(p+"-p4g-exact.jpg");
        var a=Eyes.WorldToViewportPoint(shade.bounds.center);var b2=Eyes.WorldToViewportPoint(legs[0].bounds.center);
        string Text((int together,int lamp,int table,int legs,int shade,int mast,int trueDoor,int others,int drawing,int latch) x)
           =>FormattableString.Invariant($"{x.together}/{x.lamp}/{x.table}/{x.legs}/{x.shade}/{x.mast}/{x.trueDoor}/{x.others}/{x.drawing}/{x.latch}");
        string line=FormattableString.Invariant(
          $"{stage} eye {savedEye:F4}, feet {savedFeet:F4}, yaw {Body.eulerAngles.y:F3}, FOV {f.Fov}. Combined/lamp/table/legs/shade/mast/mainDoor/innerDoor/drawing/latch px: P4F {Text(before)} -> P4G {Text(after)}. Original head/leg spacing {Vector2.Distance(new Vector2(a.x*900,a.y*506),new Vector2(b2.x*900,b2.y*506)):F2}px in this frame. Actual unmasked mast+arm contribution through old acrylic (at least 2 / 8 RGB levels): {beforeArm.faint}/{beforeArm.definite} -> {afterArm.faint}/{afterArm.definite}.\n");
        if(stage.StartsWith("01",StringComparison.Ordinal)){
            bool bodyGain=after.together>=before.together+70&&after.legs>=before.legs+40&&
               after.lamp>=before.lamp*.95f&&afterArm.definite>=beforeArm.definite*.9f&&after.trueDoor>=before.trueDoor*.94f&&after.others<=40&&after.drawing>=before.drawing*.95f;
            line+="TRUE WORKSTATION OUTLINE GATE: "+(bodyGain?"PASS: significantly more of the unchanged original tabletop and supports are exposed; native visible contribution of the arm/stem is preserved, not necessarily prominent; no additional red exits.":"REVIEW FAIL: original supports, lamp, old door or paper did not meet the same-view visibility check.")+"\n";
            line+="At this distance render masks are not proof of viewer recognition; see the actual full frame, not a crop.\n";
        }
        File.AppendAllText(Path.Combine(qa,"p4g-desk-silhouette.txt"),line);
        EndNeed(f.Fov==64&&Vector3.Distance(savedFeet,Body.position)<.0001f&&Vector3.Distance(savedEye,Eyes.transform.position)<.0001f&&
                 Quaternion.Angle(savedHeading,Eyes.transform.rotation)<.002f,"ordinary original route and camera, exact before/after pose");
        if(stage.StartsWith("03",StringComparison.Ordinal))
            EndNeed(after.trueDoor>1000&&after.latch>=950&&after.lamp>=before.lamp*.85f,"near real door and used old latch remain recognizable and reachable");
    }
}
