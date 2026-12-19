using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityTheCutPaperWindow {
  const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
  const string Prefix="Assets/ModelCityQ08/P3Y ";
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
  static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
  static Color C(string hex){Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),hex);return c;}
  static Material Make(string tag,string hex,bool paper,float emission=.0f){
    string path=Prefix+tag+".mat";
    var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Standard")){name=tag};AssetDatabase.CreateAsset(m,path);}
    m.color=C(hex);m.SetFloat("_Glossiness",paper?.09f:.18f);
    m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(paper?"Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset":"Assets/ModelCityBeyond/P3Q curled warm timber grain.asset");
    if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",C(hex)*emission);}
    EditorUtility.SetDirty(m);return m;
  }
  static Mesh Save(Mesh m,string name){
    m.name=name;string path=Prefix+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    if(old){EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;}
    AssetDatabase.CreateAsset(m,path);return m;
  }
  sealed class Set {
     readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] f=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();
     public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int mat){
        int h=v.Count;foreach(var q in new[]{a,b,c,d}){
          v.Add(q);
          uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(q.x,q.z):Mathf.Abs(n.z)>.55f?new Vector2(q.x,q.y):new Vector2(q.z,q.y))*.42f);
        }
        f[mat].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{h,h+1,h+2,h,h+2,h+3}:new[]{h,h+2,h+1,h,h+3,h+2});
     }
     public void Box(float x,float y,float z,float X,float Y,float Z,int walls,int cut=-1,int upper=-1){
        Need(x<X&&y<Y&&z<Z,"piece has real positive thickness");if(cut<0)cut=walls;if(upper<0)upper=walls;
        var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
        var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
        Face(a,b,c,d,Vector3.back,walls);Face(A,B,C,D,Vector3.forward,walls);
        Face(a,A,D,d,Vector3.left,cut);Face(b,B,C,c,Vector3.right,cut);
        Face(d,c,C,D,Vector3.up,upper);Face(a,b,B,A,Vector3.down,cut);
     }
     public Mesh Get(string n){
        var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=f.Length;
        for(int i=0;i<f.Length;i++)m.SetTriangles(f[i],i);
        m.RecalculateNormals();m.RecalculateBounds();return Save(m,n);
     }
  }
  static MeshRenderer Place(Transform root,string name,Set g,string id,Material[] m,bool shadows=true){
     var o=new GameObject(name);o.transform.SetParent(root,false);o.layer=root.gameObject.layer;
     o.AddComponent<MeshFilter>().sharedMesh=g.Get(id);
     var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=m;r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
  }
  static void Spot(Transform p,string name,Vector3 from,Vector3 to,float power,float width,float range,string hue,bool shade){
     var o=new GameObject(name);o.transform.SetParent(p,false);o.transform.position=from;o.transform.rotation=Quaternion.LookRotation(to-from);
     var l=o.AddComponent<Light>();l.type=LightType.Spot;l.spotAngle=width;l.innerSpotAngle=width*.62f;l.range=range;l.intensity=power;
     l.color=C(hue);l.shadows=shade?LightShadows.Soft:LightShadows.None;l.cullingMask=1;
  }
  static string T(Transform t)=>FormattableString.Invariant($"{t.GetInstanceID()}|{t.localPosition:F7}|{t.localRotation:F7}|{t.localScale:F7}|{t.gameObject.layer}|{t.gameObject.activeSelf}");
  static string P(Collider c)=>FormattableString.Invariant($"{T(c.transform)}|{c.enabled}|{c.isTrigger}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.gameObject.activeInHierarchy}");
  static string L(Light c)=>FormattableString.Invariant($"{T(c.transform)}|{c.enabled}|{c.color}|{c.shadows}|{c.range:F6}|{c.spotAngle:F6}|{c.intensity:F6}|{c.cullingMask}");
  public static void Prepare(){
    var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
    try{
      var s=EditorSceneManager.OpenScene(Scene);
      A[] All<A>() where A:Component=>s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<A>(true)).ToArray();
      var l=All<ModelCityQ056>().Single();var d=l.desk;var rs=All<MeshRenderer>();
      MeshRenderer R(string name)=>rs.Single(x=>x.name==name);
      var root=new GameObject("P3Y / the same cut on paper becomes a real window").transform;
      var inspected=new[]{d.goodFlap,d.wrongFlap,d.floor.transform,d.catchGate,d.sideDoor,d.endingGate,d.controlFoot,d.roomWalls,d.paperDeck,l.northGallery.upperBeam,l.northGallery.scaleBeam,l.beyond.exactStudio,l.beyond.doorPivot};
      var unchangedRot=inspected.Select(T).ToArray();
      Physics.SyncTransforms();var cols=All<Collider>().Select(P).ToArray();var lamps=All<Light>();var lightSig=lamps.Select(L).ToArray();
      var cards=R("Correct large paper carries the same red crease at both angles");
      var card=cards.GetComponent<MeshFilter>();
      const int NX=42,NZ=16,i0=16,i1=30,j0=7,j1=14;
      const int half=(NX+1)*(NZ+1);
      int Id(int i,int j)=>j*(NX+1)+i;
      var paper=card.sharedMesh;
      Need(cards.enabled&&!cards.GetComponent<Collider>()&&cards.transform.parent==d.goodFlap&&cards.transform.localPosition==Vector3.zero&&
        paper.vertexCount==2*half&&paper.subMeshCount==3,"work on the existing 42 by 16 genuine paper geometry");
      var redLine=R("Red printed datum visible from the underside where the player walks");
      Need(redLine.enabled&&redLine.transform.parent==d.goodFlap&&redLine.transform.localPosition.z>-.65f,"the original red registration is below and separate from the hole");
      // Retain all original coordinates and printed UVs either side of a 14 by 7 cell negative-space
      // aperture. Add real fibrous edges joining the same two existing surfaces.
      for(int i=0;i<2;i++)Need(paper.GetIndexCount(i)==NX*NZ*6,"original sheet is still one complete printed mesh");
      var mat0=cards.sharedMaterials;var cut=UnityEngine.Object.Instantiate(paper);
      for(int k=0;k<2;k++){
        var src=paper.GetTriangles(k);var dst=new List<int>();
        for(int j=0;j<NZ;j++)for(int i=0;i<NX;i++){
          int seam=(j*NX+i)*6;
          if(i>=i0&&i<i1&&j>=j0&&j<j1)continue;
          dst.AddRange(src.Skip(seam).Take(6));
        }
        Need(dst.Count==(NX*NZ-(i1-i0)*(j1-j0))*6,"rectangular cut in original surface");
        cut.SetTriangles(dst,k);
      }
      var edge=paper.GetTriangles(2).ToList();
      void Inner(int a,int b){edge.AddRange(new[]{a,b,b+half,a,b+half,a+half});}
      for(int i=i0;i<i1;i++){Inner(Id(i,j0),Id(i+1,j0));Inner(Id(i+1,j1),Id(i,j1));}
      for(int j=j0;j<j1;j++){Inner(Id(i1,j),Id(i1,j+1));Inner(Id(i0,j+1),Id(i0,j));}
      cut.SetTriangles(edge,2);cut.RecalculateNormals();cut.RecalculateBounds();
      card.sharedMesh=Save(cut,"one physical cut remains the same in flat drawing and raised wall");
      Need(cards.sharedMaterials.SequenceEqual(mat0),"same paper fibre and printed registration retained");

      var m=new[]{Make("lamp-lit pale drawing paper","d4bd92",true,.15f),Make("linen edge of the mounted folio","9e6450",true,.055f),
        Make("long light grain worn near the stencil","8f755c",false),Make("shadow volume behind the paper receiving ledge","575e56",true,.025f),
        Make("quiet thick olive backing below the outer tread","68766b",true,.04f),Make("cool pencil smoked at the binding end","535957",false,.02f)};
      // Center points of the actual opening in local space, generated from the existing fold mesh;
      // red cut ticks are on the original sheet, never a new HUD or a replacement red fold line.
      var vv=paper.vertices;float aX=vv[Id(i0,j0)].x,bX=vv[Id(i1,j0)].x;
      float nerv=vv[Id(i0,j1)].z,near=vv[Id(i0,j0)].z;
      var edgeFalls=new Set();
      foreach(float x in new[]{aX,bX}){
        foreach(float z in new[]{nerv-.022f,near+.024f}){
          edgeFalls.Box(x-.060f,.012f,z-.008f,x+.055f,.015f,z+.008f,1);
          edgeFalls.Box(x-.060f,-.087f,z-.008f,x+.055f,-.084f,z+.008f,1);
        }
      }
      Place(d.goodFlap,"P3Y four pencil-cut ticks travel on the original wall",edgeFalls,"opposite marking faces remain on the real original flap",m,false);

      var removed=new List<string>();
      void Retire(string name,Func<Bounds,bool> matches){
        var g=R(name);Need(g.enabled&&!g.GetComponent<Collider>()&&matches(g.bounds),"surveyed art only: "+g.name);
        removed.Add(FormattableString.Invariant($"{g.name}: {g.bounds.min:F3};{g.bounds.max:F3}"));g.enabled=false;
      }
      // These two known plain masks behind the cut, not collider walls, were hiding the already built
      // larger room. Keep the actual original sill higher up and re-cut their old bottom volume.
      Retire("Cut depth is a faded blue-gray shadow, not an endless greybox",b=>b.min.z>60.59f&&b.max.z<61.22f&&b.max.y>8.59f);
      Retire("Half-height lime return grounds the once floating wing at left",b=>b.min.z>60.60f&&b.max.x>136.42f&&b.max.y<7.91f);
      var side=new Set();
      side.Box(124.49f,3.42f,60.60f,136.51f,5.71f,61.17f,4,5,2);
      side.Box(124.49f,5.69f,60.60f,128.95f,8.62f,61.19f,4,2,4);
      side.Box(132.36f,5.69f,60.60f,136.52f,8.62f,61.19f,4,2,4);
      side.Box(128.93f,8.00f,60.60f,132.38f,8.62f,61.19f,3,2,4);
      side.Box(128.82f,5.701f,60.50f,132.44f,5.81f,61.26f,2,5,2);
      side.Box(128.855f,5.80f,60.505f,129.015f,8.032f,61.26f,3,2,4);
      side.Box(132.295f,5.80f,60.505f,132.442f,8.032f,61.26f,3,2,4);
      side.Box(128.94f,7.963f,60.49f,132.36f,8.029f,61.29f,2,5,2);
      Place(root,"P3Y off-route second wall has an actual cut to the old south shop",side,"outer side is resected rather than missing in the folds",m);

      // Renderer attribution from both actual paper-window positions identified this old opaque drawer
      // front as the dark lower half of the opening. It is render-only. Retain the old feet and depth,
      // and make an open bay through its real thickness instead of hiding the entire building front.
      Retire("South deep backing runs down into the physically plausible drawer",
             b=>Mathf.Abs(b.min.z-57.945f)<.018f&&b.max.y>6.77f&&b.min.x<123.46f);
      var fourth=new Set();
      fourth.Box(123.44f,2.175f,57.945f,137.74f,4.395f,58.635f,3,4,2);
      fourth.Box(123.44f,4.392f,57.945f,128.46f,6.785f,58.635f,4,3,2);
      fourth.Box(132.64f,4.392f,57.945f,137.74f,6.785f,58.635f,4,3,2);
      fourth.Box(128.405f,4.385f,57.898f,132.707f,4.504f,58.692f,3,5,2);
      fourth.Box(128.404f,4.49f,57.892f,128.588f,6.805f,58.678f,4,2,2);
      fourth.Box(132.525f,4.49f,57.892f,132.714f,6.805f,58.678f,4,2,2);
      Place(root,"P3Y distant drawer face keeps its lower thickness around the open drying bay",
        fourth,"old exterior backing cut into a real lower bay, following the physical sight paths",m);

      // Opposite the card, the two former flat wardrobe sides become one room with a tight dark entry
      // and a deeper open joist bay, outside the real paper floor and G1S path.
      Retire("The workroom's cabinet shadow remains on one side of paper only",b=>b.min.x>122.55f&&b.max.z<67.33f);
      Retire("Eye level dark surface drives focus to facing paper rather than blocking travel",b=>b.min.z>66.53f&&b.max.y>9.14f);
      var lab=new Set();
      lab.Box(122.56f,6.214f,66.45f,136.28f,7.30f,67.15f,3,2,2);
      lab.Box(122.58f,7.29f,66.47f,126.74f,10.985f,67.15f,4,2,3);
      lab.Box(126.74f,7.29f,66.52f,128.08f,10.98f,67.18f,3,2,3);
      lab.Box(127.98f,7.292f,67.87f,132.91f,10.98f,68.11f,3,2,3);
      lab.Box(132.86f,7.292f,66.51f,133.27f,10.98f,68.11f,3,2,3);
      lab.Box(133.24f,7.292f,66.48f,136.29f,10.985f,67.17f,4,2,3);
      lab.Box(126.58f,10.76f,66.45f,133.25f,11.02f,68.11f,3,2,3);
      lab.Box(128.06f,7.88f,67.26f,132.89f,7.97f,68.11f,2,5,2);
      for(int j=0;j<6;j++){
        float x=128.43f+j*.51f; lab.Box(x,7.97f,67.39f,x+.37f,8.012f+j*.016f,67.92f,j==3?1:0,0,0);
      }
      Place(root,"P3Y old north side is a true deep tray bay, not a broad grey cabinet",lab,"single real north work wall on the old perimeter with inset paper ledge",m);

      // The object revealed is another sheet actually hanging in the outside paper press,
      // framed by the new moving hole, then the longer courtyard. The curtain is work in progress.
      var hanging=new Set();const float Lx=129.27f,Rx=131.70f,top=7.44f,bottom=5.07f;
      Vector3 Draped(float u,float w)=>V(Mathf.Lerp(Lx,Rx,u),Mathf.Lerp(top,bottom+Mathf.Sin(u*6.4f)*.085f,w),
           55.945f+.094f*Mathf.Sin(u*17.3f+w*.4f)*w+.095f*w*w);
      for(int i=0;i<32;i++)for(int j=0;j<18;j++){
         float u=i/32f,U=(i+1)/32f,w=j/18f,W=(j+1)/18f;
         var A=Draped(u,w);var B=Draped(U,w);var Cc=Draped(U,W);var D=Draped(u,W);
         int style=j==17||i==0?1:0;
         hanging.Face(A,B,Cc,D,Vector3.forward,style);hanging.Face(A,B,Cc,D,Vector3.back,style);
      }
      Place(root,"P3Y drying sheet behind the genuine moving hole",hanging,"loose paper with a dry vermilion tail and a bowed bottom",m);
      var press=new Set();
      press.Box(129.08f,3.34f,55.86f,129.23f,8.72f,56.034f,3,2,4);
      press.Box(131.77f,3.34f,55.86f,131.93f,8.72f,56.04f,3,2,4);
      press.Box(129.08f,8.66f,55.77f,131.93f,8.86f,56.10f,3,2,4);
      press.Box(129.14f,7.427f,55.915f,131.86f,7.520f,56.075f,2,5,2);
      foreach(float x in new[]{129.46f,131.45f})
         press.Box(x-.045f,7.29f,55.974f,x+.045f,7.533f,56.04f,5,2,2);
      press.Box(128.81f,4.66f,55.62f,132.25f,4.785f,56.54f,3,2,2);
      Place(root,"P3Y grounded paper drying frame remains behind the first new opening",press,"real floor-bearing paper press with no replicated playable floor",m);
      Spot(root,"P3Y southwest daylight finds the real off-route drying paper",V(128.26f,8.57f,59.29f),V(130.38f,6.24f,55.96f),
        3.52f,46f,8.76f,"ffe5b9",false);
      Spot(root,"P3Y side return catches a soft day reflection beside the original red mark",V(129.73f,8.76f,59.76f),V(130.08f,7.17f,62.60f),
        1.23f,53f,5.75f,"fbdfb7",false);
      Physics.SyncTransforms();
      Need(cols.SequenceEqual(All<Collider>().Select(P))&&inspected.Select(T).SequenceEqual(unchangedRot)&&lamps.Select(L).SequenceEqual(lightSig),
          "old collider, puzzle and daylight records must not change");
      Need(d.floor&&cards.transform.parent==d.goodFlap&&redLine.transform.parent==d.goodFlap,"single original red drawing, actual existing deck");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save visual revision only");
      PlayerSettings.bundleVersion="0.75.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(q,"p3y-seal.txt"),$"PASS: {cols.Length} old collision signatures, {inspected.Length} original puzzle and ending transforms, {lamps.Length} old lights. {removed.Count} scoped non-collider skins replaced. One real 14x7 cell aperture stitched into original mesh beside original red line; no model, camera, gameplay behavior or scales substituted.\n"+string.Join("\n",removed)+"\n");
      EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(q,"p3y-fail.txt"),e.ToString());EditorApplication.Exit(85);}
  }
}
