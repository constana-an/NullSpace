using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityExteriorRegistrationBuild
{
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool xs,string e)=>ModelCityWorkingSectionBuild.Need(xs,e);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Material Old(string f){
        var m=AssetDatabase.LoadAssetAtPath<Material>(f);Need(m,"retained palette material "+f);return m;
    }
    static Func<float,float,float> PaperSurface(params MeshRenderer[] surfaces){
       var grid=new System.Collections.Generic.Dictionary<Vector2Int,System.Collections.Generic.List<(Vector3,Vector3,Vector3)>>();
       int Bin(float f)=>Mathf.FloorToInt(f*2f);
       foreach(var rr in surfaces){
          var m=rr.GetComponent<MeshFilter>().sharedMesh;var v=m.vertices.Select(rr.transform.TransformPoint).ToArray();var t=m.triangles;
          for(int i=0;i<t.Length;i+=3){
             Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]];
             int x0=Bin(Mathf.Min(a.x,Mathf.Min(b.x,c.x))-.001f),x1=Bin(Mathf.Max(a.x,Mathf.Max(b.x,c.x))+.001f);
             int z0=Bin(Mathf.Min(a.z,Mathf.Min(b.z,c.z))-.001f),z1=Bin(Mathf.Max(a.z,Mathf.Max(b.z,c.z))+.001f);
             for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++){
                var idx=new Vector2Int(x,z);
                if(!grid.TryGetValue(idx,out var b0))grid[idx]=b0=new System.Collections.Generic.List<(Vector3,Vector3,Vector3)>();
                b0.Add((a,b,c));
             }
          }
       }
       return (x,z)=>{
          float y=3.961f;
          if(!grid.TryGetValue(new Vector2Int(Bin(x),Bin(z)),out var src))return y;
          foreach(var (a,b,c) in src){
             float dx=b.x-a.x,dz=b.z-a.z,ex=c.x-a.x,ez=c.z-a.z,px=x-a.x,pz=z-a.z;
             float f=dx*ez-dz*ex;if(Mathf.Abs(f)<.0000008f)continue;
             float w=(px*ez-pz*ex)/f,h=(dx*pz-dz*px)/f;
             if(w>=0&&h>=0&&w+h<=1)y=Mathf.Max(y,a.y+w*(b.y-a.y)+h*(c.y-a.y));
          }return y;
       };
    }
    sealed class Impression{
       readonly Func<float,float,float> floor;
       public Impression(Func<float,float,float> floor){this.floor=floor;}
       // Uniform scale of the actual workshop, not a scenic approximation or new walkable door.
       public Vector2 Map(float x,float z)=>new(223.03f+(x-221f)*.394f,169.64f+(z-174.5f)*.394f);
       float Face(float x,float z){
          float rise=.032f+.066f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(172.4f,174.04f,z));
          return floor(x,z)+rise+.017f*Mathf.Sin((x-223.08f)*.64f)*Mathf.Sin((z-168.82f)*.77f);
       }
       Vector3 P(float x,float z,float up)=>V(x,Face(x,z)+up,z);
       public Mesh Paper(){
          var m=new ModelCityWorkingSectionBuild.Stock(2);
          Vector3 Q(float u,float t,float inset=0){
              float a=Mathf.Lerp(222.60f,230.55f,u)+.11f*Mathf.Sin(t*2.45f);
              float z=Mathf.Lerp(168.96f+.22f*u,174.32f-.46f*u,t)+.09f*Mathf.Sin(6.2f*u);
              return P(a,z,inset);
          }
          for(int j=0;j<36;j++)for(int i=0;i<36;i++){
              float a=i/36f,b=(i+1)/36f,t=j/36f,T=(j+1)/36f;
              m.Q(Q(a,t),Q(b,t),Q(b,T),Q(a,T),Vector3.up,0,.37f);
              if(i==0)m.Q(Q(a,t),Q(a,T),Q(a,T,-.020f),Q(a,t,-.020f),Vector3.left,1,.43f);
              if(i==35)m.Q(Q(b,t),Q(b,T),Q(b,T,-.020f),Q(b,t,-.020f),Vector3.right,1,.43f);
              if(j==0)m.Q(Q(a,t),Q(b,t),Q(b,t,-.020f),Q(a,t,-.020f),Vector3.back,1,.43f);
          }
          return m.Save("ModelCityBeyond","P4S tracing vellum physically rises off the old exterior plan");
       }
       public Mesh Mark(string title,Action<Action<Vector2,Vector2,float>> draft){
          var m=new ModelCityWorkingSectionBuild.Stock(1);
          draft((a,b,w)=>{
             var d=b-a;if(d.sqrMagnitude<.00001f)return;
             var n=new Vector2(-d.y,d.x).normalized*w*.5f;
             Vector3 Pt(Vector2 v)=>P(v.x,v.y,.0145f);
             int k=Mathf.Max(1,Mathf.CeilToInt(d.magnitude/.095f));
             for(int j=0;j<k;j++){
                  var F=Vector2.Lerp(a,b,j/(float)k);var T=Vector2.Lerp(a,b,(j+1)/(float)k);
                  m.Q(Pt(F+n),Pt(T+n),Pt(T-n),Pt(F-n),Vector3.up,0,.45f);
             }
          });return m.Save("ModelCityBeyond",title);
       }
    }
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");var linked=All<ModelCityQ056>(s).Single();var b=linked.beyond;
          var rr=All<MeshRenderer>(s);MeshRenderer By(string t)=>rr.Single(x=>x.name==t);
          Physics.SyncTransforms();var sc=All<Collider>(s).Select(ModelCityWorkingSectionBuild.C).ToArray();var sl=All<Light>(s).Select(ModelCityWorkingSectionBuild.L).ToArray();
          var signatures=rr.Select(ModelCityWorkingSectionBuild.R).ToArray();
          var p4r=All<ModelCityFinaleMatchedWorkshop>(s).Single();Need(p4r.cut.enabled&&p4r.fold.enabled&&p4r.roof.enabled,"exact P4R locked scope");
          var root=new GameObject("P4S / the actual original workshop is still registered on its making paper");root.transform.SetParent(b.exactStudio.parent,true);
          var r=root.AddComponent<ModelCityExteriorRegistration>();
          r.planReference=By("One complete drawing folds over the actual worktable");
          r.originalDesk=By("The actual reachable edge of the solid working table");
          r.originalFront=p4r.cut;
          var floor=b.exactStudio.GetComponentsInChildren<Collider>(true).Single(g=>g.name=="SM_MC_L0_StudioFloor").bounds;
          var sill=All<Collider>(s).Single(x=>x.name=="First traversable paper edge").bounds;
          var wb=r.originalDesk.bounds;var roof=p4r.roof.bounds;
          var lamp=By("Brass coaster actually supports the same body on the new workbench").bounds;
          var westCut=p4r.pane.bounds;
          Need(floor.size.x>17.9f&&floor.size.z>10.9f&&sill.size.x>1.7f&&wb.size.x>1.2f&&roof.center.y>wb.max.y&&
             westCut.max.x<sill.min.x+.02f&&ModelCityBeyond.ArtLayer==r.originalFront.gameObject.layer,"actual original room footprint, red sill & exact retained table and workpiece");
          var p=new Impression(PaperSurface(r.planReference,p4r.fold));
          var old=By("Red door outline and graphite track from the actual nib").sharedMaterials;
          var vellum=Old("Assets/ModelCityBeyond/P4F quiet oat cut stock facings.mat");
          var edge=Old("Assets/ModelCityBeyond/P4F unpainted fibre exposed in cross section.mat");
          MeshRenderer Set(string title,Mesh m, params Material[] mm)=>ModelCityWorkingSectionBuild.Put(root.transform,title,ModelCityBeyond.ArtLayer,m,mm);
          r.underlay=Set("P4S broad measured vellum on the old drawing, not a strip to the door",p.Paper(),vellum,edge);
          void Box(Action<Vector2,Vector2,float> d,float x0,float z0,float x1,float z1,float w){
                var a=p.Map(x0,z0);var q=p.Map(x1,z0);var c=p.Map(x1,z1);var k=p.Map(x0,z1);
                d(a,q,w);d(q,c,w);d(c,k,w);d(k,a,w);
          }
          void Seg(Action<Vector2,Vector2,float> d,float x,float z,float a,float e,float w)=>d(p.Map(x,z),p.Map(a,e),w);
          r.wall=Set("P4S same physical exterior perimeter with the real missing west cut",p.Mark("P4S the true returned wall footprint and removable panel joints",d=>{
            float x=floor.min.x,z=floor.min.z,X=floor.max.x,Z=floor.max.z;
            Seg(d,x,z,x,Z,.07f);Seg(d,x,Z,X,Z,.07f);Seg(d,X,Z,X,z,.07f);
            Seg(d,x,z,westCut.min.x,z,.086f);Seg(d,sill.max.x,z,X,z,.086f);
            Seg(d,x+.24f,z+.19f,westCut.min.x,z+.19f,.036f);
            Seg(d,sill.max.x,z+.19f,X-.24f,z+.19f,.036f);
            for(int j=0;j<10;j++){
               var u=x+(X-x)*(j+.4f)/10;Seg(d,u,Z-.21f,u+.16f,Z-.21f,.020f);
            }
            Seg(d,westCut.min.x,z+.27f,westCut.max.x,z+.27f,.031f);
            Seg(d,x,z+.55f,x+1.6f,z+.55f,.021f);
          }),old[0]);
          r.door=Set("P4S red drawing printed from the original hinge and the original sill, not an arrow",p.Mark("P4S the original red frame and its measured swing",d=>{
            float x=sill.min.x,X=sill.max.x,z=floor.min.z;
            Seg(d,x-.15f,z-.22f,x-.15f,z+.33f,.072f);Seg(d,X+.15f,z-.22f,X+.15f,z+.33f,.072f);
            Seg(d,x,z,X,z,.055f);var a=p.Map(x,z);var q=a+Vector2.down*((X-x)*.394f);
            for(int i=0;i<15;i++){
                float t=(i+1)*Mathf.PI/30f;var e=a+new Vector2(Mathf.Sin(t),-Mathf.Cos(t))*((X-x)*.394f);
                d(q,e,.026f);q=e;
            }
          }),old[2]);
          r.workbench=Set("P4S two foot bearings and the actual small tabletop are marked opposite the cut",p.Mark("P4S the same worktable joints drawn from actual renderer bounds",d=>{
            Box(d,wb.min.x,wb.min.z,wb.max.x,wb.max.z,.083f);
            Seg(d,wb.min.x-.15f,wb.min.z+.054f,wb.max.x+.11f,wb.min.z+.054f,.034f);
            Seg(d,wb.min.x+.04f,wb.max.z-.055f,wb.max.x-.041f,wb.max.z-.055f,.032f);
            var posts=b.exactStudio.GetComponentsInChildren<Collider>(true).Where(m=>m.name=="Solid end bearer gives workbench real obstruction").ToArray();
            Need(posts.Length==2,"actual same two stand bearings");
            foreach(var post in posts){var q=post.bounds;Box(d,q.min.x-.042f,q.min.z-.06f,q.max.x+.042f,q.max.z+.06f,.021f);}
          }),old[0]);
          r.roof=Set("P4S unfinished section of the old hand model copied from its placement",p.Mark("P4S unfinished work registered inside old tabletop with no substitute model",d=>{
            Box(d,roof.min.x,roof.min.z,roof.max.x,roof.max.z,.037f);
            Seg(d,roof.min.x,roof.center.z,roof.max.x,roof.center.z,.017f);
          }),old[2]);
          r.lamp=Set("P4S brass lamp centre and circle on the measured top",p.Mark("P4S pencil ring at the same spun lamp base",d=>{
            var l=p.Map(lamp.center.x,lamp.center.z);float g=lamp.extents.x*.394f;
            for(int i=0;i<18;i++){
               float u=i*2*Mathf.PI/18,t=(i+1)*2*Mathf.PI/18;
               d(l+new Vector2(Mathf.Cos(u),Mathf.Sin(u))*g,l+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*g,.024f);
            }
          }),old[0]);
          // Short exposed acrylic end-grain only. It sits on the old two faces of each existing
          // rectangular tread and follows its real slot visibility; no giant coloured solution strip.
          var laminates=new System.Collections.Generic.List<MeshRenderer>();
          var satin=Old("Assets/ModelCityQ05/Mat_AcrylicVisibleCuts.mat");
          var glassFinish=Old("Assets/ModelCityQ05/Mat_ExposedVeneer.mat");
          foreach(var seat in linked.glass.seats.Where(t=>t.plate==ModelCityQ05.Plate.Stair)){
             var surfaces=seat.visibleParts.OfType<MeshRenderer>().Where(t=>seat.slot==0?t.name.Contains("_SectionA_Installed_T",StringComparison.Ordinal):t.name=="Visible incompatible short upper steps").ToArray();
             Need(surfaces.Length==(seat.slot==0?19:3),"actual installed Q05 stair treads in each receptacle "+surfaces.Length);
             var m=new ModelCityWorkingSectionBuild.Stock(2);
             foreach(var t in surfaces){
                 // Derive true world positions from local geometry even when current seat is not chosen.
                 var bx=t.bounds;
                 // A front rim flashes only as its true riser is approached,
                 // rather than painting a stripe along the walking surface.
                 float aZ=bx.min.z+.15f,bZ=bx.max.z-.15f,aY=bx.max.y-.043f,endX=bx.min.x-.0102f;
                 Need(bZ>aZ,"original glass step widths remain fixed");
                 m.Q(V(endX,aY,aZ),V(endX,aY,bZ),V(endX,bx.max.y-.006f,bZ),V(endX,bx.max.y-.006f,aZ),Vector3.left,0,.56f);
                 m.Q(V(endX-.0007f,aY-.009f,aZ),V(endX-.0007f,aY-.009f,bZ),V(endX-.0007f,aY+.001f,bZ),V(endX-.0007f,aY+.001f,aZ),Vector3.left,1,.48f);
                 foreach(float z0 in new[]{bx.min.z-.0027f,bx.max.z+.0027f}){
                   var outward=z0<bx.center.z?Vector3.back:Vector3.forward;
                   float y0=bx.max.y,y1=Mathf.Max(bx.min.y+.012f,y0-.062f);
                   float a=bx.min.x+.015f,b1=bx.max.x-.017f;
                   if(b1-a<.07f||y0-y1<.014f)continue;
                   m.Q(V(a,y1,z0),V(b1,y1,z0),V(b1,y0-.012f,z0),V(a,y0-.012f,z0),outward,0,.59f);
                   m.Q(V(a,y1,z0+.001f*outward.z),V(b1,y1,z0+.001f*outward.z),V(b1,y1+.011f,z0+.001f*outward.z),V(a,y1+.011f,z0+.001f*outward.z),outward,1,.44f);
                 }
             }
             var band=ModelCityWorkingSectionBuild.Put(surfaces[0].transform.parent,"P4S subtle visible laminations of the real installed Q05 glass stair",surfaces[0].gameObject.layer,
                m.Save("ModelCityQ056","P4S physically narrow cut ends for glass stair slot "+seat.slot),satin,glassFinish);
             band.enabled=surfaces[0].enabled;
             seat.visibleParts=seat.visibleParts.Concat(new Renderer[]{band}).ToArray();
             laminates.Add(band);
          }
          r.glassLaminates=laminates.ToArray();Need(laminates.Count==2,"both physical stair placements retain real state gating");
          // Exposed raw thickness on the one genuine long edge of the moving sheet; it rises
          // with the same exact paper. Neither the printed solution nor the window is replaced.
          var flap=linked.desk.goodFlap;
          var face=flap.GetComponentsInChildren<MeshRenderer>(true).Single(g=>g.name=="Correct large paper carries the same red crease at both angles");
          var mesh=face.GetComponent<MeshFilter>().sharedMesh;
          var pts=mesh.vertices.Select(v=>flap.InverseTransformPoint(face.transform.TransformPoint(v))).ToArray();
          float xlo=pts.Min(v=>v.x),xhi=pts.Max(v=>v.x),zlo=pts.Min(v=>v.z),zHi=pts.Max(v=>v.z),ylo=pts.Min(v=>v.y),yhi=pts.Max(v=>v.y);
          Need(xhi-xlo>4.5f&&zHi-zlo>1.4f&&yhi-ylo>.038f,"actual moving artwork section extents");
          var rs=new ModelCityWorkingSectionBuild.Stock(2);
          // Follow the manufactured, existing opening: P3Y appended exactly 42
          // side quads after the outer paper rim. Reuse those original vertices
          // and offset 3 mm toward the opening to avoid surface-fighting.
          var ix=mesh.GetTriangles(2);int count=2*(14+7)*6;
          Need(ix.Length>count&&mesh.subMeshCount==3,"actual P3Y side reveal triangles");
          for(int j=ix.Length-count;j<ix.Length;j+=6){
              Vector3 a=pts[ix[j]],vB=pts[ix[j+1]],c=pts[ix[j+2]],d=pts[ix[j+5]];
              var mid=(a+vB+c+d)*.25f;
              var side=Mathf.Abs(a.x-vB.x)<.0003f?(mid.x<.18f?Vector3.right:Vector3.left):
                  (mid.z< -1.19f?Vector3.forward:Vector3.back);
              var push=side*.0034f;a+=push;vB+=push;c+=push;d+=push;
              var ap=Vector3.Lerp(a,d,.34f);var bp=Vector3.Lerp(vB,c,.34f);
              var aq=Vector3.Lerp(a,d,.49f);var bq=Vector3.Lerp(vB,c,.49f);
              rs.Q(a,vB,bp,ap,side,0,.57f);
              rs.Q(ap,bp,bq,aq,side,1,.57f);
              rs.Q(aq,bq,c,d,side,0,.57f);
          }
          var hem=ModelCityWorkingSectionBuild.Put(flap,"P4S exposed raw paper stock follows all real edges of the cut window",face.gameObject.layer,
              rs.Save("ModelCityQ08","P4S exposed real stock thickness follows the original paper"),edge,glassFinish);
          hem.transform.localPosition=Vector3.zero;hem.transform.localRotation=Quaternion.identity;hem.transform.localScale=Vector3.one;r.foldedStock=hem;
          Physics.SyncTransforms();
          Need(sc.Length==429&&sc.SequenceEqual(All<Collider>(s).Select(ModelCityWorkingSectionBuild.C))&&sl.SequenceEqual(All<Light>(s).Select(ModelCityWorkingSectionBuild.L))&&
             signatures.SequenceEqual(rr.Select(ModelCityWorkingSectionBuild.R))&&r.underlay.bounds.max.y<4.9f&&r.underlay.bounds.min.x>222.3f&&
             r.Print.All(a=>!a.GetComponent<Collider>())&&r.glassLaminates.All(a=>!a.GetComponent<Collider>())&&!hem.GetComponent<Collider>(),
             "429 prior collisions, 53 old lights, all previous rendering/props and prior identity; only new noncollision physical detailing");
          Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save selected independent P4S");
          PlayerSettings.bundleVersion="0.95.0";AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p4s-seal.txt"),FormattableString.Invariant($"Ready: {sc.Length} exact P4R linked collision bodies and {sl.Length} lights, {rr.Length} original renderer signatures. True projection 0.394 from room {floor.min:F4} to {floor.max:F4}; sill {sill.min:F4} to {sill.max:F4}; workbench {wb.min:F4} to {wb.max:F4}; hand sample {roof.center:F4}, actual original lamp {lamp.center:F4}. Q05 A only passes visibility via the two original physical placements. Q08 same moving paper stock extents {xlo:F5}/{xhi:F5}, {ylo:F5}/{yhi:F5},{zlo:F5}/{zHi:F5}. No modified state or game camera."));
          EditorApplication.Exit(0);
       } catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4s-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(94);}
    }
}
