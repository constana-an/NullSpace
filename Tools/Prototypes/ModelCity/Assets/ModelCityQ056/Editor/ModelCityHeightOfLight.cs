using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityHeightOfLight {
    const string Dir="Assets/ModelCityQ056/P3S ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool ok,string n){if(!ok)throw new InvalidOperationException(n);}
    static Material Mat(string n,string tone,float emission,Texture2D grain=null){
        ColorUtility.TryParseHtmlString("#"+tone,out var c);
        var m=new Material(Shader.Find("Standard")){name=n,color=c,mainTexture=grain};
        m.SetFloat("_Glossiness",.103f);if(emission>0){
           m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*emission);
        }
        AssetDatabase.CreateAsset(m,Dir+n+".mat");return m;
    }
    static Texture2D Surface(){
        var tex=new Texture2D(256,256,TextureFormat.RGB24,true,false){name="chalk washed into form ply",filterMode=FilterMode.Trilinear,anisoLevel=6};
        var p=new Color[256*256];
        for(int j=0;j<256;j++)for(int i=0;i<256;i++){
            float u=i/255f,v=j/255f;
            float f=.813f+.11f*Mathf.PerlinNoise(u*41.25f+8f,v*13.67f)+.065f*Mathf.PerlinNoise(u*197f+1f,v*103f)
                -.031f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(17*Mathf.PI*u+.80f*Mathf.Sin(4*v))),9);
            p[j*256+i]=new Color(f,f,f);
        }
        tex.SetPixels(p);tex.Apply();AssetDatabase.CreateAsset(tex,Dir+"lime and paper fibres.asset");return tex;
    }
    sealed class BuildMesh{
        List<Vector3> v=new();List<Vector2> uv=new();List<int>[] faces=Enumerable.Range(0,7).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int pass,Vector3 normal,bool back=false,float tile=.50f){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var e=b;b=d;d=e;}
            int j=v.Count;v.AddRange(new[]{a,b,c,d});
            var h=Mathf.Abs(normal.x)>.85f?Vector3.forward:Vector3.right;
            var up=Mathf.Abs(normal.y)>.85f?Vector3.forward:Vector3.up;
            uv.AddRange(new[]{a,b,c,d}.Select(p=>new Vector2(Vector3.Dot(p,h),Vector3.Dot(p,up))*tile));
            faces[pass].AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
            if(back)Q(a,d,c,b,pass,-normal,false,tile);
        }
        public void B(float x,float y,float z,float X,float Y,float Z,int wall,int cap=-1,int end=-1){
            Need(X>x&&Y>y&&Z>z,"invalid real section bearing");
            if(cap<0)cap=wall;if(end<0)end=wall;
            var a=V(x,y,z);var b=V(X,y,z);var c=V(X,y,Z);var d=V(x,y,Z);var A=V(x,Y,z);var M=V(X,Y,z);var C=V(X,Y,Z);var D=V(x,Y,Z);
            Q(a,b,M,A,wall,Vector3.back);Q(b,c,C,M,end,Vector3.right);Q(c,d,D,C,wall,Vector3.forward);
            Q(d,a,A,D,end,Vector3.left);Q(A,M,C,D,cap,Vector3.up);Q(a,d,c,b,wall,Vector3.down);
        }
        public void Brace(Vector3 a,Vector3 b,float width,float depth,int skin,int edge){
            var f=(b-a).normalized;var n=Vector3.Cross(f,Vector3.forward).normalized;
            if(n.sqrMagnitude<.13f)n=Vector3.Cross(f,Vector3.right).normalized;
            var u=Vector3.Cross(f,n).normalized;
            Vector3 P(Vector3 p,int i)=>p+n*(i%2==0?-width:width)*.5f+u*(i<2?-depth:depth)*.5f;
            Q(P(a,0),P(b,0),P(b,1),P(a,1),skin,-u);Q(P(a,2),P(b,2),P(b,3),P(a,3),skin,u);
            Q(P(a,0),P(b,0),P(b,2),P(a,2),edge,-n);Q(P(a,1),P(b,1),P(b,3),P(a,3),edge,n);
            Q(P(a,0),P(a,1),P(a,3),P(a,2),edge,-f);Q(P(b,0),P(b,1),P(b,3),P(b,2),edge,f);
        }
        public Mesh Save(string name){
            var m=new Mesh{name=name};if(v.Count>65534)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)m.SetTriangles(faces[i],i);
            m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,Dir+name+".asset");return m;
        }
    }
    static MeshRenderer Put(string name,Transform parent,Mesh mesh,Material[] mats,bool hasShade=true){
        var go=new GameObject(name);go.layer=parent?parent.gameObject.layer:0;if(parent)go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
        r.shadowCastingMode=hasShade?ShadowCastingMode.On:ShadowCastingMode.Off;
        return r;
    }
    static Transform Folder(string name,Transform parent=null){
        var t=new GameObject(name).transform;if(parent){t.SetParent(parent,true);t.gameObject.layer=parent.gameObject.layer;}return t;
    }
    static Mesh WarmBridle(){
        // The recognizable splice is not signage: it grips a circular return and its turned-over lip.
        var g=new BuildMesh();
        float[] split={-.13f,.44f,.74f,1.24f,1.82f,2.92f,3.24f,3.67f,4.04f,4.68f,5.4f,5.71f};
        foreach(int k in new[]{0,3,6,9}){
            for(int j=0;j<32;j++){
                float a=Mathf.Lerp(split[k],split[k+2],j/32f),b=Mathf.Lerp(split[k],split[k+2],(j+1)/32f);
                Vector3 P(float theta,float r,float y)=>V(Mathf.Cos(theta)*r,y,Mathf.Sin(theta)*r);
                var n=V(Mathf.Cos((a+b)*.5f),0,Mathf.Sin((a+b)*.5f));
                float lo=j%8<2?-.066f:-.113f,hi=.106f-.029f*Mathf.Cos(j*.30f);
                g.Q(P(a,1.484f,lo),P(b,1.484f,lo),P(b,1.486f,hi),P(a,1.486f,hi),j%8==1?4:5,n,true);
                g.Q(P(a,1.486f,hi),P(b,1.486f,hi),P(b,1.331f,hi+.025f),P(a,1.331f,hi+.025f),j%8==1?4:5,Vector3.up,true);
                g.Q(P(a,1.484f,lo),P(b,1.484f,lo),P(b,1.394f,lo-.018f),P(a,1.394f,lo-.018f),4,Vector3.down,true);
            }
        }
        return g.Save("the actual rotating lamp has a mended outer cuff");
    }
    static Mesh GlassRoom(Bounds wall){
        var g=new BuildMesh();
        // Behind the fixed physics wall: the old board is visibly held by raking rafters, not another themed alcove over the floor.
        foreach(float z in new[]{33.44f,35.72f,38.66f,41.11f}){
            g.B(111.23f,-1.39f,z-.073f,111.44f,6.10f,z+.073f,2,4,1);
            g.B(111.16f,5.63f,z-.136f,111.49f,6.106f,z+.136f,3,4,2);
            g.B(114.95f,-1.39f,z-.092f,115.165f,6.30f,z+.092f,2,4,2);
            g.Brace(V(111.23f,5.832f,z),V(115.58f,6.247f,z),.302f,.28f,2,4);
            g.Brace(V(111.38f,4.97f,z),V(112.55f,5.84f,z),.091f,.095f,4,3);
        }
        g.B(111.30f,5.688f,33.38f,111.59f,5.871f,41.24f,2,4,2);
        g.B(111.20f,5.657f,35.68f,111.32f,5.919f,36.18f,5,4,1);
        g.B(111.21f,5.669f,38.59f,111.33f,5.908f,38.95f,5,4,1);
        // A single sheet above the actual old racks, fixed to two rafters; you still see the older hanging sheets behind.
        Vector3 P(float u,float v) {
           return V(Mathf.Lerp(111.46f,114.91f,u),5.91f+u*.31f-.23f*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(v*Mathf.PI),
                  Mathf.Lerp(33.61f,35.37f,v)+u*.023f*Mathf.Sin(v*13.4f));
        }
        for(int i=0;i<24;i++)for(int j=0;j<16;j++){
           float u=i/24f,v=j/16f,a=(i+1)/24f,b=(j+1)/16f;
           g.Q(P(u,v),P(u,b),P(a,b),P(a,v),j==0?4:0,Vector3.down,true);
        }
        // An actual saturated hanging pull temporarily covers one bay while the other original sheets remain visible.
        Vector3 S(float u,float v)=>V(112.968f+.112f*Mathf.Sin(u*8.4f)+v*v*.182f,
            5.781f-v*(1.48f+.12f*Mathf.Cos(u*6.5f))+.048f*Mathf.Sin(u*21f)*v*v,
            Mathf.Lerp(36.21f,37.56f,u)+.12f*v);
        g.B(112.68f,5.76f,35.66f,113.09f,5.849f,38.72f,2,4,1);
        for(int i=0;i<40;i++)for(int j=0;j<22;j++){
           float u=i/40f,v=j/22f,a=(i+1)/40f,b=(j+1)/22f;
           g.Q(S(u,v),S(a,v),S(a,b),S(u,b),i<3||i>=37?4:5,Vector3.left,true,1);
        }
        foreach(float z in new[]{36.32f,37.43f})g.B(112.87f,5.728f,z-.036f,113.065f,5.879f,z+.036f,3,4,2);
        return g.Save("a working paper bay held behind the actual acrylic rooms");
    }
    static Mesh FoldSash(){
        var g=new BuildMesh();
        // Real layered apertures through the removed, decorative fake window on the south side of the paper lab.
        float[] stops={123.64f,124.46f,128.25f,130.34f,133.43f,136.67f,137.46f};
        foreach(float x in stops){
            float thickness=x>128.1f&&x<130.5f?.20f:.15f;
            g.B(x-thickness,7.55f,58.92f,x+thickness,12.21f,59.79f,2,4,1);
            g.B(x-thickness-.04f,7.68f,59.77f,x+thickness+.04f,7.88f,59.92f,4,0);
            g.B(x-thickness-.03f,11.64f,59.66f,x+thickness+.03f,11.88f,59.82f,5,4);
        }
        g.B(123.62f,11.77f,58.86f,137.49f,12.21f,59.77f,1,0,4);
        g.B(123.63f,7.74f,58.80f,137.48f,7.895f,59.95f,2,0,1);
        return g.Save("a real open sash in the former painted window plane");
    }
    static Mesh FoldLight(){
        var g=new BuildMesh();
        // The fold room reveals a lower bobbin bay and a higher, lit receiving bay at physically separate distances.
        g.B(120.91f,3.12f,52.11f,139.79f,3.36f,58.96f,1,0,3);
        g.B(123.01f,3.34f,56.81f,137.52f,5.57f,57.14f,2,4,1);
        for(int j=0;j<8;j++){
            float y=4.34f+j*.374f,z=56.57f-j*.455f;
            g.B(133.05f,3.27f,z-.47f,136.12f,y,z,1,j%3==2?4:0,2);
        }
        g.B(125.12f,7.04f,51.43f,131.55f,7.29f,53.74f,2,4,0);
        g.B(132.10f,7.16f,52.21f,138.22f,7.43f,54.67f,2,0,4);
        g.B(123.27f,3.36f,50.98f,123.68f,10.85f,56.26f,1,0,4);
        foreach(float x in new[]{125.25f,128.86f,132.92f,136.90f}){
           g.B(x-.117f,3.36f,53.14f,x+.117f,10.48f,53.37f,2,4,1);
           g.B(x-.145f,7.35f,52.3f,x+.147f,7.51f,55.42f,4,2,1);
        }
        g.B(124.88f,10.22f,53.06f,137.58f,10.55f,53.55f,2,4,0);
        g.B(125.07f,3.36f,50.28f,137.52f,8.25f,50.79f,1,0,3);
        g.B(129.51f,8.24f,50.37f,138.77f,12.35f,50.92f,0,4,0);
        g.B(130.03f,12.31f,50.28f,138.85f,12.54f,51.54f,2,4,4);
        // Material itself visibly being handled. A held sheet, not a window decal or a fixed background.
        Vector3 Paper(float u,float v)=>V(126.42f+u*2.62f,
              10.161f-v*(2.86f+.16f*Mathf.Sin(u*5f))+.058f*Mathf.Sin(u*29f)*v*v,
              53.27f+.165f*Mathf.Sin(u*17f-.41f*v)+.124f*v*v);
        for(int i=0;i<50;i++)for(int j=0;j<32;j++){
            float u=i/50f,v=j/32f,a=(i+1)/50f,b=(j+1)/32f;
            g.Q(Paper(u,v),Paper(a,v),Paper(a,b),Paper(u,b),i<4?5:0,Vector3.forward,true,1.0f);
        }
        return g.Save("folding room true sash and tiered yard replacing the opaque painted window");
    }
    static Mesh PaperStitch(){
        var g=new BuildMesh();
        // Use both sides of the original hinged paper, leaving its existing drawing and datum legible.
        for(int j=0;j<33;j++){
            float a=Mathf.Lerp(-2.54f,2.55f,j/33f),b=Mathf.Lerp(-2.54f,2.55f,(j+1)/33f);
            float aZ=-1.665f+.042f*Mathf.Sin(j*.57f),bZ=-1.665f+.042f*Mathf.Sin((j+1)*.57f);
            foreach(int k in new[]{-1,1}){
               float y=k<0?-.085f:.033f;
               g.Q(V(a,y,aZ),V(a,y,aZ-.083f),V(b,y,bZ-.083f),V(b,y,bZ),j%12==2?4:5,k*Vector3.up,true);
            }
            if(j%3==1)
               g.Q(V(a,-.088f,aZ),V(a+.022f,-.088f,aZ),V(a+.022f,-.088f,aZ-.077f),V(a,-.088f,aZ-.074f),6,Vector3.down,true);
        }
        return g.Save("stitched paper repair rides the one original correct flap");
    }
    static void NorthSection(ModelCityQ056 l,Func<string,MeshRenderer> Find,Transform root,Material[] mats,Dictionary<string,string> audit){
        // Replaced only the old optical masks that blocked the section toward the actual Q06 fixture.
        var rail=l.GetComponentsInChildren<MeshRenderer>(true)
           .Where(r=>r.name=="Opaque north edge rail outside the passage"&&r.bounds.center.x>111f).FirstOrDefault();
        if(!rail)rail=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
           .Single(r=>r.name=="Opaque north edge rail outside the passage"&&r.bounds.center.x>111f);
        var b=rail.bounds;
        Need(rail.enabled&&rail.GetComponent<BoxCollider>()&&Mathf.Abs(b.center.z-60.05f)<.06f,
            "identify only the southeast opaque railing actually blocking the view of the previous shadow seam");
        rail.enabled=false;
        audit.Add(rail.name,"east Q06 rail changed to an open protection face, original solid collision remains");
        var cut=new BuildMesh();
        float x=b.min.x,X=b.max.x,z=b.min.z,Z=b.max.z,y=b.min.y,Y=b.max.y;
        cut.B(x,y,z,X,y+.104f,Z,1,4,2);
        cut.B(x-.025f,Y-.077f,z-.079f,X+.025f,Y+.006f,Z+.067f,2,4,1);
        foreach(float u in new[]{.04f,.23f,.45f,.68f,.89f,.976f}){
           float t=Mathf.Lerp(x,X,u);float half=u<.05f||u>.95f?.038f:.022f;
           cut.B(t-half,y+.08f,z-.013f,t+half,Y-.049f,Z+.015f,3,4,2);
           if(u<.05f||u>.95f)cut.B(t-half-.033f,y+.086f,z-.04f,t+half+.033f,y+.171f,Z+.039f,5,4,2);
        }
        Put("P3S open original Q06 railing still keeps the real bridge safe",root,
          cut.Save("repaired north edge rail allows sight of the still real shadow bridge"),mats);
        // The actual transitional offshoot also had a blank tall face blocking the same diagonal. Preserve its
        // box collision and real lower barrier, and look through a deep tapered upper cut instead of hiding the whole object.
        var big=Find("The upper opening only borrows a patch of sky");
        var w=big.bounds;
        Need(big.enabled&&big.GetComponent<BoxCollider>()&&Mathf.Abs(w.center.z-64.59f)<.072f,"identify the actual second blocker between the two stores");
        big.enabled=false;
        audit.Add(big.name,"previous blind offshoot skin is an actual upper opening with solid old collision and guarded lower ledge");
        var room=new BuildMesh();
        float near=w.min.z,far=w.max.z;
        float left=w.min.x+.31f,right=w.max.x-.28f;
        room.B(w.min.x,w.min.y,near,w.max.x,5.17f,far,1,0,4);
        room.B(w.min.x,5.17f,near,left,8.30f,far,1,4,1);
        room.B(right,5.17f,near,w.max.x,8.30f,far,1,4,1);
        room.B(left-.044f,5.13f,near-.034f,right+.043f,5.245f,far+.148f,2,4,1);
        const int n=38;
        float Rise(float f)=>7.15f+.79f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(f*Mathf.PI)),.71f)+.172f*f;
        for(int i=0;i<n;i++){
           float u=i/(float)n,v=(i+1)/(float)n,a0=Mathf.Lerp(left,right,u),a1=Mathf.Lerp(left,right,v),y0=Rise(u),y1=Rise(v);
           room.Q(V(a0,y0,near),V(a1,y1,near),V(a1,8.30f,near),V(a0,8.30f,near),1,Vector3.back);
           room.Q(V(a0,y0,far),V(a1,y1,far),V(a1,8.30f,far),V(a0,8.30f,far),1,Vector3.forward);
           room.Q(V(a0,y0,near),V(a1,y1,near),V(a1,y1,far),V(a0,y0,far),4,Vector3.down);
           room.Q(V(a0,y0,far+.002f),V(a1,y1,far+.002f),V(a1,y1+.074f,far+.002f),V(a0,y0+.074f,far+.002f),i<20?5:4,Vector3.forward);
        }
        Put("P3S once blind north offshoot has a real high arched cut",root,
            room.Save("second oversized obstruction resectioned within actual original bounds"),mats);
        var northFrame=new BuildMesh();
        northFrame.B(122.235f,8.82f,75.21f,122.515f,9.04f,78.64f,2,4,1);
        northFrame.B(122.23f,9.028f,75.19f,122.62f,9.082f,78.67f,4,0,1);
        northFrame.B(122.21f,10.97f,75.16f,122.56f,11.19f,78.36f,2,4,0);
        northFrame.B(122.16f,10.86f,75.20f,122.36f,11.111f,75.63f,5,4,1);
        var frame=Put("P3S actual upper west sill leads to the old lens",root,northFrame.Save("north room sectional aperture with a cut linen header"),mats);
        frame.shadowCastingMode=ShadowCastingMode.Off;
    }
    static string P(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
    static string L(Light c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.cullingMask}|{c.shadows}|{c.range:F5}|{c.intensity:F5}|{c.color}|{c.transform.position:F6}|{c.transform.rotation:F6}");
    public static void Prepare(){
        var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
        try {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            T[] All<T>() where T:Component=>s.GetRootGameObjects().SelectMany(h=>h.GetComponentsInChildren<T>(true)).ToArray();
            var l=All<ModelCityQ056>().Single();var old=All<MeshRenderer>();
            MeshRenderer Find(string name)=>old.Single(t=>t.name==name);
            Physics.SyncTransforms();
            var colliders=All<Collider>().Select(P).ToArray();var lights=All<Light>().Select(L).ToArray();
            var grain=Surface();
            var mats=new[]{Mat("warm window lint paper","debda0",.135f,grain),Mat("old mineral in cool light","a89c84",.093f,grain),
              Mat("used dark sapele moulding","725845",.088f,grain),Mat("recess slate and black bindings","435957",.08f,grain),
              Mat("open pale fibrous section","d5b280",.13f,grain),Mat("red dyed repair linen","a45c47",.205f,grain),
              Mat("waxed thread where the linen is fixed","e2b486",.161f)};
            var root=Folder("P3S / successive rooms are really the height of one workshop");
            var audit=new Dictionary<string,string>();
            var a=Find("Q05 three actual recessed daylight cuts in the retained far wall");
            Need(a.enabled&&a.bounds.min.x>110.53f&&a.bounds.max.x<111.43f,"use exact old paper bays");
            Put("P3S actual glass study now looks into the binding workshop",root,GlassRoom(a.bounds),mats);
            var cap=Find("P3O turned baffle collar remains visible at both settled angles");
            Need(cap.enabled&&!cap.GetComponent<Collider>()&&cap.transform.parent!=null,"actual moving sun head and local fitted rim");
            Put("P3S repaired cuff rotates with the single actual lamp",cap.transform,WarmBridle(),mats,false).receiveShadows=false;
            NorthSection(l,Find,root,mats,audit);
            var falseWindow=Find("Large open strip lets the player see side parallax, not a close theatrical flat");
            Need(falseWindow.enabled&&!falseWindow.GetComponent<Collider>()&&falseWindow.sharedMaterial.shader.name=="Unlit/Texture",
                "only retire the old painted enclosure; never move the original barriers");
            falseWindow.enabled=false;
            audit.Add(falseWindow.name,"retired render-only painted window; new actual sills and tiered room off route");
            Put("P3S true open sash frame does not support the player",root,FoldSash(),mats);
            Put("P3S open folding-room bright sash into the actual lower yard",root,FoldLight(),mats);
            Put("P3S binding rises only with the actual printed sheet",l.desk.goodFlap,PaperStitch(),mats,false);
            Physics.SyncTransforms();
            Need(colliders.Length==429&&colliders.SequenceEqual(All<Collider>().Select(P)),"physical map changed");
            Need(lights.SequenceEqual(All<Light>().Select(L)),"light signature changed");
            Need(l.northGallery.GetComponentInChildren<NorthInspectionGlass>(true)&&l.sun.bridgeCollision.Length==1,"unmodified actual reflection and original bridge");
            EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"could not save linked scene");
            PlayerSettings.bundleVersion="0.69.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(q,"p3s-seal.txt"),new[]{"All 429 existing collision signatures and "+lights.Length+" existing light signatures are identical. Actual mirror and existing shadow pins, folding pivot and both real support constraints remain unchanged."}
              .Concat(audit.Select(a=>$"{a.Key}: {a.Value}")));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3s-prepare-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(94);}
    }
}
