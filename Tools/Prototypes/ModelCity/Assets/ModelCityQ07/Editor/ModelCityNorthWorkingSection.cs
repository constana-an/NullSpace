using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityNorthWorkingSection {
  const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
  const string Prefix="Assets/ModelCityQ07/P3X ";
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
  static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
  static Color C(string hex){Need(ColorUtility.TryParseHtmlString("#"+hex,out var color),hex);return color;}
  static Material M(string label,string hex,bool grain,float gloss=.10f,float visible=.0f){
     string f=Prefix+label+".mat";var a=AssetDatabase.LoadAssetAtPath<Material>(f);
     if(!a){a=new Material(Shader.Find("Standard")){name=label};AssetDatabase.CreateAsset(a,f);}
     a.color=C(hex);a.SetFloat("_Glossiness",gloss);
     a.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/"+(grain?"P3Q curled warm timber grain.asset":"P3Q soft south dust in daylight.asset"));
     if(visible>0){a.EnableKeyword("_EMISSION");a.SetColor("_EmissionColor",C(hex)*visible);}
     EditorUtility.SetDirty(a);return a;
  }
  static string Xf(Transform t)=>FormattableString.Invariant($"{t.GetInstanceID()}:{t.position:F6}:{t.rotation:F6}:{t.lossyScale:F6}:{t.gameObject.activeSelf}:{t.gameObject.layer}");
  static string Solid(Collider c)=>FormattableString.Invariant($"{Xf(c.transform)}:{c.enabled}:{c.isTrigger}:{c.bounds.min:F6}:{c.bounds.max:F6}");
  static string Lit(Light l)=>FormattableString.Invariant($"{Xf(l.transform)}:{l.intensity:F5}:{l.range:F5}:{l.color}:{l.shadows}:{l.enabled}:{l.cullingMask}");
  sealed class Meshwork {
    readonly List<Vector3> pts=new(); readonly List<Vector2> uv=new();
    readonly List<int>[] tris=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();
    public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m){
      int start=pts.Count;
      foreach(var k in new[]{a,b,c,d}){
        pts.Add(k);
        uv.Add((Mathf.Abs(n.y)>.56f?new Vector2(k.x,k.z):Mathf.Abs(n.x)>.70f?new Vector2(k.z,k.y):new Vector2(k.x,k.y))*.43f);
      }
      tris[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{start,start+1,start+2,start,start+2,start+3}:new[]{start,start+2,start+1,start,start+3,start+2});
    }
    public void Box(float x,float y,float z,float X,float Y,float Z,int m,int cut=-1,int top=-1){
      Need(x<X&&y<Y&&z<Z,"positive timber cuts"); if(cut<0)cut=m;if(top<0)top=m;
      var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
      var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
      Face(a,b,c,d,Vector3.back,cut);Face(A,B,C,D,Vector3.forward,cut);
      Face(a,A,D,d,Vector3.left,m);Face(b,B,C,c,Vector3.right,m);
      Face(d,c,C,D,Vector3.up,top);Face(a,b,B,A,Vector3.down,cut);
    }
    public void Timber(Vector3 a,Vector3 b,Vector3 across,float width,float thick,int m,int edge){
      Vector3 d=(b-a).normalized,x=Vector3.ProjectOnPlane(across,d).normalized*width*.5f,z=Vector3.Cross(x,d).normalized*thick*.5f;
      Face(a-x-z,b-x-z,b+x-z,a+x-z,-z,m);Face(a-x+z,b-x+z,b+x+z,a+x+z,z,m);
      Face(a-x-z,a-x+z,b-x+z,b-x-z,-x,edge);Face(a+x-z,a+x+z,b+x+z,b+x-z,x,m);
      Face(a+x-z,a-x-z,a-x+z,a+x+z,-d,edge);Face(b+x-z,b-x-z,b-x+z,b+x+z,d,edge);
    }
    public Mesh Save(string name){
       string f=Prefix+name+".asset";
       var a=new Mesh{name=name};
       a.SetVertices(pts);a.SetUVs(0,uv);a.subMeshCount=tris.Length;
       for(int i=0;i<tris.Length;i++)a.SetTriangles(tris[i],i);
       a.RecalculateNormals();a.RecalculateBounds();
       var was=AssetDatabase.LoadAssetAtPath<Mesh>(f);
       if(was){EditorUtility.CopySerialized(a,was);UnityEngine.Object.DestroyImmediate(a);return was;}
       AssetDatabase.CreateAsset(a,f);return a;
    }
  }
  static MeshRenderer Place(Transform root,string name,Meshwork mesh,string asset,Material[] mats,int layer=0){
    var o=new GameObject(name){layer=layer};o.transform.SetParent(root,false);
    o.AddComponent<MeshFilter>().sharedMesh=mesh.Save(asset);
    var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.receiveShadows=true;
    return r;
  }
  static Light Spot(Transform root,string name,Vector3 position,Vector3 target,float power,float width,float range,string color){
    var o=new GameObject(name);o.transform.SetParent(root,false);o.transform.position=position;
    o.transform.rotation=Quaternion.LookRotation(target-position);
    var l=o.AddComponent<Light>();l.type=LightType.Spot;l.spotAngle=width;l.innerSpotAngle=width*.62f;l.range=range;
    l.intensity=power;l.color=C(color);l.cullingMask=1;return l;
  }
  public static void Prepare(){
    var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
      var scene=EditorSceneManager.OpenScene(Scene);
      T[] All<T>() where T:Component=>scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).ToArray();
      var l=All<ModelCityQ056>().Single();var n=l.northGallery;var rs=All<MeshRenderer>();
      MeshRenderer R(string name)=>rs.Single(r=>r.name==name);
      MeshRenderer[] RR(string name)=>rs.Where(r=>r.name==name&&r.enabled).ToArray();
      var lamp=R("Sun Court turned enamel bowl, mounted on the original inclined arm");
      var walk=l.sun.bridgeSurface.Single() as MeshRenderer;
      var track=R("L2 floor collider exactly follows the visible beam");
      var lower=R("Solid table top");var setup=R("Mini blue beam");
      var optic=n.GetComponentInChildren<NorthInspectionGlass>(true);
      var workingDoor=R("L1 G1S red head");
      var ruler=rs.Single(g=>g.name=="Only the visible inclined solid supports feet"&&g.transform.parent.name=="Tape measure / controlled walkable ramp");
      var f=new[]{lamp,walk,track,lower,setup,workingDoor,ruler};
      var keep=f.Select(x=>(x,x.sharedMaterials,x.GetComponent<MeshFilter>().sharedMesh)).ToArray();
      var witnesses=new[]{n.witness,n.scaleBeam,n.upperBeam,n.clamp,n.trackGate,n.sideGate,n.farGate,n.innerDoor,n.outerDoor,optic.transform,l.desk.goodFlap,l.beyond.exactStudio,l.beyond.doorPivot};
      var exactly=witnesses.Select(Xf).ToArray();
      Physics.SyncTransforms(); var solids=All<Collider>().Select(Solid).ToArray();var lamps=All<Light>();var old=lamps.Select(Lit).ToArray();
      var root=new GameObject("P3X / one dark oak edge opens onto the original light and worktable").transform;
      var palette=new[]{
         M("shade side of oiled pale oak","484d48",true,.115f),
         M("actual hand-worn narrow oak top","796b55",true,.205f),
         M("mineral inner splay catches reflected day","95856c",false,.095f,.025f),
         M("warm low plaster off the footway","6e6b5a",false),
         M("thin browned iron at true join","454644",true,.19f),
         M("dark greengrey in the merged lower gallery","535e56",false,.091f)
      };
      var gone=new List<string>();
      void Retire(MeshRenderer g){
        Need(g.enabled&&!g.GetComponent<Collider>()&&!f.Contains(g),"retire only naked art skin: "+g.name);
        g.enabled=false;gone.Add(g.name+" "+g.bounds);
      }
      void Skin(MeshRenderer g,Material m){Need(g.enabled&&!f.Contains(g),"untracked aesthetic finish: "+g.name);g.sharedMaterials=g.sharedMaterials.Select(_=>m).ToArray();}
      // Native old-frame depth hits tracked the close eye-level strip to two overlapping rails,
      // and traced the brightest upright to a render-only component of the P3W roof.
      var upper=R("P3W deep oak lookout cut and open roof above the existing beam");
      var roof=upper.GetComponent<MeshFilter>();var canvas=roof.sharedMesh;
      Need(upper.enabled&&!upper.GetComponent<Collider>()&&upper.bounds.max.y>14.35f&&Mathf.Abs(upper.bounds.min.x-103.07f)<.01f&&canvas.subMeshCount==9,"surveyed P3W east roof skin");
      // Preserve its genuine over-head vault and sawn roof shapes. Drop only the two face-aligned
      // wood strips and two tall thin casing prisms to replace them with braced points above/below eye level.
      var face=canvas.vertices;var slim=UnityEngine.Object.Instantiate(canvas);slim.name="P3W vault with P3X no redundant floorline casing";
      bool At(Vector3 a,float x,float y,float z,float X,float Y,float Z)=>a.x>=x-.0002f&&a.y>=y-.0002f&&a.z>=z-.0002f&&a.x<=X+.0002f&&a.y<=Y+.0002f&&a.z<=Z+.0002f;
      int trimmed=0;
      for(int k=0;k<canvas.subMeshCount;k++){
         var src=canvas.GetTriangles(k);var triangles=new List<int>();
         for(int i=0;i<src.Length;i+=3){
            bool In(float x,float y,float z,float X,float Y,float Z)=>At(face[src[i]],x,y,z,X,Y,Z)&&At(face[src[i+1]],x,y,z,X,Y,Z)&&At(face[src[i+2]],x,y,z,X,Y,Z);
            if(In(122.24f,8.49f,74.92f,122.55f,8.68f,79.70f)||In(122.28f,8.46f,74.917f,122.425f,10.946f,74.996f)||In(122.28f,8.46f,79.577f,122.450f,11.383f,79.741f)){trimmed++;continue;}
            triangles.Add(src[i]);triangles.Add(src[i+1]);triangles.Add(src[i+2]);
         }
         slim.SetTriangles(triangles,k);
      }
      Need(trimmed==48,"four split casing prisms, no load-bearing collision mesh: "+trimmed);
      slim.RecalculateBounds();
      string cut=Prefix+"quiet high vault with redundant frame replaced.asset";
      var existing=AssetDatabase.LoadAssetAtPath<Mesh>(cut);
      if(existing){EditorUtility.CopySerialized(slim,existing);UnityEngine.Object.DestroyImmediate(slim);slim=existing;}else AssetDatabase.CreateAsset(slim,cut);
      roof.sharedMesh=slim;
      var relieved=upper.sharedMaterials;
      relieved[0]=palette[0];relieved[1]=palette[3];relieved[6]=palette[1];upper.sharedMaterials=relieved;

      var guard=rs.Single(r=>r.name=="True low railing around the floor"&&r.bounds.center.x<122.5f&&r.bounds.center.z>75);
      var cb=guard.GetComponent<BoxCollider>();
      var clear=R("Actual protective glass exactly over the original wall");
      Need(cb&&cb.enabled&&!guard.enabled&&clear.enabled&&Mathf.Abs(cb.bounds.center.x-122.375f)<.002f&&cb.bounds.size.z>6.85f&&cb.bounds.size.y>.83f,"full original guard remains and visible glazing stays");
      var sill=RR("Layered window sill").Single(g=>g.bounds.center.x<122.50f&&g.bounds.center.z>75);
      var top=RR("Near gallery dark top returns into the original rail").Single(g=>g.bounds.center.x<122.50f&&g.bounds.center.z>75);
      Retire(sill);Retire(top);
      Retire(R("Low solid wall anchors the railing to the wood floor"));
      var priorPosts=RR("Real dark post under the preserved west top rail");Need(priorPosts.Length==4,"four decorative original guard posts");
      foreach(var post in priorPosts)Retire(post);
      var rail=new Meshwork();
      float x=cb.bounds.center.x, a=cb.bounds.min.z,b=cb.bounds.max.z;
      rail.Box(x-.076f,8.406f,a,x+.071f,8.498f,b,0,4,1);
      rail.Box(x-.049f,9.239f,a,x+.049f,9.279f,b,0,0,1);
      rail.Box(x-.037f,9.278f,a,x+.036f,9.289f,b,1,0,1);
      // Edge posts remain visible to anchor the actual glazing; there is no paired rail whose independent offset strips occlude it.
      foreach(float z in new[]{a+.081f,77.85f,b-.078f}){
        rail.Box(x-.025f,8.483f,z-.023f,x+.028f,9.250f,z+.024f,0,4,1);
        rail.Box(x-.044f,8.476f,z-.067f,x+.046f,8.557f,z+.067f,4,4,4);
      }
      Place(root,"P3X single oak and iron topping on the full original north guard",rail,"slender continuous oak with three actual pane stanchions",palette);
      // The previous thin decorative opening posts didn't hold any collider or player device.
      // Transfer their visual load to the end ledge and the high side cheek, leaving unbroken air at eye level.
      var brace=new Meshwork();
      brace.Box(122.226f,8.398f,74.910f,122.432f,8.566f,75.045f,0,4,1);
      brace.Timber(V(122.310f,8.491f,74.995f),V(120.91f,7.85f,74.975f),Vector3.forward,.122f,.095f,0,1);
      brace.Box(122.203f,10.942f,74.895f,122.737f,12.990f,75.011f,3,2,3);
      brace.Timber(V(122.31f,11.75f,75.02f),V(122.33f,12.724f,76.13f),Vector3.right,.107f,.106f,0,2);
      brace.Box(122.201f,10.98f,79.61f,122.505f,13.015f,79.772f,0,3,3);
      Place(root,"P3X real upper shoulder and low cantilever keep the eye-level bay open",brace,"wall thickness joins a raised corbel and a low floor brace",palette);

      // On the way forward the mirror is still real, but shares a single quiet aperture
      // rather than advertising each concentric band as a new brass frame.
      var five=R("Five actual plies form one asymmetric portal in front of the silver");
      var plies=five.sharedMaterials;Need(plies.Length==5&&optic,"actual reflected tabletop, not an emissive replacement");
      five.sharedMaterials=new[]{palette[3],palette[2],palette[0],palette[4],palette[0]};
      foreach(var n0 in new[]{"Light shelf sits under the real high lining","Lit fascia at the outer edge above the walk","Tall solid return beyond the viewing station"})
        Skin(R(n0),palette[3]);
      foreach(var n0 in new[]{"Left hood over the real exhibit witness, entirely outside the crossing line","The return side thickness supports the left hood above the plinth"})
        Retire(R(n0));
      var sample=R("Back display below later Q10 door-frame sample");var pos=sample.bounds;
      Need(pos.min.z>79.48f&&pos.max.x<123.522f&&sample.GetComponent<BoxCollider>(),"the actual Q10 display plinth stays in position");
      var end=new Meshwork();
      end.Box(122.165f,8.408f,80.335f,122.591f,10.643f,81.103f,5,0,3);
      end.Box(122.175f,10.440f,79.515f,123.258f,10.573f,81.100f,3,0,2);
      end.Timber(V(122.429f,10.580f,79.562f),V(122.426f,10.886f,80.472f),Vector3.right,.064f,.053f,5,0);
      Place(root,"P3X back-set sample niche lets the red witness and forward door be read separately",end,"real recessed hood and shear bearing behind the original exhibit",palette);
      Skin(sample,palette[5]);

      // The after-bridge sightline also had several distant fascia strips appearing to hover.
      // A single continuous soffit sits above all existing head clearances and ties the two real wall bearings.
      // Its side ends are off the glass and do not close the relocated west skylight.
      var cover=new Meshwork();
      const float zc=78.96f, ze=82.20f;
      cover.Box(122.574f,11.646f,zc,125.795f,11.851f,ze,0,3,3);
      cover.Timber(V(122.575f,11.700f,zc+.015f),V(125.796f,11.700f,zc+.015f),Vector3.up,.139f,.10f,0,2);
      cover.Box(122.489f,11.403f,81.116f,122.605f,11.797f,82.224f,5,3,3);
      cover.Box(125.756f,11.408f,80.276f,125.881f,11.802f,82.222f,5,3,3);
      cover.Box(122.554f,11.640f,82.185f,125.830f,12.310f,82.335f,3,5,2);
      Place(root,"P3X one continuous joist soffit receives the east mirror wall",cover,"upper transit soffit bearing onto both old returns",palette);

      // Group the existing real support volumes into a single muted plaster base, not a pile of ivory blocks.
      // Do not hide or alter the dimensions of any blocking wall.
      foreach(var n0 in new[]{"L1 near east end","L1 actual deep observation head","L1 west wall","L1 walkable slab, 12cm seated against Q06 threshold","Outer daylight frame comes to ground below the real Q08 route","Quiet broad plinth beneath the real low display room","Top of the lower observation floor stool bay"})
        Skin(R(n0),palette[5]);
      foreach(var shell in RR("L1 retained wall outside the specified G1S aperture")){
        Need(shell.GetComponent<BoxCollider>(),"real G1S wall not decorative");
        Skin(shell,palette[5]);
      }
      var pier=R("Daylit east building with deep cornice");
      Need(pier.GetComponent<BoxCollider>()!=null&&pier.bounds.max.y>7.8f&&pier.bounds.min.z>54.6f,"actual original courtyard pier, never removed");
      Skin(pier,M("aged pale ochre stone on the original courtyard support","979682",false,.11f,.035f));
      var bench=R("P3W grounded binding bench visibly beneath the actual scale workstation");
      var muted=bench.sharedMaterials;Need(muted.Length==9,"known lower binding bench beneath the actual playable one");
      muted[5]=M("linen drying on the lower bench not at the light source","82715d",false,.08f);
      muted[6]=palette[1];bench.sharedMaterials=muted;
      var far=R("P3W second stone opening frames actual light beyond the lamp");
      var stones=far.sharedMaterials;Need(stones.Length==9,"maintain two real apertures in depth");
      stones[4]=M("pale lime above the old enamel lamp","b3a584",false,.08f,.05f);
      far.sharedMaterials=stones;
      // Existing daylight and actual puzzle fittings are unchanged. These are small bounces cast
      // onto the old floor and real tabletop with no overlay, camera target, model proxy or input changes.
      Spot(root,"P3X bounce from the west aperture reaches the far old walking sill",V(121.72f,11.82f,76.68f),V(124.21f,8.51f,79.11f),1.52f,41,7.7f,"f4dcb3");
      Spot(root,"P3X real worktable catches reflected paper daylight through the opened sill",V(110.30f,8.86f,70.23f),V(110.93f,5.10f,71.61f),1.48f,27,6.55f,"ffe3b8");
      Physics.SyncTransforms();
      Need(solids.SequenceEqual(All<Collider>().Select(Solid))&&old.SequenceEqual(lamps.Select(Lit))&&exactly.SequenceEqual(witnesses.Select(Xf)),"all old collision, daylight and model links");
      foreach(var (r,materials,mesh) in keep)Need(r.sharedMaterials.SequenceEqual(materials)&&r.GetComponent<MeshFilter>().sharedMesh==mesh,"original material and mesh on "+r.name);
      EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"write revised north linked scene");
      PlayerSettings.bundleVersion="0.74.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3x-seal.txt"),$"PASS: {solids.Length} same original collision signatures; {exactly.Length} actual linked transforms; {old.Length} exact earlier lights; {f.Length} original visual references unchanged. {trimmed} render-only triangles trimmed from four confirmed layered prisms. {gone.Count} exact non-colliding components replaced; continuous original safety rail, actual glazed side, working model and live mirror intact.\n"+string.Join("\n",gone)+"\n");
      EditorApplication.Exit(0);
    }catch(Exception ex){Debug.LogException(ex);File.WriteAllText(Path.Combine(qa,"p3x-failure.txt"),ex.ToString());EditorApplication.Exit(84);}
  }
}
