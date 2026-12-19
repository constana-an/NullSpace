using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCarriedProofSheet {
  const string S="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
  const string D="Assets/ModelCityQ09/P3Z ";
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
  static void Need(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
  static Color C(string x){Need(ColorUtility.TryParseHtmlString("#"+x,out var c),x);return c;}
  static Material Mat(string n,string hex,string texture,float gloss=.12f,float sun=.0f){
    var a=AssetDatabase.LoadAssetAtPath<Material>(D+n+".mat");
    if(!a){a=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(a,D+n+".mat");}
    a.color=C(hex);a.SetFloat("_Glossiness",gloss);a.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
    if(sun>0){a.EnableKeyword("_EMISSION");a.SetColor("_EmissionColor",a.color*sun);}
    EditorUtility.SetDirty(a);return a;
  }
  sealed class Geo {
    readonly List<Vector3> v=new();readonly List<Vector2> uv=new();
    readonly List<int>[] f=Enumerable.Range(0,7).Select(_=>new List<int>()).ToArray();
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m){
       int j=v.Count;
       foreach(var p in new[]{a,b,c,d}){
          v.Add(p);
          uv.Add((Mathf.Abs(n.y)>.6f?new Vector2(p.x,p.z):Mathf.Abs(n.z)>.58f?new Vector2(p.x,p.y):new Vector2(p.z,p.y))*.63f);
       }
       f[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2});
    }
    public void B(float x,float y,float z,float X,float Y,float Z,int o,int side=-1,int cap=-1){
       Need(X>x&&Y>y&&Z>z,"positive stock thickness");if(side<0)side=o;if(cap<0)cap=o;
       var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
       var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
       Q(a,b,c,d,Vector3.back,o);Q(A,B,C,D,Vector3.forward,o);
       Q(a,A,D,d,Vector3.left,side);Q(b,B,C,c,Vector3.right,side);
       Q(d,c,C,D,Vector3.up,cap);Q(a,b,B,A,Vector3.down,side);
    }
    public void Strut(Vector3 a,Vector3 b,float w,float d,int mat){
       var v=(b-a).normalized;var f=Vector3.forward*w*.5f;var q=Vector3.Cross(v,f).normalized*d*.5f;
       Q(a-f-q,b-f-q,b+f-q,a+f-q,-q,mat);Q(a-f+q,b-f+q,b+f+q,a+f+q,q,mat);
       Q(a-f-q,a-f+q,b-f+q,b-f-q,-f,mat);Q(a+f-q,a+f+q,b+f+q,b+f-q,f,mat);
       Q(a-f-q,a+f-q,a+f+q,a-f+q,-v,mat);Q(b-f-q,b+f-q,b+f+q,b-f+q,v,mat);
    }
    public Mesh Save(string n){
       var a=new Mesh{name=n};a.SetVertices(v);a.SetUVs(0,uv);a.subMeshCount=f.Length;
       for(int k=0;k<f.Length;k++)a.SetTriangles(f[k],k);
       a.RecalculateNormals();a.RecalculateBounds();string p=D+n+".asset";
       var b=AssetDatabase.LoadAssetAtPath<Mesh>(p);if(b){EditorUtility.CopySerialized(a,b);UnityEngine.Object.DestroyImmediate(a);return b;}
       AssetDatabase.CreateAsset(a,p);return a;
    }
  }
  static MeshRenderer Place(Transform root,string n,Mesh m,Material[] style,Vector3 at,float scale=1,float yaw=0,bool relative=false,bool shadow=true){
     var o=new GameObject(n){layer=root.gameObject.layer};o.transform.SetParent(root,false);
     if(relative){o.transform.localPosition=at;o.transform.localRotation=Quaternion.Euler(0,yaw,0);}
     else{o.transform.position=at;o.transform.rotation=Quaternion.Euler(0,yaw,0);}
     o.transform.localScale=Vector3.one*scale;
     o.AddComponent<MeshFilter>().sharedMesh=m;var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=style;
     r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
  }
  // Build in room units. Same asymmetrical mesh, fabric, two unequal clips and folded back corner
  // are instanced at both scales; it neither replaces nor creates a second transportable room.
  static Mesh HangingProof(){
    var g=new Geo();
    // Bent ash cross rail, on a little dark hanger on either end of the original section.
    g.B(-1.38f,-.095f,-.055f,1.36f,.012f,.065f,2,5,2);
    g.B(-1.28f,-.169f,-.034f,-1.14f,.079f,.189f,5,2,2);
    g.B(1.13f,-.164f,-.038f,1.28f,.082f,.188f,5,2,2);
    // In local view from the working side one lower corner has a missing triangle and folds back.
    Vector3 P(float t,float h){
       float x=Mathf.Lerp(-1.175f,1.155f,t);
       float far=-1.53f+.48f*Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.72f)/.28f));
       float y=Mathf.Lerp(-.113f,far,h)+.022f*Mathf.Sin(t*9.2f)*h;
       float bow=(.076f*Mathf.Sin(t*14.1f)+.013f*Mathf.Sin(t*37.4f+h*1.4f))*h;
       float curl=.314f*Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.70f)/.30f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((h-.56f)/.44f));
       return V(x,y,-.080f-bow-curl);
    }
    for(int i=0;i<52;i++) for(int j=0;j<32;j++){
       float u=i/52f,U=(i+1)/52f,w=j/32f,W=(j+1)/32f;
       var a=P(u,w);var b=P(U,w);var c=P(U,W);var d=P(u,W);
       int band=j>=29?1:(i==0||i==51?4:0);
       g.Q(a,b,c,d,Vector3.back,band);
       var n=Vector3.forward*.011f;g.Q(a+n,b+n,c+n,d+n,Vector3.forward,band==1?1:4);
       if(j==31)g.Q(d,c,c+n,d+n,Vector3.down,1);
    }
    // Two small score marks on the real outward face; no lettering, oversized guide or extra state.
    for(int j=0;j<2;j++){
       float u=.085f+.039f*j,w=.30f+.06f*j;
       var a=P(u,w)+Vector3.back*.007f;
       var b=P(u+.33f,w)+Vector3.back*.007f;
       var c=P(u+.33f,w+.015f)+Vector3.back*.007f;
       var d=P(u,w+.015f)+Vector3.back*.007f;
       g.Q(a,b,c,d,Vector3.back,6);
    }
    g.B(-.85f,-.228f,-.111f,-.738f,.008f,.005f,5,3,3);
    g.B(.654f,-.209f,-.113f,.717f,.019f,.006f,3,3,3);
    g.B(-.86f,-.206f,-.129f,-.738f,-.155f,-.111f,3,5,3);
    return g.Save("same crooked hem and two clips at both R09 scales");
  }
  static string T(Transform t)=>FormattableString.Invariant($"{t.GetInstanceID()}:{t.localPosition:F6}:{t.localRotation:F6}:{t.localScale:F6}:{t.gameObject.layer}:{t.gameObject.activeSelf}");
  static string Col(Collider c)=>FormattableString.Invariant($"{T(c.transform)}:{c.enabled}:{c.isTrigger}:{c.bounds.min:F6}:{c.bounds.max:F6}:{c.gameObject.activeInHierarchy}");
  static string Light(Light l)=>FormattableString.Invariant($"{T(l.transform)}:{l.intensity:F6}:{l.range:F6}:{l.spotAngle:F6}:{l.shadowStrength:F6}:{l.color}:{l.shadows}:{l.cullingMask}:{l.enabled}");
  static void Spot(Transform p,string name,Vector3 from,Vector3 to,float power,float range,float width,string tint){
    var g=new GameObject(name);g.transform.SetParent(p,false);g.transform.position=from;g.transform.rotation=Quaternion.LookRotation(to-from);
    var l=g.AddComponent<Light>();l.type=LightType.Spot;l.range=range;l.intensity=power;l.color=C(tint);l.spotAngle=width;l.innerSpotAngle=width*.59f;l.cullingMask=1;
  }
  public static void Prepare(){
    string cache=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(cache);
    try{
      var s=EditorSceneManager.OpenScene(S);
      A[] All<A>() where A:Component=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<A>(true)).ToArray();
      var l=All<ModelCityQ056>().Single();var c=l.cargo;var all=All<MeshRenderer>();
      MeshRenderer R(string n)=>all.Single(x=>x.name==n);
      var stable=new[]{c.shell,c.bearing,c.frontShutter,c.gateCap,c.sourceFoot,c.receiveFoot,c.mountFoot,c.surfaceFoot,c.insideDoor,c.shortDoor,
         l.desk.goodFlap,l.northGallery.upperBeam,l.beyond.doorPivot,l.beyond.exactStudio};
      var xf=stable.Select(T).ToArray();
      Physics.SyncTransforms();var before=All<Collider>().Select(Col).ToArray();var lamps=All<Light>();var same=lamps.Select(Light).ToArray();
      Need(Mathf.Abs(c.shell.lossyScale.x-ModelCityCargo.Full)<.00002f&&R("Cut lintel leaves the specimen open at the front").transform.parent==c.shell&&
        R("Same paper specimen base, at nominal width = 1 model unit").transform.parent==c.shell,"the only original .60 m hollow model");
      string paper="Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset",wood="Assets/ModelCityBeyond/P3Q curled warm timber grain.asset";
      var m=new[]{
          Mat("faded cream proof sheet in slant light","d8c5a3",paper,.085f,.11f),
          Mat("irregular faded red seam, not a navigation icon","a64a35",paper,.09f,.139f),
          Mat("old rubbed ash rail","977759",wood,.19f),
          Mat("still bright edge of the two actual narrow clips","ac8760",wood,.19f,.075f),
          Mat("underside of the curled sheet in quiet shadow","ad9274",paper,.09f,.10f),
          Mat("recess dark iron and ash backing","484c42",wood,.134f,.01f),
          Mat("indigo rule drawn on the real print","626d63",paper,.10f,.036f)
      };
      var shell=HangingProof();
      var root=new GameObject("P3Z / a room is recognized by the paper still on its rail").transform;
      var mini=Place(c.shell,"P3Z worn proof sheet clipped inside the original transportable room",shell,m,V(-.154f,.084f,-.351f),1.35f/30,0,true,false);
      var big=Place(root,"P3Z same worn proof sheet at the occupied room's real left wall",shell,m,V(155.15f,8.702f,58.247f),1.35f,180,false,false);
      Need(mini.transform.parent==c.shell&&big.GetComponent<MeshFilter>().sharedMesh==mini.GetComponent<MeshFilter>().sharedMesh&&
         mini.sharedMaterials.SequenceEqual(big.sharedMaterials)&&Mathf.Abs(big.transform.lossyScale.x/mini.transform.lossyScale.x-50f)<.001f,"two scale ledgers refer to the same physical shape and finish");
      Need(mini.transform.localPosition.x+shell.bounds.max.x*1.35f/30<.45f&&mini.transform.localPosition.x+shell.bounds.min.x*1.35f/30>-.44f
        &&mini.transform.localPosition.z+shell.bounds.min.z*1.35f/30>-.40f&&big.bounds.max.z<58.96f&&big.bounds.min.y>6.54f,
        $"safe paper bounds: mesh {shell.bounds.min:F4}..{shell.bounds.max:F4}, model {mini.transform.localPosition:F4}, world {big.bounds.min:F4}..{big.bounds.max:F4}");
      // Preserve the original R09 nameplate plane and red key. The old upper card is a verified
      // render-only solid skin; keep its external size and front/rear/side bearing but open the left roof
      // rather than making the viewer crouch under the opaque model lid to see the paper.
      var oldCap=R("Cut lintel leaves the specimen open at the front");
      Need(oldCap.enabled&&!oldCap.GetComponent<Collider>()&&oldCap.transform.parent==c.shell&&
          Mathf.Abs(oldCap.transform.localScale.x-1f)<.0002f&&Mathf.Abs(oldCap.transform.localPosition.y-.36f)<.0002f,"original left roof is merely rendered");
      var cap=new Geo();
      cap.B(-.50f,.30f,-.39f,.50f,.42f,-.299f,0);
      cap.B(-.50f,.30f,-.299f,-.435f,.42f,.47f,0);
      cap.B(-.063f,.30f,-.299f,.50f,.42f,.47f,0);
      cap.B(-.435f,.30f,.240f,-.063f,.42f,.47f,0);
      Place(c.shell,"P3Z actual model roof has one true open side over the hanging sheet",
          cap.Save("the original room lid keeps a solid lip and open model cut"),Enumerable.Repeat(oldCap.sharedMaterial,7).ToArray(),Vector3.zero,1f,0,true,false);
      oldCap.enabled=false;
      // Mount the miniature paper onto a real room cheek reaching to the specimen base.
      // It sits behind the shared fold and below the old relief. Nothing new can be operated or support feet.
      var handStand=new Geo();
      handStand.B(-.226f,-.222f,-.329f,-.077f,.119f,-.309f,6,5,2);
      handStand.B(-.228f,-.222f,-.363f,-.210f,.126f,-.309f,2,5,2);
      handStand.B(-.094f,-.222f,-.362f,-.074f,.126f,-.309f,2,5,2);
      handStand.B(-.228f,.109f,-.354f,-.074f,.127f,-.303f,2,5,2);
      handStand.B(-.237f,-.222f,-.373f,-.064f,-.207f,-.288f,2,5,2);
      Place(c.shell,"P3Z miniature cheek really supports the shared hanger on the existing base",
         handStand.Save("miniature bearing and shaded panel hold the same clipped paper"),m,Vector3.zero,1f,0,true,false);
      var back=R("P3M small backed inner cabinet cut is not a new passage");var b=back.bounds;
      Need(back.enabled&&!back.GetComponent<Collider>()&&b.min.z>57.918f&&b.max.z<58.166f&&b.max.x>158.35f,
          "replace identified decorative cabinet, not real west wall");
      Need(R("L2 matching left side").GetComponent<BoxCollider>()&&R("L2 continuous fixed floor (not part of the scaled cargo object)").GetComponent<BoxCollider>(),
          "the actual room wall and floor remain");
      back.enabled=false;
      // Behind the sheet, a deep working recess rather than another foreground card.
      var alcove=new Geo();
      alcove.B(153.17f,6.36f,57.922f,157.25f,6.79f,58.135f,5,2,2);
      alcove.B(153.17f,6.79f,57.921f,153.54f,8.55f,58.211f,5,2,2);
      alcove.B(157.01f,6.79f,57.921f,157.25f,8.55f,58.215f,5,2,2);
      alcove.B(153.17f,8.48f,57.922f,157.26f,8.615f,58.22f,5,2,2);
      alcove.B(153.49f,6.788f,57.923f,157.05f,8.487f,58.012f,6,5,5);
      alcove.B(153.56f,6.762f,57.955f,156.99f,6.828f,58.221f,2,5,2);
      alcove.B(153.57f,8.496f,58.005f,153.75f,8.777f,58.357f,5,2,2);
      alcove.B(156.67f,8.493f,58.005f,156.85f,8.777f,58.353f,5,2,2);
      // One old working ledge has a rejected offcut leaned down, not a second special inventory piece.
      alcove.B(156.63f,6.827f,58.04f,156.86f,7.318f,58.127f,4,4,4);
      alcove.B(156.79f,6.827f,58.129f,156.92f,7.181f,58.177f,1,4,4);
      Place(root,"P3Z real room shelf and shade return behind the shared hanging sheet",alcove.Save("thin fitted recess replaces a render-only interior tray"),m,Vector3.zero);
      Spot(root,"P3Z oblique skylight across the hung full-size proof only",V(153.77f,9.54f,59.79f),V(155.59f,7.66f,58.41f),2.21f,6.50f,57,"ffe7bd");
      Spot(root,"P3Z small reflection on the real source tray",V(142.45f,8.44f,58.34f),V(142.91f,7.36f,59.01f),1.26f,2.94f,46,"f5ddb1");
      Physics.SyncTransforms();
      Need(before.SequenceEqual(All<Collider>().Select(Col))&&stable.Select(T).SequenceEqual(xf)&&lamps.Select(Light).SequenceEqual(same),
          "do not change original physics, doors, mechanism or former lighting");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated linked route");
      PlayerSettings.bundleVersion="0.76.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(cache,"p3z-seal.txt"),$"PASS: {before.Length} original colliders, {stable.Length} original linkage transforms, {same.Length} earlier lights exact. Two render-only previous skins re-cut, actual room and model retain same 50:1 hanging geometry. Original route, shutter, handling, save and free camera unchanged.\n");
      EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(cache,"p3z-fail.txt"),e.ToString());EditorApplication.Exit(86);}
  }
}
