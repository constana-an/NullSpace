using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCitySameDesk {
    const string Dir="Assets/ModelCityBeyond/P3T ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string n){if(!b)throw new InvalidOperationException(n);}
    static Material New(string n,string h,Texture2D grain,float em=.105f){
        ColorUtility.TryParseHtmlString("#"+h,out var c);
        var m=new Material(Shader.Find("Standard")){color=c,name=n,mainTexture=grain};
        m.SetFloat("_Glossiness",.115f);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*em);
        AssetDatabase.CreateAsset(m,Dir+n+".mat");return m;
    }
    static Transform G(string n,Transform parent,int layer,bool alignWorld=true){
        var t=new GameObject(n).transform;
        if(parent)t.SetParent(parent,alignWorld);t.gameObject.layer=layer;return t;
    }
    static MeshRenderer Put(string n,Transform parent,Mesh mesh,Material[] mat,int layer,bool local=false,bool shadow=true){
        var t=G(n,parent,layer,!local);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mat;
        r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;return r;
    }
    sealed class Cuts {
        readonly List<Vector3> points=new(); readonly List<Vector2> uv=new();
        readonly List<int>[] groups=Enumerable.Range(0,7).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat,Vector3 hint,bool back=false){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),hint)<0){var h=b;b=d;d=h;}
            int k=points.Count;points.AddRange(new[]{a,b,c,d});
            var u=Mathf.Abs(hint.x)>.83f?Vector3.forward:Vector3.right;
            var v=Mathf.Abs(hint.y)>.83f?Vector3.forward:Vector3.up;
            uv.AddRange(new[]{a,b,c,d}.Select(p=>new Vector2(Vector3.Dot(p,u),Vector3.Dot(p,v))*.82f));
            groups[mat].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            if(back)Q(a,d,c,b,mat,-hint);
        }
        public void B(float x,float y,float z,float X,float Y,float Z,int face,int cap=-1,int end=-1) {
            Need(X>x&&Y>y&&Z>z,"invalid cut dimensions");
            if(cap<0)cap=face;if(end<0)end=face;
            var a=V(x,y,z);var b=V(X,y,z);var c=V(X,y,Z);var d=V(x,y,Z);var A=V(x,Y,z);var B=V(X,Y,z);var C=V(X,Y,Z);var D=V(x,Y,Z);
            Q(a,b,B,A,face,Vector3.back);Q(b,c,C,B,end,Vector3.right);Q(c,d,D,C,face,Vector3.forward);
            Q(d,a,A,D,end,Vector3.left);Q(A,B,C,D,cap,Vector3.up);Q(a,d,c,b,face,Vector3.down);
        }
        public Mesh Save(string name){
           var g=new Mesh{name=name};if(points.Count>65534)g.indexFormat=IndexFormat.UInt32;
           g.SetVertices(points);g.SetUVs(0,uv);g.subMeshCount=groups.Length;
           for(int k=0;k<groups.Length;k++)g.SetTriangles(groups[k],k);
           g.RecalculateNormals();g.RecalculateBounds();AssetDatabase.CreateAsset(g,Dir+name+".asset");return g;
        }
    }
    static Mesh CopperTab(){
        var g=new Cuts();
        // The die's double cut, ripped corner, and two fixing holes form one identifiable join.
        Vector3[] x={V(-.185f,.014f,-.012f),V(.187f,.014f,-.012f),V(.188f,.355f,-.012f),V(.065f,.475f,-.012f),V(-.185f,.475f,-.012f)};
        Vector3[] y=x.Select(i=>i+Vector3.forward*.020f).ToArray();
        g.Q(x[0],x[1],x[2],V(x[0].x,x[2].y,x[0].z),5,Vector3.back,true);
        g.Q(V(x[0].x,x[2].y,x[0].z),x[2],x[3],x[4],0,Vector3.back,true);
        for(int j=0;j<x.Length;j++){
            int k=(j+1)%x.Length;
            g.Q(x[j],x[k],y[k],y[j],j==2?4:6,Vector3.forward,true);
        }
        g.B(-.185f,.117f,-.016f,.187f,.142f,-.0124f,4,6);
        g.B(-.185f,.186f,-.017f,.187f,.202f,-.0124f,6,4);
        foreach(float y0 in new[]{.112f,.336f}){
           float cx=-.076f;
           for(int i=0;i<32;i++){
              float a=i*Mathf.PI/16f,b=(i+1)*Mathf.PI/16f;
              Vector3 O(float r,float u,float q)=>V(cx+r*Mathf.Cos(u),y0+r*Mathf.Sin(u),q);
              g.Q(O(.036f,a,-.0174f),O(.036f,b,-.0174f),O(.022f,b,-.0223f),O(.022f,a,-.0223f),4,Vector3.back,true);
              g.Q(O(.022f,a,-.0224f),O(.022f,b,-.0224f),V(cx,y0,-.0224f),V(cx,y0,-.0224f),2,Vector3.back,true);
           }
        }
        return g.Save("one asymmetric folded splice cut fits along three original thresholds");
    }
    static Mesh R09Joinery(Bounds b){
        var g=new Cuts();
        // The original room wall remains the actual backing. Shallow row of real cavities and exposed plies;
        // all additions hug the folded skin, not the walking lane or the low north window.
        float z=b.max.z;
        g.B(151.96f,6.371f,z-.005f,159.91f,6.543f,z+.17f,3,4,2);
        g.B(152.10f,8.471f,z-.009f,159.91f,8.634f,z+.179f,2,4,1);
        g.B(152.07f,6.536f,z+.024f,159.91f,6.594f,z+.245f,4,1,3);
        float[] lo={152.17f,154.98f,157.15f},hi={154.84f,157.02f,159.64f};
        for(int i=0;i<3;i++){
            float x=lo[i],X=hi[i],a=i==1?7.003f:6.92f,f=i==1?8.174f:8.287f;
            g.B(x,6.597f,z-.003f,X,a,z+.117f,1,4,1);
            g.B(x,f,z-.003f,X,8.474f,z+.105f,1,4,1);
            g.B(x-.048f,a-.02f,z-.005f,x+.082f,f+.03f,z+.14f,3,4,1);
            g.B(X-.112f,a-.02f,z-.006f,X+.03f,f+.038f,z+.149f,3,4,1);
            g.B(x+.074f,a+.017f,z-.002f,X-.105f,f-.061f,z+.016f,2,3,1);
            g.B(x-.032f,a-.037f,z+.019f,X+.026f,a+.038f,z+.190f,4,0,3);
            g.B(x+.133f,a+.392f,z+.019f,X-.127f,a+.443f,z+.190f,3,4,4);
            for(int j=0;j<4;j++){
               float low=a+.041f+.061f*j;
               g.B(x+.249f+j*.019f,low,z+.037f,X-.74f-j*.077f,low+.058f,z+.143f,i==1?0:1,0,4);
            }
            g.B(x-.004f,f-.019f,z+.021f,X+.009f,f+.117f,z+.138f,3,4,1);
            for(int t=0;t<3;t++){float u=x+.22f+t*.142f;g.B(u,f+.013f,z+.1382f,u+.093f,f+.081f,z+.147f,t==2?5:4,1);}
        }
        return g.Save("small folded service pockets seated against the original R09 wall");
    }
    static Mesh Installed(int i){
        var g=new Cuts();
        if(i==0){
           for(int k=0;k<10;k++){
              float y=6.35f+.18f*(k+1),x=175.795f+.45f*k;
              g.B(x-.002f,y-.104f,62.502f,x+.007f,y-.026f,62.621f,5,4,4);
              g.B(x-.016f,y-.11f,62.496f,x+.012f,y-.101f,62.625f,4,6,6);
           }
        }else if(i==1){
           foreach(float z in new[]{60.529f,62.512f}){
              for(int k=0;k<23;k++){
                 float x=182.193f+k*.226f,alpha=k%5==2?.111f:.182f;
                 g.Q(V(x,8.154f,z),V(x+alpha,8.154f,z),V(x+alpha+.019f,8.154f,z+.065f),V(x+.018f,8.154f,z+.065f),k%5==2?4:5,Vector3.up);
              }
           }
        }else{
           // Folded top of the frame lands on the existing jamb, clear of the real 2m entry.
           g.B(192.111f,10.545f,60.474f,192.178f,10.692f,62.582f,5,4,4);
           g.B(192.108f,10.547f,61.819f,192.113f,10.699f,62.31f,4,6,4);
           g.Q(V(192.103f,10.549f,61.815f),V(192.102f,10.700f,62.186f),V(192.102f,10.700f,62.305f),V(192.103f,10.547f,62.304f),6,Vector3.left);
           foreach(float z in new[]{60.53f,62.54f})
             g.B(192.123f,8.25f,z-.119f,192.183f,9.71f,z+.034f,2,4,1);
        }
        return g.Save("registration edge on the actual "+new[]{"stair","bridge","frame"}[i]+" only when fitted");
    }
    static Mesh ExpoReturn(){
        var g=new Cuts();
        // Angle under the then-closed final door, using the same folded offcut silhouette as R09.
        g.B(193.16f,8.176f,59.983f,196.08f,8.311f,60.108f,3,4,1);
        g.B(193.16f,8.176f,63.006f,196.08f,8.311f,63.194f,3,4,1);
        foreach(float z in new[]{60.019f,63.035f}){
            g.B(194.48f,8.304f,z-.052f,194.59f,10.387f,z+.065f,2,4,3);
            g.B(195.88f,8.302f,z-.059f,196.06f,10.387f,z+.070f,2,4,3);
            g.B(194.543f,9.883f,z-.056f,195.96f,10.038f,z+.071f,3,4,4);
            g.B(194.44f,9.204f,z-.062f,194.582f,9.349f,z+.08f,5,4,4);
        }
        g.B(194.42f,10.387f,59.97f,196.05f,10.557f,63.146f,3,4,4);
        for(int i=0;i<15;i++){
            float y=8.208f+.146f*i;
            g.B(196.100f,y,60.715f,196.105f,y+.027f,62.385f,i%4==1?4:6,1,3);
        }
        return g.Save("working receiving lintel surrounds the original last transition");
    }
    static string Seal(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
    static string Lamp(Light c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.cullingMask}|{c.shadows}|{c.range:F5}|{c.intensity:F5}|{c.color}|{c.transform.position:F6}|{c.transform.rotation:F6}");
    public static void Prepare(){
        string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
        try {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            T[] All<T>() where T:Component=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
            var linked=All<ModelCityQ056>();Need(linked.Length==1,"linked ModelCity component count "+linked.Length);
            var l=linked[0];var world=All<MeshRenderer>();MeshRenderer R(string n) {
                var matches=world.Where(r=>r.name==n).ToArray();Need(matches.Length==1,"specific checked renderer "+n+" count "+matches.Length);return matches[0];
            }
            Physics.SyncTransforms();var old=All<Collider>().Select(Seal).ToArray();var lamps=All<Light>().Select(Lamp).ToArray();
            var fibre=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityP0/Hero/P3R laid cotton and wood pulp.asset");
            Need(fibre&&l.beyond.exactStudio&&l.exhibit.assembly.Length==3,"requires real first day and already playable latest chapter");
            var mats=new[]{New("old warm flax fibres","ddc9a6",fibre),New("folded pale lime board","ae9e87",fibre),
                 New("deep worn steel backing","465455",fibre),New("smoked wood returns","79654c",fibre),
                 New("warm inner ply revealed by the cut","d0ad76",fibre),New("known rust red skin","a15e4a",fibre,.156f),
                 New("dull brass where the hinge rubs","a68762",fibre)};
            var stage=G("P3T / piece becomes opening becomes the same room",null,0);
            var paper=R("L2 matching left side");Need(paper.enabled&&paper.GetComponent<BoxCollider>()&&paper.bounds.max.z<58.02f,"retain exact R09 original solid paper wall");
            Put("P3T physical tool pockets in the old R09 wall",stage,R09Joinery(paper.bounds),mats,0);
            var asset=CopperTab();
            var big=Put("P3T the room size version of the actual carried corner",stage,asset,mats,0,false,false);
            big.transform.SetPositionAndRotation(V(159.864f,7.414f,60.288f),Quaternion.Euler(0,90,0));
            big.transform.localScale=Vector3.one*1.64f;
            var little=Put("P3T same corner is attached to the one moving shell",l.cargo.shell,asset,mats,l.cargo.shell.gameObject.layer,true,false);
            // Current sleeve rendered forward of the obsolete bearer face. Mount on the actual front
            // lintel, next to its earlier exposed copper tag, where the original source eye sees it.
            little.transform.localPosition=V(.239f,.326f,-.477f);
            little.transform.localRotation=Quaternion.identity;
            little.transform.localScale=Vector3.one*(1.64f/(50f*ModelCityCargo.Full));
            Need(R("Turned index card with real diagonal cut and pressed finger eye")&&R("Actual folded jaw on the traveling model"),"the actual R09 mating surfaces remain in place");
            for(int i=0;i<3;i++){
               Put("P3T the missing surface carries its own "+new[]{"stair","bridge","frame"}[i]+" registration",l.exhibit.assembly[i],Installed(i),mats,0);
            }
            var frame=Put("P3T the last installed opening has the same folded corner",l.exhibit.assembly[2],asset,mats,0,false,false);
            frame.transform.SetPositionAndRotation(V(192.148f,10.135f,62.535f),Quaternion.Euler(0,90,0));
            frame.transform.localScale=Vector3.one*1.055f;
            var pocket=Put("P3T matching little corner on the existing frame template",l.exhibit.item[2],asset,mats,0,true,false);
            pocket.transform.localPosition=V(.22f,.108f,-.078f);pocket.transform.localScale=Vector3.one*.32f;
            Put("P3T actual fitted frame leads through one scale splice",stage,ExpoReturn(),mats,0);
            var fin=l.beyond.exactStudio;
            // Borrow today's actual edited opening table, not an old copy or an approximation. Position every
            // renderer under the original counterpart at exactly the opening scale and verify the supporting desk itself.
            var source=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity",OpenSceneMode.Additive);
            var p=source.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
            var rs=p.studio.GetComponentsInChildren<MeshRenderer>(true);
            var witness=rs.Single(v=>v.name=="SM_MC_L0_ToolSideShelf_Main");
            var real=fin.GetComponentsInChildren<MeshRenderer>(true).Single(v=>v.name==witness.name);
            Vector3 offset=real.bounds.center-witness.bounds.center;
            Need(real.GetComponent<MeshFilter>().sharedMesh==witness.GetComponent<MeshFilter>().sharedMesh&&
                Vector3.Distance(real.bounds.size,witness.bounds.size)<.00006f,"same supporting desk geometry is required");
            SceneManager.SetActiveScene(s);
            var group=G("P3T / the first worktable was still in this box",fin,ModelCityBeyond.ArtLayer);
            var names=new[]{"P3R one foundation drawing across the actual three work stations","P3R solid gauge blocks resting on the felt under the torn miniature",
                "P3R torn desk original west","P3R torn desk original east","P3R filed strip of the same repaired edge"};
            foreach(string n in names){
                var oldR=rs.Single(r=>r.name==n);Need(!oldR.GetComponent<Collider>(),"new contents retain every original collision");
                var cur=Put("P3T return / "+n,group,oldR.GetComponent<MeshFilter>().sharedMesh,oldR.sharedMaterials,ModelCityBeyond.ArtLayer,false,false);
                cur.transform.SetPositionAndRotation(oldR.transform.position+offset,oldR.transform.rotation);
                cur.transform.localScale=oldR.transform.lossyScale;
                Need(Vector3.Distance(cur.bounds.center,oldR.bounds.center+offset)<.00008f&&
                     Vector3.Distance(cur.bounds.size,oldR.bounds.size)<.00009f&&cur.sharedMaterial==oldR.sharedMaterial,"returned desk exact art validation for "+n);
            }
            // Physically dressed lining on the moving leaf, not a duplicate of the original red exit.
            var door=l.beyond.doorPivot;
            var trim=Put("P3T the same folded offcut rides the actual old red leaf",door,asset,mats,ModelCityBeyond.ArtLayer,true,false);
            var rendered=door.GetComponentsInChildren<MeshRenderer>(true).Where(a=>a.name=="Moving door leaf, not a camera effect");
            var localLeaf=rendered.Single().transform.localPosition;
            trim.transform.localPosition=localLeaf+V(.412f,.575f,.083f);trim.transform.localRotation=Quaternion.Euler(0,180,0);
            trim.transform.localScale=Vector3.one*.78f;
            EditorSceneManager.CloseScene(source,true);SceneManager.SetActiveScene(s);
            Physics.SyncTransforms();
            Need(old.Length==429&&old.SequenceEqual(All<Collider>().Select(Seal))&&lamps.SequenceEqual(All<Light>().Select(Lamp)),
                "original scene support, switches, and daylight sources must remain intact");
            EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save the actual updated linked chapter");
            PlayerSettings.bundleVersion="0.70.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(q,"p3t-seal.txt"),FormattableString.Invariant(
                $"429 original collider signatures and {lamps.Length} old lights identical. Returning workshop uses five exact upright Day 1 mesh/material assignments under original unchanged worktable at 1:1 with established offset {offset:F5}. No movement logic, camera, placement, audio assets, older neighboring room or outside scenery changed.\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3t-prepare-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(97);}
    }
}
