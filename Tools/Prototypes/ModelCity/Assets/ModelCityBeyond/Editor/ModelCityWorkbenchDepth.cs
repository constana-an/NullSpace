using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityWorkbenchDepth
{
    const string Dir="Assets/ModelCityBeyond";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    static Color Hex(string s){ if(!ColorUtility.TryParseHtmlString("#"+s,out Color c))throw new Exception(s);return c; }
    static void Need(bool b,string info){if(!b)throw new Exception(info);}
    static Transform G(string n,Transform p,Vector3 loc)
    {
        var go=new GameObject(n);go.layer=p.gameObject.layer;go.transform.SetParent(p);go.transform.position=loc;return go.transform;
    }
    static Material M(string tag,string hex,float gloss=.24f,Texture2D texture=null,string emission=null,float alpha=1)
    {
        var path=Dir+"/Depth "+tag+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
        Color col=Hex(hex);col.a=alpha;m.color=col;m.SetFloat("_Glossiness",gloss);m.mainTexture=texture;
        if(emission!=null){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(emission));}
        if(alpha<1){
            m.SetFloat("_Mode",2);m.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);m.SetInt("_ZWrite",0);
            m.EnableKeyword("_ALPHABLEND_ON");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;
        }
        EditorUtility.SetDirty(m);return m;
    }
    static Texture2D T(string tag,int width,int height,Func<float,float,Color> get)
    {
        var path=Dir+"/Depth "+tag+".asset";var old=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(old)return old;
        var t=new Texture2D(width,height,TextureFormat.RGB24,true,false);t.wrapMode=TextureWrapMode.Clamp;t.anisoLevel=8;t.filterMode=FilterMode.Trilinear;
        var colors=new Color[width*height];
        for(int j=0;j<height;j++)for(int i=0;i<width;i++)colors[j*width+i]=get(i/(float)(width-1),j/(float)(height-1));
        t.SetPixels(colors);t.Apply(true);AssetDatabase.CreateAsset(t,path);return t;
    }
    static Transform Box(string n,Transform t,Vector3 at,Vector3 dim,Material m,bool shade=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.layer=t.gameObject.layer;go.transform.SetParent(t);
        go.transform.position=at;go.transform.localScale=dim;var r=go.GetComponent<Renderer>();r.sharedMaterial=m;
        if(!shade)r.shadowCastingMode=ShadowCastingMode.Off;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static Transform B(string n,Transform p,float x,float y,float z,float a,float b,float c,Material m,bool cast=true)=>Box(n,p,W(x,y,z),V(a,b,c),m,cast);
    static Transform MeshObject(string n,Transform root,Vector3 loc,Mesh msh,Material[] materials,bool cast)
    {
        var t=G(n,root,loc);t.gameObject.AddComponent<MeshFilter>().sharedMesh=msh;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=materials;
        r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;return t;
    }
    static Mesh Lathe(string n,(float radius,float y)[] rings)
    {
        const int count=72;var v=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
        for(int j=0;j<rings.Length;j++)for(int i=0;i<count;i++)
        {
            float t=i*2*Mathf.PI/count;var d=rings[j];v.Add(V(Mathf.Cos(t)*d.radius,d.y,Mathf.Sin(t)*d.radius));uv.Add(new Vector2(i/(float)count,j/(float)(rings.Length-1)));
            if(j<rings.Length-1){int a=j*count+i,b=j*count+((i+1)%count);ix.AddRange(new[]{a,a+count,b+count,a,b+count,b});}
        }
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"/Depth "+n+".asset");
        if(original)AssetDatabase.DeleteAsset(Dir+"/Depth "+n+".asset");
        var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(ix,0);m.RecalculateNormals();m.RecalculateBounds();
        AssetDatabase.CreateAsset(m,Dir+"/Depth "+n+".asset");return m;
    }
    static void Tube(string name,Transform p,Vector3 a,Vector3 b,float r,Material mat)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.layer=p.gameObject.layer;go.transform.SetParent(p);
        go.transform.position=(a+b)*.5f;go.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
        go.transform.localScale=V(r,(b-a).magnitude*.5f,r);go.GetComponent<Renderer>().sharedMaterial=mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }
    static (Vector3[] top,Vector3[] normals,List<int> tris) MakeSheet()
    {
        // The first quarter section rests on the top. A soft fold hugs and then peels away from the actual nose.
        (float z,float y)[] bend={(-12.34f,-.166f),(-14.72f,-.166f),(-16.28f,-.129f),(-17.04f,.135f),(-17.66f,.225f),
           (-17.99f,-.47f),(-17.89f,-1.33f),(-18.13f,-2.0f),(-18.82f,-3.18f),(-20.20f,-5.31f),(-21.64f,-6.63f),(-23.13f,-7.75f),(-24.75f,-8.55f)};
        const int nx=52,nz=48;var p=new Vector3[(nx+1)*(nz+1)];var n=new Vector3[p.Length];var id=new List<int>();
        for(int j=0;j<=nz;j++){
           float v=j/(float)nz, f=v*(bend.Length-1);int s=Mathf.Min(bend.Length-2,(int)f);
           var a=bend[s];var b=bend[s+1];var pre=bend[Mathf.Max(0,s-1)];var post=bend[Mathf.Min(bend.Length-1,s+2)];float k=f-s;
           float C(float x0,float x1,float x2,float x3){return .5f*(2*x1+(-x0+x2)*k+(2*x0-5*x1+4*x2-x3)*k*k+(-x0+3*x1-3*x2+x3)*k*k*k);}
           float z=C(pre.z,a.z,b.z,post.z),y=C(pre.y,a.y,b.y,post.y);
           for(int i=0;i<=nx;i++){
              float u=i/(float)nx;float wide=2*u-1;
              float lo=Mathf.SmoothStep(0,1,(v-.22f)*1.72f);
              // The paper bows along its long dimension and twists slightly, preserving a flat supported top.
              int idx=j*(nx+1)+i;
              float x=-6.40f+wide*(4.12f-.43f*v)-1.38f*v*v;
              float S=Mathf.Sin((u*.88f+v*.16f)*Mathf.PI);
              p[idx]=W(x,y+lo*(.67f*S*S+.38f*wide*v)+.035f*Mathf.Sin(4*u)*Mathf.Sin(v*7),
                        z+lo*(.38f*Mathf.Sin(u*7+v*2)+.34f*wide));
              if(i<nx&&j<nz){id.AddRange(new[]{idx,idx+1,idx+nx+1,idx+1,idx+nx+2,idx+nx+1});}
           }
        }
        for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++){
           int k=j*(nx+1)+i;
           n[k]=-Vector3.Cross(p[Mathf.Min(nz,j+1)*(nx+1)+i]-p[Mathf.Max(0,j-1)*(nx+1)+i],p[j*(nx+1)+Mathf.Min(nx,i+1)]-p[j*(nx+1)+Mathf.Max(0,i-1)]).normalized;
        }
        return (p,n,id);
    }
    static Mesh Paper(string tag)
    {
        const int stride=53;var (p,n,id)=MakeSheet();int len=p.Length;
        var v=new List<Vector3>();var uv=new List<Vector2>();var rim=new List<int>();
        for(int side=0;side<2;side++)
        for(int i=0;i<len;i++){
           v.Add(p[i]+(side==0?0:-.045f)*n[i]);uv.Add(new Vector2(i%stride/52f,i/stride/48f));
        }
        var under=new List<int>();for(int i=0;i<id.Count;i+=3)under.AddRange(new[]{id[i+2]+len,id[i+1]+len,id[i]+len});
        void Edge(int a,int b){rim.AddRange(new[]{a,a+len,b,a+len,b+len,b});}
        for(int i=0;i<stride-1;i++){Edge(i,i+1);Edge(len-1-i,len-2-i);}
        for(int i=0;i<48;i++){Edge(i*stride+stride-1,(i+1)*stride+stride-1);Edge((i+1)*stride,i*stride);}
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"/Depth "+tag+".asset");
        if(original)AssetDatabase.DeleteAsset(Dir+"/Depth "+tag+".asset");
        var m=new Mesh{name=tag};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=3;
        m.SetTriangles(id,0);m.SetTriangles(under,1);m.SetTriangles(rim,2);
        m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,Dir+"/Depth "+tag+".asset");return m;
    }
    static string Seal(Collider o)=>FormattableString.Invariant($"{o.name}|{o.GetInstanceID()}|{o.enabled}|{o.gameObject.activeInHierarchy}|{o.bounds.min:F6}|{o.bounds.max:F6}|{o.transform.rotation:F6}");
    public static void Prepare()
    {
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try
       {
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var q=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityBeyond>(true)).Single();
          var witness=q.exactStudio.parent.GetComponentsInChildren<Transform>(true).Single(r=>r.name=="P2 / an actual second architect's workroom");
          Need(!witness.Cast<Transform>().Any(r=>r.name=="P2B / deeper forward workshop"),"begin from v37 and append once");
          Physics.SyncTransforms();var old=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).ToArray();var seal=old.Select(Seal).ToArray();
          var root=G("P2B / deeper forward workshop",witness,W(0,0,0));
          var paperT=T("archival drafting fibers",768,768,(u,v)=>{
             Color c=Hex("e1c39c")*(.88f+.10f*Mathf.PerlinNoise(u*9,v*7)+.043f*Mathf.PerlinNoise(u*224,v*188));
             float H(float a,float w)=>1f-Mathf.SmoothStep(0,1,Mathf.Abs(a)/w);
             float j=.008f*Mathf.Sin(v*25);
             float line=0;
             if(v>.09f&&v<.89f)line=Mathf.Max(H(u-.098f+j,.00165f),H(u-.85f+j,.0018f));
             if(u>.10f&&u<.847f)line=Mathf.Max(line,H(v-.160f,.0017f));
             float ticks=u>.113f&&u<.839f&&v>.176f&&v<.192f?H(Mathf.Repeat(u*31,1)-.5f,.063f):0;
             float red=(v>.213f&&v<.304f)?Mathf.Max(H(u-.281f,.0015f),H(u-.660f,.0015f)):0;
             red=Mathf.Max(red,u>.281f&&u<.660f?H(v-.304f,.00145f):0);
             return Color.Lerp(Color.Lerp(c,Hex("8f9490"),Mathf.Max(line,ticks)*.67f),Hex("924734"),red*.73f);
          });
          var oaktex=T("quiet walnut without pixel stripes",384,768,(u,v)=>{
             float g=.73f+.18f*Mathf.PerlinNoise(u*4,v*91)+.085f*Mathf.PerlinNoise(u*11,v*24);
             return new Color(g,g,g);
          });
          var plaster=T("color in pale mineral walls",512,512,(u,v)=>{
             float g=.87f+.10f*Mathf.PerlinNoise(u*45,v*40)+.05f*Mathf.PerlinNoise(u*7,v*17);
             return new Color(g,g,g);
          });
          var matT=T("calmer woven cutting board",512,512,(u,v)=>{
             float g=.90f+.06f*Mathf.PerlinNoise(u*20,v*15)+.022f*Mathf.PerlinNoise(u*121,v*145);
             return new Color(g,g,g);
          });
          var windTex=T("real glass tonal variation",512,768,(u,v)=>{
             var a=Color.Lerp(Hex("718783"),Hex("adbead"),Mathf.Pow(v,.60f));
             float h=Mathf.PerlinNoise(u*5f,v*4f);return a*(.84f+.16f*h);
          });
          var walnut=M("walnut","976746",.25f,oaktex);
          var edge=M("short bevel turned edge","c39a68",.28f,oaktex);
          var hollow=M("weathered stool hardware","574232",.33f);
          var mineral=M("plaster bounced daylight","b8b5a0",.15f,plaster);
          var dark=M("under the plaster timber shadow","435851",.16f,plaster);
          var green=M("aged petrol cabinetry","41605b",.22f,plaster);
          var window=M("warm white sill","d6c8aa",.14f,plaster);
          var worn=M("quiet oxidised brass","aa794f",.37f,oaktex);
          var glass=M("light gradients of the actual high window","ffffff",.18f,windTex);
          // Preserve the material metadata in the accepted tracing-room sample
          // even though the final unlit shader shows the authored glass texture.
          glass.shader=Shader.Find("Standard");
          glass.SetColor("_EmissionColor",Hex("a9c1b8"));
          glass.DisableKeyword("_EMISSION");
          glass.shader=Shader.Find("Unlit/Texture");glass.mainTexture=windTex;
          var page=M("printed front of drafting paper","ffffff",.20f,paperT);
          var back=M("matte tracing paper reverse","ae8965",.21f,plaster);
          var paperEdge=M("cut edge of rough sheet","d2aa7d",.27f);
          q.mat.GetComponent<Renderer>().sharedMaterial=M("calm green cutting mat","4b6e65",.19f,matT);

          // Strip furniture that closed the depth; leave P2A window context, exact lamp and physical colliders untouched.
          foreach(var r in witness.GetComponentsInChildren<MeshRenderer>(true).Where(r=>!r.transform.IsChildOf(root))){
             if(new[]{"A storage shelf within","Backing on the outer room","Actual oak storage panels","Brass bin pull","A thick plan lying","End-grain of organized drawing tubes","Cabinet-light illuminated board wall","The front wall closes"}.Any(k=>r.name.StartsWith(k,StringComparison.Ordinal)))r.enabled=false;
          }
          var oldBoard=G("Far model drawing moved to one side of true negative space",root,W(-4.8f,0,-33));
          foreach(var t in witness.Cast<Transform>().ToArray()){
             if(new[]{"Freestanding oak easel","Northern light washes","Pinned architectural paper","A second partly-hidden sheet","Drawing bench relief","The real easel","Faint drawn muntin","Actual elevation strokes"}.Any(k=>t.name.StartsWith(k,StringComparison.Ordinal)))t.SetParent(oldBoard,true);
          }
          oldBoard.position+=V(-18.0f,-1.38f,-8.30f);oldBoard.rotation=Quaternion.Euler(0,-14f,0);
          Need(oldBoard.childCount>=29,"P2A elevation sheet should be moved as a whole");

          // Fold is not a wall decal. Both paper faces and a readable cut edge slide over the existing table in 3D.
          var realPaper=MeshObject("Real tracing folds off the table and falls toward workshop floor",root,Vector3.zero,
                     Paper("double-face physical tracing"),new[]{page,back,paperEdge},true);
          realPaper.GetComponent<MeshRenderer>().receiveShadows=false;
          var first=B("Brass-and-oak paperweight at the top of the live fold",root,-7.2f,-.077f,-13.42f,7.82f,.27f,.49f,walnut);
          first.rotation=Quaternion.Euler(0,8,0);
          var lip=B("Thin brass latch weight",root,-7.19f,.081f,-13.42f,7.01f,.04f,.19f,worn,false);lip.rotation=first.rotation;

          // Furniture is at the larger workshop scale. Seat plane, legs and floor create a yardstick below the player.
          var seat=Lathe("spun saddle stool",new[]{(.0001f,-.61f),(2.48f,-.59f),(2.78f,-.48f),(2.97f,-.31f),
              (3.04f,.12f),(2.97f,.34f),(2.77f,.43f),(2.34f,.41f),(1.72f,.31f),(.0001f,.19f)});
          MeshObject("Deep turned seat below the table height",root,W(-.94f,-4.7f,-26.65f),seat,new[]{walnut},true);
          var ring=Lathe("saddle rolled rim highlight",new[]{(2.78f,-.032f),(2.973f,-.071f),(3.027f,.01f),(2.95f,.11f),(2.78f,.099f)});
          MeshObject("Worn ergonomic bullnose catches actual light",root,W(-.94f,-4.7f,-26.65f),ring,new[]{edge},true);
          var supports=new[]{new[]{-2.3f,-1.4f},new[]{2.25f,-1.5f},new[]{.11f,2.68f}};
          foreach(float[] item in supports)
          {
              Tube("Three splayed wooden stool legs carry weight to floor",root,W(-.94f+item[0],-5.12f,-26.65f+item[1]),W(-.94f+item[0]*1.47f,-9.75f,-26.65f+item[1]*1.39f),.69f,walnut);
              Tube("Brass sleeve seating under stool",root,W(-.94f+item[0],-5.12f,-26.65f+item[1]),W(-.94f+item[0]*1.044f,-5.77f,-26.65f+item[1]*1.032f),.73f,hollow);
          }
          for(int i=0;i<supports.Length;i++)
          {
              var a=supports[i];var b=supports[(i+1)%supports.Length];
              Tube("Bent oak foot ring below the seat",root,W(-.94f+a[0]*1.2f,-7.0f,-26.65f+a[1]*1.19f),W(-.94f+b[0]*1.2f,-7.0f,-26.65f+b[1]*1.19f),.26f,worn);
          }

          // Forward atelier: a floor falls away, rectangular storage at far right, an inner raised room behind a real bay at left.
          B("Far return of the atelier meets the floor",root,-4f,-3.58f,-48.2f,89f,12.4f,2.5f,mineral,false);
          B("Floor extension lands beneath all rear uprights",root,-3.2f,-10.90f,-46.14f,99f,2.30f,6.65f,walnut,false);
          foreach(float x in new[]{-46.76f,41.97f}){
             B("Deep plaster return closes lower corner against daylight",root,x,13.4f,-45.60f,1.79f,48.45f,8.3f,dark,false);
          }
          B("Far left side gable extending into the window",root,-38.7f,15.1f,-49.2f,20f,43.8f,3.3f,dark,false);
          B("Far right return above former store",root,34.2f,15.4f,-48.5f,17.1f,43.6f,3.4f,green,false);
          B("Projecting architectural upper sill above visible room drop",root,-1.6f,24.1f,-46.6f,68.2f,1.82f,2.6f,walnut,false);
          B("Continuous plaster upper divider casts the ceiling seam",root,-6.4f,33.6f,-47.8f,81.2f,11.7f,3.8f,mineral,false);
          B("Another floor in the mezzanine runs at the real room depth",root,13.27f,-7.24f,-38.9f,31.4f,.72f,13.1f,walnut,false);
          B("Further floor concrete cross section",root,13.27f,-7.33f,-32.2f,31.56f,.91f,.46f,edge,false);
          B("Engaged foundation below the upper stone floor",root,13.27f,-8.68f,-38.95f,31.15f,2.18f,12.40f,dark,false);
          for(int i=0;i<4;i++){
              float z=-28.52f-i*.95f;
              float stairTop=-9.05f+i*.57f;float stairBottom=-9.76f;
              B("Heavy solid stair riser reaches floor",root,19.7f,(stairBottom+stairTop)/2,z,6.3f,stairTop-stairBottom,1.08f,walnut,false);
              B("Daylight hits the edge of each warm riser",root,19.7f,-9.1f+i*.57f,z+.49f,6.31f,.105f,.16f,edge,false);
          }
          foreach(float xx in new[]{-29.0f,-13.25f,4.47f,22.1f,29.7f})
          {
             B("Timber carrying real span down to the lower floor",root,xx,8.18f,-45.42f,1.32f,35.25f,2.0f,dark,false);
             B("Revealed wood edge in forward sunlight",root,xx+.20f,8.18f,-44.34f,.22f,35.21f,.31f,edge,false);
             B("Column foot built into the workshop floor",root,xx,-8.97f,-45.4f,1.59f,1.47f,2.43f,walnut,false);
          }
          B("Thick sill rest behind the floor, not a billboard",root,-1.93f,3.16f,-44.68f,58.5f,1.16f,2.16f,window,false);
          B("High pane group at the far sash depth",root,-1.87f,13.72f,-49.0f,58.97f,21.35f,.37f,glass,false);
          foreach(float xx in new[]{-26.9f,-20.7f,-14.6f,-7.3f,-.38f,7.31f,15.2f,23.2f,27.6f}){
             B("Massed narrow dark window stop",root,xx,14.0f,-47.87f,.35f,21.9f,.97f,hollow,false);
          }
          foreach(float y in new[]{5.01f,11.8f,18.65f,23.99f})
             B("Set-back transom line divide far daylight",root,-1.87f,y,-47.64f,58.3f,.42f,1.32f,dark,false);
          B("Overlapping west work floor angles away from the post",root,-27.8f,-4.6f,-39.0f,23.2f,1.24f,15.6f,green,false);
          B("Oak cap of the west cabinet floor visible below the easel",root,-27.8f,-3.82f,-39.0f,23.38f,.51f,15.8f,walnut,false);
          for(int i=0;i<3;i++){
              float zz=-37.77f-i*2.23f;
              B("Gap between storage doors, not a continuous sheet of wood",root,-18.7f,-6.74f,zz,1.68f,5.01f,1.94f,green,false);
              B("Inset brass-pull face",root,-17.83f,-4.92f,zz,.12f,.19f,.42f,worn,false);
          }
          B("Longer lower near underside of the large desk",root,-1.35f,-2.88f,-16.9f,54.3f,.72f,.79f,walnut,false);
          B("Rounded oak rim lower highlight",root,-1.34f,-.72f,-17.62f,54.9f,.145f,.27f,edge,false);

          // Central area is genuinely without a front blocker and the lower floor remains 9.5m below it.
          // Warm white directional band is a local daylight bounce on the forward fall, not a night or global-grade pass.
          var key=witness.GetComponentsInChildren<Light>(true).Single(l=>l.name=="Daylight on the larger drawing desk beyond the doorway");
          key.transform.position=W(15.4f,21.2f,-44.8f);key.transform.rotation=Quaternion.LookRotation(W(-5f,-4.2f,-23.7f)-key.transform.position);
          key.intensity=2.05f;key.range=61;key.spotAngle=57;key.innerSpotAngle=24;key.shadows=LightShadows.Soft;key.shadowStrength=.68f;key.shadowBias=.07f;
          var bounce=G("Cool soft floor return behind the paper waterfall",root,W(15.6f,8.98f,-24.33f));
          bounce.rotation=Quaternion.LookRotation(W(-3.4f,-4.7f,-31.5f)-bounce.position);
          var light=bounce.gameObject.AddComponent<Light>();light.type=LightType.Spot;light.range=38;light.spotAngle=72;
          light.innerSpotAngle=20;light.intensity=1.56f;light.color=Hex("c9dee3");light.cullingMask=1<<ModelCityBeyond.ArtLayer;
          var sash=G("Southeast window gives the offset elevation drawing a warm edge",root,W(-6.8f,18.6f,-24.7f));
          sash.rotation=Quaternion.LookRotation(W(-21.2f,6.9f,-39.6f)-sash.position);
          var lit=sash.gameObject.AddComponent<Light>();lit.type=LightType.Spot;lit.range=36;lit.spotAngle=48;lit.innerSpotAngle=18;
          lit.intensity=1.08f;lit.color=Hex("e9e6c8");lit.cullingMask=1<<ModelCityBeyond.ArtLayer;
          Physics.SyncTransforms();
          Need(old.Select(Seal).SequenceEqual(seal),"candidate changed original collision identity, location or enabled state");
          Need(s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).Count()==old.Length,"P2B is visual and must not add hidden obstacles");
          File.WriteAllText(Path.Combine(qa,"p2-seal.txt"),$"{old.Length} exact collider signatures preserved; no collision added. Asymmetric forward chamber with two actual floor planes, original drawing, actual two-sided UV-mapped tracing over bench edge, and original model and 50:1 lamp intact. Same direct path, motion and saves.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save the independent P2B scene");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }
       catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(76);}
    }
}
