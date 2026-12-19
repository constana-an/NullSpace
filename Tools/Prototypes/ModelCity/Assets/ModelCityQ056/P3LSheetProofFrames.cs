using System;
using System.IO;
using System.Linq;
using UnityEngine;

// QA recorder only. Call sites are gated by the opt-in -city-p3l-film native replay argument.
public sealed class P3LSheetProofFrames:IDisposable
{
    readonly Camera camera;
    readonly RenderTexture target,previous,underlying;
    readonly Texture2D read;
    readonly Material mask;
    readonly string destination;
    public int Count{get;private set;}
    public int Fov=>Mathf.RoundToInt(camera.fieldOfView);
    public static bool Enabled=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3l-film")>=0;
    public P3LSheetProofFrames(Camera c,string where)
    {
        camera=c;destination=where;Directory.CreateDirectory(where);
        previous=c.targetTexture;underlying=RenderTexture.active;
        target=new RenderTexture(900,506,24,RenderTextureFormat.ARGB32){antiAliasing=4};target.Create();
        read=new Texture2D(900,506,TextureFormat.RGB24,false);mask=new Material(Shader.Find("Unlit/Color")){color=Color.magenta};
    }
    void Render()
    {
        camera.targetTexture=target;camera.Render();RenderTexture.active=target;
        read.ReadPixels(new Rect(0,0,900,506),0,0);read.Apply();
        camera.targetTexture=previous;RenderTexture.active=underlying;
    }
    public void Frame()
    {
        if(Fov!=64)throw new InvalidOperationException("native chapter view changed");
        Render();File.WriteAllBytes(Path.Combine(destination,$"{Count++:D04}.jpg"),read.EncodeToJPG(92));ModelCitySound.Frame();
    }
    public void Still(string path)
    {
        Render();File.WriteAllBytes(path,read.EncodeToJPG(94));
    }
    public int Mask(MeshRenderer r)
    {
        if(!r.enabled||!r.gameObject.activeInHierarchy)return 0;
        var m=r.sharedMaterials;
        try{
           r.sharedMaterials=m.Select(_=>mask).ToArray();
           Render();return read.GetPixels32().Count(c=>c.r>235&&c.g<22&&c.b>235);
        }finally{r.sharedMaterials=m;}
    }
    // Real pixel change with and without the same shape; unlike the QA matte, this
    // counts the true dark print seen through the existing tinted glass as well.
    public (int pixels,float mean) DarkContribution(MeshRenderer r, int minDelta=8)
    {
        if(!r.enabled||!r.gameObject.activeInHierarchy)return (0,0);
        try {
            r.enabled=false;Render();var absent=read.GetPixels32();
            r.enabled=true;Render();var present=read.GetPixels32();
            int n=0,sum=0;
            for(int i=0;i<absent.Length;i++){
                var a=absent[i];var b=present[i];
                int delta=(3*(a.r-b.r)+6*(a.g-b.g)+(a.b-b.b))/10;
                if(delta>=minDelta){n++;sum+=delta;}
            }
            return (n,n>0?((float)sum/n):0f);
        } finally {r.enabled=true;}
    }
    public (int faint,int definite) NativeAppearanceDifference(MeshRenderer[] ss)
    {
        var rr=ss.Where(r=>r&&r.enabled&&r.gameObject.activeInHierarchy).Distinct().ToArray();
        if(rr.Length==0)return (0,0);
        try{
            Render();var visible=read.GetPixels32();
            foreach(var r in rr)r.enabled=false;
            Render();var without=read.GetPixels32();
            int a=0,b=0;
            for(int i=0;i<visible.Length;i++){
                var x=visible[i];var y=without[i];
                int diff=Math.Max(Math.Abs(x.r-y.r),Math.Max(Math.Abs(x.g-y.g),Math.Abs(x.b-y.b)));
                if(diff>=2)a++;
                if(diff>=8)b++;
            }
            return(a,b);
        }finally{foreach(var r in rr)r.enabled=true;}
    }
    public (int strong,int visible) RealLightContribution(Light l,MeshRenderer surface){
        if(!l||!l.enabled||!surface||!surface.enabled||!surface.gameObject.activeInHierarchy)return(0,0);
        var material=surface.sharedMaterials;
        Color32[] key;
        try{surface.sharedMaterials=material.Select(_=>mask).ToArray();Render();key=read.GetPixels32();}
        finally{surface.sharedMaterials=material;}
        Render();var withLight=read.GetPixels32();
        try{
            l.enabled=false;Render();var off=read.GetPixels32();
            int n=0,available=0;
            for(int i=0;i<off.Length;i++){
              var k=key[i];if(k.r<235||k.g>=22||k.b<235)continue;
              available++;var a=withLight[i];var b=off[i];
              int v=3*(a.r-b.r)+6*(a.g-b.g)+(a.b-b.b);
              if(v>=60)n++;
            }
            return(n,available);
        }finally{l.enabled=true;}
    }
    // Real source removal in one true reflection only. The returned area is the
    // actual onscreen matte of this pane, not the rectangle around the whole prop.
    public (int definite,int pane) SurfaceAppearanceDifference(MeshRenderer surface,MeshRenderer[] sources)
    {
        var previousMat=surface.sharedMaterials;
        Color32[] matte;
        var qaMaterial=new Material(previousMat[0]);
        if(!qaMaterial.HasProperty("_ProofMask"))throw new InvalidOperationException("requires the original two-sided silvered shader");
        qaMaterial.SetFloat("_ProofMask",1);
        try{surface.sharedMaterials=previousMat.Select(_=>qaMaterial).ToArray();Render();matte=read.GetPixels32();}
        finally{surface.sharedMaterials=previousMat;UnityEngine.Object.Destroy(qaMaterial);}
        var chosen=sources.Where(r=>r&&r.enabled&&r.gameObject.activeInHierarchy).ToArray();
        Render();var complete=read.GetPixels32();
        try{
            foreach(var r in chosen)r.enabled=false;
            Render();var empty=read.GetPixels32();
            int found=0,inside=0;
            for(int i=0;i<empty.Length;i++){
                var k=matte[i];if(k.r<225||k.g>25||k.b<225)continue;
                inside++;
                var a=complete[i];var b=empty[i];
                int d=Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));
                if(d>=8)found++;
            }
            return(found,inside);
        }finally{foreach(var r in chosen)r.enabled=true;}
    }

    public int MaskTogether(MeshRenderer[] ss)
    {
        var rr=ss.Where(r=>r&&r.enabled&&r.gameObject.activeInHierarchy).Distinct().ToArray();
        if(rr.Length==0)return 0;
        var old=rr.Select(r=>r.sharedMaterials).ToArray();
        try{
            for(int i=0;i<rr.Length;i++)rr[i].sharedMaterials=old[i].Select(_=>mask).ToArray();
            Render();return read.GetPixels32().Count(c=>c.r>235&&c.g<22&&c.b>235);
        }finally{for(int i=0;i<rr.Length;i++)rr[i].sharedMaterials=old[i];}
    }
    public int MaskSubmesh(MeshRenderer r,int slot)
    {
        if(!r.enabled||!r.gameObject.activeInHierarchy)return 0;
        var real=r.sharedMaterials;var test=real.ToArray();
        if(slot<0||slot>=real.Length)throw new ArgumentOutOfRangeException(nameof(slot));
        test[slot]=mask;
        try {r.sharedMaterials=test;Render();return read.GetPixels32().Count(c=>c.r>235&&c.g<22&&c.b>235);}
        finally {r.sharedMaterials=real;}
    }
    public void Dispose()
    {
        camera.targetTexture=previous;RenderTexture.active=underlying;
        target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(read);UnityEngine.Object.Destroy(mask);
    }
}
