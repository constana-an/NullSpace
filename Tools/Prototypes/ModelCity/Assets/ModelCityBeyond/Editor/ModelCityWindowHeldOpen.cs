using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// One real three-dimensional sightline at the ordinary entry, repeated at 50:1
// and at the original workshop coordinates in the final cutaway.
public static class ModelCityWindowHeldOpen
{
    const string Prefix="Assets/ModelCityBeyond/P4C ";
    const string P="Assets/ModelCityP0/ModelCity_P0.unity";
    const string L="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).ToArray();
    static string Col(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.localToWorldMatrix}");
    static string Lum(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.intensity}|{l.range}|{l.spotAngle}|{l.color}|{l.cullingMask}|{l.shadows}|{l.transform.localToWorldMatrix}");
    static Material Finish(string n,string rgb,bool unlit=false,float reflected=0)
    {
        var p=Prefix+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
        if(!m){m=new Material(Shader.Find(unlit?"Unlit/Color":"Standard")){name=n};AssetDatabase.CreateAsset(m,p);}
        Need(ColorUtility.TryParseHtmlString("#"+rgb,out var c),n);m.color=c;
        if(!unlit){m.SetFloat("_Glossiness",.105f);if(reflected>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",m.color*reflected);}}
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Form
    {
        readonly List<Vector3> p=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
        public Form(int capacity){ix=Enumerable.Range(0,capacity).Select(_=>new List<int>()).ToArray();}
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m)
        {
            int i=p.Count;
            foreach(var w in new[]{a,b,c,d}){
                p.Add(w);uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(w.x,w.z):Mathf.Abs(n.z)>.55f?new Vector2(w.x,w.y):new Vector2(w.z,w.y))*.76f);
            }
            ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 n,int m)
        {
            int i=p.Count;foreach(var w in new[]{a,b,c}){p.Add(w);uv.Add(new Vector2(w.x,w.z)*.76f);}
            ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{i,i+1,i+2}:new[]{i,i+2,i+1});
        }
        public void Box(Vector3 a,Vector3 d,int m,int edge=-1)
        {
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"closed positive solid");if(edge<0)edge=m;
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,Vector3.back,m);Q(A,B,d,E,Vector3.forward,m);
            Q(a,A,E,e,Vector3.left,edge);Q(b,B,d,c,Vector3.right,edge);
            Q(e,c,d,E,Vector3.up,m);Q(a,b,B,A,Vector3.down,edge);
        }
        public void Beam(Vector3 a,Vector3 b,float width,int m)
        {
            var d=(b-a).normalized;
            var x=Vector3.Cross(d,Mathf.Abs(d.z)>.919f?Vector3.right:Vector3.forward).normalized*width*.5f;
            var y=Vector3.Cross(d,x).normalized*width*.5f;
            Q(a-x-y,b-x-y,b+x-y,a+x-y,-y,m);Q(a-x+y,b-x+y,b+x+y,a+x+y,y,m);
            Q(a-x-y,b-x-y,b-x+y,a-x+y,-x,m);Q(a+x-y,b+x-y,b+x+y,a+x+y,x,m);
            Q(a-x-y,a+x-y,a+x+y,a-x+y,-d,m);Q(b-x-y,b+x-y,b+x+y,b-x+y,d,m);
        }
        public Mesh Save(string n)
        {
            var m=new Mesh{name=n};if(p.Count>=65535)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(p);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
            for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            string path=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Transform Group(string name,Transform parent,int layer,Vector3 at)
    {
        var g=new GameObject(name){layer=layer}.transform;g.SetParent(parent,true);g.position=at;return g;
    }
    static MeshRenderer Put(Transform parent,string name,Mesh mesh,Material[] paints,Vector3 pos,Quaternion yaw,float scale=1,bool shadow=false)
    {
        var g=Group(name,parent,parent.gameObject.layer,pos);g.rotation=yaw;g.localScale=Vector3.one*scale;
        g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterials=paints;r.shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;
        r.receiveShadows=true;return r;
    }
    static Mesh Vent()
    {
        var g=new Form(5);const float w=.414f,lo=-.247f,hi=.247f;
        var hinge=V(-.207f,0,.003f);
        var axis=Quaternion.Euler(0,-27.0f,0);
        Vector3 Pn(float x,float y,float z=0)=>hinge+axis*V(x,y,z);
        for(int i=0;i<2;i++){
            var y=i==0?lo:hi;
            g.Beam(Pn(.014f,y),Pn(w-.014f,y),.032f,0);
            g.Beam(V(-.225f,y-.008f,-.004f),V(-.185f,y-.008f,-.004f),.022f,3);
        }
        g.Beam(Pn(.014f,lo),Pn(.014f,hi),.029f,1);
        g.Beam(Pn(w-.014f,lo),Pn(w-.014f,hi),.029f,1);
        g.Beam(Pn(.022f,-.066f),Pn(w-.022f,-.066f),.016f,0);
        // Fine diagonal old reddish retaining strap and a very short handle form the shared outline.
        g.Beam(Pn(.039f,-.197f,-.012f),Pn(.348f,.149f,-.012f),.038f,2);
        g.Beam(Pn(.235f,-.166f),Pn(.320f,-.166f),.011f,3);
        g.Beam(Pn(.057f,lo+.014f,.011f),Pn(.387f,lo+.014f,.011f),.011f,4);
        // The movable casement's opening is actually empty and is not a translucent plane or reflected copy.
        return g.Save("the same unlatched 414mm repair vent");
    }
    static Mesh L0Sash()
    {
        var g=new Form(5);
        var pivot=V(-.791f,-.015f,0);var rot=Quaternion.Euler(0,-16f,0);
        Vector3 Pn(float x,float y,float z=0)=>pivot+rot*V(x,y,z);
        foreach(float y in new[]{-.752f,.752f})g.Beam(Pn(0,y),Pn(1.582f,y),.055f,0);
        foreach(float x in new[]{0f,1.582f})g.Beam(Pn(x,-.752f),Pn(x,.752f),.056f,1);
        g.Beam(Pn(.017f,-.288f),Pn(1.565f,-.288f),.042f,0);
        for(int i=0;i<2;i++){
            float y=i==0?-.50f:.49f;
            g.Box(V(-.98f,y-.037f,-.119f),V(-.769f,y+.033f,.005f),3,1);
        }
        g.Beam(V(-.771f,-.379f,-.04f),V(-.405f,-.317f,.184f),.026f,3);
        g.Beam(Pn(1.41f,-.323f,-.012f),Pn(1.49f,-.323f,-.012f),.023f,3);
        g.Beam(V(-.156f,-.750f,.210f),V(-.156f,.722f,.210f),.032f,1);
        foreach(float y in new[]{-.224f,.261f})g.Beam(V(-.169f,y,.202f),V(-.099f,y,.219f),.023f,3);
        return g.Save("a real open L0 casement carrying the daylight repair vent");
    }
    static Mesh Roofscape()
    {
        // Author within the scale of the workshop. Four real roofs stand above the lower court.
        // Returns and roof thickness hold up when the player naturally walks sideways.
        var g=new Form(9);
        g.Box(V(-50.4f,-2.8f,6.31f),V(-20.6f,-2.65f,18.6f),4);
        void House(float x0,float x1,float z0,float z1,float y,float h,int face,int cap,bool chimney)
        {
            g.Box(V(x0,-2.65f,z0),V(x1,y,z1),face,face);
            float mid=(z0+z1)*.5f;float a=x0-.125f,b=x1+.12f;
            var a0=V(a,y+.025f,z0-.21f);var b0=V(b,y+.025f,z0-.21f);
            var a1=V(a,y+h,mid);var b1=V(b,y+h,mid);
            var a2=V(a,y+.01f,z1+.175f);var b2=V(b,y+.01f,z1+.175f);
            g.Q(a0,b0,b1,a1,Vector3.up,cap);g.Q(a1,b1,b2,a2,Vector3.up,cap);
            g.Q(a0,b0,b0-Vector3.up*.122f,a0-Vector3.up*.122f,Vector3.back,2);
            g.Q(a2,b2,b2-Vector3.up*.113f,a2-Vector3.up*.113f,Vector3.forward,2);
            g.Tri(a0,a1,a2,Vector3.left,face);g.Tri(b0,b1,b2,Vector3.right,face);
            g.Beam(a1+Vector3.up*.008f,b1+Vector3.up*.008f,.092f,cap);
            for(int j=0;j<4;j++){
                float x=Mathf.Lerp(x0,x1,(j+.67f)/4.33f);
                g.Box(V(x-.114f,y-.74f,z0-.025f),V(x+.114f,y-.384f,z0+.013f),2,2);
                if(j%2==0)g.Box(V(x-.142f,y-.767f,z0-.039f),V(x+.142f,y-.733f,z0+.027f),6,6);
            }
            if(chimney){float x=Mathf.Lerp(x0,x1,.61f);
              g.Box(V(x-.125f,y+h-.25f,mid-.23f),V(x+.125f,y+h+.28f,mid),face);
              g.Box(V(x-.151f,y+h+.27f,mid-.262f),V(x+.151f,y+h+.34f,mid+.027f),2);
            }
        }
        House(-47.1f,-40.08f,9.48f,12.30f,1.22f,.875f,1,0,true);
        House(-39.18f,-34.20f,10.41f,13.85f,.695f,.825f,3,2,false);
        House(-33.43f,-26.17f,8.78f,11.50f,1.069f,1.154f,1,0,true);
        House(-28.26f,-22.84f,14.27f,18.50f,1.56f,.70f,5,4,false);
        House(-45.27f,-33.50f,15.64f,18.78f,2.35f,.71f,5,6,true);
        // A single offcut left out to dry anchors the silhouette to a human-sized yard.
        // The old lime house genuinely supports the frame; curtain hem bends out into the air.
        g.Beam(V(-38.14f,.56f,10.41f),V(-38.14f,1.54f,10.25f),.081f,2);
        g.Beam(V(-36.24f,.52f,10.41f),V(-36.24f,1.54f,10.25f),.085f,2);
        g.Beam(V(-38.16f,1.48f,10.23f),V(-36.20f,1.48f,10.23f),.061f,2);
        Vector3 Cloth(float u,float v,float gap=0)=>
           V(-37.98f+1.53f*u+.095f*Mathf.Sin(u*4.2f)*v,1.487f-v*(.703f+.091f*Mathf.Sin(u*4.1f)),
            10.203f+gap-.127f*v+.078f*Mathf.Sin(u*14.6f+.40f)*v);
        for(int i=0;i<32;i++)for(int j=0;j<12;j++){
           float a=i/32f,b=(i+1f)/32f,c=j/12f,d=(j+1f)/12f;
           int k=j==11?8:7;
           g.Q(Cloth(a,c),Cloth(b,c),Cloth(b,d),Cloth(a,d),Vector3.back,k);
           g.Q(Cloth(a,c,.016f),Cloth(b,c,.016f),Cloth(b,d,.016f),Cloth(a,d,.016f),Vector3.forward,k);
        }
        foreach(float x in new[]{-37.85f,-36.60f})g.Box(V(x-.043f,1.435f,10.16f),V(x+.043f,1.557f,10.279f),2);
        return g.Save("actual roof volumes replacing the seven paper towers outside the studio");
    }
    static Mesh Sky()
    {
        var g=new Form(1);
        g.Q(V(-66,-3.90f,21.10f),V(-10,-3.90f,21.10f),V(-10,12.45f,21.10f),V(-66,12.45f,21.10f),Vector3.back,0);
        return g.Save("actual distant backdrop beyond the three L0 roof depths");
    }
    static Material AirBlend()
    {
        var texPath=Prefix+"smooth receding pale sky.asset";
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if(!tex){tex=new Texture2D(384,160,TextureFormat.RGB24,true,false);tex.name="air beyond the real workshop courtyard";AssetDatabase.CreateAsset(tex,texPath);}
        tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Trilinear;
        var a=new Color32(191,205,200,255);var b=new Color32(147,176,187,255);
        var c=new Color[tex.width*tex.height];
        for(int y=0;y<tex.height;y++)for(int x=0;x<tex.width;x++){
           float u=x/(float)(tex.width-1),v=y/(float)(tex.height-1);
           float spread=1+.057f*Mathf.Exp(-Mathf.Pow((u-.46f)/.4f,2)-Mathf.Pow((v-.28f)/.44f,2));
           float variation=.983f+.024f*Mathf.PerlinNoise(u*5.1f,v*5.5f);
           c[y*tex.width+x]=Color.Lerp(a,b,Mathf.Pow(v,.73f))*spread*variation;
        }
        tex.SetPixels(c);tex.Apply(true);EditorUtility.SetDirty(tex);
        var matPath=Prefix+"one quiet continuous court air colour.mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if(!m){m=new Material(Shader.Find("Unlit/Texture"));AssetDatabase.CreateAsset(m,matPath);}
        m.mainTexture=tex;
        m.mainTextureScale=new Vector2(1/(56f*.76f),1/(16.35f*.76f));
        m.mainTextureOffset=new Vector2(66/56f,3.9f/16.35f);
        EditorUtility.SetDirty(m);return m;
    }
    static void Strip(Transform p,Vector3 offset,List<string> report)
    {
        var old=p.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled&&(r.name.StartsWith("Back building volumes ",StringComparison.Ordinal)||
           r.name.StartsWith("Studio soft cool daylight edge ",StringComparison.Ordinal)||r.name=="Studio exterior daylight wash")).ToArray();
        Need(old.Length==12&&old.All(x=>!x.GetComponent<Collider>()&&x.bounds.min.z>offset.z+6.1f),"only remove the audited scenery cards around the real window");
        foreach(var it in old)it.enabled=false;
        report.Add(p.name+": 12 original decorative cards retired. Actual floor and old structural glass frame preserved.");
    }
    static void Entry(Scene scene,Transform studio,Transform city,List<string> report,bool returnRoom,Mesh[] mesh,Material[][] paint)
    {
        Vector3 at=returnRoom?V(265f,4.2f,180f):Vector3.zero;
        int layer=returnRoom?ModelCityBeyond.ArtLayer:8;
        var colliding=studio.GetComponentsInChildren<Collider>(true);
        var mullions=colliding.Where(c=>c.name.StartsWith("SM_MC_L0_NorthWindowMullion",StringComparison.Ordinal)).ToArray();
        Need(mullions.Length==9&&mullions.All(c=>c.enabled),"all historic solid mullions still there");
        Strip(studio,at,report);
        var group=Group(returnRoom?"P4C same real window in the original returning workshop":"P4C / real outdoors seen through an open repair vent",studio,layer,at);
        var sash=Put(group,returnRoom?"P4C return / curved rail and original open L0 casement":"P4C curved rail and original open L0 casement",mesh[1],paint[0],at+V(-36.06f,1.659f,5.270f),Quaternion.identity,1,true);
        var vent=Put(group,returnRoom?"P4C return / the actual repaired sash":"P4C actual repaired sash before the red door",mesh[0],paint[0],at+V(-35.965f,1.674f,5.54f),Quaternion.Euler(0,-16f,0),1,true);
        Need(vent.bounds.min.x>at.x-36.25f&&vent.bounds.max.x<at.x-35.67f&&sash.bounds.min.y>=at.y+.84f&&sash.bounds.max.y<at.y+2.51f,$"open wooden frame remains seated in the original glazing: {sash.bounds.min:F4}..{sash.bounds.max:F4}, repair {vent.bounds.min:F4}..{vent.bounds.max:F4}");
        Put(group,returnRoom?"P4C return / three real depths beyond the actual sash":"P4C three real depths beyond the actual sash",mesh[2],paint[1],at,Quaternion.identity,1);
        Put(group,returnRoom?"P4C return / cooler sky beyond the same roofs":"P4C cooler sky beyond the same roofs",mesh[3],paint[2],at,Quaternion.identity,1);
        if(!returnRoom){
            var distinct=city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled&&r.name.StartsWith("Light leak cut by mullion ",StringComparison.Ordinal)&&r.bounds.min.x>180).ToDictionary(r=>r.name);
            Need(distinct.ContainsKey("Light leak cut by mullion 1")&&distinct.ContainsKey("Light leak cut by mullion 2"),"the ordinary east giant window inherits the two old divides");
            var macro=Group("P4C / genuine one-to-fifty enlargement in the old east window",city,9,Vector3.zero);
            var hi=Put(macro,"P4C the actual same repaired sash fifty times larger",mesh[0],paint[0],V(185.803f,36.634f,16.641f),Quaternion.Euler(0,90,0),50);
            Need(hi.bounds.min.z>6.027f&&hi.bounds.max.z<28.775f&&hi.bounds.min.y>21.355f&&hi.bounds.max.y<53.64f&&
              Math.Abs(hi.transform.lossyScale.x/vent.transform.lossyScale.x-50f)<.0007f,"a real off-axis empty casement fits inside one original giant window only: "+hi.bounds);
            var mount=new Form(5);
            mount.Box(V(185.548f,21.216f,27.447f),V(186.06f,53.95f,27.94f),1,0);
            foreach(float y in new[]{24.32f,48.61f}){
               mount.Box(V(185.749f,y-.141f,26.995f),V(186.09f,y+.17f,29.035f),3,1);
            }
            var casing=Put(macro,"P4C the fiftyfold sash really seats in the old east joinery",mount.Save("real hinges tie the fiftyfold sash to its old mullion"),paint[0],Vector3.zero,Quaternion.identity);
            Need(casing.bounds.max.z>distinct["Light leak cut by mullion 2"].bounds.min.z&&
              casing.bounds.min.y<21.355f&&casing.bounds.max.y>53.645f&&
              casing.bounds.Intersects(hi.bounds),"both added hinge straps connect to the actual old window frame");
            report.Add("L1: one exact shared geometry and material set at 50:1 is placed in the actual old eastern pane; existing roof scenery, daylight, colored paper threshold and route remain.");
        }else report.Add("Final: exact original L0 position restored by (265,4.2,180); same room's roofs and new open casement use the same mesh IDs and finishes, not a new background.");
        Need(!group.GetComponentsInChildren<Collider>(true).Any(),"new exterior decorative scene cannot yield fake footing or any boundary change");
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var mesh=new[]{Vent(),L0Sash(),Roofscape(),Sky()};
            var wood=new[]{Finish("smoked soft window wood","867259",false,.059f),Finish("warm edge inside the casement","685743",false,.055f),
                Finish("vermilion repair strap inside the sash","ad5541",false,.125f),Finish("old dull window metal","7b7260",false,.10f),
                Finish("laminated rebate of the open pane","b19e7e",false,.075f)};
            var roofs=new[]{Finish("muted blue courtyard slate","819798",true),Finish("old roof court chalk in shade","a6adaa",true),
                Finish("slate shade under an actual roof","798d8d",true),Finish("warm lime return behind lower roofs","9ea89e",true),
                Finish("quiet exterior court base and further air","a8b5b1",true),Finish("far lime dissolving in daylight","b4bfba",true),
                Finish("pale far roof gently lit behind the workshop","a2b4b4",true),Finish("pale offcut drying beyond the workshop","c3bea0",true),Finish("muted terracotta edge on the old drying rail","9d6252",true)};
            var sky=new[]{AirBlend()};
            Material[][] colors={wood,roofs,sky};
            var report=new List<string>();
            foreach(var rem in new[]{false,true}){
                var s=EditorSceneManager.OpenScene(rem?L:P);Physics.SyncTransforms();
                var c=All<Collider>(s).Select(Col).ToArray();var l=All<Light>(s).Select(Lum).ToArray();
                if(rem){var b=All<ModelCityQ056>(s).Single().beyond;Entry(s,b.exactStudio,null,report,true,mesh,colors);}
                else {var p=All<ModelCityP0>(s).Single();Entry(s,p.studio,p.city,report,false,mesh,colors);}
                Physics.SyncTransforms();
                Need(c.Length==(rem?429:547)&&c.SequenceEqual(All<Collider>(s).Select(Col))&&l.SequenceEqual(All<Light>(s).Select(Lum)),"all collision, lights and inherited mechanisms remain identical");
                report.Add(s.path+": exact "+c.Length+" colliders and "+l.Length+" original light transforms/settings.");
                Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent scene save");
            }
            PlayerSettings.bundleVersion="0.79.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(qa,"p4c-seal.txt"),report);EditorApplication.Exit(0);
        } catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4c-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(81);}
    }
}
