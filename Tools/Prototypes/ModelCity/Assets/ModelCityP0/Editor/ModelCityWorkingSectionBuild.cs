using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityWorkingSectionBuild
{
    const string Opening="Assets/ModelCityP0/ModelCity_P0.unity";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    public static void Need(bool b,string s){if(!b)throw new InvalidOperationException(s);}
    public static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    public static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    public static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{string.Join(",",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}|{(r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0)}");
    public static Material Finish(string folder,string n,string color,Texture2D t=null){
       string p=$"Assets/{folder}/P4Q {n}.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
       if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,p);}
       Need(ColorUtility.TryParseHtmlString("#"+color,out var c),color);
       m.color=c;m.mainTexture=t;m.SetFloat("_Glossiness",.095f);EditorUtility.SetDirty(m);return m;
    }
    public sealed class Stock {
       readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
       public Stock(int parts=1){ix=Enumerable.Range(0,parts).Select(_=>new List<int>()).ToArray();}
       public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m=0,float scale=1f){
           int i=v.Count;
           foreach(var w in new[]{a,b,c,d}){
             v.Add(w);uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(w.x,w.z):Mathf.Abs(n.z)>.55f?new Vector2(w.x,w.y):new Vector2(w.z,w.y))*scale);
           }
           ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
       }
       public void Beam(Vector3 p,Vector3 q,float w,int m){
          var d=(q-p).normalized;Vector3 n=Mathf.Abs(d.z)>.93f?Vector3.up:Vector3.forward;
          var x=Vector3.Cross(d,n).normalized*w*.5f;var y=Vector3.Cross(d,x).normalized*w*.5f;
          Q(p-x-y,q-x-y,q+x-y,p+x-y,-y,m,8);Q(p-x+y,q-x+y,q+x+y,p+x+y,y,m,8);
          Q(p-x-y,p-x+y,q-x+y,q-x-y,-x,m,8);Q(p+x-y,p+x+y,q+x+y,q+x-y,x,m,8);
          Q(p-x-y,p+x-y,p+x+y,p-x+y,-d,m,8);Q(q-x-y,q+x-y,q+x+y,q-x+y,d,m,8);
       }
       public void B(Vector3 a,Vector3 b,int part=0,float ratio=1f){
          Need(b.x>a.x&&b.y>a.y&&b.z>a.z,"piece must have actual positive thickness");
          var c=V(b.x,a.y,a.z);var d=V(b.x,b.y,a.z);var e=V(a.x,b.y,a.z);
          var f=V(a.x,a.y,b.z);var g=V(b.x,a.y,b.z);var h=V(a.x,b.y,b.z);
          Q(a,c,d,e,Vector3.back,part,ratio);Q(f,g,b,h,Vector3.forward,part,ratio);Q(a,f,h,e,Vector3.left,part,ratio);
          Q(c,g,b,d,Vector3.right,part,ratio);Q(e,d,b,h,Vector3.up,part,ratio);Q(a,c,g,f,Vector3.down,part,ratio);
       }
       public Mesh Save(string folder,string n){
          var path=$"Assets/{folder}/P4Q {n}.asset";
          var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);var m=new Mesh{name=n};
          m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
          for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
          m.RecalculateNormals();m.RecalculateBounds();
          if(!old){AssetDatabase.CreateAsset(m,path);return m;}
          EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
      }
    }
    public static MeshRenderer Put(Transform parent,string n,int layer,Mesh mesh,params Material[] mats){
       var go=new GameObject(n){layer=layer};go.transform.SetParent(parent,true);go.transform.position=Vector3.zero;go.transform.rotation=Quaternion.identity;
       go.AddComponent<MeshFilter>().sharedMesh=mesh;
       var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene(Opening);var p=All<ModelCityP0>(s).Single();
          var phase=All<ModelCityOpeningWorkbenchSiting>(s).Single();var baseline=All<ModelCityOpeningUnfinishedMiniature>(s).Single();
          var slab=All<MeshRenderer>(s).Single(r=>r.name=="The actual reachable edge of the solid working table");
          var square=All<MeshRenderer>(s).Single(r=>r.name=="P3H actual hand-size folding square");
          Physics.SyncTransforms();var c=All<Collider>(s).Select(C).ToArray();var l=All<Light>(s).Select(L).ToArray();var old=All<MeshRenderer>(s);var rs=old.Select(R).ToArray();
          Need(baseline.openedShell.enabled&&slab.GetComponent<Collider>()&&square.enabled,"P4P true same open model and actual P4N table");
          var root=new GameObject("P4Q / unfinished workshop section rises out of its own laid cut plan").AddComponent<ModelCityOpeningWorkingSection>();
          root.transform.SetParent(p.studio,true);root.previous=baseline;
          var dust=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset");
          var cream=Finish("ModelCityP0","raw exposed section of open workshop paper","ccba91",dust);
          var outside=Finish("ModelCityP0","warm grey side of the same draft cut","a69675",dust);
          var roof=Finish("ModelCityP0","blue-grey already clad portion of the draft roof","586c75",dust);
          var inner=Finish("ModelCityP0","warm inside face of the unfinished cut paper","776556",dust);
          var red=Finish("ModelCityP0","oxidized small gate glimpsed inside the draft","885044",dust);
          const float X=-37.514f,Z=-2.083f,Y=.828f;
          Vector3 P(float x,float y,float z)=>V(X+x,Y+y,Z+z);
          var form=new Stock(5);var lid=new Stock(2);
          // Existing small section remains the inner 1:50 assembly. A larger
          // unroofed paper bay on the same real drafting stock reveals how it fits.
          form.B(P(-.225f,.002f,-.149f),P(-.064f,.009f,.111f),1,8);
          form.B(P(-.232f,.001f,-.152f),P(-.063f,.0046f,.116f),0,8);
          foreach(float z in new[]{-.138f,.084f}){
             form.B(P(-.222f,.008f,z),P(-.154f,.106f,z+.012f),1,8);
             form.B(P(-.223f,.105f,z-.0022f),P(-.151f,.1115f,z+.0113f),0,8);
          }
          // The generous open side is physically supported, and the finite end
          // stops rather than presenting a vertical sign to the entry.
          form.B(P(-.218f,.008f,-.106f),P(-.205f,.097f,.083f),3,8);
          form.B(P(-.221f,.093f,-.112f),P(-.198f,.099f,.086f),0,8);
          form.B(P(-.052f,.0085f,-.100f),P(-.038f,.105f,-.082f),1,8);
          form.B(P(-.052f,.0085f,.058f),P(-.038f,.105f,.075f),3,8);
          for(int k=0;k<3;k++){
             float z=-.104f+k*.080f;var a=P(-.214f,.100f,z);var b=P(-.144f,.224f,z);var d=P(-.046f,.104f,z);
             form.Beam(a,b,.0094f,0);form.Beam(b,d,.0088f,0);
             form.Beam(P(-.203f,.099f,z),P(-.049f,.104f,z),.0070f,3);
          }
          form.Beam(P(-.144f,.223f,-.118f),P(-.144f,.223f,.074f),.0066f,1);
          // Only the darker closed half receives a skin, obvious from the ordinary approach.
          void Skin(Stock m,float z0,float z1,int color){
             var a=P(-.217f,.105f,z0);var b=P(-.143f,.225f,z0);var c0=P(-.143f,.225f,z1);var d=P(-.217f,.105f,z1);
             m.Q(a,b,c0,d,Vector3.up,color,8);
             m.Q(a-Vector3.up*.0055f,b-Vector3.up*.0055f,c0-Vector3.up*.0055f,d-Vector3.up*.0055f,Vector3.down,color,8);
             m.Q(b,c0,c0-Vector3.up*.0055f,b-Vector3.up*.0055f,Vector3.right,m==lid?1:0,8);
             m.Q(a,b,b-Vector3.up*.0055f,a-Vector3.up*.0055f,Vector3.back,m==lid?1:0,8);
          }
          Skin(form,.017f,.086f,2);Skin(lid,-.115f,.019f,0);
          // The still-loose second panel is held flat by a physical piece of scrap
          // on the original near side, rather than floating or covering the folding ruler.
          form.Q(P(-.168f,.012f,-.146f),P(-.055f,.012f,-.148f),P(-.056f,.016f,-.104f),P(-.172f,.019f,-.102f),Vector3.up,2,8);
          form.B(P(-.132f,.014f,-.145f),P(-.100f,.020f,-.109f),0,8);
          form.B(P(-.051f,.013f,-.081f),P(-.038f,.097f,-.069f),4,8);
          root.halfBuilt=Put(root.transform,"Open large folded bay secured to the original unsheltered cutting model",8,
             form.Save("ModelCityP0","unfinished gable cut has real separated ribs, floor and one remaining skin"),cream,outside,roof,inner,red);
          root.temporaryLid=Put(root.transform,"Trial closing the roof would hide the important workspace opening",8,
             lid.Save("ModelCityP0","rejected cap concealing the remaining real open cut"),roof,cream);
          var turn=Quaternion.Euler(0,phase.angle,0);
          foreach(var r in new[]{root.halfBuilt,root.temporaryLid}){
             r.transform.SetPositionAndRotation(phase.pivot+turn*(-phase.pivot)+phase.offset,turn);
             r.transform.SetParent(phase.witnessRoots[0],true);
          }
          root.Select(1);Physics.SyncTransforms();
          Need(c.Length==547&&c.SequenceEqual(All<Collider>(s).Select(C))&&l.SequenceEqual(All<Light>(s).Select(L))&&rs.SequenceEqual(old.Select(R))&&
            root.halfBuilt.bounds.max.y<1.075f&&root.halfBuilt.bounds.min.y>=.825f&&square.enabled&&p.firstGateRegister,
              "retain every rigid object, original 1:50 inner draft, folding ruler, old doorway action and whole optical state");
          Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save workspace sequence");
          PlayerSettings.bundleVersion="0.93.0";AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(qa,"p4q-opening-seal.txt"),
             $"{c.Length} exact existing colliders, {l.Length} lights and {rs.Length} original render records. P4P tabletop evidence and real door left in place. Large partly roofed paper section seated on the same exact workbench, no rays, input or guides.\n");EditorApplication.Exit(0);
       }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4q-opening-error.txt"),e.ToString());EditorApplication.Exit(91);}
    }
}
