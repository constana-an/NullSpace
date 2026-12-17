using System;
using System.Linq;
using UnityEngine;

public static class ModelCityP0DepthProof {
    // Debug ID pass renders genuine game meshes with normal occlusion and the same player lens.
    // No screenshot postprocessing, no marker, no colliders and no extra camera in the build.
    public static string VisibleSurfaces(ModelCityP0 p){
        var shot=p.playerCamera;var old=shot.targetTexture;var active=RenderTexture.active;
        var world=p.city.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.sharedMaterial).ToArray();
        var keep=world.Select(r=>r.sharedMaterials).ToArray();
        var tex=new Texture2D(640,380,TextureFormat.RGB24,false);
        var rt=new RenderTexture(640,380,24,RenderTextureFormat.ARGB32);
        var shader=Shader.Find("Unlit/Color");
        var masks=new[]{Color.black,Color.red,Color.green,Color.blue,new Color(1f,1f,0f,1f)}.Select(c=>new Material(shader){color=c}).ToArray();
        var amounts=new int[5];int[] top=new int[5];
        int Match(Renderer r){
            if(r.name.StartsWith("Matched overhead red wing"))return 4;
            for(Transform at=r.transform;at&&at!=p.city;at=at.parent){
              var n=at.name;
              if(n.StartsWith("P0K silhouette left"))return 1;
              if(n.StartsWith("P0K right viewing tower"))return 2;
              if(n.StartsWith("P0K / Carved assembled near street"))return 3;
            }
            return 0;
        }
        try{
            for(int i=0;i<world.Length;i++)world[i].sharedMaterials=keep[i].Select(_=>masks[Match(world[i])]).ToArray();
            shot.targetTexture=rt;shot.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            var pixels=tex.GetPixels32();
            for(int i=0;i<pixels.Length;i++){
                var c=pixels[i];int n=c.r>246&&c.g>246&&c.b<10?4:c.r>246&&c.g<10&&c.b<10?1:
                    c.g>246&&c.r<10&&c.b<10?2:c.b>246&&c.g<10&&c.r<10?3:0;
                amounts[n]++;top[n]=Math.Max(top[n],i/rt.width);
            }
            if(amounts.Skip(1).Any(a=>a<75)||top[1]<top[4]+4||top[2]<top[4]+4)
                throw new Exception($"P0K physical backdrop crops/overlaps lower roof: {string.Join(",",amounts)}. Pixel tops {string.Join(",",top)}.");
            return $"left roofs {amounts[1]}, real tower {amounts[2]}, fitted nearby street {amounts[3]}, originally raised red roof {amounts[4]} occlusion-tested pixels (640×380); both distant crests at least 4 px above the old roof.";
        }finally{
            for(int i=0;i<world.Length;i++)world[i].sharedMaterials=keep[i];
            shot.targetTexture=old;RenderTexture.active=active;rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
            foreach(var m in masks)UnityEngine.Object.DestroyImmediate(m);
        }
    }
}
