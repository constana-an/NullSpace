using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityWorkbenchBuild
{
    const string Dir="Assets/ModelCityBeyond";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    static Color Hex(string hex){if(!ColorUtility.TryParseHtmlString("#"+hex,out var c))throw new Exception(hex);return c;}
    static Material M(string tag,string hex,float gloss=.24f,Texture2D tex=null,string emission=null){
        string path=Dir+"/P2 "+tag+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
        m.color=Hex(hex);m.SetFloat("_Glossiness",gloss);m.mainTexture=tex;
        if(emission!=null){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(emission));}
        EditorUtility.SetDirty(m);return m;
    }
    static Texture2D Tex(string name, int size, Func<int,int,float> draw){
        var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"/P2 "+name+".asset");
        if(existing)return existing;
        var t=new Texture2D(size,size,TextureFormat.RGB24,true,false);
        t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.anisoLevel=8;
        var pix=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            var q=(byte)Mathf.Clamp(255f*draw(x,y),0,255);
            pix[y*size+x]=new Color32(q,q,q,255);
        }
        t.SetPixels32(pix);t.Apply(true);AssetDatabase.CreateAsset(t,Dir+"/P2 "+name+".asset");return t;
    }
    static Transform Group(string tag,Transform p,Vector3 loc){
        var o=new GameObject(tag);o.layer=p.gameObject.layer;o.transform.SetParent(p);
        o.transform.position=loc;return o.transform;
    }
    static Transform Shape(string tag,Transform p,Vector3 pos,Vector3 dims,Material m,bool shadows=true,PrimitiveType type=PrimitiveType.Cube){
        var o=GameObject.CreatePrimitive(type);o.name=tag;o.layer=p.gameObject.layer;
        o.transform.SetParent(p);o.transform.position=pos;o.transform.localScale=dims;
        var r=o.GetComponent<Renderer>();r.sharedMaterial=m;
        r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;
        UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        return o.transform;
    }
    static Transform B(string n,Transform p,float x,float y,float z,float a,float b,float c,Material m,bool shadow=true)=>
        Shape(n,p,W(x,y,z),V(a,b,c),m,shadow);
    static void Bar(string n,Transform p,Vector3 a,Vector3 b,float width,float depth,Material m,bool shadow=true){
        var t=Shape(n,p,(a+b)/2,V(width,Vector3.Distance(a,b),depth),m,shadow);
        t.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
    }
    static MeshRenderer Pick(Transform p,string name)=>p.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name==name);
    static void Need(bool result,string label){if(!result)throw new Exception(label);}
    static string Seal(Collider o)=>FormattableString.Invariant($"{o.name}|{o.GetInstanceID()}|{o.enabled}|{o.gameObject.activeInHierarchy}|{o.bounds.min:F5}|{o.bounds.max:F5}|{o.transform.rotation:F6}");
    public static void Prepare()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        try{
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var q=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityBeyond>(true)).Single();
            var previous=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Collider>(true)).ToArray();
            Physics.SyncTransforms();var collision=previous.Select(Seal).ToArray();
            var world=q.exactStudio.parent;
            var exterior=Group("P2 / an actual second architect's workroom",world,W(0,0,0));
            Need(!world.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="P2 / revealed wall" ),"use original P1, not an appended P2 scene");
            var rng=new System.Random(507);
            var pulp=Tex("pressed stock fibres",256,(x,y)=>.91f+.055f*Mathf.PerlinNoise(x*.10f,y*.48f)+(float)rng.NextDouble()*.03f);
            var grain=Tex("long oak grain",256,(x,y)=>.85f+.12f*Mathf.PerlinNoise(x*.018f,y*.135f)+.024f*Mathf.Sin(y*.68f+x*.014f));
            var pad=Tex("mat wear from the tool path",512,(x,y)=>.79f+.13f*Mathf.PerlinNoise(x*.012f,y*.013f)+.045f*Mathf.PerlinNoise(x*.43f,y*.43f)+.015f*Mathf.Sin(y*.8f+x*.38f));
            var matte=M("working green linoleum","466962",.16f,pad);
            var ivory=M("model pressed ivory chipboard","cdb68e",.19f,pulp);
            var manila=M("cut board fibres","ac835a",.10f,pulp);
            var darkCut=M("compressed card lamination","624832",.14f,grain);
            var brown=M("oiled studio oak","8e6647",.27f,grain);
            var ox=M("red oxide timber","913f32",.28f,pulp);
            var shade=M("workroom desaturated slate","48595a",.28f,pulp);
            var under=M("workroom deep teal recess","314749",.22f);
            var iron=M("blackened bronze window","374342",.33f);
            var brass=M("drafting scale aged brass","a87d50",.31f,grain);
            var mark=M("erased registration pigment","6f8881",.14f);
            var cleanPaper=M("drawings translucent parchment","c9c3a4",.08f,pulp);
            var ink=M("workroom marked survey ink","616b65",.12f);
            var cloud=M("thick sunlit glass","a5beaf",.11f,null,"647a79");
            var skyTint=M("distant clerestory light","8faab3",.10f,null,"809b9d");

            foreach(var r in world.Cast<Transform>().SelectMany(g=>g==q.exactStudio?Array.Empty<MeshRenderer>():g.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>!r.transform.IsChildOf(exterior))){
                if(new[]{"Mat actual grid","Mat transverse datum","The outer desk has","One strip of real","Actual larger workbench legs","Far atelier lower cabinet","Outer window posts","Outer window hem","Large frosted","Containing room east","Large pale card","Outer vertical window","Lower shelf behind","Wide open end"}.Any(k=>r.name.StartsWith(k,StringComparison.Ordinal)))r.enabled=false;
            }
            q.mat.GetComponent<Renderer>().sharedMaterial=matte;

            // Exposed model flank. Preserve the P1 solid wall collider: this is a glazed architectural cutaway, not another doorway.
            var flank=Pick(q.exactStudio,"Returned studio / left cheek beneath the original jamb");
            var actualWest=q.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Single(t=>t.name.EndsWith("StudioSouth_L",StringComparison.Ordinal));
            var fb=flank.bounds;fb.Encapsulate(actualWest.bounds);flank.enabled=false;actualWest.enabled=false;
            float face=fb.min.z+0.01f-180,top=fb.max.y-4.20f,bottom=fb.min.y-4.20f;
            float left=fb.min.x-230,right=fb.max.x-230;
            float escL=-7.38f,escR=-3.12f,escBottom=.61f,escTop=2.82f;
            Need(left<escL&&right>escR&&top>escTop&&bottom<escBottom,"P1 removed board bounds differ: "+fb);
            Transform detail=Group("P2 / revealed wall",exterior,W(0,0,0));
            void Cut(string name,float a,float b,float lo,float hi){
                Shape(name,detail,W((a+b)/2,(lo+hi)/2,fb.center.z-180),V(b-a,hi-lo,fb.size.z),ivory);
            }
            Cut("Model card below cut section",left,right,bottom,escBottom);
            Cut("Model card above cut section",left,right,escTop,top);
            Cut("Model card on left",left,escL,escBottom,escTop);
            Cut("Model card toward the real red door",escR,right,escBottom,escTop);
            Pick(q.exactStudio,"Returned studio / south panel ends at existing right jamb").sharedMaterial=ivory;
            Pick(q.exactStudio,"Returned studio / original card continues above the cut").sharedMaterial=ivory;
            for(int i=0;i<4;i++){
                float h=escBottom+i*.055f;
                B("Laminated open edge of removable cutaway",detail,(escL+escR)*.5f,h,face-.115f,escR-escL+.19f,.042f,.44f,i%2==0?manila:darkCut,false);
            }
            foreach(float x in new[]{escL,escR})
                B("Knife-cut timber end with rounded paper bevel",detail,x,(escBottom+escTop)/2,face-.052f,.126f,escTop-escBottom+.10f,.22f,manila);
            B("Square timber head over model's raked section",detail,(escL+escR)/2,escTop,face-.13f,escR-escL+.18f,.127f,.31f,darkCut);
            var glass=M("Removable cutaway protective pane","97b7ba",.42f);
            glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite",0);glass.SetFloat("_Mode",2f);glass.EnableKeyword("_ALPHABLEND_ON");
            glass.SetOverrideTag("RenderType","Transparent");glass.renderQueue=3000;
            glass.color=new Color(.55f,.68f,.70f,.073f);
            B("Non-traversable removable museum pane",detail,(escL+escR)/2,(escBottom+escTop)/2,face+.035f,
              escR-escL-.11f,escTop-escBottom-.10f,.035f,glass,false);
            // Turn the corner and see the side of the same interior, rather than a second empty wall.
            var west=Pick(q.exactStudio,"SM_MC_L0_StudioWest");
            Bounds side=west.bounds;west.enabled=false;
            float nearZ=side.min.z-180,farZ=side.max.z-180,wx=side.center.x-230;
            float cutLow=1.19f,cutHigh=3.59f,front=nearZ+2.0f,back=farZ-2.15f;
            Need(back-front>3f&&side.max.y-4.2f>cutHigh,"west cut must preserve the scale-model corner: "+side);
            void SideStock(string n,float z1,float z2,float y1,float y2,Material m){
               B(n,detail,wx,(y1+y2)/2,(z1+z2)/2,side.size.x,y2-y1,z2-z1,m);
            }
            float ys=side.min.y-4.2f,ye=side.max.y-4.2f;
            SideStock("West model side / deep lower paper cheek",nearZ,farZ,ys,cutLow,ivory);
            SideStock("West model side / intact upper card above cutaway",nearZ,farZ,cutHigh,ye,ivory);
            SideStock("West model side / square corner of original exterior",nearZ,front,cutLow,cutHigh,ivory);
            SideStock("West model side / original stock beyond section",back,farZ,cutLow,cutHigh,ivory);
            foreach(float z in new[]{front,back}){
                B("West exposed cross grain on the knife edge",detail,wx-.11f,(cutLow+cutHigh)/2,z,.21f,cutHigh-cutLow,.12f,manila);
            }
            B("Long shallow serrated section sill",detail,wx-.115f,cutLow,(front+back)/2,.28f,.086f,back-front+.12f,darkCut);
            B("Only the glass closes the upper model aperture",detail,wx+.014f,(cutLow+cutHigh)/2,(front+back)/2,.025f,cutHigh-cutLow-.08f,back-front-.07f,glass,false);
            B("Section line under the model eave",detail,wx-.20f,ye-.16f,(nearZ+farZ)/2,.31f,.12f,farZ-nearZ,brown);
            // Fine compression stripes on the scale model, not grooves drawn across the entire facade.
            foreach(float x in new[]{-8.65f,-2.66f,1.56f,7.92f})
                B("Fine scar at laminated panel joint",detail,x,(bottom+top)*.5f,face-.014f,.038f,top-bottom-.24f,.034f,manila,false);
            B("Proud roof-edge chipboard cut under sun",detail,.05f,top+.045f,face-.225f,18.35f,.19f,.46f,darkCut);
            B("Pale removable card roof finish edge",detail,.05f,top+.174f,face-.22f,18.27f,.078f,.44f,manila);
            B("Dark taped vertical registration corner",detail,left-.021f,(bottom+top)*.5f,face-.025f,.23f,top-bottom,.18f,brown,false);
            B("Outside oxide sash stays behind real hinge swing",detail,-1.62f,2.58f,face-.21f,2.04f,.147f,.31f,ox);
            foreach(float x in new[]{-2.59f,-.65f}) B("Red pencil-scale outside door casing",detail,x,1.30f,face-.21f,.125f,2.55f,.29f,ox);
            // The cut-off piece lies where it was put down; it is visually separate from the threshold.
            var leaf=B("The matching discarded manila cut-out rests beside the red door",detail,-5.6f,-.168f,-6.94f,4.13f,.13f,2.01f,manila);
            leaf.rotation=Quaternion.Euler(0,8,0);
            for(int i=0;i<3;i++){
                var strip=B("Hand-cut cardboard laminate stripe",detail,-5.6f,-.214f+i*.038f,-6.94f,4.17f,.010f,2.04f,i==1?darkCut:ivory,false);
                strip.rotation=leaf.rotation;
            }

            // Full-size installation: first an annotated sheet and registration rule, then an actual oak bench under the mat.
            for(int i=0;i<4;i++){
                var sheet=B("Actual layers beneath the giant site tracing",exterior,-7.3f,-.228f+i*.014f,-11.12f,13.94f,.013f,7.26f,i%2==0?cleanPaper:manila,false);
                sheet.rotation=Quaternion.Euler(0,4f-i*1.1f,0);
            }
            void Draw(Vector2 a,Vector2 b,float wid=.045f,Material mat=null){
                var u=W(a.x,-.176f,a.y);var v=W(b.x,-.176f,b.y);
                var line=Shape("A truly flat ink stroke on the drafted paper",exterior,(u+v)*.5f,V(wid,.0011f,Vector3.Distance(u,v)),mat??ink,false);
                line.rotation=Quaternion.LookRotation(v-u);
            }
            foreach(float x in new[]{-11.7f,-9.3f,-6.5f,-1.5f}){
                Draw(new Vector2(x,-13.83f),new Vector2(x,-8.61f));
                Draw(new Vector2(x-.11f,-13.59f),new Vector2(x+.11f,-13.59f));
            }
            Vector2[] plan={new Vector2(-11.7f,-12.8f),new Vector2(-1.5f,-12.8f),new Vector2(-1.5f,-9.15f),new Vector2(-11.7f,-9.15f),new Vector2(-11.7f,-12.8f)};
            for(int i=0;i<4;i++)Draw(plan[i],plan[i+1],.085f);
            Draw(new Vector2(-9.29f,-10.25f),new Vector2(-6.52f,-10.25f),.12f,ox);
            Draw(new Vector2(-8.6f,-10.25f),new Vector2(-8.6f,-11.93f),.12f,ox);
            Draw(new Vector2(-8.6f,-11.93f),new Vector2(-5.7f,-11.93f),.12f,ox);
            Draw(new Vector2(-12.41f,-13.55f),new Vector2(-2.1f,-13.55f));
            for(int i=0;i<=41;i++){
                float px=-18.25f+i*.85f;float len=i%5==0?.42f:.17f;
                B("Faded half and full matt work marks",exterior,px,-.2385f,-15.85f+len/2,.038f,.0028f,len,mark,false);
            }
            foreach(float x in new[]{-17.8f,-14.2f,-10.6f,-7f,-3.4f,.2f,3.8f,7.4f,11,14.6f,18.2f})
                B("Wide spaced mat registration",exterior,x,-.2384f,.30f,.023f,.0025f,26.15f,mark,false);
            foreach(float z in new[]{-13.95f,-10.08f,-6.2f,-2.3f,1.6f,5.5f,9.4f,13.3f})
                B("Wide spaced mat cross registration",exterior,.38f,-.2383f,z,38.6f,.0025f,.023f,mark,false);

            // The mat is placed onto one long workbench; underlayers carry the direction back out into the surrounding room.
            B("Massive enclosing desk top",exterior,-1.3f,-.59f,2.80f,55.5f,.45f,40.58f,brown);
            B("Deep desk front apron",exterior,-1.3f,-1.59f,-16.94f,55.5f,1.76f,.79f,darkCut);
            B("Desk rounded rubbed front nosing",exterior,-1.3f,-.525f,-17.51f,55.56f,.17f,.44f,manila,false);
            B("Long low cut mark under bench edge",exterior,-1.3f,-.86f,-17.37f,55.35f,.052f,.09f,ivory,false);
            foreach(float x in new[]{-25.6f,18.9f})foreach(float z in new[]{-15.4f,18.75f}){
                B("True long bench legs",exterior,x,-5.46f,z,2.8f,8.69f,2.41f,brown);
                B("Large wedged stance on the floor",exterior,x,-8.96f,z,3.19f,1.34f,2.85f,darkCut);
            }
            B("Wide window bench is behind the foreground table",exterior,-4.3f,-.51f,41f,69.5f,.59f,13.1f,brown);
            B("Wide oak floor at the lower real scale",exterior,-3.2f,-10.90f,6.6f,99f,2.30f,99f,brown,false);
            B("The right side of the room holds a second workbench",exterior,32f,-4.1f,16f,13.6f,2.8f,63f,darkCut,false);
            B("Right workbench oiled top",exterior,31.5f,-2.47f,16f,14f,.57f,62.7f,brown,false);
            foreach(float x in new[]{-30f,32f}){
                B("Enclosing back wall brick below light",exterior,x,1.5f,47.9f,29f,24.3f,2.4f,shade,false);
                B("Round oak columns tie the containing window to the floor",exterior,x,16.5f,46.35f,1.17f,48f,1.9f,brown,false);
            }
            B("Drafting room horizon sill",exterior,-3,5.9f,47.4f,82,1.85f,2.65f,under,false);
            B("Tall light gets reflected blue along the rear window reveal",exterior,-3,22.3f,49.2f,67,32.5f,.5f,cloud,false);
            B("Clerestory quietly indicates the room has a roof",exterior,-3,38.87f,50f,70,5.15f,.53f,skyTint,false);
            foreach(float x in new[]{-36,-26,-15,-4,7,18,28,33}){
                B("Deep continuous vertical window jamb",exterior,x,22.25f,47.6f,.47f,33f,1.83f,iron,false);
                B("Warm inner wooden jamb",exterior,x-.33f,22.25f,47.28f,.21f,32.4f,1.61f,brown,false);
            }
            foreach(float y in new[]{8.0f,16.4f,25.1f,35.8f})
                B("Window bar leaving a real lane of sun",exterior,-2.5f,y,46.94f,69f,.44f,1.4f,under,false);
            B("Room cornice of the back wall",exterior,-4,43.3f,46.1f,89f,2.47f,3.16f,darkCut,false);
            B("Room ceiling, out of the walkable route",exterior,-3,44.86f,3.2f,90.5f,.85f,95.6f,shade,false);
            B("East wall above cabinets",exterior,42.15f,17.16f,3.2f,.97f,51.0f,95f,shade,false);
            B("West plaster wall in shade",exterior,-47.5f,16.9f,3.2f,.94f,53.61f,95f,under,false);
            foreach(float z in new[]{-7.4f,8.4f,24.7f,40.1f}){
               B("Long dark structural rafter",exterior,-3,42.8f,z,87.6f,1.85f,.93f,darkCut,false);
               B("Window bench face reads its individual panel",exterior,30.5f,-3.46f,z,1.37f,1.38f,11.9f,shade,false);
            }
            B("Solid upper east transom",exterior,41.48f,23.87f,19f,1.15f,2.2f,52f,under,false);
            B("Indoor photograph-like soft bounce along upper glazing",exterior,41.57f,31.3f,24.45f,.26f,12.6f,33.4f,cloud,false);
            foreach(float z in new[]{8.5f,16.5f,24.5f,32.5f,40.5f})
                B("Large east clerestory jamb",exterior,41.14f,31.3f,z,1.1f,13.55f,.40f,iron,false);

            // Forward-facing visual anchor encountered before a player ever turns back: the studio's other drawing bench.
            B("The front wall closes the room outside the door",exterior,-3.10f,17.0f,-44f,91f,55.1f,1.7f,shade,false);
            B("Cabinet-light illuminated board wall",exterior,1f,11.5f,-43.0f,69.8f,33.5f,.44f,under,false);
            B("A storage shelf within the room is low enough to walk past",exterior,.6f,-.65f,-33.0f,63.1f,1.41f,9.23f,brown,false);
            B("Backing on the outer room's wide casting drawings cabinet",exterior,.6f,-6.35f,-35.6f,61.7f,11.17f,5.1f,under,false);
            for(int i=0;i<6;i++){
                float x=-24.32f+i*9.9f;
                B("Actual oak storage panels at the new table's floor height",exterior,x,-6.1f,-32.9f,9.4f,8.7f,.42f,shade,false);
                B("Brass bin pull ties the foreground to the factory furniture",exterior,x,-2.9f,-32.62f,1.05f,.29f,.34f,brass,false);
            }
            B("Freestanding oak easel upper rail",exterior,-4.8f,14.42f,-33.85f,27.75f,.39f,.85f,brown,false);
            B("Northern light washes the central full-size drawing",exterior,-4.8f,7.05f,-33.0f,26.71f,14.2f,.34f,darkCut,false);
            B("Pinned architectural paper under the natural line of sight",exterior,-5.3f,7.18f,-32.75f,21.79f,10.64f,.092f,cleanPaper,false);
            B("A second partly-hidden sheet",exterior,11.12f,6.28f,-32.72f,8.62f,13.14f,.073f,ivory,false);
            B("Drawing bench relief strip",exterior,-4.8f,1.08f,-32.70f,27.55f,.47f,1.2f,brown,false);
            foreach(float xx in new[]{-17.05f,7.14f})
               Bar("The real easel carries the board into the floor",exterior,W(xx,-.41f,-35.0f),W(xx,18.57f,-36.5f),.82f,.40f,brown,false);
            foreach(float x in new[]{-15.25f,-11.3f,-3.5f,3.25f}) B("Faint drawn muntin on the upright drawing",exterior,x,7.44f,-32.69f,.033f,7.29f,.005f,ink,false);
            void Elevation(float ax,float ay,float bx,float by,Material m,float thickness=.079f){
               var a=W(ax,ay,-32.684f);var b=W(bx,by,-32.684f);
               Bar("Actual elevation strokes on the full-size tracing",exterior,a,b,thickness,.006f,m,false);
            }
            Elevation(-14.7f,5.15f,5.65f,5.15f,ink);
            Elevation(-14.7f,5.15f,-14.7f,10.15f,ink);
            Elevation(-14.7f,10.15f,5.65f,10.15f,ink);
            Elevation(5.65f,10.15f,5.65f,5.15f,ink);
            Elevation(-3.1f,5.16f,-3.1f,8.05f,ox,.19f);
            Elevation(-3.1f,8.05f,-.92f,8.05f,ox,.19f);
            Elevation(-.92f,8.05f,-.92f,5.16f,ox,.19f);
            Elevation(-12.81f,6.42f,-6.8f,6.42f,ink);
            Elevation(-6.8f,6.42f,-6.8f,8.3f,ink);
            Elevation(-6.8f,8.3f,-12.81f,8.3f,ink);
            Elevation(-12.81f,8.3f,-12.81f,6.42f,ink);
            for(int i=0;i<22;i++){
               float x=-15.2f+i*.89f;
               Elevation(x,3.94f,x,i%5==0?4.29f:4.08f,ink,.045f);
            }
            B("A thick plan lying unrolled on the lower forward bench",exterior,-15.7f,.13f,-30.54f,13.60f,.079f,4.3f,cleanPaper,false);
            for(int i=0;i<6;i++){
                var t=Shape("End-grain of organized drawing tubes under the arch",exterior,W(20.0f+i*.71f,.35f+(i%2)*.52f,-32.82f),V(.62f,2.6f,.62f),i%3==0?manila:cleanPaper,false,PrimitiveType.Cylinder);
                t.rotation=Quaternion.Euler(90,0,12f*(i%2));
            }
            // Exact opening lamp as a shared object, not a new similar accessory: seven source mesh pieces transformed by 50.
            var sourceLamp=q.exactStudio.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Witness / tabletop lamp at original anchor");
            Vector3 origin=Pick(sourceLamp,"L0 weighted lamp foot").transform.position;
            var parts=sourceLamp.GetComponentsInChildren<MeshRenderer>(true);
            Need(parts.Length==7,"seven source lamp meshes expected; got "+parts.Length);
            var target=Group("Exact P0 lamp on its other workbench, 50x",exterior,W(-29.1f,.20f,36.9f));
            var turn=Quaternion.Euler(0,174,0);
            foreach(var src in parts){
                var dst=Group(src.name+" at the real 50:1 scale",target,target.position+turn*((src.transform.position-origin)*50));
                dst.rotation=turn*src.transform.rotation;dst.localScale=src.transform.lossyScale*50f;
                dst.gameObject.AddComponent<MeshFilter>().sharedMesh=src.GetComponent<MeshFilter>().sharedMesh;
                var lampRenderer=dst.gameObject.AddComponent<MeshRenderer>();
                lampRenderer.sharedMaterials=src.sharedMaterials;
                if(src.name.EndsWith("_warm_diffuser",StringComparison.Ordinal)){
                   lampRenderer.sharedMaterial=M("Visible warm opal inside spun lamp","bfae91",.31f,pulp,"927449");
                   lampRenderer.shadowCastingMode=ShadowCastingMode.Off;
                }
            }
            B("Broad oak board supports the exact lamp base",exterior,-28.9f,-.11f,36.9f,15.55f,.59f,14.31f,brown,false);
            B("Its long cable curves down behind the bench apron",exterior,-32f,-.16f,40.0f,.22f,.24f,10.8f,iron,false);
            var rolled=Shape("Rolled construction tracing on a ledge",exterior,W(14.7f,.31f,1.5f),V(1.03f,3.95f,1.03f),cleanPaper,true,PrimitiveType.Cylinder);
            rolled.rotation=Quaternion.Euler(0,0,88);
            Shape("Compressed brown paper core inside the roll",exterior,W(10.70f,.31f,1.38f),V(.77f,.028f,.77f),darkCut,false,PrimitiveType.Cylinder).rotation=rolled.rotation;
            Bar("Darkened brass ruler lightly catches the track",exterior,W(4.4f,-.14f,-11.22f),W(17.65f,-.14f,-13.54f),.078f,.76f,brass);
            for(int i=0;i<22;i++){
                Vector3 center=Vector3.Lerp(W(4.68f,-.096f,-11.35f),W(17.33f,-.096f,-13.56f),i/22f);
                Bar("Scale-cut ticks on the solid ruler",exterior,center,center+V(.034f,0,i%5==0?.34f:.18f),.018f,.006f,darkCut,false);
            }

            var key=Group("Broad concentrated daylight crossing the outside tabletop",exterior,W(-1.0f,18.0f,3.0f));
            key.rotation=Quaternion.LookRotation(W(-1.59f,.6f,-6.8f)-key.position);
            var keyLight=key.gameObject.AddComponent<Light>();keyLight.type=LightType.Spot;keyLight.range=34;keyLight.spotAngle=68;
            keyLight.innerSpotAngle=32;keyLight.intensity=1.4f;keyLight.color=Hex("ffe0b2");
            keyLight.shadows=LightShadows.Soft;keyLight.shadowStrength=.72f;keyLight.cullingMask=1<<ModelCityBeyond.ArtLayer;
            var fill=Group("Small diffuse warm pool retained inside the open model section",exterior,W(-5.15f,2.72f,-3.96f));
            var fillLight=fill.gameObject.AddComponent<Light>();fillLight.type=LightType.Point;fillLight.range=3.9f;fillLight.intensity=.61f;
            fillLight.color=Hex("ffd5a3");fillLight.cullingMask=1<<ModelCityBeyond.ArtLayer;
            var onward=Group("Daylight on the larger drawing desk beyond the doorway",exterior,W(-23.6f,16.2f,-22.9f));
            onward.rotation=Quaternion.LookRotation(W(-5.7f,6.3f,-33.2f)-onward.position);
            var next=onward.gameObject.AddComponent<Light>();next.type=LightType.Spot;next.range=45;next.spotAngle=73;
            next.innerSpotAngle=35;next.intensity=2.60f;next.color=Hex("ffe2b5");
            next.cullingMask=1<<ModelCityBeyond.ArtLayer;
            Physics.SyncTransforms();
            Need(previous.Select(Seal).SequenceEqual(collision),"unchanged route and collider state required");
            Need(s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Collider>(true)).Count()==previous.Length,"must not add hidden contact hazards");
            File.WriteAllText(Path.Combine(qa,"p2-seal.txt"),
                $"{previous.Length} exact collider identities/transforms/states, zero removed or added. Source P0 same 7 lamp mesh references at 50:1. No changes to camera, player poses, puzzle code, or saved gate logic. The open section is a non-traversable model reveal; the functioning door remains the only crossing.\n");
            EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"could not save v37 candidate");
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p2-prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(75);}
    }
}
