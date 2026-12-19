using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    void DeskNeed(bool b,string why){if(!b)throw new InvalidOperationException("Q08: "+why);}
    void DeskTo(float x,float y,float z)
    {
        var t=new Vector3(x,y,z);int steps, a=desk.Falls,b=sun.Recoveries,c=northGallery.Falls;
        for(steps=0;steps<850;steps++){
            var d=t-Body.position;d.y=0;if(d.magnitude<.052f)break;
            var before=Body.position;Step(d.normalized*Mathf.Min(1,d.magnitude*10),.02f);
            DeskNeed(Vector3.Distance(before,Body.position)<.185f,"Unexpected warp during ordinary walk to "+t);
        }
        for(int i=0;i<8;i++)Step(Vector3.zero,.02f);
        DeskNeed(steps<850&&Math.Abs(Body.position.y-y)<.16f&&desk.Falls==a&&sun.Recoveries==b&&northGallery.Falls==c,
            "physical walk to "+t.ToString("F4")+" actual "+Body.position.ToString("F4"));
    }
    void CheckDeskGateClosed()
    {
        DeskNeed(desk&&desk.sideDoor.gameObject.activeSelf&&!desk.Unlocked,"G1S must be physically closed before Q07 crossing");
        DeskTo(110.90f,4.2f,73.69f);
        for(int i=0;i<31;i++)Step(Vector3.right,.02f);
        DeskNeed(Body.position.x<112.46f&&!desk.Active,"closed G1S blocks actual movement");
        DeskTo(109,4.2f,73.69f);
    }
    bool ActualDeskFloor()
    {
        return Physics.Raycast(new Vector3(130.2f,8.09f,63.71f),Vector3.down,out var h,3f) &&
            h.collider==desk.floor && Mathf.Abs(h.point.y-6.35f)<.015f;
    }
    void DeskWait(){for(int i=0;i<44;i++)Step(Vector3.zero,.02f);}
    void AtPlotter(){DeskTo(125.62f,6.35f,63.70f);}
    void WalkDeskApron()
    {
        DeskTo(109.96f,4.2f,73.69f);DeskTo(112.29f,4.2f,73.69f);DeskTo(114.19f,4.2f,73.69f);
        DeskNeed(desk.Active&&!northGallery.Inner,"G1S is a physical same-scale walk, not G12");
        DeskTo(119.1f,4.98f,73.69f);DeskTo(121.51f,5.4f,73.69f);DeskTo(122.37f,5.4f,73.69f);
        DeskTo(122.37f,5.79f,69.10f);DeskTo(122.37f,6.35f,64.34f);DeskTo(122.43f,6.35f,63.71f);
        AtPlotter();
    }
    void ProveDeskNative()
    {
        string detail=Path.Combine(Path.GetDirectoryName(ModelCityChapterStitch.Report),"desk-proof.txt");var lines=new List<string>();
        try {
            DeskNeed(desk&&desk.Unlocked&&!desk.sideDoor.gameObject.activeSelf&&northGallery.Inner&&Anchor==6,"Q07 unlocks L1 gate even when you are still upstairs");
            NorthTo(123.62f,8.4f,75.98f);NorthTo(123.62f,8.4f,69.55f);
            NorthL2Door();DeskNeed(Operate(false)&&!northGallery.Inner,"back to L1 through G12");
            if(!MakingRulerApproach(Path.GetDirectoryName(detail)))WalkDeskApron();
            P3YSamePaperWindow(Path.GetDirectoryName(detail));
            FilmTheFold(Path.GetDirectoryName(detail));
            DeskNeed(Anchor==8&&desk.State.crease==0&&!ActualDeskFloor(),"flat drawing has no linked floor");
            int lateSeat=P4VCount("fold-seat"),lateCut=P4VCount("cut-fold");
            DeskNeed(Operate(true)&&desk.Moving&&!ActualDeskFloor(),"wrong crease moves without support");
            DeskWait();DeskNeed(desk.State.crease==1&&!ActualDeskFloor()&&desk.catchGate.gameObject.activeSelf,"wrong fold has visible feed bar and no bridge");
            P4VProof(P4VCount("fold-seat")==lateSeat,"Q08 wrong fold settles without true floor or seat sound");
            DeskTo(126.88f,6.35f,63.72f);
            for(int i=0;i<28;i++)Step(Vector3.right,.02f);
            DeskNeed(Body.position.x<127.52f&&!desk.State.passed,"under wrong fold real movement is blocked");
            AtPlotter();
            DeskNeed(Operate(false),"flatten the wrong crease");DeskWait();
            DeskNeed(desk.State.crease==0&&Operate(false),"correct crease starts after flattening");
            for(int i=0;i<8;i++)Step(Vector3.zero,.02f);
            DeskNeed(desk.Moving&&!ActualDeskFloor()&&desk.catchGate.gameObject.activeSelf,"no collision or walk-through partway through correct fold");
            DeskNeed(Load(Encode())&&Anchor==8&&!desk.Moving&&desk.State.crease==0,"restart during the fold restores last settled geometry");
            P4VProof(P4VCount("fold-seat")==lateSeat&&P4VCount("cut-fold")==lateCut+1,
                "Q08 restoring during the true but uncommitted fold cut its running voice and emitted no seat sound");
            lines.Add("PASS: physical L1 G1S, continuous rising tape and folder, wrong crease actual blocked movement, intermediate save restored the last safe fold.");
            AtPlotter();DeskNeed(Operate(false),"fold again after restoration");DeskWait();
            DeskNeed(ActualDeskFloor()&&desk.ReadyFloor&&!desk.catchGate.gameObject.activeSelf&&Vector3.Dot(desk.goodFlap.up,Vector3.forward)>.99f&&desk.endingGate.gameObject.activeSelf,
                     "same drawn card erects a real wall and seats a walkable floor, before the far exit unlocks");
            P4VProof(P4VCount("fold-seat")==lateSeat+1,"Q08 completed correct fold emits one seat sound with the true original floor");
            SetLow(true);DeskTo(127.08f,6.35f,64.19f);DeskTo(130.1f,6.35f,64.19f);
            DeskNeed(desk.BridgeOccupied&&ActualDeskFloor()&&!Operate(true),"cannot remove floor while standing on it");
            DeskTo(133.42f,6.35f,64.19f);DeskNeed(desk.State.passed&&Anchor==9&&!desk.endingGate.gameObject.activeSelf,
                  "reserved next hatch opens only after walking into the folded room");
            DeskTo(136.73f,6.35f,63.73f);
            DeskTo(133.29f,6.35f,63.30f);DeskTo(127.07f,6.35f,63.30f);
            DeskNeed(Anchor==8,"offset return really reaches work surface at previous anchor");
            DeskTo(132.02f,6.35f,63.60f);DeskTo(134.34f,6.35f,63.60f);SetLow(false);
            DeskNeed(Anchor==9&&desk.State.passed&&desk.ReadyFloor,"complete Q08 path stable when approached off-center");
            P4VProof(P4VCount("fold-seat")==lateSeat+1,"Q08 supported return and rejection on occupied floor emit no second seat");
            lines.Add("PASS: low graphics off-axis forward and reverse, no floor removal while occupied, upright fold agrees with printed card, far unlock caused by actual traversal.");
            File.WriteAllLines(detail,lines);
            if(ModelCityChapterStitch.Phase=="cargo"||ModelCityChapterStitch.Phase=="exhibit"||ModelCityChapterStitch.Phase=="beyond"){ProveCargoNative();return;}
            ModelCityChapterStitch.Finish(0,"PASS: eight puzzles from fresh Mac build, L1 continuity, physical wrong/right fold, safe mid-fold save and perspective-preserving traversal.");
        }
        catch(Exception e){lines.Add(e.ToString());File.WriteAllLines(detail,lines);throw;}
    }
    void LoadDeskNative()
    {
        try {
            Initialize(true);
            DeskNeed(Anchor==9&&desk.Active&&desk.State.passed&&ActualDeskFloor()&&northGallery.State.crossed&&sun.State.crossed&&glass.HasJoint,
                     "separate executable restart must restore full chain and folded room");
            DeskTo(127.01f,6.35f,64.12f);DeskTo(122.37f,6.35f,63.71f);DeskTo(122.37f,6.35f,64.34f);
            DeskTo(122.37f,5.79f,69.10f);DeskTo(122.37f,5.4f,73.64f);
            DeskTo(121.44f,5.4f,73.64f);DeskTo(114.19f,4.2f,73.64f);DeskTo(111.70f,4.2f,73.69f);
            DeskNeed(!desk.Active&&!northGallery.Inner&&Anchor==4&&desk.State.passed&&ActualDeskFloor(),
                     "physically exiting tabletop returns to same L1 and preserves fold");
            P4VProof(P4VCount("fold-seat")==0,"Q08 cold old folded save and real walk back to North emitted no re-seat");
            ModelCityChapterStitch.Finish(0,"PASS: restart on the folded-room bank, continuous walk back down to the original north museum, prior solves unmodified.");
        }catch(Exception e){ModelCityChapterStitch.Finish(78,"FAIL: "+e);}
    }
}
