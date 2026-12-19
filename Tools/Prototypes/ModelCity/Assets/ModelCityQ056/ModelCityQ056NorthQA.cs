using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    void NorthNeed(bool condition,string note)
    {
        if(!condition)throw new InvalidOperationException("Q07: "+note);
    }
    void NorthTo(float x,float y,float z)
    {
        var t=new Vector3(x,y,z);int n,a=glass.Recoveries,b=sun.Recoveries,c=northGallery.Falls;
        for(n=0;n<760;n++){
            var d=t-Body.position;d.y=0;if(d.magnitude<.05f)break;
            Step(d.normalized*Mathf.Min(1,d.magnitude*10f),.02f);
        }
        for(int j=0;j<8;j++)Step(Vector3.zero,.02f);
        NorthNeed(n<760&&Math.Abs(Body.position.y-y)<.147f&&glass.Recoveries==a&&sun.Recoveries==b&&northGallery.Falls==c,
            "walk "+t.ToString("F3")+" actual "+Body.position.ToString("F3"));
    }
    bool PhysicalNorthBridge()
    {
        return Physics.Raycast(new Vector3(124,10.2f,72.53f),Vector3.down,out var hit,2.1f) &&
            hit.collider==northGallery.bridge && Mathf.Abs(hit.point.y-8.4f)<.015f;
    }
    void NorthWait(){for(int i=0;i<38;i++)Step(Vector3.zero,.02f);}
    void NorthTable(){NorthTo(109,4.2f,71.52f);NorthTo(109.34f,4.2f,71.52f);}
    void NorthL1Door(){NorthTo(109,4.2f,75.24f);}
    void NorthL2Door(){NorthTo(124,8.4f,66.61f);}

    // Captures an optional offline exhibit walkthrough from the real native player's camera.
    // The archived app never turns the live user camera unless this QA phase was explicitly requested at launch.
    void RecordNorthWalk(string qa)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-north-p2-movie")<0)return;
        var q=northGallery;
        NorthNeed(q.Seated&&q.State.crossed,"native visual review must follow the real solved north route");
        ModelCityChapterStitch.ProfileFixture("north");
        var dir=Path.Combine(qa,"movie-north");Directory.CreateDirectory(dir);
        NorthTo(123.77f,8.4f,69.58f);NorthTo(123.94f,8.4f,68.68f);
        var rt=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        var img=new Texture2D(768,432,TextureFormat.RGB24,false);
        int frame=0;
        bool foley=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3u-film")>=0;
        if(foley)ModelCitySound.Begin("p3u-north-cross",24f);
        void Shot(float yaw,float el)
        {
            Body.rotation=Quaternion.Euler(0,yaw,0);pitch=el;Eyes.transform.localRotation=Quaternion.Euler(el,0,0);
            Eyes.targetTexture=rt;Eyes.Render();RenderTexture.active=rt;
            img.ReadPixels(new Rect(0,0,768,432),0,0,false);img.Apply();
            File.WriteAllBytes(Path.Combine(dir,$"{frame++:D04}.jpg"),img.EncodeToJPG(94));
            Eyes.targetTexture=null;RenderTexture.active=null;
            if(foley)ModelCitySound.Frame();
        }
        bool lookedMid=false;
        void Move(Vector3 goal,float yaw,float pitch)
        {
          for(int j=0;j<220;j++){
            var d=goal-Body.position;d.y=0;if(d.magnitude<.055f)break;
            var a=Body.position;Step(d.normalized*Mathf.Min(1,d.magnitude*8),1f/24f);
            NorthNeed(Vector3.Distance(Body.position,a)<.217f,"actual CharacterController movement only");
            Shot(yaw,pitch);
            if(!lookedMid&&Mathf.Abs(goal.z-75.75f)<.01f&&Body.position.z>=74.69f){
                lookedMid=true;P4LFoldedWindowAtEye(qa,"mid");
            }
          }
          NorthNeed(new Vector2(Body.position.x-goal.x,Body.position.z-goal.z).magnitude<.066f,"reach native review position without teleporting");
        }
        for(int i=0;i<15;i++)Shot(1,6.4f);
        Move(new Vector3(124.28f,8.4f,73.1f),1,4.8f);
        var mirror=q.GetComponentInChildren<NorthInspectionGlass>(true);
        NorthNeed(mirror&&mirror.Source==Eyes,"one genuine registered far-landing reflection references the existing player eye");
        Vector3 OpticsMark(){
          var draws=mirror.RenderCount;
          float fov=Eyes.fieldOfView;
          var before=Eyes.transform.position;
          Shot(1,2.9f);
          var beam=q.scaleBeam.position;
          NorthNeed(mirror.RenderCount>draws&&mirror.ReflectsIntoPane(before,beam,out var mark),"original moving table beam receives a reflection at the actual aperture");
          mirror.ReflectsIntoPane(before,beam,out var p);
          // Project with the exact render target still attached. Once detached, batch-mode's narrow
          // fallback window is not the 768x432 captured frame and can falsely reject the visible right edge.
          Eyes.targetTexture=rt;var point=Eyes.WorldToViewportPoint(p);Eyes.targetTexture=null;
          NorthNeed(point.x>.05f&&point.x<.97f&&point.y>.06f&&point.y<.95f&&point.z>0&&Mathf.Abs(Eyes.fieldOfView-fov)<.01f&&Body.position.y>8.15f,
              FormattableString.Invariant($"normal captured viewport {point:F3} on the first traversal; FOV {Eyes.fieldOfView:F1} and real feet height {Body.position.y:F3}"));
          return point;
        }
        var early=OpticsMark();int earlyFrame=frame-1;
        P4LFoldedWindowAtEye(qa,"early");
        Move(new Vector3(124.31f,8.4f,75.75f),1,3.0f);
        var late=OpticsMark();int lateFrame=frame-1;
        P4LFoldedWindowAtEye(qa,"late");
        File.WriteAllText(Path.Combine(qa,"north-optics-native.txt"),FormattableString.Invariant($"PASS: two ordinary eye positions in the same fresh, actively played crossing, with no deliberate camera turn, project the true reflected moving tabletop to {early:F3} and {late:F3}. Camera {Eyes.fieldOfView:F0}°; live render counter incremented on both actual shots {earlyFrame:D4} and {lateFrame:D4}. Visual confirmation still requires reviewing frames.\n"));
        File.Copy(Path.Combine(dir,$"{earlyFrame:D4}.jpg"),Path.Combine(qa,"north-optics-early.jpg"),true);
        File.Copy(Path.Combine(dir,$"{lateFrame:D4}.jpg"),Path.Combine(qa,"north-optics-late.jpg"),true);
        Move(new Vector3(124.31f,8.4f,76.41f),1,2.4f);
        Move(new Vector3(122.91f,8.4f,76.80f),-18,8.0f);
        for(int i=1;i<=53;i++){
           var t=Mathf.SmoothStep(0,1,i/53f);Shot(Mathf.Lerp(-18,-117.6f,t),Mathf.Lerp(8,18.62f,t));
        }
        for(int i=0;i<31;i++)Shot(-117.6f,18.62f);
        var table=q.scaleBeam.position;var tpos=Eyes.WorldToViewportPoint(table);
        NorthNeed(tpos.x>.05f&&tpos.x<.95f&&tpos.y>.05f&&tpos.y<.95f&&tpos.z>4f,"the actual small bridge fits in the normal camera frame");
        File.WriteAllText(Path.Combine(qa,"north-native-movie.txt"),FormattableString.Invariant($"PASS: {frame} real native frames at 24 fps and {Eyes.fieldOfView:F1} degrees. Physically crossed the offset beam, stood at the original high window and looked down without changing height or FOV. Actual model beam projected at {tpos:F3}. This projection alone is not a visibility proof; see raw frames.\n"));
        if(foley)ModelCitySound.End();
        NorthTo(124.0f,8.4f,76.32f);
        rt.Release();Destroy(rt);Destroy(img);
    }

    void ProveNorthNative()
    {
        var q=northGallery;var lines=new List<string>();
        string detail=Path.Combine(Path.GetDirectoryName(ModelCityChapterStitch.Report),"north-proof.txt");
        try
        {
            NorthNeed(q&&!q.State.visited&&sun.State.crossed&&glass.HasJoint,"start must come from actual intact first six puzzles");
            NorthTo(109,4.2f,63.53f);NorthTo(109,4.2f,66.45f);NorthTable();
            NorthNeed(!Operate(false)&&!q.State.released&&!PhysicalNorthBridge(),"locked before visiting L2");
            var vista=new Vector3(111.75f,5.85f,68.4f);
            var jaw=q.clamp.position+new Vector3(0,.2f,0);
            NorthNeed(!Physics.Linecast(vista,jaw),"L1 observation slit obscures L2 jaw");
            lines.Add("PASS: physically walked across the original Q06 red threshold onto L1, and can see the real L2 clamp from the L1 observation slit.");
            if(desk)CheckDeskGateClosed();
            NorthL1Door();NorthNeed(Operate(false)&&q.Inner&&q.State.visited,"G12 enters L2");
            NorthTo(123.56f,8.4f,68.52f);
            NorthNeed(Operate(false)&&q.State.released&&!PhysicalNorthBridge(),"clamp release alone did not create the floor");
            NorthNeed(Load(Encode())&&q.Inner&&q.State.released&&Anchor==5&&!q.Seated,"clamp-only L2 checkpoint");
            // Twenty actual in-reach component operations, never writing anchor or state directly.
            for(int i=0;i<20;i++){
                NorthNeed(Operate(false)&&!q.Inner&&q.State.released,"G12 return cycle "+i);
                NorthNeed(Operate(false)&&q.Inner&&q.State.released&&!q.Seated,"G12 re-enter cycle "+i);
            }
            NorthNeed(Operate(false)&&!q.Inner,"return from unclipped inner side");
            NorthTable();NorthNeed(Operate(false)&&q.Moving&&!PhysicalNorthBridge(),"push starts without giving collision");
            for(int i=0;i<7;i++)Step(Vector3.zero,.02f);
            NorthNeed(Load(Encode())&&!q.Moving&&!q.Seated&&q.State.notch==0&&Anchor==4,"mid-motion saves return to the previous safe detent");
            NorthTable();if(!MakingNorthTable(Path.GetDirectoryName(detail))){NorthNeed(Operate(false),"one notch");NorthWait();}
            NorthNeed(q.Seated&&PhysicalNorthBridge(),"matched receivers first seat");
            NorthNeed(Operate(false),"overrun by one notch");NorthWait();
            NorthNeed(!q.Seated&&!PhysicalNorthBridge()&&q.State.notch==2,"overrun opens no floor");
            NorthL1Door();NorthNeed(Operate(false)&&q.Inner,"wrong setup still permits entry");
            NorthTo(124,8.4f,69.64f);
            for(int j=0;j<28;j++)Step(Vector3.forward,.02f);
            NorthNeed(Body.position.z<69.99f&&!q.State.crossed&&q.trackGate.gameObject.activeSelf,
                "physical wrong-notch rail stops player without fake collider");
            NorthL2Door();NorthNeed(Operate(false)&&!q.Inner,"wrong state permits original G12 recover");
            NorthTable();NorthNeed(Operate(true),"undo overrun");NorthWait();
            NorthNeed(q.Seated&&PhysicalNorthBridge(),"reverse slide remakes support");
            lines.Add("PASS: 20 G12 cycles each way; clamp-only restore; in-flight checkpoint returns to old detent; wrong physical gate stops feet and F can undo the overrun.");
            NorthL1Door();NorthNeed(Operate(false)&&q.Inner,"seated enter");SetLow(true);
            NorthTo(124.52f,8.4f,69.60f);NorthTo(124.52f,8.4f,72.94f);
            NorthNeed(q.BridgeOccupied&&q.Seated,"walkable offset on real collision surface");
            NorthTo(124.52f,8.4f,75.90f);
            NorthNeed(q.State.crossed&&!q.sideGate.gameObject.activeSelf&&Anchor==6,"G1S opens only after far bank actually crossed");
            var high=new Vector3(122.88f,10.05f,76.80f);
            NorthNeed(!Physics.Linecast(high,new Vector3(110.3f,5.14f,66.85f)),"high west window obscures the L1 observation point");
            NorthTo(123.57f,8.4f,75.35f);NorthTo(123.57f,8.4f,69.52f);
            NorthNeed(Anchor==5,"reverse offset landing");NorthTo(124.38f,8.4f,69.60f);
            NorthTo(124.38f,8.4f,76.25f);NorthNeed(Anchor==6&&q.State.crossed,"second forward offset landing");
            NorthTo(124.35f,8.4f,81.21f);NorthNeed(q.State.crossed,"physically passed the short seat gate");
            NorthTo(124,8.4f,76.32f);SetLow(false);
            RecordNorthWalk(Path.GetDirectoryName(detail));
            HeightOfLightLookback(Path.GetDirectoryName(detail));
            P3VSameLight(Path.GetDirectoryName(detail));
            P3WNorthCourt(Path.GetDirectoryName(detail));
            lines.Add("PASS: Q07 crosses and reverses on offset lines in low graphics. The high window sees the L1 aperture; G1S only opened on actual crossing, then walked to its current terminus.");
            File.WriteAllLines(detail,lines);
            if(ModelCityChapterStitch.Phase=="desk"||ModelCityChapterStitch.Phase=="cargo"||ModelCityChapterStitch.Phase=="exhibit"||ModelCityChapterStitch.Phase=="beyond"){ProveDeskNative();return;}
            ModelCityChapterStitch.Finish(0,"PASS: seven-puzzle route from fresh launch; Q07 clamp, reversible three-notch registration, cross-level save, actual offset traversal and gated G1S.");
        }
        catch(Exception e){lines.Add(e.ToString());File.WriteAllLines(detail,lines);throw;}
    }
    void LoadNorthNative()
    {
        try {
            Initialize(true);var q=northGallery;
            NorthNeed(Anchor==6&&q.Inner&&q.Seated&&q.State.crossed&&PhysicalNorthBridge()&&
                !q.sideGate.gameObject.activeSelf&&glass.HasJoint&&sun.State.crossed,"reload lost Q07 or prior states");
            NorthTo(123.54f,8.4f,76.0f);NorthTo(123.54f,8.4f,69.56f);
            NorthL2Door();NorthNeed(Operate(false)&&!q.Inner,"real walk back from reloaded far bank");
            NorthTo(109,4.2f,64.50f);NorthTo(109,4.2f,61.92f);
            NorthNeed(Anchor==3&&sun.ActiveBridge&&q.State.crossed,"stays solved when walking physically back to the old Q06 far landing");
            ModelCityChapterStitch.Finish(0,"PASS: separate executable restart restored the mounted bridge, safe far platform and earlier Q05/Q06; real return to L1 and then Q06 succeeds.");
        } catch(Exception e){ModelCityChapterStitch.Finish(78,"FAIL: "+e);}
    }
}
