using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCanyonWorkshopHorizon
{
    const string D="Assets/ModelCityP0/Hero/P3C ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static Color H(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
    static void Need(bool ok,string cause){if(!ok)throw new Exception(cause);}
    static string Seal(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static Transform G(string n, Transform p,Vector3 at)
    {
       var t=new GameObject(n).transform;t.SetParent(p,true);t.position=at;t.gameObject.layer=p.gameObject.layer;return t;
    }
    static Material Mat(string name,string value,float lit=.06f,float gloss=.17f,Texture2D tex=null)
    {
       var m=new Material(Shader.Find("Standard")){color=H(value),mainTexture=tex};
       m.SetFloat("_Glossiness",gloss);
       if(lit>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(value)*lit);if(tex)m.SetTexture("_EmissionMap",tex);}
       AssetDatabase.CreateAsset(m,D+name+".mat");return m;
    }
    static Material Unlit(string name,string value,Texture2D t=null)
    {
       var m=new Material(Shader.Find(t?"Unlit/Texture":"Unlit/Color")){color=H(value),mainTexture=t};
       AssetDatabase.CreateAsset(m,D+name+".mat");return m;
    }
    static Renderer Render(string n,Transform p,Mesh mesh,Vector3 at,Vector3 scale,Material[] mats)
    {
       var o=G(n,p,at);o.localScale=scale;o.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
       var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
       // A remote scenic extension must not change the direct light / shadow over the playable board.
       r.shadowCastingMode=ShadowCastingMode.Off;return r;
    }
    static Mesh unitBlock, unitRound;
    static Mesh Primitive(PrimitiveType type)
    {
       var o=GameObject.CreatePrimitive(type);var m=o.GetComponent<MeshFilter>().sharedMesh;
       UnityEngine.Object.DestroyImmediate(o);return m;
    }
    static Transform B(string n,Transform p,Vector3 at,Vector3 size,Material m)
       =>Render(n,p,unitBlock,at,size,new[]{m}).transform;
    static Transform Rod(string n,Transform p,Vector3 a,Vector3 b,float d,Material m)
    {
       var t=Render(n,p,unitRound,(a+b)*.5f,V(d,(b-a).magnitude*.50f,d),new[]{m}).transform;
       t.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);return t;
    }
    class Geo
    {
       readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] t;
       public Geo(int n){t=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
       public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,bool both=true,Vector2[] texture=null)
       {
          int k=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(texture??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
          t[m].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
          if(both)Q(d,c,b,a,m,false,texture?.Reverse().ToArray());
       }
       public Mesh Save(string n)
       {
          var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=t.Length;
          for(int i=0;i<t.Length;i++)m.SetTriangles(t[i],i);
          m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,D+n+".asset");return m;
       }
    }
    static Texture2D Surface(string n,bool fibrous,bool sky=false)
    {
       var t=new Texture2D(512,384,TextureFormat.RGB24,true,false){name=n,filterMode=FilterMode.Trilinear,anisoLevel=4};
       var data=new Color[t.width*t.height];
       for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++)
       {
          float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
          if(sky){
             var c=Color.Lerp(H("a8b7b5"),H("8fa9b7"),Mathf.SmoothStep(.03f,1,v));
             float cloud=1+.100f*Mathf.Pow(Mathf.PerlinNoise(u*7.3f,v*5.1f),1.6f)+.05f*Mathf.PerlinNoise(u*91.0f,v*79);
             data[j*t.width+i]=c*cloud;
          }else{
             float u1=Mathf.PerlinNoise(u*(fibrous?149f:10.7f)+Mathf.PerlinNoise(v*6.1f,u*3f)*.48f,v*(fibrous?6.4f:26.6f));
             float tone=.66f+.19f*u1+.105f*Mathf.PerlinNoise(u*5.9f,v*6.7f)+.042f*Mathf.PerlinNoise(u*125f,v*91f);
             data[j*t.width+i]=new Color(tone,tone,tone);
          }
       }
       t.SetPixels(data);t.Apply(true);AssetDatabase.CreateAsset(t,D+n+".asset");return t;
    }
    static Mesh Draft()
    {
       var m=new Geo(5);
       // One tilting drawing board, its flexible sheet held by a visibly heavy clip.
       Vector3 At(float x,float z,float height)=>V(x,1.4f+x*.47f+height,z);
       var a=At(0,0,0);var b=At(0,31,0);var c=At(19,31,0);var d=At(19,0,0);
       m.Q(a,b,c,d,0);m.Q(a,b,b-Vector3.up*.55f,a-Vector3.up*.55f,1);
       m.Q(a,d,d-Vector3.up*.52f,a-Vector3.up*.52f,1);m.Q(b,c,c-Vector3.up*.52f,b-Vector3.up*.52f,1);
       m.Q(At(1.28f,1.76f,.12f),At(1.24f,29.66f,.12f),At(17.54f,29.40f,.12f),At(17.68f,1.43f,.12f),2);
       void L(float x,float z,float xx,float zz,float thickness,int k)
       {
          var e=new Vector2(zz-z,x-xx).normalized*thickness*.5f;
          m.Q(At(x-e.x,z-e.y,.14f),At(xx-e.x,zz-e.y,.14f),At(xx+e.x,zz+e.y,.14f),At(x+e.x,z+e.y,.14f),k);
       }
       L(3.35f,5.22f,3.35f,26.0f,.14f,3);L(5.4f,6.21f,5.4f,24.44f,.13f,3);
       foreach(float u in new[]{7.3f,8.25f,9.3f,10.25f,11.25f,12.25f})L(u,6.8f,u,12.1f,.105f,3);
       L(6.5f,6.8f,13.6f,6.8f,.14f,3);L(6.5f,12.1f,10.45f,12.1f,.14f,3);
       L(13.8f,6.8f,16.6f,12.25f,.16f,3);L(13.8f,12.25f,16.6f,12.25f,.16f,3);
       L(7.24f,16.1f,15.8f,16.1f,.235f,4);L(15.8f,16.1f,15.8f,21.25f,.235f,4);
       L(15.8f,21.25f,7.24f,21.25f,.235f,4);
       L(7.23f,14.8f,7.23f,23.8f,.115f,3);
       foreach(float x in new[]{10.0f,13.5f,16.3f})L(x,23.2f,x,27.6f,.085f,3);
       return m.Save("live drafting board section not a wall graphic");
    }
    static Mesh ChairBack()
    {
       var m=new Geo(3);
       // Wide back with a curved silhouette, visible as its reverse from the model.
       Vector3 At(float u,float h,float face)
          =>V(-2.36f*(1-(u-.5f)*(u-.5f)*4)+face,h+.80f*Mathf.Sin(Mathf.PI*u),Mathf.Lerp(-7.9f,7.9f,u));
       for(int i=0;i<30;i++)
       {
          float a=i/30f,b=(i+1)/30f;
          m.Q(At(a,0,-.40f),At(b,0,-.40f),At(b,6.85f,-.40f),At(a,6.85f,-.40f),0);
          m.Q(At(a,0,.62f),At(b,0,.62f),At(b,6.85f,.62f),At(a,6.85f,.62f),1);
          m.Q(At(a,6.85f,-.4f),At(b,6.85f,-.4f),At(b,6.85f,.62f),At(a,6.85f,.62f),2);
          m.Q(At(a,0,-.4f),At(b,0,-.4f),At(b,0,.62f),At(a,0,.62f),2);
       }
       return m.Save("bent ply chair back with real wrapped faces");
    }
    static Mesh OutsidePanorama(float x,float z0,float z1,float y0,float y1,string n)
    {
       var g=new Geo(1);g.Q(V(x,y0,z0),V(x,y0,z1),V(x,y1,z1),V(x,y1,z0),0);
       return g.Save(n);
    }
    static void Window(Transform rim,bool east,Mesh shade,Material sky,Material outside,Material far,Material reveal)
    {
       float wall=east?186.24f:-26.27f,sgn=east?-1:1;
       float z0=east?-18:-31,z1=east?100:69,y0=east?14:11,y1=east?54:55;
       // Behind the historic mullions, three true depth planes and a soft late-afternoon sky.
       Render("Open-air gradient behind original timber and inset sill",rim,OutsidePanorama(wall+sgn*.020f,z0,z1,y0,y1,east?"east diffused sky":"west diffused sky"),Vector3.zero,Vector3.one,new[]{sky});
       Mesh Silhouette(float inset,float[] widths,float[] steps,float ya,string title)
       {
          var geo=new Geo(1);float left=z0+1.6f;
          for(int i=0;i<widths.Length;i++)
          {
             float w=widths[i];float y=ya+steps[i];float x=wall+sgn*inset;
             // Setbacks and sloped parapets show as distance layers, not dark picture rectangles.
             geo.Q(V(x,y0+.01f,left),V(x,y0+.01f,left+w),V(x,y-.8f,left+w),V(x,y+1.35f,left),0);
             if(i%3==1)geo.Q(V(x,y-.5f,left+w*.56f),V(x,y-.5f,left+w*.75f),V(x,y+2.35f,left+w*.75f),V(x,y+2.25f,left+w*.56f),0);
             left+=w+1.45f;
          }
          return geo.Save(title);
       }
       Render("Far continuous skyline beyond the panes",rim,Silhouette(.055f,new[]{13f,17f,18f,13f,16f,10f},new[]{3f,4f,3f,6f,2f,5f},y0+7,east?"east far skyline":"west far skyline"),Vector3.zero,Vector3.one,new[]{far});
       Render("Nearer soft roof silhouettes leave the daylight untouched",rim,Silhouette(.081f,new[]{7.3f,13f,6f,17.0f,7.4f,12f},new[]{1f,3f,1.1f,2f,1f,3f},y0+3.1f,east?"east near skyline":"west near skyline"),Vector3.zero,Vector3.one,new[]{outside});
       float face=wall+sgn*1.9f, middle=(z1+z0)*.5f;
       B("Deep window sill over the workshop perimeter",rim,V(face,y0-.12f,middle),V(3.35f,1.00f,z1-z0+4.4f),reveal);
       B("Shade under the thick lintel across all panes",rim,V(face,y1+.33f,middle),V(3.08f,.63f,z1-z0+4.4f),reveal);
       foreach(float z in new[]{z0-1.15f,z1+1.15f})
          B("Plaster return catches grazing light at the window edge",rim,V(face,(y0+y1)*.5f,z),V(3.22f,y1-y0+1.4f,1.28f),reveal);
    }
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
          var p=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityP0>(true)).Single();
          var oldArt=p.city.GetComponentsInChildren<MeshRenderer>(true);
          var witness=oldArt.Where(o=>o.name.StartsWith("The same lamp now fills the sky")||o.name.Contains("Q04_Pencil_",StringComparison.Ordinal)).ToArray();
          var originalWitness=witness.Select(o=>(o.enabled,o.bounds,o.sharedMaterial,o.GetComponent<MeshFilter>().sharedMesh)).ToArray();
          Need(originalWitness.Length>=10,"existing 50x scale lamp and real canyon pencil baseline");
          Physics.SyncTransforms();
          var before=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
          var room=G("P3C / occupied studio wraps the outer model",p.city,Vector3.zero);
          var east=G("P3C / drafting station faces the original window",room,Vector3.zero);
          var west=G("P3C / parallax at the returning window",room,Vector3.zero);
          unitBlock=Primitive(PrimitiveType.Cube);unitRound=Primitive(PrimitiveType.Cylinder);
          var woodTex=Surface("rift-sawn ash grain",true);var paperTex=Surface("unbleached working paper fibres",false);
          var ash=Mat("ash frame","977859",.10f,.16f,woodTex);
          var varnish=Mat("oiled desk cap","b89569",.11f,.23f,woodTex);
          var dark=Mat("old inky joints","534b43",.092f);
          var ply=Mat("warm contrast only on desk edges","b89872",.11f,.22f,woodTex);
          var paint=Mat("quiet muted frame teal","485759",.098f);
          var metal=Mat("small aged brass fittings","9c7d60",.092f,.28f);
          var paper=Mat("draft paper on real tilted wood","d1ba88",.16f,.14f,paperTex);
          var graphite=Mat("thin blue-grey drafting graphite","5e6663",.10f);
          var inkRed=Mat("very soft oxide survey marks","916558",.10f);
          var plaster=Mat("stone reveals on daylight interior","a39a83",.098f,.12f,paperTex);
          var sky=Unlit("quiet daylight behind the original sash","ffffff",Surface("layered exterior grey blue cloud light",false,true));
          var outside=Unlit("low contrast close silhouettes a long way behind","9ba9a6");
          var far=Unlit("distant roofs dissolved in daylight","a3b5b5");
          foreach(var o in oldArt.Where(o=>o.name.StartsWith("Outside east panel "))) {
             Need(!o.GetComponent<Collider>(),"original window panes must be rendering-only");
             o.enabled=false;
          }
          Window(east,true,null,sky,outside,far,plaster);Window(west,false,null,sky,outside,far,plaster);
          // The Q04 street ends at 87m, this desk starts past 132m; nothing on or above a playable lane.
          const float deckY=-.25f,deskX=145.5f,deskZ=1.8f;
          B("Working desk cap on the workshop's independent floor",east,V(deskX,deckY,deskZ),V(29.5f,1.65f,57.0f),varnish);
          for(int i=0;i<4;i++)B("Layered exposed end grain of the tabletop "+i,east,V(130.68f,deckY-.59f+.32f*i,deskZ),V(.27f,.131f,56.88f),i%2==0?ash:ply);
          foreach(float z in new[]{-22.3f,25.7f})foreach(float x in new[]{133.7f,157.7f}){
             B("Table leg stands on the same outer floor",east,V(x,-9.95f,z),V(2.15f,19.4f,2.11f),ash);
             B("Inset floor protection around the table leg",east,V(x,-19.35f,z),V(2.16f,.42f,2.13f),dark);
          }
          B("Low long rail shows light under the studio table",east,V(138.1f,-13.2f,1.7f),V(1.7f,2.1f,47.3f),paint);
          B("Front apron ends at the drawers rather than a wall",east,V(132.12f,-2.22f,2.1f),V(1.1f,2.93f,52.9f),ash);
          var draft=G("One large unfolded section facing the occupied chair",east,V(135.2f,.56f,-11.4f));
          Render("Raised drawing board supported by a wedge at real table scale",draft,Draft(),draft.position,Vector3.one,new[]{varnish,ash,paper,graphite,inkRed});
          foreach(float z in new[]{-9.4f,17.0f}) {
             Rod("Adjustable drafting stand bears the tilted drawing",east,V(153.1f,.61f,z),V(151.5f,8.76f,z),1.09f,dark);
             B("Plane board foot holds its metal support",east,V(152.35f,.83f,z),V(4.6f,.45f,2.21f),metal);
          }
          for(int q=0;q<2;q++)B("Dull metal clip pins the physical tracing paper to its board",east,V(150.72f,9.63f,2.9f+q*6.1f),V(1.61f,.68f,2.25f),dark);
          for(int q=0;q<3;q++)
          {
             Rod("Rolled old plan set aside in warm daylight "+q,east,V(137.3f+q*3.7f,1.85f+q*.31f,-19.7f),V(149.6f+q*2.25f,1.91f+q*.31f,-18.5f-q*2.1f),2.20f+.21f*q,paper);
             Rod("Short graphite core of rolled sheet "+q,east,V(136.95f+q*3.7f,1.842f+q*.31f,-19.74f),V(137.32f+q*3.7f,1.85f+q*.31f,-19.7f),1.15f,dark);
          }
          // The chair is deliberately pulled slightly away and turned; the back is true curved wood.
          var chair=G("Full-size empty chair pulled away from the drawing board",east,V(119.0f,-9.64f,-12.7f));
          var seat=B("Upholstered seat and curved plywood back",chair,V(119.0f,-9.64f,-12.7f),V(17.3f,2.18f,16.9f),paint);
          B("Laminate line under the chair seat",chair,V(119.0f,-10.7f,-12.7f),V(17.5f,.7f,17.1f),ash);
          Render("Curved exposed plywood frame of the chair",chair,ChairBack(),V(111.60f,-1.11f,-12.7f),Vector3.one,new[]{ash,paint,ply});
          foreach(float z in new[]{-18.2f,-7.25f}) {
             Rod("Tapered chair rear leg supports the backrest",chair,V(111.1f,-19.72f,z),V(112.2f,4.18f,z),1.39f,dark);
             Rod("Tapered hardwood front chair leg",chair,V(126.1f,-19.7f,z),V(124.2f,-10.5f,z),1.51f,ash);
             Rod("Chair lateral brace sits below the original model height",chair,V(111.42f,-15.9f,z),V(125.42f,-15.9f,z),.91f,ash);
          }
          chair.rotation=Quaternion.Euler(0,-16f,0);
          // Dark, low joinery under the original window finishes the empty plaster right edge, not the route.
          for(int bay=0;bay<3;bay++)
          {
             float z=-53.4f+bay*11.13f;
             B("Flatfile drawers continue into the dark side of the room "+bay,east,V(179.8f,1.52f,z),V(9.1f,18.1f,10.7f),ash);
             for(int j=0;j<3;j++){
                B("Inset drawer front and clean reveal",east,V(175.09f,-4.1f+j*4.69f,z),V(.6f,4.41f,10.1f),j==1?paint:dark);
                B("Set-back brass file grip",east,V(174.66f,-3.95f+j*4.69f,z),V(.71f,.81f,2.83f),metal);
             }
          }
          B("The shallow perimeter bench continues beneath the giant window",east,V(179.73f,10.69f,-42.4f),V(9.35f,1.05f,33.1f),varnish);
          for(int j=0;j<6;j++)
          {
             float z=-56.5f+j*4.47f;
             B("Organized paper folio allowed a little space to breathe",east,V(177.2f,13.22f+(j%2)*.61f,z),V(4.11f,4.12f+(j%2)*1.22f,2.58f),j%3==1?paper:paint).rotation=Quaternion.Euler((j-3)*4.5f,0,0);
          }
          // One grounded lower wall treatment visible on the return, not a competing exhibit.
          B("Continuous western dado under the old frame",west,V(-22.6f,-2.37f,13.0f),V(1.13f,18.0f,141.0f),plaster);
          B("Dado cap catches daylight before the player turns",west,V(-21.87f,6.61f,13.0f),V(1.72f,.67f,141f),ash);
          for(int j=0;j<5;j++){
             float z=-23f+j*18.2f;
             B("Shop shelf depth resolves the return silhouette",west,V(-18.91f,-1.9f,z),V(4.53f,2.1f,14.2f),ash);
             if(j%2==0)B("Rolled flat storage beyond the city model",west,V(-18.96f,.11f,z),V(3.49f,1.7f,10.7f),paper);
          }
          Physics.SyncTransforms();
          Need(before.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal)),"physics / active state changed");
          Need(originalWitness.SequenceEqual(witness.Select(o=>(o.enabled,o.bounds,o.sharedMaterial,o.GetComponent<MeshFilter>().sharedMesh))),"50x lamp or installed pencil visual signature changed");
          Need(!room.GetComponentsInChildren<Collider>(true).Any(),"new far scenery must be rendering only");
          PlayerSettings.bundleVersion="0.53.0";
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"failed to save isolated project");AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p3c-seal.txt"),$"{before.Length} exact P0 collider signatures unchanged. {witness.Length} original pencil and 50x lamp render signatures unchanged. Same real room's decorative outer floor supports the working table and chair. Fresh scenery contains no colliders and casts no shadows on the puzzle. No new camera or gameplay behavior.\n");
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3c-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
    }
}
