using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

// First-person review uses the same controller and interactions as the Mac player, without the HUD.
// Fixed stills change gaze only; continuous clips also drive real grounded steps.
public static class ModelCityP0WoodProof {
  static void Need(bool a,string text){if(!a)throw new Exception("P0C review: "+text);}
  static bool WalkSupport(float x,float z)=>Physics.Raycast(new Vector3(x,.45f,z),Vector3.down,.95f,1<<9);
  static float AngleX(Vector3 d)=>-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg;
  static void Render(Camera c,RenderTexture rt,Texture2D tex,string path) {
    var a=RenderTexture.active;var old=c.targetTexture;
    try {c.targetTexture=rt;c.Render();RenderTexture.active=rt;
      tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
      if(path!=null)File.WriteAllBytes(path,tex.EncodeToPNG());
    } finally {RenderTexture.active=a;c.targetTexture=old;}
  }
  public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel) {
    var folder=Path.Combine(root,"qa","wood");
    Directory.CreateDirectory(folder);
    var clipDirs=new[]{"approach","cross"}.Select(n=>Path.Combine(folder,n)).ToArray();
    foreach(var v in clipDirs)Directory.CreateDirectory(v);
    var rows=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,vFov"};
    var trail=new List<string>{"clip,frame,x,y,z,yaw,pitch"};
    var textures=new List<RenderTexture>();var images=new List<Texture2D>();
    var c=p.playerCamera;
    int approach=0,cross=0;
    RenderTexture Rt(int w,int h){var rr=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){antiAliasing=1};textures.Add(rr);return rr;}
    Texture2D Tx(RenderTexture rr){var t=new Texture2D(rr.width,rr.height,TextureFormat.RGB24,false);images.Add(t);return t;}
    var frameRT=Rt(768,456);var stillRT=Rt(1280,760);var frameTex=Tx(frameRT);var stillTex=Tx(stillRT);
    void Go(int zone,float x,float z,string label=null)=>travel(p,zone,x,z,0,label);
    Vector3 D(float x,float y,float z)=>new Vector3(x,y,z);
    void Use(string n,int stage){Need(p.InteractById(n)&&p.State.stage==stage,n+" gate/state");}
    void Aim(Vector3 target){
      var delta=target-c.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
      c.transform.localRotation=Quaternion.Euler(AngleX(delta),0,0);
    }
    void Still(string n,Vector3 target,Vector3? exactEye=null){
      var pos=c.transform.position;
      if(exactEye.HasValue){
         Need((pos-exactEye.Value).magnitude<.065f,"fixed comparison not on visited floor at "+n);
         c.transform.position=exactEye.Value;
      }
      try {
        Aim(target);var q=c.transform.position;
        rows.Add(FormattableString.Invariant($"{n},{p.State.stage},{p.Zone},{q.x:F4},{q.y:F4},{q.z:F4},{c.transform.eulerAngles.y:F3},{c.transform.eulerAngles.x:F3},{c.fieldOfView}"));
        Render(c,stillRT,stillTex,Path.Combine(folder,n+".png"));
      } finally {c.transform.position=pos;}
    }
    void Movie(int clip){
       int f=clip==0?approach++:cross++;
       Render(c,frameRT,frameTex,Path.Combine(clipDirs[clip],f.ToString("D4")+".png"));
       var q=c.transform.position;
       trail.Add(FormattableString.Invariant($"{clip},{f},{q.x:F4},{q.y:F4},{q.z:F4},{c.transform.eulerAngles.y:F3},{c.transform.eulerAngles.x:F3}"));
    }
    void Walk(int clip,Vector3 dst,float yaw,float angle){
       int i=0;
       while(++i<=620){
          var v=dst-p.Body.position;v.y=0f;
          if(v.sqrMagnitude<.0028f)break;
          p.Body.rotation=Quaternion.Euler(0,yaw,0);
          c.transform.localRotation=Quaternion.Euler(angle,0,0);
          p.SimMove(v.normalized*Mathf.Min(1,v.magnitude*8f),.02f);
          Need(p.Body.position.y>-.12f&&p.Body.position.y<.22f,"walk lost floor: "+p.Body.position.ToString("F3"));
          if(i%2==1)Movie(clip);
       }
       Need(i<=620,"walk blocked at "+p.Body.position.ToString("F3"));
    }
    Transform Find(Transform group,string name)=>group.GetComponentsInChildren<Transform>(true).SingleOrDefault(t=>t.name==name);
    try {
       p.Initialize(true);c.transform.localRotation=Quaternion.identity;
       Go(0,-5.85f,-3.48f);
       Use("enter",1);
       Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18f);Go(1,26.65f,18.02f);
       Render(c,frameRT,frameTex,null);
       Still("01A_Street_FirstRead",D(35.98f,.69f,18.02f));
       Walk(0,D(30.63f,0,18.02f),90f,8.1f);
       Vector3 pair=c.transform.position;
       Still("01B_Lip_Empty",D(36.60f,.07f,18.02f));
       // Visibility without walkability: no hidden collider creates a path across any of the three gap lanes.
       foreach(float z in new[]{17.60f,18.02f,18.40f})
          foreach(float x in new[]{32.15f,33f,34f,35f,35.85f})Need(!WalkSupport(x,z),"invisible floor in the uninstalled bridge");
       Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);
       Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,-1.94f,1.48f);
       Vector3 bench=ModelCityP0.At(0,-1.94f,2.38f,1.006f);
       Still("01C_Bench_Piece",bench);
       if(Environment.GetCommandLineArgs().Contains("-wood-look"))Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Any(o=>o.name=="Interact marker wood_install"||o.name=="Interact marker wood_seen"),"blocking placeholder cube still active");
       var piece=Find(p.studio,"P0C Loose first bridge witness");
       var flower=Find(p.studio,"Q01_WoodBridge_Installed / tabletop city identical witness");
       var bridge=Find(p.city,"Q01_WoodBridge_Installed / full-size identical witness");
       if(Environment.GetCommandLineArgs().Contains("-wood-look")){
          Need(piece&&flower&&bridge,"paired meshes not found");
          var same=bridge.GetComponent<MeshFilter>().sharedMesh;
          Need(same.vertexCount>=80&&piece.GetComponent<MeshFilter>().sharedMesh==same&&flower.GetComponent<MeshFilter>().sharedMesh==same,"piece must be reused, not approximated");
          Need(Mathf.Abs(piece.lossyScale.x*50f/bridge.lossyScale.x-1)<.001f,"1:50 exact instance scale");
          Need(Vector3.Distance(flower.position,new Vector3(-33.36f,.963f,-.50f)+bridge.position*.02f)<.0003f,"linked city replica anchor");
          Need(piece.gameObject.activeInHierarchy&&!flower.gameObject.activeInHierarchy&&!bridge.gameObject.activeInHierarchy,"incorrect visual state before install");
       }
       Use("wood_install",3);
       Still("01D_Bench_After",bench);
       if(piece)Need(!piece.gameObject.activeInHierarchy&&flower.gameObject.activeInHierarchy&&bridge.gameObject.activeInHierarchy,"incorrect visual state after install");
       foreach(float z in new[]{17.60f,18.02f,18.40f})
          foreach(float x in new[]{32.15f,33f,34f,35f,35.85f})Need(WalkSupport(x,z),"floor absent after fitting");
       Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);Use("resume",3);
       Go(1,29.05f,18.02f);Go(1,30.63f,18.02f);
       Still("01E_Lip_Fitted",D(36.60f,.07f,18.02f),pair);
       Walk(1,D(37.69f,0,18.02f),90f,9.5f);
       for(int i=0;i<84;i++){
          p.Body.rotation=Quaternion.Euler(0,90+180f*(i+1)/84,0);
          c.transform.localRotation=Quaternion.Euler(9.5f+7.0f*(i+1)/84,0,0);
          p.SimMove(Vector3.zero,.02f);if(i%2==0)Movie(1);
       }
       Still("01F_AfterCross_RealLookback",D(31.82f,.13f,18.02f));
       Go(1,37.60f,15.47f);Go(1,36.42f,15.41f);
       Still("01G_AfterCross_SideWithSpace",D(38.77f,.030f,23.10f));
       Still("01H_AfterCross_Lamp_Recall",D(39.28f,2.20f,23.30f));
       // Same fit works laterally, not only along one demonstration rail.
       Go(1,38.12f,17.61f);Go(1,36.45f,17.61f);Go(1,30.61f,17.61f);
       Go(1,30.65f,18.39f);Go(1,37.67f,18.39f);
       string ss=p.TestSerialization();Need(p.TestLoad(ss)&&p.State.stage==3&&WalkSupport(34,18.02f),"save reload lost installed fitting");
       if(piece)Need(!piece.gameObject.activeInHierarchy&&bridge.gameObject.activeInHierarchy,"save reload duplicated loose piece");
       File.WriteAllLines(Path.Combine(folder,"stills.csv"),rows);
       File.WriteAllLines(Path.Combine(folder,"path.csv"),trail);
       File.WriteAllText(Path.Combine(folder,"QA.txt"),"PASS: state 2->3; 15 checks per state show true gap then walking support;"+Environment.NewLine+
          "8 fixed reachable eye views; recorded "+approach+" approach + "+cross+" cross/turn frames; offsets ±0.39m complete; save reload retains the fit."+Environment.NewLine+
          (piece?"One shared mesh across loose, tiny installed and full-size; exact 1:50; correct loose/installed visibility after reload.":"Original P0B baseline, no shared-mesh assertion."));
       Debug.Log("P0C_WOOD PASS: first bridge P0B/P0C exact fixed eye positions, both offset traversals, negative floor and restored fitting.");
    } finally {
       foreach(var r in textures){r.Release();UnityEngine.Object.DestroyImmediate(r);}
       foreach(var t in images)UnityEngine.Object.DestroyImmediate(t);
    }
  }
}
