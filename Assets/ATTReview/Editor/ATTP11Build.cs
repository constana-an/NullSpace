using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using static ATT.Route4;
using Obj=UnityEngine.Object;
namespace ATT {
public static class ATTP11Build {
    public static void Release()=>ATTP10Build.Build11();
}
public static partial class ATTP10Build {
    const string LastDir=Root+"P11/",LastScene=Root+"ATT_P11_LastLight.unity";
    static void Loggia(Form f,float width,float height,bool house){
        f.Box(0,height/2,4,width,height,8,house?lime:0xffd8ae);
        for(int i=0;i<3;i++)f.Box(0,height-.25f+i*.17f,4,width+i*.31f,.19f,8+i*.31f,i==0?sand:cream);
        for(int i=-5;i<=5;i++){
            float z=4+i*.77f;
            f.Box(0,height+.18f,z,width+.23f,.15f,.8f,(i&1)==0?tile:0xae482c);
            f.Tube(P(-width*.5f,height+.28f,z),P(width*.5f,height+.28f,z),.085f,0xe18959,0,6);
        }
        for(int i=-1;i<=1;i++){
            float x=i*5.26f;
            f.Set(P(x,0,0));
            f.Box(0,1.1f,-.09f,3.2f,2.2f,.17f,ink);
            f.Bead(P(0,2.19f,-.136f),1.6f,ink);
            f.Ring(P(0,2.19f,-.21f),1.58f,.24f,stone,0,0,180,18,.34f);
            foreach(int s in Both){
                f.Box(s*1.58f,1.07f,-.23f,.29f,2.23f,.33f,cream);
                f.Box(s*.702f,1.12f,-.203f,1.31f,2.25f,.09f,house?teal:blue);
                f.Box(s*.698f,1.5f,-.27f,1.12f,1.15f,.073f,ink);
                f.Box(s*.698f,1.47f,-.34f,.043f,1.13f,.051f,brass);
                f.Bead(P(s*.19f,.82f,-.284f),.083f,brass);
            }
            if(i!=0)Awning(f,house?vermilion:teal);
            else Sun(f,P(0,2.89f,-.31f),.58f);
            Candle(f,P(2.13f,2.39f,-.55f));
            if(i==1)Bistro(f,P(.23f,0,-2.5f));
            Pot(f,P(-2.02f,0,-.88f),.37f,16+i);
        }
        f.Set(O);
        for(float y=5.9f;y<height-1;y+=4){
            for(int i=-2;i<=2;i++)Window(f,i*3.28f,y,i==1?blue:teal,y<7);
            f.Box(0,y-1.34f,-.57f,width+.14f,.26f,1.51f,cream);
            f.Box(0,y-1.47f,-.61f,width+.11f,.078f,1.39f,copper);
            for(int i=-25;i<=25;i++)f.Box(i*.317f,y-.72f,-1.25f,.043f,1.12f,.046f,ink);
            for(int j=0;j<2;j++)f.Box(0,y-.28f-j*.71f,-1.25f,width,.077f,.083f,teal);
            foreach(int s in Both){
                Pot(f,P(s*5.33f,y-1.22f,-.84f),.38f,(int)y+s);
                Plant(f,P(s*6.61f,y-.31f,-1.33f),51+s,75,.91f);
            }
            if(y>9&&y<11)Linen(f,P(5.3f,y-.29f,-1.52f),house);
        }
        foreach(int side in Both){
            f.Set(P(side*width*.5f,0,4),Y(-90*side));
            for(float y=1.94f;y<height-1;y+=4)foreach(int j in Both)Window(f,j*1.96f,y,teal);
        }
        f.Set(O);
        if(!house)return;
        foreach(int s in Both){
            var p=LastLight.Block(s);
            f.Tube(p+Z*4.61f,p-Z*.51f,.17f,teal,1);
            f.Tube(p+Z*4.54f-U*3.15f,p+Z*.48f,.129f,copper,1);
            f.Tube(p+Z*4.54f+U*.86f,p,.046f,ink);
            f.Bead(p,.35f,brass);
            f.Ring(p,.347f,.082f,ink);
            f.Bead(p-Z*.105f,.154f,cream);
            Candle(f,p-Z*.53f);
        }
        // Rooftop clock face, a single brass bell and the ceramic sun from the café.
        f.Set(P(-4.58f,height,2));
        f.Box(0,1.88f,1.65f,4.21f,4,4.24f,cream);
        Sun(f,P(0,2,-.58f),1.55f);
        f.Tube(P(0,2,-.75f),P(.84f,2.44f,-.75f),.084f,ink);
        f.Tube(P(0,2,-.78f),P(0,3.21f,-.78f),.068f,ink);
        foreach(int s in Both)f.Box(s*1.65f,5.1f,.99f,.56f,2.76f,2.88f,lime);
        f.Box(0,3.89f,1,4.45f,.315f,3.48f,stone);
        f.Ring(P(0,6.37f,1),1.65f,.56f,lime,0,0,180,24,2.88f);
        f.Tube(P(0,5.2f,.55f),P(0,6.52f,.55f),.79f,brass,1,16,.37f);
        f.Tube(P(0,6.47f,.55f),P(0,7.94f,.55f),.087f,ink);
        f.Set(O);
    }
    static Material Water11(string name,int kind){
        string path=LastDir+name+".mat";
        var a=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!a){
            a=new Material(AssetDatabase.LoadAssetAtPath<Shader>(LastDir+"Foam.shader"));
            AssetDatabase.CreateAsset(a,path);
        }
        a.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
        a.SetFloat("_Kind",kind);EditorUtility.SetDirty(a);return a;
    }
    public static void Build11(){
        var list=EditorBuildSettings.scenes.Select(s=>s.path).ToArray();
        var scene=EditorSceneManager.OpenScene(Path);
        if(!EditorSceneManager.SaveScene(scene,LastScene))throw new Exception(LastScene);
        var h=Obj.FindFirstObjectByType<Harbour>();
        var p=h.stage;c=p.coast.west.chapter;
        var k=c.lastLight=new GameObject("B14 | Last light").AddComponent<LastLight>();
        var root=h.city.transform;
        library.Clear();tris=0;surface=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Littoral.mat");
        int cut=0;
        foreach(var t in root.Cast<Transform>().ToArray()){
            var r=Quaternion.Inverse(CoastQ)*(t.position-Coast(0,0));
            if(t.name.StartsWith("Quay")&&Mathf.Abs(r.x)>15){
                // Let low and high blocks emerge in groups instead of one unbroken roofline.
                float phase=1.31f*r.x+.23f*r.z;
                float height=.67f+.23f*Mathf.Sin(phase)+.14f*Mathf.Cos(.12f*r.z);
                if(r.z<140&&r.x<0)height*=.73f;
                if(r.z>143||Mathf.Abs(r.x)>29){
                    t.localScale=Vector3.Scale(t.localScale,P(.92f,height,1));
                    t.rotation*=Y(11*Mathf.Sin(phase));
                    if(height<.4f)t.gameObject.SetActive(false);
                }
            }
            if(t==p.boat||r.z<84||r.z>136||Mathf.Abs(r.x)>(r.x<0?39:29))continue;
            cut++;t.gameObject.SetActive(false);
        }
        foreach(var t in p.cables)t.gameObject.SetActive(false);
        var f=new Form();Loggia(f,16.22f,19.3f,true);f.Store("Campanile",LastDir);
        k.quay=Put("Campanile",root,Coast(115,-29,-23.5f),CoastQ*Y(-22),true);
        f=new Form();Loggia(f,16.22f,11.95f,false);f.Store("Mercato",LastDir);
        Put("Mercato",root,Coast(118,-29,13.72f),CoastQ*Y(33),true);
        Put("Mercato",root,Coast(132,-29,-14),CoastQ*Y(-90),true).localScale=P(.86f,1.22f,1);
        Put("Mercato",root,Coast(97,-29,17.42f),CoastQ*Y(77),true).localScale=P(.94f,.68f,1);
        var causeway=root.Find("Limestone causeway");
        var apron=Obj.Instantiate(causeway,root);
        apron.name="Lower piazza";apron.position=Coast(114,-29.008f,-23);
        apron.localScale=P(30,56,1);
        f=new Form();
        for(int j=0;j<4;j++)f.Box(-12.3f,j*.174f,4,3.56f-j*.54f,.24f,14.8f,stone);
        foreach(int side in Both){
            for(int j=0;j<8;j++){
                float z=-5+.73f*j;
                f.Box(side*8.86f,.13f*j,z,1.6f,.2f+.26f*j,.74f,j%2==0?stone:lime);
            }
            Pot(f,P(side*8.93f,.087f,-6),.56f,15);
            for(int j=0;j<3;j++){
                var place=P(8.97f*side,1.28f,1.5f+2.6f*j);
                f.Tube(place,place+U*2.17f,.238f,lime,0,12);
                f.Tube(place+U*2.16f,place+U*2.41f,.344f,stone);
            }
            f.Box(8.97f*side,.73f,4,1.54f,1.48f,8,lime);
            f.Box(8.97f*side,3.8f,4,1.67f,.26f,8.08f,tile);
        }
        for(int j=0;j<12;j++){
            float x=-14.8f+j*2.46f;
            f.Box(x,.16f,-8.77f,2.42f,.31f,.85f,j%2==0?sand:stone);
            if(j%3==0){
                f.Tube(P(x,.26f,-8.73f),P(x,1.32f,-8.73f),.22f,copper);
                f.Tube(P(x,1.22f,-8.73f),P(x,1.4f,-8.73f),.274f,brass,1);
            }
        }
        f.Store("WaterSteps",LastDir);Put("WaterSteps",k.quay,O,Q,true);
        f=new Form();f.Tube(O,Z,.126f,0xffb437,1,8);f.Store("Hemp",LastDir);
        k.lengths=new Transform[LastLight.Segments*2];
        for(int j=0;j<k.lengths.Length;j++)k.lengths[j]=Put("Hemp",root,O,Q,true);
        var hemp=Water11("Gilded",10);
        foreach(var span in k.lengths)span.GetComponent<MeshRenderer>().sharedMaterial=hemp;
        p.boat.localScale=P(2.45f,2.56f,2.81f);
        k.Move(p,-7,0,true);
        p.water=Water11("Undertow",2);
        k.cliff=c.space.rooms[4].Find("Cliffs").GetComponentInChildren<MeshRenderer>();
        k.original=k.cliff.sharedMaterials;
        k.stratum=Enumerable.Repeat(Water11("Strata",9),k.original.Length).ToArray();
        for(int i=0;i<2;i++){
            string path=LastDir+"Ray"+i+".mat";
            var beam=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!beam){
                beam=new Material(AssetDatabase.LoadAssetAtPath<Shader>(LastDir+"Ray.shader"));
                AssetDatabase.CreateAsset(beam,path);
            }
            beam.SetColor("_Hue",i==0?new Color(1,.82f,.44f):new Color(.6f,.94f,1));
            EditorUtility.SetDirty(beam);
            c.space.beams[i].GetComponent<Renderer>().sharedMaterial=beam;
        }
        p.dusk=Water11("Hesperus",3);
        if(root.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Art collision");
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,LastScene))throw new Exception("Save");
        Debug.Log("ATT_P11_KIT tris="+tris+" cleared="+cut+" hull="+p.boat.GetComponent<Renderer>().bounds.size);
        EditorSceneManager.OpenScene(LastScene);
        Obj.FindFirstObjectByType<Harbour>().stage.coast.west.chapter.Check4();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            target=BuildTarget.StandaloneOSX,scenes=new[]{LastScene},locationPathName="Builds/ATTReview/ATT_P11_LastLight.app"});
        if(report.summary.result!=BuildResult.Succeeded||!list.SequenceEqual(EditorBuildSettings.scenes.Select(s=>s.path)))throw new Exception("Build "+report.summary.result);
        Debug.Log("ATT_P11_BUILD "+report.summary.totalSize);
    }
}
}
