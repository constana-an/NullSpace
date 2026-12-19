using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityWorkingRoom {
   const string SceneFile="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
   const string Dir="Assets/ModelCityBeyond/P3V ";
   static readonly Vector3 O=ModelCityBeyond.StudioOrigin;
   static Vector3 V(float x,float y,float z)=>new(x,y,z);
   static Color C(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out Color c))throw new Exception(s);return c;}
   static void Need(bool a,string s){if(!a)throw new InvalidOperationException(s);}
   static Bounds L(MeshRenderer x){var b=x.bounds;b.center-=O;return b;}
   static string ColliderSig(Collider x)=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.enabled}|{x.isTrigger}|{x.gameObject.activeInHierarchy}|{x.gameObject.layer}|{x.bounds.min:F6}|{x.bounds.max:F6}|{x.transform.rotation:F6}");
   sealed class Section {
      readonly List<Vector3> v=new();readonly List<Vector2> uv=new();
      readonly List<int>[] ids=Enumerable.Range(0,10).Select(_=>new List<int>()).ToArray();
      public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k) {
        int j=v.Count;
        foreach(var p in new[]{a,b,c,d}){v.Add(p);
          uv.Add((Mathf.Abs(n.y)>.65f?new Vector2(p.x,p.z):Mathf.Abs(n.x)>.72f?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*.165f);}
        ids[k].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2});
      }
      public void B(float x,float y,float z,float X,float Y,float Z,int side,int cap=-1,int cut=-1){
        Need(X>x&&Y>y&&Z>z,"nonpositive joint dimensions");
        if(cap<0)cap=side;if(cut<0)cut=side;
        var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
        var e=V(x,y,Z);var f=V(X,y,Z);var g=V(X,Y,Z);var h=V(x,Y,Z);
        Q(a,b,c,d,Vector3.back,side);Q(e,f,g,h,Vector3.forward,side);
        Q(a,e,h,d,Vector3.left,cut);Q(b,f,g,c,Vector3.right,cut);
        Q(d,c,g,h,Vector3.up,cap);Q(a,b,f,e,Vector3.down,side);
      }
      public void Rail(IReadOnlyList<Vector3> p,float start,float end,int k,bool grain=false) {
        const int n=12;
        for(int i=0;i<p.Count-1;i++) {
          Vector3 Tangent(int j)=>(p[Math.Min(j+1,p.Count-1)]-p[Math.Max(j-1,0)]).normalized;
          Vector3 Ring(int j,int a){
            float h=2*Mathf.PI*a/n;
            var t=Tangent(j);var f=Vector3.Cross(t,Mathf.Abs(Vector3.Dot(t,Vector3.forward))>.93f?Vector3.up:Vector3.forward).normalized;
            var g=Vector3.Cross(t,f).normalized;float r=Mathf.Lerp(start,end,j/(p.Count-1f));
            return p[j]+r*(f*Mathf.Cos(h)+g*Mathf.Sin(h));
          }
          for(int j=0;j<n;j++){var a=Ring(i,j);var b=Ring(i,j+1);var c=Ring(i+1,j+1);var d=Ring(i+1,j);
             Q(a,b,c,d,(a+b+c+d)*.25f-(p[i]+p[i+1])*.5f,grain&&j==3?3:k);}
        }
        // Both end faces meet an existing solid board or a joint in our other mesh sections.
      }
      public Mesh Save(string n){
        var m=new Mesh{name=n,indexFormat=v.Count>64000?IndexFormat.UInt32:IndexFormat.UInt16};
        m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ids.Length;
        for(int i=0;i<ids.Length;i++)m.SetTriangles(ids[i],i);
        m.RecalculateNormals();m.RecalculateBounds();
        string path=Dir+n+".asset";var former=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(former){EditorUtility.CopySerialized(m,former);UnityEngine.Object.DestroyImmediate(m);return former;}
        AssetDatabase.CreateAsset(m,path);return m;
      }
   }
   static Material M(string name,string col,Texture grain=null,float sh=.15f,float emiss=0){
      string p=Dir+name+".mat";var a=AssetDatabase.LoadAssetAtPath<Material>(p);
      if(!a){a=new Material(Shader.Find("Standard")){name=name};AssetDatabase.CreateAsset(a,p);}
      a.color=C(col);a.mainTexture=grain;a.SetFloat("_Glossiness",sh);
      if(emiss>0){a.EnableKeyword("_EMISSION");a.SetColor("_EmissionColor",C(col)*emiss);}
      EditorUtility.SetDirty(a);return a;
   }
   static T[] All<T>(UnityEngine.SceneManagement.Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
   static Transform Group(string n,Transform p){
      var t=new GameObject(n){layer=ModelCityBeyond.ArtLayer}.transform;t.SetParent(p,true);t.position=O;return t;
   }
   static MeshRenderer Put(string name,Transform parent,Section s,Material[] m,string file,bool cast=true){
      var t=Group(name,parent);t.gameObject.AddComponent<MeshFilter>().sharedMesh=s.Save(file);
      var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=m;
      r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=true;return r;
   }
   static Vector3[] Curve(int n,Func<float,Vector3> f)=>Enumerable.Range(0,n+1).Select(i=>f(i/(float)n)).ToArray();
   public static void Prepare(){
      const string name="P3V / pulled chair and a real lower work aisle";
      string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
      try{
        var scene=EditorSceneManager.OpenScene(SceneFile);var b=All<ModelCityBeyond>(scene).Single();var w=b.exactStudio.parent;
        Need(!w.Cast<Transform>().Any(t=>t.name==name),"start this movie pass from the prior linked scene, not a second overlay");
        var scope=w.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer R(string n)=>scope.Single(x=>x.name==n);
        var actualChair=R("Deep turned seat below the table height");
        var paper=R("One complete drawing folds over the actual worktable");
        var opening=R("Original red lintel remains the way back");
        var oldTable=b.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="SM_MC_L0_ToolSideShelf_Main");
        var oldDrawing=b.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="P3T return / P3R one foundation drawing across the actual three work stations");
        var six=w.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Outer carpenter pencil (same six opening meshes at 50x)").GetComponentsInChildren<MeshRenderer>(true);
        var important=new[]{actualChair,paper,opening,oldTable,oldDrawing,R("Moving door leaf, not a camera effect")}.Concat(six).ToArray();
        string Proof(MeshRenderer r)=>FormattableString.Invariant($"{r.name}|{r.enabled}|{r.transform.lossyScale:F6}|{r.bounds.min:F6}|{r.bounds.max:F6}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}");
        var stamp=important.Select(Proof).ToArray();Physics.SyncTransforms();var cs=All<Collider>(scene).Select(ColliderSig).ToArray();
        var mat=b.mat.GetComponent<MeshRenderer>();
        var physicalTop=L(mat);
        Need(Mathf.Abs(physicalTop.min.z+16.94f)<.03f&&Mathf.Abs(physicalTop.max.y+.24f)<.02f,"original continuous desk mat");
        float floor=L(R("Wide oak floor at the lower real scale")).max.y;
        Need(Mathf.Abs(floor+9.75f)<.02f,"use actual floor already under the stool");
        var seat=L(actualChair);Need(seat.min.z<-29.6f&&seat.max.y<-4.2f,"existing turned seat and legs");
        var root=Group(name,w);
        var oak=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q curled warm timber grain.asset");
        var earth=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset");
        Need(oak&&earth,"use actual existing daylight grain");
        var m=new[]{M("honeyed hornbeam visible in the end grain","ad8157",oak,.24f),
          M("dark sapele below the rubbed oak skin","654b38",oak,.19f),M("old dusty lime uprights in real light","a9a68e",earth,.12f,.018f),
          M("local smooth wood polished by the shoulder","c59768",oak,.30f),M("desaturated brick walk warm turns blue","788582",earth,.18f),
          M("darker mineral reveals around open arch","645f53",earth,.16f),M("linen washed madder at the fixed work ledge","965946",earth,.11f),
          M("canvas worn to bone at the leading edge","c7af8d",earth,.08f,.023f),M("aged bronze of the lower chair seam","76664b",null,.33f),
          M("room shade absorbed by the lowest mortar","444b48",earth,.12f)};
        var retired=new List<string>();
        void Retire(MeshRenderer r){
           Need(r.enabled&&!r.transform.IsChildOf(b.exactStudio)&&!r.GetComponent<Collider>()&&!important.Contains(r),"confirmed replaceable visual part "+r.name);
           r.enabled=false;retired.Add(r.name);
        }
        foreach(string oldName in new[]{
          "Massive enclosing desk top","Deep desk front apron","Desk rounded rubbed front nosing",
          "Longer lower near underside of the large desk","Rounded oak rim lower highlight","Long low cut mark under bench edge",
          "Further floor concrete cross section"
        }){var r=R(oldName);if(r.enabled)Retire(r);}
        var central=scope.Where(r=>r.enabled&&new[]{"Timber carrying real span down to the lower floor","Revealed wood edge in forward sunlight",
           "Column foot built into the workshop floor"}.Contains(r.name)&&L(r).center.x>2.8f&&L(r).center.x<6f&&L(r).center.z<-43f).ToArray();
        Need(central.Length==3,"only the three skins of the central old forward post");
        foreach(var r in central)Retire(r);
        foreach(var n0 in new[]{"Overlapping west work floor angles away from the post",
          "Oak cap of the west cabinet floor visible below the easel"}){
            var deck=R(n0);var bb=L(deck);
            Need(deck.enabled&&!deck.GetComponent<Collider>()&&Mathf.Abs(deck.transform.right.x)>.99f&&bb.max.x>-17f,
               "retire only the former visual overhang meeting the new arch at the old floor");
            float shorten=bb.max.x+18.46f;
            var tf=deck.transform;var sc=tf.localScale;
            tf.localScale=new Vector3(sc.x*(bb.size.x-shorten)/bb.size.x,sc.y,sc.z);
            tf.position-=Vector3.right*shorten*.5f;
        }
        // One actually continuous apron, well below the traversable surface and the original folded paper.
        var desk=new Section();
        desk.B(-28.70f,-.708f,-17.67f,26.12f,-.435f,21.36f,1,0,0);
        // The thin oiled top nose is physically beyond, never above, the original walkable mat.
        desk.B(-28.52f,-.432f,-17.635f,25.82f,-.251f,-16.948f,0,3,3);
        desk.B(-28.53f,-.470f,-17.710f,25.84f,-.423f,-17.43f,1,0,0);
        const float front=-17.69f;
        desk.B(-28.62f,-1.26f,-17.53f,26.05f,-.716f,-16.60f,1,0,3);
        desk.B(-28.09f,-2.57f,-17.18f,25.62f,-1.27f,-16.40f,1,0,0);
        for(int i=0;i<7;i++){
          float y=-.724f-i*.086f;
          desk.B(-28.48f,y-.027f,front+.019f*i,25.99f,y,front+.026f+.019f*i,i%2==0?0:1,3,0);
        }
        foreach(float x in new[]{-25.6f,18.9f}) {
          desk.B(x-1.49f,-2.63f,-17.02f,x+1.49f,-1.01f,-15.11f,1,0,3);
          desk.Rail(new[]{V(x,-3.05f,-15.8f),V(x,-4.29f,-14.7f),V(x,-5.12f,-13.8f)},.25f,.23f,0);
        }
        Put("P3V actual desk transverse edge and entablature under the fold",root,desk,m,"physical desk edge supported below the route");
        // The seat, bent ring and splayed old legs stay. Add only the back and its genuine joinery to the actual seat.
        var chair=new Section();
        var c=seat.center;
        Vector3 CP(float x,float y,float z)=>V(c.x+x,y,c.z+z);
        for(int k=-1;k<=1;k+=2) {
          chair.Rail(Curve(16,t=>CP(k*(2.02f+.50f*t-.19f*t*t),Mathf.Lerp(-4.50f,.76f,t),-1.47f-.82f*t+.14f*t*t)),.235f,.202f,0,true);
          chair.Rail(new[]{CP(k*2.02f,-4.61f,-1.47f),CP(k*2.07f,-4.21f,-1.52f)},.257f,.257f,8);
        }
        chair.Rail(Curve(43,t=>CP(Mathf.Lerp(-2.40f,2.40f,t),.70f+.63f*Mathf.Sin(t*Mathf.PI),-2.18f-.47f*Mathf.Sin(t*Mathf.PI))),.295f,.277f,0,true);
        chair.Rail(Curve(24,t=>CP(Mathf.Lerp(-2.18f,2.18f,t),-2.70f+.16f*Mathf.Sin(t*Mathf.PI),-1.72f-.42f*Mathf.Sin(t*Mathf.PI))),.155f,.152f,1);
        for(int j=-4;j<=4;j++){
           float x=j*.462f;
           float v=(x+2.40f)/4.80f;
           chair.Rail(Curve(15,t=>CP(x*(.86f+.17f*t),Mathf.Lerp(-4.30f,.68f+.65f*Mathf.Sin(v*Mathf.PI),t),
             Mathf.Lerp(-1.66f-.22f*Mathf.Cos(x),-2.22f-.43f*Mathf.Sin(v*Mathf.PI),t))),j==0?.168f:.107f,.099f,j==0?0:1);
        }
        var chairRenderer=Put("P3V bent oak back joins the single original turned seat",root,chair,m,"one identifiable chair grounded on the original stool");
        Need(L(chairRenderer).min.y<seat.max.y&&L(chairRenderer).min.z<seat.center.z,"back attaches to actual old seat");
        // Long lower passage under the real south casement. Asymmetric stone arch composes a negative space
        // at the far end, while the lifted side oak mezzanine remains to the right.
        var aisle=new Section();
        aisle.B(-18.16f,floor-.13f,-52.1f,13.38f,floor+.023f,-18.39f,9,4,5);
        float[] xs={-18.05f,-15.0f,-12.83f,-10.23f,-7.50f,-4.72f,-2.31f,.57f,3.35f,6.06f,8.56f,11.08f,13.30f};
        for(int i=0;i<xs.Length-1;i++)for(int j=0;j<14;j++){
          var z=-19.05f-j*2.26f-(i%3)*.55f;
          aisle.B(xs[i]+.027f,floor+.021f,z-2.192f,xs[i+1]-.021f,floor+.040f,z-.019f,9,(i+j*7)%12==0?5:4);
        }
        Put("P3V visible lower walking surface continues below the actual outside bench",root,aisle,m,"below the tabletop, continuous real planked and stoned floor");
        aisle=new Section();
        float l=-15.25f,rightArch=10.03f,n=-36.83f,f=-39.52f;
        aisle.B(l-3.03f,floor,f,l,17.35f,n,2,2,5);
        aisle.B(rightArch,floor,f,rightArch+2.95f,17.35f,n,2,2,5);
        foreach(float x in new[]{l-.43f,rightArch+.10f}) {
          aisle.B(x-.43f,floor-.02f,f-.35f,x+.80f,-8.61f,n+.43f,5,2,5);
          aisle.B(x-.20f,-8.61f,n-.21f,x+.47f,4.21f,n+.047f,5,2,0);
        }
        float Spring(float x)=>2.30f+9.65f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*x)),.76f)+.80f*x;
        const int count=44;
        for(int i=0;i<count;i++){
           float u=i/(float)count,v=(i+1f)/count;float x=Mathf.Lerp(l,rightArch,u),y=Mathf.Lerp(l,rightArch,v);
           float a=Spring(u),b0=Spring(v);
           aisle.Q(V(x,a,n),V(y,b0,n),V(y,17.35f,n),V(x,17.35f,n),Vector3.forward,2);
           aisle.Q(V(x,a,f),V(y,b0,f),V(y,17.35f,f),V(x,17.35f,f),Vector3.back,2);
           aisle.Q(V(x,a,f),V(y,b0,f),V(y,b0,n),V(x,a,n),Vector3.down,5);
           if(i%3!=1)aisle.Q(V(x,a,n+.028f),V(y,b0,n+.028f),V(y,b0+.26f,n+.028f),V(x,a+.26f,n+.028f),Vector3.forward,7);
        }
        aisle.B(-18.28f,17.35f,f-.12f,13.21f,18.04f,n+.14f,5,2,5);
        // Retain an actual seam at the attached right mezzanine edge, not a sheer grey slab in the eye line.
        aisle.B(11.02f,-7.635f,-32.57f,29.01f,-6.88f,-31.95f,1,0,3);
        aisle.B(11.04f,-7.77f,-32.08f,28.98f,-7.58f,-31.89f,3,0,1);
        Put("P3V continuous lower working aisle with an opening into the original south yard",root,aisle,m,"floor, actual light passage and deep side piers");
        // A hand has left a longer tracing under the side rail. Its lowest part is away from the eye line to the door.
        var cloth=new Section();
        Vector3 Cloth(float u,float v){
          float z=-34.93f-.39f*Mathf.Sin(2.2f*u)+.79f*v*v+.32f*Mathf.Sin(18*u+2*v)*v;
          float y=-2.05f-Mathf.Lerp(.07f,5.88f,v)+.12f*Mathf.Sin(u*20)*v;
          float x=-17.55f+5.44f*u+.31f*Mathf.Sin(v*2.5f)*u;
          return V(x,y,z);
        }
        for(int i=0;i<32;i++)for(int j=0;j<27;j++){
           float u=i/32f,v=j/27f,a=(i+1)/32f,z=(j+1)/27f;
           int col=(i<2||i>29||j>25)?7:6;
           var p=Cloth(u,v);var r0=Cloth(a,v);var t=Cloth(a,z);var g=Cloth(u,z);
           cloth.Q(p,r0,t,g,Vector3.forward,col);
           var dz=Vector3.back*.025f;cloth.Q(p+dz,r0+dz,t+dz,g+dz,Vector3.back,col);
        }
        cloth.Rail(new[]{V(-17.87f,-2.08f,-35.02f),V(-12.13f,-2.08f,-35.02f)},.176f,.176f,1);
        cloth.B(-18.21f,floor,-35.27f,-17.78f,-2.22f,-34.75f,1,0,3);
        Put("P3V one uncollected madder tracing hanging in the side bay",root,cloth,m,"used linen left below a real far work rail");
        var lamps=w.GetComponentsInChildren<Light>(true);
        var frontLight=lamps.Single(x=>x.name=="Daylight on the larger drawing desk beyond the doorway");
        Need(frontLight.cullingMask==(1<<ModelCityBeyond.ArtLayer),"confine parent studio daylight corrections to its own layer");
        frontLight.intensity*=.84f;
        var aisleLight=Group("P3V real south opening spills into the lower work aisle",root);
        aisleLight.position=O+V(-7.4f,6.36f,-44.8f);aisleLight.rotation=Quaternion.LookRotation(V(-3.9f,-8.9f,-26.1f)-(aisleLight.position-O));
        var light=aisleLight.gameObject.AddComponent<Light>();light.type=LightType.Spot;light.range=32f;light.intensity=1.32f;
        light.spotAngle=59;light.innerSpotAngle=40;light.color=C("f9e2ba");light.shadows=LightShadows.Soft;
        light.cullingMask=1<<ModelCityBeyond.ArtLayer;
        Physics.SyncTransforms();
        Need(important.Select(Proof).SequenceEqual(stamp)&&six.Length==6,"the opening actual table, drawing, chair seat, pencil and same old door all retain their actual mesh-pose");
        Need(cs.SequenceEqual(All<Collider>(scene).Select(ColliderSig)),"original collision or route altered");
        EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"linked scene not saved");
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(q,"p3v-room-seal.txt"),
          $"PASS: {cs.Length} original linked colliders identical. {retired.Count} audited non-colliding outer visual skins replaced. Actual opening table and marked sheet, actual original turned seat, 6 pencil components, parent paper and own red door preserved. The lower floor is at {floor:F2} in parent coordinates and joins the original south aperture; existing mat top remains {physicalTop.max.y:F2}.\n"+string.Join("\n",retired)+"\n");
        EditorApplication.Exit(0);
      }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(q,"p3v-room-failure.txt"),e.ToString());EditorApplication.Exit(73);}
   }
}
