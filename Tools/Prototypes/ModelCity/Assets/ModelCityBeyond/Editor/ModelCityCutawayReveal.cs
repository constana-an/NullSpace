using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCutawayReveal
{
    const string Dir="Assets/ModelCityBeyond";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var k))throw new Exception(s);return k;}
    static void Need(bool b,string msg){if(!b)throw new Exception(msg);}
    static Texture2D T(string name,int h,int w,Func<float,float,Color> f)
    {
       string p=Dir+"/Reveal "+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Texture2D>(p);if(old)return old;
       var t=new Texture2D(w,h,TextureFormat.RGB24,true,false);t.filterMode=FilterMode.Trilinear;t.anisoLevel=8;t.wrapMode=TextureWrapMode.Clamp;
       var pixels=new Color[w*h];for(int j=0;j<h;j++)for(int i=0;i<w;i++)pixels[j*w+i]=f(i/(float)(w-1),j/(float)(h-1));
       t.SetPixels(pixels);t.Apply(true);AssetDatabase.CreateAsset(t,p);return t;
    }
    static Material M(string label,string hex,float gloss,Texture2D tex=null,string emi=null)
    {
       string path=Dir+"/Reveal "+label+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
       if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
       m.color=H(hex);m.SetFloat("_Glossiness",gloss);m.mainTexture=tex;
       if(emi!=null){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(emi));}
       EditorUtility.SetDirty(m);return m;
    }
    static Transform G(string tag,Transform p,Vector3 at)
    {
       var g=new GameObject(tag);g.layer=p.gameObject.layer;g.transform.SetParent(p);g.transform.position=at;return g.transform;
    }
    static Transform B(string tag,Transform p,Vector3 at, Vector3 dim,Material mat,bool shade=true,PrimitiveType type=PrimitiveType.Cube)
    {
       var go=GameObject.CreatePrimitive(type);go.name=tag;go.layer=p.gameObject.layer;go.transform.position=at;go.transform.localScale=dim;go.transform.SetParent(p,true);
       var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;if(!shade)r.shadowCastingMode=ShadowCastingMode.Off;
       UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static Transform B(string tag,Transform p,float x,float y,float z,float a,float b,float c,Material m,bool shade=true)=>B(tag,p,W(x,y,z),V(a,b,c),m,shade);
    static void Rod(string tag,Transform p,Vector3 a,Vector3 b,float width,float depth,Material m,bool cast=true)
    {
       var o=B(tag,p,(a+b)/2,V(width,Vector3.Distance(a,b),depth),m,cast);
       o.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
    }
    static void Endgrain(string label,Transform p,float a,float b,float y,float z,float h,Material m,int waves)
    {
       var verts=new List<Vector3>();var uv=new List<Vector2>();var quad=new List<int>();
       const int n=84;
       for(int j=0;j<=n;j++){
          float u=j/(float)n,x=Mathf.Lerp(a,b,u);
          float wobble=.021f*(Mathf.Sin(u*waves)+.60f*Mathf.Sin(u*(waves*2.17f)));
          verts.Add(W(x,y+h+wobble,z+.024f*Mathf.Sin(u*29f)));verts.Add(W(x,y+wobble*.77f,z));
          uv.Add(new Vector2(u,1));uv.Add(new Vector2(u,0));
          if(j<n){int i=j*2;quad.AddRange(new[]{i,i+2,i+1,i+2,i+3,i+1});}
       }
       var mesh=new Mesh{name=label};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(quad,0);mesh.RecalculateBounds();mesh.RecalculateNormals();
       string path=Dir+"/Reveal "+label+".asset";if(AssetDatabase.LoadAssetAtPath<Mesh>(path))AssetDatabase.DeleteAsset(path);AssetDatabase.CreateAsset(mesh,path);
       var o=G(label,p,Vector3.zero);o.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;o.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;
    }
    static Mesh FoldMesh()
    {
       // Stiff cardboard, not cloth: straight ruled sections with a radially creased return; separate inner and outer faces.
       var a=new List<Vector3>();var uv=new List<Vector2>();var c=new List<int>();
       const int n=44,k=15;float[] zs={4.63f,2.41f,.49f,-.88f,-2.28f,-3.89f,-5.02f};
       float[] ys={5.808f,5.827f,5.84f,5.89f,6.43f,7.18f,8.18f};
       void Side(int side)
       {
          int offset=a.Count;
          for(int j=0;j<=n;j++){
             float v=j/(float)n,e=v*6;int idx=Mathf.Min(5,(int)e);float f=e-idx;
             float z=Mathf.Lerp(zs[idx],zs[idx+1],f),y=Mathf.Lerp(ys[idx],ys[idx+1],f);
             for(int i=0;i<=k;i++){
                float u=i/(float)k;float wave=Mathf.Sin(u*3.32f)*Mathf.Sin(v*Mathf.PI);
                a.Add(W(-8.91f+u*6.97f+.48f*v*v,y-(side==0?0:.066f)+.20f*wave,z+.25f*(u*.97f)*v*v));
                uv.Add(new Vector2(u,v));
                if(j<n&&i<k){
                   int q=offset+j*(k+1)+i;
                   if(side==0)c.AddRange(new[]{q,q+1,q+k+1,q+1,q+k+2,q+k+1});
                   else c.AddRange(new[]{q,q+k+1,q+1,q+1,q+k+1,q+k+2});
                }
             }
          }
       }
       Side(0);var face=c.ToArray();c.Clear();Side(1);
       var m=new Mesh{name="Actual ruled two-face lifted paper roof of the copied model"};
       m.SetVertices(a);m.SetUVs(0,uv);m.subMeshCount=2;m.SetTriangles(face,0);m.SetTriangles(c.ToArray(),1);m.RecalculateNormals();m.RecalculateBounds();
       var p=Dir+"/Reveal roof panel creased and partly lifted.asset";if(AssetDatabase.LoadAssetAtPath<Mesh>(p))AssetDatabase.DeleteAsset(p);AssetDatabase.CreateAsset(m,p);return m;
    }
    static MeshRenderer R(Transform p,string t)=>p.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name==t);
    static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
           var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
           var q=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityBeyond>(true)).Single();
           var room=q.exactStudio.parent;
           Need(!room.Cast<Transform>().Any(o=>o.name=="P2E / the room laid open"),"start from the delivered v40 scene");
           var original=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();Physics.SyncTransforms();var before=original.Select(Sig).ToArray();
           var r=G("P2E / the room laid open",room,W(0,0,0));
           var west=G("Model's western cut, one continuous view to the actual desk",r,W(0,0,0));
           var front=G("Reassembled deep edges around the original red opening",r,W(0,0,0));
           var back=G("The containing room still has a far side behind the lights",r,W(0,0,0));
           var card=T("chipped cream fibre board",768,768,(u,v)=>{
              float t=.88f+.085f*Mathf.PerlinNoise(u*11.3f,v*15.8f)+.045f*Mathf.PerlinNoise(u*123,v*91);return new Color(t,t,t);
           });
           var ash=T("real quiet grain at human distance",768,768,(u,v)=>{
              float t=.80f+.15f*Mathf.PerlinNoise(u*5.1f,v*87)+.053f*Mathf.PerlinNoise(u*15,v*32);return new Color(t,t,t);
           });
           var farLight=T("window light falls from warm to cool in deep room",768,768,(u,v)=>{
              float n=Mathf.PerlinNoise(u*4.6f,v*6.9f);
              var a=Color.Lerp(H("86a4a3"),H("d0cfad"),Mathf.Pow(v,.75f));
              return a*(.81f+.18f*n);
           });
           var ivory=M("model box cut pale fibre","c9b599",.23f,card);
           var oak=M("exposed hand-cut plywood","b1875e",.27f,ash);
           var raw=M("raw endgrain where the blade exits","dcba88",.24f,ash);
           var brown=M("shadow inside the dark laminated joins","5e5043",.24f,ash);
           var under=M("blue-green acrylic cross edge","496767",.25f,ash);
           var teal=M("containing room cabinet material in shade","485d58",.20f,card);
           var vermilion=M("oxide paint remains the only reachable exterior door","914239",.27f,card);
           var brass=M("brushed stopper on the opened protective face","ae8358",.38f,ash);
           var mock=M("unpainted inner floor cut","ad9470",.21f,ash);
           var ivoryLight=M("room practical ivory glow","e5c598",.21f,null,"91764b");
           var glass=M("unmarked anti-reflective museum sheet","bdcfcd",.47f);
           glass.SetFloat("_Mode",2);glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
           glass.SetInt("_ZWrite",0);glass.EnableKeyword("_ALPHABLEND_ON");glass.renderQueue=3000;glass.SetOverrideTag("RenderType","Transparent");
           glass.color=new Color(.64f,.78f,.74f,.042f);
           var glow=M("far clerestory appears through actual depth","ffffff",.18f,farLight);
           glow.shader=Shader.Find("Unlit/Texture");glow.mainTexture=farLight;

           // Deactivate only the three v37 render-only walls. The original south and west collision remains the protective pane.
           var old=room.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="P2 / revealed wall");
           Need(old.GetComponentsInChildren<Collider>(true).Length==0,"presentation wall was never a collider");
           foreach(var m in old.GetComponentsInChildren<MeshRenderer>(true))m.enabled=false;
           var oldRight=R(q.exactStudio,"Returned studio / south panel ends at existing right jamb");
           var oldLeft=R(q.exactStudio,"Returned studio / left cheek beneath the original jamb");
           var oldHead=R(q.exactStudio,"Returned studio / original card continues above the cut");
           var origSouth=R(q.exactStudio,"SM_MC_L0_StudioSouth_L");
           var origWest=R(q.exactStudio,"SM_MC_L0_StudioWest");
           var frame=oldLeft.bounds;frame.Encapsulate(oldRight.bounds);frame.Encapsulate(origSouth.bounds);
           float xmin=frame.min.x-230,xmax=frame.max.x-230,wall=frame.center.z-180,top=frame.max.y-4.2f;
           Need(xmin<-8.5f&&xmax>8.3f&&top>5.0f,"unexpected copy envelope "+frame);
           oldLeft.enabled=false;oldRight.enabled=false;oldHead.enabled=false;origSouth.enabled=false;origWest.enabled=false;
           void Wall(string n,float x0,float x1,float y0,float y1,Material m,bool cast=true)
           {
               B(n,front,(x0+x1)/2,(y0+y1)/2,wall,x1-x0,y1-y0,.222f,m,cast);
           }
           Wall("First protected cut ends far from the red entrance",xmin,-8.31f,0,top,ivory);
           Wall("Lower model cut at seated desk height on the left",xmin,-2.49f,0,.635f,mock);
           Wall("Full inner left door pier of the south model wall",-2.88f,-2.49f,0,3.99f,ivory);
           Wall("Floor lip exposes the small desk instead of masking it",-.55f,xmax,0,.43f,mock);
           Wall("Solid right door pier returns to opposite model cut",-.75f,-.43f,0,4.53f,ivory);
           Wall("Intact strip around the model east corner",7.64f,xmax,0,top,ivory);
           Wall("Heavy cream roof strip still belongs to the door",-2.49f,-.75f,2.60f,top,ivory);
           B("The indexed brass joint reveals the physically peeled roof edge",front,-1.63f,5.19f,wall-.134f,1.78f,.083f,.093f,brass,false);
           Wall("Partial original long canopy, left side laid open",xmin,-2.3f,4.00f,top,ivory,false);
           Wall("Exposed oblique west wing retains a continuous roof edge",-.73f,xmax,4.44f,top,ivory,false);
           B("Original red lintel remains the way back",front,-1.623f,2.63f,wall-.21f,1.97f,.169f,.38f,vermilion);
           foreach(float x in new[]{-2.53f,-.700f}) B("The same red gate casing alongside the original hinge",front,x,1.287f,wall-.19f,.133f,2.57f,.30f,vermilion);
           B("Near face of the western removable display pane",front,-5.61f,2.281f,wall+.031f,5.22f,3.28f,.029f,glass,false);
           B("East removable pane protects the real large cutout",front,3.66f,2.443f,wall+.03f,8.09f,3.98f,.029f,glass,false);
           foreach(float x in new[]{-8.32f,-2.88f,-.42f,7.65f}) B("Revealed thick blade edge, darker than the cut sheet",front,x,2.53f,wall-.07f,.104f,4.89f,.29f,oak);
           B("Burred lower lip over the east model floor",front,3.62f,.461f,wall-.15f,8.21f,.098f,.30f,oak);
           B("Left hardwood model sill frames old furniture",front,-5.55f,.689f,wall-.17f,5.76f,.12f,.34f,oak);
           B("Left roof header shows old plywood grain",front,-5.57f,4.04f,wall-.154f,5.87f,.17f,.40f,brown);
           B("East roof undercut interrupts the plain facade",front,3.54f,4.44f,wall-.155f,8.54f,.151f,.36f,brown);
           foreach(var a in new[]{(-8.36f,-2.70f,.62f),(-.59f,7.72f,.42f)}){
              string side=a.Item1< -2?"west":"east";
              for(int i=0;i<4;i++)Endgrain("Model face "+side+" true endgrain strip "+i,front,a.Item1,a.Item2,a.Item3-.10f-i*.087f,wall-.125f,.043f,i%2==0?raw:brown,34+i*6);
           }
           // A modelmaker would recognise the unlocked upper braces, corner lamination, and hand-cut returns.
           var wb=origWest.bounds;
           float wx=wb.center.x-230,z0=wb.min.z-180,z1=wb.max.z-180,cy=wb.max.y-4.2f;
           Need(z0<-4.9f&&z1>4.9f,"western pane must be cut from the actual original wall");
           void Side(string n,float a,float b,float j,float k,Material m){
              B(n,west,wx,(j+k)/2,(a+b)/2,wb.size.x,k-j,b-a,m,false);
           }
           Side("West model retaining plinth binds the shell to its original board",z0,z1,0,.48f,mock);
           Side("West model timber carrier is one level above eye line",z0,z1,4.42f,cy,ivory);
           Side("West model front corner turns without losing the cut",z0,-3.72f,.48f,4.42f,ivory);
           Side("West model far corner stands behind the plaster on three plies",3.97f,z1,.48f,4.42f,ivory);
           B("Nonwalking transparent west face underneath the removable roof",west,wx+.066f,2.46f,.125f,.023f,3.94f,7.66f,glass,false);
           foreach(float z in new[]{-3.74f,3.99f}) B("Thick saw marks at the two corners of the west protective pane",west,wx-.117f,2.48f,z,.28f,4.06f,.16f,oak);
           B("Deep west underedge should read thickness, not a strip of tape",west,wx-.1f,.484f,.124f,.28f,.11f,7.94f,brown,false);
           B("Clear west eave above eye line",west,wx-.13f,4.42f,.11f,.32f,.12f,7.97f,oak,false);
           for(int j=0;j<3;j++){
              B("Exposed brass joint strap stops below the glass",west,wx-.185f,.33f+j*.062f,.04f,.063f,.028f,8.03f,j==1?brown:raw,false);
           }
           // The lifted stock is not a new structure or puzzle input. It makes the object silhouette a cut model, not a complete rectangular house.
           var peel=G("Roof card lifted and still bent in its own thickness",front,Vector3.zero);
           peel.gameObject.AddComponent<MeshFilter>().sharedMesh=FoldMesh();
           var roof=peel.gameObject.AddComponent<MeshRenderer>();roof.sharedMaterials=new[]{ivory,raw};
           roof.shadowCastingMode=ShadowCastingMode.Off;roof.receiveShadows=false;
           Rod("True folded section thin fibre edge across open side",front,W(-8.43f,8.14f,-5.04f),W(-1.47f,8.14f,-4.80f),.046f,.071f,oak,false);
           B("Roof stock that was not peeled remains flat",front,3.63f,5.814f,1.72f,10.77f,.15f,6.79f,under,false);
           for(int k=0;k<4;k++)
           {
              float y=5.754f+.028f*k;
              B("Layer of actual cardboard along the far roof fold",front,3.62f,y,-1.70f,10.77f,.014f,.09f,k%2==0?oak:raw,false);
           }
           // Remnants of old section now rest on the actual ground continuously with the model; no extra choke point is created.
           var piece=B("Detached shell sample actually sits flat on the original mat",front,-6.86f,-.151f,-6.78f,3.65f,.154f,1.48f,ivory);
           piece.rotation=Quaternion.Euler(0,8.3f,0);
           var cut=B("Brown edge of the removed demonstration panel showing through",front,-6.86f,-.181f,-6.78f,3.69f,.031f,1.52f,brown,false);
           cut.rotation=piece.rotation;
           // Seat the precisely re-used giant light one level lower and further back, framing it inside the ordinary world camera.
           var lamp=room.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Exact P0 lamp on its other workbench, 50x");
           var lightBefore=lamp.GetComponentsInChildren<MeshFilter>(true).Select(z=>z.sharedMesh).ToArray();
           Need(lightBefore.Length==7,"seven exact lamp meshes required");
           lamp.position=W(-29.90f,-5.63f,42.13f);
           var stand=R(room,"Broad oak board supports the exact lamp base");stand.enabled=false;
           R(room,"Its long cable curves down behind the bench apron").enabled=false;
           B("Giant lamp's shallow cabinet still has a real carrying surface",back,-29.90f,-6.01f,42.13f,16.91f,.79f,16.19f,oak,false);
           B("Blackened cabinet lower reveal beside the tall light",back,-29.90f,-8.28f,43.15f,16.54f,3.96f,14.11f,teal,false);
           foreach(float z in new[]{34.28f,49.34f})B("Shadow ended around true plinth of the lamp stand",back,-29.90f,-9.42f,z,16.84f,.55f,.44f,brown,false);
           foreach(float x in new[]{-34.80f,-29.90f,-24.51f}){
               B("Drawers under actual stored lamp are made as joined wood",back,x,-7.75f,35.95f,4.96f,2.97f,.29f,under,false);
               B("Distant small highlight on real drawer furniture",back,x,-7.07f,35.72f,.73f,.19f,.32f,brass,false);
           }
           Rod("Old cable travels down to rear cabinet wall",back,W(-33.1f,-5.46f,43.95f),W(-34.44f,-5.49f,48.75f),.14f,.16f,brown,false);
           var tall=R(room,"Tall light gets reflected blue along the rear window reveal");
           // Existing backdrop continues to be an actual wall, with some brighter recessed panes instead of a flat wall card.
           tall.sharedMaterial=glow;
           foreach(float x in new[]{-26.7f,-10.67f,6.30f,22.17f}){
              B("Transparent-looking pane is recessed into the full scale window",back,x,21.28f,48.85f,7.64f,26.97f,.11f,glow,false);
              B("Big sash actually returns to the containing wall",back,x,9.81f,46.69f,7.55f,1.28f,1.77f,teal,false);
           }
           B("A real lower level beyond the other worktop, seen only at an angle",back,-7.54f,-4.02f,38.79f,11.74f,.27f,6.82f,oak,false);
           // A physically motivated split between the warm accurate workspace in the model and the cool room behind it.
           var key=G("Southeast daylight grazes the cross-section and actual table",r,W(7.82f,7.17f,-9.17f));
           key.rotation=Quaternion.LookRotation(W(1.45f,1.01f,-.03f)-key.position);
           var b=key.gameObject.AddComponent<Light>();b.type=LightType.Spot;b.range=17.8f;b.spotAngle=61;b.innerSpotAngle=26;b.intensity=1.06f;b.color=H("ffe1af");
           b.shadows=LightShadows.Soft;b.shadowStrength=.64f;b.shadowBias=.071f;b.cullingMask=1<<29;
           var desk=G("The actual tiny desk is lit from the old lamp side",r,W(2.9f,3.97f,1.21f));
           desk.rotation=Quaternion.LookRotation(W(2.97f,.90f,.25f)-desk.position);
           var l=desk.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.range=7.81f;l.spotAngle=67;l.innerSpotAngle=39;l.intensity=1.08f;
           l.color=H("ffdcad");l.cullingMask=1<<29;
           var fixture=B("Quiet amber recess along underside of the pried roof",r,-4.15f,5.637f,-4.87f,3.86f,.052f,.10f,ivoryLight,false);
           fixture.rotation=Quaternion.Euler(0,7.8f,0);

           Physics.SyncTransforms();
           Need(original.Select(Sig).SequenceEqual(before)&&s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==original.Length,"A visual cut cannot change collision identity, bounds, state or layer");
           Need(lightBefore.SequenceEqual(lamp.GetComponentsInChildren<MeshFilter>(true).Select(z=>z.sharedMesh)),"exact same far lamp rendered, not retrofitted");
           File.WriteAllText(Path.Combine(qa,"cutaway-seal.txt"),$"{original.Length} collider signatures intact, no added triggers or colliders. Source worktable and original hand-operated red gate unchanged. Cut apertures use the physically retained west/south barrier as thin protective glazing. Seven unchanged lamp meshes remain 50:1; the supporting cabinet is now one level lower.\n");
           EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated art candidate");AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
}
