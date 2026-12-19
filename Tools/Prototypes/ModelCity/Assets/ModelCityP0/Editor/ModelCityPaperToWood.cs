using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class ModelCityPaperToWood
{
    const string PathBase="Assets/ModelCityP0/Hero/P3J ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool ok,string what){if(!ok)throw new Exception(what);}
    static Color Hex(string v){ColorUtility.TryParseHtmlString("#"+v,out var c);return c;}
    static Texture2D Fibres(string n,bool wood)
    {
        var t=new Texture2D(576,576,TextureFormat.RGB24,true,false){name=n,filterMode=FilterMode.Trilinear,anisoLevel=8};
        var p=new Color[t.width*t.height];
        for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
            float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
            float wave=Mathf.PerlinNoise(u*7.8f,v*7.9f);
            float fine=wood?Mathf.PerlinNoise(u*4.3f+v*.83f,v*81.2f+wave*.31f):Mathf.PerlinNoise(u*124.8f,v*63.9f);
            float rings=wood?Mathf.Pow(Mathf.Sin(v*214f+2.3f*wave)*.5f+.5f,14):0;
            float a=.76f+.12f*wave+.14f*fine-.047f*rings;
            p[j*t.width+i]=new Color(a,a,a);
        }
        t.SetPixels(p);t.Apply(true);AssetDatabase.CreateAsset(t,PathBase+n+".asset");return t;
    }
    static Material Mat(string n,string col,Texture2D t,float emission=.01f)
    {
        var m=new Material(Shader.Find("Standard")){name=n,color=Hex(col),mainTexture=t};
        m.SetFloat("_Glossiness",.14f);
        if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(col)*emission);}
        AssetDatabase.CreateAsset(m,PathBase+n+".mat");return m;
    }
    static float Cut(float z)
    {
        // A bent score with a torn corner, not an arrow toward the bridge. Its western and eastern layer
        // edges physically follow the same trace; both existing width and all original collider tops stay flat.
        float p=Mathf.Clamp01((z-13.8f)/7.2f);
        float breakIn=1.27f*Mathf.Max(0,1-Mathf.Abs((z-18.67f)/1.13f));
        return 20.88f-2.65f*p+breakIn+.074f*Mathf.Sin(z*4.3f)+.032f*Mathf.Sin(z*14.6f);
    }
    class CutGeo
    {
        public readonly List<Vector3> points=new();
        readonly List<Vector2> uvs=new();
        readonly List<int>[] sub=Enumerable.Range(0,10).Select(i=>new List<int>()).ToArray();
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int at,bool horizontal=true)
        {
            // Ensure normals face natural daylight over the real unchanged floor.
            if(horizontal&&Vector3.Cross(b-a,c-a).y<0){var e=b;b=d;d=e;}
            int start=points.Count;
            foreach(var v in new[]{a,b,c,d}){
                points.Add(v);
                uvs.Add(new Vector2(v.x*.219f+v.z*.024f,v.z*.355f+v.y*.8f));
            }
            sub[at].AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }
        public Mesh Asset(string n)
        {
            var m=new Mesh{name=n};m.SetVertices(points);m.SetUVs(0,uvs);m.subMeshCount=sub.Length;
            for(int i=0;i<sub.Length;i++)m.SetTriangles(sub[i],i);
            m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,PathBase+n+".asset");return m;
        }
    }
    static Mesh Deck(Bounds b,string name,bool east)
    {
        var d=new CutGeo();float xa=b.min.x,xb=b.max.x,za=b.min.z,zb=b.max.z;
        const float ypaper=.0024f,yglue=.0015f,ywood=.0007f;
        Vector3 P(float x,float z,float y)=>V(x,y,z);
        int strips=east?113:112;
        for(int j=0;j<strips;j++)
        {
            float z=Mathf.Lerp(za,zb,j/(float)strips),w=Mathf.Lerp(za,zb,(j+1)/(float)strips);
            float B(float x)=>Mathf.Clamp(x,xa,xb);
            float C(float k,float s)=>B(Cut(k)+s);
            void Top(float a,float e,float k,float l,float y,int mat){
                if(Mathf.Max(e-a,l-k)>.00006f)d.Quad(P(a,z,y),P(e,z,y),P(l,w,y),P(k,w,y),mat);
            }
            void Fold(float s,float high,float low,int mat)
            {
                if(Cut(z)+s<=xa||Cut(z)+s>=xb||Cut(w)+s<=xa||Cut(w)+s>=xb)return;
                var a=P(C(z,s),z,high);var c=P(C(w,s),w,high);
                d.Quad(a,c,P(c.x,c.z,low),P(a.x,a.z,low),mat,false);
            }
            float S(float k)=>Mathf.Lerp(22.25f,23.48f,(k-14.80f)/6.20f)+.037f*Mathf.Sin(k*1.8f);
            float T(float k)=>Mathf.Lerp(27.31f,28.16f,(k-14.80f)/6.20f)+.049f*Mathf.Sin(k*1.4f);
            Top(xa,C(z,-.242f),xa,C(w,-.242f),ypaper,0);
            Top(C(z,-.242f),C(z,-.151f),C(w,-.242f),C(w,-.151f),ypaper,1);
            Top(C(z,-.151f),C(z,-.053f),C(w,-.151f),C(w,-.053f),ypaper,2);
            Top(C(z,-.053f),C(z,0),C(w,-.053f),C(w,0),ypaper,1);
            Top(C(z,0),C(z,.071f),C(w,0),C(w,.071f),yglue,3);
            Top(C(z,.071f),C(z,.114f),C(w,.071f),C(w,.114f),yglue,4);
            Top(C(z,.114f),B(S(z)),C(w,.114f),B(S(w)),ywood,5);
            Top(B(S(z)),B(S(z)+.041f),B(S(w)),B(S(w)+.041f),ywood,3);
            Top(B(S(z)+.041f),B(T(z)),B(S(w)+.041f),B(T(w)),ywood,6);
            Top(B(T(z)),B(T(z)+.029f),B(T(w)),B(T(w)+.029f),ywood,3);
            Top(B(T(z)+.029f),xb,B(T(w)+.029f),xb,ywood,7);
            Fold(0,ypaper,yglue,3);Fold(.114f,yglue,ywood,3);
            foreach(var x in new[]{xa,xb})
            {
                bool back=x==xa;
                var a=P(x,back?z:w,-.276f);var c=P(x,back?w:z,-.276f);
                float sy=x<Cut((w+z)*.5f)?ypaper:ywood;
                if(!((!east&&x==xb)||(east&&x==xa)))
                    d.Quad(a,c,P(x,c.z,sy),P(x,a.z,sy),9,false);
            }
        }
        // Long open sides expose real laminated veneers, as the two grounding slips are visible on approach.
        // Flat decks are deliberately flush with the pre-existing nav. Nothing is placed in the gap.
        const int steps=150;
        foreach(float z in new[]{za,zb})for(int j=0;j<steps;j++){
            float a=Mathf.Lerp(xa,xb,j/(float)steps),c=Mathf.Lerp(xa,xb,(j+1)/(float)steps);
            if(z==za){float t=a;a=c;c=t;}
            float y=(a+c)*.5f<Cut(z)?ypaper:ywood;
            void Side(float lo,float hi,int k)=>d.Quad(P(a,z,lo),P(c,z,lo),P(c,z,hi),P(a,z,hi),k,false);
            Side(-.280f,-.217f,9);Side(-.217f,-.174f,8);Side(-.174f,-.134f,3);
            Side(-.134f,-.068f,8);Side(-.068f,-.044f,4);Side(-.044f,y,9);
        }
        return d.Asset(name);
    }
    static Mesh RuleMarks()
    {
        var g=new CutGeo();float y=.0039f;
        void Mark(float x,float z,float dx,float dz,int mat)
        {
            var v=new Vector2(dx,dz);var n=new Vector2(-v.y,v.x).normalized*.018f;
            g.Quad(V(x+n.x,y,z+n.y),V(x+dx+n.x,y,z+dz+n.y),V(x+dx-n.x,y,z+dz-n.y),V(x-n.x,y,z-n.y),mat);
        }
        // Small off-axis pencil corners around mounting blocks. These do not lead along the walking line.
        Mark(21.39f,20.51f,1.66f,-.10f,4);Mark(21.39f,20.51f,-.071f,-.47f,4);
        Mark(23.73f,20.24f,1.32f,-.085f,4);Mark(25.05f,20.155f,.024f,-.38f,4);
        Mark(23.36f,15.13f,2.09f,.11f,4);Mark(23.36f,15.13f,-.018f,.342f,4);
        Mark(27.26f,20.47f,.67f,-.026f,4);Mark(27.93f,20.444f,-.03f,-.57f,4);
        for(int i=0;i<7;i++)Mark(23.64f+i*.175f,15.190f+i*.008f,0,.075f+(i%3==0?.042f:0),4);
        return g.Asset("sparse registration lines at the existing sides of the street");
    }
    static Renderer Skin(Transform root, string name,Mesh mesh,Material[] mats)
    {
        var t=new GameObject(name){layer=root.gameObject.layer};t.transform.SetParent(root,true);
        t.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=t.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    static string PhysicsSign(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    static string LightSign(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.intensity:F5}|{l.color}|{l.transform.position:F4}|{l.transform.rotation:F6}|{l.range:F4}|{l.shadows}|{l.cullingMask}");
    public static void Prepare()
    {
        string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
        try{
            var scene=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
            var rts=scene.GetRootGameObjects();
            var p=rts.SelectMany(a=>a.GetComponentsInChildren<ModelCityP0>(true)).Single();
            var all=p.city.GetComponentsInChildren<MeshRenderer>(true);
            var low=all.Single(r=>r.name=="SM_MC_L1_S10_WestStreet");
            var road=all.Single(r=>r.name=="SM_MC_L1_WestApproach");
            var old=new[]{low,road};Physics.SyncTransforms();
            var bounds=old.Select(o=>o.bounds).ToArray();
            for(int k=0;k<old.Length;k++){
                var c=old[k].GetComponent<MeshCollider>();var box=bounds[k];
                Need(c&&c.enabled&&old[k].enabled&&Mathf.Abs(box.max.y)<.0005f&&Vector3.Distance(box.max,c.bounds.max)<.001f,"authored face must fit the genuine walking top: "+old[k].name);
                for(int i=1;i<=12;i++)for(int j=1;j<=8;j++){
                    var w=new Vector3(Mathf.Lerp(box.min.x,box.max.x,i/13f),1,Mathf.Lerp(box.min.z,box.max.z,j/9f));
                    Need(c.Raycast(new Ray(w,Vector3.down),out var hit,1.01f)&&Mathf.Abs(hit.point.y)<.0009f,"a physical hole would be visually concealed at "+w);
                }
            }
            var coll=rts.SelectMany(a=>a.GetComponentsInChildren<Collider>(true)).ToArray();
            var light=rts.SelectMany(a=>a.GetComponentsInChildren<Light>(true)).ToArray();
            var before=coll.Select(PhysicsSign).ToArray();var lit=light.Select(LightSign).ToArray();
            var protect=all.Where(x=>x.name.Contains("Q01_WoodBridge")||x.name.Contains("Seat matching")||x.name.Contains("Seat matched")||x.name.StartsWith("Axis before cut")||
                x.name.StartsWith("Same axis on opposite")||x.name.StartsWith("L1 G01")||x.name.Contains("fiftyfold folding square")||
                x.name.StartsWith("Continuous blind route chalk")).ToArray();
            var kept=protect.Select(x=>(x.enabled,x.bounds,x.sharedMaterial,x.GetComponent<MeshFilter>().sharedMesh)).ToArray();
            var root=new GameObject("P3J / the miniature street steps off its torn working paper"){layer=p.city.gameObject.layer}.transform;
            root.SetParent(p.city,true);
            var f=Fibres("light mottled grain in the working paper",false);var g=Fibres("old cutting desk grain pushed in the direction of the plies",true);
            var mats=new[]{
                Mat("smoky green drafting paper","797e71",f,.023f),Mat("very narrow raw paper fibres along the broken line","b7a185",f),
                Mat("exposed light face left where the shell tore","bba88a",f),Mat("graphite in the sharp seam between stocks","544f45",f),
                Mat("cool registration pencil on the lower card","646f67",f),Mat("warm first layer uncovered under the paper","a99172",g),
                Mat("sanded bench card below the original model houses","a28c73",g),Mat("firmer warmer registration board running to the seat","aa9074",g),
                Mat("raw sawn ply edge below the old walk","a08163",g),Mat("smoked endgrain visible under the edge","756858",g)};
            var west=Skin(root,"P3J existing first floor now covered in torn green paper",Deck(bounds[0],"western apron fitted to the original solid collider footprint",false),mats);
            var east=Skin(root,"P3J lower natural working plate ends on the original near saddle",Deck(bounds[1],"replacement east plate stops at the actual gap x32",true),mats);
            Skin(root,"P3J worn pencil datum in the actual curb margins",RuleMarks(),mats);
            // Preserve the original prefab enabled/layer records, which include live collider overrides.
            // The predecessor's two display meshes get an explicit no-depth/no-shadow material instead.
            var retiredShader=Shader.Find("Hidden/ModelCity/P3J original renderer retired");
            Need(retiredShader,"the retired face must not render or change depth");
            var invisible=new Material(retiredShader){name="the original two renderers produce no color or depth"};
            AssetDatabase.CreateAsset(invisible,PathBase+"invisible old display surfaces.mat");
            foreach(var t in old)t.sharedMaterials=t.sharedMaterials.Select(_=>invisible).ToArray();
            Need(Mathf.Abs(east.bounds.max.x-32f)<.001f&&west.bounds.max.y<.004f&&east.bounds.max.y<.004f,"new geometry cannot overhang or disguise the playable cut");
            Need(kept.SequenceEqual(protect.Select(x=>(x.enabled,x.bounds,x.sharedMaterial,x.GetComponent<MeshFilter>().sharedMesh))),"changed original Q01 cues, bridge or folding-square");
            Physics.SyncTransforms();
            Need(before.SequenceEqual(rts.SelectMany(a=>a.GetComponentsInChildren<Collider>(true)).Select(PhysicsSign))&&!root.GetComponentsInChildren<Collider>(true).Any(),"retained collision exact");
            Need(lit.SequenceEqual(rts.SelectMany(a=>a.GetComponentsInChildren<Light>(true)).Select(LightSign))&&!root.GetComponentsInChildren<Light>(true).Any(),"all prior lights exact, no new scene lights");
            EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"save");
            PlayerSettings.bundleVersion="0.60.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(q,"p3j-seal.txt"),$"{before.Length} original collisions, {lit.Length} original lights and {protect.Length} protected bridge / gate / seat / folding-square renderers unchanged. Two original slab renderers retired, not their MeshColliders. Direct individual collider ray samples: 192 flat top hits over both exact footprints; replacement surfaces never extend across the cut and rise less than 4 mm only in rendering. The torn dark backing and muted working board receive actual unchanged daylight and shadow; no new light or camera effects.\n");
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3j-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(90);}
    }
}
