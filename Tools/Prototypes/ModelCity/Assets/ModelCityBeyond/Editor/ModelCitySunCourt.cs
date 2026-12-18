using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCitySunCourt
{
    const string Dir="Assets/ModelCityBeyond";
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color H(string s){if(!ColorUtility.TryParseHtmlString("#"+s,out var k))throw new Exception(s);return k;}
    static void Need(bool b,string msg){if(!b)throw new Exception(msg);}
    static Transform G(string name,Transform parent,Vector3 at)
    {
        var g=new GameObject(name);g.layer=parent.gameObject.layer;g.transform.SetParent(parent);g.transform.position=at;return g.transform;
    }
    static Texture2D T(string name,int w,int h,Func<float,float,Color> f,TextureWrapMode wrap=TextureWrapMode.Repeat)
    {
       string p=Dir+"/Court "+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Texture2D>(p);if(old)return old;
       var t=new Texture2D(w,h,TextureFormat.RGB24,true,false){wrapMode=wrap,anisoLevel=8,filterMode=FilterMode.Trilinear};
       var pix=new Color[w*h];
       for(int j=0;j<h;j++)for(int i=0;i<w;i++)pix[j*w+i]=f(i/(float)(w-1),j/(float)(h-1));
       t.SetPixels(pix);t.Apply(true);AssetDatabase.CreateAsset(t,p);return t;
    }
    static Material M(string label,string hex,float gloss,Texture2D tex=null,float bounce=0)
    {
        var m=new Material(Shader.Find("Standard"));m.color=H(hex);m.SetFloat("_Glossiness",gloss);m.mainTexture=tex;
        if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*bounce);if(tex)m.SetTexture("_EmissionMap",tex);}
        AssetDatabase.CreateAsset(m,Dir+"/Court "+label+".mat");return m;
    }
    static Transform B(string name,Transform p,float x,float y,float z,float a,float b,float c,Material m,bool cast=false)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=p.gameObject.layer;go.transform.SetParent(p);go.transform.position=W(x,y,z);go.transform.localScale=V(a,b,c);
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=m;// Large exterior masses do not cast into the tiny returned room: it has its own daylight interior.
        r.shadowCastingMode=ShadowCastingMode.Off;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;
    }
    static void Girder(string name,Transform p,Vector3 a,Vector3 b,float width,float depth,Material m,bool cast=false)
    {
        var center=(a+b)*.5f-W(0,0,0);
        var g=B(name,p,center.x,center.y,center.z,width,(a-b).magnitude,depth,m,cast);
        g.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
    }
    static Light Spot(string n,Transform p,Vector3 a,Vector3 b,string color,float power,float dist,float wide,float narrow,bool shadow)
    {
        var o=G(n,p,a);o.rotation=Quaternion.LookRotation(b-a);
        var l=o.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.color=H(color);l.intensity=power;l.range=dist;
        l.spotAngle=wide;l.innerSpotAngle=narrow;l.cullingMask=1<<29;l.renderMode=LightRenderMode.Auto;
        if(shadow){l.shadows=LightShadows.Soft;l.shadowStrength=.72f;l.shadowBias=.047f;l.shadowNormalBias=.18f;}
        return l;
    }
    static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
    public static void Prepare()
    {
      var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
      try {
        var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
        var q=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityBeyond>(true)).Single();
        var room=q.exactStudio.parent;
        Need(room.Cast<Transform>().Any(o=>o.name=="P2E / the room laid open"),"expected the intact P2E reveal");
        Need(!room.Cast<Transform>().Any(o=>o.name=="P2F / the day court"),"start from the saved v41 scene, not an already authored output");
        Physics.SyncTransforms();
        var colliders=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).ToArray();
        var before=colliders.Select(Sig).ToArray();
        var source=q.exactStudio.GetComponentsInChildren<MeshFilter>(true).Select(o=>o.sharedMesh).ToArray();
        var lamp=room.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Exact P0 lamp on its other workbench, 50x");
        var lampPos=lamp.position;var lampMesh=lamp.GetComponentsInChildren<MeshFilter>(true).Select(o=>o.sharedMesh).ToArray();
        var court=G("P2F / the day court",room,W(0,0,0));
        var shell=G("Thick workshop envelope and side drawing gallery",court,W(0,0,0));
        var annex=G("Full depth outside the old window wall",court,W(0,0,0));
        var interior=G("Actual side gallery one landing above the working floor",court,W(0,0,0));
        var day=G("Single motivated direction for outside daylight and room bounce",court,W(0,0,0));
        var r0=room.GetComponentsInChildren<MeshRenderer>(true);
        string[] removed={"Enclosing back wall brick below light","Round oak columns tie","Drafting room horizon sill","Tall light gets reflected blue","Clerestory quietly indicates","Deep continuous vertical window jamb","Warm inner wooden jamb","Window bar leaving","Room cornice of the back wall","Room ceiling, out","East wall above cabinets","West plaster wall in shade","Long dark structural rafter","Solid upper east transom","Indoor photograph-like","Large east clerestory jamb","Transparent-looking pane is recessed","Big sash actually returns","Far light made visible"};
        bool OldShell(MeshRenderer r)=>removed.Any(n=>r.name.StartsWith(n,StringComparison.Ordinal));
        var disabled=r0.Where(r=>!r.transform.IsChildOf(q.exactStudio)&&r.enabled&&OldShell(r)).ToArray();
        Need(disabled.Length>=40&&disabled.All(r=>r.GetComponent<Collider>()==null),"only render-only facades can be removed: "+disabled.Length);
        foreach(var v in disabled)v.enabled=false;
        var lime=T("brushworked lime not a uniform panel",768,768,(u,v)=>{
           var n=Mathf.PerlinNoise(u*5.4f+10,v*6.3f);var f=Mathf.PerlinNoise(u*29.2f,v*61.7f+11);
           float aged=Mathf.PerlinNoise(u*8+.7f,v*1.71f)*Mathf.Pow(1-v,1.43f);
           float speck=Mathf.PerlinNoise(433*u,379*v);
           return Color.Lerp(H("b4afa0"),H("f7eed8"),Mathf.Clamp01(.075f+.71f*n+.22f*f-.37f*aged+.085f*speck));
        });
        var oakTex=T("matte ash linearly planed",512,1024,(u,v)=>{
           float k=Mathf.PerlinNoise(u*83.2f,v*3.7f)*.47f+Mathf.PerlinNoise(u*32.4f,v*6.9f)*.34f+Mathf.PerlinNoise(u*158.5f,v*7.3f)*.19f;
           float b=.73f+.255f*k;return new Color(b,b,b);
        });
        var pressed=T("cream masonry short long courses",768,768,(u,v)=>{
            float qy=v*16,row=Mathf.Floor(qy),qx=u*8+((int)row%2==0?.0f:.5f),x=Mathf.Repeat(qx,1),y=Mathf.Repeat(qy,1);
            float f=Mathf.PerlinNoise(Mathf.Floor(qx)*.73f,row*.65f);
            float d=Mathf.Min(Mathf.Min(x,1-x)*1.95f,Mathf.Min(y,1-y))+.023f*Mathf.PerlinNoise(u*227,v*212);
            float fine=Mathf.PerlinNoise(u*183,v*219);var c=Color.Lerp(H("baaa91"),H("e8d4b3"),.33f+.56f*f+.11f*fine);
            return Color.Lerp(H("8e8978"),c,Mathf.SmoothStep(0,1,(d-.016f)/.056f));
        });
        var skyTex=T("soft December coloured daytime",384,768,(u,v)=>{
            var n=Mathf.PerlinNoise(u*3.5f+.1f,v*12.8f)+.23f*Mathf.PerlinNoise(u*6.3f,v*27.4f);
            return Color.Lerp(Color.Lerp(H("dad4b7"),H("95b3bb"),Mathf.SmoothStep(0,1,v)),
                              H("dedac0"),.32f*Mathf.SmoothStep(0,1,(n-.52f)*1.65f));
        },TextureWrapMode.Clamp);
        var plaster=M("warm limewash in mixed reflected daylight","c2baaa",.19f,lime,.085f);
        var warm=M("edge of daylight on chalky limestone","d1bf9f",.17f,lime,.13f);
        var shadow=M("cool blue reflected plaster not black","7e8980",.19f,lime,.08f);
        var mortar=M("old sand-colored masonry court jamb","b1a38f",.13f,pressed,.10f);
        var brickFacing=M("baked warm court lime courses","d5b68b",.15f,pressed,.13f);
        var oily=M("warmed smoked oak frames","866d50",.28f,oakTex,.065f);
        var deep=M("interior dark long timber bands","5a5041",.19f,oakTex,.045f);
        var iron=M("iron oxide eucalyptus steel","485e55",.25f,lime,.11f);
        var powder=M("calm green drawer faces","657a68",.26f,lime,.11f);
        var curb=M("continuous fleck across gray hearthstone","8c8a78",.25f,lime,.12f);
        var ink=M("near black drawing marks","424b45",.19f);
        var oxide=M("red frame memory only on far test panel","86483b",.26f,lime,.08f);
        var glass=M("old clear glass nearly invisible","b9cec5",.42f);
        glass.color=new Color(.62f,.73f,.67f,.055f);glass.SetFloat("_Mode",2);glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        glass.SetInt("_ZWrite",0);glass.EnableKeyword("_ALPHABLEND_ON");glass.SetOverrideTag("RenderType","Transparent");glass.renderQueue=3000;
        var sky=new Material(Shader.Find("Unlit/Texture")){mainTexture=skyTex};AssetDatabase.CreateAsset(sky,Dir+"/Court curved-sky backing.mat");
        Material trim=deep;

        // Taller court opening stays to the left, in a different plane than the lower row of light.
        // The model and lamp silhouette should have a quiet, broad return wall behind, not a grid of bars.
        void North(string n,float x0,float x1,float y0,float y1,Material m,float z=48.85f,float d=3.42f,bool cast=true)
          =>B(n,shell,(x0+x1)/2,(y0+y1)/2,z,x1-x0,y1-y0,d,m,cast);
        North("Back wall western bearing mass, false frame removed",-49,-40.8f,-9.74f,45.9f,mortar);
        North("The lower court window comes behind the sunlit wall",-14.0f,37.1f,-9.74f,8.45f,plaster);
        North("Solid plinth under the tall daylight opening",-40.8f,-14f,-9.74f,5.70f,plaster);
        North("Quiet stone pier between the two different window levels",-14.1f,1.45f,8.44f,45.9f,plaster);
        North("Lime band above the lower court view",1.44f,34.24f,27.52f,45.9f,warm);
        North("East reveal ends at a stopped plaster return",34.24f,43.4f,8.43f,45.9f,mortar);
        North("Wide heavy head behind the old lamp", -40.83f,-14.02f,37.60f,45.9f,warm);
        North("Tall limestone sill opens fully on one bay",-40.81f,-14.01f,5.59f,6.14f,warm,47.59f,5.3f);
        North("Lower court window's bevel stone stool",1.44f,34.25f,8.33f,8.83f,warm,47.58f,5.22f);
        North("Painted oak meeting rail crossing only two far panes",-40.8f,-14.0f,19.45f,20.05f,iron,48.39f,1.7f);
        North("Deep giant window meeting stile behind lamp",-28.92f,-28.16f,6.15f,37.58f,iron,48.36f,1.3f);
        North("Only one lower window mullion",21.71f,22.13f,8.84f,27.55f,iron,48.30f,1.3f);
        North("Tall exterior glazing does not fill as a bright board",-40.74f,-14.07f,6.16f,37.53f,glass,49.24f,.035f,false);
        North("Lower clear panel in its larger masonry throat",1.49f,34.21f,8.83f,27.50f,glass,49.27f,.03f,false);
        foreach(float x in new[]{-40.7f,-13.99f,1.52f,34.16f})
           North("Cut inner sash narrower than the stone jamb",x-.24f,x+.24f,8.48f,x<-10?37.6f:27.55f,iron,47.15f,1.79f);
        B("High west bay roof line runs only above the tall opening",shell,-27,43,43,29.8f,.53f,16.6f,oily,true);

        // The annex is actual geometry, set back 20–70 meters, so it slides independently of both openings.
        B("Bright sky far beyond the roof line",annex,0,49,124,217,121,.23f,sky);
        B("Day court floor slab well outside the protective sash",annex,-1,-8.65f,75,105,1.73f,53,curb);
        B("Other workshop's splayed opposite wall in sun",annex,-23,7.7f,84,58,32.7f,2.65f,brickFacing);
        B("Other workshop lower service range ends beneath a rooftop terrace",annex,25,3.3f,74.8f,50.2f,24,2.40f,warm);
        B("Opposite parapet cap has physical projection",annex,-23,24.4f,83.39f,58.6f,.58f,3.47f,warm);
        B("Low terrace parapet, another distance tier",annex,24.7f,15.72f,74.21f,50.6f,.67f,3.15f,mortar);
        B("Cool roof plane behind the shallow south range",annex,21,15.24f,87.7f,54,.53f,26.85f,shadow);
        B("Raised seminar range further back steps behind both workshop volumes",annex,12.1f,21.4f,103.8f,41.1f,33.5f,5.25f,plaster);
        B("Narrow 2nd-storey dark setback keeps silhouette against sky",annex,7.9f,27.54f,100.98f,30.0f,6.3f,.74f,iron);
        B("Limestone canopy over setback",annex,7.9f,31.40f,100.05f,32.2f,.49f,4.1f,warm);
        var outerRoof=B("Distant shallow warm folded roof",annex,12.1f,38.25f,105.5f,43.4f,.53f,15.8f,curb);
        outerRoof.rotation=Quaternion.Euler(-9.3f,0,0);
        foreach(var duo in new[]{(-34.9f,12.1f),(-18.6f,12.1f),(11.8f,13.4f)}){
           float x=duo.Item1,ww=duo.Item2,z=x<0?82.47f:73.45f;
           B("Recessed opaque window beyond the primary sash",annex,x,8.24f,z,ww,11.3f,.18f,shadow);
           B("Real warm return on bottom of opposite court recess",annex,x,2.51f,z-.63f,ww+.70f,.64f,1.79f,plaster);
           B("Deep inset's vertical return narrows one distant opening",annex,x-ww*.38f,8.17f,z-.456f,.36f,11.12f,1.12f,warm);
        }
        B("Low transverse retaining wall leaves sky above",annex,57.2f,4.5f,24.8f,2.22f,26.0f,88.7f,mortar);
        B("Narrow outer window carved into side service range",annex,55.99f,10.02f,9.49f,.45f,7.0f,13.4f,shadow);
        B("Worn side court coping catches afternoon light",annex,56.7f,17.6f,22,3.25f,.64f,89.4f,warm);
        B("The distant wall behind the real east roof has a sunlight gradient",annex,116f,48,14,1.0f,133,263,sky);
        B("Long linen-like pale gable behind the east bay",annex,82.5f,19.6f,4.8f,2.9f,43.0f,41.7f,warm);
        var eastRoof=B("Tiled eave climbs decisively behind the dark court",annex,87.9f,41.9f,4.8f,15.1f,.82f,43.1f,curb);
        eastRoof.rotation=Quaternion.Euler(0,0,-11.9f);
        B("Set back darker slit in the outer facade beneath its own roof",annex,80.95f,32.0f,-4.1f,.19f,7.4f,17.8f,shadow);
        B("Upper fascia silhouettes against sky beyond",annex,78.25f,43.33f,4.8f,.52f,1.13f,43.7f,oily);
        B("Outside lightwell corner occludes part of the taller facade",annex,68.1f,10.8f,34.7f,3.19f,34.5f,10.3f,brickFacing);
        B("Long brow shades that outer brick to upper right",annex,66.8f,28.1f,34.7f,5.1f,.70f,10.62f,warm);

        // The eastern wall forms a proper inhabited side bay. It is far outside the player-sized reachable mat.
        void East(string n,float z0,float z1,float y0,float y1,Material m,float x=41.7f,float d=3.44f,bool cast=true)
          =>B(n,shell,x,(y0+y1)/2,(z0+z1)/2,d,y1-y0,z1-z0,m,cast);
        East("South solid side wall protects the paper display", -48,-4.35f,-9.75f,45.20f,shadow);
        East("Low sill below open side workbench", -4.35f,31.6f,-9.75f,-1.25f,mortar);
        East("Wide bay top masonry head returns completely into outer room",-4.35f,31.6f,23.1f,29.55f,warm);
        East("Far corner is deeper than the side-wall window",31.58f,49.62f,-9.75f,45.2f,plaster);
        East("Upper clerestory from late day angle, nonuniform width",-4.35f,3.4f,29.55f,45.2f,shadow);
        East("Chalked east wall terminates before clerestory length",22.0f,31.58f,29.55f,45.2f,shadow);
        East("The east bay becomes solid where the roof really bears",3.37f,22.0f,42.26f,45.2f,warm);
        East("Single ash frame near the forward view",13.20f,14.16f,-1.25f,23.12f,oily,40.01f,2.47f);
        East("Original view blocked by old wall now has a true second opening",3.42f,21.96f,29.57f,42.21f,glass,42f,.028f,false);
        East("Projected north wall coat above stairs",29.87f,31.43f,-1.25f,23.15f,mortar,39.62f,2.67f);
        East("Outer side sill is at a distant real elevation", -4.35f,31.57f,-1.45f,-1.04f,warm,40.21f,4.91f);
        East("Workshop side bay frame shadow along actual soffit",-4.35f,31.6f,22.92f,23.37f,deep,40.45f,2.85f);
        East("Inside side gallery flooring in solid oak", -4.35f,31.59f,-4.78f,-4.2f,oily,45.83f,12.55f);
        East("Side bay rear pilaster near actual daylight", -.27f,.79f,-4.22f,29.56f,warm,53.64f,2.6f);
        East("Old lower workshop floor trim enters the turn",-44,49,-9.52f,-9.18f,deep,39.88f,1.50f);
        East("Side enclosure wide drawing cabinet recess", 19.50f,35.64f,-4.13f,11.41f,shadow,50.78f,1.35f);
        East("Actual low bench faces below the light court", 1.64f,28.50f,-4.17f,-.67f,powder,48.97f,3.87f);
        East("Solid wood side workspace sits below gallery light",1.21f,28.9f,-.67f,-.17f,oily,48.51f,4.93f);
        foreach(var p in new[]{(2.1f,9.1f),(9.4f,19.1f),(19.4f,28.1f)}){
            East("Enclosing room fitted drawers with depth not stripes",p.Item1,p.Item2,-3.83f,-.91f,iron,46.92f,.29f);
            East("Drawer recessed walnut handhold",(p.Item1+p.Item2)/2-.78f,(p.Item1+p.Item2)/2+.78f,-1.92f,-1.64f,deep,46.69f,.30f);
        }
        // The only large human trace is a folded proof print with the original silhouette, set back under the light.
        var proof=T("hand identified previous workshop section",768,896,(u,v)=>{
            float edge=Mathf.Pow(Mathf.Max(Mathf.Abs(2*u-1),Mathf.Abs(2*v-1)),4);
            var c=Color.Lerp(H("e5d4ae"),H("d1ba93"),edge*.43f);c*=.935f+Mathf.PerlinNoise(u*17,v*21)*.083f;
            float Lin(float x,float y,float a,float b,float h=.0042f){
               var d=new Vector2(a-x,b-y);var p=new Vector2(u-x,v-y);return 1-Mathf.SmoothStep(0,1,(p-d*Mathf.Clamp01(Vector2.Dot(p,d)/d.sqrMagnitude)).magnitude/h);
            }
            float m=0;
            void A(float x,float y,float a,float b){m=Mathf.Max(m,Lin(x,y,a,b));}
            A(.15f,.31f,.85f,.31f);A(.15f,.31f,.15f,.72f);A(.15f,.72f,.44f,.72f);A(.44f,.72f,.69f,.84f);A(.69f,.84f,.74f,.73f);A(.74f,.73f,.85f,.73f);
            A(.85f,.73f,.85f,.31f);A(.15f,.38f,.85f,.38f);A(.15f,.67f,.85f,.67f);
            A(.25f,.57f,.40f,.57f);A(.25f,.49f,.40f,.49f);A(.25f,.49f,.25f,.57f);A(.40f,.49f,.40f,.57f);
            A(.59f,.41f,.75f,.41f);A(.59f,.59f,.75f,.59f);A(.59f,.41f,.59f,.59f);A(.75f,.41f,.75f,.59f);
            for(int i=0;i<16;i++){float x=.15f+i*.045f;A(x,.24f,x,.248f+(i%5==0?.016f:0));}
            A(.142f,.252f,.847f,.252f);
            float red=Mathf.Max(Mathf.Max(Lin(.460f,.383f,.460f,.576f,.006f),Lin(.545f,.383f,.545f,.576f,.006f)),Lin(.460f,.576f,.545f,.576f,.006f));
            return Color.Lerp(Color.Lerp(c,H("627269"),m*.70f),H("8d4d38"),red*.81f);
        },TextureWrapMode.Clamp);
        var paper=M("faded tracing on large side drafting table","ffffff",.19f,proof,.12f);
        var draw=B("Old pinned workshop section with real corners",interior,49.49f,7.78f,22.22f,11.75f,13.63f,.11f,paper);
        draw.rotation=Quaternion.Euler(-6, -90, -2);
        East("Real board behind the drawn section",15.7f,28.7f,1.15f,14.7f,deep,49.83f,.53f);
        East("Oak cap that stands proud of the drawing paper",15.61f,28.77f,14.66f,15.03f,oily,49.64f,.83f);
        East("Rough paper rolls bench strip never competes with the model",6.74f,16.55f,-.14f,.04f,oily,48.2f,2.02f);

        // Thin plates follow the roof height change; a pair of timber purlins frames sky, not a repeated white grid.
        B("Opposite workroom lime west wall dark but not flat",shell,-47.54f,15.34f,1.70f,2.21f,50.23f,100.7f,shadow,true);
        B("Wide recessed secondary plaster chimney breast on the west wall",shell,-45.77f,13.2f,1.17f,2.87f,43.89f,29.60f,plaster);
        B("Old wood base at lower workshop elevation",shell,-45.68f,-7.36f,2.64f,1.99f,4.39f,97.10f,iron);
        foreach(float z in new[]{-16.9f,17.23f}) {
            B("One of only two west structural pilasters",shell,-43.89f,13.67f,z,3.74f,47.34f,3.84f,mortar,true);
            B("Soft oak casting from the west pilaster lower footing",shell,-43.93f,-5.12f,z,4.50f,9.12f,4.08f,deep);
        }
        B("Fine border of shadow below the larger plaster range",shell,-44.13f,10.21f,-.11f,.92f,.46f,35.54f,iron);
        B("Broad framed west dado gives soft reflected color",shell,-44.96f,3.99f,-.11f,.76f,12.01f,34.36f,mortar);
        B("West lower wall feathered edge visible beside horizon",shell,-44.46f,-.71f,-.14f,1.30f,.81f,34.6f,warm);
        B("Roof flat from one side then lifted on the east",shell,-13.2f,43.78f,1.1f,70.10f,.92f,95,shadow,true);
        var raised=B("Different roof slope over the daylight bay",shell,34.00f,47.66f,.21f,33.22f,1.04f,98.42f,warm,true);
        raised.rotation=Quaternion.Euler(0,0,14.5f);
        B("Upper roof connection to daylight",shell,19.8f,44.45f,.3f,3.29f,1.88f,98.42f,deep,true);
        foreach(float z in new[]{-24.14f,7.90f,40.27f}) {
            Girder("Sparse old roof tie, one span then open sky zone",shell,W(-46.53f,42.42f,z),W(20.07f,42.42f,z),2.23f,1.07f,deep);
            Girder("Thin lit lower lip on each wide roof span",shell,W(-46.62f,41.88f,z-.55f),W(20.08f,41.88f,z-.55f),.16f,.14f,oily);
        }
        Girder("Single raising post where two roof levels meet",shell,W(20.33f,42.53f,-46.6f),W(20.33f,42.53f,47.83f),.94f,1.57f,deep);
        B("Only translucent high clerestory under change of roof plane",shell,17.57f,45.18f,.23f,.054f,1.13f,97.1f,glass);

        // Add a legible surface and lighting destination to the EAST, not a light on the camera.
        Spot("Cool courtyard gives shape to dark side of the native model",day,W(-24.28f,26.8f,41.94f),W(-5.3f,1.4f,3.16f),"e7ead4",1.04f,61,53,31,false);
        Spot("Raked warm return across real masonry side depth",day,W(45.4f,18.64f,31.03f),W(43.19f,2.74f,5.38f),"fff0c7",2.16f,61,59,27,false);
        Spot("Bench below the recessed side drawing catches only local quiet daylight",day,W(51.77f,15.69f,10.71f),W(48.37f,5.38f,21.1f),"eee4c8",1.52f,31,51,23,false);
        Spot("Morning light motivates a warm rim on the model and card peel",day,W(9.83f,11.03f,-7.7f),W(0.2f,4.51f,-3.8f),"ffe0ac",.79f,23,58,34,false);
        Spot("High court brings lower untouched floor and wall into reflected daylight",day,W(-19.17f,17.21f,21.93f),W(-43.5f,5.68f,-4.22f),"d6e4c8",1.07f,47,70,36,false);
        Spot("Real sunlight on annexe opposed to graphite scale model",day,W(-37.38f,42.59f,72.64f),W(0,14.17f,100.93f),"fff0c8",2.12f,81,80,42,false);

        Need(court.GetComponentsInChildren<Renderer>(true).All(x=>x.sharedMaterials.All(m=>m&&m.name!="Default-Material")),"new view has no default materials");
        Physics.SyncTransforms();
        Need(before.SequenceEqual(colliders.Select(Sig))&&s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Count()==before.Length,
             "art pass cannot change collision identity, bounds, layers, or active state");
        Need(source.SequenceEqual(q.exactStudio.GetComponentsInChildren<MeshFilter>(true).Select(o=>o.sharedMesh)),"1:1 returned model geometry remains exact");
        Need(lampPos==lamp.position&&lampMesh.SequenceEqual(lamp.GetComponentsInChildren<MeshFilter>(true).Select(o=>o.sharedMesh)),"towering same-scale lamp unchanged");
        File.WriteAllText(Path.Combine(qa,"suncourt-seal.txt"),$"{before.Length} scene collider signatures untouched; {disabled.Length} outer shell renderers replaced. {court.GetComponentsInChildren<Renderer>(true).Length} new renderers have authored materials; no added colliders. Existing copied workshop ({source.Length} mesh references) and the same seven 50:1 lamp meshes and pose unchanged. Two portal openings lead to full outside volumetric context, no fake portal or new traversable path.\n");
        EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save the isolated daylight workshop");AssetDatabase.SaveAssets();EditorApplication.Exit(0);
      } catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
    }
}
