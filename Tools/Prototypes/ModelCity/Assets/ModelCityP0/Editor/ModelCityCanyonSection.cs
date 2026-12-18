using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityCanyonSection
{
    const string Dir="Assets/ModelCityP0/Hero";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var c))throw new Exception(s);return c;}
    static void Need(bool b,string what){if(!b)throw new Exception(what);}
    static Texture2D T(string name,int x,int y,Func<float,float,Color> f)
    {
       string path=Dir+"/P2D "+name+".asset";
       var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(tex)return tex;
       tex=new Texture2D(x,y,TextureFormat.RGB24,true,false);tex.anisoLevel=8;tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Trilinear;
       var a=new Color[x*y];for(int j=0;j<y;j++)for(int i=0;i<x;i++)a[j*x+i]=f(i/(float)(x-1),j/(float)(y-1));
       tex.SetPixels(a);tex.Apply(true);AssetDatabase.CreateAsset(tex,path);return tex;
    }
    static Material M(string name,string hex,float gloss,Texture2D texture=null,string emitted=null)
    {
       string path=Dir+"/P2D "+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
       if(!mat){mat=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(mat,path);}
       mat.color=H(hex);mat.SetFloat("_Glossiness",gloss);mat.mainTexture=texture;
       if(emitted!=null){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",H(emitted));}
       EditorUtility.SetDirty(mat);return mat;
    }
    static Transform G(string title,Transform host,Vector3 pos,int layer=-1)
    {
       var t=new GameObject(title).transform;t.SetParent(host,true);t.position=pos;
       t.gameObject.layer=layer>=0?layer:host.gameObject.layer;return t;
    }
    static Transform B(string n,Transform root,Vector3 at,Vector3 dims,Material mat,bool cast=true,PrimitiveType type=PrimitiveType.Cube)
    {
       var go=GameObject.CreatePrimitive(type);go.name=n;go.layer=root.gameObject.layer;go.transform.position=at;go.transform.localScale=dims;go.transform.SetParent(root,true);
       var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
       if(!cast)r.shadowCastingMode=ShadowCastingMode.Off;
       UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static Transform B(string n,Transform root,float x,float y,float z,float a,float b,float c,Material m,bool cast=true)=>B(n,root,V(x,y,z),V(a,b,c),m,cast);
    static void Rod(string n,Transform p,Vector3 a,Vector3 b,float width,float depth,Material m,bool cast=true)
    {
       var k=B(n,p,(a+b)/2,V(width,Vector3.Distance(a,b),depth),m,cast);
       k.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
    }
    static Transform Asset(string n,Transform parent,Vector3 pos,Mesh m,Material[] mats,float scale=1,bool cast=true)
    {
       var o=G(n,parent,pos);o.localScale=Vector3.one*scale;
       o.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
       var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
       r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
       return o;
    }
    static Mesh Keep(Mesh m,string name)
    {
       m.name=name;m.RecalculateNormals();m.RecalculateBounds();
       string path=Dir+"/P2D "+name+".asset";if(AssetDatabase.LoadAssetAtPath<Mesh>(path))AssetDatabase.DeleteAsset(path);
       AssetDatabase.CreateAsset(m,path);return m;
    }
    static Mesh Shaving()
    {
       // Flattened cedar shaving with a lacquered torn edge. Same geometry is instanced at 1:50.
       const int n=108,w=22;int stride=w+1,count=(n+1)*stride;
       var face=new Vector3[count];var normal=new Vector3[count];var uv=new Vector2[count];var front=new List<int>();
       for(int row=0;row<=n;row++){
          float v=row/(float)n;float angle=.22f+v*6.83f;float radius=Mathf.Lerp(1.78f,.32f,Mathf.Pow(v,.79f));
          for(int col=0;col<=w;col++){
             float u=col/(float)w,k=u*2-1;int i=row*stride+col;
             float torn=col<3?.12f*col/3*(Mathf.Sin(v*73)+.65f*Mathf.Sin(v*39)):col>w-3?.16f*(col-(w-3))/3*Mathf.Sin(v*86):0;
             float rib=.052f*Mathf.Sin(7.24f*u+v*3.9f)*Mathf.Sin(v*Mathf.PI);
             face[i]=V((radius+rib)*Mathf.Cos(angle)+.19f*k*v,
                        (radius+rib)*Mathf.Sin(angle)*.81f+.16f*k*v,
                        k*(1.37f-.39f*v)+.46f*v+.11f*Mathf.Sin(2.8f*v+k)+torn);
             uv[i]=new Vector2(u,v);
             if(row<n&&col<w)front.AddRange(new[]{i,i+stride,i+1,i+1,i+stride,i+stride+1});
          }
       }
       for(int row=0;row<=n;row++)for(int col=0;col<=w;col++){
          int i=row*stride+col;
          normal[i]=Vector3.Cross(face[Mathf.Min(n,row+1)*stride+col]-face[Mathf.Max(0,row-1)*stride+col],face[row*stride+Mathf.Min(w,col+1)]-face[row*stride+Mathf.Max(0,col-1)]).normalized;
       }
       var vtx=new List<Vector3>();var st=new List<Vector2>();var back=new List<int>();var rim=new List<int>();
       for(int s=0;s<=1;s++)for(int i=0;i<count;i++){vtx.Add(face[i]-s*.047f*normal[i]);st.Add(uv[i]);}
       for(int i=0;i<front.Count;i+=3)back.AddRange(new[]{front[i+2]+count,front[i+1]+count,front[i]+count});
       void Edge(int a,int b){rim.AddRange(new[]{a,a+count,b,a+count,b+count,b});}
       for(int i=0;i<stride-1;i++){Edge(i,i+1);Edge(count-1-i,count-2-i);}
       for(int i=0;i<n;i++){Edge(i*stride+stride-1,(i+1)*stride+stride-1);Edge((i+1)*stride,i*stride);}
       var m=new Mesh();m.SetVertices(vtx);m.SetUVs(0,st);m.subMeshCount=3;m.SetTriangles(front,0);m.SetTriangles(back,1);m.SetTriangles(rim,2);
       return Keep(m,"same cedar shaving bent and torn at both scales");
    }
    static Mesh Strata(string tag,float x,float za,float zb,float high,float low,int sign)
    {
       var verts=new List<Vector3>();var tri=new List<int>();var tex=new List<Vector2>();
       for(int i=0;i<=48;i++){
          float u=i/48f,z=Mathf.Lerp(za,zb,u),fn=Mathf.Sin(u*28.8f)+.41f*Mathf.Sin(u*63.7f);
          float s=.06f*fn;
          verts.Add(V(x+sign*s*.30f,high+s,z));verts.Add(V(x+sign*s*.44f,low+s*.64f,z));
          tex.Add(new Vector2(u,1));tex.Add(new Vector2(u,0));
          if(i<48){int a=i*2;if(sign<0)tri.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});else tri.AddRange(new[]{a,a+1,a+2,a+1,a+3,a+2});}
       }
       var m=new Mesh();m.SetVertices(verts);m.SetUVs(0,tex);m.SetTriangles(tri,0);return Keep(m,tag);
    }
    static string Seal(Collider o)=>FormattableString.Invariant($"{o.name}|{o.GetInstanceID()}|{o.enabled}|{o.gameObject.activeInHierarchy}|{o.gameObject.layer}|{o.bounds.min:F5}|{o.bounds.max:F5}|{o.transform.rotation:F6}");
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
          var p=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityP0>(true)).Single();
          Need(!p.city.Cast<Transform>().Any(o=>o.name=="P2D / continuous draft bed beneath the pencil"),"Only append to clean v39 baseline");
          var before=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();
          Physics.SyncTransforms();var physics=before.Select(Seal).ToArray();
          var candidates=p.city.GetComponentsInChildren<MeshRenderer>(true);
          var deck=candidates.Single(o=>o.name=="Full scale model desk - lowered presentation sheet");
          var mat=candidates.Single(o=>o.name=="Mat below paper canyon");
          var shape=candidates.Where(o=>o.name.Contains("Q04_Pencil_",StringComparison.Ordinal)).ToArray();
          Need(shape.Length>=3&&deck.enabled&&mat.enabled,"original assembly and top underlay needed");
          var deckBounds=deck.bounds;
          var oldDims=shape.ToDictionary(o=>o.GetInstanceID(),o=>(o.bounds,o.sharedMaterials));
          var r=G("P2D / continuous draft bed beneath the pencil",p.city,Vector3.zero,9);
          var echo=G("P2D / cedar curl beside the pencil on the exact desk",p.studio,Vector3.zero,8);
          var well=G("Deep cabinet separates the existing trays and walking height",r,Vector3.zero);
          var street=G("P2D behind the same far red frame",r,Vector3.zero);
          var oak=T("cut oak fibres",768,512,(u,v)=>{
             float g=.78f+.16f*Mathf.PerlinNoise(u*3.2f,v*79)+.08f*Mathf.PerlinNoise(u*14,v*34);return new Color(g,g,g);
          });
          var paper=T("sizing imperfections and ledger paper",768,768,(u,v)=>{
             float g=.88f+.065f*Mathf.PerlinNoise(u*36,v*34)+.048f*Mathf.PerlinNoise(u*170,v*163);return new Color(g,g,g);
          });
          var jade=T("scuffed deep mat",768,768,(u,v)=>{
             float g=.74f+.15f*Mathf.PerlinNoise(u*12.2f,v*11.7f)+.09f*Mathf.PerlinNoise(u*76,v*122);
             return new Color(g,g,g);
          });
          var curlTexture=T("peeled cedar and blue paint remnants along the fracture",768,512,(u,v)=>{
             float g=.885f+.070f*Mathf.PerlinNoise(u*9.8f,v*126f)+.028f*Mathf.PerlinNoise(u*42.3f,v*311f);
             float z=.092f+.041f*Mathf.Sin(v*72.7f)+.025f*Mathf.Sin(v*47.61f);
             Color a=H("d4a66c")*g;Color b=H("3c6b73")*g;
             float edge=Mathf.SmoothStep(.025f,.075f,Mathf.Max(z-u,u-(1-z*.56f)));
             return Color.Lerp(a,b,edge*.83f);
          });
          var lam=M("exposed ash plywood edge","aa815a",.23f,oak);
          var pale=M("raw end-grain seam","d3b58b",.22f,oak);
          var iron=M("aged bench oxide","735c48",.35f,oak);
          var dark=M("bench drawer blackened frame","524c40",.23f,oak);
          var putty=M("deep pressed taupe stock","847965",.19f,paper);
          var felt=M("oxidised green felt in the lowest recess","416562",.17f,jade);
          var slit=M("compressed blue black depth of the worktop","344b48",.16f,jade);
          var brass=M("soft brushed brass catches sunlight","a88354",.37f,oak);
          var linen=M("cream drawing and white fibres","d9c9a5",.13f,paper);
          var matLine=M("muted measurement in the lower cutting recess","799187",.16f);
          var peel=M("shaved cedar face and retained lacquer","ffffff",.18f,curlTexture);
          var peelBack=M("honey inside splintered paper","d9c0a1",.13f,curlTexture);
          var peelEdge=M("light edge of the cedar curl","dda66c",.18f,oak);
          var peat=M("terracotta roof seam kept behind red door","8e543f",.22f,paper);
          var paint=M("right return ink-blue shutters","3d6367",.26f,paper);

          // Little practical differences around the path are not the reveal; remove the giant floor under the specific cut.
          // Recreate the rest of this already-decorative surface at the exact old bounds.
          float x0=74.03f,x1=81.98f,z0=24.02f,z1=38.19f;deck.enabled=false;
          var deckMat=deck.sharedMaterial;
          void Desk(string name,float a,float b,float c,float d){
             B(name,well,(a+b)/2,deckBounds.center.y,(c+d)/2,b-a,deckBounds.size.y,d-c,deckMat);
          }
          Desk("Original large atelier tabletop west of the slot",deckBounds.min.x,x0,deckBounds.min.z,deckBounds.max.z);
          Desk("Original large atelier tabletop east of the slot",x1,deckBounds.max.x,deckBounds.min.z,deckBounds.max.z);
          Desk("Original atelier south zone, ends deliberately at a lower cut",x0,x1,deckBounds.min.z,z0);
          Desk("Original atelier north zone, ends deliberately at a lower cut",x0,x1,z1,deckBounds.max.z);
          mat.enabled=false;
          var importedMats=candidates.Where(o=>o.name.Contains("Q04_CutMatBelow",StringComparison.Ordinal)).ToArray();
          Need(importedMats.Length==1,"an imported FBX mat also caps the old gap");
          foreach(var renderer in importedMats)renderer.enabled=false;
          foreach(var m in candidates.Where(o=>new[]{"Canyon measured ","Torn paper shard ","SM_MC_L1_Q04_PaperChip","SM_MC_L1_Q04_Grid","Mat kraft-triangle strip","Folded cutting template","Turning edge of the cutting template"}.Any(t=>o.name.StartsWith(t,StringComparison.Ordinal))))m.enabled=false;
          B("Quiet chamber bottom, never a playable surface",well,77.99f,-9.72f,31.14f,8.04f,.37f,14.89f,felt);
          B("Timber core behind the felt edge",well,78.02f,-10.12f,31.10f,8.18f,.45f,15.00f,dark,false);
          foreach(float z in new[]{24.01f,38.22f})
          {
             B("Prominent deep end wall supports each lifted worktop",well,78.03f,-7.34f,z,8.08f,4.47f,.211f,slit);
             B("Compression edge of the base drawer rails",well,78.03f,-6.10f,z,8.02f,.29f,.29f,dark,false);
          }
          foreach(float x in new[]{74.05f,81.94f}){
             B("Below the original plies the drawer runs to the real chamber base",well,x,-7.17f,31.11f,.27f,4.89f,14.42f,iron);
             B("Lower physical lip gives the top deck thickness",well,x,-5.38f,31.11f,.37f,.18f,14.18f,pale,false);
             B("Inner rough join under the desk, above the hidden base",well,x+(x<78?.13f:-.13f),-8.12f,30.99f,.11f,.24f,14.06f,slit,false);
          }
          foreach(float z in new[]{24.56f,27.94f,34.90f,37.70f}){
             B("End-grain mounting pier leaves the opposite shaft open",well,74.23f,-6.60f,z,.42f,5.25f,.45f,dark);
             B("West light-running copper seam bolted into original front",well,74.46f,-6.62f,z,.055f,4.42f,.13f,brass,false);
          }
          foreach(float z in new[]{25.18f,33.63f,37.18f}){
             B("Inset vertical furniture supports carry the far cheek",well,81.70f,-6.55f,z,.44f,5.45f,.64f,dark);
             Rod("Heavy diagonal wedge exposed below the far supporting plate",well,V(81.4f,-5.07f,z),V(81.4f,-7.32f,z-1.02f),.19f,.20f,lam,false);
          }
          foreach(var e in new[]{(74.37f,-1),(81.63f,1)})
          {
             float xx=e.Item1;int side=e.Item2;
             var start=side<0?25.14f:24.87f;var stop=side<0?37.56f:36.39f;
             Asset("Freshly split apron plies below the old section",well,Vector3.zero,Strata("long ragged worktop cross-laminate "+side,xx,start,stop,-4.50f,-5.02f,side),new[]{lam});
             Asset("Pale raw fibres seen at their exposed end",well,Vector3.zero,Strata("quiet bleached endgrain line "+side,xx-side*.022f,start,stop,-5.01f,-5.26f,side),new[]{pale});
             Asset("Deepest torn seam between heavy sections",well,Vector3.zero,Strata("dark resin line beneath the original tile model "+side,xx-side*.049f,start,stop,-5.25f,-5.54f,side),new[]{slit});
          }
          for(int i=0;i<=7;i++){
             float z=24.95f+i*1.73f;
             B("Actual discreet scales on the lowest plane",well,77.97f,-9.529f,z,7.22f,.016f,.017f,matLine,false);
          }
          foreach(float x in new[]{75.17f,76.56f,77.99f,79.45f,80.77f})
             B("Longitudinal faded grid only fully seen looking down",well,x,-9.530f,31.17f,.018f,.019f,13.68f,matLine,false);

          // The already-installed far drawer is deliberately the middle layer, not mistaken for a landing.
          B("Right tall section returns into the original open drawer",well,81.73f,-3.06f,26.20f,.38f,3.53f,.22f,lam,false);
          foreach(float z in new[]{27.41f,29.52f})
             B("Polished bracket under the open drawer locates its real support",well,80.85f,-3.63f,z,1.93f,.19f,.14f,dark);
          B("The lip of the real drawer picks up a small taper of afternoon light",well,79.36f,-2.59f,28.58f,.061f,.063f,3.44f,pale,false);
          B("A buried upper ledger sample projects below the dormant route",well,79.72f,-8.95f,34.75f,2.50f,1.09f,3.28f,putty,false);
          B("Paper rests at the bottom, distinct from the walker's height",well,79.64f,-8.37f,34.54f,2.54f,.107f,3.18f,linen,false);
          B("Dark indigo sheet in the old sample tray makes the canyon feel made",well,79.74f,-8.30f,34.55f,2.21f,.064f,2.82f,felt,false);

          Mesh sh=Shaving();var mats=new[]{peel,peelBack,peelEdge};
          var large=Asset("Sunlit cedar shaving behind the worktop section, 50 units scale",well,V(78.25f,-7.57f,27.77f),sh,mats);
          large.rotation=Quaternion.Euler(0,27,11);
          B("Inset wooden sharpening tray supports the big curl at the floor depth",well,78.53f,-8.71f,27.78f,4.76f,.36f,4.52f,dark,false);
          B("Oiled tray face with a clear meniscus in daylight",well,78.52f,-8.508f,27.78f,4.60f,.05f,4.34f,lam,false);
          B("One pale crease along the real sharpening tray",well,78.52f,-8.45f,25.66f,4.57f,.085f,.18f,pale,false);
          var small=Asset("Same curved cedar shaving beside the small pencil, 1 unit scale",echo,V(-35.15f,1.067f,2.23f),sh,mats,.02f);
          small.rotation=Quaternion.Euler(0,27,11);
          var supports=p.studio.GetComponentsInChildren<MeshRenderer>(true).Where(t=>t.enabled&&t.gameObject.activeInHierarchy&&!t.transform.IsChildOf(echo)&&
              t.bounds.min.x<small.position.x&&t.bounds.max.x>small.position.x&&t.bounds.min.z<small.position.z&&t.bounds.max.z>small.position.z&&
              t.bounds.max.y>.91f&&t.bounds.max.y<1.077f).ToArray();
          Need(supports.Length>0,"tiny shaving must sit on the actual original workbench surface");
          float top=supports.Max(o=>o.bounds.max.y);
          small.position+=Vector3.up*(top+.0015f-small.GetComponent<MeshRenderer>().bounds.min.y);
          File.WriteAllText(Path.Combine(qa,"small-contact.txt"),$"Original support(s): {string.Join(", ",supports.Select(t=>t.name))}. Target real board top {top:F4} and shaving base {small.GetComponent<MeshRenderer>().bounds.min.y:F4}.\n");
          Need(small.GetComponent<MeshFilter>().sharedMesh==large.GetComponent<MeshFilter>().sharedMesh&&Mathf.Abs(large.lossyScale.x/small.lossyScale.x-50)<.01f,"same shaving geometry must be 50:1");
          var offcut=Asset("One worn shaving in shallow original upper drawer",well,V(80.70f,-2.89f,28.44f),sh,mats,.49f);
          offcut.rotation=Quaternion.Euler(0,-24,12);

          // Far-bank depth: a stepped backshell distinguishes its two surviving roofs without adding a fake gate or landmark to the critical path.
          B("Blue timber bay in the far modeler's block takes a second step away",street,90.15f,1.96f,34.62f,6.82f,3.79f,.29f,paint,false);
          B("Real sat-back ash top separates the lowered bay from the tall roof",street,90.47f,3.86f,34.36f,6.98f,.22f,.72f,lam,false);
          B("Lower side rail faced toward the bridge",street,89.94f,.50f,34.38f,6.73f,.33f,.49f,dark,false);
          foreach(float x in new[]{88.1f,91.55f,93.37f}){
             B("Buried air behind the very far shutter",street,x,1.98f,34.45f,1.28f,1.53f,.16f,slit,false);
             B("Little saffron sill under the distant model eave",street,x,1.22f,34.25f,1.37f,.136f,.42f,pale,false);
             B("Single tick under far aperture catches a thin edge",street,x,2.77f,34.28f,1.32f,.125f,.35f,lam,false);
          }
          B("Oxide bracket below the far cutaway slab",street,90.86f,3.638f,34.29f,5.43f,.121f,.21f,peat,false);
          // Graduated lighting is confined to the scene layer and the inside of the recess.
          var light=G("Daylight rakes one exposed wall and the curve only",well,V(75.38f,1.35f,23.76f));
          light.rotation=Quaternion.LookRotation(V(78.34f,-7.63f,28.31f)-light.position);
          var key=light.gameObject.AddComponent<Light>();key.type=LightType.Spot;key.range=19.7f;key.spotAngle=57;key.innerSpotAngle=24;
          key.intensity=2.23f;key.color=H("ffdfaf");key.shadows=LightShadows.Soft;key.shadowStrength=.60f;key.shadowBias=.09f;key.cullingMask=1<<9;
          var fill=G("Cool reflected paper light inside the much deeper cabinet",well,V(78.72f,-2.17f,35.88f));
          fill.rotation=Quaternion.LookRotation(V(77.9f,-7.7f,32.22f)-fill.position);
          var fl=fill.gameObject.AddComponent<Light>();fl.type=LightType.Spot;fl.range=14;fl.spotAngle=71;fl.innerSpotAngle=33;
          fl.intensity=1.32f;fl.color=H("b9d4da");fl.cullingMask=1<<9;

          Physics.SyncTransforms();
          Need(before.Select(Seal).SequenceEqual(physics)&&s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==before.Length,"only art changed; no collision was added or removed");
          foreach(var o in shape)
             Need(o.bounds==oldDims[o.GetInstanceID()].Item1&&o.sharedMaterials.SequenceEqual(oldDims[o.GetInstanceID()].Item2),"actual transfer geometry/material untouched "+o.name);
          File.WriteAllText(Path.Combine(qa,"p2-canyon-seal.txt"),$"{before.Length} P0 collider identities, bounds, layers, active/enabled states unchanged; no extra collision. Existing Q04 pencil renderers/materials/bounds unchanged ({shape.Length}). One authored cedar shaving mesh represented at actual 1:50 on the same desk. The deep decorative chamber and its shaving never provide a walking surface.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated scene");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
    }
}
