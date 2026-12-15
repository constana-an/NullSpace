using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATT {
public partial class ATTCafe {
    internal float Dial5=>Mathf.Clamp01((Mathf.DeltaAngle(0,cell.localEulerAngles.z)+90)/90);
}
public partial class ATTP4 {
    internal bool Quiet5=>quiet;
    internal bool Simple5=>simple;
    internal bool Paused5=>paused;
    internal void Begin5(bool test){
        batch=review=test;Init4();
        folder=Path.Combine(Application.persistentDataPath,"ATT_P5");
        if(test||!File.Exists(PathOf(false)))Cafe5();else Load4();
        if(!test)Pause4(false);
    }
    internal void Cafe5(){
        Restore4(new ChapterSave{point="Cafe",feet=Meridian.Entry,yaw=90,pitch=5});
    }
    internal void Look5(Vector3 feet,float y,float p,bool dock=false,int level=1){
        if(dock)Restore4(new ChapterSave{point="quay",open=true,feet=feet,yaw=y,pitch=p,dock=new LockSave{level=level,free=level==2,rail=level==2}});
        Place(feet,y,p);
    }
    internal void Frame5(){
        if(!review&&Keyboard.current!=null&&Keyboard.current.f5Key.wasPressedThisFrame&&!File.Exists(PathOf(false))){
            Cafe5();Pause4(false);return;
        }
        Update();
    }
    internal void View5()=>DrawWorld();
    internal void Leave5()=>OnDisable();
    internal void Focus5(bool active)=>OnApplicationFocus(active);
    internal void Cost5(bool low){simple=low;}
}

public partial class Meridian : MonoBehaviour {
    public static readonly Vector3 Entry=new Vector3(-201.94f,3.3f,4.77f);
    public ATTP4 chapter;
    public Transform deep,fish,planks;
    public GameObject[] cape;
    public Renderer[] covered;
    public GameObject[] crafted;
    public Material sheet,shore,previous,lockOriginal;
    public TextAsset words;
    Camera remote;
    RenderTexture pool;
    MaterialPropertyBlock liquid;
    Camera Eye=>chapter.space.eye;
    ATTCafe Cafe=>chapter.cafe;
    float elapsed;
    bool automatic,legacy;
    void Start(){
        var args=Environment.GetCommandLineArgs();int k=Array.IndexOf(args,"-attP5Capture");
        automatic=Application.isBatchMode&&k>=0;
        chapter.Begin5(automatic);
        liquid=new MaterialPropertyBlock();
        remote=new GameObject("Through the red door").AddComponent<Camera>();
        remote.enabled=false;remote.transform.SetParent(transform);
        if(automatic){BeginSound();BeginHud();StartCoroutine(Capture(args[k+1]));return;}
        BeginSound();BeginHud();
    }
    void Update(){
        if(automatic)return;
        chapter.Frame5();Controls5();
    }
    void OnApplicationFocus(bool active){if(chapter)chapter.Focus5(active);}
    void OnDisable(){
        if(chapter)chapter.Leave5();
        if(pool){pool.Release();Destroy(pool);}
        if(remote)Destroy(remote.gameObject);
        EndSound();
    }
    void LateUpdate(){
        if(automatic)return;
        if(!chapter.Paused5){
            if(!chapter.Quiet5)elapsed+=Time.deltaTime;
            Render5();
        }
        Play5();DrawHud();
    }
    void Compare(bool original){
        legacy=original;
        foreach(var r in covered)r.enabled=original;
        foreach(var obj in crafted)obj.SetActive(!original);
        Cafe.water.sharedMaterial=original?previous:sheet;
        chapter.ship.water.GetComponent<Renderer>().sharedMaterial=original?lockOriginal:shore;
    }
    void Render5(){
        float t=Cafe.Dial5;chapter.View5();Eye.cullingMask&=~(1<<23);
        Cafe.water.transform.localPosition=new Vector3(0,-3.005f-(legacy?0:.389f*(1-Mathf.SmoothStep(0,1,t*4))),0);
        Cafe.water.transform.localScale=new Vector3(6,.01f,legacy?2.8f:3.06f+3.1f*Mathf.Clamp01(t*4));
        if(legacy)return;
        bool west=Eye.transform.position.x< -152 && Eye.transform.position.y>1;
        foreach(var o in cape)if(o.activeSelf!=west)o.SetActive(west);

        Shader.SetGlobalFloat("_ATTSecond",elapsed);
        Shader.SetGlobalFloat("_ATTTurn",t);
        Shader.SetGlobalFloat("_ATTLow",chapter.Simple5?1:0);
        planks.gameObject.SetActive(t>.45f);
        var toDoor=Cafe.frame.position+Vector3.up-Eye.transform.position;
        bool visible=t<.8f && toDoor.sqrMagnitude<180 && Vector3.Dot(toDoor,Eye.transform.forward)>-1.62f;
        fish.gameObject.SetActive(visible);deep.gameObject.SetActive(visible);
        if(!visible)return;
        fish.localPosition=new Vector3(.09f*Mathf.Cos(elapsed*.89f),.05f*Mathf.Sin(1.41f*elapsed),-.85f*Mathf.Sin(.42f*elapsed));
        int width=chapter.Simple5?640:1280;
        if(!pool||pool.width!=width){
            if(pool){pool.Release();Destroy(pool);}
            pool=new RenderTexture(width,width*9/16,24,RenderTextureFormat.ARGB32);
            pool.Create();
        }
        remote.CopyFrom(Eye);remote.enabled=false;
        remote.transform.SetPositionAndRotation(Eye.transform.position,Eye.transform.rotation);
        remote.targetTexture=pool;remote.aspect=Eye.aspect;remote.cullingMask=1<<23;
        remote.clearFlags=CameraClearFlags.SolidColor;remote.backgroundColor=new Color(.032f,.37f,.45f);
        remote.Render();
        Cafe.water.GetPropertyBlock(liquid);
        liquid.SetTexture("_Deep",pool);Cafe.water.SetPropertyBlock(liquid);
    }
    IEnumerator Capture(string dir){
        Directory.CreateDirectory(dir);yield return null;
        var args=Environment.GetCommandLineArgs();
        if(Array.IndexOf(args,"-attP5Perf")>=0){yield return Benchmark(dir);yield break;}
        var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);
        rt.Create();Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        if(Array.IndexOf(args,"-attP5Input")>=0){yield return Trial(dir,rt,tex);yield break;}
        void Shot(string id){
            Render5();Eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();RenderTexture.active=old;
            File.WriteAllBytes(Path.Combine(dir,id+".jpg"),tex.EncodeToJPG(95));
            Debug.Log("ATT_P5_SHOT "+id+" "+Eye.transform.position.ToString("F3"));
        }
        Compare(true);Shot("00-B07");Compare(false);Shot("01-Cafe");
        chapter.Cost5(true);Shot("02-Low");chapter.Cost5(false);
        for(int i=0;i<=20;i++){Cafe.SetPose(i*.05f);Shot("Rotation-"+i.ToString("D2"));}
        Cafe.SetPose(.47f);Shot("03-Turn");Cafe.SetPose(1);Shot("04-Open");
        chapter.Look5(new Vector3(-199.9f,3.3f,4),90,10);Shot("05-Sea");
        Cafe.SetPose(0);Shot("06-Stairs");
        chapter.Look5(new Vector3(-200,3.3f,4),134,10);Shot("07-Wheel");
        chapter.Look5(new Vector3(-199,3.3f,6.52f),64,7);Shot("08-Cape");
        for(int i=0;i<3;i++){
            chapter.Look5(new Vector3(-128,1.8f,38.35f),0,16,true,i);Shot("09-Lock"+i);
        }
        chapter.Cafe5();
        Scale5(Shot);
        yield return Measure5();
        Eye.targetTexture=null;rt.Release();Destroy(tex);Destroy(rt);
        Debug.Log("ATT_P5_CAPTURE PASS");Application.Quit();
    }
    partial void BeginSound();
    partial void Play5();
    partial void EndSound();
    partial void BeginHud();
    partial void DrawHud();
    partial void Controls5();
}
}
