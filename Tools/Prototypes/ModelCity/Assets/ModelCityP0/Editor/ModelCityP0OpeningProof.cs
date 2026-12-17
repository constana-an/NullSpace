using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

// A recorded controller path and a visual occlusion regression; never part of shipping player input.
public static class ModelCityP0OpeningProof {
  static readonly Vector3[] MainEnds={
     new Vector3(13.15f,0,15.52f),
     new Vector3(16.02f,0,16.73f),
     new Vector3(18.33f,0,17.84f),
     new Vector3(20.02f,0,19.48f),
     new Vector3(22.42f,0,18.90f),
     new Vector3(24.10f,0,18.00f)
  };
  static void Require(bool ok,string msg){if(!ok)throw new Exception("Opening: "+msg);}
  static void Capture(Camera cam,RenderTexture rt,Texture2D tex,string path) {
    var active=RenderTexture.active;
    var prev=cam.targetTexture;
    try {
       cam.targetTexture=rt;
       cam.Render();RenderTexture.active=rt;
       tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
       if(path!=null)File.WriteAllBytes(path,tex.EncodeToPNG());
    } finally {cam.targetTexture=prev;RenderTexture.active=active;}
  }
  static int Magenta(Texture2D tex){
    int seen=0;
    foreach(var c in tex.GetPixels32())if(c.r>247&&c.g<9&&c.b>247)seen++;
    return seen;
  }
  static (int,int) Visibility(ModelCityP0 p,RenderTexture rt,Texture2D tex) {
    var target=p.city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("The same lamp now fills the sky",StringComparison.Ordinal)).ToArray();
    Require(target.Length==3,"shade, front diffuser and collar must all be in the optical target");
    var m=new Material(Shader.Find("Unlit/Color"));m.color=new Color(1,0,1,1);
    var saved=target.Select(t=>t.sharedMaterials).ToArray();
    var off=p.city.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&!target.Contains(r)).ToArray();
    var cam=p.playerCamera;
    var bg=cam.backgroundColor;
    try {
      for(int i=0;i<target.Length;i++)target[i].sharedMaterials=saved[i].Select(_=>m).ToArray();cam.backgroundColor=Color.black;
      Capture(cam,rt,tex,null);
      int seen=Magenta(tex);
      foreach(var r in off)r.enabled=false;
      Capture(cam,rt,tex,null);
      return (seen,Magenta(tex));
    } finally {
      foreach(var r in off)r.enabled=true;
      for(int i=0;i<target.Length;i++)target[i].sharedMaterials=saved[i];cam.backgroundColor=bg;
      UnityEngine.Object.DestroyImmediate(m);
    }
  }
  public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> StudioTravel) {
    var folder=Path.Combine(root,"qa","opening");
    Directory.CreateDirectory(folder);
    Directory.CreateDirectory(Path.Combine(folder,"frames"));
    var notes=new List<string>{"scope,stop,renderedFrames,eyeX,eyeY,eyeZ,yaw,shadePixels,unobscuredPixels,visibleShare"};
    var times=new List<string>{"frame,seconds,x,y,z,yaw"};
    var rt=new RenderTexture(768,456,24,RenderTextureFormat.ARGB32){antiAliasing=1};
    var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
    var large=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32){antiAliasing=1};
    var photo=new Texture2D(large.width,large.height,TextureFormat.RGB24,false);
    int frame=0,tick=0;
    var cam=p.playerCamera;
    void Advance(bool record,Vector3 dest,float yaw) {
      int n=0;
      while(++n<=240) {
         Vector3 delta=dest-p.Body.position;delta.y=0;
         if(delta.sqrMagnitude<.003f)break;
         p.Body.rotation=Quaternion.RotateTowards(p.Body.rotation,Quaternion.Euler(0,yaw,0),.24f);
         p.SimMove(delta.normalized*Mathf.Min(1,delta.magnitude*8.5f),.02f);
         Require(p.Body.position.y>=-.13f&&p.Body.position.y<.20f,"route lost its original floor: "+p.Body.position.ToString("F3"));
         if (record && tick++%2==0){
            Capture(cam,rt,tex,Path.Combine(folder,"frames",frame.ToString("D4")+".png"));
            var a=cam.transform.position;
            times.Add(FormattableString.Invariant($"{frame},{frame*.04f:F3},{a.x:F3},{a.y:F3},{a.z:F3},{cam.transform.eulerAngles.y:F2}"));
            frame++;
         }
      }
      Require(n<=240,"blocked at "+p.Body.position.ToString("F3")+" aiming "+dest.ToString("F3"));
    }
    void Start(){
       p.Initialize(true);cam.transform.localRotation=Quaternion.identity;
       StudioTravel(p,0,-5.85f,-3.48f,0,"P0B studio door");
       Require(p.InteractById("enter")&&p.Zone==1,"enter from actual G01 proximity");
       Require(Mathf.Abs(p.Body.rotation.eulerAngles.y-58)<.05f,"unchanged native scale-door yaw");
    }
    float Check(string label,int stop,bool save) {
       var (a,b)=Visibility(p,rt,tex);
       Require(b>12,"lamp mask not in view at "+label+" "+stop);
       float v=(float)a/b;
       var q=cam.transform.position;
       notes.Add(FormattableString.Invariant($"{label},{stop},{frame},{q.x:F3},{q.y:F3},{q.z:F3},{cam.transform.eulerAngles.y:F2},{a},{b},{v:F4}"));
       if(save)Capture(cam,large,photo,Path.Combine(folder,"Stop_"+stop.ToString("D2")+".png"));
       return v;
    }
    try {
       Start();
       Capture(cam,rt,tex,null); // Warm every mode before the first saved frame.
       Check("center",0,true);
       var visible=new List<float>();
       for(int i=0;i<MainEnds.Length;i++){
          Advance(true,MainEnds[i],Mathf.Min(65,58+i*1.45f));
          visible.Add(Check("center",i+1,true));
       }
       if(Environment.GetCommandLineArgs().Contains("-opening-look")) {
          Require(visible[0]<.06f,"exit baffle does not hide the shade in the dark walk-in");
          Require(visible.Skip(1).Take(3).Max()>.57f,"no majority-visible reveal along forward view");
       }
       // Other approaches walk on both sides of the centerline and return behind the arch.
       foreach(var off in new[]{-.48f,.39f}) {
          Start();
          string label=off<0?"south":"north";
          for(int i=0;i<MainEnds.Length;i++){
             var dest=MainEnds[i];
             dest.z+=i<4?off*.82f:off;
             Advance(false,dest,Mathf.Min(66,59+i*1.48f));
             if(i==1||i==3||i==4)Check(label,i+1,false);
          }
          Advance(false,new Vector3(18.35f,0,17.52f),245);
          Advance(false,new Vector3(15.70f,0,16.37f),245);
          Advance(false,new Vector3(10.17f,0,14.45f),245);
       }
       File.WriteAllLines(Path.Combine(folder,"lamp_visibility.csv"),notes);
       File.WriteAllLines(Path.Combine(folder,"route_frame_positions.csv"),times);
       Debug.Log("P0B_OPENING_REVIEW PASS: main and two lateral approaches; both lateral returns; "+frame+" continuous 25fps frames; no camera translation override, same normal route walk and eye height.");
    } finally {
       rt.Release();large.Release();
       UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(large);
       UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(photo);
    }
  }
}
