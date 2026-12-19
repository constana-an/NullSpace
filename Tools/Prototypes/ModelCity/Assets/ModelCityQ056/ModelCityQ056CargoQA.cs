using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    void CargoNeed(bool b,string why){if(!b)throw new InvalidOperationException("Q09: "+why);}
    void CargoTo(float x,float y,float z)
    {
        var t=new Vector3(x,y,z);int steps;int a=cargo.Falls,b=desk.Falls,c=northGallery.Falls;
        for(steps=0;steps<860;steps++){
            var d=t-Body.position;d.y=0;if(d.magnitude<.055f)break;
            var before=Body.position;Step(d.normalized*Mathf.Min(1,d.magnitude*10),.02f);
            CargoNeed(Vector3.Distance(before,Body.position)<.187f,"unexpected teleport during ordinary walk to "+t);
        }
        for(int i=0;i<8;i++)Step(Vector3.zero,.02f);
        CargoNeed(steps<860&&Math.Abs(Body.position.y-y)<.15f&&a==cargo.Falls&&b==desk.Falls&&c==northGallery.Falls,
            "physical walk to "+t.ToString("F3")+" actual "+Body.position.ToString("F3"));
    }
    void CargoWait(int frames){for(int i=0;i<frames;i++)Step(Vector3.zero,.02f);}
    void StudySource(){CargoTo(140.70f,6.35f,58.12f);CargoTo(142.99f,6.35f,58.12f);}
    void StudyFromSource(){CargoTo(140.70f,6.35f,58.15f);CargoTo(140.70f,6.35f,60.55f);}
    void CheckOneShell(Transform retained,float size)
    {
        CargoNeed(retained==cargo.shell&&Mathf.Abs(retained.localScale.x-size)<.000025f&&
            UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Count(t=>t.name.StartsWith(retained.name,StringComparison.Ordinal))==1,"shell or its scale was duplicated");
    }
    void ProveCargoNative()
    {
        var q=cargo;var lines=new List<string>();
        string folder=Path.GetDirectoryName(ModelCityChapterStitch.Report);
        string detail=Path.Combine(folder,"cargo-proof.txt");
        try{
            CargoNeed(q&&desk.State.passed&&sun.State.crossed&&glass.HasJoint&&northGallery.State.crossed,"start from actual first eight puzzles");
            CargoTo(136.76f,6.35f,63.73f);CargoTo(138.91f,6.35f,63.73f);CargoTo(139.00f,6.35f,64.19f);
            CargoNeed(q.Active&&!q.SourceSide&&!q.InRoom&&Anchor==10,"walk out of the original Q08 threshold");
            var item=q.shell;
            int drives=P4VCount("drive"),arrived=P4VCount("receive"),seats=P4VCount("mount"),driveCut=P4VCount("cut-press");
            CargoNeed(!Operate(false)&&q.State.shelf==0&&q.frontShutter.gameObject.activeSelf&&q.Notice.Contains("30 m")&&
                     ModelCityCargo.BadSize>ModelCityCargo.Slot,"oversize attempt does not transport R09");
            CargoTo(140.69f,6.35f,62.48f);
            CargoNeed(Operate(false)&&Anchor==11&&q.SourceSide,"paired source door goes to L0 workspace");
            StudySource();CargoNeed(!Operate(true)&&!q.Moving&&q.State.shelf==0,"wrong feed direction leaves original object on tray");
            P4VProof(P4VCount("drive")==drives&&P4VCount("receive")==arrived&&P4VCount("mount")==seats,
                "Q09 oversize and backward feed produce no successful drive, arrival or mount");
            CheckOneShell(item,ModelCityCargo.Full);MakingTagSource(folder,item);SameDeskSourceVerified(folder,item);
            P3ZStart(folder,item);
            SameDeskBeginCarry();
            CargoNeed(Operate(false)&&q.Moving,"proper feed begins");
            if(!P3ZTransit(folder,item)&&!RecordR09AtFeed(folder,item)) CargoWait(43);CheckOneShell(item,ModelCityCargo.RailSize);MakingTagCheckAt12mm(item);SameDeskCargoAt12mm(item);
            CargoNeed(q.Moving&&q.State.shelf==0&&q.shell.position.z>60.10f&&q.shell.position.z<62.94f&&q.frontShutter.gameObject.activeSelf,
                      "same 12 mm shell moves along the guide before commit");
            CargoNeed(ModelCityChapterStitch.SavePair(Encode()),"save during transfer");
            File.Copy(Path.Combine(folder,"chapter.json"),Path.Combine(folder,"during-transfer-checkpoint.json"),true);
            CargoNeed(Load(Encode())&&!q.Moving&&q.SourceSide&&Anchor==11&&q.State.shelf==0&&q.shell.position.z<59.30f,
                      "loading mid-lock keeps shell at last safe source");
            P4VProof(P4VCount("drive")==drives+1&&P4VCount("receive")==arrived&&P4VCount("mount")==seats&&P4VCount("cut-press")==driveCut+1,
                "Q09 restoring mid-rail stopped the drive voice, with no arrival or recess seat");
            CheckOneShell(item,ModelCityCargo.Full);
            StudySource();CargoNeed(Operate(false),"source works after restoration");CargoWait(140);
            CargoNeed(!q.Moving&&q.State.shelf==1&&q.shell.position.z>64.90f,"same shell reaches receiving support at .60 m");
            CheckOneShell(item,ModelCityCargo.Full);
            CargoNeed(!Operate(false)&&!q.Moving&&q.State.shelf==1,"source cannot produce another shell");
            P4VProof(P4VCount("drive")==drives+2&&P4VCount("receive")==arrived+1&&P4VCount("mount")==seats,
                "Q09 real resend gives one true receiver arrival, no duplicate");
            lines.Add("PASS: direct oversize refusal, source-door routing, backward-feed refusal, one R09 at 0.60 m / 0.012 m / 0.60 m.");
            StudyFromSource();CargoNeed(Operate(false)&&!q.SourceSide&&Anchor==10,"return beside receiver");
            CargoTo(143.03f,6.35f,63.68f);P4TReceiverEye(folder,item);CargoTo(147.26f,6.35f,63.73f);
            for(int j=0;j<26;j++)Step(Vector3.right,.02f);
            CargoNeed(Body.position.x<147.9f&&q.frontShutter.gameObject.activeSelf,"ordinary movement stops at the closed shutter");
            CargoTo(147.30f,6.35f,62.19f);
            for(int j=0;j<26;j++)Step(Vector3.right,.02f);
            CargoNeed(Body.position.x<147.9f&&q.frontShutter.gameObject.activeSelf,"original frame cannot be bypassed around its cheek");
            CargoTo(145.58f,6.35f,63.73f);
            CargoNeed(!Operate(true)&&q.State.shelf==1,"wrong mount leaves the receiver intact");
            CargoNeed(Operate(false)&&q.Moving&&q.frontShutter.gameObject.activeSelf,"door stays closed during mounting");
            CargoWait(9);
            CargoNeed(Load(Encode())&&!q.Moving&&q.State.shelf==1&&q.frontShutter.gameObject.activeSelf,
                      "interrupted mount restores receiver without duplication");
            P4VProof(P4VCount("drive")==drives+2&&P4VCount("mount")==seats,
                "Q09 refused/reloaded hand slide emits neither a new motor nor a premature seat");
            CargoTo(145.58f,6.35f,63.73f);P3ZBeforeMount(folder,item);CargoNeed(Operate(false),"mount after recovery");if(!P3ZAfterMount(folder,item))CargoWait(35);
            CargoNeed(q.State.shelf==2&&!q.frontShutter.gameObject.activeSelf&&q.shell.position.x>145.4f,"matching mount opens the real surface door");
            P4VProof(P4VCount("drive")==drives+2&&P4VCount("receive")==arrived+1&&P4VCount("mount")==seats+1,
                "Q09 matching hand recess makes one real seat with shutter open and no extra motor");
            CheckOneShell(item,ModelCityCargo.Full);
            RecordR09Mount(folder,item);
            CargoTo(147.36f,6.35f,63.73f);pitch=12.3f;Body.rotation=Quaternion.Euler(0,72.5f,0);
            CargoNeed(Operate(false)&&q.State.entered&&q.InRoom&&Anchor==12&&Mathf.Abs(Mathf.DeltaAngle(72.5f,Body.eulerAngles.y))<.02f&&
                      Mathf.Abs(Mathf.DeltaAngle(12.3f,Eyes.transform.localEulerAngles.x))<.02f,
                      "same-ID room keeps incoming yaw and pitch");
            P3ZEnter(folder,item);
            RecordR09Interior(folder,item);
            SameDeskOccupied(folder);
            SetLow(true);CargoTo(154.81f,6.35f,60.01f);CargoTo(158.24f,6.35f,60.01f);
            CargoNeed(q.State.passed&&Anchor==13&&!q.gateCap.gameObject.activeSelf&&q.InRoom,"walkable fixed floor and real far-side unlock");
            CargoTo(159.69f,6.35f,59.54f);CargoTo(157.85f,6.35f,59.14f);SetLow(false);
            CheckOneShell(item,ModelCityCargo.Full);
            lines.Add("PASS: wrong and interrupted mount; physical matching gate; yaw and pitch retained; offset steps through the actual L2 floor in low graphics.");
            File.WriteAllLines(detail,lines);
            if(ModelCityChapterStitch.Phase=="exhibit"||ModelCityChapterStitch.Phase=="beyond"){ProveExhibitNative();return;}
            ModelCityChapterStitch.Finish(0,"PASS: nine puzzles from fresh launch. One R09 shell from source through sealed rail to mount; same-ID L2 played to its far checkpoint.");
        }catch(Exception e){lines.Add(e.ToString());File.WriteAllLines(detail,lines);throw;}
    }
    void LoadCargoNative(bool transit)
    {
        try{
            Initialize(true);var q=cargo;
            CargoNeed(q&&desk.State.passed&&northGallery.State.crossed&&sun.State.crossed,"earlier solved states survive restart");
            if(transit){
                CargoNeed(Anchor==11&&q.SourceSide&&!q.Moving&&q.State.shelf==0&&q.frontShutter.gameObject.activeSelf&&q.shell.position.z<59.3f,
                          "captured in-transit save restores the one item to L0");
                CheckOneShell(q.shell,ModelCityCargo.Full);
                P4VProof(P4VCount("drive")==0&&P4VCount("receive")==0&&P4VCount("mount")==0,
                    "Q09 cold old mid-transfer save starts at source without a ghost event");
                StudySource();CargoNeed(Operate(false),"restored item is not locked");CargoWait(142);
                CargoNeed(q.State.shelf==1&&!q.Moving,"one clean send after cold restart");
                CheckOneShell(q.shell,ModelCityCargo.Full);
                P4VProof(P4VCount("drive")==1&&P4VCount("receive")==1&&P4VCount("mount")==0,
                   "Q09 cold old save voluntarily resent, one true press and one real arrival only");
                ModelCityChapterStitch.Finish(0,"PASS: cold launch from recorded mid-rail save restored the source; it could ship once, with no loss or clone.");
            }else{
                CargoNeed(Anchor==13&&q.InRoom&&q.State.passed&&q.State.shelf==2&&!q.gateCap.gameObject.activeSelf,"mounted state and far landing restart");
                CargoTo(152.78f,6.35f,59.55f);
                CargoNeed(Operate(false)&&!q.InRoom&&q.Active&&Anchor==10&&q.State.shelf==2,"surface return preserved installed R09");
                CargoTo(147.38f,6.35f,63.73f);
                CargoNeed(Operate(false)&&q.InRoom,"re-enter seated room after return");
                CargoTo(158.12f,6.35f,58.74f);
                CargoNeed(Operate(false)&&!q.Active&&!northGallery.Inner&&Anchor==4&&q.State.shelf==2&&desk.State.passed,
                          "short return lands in the earlier north museum");
                CheckOneShell(q.shell,ModelCityCargo.Full);
                P4VProof(P4VCount("drive")==0&&P4VCount("receive")==0&&P4VCount("mount")==0&&
                     P4VCount("silent-passage")==3&&P4VWrongLatch()==0,
                     "Q09 cold mounted save, three real reverse/re-entry portals and no reused latch, motor or re-seat");
                ModelCityChapterStitch.Finish(0,"PASS: restart at R09 far landing, surface door both directions, and registered short return to the already solved north museum.");
            }
        }catch(Exception e){ModelCityChapterStitch.Finish(78,"FAIL: "+e);}
    }
}
