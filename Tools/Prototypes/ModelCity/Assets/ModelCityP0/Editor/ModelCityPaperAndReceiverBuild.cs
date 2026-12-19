using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityPaperAndReceiverBuild
{
    const string Opening="Assets/ModelCityP0/ModelCity_P0.unity", Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string s){if(!b)throw new InvalidOperationException(s);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{string.Join(",",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}|{(r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0)}");
    static Color K(string hex){Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),hex);return c;}
    static Material Surface(string folder,string n,string color,Texture2D texture=null){
       var f=$"Assets/{folder}/P4P {n}.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
       if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,f);}
       m.color=K(color);m.mainTexture=texture;m.SetFloat("_Glossiness",.095f);EditorUtility.SetDirty(m);return m;
    }
    sealed class Stock {
       readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
       public Stock(int parts=1){ix=Enumerable.Range(0,parts).Select(_=>new List<int>()).ToArray();}
       public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m=0,float scale=1f){
           int i=v.Count;
           foreach(var w in new[]{a,b,c,d}){
             v.Add(w);uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(w.x,w.z):Mathf.Abs(n.z)>.55f?new Vector2(w.x,w.y):new Vector2(w.z,w.y))*scale);
           }
           ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
       }
       public void B(Vector3 a,Vector3 b,int part=0,float ratio=1f){
          Need(b.x>a.x&&b.y>a.y&&b.z>a.z,"piece must have actual positive thickness");
          var c=V(b.x,a.y,a.z);var d=V(b.x,b.y,a.z);var e=V(a.x,b.y,a.z);
          var f=V(a.x,a.y,b.z);var g=V(b.x,a.y,b.z);var h=V(a.x,b.y,b.z);
          Q(a,c,d,e,Vector3.back,part,ratio);Q(f,g,b,h,Vector3.forward,part,ratio);Q(a,f,h,e,Vector3.left,part,ratio);
          Q(c,g,b,d,Vector3.right,part,ratio);Q(e,d,b,h,Vector3.up,part,ratio);Q(a,c,g,f,Vector3.down,part,ratio);
       }
       public Mesh Save(string folder,string n){
          var path=$"Assets/{folder}/P4P {n}.asset";
          var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);var m=new Mesh{name=n};
          m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
          for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
          m.RecalculateNormals();m.RecalculateBounds();
          if(!old){AssetDatabase.CreateAsset(m,path);return m;}
          EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
      }
    }
    static MeshRenderer Put(Transform parent,string n,int layer,Mesh mesh,params Material[] mats){
       var go=new GameObject(n){layer=layer};go.transform.SetParent(parent,true);go.transform.position=Vector3.zero;go.transform.rotation=Quaternion.identity;
       go.AddComponent<MeshFilter>().sharedMesh=mesh;
       var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    static void Studio(List<string> proof){
       var s=EditorSceneManager.OpenScene(Opening);var p=All<ModelCityP0>(s).Single();var eyes=All<Camera>(s).Count();
       var sit=All<ModelCityOpeningWorkbenchSiting>(s).Single();
       var render=All<MeshRenderer>(s);MeshRenderer One(string id)=>render.Single(r=>r.name==id);
       var miniature=One("The actual model roof at matching scale");
       var oldShoulders=render.Where(r=>r.name=="Small shoulder sample in dark painted card"&&r.transform.parent==miniature.transform.parent).ToArray();
       var square=One("P3H actual hand-size folding square");var table=One("The actual reachable edge of the solid working table");
       var physicalMark=One("A witness red gate on the same sample");
       var realFrame=One("L0 G01 boxed plywood reveal 1");
       var gate=One("P4E entry fixed bearing to the original wood");
       Physics.SyncTransforms();
       var cols=All<Collider>(s).Select(C).ToArray();var ls=All<Light>(s).Select(L).ToArray();var fixedRender=render.Where(r=>r!=miniature&&!oldShoulders.Contains(r)).ToArray();
       var stamp=fixedRender.Select(R).ToArray();
       Need(oldShoulders.Length==2&&miniature.enabled&&oldShoulders.All(r=>r.enabled)&&miniature.transform.parent.IsChildOf(sit.witnessRoots[0])&&p.firstGateRegister&&realFrame.enabled,
          "retained real original small standing shell, actual latch and untouched slanted P4N workbench");
       // Work in original sample coordinates and carry the finish with the actual
       // P4N moving assembly. Three old decorative pieces alone are switched off.
       var authored=new GameObject("P4P / old scale paper roof now sliced before it is finished").AddComponent<ModelCityOpeningUnfinishedMiniature>();
       authored.transform.SetParent(p.studio,true);authored.oldRoof=miniature;authored.oldShoulders=oldShoulders;
       var mat=miniature.sharedMaterial;
       var neutral=Surface("ModelCityP0","warm section of the partly cut model","bdac87",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset"));
       var dust=Surface("ModelCityP0","dark soft graphite mortar where the actual section was cut","666253");
       var wood=Surface("ModelCityP0","old layered ply shows in both actual scales","97765a",neutral.mainTexture as Texture2D);
       var ink=Surface("ModelCityP0","unpainted grey inside of old cut paper roof","77817b");
       var st=new Stock(4);
       const float X=-37.514f,Z=-2.083f,y=.844f; // original 1:50 outer roof is .1344 x .1158 m.
       Vector3 P(float x,float h,float z)=>V(X+x,y+h,Z+z);
       // Real opposed pieces form a working sample: one sheltered half of roof,
       // the other is unlaid and rests horizontally beside its exposed cross-section.
       st.B(P(-.066f,-.004f,-.056f),P(.065f,.0017f,.056f),1,21);
       for(int i=0;i<2;i++){
         float z=i==0?-.055f:.048f;
         st.B(P(-.065f,0,z),P(.063f,.035f,z+.0065f),0,21);
         st.B(P(-.065f,.035f,z),P(-.012f,.0515f,z+.0065f),0,21);
         st.B(P(-.012f,.0348f,z),P(.063f,.0386f,z+.0068f),1,21);
       }
       st.B(P(-.0672f,.047f,-.0579f),P(-.0125f,.054f,.0579f),0,21);
       st.B(P(-.0154f,.047f,-.056f),P(-.0123f,.0539f,.056f),1,21);
       st.B(P(-.0165f,.0460f,-.056f),P(-.0149f,.0473f,.056f),2,21);
       // The small aperture occupies 1:50 of the real frame's full opening height.
       foreach(float z in new[]{-.0316f,.0224f}){
         st.B(P(-.0053f,0,z),P(.0010f,.045f,z+.0096f),1,21);
         st.B(P(-.0062f,0,z+.0020f),P(-.0050f,.0448f,z+.0039f),3,21);
       }
       st.B(P(-.0053f,.0448f,-.032f),P(.0010f,.0510f,.0322f),1,21);
       st.B(P(-.0066f,.0466f,-.031f),P(-.0050f,.0500f,.0310f),2,21);
       // Four ribs follow the intact floor plane and physically support the remaining half-roof.
       foreach(float x in new[]{-.049f,-.031f,-.013f}){
         st.B(P(x,.043f,-.051f),P(x+.0045f,.0474f,.053f),3,21);
       }
       foreach(float x in new[]{.011f,.033f,.054f}){
         st.B(P(x,.0009f,-.045f),P(x+.0029f,.0025f,.041f),2,21);
       }
       // A removed thin roof piece is laid partly over the miniature's tray at the rear side,
       // not across the old folding square, and follows the same .116 m panel depth.
       st.B(P(.006f,.002f,.012f),P(.049f,.0050f,.113f),3,21);
       st.B(P(.007f,.0011f,.105f),P(.048f,.0032f,.113f),1,21);
       // The actual scale source stays in place inside its shallow work cradle.
       // Nothing reads as a standing sign; the three-sided real assembly is open
       // toward the ordinary first-near eye and carries loose unfinished layers.
       st.B(P(-.107f,-.0012f,-.070f),P(-.070f,.0055f,.113f),2,19);
       st.B(P(-.075f,-.0012f,.093f),P(.111f,.0045f,.113f),1,19);
       st.B(P(-.103f,.0047f,-.067f),P(-.095f,.0256f,.108f),3,19);
       st.B(P(-.093f,.0220f,-.063f),P(-.081f,.0263f,.077f),1,19);
       foreach(float x in new[]{-.092f,-.066f,-.038f,.017f,.057f}){
         st.B(P(x,.0045f,.0987f),P(x+.0036f,.0174f,.1092f),0,19);
       }
       st.B(P(.087f,.0002f,.074f),P(.109f,.0133f,.107f),3,19);
       authored.openedShell=Put(authored.transform,"Original 1:50 sample now visibly cut open under one surviving piece of roof",8,
          st.Save("ModelCityP0","halved actual dark sample with one raw exposed section"),mat,neutral,dust,ink);
       // Attach the canonical resource to the same actual parent using the precise P4N pose.
       var q=Quaternion.Euler(0,sit.angle,0);
       authored.openedShell.transform.SetPositionAndRotation(sit.pivot+q*(-sit.pivot)+sit.offset,q);
       authored.openedShell.transform.SetParent(sit.witnessRoots[0],true);
       var ply=new Stock(3);
       // Carry the evidence along the inner, deep face of the two original
       // jambs, rather than drawing a competing horizontal line across the entrance.
       // The real fork is at the right middle: leave an unmodified band around it.
       foreach(var part in new[]{
          (-41.562f,-41.558f,1.492f,2.130f),
          (-40.143f,-40.139f,.969f,1.271f),
          (-40.143f,-40.139f,1.837f,2.152f),
       }){
          var (x0,x1,y0,y1)=part;
          Vector3 E(float y,float u,float edge=0){
             float lo=-2.746f+.039f*Mathf.Pow(Mathf.Abs(Mathf.InverseLerp(y0,y1,y)*2-1),1.8f);
             return V(x0+edge,y,Mathf.Lerp(lo,-2.656f,u));
          }
          for(int z=0;z<7;z++)for(int j=0;j<17;j++){
             float a=z/7f,A=(z+1)/7f,Y=Mathf.Lerp(y0,y1,j/17f),J=Mathf.Lerp(y0,y1,(j+1)/17f);
             ply.Q(E(Y,a),E(Y,A),E(J,A),E(J,a),Vector3.left,z==1||z==4?1:z<3?2:0,6);
             float d=x1-x0;ply.Q(E(Y,a,d),E(Y,A,d),E(J,A,d),E(J,a,d),Vector3.right,z==1||z==4?1:z<3?2:0,6);
          }
       }
       authored.actualDoorPly=Put(authored.transform,"Same thin ply cut on the real original red jamb faces",8,
          ply.Save("ModelCityP0","exposed lamination on the original real threshold only"),neutral,dust,wood);
       authored.Select(true);Physics.SyncTransforms();
       Need(cols.Length==547&&cols.SequenceEqual(All<Collider>(s).Select(C))&&ls.SequenceEqual(All<Light>(s).Select(L))&&
         stamp.SequenceEqual(fixedRender.Select(R))&&All<Camera>(s).Length==eyes&&square.enabled&&table.enabled&&gate.enabled&&physicalMark.enabled&&
         !authored.GetComponentInChildren<Collider>()&&authored.openedShell.bounds.max.y<.940f&&authored.actualDoorPly.bounds.max.z< -2.64f&&authored.actualDoorPly.bounds.min.z> -2.84f,
          "only existing real model decoration and plywood reveal; original 50x scale, camera, actual register and gameplay seals unchanged");
       Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"opening only");
       proof.Add($"{cols.Length} exact P4O studio collider records; {ls.Length} lights; {fixedRender.Length} other renderer stamps exact. Physical old 1:50 sample roof within .1344 x .1158m; raw cut at same old model and real jamb; all old puzzles and actual original latch retained.");
    }
    static void Court(List<string> proof){
       var s=EditorSceneManager.OpenScene(Linked);var p=All<ModelCityQ056>(s).Single();
       var render=All<MeshRenderer>(s);
       var paper=render.Single(r=>r.name=="Well base visible below both ends, never a walking shadow");
       var lamp=All<Light>(s).Single(l=>l.name=="Local optical spill on tracing paper, not a gameplay source");
       var nearDeck=render.Single(r=>r.name=="SM_MC_L1_Q06_WPlatform");var farDeck=render.Single(r=>r.name=="SM_MC_L1_Q06_NPlatform");
       Physics.SyncTransforms();var cs=All<Collider>(s).Select(C).ToArray();var ls=All<Light>(s).Select(L).ToArray();var rs=render.Select(R).ToArray();
       Need(farDeck.GetComponent<Collider>()&&nearDeck.GetComponent<Collider>()&&p.sun.bridgeCollision.Length==1&&paper.GetComponent<Collider>()&&lamp.type==LightType.Spot,
          "pick real original single optics, far/near ledges, and paper floor");
       var root=new GameObject("P4P / full tracing sheet curls up against both real receiver cuts");
       root.transform.SetParent(p.transform,true);
       var prog=root.AddComponent<ModelCityReceiverTracingFold>();prog.originalLamp=lamp;
       var wide=new Stock(2);var ink=new Stock(1);var side=new Stock(1);
       const float x0=106.63f,x1=112.68f,z0=51.843f,z1=59.961f,floor=.909f,rise=2.54f;
       float Rise(float y){
          if(y<.18f)return Mathf.Pow(Mathf.Clamp01(1-y/.18f),1.85f)*rise;
          if(y>.82f)return Mathf.Pow(Mathf.Clamp01((y-.82f)/.18f),1.85f)*rise*.87f;
          return 0;
       }
       Vector3 P(float x,float t,float lift=0f){
          float z=Mathf.Lerp(z0,z1,t);
          float span=Mathf.Lerp(x0,x1,x);
          float peak=Rio(x,t);
          return V(span,floor+Rise(t)*peak+lift,z);
       }
       float Rio(float x,float h){
          // The ends turn up at the real sides, not beneath the original dark
          // footprints. Centre stays flat across the active projection.
          float wing=Mathf.Max(1-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.115f,.242f,x)),
                                  Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.685f,.825f,x)));
          return wing*(.94f+.042f*Mathf.Sin(9*x+h*8));
       }
       for(int j=0;j<80;j++)for(int i=0;i<40;i++){
          if(j>=14&&j<65)continue; // original lower well is the same continuous central surface, not replaced.
          float a=i/40f,A=(i+1)/40f,t=j/80f,T=(j+1)/80f;
          wide.Q(P(a,t),P(A,t),P(A,T),P(a,T),Vector3.up,i<1||i==39?1:0,.22f);
          wide.Q(P(a,t,-.008f),P(A,t,-.008f),P(A,T,-.008f),P(a,T,-.008f),Vector3.down,1,.22f);
       }
       // A actual, low turned corner runs into the original opal's low-angle spot
       // (outside the functional footprint). Not another source or a screen.
       Vector3 Catch(float u,float t,float offset=0){
           return V(Mathf.Lerp(111.49f,110.89f,t)+.022f*Mathf.Sin(u*7.5f)*t,
                    floor+2.34f*Mathf.Pow(t,1.61f)*(.82f+.15f*Mathf.Sin(u*Mathf.PI))+offset,
                    Mathf.Lerp(54.80f,56.11f,u)+.063f*Mathf.Sin(t*2.45f)*Mathf.Sin(u*4.1f));
       }
       for(int j=0;j<26;j++)for(int i=0;i<23;i++){
          float u=i/23f,U=(i+1)/23f,t=j/26f,T=(j+1)/26f;
          if(j>=24&&i<2)continue;  // the actual sheared corner is missing.
          wide.Q(Catch(u,t),Catch(U,t),Catch(U,T),Catch(u,T),Vector3.up,0,.38f);
          wide.Q(Catch(u,t,-.009f),Catch(U,t,-.009f),Catch(U,T,-.009f),Catch(u,T,-.009f),Vector3.down,1,.38f);
       }
       for(int j=0;j<23;j++){
          float u=j/23f,U=(j+1)/23f;
          side.Q(Catch(u,.992f,.0008f),Catch(U,.992f,.0008f),Catch(U,1,.0013f),Catch(u,1,.0013f),Vector3.up,0,.35f);
       }
       // Fibres on each side echo the same paper crease; never extend into the separating shadows.
       for(int j=0;j<80;j++){
          float t=j/80f,T=(j+1)/80f;
          foreach(int k in new[]{0,1}){
            float u=k==0?.010f:.990f,du=k==0?.010f:-.010f;
            side.Q(P(u,t,.003f),P(u+du,t,.003f),P(u+du,T,.003f),P(u,T,.003f),Vector3.up);
          }
       }
       // Subtle continuation of the physical old drafting grid onto both turned sections.
       foreach(float z in new[]{.041f,.092f,.946f,.983f})for(int i=0;i<36;i++){
          float x=i/36f,u=(i+1)/36f;
          ink.Q(P(x,z,.004f),P(u,z,.004f),P(u,z+.0017f,.004f),P(x,z+.0017f,.004f),Vector3.up);
       }
       foreach(float x in new[]{.122f,.187f,.673f,.859f})for(int j=0;j<80;j++){
          float a=j/80f,t=(j+1)/80f;if(j>=12&&j<69)continue;
          ink.Q(P(x,a,.004f),P(x+.0020f,a,.004f),P(x+.0020f,t,.004f),P(x,t,.004f),Vector3.up);
       }
       var subtle=Surface("ModelCityQ056","soft old graphite carried to the actual swept paper ends","8b8776");
       var lower=Surface("ModelCityQ056","warm fibre under the same tracing paper from below","a29a83");
       prog.continuousSheet=Put(root.transform,"Original tracing plane physically turns into two upright cuts under the old banks",0,
          wide.Save("ModelCityQ056","continuous cut paper returns actually bent against both bank elevations"),paper.sharedMaterial,lower);
       prog.turnedSide=Put(root.transform,"Same continuous raw paper edge meets the existing valley base and both folds",0,side.Save("ModelCityQ056","raw exposed right and left edges on the same tracing sheet"),lower);
       prog.scores=Put(root.transform,"Old alignment pencil lines continue where the real paper curls",0,ink.Save("ModelCityQ056","tiny old ruling on the bent paper only"),subtle);
       prog.Select(true);Physics.SyncTransforms();
       Need(cs.Length==429&&cs.SequenceEqual(All<Collider>(s).Select(C))&&ls.SequenceEqual(All<Light>(s).Select(L))&&rs.SequenceEqual(render.Select(R))&&
            !root.GetComponentInChildren<Collider>()&&prog.continuousSheet.bounds.max.y<3.6f&&prog.continuousSheet.bounds.min.x>106.4f,
          "the new creases sit solely below the actual bridge with all collisions, lamps, mirrors, real plates and original materials sealed");
       Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"linked candidate only");
       proof.Add($"{cs.Length} exact P4O linked collider records; {ls.Length} exact lights; {rs.Length} original renderer stamps. Both true underlying paper-end sections only, no change to Q06 bridge, paper shadow materials, physical source, North Gallery optics or finale.");
    }
    public static void Prepare(){
       var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{var list=new List<string>();Studio(list);Court(list);PlayerSettings.bundleVersion="0.92.0";AssetDatabase.SaveAssets();File.WriteAllLines(Path.Combine(qa,"p4p-seal.txt"),list);EditorApplication.Exit(0);}
       catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4p-error.txt"),e.ToString());EditorApplication.Exit(91);}
    }
}
