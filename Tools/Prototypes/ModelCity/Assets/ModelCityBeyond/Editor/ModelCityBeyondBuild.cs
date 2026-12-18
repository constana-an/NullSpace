using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityBeyondBuild
{
    static string Dir=>"Assets/ModelCityBeyond";
    static Vector3 V(float a,float b,float c)=>new Vector3(a,b,c);
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    static Transform G(string n,Transform t=null,Vector3 p=default){
       var o=new GameObject(n).transform;if(t)o.SetParent(t,false);o.position=p;return o;
    }
    static Transform B(string n,Transform t,Vector3 at,Vector3 dims,Material m,bool solid=true)
    {
       var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.transform.SetParent(t,false);
       go.transform.position=at;go.transform.localScale=dims;go.GetComponent<Renderer>().sharedMaterial=m;
       if(!solid)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
       return go.transform;
    }
    static Material M(string n,string hex,float shin=.20f)
    {
       var p=Dir+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
       if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,p);}
       ColorUtility.TryParseHtmlString("#"+hex,out var c);m.color=c;m.SetFloat("_Glossiness",shin);EditorUtility.SetDirty(m);return m;
    }
    static string Seal(Collider c)=>FormattableString.Invariant(
       $"{c.name}|{c.GetType().Name}|{c.enabled}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");
    static void Need(bool b,string m){if(!b)throw new Exception(m);}
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var linked=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=linked.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var stub=GameObject.Find("Provisional workshop side of G1E without cinematic finale");
          Need(stub&&l.exhibit&&!l.beyond,"use v35 released exhibit and its one workshop placeholder");
          var existing=linked.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true))
            .Where(c=>c.gameObject!=stub&&!(c is CharacterController)).ToArray();
          Physics.SyncTransforms();var seal=existing.Select(Seal).ToArray();
          UnityEngine.Object.DestroyImmediate(stub);
          var host=G("P1 actual outer workbench after the last gate");
          var q=host.gameObject.AddComponent<ModelCityBeyond>();q.link=l;l.beyond=q;
          var workshop=G("Workshop and outer tabletop share their physical world",host);
          var ochre=M("W36 dark model edge","6c4a36");var ply=M("W36 warm laminated card","c39d73");
          var white=M("W36 quiet ivory window","d5b992");var blue=M("W36 cool framing","3f545d");
          var green=M("W36 worn green cutting mat","547269");var grid=M("W36 mat registration lines","708679");
          var red=M("W36 new leaf old oxide hue","963f34");var brass=M("W36 brass finger plate","b28451",.38f);
          // P0 asset reused verbatim. No movement definitions or art on the original scene are changed.
          var src=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity",OpenSceneMode.Additive);
          var p=src.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
          var copied=UnityEngine.Object.Instantiate(p.studio.gameObject);copied.name="The opening workshop reused at exactly the same geometry and scale";
          SceneManager.MoveGameObjectToScene(copied,linked);
          q.exactStudio=copied.transform;
          var delta=ModelCityBeyond.StudioOrigin-p.studio.position;
          copied.transform.position=p.studio.position+delta;copied.transform.SetParent(workshop,true);
          var basis=p.studio.GetComponentsInChildren<MeshFilter>(true);
          var same=copied.GetComponentsInChildren<MeshFilter>(true);
          Need(basis.Length==same.Length&&basis.Length>=100,"opening studio geometry was not fully reused");
          for(int i=0;i<basis.Length;i++){
            Need(basis[i].sharedMesh==same[i].sharedMesh&&Vector3.Distance(same[i].transform.position,basis[i].transform.position+delta)<.00010f&&
                 Quaternion.Angle(basis[i].transform.rotation,same[i].transform.rotation)<.01f,"studio clone mesh or position was not identical for "+basis[i].name);
          }
          // In P0 this unused red frame straddles the edge of the original south panel.
          // Cut only the copied panel to the existing jamb, not the source/other studio assets.
          var right=same.Single(f=>f.name.EndsWith("StudioSouth_R"));
          var left=same.Single(f=>f.name.EndsWith("StudioSouth_L"));
          var panel=right.GetComponent<MeshRenderer>();var rb=panel.bounds;
          var lb=left.GetComponent<MeshRenderer>().bounds;
          float low=227.51f,high=229.25f;
          Need(rb.min.x<high&&rb.max.x>high&&lb.max.x<low,"expected studio south cut around existing aperture "+rb+" "+lb);
          var originalPlaster=panel.sharedMaterial;
          B("Returned studio / south panel ends at existing right jamb",copied.transform,
             V((high+rb.max.x)*.5f,rb.center.y,rb.center.z),V(rb.max.x-high,rb.size.y,rb.size.z),originalPlaster);
          B("Returned studio / left cheek beneath the original jamb",copied.transform,
             V((lb.max.x+low)*.5f,rb.center.y,rb.center.z),V(low-lb.max.x,rb.size.y,rb.size.z),originalPlaster);
          // Keep the matching card wall solid above the red lintel. The removed piece is only the doorway.
          float doorHead=6.78f;
          B("Returned studio / original card continues above the cut",copied.transform,
             V((low+high)*.5f,(rb.max.y+doorHead)*.5f,rb.center.z),V(high-low,rb.max.y-doorHead,rb.size.z),originalPlaster);
          UnityEngine.Object.DestroyImmediate(right.gameObject);
          foreach(var script in copied.GetComponentsInChildren<MonoBehaviour>(true))
              if(script)UnityEngine.Object.DestroyImmediate(script);
          foreach(var light in copied.GetComponentsInChildren<Light>(true))light.enabled=false;
          // Place the very same six pencil meshes back outside at exactly fifty times.
          var pencil=p.studio.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name.Contains("_DeskPencil_")).ToArray();
          Need(pencil.Length==6,"expected the exact six source-pencil pieces");
          var datum=V(-35.32f,.997f,2.37f);
          var big=G("Outer carpenter pencil (same six opening meshes at 50x)",workshop,W(5.9f,.668f,-8.98f));
          foreach(var srcMesh in pencil){
             var rr=G("Outer witness / "+srcMesh.name,big,big.position+(srcMesh.transform.position-datum)*50f);
             rr.rotation=srcMesh.transform.rotation;rr.localScale=srcMesh.transform.lossyScale*50f;
             rr.gameObject.AddComponent<MeshFilter>().sharedMesh=srcMesh.GetComponent<MeshFilter>().sharedMesh;
             rr.gameObject.AddComponent<MeshRenderer>().sharedMaterials=srcMesh.sharedMaterials;
          }
          EditorSceneManager.CloseScene(src,true);SceneManager.SetActiveScene(linked);

          // The room physically sits on visible exposed laminated card, which in turn sits on a second, larger desk.
          B("Ply edge top, exposed just below the original room floor",workshop,W(0,-.038f,0),V(18.31f,.076f,11.24f),ply);
          B("Dark card core below the top",workshop,W(0,-.111f,0),V(18.28f,.074f,11.21f),ochre);
          B("Bottom pale layer",workshop,W(0,-.193f,0),V(18.33f,.079f,11.25f),white);
          q.mat=B("Continuous physical outer cutting mat",workshop,W(.38f,-.33f,-1.43f),V(42.24f,.18f,31.02f),green);
          B("The outer desk has a thick visible edge below the cutting mat",workshop,W(1.42f,-.79f,-1.04f),V(44.07f,.72f,32.9f),ochre);
          B("One strip of real face grain faces the containing room",workshop,W(1.42f,-.73f,-17.51f),V(44.13f,.31f,.152f),ply,false);
          foreach(float x in new[]{-17.8f,-16f,-14.2f,-12.4f,-10.6f,-8.8f,-7f,-5.2f,-3.4f,-1.6f,.2f,2f,3.8f,5.6f,7.4f,9.2f,11f,12.8f,14.6f,16.4f,18.2f})
              B("Mat actual grid exposed below the door",workshop,W(x,-.237f,-1.43f),V(.022f,.006f,30.83f),grid,false);
          for(int j=-8;j<=6;j++)
              B("Mat transverse datum",workshop,W(.38f,-.236f,j*2.02f),V(41.52f,.006f,.020f),grid,false);
          foreach(float x in new[]{-14.6f,17.1f})foreach(float z in new[]{-13.5f,10.8f})
              B("Actual larger workbench legs visible from its approach edge",workshop,W(x,-3.7f,z),V(1.02f,5.51f,1.02f),ochre,false);
          // The first two low blocks register the true threshold drop. No loading or cut occurs here.
          B("First traversable paper edge",workshop,W(-1.62f,-.090f,-5.73f),V(1.72f,.18f,.42f),ply);
          B("Second traversable paper edge",workshop,W(-1.62f,-.169f,-6.07f),V(1.72f,.142f,.34f),ochre);

          // Well clear of the ordinary studio's north daylight surfaces; readable on the far side of the external board.
          B("Far atelier lower cabinet, much bigger than the model",workshop,W(-.8f,1.80f,17.93f),V(47f,4.11f,.59f),blue);
          foreach(float x in new[]{-19.4f,-11.5f,-3.6f,4.3f,12.2f,20.1f})
              B("Outer window posts repeat at the containing scale",workshop,W(x,10.81f,18.38f),V(.46f,17.55f,.92f),ochre,false);
          foreach(float y in new[]{4.26f,9.10f,14.15f})
              B("Outer window hem",workshop,W(.2f,y,18.33f),V(42.5f,.48f,.80f),ochre,false);
          B("Large frosted dusk beyond both real frames",workshop,W(.2f,10.52f,18.94f),V(45.57f,17.3f,.23f),white,false);
          // One more object layer beyond the workshop: a large sheet rake and actual east cabinet.
          // These are out of the walkable mat; they establish that this is another working room, not a void.
          B("Containing room east lower panels",workshop,W(24.1f,3.21f,5.2f),V(.68f,6.89f,27.9f),blue,false);
          B("Large pale card catch behind east bench",workshop,W(24.36f,12.19f,5.2f),V(.24f,15.55f,27.9f),white,false);
          foreach(float z in new[]{-7.96f,-2.15f,3.7f,9.57f,15.44f})
             B("Outer vertical window section",workshop,W(23.95f,12.19f,z),V(.65f,16.14f,.392f),ochre,false);
          foreach(float y in new[]{5.04f,11.18f,18.85f})
             B("Containing room east register",workshop,W(23.91f,y,5.2f),V(.65f,.53f,27.95f),ochre,false);
          B("Lower shelf behind the exterior pencil distinguishes the enclosing room",workshop,W(17.9f,1.30f,11.1f),V(7.4f,2.67f,4.38f),ply,false);
          B("Wide open end of a stacked drawing resting behind the model",workshop,W(15.6f,2.72f,10.2f),V(6.62f,.30f,4.5f),white,false);
          q.doorPivot=G("Old G0E frame receives a physical hinge",workshop,W(-2.454f,0,-5.43f));
          B("Moving door leaf, not a camera effect",q.doorPivot,W(-1.634f,1.12f,-5.43f),V(1.64f,2.24f,.155f),red);
          B("Small brass plate touched before looking outside",q.doorPivot,W(-.98f,1.03f,-5.338f),V(.16f,.072f,.043f),brass,false);
          q.exitFoot=G("Actual southern outer threshold approach feet",workshop,ModelCityBeyond.DoorFeet);
          q.studioReturn=G("Original G1E_B studio position, does not move any furniture",workshop,ModelCityBeyond.ReturnFeet);
          q.witness=G("Silent moving silhouette on the original physical scale board",workshop,W(3.2f,1.013f,.42f));
          B("Silhouette at 1:50",q.witness,W(3.2f,1.029f,.42f),V(.015f,.034f,.014f),blue,false);

          var keys=G("Dusk limited to the studio and outer desk",workshop,W(3f,10f,-7));
          keys.rotation=Quaternion.Euler(44,-29,0);
          var soft=keys.gameObject.AddComponent<Light>();soft.type=LightType.Directional;soft.color=new Color(1,.85f,.71f);
          soft.shadows=LightShadows.Soft;soft.shadowBias=.045f;soft.shadowNormalBias=.18f;soft.intensity=.84f;
          soft.cullingMask=1<<ModelCityBeyond.ArtLayer;q.lateWindow=soft;
          l.sun.daylight.cullingMask&=~(1<<ModelCityBeyond.ArtLayer);
          foreach(var g in workshop.GetComponentsInChildren<Transform>(true))g.gameObject.layer=ModelCityBeyond.ArtLayer;

          var portal=G("Workshop return from G1E",host,V(196.12f,8.15f,61.55f));
          foreach(float zz in new[]{60.61f,62.49f})B("New small portal uses old end dimensions",portal,V(196.12f,9.34f,zz),V(.24f,2.38f,.18f),red);
          B("Deep edge behind the connection doorway",portal,V(196.12f,10.57f,61.55f),V(.25f,.23f,2.13f),ply);
          B("Real safety cap behind return marker",portal,V(196.20f,9.34f,61.55f),V(.17f,2.39f,3.20f),blue);
          q.hallFoot=G("Return through the old gate",portal,V(195.42f,8.15f,61.55f));
          q.Restore(new ModelCityBeyond.Record{visited=true,open=true});
          Physics.SyncTransforms();
          var clearance=Physics.RaycastAll(W(-1.58f,1.1f,-4.45f),Vector3.back,2.18f,1<<ModelCityBeyond.ArtLayer)
              .OrderBy(h=>h.distance).ToArray();
          File.WriteAllLines(Path.Combine(qa,"open-aperture-ray.txt"),clearance.Select(h=>h.collider.name+" "+h.point));
          Need(clearance.Length==0,"the real door leaves an obstruction: "+string.Join(", ",clearance.Select(h=>h.collider.name)));
          q.Restore(new ModelCityBeyond.Record());
          Physics.SyncTransforms();
          Need(existing.Select(Seal).SequenceEqual(seal),"earlier collision unexpectedly modified");
          File.WriteAllText(Path.Combine(qa,"collision-seal.txt"),$"{existing.Length} old world collider records unchanged. Only the old G1E stub removed. {same.Length} original P0 mesh references and transforms verified at exact scale; only the copied southern aperture cut for actual egress; same six pencil meshes outside at 50x.\n");
          EditorSceneManager.MarkSceneDirty(linked);Need(EditorSceneManager.SaveScene(linked),"save isolated finale scene");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(72);}
    }
}
