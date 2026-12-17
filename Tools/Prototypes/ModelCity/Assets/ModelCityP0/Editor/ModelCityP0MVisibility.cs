using System;
using System.Linq;
using UnityEngine;

public static class ModelCityP0MVisibility {
   public static string OpenSectionActuallyVisible(ModelCityP0 p){
       var cam=p.playerCamera;
       var orig=cam.targetTexture;var active=RenderTexture.active;
       var rr=p.city.GetComponentsInChildren<MeshRenderer>().Where(x=>x.enabled&&x.sharedMaterial).ToArray();
       var saved=rr.Select(x=>x.sharedMaterials).ToArray();
       var rt=new RenderTexture(640,380,24,RenderTextureFormat.ARGB32);
       var tex=new Texture2D(640,380,TextureFormat.RGB24,false);
       var shader=Shader.Find("Unlit/Color");
       var color=new[]{Color.black,Color.red,Color.green}.Select(c=>new Material(shader){color=c}).ToArray();
       int Role(MeshRenderer r){
          for(var n=r.transform;n&&n!=p.city;n=n.parent){
            if(n.name.StartsWith("P0M / North half of the real model deck")) return 1;
            if(n.name.StartsWith("P0M / Continuous left construction side")) return 2;
          }
          return 0;
       }
       try{
          for(int k=0;k<rr.Length;k++)rr[k].sharedMaterials=Enumerable.Repeat(color[Role(rr[k])],saved[k].Length).ToArray();
          cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
          tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
          var px=tex.GetPixels32();
          int visible=px.Count(c=>c.r>245&&c.g<9&&c.b<9),upper=px.Count(c=>c.g>245&&c.r<9&&c.b<9);
          if(visible<1200||upper<115)throw new Exception("P0M: visible construction faces hidden or back-facing: "+visible+"/"+upper);
          return $"Near board actually contributes {visible} pixels below the live path and the one-sided upper dark floor strip contributes {upper} (same scene depth, 640×380). This is not a painted marker on the screen.";
       }
       finally{
          for(int k=0;k<rr.Length;k++)rr[k].sharedMaterials=saved[k];
          cam.targetTexture=orig;RenderTexture.active=active;rt.Release();
          UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);
          foreach(var m in color)UnityEngine.Object.DestroyImmediate(m);
       }
   }
}
