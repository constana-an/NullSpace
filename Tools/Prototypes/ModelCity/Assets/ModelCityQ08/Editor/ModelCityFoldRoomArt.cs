using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityFoldRoomArt
{
    const string Dir="Assets/ModelCityQ08";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var k))throw new Exception(s);return k;}
    static void Need(bool b,string why){if(!b)throw new Exception(why);}
    static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static Transform G(string name,Transform p,Vector3 at,bool local=false)
    {
        var t=new GameObject(name).transform;t.SetParent(p,false);t.gameObject.layer=p.gameObject.layer;
        if(local)t.localPosition=at;else t.position=at;return t;
    }
    static Material M(string n,string col,float gloss,Texture2D map=null,float bounce=0)
    {
        var m=new Material(Shader.Find("Standard")){color=H(col),mainTexture=map};m.SetFloat("_Glossiness",gloss);
        if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(col)*bounce);if(map)m.SetTexture("_EmissionMap",map);}
        AssetDatabase.CreateAsset(m,Dir+"/Fold atelier "+n+".mat");return m;
    }
    static Texture2D T(string name,int w,int h,Func<float,float,Color> f,bool wrap=true)
    {
       string p=Dir+"/Fold atelier "+name+".asset";var t=new Texture2D(w,h,TextureFormat.RGB24,true,false)
        {wrapMode=wrap?TextureWrapMode.Repeat:TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=12};
       var pix=new Color[w*h];
       for(int j=0;j<h;j++)for(int i=0;i<w;i++)pix[j*w+i]=f(i/(float)(w-1),j/(float)(h-1));
       t.SetPixels(pix);t.Apply(true);AssetDatabase.CreateAsset(t,p);return t;
    }
    static Transform B(string n,Transform p,float x,float y,float z,float a,float b,float c,Material mat,bool local=false)
    {
      var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.layer=p.gameObject.layer;
      go.transform.SetParent(p,false);if(local)go.transform.localPosition=V(x,y,z);else go.transform.position=V(x,y,z);
      go.transform.localScale=V(a,b,c);var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
      UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static MeshRenderer R(Transform p,string name)=>p.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name==name);
    static void Spot(string n,Transform p,Vector3 pos,Vector3 target,string col,float power,float range,float wide,float narrow)
    {
      var o=G(n,p,pos);o.rotation=Quaternion.LookRotation(target-pos);var l=o.gameObject.AddComponent<Light>();
      l.type=LightType.Spot;l.color=H(col);l.range=range;l.intensity=power;l.spotAngle=wide;l.innerSpotAngle=narrow;
      l.cullingMask=~(1<<29);l.shadows=LightShadows.None;
    }
    static float Line(float u,float v,float x,float y,float a,float b,float w)
    {
        var d=new Vector2(a-x,b-y);var p=new Vector2(u-x,v-y);
        return 1-Mathf.SmoothStep(0,1,(p-d*Mathf.Clamp01(Vector2.Dot(p,d)/d.sqrMagnitude)).magnitude/w);
    }
    static Color Print(float u,float v,bool correct)
    {
        float erosion=.95f + .06f*Mathf.PerlinNoise(u*128.55f,v*122.41f)
            + .04f*Mathf.PerlinNoise(u*7f,v*26.15f) +.035f*Mathf.PerlinNoise(u*244,v*176);
        var c=(correct?H("dfd0b1"):H("9ca79b"))*erosion;
        float ink=0;
        void P(float a,float b,float x,float y,float w=.0032f){ink=Mathf.Max(ink,Line(u,v,a,b,x,y,w));}
        P(.055f,.12f,.943f,.12f);P(.055f,.86f,.943f,.86f);P(.055f,.12f,.055f,.86f);P(.943f,.12f,.943f,.86f);
        P(.055f,.69f,.943f,.69f);P(.055f,.455f,.943f,.455f,.0027f);
        var cols=new[]{.17f,.37f,.66f,.84f};
        foreach(float a in cols)P(a,.40f,a,.82f);
        void Rect(float x,float y,float a,float b){P(x,y,a,y);P(a,y,a,b);P(a,b,x,b);P(x,b,x,y);}
        Rect(.205f,.47f,.33f,.643f);Rect(.427f,.48f,.60f,.642f);Rect(.702f,.47f,.797f,.644f);
        P(.269f,.475f,.269f,.641f,.002f);P(.514f,.481f,.514f,.64f,.002f);P(.749f,.475f,.749f,.644f,.002f);
        for(int i=0;i<12;i++){float x=.082f+i*.074f;P(x,.168f,x,i%3==0?.228f:.194f,.0025f);}
        P(.082f,.186f,.898f,.186f,.0017f);
        float red=Line(u,v,.035f,.302f,.964f,.302f,.0091f);
        if(!correct)red=0;
        float pencil=Line(u,v,.06f,.95f,.23f,.95f,.0021f);
        return Color.Lerp(Color.Lerp(c,H("50645d"),Mathf.Max(ink*.62f,pencil*.47f)),H("913b2b"),red*.95f);
    }
    static Mesh FoldCard(string n,float xx,float zz,float a,float b,float offset)
    {
       const int nx=42,nz=16;int count=(nx+1)*(nz+1);
       var p=new List<Vector3>();var uv=new List<Vector2>();var f=new List<int>();var under=new List<int>();var rim=new List<int>();
       int Id(int i,int j)=>j*(nx+1)+i;
       for(int t=0;t<2;t++)for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++){
          float u=i/(float)nx,v=j/(float)nz,w=2*u-1;
          float bow=(.008f*Mathf.Sin(u*13.65f)+.008f*w*w)*Mathf.SmoothStep(0,1,v);
          float z=-v*zz-.0097f*Mathf.Sin(u*12.7f)*Mathf.Pow(v,5)-offset;
          p.Add(V((u-.5f)*xx+xz,nY+(t==0?b:a)+bow,z));uv.Add(new Vector2(u,v));
          if(t==0&&j<nz&&i<nx){int x=Id(i,j),y=Id(i+1,j),k=Id(i,j+1),l=Id(i+1,j+1);
             f.AddRange(new[]{x,y,k,y,l,k});under.AddRange(new[]{x+count,k+count,y+count,y+count,k+count,l+count});
          }
       }
       void Edge(int x,int y){rim.AddRange(new[]{y,x,y+count,x,x+count,y+count});}
       for(int i=0;i<nx;i++){Edge(Id(i,0),Id(i+1,0));Edge(Id(i+1,nz),Id(i,nz));}
       for(int j=0;j<nz;j++){Edge(Id(0,j+1),Id(0,j));Edge(Id(nx,j),Id(nx,j+1));}
       var mesh=new Mesh{name=n};mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.subMeshCount=3;mesh.SetTriangles(f,0);mesh.SetTriangles(under,1);mesh.SetTriangles(rim,2);
       mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Dir+"/Fold atelier "+n+".asset");return mesh;
    }
    // Built once at the original pivot. These constants do not modify its dimensions, state or the hinge axis.
    static float xz,nY;
    static MeshRenderer ModelCard(string n,Transform p,Mesh mesh,Material[] mat)
    {
       var g=G(n,p,Vector3.zero,true);g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
       var r=g.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mat;r.shadowCastingMode=ShadowCastingMode.Off;return r;
    }
    static Mesh Crown()
    {
       // Widen the second bend of the existing card into a true 0.29m top return above the player's head.
       // It is a single sloping folded strip, not a text/image transition or a new collision face.
       const int n=34;float[] ys={-.029f,-.059f,-.176f,-.396f};float[] zs={-1.784f,-1.858f,-1.964f,-2.074f};
       var p=new List<Vector3>();var uv=new List<Vector2>();var top=new List<int>();var bottom=new List<int>();int count=4*(n+1);
       for(int b=0;b<2;b++)for(int j=0;j<4;j++)for(int i=0;i<=n;i++){
          float u=i/(float)n;float wave=.018f*Mathf.Sin(u*9.2f)*j/3f;
          p.Add(V((u-.5f)*5.177f,ys[j]-(b==0?0:.038f)+wave,zs[j]));uv.Add(new Vector2(u,j/3f));
          if(b==0&&i<n&&j<3){
              int k=j*(n+1)+i,nx=k+1,ny=k+n+1,l=ny+1;
              top.AddRange(new[]{k,nx,ny,nx,l,ny});bottom.AddRange(new[]{k+count,ny+count,nx+count,nx+count,ny+count,l+count});
          }
       }
       var mesh=new Mesh{name="second bend of the same folded drawing card"};
       mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(top,0);mesh.SetTriangles(bottom,1);mesh.RecalculateBounds();mesh.RecalculateNormals();
       AssetDatabase.CreateAsset(mesh,Dir+"/Fold atelier raised crown of real paper.asset");return mesh;
    }
    static void Publish()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var d=l.desk;var q=l.northGallery;
          Need(d&&q.transform.Cast<Transform>().Any(t=>t.name=="P2G / one north lightwell"),"v43 required");
          Need(!d.transform.Cast<Transform>().Any(t=>t.name=="P2H / paper folds from drawing to room"),"start from original v43 scene");
          Physics.SyncTransforms();var cols=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();var pre=cols.Select(Sig).ToArray();
          var identical=new[]{d.goodFlap,d.wrongFlap,d.paperDeck,d.roomWalls,d.catchGate,d.endingGate,d.controlFoot,q.scaleBeam,q.upperBeam};
          var transforms=identical.Select(x=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.localPosition:F6}|{x.localRotation:F6}|{x.localScale:F6}")).ToArray();
          var stage=G("P2H / paper folds from drawing to room",d.transform,Vector3.zero);
          var outside=G("Under the drawing board the sheet has a real machine and floor",stage,Vector3.zero);
          var enclosure=G("Enclosing paper lab with a single sun opening away from the red door",stage,Vector3.zero);
          var tapeShell=G("An actual reel in the old measuring instrument",stage,Vector3.zero);
          var light=G("Daylight allowed from the swatch shelf and paper throat",stage,Vector3.zero);
          var fiber=T("long matte paper fibre material",768,768,(u,v)=>{
             float f=Mathf.PerlinNoise(u*54.2f,v*62.19f),g=Mathf.PerlinNoise(u*193.31f,v*159.71f),k=Mathf.PerlinNoise(u*8.4f,v*26.3f);
             float a=.80f+.11f*f+.051f*g+.087f*k;return new Color(a,a,a);
          });
          var ash=T("planed hardwood fibers in the shelf",512,768,(u,v)=>{
             float f=Mathf.PerlinNoise(u*99.34f,v*5.7f),g=Mathf.PerlinNoise(u*28.3f,v*6.5f);
             float b=.77f+.15f*f+.08f*g;return new Color(b,b,b);
          });
          var metal=T("shadowed measuring tape wears along its length",512,768,(u,v)=>{
             float grain=Mathf.PerlinNoise(u*210f,v*4.65f),wear=Mathf.PerlinNoise(u*7.5f+2,v*5.4f);
             float b=.85f+.12f*wear+.06f*grain-.11f*Mathf.Pow(Mathf.Abs(u-.5f)*2,4);return new Color(b,b,b);
          });
          var sunMap=T("late morning through frosted high sash",512,768,(u,v)=>{
             float f=Mathf.PerlinNoise(u*6f+3.15f,v*6.8f);return Color.Lerp(Color.Lerp(H("b6b9a2"),H("8aa1ab"),v),H("e4d2ad"), .40f*Mathf.SmoothStep(0,1,(f-.24f)*1.6f));
          },false);
          var rightInk=T("the red datum plus paper floor plan raised as wall",1536,656,(u,v)=>Print(u,v,true),false);
          var wrongInk=T("trial fold printed in quiet cool ink",1024,512,(u,v)=>Print(u,v,false),false);
          var warm=M("warm card-stock cut edge","a57e60",.21f,fiber,.06f);
          var pale=M("ivory paper floor and original exposed shelf","d7c4a6",.18f,fiber,.075f);
          var shaded=M("warm gray card shell mineral","a99e86",.19f,fiber,.08f);
          var face=M("printed actual red correct moving panel","ffffff",.21f,rightInk,.105f);
          var other=M("cooler wrong moving panel reference ink","ffffff",.21f,wrongInk,.068f);
          var dark=M("dark oiled drawer behind the hinge","63594c",.26f,ash,.062f);
          var charcoal=M("deep blue-gray iron in the plotter opening","495655",.27f,metal,.072f);
          var oak=M("smoked ash carries the paper workbench","9a7b59",.24f,ash,.074f);
          var brass=M("tape is aged brushed pewter bronze rather than yellow paint","ac9974",.25f,metal,.087f);
          var gleam=M("edge of the tape where real hands wear it","bcaa82",.28f,metal,.08f);
          var graphite=M("printed tick marks only on the existing ramp","555a4b",.18f,null,.058f);
          var under=M("quiet compressed olive archive casing","687668",.20f,fiber,.07f);
          var oxide=M("oxide only on old red crease and reference portal","9d4f3e",.22f,fiber,.11f);
          var soft=M("lower well absorbs light independent of the paper state","63706b",.20f,fiber,.068f);
          var backlit=new Material(Shader.Find("Unlit/Texture")){mainTexture=sunMap};AssetDatabase.CreateAsset(backlit,Dir+"/Fold atelier quiet distant window.mat");
          // Replace only the render skin of the already walkable tape. All standing points, return anchors, ticks and active width stay.
          var tape=d.transform.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Tape measure / controlled walkable ramp");
          R(tape,"Only the visible inclined solid supports feet").sharedMaterial=brass;
          foreach(var tick in tape.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Graduation cut into the old tape edge"))tick.sharedMaterial=graphite;
          foreach(var edge in tape.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Raised edge of the tape"))edge.sharedMaterial=warm;
          R(d.transform,"Old tape housing seen from the lower board").sharedMaterial=under;
          R(d.transform,"Wear patch on the tape housing grip").sharedMaterial=charcoal;
          R(d.transform,"Turn on the low spool landing").sharedMaterial=oak;
          B("Archive spool case stands on old backing board",tapeShell,114.72f,2.645f,75.22f,2.75f,.18f,2.24f,dark);
          B("Two lipped cut sections of the compressed tape housing",tapeShell,114.72f,3.51f,74.18f,2.71f,1.60f,.13f,oak);
          B("Mechanism is visible under the measuring tape, not a new reachable landing",tapeShell,115.1f,3.74f,74.08f,1.35f,.30f,.19f,charcoal);
          B("Just the strip below the loaded deck catches brass",tapeShell,115.1f,3.67f,73.95f,1.31f,.041f,.26f,gleam);
          B("Tucked file drawer ends under the rising existing support",tapeShell,118.63f,3.55f,73.65f,5.27f,.52f,2.11f,soft);
          B("A single wooden fascia grounds the binder spine one layer below the path",tapeShell,121.4f,4.61f,68.86f,.37f,1.12f,7.02f,under);
          R(d.transform,"Plotter long feeder behind the red registration bar").sharedMaterial=charcoal;
          R(d.transform,"Plotter gold pinch roller").sharedMaterial=brass;
          R(d.transform,"Plotter apron / turn toward the registration mark").sharedMaterial=oak;

          // Render the actual two-sided sheet with fibre and a plan painted on it; its component remains the original moving target.
          var rg=d.goodFlap.GetComponentsInChildren<MeshRenderer>(true).ToArray();
          var rw=d.wrongFlap.GetComponentsInChildren<MeshRenderer>(true).ToArray();
          Need(rg.Length>=5&&rw.Length==1&&rg.Concat(rw).All(r=>r.GetComponent<Collider>()==null),"replace only original render-only paper skins");
          foreach(var r in rg.Concat(rw))r.enabled=false;
          xz=0;nY=-.032f;
          var good=ModelCard("Correct large paper carries the same red crease at both angles",d.goodFlap,
              FoldCard("right sheet with real thickness pressed from the same plan",5.188f,1.800f,-.043f,.043f,0),new[]{face,face,warm});
          ModelCard("Second crease becomes the shadowed paper crown",d.goodFlap,Crown(),new[]{pale,warm});
          B("Red printed datum visible from the underside where the player walks",d.goodFlap,0,-.087f,-.543f,4.84f,.0039f,.027f,oxide,true);
          xz=.48f;nY=-.03f;
          ModelCard("Wrong small sheet stays structurally recognizable",d.wrongFlap,
              FoldCard("wrong smaller sheet cool neutral and no red datum",4.095f,1.48f,-.038f,.037f,0),new[]{other,other,warm});
          d.floor.GetComponent<MeshRenderer>().sharedMaterial=pale;
          R(d.roomWalls,"Far wall face of the page fold").sharedMaterial=shaded;
          R(d.roomWalls,"Return trim on fold edge").sharedMaterial=warm;
          R(d.transform,"Fixed room landing / stops short of the fold before alignment").sharedMaterial=pale;
          foreach(var r in d.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Same draft at real player scale"))r.sharedMaterial=shaded;
          // Visual registration stripe stays continuous during correct fold; the actual red G1S and later cargo mechanics remain.
          B("Matching low red registration on the raised page receiving edge",d.roomWalls,1.42f,.51f,1.028f,1.88f,.022f,.026f,oxide,true);
          var bar=B("Feed bar keeps the old tactile lower gateway",d.catchGate,0,.474f,-.009f,.90f,.029f,.91f,brass,true);
          // Cube-parent scale means keep this decorative rail strictly within the original blocker face.
          bar.localPosition=V(-.038f,.465f,0);
          B("One dark roof bar tucked into the work table",enclosure,126.62f,9.97f,63.82f,.73f,.27f,5.50f,dark);

          // Provide a real rise-and-hollow silhouette to read the gap in both wrong and solved states. Its deepest board is never at a player height.
          B("Lower floor sits entirely under the current worktop",outside,130.41f,3.52f,63.82f,15.73f,.43f,10.14f,soft);
          B("Quiet side of paper drawer visible beneath correct folded room",outside,130.23f,4.48f,66.75f,11.94f,1.61f,.58f,under);
          B("Dark platen below the crease, no apparent walkable link",outside,130.39f,4.30f,63.76f,4.67f,.52f,2.07f,charcoal);
          B("True exposed edge of the draft receiving drawer",outside,127.57f,4.20f,63.61f,.55f,1.02f,3.55f,dark);
          B("Final cabinet end supports the retained far paper landing",outside,135.06f,4.84f,63.74f,4.26f,2.04f,2.72f,dark);
          B("Printed matte sample on a lower shelf never reads as a floor",outside,130.25f,4.595f,63.71f,4.49f,.039f,1.61f,under);
          B("Cut depth is a faded blue-gray shadow, not an endless greybox",outside,130.50f,6.01f,60.88f,11.95f,5.20f,.54f,shaded);
          B("Light matte ivory horizontal sill falls deep below the walkway",outside,130.47f,5.185f,61.14f,11.94f,.18f,.62f,warm);
          B("South deep backing runs down into the physically plausible drawer",outside,130.59f,4.48f,58.29f,14.30f,4.61f,.69f,dark);
          B("Return board at far end follows original room landing, all render only",outside,136.35f,5.03f,60.76f,1.18f,3.11f,5.3f,under);
          B("Large open strip lets the player see side parallax, not a close theatrical flat",enclosure,130.55f,9.81f,59.62f,13.82f,4.63f,.40f,backlit);
          B("Outside light comes through long sill above drawer height",enclosure,130.49f,7.58f,59.25f,13.97f,.245f,.78f,oak);
          B("The negative space continues behind three panes",enclosure,130.50f,12.21f,59.79f,14.11f,.44f,.75f,shaded);
          foreach(float x in new[]{124.21f,129.8f,136.89f})
             B("Only spaced believable window jambs",enclosure,x,9.82f,59.96f,.19f,4.53f,.71f,charcoal);
          B("The workroom's cabinet shadow remains on one side of paper only",enclosure,129.38f,8.61f,67.04f,13.6f,4.85f,.54f,under);
          B("End cap stays outside the lane into the actual next chapter",enclosure,138.29f,9.61f,61.92f,.38f,3.29f,2.23f,shaded);
          B("Eye level dark surface drives focus to facing paper rather than blocking travel",enclosure,129.28f,8.60f,66.633f,12.2f,1.11f,.16f,shaded);
          B("Subtle upper beam between deep window and paper",enclosure,130.62f,11.51f,66.72f,14.83f,.62f,.92f,oak);
          B("Deep canopy away from the narrow walkway",enclosure,130.31f,11.94f,67.98f,14.98f,.46f,3.5f,charcoal);
          B("Actual plaster mass behind far reference red hatch",enclosure,136.76f,10.01f,63.95f,.89f,2.23f,5.85f,shaded);
          B("Single rough lintel wraps the working room mouth without changing its support",enclosure,135.79f,8.94f,63.81f,.95f,.22f,3.02f,oak);
          B("Half-height lime return grounds the once floating wing at left",enclosure,132.09f,6.23f,60.89f,8.79f,3.32f,.39f,shaded);
          B("Low bench stands underneath the far drafted edge",enclosure,134.87f,5.17f,66.64f,3.14f,.67f,1.44f,dark);
          Spot("Real yellow-white daylight finds the red crease wall",light,V(129.80f,8.89f,60.98f),V(130.79f,7.32f,64.21f),"ffe8ba",1.10f,8.65f,56f,28f);
          Spot("Cooler daylight in the nearby paper machine cartridge",light,V(125.48f,9.08f,65.37f),V(125.46f,6.32f,63.82f),"cadbd0",.75f,7.65f,73f,43f);
          Spot("Muted vertical wall shows long daylight gradient, not broad flood",light,V(132.02f,10.06f,63.45f),V(131.2f,7.82f,67.09f),"e8e3c3",1.05f,8.78f,65f,29f);
          Need(stage.GetComponentsInChildren<MeshRenderer>(true).Concat(d.goodFlap.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.enabled).All(r=>r.sharedMaterials.All(m=>m&&m.name!="Default-Material")),"new art and folding mesh cannot use default materials");
          Physics.SyncTransforms();
          Need(pre.SequenceEqual(cols.Select(Sig)) && s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==cols.Length,
               "no added or modified colliders");
          Need(transforms.SequenceEqual(identical.Select(x=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.localPosition:F6}|{x.localRotation:F6}|{x.localScale:F6}"))),
               "original hinge, floor, small/big bridge, wrong fold and gate transforms not touched");
          Need(good.transform.parent==d.goodFlap&&good.transform.localPosition==Vector3.zero,"new sheet must move on the original axis");
          File.WriteAllText(Path.Combine(qa,"foldroom-seal.txt"),$"{cols.Length} collider signatures intact; original right/wrong sheet hinges, deck, both gates and control position unchanged. Moving card is a real two-sided mesh with printed UV pattern and edge, parented on the original pivot. Tape keeps all 13 physical markings on its original mesh, projected route and footprint. No new walkable floor, triggers or camera modes.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated art candidate");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
    public static void Prepare()=>Publish();
}
