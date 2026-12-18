using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static partial class ModelCityQ056Build
{
    static Material SequenceMaterial(string n,string hex,float metal=0f,float gloss=.20f,string light=null){
       var path=DirectoryPath+"/"+n+".mat";var r=AssetDatabase.LoadAssetAtPath<Material>(path);
       if(!r){r=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(r,path);}
       ColorUtility.TryParseHtmlString("#"+hex,out var c);r.color=c;r.SetFloat("_Metallic",metal);r.SetFloat("_Glossiness",gloss);
       if(light!=null){ColorUtility.TryParseHtmlString("#"+light,out var e);r.EnableKeyword("_EMISSION");r.SetColor("_EmissionColor",e*.13f);}
       EditorUtility.SetDirty(r);return r;
    }
    static Mesh ConeLid(){
       var path=DirectoryPath+"/SunCourt_lamp_profile.asset";
       var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
       if(!m){m=new Mesh();AssetDatabase.CreateAsset(m,path);}
       const int sides=80;
       var rings=new Vector2[]{new Vector2(.125f,.60f),new Vector2(.255f,.573f),new Vector2(.487f,.520f),new Vector2(.756f,.423f),
          new Vector2(1.03f,.282f),new Vector2(1.24f,.125f),new Vector2(1.393f,.01f),new Vector2(1.434f,-.071f),
          new Vector2(1.406f,-.093f),new Vector2(1.36f,-.057f),new Vector2(1.265f,.026f),new Vector2(1.078f,.172f),
          new Vector2(.860f,.305f),new Vector2(.578f,.410f),new Vector2(.313f,.480f),new Vector2(.126f,.492f)};
       var v=new List<Vector3>();
       for(int b=0;b<rings.Length;b++)for(int i=0;i<sides;i++){
         var a=2*Mathf.PI*i/sides;v.Add(P(Mathf.Cos(a)*rings[b].x,rings[b].y,Mathf.Sin(a)*rings[b].x));
       }
       var tris=new List<int>();var rim=new List<int>();var secondary=new List<int>();
       for(int b=0;b<rings.Length-1;b++)for(int i=0;i<sides;i++){
          int j=(i+1)%sides,a0=b*sides+i,a1=b*sides+j;
          (b==6||b==7||b==8?rim:b>=9?secondary:tris).AddRange(new[]{a0,a1,a1+sides,a0,a1+sides,a0+sides});
       }
       m.Clear();m.SetVertices(v);m.subMeshCount=3;m.SetTriangles(tris,0);m.SetTriangles(rim,1);m.SetTriangles(secondary,2);
       m.RecalculateNormals();m.RecalculateBounds();EditorUtility.SetDirty(m);return m;
    }
    static GameObject Disc(string name,Transform g,Vector3 p,Vector3 s,Quaternion r,Material mat){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=name;o.transform.SetParent(g,true);
        o.transform.SetPositionAndRotation(p,r);o.transform.localScale=s;
        o.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }
    static void ApplySequenceDirection(ModelCityQ056 stage,MeshRenderer skin)
    {
       var sun=stage.sun;
       var kind=stage.gameObject.AddComponent<SunCourtExpression>();stage.expression=kind;kind.sun=sun;kind.finalSurface=skin;
       var log=stage.gameObject.AddComponent<SunCourtObservation>();log.study=stage;stage.observation=log;
       var main=sun.lampSpindles.Last();kind.rootHead=main;
       foreach(var r in main.GetComponentsInChildren<Renderer>().Where(a=>a.name.Contains("lower rim")||a.name.Contains("satin collar")||a.name.Contains("undersurface")))r.enabled=false;
       var shell=SequenceMaterial("SC Enamel outer","304452",.49f,.35f);
       var lip=SequenceMaterial("SC Drawn warm rolled edge","9e754d",.45f,.34f);
       var glaze=SequenceMaterial("SC Cream optical shade","c7bba6",.17f,.23f);
       var plate=SequenceMaterial("SC Fixed frosted diffuser","d7c69f",.0f,.16f,"e1bb74");
       var charcoal=SequenceMaterial("SC Deep cut partition","303c46",.02f,.17f);
       var pine=SequenceMaterial("SC Oak folded section","78614c",.02f,.22f);
       var warm=SequenceMaterial("SC Face-lit plaster","bcad92",.02f,.16f);
       var cool=SequenceMaterial("SC Plaster away from light","718389",.09f,.15f);
       var cut=SequenceMaterial("SC Walnut pencil-knife laminate","977b60",.03f,.22f);
       var paper=SequenceMaterial("SC Tracing paper in the well","a9a493",.04f,.14f);
       var depth=SequenceMaterial("SC Underneath the tracing paper","515e63",.00f,.15f);
       var whole=main.parent;
       whole.position+=P(0,0,-1.15f);
       var formerArm=main.GetComponentsInChildren<Renderer>().Single(a=>a.name=="Master arm");
       formerArm.enabled=false;
       var at=main.position+P(-2.39f,-.049f,-.268f);
       var arm=Box("Longer physical arm pulls the lamp into the playable axis",main,(main.position+at)*.5f,P(.207f,(main.position-at).magnitude,.259f),lip,false);
       arm.transform.rotation=Quaternion.FromToRotation(Vector3.up,(at-main.position).normalized);
       var head=new GameObject("Sun Court turned enamel bowl, mounted on the original inclined arm");
       head.transform.SetParent(main,true);head.transform.SetPositionAndRotation(at,Quaternion.Euler(7,0,-11));head.transform.localScale*=1.16f;
       head.AddComponent<MeshFilter>().sharedMesh=ConeLid();
       head.AddComponent<MeshRenderer>().sharedMaterials=new[]{shell,lip,glaze};
       Disc("Opal disc recessed within the true shade thickness",head.transform,at+P(-.025f,-.055f,.0f),P(2.75f,.035f,2.75f),head.transform.rotation,plate);
       Disc("Dark cap fixed to moving bowl",head.transform,at+P(.015f,.531f,.065f),P(.392f,.107f,.396f),head.transform.rotation,lip);
       log.lampWitness=head.transform;
       var bulb=new GameObject("Local optical spill on tracing paper, not a gameplay source");bulb.transform.SetParent(head.transform,true);
       bulb.transform.position=at+P(-.05f,-.12f,.01f);
       bulb.transform.rotation=Quaternion.LookRotation(P(109.14f,.914f,55.57f)-bulb.transform.position,Vector3.up);
       var spot=bulb.AddComponent<Light>();spot.type=LightType.Spot;spot.color=new Color(1,.84f,.63f);spot.range=14f;
       spot.spotAngle=40f;spot.innerSpotAngle=23f;spot.intensity=.23f;spot.shadows=LightShadows.None;
       kind.practical=spot;

       var scene=new GameObject("Sun Court hero composition - render-only mass, material and light").transform;
       var well=GameObject.Find("Well base visible below both ends, never a walking shadow").GetComponent<Renderer>();
       well.sharedMaterial=paper;
       // Keep the valley paper continuous so both moving shadows stay legible.
       Box("Near dark plywood cut as the aperture goes from glass to sunlight",scene,P(109.00f,6.495f,42.77f),P(2.73f,.426f,1.65f),charcoal,false);
       Box("One exposed veneer ribbon catches the near light",scene,P(109.00f,6.300f,42.010f),P(2.67f,.112f,.173f),pine,false);
       Box("Fine raw edge backed by the existing header rather than floating decor",scene,P(109.00f,6.381f,42.036f),P(2.65f,.053f,.146f),cut,false);
       foreach(float x in new[]{107.966f,110.031f}){
           Box("Deep vertical paper return with real layered thickness framing the ramp",scene,P(x,4.605f,42.59f),P(.191f,2.521f,.762f),charcoal,false);
           Box("Warm cut edge toward viewer",scene,P(x,4.605f,42.194f),P(.203f,2.541f,.056f),pine,false);
       }
       // The lower-paper surface still tops at .905. Grooves sit outside the shadow strip.
       foreach(float x in new[]{106.51f,112.74f}) {
          Box("Physical-looking section of the dark paper edge",scene,P(x,.912f,55.91f),P(.160f,.015f,8.63f),cut,false);
          Box("Quiet ink authority line just inside the cut",scene,P(x+(x>109?.129f:-.129f),.911f,55.91f),P(.018f,.009f,8.28f),charcoal,false);
       }
       // On the original apparent glass side, a thin solid lamination makes the nearer framing enclosure readable
       // while retaining the same over-the-rail eye path to the two projected patches.
       var west=GameObject.Find("Open central court west shadow tower").GetComponent<Renderer>();west.sharedMaterial=cool;
       var east=GameObject.Find("Daylit east building with deep cornice").GetComponent<Renderer>();east.sharedMaterial=warm;
       Box("Deep inward-facing window bay behind the far east shoulder",scene,P(113.478f,6.153f,56.82f),P(.106f,2.796f,3.86f),cool,false);
       Box("Raw end-grain below the three recessed sockets",scene,P(113.38f,4.59f,56.83f),P(.145f,.12f,3.97f),pine,false);
       foreach(int i in new[]{0,1,2}){
          var z=55.44f+i*1.28f;float ye=i==1?5.96f:5.80f;
          Box("Deep window reveal receives pencil-dark glazing",scene,P(113.408f,ye,z),P(.056f,1.516f,.75f),charcoal,false);
          foreach(float zz in new[]{z-.405f,z+.405f})
             Box("Turned ply edge at an existing east wall socket",scene,P(113.347f,ye,zz),P(.101f,1.63f,.071f),cut,false);
          Box("Pale narrow sill above the real aperture",scene,P(113.335f,ye-.831f,z),P(.185f,.07f,.926f),warm,false);
       }
       Box("Unfinished west return with lower charcoal ribbon",scene,P(105.690f,2.11f,54.08f),P(.121f,.872f,4.25f),depth,false);
       Box("Exposed paler cut edge on the end of the west card",scene,P(105.689f,5.848f,54.77f),P(.048f,.368f,2.69f),warm,false);
       Box("Safety stanchion seated in the strong shadow near the viewer",scene,P(107.01f,4.93f,51.18f),P(.33f,1.483f,.176f),charcoal,false);
       Box("Selected raking sliver on west foreground trim",scene,P(107.189f,4.954f,51.192f),P(.024f,1.431f,.142f),pine,false);
       // The north bank is a cut through the card model, not a grey wall. Lower paper and upper walking
       // level are both visible. Physical trim runs only outside or below the original bridge collider.
       var sliced=GameObject.Find("Far plinth thick sections support the north gate").GetComponent<Renderer>();
       sliced.sharedMaterial=SequenceMaterial("SC Laminated brown paper at north receiver","97846d",.02f,.13f);
       Box("Pale cut face rises out of lower drawn paper",scene,P(109.810f,1.840f,59.989f),P(8.073f,1.825f,.058f),paper,false);
       Box("Deep seam marks the laminated overlap",scene,P(109.810f,2.762f,59.972f),P(8.058f,.022f,.069f),charcoal,false);
       Box("Thick raw board below the real far threshold",scene,P(109.810f,3.866f,59.970f),P(8.070f,.355f,.109f),cut,false);
       Box("Dark rebate leaves a deliberate shadow below the raw edge",scene,P(109.810f,3.646f,60.012f),P(8.066f,.078f,.151f),charcoal,false);
       Box("Fine pressed top edge belongs to the actual deck only",scene,P(109.810f,4.052f,59.993f),P(8.073f,.036f,.077f),warm,false);
       // No extra rails or protrusions across the usable 1.64m strip. Two narrow cutaways clarify frame to sill.
       foreach(float x in new[]{107.64f,110.36f}){
          Box("Shoe's solid lower frame drops into the laminate, not across the gap",scene,P(x,3.259f,59.929f),P(.134f,1.19f,.10f),charcoal,false);
          Box("Light dust on edge of a genuine plate at far bank",scene,P(x+(x<109?.070f:-.070f),3.268f,59.895f),P(.039f,1.166f,.044f),warm,false);
       }

       // Far portal is a small warm answer framed against the cooler cut, not another glowing feature.
       foreach(float x in new[]{107.77f,110.23f}){
          var shoulder=Box("Thick real-looking prefabricated far reveal",scene,P(x,5.55f,61.62f),P(.115f,2.70f,.61f),cut,false);
          Box("Thin lit optical edge next to frosted red frame",scene,P(x+(x>109?-.062f:.062f),5.55f,61.459f),P(.026f,2.512f,.34f),warm,false);
       }
       Box("Inner portal relief framed under the existing dark canopy",scene,P(109.0f,6.923f,61.63f),P(2.56f,.266f,.655f),charcoal,false);
       Box("Actual paper aperture back plane beyond playable floor",scene,P(109f,5.662f,64.70f),P(2.63f,2.88f,.045f),cool,false);
       foreach(float x in new[]{108.19f,109.81f})
          Box("Measured narrow reflected edge terminates at the real shoe",scene,P(x,4.226f,60.295f),P(.072f,.045f,.29f),lip,false);

       Need(scene.GetComponentsInChildren<Collider>().Length==0&&head.GetComponentsInChildren<Collider>().Length==0,"look pass is render-only");
       AssetDatabase.SaveAssets();
    }
}
