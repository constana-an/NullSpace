using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityThresholdFoldingSquare
{
 const string D="Assets/ModelCityP0/Hero/P3H ";
 static Vector3 V(float a,float b,float c)=>new(a,b,c);
 static Color H(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
 static void Need(bool yes,string why){if(!yes)throw new Exception(why);}
 static string Phys(Collider x)=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.name}|{x.GetType().Name}|{x.enabled}|{x.isTrigger}|{x.gameObject.activeInHierarchy}|{x.gameObject.layer}|{x.bounds.min:F5}|{x.bounds.max:F5}|{x.transform.rotation:F6}");
 static string LightSeal(Light l)=>FormattableString.Invariant($"{l.name}|{l.intensity:F5}|{l.range:F4}|{l.spotAngle:F3}|{l.color}|{l.transform.position:F4}|{l.transform.rotation:F6}|{l.shadows}|{l.enabled}|{l.cullingMask}");
 static Transform G(string n,Transform p,Vector3 at)
 {
    var t=new GameObject(n).transform;t.SetParent(p,true);t.position=at;t.gameObject.layer=p.gameObject.layer;return t;
 }
 static Mesh cube;
 static Renderer R(string name,Transform h,Mesh mesh,Vector3 at,Vector3 size,Material[] mat,bool shadow=true)
 {
    var t=G(name,h,at);t.localScale=size;
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();
    r.sharedMaterials=mat;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
 }
 static Transform B(string name,Transform h,Vector3 at,Vector3 d,Material m,bool shadow=true)=>R(name,h,cube,at,d,new[]{m},shadow).transform;
 static void Brace(string name,Transform h,Vector3 a,Vector3 b,float width,Material m)
 {
    var u=b-a;var x=B(name,h,(a+b)*.5f,V(width,u.magnitude,width),m);
    x.rotation=Quaternion.FromToRotation(Vector3.up,u.normalized);
 }
 static Texture2D Grain()
 {
    var t=new Texture2D(512,320,TextureFormat.RGB24,true,false){name="Open grained boxwood, no stencilled letters",filterMode=FilterMode.Trilinear,anisoLevel=6};
    var p=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
      float a=Mathf.PerlinNoise(u*4.2f,v*58.9f+Mathf.PerlinNoise(u*6.2f,v*3.6f)*.55f);
      float x=.68f+.14f*Mathf.PerlinNoise(u*9.2f,v*5.1f)+.14f*a+.078f*Mathf.PerlinNoise(u*149f,v*121.7f);
      p[j*t.width+i]=new Color(x,x,x);
    }
    t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,D+"paint flakes on the same wooden grain at both sizes.asset");return t;
 }
 static Material M(string n,string color,float em,float gloss,Texture2D tex=null)
 {
    var m=new Material(Shader.Find("Standard")){name=n,color=H(color),mainTexture=tex};m.SetFloat("_Glossiness",gloss);
    if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(color)*em);if(tex)m.SetTexture("_EmissionMap",tex);}
    AssetDatabase.CreateAsset(m,D+n+".mat");return m;
 }
 class Geo
 {
    readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
    public Geo(int mat){ix=Enumerable.Range(0,mat).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,bool back=false,Vector2[] tex=null)
    {
       int j=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(tex??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
       ix[k].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});if(!back)Q(d,c,b,a,k,true,tex?.Reverse().ToArray());
    }
    public void T(Vector3 a,Vector3 b,Vector3 c,int k,bool back=false)
    {
       int j=v.Count;v.AddRange(new[]{a,b,c});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up});
       ix[k].AddRange(new[]{j,j+1,j+2});if(!back)T(c,b,a,k,true);
    }
    public Mesh Save(string n)
    {
       var a=new Mesh{name=n};a.SetVertices(v);a.SetUVs(0,uv);a.subMeshCount=ix.Length;
       for(int j=0;j<ix.Length;j++)a.SetTriangles(ix[j],j);
       a.RecalculateBounds();a.RecalculateNormals();AssetDatabase.CreateAsset(a,D+n+".asset");return a;
    }
 }
 static Mesh Square()
 {
    var g=new Geo(7);
    void Arm(bool raised,float length,float width,float yaw,float y)
    {
       float angle=yaw*Mathf.Deg2Rad;var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));var across=new Vector2(-dir.y,dir.x);
       Vector3 A(float u,float w,float h){var p=u*dir+w*across;return V(p.x,y+h,p.y);}
       float s=width*.5f,edge=.0037f;
       var profile=new[]{new Vector2(-.022f,-s+edge),new Vector2(-.014f,-s),new Vector2(length-.026f,-s),new Vector2(length,-s+.015f),new Vector2(length,s-edge),new Vector2(length-edge,s),new Vector2(-.016f,s),new Vector2(-.022f,s-edge)};
       float[] slice={0,.0026f,.0173f,.0202f};
       var mid=A(length*.42f,0,.0202f);
       for(int i=0;i<profile.Length;i++)
       {
          var a=profile[i];var b=profile[(i+1)%profile.Length];
          g.T(mid,A(a.x,a.y,.0202f),A(b.x,b.y,.0202f),raised?1:0);
          for(int j=0;j<slice.Length-1;j++)
             g.Q(A(a.x,a.y,slice[j]),A(b.x,b.y,slice[j]),A(b.x,b.y,slice[j+1]),A(a.x,a.y,slice[j+1]),j==1&&i<profile.Length-2?raised?1:0:2);
          g.T(A(length*.42f,0,0),A(a.x,a.y,0),A(b.x,b.y,0),2);
       }
       float aa=raised?.042f:.038f,ab=length-.041f;
       g.Q(A(aa,-.008f,.02044f),A(ab,-.008f,.02044f),A(ab,.0041f,.02044f),A(aa,.0041f,.02044f),3);
       for(int j=0;j<(raised?6:9);j++)
       {
          float x=aa+.0148f+j*.0204f,w=j%3==0?.016f:.0114f;
          g.Q(A(x,-.0085f,.02058f),A(x+.00174f,-.0085f,.02058f),A(x+.00174f,-.0085f+w,.02058f),A(x,-.0085f+w,.02058f),4);
       }
       // The same recognizable missing end corner and after-use stain appear at both scales.
       var chip=new[]{A(length-.026f,-s,.02057f),A(length-.007f,-s+.010f,.02057f),A(length-.014f,-s+.014f,.02057f),A(length-.031f,-s+.004f,.02057f)};
       g.Q(chip[0],chip[1],chip[2],chip[3],2);
       if(!raised)
       {
          g.Q(A(length-.083f,-s+.001f,.02053f),A(length-.060f,-s+.001f,.02053f),A(length-.053f,s-.001f,.02053f),A(length-.079f,s-.001f,.02053f),6);
          g.Q(A(length-.079f,s-.001f,.02053f),A(length-.053f,s-.001f,.02053f),A(length-.054f,s,.0108f),A(length-.078f,s,.0108f),6);
       }
    }
    Arm(false,.271f,.0458f,-4f,0);
    Arm(true,.220f,.0376f,54f,.0203f);
    const int k=42;
    Vector3 P(float x,float y,float a)=>V(x*Mathf.Cos(a),y,x*Mathf.Sin(a));
    for(int i=0;i<k;i++)
    {
       float a=i*Mathf.PI*2/k,b=(i+1)*Mathf.PI*2/k;
       g.Q(P(.0235f,.0342f,a),P(.0235f,.0342f,b),P(.0228f,.0424f,b),P(.0228f,.0424f,a),5);
       g.Q(P(.0228f,.0424f,a),P(.0228f,.0424f,b),P(.0166f,.0435f,b),P(.0166f,.0435f,a),5);
       g.T(V(0,.044f,0),P(.0166f,.0435f,a),P(.0166f,.0435f,b),5);
    }
    g.Q(V(-.0017f,.0448f,-.0104f),V(.0015f,.0448f,-.0104f),V(.0015f,.0448f,.0104f),V(-.0017f,.0448f,.0104f),4);
    var finished=g.Save("one same asymmetric folding square held at two actual scales");
    finished.vertices=finished.vertices.Select(point=>new Vector3(point.x,point.y*.66f,point.z)).ToArray();
    finished.RecalculateBounds();finished.RecalculateNormals();EditorUtility.SetDirty(finished);
    return finished;
 }
 static Mesh Sheet(float size)
 {
    var g=new Geo(3);
    Vector3 A(float a,float b,float h)=>V(a,h+.006f*Mathf.Pow(Mathf.Clamp01((a+.062f)/.235f),4)*Mathf.Clamp01((b+.079f)/.102f),b);
    g.Q(A(-.102f,-.083f,.000f),A(-.102f,.084f,.000f),A(.181f,.079f,.000f),A(.177f,-.084f,.000f),0);
    void Line(float x,float z,float xx,float zz,float w,int k)
    {
       var d=new Vector2(zz-z,x-xx).normalized*w*.5f;
       g.Q(A(x+d.x,z+d.y,.0011f),A(x-d.x,z-d.y,.0011f),A(xx-d.x,zz-d.y,.0011f),A(xx+d.x,zz+d.y,.0011f),k);
    }
    Line(-.081f,-.057f,.148f,-.057f,.002f,1);Line(-.080f,.067f,.145f,.063f,.0015f,1);
    for(int i=0;i<5;i++)Line(-.069f+.041f*i,-.051f,-.068f+.041f*i,.058f,.0012f,1);
    Line(-.071f,-.020f,.144f,-.020f,.0028f,2);
    Line(.043f,-.049f,.043f,.065f,.0022f,2);
    return g.Save("stage markings underneath the hand folding square, not a route hint");
 }
 static bool LegacyRule(Renderer r)=>r.transform.parent&&
    (r.transform.parent.name.StartsWith("Scale witness / deep blue 43cm twin folding rule")||
     r.transform.parent.name.StartsWith("Scale witness / true 50x twin folding rule"));
 public static void Prepare()
 {
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
       var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
       var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
       var original=p.studio.GetComponentsInChildren<MeshRenderer>(true).Concat(p.city.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
       var rig=p.city.Cast<Transform>().Where(t=>t.name.StartsWith("P3B / one drawn street")||t.name.StartsWith("P3D / one model plate")||t.name.StartsWith("P3E / paper court")||
          t.name.StartsWith("P3F / real daylight")||t.name.StartsWith("P3G / east window")).ToArray();
       Need(rig.Length==5,"requires the latest finished canyon and exterior");
       var guard=original.Where(r=>rig.Any(t=>r.transform.IsChildOf(t))||r.name.Contains("Q04_Pencil_")||r.name.StartsWith("The same lamp now fills the sky")||
            r.name.StartsWith("Same spun brass lamp at workshop scale")||r.name.StartsWith("L0 G01")||r.name.StartsWith("L1 G01")||
            r.name=="The actual reachable edge of the solid working table"||r.name=="Overhead cut into the miniature model").ToArray();
       var sig=guard.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
       var light=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Light>(true)).ToArray();var seal=light.Select(LightSeal).ToArray();
       var olds=original.Where(LegacyRule).ToArray();
       Need(olds.Length==24&&olds.All(o=>!o.GetComponent<Collider>()),"prior detached ruler pair has exact original decorative scope");
       var sample=original.Single(r=>r.name=="A single rough layout cut by the small model");
       var bench=original.Single(r=>r.name=="The actual reachable edge of the solid working table");
       var deck=original.Single(r=>r.name=="West city support as before");
       Need(bench.GetComponent<Collider>()&&deck.bounds.max.y<-.9f,"uses the existing solid studio table and actual model base");
       Physics.SyncTransforms();var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys).ToArray();
       var small=G("P3H / folding square on the original small red-door workbench",p.studio,Vector3.zero);
       var large=G("P3H / the same folding square emerges outside the low passage",p.city,Vector3.zero);
       var tmp=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=tmp.GetComponent<MeshFilter>().sharedMesh;UnityEngine.Object.DestroyImmediate(tmp);
       var fibre=Grain();
       var green=M("dark thrifted sea-green boxwood lacquer","5f816c",.12f,.19f,fibre);
       var green2=M("a lighter second wing on the same square","6c9b80",.10f,.21f,fibre);
       var wood=M("end grain where cut across the rounded tool edge","aa8961",.112f,.17f,fibre);
       var bone=M("cream measurement stripe on both wings","ebd6a9",.13f,.19f,fibre);
       var ink=M("blackened engraved scratches and practical slot","4e5752",.095f,.22f);
       var brass=M("brass worn flat by use","ba9565",.16f,.31f,fibre);
       var tape=M("old thin rust-red witness tape only at the chipped tip","975c49",.12f,.20f);
       var pad=M("unpainted oiled rest on the much larger bench","95826d",.09f,.17f,fibre);
       var dark=M("deep soft cork where two materials contact the same tool","504942",.10f,.14f,fibre);
       var paper=M("working square lies against reused rough paper","cab58e",.11f,.16f,fibre);
       var shared=Square();var all=new[]{green,green2,wood,bone,ink,brass,tape};
       foreach(var r in olds)r.enabled=false;
       var offcut=original.Single(r=>r.name=="Offcut stays flat on paper, not another prompt");
       Need(!offcut.GetComponent<Collider>(),"only an old paper offcut may be hidden to make the same ruler readable");
       offcut.enabled=false;
       var card=R("Cut-away pen marks live on the actual workbench paper",small,Sheet(1f),
          V(-37.280f,sample.bounds.max.y+.001f,-2.189f),Vector3.one,new[]{paper,ink,wood},false);
       card.transform.rotation=Quaternion.Euler(0,-3.7f,0);
       var m=R("P3H actual hand-size folding square",small,shared,V(-37.313f,sample.bounds.max.y+.0036f,-2.221f),Vector3.one,all);
       m.transform.rotation=Quaternion.Euler(0,-8.80f,0);
       var w=R("P3H true fiftyfold folding square",large,shared,V(20.52f,.70f,24.75f),Vector3.one*50f,all);
       w.transform.rotation=Quaternion.Euler(-24f,-3.8f,-5f);
       Need(Mathf.Abs(w.transform.lossyScale.x/m.transform.lossyScale.x-50f)<.0009f&&m.GetComponent<MeshFilter>().sharedMesh==w.GetComponent<MeshFilter>().sharedMesh&&
           m.sharedMaterials.SequenceEqual(w.sharedMaterials),"exact same hand-built tool mesh and materials at each scale");
       bool OnSmall(Vector3 v)=>v.x>bench.bounds.min.x&&v.x<bench.bounds.max.x&&v.z>bench.bounds.min.z&&v.z<bench.bounds.max.z;
       Need(OnSmall(m.bounds.center)&&OnSmall(m.bounds.min)&&OnSmall(m.bounds.max),"whole tool must be on the existing studio desk");
       // Only off the original street: two resting faces under the tilted, real tool touch the true model support.
       var near=w.transform.TransformPoint(V(.004f,-.004f,-.005f));
       var far=w.transform.TransformPoint(V(.133f,.0120f,.164f));
       float baseY=deck.bounds.max.y;
       foreach(var a in new[]{near,far})
       {
          Need(a.z>22.18f&&a.x>deck.bounds.min.x&&a.x<deck.bounds.max.x+.06f,"tool chock MUST be on the real off-route display support");
          var y=a.y-baseY;
          B("Resting oak riser under the full-size square arm rests on the existing table",large,V(a.x,(a.y+baseY)*.5f,a.z),V(1.08f,y,1.36f),pad);
          B("Actual short cork face touches the underside of the oversized folding square",large,V(a.x,a.y+.093f,a.z),V(1.31f,.225f,1.56f),dark);
          Brace("One discreet slanted brace ties the scale witness back to its table",large,V(a.x-1.51f,baseY+.07f,a.z),V(a.x-.20f,a.y-.27f,a.z),.30f,dark);
          B("Lower actual riser shoes are under the model instead of bridging the road",large,V(a.x,baseY+.089f,a.z),V(1.92f,.18f,1.68f),wood);
       }
       Need(w.bounds.min.z>21.2f&&w.bounds.center.x>18.7f,FormattableString.Invariant($"scale witness should appear beside the original street, not mask route; {w.bounds.min:F3} -> {w.bounds.max:F3}"));
       Need(sig.SequenceEqual(guard.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh))),"changed original entrance, puzzle, lamp, or recent canyon art");
       Need(seal.SequenceEqual(light.Select(LightSeal)),"do not fake revelation with new or moved lights");
       Need(!small.GetComponentsInChildren<Collider>(true).Any()&&!large.GetComponentsInChildren<Collider>(true).Any(),"original walkthrough remains the only route");
       Physics.SyncTransforms();Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys)),"original collisions changed");
       EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"failed to save opening candidate");PlayerSettings.bundleVersion="0.58.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(qa,"p3h-seal.txt"),$"{before.Length} original collider signatures and {sig.Length} existing opening-door, same lamp and recent canyon render references unchanged; all {light.Length} lights unchanged. Exact authored mesh/material IDs in two instances with a world 50:1 scale. {olds.Length} decorative parts of the old separated ruler and one unrelated non-solid paper offcut hidden only. The small folding square is on the original solid 1:1 desk; large rests are on the original off-route tabletop support. No art or pose alters the camera.\n");
       EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3h-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(88);}
 }
}
