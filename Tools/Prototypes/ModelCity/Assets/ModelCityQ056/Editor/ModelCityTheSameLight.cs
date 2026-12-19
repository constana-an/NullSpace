using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ModelCityTheSameLight {
   const string D="Assets/ModelCityQ056/P3V ";
   static Vector3 V(float x,float y,float z)=>new(x,y,z);
   static void Need(bool a,string s){if(!a)throw new InvalidOperationException(s);}
   static Color C(string x){if(!ColorUtility.TryParseHtmlString("#"+x,out var c))throw new Exception(x);return c;}
   static string Col(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.gameObject.activeInHierarchy}|{c.enabled}|{c.isTrigger}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
   static string Lit(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.type}|{l.color}|{l.range:F6}|{l.intensity:F6}|{l.transform.position:F6}|{l.transform.rotation:F6}|{l.shadows}");
   static string Art(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.transform.position:F6}|{r.transform.rotation:F6}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}");
   sealed class Geo {
      readonly List<Vector3> v=new();readonly List<Vector2> uv=new();
      readonly List<int>[] t=Enumerable.Range(0,5).Select(i=>new List<int>()).ToArray();
      public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int m){
         int j=v.Count;foreach(var p in new[]{a,b,c,d}){v.Add(p);uv.Add((Mathf.Abs(normal.y)>.6f?new Vector2(p.x,p.z):Mathf.Abs(normal.x)>.6f?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*.81f);}
         t[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2});
      }
      public void B(float x,float y,float z,float X,float Y,float Z,int m,int end=-1){
         Need(x<X&&y<Y&&z<Z,"sectional join positive");if(end<0)end=m;
         var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
         var e=V(x,y,Z);var f=V(X,y,Z);var g=V(X,Y,Z);var h=V(x,Y,Z);
         Q(a,b,c,d,Vector3.back,m);Q(e,f,g,h,Vector3.forward,m);Q(a,e,h,d,Vector3.left,m);Q(b,f,g,c,Vector3.right,m);
         Q(d,c,g,h,Vector3.up,end);Q(a,b,f,e,Vector3.down,m);
      }
      public Mesh Save(string id){
          var g=new Mesh{name=id};g.SetVertices(v);g.SetUVs(0,uv);g.subMeshCount=t.Length;
          for(int j=0;j<t.Length;j++)g.SetTriangles(t[j],j);
          g.RecalculateNormals();g.RecalculateBounds();
          string f=D+id+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(f);if(old){EditorUtility.CopySerialized(g,old);UnityEngine.Object.DestroyImmediate(g);return old;}
          AssetDatabase.CreateAsset(g,f);return g;
      }
   }
   static Material Mat(string n,string col,string src){
      string f=D+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
      if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,f);}
      m.color=C(col);m.mainTexture=string.IsNullOrEmpty(src)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(src);m.SetFloat("_Glossiness",.13f);
      return m;
   }
   static MeshRenderer Put(string name,Transform p,Geo g,string asset,Material[] ms,int layer,bool cast=false){
       var o=new GameObject(name){layer=layer};o.transform.SetParent(p,false);
       o.AddComponent<MeshFilter>().sharedMesh=g.Save(asset);
       var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=ms;r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
       return r;
   }
   static Material Cast(string name,Material old,bool upper){
       Need(old&&old.shader.name=="NullSpace/ModelCity/LinkedProjection","the exact old ink path is retained");
       string f=D+name+".mat";
       var data=new Material(old.shader){name=name};
       foreach(string k in new[]{"_Strength","_Solid","_JoinGlow","_InkProgress","_Turn"})data.SetFloat(k,old.GetFloat(k));
       Need(data.HasProperty("_Breath"),"final shadow shader did not import the optical control");
       data.SetColor("_Ink",C("343b3f"));data.SetColor("_Bone",C("626659"));
       data.SetFloat("_Edge",upper?.115f:.17f);
       data.SetFloat("_Breath",1f);
       var m=AssetDatabase.LoadAssetAtPath<Material>(f);
       if(!m){m=data;AssetDatabase.CreateAsset(m,f);}else{EditorUtility.CopySerialized(data,m);UnityEngine.Object.DestroyImmediate(data);}
       EditorUtility.SetDirty(m);
       Need(m.HasProperty("_Breath")&&Mathf.Approximately(m.GetFloat("_Breath"),1f),"optical control did not survive asset save");
       return m;
   }
   public static void Prepare(){
     string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
     try{
       var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
       T[] All<T>() where T:Component=>s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).ToArray();
       var link=All<ModelCityQ056>().Single();
       var rs=All<MeshRenderer>();MeshRenderer Find(string n)=>rs.Single(x=>x.name==n);
       Physics.SyncTransforms();var coll=All<Collider>().Select(Col).ToArray();var light=All<Light>().Select(Lit).ToArray();
       var oldUpper=link.sun.bridgeSurface.Single() as MeshRenderer;
       var a=link.shadowLook.nearInk;var b=link.shadowLook.farInk;
       var head=Find("Sun Court turned enamel bowl, mounted on the original inclined arm");
       var actual=new[]{a,b,oldUpper,head};var exact=actual.Select(Art).ToArray();
       var original=link.sun.bridgeCollision.Single();
       Need(original is MeshCollider&&a&&b&&oldUpper&&head&&link.northGallery.GetComponentInChildren<NorthInspectionGlass>(true),"old exact fixture, reflection and support");
       var ceiling=Find("P3S actual upper west sill leads to the old lens");
       Need(ceiling.enabled&&!ceiling.GetComponent<Collider>()&&ceiling.bounds.center.x>122.30f&&ceiling.bounds.center.x<122.46f,
           "only the original upper false deep pocket skin is being replaced");
       var column=rs.Single(r=>r.enabled&&r.name=="High opening end columns"&&r.bounds.center.x<122.60f&&r.bounds.center.z>74.91f&&r.bounds.center.z<75.18f);
       var oldBounds=column.bounds;
       var root=new GameObject("P3V / two prints and an actual open high frame").transform;
       var style=new[]{
         Mat("dark reveal from old ash side","61574a","Assets/ModelCityBeyond/P3Q curled warm timber grain.asset"),
         Mat("old light passage plaster","b8ae96","Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset"),
         Mat("quiet oxidized section end","6c756a","Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset"),
         Mat("same warm end strip of birch","bd986d","Assets/ModelCityBeyond/P3Q curled warm timber grain.asset"),
         Mat("viewing arch cut into old wall","9b8470","Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset")
       };
       ceiling.enabled=false;column.enabled=false;
       var frame=new Geo();
       frame.B(122.253f,8.487f,74.925f,122.539f,8.639f,78.670f,0,3);
       frame.B(122.199f,10.968f,74.925f,122.524f,11.171f,78.670f,1,3);
       frame.B(122.305f,8.520f,74.925f,122.413f,10.982f,75.004f,0,3);
       frame.B(122.342f,8.515f,78.530f,122.442f,10.982f,78.650f,0,3);
       // Real recessed splayed haunches, not a screen graphic or an oversized solid member at eye height.
       for(int i=0;i<16;i++){
          float z=75.008f+i*.039f,Z=z+.039f;
          float y=10.61f+.35f*Mathf.Sqrt(i/16f),Y=10.61f+.35f*Mathf.Sqrt((i+1f)/16f);
          frame.Q(V(122.293f,y,z),V(122.293f,Y,Z),V(122.293f,11.01f,Z),V(122.293f,11.01f,z),Vector3.right,0);
          frame.Q(V(122.293f,y,z),V(122.293f,Y,Z),V(122.114f,Y,Z),V(122.114f,y,z),Vector3.down,3);
       }
       Put("P3V quiet high sight opening above the original Q07 railing",root,frame,"splayed aperture physically resected along the lookout",style,ceiling.gameObject.layer);
       // An actual native silhouette audit traced 90 / 80 / 68 covered bridge pixels to this rendered
       // Q06 guard, not to the lamp, projection, scene depth or visual floor. Keep the old safety collision
       // and the full visible barrier, but substitute true lightly glazed panels with a slender timber cap.
       var oldGuard=Find("P3S open original Q06 railing still keeps the real bridge safe");var gr=oldGuard.bounds;
       Need(oldGuard.enabled&&!oldGuard.GetComponent<Collider>()&&Mathf.Abs(gr.center.z-60.045f)<.09f&&gr.min.x>109.73f,
            "exact measured guard skin, not the colliding source or a wire at the other bank");
       var priorCollision=rs.Single(r=>r.name=="Opaque north edge rail outside the passage"&&r.bounds.center.x>111f).GetComponent<BoxCollider>();
       Need(priorCollision&&priorCollision.enabled,"original continuous safety barrier still holds");
       oldGuard.enabled=false;
       var rail=new Geo();float x=gr.min.x,X=gr.max.x;
       rail.B(x,gr.min.y,59.979f,X,gr.min.y+.028f,60.126f,0,3);
       rail.B(x,gr.max.y-.018f,59.992f,X,gr.max.y-.002f,60.123f,3,3);
       foreach(float frac in new[]{.010f,.496f,.989f}){
           float j=Mathf.Lerp(x,X,frac);
           rail.B(j-.017f,gr.min.y+.013f,59.988f,j+.017f,gr.max.y-.009f,60.117f,0,3);
       }
       Put("P3V narrower north guard framing with original full-height protection",root,rail,"spatial support at the existing bottom and upper rail",style,oldGuard.gameObject.layer);
       var panes=new Geo();
       panes.B(x+.027f,gr.min.y+.017f,60.044f,X-.026f,gr.max.y-.017f,60.071f,0,0);
       var pane=Mat("pale actual Q06 protective glass","b1c6ba",null);
       pane.color=new Color(.72f,.78f,.73f,.108f);pane.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
       pane.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);pane.SetInt("_ZWrite",0);pane.SetFloat("_Mode",2f);
       pane.EnableKeyword("_ALPHABLEND_ON");pane.SetOverrideTag("RenderType","Transparent");pane.renderQueue=2998;
       EditorUtility.SetDirty(pane);
       Put("P3V glass in front of the real guarded edge stays optically open from above",root,panes,"real north guard transparent pane with physical original barrier",new[]{pane,pane,pane,pane,pane},oldGuard.gameObject.layer);
       // Bind both projections and the supported span to the same palette, falloff and asymmetric optical signature.
       // _Solid is still set by the original surfaces, and only their original controller makes them visible.
       var ghost=Cast("one soft optical ink in both original lower prints",a.sharedMaterial,false);
       var upper=Cast("matched penumbra on the real supported span",oldUpper.sharedMaterial,true);
       a.sharedMaterial=b.sharedMaterial=ghost;oldUpper.sharedMaterial=upper;
       Need(exact.SequenceEqual(actual.Select(Art))&&link.sun.bridgeCollision.Single()==original&&
            coll.SequenceEqual(All<Collider>().Select(Col))&&light.SequenceEqual(All<Light>().Select(Lit)),
            "attached optics and support changed; this pass may touch only the actual surface materials and upper non-walkable sight-line skins");
       Need(oldBounds.max.y>11f&&link.northGallery.GetComponentInChildren<NorthInspectionGlass>(true),"existing safe section still intact");
       EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"linked scene saving");AssetDatabase.SaveAssets();
       Need(new[]{ghost,upper}.All(m=>File.ReadAllText(AssetDatabase.GetAssetPath(m)).Contains("_Breath: 1")),
         "both materials must actually serialize the optical shader switch even when generated twice");
       File.WriteAllText(Path.Combine(q,"p3v-light-seal.txt"),$"PASS: retained the same two projection renderers (same geometry, axes and phase), the original lamp and render, the active bridge renderer and its original MeshCollider. Applying a non-luminous family of asymmetric soft signatures to the two lower sheets and original supported footprint. Opened two upper sight-line skins and re-skinned the measured far guard without hiding its actual barrier; {coll.Length} unchanged colliders, all existing {light.Length} actual light records and working original mirror unchanged.\n");
       EditorApplication.Exit(0);
     }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(q,"p3v-light-failure.txt"),e.ToString());EditorApplication.Exit(74);}
   }
}
