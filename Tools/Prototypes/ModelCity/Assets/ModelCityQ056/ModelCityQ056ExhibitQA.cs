using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    void ExpoNeed(bool x,string n){if(!x)throw new InvalidOperationException("Q10: "+n);}
    void ExpoTo(Vector3 t)
    {
        int j;int k=exhibit.Falls+northGallery.Falls+desk.Falls+cargo.Falls+sun.Recoveries;
        for(j=0;j<850;j++){
           var d=t-Body.position;d.y=0;if(d.magnitude<.055f)break;
           var before=Body.position;
           Step(d.normalized*Mathf.Min(1,d.magnitude*10f),.02f);
           ExpoNeed(Vector3.Distance(before,Body.position)<.188f,"unexpected teleport during ordinary walk to "+t);
        }
        for(int x=0;x<8;x++)Step(Vector3.zero,.02f);
        ExpoNeed(j<850&&Mathf.Abs(Body.position.y-t.y)<.163f&&k==exhibit.Falls+northGallery.Falls+desk.Falls+cargo.Falls+sun.Recoveries,
                 "walk to "+t.ToString("F3")+" actual "+Body.position.ToString("F3"));
    }
    static Vector3 EP(float x,float y,float z=61.55f)=>new Vector3(x,y,z);
    void NearExpo(Transform t)=>ExpoTo(t.position);
    void CollectExpo(int i)
    {
        var q=exhibit;
        int pairedQuiet=P4VCount("silent-passage"),latch=P4VWrongLatch();
        ExpoTo(EP(170.29f,6.35f));NearExpo(q.hallDoors[i]);
        ExpoNeed(Operate(false)&&Anchor==ModelCityExhibit.RemoteAnchor[i]&&!q.InHall,"short outward route L"+i);
        // In the annex and old L2 there are real display cabinets; approach the reachable side.
        NearExpo(q.itemFeet[i]);P4TExhibitSource(i);
        ExpoNeed(Operate(false)&&q.State.hand==i+1&&(q.State.owned&(1<<i))!=0,"actual old shelf pickup L"+i);
        NearExpo(q.remoteDoors[i]);
        ExpoNeed(Operate(false)&&q.InHall&&Anchor==14&&q.State.hand==i+1,"short return L"+i);
        P4VProof(P4VCount("silent-passage")==pairedQuiet+2&&P4VWrongLatch()==latch,
           "Q10 L"+i+" actual out-and-back partners stayed free of fake hinge; actual pickup retained");
    }
    void UseSocket(int i)
    {
        var q=exhibit;ExpoTo(EP(q.sockets[i].position.x,6.35f));NearExpo(q.sockets[i]);
        ExpoNeed(Operate(false)&&(q.State.installed&(1<<i))!=0&&q.State.hand==0,"correct geometry seat "+i);
        ExpoTo(EP(q.sockets[i].position.x,6.35f));
    }
    void WalkExpoExit()
    {
        var q=exhibit;
        ExpoNeed(q.State.installed==7&&!q.State.paired&&!q.State.exited&&q.redLeaf.gameObject.activeSelf,
                 "all three seated cannot auto-pair or mark completion");
        ExpoTo(EP(175.43f,6.35f));ExpoTo(EP(180.58f,8.15f));ExpoNeed(Anchor==15,"actual climb reaches upper safe landing");
        ExpoTo(EP(181.70f,8.15f,61.91f));ExpoTo(EP(184.95f,8.15f,61.91f));ExpoNeed(q.FootingGuard,"actual offset bridge walk");
        ExpoTo(EP(189.22f,8.15f,61.91f));ExpoNeed(Anchor==16,"5.50 m actual bridge leads to the end bank");
        NearExpo(q.exitFoot);
        ExpoNeed(Operate(false)&&q.State.paired&&!q.State.exited&&!q.redLeaf.gameObject.activeSelf,"CONNECT opens the real gate but the player must walk");
        ExpoTo(EP(193.24f,8.15f));ExpoNeed(q.State.exited&&Anchor==17,"actually walked through the paired door");
    }
    bool P4AChapterMovie=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4a-film")>=0;
    void P4AInstalledDrawing()
    {
        if(!P4AChapterMovie)return;
        for(int k=0;k<3;k++){
           var parent=exhibit.assembly[k];
           var r=parent.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="P4A completed rubbing "+k);
           ExpoNeed(r.gameObject.activeInHierarchy==((exhibit.State.installed & (1<<k))!=0)
                &&r.transform.IsChildOf(parent)&&!r.GetComponent<Collider>(),
                "every fitted rubbing exists only with its actual original support");
        }
    }
    void ProveExhibitNative()
    {
        var e=exhibit;var lines=new List<string>();
        var qa=Path.GetDirectoryName(ModelCityChapterStitch.Report);
        try{
           ExpoNeed(e&&cargo.State.passed&&!e.State.visited,"after completing Q09 at the real room bank");
           NearExpo(e.cargoDoor);
           ExpoNeed(Operate(false)&&e.State.visited&&e.InHall&&Anchor==14,"G1E preparation hall reached through the old Q09 exit");
           string baseline=Encode();P4AInstalledDrawing();
           ExpoTo(EP(175.4f,6.35f));
           for(int j=0;j<28;j++)Step(Vector3.right,.02f);
           ExpoNeed(Body.position.x<175.75f&&e.stairGuard.gameObject.activeSelf&&!e.assembly[0].gameObject.activeSelf,"missing stair cannot be bypassed");
           int[][] orders={new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
           for(int p=0;p<orders.Length;p++){
              p4tOrigins=p==0;
              ExpoNeed(Load(baseline)&&e.State.owned==0&&e.State.installed==0&&e.State.hand==0&&Anchor==14,"fresh exhibition state");
              if(p==0)P4TExhibitState(qa,"none-installed-at-original-entry");
              for(int j=0;j<3;j++){
                 int i=orders[p][j];
                 CollectExpo(i);
                 if(p==0&&j==0){
                    int wrong=1;ExpoTo(EP(e.sockets[wrong].position.x,6.35f));NearExpo(e.sockets[wrong]);
                    ExpoNeed(!Operate(false)&&e.LastFault==1&&e.State.hand==0&&e.State.installed==0&&e.State.owned==1,
                            "wrong template goes back to the correct tray, no lost item");
                    P4TExhibitState(qa,"wrong-template-returned-before-any-install");
                    ExpoTo(EP(168.90f,6.35f));ExpoTo(EP(168.9f,6.35f,59.24f));NearExpo(e.cases[i]);
                    ExpoNeed(Operate(false)&&e.State.hand==i+1,"recover the template from its actual tray");
                    ExpoTo(EP(168.90f,6.35f,59.24f));ExpoTo(EP(168.90f,6.35f));
                 }
                 UseSocket(i);P4AInstalledDrawing();
                 if(p==0&&j==0&&(RegisterFilmEnabled||P4TFilm))RegisterMissingStill(qa);
                 P4TExhibitState(qa,"order-"+p+"-seat-"+i);
                 if(p==0&&j==1){
                    ExpoNeed(ModelCityChapterStitch.SavePair(Encode()),"persist half-complete display");
                    File.Copy(Path.Combine(qa,"chapter.json"),Path.Combine(qa,"two-templates-checkpoint.json"),true);
                 }
              }
              p4tOrigins=false;
              ExpoNeed(e.State.owned==7&&e.item.Distinct().Count()==3&&e.assembly.All(t=>t.gameObject.activeSelf),"three independent actual templates and geometry");
              bool movie=p==orders.Length-1&&(RegisterFilmEnabled||P4TFilm);
              SetLow(!movie&&p%2==1);
              if(movie)WalkRegisterExhibit(qa);else WalkExpoExit();
              SetLow(false);
              lines.Add("PASS: actual three-level pickups, then install "+string.Join(" → ",orders[p].Select(i=>i+1))+"; walked the stair, bridge, and paired threshold.");
           }
           File.WriteAllLines(Path.Combine(qa,"exhibit-proof.txt"),lines);
           if(ModelCityChapterStitch.Phase=="beyond"){ProveBeyondNative();return;}
           ModelCityChapterStitch.Finish(0,"PASS: ten puzzles from fresh launch. All six Q10 installation orders, actual cross-level pickups, wrong-tray recovery and physical G1E exit; finale reserved.");
        }
        catch(Exception x){lines.Add(x.ToString());File.WriteAllLines(Path.Combine(qa,"exhibit-proof.txt"),lines);throw;}
    }
    void LoadExhibitNative(bool exit)
    {
        try{
           Initialize(true);var e=exhibit;
           ExpoNeed(e&&cargo.State.passed&&desk.State.passed,"previous chain in saved chapter");
           if(exit){
              ExpoNeed(Anchor==17&&e.State.exited&&e.State.paired&&e.State.installed==7&&!e.redLeaf.gameObject.activeSelf,"reopened actual far landing and paired door");
              ExpoTo(EP(190.94f,8.15f,61.26f));ExpoTo(EP(188.12f,8.15f,61.26f));ExpoTo(EP(181.10f,8.15f,61.26f));
              ExpoTo(EP(175.15f,6.35f));NearExpo(e.returnCargo);
              ExpoNeed(Operate(false)&&cargo.InRoom&&e.State.installed==7,"physical reverse route then same prior chapter bank without losing templates");
              ModelCityChapterStitch.Finish(0,"PASS: cold reload beyond paired G1E, actual backwards bridge and stairs to R09; installed pieces preserved.");
           }else{
              ExpoNeed(Anchor==14&&e.State.installed==3&&!e.State.paired&&e.redLeaf.gameObject.activeSelf,"restart before exit with exactly two states");
              CollectExpo(2);UseSocket(2);WalkExpoExit();
              ModelCityChapterStitch.Finish(0,"PASS: cold reload with two templates, independently collect the third in L2, CONNECT and walk through.");
           }
        }catch(Exception x){ModelCityChapterStitch.Finish(78,"FAIL: "+x);}
    }
}
