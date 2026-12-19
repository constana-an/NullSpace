using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityCenteredPaperReceiverBuild
{
    const string Stage="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string s)=>ModelCityWorkingSectionBuild.Need(b,s);
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene(Stage);var p=All<ModelCityQ056>(s).Single();
          var parent=All<ModelCityReceiverTracingFold>(s).Single();
          var span=p.sun.bridgeSurface.Single();
          var oldSpot=parent.originalLamp;
          var render=All<MeshRenderer>(s);var originalPaper=render.Single(r=>r.name=="Well base visible below both ends, never a walking shadow");
          Physics.SyncTransforms();var c=All<Collider>(s).Select(ModelCityWorkingSectionBuild.C).ToArray();var l=All<Light>(s).Select(ModelCityWorkingSectionBuild.L).ToArray();
          var r=render.Select(ModelCityWorkingSectionBuild.R).ToArray();
          Need(parent.continuousSheet.enabled&&oldSpot.type==LightType.Spot&&span&&p.sun.bridgeCollision.Length==1&&
              p.sun.bridgeCollision[0].GetType()==typeof(MeshCollider),"only true P4P placed paper and inherited original opal, support is old real mesh");
          Vector3 Root(float u){
            // The original real paper edge from P4P at its crest. The crease
            // welds the new continuous face here with exactly coincident points.
            u=Mathf.Lerp(.44f,.965f,u);
            return V(110.89f+.022f*Mathf.Sin(u*7.5f),.909f+2.34f*(.82f+.15f*Mathf.Sin(u*Mathf.PI)),
                     Mathf.Lerp(54.80f,56.11f,u)+.063f*Mathf.Sin(2.45f)*Mathf.Sin(u*4.1f));
          }
          Vector3 Cross(float u,float t,float top=0){
            var a=Root(u);
            var crest=V(Mathf.Lerp(110.30f,110.89f,u),3.532f-.058f*u,56.268f+.136f*u);
            var edge=V(Mathf.Lerp(110.27f,111.02f,u),3.097f+.093f*Mathf.Sin(Mathf.PI*u),56.873f+.208f*Mathf.Sin(u*3.62f)-.14f*u*u);
            Vector3 b=t<.47f?Vector3.Lerp(a,crest,Mathf.SmoothStep(0,1,t/.47f)):
                 Vector3.Lerp(crest,edge,Mathf.InverseLerp(.47f,1,t));
            return b+Vector3.up*top;
          }
          var s1=new ModelCityWorkingSectionBuild.Stock(2);var mark=new ModelCityWorkingSectionBuild.Stock(1);
          for(int j=0;j<29;j++)for(int i=0;i<25;i++){
             float a=i/25f,b=(i+1)/25f,t=j/29f,T=(j+1)/29f;
             if(j>=26&&i<3-(28-j))continue; // one edge is still cut ragged, not a platform.
             s1.Q(Cross(a,t,.001f),Cross(b,t,.001f),Cross(b,T,.001f),Cross(a,T,.001f),Vector3.up,0,.48f);
             s1.Q(Cross(a,t,-.006f),Cross(b,t,-.006f),Cross(b,T,-.006f),Cross(a,T,-.006f),Vector3.down,1,.48f);
          }
          // A complete thin turned edge rather than a bright detached patch.
          // Its underside joins the original fold, tapers, and is well below the deck.
          for(int i=0;i<24;i++){
             float a=i/24f,b=(i+1)/24f;
             var A=Cross(a,.966f,.0008f);var B=Cross(b,.966f,.0008f);
             s1.Q(A,B,B-Vector3.up*.012f,A-Vector3.up*.012f,Vector3.forward,1,.48f);
             mark.Q(A,B,Cross(b,.983f,.002f),Cross(a,.983f,.002f),Vector3.up,0,.48f);
          }
          // The faint rules are part of one continuous sheet, crossing the new
          // crease in the long direction from the visible existing tab.
          foreach(float u0 in new[]{.24f,.79f})for(int j=0;j<23;j++){
             float a=j/23f,b=(j+1)/23f;
             mark.Q(Cross(u0,a,.003f),Cross(u0+.0048f,a,.003f),Cross(u0+.0048f,b,.003f),Cross(u0,b,.003f),Vector3.up,0,.48f);
          }
          foreach(float t in new[]{.47f,.585f})for(int i=0;i<22;i++){
             float a=i/22f,b=(i+1)/22f;
             mark.Q(Cross(a,t,.003f),Cross(b,t,.003f),Cross(b,t+.0038f,.003f),Cross(a,t+.0038f,.003f),Vector3.up,0,.48f);
          }
          var root=new GameObject("P4Q / same tracing-paper corner turns up into the old beam from the crossing centre").AddComponent<ModelCityCenteredPaperReceiver>();
          root.transform.SetParent(parent.transform,true);root.oldSource=oldSpot;
          var fibre=ModelCityWorkingSectionBuild.Finish("ModelCityQ056","folded trace existing underside light","a59b83");
          var score=ModelCityWorkingSectionBuild.Finish("ModelCityQ056","faint ruled line continuous from the old tracing turn","928979");
          root.curl=ModelCityWorkingSectionBuild.Put(root.transform,"Same physical tracing curl follows the lit line on the original sheet",0,
                s1.Save("ModelCityQ056","tight continuous crease locating existing low spotlight from far center"),originalPaper.sharedMaterial,fibre);
          root.score=ModelCityWorkingSectionBuild.Put(root.transform,"Same tracing rule softly follows the underside edge",0,
                mark.Save("ModelCityQ056","old line follows the curled continuation"),score);
          root.Select(true);Physics.SyncTransforms();
          Need(c.Length==429&&c.SequenceEqual(All<Collider>(s).Select(ModelCityWorkingSectionBuild.C))&&
              l.SequenceEqual(All<Light>(s).Select(ModelCityWorkingSectionBuild.L))&&r.SequenceEqual(render.Select(ModelCityWorkingSectionBuild.R))&&
              !root.GetComponentInChildren<Collider>()&&root.curl.bounds.max.y<3.56f&&root.curl.bounds.min.x>110.16f,
              "the real fold never intersects bridge shadow support, never changes lights, mirrors or decision logic");
          Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save distinct P4Q linked candidate");
          AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(qa,"p4q-court-seal.txt"),
              $"{c.Length} exact previous colliders, {l.Length} lights and {r.Length} existing renderers. Extends exact P4P fold along true visible original light volume below height 3.56 m. No second lamp, fake cue, camera or physical support.\n");
          EditorApplication.Exit(0);
       }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4q-court-error.txt"),e.ToString());EditorApplication.Exit(91);}
    }
}
