using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    static Vector3 VEnd(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    void EndNeed(bool b,string why){if(!b)throw new InvalidOperationException("Beyond the desk: "+why);}
    void EndTo(Vector3 t,float htol=.172f)
    {
        int n;int beforeFalls=beyond.Falls+exhibit.Falls;
        for(n=0;n<920;n++){
            var d=t-Body.position;d.y=0;if(d.magnitude<.052f)break;
            var p=Body.position;Step(d.normalized*Mathf.Min(1,d.magnitude*10),.02f);
            EndNeed(Vector3.Distance(p,Body.position)<.20f,"unexpected teleport during ordinary walk to "+t);
        }
        for(int i=0;i<8;i++)Step(Vector3.zero,.02f);
        EndNeed(n<920&&Mathf.Abs(Body.position.y-t.y)<htol&&beforeFalls==beyond.Falls+exhibit.Falls,
            "physical walk to "+t.ToString("F3")+" actual "+Body.position.ToString("F3"));
    }
    void EndWait(int n){for(int i=0;i<n;i++)Step(Vector3.zero,.02f);}
    // Opt-in offline render of the real native camera following the normal physical walk.
    void EndMovie(string qa)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p2-movie")<0||!beyond.Active)return;
        Directory.CreateDirectory(Path.Combine(qa,"movie"));
        EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(VEnd(-1.62f,-.24f,-7.0f));
        EndTo(VEnd(-1.62f,0,-4.29f));
        var rt=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        var pic=new Texture2D(768,432,TextureFormat.RGB24,false);
        var ordinal=0;
        void Shot(float yaw,float p)
        {
            Body.rotation=Quaternion.Euler(0,yaw,0);
            pitch=p;Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Eyes.targetTexture=rt;Eyes.Render();RenderTexture.active=rt;
            pic.ReadPixels(new Rect(0,0,768,432),0,0,false);pic.Apply();
            File.WriteAllBytes(Path.Combine(qa,"movie",$"{ordinal++:D04}.jpg"),pic.EncodeToJPG(94));
            Eyes.targetTexture=null;RenderTexture.active=null;
        }
        void Walk(Vector3 goal,float yaw,float p)
        {
           for(int i=0;i<260;i++){
              var d=goal-Body.position;d.y=0;if(d.magnitude<.055f)break;
              var old=Body.position;Step(d.normalized*Mathf.Min(1,d.magnitude*9),1f/24f);
              EndNeed(Vector3.Distance(old,Body.position)<.24f,"native cinematic record must use real walking only");
              Shot(yaw,p);
           }
           EndNeed((new Vector2(Body.position.x-goal.x,Body.position.z-goal.z)).magnitude<.063f,"movie reaches the actual path point");
        }
        void Witness(string name){
           string f=Path.Combine(qa,"p3a-walkstills");Directory.CreateDirectory(f);
           File.Copy(Path.Combine(qa,"movie",$"{ordinal-1:D4}.jpg"),Path.Combine(f,name+".jpg"),true);
           File.AppendAllText(Path.Combine(qa,"p3a-native-path.txt"),FormattableString.Invariant($"{name}: native walking frame {ordinal-1:D4}, eyes {Eyes.transform.position:F3}, yaw {Body.eulerAngles.y:F1}, vertical FOV {Eyes.fieldOfView:F0}.\n"));
        }
        var pencil=beyond.exactStudio.parent.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Outer carpenter pencil (same six opening meshes at 50x)");
        var pose=pencil.position;var pieces=pencil.GetComponentsInChildren<MeshFilter>(true);
        EndNeed(pieces.Length==6&&pieces.All(m=>m.sharedMesh),"genuine six-piece pencil retained in the more expansive room");
        for(int i=0;i<15;i++)Shot(180,0);Witness("01_real_red_door");
        Walk(VEnd(-1.59f,-.24f,-7.05f),180,1.4f);Witness("02_one_continuous_crossing");
        Walk(VEnd(-5.05f,-.24f,-9.3f),189,0);Witness("03_the_point_on_the_plan");
        Walk(VEnd(-3.96f,-.24f,-14.10f),167,11.1f);
        Walk(VEnd(-1.93f,-.24f,-16.13f),217,27.5f);
        EndNeed(beyond.Active&&beyond.State.finished,"near-edge look-down must stand on the old real mat, no fall");
        for(int i=0;i<24;i++)Shot(217,27.5f);
        Walk(ModelCityBeyond.OutFeet,177,12.7f);
        for(int i=1;i<=69;i++){
          float t=Mathf.SmoothStep(0,1,i/69f);
          Shot(Mathf.Lerp(177,34,t),Mathf.Lerp(12.7f,-9.4f,t));
        }
        for(int i=0;i<27;i++)Shot(34,-9.4f);Witness("04_return_to_the_same_open_red_door");
        EndNeed(Vector3.Distance(pencil.position,pose)<.001f,"true pencil stays on the original table while the player's feet move");
        var exactDesk=beyond.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name=="SM_MC_L0_CentralDraftingTable_Main");
        var lamp=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name=="Same spun brass lamp at workshop scale at the real 50:1 scale");
        var dIn=Eyes.WorldToViewportPoint(exactDesk.bounds.center);var lampIn=Eyes.WorldToViewportPoint(lamp.bounds.center);
        EndNeed(dIn.z>0&&lampIn.z>0&&dIn.x>.02f&&dIn.x<.98f&&lampIn.x>.02f&&lampIn.x<.98f&&dIn.y>.02f&&dIn.y<.98f&&lampIn.y>.02f&&lampIn.y<.98f,
                "real original desk and exact 50x lamp share the normal camera frustum");
        Walk(VEnd(-13.22f,-.24f,-12.32f),48,-8.7f);
        for(int i=0;i<20;i++)Shot(48,-8.7f);
        // With the player's eyes, turn back the other way and look into the newly exposed real court.
        for(int i=1;i<=38;i++){
           float u=Mathf.SmoothStep(0,1,i/38f);Shot(Mathf.Lerp(48,68,u),Mathf.Lerp(-8.7f,-6.8f,u));
        }
        Walk(VEnd(-7.68f,-.24f,-12.32f),62,-6.4f);
        var court=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name=="Worn side court coping catches afternoon light");
        var annex=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name=="Long linen-like pale gable behind the east bay");
        var c0=Eyes.WorldToViewportPoint(court.bounds.center);var c1=Eyes.WorldToViewportPoint(annex.bounds.center);
        EndNeed(c0.z>45&&c1.z>c0.z+12&&c0.x>0&&c0.x<1&&c1.x>0&&c1.x<1,"normal walk should uncover the real court wall with a further range behind it");
        for(int i=0;i<20;i++)Shot(62,-6.4f);
        rt.Release();Destroy(rt);Destroy(pic);
        File.WriteAllText(Path.Combine(qa,"native-movie.txt"),FormattableString.Invariant($"PASS: {ordinal} actual native Player camera frames at 24 fps, inherited FOV {Eyes.fieldOfView:F1}, actual walking and then real natural-style turn. Standard camera coordinates: exact desk {dIn:F3}, same 50:1 lamp {lampIn:F3}. Court geometry depths {c0.z:F2} and {c1.z:F2}. These bounds do not prove visibility; review actual frames. The input is run only in the explicitly opted-in QA mode.\n"));
    }
    void ProveBeyondNative()
    {
        var q=beyond;var lines=new List<string>();var qa=Path.GetDirectoryName(ModelCityChapterStitch.Report);
        try {
           EndNeed(q&&exhibit.State.exited&&!q.Active,"all ten and G1E physically crossed");
           EndTo(q.hallFoot.position);float bodyYaw=Body.eulerAngles.y;pitch=11.1f;
           EndNeed(Operate(false)&&q.Active&&q.State.visited&&Anchor==18&&
                  Mathf.Abs(Mathf.DeltaAngle(bodyYaw,Body.eulerAngles.y))<.02f&&
                  Mathf.Abs(Mathf.DeltaAngle(11.1f,Eyes.transform.localEulerAngles.x))<.02f,
                  "return from G1E uses ordinary red door with no change in gaze");
           EndNeed(Eyes.cullingMask==(1<<ModelCityBeyond.ArtLayer)&&q.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Length>=100,
                  "the workshop is actually built and hides the previous spaces");
           EndTo(VEnd(.81f,0,-2.48f));var w=q.witness.position;
           EndTo(VEnd(.81f,0,-1.05f));EndNeed(q.CloseToTable&&Vector3.Distance(q.witness.position,w)>.014f,
                  "quiet .02x response on the original miniature during natural walk");
           SameDeskInside(qa);
           EndTo(VEnd(-1.03f,0,-2.45f));EndTo(ModelCityBeyond.DoorFeet);
           for(int i=0;i<39;i++)Step(Vector3.back,.02f);
           EndNeed(Body.position.z>174.62f&&!q.State.crossed&&!q.State.open,"the original aperture is physically closed");
           EndNeed(Operate(false)&&q.Opening&&!q.State.open,"open physical hinged leaf");
           EndWait(10);
           EndNeed(Load(Encode())&&Anchor==19&&!q.State.open&&!q.Opening,"reloading mid-swing restores the safe inside threshold");
           if(ModelCitySound.Trace){
              using var latch=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3p-door"));
              RegisterAim(180,0);
              ModelCitySound.Begin("door",25f);
              for(int j=0;j<8;j++){EndWait(2);latch.Frame();}
              bool audition=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4e-film")>=0;
              var hardware=q.returnGateRegister;int atRest=0;float swing=0;
              var moved=Quaternion.identity;var mounted=Quaternion.identity;
              if(audition){
                 EndNeed(hardware&&hardware.arm&&hardware.transform.IsChildOf(q.doorPivot)&&hardware.Stroke==0,
                    "same fitted grip settles on old restore before the second native E");
                 atRest=latch.Mask(hardware.arm.GetComponent<MeshRenderer>());
                 moved=hardware.arm.localRotation;mounted=q.doorPivot.localRotation;
                 latch.Still(Path.Combine(qa,"p4e-return-latch-closed-at-the-ordinary-e.jpg"));
              }
              EndNeed(Operate(false),"re-open original aperture after restore");
              for(int j=0;j<26;j++){
                 EndWait(2);latch.Frame();
                 if(audition&&j==1){
                     swing=Quaternion.Angle(moved,hardware.arm.localRotation);
                     EndNeed(swing>=30&&!q.State.open&&q.Opening&&Quaternion.Angle(mounted,q.doorPivot.localRotation)>1f,
                        "real latch rides and releases on the original partly opening leaf");
                     latch.Still(Path.Combine(qa,"p4e-return-latch-moving.jpg"));
                 }
              }
              if(audition){
                 File.WriteAllText(Path.Combine(qa,"p4e-return-latch-action.txt"),FormattableString.Invariant(
                    $"Existing closed threshold angle, latch {atRest}px. Frame 2 release rotates the actual mounted grip {swing:F2} degrees relative to its real leaf. No forward walk/camera cut. Settled stroke {hardware.Stroke:F3}.\n"));
                 EndNeed(atRest>500&&hardware.Stroke==0,"fitted release reads before E and settles when fully pedestrian-passable");
              }
              ModelCitySound.End();
           }else{EndNeed(Operate(false),"re-open original aperture after restore");EndWait(36);}
           EndNeed(q.State.open&&!q.Opening&&!q.State.finished,"opening or clicking alone cannot finish");
           lines.Add("PASS: view-preserving re-entry; original studio and silhouette; real closed leaf; an interrupted swing restores the safe inside threshold.");
           Body.rotation=Quaternion.Euler(0,173.3f,0);
           float angle=Body.eulerAngles.y;
           EndTo(VEnd(-1.52f,-.08f,-5.76f));EndTo(VEnd(-1.50f,-.24f,-6.92f));
           EndNeed(q.State.crossed&&Anchor==20&&!q.State.finished,"first paper step and mat walked without a scene or gaze cut");
           EndNeed(Mathf.Abs(Mathf.DeltaAngle(angle,Body.eulerAngles.y))<.02f&&
               Physics.Raycast(Body.position+Vector3.up*.85f,Vector3.down,out var cut,.95f,1<<ModelCityBeyond.ArtLayer)&&cut.transform==q.mat,
               "mat really holds the player, and camera remained ours");
           EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(ModelCityBeyond.OutFeet);
           EndNeed(q.State.finished&&Anchor==21&&q.Active,"walk beyond the tiny room into the much larger tabletop");
           var eyes=Body.position+Vector3.up*1.65f;
           var face=VEnd(-4.6f,1.7f,-5.48f);
           EndNeed(Physics.Linecast(eyes,face,out var hit,1<<ModelCityBeyond.ArtLayer)&&hit.transform.IsChildOf(q.exactStudio),
               "natural player location has sight back to the same physical studio wall");
           EndNeed(Eyes.cullingMask==(1<<ModelCityBeyond.ArtLayer),"outside and inside stayed one space");
           lines.Add("PASS: uninterrupted offsets cross the original doorway, supporting board and cutting mat; visible original wall from reachable eyes; completing did not turn the camera.");
           EndRegisterStudy(qa);
           EndMovie(qa);
           SameDeskOutside(qa);
           P3VWorkingRoom(qa);
           ModelCitySound.Finish();
           File.WriteAllLines(Path.Combine(qa,"beyond-proof.txt"),lines);
           ModelCityChapterStitch.Finish(0,"PASS: ten original main puzzles, then full Beyond the Desk first-person finale to actual outer table and natural look-back landmark.");
        }catch(Exception e){lines.Add(e.ToString());File.WriteAllLines(Path.Combine(qa,"beyond-proof.txt"),lines);throw;}
    }
    void LoadBeyondNative()
    {
        try{
            Initialize(true);var q=beyond;
            EndNeed(q&&q.Active&&q.State.finished&&Anchor==21&&exhibit.State.exited,
                "cold reopen on the exterior table after main chapter intact");
            EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(VEnd(-1.62f,-.24f,-6.90f));
            EndTo(VEnd(-1.65f,0,-4.58f));EndTo(VEnd(-1.15f,0,-2.49f));EndTo(ModelCityBeyond.ReturnFeet);
            EndNeed(Operate(false)&&!q.Active&&Anchor==17&&exhibit.State.exited&&q.State.finished,
                  "you can turn around, retrace the board to the same studio, and return to Q10 without losing completed state");
            P4VProof(P4VWrongLatch()==0&&P4VCount("silent-passage")==1&&ModelCitySound.ProofCount("threshold_open")==0,
                "tail cold exterior save returned to Q10 without pretending to release the already open hinge");
            ModelCityChapterStitch.Finish(0,"PASS: cold reopen on outside mat; same physical entrance in reverse; normal studio return to G1E preserves all state.");
        }catch(Exception e){ModelCityChapterStitch.Finish(79,"FAIL: "+e);}
    }
}
