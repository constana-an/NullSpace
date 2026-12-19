using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCutPaperThreshold
{
 const string D="Assets/ModelCityP0/Hero/P3I ";
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Color H(string x){ColorUtility.TryParseHtmlString("#"+x,out var c);return c;}
 static void Need(bool b,string w){if(!b)throw new Exception(w);}
 static string Phys(Collider x)=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.name}|{x.GetType().Name}|{x.enabled}|{x.isTrigger}|{x.gameObject.activeInHierarchy}|{x.gameObject.layer}|{x.bounds.min:F5}|{x.bounds.max:F5}|{x.transform.rotation:F6}");
 static string LightSeal(Light l)=>FormattableString.Invariant($"{l.name}|{l.intensity:F5}|{l.range:F4}|{l.spotAngle:F3}|{l.color}|{l.transform.position:F4}|{l.transform.rotation:F6}|{l.shadows}|{l.enabled}|{l.cullingMask}");
 static Transform G(string n,Transform p,Vector3 pos)
 {
    var t=new GameObject(n).transform;t.SetParent(p,true);t.position=pos;t.gameObject.layer=p.gameObject.layer;return t;
 }
 static Renderer R(string n,Transform p,Mesh mesh,Material[] mats)
 {
    var t=G(n,p,Vector3.zero);
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
    r.shadowCastingMode=ShadowCastingMode.TwoSided;r.receiveShadows=true;return r;
 }
 static Texture2D Grain(string n,bool ends)
 {
    var t=new Texture2D(704,384,TextureFormat.RGB24,true,false){name=n,filterMode=FilterMode.Trilinear,anisoLevel=8};
    var px=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
       float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
       float f=Mathf.PerlinNoise(u*7.2f,v*8.1f);float a=ends?Mathf.PerlinNoise(u*12f+f*.14f,v*96.18f):Mathf.PerlinNoise(u*81f,v*11f+f*.8f);
       float x=.70f+.10f*f+.14f*a+.063f*Mathf.PerlinNoise(u*152.7f,v*141.2f);
       if(ends)x-=.045f*Mathf.Pow(Mathf.Sin(v*133+f*.8f)*.5f+.5f,9);
       px[j*t.width+i]=new Color(x,x,x);
    }
    t.SetPixels(px);t.Apply(true);AssetDatabase.CreateAsset(t,D+n+".asset");return t;
 }
 static Material M(string n,string col,float em,float gloss,Texture2D t=null)
 {
    var m=new Material(Shader.Find("Standard")){name=n,color=H(col),mainTexture=t};m.SetFloat("_Glossiness",gloss);
    if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(col)*em);if(t)m.SetTexture("_EmissionMap",t);}
    AssetDatabase.CreateAsset(m,D+n+".mat");return m;
 }
 class Geo
 {
    readonly List<Vector3> v=new();readonly List<Vector2> u=new();readonly List<int>[] trg;
    public Geo(int n){trg=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,bool rev=false,Vector2[] tex=null)
    {
       int i=v.Count;v.AddRange(new[]{a,b,c,d});u.AddRange(tex??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
       trg[m].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});if(!rev)Q(d,c,b,a,m,true,tex?.Reverse().ToArray());
    }
    public Mesh Save(string id)
    {
       var a=new Mesh{name=id};a.SetVertices(v);a.SetUVs(0,u);a.subMeshCount=trg.Length;
       for(int i=0;i<trg.Length;i++)a.SetTriangles(trg[i],i);
       a.RecalculateNormals();a.RecalculateBounds();AssetDatabase.CreateAsset(a,D+id+".asset");return a;
    }
 }
 const float West=8.97f,East=16.25f,North=17.625f;
 // Soft diagonal cut is a paper seam. The brick-sized pockets reveal the depth of the actual sheet stack.
 static float Tear(float x)=>1.03f+.039f*(x-West)+.028f*Mathf.Sin(x*4.1f)+.014f*Mathf.Sin(x*11f);
 static float Face(float x,float y)
 {
    return 17.587f+.0071f*Mathf.Sin(x*5.7f+y*1.2f)-.018f*Mathf.Clamp01((x-14.3f)/2.1f);
 }
 static Mesh Wall()
 {
    var g=new Geo(7);
    const float ytop=2.80f,y0=.022f;
    var cut=new[]{(ax:11.54f,bx:12.93f,lo:1.410f,hi:2.245f),(ax:13.45f,bx:14.59f,lo:1.487f,hi:2.176f),(ax:15.11f,bx:15.88f,lo:1.532f,hi:2.265f)};
    float Low(int i,float x)=>cut[i].lo+Mathf.Lerp(-.035f,.041f,Mathf.InverseLerp(cut[i].ax,cut[i].bx,x));
    float High(int i,float x)=>cut[i].hi+Mathf.Lerp(-.027f,.065f,Mathf.InverseLerp(cut[i].ax,cut[i].bx,x));
    var bx=Enumerable.Range(0,84).Select(i=>Mathf.Lerp(West,East,i/83f)).Concat(cut.SelectMany(w=>new[]{w.ax,w.bx})).Distinct().OrderBy(x=>x).ToArray();
    Vector3 A(float x,float y,float depth=0)=>V(x,y,Face(x,y)+depth);
    Vector2 U(float x,float y)=>new((x-West)*.38f,y*.87f);
    void Strip(float x0,float x1,float ba,float bb,float ta,float tb,int mat)
    {
       if(ta<=ba||tb<=bb)return;
       g.Q(A(x0,ba),A(x1,bb),A(x1,tb),A(x0,ta),mat,false,new[]{U(x0,ba),U(x1,bb),U(x1,tb),U(x0,ta)});
    }
    for(int i=0;i<bx.Length-1;i++)
    {
       float x0=bx[i],x1=bx[i+1],mid=(x0+x1)*.5f,ta=Tear(x0),tb=Tear(x1);
       Strip(x0,x1,y0,y0,.112f,.112f,6);
       Strip(x0,x1,.112f,.112f,.149f,.149f,3);
       Strip(x0,x1,.149f,.149f,ta-.077f,tb-.077f,0);
       Strip(x0,x1,ta-.077f,tb-.077f,ta-.047f,tb-.047f,2);
       Strip(x0,x1,ta-.047f,tb-.047f,ta-.027f,tb-.027f,3);
       Strip(x0,x1,ta-.027f,tb-.027f,ta+.014f,tb+.014f,2);
       Strip(x0,x1,ta+.014f,tb+.014f,ta+.058f,tb+.058f,4);
       Strip(x0,x1,ta+.058f,tb+.058f,ta+.090f,tb+.090f,3);
       int a=Array.FindIndex(cut,w=>mid>w.ax&&mid<w.bx);
       float tl=2.673f-.035f*Mathf.Sin(x0*.8f),tr=2.673f-.035f*Mathf.Sin(x1*.8f);
       if(a>=0){Strip(x0,x1,ta+.09f,tb+.09f,Low(a,x0),Low(a,x1),1);Strip(x0,x1,High(a,x0),High(a,x1),tl,tr,1);}
       else Strip(x0,x1,ta+.09f,tb+.09f,tl,tr,1);
       Strip(x0,x1,tl,tr,tl+.042f,tr+.042f,4);Strip(x0,x1,tl+.042f,tr+.042f,ytop,ytop,3);
    }
    for(int i=0;i<cut.Length;i++)
    {
       var w=cut[i];
       // Back must be in front of the actual unchanged matte west-street block at z=17.650.
       // Otherwise the light grey body shows through and the recessed paper looks like a white lit window.
       float z=17.636f,b=.039f;
       var a=A(w.ax,Low(i,w.ax));var c=A(w.bx,Low(i,w.bx));var e=A(w.bx,High(i,w.bx));var f=A(w.ax,High(i,w.ax));
       var a2=V(w.ax+b,Low(i,w.ax)+b,z);var c2=V(w.bx-b,Low(i,w.bx)+b,z);
       var e2=V(w.bx-b,High(i,w.bx)-b,z);var f2=V(w.ax+b,High(i,w.ax)-b,z);
       g.Q(a,c,c2,a2,2);g.Q(c,e,e2,c2,6);g.Q(e,f,f2,e2,3);g.Q(f,a,a2,f2,4);
       g.Q(a2,c2,e2,f2,5);
       Vector3 Cut(float t,float q)=>Vector3.Lerp(Vector3.Lerp(a2,f2,t),Vector3.Lerp(c2,e2,t+.032f),q)+V(0,0,-.0041f);
       g.Q(Cut(.047f,0),Cut(.055f,1),Cut(.104f,1),Cut(.098f,0),6);
       g.Q(Cut(.101f,0),Cut(.104f,1),Cut(.120f,1),Cut(.115f,0),4);
       g.Q(Cut(.810f,0),Cut(.836f,1),Cut(.861f,1),Cut(.827f,0),3);
       // Real paper lamination bends into the pocket on one side, with two different exposed plies.
       Vector3 S(Vector3 p,Vector3 q,float w0,float lift)=>Vector3.Lerp(p,q,w0)+V(lift,0,-.0019f);
       g.Q(S(a,a2,.42f,0),S(f,f2,.42f,0),S(f,f2,.57f,0),S(a,a2,.57f,0),2);
       g.Q(S(a,a2,.68f,0),S(f,f2,.68f,0),S(f,f2,.82f,0),S(a,a2,.82f,0),3);
       g.Q(S(a,a2,.31f,0),S(c,c2,.31f,0),S(c,c2,.39f,0),S(a,a2,.39f,0),4);
    }
    // Exterior and end faces preserve the original silhouette from the other side of the retained wall.
    g.Q(V(West,y0,17.915f),V(East,y0,17.915f),V(East,ytop,17.915f),V(West,ytop,17.915f),0);
    foreach(float x in new[]{West,East})
      g.Q(A(x,y0),V(x,y0,17.915f),V(x,ytop,17.915f),A(x,ytop),0);
    g.Q(A(West,ytop),A(East,ytop),V(East,ytop,17.915f),V(West,ytop,17.915f),4);
    return g.Save("closed north passage wall with handcut plies and three shallow blind paper cells");
 }
 static Mesh UnderRoof()
 {
    var g=new Geo(6);
    // The existing collision roof body is already in place. This is just a skin folded immediately under it.
    Vector3 A(float x,float z,float dip=0)
    {
       float y=2.805f-.031f*Mathf.PerlinNoise(x*.42f,z*1.7f)-dip;
       return V(x,y,z);
    }
    float[] ridge={11.01f,12.82f,14.38f,15.69f,16.67f};
    var xx=Enumerable.Range(0,42).Select(i=>Mathf.Lerp(10.36f,17.08f,i/41f)).ToArray();
    var zz=Enumerable.Range(0,34).Select(i=>Mathf.Lerp(12.105f,17.895f,i/33f)).ToArray();
    for(int i=0;i<xx.Length-1;i++)for(int j=0;j<zz.Length-1;j++)
    {
       float x=xx[i],q=xx[i+1],z=zz[j],w=zz[j+1];
       g.Q(A(x,z),A(q,z),A(q,w),A(x,w),j%10<2?1:0,false,
         new[]{new Vector2(x*.27f,z*.54f),new Vector2(q*.27f,z*.54f),new Vector2(q*.27f,w*.54f),new Vector2(x*.27f,w*.54f)});
    }
    foreach(int j in Enumerable.Range(0,ridge.Length))
    {
       float x=ridge[j],tilt=j==1?.52f:j==3?-.37f:.13f;
       float dz=5.51f;
       Vector3 L(float z,float w,float dip)=>A(x+w+tilt*((z-12.29f)/dz),z,dip);
       for(int i=0;i<12;i++){
          float a=12.29f+i*dz/12f,b=12.29f+(i+1)*dz/12f;
          g.Q(L(a,-.073f,.013f),L(b,-.073f,.013f),L(b,-.059f,.133f),L(a,-.059f,.133f),2);
          g.Q(L(a,-.059f,.133f),L(b,-.059f,.133f),L(b,.051f,.147f),L(a,.051f,.147f),3);
          g.Q(L(a,.051f,.147f),L(b,.051f,.147f),L(b,.091f,.013f),L(a,.091f,.013f),4);
       }
    }
    // The shoulder lip is intentionally dark and low enough to keep the 50x clue hidden until walking through.
    float[] ys={2.465f,2.52f,2.617f,2.648f,2.742f,2.82f,3.24f};
    for(int h=0;h<ys.Length-1;h++)for(int j=0;j<20;j++)
    {
       float z=Mathf.Lerp(12.105f,17.935f,j/20f),w=Mathf.Lerp(12.105f,17.935f,(j+1)/20f);
       float x=16.957f-.015f*Mathf.Sin(z*1.1f);
       g.Q(V(x,ys[h],z),V(x,ys[h],w),V(x,ys[h+1],w),V(x,ys[h+1],z),h%3==1?4:h%3==0?2:5);
       g.Q(V(17.215f,ys[h],z),V(17.215f,ys[h+1],z),V(17.215f,ys[h+1],w),V(17.215f,ys[h],w),h==5?5:h%3==1?4:h%3==0?2:3);
       if(h==0)g.Q(V(x,ys[h],z),V(17.215f,ys[h],z),V(17.215f,ys[h],w),V(x,ys[h],w),2);
    }
    return g.Save("wood fibres beneath the unchanged roof with a thick folded end grain lintel");
 }
 static Mesh ExitCut(Bounds old)
 {
    var g=new Geo(7);
    float za=old.min.z,zb=old.max.z;
    float[] bands={0,.082f,.202f,.246f,.94f,1.08f,1.113f,1.16f,1.216f,2.25f,2.537f,2.70f,2.787f,2.95f};
    int[] mats={5,6,2,0,0,4,3,2,1,1,6,4,0};
    Vector3 A(float u,float h,int i){
       float y=h+(i>3&&i<13?.051f*Mathf.Sin(.86f+u*2.5f)*(i%3==0?2.8f:1):0);
       return V(old.min.x-.031f-.019f*Mathf.Sin(u*2.6f+h*.91f),y,Mathf.Lerp(za,zb,u));
    }
    for(int i=0;i<bands.Length-1;i++)for(int j=0;j<12;j++)
      g.Q(A(j/12f,bands[i],i),A((j+1)/12f,bands[i],i),A((j+1)/12f,bands[i+1],i+1),A(j/12f,bands[i+1],i+1),mats[i]);
    foreach(float u in new[]{0f,1f})g.Q(A(u,0,0),V(old.min.x,0,Mathf.Lerp(za,zb,u)),V(old.min.x,2.95f,Mathf.Lerp(za,zb,u)),A(u,2.95f,13),6);
    return g.Save("raw west end on the actual retained street wall");
 }
 static Light Spot(string n,Transform h,Vector3 pos,Vector3 target,string col,float power,float range,float cone)
 {
    var t=G(n,h,pos);t.rotation=Quaternion.LookRotation(target-pos);
    var a=t.gameObject.AddComponent<Light>();a.type=LightType.Spot;a.cullingMask=1<<9;
    a.shadows=LightShadows.None;a.color=H(col);a.intensity=power;a.range=range;a.spotAngle=cone;a.innerSpotAngle=cone*.48f;
    a.renderMode=LightRenderMode.ForcePixel;return a;
 }
 public static void Prepare()
 {
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
       var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
       var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
       var old=p.city.GetComponentsInChildren<MeshRenderer>(true);
       var shell=old.Single(r=>r.name=="Floor to ceiling thick shoulder return 17.77");
       var roof=old.Single(r=>r.name=="Overhead cut into the miniature model");
       var streetEnd=old.Single(r=>r.name=="SM_MC_L1_StreetMass03");
       Need(streetEnd.GetComponent<MeshCollider>(),"exit end veneer follows a real wall, not a new obstacle");
       var end=old.Single(r=>r.name=="East facing cavity fascia not a door");
       var discarded=old.Where(r=>r.name.StartsWith("Underside layered plywood beam ")||r.name.StartsWith("Brass scale edge rivet ")||
          r.name=="Pale paper cut at the bottom 17.77"||
          (r.transform.parent?.name=="HERO 01 / route-facing model sections"&&r.name.Contains("14.1",StringComparison.Ordinal)&&r.bounds.max.y<=3.32f)).ToArray();
       Need(shell.GetComponent<BoxCollider>()&&roof.GetComponent<BoxCollider>()&&!end.GetComponent<Collider>()&&discarded.Length>=18&&discarded.All(r=>!r.GetComponent<Collider>()),"preserve both original actual solid surfaces and only the surveyed blue trim, dark wall and beam renderers");
       var guards=p.city.Cast<Transform>().Where(t=>t.name.StartsWith("P3B / one drawn street")||t.name.StartsWith("P3D / one model plate")||t.name.StartsWith("P3E / paper court")||
          t.name.StartsWith("P3F / real daylight")||t.name.StartsWith("P3G / east window")||t.name.StartsWith("P3H / the same folding square")).ToArray();
       Need(guards.Length==6,"latest independent predecessor is required");
       var preserve=old.Where(r=>guards.Any(t=>r.transform.IsChildOf(t))||r.name.Contains("Q04_Pencil_")||r.name.Contains("Q01_WoodBridge")||
          r.name.StartsWith("L1 G01")||r.name.StartsWith("The same lamp now fills the sky")||r.name.StartsWith("Continuous blind route chalk inlay")).ToArray();
       var refs=preserve.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
       var oldLights=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Light>(true)).ToArray();
       var lseal=oldLights.Select(LightSeal).ToArray();
       Physics.SyncTransforms();
       var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys).ToArray();
       var root=G("P3I / the first low passage is a true cut through the paper model",p.city,Vector3.zero);
       var fibre=Grain("old rubbed card fibres in a dark cross-section",false);var ply=Grain("short lines show pressed wood fibres across their end",true);
       var boards=M("old paper sides before the real scale reveal","56625d",.092f,.16f,fibre);
       var paint=M("muted indigo-green face held in the shade","52676a",.103f,.15f,fibre);
       var raw=M("end grain cut across the old laminated paper","b99670",.11f,.20f,ply);
       var seam=M("thin smoke grey seam between the card layers","3e423e",.075f,.16f);
       var tear=M("pale fibrous uncoated edge where the stock is cut","a38b70",.12f,.16f,ply);
       var cell=M("real deep blind back of the cutaway on the same wall","323d3e",.081f,.15f,fibre);
       var worn=M("lower quiet walnut where the cardboard is cut up","766652",.100f,.22f,ply);
       var lid=M("cool brown underside before leaving the shade","514d44",.09f,.13f,fibre);
       var lid2=M("streak of handmade paper visible along the inside roof","625d51",.09f,.14f,fibre);
       shell.enabled=false;end.enabled=false;
       foreach(var r in discarded)r.enabled=false;
       R("The two dark root plies and three shaped blind cuts on the original actual wall",root,Wall(),new[]{boards,paint,raw,seam,tear,cell,worn});
       var u=R("Creased thinner underside and layered front of the existing low canopy",root,UnderRoof(),new[]{lid,lid2,seam,worn,raw,paint});
       R("A cut end instead of the old flat white block beyond the opening",root,ExitCut(streetEnd.bounds),new[]{boards,paint,raw,seam,tear,cell,worn});
       Need(u.bounds.min.y>=2.46f&&u.bounds.max.x<17.30f,"new canopy graphics must respect the existing head height and not change the reveal threshold");
       Spot("Warm light spilling backward from the original open low end of the section",root,V(17.51f,2.529f,15.96f),V(15.71f,1.881f,17.59f),"ffe0b4",1.68f,4.65f,57f);
       Spot("Still cool bounce on the layered paper just before the exit",root,V(11.65f,2.38f,15.03f),V(13.62f,1.54f,17.56f),"cddde4",.43f,4.1f,68f);
       Need(lseal.SequenceEqual(oldLights.Select(LightSeal)),"the previous scene lights retain their original angle and output");
       Need(refs.SequenceEqual(preserve.Select(r=>(r.enabled,r.bounds,r.sharedMaterial,r.GetComponent<MeshFilter>().sharedMesh))),"altered original ruler, lamp, paper route or red doors");
       Physics.SyncTransforms();
       Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Phys))&&!root.GetComponentsInChildren<Collider>(true).Any(),"original collision must be untouched");
       EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"failed to save independent scene");
       PlayerSettings.bundleVersion="0.59.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(qa,"p3i-seal.txt"),$"{before.Length} original collisions, {refs.Length} protected ruler/gate/lamp/Q01 bridge and recent canyon renditions, and all {oldLights.Length} pre-existing lights unchanged. Replaced only one actual closed wall's renderer, one fascia and {discarded.Length} decoration renderers. The new mesh has three measured shallow blind die-cut pockets, closed back and hand-cut plies, plus a thin skin on the existing collidable neighboring wall end; the exact old solid wall collider remains. Two small bounded bounce lights restricted to the descent through the existing opening, no spot follows the camera.\n");
       EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3i-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
 }
}
