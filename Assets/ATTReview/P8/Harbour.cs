using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static ATT.Route4;
namespace ATT {
public partial class ATTP4 {
    internal bool Preview8=>replay;
    internal string File8(bool before=false)=>PathOf(before);
    internal bool Load8(bool before=false){
        if(Campaign12)return Load12(before);
        if(nine)return Load9(before);
        string path=PathOf(before);
        if(before&&!File.Exists(path)){Tip("还没有退潮前的记录");return false;}
        ChapterSave data;
        try{
            data=File.Exists(path)?ChapterSave.Parse(File.ReadAllText(path)):new ChapterSave();
            if(before&&(!data.states[4].Intersect||data.states[4].dry||data.completed))throw new InvalidDataException("Not a pre-ebb checkpoint");
        }catch(Exception e){
            Debug.LogWarning("ATT_P8_INVALID "+e.GetType().Name);
            try{
                // A bad replay file must never prevent writes to the normal slot.
                File.Move(path,path+".bad-"+Guid.NewGuid().ToString("N"));
            }catch(IOException){Tip("记录无法读取，已保留原文件");return false;}
            catch(UnauthorizedAccessException){Tip("记录无法读取，已保留原文件");return false;}
            if(!before){protectedFile=false;replay=false;Restore4(new ChapterSave());}
            Tip("记录无法读取，已保留原文件");
            return false;
        }
        protectedFile=false;replay=before;Restore4(data);return true;
    }
    internal bool Import8(string directory){
        if(salt&&File.Exists(Path.Combine(directory,"tideglass.json")))return Import10(directory);
        if(nine)return Import9(directory);
        // Only copy into a fresh profile. Validate the entire pair before writing.
        if(File.Exists(PathOf(false))||File.Exists(PathOf(true)))return false;
        string a=Path.Combine(directory,"chapter.json"),b=Path.Combine(directory,"before.json");
        if(!File.Exists(a))return false;
        try{
            string main=File.ReadAllText(a),extra=File.Exists(b)?File.ReadAllText(b):null;
            ChapterSave.Parse(main);
            if(extra!=null){
                var p=ChapterSave.Parse(extra);
                if(p.completed||!p.states[4].Intersect||p.states[4].dry)return false;
            }
            Directory.CreateDirectory(folder);
            ChapterSave.Write(PathOf(false),main);
            if(extra!=null)ChapterSave.Write(PathOf(true),extra);
            return Load8();
        }catch(Exception e){Debug.LogWarning("ATT_P8_IMPORT "+e.GetType().Name);return false;}
    }
    internal void Notice8(string text)=>Tip(text);
    internal IEnumerable<int> Route8(bool side)=>Journey(side);
    internal int SaveCount8=>spots.Count;
    internal void RoundTrip8(string dir){
        Directory.CreateDirectory(dir);
        foreach(var kv in spots)File.WriteAllText(Path.Combine(dir,kv.Key+".json"),kv.Value);
        ResumeAll(dir);
    }
}
public partial class Meridian {
    internal void Hud8(bool fresh){
        if(chapter.nine){
            if(chapter.Paused5&&fresh)menu.text+=chapter.lastLight?(English?"\nI    Import B13 save":"\nI    读取 B13 进度"):chapter.salt?(English?"\nI    Import B12 save":"\nI    读取 B12 进度"):(English?"\nI    Import B11 save":"\nI    读取 B11 进度");
            if(chapter.Paused5&&chapter.Preview8)menu.text+=English?"\nPreview    /    F5 to return":"\n预览    /    F5 返回";
        }
        else if(chapter.Paused5&&fresh)menu.text+=English?"\nI    Import B10 save":"\nI    读取 B10 进度";
        if(!chapter.nine&&chapter.Paused5&&chapter.Preview8)menu.text+=English?"\nPreview    /    F5 to return":"\n预览    /    F5 返回";
        if(!chapter.Story.completed&&wind)wind.volume=.154f;
    }
}
public partial class Afterlight {
    internal void Start8(bool check,string folder){
        testing=check;
        coast.Setup7(testing,folder);
        originalSky=solar.sharedMaterial;
        surfaces=Array.ConvertAll(sea,r=>r.sharedMaterials);
        bearing=Quaternion.LookRotation(Axis);
        reverse=new GameObject("Pools | B11").AddComponent<Camera>();reverse.enabled=false;
        reverse.transform.SetParent(transform);
        Shader.SetGlobalFloat("_Cut7",-500);
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)CaptureNoon();
        C.Load8();
        if(!check)C.Pause7(false);
        running=true;
    }
    internal void Stop8(){OnDisable();if(C.nine&&!C.Campaign12)NullSpace.Core.UiText.ReleaseInMemoryLanguage();}
    internal void Focus8(bool value)=>OnApplicationFocus(value);
    internal IEnumerator Legacy8(string output,string mode,string path)=>Inspect(output,mode,path);
    internal void Input8(string previous){
        var k=Keyboard.current;
        if(k!=null){
            if(C.Campaign12&&k.bKey.wasPressedThisFrame&&(C.Paused5||C.Story.completed||C.Failed12)){
                C.Return12();return;
            }
            if(k.f5Key.wasPressedThisFrame||k.f6Key.wasPressedThisFrame){
                opened=-1;C.Load8(k.f6Key.wasPressedThisFrame);C.Pause7(false);return;
            }
            if(!C.Campaign12&&C.Paused5&&k.iKey.wasPressedThisFrame){
                if(C.Import8(previous)){opened=-1;C.Pause7(false);}
                else {C.Pause7(false);C.Notice8("记录无法读取，已保留原文件");}
                return;
            }
        }
        Update();
    }
    internal void Cycle8(Harbour game){
        if(!C.Paused5){
            if(!C.Quiet5)time+=Time.deltaTime;
            if(opened>=0)opened+=Time.deltaTime;
            Frame8(game,true,time);
        }
        coast.Audio7();coast.west.DoorHint7(opened>=0);
        if(C.nine)C.nine.ShadeUI(coast.west,C.Paused5?0:S.Cover9);
        if(C.Campaign12)coast.west.Hud12();
        else if(C.Paused5)coast.west.Hud8(C.nine?C.Empty9:!File.Exists(C.File8())&&!File.Exists(C.File8(true)));
        else if(!C.Story.completed)coast.west.Hud8(false);
    }
}
public partial class Harbour:MonoBehaviour {
    public Afterlight stage;
    public Renderer[] trim;
    public GameObject city;
    ATTP4 C=>stage.coast.west.chapter;
    ATTP3 S=>C.space;
    Camera Eye=>S.eye;
    string previous;
    bool batch,started;
    void Start(){
        if(Start12())return;
        string[] args=Environment.GetCommandLineArgs();
        int n=Array.IndexOf(args,C.lastLight?"-attP11":C.salt?"-attP10":C.nine?"-attP9":"-attP8");
        batch=Application.isBatchMode&&n>=0&&args.Length>n+2;
        string dir=batch?Path.GetFullPath(args[n+1]):Application.persistentDataPath;
        previous=Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"After the Tide P7","ATT_P7");
        if(C.nine)previous=Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"After the Tide P8","ATT_P8");
        if(C.salt)previous=Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"After the Tide P9","ATT_P9");
        if(C.lastLight)previous=Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"After the Tide P10","ATT_P10");
        string path=Path.Combine(dir,batch?"Checks":C.lastLight?"ATT_P11":C.salt?"ATT_P10":C.nine?"ATT_P9":"ATT_P8");
        stage.Start8(batch,path);started=true;
        if(batch){
            Directory.CreateDirectory(dir);
            StartCoroutine(Guard8(C.lastLight?Run11(dir,args[n+2],path):C.salt?Run10(dir,args[n+2],path):C.nine?Run9(dir,args[n+2],path):Run8(dir,args[n+2],path)));
        }
    }
    IEnumerator Guard8(IEnumerator job){
        bool more;
        for(;;){
            try{more=job.MoveNext();}
            catch(Exception e){Debug.LogError((C.lastLight?"ATT_P11_FAIL ":C.salt?"ATT_P10_FAIL ":C.nine?"ATT_P9_FAIL ":"ATT_P8_FAIL ")+e);Application.Quit(9);yield break;}
            if(!more)break;
            yield return job.Current;
        }
    }
    void Update(){if(started&&!batch&&!driving12)stage.Input8(previous);}
    void LateUpdate(){if(started&&!batch&&!driving12&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)stage.Cycle8(this);}
    void OnApplicationFocus(bool value){if(started&&!batch&&!driving12)stage.Focus8(value);}
    void OnDisable(){if(started){started=false;stage.Stop8();}}
}
}
