using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
public sealed partial class ModelCityQ056 {
   void P3XSurvey(MeshRenderer[] renderers,string qa,string pose){
      if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3x-survey")<0)return;
      bool paper=pose.StartsWith("paper-",StringComparison.Ordinal);
      var selected=renderers.Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&
          (paper?r.bounds.center.x>119&&r.bounds.center.x<142&&r.bounds.center.z>50&&r.bounds.center.z<69:
            r.bounds.center.x>99&&r.bounds.center.x<130&&r.bounds.center.z>54&&r.bounds.center.z<85)).ToArray();
      var target=new RenderTexture(900,506,24,RenderTextureFormat.ARGB32){antiAliasing=1};
      target.Create();
      var active=RenderTexture.active;var was=Eyes.targetTexture;var read=new Texture2D(900,506,TextureFormat.RGB24,false);
      var originals=selected.Select(x=>x.sharedMaterials).ToArray();
      var masks=new List<Material>();using var map=new StreamWriter(Path.Combine(qa,"p3x-id-"+pose+".tsv"));
      try{
         for(int k=0;k<selected.Length;k++){
           var rr=selected[k];int j=k+1;var c=new Color32((byte)(17+(j%12)*20),(byte)(17+(j/12%12)*20),(byte)(17+(j/144)*20),255);
           if(!originals[k].Any(x=>x&&(x.renderQueue>=3000||x.shader.name.Contains("Glass")))){
              var mm=new Material(Shader.Find("Unlit/Color")){color=QualitySettings.activeColorSpace==ColorSpace.Linear?((Color)c).linear:c};
              masks.Add(mm);
              rr.sharedMaterials=originals[k].Select(_=>mm).ToArray();
           }
           var b=rr.bounds;
           map.WriteLine(FormattableString.Invariant($"{c.r},{c.g},{c.b}\t{rr.name}\t{b.min:F3};{b.max:F3}\t{rr.GetComponent<Collider>()!=null}\t{rr.sharedMaterials.Length}"));
         }
         map.Flush();
         Eyes.targetTexture=target;Eyes.Render();RenderTexture.active=target;
         read.ReadPixels(new Rect(0,0,900,506),0,0);read.Apply();
         File.WriteAllBytes(Path.Combine(qa,"p3x-id-"+pose+".png"),read.EncodeToPNG());
      }finally{
         for(int j=0;j<selected.Length;j++)selected[j].sharedMaterials=originals[j];
         Eyes.targetTexture=was;RenderTexture.active=active;target.Release();
         UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(read);
         foreach(var m in masks)UnityEngine.Object.Destroy(m);
      }
   }
}
