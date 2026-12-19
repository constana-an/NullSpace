using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
public static class ModelCityNorthLightCourt {
   const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
   const string Prefix="Assets/ModelCityQ07/P3W ";
   static Vector3 V(float x,float y,float z)=>new(x,y,z);
   static Color Tint(string n){if(!ColorUtility.TryParseHtmlString("#"+n,out var c))throw new Exception(n);return c;}
   static void Need(bool a,string s){if(!a)throw new InvalidOperationException(s);}
   static string Box(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.gameObject.activeInHierarchy}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
   static string Beam(Transform t)=>FormattableString.Invariant($"{t.GetInstanceID()}|{t.position:F6}|{t.rotation:F6}|{t.lossyScale:F6}|{t.gameObject.layer}|{t.gameObject.activeSelf}");
   static string LightSig(Light l)=>FormattableString.Invariant($"{Beam(l.transform)}|{l.enabled}|{l.intensity:F5}|{l.range:F5}|{l.color}|{l.shadows}|{l.cullingMask}");
   sealed class Masonry {
      readonly List<Vector3> v=new();readonly List<Vector2> uv=new();
      readonly List<int>[] t=Enumerable.Range(0,9).Select(_=>new List<int>()).ToArray();
      public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k) {
        int j=v.Count;
        foreach(var s in new[]{a,b,c,d}){
          v.Add(s);
          uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(s.x,s.z):Mathf.Abs(n.x)>.72f?new Vector2(s.z,s.y):new Vector2(s.x,s.y))*.32f);
        }
        t[k].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2});
      }
      public void B(float x,float y,float z,float X,float Y,float Z,int wall,int cut=-1,int top=-1) {
        Need(X>x&&Y>y&&Z>z,"positive actual workshop join");
        if(cut<0)cut=wall;if(top<0)top=wall;
        var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
        var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
        Q(a,b,c,d,Vector3.back,wall);Q(A,B,C,D,Vector3.forward,wall);
        Q(a,A,D,d,Vector3.left,cut);Q(b,B,C,c,Vector3.right,cut);
        Q(d,c,C,D,Vector3.up,top);Q(a,b,B,A,Vector3.down,cut);
      }
      public void Rib(Vector3 a,Vector3 b,float w,float d,int id) {
         var f=(b-a).normalized;var x=Vector3.Cross(f,Vector3.forward).normalized*w*.5f;var z=Vector3.Cross(x,f).normalized*d*.5f;
         if(x.sqrMagnitude<.0001f){x=Vector3.right*w*.5f;z=Vector3.up*d*.5f;}
         Q(a-x-z,b-x-z,b+x-z,a+x-z,-z,id);Q(a-x+z,b-x+z,b+x+z,a+x+z,z,id);
         Q(a-x-z,a-x+z,b-x+z,b-x-z,-x,id);Q(a+x-z,a+x+z,b+x+z,b+x-z,x,id);
         Q(a+x-z,a-x-z,a-x+z,a+x+z,-f,id);Q(b+x-z,b-x-z,b-x+z,b+x+z,f,id);
      }
      public Mesh Save(string name) {
         string f=Prefix+name+".asset";
         var m=new Mesh{name=name,indexFormat=v.Count>=64000?IndexFormat.UInt32:IndexFormat.UInt16};
         m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=t.Length;
         for(int i=0;i<t.Length;i++)m.SetTriangles(t[i],i);
         m.RecalculateNormals();m.RecalculateBounds();
         var old=AssetDatabase.LoadAssetAtPath<Mesh>(f);if(old){EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;}
         AssetDatabase.CreateAsset(m,f);return m;
      }
   }
   static Material Mat(string n,string color,string tex,float finish=.13f,float glow=0) {
      var name=Prefix+n+".mat";var d=AssetDatabase.LoadAssetAtPath<Material>(name);
      if(!d){d=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(d,name);}
      d.color=Tint(color);d.mainTexture=string.IsNullOrEmpty(tex)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
      d.SetFloat("_Glossiness",finish);if(glow>0){d.EnableKeyword("_EMISSION");d.SetColor("_EmissionColor",Tint(color)*glow);}
      EditorUtility.SetDirty(d);return d;
   }
   static MeshRenderer Add(Transform root,string n,string asset,Masonry d,Material[] m,int layer=0,bool shadows=true) {
      var go=new GameObject(n){layer=layer};go.transform.SetParent(root,false);
      go.AddComponent<MeshFilter>().sharedMesh=d.Save(asset);
      var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=m;r.receiveShadows=true;
      r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
   }
   static Light SunSpot(Transform root,string n,Vector3 at,Vector3 onto,float intensity,float rad,float angle,string tint,bool cast){
      var g=new GameObject(n);g.transform.SetParent(root,false);g.transform.position=at;
      g.transform.rotation=Quaternion.LookRotation(onto-at);
      var l=g.AddComponent<Light>();l.type=LightType.Spot;l.range=rad;l.intensity=intensity;l.spotAngle=angle;l.innerSpotAngle=angle*.70f;
      l.shadows=cast?LightShadows.Soft:LightShadows.None;l.color=Tint(tint);l.cullingMask=1;
      return l;
   }
   static float Slice(float u)=>Mathf.Pow(Mathf.Max(0f,Mathf.Sin(u*Mathf.PI)),.78f);
   // Real open negative space with continuous plaster sides, limestone returns and an uninterrupted top.
   static void ArchZ(Masonry a,float left,float right,float spring,float rise,float hi,float z,float Z,int walls,int inner,int bead){
      int n=40;
      for(int j=0;j<n;j++){
         float u=j/(float)n,v=(j+1f)/n;
         float x=Mathf.Lerp(left,right,u),y=Mathf.Lerp(left,right,v);
         float d=spring+rise*Slice(u),e=spring+rise*Slice(v);
         a.Q(V(x,d,z),V(y,e,z),V(y,hi,z),V(x,hi,z),Vector3.back,walls);
         a.Q(V(x,d,Z),V(y,e,Z),V(y,hi,Z),V(x,hi,Z),Vector3.forward,walls);
         a.Q(V(x,d,z),V(y,e,z),V(y,e,Z),V(x,d,Z),Vector3.down,inner);
         a.Q(V(x,d,Z+.004f),V(y,e,Z+.004f),V(y,e+.10f,Z+.004f),V(x,d+.10f,Z+.004f),Vector3.forward,bead);
      }
   }
   public static void Prepare() {
      var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
      try{
         var s=EditorSceneManager.OpenScene(Scene);
         T[] All<T>() where T:Component=>s.GetRootGameObjects().SelectMany(p=>p.GetComponentsInChildren<T>(true)).ToArray();
         var l=All<ModelCityQ056>().Single();
         var n=l.northGallery;
         var rs=All<MeshRenderer>();
         MeshRenderer R(string name)=>rs.Single(x=>x.name==name);
         var sun=R("Sun Court turned enamel bowl, mounted on the original inclined arm");
         var shadow=l.sun.bridgeSurface.Single() as MeshRenderer;
         var optics=n.GetComponentInChildren<NorthInspectionGlass>(true);
         var sheet=l.desk.goodFlap;
         Need(optics&&shadow&&sun&&sheet&&n.latchFoot&&l.sun.bridgeCollision.Length==1,"retain actual links, lamp and table");
         var track=new[]{l.Body,n.witness,n.scaleBeam,n.upperBeam,n.clamp,n.trackGate,n.sideGate,n.farGate,n.innerDoor,n.outerDoor,
             sun.transform,shadow.transform,optics.transform,sheet,l.beyond.exactStudio,l.beyond.doorPivot,l.shadowLook.nearInk.transform,l.shadowLook.farInk.transform};
         var tracked=track.Select(Beam).ToArray();
         var oldLights=All<Light>().ToArray();var daylights=oldLights.Select(LightSig).ToArray();
         Physics.SyncTransforms();var coll=All<Collider>().Select(Box).ToArray();
         // Colors are face direction and source light, not scene-wide grading or an image attached to a camera.
         string oak="Assets/ModelCityBeyond/P3Q curled warm timber grain.asset", lye="Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset";
         var m=new[]{Mat("quiet walnut in the near crossing frame","4e433a",oak,.14f),
           Mat("worn blind corner of a press room","76695c",lye,.10f),Mat("paper-white inner surface taking light","c5af8d",lye,.11f,.025f),
           Mat("blue-green mineral shade between full depths","546662",lye,.13f),
           Mat("muted pale plaster in the far actual sun court","c7c5a9",lye,.12f,.085f),
           Mat("uncollected warm laid canvas","b28d72",lye,.10f),
           Mat("lip worn bare by tools","a78964",oak,.19f),
           Mat("half-dark stone under the front sill","776e5e",lye,.115f),
           Mat("small return in mineral green","6e7770",lye,.14f)};
         var root=new GameObject("P3W / the north lightwell reads as one working room").transform;
         var gone=new List<string>();
         void Retire(MeshRenderer r) {
            Need(r.enabled&&!r.GetComponent<Collider>()&&!track.Contains(r.transform),"off-route render skin only: "+r.name);
            r.enabled=false;gone.Add(r.name);
         }
         // Forward entrance remains visible. Put real depth around the side of the present deck rather than removing the safeguarding rail.
         var oldLintel=R("P3V quiet high sight opening above the original Q07 railing");
         var broadRoof=R("Broad upper roof panel crosses half the chamber instead of seven stripes");
         var extRoof=R("Roof plate terminates at the clerestory, no simulated paper horizon");
         Need(Mathf.Abs(broadRoof.bounds.min.z-75.10f)<.08f&&extRoof.bounds.max.y>13.4f,"confirmed off-route old roof planes");
         Retire(oldLintel);Retire(broadRoof);Retire(extRoof);
         var upper=new Masonry();
         // Existing physical side rail remains. New narrow ribs withdraw beyond the window, and sloped head
         // pushes the woodwork upward instead of cutting the view through the center of the lamp.
         upper.B(122.275f,8.495f,74.925f,122.544f,8.645f,79.69f,0,6,6);
         upper.B(122.242f,8.654f,74.94f,122.501f,8.676f,79.69f,6,3,6);
         upper.B(122.286f,8.461f,74.918f,122.421f,10.945f,74.995f,0,6,3);
         upper.B(122.285f,8.462f,79.58f,122.448f,11.38f,79.74f,0,6,3);
         // Left side of the upper gallery is a real stepped opening into the lower original workshop.
         const float xa=122.197f,xb=122.801f;float L=74.99f,R0=79.61f;
         for(int j=0;j<38;j++){
           float u=j/38f,v=(j+1f)/38f;
           float z=Mathf.Lerp(L,R0,u),Z=Mathf.Lerp(L,R0,v);
           float a=10.93f+1.21f*Slice(u)+.28f*u,b=10.93f+1.21f*Slice(v)+.28f*v;
           upper.Q(V(xb,a,z),V(xb,b,Z),V(xb,13.1f,Z),V(xb,13.1f,z),Vector3.right,0);
           upper.Q(V(xa,a,z),V(xa,b,Z),V(xa,13.1f,Z),V(xa,13.1f,z),Vector3.left,1);
           upper.Q(V(xa,a,z),V(xb,a,z),V(xb,b,Z),V(xa,b,Z),Vector3.down,2);
           upper.Q(V(xb+.003f,a,z),V(xb+.003f,b,Z),V(xb+.003f,b+.055f,Z),V(xb+.003f,a+.055f,z),Vector3.right,6);
         }
         upper.B(122.77f,12.960f,74.84f,127.14f,13.34f,82.72f,0,1,3);
         upper.B(113.92f,12.945f,79.65f,122.78f,13.285f,82.79f,3,1,7);
         upper.B(103.07f,12.945f,64.89f,113.73f,13.53f,82.82f,3,1,4);
         upper.B(113.70f,13.04f,64.89f,127.13f,13.57f,72.26f,3,1,7);
         upper.B(113.68f,12.965f,72.11f,122.76f,13.53f,72.42f,1,3,4);
         upper.B(113.72f,12.96f,72.34f,114.04f,13.43f,79.72f,1,7,6);
         foreach(float z in new[]{73.08f,75.46f,77.98f}){
            upper.Rib(V(114.9f,13.98f,z),V(118.48f,14.28f,z),.19f,.23f,1);
            upper.Rib(V(118.48f,14.28f,z),V(122.82f,13.27f,z),.19f,.23f,0);
         }
         var high=Add(root,"P3W deep oak lookout cut and open roof above the existing beam","real upper vault with cut intrados and an uncovered daylight slot",upper,m);
         // Replace the giant partial backboards with two architectural depths behind the original artificial sun.
         // Nothing straight across the true Q06 walkway at y=4.2 is enclosed.
         var prior=R("P3L actual gap sight line cut out of the old offshoot gallery backdrop");
         var highSplit=R("One broad raised window behind the low scale lighting device");
         var falseHorizon=R("Beyond the south bay a second head with sunlight making a pale distance");
         Need(prior.bounds.min.z>54.4f&&prior.bounds.max.z<55.24f&&highSplit.bounds.min.y>10.45f&&falseHorizon.bounds.min.z>50.10f,"exact earlier side shells before moving window lines");
         Retire(prior);Retire(highSplit);Retire(falseHorizon);
         var jamb=new Masonry();
         jamb.B(114.40f,1.18f,54.46f,123.51f,11.73f,55.34f,3,1,2);
         jamb.B(113.98f,3.10f,54.38f,114.53f,11.83f,55.43f,7,2,6);
         // Lower side not in playable Q06 footprint; no new lower skin across the footway.
         jamb.B(104.66f,1.09f,54.43f,105.28f,11.97f,55.30f,3,1,7);
         jamb.B(105.27f,7.25f,54.43f,106.24f,12.46f,55.31f,3,2,7);
         ArchZ(jamb,106.24f,114.0f,8.67f,3.04f,12.48f,54.42f,55.25f,3,2,6);
         jamb.B(105.23f,12.44f,54.22f,114.83f,12.71f,55.39f,1,2,7);
         Add(root,"P3W the true first lightwell cut rises behind the same lamp","resectioned former box with independent stone reveal",jamb,m,0,true);
         var back=new Masonry();
         // A further true face and visible second plane. Aperture center computed around the line to the
         // actual lamp from the old north eye; there is no lens-shaped prop or a duplicate sun.
         float A=103.34f,B=111.55f;
         back.B(100.14f,5.99f,48.18f,A,15.29f,49.84f,7,2,4);
         back.B(B,5.99f,48.18f,118.02f,15.29f,49.84f,7,2,4);
         back.B(A,6.03f,48.18f,B,6.35f,49.84f,7,2,4);
         ArchZ(back,A,B,6.39f,5.09f,15.30f,48.17f,49.85f,7,2,4);
         back.B(A-.19f,6.29f,47.96f,B+.22f,6.48f,50.11f,2,6,4);
         back.B(100.02f,15.29f,47.98f,118.25f,15.65f,49.94f,2,2,7);
         Add(root,"P3W second stone opening frames actual light beyond the lamp","true far opening clear above the original red frame",back,m,0,true);
         var exterior=new Masonry();
         exterior.B(98.72f,6.74f,42.45f,106.05f,12.63f,43.75f,4,2,3);
         exterior.B(109.10f,6.75f,42.45f,118.52f,15.37f,43.75f,4,2,3);
         exterior.B(106.05f,6.75f,42.45f,109.10f,8.30f,43.75f,4,2,3);
         exterior.B(103.28f,7.01f,45.09f,104.02f,10.63f,47.20f,7,4,2);
         exterior.B(109.48f,7.01f,45.09f,110.08f,13.49f,47.20f,7,4,2);
         exterior.B(98.57f,12.60f,42.32f,106.21f,12.85f,43.89f,7,2,4);
         exterior.B(108.91f,15.32f,42.31f,118.61f,15.55f,43.94f,7,2,4);
         // A soft far practical workshop gable is visible around the vertical reveal, not painted sky.
         exterior.B(102.03f,10.19f,38.90f,113.60f,17.05f,39.55f,2,4,4);
         exterior.Q(V(101.67f,17.06f,39.65f),V(107.91f,20.15f,39.65f),V(113.95f,17.06f,39.65f),V(113.78f,16.99f,39.65f),Vector3.forward,4);
         Add(root,"P3W third depth in the sunlit paper court, not a wall card","lit far court, true returns and old roof horizon in depth",exterior,m,0,false);
         // The old right opaque west face read as a near wall card next to the tiny worktable.
         // Keep its actual width, height and low plinth. Return two real (not unlit) book bays behind
         // its existing plane and let the farther south lightwell, not a bright second arch, set the focus.
         var quiet=R("Quiet plaster closes west room after the daylight curve");
         var curved=R("plastered intrados follows the widening chamber");
         var outerEdge=R("single thin carved stone edge catches window light");
         var whole=quiet.bounds;
         Need(whole.min.x>102.95f&&whole.max.x<103.62f&&whole.min.z>72.16f&&whole.max.z>82.75f,
              "confirmed single off-route west backdrop makes the plain area to the right of the table");
         Need(curved.enabled&&outerEdge.enabled&&!track.Contains(curved.transform)&&!track.Contains(outerEdge.transform),"old splay remains actual geometry with subdued only its own skin");
         curved.sharedMaterials=curved.sharedMaterials.Select(_=>m[7]).ToArray();
         outerEdge.sharedMaterials=outerEdge.sharedMaterials.Select(_=>m[1]).ToArray();
         Retire(quiet);
         var west=new Masonry();
         float min=whole.min.x,max=whole.max.x,z0=whole.min.z,z1=whole.max.z;
         const float lo=4.10f,hi=10.25f;
         west.B(min,whole.min.y,z0,max,lo,z1,3,7,6);
         west.B(min,hi,z0,max,whole.max.y,z1,3,7,6);
         foreach(var strip in new[]{(z0,74.74f),(75.85f,78.38f),(79.55f,z1)}){
           west.B(min,lo,strip.Item1,max,hi,strip.Item2,3,7,6);
         }
         foreach(var opening in new[]{(74.74f,75.85f),(78.38f,79.55f)}){
            var a0=opening.Item1;var b0=opening.Item2;
            west.B(100.71f,lo,a0,min,hi,a0+.071f,7,1,7);
            west.B(100.71f,lo,b0-.071f,min,hi,b0,7,1,7);
            west.B(100.71f,lo,a0,min,lo+.135f,b0,7,7,2);
            west.B(100.71f,hi-.138f,a0,min,hi,b0,7,1,3);
            west.B(100.40f,lo,a0,100.74f,hi,b0,8,7,3);
            west.B(102.20f,5.04f,a0+.06f,max+.13f,5.14f,b0-.06f,0,6,6);
            west.B(max-.07f,lo-.12f,a0-.079f,max+.10f,lo+.019f,b0+.078f,0,6,7);
         }
         Add(root,"P3W formerly blank right face now has real low inset binding bays","quiet recessed outer wall on the old footprint",west,m,0,true);
         // Continue the own workshop's lower floor under the original model-attendant position:
         // one bench actually suspended below the main walking rails, entirely outside the operating table.
         var set=new Masonry();
         const float f=2.733f;
         set.B(113.06f,f-.045f,69.54f,118.26f,f+.019f,73.13f,7,8,1);
         for(int i=0;i<5;i++){float x=113.14f+i*1.02f;set.B(x,f+.018f,69.60f,x+.986f,f+.034f,73.07f,i%3==0?7:8,0,8);}
         foreach(float x in new[]{114.02f,117.21f})foreach(float z in new[]{69.86f,71.66f})set.B(x-.12f,f+.031f,z-.09f,x+.12f,3.638f,z+.09f,0,6,6);
         set.B(113.72f,3.618f,69.59f,117.51f,3.81f,71.94f,0,6,6);
         set.B(113.92f,3.808f,69.89f,116.77f,3.849f,71.56f,5,5,2);
         for(int k=0;k<7;k++){
           float x=114.13f+k*.305f;
           set.B(x,3.848f,70.04f,x+.018f,3.852f,71.46f,k==3?0:7,0,7);
         }
         set.B(113.71f,3.371f,71.71f,117.48f,3.605f,71.89f,0,6,6);
         var low=Add(root,"P3W grounded binding bench visibly beneath the actual scale workstation","one lower work bench built into the original room underside",set,m,0,true);
         Need(low.bounds.max.y<3.86f&&low.bounds.min.x>112.9f,"off-route lower working depth only");
         SunSpot(root,"P3W skylight band grazes the far original upper footway",V(118.17f,14.60f,77.08f),V(123.32f,8.4f,75.92f),1.48f,11.9f,49f,"fae4be",true);
         SunSpot(root,"P3W daylight entering the actual window bounces behind the same lamp",V(105.87f,12.93f,48.5f),V(107.86f,8.21f,52.96f),1.19f,11.7f,68f,"efe6c6",false);
         Physics.SyncTransforms();
         Need(tracked.SequenceEqual(track.Select(Beam))&&coll.SequenceEqual(All<Collider>().Select(Box)),
               "real lamp, table, gate, sheet, mirror or physical support changed");
         Need(daylights.SequenceEqual(oldLights.Select(LightSig)),"existing game and study lights not rewritten");
         Need(high.bounds.min.z<74.94f&&l.northGallery.bridge&&l.sun.bridgeCollision.Single(),"keep early safe landing and bridge");
         EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"candidate scene write");
         PlayerSettings.bundleVersion="0.73.0";AssetDatabase.SaveAssets();
         File.WriteAllText(Path.Combine(qa,"p3w-seal.txt"),$"PASS: {coll.Length} exact old linked collision signatures. {track.Length} puzzle and ending transforms and {oldLights.Length} actual lights unchanged. {gone.Count} known render-only ceiling, view framing and backdrop regions replaced; two actual apertures in depth, real bounded daylight, and one bench below the original operating table. No meshes duplicated for the actual lamp, working beam, projection, model or old door.\n"+string.Join("\n",gone)+"\n");
         EditorApplication.Exit(0);
      }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p3w-failure.txt"),e.ToString());EditorApplication.Exit(71);}
   }
}
