using System;
using System.Linq;
using UnityEngine;

public static class ModelCityP0NVisibility {
    public static int CourtVisible(ModelCityP0 p){
        var cam=p.playerCamera;
        var original=cam.targetTexture;var active=RenderTexture.active;
        var rr=p.city.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.sharedMaterial).ToArray();
        var saved=rr.Select(r=>r.sharedMaterials).ToArray();
        var rt=new RenderTexture(640,380,24,RenderTextureFormat.ARGB32);
        var texture=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var sh=Shader.Find("Unlit/Color");
        var colors=new[]{Color.black,Color.green}.Select(c=>new Material(sh){color=c}).ToArray();
        var exact=rr.Select(r=>{
            for(var t=r.transform;t&&t!=p.city;t=t.parent){
                if(t.name=="Daylit paper lantern workshop, permanently glazed")return 1;
            }
            return 0;
        }).ToArray();
        try{
            for(int i=0;i<rr.Length;i++)rr[i].sharedMaterials=Enumerable.Repeat(colors[exact[i]],saved[i].Length).ToArray();
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);texture.Apply();
            return texture.GetPixels32().Count(c=>c.g>245&&c.r<9&&c.b<9);
        }finally{
            for(int i=0;i<rr.Length;i++)rr[i].sharedMaterials=saved[i];
            cam.targetTexture=original;RenderTexture.active=active;rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(texture);
            foreach(var m in colors)UnityEngine.Object.DestroyImmediate(m);
        }
    }
}
