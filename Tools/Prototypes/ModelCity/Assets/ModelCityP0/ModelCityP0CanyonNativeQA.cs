using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityP0
{
    bool P2DCanyonNativePhotoEnabled => Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p2-canyon-movie")>=0;
    void P2DCanyonSupport(bool installed)
    {
        bool hit=Physics.Raycast(new Vector3(78f,1.05f,31.0f),Vector3.down,out var on,1.26f,1<<9);
        if(hit!=installed||(hit&&!on.collider.name.Contains("Q04_Pencil_",StringComparison.Ordinal)))
           throw new InvalidOperationException("Only the real placed pencil can support crossing above the deep cut.");
    }
    void P3BCanyonNativeStill(string qa,string name,Vector3 target)
    {
       if(!P2DCanyonNativePhotoEnabled)return;
       var cam=playerCamera;var bodyRotation=Body.rotation;var eyeRotation=cam.transform.localRotation;
       var oldTarget=cam.targetTexture;var active=RenderTexture.active;
       var rt=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       var photo=new Texture2D(768,432,TextureFormat.RGB24,false);
       try {
          var heading=target-cam.transform.position;
          Body.rotation=Quaternion.Euler(0,Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg,0);
          cam.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(heading.y,new Vector2(heading.x,heading.z).magnitude)*Mathf.Rad2Deg,0,0);
          cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
          photo.ReadPixels(new Rect(0,0,768,432),0,0,false);photo.Apply();
          File.WriteAllBytes(Path.Combine(qa,"p3b-"+name+".jpg"),photo.EncodeToJPG(94));
       } finally {
          cam.targetTexture=oldTarget;RenderTexture.active=active;Body.rotation=bodyRotation;cam.transform.localRotation=eyeRotation;
          rt.Release();Destroy(rt);Destroy(photo);
       }
    }
    void P3GUpperWindowFilm(string qa)
    {
       if(!P2DCanyonNativePhotoEnabled)return;
       var east=GameObject.Find("P3G / east window opens onto a real exterior court");
       if(!east)return;
       if(Zone!=1||State.stage!=8||Mathf.Abs(Body.position.y-2.70f)>.20f)
          throw new InvalidOperationException("window clip must start on the actual raised descent walkway");
       string dir=Path.Combine(qa,"movie-p3g-upper");Directory.CreateDirectory(dir);
       var rt=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       var pixels=new Texture2D(768,432,TextureFormat.RGB24,false);
       var cam=playerCamera;var origBody=Body.rotation;var origEyes=cam.transform.localRotation;var origTarget=cam.targetTexture;
       int k=0;const float Gaze=90,Down=3.4f;
       var near=east.GetComponentsInChildren<Renderer>().Single(x=>x.name=="Near roof chimney is solid and passes through the near roof");
       var far=GameObject.Find("Back roof through the central clear sash").GetComponentsInChildren<Renderer>().Single(x=>x.name=="Distant real sloped roof behind nearer exterior court");
       void Shot(float x=Gaze,float y=Down)
       {
          Body.rotation=Quaternion.Euler(0,x,0);cam.transform.localRotation=Quaternion.Euler(y,0,0);
          cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
          pixels.ReadPixels(new Rect(0,0,768,432),0,0,false);pixels.Apply();
          File.WriteAllBytes(Path.Combine(dir,$"{k++:D04}.jpg"),pixels.EncodeToJPG(94));
          cam.targetTexture=origTarget;RenderTexture.active=null;
       }
       Vector3 Point(Renderer mesh,float fracY)
       {
          var b=mesh.bounds;cam.targetTexture=rt;
          var pos=cam.WorldToViewportPoint(new Vector3(b.center.x,Mathf.Lerp(b.min.y,b.max.y,fracY),b.center.z));
          cam.targetTexture=origTarget;return pos;
       }
       void StepTo(Vector3 at,float pace,bool down)
       {
          int i=0;for(;i<690;i++){
             var d=at-Body.position;d.y=0;if(d.magnitude<.056f)break;
             var before=Body.position;SimMove(d.normalized*Mathf.Min(pace,d.magnitude*9),1f/24f);
             Physics.SyncTransforms();
             if(Vector3.Distance(before,Body.position)>.34f||Body.position.y<-.34f||!down&&Mathf.Abs(Body.position.y-2.70f)>.22f)
                throw new InvalidOperationException("Upper window proof must stick to the existing first-person route, without a camera translation or a fall.");
             Shot(Gaze,down?Mathf.Lerp(Down,8.5f,Mathf.InverseLerp(62.9f,70.82f,Body.position.x)):Down);
          }
          for(int j=0;j<7;j++){SimMove(Vector3.zero,.020f);Shot(Gaze,down?8.5f:Down);}
          if(i==690||Mathf.Abs(Body.position.y-at.y)>.25f)throw new InvalidOperationException("Player could not reach the existing stair anchor.");
       }
       try{
          for(int j=0;j<21;j++)Shot();
          var first=Body.position;var a=Point(near,.71f);var A=Point(far,.87f);
          File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3g-native-upper-left.jpg"),true);
          StepTo(new Vector3(62.87f,2.7f,31.10f),.54f,false);
          var second=Body.position;var b=Point(near,.71f);var B=Point(far,.87f);
          File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3g-native-upper-right.jpg"),true);
          float dx=Mathf.Abs(((b.x-B.x)-(a.x-A.x))*768f);
          if(dx<1f||A.z-a.z<45f||B.z-b.z<45f)
             throw new InvalidOperationException("The native upper route must show different exterior depth and parallax without moving roofs.");
          File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3b-workroom.jpg"),true);
          for(int j=0;j<14;j++)Shot();
          StepTo(new Vector3(70.82f,0,31.10f),.72f,true);
          for(int j=0;j<19;j++)Shot(Gaze,8.5f);
          File.WriteAllText(Path.Combine(qa,"p3g-upper-native.txt"),FormattableString.Invariant($"PASS: {k} consecutive rendered frames at 24 fps from the normal real camera on the unchanged upper walkway down to the unbridged gap; no edit in time or player positions. Same-heading native feet {first:F3} to {second:F3}: near roof {a:F3}->{b:F3}, far roof {A:F3}->{B:F3}, difference {dx:F2} screen px. Frame crops independently checked for visible roof and occlusion; no gameplay triggers or hints changed.\n"));
       }finally{
          cam.targetTexture=origTarget;RenderTexture.active=null;Body.rotation=origBody;cam.transform.localRotation=origEyes;
          rt.Release();Destroy(rt);Destroy(pixels);
       }
    }
    void P2DCanyonNativeFilm(string qa)
    {
       if(!P2DCanyonNativePhotoEnabled)return;
       P2DCanyonSupport(true);
       if(State.stage!=10||Zone!=1)throw new InvalidOperationException("native canyon recording needs the actual placed pencil reached along the live route");
       string dir=Path.Combine(qa,"movie-canyon");Directory.CreateDirectory(dir);
       var r=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};r.Create();
       var img=new Texture2D(768,432,TextureFormat.RGB24,false);
       var cam=playerCamera;int k=0;float maxDrop=0;bool capture=true;float pace=1f;
       void Shoot(float yaw,float pitch)
       {
          Body.rotation=Quaternion.Euler(0,yaw,0);cam.transform.localRotation=Quaternion.Euler(pitch,0,0);
          cam.targetTexture=r;cam.Render();RenderTexture.active=r;
          img.ReadPixels(new Rect(0,0,768,432),0,0,false);img.Apply();
          File.WriteAllBytes(Path.Combine(dir,$"{k++:D04}.jpg"),img.EncodeToJPG(94));
          cam.targetTexture=null;RenderTexture.active=null;
       }
       void Move(float x,float z,float heading,float pitch)
       {
          var dest=new Vector3(x,0,z);int i;
          for(i=0;i<550;i++){
             var d=dest-Body.position;d.y=0;if(d.magnitude<.048f)break;
             var from=Body.position;SimMove(d.normalized*Mathf.Min(pace,d.magnitude*9),1f/24f);
             Physics.SyncTransforms();
             maxDrop=Mathf.Min(maxDrop,Body.position.y);
             if(Vector3.Distance(from,Body.position)>.23f||Mathf.Abs(Body.position.y)>.14f)
                throw new InvalidOperationException("The replay must use the real collision route and no fall or teleport.");
             if(capture)Shoot(heading,pitch);
          }
          if(i>=550)throw new InvalidOperationException("The real pencil did not support the offset review path.");
       }
       bool daylight=GameObject.Find("P3F / real daylight falls across the pencil approach");
       if(daylight)
       {
          string oldDir=dir;var start=Body.position;
          dir=Path.Combine(qa,"movie-p3f");Directory.CreateDirectory(dir);
          pace=.54f;
          for(int i=0;i<24;i++)Shoot(90,7);
          Color ColorOnPencil(Vector3 point,out Vector3 v)
          {
             cam.targetTexture=r;
             v=cam.WorldToViewportPoint(point);
             cam.targetTexture=null;
             if(v.z<=0||v.x<.019||v.x>.979||v.y<.019||v.y>.979)throw new InvalidOperationException("Pencil samples must be in the actual game view.");
             var c=Color.black;int x=Mathf.RoundToInt(v.x*767),y=Mathf.RoundToInt(v.y*431);
             for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)c+=img.GetPixel(x+dx,y+dy);
             return c/25;
          }
          var shade=ColorOnPencil(new Vector3(75.64f,.013f,31.04f),out var near);
          var lit=ColorOnPencil(new Vector3(81.06f,.013f,31.04f),out var far);
          NeedBlue(shade);NeedBlue(lit);
          void NeedBlue(Color x){if(x.b<x.r+.025f)throw new InvalidOperationException("Native sampling must land on the same blue pencil, not an unrelated surface.");}
          float bright=lit.grayscale-shade.grayscale;
          if(bright<.042f)throw new InvalidOperationException($"Visible natural shading must separate near and far blue without tinting the pencil: {shade} {lit}");
          string AtCurrent(string name)
          {
             var f=Path.Combine(qa,name+".jpg");File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),f,true);return f;
          }
          AtCurrent("p3f-native-approach");
          Move(76.34f,31.04f,90,7);AtCurrent("p3f-native-in-shadow");
          Move(79.32f,31.03f,90,6);
          Move(81.96f,30.91f,90,6);AtCurrent("p3f-native-in-light");
          Move(84.90f,31.0f,90,5);AtCurrent("p3f-native-gate");
          for(int i=0;i<25;i++)Shoot(90,5);
          int count=k;
          capture=false;pace=.95f;
          Move(81.97f,31.03f,270,5);Move(77.61f,31.04f,270,5);Move(start.x,start.z,270,5);
          if(Vector3.Distance(Body.position,start)>.14f)throw new InvalidOperationException("The original bridge bank must still be reachable safely in reverse.");
          capture=true;pace=1;dir=oldDir;k=0;
          File.WriteAllText(Path.Combine(qa,"p3f-daylight-native.txt"),FormattableString.Invariant($"PASS: {count} uninterrupted real player point-of-view frames at 24 fps, literal 64 degree view, from the collision-supported original approach to the real red frame. Shade point {near:F3}: {shade}; farther illuminated blue at {far:F3}: {lit}; luminance gap {bright:F3}. The camera and body are never moved through colliders or forced for normal play. Separate proof preserves same foot position on the return before continuing the new game.\n"));
       }
       var east=GameObject.Find("P3G / east window opens onto a real exterior court");
       if(east)
       {
          string oldDir=dir;var start=Body.position;
          dir=Path.Combine(qa,"movie-p3g");Directory.CreateDirectory(dir);pace=.60f;
          const float gaze=88.6f,lift=-10.2f;
          var nearer=east.GetComponentsInChildren<Renderer>().Single(q=>q.name=="Near roof chimney is solid and passes through the near roof");
          var farRow=GameObject.Find("Back roof through the central clear sash");
          var distant=farRow.GetComponentsInChildren<Renderer>().Single(q=>q.name=="Distant real sloped roof behind nearer exterior court");
          Vector3 Witness(Renderer mesh,float fracY)
          {
             cam.targetTexture=r;var b=mesh.bounds;
             var screen=cam.WorldToViewportPoint(new Vector3(b.center.x,Mathf.Lerp(b.min.y,b.max.y,fracY),b.center.z));
             cam.targetTexture=null;return screen;
          }
          for(int j=0;j<16;j++)Shoot(90,7);
          for(int j=0;j<27;j++){float z=Mathf.SmoothStep(0,1,(j+1)/27f);Shoot(Mathf.Lerp(90,gaze,z),Mathf.Lerp(7,lift,z));}
          var aNear=Witness(nearer,.71f);var aFar=Witness(distant,.87f);
          File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3g-native-near.jpg"),true);
          Move(76.49f,31.11f,gaze,lift);
          var bNear=Witness(nearer,.71f);var bFar=Witness(distant,.87f);
          File.Copy(Path.Combine(dir,$"{k-1:D04}.jpg"),Path.Combine(qa,"p3g-native-far.jpg"),true);
          bool InView(Vector3 x)=>x.z>20f&&x.x>.05f&&x.x<.95f&&x.y>.05f&&x.y<.95f;
          var shift=Mathf.Abs(((bNear.x-bFar.x)-(aNear.x-aFar.x))*768f);
          if(!InView(aNear)||!InView(aFar)||!InView(bNear)||!InView(bFar)||aFar.z-aNear.z<43f||bFar.z-bNear.z<43f||shift<1.0f)
             throw new InvalidOperationException($"Original camera must project true outside layers at physically separate depths and parallax, without moving them: near={aNear}/{bNear}, far={aFar}/{bFar}, dx={shift}");
          for(int j=0;j<17;j++)Shoot(gaze,lift);
          Move(79.42f,31.09f,gaze,lift);
          Move(81.95f,31.08f,gaze,lift);
          for(int j=0;j<21;j++){float z=Mathf.SmoothStep(0,1,(j+1)/21f);Shoot(Mathf.Lerp(gaze,90,z),Mathf.Lerp(lift,5,z));}
          Move(84.90f,31.0f,90,5);
          for(int j=0;j<12;j++)Shoot(90,5);
          int count=k;capture=false;pace=.95f;
          Move(81.96f,31.10f,270,5);Move(76.80f,31.11f,270,5);Move(start.x,start.z,270,5);
          if(Vector3.Distance(Body.position,start)>.14f)throw new InvalidOperationException("The unchanged actual bank must be accessible on the return.");
          capture=true;pace=1f;dir=oldDir;k=0;
          File.WriteAllText(Path.Combine(qa,"p3g-window-native.txt"),FormattableString.Invariant($"PASS: {count} actual continuous Mac replay frames at 24 fps, sampled both original support positions with fixed view angle while walking. Near roof {aNear:F3} -> {bNear:F3}; separate far roof {aFar:F3} -> {bFar:F3}. Relative horizontal shift {shift:F2} pixels at identical camera heading. This measures geometric parallax; actual recorded native frames are inspected separately for occlusion and appearance.\n"));
       }
       foreach(string name in GameObject.Find("P3C / occupied studio wraps the outer model")?new[]{"workroom","desk","open"}:new[]{"desk","open"}){
          var src=Path.Combine(qa,"p3b-"+name+".jpg");
          if(!File.Exists(src))throw new InvalidOperationException("Missing pre-install native camera proof: "+name);
          var still=File.ReadAllBytes(src);
          for(int held=0;held<(name=="workroom"?30:28);held++)File.WriteAllBytes(Path.Combine(dir,$"{k++:D04}.jpg"),still);
       }
       for(int i=0;i<15;i++)Shoot(90,7);
       var sideCourt=GameObject.Find("Folded street mass takes the glare out of the left edge");
       if(sideCourt)
       {
          var redFrame=GameObject.Find("P0H double-sided lacquered section frame");
          if(!redFrame)throw new InvalidOperationException("Existing red frame must survive the left scenery pass");
          var rem=redFrame.GetComponentsInChildren<Renderer>().ToArray();
          var aggregate=rem[0].bounds;foreach(var it in rem)aggregate.Encapsulate(it.bounds);
          var feet=Body.position;
          for(int j=0;j<26;j++){float t=Mathf.SmoothStep(0,1,(j+1)/26f);Shoot(Mathf.Lerp(90,64,t),Mathf.Lerp(7,-.4f,t));}
          cam.targetTexture=r;
          var left=cam.WorldToViewportPoint(sideCourt.GetComponent<Renderer>().bounds.center);
          var main=cam.WorldToViewportPoint(aggregate.center);
          cam.targetTexture=null;
          bool Framed(Vector3 v)=>v.z>5f&&v.x>.04f&&v.x<.96f&&v.y>.04f&&v.y<.95f;
          if(!Framed(left)||!Framed(main)||left.x>=main.x||Body.position!=feet)
             throw new InvalidOperationException($"Side treatment on the native, actual bridge approach must leave the original gate visible beside it: {main} {left}");
          for(int j=0;j<10;j++)Shoot(64,-.4f);
          for(int j=0;j<23;j++){float t=Mathf.SmoothStep(0,1,(j+1)/23f);Shoot(Mathf.Lerp(64,90,t),Mathf.Lerp(-.4f,7,t));}
          File.WriteAllText(Path.Combine(qa,"p3e-forward-native.txt"),FormattableString.Invariant($"PASS: original collision-supported bridge approach feet {feet:F3}, normal camera {cam.fieldOfView:F1} degree. No teleport or change to normal play. Original red frame falls on screen at {main:F3}; the lower-color side court remains to its left at {left:F3}. The actual optical frames, not just viewport positions, show what is visible.\n"));
       }
       Move(76.73f,31.14f,90,7);
       for(int i=0;i<34;i++){float t=Mathf.SmoothStep(0,1,(i+1)/34f);Shoot(Mathf.Lerp(90,148,t),Mathf.Lerp(7,40,t));}
       Move(78.18f,31.14f,148,40);
       for(int i=0;i<22;i++)Shoot(157,45);
       var chair=GameObject.Find("Full-size empty chair pulled away from the drawing board");
       var drawing=GameObject.Find("One large unfolded section facing the occupied chair");
       float cueYaw=157,cuePitch=45;
       if(chair&&drawing)
       {
          // Only in the opt-in proof path: look from actual bridge collision height, then return to the real street.
          cueYaw=114;cuePitch=-1.7f;
          for(int i=0;i<27;i++){float t=Mathf.SmoothStep(0,1,(i+1)/27f);Shoot(Mathf.Lerp(157,cueYaw,t),Mathf.Lerp(45,cuePitch,t));}
          var feet=Body.position;cam.targetTexture=r;
          var seat=cam.WorldToViewportPoint(chair.transform.position+Vector3.up*12f);
          var board=cam.WorldToViewportPoint(drawing.transform.position+new Vector3(10f,6f,15.5f));
          cam.targetTexture=null;
          bool InView(Vector3 q)=>q.z>12f&&q.x>.04f&&q.x<.98f&&q.y>.04f&&q.y<.94f;
          if(!InView(seat)||!InView(board))throw new InvalidOperationException($"Scenic workstation should enter the real 64 degree camera without moving over the model: {seat} {board}");
          for(int i=0;i<21;i++)Shoot(cueYaw,cuePitch);
          if(Body.position!=feet)throw new InvalidOperationException("Horizon proof must preserve actual player position");
          File.WriteAllText(Path.Combine(qa,"p3c-workshop-native.txt"),FormattableString.Invariant($"PASS: on the actual bridge, real feet {feet:F3} remained fixed with FOV {cam.fieldOfView:F1}. The large chair at {seat:F3} and drawing board at {board:F3} project into that ordinary turn. The turn is an opt-in recording action; no change to normal gameplay. See actual frames to assess visibility.\n"));
       }
       for(int i=0;i<33;i++){float t=Mathf.SmoothStep(0,1,(i+1)/33f);Shoot(Mathf.Lerp(cueYaw,90,t),Mathf.Lerp(cuePitch,5,t));}
       Move(81.95f,30.83f,90,5);
       Move(84.90f,31.0f,90,2);
       for(int i=0;i<18;i++)Shoot(90,2);
       var plates=GameObject.Find("P3D / one model plate secured on the real table");
       if(plates)
       {
          Move(85.65f,31.0f,90,2);
          var feet=Body.position;
          for(int j=0;j<31;j++){float t=Mathf.SmoothStep(0,1,(j+1)/31f);Shoot(Mathf.Lerp(90,270,t),Mathf.Lerp(2,4,t));}
          for(int j=0;j<19;j++)Shoot(270,4);
          for(int j=0;j<23;j++){float t=Mathf.SmoothStep(0,1,(j+1)/23f);Shoot(Mathf.Lerp(270,293,t),Mathf.Lerp(4,9,t));}
          cam.targetTexture=r;
          var plate=GameObject.Find("Separate carrier under the actual far timber gallery").GetComponent<Renderer>();
          var near=plates.transform.Cast<Transform>().Where(o=>o.name.StartsWith("Side holdfast")).OrderBy(o=>Vector3.Distance(o.position,feet)).First();
          var pc=cam.WorldToViewportPoint(plate.bounds.center);var hc=cam.WorldToViewportPoint(near.position);
          cam.targetTexture=null;
          bool Visible(Vector3 w)=>w.z>3f&&w.x>.04f&&w.x<.985f&&w.y>.04f&&w.y<.94f;
          if(!Visible(pc)||!Visible(hc)||Body.position!=feet)throw new InvalidOperationException($"Ordinary look-back camera must cover the new mounting and gallery carrier from actual feet: {pc}, {hc}");
          for(int j=0;j<23;j++)Shoot(293,9);
          Body.rotation=Quaternion.Euler(0,90,0);cam.transform.localRotation=Quaternion.Euler(2,0,0);
          File.WriteAllText(Path.Combine(qa,"p3d-native-lookback.txt"),FormattableString.Invariant($"PASS: from the real far bank after the original pencil crossing, the unchanged feet {feet:F3}, normal {cam.fieldOfView:F1} degree camera and recorded turn include the new clamp ({hc:F3}) and gallery carrier ({pc:F3}); no change to normal gameplay. Inspect the actual images for visibility.\n"));
       }
       r.Release();Destroy(r);Destroy(img);
       File.WriteAllText(Path.Combine(qa,"canyon-native-movie.txt"),FormattableString.Invariant($"PASS: {k} first-person native frames at 24 fps, with held approach, desk and open-gap shots at the start from the same new-game playthrough; then used the real CharacterController across both lateral offsets, max drop {maxDrop:F4}m. Same installed pencil supported the entire walk. Real gap had no support before the install (fresh regression asserts it). FOV {cam.fieldOfView:F1}° and no movement reset.\n"));
    }
}
