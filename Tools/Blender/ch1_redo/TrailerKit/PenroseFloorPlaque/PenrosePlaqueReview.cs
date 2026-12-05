using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
public static class PenrosePlaqueReview{
  static readonly string[] Expected={"Sign_1F","Sign_2F","Sign_3F","Sign_4F"};
  static string Output=>Environment.GetEnvironmentVariable("NS_PENROSE_PLAQUE_OUT");
  static string Case(bool candidate){
    string label=candidate?"Candidate":"Before";
    
    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
    EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne("Sandbox_Impossible_02"));
    var signs=Expected.Select(GameObject.Find).ToArray();
    if(signs.Any(x=>x==null)) throw new Exception("Missing original floor signs.");
    foreach(var s in signs){
      var t=GameObject.Find("ArtPart_PenroseFloor_"+s.name.Substring(5));
      if(t==null || s.GetComponent<TextMesh>()?.text != s.name.Substring(5)) throw new Exception("Wrong sign numbering for "+s.name);
      if(candidate){
        var render=t.GetComponentsInChildren<MeshRenderer>(true).Single();
        var bb=render.bounds;
        if(Mathf.Abs(bb.center.z)-bb.extents.z<1.75f || t.GetComponentInChildren<Collider>(true)!=null)
          throw new Exception("Marker in corridor clear zone: "+s.name);
      }
    }
    Shot("Upper_walk_"+label,new Vector3(-10.9f,6.14f,0),new Vector3(3f,5.35f,0),59);
    Shot("Lower_walk_"+label,new Vector3(10.5f,1.62f,0),new Vector3(-1f,3.2f,0),59);
    Shot("4F_detail_"+label,new Vector3(-9.65f,6.21f,.61f),new Vector3(-9f,6.13f,-1.855f),49);
    Shot("1F_detail_"+label,new Vector3(9.6f,1.67f,-.62f),new Vector3(9f,1.63f,1.807f),49);
    Physics.SyncTransforms();
    string report=string.Join("\n",Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
      .Select(c=>$"{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.transform.position:F5}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation.eulerAngles:F5}")
      .OrderBy(l=>l,StringComparer.Ordinal));
    File.WriteAllText(Path.Combine(Output,"Colliders_"+label+".txt"),report);
    return report;
  }
  static void Shot(string n,Vector3 eye,Vector3 aim,float fov){
    var g=new GameObject("Penrose plaque QA");var cam=g.AddComponent<Camera>();cam.enabled=false;
    cam.nearClipPlane=.03f;cam.farClipPlane=120;cam.fieldOfView=fov;
    cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
    g.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,Vector3.up));
    var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
    var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
    var img=new Texture2D(1280,720,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();
    File.WriteAllBytes(Path.Combine(Output,n+".png"),img.EncodeToPNG());
    cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(img);Object.DestroyImmediate(g);
  }
  public static void Run(){
    if(!Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-") ||
       string.IsNullOrEmpty(Output)){EditorApplication.Exit(2);return;}
    try{
      Directory.CreateDirectory(Output);
      bool useCandidate=Environment.GetEnvironmentVariable("NS_PENROSE_QA_CANDIDATE")=="1";
      string a=Case(useCandidate);
      File.WriteAllText(Path.Combine(Output,useCandidate?"Candidate.txt":"Before.txt"),$"4 original level numbers; {a.Split('\n').Length} collider records.");
      EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
  }
}
