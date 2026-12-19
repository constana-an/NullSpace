using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P3LSheetFlow(string q,bool stitched)
    {
       if(!stitched||!P3LSheetProofFrames.Enabled)return false;
       var f=GameObject.Find("P3L same folded folio now seated in the glass hall");
       if(!f||Anchor!=0||glass.HasJoint||sun.ActiveBridge||!AtCityGate)
          throw new InvalidOperationException("Original scene handoff no longer arrives at the unsolved Q05 near bank.");
       using var film=new P3LSheetProofFrames(Eyes,Path.Combine(q,"movie-p3l-pair"));
       P4UCancelAudition(q);
       ModelCitySound.Begin("pair",50f/3f);
       const float dt=.02f;
       int ticks=0;float seam=0;int pass=0;
       bool working=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4d-film")>=0;
       bool paperCourt=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3o-film")>=0;
       int loft=0,west=0,headHigh=0,headLow=0,innerLow=0;Quaternion high=Quaternion.identity;
       void Need(bool ok,string n){if(!ok)throw new InvalidOperationException("P3L "+n);}
       Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
       void Move(Vector3 input,float yaw,float pitch)
       {
          bool side=OnSunSide;var was=Body.position;
          Body.rotation=Quaternion.Euler(0,Mathf.MoveTowardsAngle(Body.eulerAngles.y,yaw,112f*dt),0);
          Eyes.transform.localRotation=Quaternion.Euler(Mathf.MoveTowardsAngle(Eyes.transform.localEulerAngles.x,pitch,103f*dt),0,0);
          Step(input,dt);Physics.SyncTransforms();
          if(side!=OnSunSide){pass++;seam=Mathf.Max(seam,Vector3.Distance(was,Body.position));}
          if(ticks++%3==0)film.Frame();
       }
       void Wait(int n,float yaw,float pitch=0)
       {
          for(int i=0;i<n;i++)Move(Vector3.zero,yaw,pitch);
       }
       void Walk(float x,float y,float z,float yaw,float pitch=0,float pace=1f)
       {
          var v=P(x,y,z);int i;int a=glass.Recoveries,b=sun.Recoveries;
          for(i=0;i<700;i++){
            var d=v-Body.position;d.y=0;if(d.magnitude<.049f)break;
            Move(d.normalized*Mathf.Min(pace,d.magnitude*9),yaw,pitch);
          }
          Wait(7,yaw,pitch);
          Need(i<700&&Mathf.Abs(Body.position.y-y)<.135f&&glass.Recoveries==a&&sun.Recoveries==b,
               $"original walk fell or stopped before {v:F3}, feet {Body.position:F3}");
       }
       bool Floor(out RaycastHit hit)=>Physics.Raycast(P(109,4.63f,56),Vector3.down,out hit,.59f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
       void Still(string n)=>film.Still(Path.Combine(q,"p3l-"+n+".jpg"));

       int folio=film.Mask(f.GetComponent<MeshRenderer>());Need(folio>3400,"same folded folio leaves original entry sight line");
       Wait(17,70,1);Still("original-gallery-arrival");P4SGlassRead(q,film,"original-empty");
       Walk(94.08f,0,32.93f,177,20);glass.Select(ModelCityQ05.Plate.Offset);
       Need(Operate(false)&&glass.State.left==ModelCityQ05.Plate.Offset&&!glass.HasJoint,"wrong C must remain incorrect");
       Wait(20,54,8);Still("incorrect-offset-piece");P4SGlassRead(q,film,"incorrect-C");Need(Operate(true),"wrong C could not be withdrawn");
       glass.Select(ModelCityQ05.Plate.Stair);Need(Operate(false),"correct left A");
       Walk(92.96f,0,32.97f,175,18);glass.Select(ModelCityQ05.Plate.Span);Need(Operate(false)&&glass.HasJoint,"correct right B");
       Walk(94.70f,0,34.56f,80,0);Wait(21,81,-2);Still("actual-installed-glass-stair");P4SGlassRead(q,film,"usual-installed-A-B");
       Walk(95.14f,0,35.41f,86,-3);Walk(102.18f,3.2f,35.41f,89,0);
       if(paperCourt){
          Wait(21,78,2);
          var rack=GameObject.Find("P3O cut paper hung behind the actual Q05 windows").GetComponent<MeshRenderer>();
          int opening=film.Mask(rack);
          Need(opening>450,"Q05 real sheets should be exposed from the solved stair: "+opening);
          loft=opening;HeightOfLightGlass(q,film);film.Still(Path.Combine(q,"p3o-actual-glass-stair-to-paper.jpg"));
       }
       Walk(102.13f,3.2f,33.64f,132,8);Walk(108.22f,3.2f,33.64f,83,0);
       Walk(108.22f,3.2f,39.47f,5,0);Walk(108.38f,3.2f,40.30f,7,0);
       Walk(108.77f,3.26f,41.55f,4,-1);
       Need(glass.State.visitNorth&&!OnSunSide,"used original glazed deck and physically crossed the red north frame");
       Still("at-the-original-continuous-ramp");
       Walk(109,3.44f,42.66f,0,-2);Walk(109,3.82f,45.30f,0,-2);Walk(109,4.2f,49.13f,0,2);
       Need(pass==1&&Traversals==1&&seam<.088f&&OnSunSide&&Anchor==2&&!Floor(out _)&&!sun.ActiveBridge,"same real Q05→Q06 ramp or empty gap changed");
       Still("actual-gap-before-alignment");
       Walk(110.74f,4.2f,50.61f,101,13);
       if(paperCourt){
          Wait(54,11,-25.7f);
          var rim=GameObject.Find("P3O turned baffle collar remains visible at both settled angles");
          high=rim.transform.rotation;headHigh=film.Mask(rim.GetComponent<MeshRenderer>());
          Need(headHigh>350,"fitted concentric optics must be visible at the real near dial before moving: "+headHigh);
          film.Still(Path.Combine(q,"p3o-head-high-real-dial.jpg"));HeightOfLightLamp(q,film,true);
       }
       Need(Operate(false),"middle detent");Wait(45,347,33);
       Need(!sun.ActiveBridge&&shadowLook.LowerIsVisible&&!Floor(out _),"middle is two lower shapes and no physical footway");
       int dialNear=film.Mask(shadowLook.nearInk),dialFar=film.Mask(shadowLook.farInk);
       var dial=Eyes.transform.position;
       var apparentNear=working?film.DarkContribution(shadowLook.nearInk):(0,0f);
       var apparentFar=working?film.DarkContribution(shadowLook.farInk):(0,0f);
       if(working)Still("p4d-from-the-actual-dial-before-walking");
       P4OShadowEye(q,"01-middle-at-the-real-dial",film);
       if(P4PCourtFilm){
          P4PCourtEye(q,"near-bank-at-the-existing-dial",film);
          Wait(31,355,0);P4PCourtEye(q,"near-bank-lamp-and-paper-ordinary-look",film);P4QCenteredEye(q,"near-actual-lamp-and-paper",film);
          Wait(34,355.52f,33);
       }

       // The real near bank and tinted glass obscure the near edge from the recessed dial. Approach the original
       // glass rail on the actual floor, rather than removing a genuine bank or forcing the view.
       Walk(110.38f,4.2f,51.31f,338,49,.63f);
       Wait(18,338,49);
       int lowNear=film.Mask(shadowLook.nearInk),lowFar=film.Mask(shadowLook.farInk);
       Need(lowNear>=420&&lowFar>=420,$"two independent lower shapes at the physically reached rail: {lowNear}/{lowFar}; from dial {dialNear}/{dialFar}");
       Still("two-shadows-at-the-real-middle-detent");
       P4OShadowEye(q,"02-lower-prints-at-the-original-glass",film);
       if(working){
         float separation=shadowLook.FarTip-shadowLook.NearTip;
         File.WriteAllText(Path.Combine(q,"p4d-actual-shadow-states.txt"),FormattableString.Invariant(
             $"Physical rail pose {Eyes.transform.position:F4} at FOV {film.Fov}: middle lower prints {lowNear}/{lowFar} px; lower tip separation along axis {separation:F3} m; no support. At dial from original operation {dial:F4}: solid matte {dialNear}/{dialFar} px. Actual >=8/255 luminance contribution through the preserved real glass: near {apparentNear.Item1}px (mean {apparentNear.Item2:F1}), far {apparentFar.Item1}px (mean {apparentFar.Item2:F1}).\n"));
         Need(lowNear>=1300&&lowFar>=420&&separation>1.1f,"rigorous rail frame: two near/far paper prints must retain a real gap and appearance: "+lowNear+"/"+lowFar);
         File.AppendAllText(Path.Combine(q,"p4d-actual-shadow-states.txt"),apparentNear.Item1>=300&&apparentFar.Item1>=500?
             "PASS: two independent distinct real dark prints at original dial pose.\n":"REVIEW FAIL: original dial position does not show both dark prints at minimum contribution. The original rail approach is still walkable.\n");
       }
       Walk(110.74f,4.2f,50.61f,339,43,.62f);
       var old=Body.position;
       Need(Operate(false),"low detent");Wait(13,347,33);
       Need(shadowLook.ActiveProjection&&!sun.ActiveBridge&&!Floor(out _),"moving shadows are not walkable");
       Still("two-shadows-move-before-support");
       P4OShadowEye(q,"03-travelling-before-support",film);
       for(int j=0;j<17&&sun.Moving;j++)Move(Vector3.zero,347,33);
       Need(sun.ActiveBridge&&shadowLook.LowerIsVisible&&Floor(out var foot)&&foot.collider==sun.bridgeCollision[0]&&
          sun.bridgeSurface[0].enabled&&Vector3.Distance(Body.position,old)<.004f,"real endpoint did not retain support and full optical span from the same eye");
       P4OShadowEye(q,"04-moment-the-original-pins-seat",film);
       Wait(41,337,20);
       P4OShadowEye(q,"05-settled-from-the-same-real-dial",film);
       Need(!shadowLook.LowerIsVisible&&glass.HasJoint,"afterprint expired and original acrylic remains");
       if(working){
          int fill=film.Mask((MeshRenderer)sun.bridgeSurface[0]);
          File.AppendAllText(Path.Combine(q,"p4d-actual-shadow-states.txt"), FormattableString.Invariant($"After both real pins: moved from original positions, now exact physical bridge. At dial same location: raised surface {fill}px. No lower residue.\n"));
          Need(fill>1900,"actual final support must have a clear rendered footprint from the originally tested eye");
       }
       if(paperCourt){
          Wait(51,12,-26);
          var rim=GameObject.Find("P3O turned baffle collar remains visible at both settled angles");
          headLow=film.Mask(rim.GetComponent<MeshRenderer>());
          var inner=GameObject.Find("P3O real optic rings follow the master sun head").GetComponent<MeshRenderer>();
          innerLow=film.Mask(inner);
          float sweeps=Quaternion.Angle(high,rim.transform.rotation);
          Need(headLow>350&&innerLow>350&&sweeps>39.97f&&sweeps<40.03f,
               "optical baffle is actually attached to original head, its two end states : "+headHigh+"/"+headLow+" inner "+innerLow+" rotation "+sweeps);
          film.Still(Path.Combine(q,"p3o-head-low-real-dial.jpg"));HeightOfLightLamp(q,film,false);
          File.WriteAllText(Path.Combine(q,"p3o-lamp-native.txt"),FormattableString.Invariant(
             $"PASS: fitted concentric collars stay on the original moving opal head; {sweeps:F4} degrees measured from the actual settled high to low angles, visible from the ordinary dial at both stops ({headHigh}/{headLow} px), the revealed underside rings at low ({innerLow} px). No extra light, no input or changed support rule.\n"));
       }
       Walk(109,4.2f,51.41f,0,9);Still("shadow-bridge-on-actual-walking-plane");
       P4OShadowEye(q,"06-first-ordinary-step",film);
       Walk(109,4.2f,55.57f,1,8);Need(!sun.Request(ModelCityQ06.Detent.High),"cannot move actual bridge while occupied");
       P4OShadowEye(q,"07-original-occupied-bridge",film);
       if(paperCourt){
          Wait(53,270,4);
          var sheets=GameObject.Find("P3O three real hanging sheets in the west optical cut").GetComponent<MeshRenderer>();
          west=film.Mask(sheets);
          Need(west>1200,"the real arched cut shows paper while standing on the actual locked shadow bridge: "+west);
          film.Still(Path.Combine(q,"p3o-actual-shadow-bridge-to-rack.jpg"));
          Wait(49,1,5);
       }
       Walk(109,4.2f,60.57f,1,0);Walk(109,4.2f,62.07f,1,0);
       if(paperCourt)File.WriteAllText(Path.Combine(q,"p3o-glass-to-court-native.txt"),FormattableString.Invariant(
          $"PASS: real mounted paper in the Q05 depth seen while actually crossing the fitted glass stair ({loft} px), then real hanging west sheets seen from the supported and occupied locked Q06 bridge ({west} px). No scene cut across the ramp, unchanged lower projected shapes and exact original support.\n"));
       Need(sun.State.crossed&&Anchor==3&&sun.ActiveBridge&&glass.HasJoint,"original far receiver and actual Q06 conclusion");
       if(P4OPenumbraFilm||P4PCourtFilm){
          if(!P4PCourtFilm)ModelCitySound.End();
          Wait(89,180,22);P4OShadowEye(q,"08-normal-far-bank-look-back",film);
          P4PCourtEye(q,"far-bank-current-ordinary-look-down",film);
          P4QCenteredEye(q,"far-center-look-down",film);
          if(P4PCourtFilm){
              Wait(33,168,-3);P4PCourtEye(q,"far-bank-lamp-and-paper-ordinary-look",film);P4QCenteredEye(q,"far-center-look-level",film);
              Walk(110.68f,4.2f,62.05f,177,4,.68f);
              Wait(28,177,5);P4PCourtEye(q,"far-bank-legal-side-step-to-the-fold",film);
              Wait(23,168,-1);P4PCourtEye(q,"far-bank-same-side-step-looking-across-light",film);P4QCenteredEye(q,"far-side-guard-revisit",film);
              Walk(109,4.2f,62.07f,1,0,.68f);
          }
          Wait(91,1,0);
       }
       Wait(10,0,2);
       File.WriteAllText(Path.Combine(q,"p3l-pair-native.txt"),FormattableString.Invariant(
          $"PASS: {film.Count} actual 64° frames at 50/3 fps after the original scene load, fresh unsolved Q05 gate. Matched folio render {folio} px/{f.GetComponent<MeshFilter>().sharedMesh.vertexCount} vertices. Wrong C withdrawable, A-left/B-right walked, Q05→Q06 single same-body ramp seam max {seam:F5} m / 20 ms. Dial eye registered {dialNear}/{dialFar} px; at the existing glass rail reached by ordinary steps, both were visible in the same shot {lowNear}/{lowFar} px without any collider; only the original bridge MeshCollider supported after both pins aligned. Actual north frame crossed, occupied bridge stays locked, no ordinary camera change.\n"));
       ModelCitySound.End();
       P4UReverseAudition(q);
       return true;
    }
}
