using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityHingedHouse
{
  const string A="Assets/ModelCityP0/Hero/P3K ";
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
  static Color H(string x){ColorUtility.TryParseHtmlString("#"+x,out var v);return v;}
  static void Need(bool f,string why){if(!f)throw new Exception(why);}
  class G
  {
     readonly List<Vector3> v=new();
     readonly List<Vector2> uv=new();
     readonly List<int>[] tris=Enumerable.Range(0,10).Select(_=>new List<int>()).ToArray();
     public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int j,Vector3 normal,Vector2[] tex=null)
     {
        var x=new[]{a,b,c,d};
        int i=v.Count;v.AddRange(x);
        uv.AddRange(tex??x.Select(p=>Mathf.Abs(normal.y)>.6f?new Vector2(.25f*p.x,.44f*p.z):
                 new Vector2(.48f*(Mathf.Abs(normal.x)>.8f?p.z:p.x),.52f*p.y)).ToArray());
        if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0)tris[j].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
        else tris[j].AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
     }
     public void Box(Vector3 l,Vector3 h,int wall,int top=-1,int cut=-1){
        int t=top<0?wall:top,k=cut<0?wall:cut;
        Vector3 p=V(l.x,l.y,l.z),q=V(h.x,l.y,l.z),a=V(l.x,h.y,l.z),b=V(h.x,h.y,l.z);
        Vector3 s=V(l.x,l.y,h.z),w=V(h.x,l.y,h.z),e=V(l.x,h.y,h.z),f=V(h.x,h.y,h.z);
        Quad(p,q,b,a,wall,Vector3.back);Quad(s,w,f,e,wall,Vector3.forward);
        Quad(p,s,e,a,k,Vector3.left);Quad(q,w,f,b,k,Vector3.right);
        Quad(a,b,f,e,t,Vector3.up);Quad(p,q,w,s,k,Vector3.down);
     }
     public Mesh Save(string n)
     {
        var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=tris.Length;
        for(int i=0;i<tris.Length;i++)m.SetTriangles(tris[i],i);
        m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,A+n+".asset");return m;
     }
  }
  static Texture2D Paper()
  {
     var t=new Texture2D(512,384,TextureFormat.RGB24,true,false){name="visible pressed paper grain, not an effect",filterMode=FilterMode.Trilinear,anisoLevel=8};
     var p=new Color[t.width*t.height];
     for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
        float u=i/(float)(t.width-1),v=j/(float)(t.height-1);var b=Mathf.PerlinNoise(u*4.3f,v*4.2f);
        var a=.76f+.11f*b+.12f*Mathf.PerlinNoise(u*6.27f,v*96f+b*.3f)+.09f*Mathf.PerlinNoise(u*155f,v*174f);
        p[j*t.width+i]=new Color(a,a,a);
     }
     t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,A+"paper grain.asset");return t;
  }
  static Material Mat(string n,string color,Texture2D t,float em)
  {
     var m=new Material(Shader.Find("Standard")){name=n,color=H(color),mainTexture=t};m.SetFloat("_Glossiness",.15f);
     if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(color)*em);}
     AssetDatabase.CreateAsset(m,A+n+".mat");return m;
  }
  static Transform Group(string n,Transform parent,Vector3 pos)
  {
     var t=new GameObject(n){layer=parent.gameObject.layer}.transform;
     t.SetParent(parent,true);t.position=pos;return t;
  }
  static Renderer Place(string n,Transform root,Mesh m,Material[] mats,Vector3 pos,float scale=1,bool shadow=true)
  {
     var t=Group(n,root,pos);t.localScale*=scale;
     t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
     r.shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;r.receiveShadows=true;return r;
  }
  static Mesh Floor(Bounds b,int kind)
  {
     var g=new G();
     const float epsilon=.0034f;
     float x=b.min.x,z=b.min.z,w=b.max.x,d=b.max.z,y=b.max.y+epsilon;
     Vector3 P(float a,float t)=>V(a,y,t);
     if(kind==0){
        // Q01: the working surface physically resumes on the existing other bank AND stops at the cut.
        // No guide to the next objective. A separate rectangle and three worn engraved scribe lines identify the next board.
        float E(float t)=>Mathf.Lerp(39.42f,40.66f,Mathf.InverseLerp(z,d,t))+.035f*Mathf.Sin(t*7.7f);
        void Face(float a,float q,float t,float u,int color,int j)
        {
           float s0=Mathf.Lerp(z,d,j/72f),s1=Mathf.Lerp(z,d,(j+1)/72f);
           g.Quad(P(a,s0),P(q,s0),P(u,s1),P(t,s1),color,Vector3.up);
        }
        for(int j=0;j<72;j++){
           float t=Mathf.Lerp(z,d,j/72f),u=Mathf.Lerp(z,d,(j+1)/72f);
           Face(x,E(t)-.074f,x,E(u)-.074f,4,j);
           Face(E(t)-.074f,E(t)-.031f,E(u)-.074f,E(u)-.031f,3,j);
           Face(E(t)-.031f,E(t)+.097f,E(u)-.031f,E(u)+.097f,2,j);
           Face(E(t)+.097f,w,E(u)+.097f,w,0,j);
        }
     }else{
        // Attached foil-paper edges: no render rises above the real surface by more than 5.6 mm.
        const float border=.15f;
        float S(float f)=>x+(w-x)*f;
        float W(float f)=>z+(d-z)*f;
        var u=new[]{x,x+Mathf.Min(border,(w-x)*.11f),S(.31f),S(.71f),w-Mathf.Min(border,(w-x)*.11f),w};
        var v=new[]{z,z+Mathf.Min(border,(d-z)*.12f),W(.32f),W(.78f),d-Mathf.Min(border,(d-z)*.12f),d};
        for(int i=0;i<5;i++)for(int j=0;j<5;j++){
           int m=kind==1?(i==0||i==4||j==0||j==4?5:j+i==4?0:7):
               kind==2?(j==0?3:j==1?2:i==0?4:7):
               kind==3?(i==0||i==4||j==0||j==4?2:j==2||j==3?4:7):4;
           g.Quad(P(u[i],v[j]),P(u[i+1],v[j]),P(u[i+1],v[j+1]),P(u[i],v[j+1]),m,Vector3.up);
        }
     }
     float[] h={b.min.y,b.min.y+(b.size.y)*.21f,b.min.y+(b.size.y)*.37f,y-.051f,y};
     int[] colorBand={5,2,7,3};
     for(int k=0;k<h.Length-1;k++){
        Vector3 T(float a,float f,int j)=>V(a,h[j],f);
        g.Quad(T(x,z,k),T(w,z,k),T(w,z,k+1),T(x,z,k+1),colorBand[k],Vector3.back);
        g.Quad(T(x,d,k),T(w,d,k),T(w,d,k+1),T(x,d,k+1),colorBand[k],Vector3.forward);
        g.Quad(T(x,z,k),T(x,d,k),T(x,d,k+1),T(x,z,k+1),colorBand[k],Vector3.left);
        g.Quad(T(w,z,k),T(w,d,k),T(w,d,k+1),T(w,z,k+1),colorBand[k],Vector3.right);
     }
     return g.Save("laminated surface "+kind+" "+b.center.x.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
  }
  static Mesh Envelope(Bounds b,int slot)
  {
     var g=new G();
     // Real south wall casing is not widened across the traversable red door. Warm card on one side,
     // dark dyed endgrain and three lamination stripes only within the original maximum opening.
     int n=52;
     Vector3 P(float x,float y,float z)=>V(x,y,z);
     float yMax=b.max.y;
     if(slot==2){
        for(int j=0;j<n;j++){
           float a=Mathf.Lerp(b.min.z,b.max.z,j/(float)n),q=Mathf.Lerp(b.min.z,b.max.z,(j+1)/(float)n);
           float D(float z)=>b.min.x-.017f-.022f*Mathf.Sin(z*.41f);
           float Y(float z)=>2.18f+.45f*Mathf.Sin((z-b.min.z)*.515f);
           g.Quad(P(D(a),0,a),P(D(q),0,q),P(D(q),Y(q),q),P(D(a),Y(a),a),7,Vector3.left);
           g.Quad(P(D(a),Y(a),a),P(D(q),Y(q),q),P(D(q),Y(q)+.079f,q),P(D(a),Y(a)+.079f,a),2,Vector3.left);
           g.Quad(P(D(a),Y(a)+.079f,a),P(D(q),Y(q)+.079f,q),P(D(q),yMax,q),P(D(a),yMax,a),0,Vector3.left);
        }
        foreach(float z in new[]{b.min.z-.009f,b.max.z+.009f}){
           var nn=z<b.min.z?Vector3.back:Vector3.forward;
           float[] edge={0,.23f,1.69f,1.79f,2.13f,4.82f,4.91f,b.max.y};
           int[] mat={5,7,2,3,4,2,7};
           for(int i=0;i<edge.Length-1;i++)
              g.Quad(P(b.min.x-.026f,edge[i],z),P(b.max.x+.012f,edge[i],z),P(b.max.x+.012f,edge[i+1],z),P(b.min.x-.026f,edge[i+1],z),mat[i],nn);
        }
        return g.Save("fine dyed outer face and real paper end on the original west rim");
     }
     for(int j=0;j<n;j++)
     {
        float a=Mathf.Lerp(b.min.x,b.max.x,j/(float)n),q=Mathf.Lerp(b.min.x,b.max.x,(j+1)/(float)n);
        float k=(a+b.max.x)*.5f;
        foreach(int sign in new[]{-1,1}){
           float F(float x)=>sign<0?b.min.z-.036f-.018f*Mathf.Sin(x*.7f):b.max.z+.031f;
           float Y(float x)=>slot==0?1.02f+.122f*(x-b.min.x)+.038f*Mathf.Sin(x*3.5f):1.78f-.13f*(x-b.min.x)+.034f*Mathf.Sin(x*4.4f);
           float R(float x)=>slot==0?4.88f+.22f*Mathf.Sin(x*.91f):4.17f+.49f*Mathf.Sin(x*.63f);
           var nn=V(0,0,sign);
           void Band(float y0,float y1,float t0,float t1,int m,float bump=0)=>g.Quad(P(a,y0,F(a)+sign*bump),P(q,y1,F(q)+sign*bump),P(q,t1,F(q)+sign*bump),P(a,t0,F(a)+sign*bump),m,nn);
           Band(0,0,.195f,.195f,5);
           Band(.195f,.195f,Y(a),Y(q),sign<0?0:7);
           Band(Y(a),Y(q),Y(a)+.074f,Y(q)+.074f,3,.028f);
           Band(Y(a)+.074f,Y(q)+.074f,Y(a)+.18f,Y(q)+.18f,2,.014f);
           Band(Y(a)+.18f,Y(q)+.18f,R(a),R(q),slot==0?1:7);
           Band(R(a),R(q),R(a)+.085f,R(q)+.085f,2,.030f);
           Band(R(a)+.085f,R(q)+.085f,yMax,yMax,slot==0?4:0);
        }
     }
     foreach(float x in new[]{b.min.x-.008f,b.max.x+.008f})
     {
        var dir=x<b.min.x?Vector3.left:Vector3.right;
        int[] seg={5,2,7,3,2,4};
        float[] h={0,.173f,1.12f,4.66f,4.752f,5.40f,yMax};
        for(int i=0;i<h.Length-1;i++)
          g.Quad(P(x,h[i],b.min.z-.037f),P(x,h[i],b.max.z+.032f),P(x,h[i+1],b.max.z+.032f),P(x,h[i+1],b.min.z-.037f),seg[i],dir);
     }
     return g.Save("blind laminated entrance cheek "+slot);
  }
  static Mesh FoldedRegister()
  {
     var g=new G();
     // A notch, a blind lower window and stepped lintel identify a specific building even in miniature.
     // Local x 0..8.6, y 0..5.64; minus Z faces the actual floor or workshop eye. Model and room share this mesh.
     const float E=8.6f;
     float Fold(float x)=>.66f+.213f*x+.083f*Mathf.Sin(x*.91f)+.029f*Mathf.Sin(x*6.93f);
     float Crest(float x)=>3.57f+.47f*Mathf.Sin(x*.46f);
     float Front(float x,float y)=>-.115f-.083f*Mathf.Sin(x*.83f+y*.10f);
     Vector3 P(float x,float y,float lift=0)=>V(x,y,Front(x,y)+lift);
     var teeth=new[]{(a:1.32f,b:2.64f,lo:1.20f,hi:2.36f),(a:3.17f,b:4.86f,lo:1.68f,hi:3.26f),(a:6.03f,b:7.62f,lo:2.44f,hi:4.27f)};
     var samples=Enumerable.Range(0,100).Select(i=>i*E/99f).Concat(teeth.SelectMany(t=>new[]{t.a,t.b})).Distinct().OrderBy(x=>x).ToArray();
     for(int i=0;i<samples.Length-1;i++){
        float a=samples[i],b=samples[i+1],mid=(a+b)*.5f;int sel=Array.FindIndex(teeth,t=>mid>t.a&&mid<t.b);
        void Band(float lo0,float lo1,float h0,float h1,int c){
           if(h0<=lo0||h1<=lo1)return;
           if(sel<0){g.Quad(P(a,lo0),P(b,lo1),P(b,h1),P(a,h0),c,Vector3.back);return;}
           var t=teeth[sel];float low=t.lo,high=t.hi;
           float cb=Mathf.Min(h0,low),db=Mathf.Min(h1,low);
           if(cb>lo0&&db>lo1)g.Quad(P(a,lo0),P(b,lo1),P(b,db),P(a,cb),c,Vector3.back);
           float ca=Mathf.Max(lo0,high),da=Mathf.Max(lo1,high);
           if(h0>ca&&h1>da)g.Quad(P(a,ca),P(b,da),P(b,h1),P(a,h0),c,Vector3.back);
        }
        // Spline strip vertices near slot boundary are split in y as well. Old wall is immediately behind
        // the new backing, so even a fractional ornament gap cannot depict an exit.
        Band(0,0,.17f,.17f,5);
        Band(.17f,.17f,Fold(a)-.043f,Fold(b)-.043f,0);
        Band(Fold(a)-.043f,Fold(b)-.043f,Fold(a)+.054f,Fold(b)+.054f,2);
        Band(Fold(a)+.054f,Fold(b)+.054f,Fold(a)+.123f,Fold(b)+.123f,3);
        Band(Fold(a)+.123f,Fold(b)+.123f,Crest(a),Crest(b),7);
        Band(Crest(a),Crest(b),Crest(a)+.111f,Crest(b)+.111f,2);
        Band(Crest(a)+.111f,Crest(b)+.111f,5.532f,5.532f,1);
        Band(5.532f,5.532f,5.628f,5.628f,4);
     }
     foreach(var t in teeth)
     {
        const float k=.16f;
        var a=P(t.a,t.lo);var b=P(t.b,t.lo);var c=P(t.b,t.hi);var d=P(t.a,t.hi);
        var e=V(t.a+k,t.lo+k*.63f,.01f);var f=V(t.b-k,t.lo+k*.63f,.01f);
        var h=V(t.b-k,t.hi-k*.66f,.01f);var i=V(t.a+k,t.hi-k*.66f,.01f);
        g.Quad(a,b,f,e,2,Vector3.back);g.Quad(b,c,h,f,5,Vector3.back);
        g.Quad(c,d,i,h,3,Vector3.back);g.Quad(d,a,e,i,4,Vector3.back);
        g.Quad(e,f,h,i,6,Vector3.back);
        g.Box(V(e.x,e.y+.18f,-.006f),V(f.x,e.y+.218f,.014f),7,2);
     }
     g.Box(V(.008f,0,.027f),V(E-.008f,5.625f,.237f),7,2,5);
     return g.Save("same asymmetrical folded register for model and actual wall");
  }
  static Mesh GalleryArc;
  static Mesh DayGallery(Bounds realWall)
  {
     var g=new G();
     // Entire window sits behind the true north rim. The old low moving roof hides it from
     // the actual lever viewpoint. The fixed visible slot opens to space and the original steel windows.
     const float x0=45.88f,x1=57.30f;
     const float z=36.16f,b=37.18f;
     float floor=realWall.max.y-.037f;
     g.Box(V(x0,floor,z+.011f),V(x1,floor+.334f,b),5,4,2);
     g.Box(V(x0-.022f,floor+.252f,z-.016f),V(x1+.035f,floor+.357f,z+.155f),2,4,7);
     g.Box(V(x0,floor+.17f,z),V(x0+.485f,8.124f,b),0,2,4);
     g.Box(V(x1-.336f,floor+.17f,z+.095f),V(x1,7.636f,b-.162f),1,2,4);
     g.Box(V(49.32f,floor+.356f,z+.049f),V(49.58f,8.279f,b-.112f),7,2,4);
     g.Box(V(54.312f,floor+.356f,z+.179f),V(54.565f,7.796f,b-.133f),7,2,4);
     var x=new[]{x0,x0+.61f,48.39f,49.33f,51.18f,54.33f,55.47f,x1};
     var y=new[]{7.91f,8.37f,8.65f,8.57f,8.21f,8.09f,7.84f,7.71f};
     var l=new[]{0f,.04f,-.014f,.03f,.115f,.175f,.33f,.30f};
     for(int j=0;j<x.Length-1;j++){
        Vector3 P(int i,float yOff,float zOff)=>V(x[i],y[i]+yOff,z+l[i]+zOff);
        float k=j>=5?.70f:.95f;
        g.Quad(P(j,-.34f,0),P(j+1,-.34f,0),P(j+1,.005f,0),P(j,.005f,0),j<3?4:0,Vector3.back);
        g.Quad(P(j,-.34f,0),P(j+1,-.34f,0),P(j+1,-.32f,k),P(j,-.32f,k),2,Vector3.down);
        g.Quad(P(j,.005f,0),P(j+1,.005f,0),P(j+1,-.02f,k),P(j,-.02f,k),7,Vector3.up);
        g.Quad(P(j,-.294f,-.012f),P(j+1,-.294f,-.012f),P(j+1,-.258f,-.012f),P(j,-.258f,-.012f),3,Vector3.back);
     }
     // A single diagonal-radius chisel cut is the recognizable silhouette after the roof lifts.
     // Nothing fills its opening: true wall thickness catches light and genuine old exterior windows are seen behind.
     float cx=52.03f,cy=6.78f,front=36.058f,back=36.755f;
     var shape=new G();
     for(int j=0;j<38;j++){
        Vector3 F(int i,bool outer,float lay){
            float t=i*Mathf.PI/38f;
            float a=Mathf.Cos(t),h=Mathf.Sin(t);
            float x=(outer?2.412f:1.947f)*a+.138f*h;
            float y=(outer?1.877f:1.363f)*h+(.115f*a);
            return V(cx+x,cy+y,lay+.036f*a);
        }
        shape.Quad(F(j,true,front),F(j+1,true,front),F(j+1,false,front),F(j,false,front),2,Vector3.back);
        shape.Quad(F(j,false,front),F(j+1,false,front),F(j+1,false,back),F(j,false,back),2,V(0,-1,-.4f));
        shape.Quad(F(j,true,front),F(j+1,true,front),F(j+1,true,back),F(j,true,back),7,Vector3.up);
        shape.Quad(F(j,true,back),F(j+1,true,back),F(j+1,false,back),F(j,false,back),4,Vector3.forward);
     }
     shape.Box(V(49.591f,6.005f,36.011f),V(50.086f,6.675f,36.776f),7,2,4);
     shape.Box(V(53.977f,6.005f,36.085f),V(54.441f,6.901f,36.840f),7,2,4);
     GalleryArc=shape.Save("the off-center vaulted die-cut hanging above an actual daylight opening");
     // One partial backing, placed behind the nearest fold. Not another painted window.
     g.Box(V(x0+.39f,6.02f,b+.157f),V(47.75f,7.61f,b+.299f),1,2,7);
     g.Box(V(47.75f,6.02f,b+.173f),V(48.12f,6.81f,b+.335f),4,2,2);
     return g.Save("raised fixed frame with open cut outs, only visible after lifting");
  }
  static string CS(Collider c)
     =>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
  static string LS(Light l)
     =>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.shadows}|{l.intensity:F6}|{l.color}|{l.range:F5}|{l.transform.position:F5}|{l.transform.rotation:F6}");
  public static void Prepare()
  {
     var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
     try{
       var scene=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
       var rs=scene.GetRootGameObjects();
       var p=rs.SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
       var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
       MeshRenderer O(string n)=>old.Single(r=>r.name==n);
       Physics.SyncTransforms();
       var c=rs.SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(CS).ToArray();
       var ls=rs.SelectMany(o=>o.GetComponentsInChildren<Light>(true)).Select(LS).ToArray();
       var anchors=old.Where(r=>r.name.Contains("Q03_LiftedRoofPanel")||r.name.Contains("Q01_WoodBridge")||r.name.Contains("Q03_SelfModel_TrackedRoof")||
              r.name.StartsWith("Matched overhead red wing")||r.name.StartsWith("Seat matching")||r.name.StartsWith("Axis before cut")||r.name.StartsWith("Same axis on opposite")||
              r.name.StartsWith("P3J ")||r.name.StartsWith("P3H true")).ToArray();
       var seal=anchors.Select(a=>(a.enabled,a.bounds,a.sharedMaterial,a.GetComponent<MeshFilter>().sharedMesh)).ToArray();
       var f=Paper();
       var oldWood=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityP0/Hero/P3J firmer warmer registration board running to the seat.mat");
       Need(oldWood,"must begin from the final P3J street boards");
       var mats=new[]{
         Mat("ink pressed into sage card","65746d",f,.038f),
         Mat("porous paper standing in oblique daylight","c8b291",f,.063f),
         Mat("cross cut unbleached fibre","d6b688",f,.031f),
         Mat("little black line in between layers","514a43",f,.02f),
         oldWood,
         Mat("smoked thick end board","675347",f,.025f),
         Mat("deep shadow on the back of the blind cells","3c4947",f,.051f),
         Mat("quiet walnut and slate layers","927961",f,.040f),
         Mat("soft rust detail left from binding","976450",f,.019f),
         Mat("old brass joint edge","a98959",f,.022f)};
       var hideShader=Shader.Find("Hidden/ModelCity/P3J original renderer retired");
       Need(hideShader,"depthless old faces not available");
       var hide=new Material(hideShader){name="previous display face is replaced and never writes depth"};
       AssetDatabase.CreateAsset(hide,A+"old planes do not color or depth write.mat");
       void Hide(MeshRenderer o)=>o.sharedMaterials=o.sharedMaterials.Select(_=>hide).ToArray();
       var root=Group("P3K / bridge to the folded house",p.city,Vector3.zero);
       var interior=Group("P3K / paper house is a real deep section",p.city,Vector3.zero);
       var upper=Group("P3K / the timbers seen through the lifted roof",p.city,Vector3.zero);
       var bench=Group("P3K / same actual section at the model repair bench",p.studio,Vector3.zero);
       var slabNames=new[]{
         ("SM_MC_L1_S11_EastLanding",0,root),
         ("SM_MC_L1_Join_Court",1,root),
         ("SM_MC_L1_S12_Court",1,interior),
         ("SM_MC_L1_Q02_SillFromStreet",2,interior),
         ("SM_MC_L1_Q02_SwitchLanding",3,interior),
         ("SM_MC_L1_Q02_RoofLanding",3,upper),
         ("SM_MC_L1_Q02_RoofPromenade",3,upper),
         ("SM_MC_L1_Q03_DaylightTread",4,upper)
       };
       int samples=0;
       foreach(var (n,k,parent) in slabNames){
          var rr=O(n);var b=rr.bounds;var mc=rr.GetComponent<MeshCollider>();
          Need(mc&&rr.enabled&&Vector3.Distance(b.max,mc.bounds.max)<.002f,"new floor skin must match a real slab "+n);
          for(int i=1;i<=5;i++)for(int j=1;j<=6;j++){
              Vector3 v=V(Mathf.Lerp(b.min.x,b.max.x,i/6f),b.max.y+.70f,Mathf.Lerp(b.min.z,b.max.z,j/7f));
              Need(mc.Raycast(new Ray(v,Vector3.down),out var hit,.72f)&&Mathf.Abs(hit.point.y-b.max.y)<.001f,"real slit may not be covered at "+v+" "+n);samples++;
          }
          // Thin overlays, not new floors, stop at the existing collider extents. Two overlapping slabs
          // keep their original underlying renders as they conceal their common boundary.
          if(k!=1&&k!=2)Hide(rr);
          var skin=Place(n+" / paper wrapped onto the authentic walk surface",parent,Floor(b,k),mats,Vector3.zero,1,false);
          if(n.EndsWith("EastLanding"))Need(Mathf.Abs(skin.bounds.min.x-36)<.0003f,"far side stops at the real Q01 gap");
          if(n.EndsWith("Join_Court"))skin.transform.position+=V(0,.001f,0);
          if(n.EndsWith("SillFromStreet"))skin.transform.position+=V(0,.0022f,0);
          if(n.EndsWith("RoofLanding"))skin.transform.position+=V(0,.0012f,0);
       }
       foreach(var (n,i) in new[]{("SM_MC_L1_House_SouthRimA",0),("SM_MC_L1_House_SouthRimB",1),("SM_MC_L1_House_WestRim",2)})
       {
          var r=O(n);Need(r.GetComponent<MeshCollider>()&&r.enabled,"front of Q02 must follow an actual folded wall");
          Place("Q02 full-height return with different paper layers "+i,root,Envelope(r.bounds,i),mats,Vector3.zero);
       }
       var north=O("SM_MC_L1_House_NorthRim");
       Need(north.GetComponent<MeshCollider>()&&Mathf.Abs(north.bounds.min.z-35.635f)<.001f,"new section uses the original real north wall");
       foreach(var r in old.Where(r=>r.transform.parent?.name=="P0V / cut paper around the lifting room"))
       {Need(!r.GetComponent<MeshCollider>()&&!r.GetComponent<BoxCollider>(),"retire only old lining");r.enabled=false;}
       var m=FoldedRegister();
       var world=Place("P3K actual wall section cut in dyed cardboard",interior,m,mats,V(42.42f,.018f,35.507f));
       var desk=Place("P3K filed sample of the same cut at 1 to 50",bench,m,mats,V(-36.238f,1.0055f,2.565f),.02f);
       Need(Mathf.Abs(world.transform.lossyScale.x/desk.transform.lossyScale.x-50f)<.0012f,"the miniature must be the same new shell exactly");
       var g=new G();
       g.Box(V(-36.263f,1.005f,2.547f),V(-36.052f,1.016f,2.612f),5,4,2);
       g.Box(V(-36.246f,1.007f,2.569f),V(-36.219f,1.035f,2.599f),7,2,4);
       g.Box(V(-36.091f,1.007f,2.579f),V(-36.063f,1.038f,2.604f),7,2,4);
       Place("P3K original jig holds section sample back from moving parts",bench,g.Save("thin supports rest on the original bench jig"),mats,Vector3.zero,1,false);
       // Dye the still backed north rim east of the repaired section so there is no ungrounded panel.
       north.sharedMaterials=north.sharedMaterials.Select(_=>mats[0]).ToArray();
       // Existing 5.7 m wall supports an actual empty structure outside the player's landing.
       var day=Place("P3K fixed deep window structure behind the raised roof",upper,DayGallery(north.bounds),mats,Vector3.zero);
       var arc=Place("P3K the carved gallery arch disclosed by the moving red roof",upper,GalleryArc,mats,Vector3.zero);
       Need(arc.bounds.min.z>north.bounds.max.z&&arc.bounds.min.y>5.98f,"the view through the arch is separate from the walking route");
       Need(day.bounds.min.z>=north.bounds.max.z&&day.bounds.min.y<=north.bounds.max.y&&day.bounds.max.y>8f,"new far board sits clear of every wing and uses the wall as a visual bearing");
       var baseG=new G();
       baseG.Box(V(45.875f,5.493f,35.636f),V(57.305f,5.697f,37.180f),5,4,2);
       Place("P3K gallery footing bears on the real wall below and does not bridge a playable gap",upper,baseG.Save("deep gallery foot on original rim"),mats,Vector3.zero);
       Physics.SyncTransforms();
       Need(c.SequenceEqual(rs.SelectMany(a=>a.GetComponentsInChildren<Collider>(true)).Select(CS)),"original physical route or occupancy changed");
       Need(ls.SequenceEqual(rs.SelectMany(a=>a.GetComponentsInChildren<Light>(true)).Select(LS)),"original lighting changed");
       Need(seal.SequenceEqual(anchors.Select(a=>(a.enabled,a.bounds,a.sharedMaterial,a.GetComponent<MeshFilter>().sharedMesh))),"an original Q01 or roof witness changed");
       EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"save");
       PlayerSettings.bundleVersion="0.61.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(q,"p3k-seal.txt"),$"{c.Length} original colliders, {ls.Length} old lights and {seal.Length} bridge/paper/roof anchors unchanged. {samples} real collider samples over {slabNames.Length} surveyed flat slabs; no new collision bodies. Q01 wood crosses as before. A true 1:50 identical wall cut in the original studio jig, the Q02 full-scale wall and a separate stationary gallery behind the moving roof.\n");
       EditorApplication.Exit(0);
     }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3k-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(90);}
  }
}
