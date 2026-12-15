using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.UIElements;
using Obj=UnityEngine.Object;
namespace ATT {
public static class ATTP5Build {
    const string Root="Assets/ATTReview/",Dir=Root+"P5/",SceneFile=Root+"ATT_P5_Meridian.unity";
    static T Asset<T>(string file) where T:Obj =>AssetDatabase.LoadAssetAtPath<T>(Dir+file);
    static T Save<T>(T asset,string file) where T:Obj {
        AssetDatabase.CreateAsset(asset,Dir+file);return asset;
    }
    static Material Paint(string name,int role,Texture2D salt){
        var m=Asset<Material>(name+".mat");
        if(!m)m=Save(new Material(Asset<Shader>("Meridian.shader")),name+".mat");
        m.SetFloat("_Role",role);m.SetTexture("_Salt",salt);EditorUtility.SetDirty(m);return m;
    }
    [MenuItem("ATT/P5/Generate Meridian")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P4_Chapter.unity");
        if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new Exception(SceneFile);
        var c=Obj.FindFirstObjectByType<ATTP4>();c.enabled=false;
        var a=c.cafe;var l=c.ship;
        var p=new GameObject("B08 | Meridian").AddComponent<Meridian>();p.chapter=c;
        var salt=Asset<Texture2D>("Grain.asset");
        if(!salt){
            salt=new Texture2D(256,256,TextureFormat.R8,true,true);
            byte[] b=new byte[65536];new System.Random(701).NextBytes(b);
            salt.SetPixelData(b,0);salt.Apply();Save(salt,"Grain.asset");
        }
        var pigment=Paint("Travertine",0,salt);var deep=Paint("Pelagic",1,salt);
        var shoal=Paint("Shoal",2,salt);var surface=Paint("Membrane",3,salt);
        var old=new List<Renderer>();
        void Cover(Transform t){
            foreach(var r in t.GetComponentsInChildren<Renderer>(true))if(r.enabled){old.Add(r);r.enabled=false;}
        }
        Cover(a.room);Cover(a.wheel);
        foreach(Transform t in a.frame){
            if(new[]{"Tile joint","Drive","Arch spring","Capital","Skirting","Mooring","Cap","Voussoir"}.Contains(t.name))Cover(t);
        }
        foreach(Transform t in a.cell)if(t!=a.water.transform)Cover(t);
        foreach(Transform t in new[]{l.dial,l.winch,l.lever,l.sluice,l.gate})Cover(t);
        foreach(Transform t in l.skin)if(t!=l.helmPin && t.name!="Tiller grip")Cover(t);
        foreach(Transform t in l.transform)if(new[]{"Tide gauge","Gauge tick","Stop"}.Contains(t.name))Cover(t);
        var meshes=Asset<GameObject>("Meridian.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(f=>f.name);
        var skins=new List<GameObject>();
        Transform Fit(string id,Transform root,int yaw=0,bool submerged=false){
            var original=meshes[id];
            var t=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
            t.SetParent(root,false);t.localRotation=Quaternion.Euler(0,yaw,0)*original.transform.rotation;
            t.localScale=original.transform.lossyScale;
            var mesh=original.sharedMesh;
            t.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.GetComponent<Renderer>();r.sharedMaterial=submerged?deep:pigment;
            if(submerged)t.gameObject.layer=23;
            skins.Add(t.gameObject);
            Debug.Log("ATT_P5_PART "+id+" "+r.bounds+" "+t.localRotation+" "+t.localScale);
            return t;
        }
        foreach(string id in new[]{"Osteria","Doppio","Dispensa","Persiane","Bougainvillea","PortaRossa","Loggia","Capo","Riva"})Fit(id,a.frame,90);
        Fit("Ottone",a.wheel,90);
        a.SetPose(1);p.planks=Fit("Pontile",a.frame,90);p.planks.SetParent(a.cell,true);a.SetPose(0);
        p.deep=Fit("Sommersa",a.frame,90,true);p.fish=Fit("Alici",a.frame,90,true);
        Fit("Gozzo",l.skin);Fit("Marea",l.transform);
        Fit("Chiusa",l.sluice);Fit("Chiusa",l.gate);
        foreach(var t in new[]{l.dial,l.winch,l.lever})Fit(t==l.winch?"Argano":"Ottone",t).localScale*=1.28f;
        Transform Shelf(string id,Vector3 pos,Vector3 size){
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Obj.DestroyImmediate(g.GetComponent<Collider>());g.name=id;g.transform.SetParent(a.frame,false);
            g.transform.localPosition=pos;g.transform.localScale=size;
            g.GetComponent<Renderer>().sharedMaterial=shoal;skins.Add(g);
            return g.transform;
        }
        Shelf("Cape water",new Vector3(17.9f,-1.19f,15),new Vector3(33.8f,.015f,23.84f));
        Shelf("Canal",new Vector3(13.83f,-.228f,0),new Vector3(27.21f,.056f,6.21f));
        var steam=GameObject.CreatePrimitive(PrimitiveType.Quad);
        Obj.DestroyImmediate(steam.GetComponent<Collider>());steam.name="Espresso";
        steam.transform.SetParent(a.frame,false);steam.transform.localPosition=new Vector3(-1.95f,.984f,2.25f);
        var steamMat=Asset<Material>("Vapour.mat");
        if(!steamMat)steamMat=Save(new Material(Asset<Shader>("Vapour.shader")),"Vapour.mat");
        steam.GetComponent<Renderer>().sharedMaterial=steamMat;skins.Add(steam);
        p.previous=a.water.sharedMaterial;p.lockOriginal=l.water.GetComponent<Renderer>().sharedMaterial;
        p.shore=shoal;p.sheet=surface;
        a.water.sharedMaterial=surface;l.water.GetComponent<Renderer>().sharedMaterial=shoal;
        p.cape=skins.Where(o=>o.name=="Capo"||o.name=="Cape water"||o.name=="Canal").ToArray();
        p.covered=old.ToArray();p.crafted=skins.ToArray();
        var settings=Asset<PanelSettings>("MeridianPanel.asset");
        if(!settings){
            settings=ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution=new Vector2Int(1600,900);
            settings.match=.5f;
            settings.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Packages/com.unity.ui/PackageResources/StyleSheets/Default/UnityDefaultRuntimeTheme.tss");
            if(!settings.themeStyleSheet){
                var path=AssetDatabase.FindAssets("t:ThemeStyleSheet",new[]{"Assets"}).FirstOrDefault();
                if(path!=null)settings.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(path));
            }
            Save(settings,"MeridianPanel.asset");
        }
        var hud=p.gameObject.AddComponent<UIDocument>();hud.panelSettings=settings;
        p.slate=AssetDatabase.LoadAssetAtPath<Material>(Root+"Palette/Teal.mat");
        p.words=Asset<TextAsset>("Words.txt");
        p.face=Asset<Font>("MeridianSC-Regular.ttf");
        c.space.eye.fieldOfView=57;c.space.eye.transform.SetPositionAndRotation(Meridian.Entry+Vector3.up*1.65f,Quaternion.Euler(5,90,0));
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new Exception("Save Meridian");
        Debug.Log("ATT_P5_SCENE "+meshes.Count+" meshes. UI "+settings.themeStyleSheet);
    }
    public static void Verify(){
        Generate();EditorSceneManager.OpenScene(SceneFile);
        var p=Obj.FindFirstObjectByType<Meridian>();
        if(p.crafted.Any(o=>o.GetComponent<Collider>()!=null))throw new Exception("Art collider");
        var a=p.chapter.cafe;
        var deck=p.planks.GetComponent<Renderer>();
        a.SetPose(1);
        var err=deck.bounds.center-a.deck.bounds.center;
        if(Mathf.Abs(err.x)>.01f||Mathf.Abs(err.z)>.01f||Mathf.Abs(deck.bounds.max.y-a.deck.bounds.max.y)>.014f)
            throw new Exception("Bridge alignment "+err);
        a.SetPose(0);
        Debug.Log("ATT_P5_PHYSICS PASS new colliders=0. Bridge centre delta "+err.ToString("F4"));
        p.chapter.Check4();
        Debug.Log("ATT_P5_PASS routes");
    }
    public static void Release(){Verify();Build();}
    public static void Build(){
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{SceneFile},target=BuildTarget.StandaloneOSX,locationPathName="Builds/ATTReview/ATT_P5_Meridian.app"});
        if(r.summary.result!=BuildResult.Succeeded)throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P5_BUILD "+r.summary.totalSize);
    }
}
}
