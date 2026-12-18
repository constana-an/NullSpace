using System;
using System.Linq;
using UnityEngine;

public static class ModelCityP0OVisibility {
   public static (int pencil,int frame) BothVisible(ModelCityP0 p){
      var cam=p.playerCamera;var previous=cam.targetTexture;var active=RenderTexture.active;
      var rs=p.city.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.sharedMaterial).ToArray();
      var saved=rs.Select(r=>r.sharedMaterials).ToArray();
      var rt=new RenderTexture(640,380,24,RenderTextureFormat.ARGB32);
      var tex=new Texture2D(640,380,TextureFormat.RGB24,false);
      var shader=Shader.Find("Unlit/Color");
      var palette=new[]{Color.black,Color.green,Color.red}.Select(color=>new Material(shader){color=color}).ToArray();
      int Role(MeshRenderer r){
         if(!r.name.StartsWith("Mini ")||!r.name.EndsWith(" [shelf only]"))return 0;
         return r.name.Contains("Pencil")?1:2;
      }
      try{
         for(int i=0;i<rs.Length;i++)rs[i].sharedMaterials=Enumerable.Repeat(palette[Role(rs[i])],saved[i].Length).ToArray();
         cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
         tex.ReadPixels(new Rect(0,0,640,380),0,0);tex.Apply();
         var pixels=tex.GetPixels32();
         return (pixels.Count(x=>x.g>245&&x.r<8&&x.b<8),pixels.Count(x=>x.r>245&&x.g<8&&x.b<8));
      }finally{
         for(int i=0;i<rs.Length;i++)rs[i].sharedMaterials=saved[i];
         cam.targetTexture=previous;RenderTexture.active=active;rt.Release();
         UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
         foreach(var m in palette)UnityEngine.Object.DestroyImmediate(m);
      }
   }
}
