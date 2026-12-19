using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ModelCityP0
{
    // Only the explicitly opted-in native proof uses this recording path. Regular saved games and camera are unchanged.
    bool P3KHouseNative(string qa)
    {
       if(!P2DCanyonNativePhotoEnabled||!GameObject.Find("P3K the carved gallery arch disclosed by the moving red roof"))return false;
       var gallery=GameObject.Find("P3K the carved gallery arch disclosed by the moving red roof").GetComponent<MeshRenderer>();
       var miniMark=FindIn(studio,"P3K filed sample of the same cut at 1 to 50").GetComponent<MeshRenderer>();
       var fullMark=FindIn(city,"P3K actual wall section cut in dyed cardboard").GetComponent<MeshRenderer>();
       var mend=P3RDayOneProof?P3RMesh("P3R repaired edge on the fixed gallery below the roof opening"):null;
       var miniMend=P3RDayOneProof?P3RMesh("P3R filed strip of the same repaired edge"):null;
       int repairSmall=0,repairClosed=0,repairOpen=0,firstRoofFrame=0;
       var cam=playerCamera;var own=cam.targetTexture;var beforeActive=RenderTexture.active;
       var rt=new RenderTexture(900,506,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       var data=new Texture2D(900,506,TextureFormat.RGB24,false);
       var mag=new Material(Shader.Find("Unlit/Color")){color=Color.magenta};
       var dir=Path.Combine(qa,"movie-p3k");Directory.CreateDirectory(dir);
       var path=new List<string>{"frame,stage,zone,feet,yaw,pitch,fov"};
       int k=0;float maximum=.0f;
       const float dt=.03125f;
       Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
       Transform FindIn(Transform root,string n)=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==n);
       void Need(bool b,string msg){if(!b)throw new InvalidOperationException("P3K original route: "+msg);}
       void Render(){
          cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
          data.ReadPixels(new Rect(0,0,900,506),0,0,false);data.Apply();
          cam.targetTexture=own;RenderTexture.active=beforeActive;
       }
       int Pixels(MeshRenderer t)
       {
          var mods=t.sharedMaterials;
          try{
            t.sharedMaterials=mods.Select(_=>mag).ToArray();Render();
            return data.GetPixels32().Count(x=>x.r>235&&x.g<19&&x.b>235);
          }finally{t.sharedMaterials=mods;}
       }
       void Tick(){AdvanceRoofMotion(dt);AdvanceJointMotion(dt);AdvanceExteriorMotion(dt);Physics.SyncTransforms();}
       void Aim(Vector3 t,float grip)
       {
          Vector3 d=t-cam.transform.position;float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
          float pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
          Body.rotation=Quaternion.Euler(0,Mathf.LerpAngle(Body.rotation.eulerAngles.y,yaw,grip),0);
          cam.transform.localRotation=Quaternion.Euler(Mathf.LerpAngle(cam.transform.localEulerAngles.x,Mathf.Clamp(pitch,-64,62),grip),0,0);
       }
       void Frame()
       {
          Need(Mathf.Abs(cam.fieldOfView-64f)<.04f,"field of view changed");Render();
          File.WriteAllBytes(Path.Combine(dir,$"{k:D04}.jpg"),data.EncodeToJPG(92));
          ModelCitySound.Frame();
          path.Add(FormattableString.Invariant($"{k++},{State.stage},{Zone},{Body.position:F5},{Body.rotation.eulerAngles.y:F3},{cam.transform.localEulerAngles.x:F3},{cam.fieldOfView:F2}"));
       }
       void Keep(string n)=>File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3k-"+n+".jpg"),true);
       void Hold(Vector3 t,int frames)
       {
          for(int i=0;i<frames;i++){Aim(t,i==frames-1?1f:.24f);Tick();Tick();Frame();}
       }
       void Walk(int zone,float x,float z,float y,Vector3 aim,float speed=1f)
       {
          Need(Zone==zone,"wrong side after ordinary paired door");
          Vector3 dst=At(zone,x,z,y);
          int i=0;
          for(;i<650;i++){
             var d=dst-Body.position;d.y=0;float remaining=d.magnitude;if(remaining<.048f)break;
             var a=Body.position;
             SimMove(d.normalized*Mathf.Min(speed,d.magnitude*8.5f),dt);Tick();
             float delta=Vector3.Distance(Body.position,a);maximum=Mathf.Max(maximum,delta);
             Need(delta<.25f&&Body.position.y>-.19f,$"leg discontinuity {a:F3} to {Body.position:F3}");
             Aim(aim,.115f);if(i%2==0)Frame();
          }
          for(int n=0;n<4;n++)SimMove(Vector3.zero,dt);
          Need(i<650&&Mathf.Abs(Body.position.y-y)<.24f,$"blocked leg {dst:F3} from {Body.position:F3}");
       }
       void Use(string id,int target)
       {
          Need(InteractById(id,true)&&State.stage==target&&CurrentHint()==""&&notice.Length==0,"original neutral interaction "+id+" failed");
       }
       void Parts(bool a,bool b,bool c)
       {
          Need(firstStair.Length>12&&landingStair.Length>12&&exterior.Length>16&&
            firstStair.All(p=>p.activeInHierarchy==a)&&landingStair.All(p=>p.activeInHierarchy==b)&&exterior.All(p=>p.activeInHierarchy==c),"old stair state graph did not match");
       }
       try{
          Need(State.stage==3&&Zone==1,"new game must have already returned by existing gate after fitting original bridge");
          Need(wood.Any(w=>w.activeInHierarchy)&&Physics.Raycast(P(34,1.2f,18),Vector3.down,1.45f,1<<9,QueryTriggerInteraction.Ignore),"the same installed Q01 wood must physically support crossing");
          Walk(1,29.15f,18,0,P(38.51f,.94f,19.12f));
          Walk(1,37.72f,18,0,P(40.45f,1.29f,19.42f));
          Keep("original-bridge-crossed");
          Walk(1,42.92f,19,0,P(44.10f,1.40f,23.02f));
          Walk(1,43.08f,21.36f,0,P(44.08f,1.41f,24.13f));
          Walk(1,43.42f,24.04f,0,P(46.31f,1.04f,26.41f));
          Hold(P(44.80f,1.46f,29.08f),9);int large=Pixels(fullMark);Keep("house-original-empty");
          Parts(false,false,false);Use("house_seen",4);Use("house_back",4);
          Walk(0,-3.36f,-1.93f,0,P(-36.73f,1.2f,.82f));
          Walk(0,-2.83f,.74f,0,P(-36.45f,1.02f,2.28f));
          Walk(0,-1.13f,1.25f,0,P(-36.156f,1.055f,2.534f));
          bool benchFilm=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3u-film")>=0;
          int benchFrame=k;
          if(benchFilm)ModelCitySound.Begin("p3u-stair",16);
          Hold(P(-36.156f,1.055f,2.534f),10);int small=Pixels(miniMark);Keep("workbench-same-section");
          Need(miniMark.GetComponent<MeshFilter>().sharedMesh==fullMark.GetComponent<MeshFilter>().sharedMesh&&
              Mathf.Abs(fullMark.transform.lossyScale.x/miniMark.transform.lossyScale.x-50f)<.0012f&&large>1800&&small>45,
              $"identical fitted witness must be visible at both actual eye positions {large}/{small}");
          if(miniMend) {
             Hold(P(-36.158f,1.075f,2.547f),5);repairSmall=Pixels(miniMend);Keep("p3r-mended-section-miniature");
          }
          var core=deskTurn.localRotation;var a0=deskA.position;var b0=deskB.position;
          Use("house_work",5);Parts(true,false,false);
          Need(Mathf.Abs(Quaternion.Angle(deskTurn.localRotation,core)-90)<.05f,"core quarter-turn");
          Hold(P(-36.18f,1.045f,2.40f),10);
          Use("house_work",6);Parts(true,true,false);
          Need((deskA.position-b0).sqrMagnitude<.000001f&&(deskB.position-a0).sqrMagnitude<.000001f,"A/B mate");
          Hold(P(-36.14f,1.064f,2.397f),10);
          Use("house_work",7);Parts(true,true,true);
          Hold(P(-35.999f,1.059f,2.376f),14);Keep("three-installations");
          if(benchFilm){
             ModelCitySound.End();
             var cut=Path.Combine(qa,"movie-p3u-stair");Directory.CreateDirectory(cut);
             for(int i=benchFrame;i<k;i++)File.Copy(Path.Combine(dir,$"{i:D4}.jpg"),
                          Path.Combine(cut,$"{i-benchFrame:D4}.jpg"),true);
          }
          Walk(0,-1.03f,-.75f,0,P(-34.75f,1.45f,-.98f));
          Walk(0,1.39f,-1.57f,0,P(-31.52f,1.43f,-2.45f));
          Walk(0,2.73f,-2.42f,0,P(-31.38f,1.43f,-2.47f));
          Use("resume",7);
          Hold(P(46.30f,1.11f,26.50f),8);Keep("same-fitted-arrival");
          Walk(1,43.64f,26.10f,0,P(48.15f,2.05f,26.10f));
          Walk(1,51.04f,26.10f,2.7f,P(51.87f,3.67f,27.19f),.93f);
          Walk(1,50.79f,27.45f,2.7f,P(51.43f,3.78f,27.78f),.66f);
          Vector3 eye=cam.transform.position;
          var heroAim=P(52.10f,7.10f,36.06f);
          if(mend){firstRoofFrame=k;ModelCitySound.Begin("p3r-roof",16);}
          Hold(heroAim,9);int hidden=Pixels(gallery);Keep("roof-closed-same-eye");
          if(mend)repairClosed=Pixels(mend);
          Hold(P(51.43f,3.78f,27.78f),13);Keep("old-miniature-roof-control");
          var u=roofs.Single(t=>t.name.EndsWith("Panel0",StringComparison.Ordinal));
          var v=roofs.Single(t=>t.name.EndsWith("Panel1",StringComparison.Ordinal));
          var m=smallRoof.Single();float ya=u.position.y,yb=v.position.y,ys=m.position.y;
          Use("roof",8);
          Need(Mathf.Abs(u.position.y-ya)<.001f,"roof jumped instead of lifting");
          float maxErr=0;
          for(int i=0;i<50;i++){
             var t=Vector3.Lerp(P(51.43f,3.78f,27.78f),heroAim,Mathf.SmoothStep(0,1,i/27f));
             // Mathf.SmoothStep clamps t internally; eye and original forward mover remain fixed.
             Aim(t,.22f);Tick();
             float a=u.position.y-ya,b=v.position.y-yb,s=m.position.y-ys;
             maxErr=Mathf.Max(maxErr,Mathf.Abs(a-s*50f));Need(Mathf.Abs(a-b)<.001f,"paired roofs disagreed");
             if(i%2==0)Frame();
          }
          Hold(heroAim,11);int revealed=Pixels(gallery);Keep("roof-open-same-eye");
          Need(Vector3.Distance(cam.transform.position,eye)<.006f&&maxErr<.001f&&Mathf.Abs(u.position.y-ya-2.4f)<.001f&&
            Mathf.Abs(m.position.y-ys-.048f)<.00012f&&revealed>Mathf.Max(5000,hidden*3),$"true matched roof and fixed arch reveal {hidden}/{revealed}; error {maxErr}");
          if(mend){
             repairOpen=Pixels(mend);Keep("p3r-mended-arch-revealed");
             ModelCitySound.End();
             var shift=Path.Combine(qa,"movie-p3r-roof");Directory.CreateDirectory(shift);
             for(int j=firstRoofFrame;j<k;j++)
                 File.Copy(Path.Combine(dir,$"{j:D04}.jpg"),Path.Combine(shift,$"{j-firstRoofFrame:D04}.jpg"),true);
             Need(miniMend.GetComponent<MeshFilter>().sharedMesh==mend.GetComponent<MeshFilter>().sharedMesh&&
                 Mathf.Abs(mend.transform.lossyScale.x/miniMend.transform.lossyScale.x-50f)<.0005f&&
                 repairSmall>7&&repairOpen>Mathf.Max(38,repairClosed*2),
                 $"actual mended edge ought to be witnessed by small original and reveal from the fixed eye {repairSmall}/{repairClosed}/{repairOpen}");
             File.WriteAllText(Path.Combine(qa,"p3r-roof-native.txt"),$"PASS: repaired linen uses the same full-scale mesh at exactly 1:50 in the original jig. Native small crop {repairSmall} px. Fixed roof benchmark viewpoint from real fitted stairs, material repair reveal {repairClosed}->{repairOpen} px; same actual roof operation and same eye.\n");
          }
          Walk(1,50.66f,29.40f,2.7f,P(45.18f,4.88f,29.50f),.83f);
          Walk(1,44.07f,29.40f,5.4f,P(44.80f,6.19f,32.74f),.88f);
          Walk(1,44.09f,33.22f,5.4f,P(51.41f,6.73f,36.25f),.88f);Hold(P(51.41f,6.73f,36.25f),6);Keep("upper-open-arch");
          Walk(1,55.63f,33.18f,5.4f,P(57.66f,6.17f,30.42f));
          Walk(1,56.08f,28.80f,5.4f,P(64.58f,4.12f,29.90f),.92f);
          Walk(1,63.30f,28.80f,2.7f,P(65.45f,4.01f,31.37f),.96f);
          Walk(1,62.87f,28.80f,2.7f,P(67.76f,3.85f,31.39f),.87f);
          Keep("same-original-outside-stair");
          File.WriteAllLines(Path.Combine(qa,"p3k-camera-path.csv"),path);
          File.WriteAllText(Path.Combine(qa,"p3k-house-native.txt"),FormattableString.Invariant(
              $"PASS: {k} native rendered frames, 16fps, from the installed Q01 bridge to the second landing of the original exterior stair. Maximum controller delta {maximum:F5} m outside the two original paired-door warps. Unchanged quarter-turn core, A/B swap, exterior fit all tested starved->paired. Matched paper section 50:1 and visible {small}/{large} px. Same eye and view, fixed carved arch {hidden}->{revealed} px when the original wings lift 2.400 m and little roof 0.048 m, max pair discrepancy {maxErr:F6} m. No source controls/hints or gameplay camera modified.\n"));
          return true;
       }finally{
          cam.targetTexture=own;RenderTexture.active=beforeActive;rt.Release();Destroy(rt);Destroy(data);Destroy(mag);
       }
    }
}
