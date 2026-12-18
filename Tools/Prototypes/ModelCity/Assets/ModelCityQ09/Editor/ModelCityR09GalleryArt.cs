using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityR09GalleryArt
{
    const string Dir="Assets/ModelCityQ09";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var c))throw new Exception(s);return c;}
    static void Need(bool b,string m){if(!b)throw new Exception(m);}
    static string Seal(Collider o)=>FormattableString.Invariant($"{o.name}|{o.GetInstanceID()}|{o.enabled}|{o.isTrigger}|{o.gameObject.activeInHierarchy}|{o.gameObject.layer}|{o.bounds.min:F5}|{o.bounds.max:F5}|{o.transform.rotation:F6}");
    static Transform G(string name,Transform parent,Vector3 p,bool local=false)
    {
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.gameObject.layer=parent.gameObject.layer;
        if(local)t.localPosition=p;else t.position=p;return t;
    }
    static Transform B(string name,Transform p,float x,float y,float z,float a,float b,float c,Material m)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=p.gameObject.layer;go.transform.SetParent(p,false);
        go.transform.position=V(x,y,z);go.transform.localScale=V(a,b,c);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
        return go.transform;
    }
    static Texture2D T(string n,int w,int h,Func<float,float,Color> f,bool wrap=true)
    {
        var t=new Texture2D(w,h,TextureFormat.RGB24,true,false){wrapMode=wrap?TextureWrapMode.Repeat:TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=8};
        var pix=new Color[w*h];for(int j=0;j<h;j++)for(int i=0;i<w;i++)pix[j*w+i]=f(i/(float)(w-1),j/(float)(h-1));
        t.SetPixels(pix);t.Apply(true);AssetDatabase.CreateAsset(t,Dir+"/R09 gallery "+n+".asset");return t;
    }
    static Material M(string n,string col,float gloss,Texture2D map=null,float bounce=0)
    {
        var m=new Material(Shader.Find("Standard")){color=H(col),mainTexture=map};m.SetFloat("_Glossiness",gloss);
        if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(col)*bounce);if(map)m.SetTexture("_EmissionMap",map);}
        AssetDatabase.CreateAsset(m,Dir+"/R09 gallery "+n+".mat");return m;
    }
    static Material Sky(string n,Texture2D t)
    {
        var m=new Material(Shader.Find("Unlit/Texture")){mainTexture=t};AssetDatabase.CreateAsset(m,Dir+"/R09 gallery "+n+".mat");return m;
    }
    static MeshRenderer R(Transform p,string n)=>p.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name==n);
    static void Spot(string n,Transform p,Vector3 loc,Vector3 target,string col,float lux,float range,float wide,float inner)
    {
       var o=G(n,p,loc);o.rotation=Quaternion.LookRotation(target-loc);
       var l=o.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.color=H(col);l.intensity=lux;l.range=range;l.spotAngle=wide;l.innerSpotAngle=inner;
       l.cullingMask=~(1<<29);l.shadows=LightShadows.None;
    }
    sealed class BuildMesh
    {
       readonly List<Vector3> pts=new();readonly List<Vector2> uv=new();
       readonly List<int>[] ids={new(),new(),new(),new()};
       public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat)
       {
          int k=pts.Count;pts.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});ids[mat].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
          // Two independent sides permit this same live sectional half-profile to be fitted to an outward or return-facing frame.
          k=pts.Count;pts.AddRange(new[]{d,c,b,a});uv.AddRange(new[]{Vector2.up,Vector2.one,Vector2.right,Vector2.zero});ids[mat].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
       }
       // Seven edges are manufactured as a slightly chamfered strip rather than cap rectangles atop one another.
       public void Rail(float x0,float x1,float y0,float y1,float z0,float z1,float cut,int mat)
       {
          var p=new[]{new Vector2(x0+cut,y0),new Vector2(x1-cut,y0),new Vector2(x1,y0+cut),new Vector2(x1,y1-cut),
                 new Vector2(x1-cut,y1),new Vector2(x0+cut,y1),new Vector2(x0,y1-cut),new Vector2(x0,y0+cut)};
          var mid=new Vector2((x0+x1)*.5f,(y0+y1)*.5f);
          for(int j=0;j<p.Length;j++){
             var a=p[j];var b=p[(j+1)%p.Length];
             Q(V(a.x,a.y,z0),V(b.x,b.y,z0),V(b.x,b.y,z1),V(a.x,a.y,z1),mat);
             var m=Vector2.Lerp(a,b,.5f);
             Q(V(mid.x,mid.y,z0),V(a.x,a.y,z0),V(m.x,m.y,z0),V(b.x,b.y,z0),mat);
             Q(V(mid.x,mid.y,z1),V(b.x,b.y,z1),V(m.x,m.y,z1),V(a.x,a.y,z1),mat);
          }
       }
       public Mesh Save(string label)
       {
          var m=new Mesh{name=label};m.SetVertices(pts);m.SetUVs(0,uv);m.subMeshCount=4;
          for(int i=0;i<ids.Length;i++)m.SetTriangles(ids[i],i);
          m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,Dir+"/R09 gallery "+label+".asset");return m;
       }
    }
    static Mesh Datum()
    {
       var m=new BuildMesh();
       // Measured to the existing model envelope. The top three plies and surviving folded return are the same at all scales.
       m.Rail(-.505f,.505f,.340f,.423f,-.440f,-.306f,.022f,0);
       m.Rail(-.492f,.492f,.317f,.349f,-.446f,-.306f,.012f,1);
       m.Rail(-.478f,.478f,.305f,.320f,-.454f,-.308f,.006f,0);
       m.Rail(-.508f,-.386f,-.306f,.344f,-.448f,-.328f,.017f,2);
       m.Rail(.386f,.508f,-.306f,.344f,-.448f,-.328f,.017f,2);
       // The existing original red block remains; repeated shorter shoulders make its off-center index unmistakable.
       m.Rail(.335f,.400f,-.138f,.184f,-.461f,-.419f,.012f,3);
       m.Rail(.344f,.388f,.191f,.239f,-.453f,-.423f,.014f,1);
       return m.Save("one R09 lintel and indexed jamb at three scales");
    }
    static MeshRenderer Put(string title,Transform p,Mesh m,Material[] mats,Vector3 origin,Vector3 size,float yaw,bool local=false)
    {
       var g=G(title,p,origin,local);g.localScale=size;g.localRotation=Quaternion.Euler(0,yaw,0);
       g.gameObject.AddComponent<MeshFilter>().sharedMesh=m;var r=g.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
       r.shadowCastingMode=ShadowCastingMode.Off;return r;
    }
    public static void Prepare()
    {
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var q=l.cargo;var d=l.desk;
          Need(q&&d.transform.Cast<Transform>().Any(t=>t.name=="P2H / paper folds from drawing to room"),"start from delivered v44");
          Need(!q.transform.Cast<Transform>().Any(t=>t.name=="P2I / one recognisable room at every scale"),"not a source already modified");
          var b=q.transform.Cast<Transform>().Single(t=>t.name=="L1 close receiving shelf with continuous corridor");
          var c=q.transform.Cast<Transform>().Single(t=>t.name=="L2 fixed R09 interior with aligned triangular index");
          var a=q.transform.Cast<Transform>().Single(t=>t.name=="L0 source annex / matching furniture at the player's real scale");
          Physics.SyncTransforms();var cols=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();var old=cols.Select(Seal).ToArray();
          var follow=new[]{q.shell,q.bearing,q.frontShutter,q.gateCap,q.sourceFoot,q.receiveFoot,q.mountFoot,q.surfaceFoot,q.insideDoor,d.goodFlap,d.endingGate};
          var id=follow.Select(x=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.localPosition:F6}|{x.localRotation:F6}|{x.localScale:F6}|{x.gameObject.activeSelf}")).ToArray();

          var gallery=G("P2I / one recognisable room at every scale",q.transform,Vector3.zero);
          var apron=G("From lifted tracing paper into the room receiver",gallery,Vector3.zero);
          var src=G("Model makers source bench beneath soft glass",gallery,Vector3.zero);
          var into=G("Inside the exact model section, now architectural",gallery,Vector3.zero);
          var skyWindow=G("One real direction of late morning enters the room",gallery,Vector3.zero);
          var chip=T("true dense compressed paper fibres",768,768,(u,v)=>{
             float s=.83f+.11f*Mathf.PerlinNoise(62.37f*u,v*43.14f)+.062f*Mathf.PerlinNoise(u*8.71f,v*20.61f)+.036f*Mathf.PerlinNoise(199.71f*u,217.32f*v);
             return new Color(s,s,s);
          });
          var timber=T("oiled ash stretched along the actual cabinet",768,768,(u,v)=>{
             float e=.73f+.17f*Mathf.PerlinNoise(u*83.12f,v*5.98f)+.10f*Mathf.PerlinNoise(u*15.74f,v*39.17f)+.048f*Mathf.PerlinNoise(u*172.65f,v*12.31f);
             return new Color(e,e,e);
          });
          var chalk=T("weathered uneven cast sound panel",512,768,(u,v)=>{
             float a=Mathf.PerlinNoise(u*11.87f+21,v*17.47f),b=Mathf.PerlinNoise(u*72.91f,v*83.72f);
             return Color.Lerp(H("b9b2a0"),H("e8d9bb"),.38f+a*.51f+b*.13f);
          });
          var skyTex=T("quiet shallow rooftop light through the side reveal",512,640,(u,v)=>{
             var band=Color.Lerp(H("ded5af"),H("9eb3ad"),Mathf.SmoothStep(0,1,v));
             return Color.Lerp(band,H("ece0bc"),Mathf.Clamp01((Mathf.PerlinNoise(u*5.35f+.23f,v*8.1f)-.34f)*.37f));
          },false);
          var cream=M("paper lamina carries into the full standing threshold","d9c5a0",.22f,chip,.10f);
          var burl=M("exposed ash fibres at the bevel","b29670",.25f,timber,.085f);
          var warm=M("quiet daylight onto little chalk sections","bfb29b",.20f,chalk,.12f);
          var lime=M("warm stone paper section to the eye","d0c6a5",.18f,chalk,.09f);
          var shade=M("blue green graphite in the workshop floor shadow","535d53",.25f,chalk,.087f);
          var blue=M("same blue gray structural edge at all three views","526964",.24f,chip,.11f);
          var red=M("cinnabar indexing mark, one physical registration datum","9a4938",.24f,chip,.135f);
          var back=M("warm painted hardboard in the enclosed side","868675",.22f,chalk,.083f);
          var walnut=M("condensed oak below tabletop","775e4b",.23f,timber,.074f);
          var iron=M("dark anodised feed slot darker than the face","48544d",.32f,chip,.072f);
          var sky=Sky("soft sky matte inside actual window throat",skyTex);

          // Replace the P2H board above the red portal, not its gate. Two supported returns under one deep layered head.
          foreach(string s0 in new[]{"Actual plaster mass behind far reference red hatch","Single rough lintel wraps the working room mouth without changing its support"}){
              var r=R(d.transform,s0);Need(r.GetComponent<Collider>()==null,"only the visual gray plate can be removed");r.enabled=false;
          }
          B("Paper room end upright connects to the wall beneath the overhead",apron,135.93f,7.77f,62.54f,.56f,2.87f,.32f,warm);
          B("Corresponding outer upright leaves the original red doorway opening",apron,135.93f,7.77f,64.92f,.59f,2.87f,.29f,warm);
          B("Transom actual warm assembly spans both Q08 returns",apron,135.93f,9.09f,63.74f,.78f,.32f,2.76f,burl);
          B("Deep paper lintel underside continues into the lower workshop",apron,136.16f,8.875f,63.72f,.97f,.085f,2.57f,cream);
          B("Distant return below the narrow daylight slit",apron,137.36f,8.94f,63.75f,.74f,.20f,2.76f,blue);
          B("Receiver side low beam sinks into the floor instead of hovering over the red door",apron,137.20f,6.06f,63.77f,2.37f,.33f,3.60f,walnut);
          B("Tall wall beyond the real strip comes back softly to the broad left",apron,139.86f,9.43f,66.25f,5.83f,1.72f,.45f,lime);

          // There is one carried cargo asset. The single authored folded end is shared with its two architectural counterparts.
          var end=Datum();var mats=new[]{cream,burl,blue,red};
          var sample=Put("L0 object section cut applies to the same carried shell",q.shell,end,mats,Vector3.zero,Vector3.one,0,true);
          var outside=Put("L1 doorway throat folds exactly the same material edge",b,end,mats,V(148.00f,7.49f,63.735f),V(-2.045f,2.93f,.73f),90);
          var inside=Put("L2 returning throat folds exactly the same material edge",c,end,mats,V(152.13f,7.49f,59.555f),V(2.045f,2.93f,.73f),-90);
          // Recover the actual original legible index after adding the deeper cut. Its stencil remains a true painted mesh.
          Transform Tag(Transform t)=>t.GetComponentsInChildren<Transform>(true).Single(v=>v.name=="Painted physical stencil / R09");
          void Ink(Transform t){foreach(var g in t.GetComponentsInChildren<MeshRenderer>(true))g.sharedMaterial=iron;}
          var tag0=Tag(q.shell);tag0.localPosition=V(-.095f,.372f,-.452f);Ink(tag0);
          var tag1=Tag(b);tag1.position=V(147.655f,8.592f,63.738f);Ink(tag1);
          var tag2=Tag(c);tag2.position=V(152.477f,8.592f,59.556f);Ink(tag2);
          Need(sample.transform.parent==q.shell&&outside.GetComponent<MeshFilter>().sharedMesh==end&&inside.GetComponent<MeshFilter>().sharedMesh==end&&
                sample.GetComponent<MeshFilter>().sharedMesh==end,"repeat actual material profile, not three separately approximated meshes");
          R(q.shell,"Same paper specimen base, at nominal width = 1 model unit").sharedMaterial=cream;
          R(q.shell,"Cut lintel leaves the specimen open at the front").sharedMaterial=cream;
          foreach(var m in q.shell.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="One actual shell side"))m.sharedMaterial=blue;
          // Original key locations and gameplay references are unchanged; the render-only old red bumps now sit behind the same shared visible profile.
          R(q.shell,"Shared off-centre red bearer / preserved in L2").enabled=false;
          R(q.transform,"L1 R09 matching index").enabled=false;
          R(q.transform,"Identical off-centre red index on the L2 frame").enabled=false;
          R(q.transform,"L1 shell opening lintel").sharedMaterial=cream;R(q.transform,"L2 matching lintel").sharedMaterial=cream;
          foreach(var m in q.transform.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="L1 R09 frame jamb"||r.name=="L2 replica of the entrance jamb"))
              m.sharedMaterial=blue;
          R(q.transform,"L1 north model wall").sharedMaterial=warm;R(q.transform,"L1 end cap viewed through the prepared room threshold").sharedMaterial=shade;
          R(q.transform,"L1 floor exactly meets the Q08 room cap plane").sharedMaterial=burl;
          R(q.transform,"L0 continuous source deck").sharedMaterial=burl;
          q.frontShutter.GetComponent<MeshRenderer>().sharedMaterial=shade;
          R(q.transform,"L2 continuous fixed floor (not part of the scaled cargo object)").sharedMaterial=burl;
          R(q.transform,"L2 matching left side").sharedMaterial=blue;R(q.transform,"L2 matching right side").sharedMaterial=blue;
          R(q.transform,"L2 matching back face behind the entry arch").sharedMaterial=shade;
          R(q.transform,"L2 fixed right ceiling lip").sharedMaterial=cream;

          // Receiver foyer has a true overhead canopy interrupted by one broad recessed clerestory rather than uniformly open gray sky.
          B("Lower supported span on receiving gallery north side",apron,142.11f,8.84f,66.12f,9.93f,.26f,.82f,burl);
          B("North broad window placed behind the receiver workshop's wall",apron,144.51f,9.79f,66.87f,7.42f,2.12f,.17f,sky);
          B("Daylit farther sill behind the receiving gallery opening",apron,144.51f,8.78f,66.87f,7.72f,.28f,.74f,lime);
          B("High recessed cap one continuous span, distinct from the low door head",apron,144.57f,10.98f,66.38f,8.15f,.55f,1.36f,warm);
          B("Broad western stone shoulder up to the new real canopy",apron,140.66f,9.81f,66.41f,.52f,2.44f,.63f,lime);
          foreach(float x in new[]{145.78f,148.28f})B("Deep stone returns at uneven distances from the receiving shell",apron,x,9.81f,66.36f,.20f,2.42f,.67f,blue);
          B("Daylight silhouette visible through near glazing instead of bare sky",apron,144.61f,8.92f,70.04f,7.90f,3.36f,.57f,warm);
          B("True outside roof cut catches the morning stripe at another depth",apron,144.62f,10.74f,70.06f,8.25f,.26f,1.24f,burl);
          B("Wide low roof pitches away from the receiver leaving sky",apron,140.36f,10.49f,63.26f,6.69f,.28f,4.06f,shade).rotation=Quaternion.Euler(-6.5f,0,0);
          B("Single rectangular slot above the real sealed guide window",src,143.03f,9.39f,61.55f,2.76f,1.43f,.22f,sky);
          B("Far sill over source slot angled into actual receiving wall",src,143.06f,8.86f,61.39f,2.86f,.23f,.65f,cream);
          B("Low canopy over source bench, never replaces sealed rail and its proof marks",src,140.61f,9.49f,58.13f,5.62f,.35f,2.75f,blue);
          B("Source wall put back over existing workbench from table scale",src,142.45f,9.00f,56.77f,8.70f,.45f,.49f,warm);
          B("Storage space under the exact source stand, not a second R09 tray",src,143f,6.01f,59.24f,1.53f,.43f,.97f,walnut);
          B("Actual working table's far laminated inset",src,146.65f,7.10f,58.92f,.25f,1.49f,3.93f,back);
          B("Long ash joint under real mount recess, not another heat map",apron,144.49f,6.08f,65.52f,6.25f,.40f,1.11f,walnut);

          // Once inside the entered R09, it is a low inhabited section of the model, not a generic blue-grey box.
          B("Warm endgrain of tall raised ceiling follows surviving model lamination",into,156.37f,9.69f,59.98f,7.76f,.40f,2.33f,cream).rotation=Quaternion.Euler(-11.9f,0,0);
          B("Deep warm window lower rim rests on older R09 wall",into,155.98f,8.92f,57.74f,7.96f,.16f,.62f,burl);
          B("Soft view of tangible pale opposite surface through slit",into,156.12f,9.54f,56.53f,7.69f,1.31f,.12f,sky);
          B("Stone foreground wall to ceiling return on left",into,152.71f,9.62f,57.57f,1.32f,1.47f,.78f,warm);
          B("Opposite wall reads below high glazing at nearer depth",into,156.41f,8.63f,55.02f,8.57f,2.44f,.51f,lime);
          B("Wider rolling sky break at the exit instead of a solid ceiling",into,158.94f,9.97f,57.66f,1.62f,.55f,.64f,burl);
          B("Deep empty space stays above native player eye height",into,157.14f,10.25f,57.79f,3.56f,.34f,.75f,warm);
          B("Right clerestory has an actual inside rail with a long visible underside",into,155.69f,9.12f,61.12f,7.20f,.17f,.48f,burl);
          B("A distant return wing gives the backlight depth on turning",into,155.81f,9.88f,62.03f,7.85f,2.15f,.42f,back);
          B("One long grounded wainscot in the fixed model interior",into,156.57f,6.56f,57.94f,7.21f,.39f,.13f,shade);
          B("Finish pale paper floor held by a warm edge, not upper decorative tape",into,156.57f,6.41f,61.13f,7.19f,.10f,.13f,burl);
          B("Front reveal in the far axis like a folded frame, enough clear headroom",into,158.66f,8.86f,59.78f,.48f,.22f,2.97f,cream);
          B("One illuminated right edge shows depth before gate opens",into,158.66f,7.60f,61.16f,.46f,2.26f,.17f,burl);
          B("The related darker fold opposite ends before the next whole room",into,158.66f,7.60f,58.39f,.46f,2.26f,.15f,blue);
          B("Old casing faces toward entering light on just one side of the frame",into,152.13f,9.02f,59.57f,.37f,.13f,2.13f,warm);

          Spot("Soft daylight skims miniature paper from deeper west studio",skyWindow,V(142.27f,9.08f,57.52f),V(143.0f,7.33f,59.2f),"fff0c6",.44f,5.45f,50,27);
          Spot("Daylit receiving bench draws the eye from paper across to real red key",skyWindow,V(146.07f,9.72f,65.62f),V(145.98f,7.4f,64.78f),"ffdfae",1.11f,6.13f,74,36);
          Spot("Side light makes the real locked doorway retain an honest deeper black",skyWindow,V(147.18f,9.13f,62.0f),V(147.95f,7.0f,63.72f),"d4e6d8",1.24f,6.45f,53,29);
          Spot("Narrow bright shape at far edge of actual entered R09",skyWindow,V(157.11f,9.16f,57.16f),V(158.59f,6.34f,60.01f),"ffe7ad",1.47f,7.78f,61,34);
          Spot("Return collar catches same angled glancing light as the scale model",skyWindow,V(154.01f,9.19f,57.41f),V(152.18f,7.72f,59.88f),"efdcbc",.95f,7.17f,59,30);
          Need(gallery.GetComponentsInChildren<MeshRenderer>(true).All(r=>r.sharedMaterials.All(m=>m&&m.name!="Default-Material")),"no dummy materials on authored set");
          Physics.SyncTransforms();
          Need(old.SequenceEqual(cols.Select(Seal))&&s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==old.Length,"art cannot change physics");
          Need(id.SequenceEqual(follow.Select(x=>FormattableString.Invariant($"{x.GetInstanceID()}|{x.localPosition:F6}|{x.localRotation:F6}|{x.localScale:F6}|{x.gameObject.activeSelf}"))),
              "single live shell and gate identities, placement, visibility state and action anchors stay exact");
          File.WriteAllText(Path.Combine(qa,"r09-gallery-seal.txt"),$"{cols.Length} exact collider signatures untouched. Model, mount, locks and original interaction transforms intact. One actual authored folded throat mesh used on the unique moving shell and the fixed R09 surface/inside thresholds. Removed only 2 visual Q08 over-door shapes; no new movement, control or object duplication.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated artwork");
          AssetDatabase.SaveAssets();EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
}
