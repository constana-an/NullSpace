using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

public static class ModelCityFinaleMatchedWorkshopBuild
{
    const string Open="Assets/ModelCityP0/ModelCity_P0.unity",Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string s)=>ModelCityWorkingSectionBuild.Need(b,s);
    static Material Old(string title){
        var m=AssetDatabase.LoadAssetAtPath<Material>($"Assets/ModelCityBeyond/{title}.mat");Need(m,"real old material "+title);return m;
    }
    static (Mesh mesh,Material[] matter,Matrix4x4 local,string name) Data(MeshRenderer r,Transform workstation,string title){
        Need(r&&r.enabled&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh,title);
        return(r.GetComponent<MeshFilter>().sharedMesh,r.sharedMaterials,workstation.worldToLocalMatrix*r.transform.localToWorldMatrix,title);
    }
    static Matrix4x4 Residual(Matrix4x4 a,Matrix4x4 b)=>a.inverse*b;
    static MeshRenderer Match(Transform target,(Mesh mesh,Material[] matter,Matrix4x4 local,string name) w){
       var r=ModelCityWorkingSectionBuild.Put(target,w.name,ModelCityBeyond.ArtLayer,w.mesh,w.matter);
       var m=w.local;var t=r.transform;
       t.localPosition=m.GetColumn(3);t.localRotation=m.rotation;t.localScale=m.lossyScale;
       var v=Residual(w.local,target.worldToLocalMatrix*t.localToWorldMatrix);
       for(int i=0;i<16;i++)Need(Mathf.Abs(v[i]-Matrix4x4.identity[i])<.00015f,"precise tabletop-relative transform: "+w.name);
       Need(r.GetComponent<MeshFilter>().sharedMesh==w.mesh&&r.sharedMaterials.SequenceEqual(w.matter),"not a substitute model or a close approximation");
       return r;
    }
    // Geometry of the old paper at a real XZ, used where the returning mounting
    // leaf actually joins it. The original paper itself is not replaced.
    static Func<float,float,float> SheetSampler(MeshRenderer paper){
       var m=paper.GetComponent<MeshFilter>().sharedMesh;var tr=paper.transform;
       var vs=m.vertices.Select(v=>tr.TransformPoint(v)).ToArray();var tri=m.triangles;
       return (x,z)=>{
       float y=3.974f;
       for(int i=0;i<tri.Length;i+=3){
          var a=vs[tri[i]];var b=vs[tri[i+1]];var c=vs[tri[i+2]];
          var d=new Vector2(b.x-a.x,b.z-a.z);var e=new Vector2(c.x-a.x,c.z-a.z);var p=new Vector2(x-a.x,z-a.z);
          float w=d.x*e.y-d.y*e.x;if(Mathf.Abs(w)<.000001f)continue;
          float t=(p.x*e.y-p.y*e.x)/w,u=(d.x*p.y-d.y*p.x)/w;
          if(t>=0&&u>=0&&t+u<=1) y=Mathf.Max(y,a.y+t*(b.y-a.y)+u*(c.y-a.y));
       }
       return Mathf.Clamp(y,3.972f,4.060f);
       };
    }
    static Mesh Heel(MeshRenderer oldSheet){
        var f=new ModelCityWorkingSectionBuild.Stock(4);var sample=SheetSampler(oldSheet);
        Vector3 P(float u,float t,float offset=0){
          const float seam=170.04f,end=174.46f;
          float z=Mathf.Lerp(seam+.96f*u+.19f*Mathf.Sin(u*Mathf.PI),end,t)+.042f*Mathf.Sin(u*6.2f)*Mathf.Sin(t*Mathf.PI);
          // A broad real edge passes the paperwork and then rises only against
          // the original nonwalkable west cheek; not a marker or a new ramp.
          float left=Mathf.Lerp(220.93f,221.60f,t)+.24f*Mathf.Sin(t*3f);
          float right=Mathf.Lerp(224.60f,226.04f,t)+.10f*Mathf.Sin(t*3.5f);
          float x=Mathf.Lerp(left,right,u);
          float bed=sample(x,z)+.0032f;
          float mount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(174.250f,174.457f,z));
          return V(x,bed+mount*(.254f+.144f*Mathf.Sin(u*Mathf.PI))+offset,z);
        }
        const int NX=26,NT=44;
        for(int j=0;j<NT;j++)for(int i=0;i<NX;i++){
           float a=i/26f,b=(i+1f)/26f,t=j/44f,T=(j+1f)/44f;
           f.Q(P(a,t),P(b,t),P(b,T),P(a,T),Vector3.up,i<=1||i>=24?1:0,.42f);
           f.Q(P(a,t,-.016f),P(b,t,-.016f),P(b,T,-.016f),P(a,T,-.016f),Vector3.down,2,.42f);
        }
        for(int i=0;i<NX;i++){
          float a=i/26f,b=(i+1f)/26f;
          f.Q(P(a,0),P(b,0),P(b,0,-.014f),P(a,0,-.014f),Vector3.back,1,.42f);
        }
        foreach(float u in new[]{0f,1f})for(int j=0;j<NT;j++){
           float a=j/44f,b=(j+1f)/44f;
           f.Q(P(u,a),P(u,b),P(u,b,-.016f),P(u,a,-.016f),u==0?Vector3.left:Vector3.right,3,.42f);
        }
        return f.Save("ModelCityBeyond","same old mounting paper becomes a real bent attachment under the open west cheek");
    }
    static Mesh OpenStock(){
        var f=new ModelCityWorkingSectionBuild.Stock(4);
        // The west side is peeled out as a single cut, instead of another intact
        // house facade with one tiny window. The framing never sits in the gate.
        var a=new[]{V(225.08f,4.68f,174.42f),V(225.24f,4.98f,174.44f),V(225.32f,5.30f,174.51f),
                    V(225.26f,5.74f,174.46f),V(225.18f,6.31f,174.54f),V(225.20f,6.79f,174.59f),
                    V(224.23f,7.24f,174.61f),V(223.29f,7.78f,174.63f),V(223.49f,8.24f,174.67f)};
        for(int i=0;i<a.Length-1;i++){
            Vector3 A=a[i],B=a[i+1],d=V(0,0,.265f);Vector3 L(Vector3 o)=>V(221.635f,o.y+.025f,174.32f);
            f.Q(L(A),A,B,L(B),Vector3.back,0,.34f);
            f.Q(L(A)+d,A+d,B+d,L(B)+d,Vector3.forward,2,.34f);
            foreach(int j in Enumerable.Range(0,7)){
               var D0=V(0,0,.265f*j/7);var D1=V(0,0,.265f*(j+1)/7);
               f.Q(A+D0,A+D1,B+D1,B+D0,Vector3.right,j==4?3:(j%2==0?1:2),.41f);
            }
        }
        f.Q(V(221.64f,4.68f,174.32f),a[0],a[0]+V(0,0,.265f),V(221.64f,4.68f,174.585f),Vector3.down,1,.32f);
        return f.Save("ModelCityBeyond","peeled original west wall exposes the full workroom with real stock cross section");
    }
    static Mesh FlaredPane(){
        var f=new ModelCityWorkingSectionBuild.Stock(1);
        // Material is the original non-reflecting protection above the very same
        // invisible collision body. Cut edges are visible even when pane does not glare.
        var a=V(225.05f,4.533f,174.617f);var b=V(227.402f,4.533f,174.617f);
        var c=V(227.402f,6.782f,174.617f);var d=V(225.05f,7.68f,174.617f);
        f.Q(a,b,c,d,Vector3.back,0,.3f);
        f.Q(a,b,c,d,Vector3.forward,0,.3f);
        return f.Save("ModelCityBeyond","existing protective material follows the freshly open west section");
    }
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var start=EditorSceneManager.OpenScene(Open);
          var roof=All<ModelCityOpeningWorkingSection>(start).Single();var oldSmall=All<ModelCityOpeningUnfinishedMiniature>(start).Single();var pose=All<ModelCityOpeningWorkbenchSiting>(start).Single();
          var paper=All<ModelCityOpeningWorkingTable>(start).Single().newPage;var square=All<MeshRenderer>(start).Single(x=>x.name=="P3H actual hand-size folding square");
          var table=All<MeshRenderer>(start).Single(x=>x.name=="The actual reachable edge of the solid working table");
          var openingTable=table.GetComponent<MeshFilter>().sharedMesh;
          var arm=All<MeshRenderer>(start).Single(x=>x.name=="Same spun brass lamp at workshop scale").GetComponent<MeshFilter>().sharedMesh;
          var target=pose.witnessRoots[0];Need(roof.halfBuilt.transform.IsChildOf(target)&&!roof.temporaryLid.enabled,"start from the actually retained P4Q exposed structure");
          var copy=new[]{Data(roof.halfBuilt,target,"The exact exposed opening roof ribs on the return workbench"),
            Data(oldSmall.openedShell,target,"The exact earlier cut of the tiny lower 1 to 50 room"),
            Data(square,target,"The actual same opening green folding square in returned table coordinates"),
            Data(paper,target,"The exact unfinished sheet and rolled offcut as left at opening")};
          var s=EditorSceneManager.OpenScene(Linked);var b=All<ModelCityBeyond>(s).Single();
          foreach(var prior in All<ModelCityFinaleMatchedWorkshop>(s)){
             prior.Use(0); // Rerun only this independent authoring pass, not the earlier chapter.
             foreach(var r in new[]{prior.roof,prior.small,prior.rule,prior.drawing})
                 UnityEngine.Object.DestroyImmediate(r.gameObject);
             UnityEngine.Object.DestroyImmediate(prior.gameObject);
          }
          MeshRenderer Root(string t)=>All<MeshRenderer>(s).Single(r=>r.name==t);
          var rs=b.exactStudio.GetComponentsInChildren<MeshRenderer>(true);
          MeshRenderer OldProp(string n)=>rs.Single(x=>x.name==n);
          var returning=OldProp("The actual reachable edge of the solid working table");
          Need(returning.GetComponent<MeshFilter>().sharedMesh==openingTable&&
            OldProp("Same spun brass lamp at workshop scale").GetComponent<MeshFilter>().sharedMesh==arm,
              "previous desk/lamp remains its exact physical source geometry and old walkable body, not a similar model");
          var transform=returning.transform.parent;
          var cover=new HashSet<string>{"The actual model roof at matching scale","Small shoulder sample in dark painted card","A single rough layout cut by the small model",
             "Offcut stays flat on paper, not another prompt"};
          var last=rs.Where(w=>cover.Contains(w.name)&&w.enabled).ToArray();
          Need(last.Length==5&&last.All(x=>!x.GetComponent<Collider>()),"only five old decorative return-table pieces replaced");
          Physics.SyncTransforms();
          var c=All<Collider>(s).Select(ModelCityWorkingSectionBuild.C).ToArray();var l=All<Light>(s).Select(ModelCityWorkingSectionBuild.L).ToArray();
          var keep=All<MeshRenderer>(s).Where(r=>!last.Contains(r)).ToArray();
          
          var effect=new GameObject("P4R / same open model is actually on the returned original worktable");
          effect.transform.SetParent(b.exactStudio.parent,true);
          var mode=effect.AddComponent<ModelCityFinaleMatchedWorkshop>();mode.replacedPrevious=last;
          mode.roof=Match(transform,copy[0]);mode.small=Match(transform,copy[1]);mode.rule=Match(transform,copy[2]);mode.drawing=Match(transform,copy[3]);
          var formalPaper=Root("One complete drawing folds over the actual worktable");
          var glass=Root("P4G protective pane reaches the original low frame");
          var stock=new[]{Old("P4F quiet oat cut stock facings"),Old("P4F unpainted fibre exposed in cross section"),Old("P4F compressed fold backing"),Old("P4F old blue paper line inside the backing")};
          mode.fold=ModelCityWorkingSectionBuild.Put(effect.transform,"P4R mounting leaf joins the real old paper to the model's protective west cheek",ModelCityBeyond.ArtLayer,Heel(formalPaper),stock);
          
          var previousSide=Root("P4F narrowed west shell leaves the actual table and lamp in view");
          var keepFixed=keep.Where(r=>r!=previousSide&&r!=glass).ToArray();
          var fixedStamp=keepFixed.Select(ModelCityWorkingSectionBuild.R).ToArray();
          mode.predecessorSide=new[]{previousSide,glass};
          Need(mode.predecessorSide.All(x=>x.enabled&&!x.GetComponent<Collider>()),"only two old noncollision aperture skins");
          mode.cut=ModelCityWorkingSectionBuild.Put(effect.transform,"P4R cut stock west wall exposes the once hidden workroom",ModelCityBeyond.ArtLayer,OpenStock(),stock);
          mode.pane=ModelCityWorkingSectionBuild.Put(effect.transform,"P4R same transparent protection follows the whole real cut",ModelCityBeyond.ArtLayer,FlaredPane(),new[]{glass.sharedMaterials.Last()});
          mode.Use(1);Physics.SyncTransforms();
          Need(c.Length==429&&c.SequenceEqual(All<Collider>(s).Select(ModelCityWorkingSectionBuild.C))&&l.SequenceEqual(All<Light>(s).Select(ModelCityWorkingSectionBuild.L))&&
             fixedStamp.SequenceEqual(keepFixed.Select(ModelCityWorkingSectionBuild.R))&&mode.roof.bounds.max.y<5.28f&&mode.roof.bounds.min.y>5.020f&&
             mode.fold.bounds.max.x<226.18f&&mode.fold.bounds.max.z<174.50f&&mode.fold.bounds.min.y>3.950f&&
             mode.fold.bounds.max.y<glass.bounds.max.y-.95f&&b.mat.GetComponent<Collider>()&&
             Array.TrueForAll(new[]{mode.roof,mode.small,mode.rule,mode.drawing,mode.fold,mode.cut,mode.pane},x=>!x.GetComponent<Collider>()),
             "only exact returning workbench decorations and a thin model mounting leaf; same physical glass, door, first chair and route");
          Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save independent finale candidate");
          PlayerSettings.bundleVersion="0.94.0";AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p4r-seal.txt"),
             $"{c.Length} exact P4Q linked colliders, {l.Length} exact original lights, {fixedStamp.Length} stationary renderer records. Four exact opening Mesh and Material arrays, tabletop-relative positions and rotations matched to within .15mm. Old returned desk and lamp meshes, pose, motion and collision unchanged. Original model facing now has an exposed multilayer open cut with the same protection, no removed body. Paper extends from original drawing to the nonwalkable mounting section. First scale cue and previous phases not edited.\n");
          EditorApplication.Exit(0);
       }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4r-error.txt"),e.ToString());EditorApplication.Exit(91);}
    }
}
