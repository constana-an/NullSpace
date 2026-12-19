using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

public static class ModelCityAssemblyContinuityBuild
{
    static void Need(bool yes,string msg)=>ModelCityWorkingSectionBuild.Need(yes,msg);
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void B(this ModelCityWorkingSectionBuild.Stock stock,float x,float y,float z,float X,float Y,float Z,int part,float ratio)=>stock.B(V(x,y,z),V(X,Y,Z),part,ratio);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<T>(true)).ToArray();
    static Material Old(string path){
      var m=AssetDatabase.LoadAssetAtPath<Material>(path);
      Need(m,"old scene matte swatch "+path);return m;
    }
    static MeshRenderer Skin(Transform root,string name,Mesh mesh,Material[] paint,Vector3 at,float yaw,float scale,int layer){
       var g=new GameObject(name);g.layer=layer;var t=g.transform;t.SetParent(root,false);t.localPosition=at;t.localRotation=Quaternion.Euler(0,yaw,0);t.localScale=Vector3.one*scale;
       g.AddComponent<MeshFilter>().sharedMesh=mesh;
       var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=paint;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;
       return r;
    }
    // A single bent paper-and-ash frame made around the old opening and still
    // partially missing its upper right corner. The three physical registration
    // cuts are part of its silhouette, not numbers, scale UI or a substitute item.
    static Mesh RoomSection(){
       var m=new ModelCityWorkingSectionBuild.Stock(5);
       Vector3 p(float x,float y,float z)=>V(x,y,z);
       void Step(float x,float lo,float hi,float X,float Lo,float Hi,int face){
          Vector3 a=p(x,lo,0),b=p(X,Lo,0),c=p(X,Hi,0),d=p(x,hi,0),A=p(x,lo,.127f),B=p(X,Lo,.127f),C=p(X,Hi,.127f),D=p(x,hi,.127f);
          m.Q(a,b,c,d,Vector3.back,face,.33f);m.Q(A,B,C,D,Vector3.forward,2,.33f);
          m.Q(a,b,B,A,Vector3.down,1,.42f);m.Q(d,c,C,D,Vector3.up,2,.38f);
          m.Q(a,A,D,d,Vector3.left,1,.36f);m.Q(b,B,C,c,Vector3.right,1,.36f);
       }
       Step(-1.84f,-.27f,.19f,-1.72f,-.27f,.19f,0);
       Step(-1.72f,-.13f,.19f,-.91f,-.13f,.19f,0);
       Step(-.91f,-.13f,.19f,-.76f,-.03f,.19f,1);
       Step(-.76f,-.03f,.19f,.54f,-.03f,.19f,0);
       Step(.54f,-.03f,.19f,.77f,.067f,.19f,1);
       Step(.77f,.067f,.19f,1.21f,.067f,.19f,0);
       Step(1.21f,.067f,.19f,1.52f,.162f,.19f,1);
       m.B(-1.88f,-.31f,-.094f,-1.742f,.26f,.132f,3,.4f);
       m.B(-1.818f,-.28f,-.108f,-1.779f,.245f,-.086f,4,.4f);
       m.B(.435f,-.093f,-.064f,.523f,.231f,.093f,3,.4f);
       m.B(.461f,-.062f,-.090f,.494f,.208f,-.065f,4,.38f);
       return m.Save("ModelCityQ09","P4T exact shared offset cut and unequal clips");
    }
    static Mesh ClearSides(Bounds q){
       var m=new ModelCityWorkingSectionBuild.Stock(1);
       float x=q.min.x,X=q.max.x,z=q.min.z,Z=q.max.z,y=q.min.y,Y=q.max.y;
       m.B(x,y,z,x+.068f,Y,Z,0,.4f);m.B(X-.066f,y,z,X,Y,Z,0,.4f);
       return m.Save("ModelCityQ09","P4T actual observation slot within the old optical roof");
    }
    static Mesh Brackets(){
       var m=new ModelCityWorkingSectionBuild.Stock(5);
       foreach(float x in new[]{153.23f,155.59f}){
          m.B(x,8.428f,58.165f,x+.122f,8.625f,58.908f,2,.48f);
          m.B(x-.014f,8.622f,58.22f,x+.134f,8.655f,58.917f,1,.48f);
       }
       return m.Save("ModelCityQ09","P4T paper cheek is screwed into old full scale sill");
    }
    static Mesh Carrier(){
       var m=new ModelCityWorkingSectionBuild.Stock(5);
       m.B(-.111f,-.025f,-.087f,.111f,.018f,.087f,2,.4f);
       foreach(float x in new[]{-.084f,.084f}){
         m.B(x-.019f,.019f,-.072f,x+.019f,.072f,.081f,0,.4f);
         m.B(x-.012f,.066f,-.075f,x+.012f,.078f,.079f,4,.4f);
       }
       m.B(-.117f,.003f,-.093f,.115f,.027f,-.071f,0,.45f);
       m.B(-.082f,.03f,-.087f,-.067f,.047f,-.071f,3,.38f);
       m.B(.074f,.030f,-.087f,.099f,.047f,-.071f,3,.38f);
       // Middle of the original scale channel is deliberately empty: a 12 mm
       // shell riding above it doesn't acquire an enlarged second silhouette.
       return m.Save("ModelCityQ09","P4T true moving carrier with open centre");
    }
    static Mesh Splint(int which){
       var m=new ModelCityWorkingSectionBuild.Stock(5);
       if(which==0){
          // Original stepped timber source. Four physical step cuts, ash end grain below.
          for(int i=0;i<4;i++){
            float x=-.394f+.197f*i, y=-.12f+.049f*i;
            m.B(x,y,-.078f,x+.199f,.125f,.078f,0,.48f);
            m.B(x,y-.022f,-.084f,x+.195f,y-.003f,.083f,1,.48f);
          }
          m.B(-.371f,-.128f,-.096f,-.350f,.127f,-.076f,4,.44f);
       }else if(which==1){
          // The actual bridge's long blue flange and its paired metal seats.
          m.B(-.394f,-.014f,-.090f,.394f,.128f,.086f,2,.47f);
          m.B(-.392f,.020f,-.105f,.393f,.037f,-.088f,4,.47f);
          foreach(float x in new[]{-.302f,.271f})m.B(x-.046f,-.126f,-.084f,x+.045f,-.013f,.084f,4,.45f);
       }else{
          // Bent oxidized closure stock, physically wrapping the jamb at the end.
          m.B(-.397f,-.107f,-.088f,.373f,.124f,.089f,3,.49f);
          m.B(.259f,-.132f,-.092f,.397f,.357f,.097f,3,.47f);
          m.B(.350f,-.133f,-.094f,.397f,.358f,.132f,1,.44f);
          m.B(.365f,-.041f,-.111f,.390f,.297f,-.089f,4,.41f);
       }
       return m.Save("ModelCityQ10","P4T actual reused source edge "+which);
    }
    static Mesh Backing(){
       var m=new ModelCityWorkingSectionBuild.Stock(5);
       // Mounted below hand height against the existing solid side of the gate.
       // Station strip is behind the clear lane; no fake step, added doorway or
       // walkable deck. The notch runs back to the red actual support.
       m.B(189.70f,8.622f,60.022f,192.345f,8.738f,60.327f,1,.48f);
       m.B(189.70f,8.738f,60.060f,192.36f,9.055f,60.183f,0,.46f);
       m.B(189.75f,9.055f,60.053f,192.34f,9.094f,60.250f,0,.46f);
       m.B(189.70f,8.738f,60.060f,189.788f,9.052f,60.263f,1,.43f);
       m.B(192.287f,8.735f,60.063f,192.381f,9.133f,60.408f,1,.43f);
       foreach(float x in new[]{189.819f,190.616f,191.405f,192.189f})
          m.B(x,8.677f,60.183f,x+.026f,8.758f,60.329f,4,.44f);
       m.B(189.742f,8.740f,60.319f,192.346f,8.769f,60.348f,4,.42f);
       return m.Save("ModelCityQ10","P4T one low actual jamb rebate with three installed edges");
    }
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=All<ModelCityQ056>(s).Single();var c=l.cargo;var e=l.exhibit;
          Need(c&&e&&All<ModelCityExteriorRegistration>(s).Single(),"exact P4S linked route");
          // Reset only this art layer on a rerun, preserving the independently
          // built older scene and all locally generated Unity asset IDs.
          foreach(var old in All<ModelCityAssemblyContinuity>(s)){
             old.ScaleView(false);
             foreach(var a in new[]{old.smallSection,old.carriage,old.backing}.Concat(old.sourceSplints).Concat(old.fittedSplints))
                UnityEngine.Object.DestroyImmediate(a.gameObject);
             UnityEngine.Object.DestroyImmediate(old.gameObject);
          }
          Transform By(string name)=>All<Transform>(s).Single(t=>t.name==name);
          var oldClear=By("Sealed clear top above the reduced-size run").GetComponent<MeshRenderer>();
          var plate=By("Stamp plate fastened to the guide");var print=By("Painted physical stencil / 1 : 50 / 12 MM");
          Need(oldClear&&!oldClear.GetComponent<Collider>()&&!plate.GetComponent<Collider>()&&print.GetComponentsInChildren<Collider>(true).Length==0&&
             c.bearing.GetComponentsInChildren<Collider>(true).Length==0,"gauge label and existing carriage are art only");
          Physics.SyncTransforms();
          var cs=All<Collider>(s).Select(ModelCityWorkingSectionBuild.C).ToArray();var ls=All<Light>(s).Select(ModelCityWorkingSectionBuild.L).ToArray();
          var active=All<MeshRenderer>(s).Where(x=>x!=oldClear&&x.transform!=plate&&!x.transform.IsChildOf(print)).ToArray();var rs=active.Select(ModelCityWorkingSectionBuild.R).ToArray();
          var visuals=new GameObject("P4T / actual scale lock and the gasket closing the chapter");visuals.transform.SetParent(c.transform,true);
          var r=visuals.AddComponent<ModelCityAssemblyContinuity>();
          var m=new[]{Old("Assets/ModelCityQ09/R09 gallery same blue gray structural edge at all three views.mat"),
                      Old("Assets/ModelCityQ09/R09 gallery exposed ash fibres at the bevel.mat"),
                      Old("Assets/ModelCityQ09/R09 gallery dark anodised feed slot darker than the face.mat"),
                      Old("Assets/ModelCityQ09/R09 gallery cinnabar indexing mark, one physical registration datum.mat"),
                      Old("Assets/ModelCityQ09/Q09 fine brass.mat")};
          int lay=c.gameObject.layer;
          r.smallSection=Skin(c.shell,"P4T broken ash blue edge stays on the single quarter scale shell",RoomSection(),m,V(.143f,.433f,-.145f),0,2.14f/30,lay);
          r.fullSection=Skin(visuals.transform,"P4T identical broken ash blue edge is part of the real left room recess",
              r.smallSection.GetComponent<MeshFilter>().sharedMesh,m,V(155.24f,8.65f,58.785f),180,2.14f,lay);
          r.smallSection.transform.localRotation=Quaternion.Euler(90f,0,0);
          r.previousClearRoof=oldClear;
          r.newInnerGuide=Skin(visuals.transform,"P4T original clear guide has a longitudinal recessed inspection slit",ClearSides(oldClear.bounds),oldClear.sharedMaterials,Vector3.zero,0,1,lay);
          Skin(visuals.transform,"P4T the original full room cheek has real shelf supports",Brackets(),m,Vector3.zero,0,1,lay);
          r.carriage=Skin(c.bearing,"P4T open moving fixture, no second shell or added interaction",Carrier(),m,Vector3.zero,0,1,lay);
          r.originalGuidePlate=new[]{plate,print};r.guideBefore=r.originalGuidePlate.Select(t=>t.position).ToArray();
          var eM=new[]{Old("Assets/ModelCityQ10/P3N raked honey timber.mat"),Old("Assets/ModelCityQ10/P3N worn exposed endgrain.mat"),
              Old("Assets/ModelCityQ10/P3N pressed blue laminate.mat"),Old("Assets/ModelCityQ10/P3N worn red body around the old gate.mat"),
              Old("Assets/ModelCityQ10/P3N dusty bronzed strip.mat")};
          r.backing=Skin(e.transform,"P4T three real rebate seats in the old jamb",Backing(),eM,Vector3.zero,0,1,e.gameObject.layer);
          r.sourceSplints=new MeshRenderer[3];r.fittedSplints=new MeshRenderer[3];
          for(int i=0;i<3;i++){
             var mesh=Splint(i);
             r.sourceSplints[i]=Skin(e.item[i],"P4T original collected template material edge "+i,mesh,eM,
                    i==0?V(0,.095f,-.204f):i==1?V(0,.038f,-.206f):V(0,.015f,-.18f),0,i==2?.46f:.79f,e.item[i].gameObject.layer);
             r.fittedSplints[i]=Skin(e.assembly[i],"P4T same source-fitted piece in contiguous old threshold "+i,mesh,eM,
                      e.assembly[i].InverseTransformPoint(V(190.218f+.790f*i,8.92f,60.231f)),180,1,e.gameObject.layer);
             Need(r.fittedSplints[i].bounds.max.z<60.50f&&r.fittedSplints[i].bounds.max.x<192.40f&&
                 r.fittedSplints[i].GetComponent<MeshFilter>().sharedMesh==r.sourceSplints[i].GetComponent<MeshFilter>().sharedMesh&&
                 r.fittedSplints[i].sharedMaterials.SequenceEqual(r.sourceSplints[i].sharedMaterials),
                 "all existing walking width and honest template roots, matched material profile at each of three sources");
          }
          r.ScaleView(true);r.AssemblyView(true);Physics.SyncTransforms();
          Need(rs.SequenceEqual(active.Select(ModelCityWorkingSectionBuild.R))&&cs.Length==429&&cs.SequenceEqual(All<Collider>(s).Select(ModelCityWorkingSectionBuild.C))&&
               ls.SequenceEqual(All<Light>(s).Select(ModelCityWorkingSectionBuild.L))&&
               Mathf.Abs(r.fullSection.transform.lossyScale.x/r.smallSection.transform.lossyScale.x-50)<.005f&&
               r.fullSection.bounds.max.z<59.032f&&r.carriage.transform.parent==c.bearing&&r.smallSection.transform.parent==c.shell,
               "no prior physics, real controls, passage, light or witness replaced");
          Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save independent P4T");
          PlayerSettings.bundleVersion="0.96.0";AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p4t-seal.txt"),
             $"{cs.Length} exact prior colliders and {ls.Length} lights; {rs.Length} unchanged prior renderer records (only old clear roof resectioned visually and two existing guide visual sign transforms move +0.314m together). Exact shared R09 shape/materials at 50:1; only c.shell carries it through 12 mm and same existing c.bearing guides it. Three exact source edge meshes reuse the three original installation roots and never occupy the walking lane. Gate/conditions/save contract unchanged.");
          EditorApplication.Exit(0);
       }catch(Exception x){File.WriteAllText(Path.Combine(qa,"p4t-error.txt"),x.ToString());Debug.LogException(x);EditorApplication.Exit(96);}
    }
}
