using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ModelCityP0 {
    // Headless regression on the executable distributed to the host. No synthetic session touches a player's data.
    void CheckFirstPlay(string output,bool stitch=false) {
       var lines=new List<string>();int rc=0;
       string scratch=Path.Combine(Path.GetDirectoryName(output),"firstplay-qa-"+Guid.NewGuid().ToString("N"));
       reportFolder=scratch;
       void Need(bool ok,string note){if(!ok)throw new Exception(note);}
       void Go(int area,float x,float z,float y=0){
         Need(Zone==area,"wrong route area");
         var dst=At(area,x,z,y);int i;
         for(i=0;i<1000;i++){
            var d=dst-Body.position;d.y=0;
            if(d.magnitude<.055f)break;
            SimMove(d.normalized*Mathf.Min(1,d.magnitude*9),.020f);
            Need(Body.position.y>-1.2f,"fell before "+dst);
         }
         for(int j=0;j<7;j++)SimMove(Vector3.zero,.02f);
         Need(i<1000&&Mathf.Abs(Body.position.y-y)<.30f,"could not move to "+dst+" from "+Body.position);
       }
       void Use(string id,int next){
         Need(InteractById(id),"unavailable action "+id+" at "+Body.position);
         Need(State.stage==next,"unexpected stage after "+id);
         Need(CurrentHint()==""&&notice.Length==0,"hint or answer persisted without asking after "+id);
       }
       void ToBench(float x){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,x,1.25f);}
       void ToDoor(){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);}
       try {
          Need(spoilerFree&&blindPlaytest,"released scene not configured as first play");
          Initialize(false);
          Need(blindWaiting&&blindRecord==null&&State.stage==0,"not a fresh consent choice");
          Need(!Directory.Exists(scratch),"test priority data was created before speaking");
          BeginBlind(false);
          Need(!blindWaiting&&blindRecord==null&&NeutralHeading()=="THE MODEL CITY"&&CurrentHint()=="","intro leaked a hint or state label");
          Need(!Directory.Exists(scratch),"unrecorded choice made files");
          Need(!InteractById("pencil_install")&&!InteractById("finish"),"premature advancement");
          if(stitch)Need(!ModelCityChapterStitch.Forward(this),"fresh city bypassed the red gate");
          if(!P3HThresholdNative(Path.GetDirectoryName(output))){
             Go(0,-5.85f,-3.48f);Need(NeutralInteraction(Near())=="Open the red door","literal action disappeared");
             Use("enter",1);
             Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);
          }
          if(Body.position.x<30.45f){Go(1,24.1f,18.0f);Go(1,30.65f,18);}
          Need(NeutralInteraction(Near())=="Examine","empty bridge gave away solution");
          Use("wood_seen",2);
          Go(1,29.75f,19.17f);Use("wood_back",2);
          P4PMiniatureEye(Path.GetDirectoryName(output),"real-return-after-Q01");
          ToBench(-1.94f);
          if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3u-film")>=0){
             var folder=Path.Combine(Path.GetDirectoryName(output),"movie-p3u-wood");
             var rot=Body.rotation; var ang=playerCamera.transform.localRotation;
             using var f=new P3LSheetProofFrames(playerCamera,folder);
             try {
                ModelCitySound.Begin("p3u-wood",24f);
                P3RAim(At(0,-1.94f,2.34f,1.03f));
                for(int j=0;j<18;j++)f.Frame();
                Use("wood_install",3);
                for(int j=0;j<35;j++)f.Frame();
             }finally{ModelCitySound.End();Body.rotation=rot;playerCamera.transform.localRotation=ang;}
          }else Use("wood_install",3);
          ToDoor();Use("resume",3);
          if(!P3KHouseNative(Path.GetDirectoryName(output))){
             Go(1,29.15f,18.0f);Go(1,37.72f,18.0f);Go(1,42.92f,19.0f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);
             Use("house_seen",4);Use("house_back",4);
             ToBench(-1.13f);Use("house_work",5);Use("house_work",6);Use("house_work",7);
             ToDoor();Use("resume",7);
             Go(1,43.64f,26.10f);Go(1,51.04f,26.10f,2.7f);Go(1,50.79f,27.45f,2.7f);Use("roof",8);
             // A complete headless test runs in one Unity frame. Live play has simulation boundaries while the roof lifts.
             // Recreate the scene-query synchronization already used by the motion proof; no game code is changed.
             for(int j=0;j<52;j++){AdvanceRoofMotion(.02f);Physics.SyncTransforms();}
             Go(1,50.66f,29.40f,2.7f);Go(1,44.07f,29.40f,5.4f);Go(1,44.09f,33.22f,5.4f);Go(1,55.63f,33.18f,5.4f);Go(1,56.08f,28.80f,5.4f);
             Go(1,63.30f,28.80f,2.7f);Go(1,62.87f,28.80f,2.7f);
          }
          if(P2DCanyonNativePhotoEnabled&&GameObject.Find("P3G / east window opens onto a real exterior court"))P3GUpperWindowFilm(Path.GetDirectoryName(output));else {Go(1,62.87f,31.10f,2.7f);if(GameObject.Find("P3C / occupied studio wraps the outer model"))P3BCanyonNativeStill(Path.GetDirectoryName(output),"workroom",new Vector3(101f,2.25f,20.4f));Go(1,70.82f,31.10f,0);}Go(1,72.65f,31f);P2DCanyonSupport(false);P3RAbsent(Path.GetDirectoryName(output));P3BCanyonNativeStill(Path.GetDirectoryName(output),"open",new Vector3(81.48f,-.63f,31.03f));Use("pencil_seen",9);
          Go(1,71.42f,33.02f);Use("pencil_back",9);
          ToBench(-.32f);P3BCanyonNativeStill(Path.GetDirectoryName(output),"desk",new Vector3(-35.31f,1.03f,2.33f));P3RDeskFilm(Path.GetDirectoryName(output),()=>Use("pencil_install",10));
          ToDoor();Use("resume",10);ModelCityChapterStitch.ProfileFixture("canyon");Go(1,73.10f,31f);P2DCanyonSupport(true);P3RCanyonWalk(Path.GetDirectoryName(output));P2DCanyonNativeFilm(Path.GetDirectoryName(output));Go(1,84.9f,31f);Go(1,85.69f,31f);Use("finish",11);
          Need(Events.Count==17&&NeutralHeading()=="Prototype complete.","final neutral completion or interaction count changed");
          RequestHint();Need(CurrentHint()==""&&!Directory.Exists(scratch),"finished state or declined emitted help or data");
          lines.Add("PASS: actual Mac app, 17 ordinary interactions without a single hint, all four P0 puzzles, unrecorded branch created no files.");
          if(stitch){
             P3LFilmCityThreshold(Path.GetDirectoryName(output));
             Need(AtStudyGate()&&ModelCityChapterStitch.Forward(this),"the real finished red frame would not open Q05");
             lines.Add("PASS: P0 four puzzles / 17 actions, then second E-equivalent at the red frame enters Q05; no shortcuts.");
             File.WriteAllLines(output,lines);
             return;
          }
          ResetBlind();Need(blindWaiting,"restart didn't return to fresh consent");
          Initialize(false);BeginBlind(true);
          Need(blindRecord!=null&&Directory.Exists(scratch)&&State.stage==0,"explicit opt-in did not start local file");
          Need(CurrentHint()==""&&blindRecord.Progress.HintCount==0,"solution defaulted on after reset");
          RequestHint();Need(CurrentHint()==Observation[0],"first press must be the non-solution observation");
          RequestHint();Need(CurrentHint()==Observation[0]&&blindRecord.Progress.HintCount==1,"quick repeated press jumped to solution");
          hintPrimedAt=Time.unscaledTime-1;RequestHint();
          Need(CurrentHint()==Goals[0]&&blindRecord.Progress.HintCount==2&&blindRecord.Progress.SolutionHintCount==1,"explicit second press lacked route help or no count");
          HideHint();Need(CurrentHint()=="","dismiss left spoiler in frame");
          string summary=File.ReadAllText(blindRecord.SummaryPath);string raw=File.ReadAllText(blindRecord.LogPath);
          Need(summary.Contains("Requested hints: 2; direct hints: 1")&&raw.Contains("optional_hint")&&!raw.Contains(Goals[0])&&!raw.Contains("position")&&!raw.Contains("keypress"),"optional notes failed minimal schema");
          ResetBlind();
          lines.Add("PASS: explicit opt-in only; first hint observational, repeated-fast no advance, second intent directional, dismiss clears; logs only two stage/level events without text or inputs.");
          lines.Add("P0_FIRSTPLAY_NATIVE_PASS");
       }catch(Exception e){lines.Add("FAIL: "+e);rc=76;}
       finally{
          if(Directory.Exists(scratch))Directory.Delete(scratch,true);
          File.WriteAllLines(output,lines);if(!stitch||rc!=0)Application.Quit(rc);
       }
    }
}
