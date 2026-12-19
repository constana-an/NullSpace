using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Explicit native QA uses the real existing eye and controller. Both images in
// each pair are rendered without advancing simulation or changing the body.
public sealed class ModelCityTwoViewAudit:IDisposable{
  public readonly Camera eye;
  public readonly P3LSheetProofFrames before,after;
  public readonly ModelCityFoldedProof art;
  public readonly string root;
  public readonly List<string> trace=new();
  public int Count=>after.Count;
  public ModelCityTwoViewAudit(Camera c,ModelCityFoldedProof r,string path){
      eye=c;art=r;root=path;
      before=new P3LSheetProofFrames(c,Path.Combine(path,"a"));after=new P3LSheetProofFrames(c,Path.Combine(path,"b"));
      trace.Add("frame,marker,foot_x,foot_y,foot_z,eye_x,eye_y,eye_z,yaw,pitch,phase,matte,second,real_lamp_delta,back_reference");
      Need(art&&after.Fov==64,"only original player eye and source model");
  }
  public static void Need(bool f,string n){if(!f)throw new InvalidOperationException(n);}
  public void Frame(){
      var pt=eye.transform.position;var q=eye.transform.rotation;art.ForReview(false);before.Frame();art.ForReview(true);after.Frame();
      Need(before.Count==after.Count&&pt==eye.transform.position&&Quaternion.Angle(q,eye.transform.rotation)<.001f,"matched poses");
  }
  public void Mark(string tag,Transform body,int stage,MeshRenderer main,MeshRenderer second=null,Light source=null,MeshRenderer target=null){
      int m=main?after.Mask(main):0,n=second?after.Mask(second):0;
      var lit=source&&main?after.RealLightContribution(source,main):(0,0);
      int next=target?after.Mask(target):0;
      Vector3 p=body.position,g=eye.transform.position;
      trace.Add(FormattableString.Invariant($"{Count-1},{tag},{p.x:F6},{p.y:F6},{p.z:F6},{g.x:F6},{g.y:F6},{g.z:F6},{body.eulerAngles.y:F3},{Mathf.DeltaAngle(0,eye.transform.localEulerAngles.x):F3},{stage},{m},{n},{lit.Item1},{next}"));
      after.Still(Path.Combine(root,tag+"-b.jpg"));
      art.ForReview(false);before.Still(Path.Combine(root,tag+"-a.jpg"));art.ForReview(true);
  }
  public void Dispose(){art.ForReview(true);before.Dispose();after.Dispose();File.WriteAllLines(Path.Combine(root,"landmarks.csv"),trace);}
}
