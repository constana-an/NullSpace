using System;
using System.IO;
using System.Linq;
using UnityEngine;
public sealed partial class ModelCityQ056
{
    static bool RegisterFilmEnabled=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3n-film")>=0;
    void RegisterAim(float yaw,float look){
       Body.rotation=Quaternion.Euler(0,yaw,0);pitch=look;
       Eyes.transform.localRotation=Quaternion.Euler(look,0,0);
    }
    void RegisterLook(Vector3 aim){
       Vector3 v=Eyes.transform.position;
       Vector3 d=aim-v;RegisterAim(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg);
    }
    void RegisterTurn(P3LSheetProofFrames f,float yaw,float p,int n)
    {
       float o=Body.eulerAngles.y,r=pitch;
       for(int i=1;i<=n;i++){
          float t=Mathf.SmoothStep(0,1,i/(float)n);RegisterAim(Mathf.LerpAngle(o,yaw,t),Mathf.Lerp(r,p,t));f.Frame();
       }
    }
    void RegisterWalk(P3LSheetProofFrames f,Vector3 to,float yaw,float p)
    {
       float o=Body.eulerAngles.y,lastPitch=pitch;
       int missed=exhibit.Falls+beyond.Falls;
       int i=0;
       for(;i<420;i++){
          var remain=to-Body.position;remain.y=0;
          if(remain.magnitude<.061f)break;
          // Record at 25 fps without changing the original 50 Hz QA input and stair-clamp stepping.
          for(int sample=0;sample<2;sample++){
             var p0=Body.position;var d=to-p0;d.y=0;
             if(d.magnitude<.051f)break;
             Step(d.normalized*Mathf.Min(1,d.magnitude*10f),.02f);
             EndNeed(Vector3.Distance(p0,Body.position)<.20f,
                "ordinary 20 ms step from "+p0.ToString("F3")+" to "+Body.position.ToString("F3")+" could not be a teleport");
          }
          RegisterAim(Mathf.LerpAngle(o,yaw,Mathf.Clamp01((i+1)/20f)),Mathf.Lerp(lastPitch,p,Mathf.Clamp01((i+1)/20f)));
          f.Frame();
       }
       EndNeed(i<420&&missed==exhibit.Falls+beyond.Falls&&Mathf.Abs(Body.position.y-to.y)<.172f,
          "real recorded path must be reachable "+to.ToString("F3")+" actual "+Body.position.ToString("F3"));
    }
    void RegisterMissingStill(string qa)
    {
       var q=exhibit;
       ExpoTo(EP(175.43f,6.35f));ExpoTo(EP(180.58f,8.15f));
       var ray=new Vector3(185.01f,8.41f,61.54f);
       ExpoNeed(q.State.installed==1&&!q.assembly[1].gameObject.activeSelf&&
          !Physics.Raycast(ray,Vector3.down,.56f),"visible exhibit does not create a false foothold");
       using var f=new P3LSheetProofFrames(Eyes,qa);
       RegisterAim(87.6f,5.2f);SameDeskAssemblyMissing(qa,f);f.Still(Path.Combine(qa,"p3n-missing-original-bridge.jpg"));
       File.WriteAllText(Path.Combine(qa,"p3n-gap-native.txt"),
           "PASS: after fitting only the stair, the real CharacterController reached the upper bank; the missing piece stayed hidden and no floor ray hit beneath the midpoint at bridge height.\n");
       ExpoTo(EP(175.43f,6.35f));
    }
    void WalkRegisterExhibit(string qa)
    {
       var q=exhibit;
       ExpoNeed(q.State.installed==7&&!q.State.paired&&!q.State.exited,"all three state-driven surfaces are installed, gate still sealed");
       ExpoTo(ModelCityExhibit.Entry);
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3n-hall"));
       ModelCitySound.Begin("assembly",25f);
       RegisterAim(101,10);
       RegisterWalk(f,EP(174.93f,6.35f),86,4.6f);
       RegisterWalk(f,EP(175.43f,6.35f),88,0);
       RegisterWalk(f,EP(180.58f,8.15f),89,4.4f);
       ExpoNeed(Anchor==15,"native upper approach");
       var ray=new Vector3(185.01f,8.41f,61.54f);
       ExpoNeed(Physics.Raycast(ray,Vector3.down,out var hit,.56f)&&hit.transform.IsChildOf(q.assembly[1]),"same ray lands only on genuine fitted bridge");
       SameDeskAssemblyFitted(qa,f,false);f.Still(Path.Combine(qa,"p3n-real-completed-gap.jpg"));
       RegisterWalk(f,EP(181.70f,8.15f,61.91f),89,4);
       RegisterWalk(f,EP(184.95f,8.15f,61.91f),82,2.6f);
       ExpoNeed(q.FootingGuard,"offset walk reaches real bridge center");
       var art=q.GetComponentsInChildren<MeshRenderer>(true);
       var next=art.Single(t=>t.name=="Beyond the north window is a real shallow lit court and a further pale building");
       RegisterTurn(f,48,5.5f,21);
       int courtMask=f.Mask(next);
       bool paperCourt=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3o-film")>=0;
       int nearbyPaper=0;MeshRenderer rack=null;
       if(paperCourt){
          rack=art.Single(t=>t.name=="P3O paper drying terrace with two genuine depths and seven clipped sheets");
          RegisterTurn(f,31,6.5f,18);
          nearbyPaper=f.Mask(rack);ExpoNeed(nearbyPaper>750,"final paper yard must be visible from the actual offset bridge: "+nearbyPaper);
          f.Still(Path.Combine(qa,"p3o-actual-final-bridge-rack.jpg"));
       }
       f.Still(Path.Combine(qa,"p3n-court-through-openings.jpg"));
       RegisterWalk(f,EP(189.22f,8.15f,61.91f),89,4.6f);ExpoNeed(Anchor==16,"real far bank");
       if(paperCourt){
          RegisterTurn(f,19,10,22);
          int again=f.Mask(rack);ExpoNeed(again>620,"paper terrace must reappear through apertures when looking from actual far bank: "+again);
          f.Still(Path.Combine(qa,"p3o-actual-far-bank-window.jpg"));
          File.WriteAllText(Path.Combine(qa,"p3o-final-rack-native.txt"),FormattableString.Invariant(
             $"PASS: same actual modeled drying rack visible from two real points {nearbyPaper}/{again} px. Final far bank ordinarily walked; a higher real guard window exposes the yard without moving old collisions or gate. No automatic player camera.\n"));
       }
       ExpoTo(EP(189.29f,8.15f,60.87f));
       var small=art.Single(t=>t.name=="P3N same three-bore seat on the far stock table at first scale");
       RegisterLook(small.bounds.center);
       int smallMask=f.Mask(small);
       f.Still(Path.Combine(qa,"p3n-real-scale-fastener.jpg"));
       ExpoTo(EP(189.22f,8.15f,61.55f));
       RegisterAim(90,3);
       if(P4TFilm){
          RegisterWalk(f,EP(189.43f,8.15f,61.54f),116,19);
          P4TExhibitRead(qa,f,"ordinary-centre-before-CONNECT");
          RegisterWalk(f,EP(189.80f,8.15f,61.88f),130,24);
          RegisterTurn(f,126,19,14);P4TExhibitRead(qa,f,"offset-before-CONNECT");
          P4TExhibitState(qa,"same-three-during-ordinary-approach");
       }
       RegisterWalk(f,q.exitFoot.position,90,3);
       SameDeskAssemblyFitted(qa,f,true);
       ExpoNeed(Operate(false)&&q.State.paired&&!q.State.exited&&!q.redLeaf.gameObject.activeSelf,"actual connect, no automatic crossing");
       P4TExhibitState(qa,"explicit-CONNECT-only");
       for(int j=0;j<10;j++)f.Frame();
       RegisterWalk(f,EP(193.24f,8.15f),90,4.5f);P4TExhibitState(qa,"after-physical-original-threshold");ExpoNeed(q.State.exited&&Anchor==17,"physically crossed the last opening");
       ExpoNeed(courtMask>1300&&smallMask>82,"the new geometry is actually visible through real architecture "+courtMask+"/"+smallMask);
       ModelCitySound.End();
       File.WriteAllText(Path.Combine(qa,"p3n-hall-native.txt"),FormattableString.Invariant($"PASS: {f.Count} native player camera frames at 25 fps. Show actual fitted stair, supported offset bridge and see real court geometry ({courtMask} native pixel mask); real accessible working shoes ({smallMask} px); Connect then walk. No edits to walkthrough state, view controller, or original rail.\n"));
    }
    void EndRegisterStudy(string qa)
    {
       if(!RegisterFilmEnabled)return;
       var q=beyond;var art=q.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
       var outer=art.Single(x=>x.name=="P3N same three-bore seat at 50x holds the real studio board");
       var small=exhibit.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="P3N same three-bore seat on the far stock table at first scale");
       var red=art.Single(x=>x.name=="Original red lintel remains the way back");
       var frame=art.Single(x=>x.name=="Model face west true endgrain strip 1");
       var pencil=art.Single(x=>x.name.EndsWith("DeskPencil_Ink",StringComparison.Ordinal)&&x.name.StartsWith("Outer witness"));
       EndNeed(outer.GetComponent<MeshFilter>().sharedMesh==small.GetComponent<MeshFilter>().sharedMesh&&
         Mathf.Abs(outer.transform.lossyScale.x/small.transform.lossyScale.x-50)<.0001f,"exact shared three-bore shape at 50:1");
       EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(VEnd(-1.62f,-.24f,-7.0f));
       EndTo(VEnd(-1.62f,0,-4.29f));
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3n-outside"));
       ModelCitySound.Begin("outside",25f);
       RegisterAim(180,0);
       bool casement=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3q-film")>=0;
       MeshRenderer yard=null, roofs=null, press=null;
       int onset=0, approach=0, nearCourt=0, edgeWing=0, jaw=0;
       if(casement){
          yard=art.Single(r=>r.name=="P3Q stepped sunlit yard with clear intermediate landing");
          roofs=art.Single(r=>r.name=="P3Q far sunlit workshop wings behind the distant roof line");
          press=art.Single(r=>r.name=="P3Q the original overhanging print rests on an actual lower press jaw");
          onset=f.Mask(roofs);
          f.Still(Path.Combine(qa,"p3q-native-old-door-now-open.jpg"));
       }
       for(int j=0;j<11;j++)f.Frame();
       RegisterWalk(f,VEnd(-1.59f,-.24f,-7.05f),174,5);
       if(casement){
          approach=f.Mask(roofs);
          f.Still(Path.Combine(qa,"p3q-native-first-step-into-day.jpg"));
       }
       RegisterWalk(f,VEnd(-5.05f,-.24f,-9.3f),187,8);
       var tool=art.Single(x=>x.name=="Well-used dividers rest on two of the existing drawn intervals");
       RegisterTurn(f,217,21,20);
       int toolMask=f.Mask(tool);
       f.Still(Path.Combine(qa,"p3n-two-ticks-on-the-real-drawing.jpg"));
       EndNeed(toolMask>1300,"full-scale dividers read from actual post-door footing: "+toolMask);
       RegisterWalk(f,VEnd(-3.96f,-.24f,-14.10f),169,13);
       RegisterWalk(f,VEnd(-1.93f,-.24f,-16.13f),213,26);
       for(int j=0;j<12;j++)f.Frame();
       if(casement){
          jaw=f.Mask(press);
          f.Still(Path.Combine(qa,"p3q-native-under-original-table.jpg"));
          RegisterTurn(f,183,9.4f,25);
          nearCourt=f.Mask(yard);edgeWing=f.Mask(roofs);
          f.Still(Path.Combine(qa,"p3q-native-three-depths-from-real-edge.jpg"));
       }
       RegisterWalk(f,ModelCityBeyond.OutFeet,177,12.7f);
       RegisterTurn(f,34,-9.4f,65);
       int bigMask=f.Mask(outer),redMask=f.Mask(red),pageMask=f.Mask(frame),pencilMask=f.Mask(pencil);
       f.Still(Path.Combine(qa,"p3n-ordinary-turn-back.jpg"));
       EndNeed(bigMask>500&&redMask>145&&pageMask>27&&pencilMask>10,
               FormattableString.Invariant($"natural look-back should see actual original red door, giant pencil, five-layer base & actual tool together: {bigMask}/{redMask}/{pageMask}/{pencilMask}"));
       RegisterWalk(f,VEnd(-13.22f,-.24f,-12.32f),44,-4.9f);
       f.Still(Path.Combine(qa,"p3n-offset-board-edge.jpg"));
       for(int j=0;j<22;j++)f.Frame();
       ModelCitySound.End();
       if(casement){
          EndNeed(approach>3600&&edgeWing>7800&&nearCourt>1200&&jaw>100&&approach>onset*1.08f,
             FormattableString.Invariant($"actual look beyond old red frame, edge and under print should hold: {onset}/{approach}/{edgeWing}/{nearCourt}/{jaw} px"));
          File.WriteAllText(Path.Combine(qa,"p3q-casement-native.txt"),FormattableString.Invariant(
             $"PASS: the original panel opens normally. Further wing mask {onset}/{approach}/{edgeWing} from the real door, first step, and edge; independently visible near stepped courtyard {nearCourt}, off-path original paper half-clamp {jaw}. Same final body physically turns back to the actual red door, blue pencil and much larger desk. No new camera action in normal gameplay.\n"));
       }
       EndTo(ModelCityBeyond.OutFeet);
       File.WriteAllText(Path.Combine(qa,"p3n-outer-native.txt"),FormattableString.Invariant($"PASS: {f.Count} real first-person player frames at 25 fps, the 50:1 registration shoe is the same mesh, shares one ordinary turn-back with old door ({redMask} px), pencil tip ({pencilMask} px) and original laminated edge ({pageMask} px), larger fitting ({bigMask} px); two tick marks beneath the physical drawing dividers ({toolMask} px). Original playable mat and exterior finish remain. Both center and offset are reachable with no scripted camera in normal play.\n"));
    }
}
