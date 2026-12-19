using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityP0
{
    // Invoked only by the explicit Mac proof replay; game camera, movement and interactions are unmodified.
    bool P4EFirstCatch=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4e-film")>=0;
    bool P4DFirstLight=>!P4EFirstCatch&&Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4d-film")>=0;
    bool P4CEntryMovie=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4c-film")>=0;
    bool P3HThresholdNative(string qa)
    {
       if(!P2DCanyonNativePhotoEnabled&&!P4CEntryMovie)return false;
       var smallObject=GameObject.Find("P3H actual hand-size folding square");
       var largeObject=GameObject.Find("P3H true fiftyfold folding square");
       if(!smallObject||!largeObject)return false;
       if(Zone!=0||State.stage!=0)throw new InvalidOperationException("opening proof needs a true new game");
       string outDir=Path.Combine(qa,"movie-p3h");Directory.CreateDirectory(outDir);
       var cam=playerCamera;var old=cam.targetTexture;
       var rt=new RenderTexture(900,506,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       var img=new Texture2D(900,506,TextureFormat.RGB24,false);
       var material=new Material(Shader.Find("Unlit/Color")){color=new Color(1,0,1,1)};
       int k=0;
       var small=smallObject.GetComponent<MeshRenderer>();var big=largeObject.GetComponent<MeshRenderer>();
       void Frame(float yaw,float down)
       {
          Body.rotation=Quaternion.Euler(0,yaw,0);cam.transform.localRotation=Quaternion.Euler(down,0,0);
          Capture();
          File.WriteAllBytes(Path.Combine(outDir,$"{k++:D04}.jpg"),img.EncodeToJPG(94));ModelCitySound.Frame();
       }
       void Capture()
       {
          cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
          img.ReadPixels(new Rect(0,0,900,506),0,0,false);img.Apply();
          cam.targetTexture=old;RenderTexture.active=null;
       }
       int Visible(MeshRenderer target,int slot=-1)
       {
          var m=target.sharedMaterials;var bg=cam.backgroundColor;
          try{
             target.sharedMaterials=m.Select((oldPaint,i)=>slot<0||i==slot?material:oldPaint).ToArray();cam.backgroundColor=Color.black;
             Capture();
             return img.GetPixels32().Count(x=>x.r>238&&x.g<21&&x.b>238);
          }finally{target.sharedMaterials=m;cam.backgroundColor=bg;}
       }
       void NeedPhysical(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
       MeshRenderer Named(string n)=>GameObject.Find(n)?.GetComponent<MeshRenderer>();
       var nearVent=P4CEntryMovie?Named("P4C actual repaired sash before the red door"):null;
       var largeVent=P4CEntryMovie?Named("P4C the actual same repaired sash fifty times larger"):null;
       var actualOutdoors=P4CEntryMovie?Named("P4C three real depths beyond the actual sash"):null;
       var proof=new System.Collections.Generic.List<string>();
       if(P4CEntryMovie&&(!nearVent||!largeVent||!actualOutdoors||nearVent.GetComponent<MeshFilter>().sharedMesh!=largeVent.GetComponent<MeshFilter>().sharedMesh||
            !nearVent.sharedMaterials.SequenceEqual(largeVent.sharedMaterials)||Mathf.Abs(largeVent.transform.lossyScale.x/nearVent.transform.lossyScale.x-50f)>.0007f))
            throw new InvalidOperationException("one physical repair vent at exact 50:1 with actual third-dimension roof scene");
       int nVent=0,roof=0,gapVent=0,fullVent=0;
       float firstSeparation=0;
       float KnownRoofSeparation(Vector3 where)
       {
          float X(Vector3 w){
             var q=Quaternion.Euler(0,-20,0)*(w-where);
             if(q.z<=0)throw new InvalidOperationException("genuine roof vertices must be beyond the original windows");
             return q.x/q.z*(253f/Mathf.Tan(32*Mathf.Deg2Rad));
          }
          // Confirm depth of the two authored roofs from two originally accessible points, at a
          // shared reference angle. This does not rotate the player or modify picture rendering.
          return X(new Vector3(-30.6f,2.223f,10.14f))-X(new Vector3(-38.68f,3.06f,17.21f));
       }
       void Continue(Vector3 pos,float pace,float yaw0,float yaw1,float y0,float y1)
       {
          var start=Body.position;float total=Vector2.Distance(new Vector2(start.x,start.z),new Vector2(pos.x,pos.z));
          if(total<.003f)return;
          int i=0;for(;i<750;i++){
             var q=pos-Body.position;q.y=0;if(q.magnitude<.055f)break;
             var origin=Body.position;SimMove(q.normalized*Mathf.Min(pace,q.magnitude*8f),1f/24f);Physics.SyncTransforms();
             if(Vector3.Distance(origin,Body.position)>.32f||Body.position.y<-.14f||Body.position.y>.20f)
                throw new InvalidOperationException($"Opening proof must follow the real floor: {Body.position} -> {pos}");
             float distance=Vector2.Distance(new Vector2(Body.position.x,Body.position.z),new Vector2(pos.x,pos.z));
             float a=Mathf.SmoothStep(0,1,1-Mathf.Clamp01(distance/total));
             Frame(Mathf.Lerp(yaw0,yaw1,a),Mathf.Lerp(y0,y1,a));
          }
          for(int j=0;j<6;j++){SimMove(Vector3.zero,.02f);Frame(yaw1,y1);}
          if(i==750)throw new InvalidOperationException("The real opening approach is blocked, no camera reposition allowed.");
       }
       void Keep(string name)
       {
          var full=Path.Combine(outDir,$"{k-1:D04}.jpg");File.Copy(full,Path.Combine(qa,"p3h-"+name+".jpg"),true);
       }
       try{
          var start=Body.position;
          P4MTablePair(qa,"entry-default");
          if(P4EFirstCatch)NeedPhysical(!PressFirstRegister(Near())&&State.stage==0,
              "the proposed visual device cannot be used from the original out-of-reach starting point");
          ModelCitySound.Begin("opening",24f);
          Frame(20,0);
          P4MTablePair(qa,"entry-original");
          int startPixels=Visible(small);
          if(P4CEntryMovie){
            Keep("p4c-start-window");
            nVent=Visible(nearVent); roof=Visible(actualOutdoors);firstSeparation=KnownRoofSeparation(cam.transform.position);
            proof.Add(FormattableString.Invariant($"small-entry {cam.transform.position:F4} FOV={cam.fieldOfView:F0}: vent {nVent}, actual exterior roof surfaces {roof}px."));
          }
          for(int j=0;j<16;j++){float t=Mathf.SmoothStep(0,1,(j+1)/16f);Frame(Mathf.Lerp(20,41,t),Mathf.Lerp(0,11,t));}
          Continue(new Vector3(-38.10f,0,-3.10f),.63f,41,45,11,28);
          for(int j=0;j<17;j++)Frame(45,28);
          int shown=Visible(small);Keep("hand-native");
          P4MTablePair(qa,"approach");
          if(P4DFirstLight){
             var sheet=Named("P4D unfinished sheet fixed to the original work table");
             NeedPhysical(sheet&&sheet.enabled,"original worktable new physical study sheet");
             int pixels=Visible(sheet);
             var mat=sheet.bounds;
             File.WriteAllText(Path.Combine(qa,"p4d-start-sheet.txt"),
                  FormattableString.Invariant($"Same natural approach {cam.transform.position:F4}, lens {cam.fieldOfView:F0}. Real unfinished sheet {pixels}px. Existing small folding square {shown}px.\n"));
             NeedPhysical(pixels>600&&shown>800,"new work materials must read without hiding the original tool: "+pixels+"/"+shown);
          }
          if(P4CEntryMovie){
             float relativeParallax=Mathf.Abs(KnownRoofSeparation(cam.transform.position)-firstSeparation);
             proof.Add(FormattableString.Invariant($"two real roof depths: relative projection shifts {relativeParallax:F2} px at a shared reference angle between two physical controller positions."));
             if(relativeParallax<5.0f)throw new InvalidOperationException("near and far roof geometry must separate in parallax, not use one painted panel");
          }
          if(startPixels<15||shown<60)throw new InvalidOperationException($"The hand scale folding square must be seen from the original studio view and nearby: {startPixels}/{shown}");
          Continue(new Vector3(-40.85f,0,-3.48f),.86f,45,-4,28,2);
          if(P4EFirstCatch){
             var gate=firstGateRegister;
             NeedPhysical(gate&&gate.arm&&cam.fieldOfView==64&&Mathf.Approximately(gate.Stroke,0),
                "one actual ready register on original G01; 64-degree optics unchanged");
             P4PMiniatureEye(qa,"at-the-real-first-door");
             var clip=gate.arm.GetComponent<MeshRenderer>();
             var home=cam.transform.position;var heading=Body.eulerAngles.y;
             int ready=Visible(clip),blue=Visible(clip,2);
             int beforeFrame=k-1;
             Vector3 Project(Vector3 contact)=>cam.WorldToViewportPoint(gate.arm.TransformPoint(contact));
             var top=Project(new Vector3(-.46f,.096f,-.025f));var bottom=Project(new Vector3(-.40f,-.085f,-.029f));
             bool InView(Vector3 spot)=>spot.z>0&&spot.x>.07f&&spot.x<.93f&&spot.y>.09f&&spot.y<.91f;
             Keep("p4e-latch-before-the-original-e");
             NeedPhysical(NeutralInteraction(Near())=="Open the red door"&&PressFirstRegister(Near())&&State.stage==0&&Zone==0,
                "original existing input on the backed register, still inside before it releases");
             var original=gate.arm.localRotation;int pressing=0;
             var expected=TestSerialization();
             NeedPhysical(!PressFirstRegister(Near()),"the same first E cannot queue a second first E");
             for(int j=0;j<2;j++)AdvanceFirstRegister(.025f);
             CancelFirstRegister();
             NeedPhysical(gate.Stroke==0&&TestSerialization()==expected&&Events.Count==0&&PressFirstRegister(Near()),
                  "canceling a loose register retains the original ready state and no halfway save");
             for(int j=0;j<4;j++){
                SimMove(Vector3.zero,.026f);
                Frame(-4,2);
             }
             pressing=Visible(clip);var pressedBlue=Visible(clip,2);
             Keep("p4e-latch-in-the-original-stroke");
             float rotate=Quaternion.Angle(original,gate.arm.localRotation);
             NeedPhysical(State.stage==0&&Zone==0&&rotate>21&&Vector3.Distance(home,cam.transform.position)<.015f&&
                 Mathf.Abs(Mathf.DeltaAngle(heading,Body.eulerAngles.y))<.1f&&Events.All(v=>!v.StartsWith("enter:")),
                 "real arm flexes in the normal camera before the accepted latch commits");
             for(int j=0;j<4&&Zone==0;j++){
                SimMove(Vector3.zero,.026f);
                if(Zone==0)Frame(-4,2);
             }
             NeedPhysical(Zone==1&&State.stage==1&&Events.Count(v=>v.StartsWith("enter:"))==1&&gate.Stroke==0,
                  "one old warp, one old save and no new action/solution state");
             File.WriteAllText(Path.Combine(qa,"p4e-entry-register.txt"),FormattableString.Invariant(
                 $"Original E eye {home:F4}, yaw {heading:F2}, FOV {cam.fieldOfView:F0}. Frame {beforeFrame:D4}. Actual clip pixels ready/stroking {ready}/{pressing}, separate blue lower prong {blue}/{pressedBlue}. Both physical tip projections {top:F3} and {bottom:F3} within safe frame {InView(top)&&InView(bottom)}. Drawn rotation {rotate:F3} degrees; one original enter after {ModelCityGateRegister.StrokeSeconds:F3}s, no added save field.\n"));
             NeedPhysical(ready>2700&&pressing>700&&blue>140&&pressedBlue>100&&InView(top)&&InView(bottom),
                  "both prongs must be legible at original E, not merely a cropped metal tip: "+ready+"/"+pressing+" blue "+blue+"/"+pressedBlue+" projected "+top+"/"+bottom);
          }else if(NeutralInteraction(Near())!="Open the red door"||!InteractById("enter")||Zone!=1||State.stage!=1)
             throw new InvalidOperationException("P3H must use the existing red scale door from the actual original reach point.");
          if(Mathf.Abs(Body.rotation.eulerAngles.y-58)>.06f)throw new InvalidOperationException("default scale door heading was changed");
          Frame(58,0);
          int hidden=Visible(big);Keep("behind-native");
          if(P4CEntryMovie){
            gapVent=Visible(largeVent);
            proof.Add(FormattableString.Invariant($"dark passage native {cam.transform.position:F4}: 50x vent {gapVent}px."));
          }
          var paper=GameObject.Find("The two dark root plies and three shaped blind cuts on the original actual wall");
          var wall=paper?paper.GetComponent<MeshRenderer>():null;
          int insideEntry=wall?Visible(wall):0,nextUnder=0,afterUnderside=0;
          if(wall)Keep("paper-entry-native");
          for(int j=0;j<10;j++)Frame(58,0);
          Continue(new Vector3(13.15f,0,15.52f),.86f,58,59,0,0);
          if(wall){nextUnder=Visible(wall);Keep("paper-under-native");}
          Continue(new Vector3(15.50f,0,16.68f),.86f,59,57,0,0);
          if(wall)Keep("paper-edge-native");
          Continue(new Vector3(17.37f,0,17.39f),.72f,57,54,0,1);
          int door=Visible(big);Keep("reveal-native");
          if(wall){
             afterUnderside=Visible(wall);
             if(insideEntry<1500||nextUnder<3300||afterUnderside>nextUnder*.35f||hidden>65||door<340)
                throw new InvalidOperationException($"The original doorway must retain actual wall cover and reveal the same ruler: paper {insideEntry}/{nextUnder}/{afterUnderside}, ruler {hidden}/{door}");
             File.WriteAllText(Path.Combine(qa,"p3i-cut-native.txt"),FormattableString.Invariant($"PASS: native original door and actual 64 degree first-person mover, after using the original entrance. Render mask on the replacement physical wall from door {insideEntry} px to under the unchanged collider roof {nextUnder} px to exposed ruler reveal {afterUnderside} px. Original matched ruler at entrance {hidden} px and emerging {door} px. No jumps or forced perspective in ordinary play. The photographic samples are checked separately for the new blind cut and daylight.\n"));
          }
          Continue(new Vector3(18.86f,0,18.12f),.68f,54,47,1,2);
          int grown=Visible(big);Keep("city-native");
          if(P4CEntryMovie){
            fullVent=Visible(largeVent);Keep("p4c-restored-yard");
            proof.Add(FormattableString.Invariant($"step beyond actual roof {cam.transform.position:F4}: 50x vent {fullVent}px. Fold ruler {grown}px."));
            File.WriteAllLines(Path.Combine(qa,"p4c-opening-window.txt"),proof);
            if(cam.fieldOfView!=64||nVent<30||roof<3000||gapVent>28||fullVent<180)
              throw new InvalidOperationException("real small vent / outdoor / blocked by old canopy / enlarged vent measurements "+nVent+"/"+roof+"/"+gapVent+"/"+fullVent);
          }
          if(hidden>65||Math.Max(door,grown)<340||Math.Max(door,grown)<Math.Max(1,hidden)*3)
             throw new InvalidOperationException($"The same square must be mostly hidden when entering and visibly unfold in the unchanged real route: {hidden}, {door}, {grown}");
          for(int j=0;j<18;j++)Frame(47,2);
          Continue(new Vector3(20.02f,0,19.50f),.76f,47,59,2,3);
          int frames=k;
          var target=small.GetComponent<MeshFilter>().sharedMesh;
          if(target!=big.GetComponent<MeshFilter>().sharedMesh||Mathf.Abs(big.transform.lossyScale.x/small.transform.lossyScale.x-50f)>.0012f)
            throw new InvalidOperationException("1:50 matched clue must use the same mesh at exact 50x world scale");
          File.WriteAllText(Path.Combine(qa,"p3h-scale-native.txt"),FormattableString.Invariant($"PASS: {frames} true first-person frames at 24 fps in the unchanged new game, beginning at original visible studio spawn {start:F3}; ordinary existing red door action raises the stage to 1. Exact same folding-square mesh and materials, 50:1. Solid-mask pixel samples on native actual route, not player-attention evidence: small spawn {startPixels}, approached {shown}, big at entry {hidden}, comes out of passage {door}, after several steps {grown}. Camera remains normal for all players; only the opt-in review turns view during the recorded walk.\n"));
          var cardObject=GameObject.Find("P3J lower natural working plate ends on the original near saddle");
          if(cardObject)
          {
             int startRoll=k;
             const float cutX=32;
             var card=cardObject.GetComponent<MeshRenderer>();
             int paperExit=Visible(card);Keep("street-edge-native");
             Continue(new Vector3(24.10f,0,18.0f),.95f,59,86,3,7);
             int fullApron=Visible(card);Keep("street-apron-native");
             Continue(new Vector3(30.65f,0,18f),.98f,86,90,7,19);
             for(int i=0;i<12;i++)Frame(90,19);
             Keep("street-gap-native");
             bool standingFloor=Physics.Raycast(new Vector3(31.32f,1.25f,18),Vector3.down,1.45f,1<<9,QueryTriggerInteraction.Ignore);
             bool openGap=!Physics.Raycast(new Vector3(34,1.25f,18),Vector3.down,1.45f,1<<9,QueryTriggerInteraction.Ignore);
             bool farFloor=Physics.Raycast(new Vector3(36.73f,1.25f,18),Vector3.down,1.45f,1<<9,QueryTriggerInteraction.Ignore);
             if(State.stage!=1||NeutralInteraction(Near())!="Examine"||!standingFloor||!openGap||!farFloor||
                paperExit<2200||fullApron<2800||Mathf.Abs(card.bounds.max.x-cutX)>.001f)
                throw new InvalidOperationException($"The same unlocked route and neutral empty seat must remain: before={standingFloor} gap={openGap} far={farFloor}, skin {paperExit}/{fullApron}, interaction={NeutralInteraction(Near())}");
             File.WriteAllText(Path.Combine(qa,"p3j-street-native.txt"),FormattableString.Invariant(
                $"PASS: {k-startRoll} additional original first-person movement frames: leave paper edge, follow the actual unchanged surface and reach the same neutral Examine of the empty wood-bridge seats. Paper/wood rendering sampled at {paperExit} and {fullApron} px; exact visual cutoff x32. Actual L1 floor on both shores {standingFloor}/{farFloor}, real empty cut {openGap} before installation. No exposed route hint or new camera behavior in ordinary play.\n"));
          }
          ModelCitySound.End();
          return true;
       }finally{cam.targetTexture=old;RenderTexture.active=null;rt.Release();Destroy(rt);Destroy(img);Destroy(material);}
    }
}
