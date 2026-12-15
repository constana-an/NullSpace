using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using static ATT.Route4;
namespace ATT {
public partial class Archipelago {
    internal void Quality8(int n){quality=n;C.Cost5(n==0);}
}
public partial class Harbour {
    static void Require8(bool ok,string message){
        if(!ok)throw new InvalidOperationException(message);
    }
    IEnumerator Run8(string dir,string mode,string path){
        yield return null;
        if(mode=="before"||mode=="after"||mode=="quick"||mode=="images"){
            var it=Profile8(dir,mode);
            while(it.MoveNext())yield return it.Current;
        }else if(mode=="routes"||mode=="resume"||mode=="storage"){
            var it=Rules8(dir,mode,path);
            while(it.MoveNext())yield return it.Current;
        }else{
            // Retain the exit / relaunch protocol of B10, including its filenames.
            if(!File.Exists(C.File8()))C.Test6(ATTP4.Site7(8));
            var it=stage.Legacy8(dir,mode,path);
            while(it.MoveNext())yield return it.Current;
            yield break;
        }
        Debug.Log("ATT_P8_PASS "+mode);Application.Quit();
    }
    IEnumerator Rules8(string dir,string mode,string path){
        string saves=Path.Combine(dir,"Checkpoints");
        if(mode=="routes"){
            C.Rehearse7(true);
            foreach(bool side in new[]{false,true}){
                foreach(int tick in C.Route8(side)){
                    if(tick%90==0){stage.Frame8(this,true,tick/60f);yield return null;}
                }
                Require8(C.Story.completed&&C.Story.point=="End"&&C.Rescue7==0,"route or fall");
            }
            Require8(C.SaveCount8==112,"checkpoint count");C.RoundTrip8(saves);
            File.WriteAllLines(Path.Combine(dir,"Routes.csv"),C.Times6());
            File.WriteAllLines(Path.Combine(dir,"Keys.csv"),C.Actions6());
        }else if(mode=="resume"){
            C.Rehearse7(true);C.Resume8(saves);
        }else{
            Directory.CreateDirectory(path);
            string file=C.File8(),prior=C.File8(true);
            Require8(C.Story.point=="Home"&&!File.Exists(file),"fresh boot");
            string bad="{broken";
            File.WriteAllText(file,bad);
            Require8(!C.Load8()&&C.Story.point=="Home"&&!File.Exists(file),"bad main");
            var copy=Directory.GetFiles(path,"chapter.json.bad-*");
            Require8(copy.Length==1&&File.ReadAllText(copy[0])==bad,"preserve invalid");
            C.SaveHome8();Require8(ChapterSave.Parse(File.ReadAllText(file)).point=="Home","save after recovery");
            string home=File.ReadAllText(file);
            File.WriteAllText(prior,home);
            Require8(!C.Load8(true)&&!File.Exists(prior)&&File.ReadAllText(file)==home,"invalid replay");
            C.Load7(9);C.Tick7(.35f);Require8(C.End7()&&File.ReadAllText(file)==home,"preview overwrote progress");
            Require8(C.Load8()&&C.Story.point=="Home","return home");
            string input=Path.Combine(dir,"B10");
            Directory.CreateDirectory(input);
            var old=ATTP4.Site7(8);
            var json=JsonUtility.ToJson(old);
            ChapterSave.Write(Path.Combine(input,"chapter.json"),json);
            ChapterSave.Write(Path.Combine(input,"before.json"),json);
            Require8(!C.Import8(input)&&File.ReadAllText(file)==home,"overwrite live slot");
            File.Move(file,file+".home-test");
            Require8(C.Import8(input)&&C.Armed7&&File.ReadAllText(file)==json&&File.ReadAllText(prior)==json&&File.ReadAllText(Path.Combine(input,"chapter.json"))==json,"B10 copy");
            Debug.Log("ATT_P8_STORAGE fresh corrupt backup resave bad-replay preview resume overwrite migration PASS");
        }
    }
    static readonly int[] stops={1,3,5,7,8};
    static readonly string[] names={"Cafe","Pools","Bay","Tower","Ebb"};
    void Position8(int site){
        int id=stops[site];
        C.Test6(id<7?ATTP4.Sample(id):ATTP4.Site7(8));
        C.Tick7(.32f);
        if(id==8){Require8(C.Gate7(),"start ebb");C.Turn7(0,16);}
        ResetViews();
    }
    void Sim8(int site,int step){
        C.Tick7(1f/60);
        if(site==2&&step>=600&&step<=1020){
            float t=(step-600)/420f;
            Eye.transform.rotation=Quaternion.Euler(8,Mathf.Sin(t*2*Mathf.PI)*36,0);
        }
        if(site==3&&step>=960&&step<=1320)C.Turn7(22*Mathf.Sin((step-960)*Mathf.PI/180),16);
    }
    IEnumerator Profile8(string dir,string mode){
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);rt.Create();
        Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
        var pipe=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        var scale=pipe.GetType().GetProperty("renderScale")?.GetValue(pipe);
        Debug.Log($"ATT_P8_CONFIG {SystemInfo.deviceModel} {SystemInfo.graphicsDeviceName} {SystemInfo.operatingSystem} power={SystemInfo.batteryStatus} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} scale={scale} target={rt.width}x{rt.height} timings={FrameTimingManager.IsFeatureEnabled()} version={Application.unityVersion} build={Application.buildGUID}");
        if(mode=="images"){
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            foreach(int q in new[]{0,1,2})foreach(bool opt in new[]{false,true}){
                stage.coast.Quality8(q);
                for(int i=0;i<stops.Length;i++){
                    Position8(i);
                    if(i==4)for(int j=0;j<1440;j++)Sim8(i,j);
                    stage.Frame8(this,opt,2);Eye.Render();
                    var prev=RenderTexture.active;RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();RenderTexture.active=prev;
                    string id=names[i]+q+(opt?"B":"A");
                    File.WriteAllBytes(Path.Combine(dir,id+".jpg"),pixels.EncodeToJPG(95));
                    yield return null;
                }
            }
            Destroy(pixels);
        }else{
            var times=new FrameTiming[1];
            var watch=System.Diagnostics.Stopwatch.StartNew();
            int rounds=mode=="after"?3:1;
            double duration=mode=="quick"?4:60;
            bool opt=mode!="before";
            stage.coast.Quality8(2);
            for(int rep=1;rep<=rounds;rep++)for(int site=0;site<stops.Length;site++){
                Position8(site);
                double warm=watch.Elapsed.TotalSeconds;
                while(watch.Elapsed.TotalSeconds-warm<(mode=="quick"?1:4)){
                    stage.Frame8(this,opt,1);Eye.Render();yield return null;
                }
                Position8(site);
                var log=new StringBuilder("seconds,ms,cpu,gpu,allocated,reserved,step,bay,coast\n",1024*1024);
                double start=watch.Elapsed.TotalSeconds,prev=start;
                int frame=0;
                while(prev-start<duration){
                    double elapsed=prev-start;
                    int target=(int)(elapsed*60);
                    while(frame<target)Sim8(site,++frame);
                    stage.Frame8(this,opt,(float)elapsed);
                    stage.coast.Audio7();Eye.Render();
                    FrameTimingManager.CaptureFrameTimings();yield return null;
                    double now=watch.Elapsed.TotalSeconds;
                    var f=FrameTimingManager.GetLatestTimings(1,times)>0?times[0]:default;
                    log.AppendLine(FormattableString.Invariant($"{now-start:F5},{1000*(now-prev):F4},{f.cpuFrameTime:F4},{f.gpuFrameTime:F4},{Profiler.GetTotalAllocatedMemoryLong()},{Profiler.GetTotalReservedMemoryLong()},{frame},{lakes},{streets}"));
                    prev=now;
                }
                string filename=mode+"-"+names[site]+"-"+rep;
                File.WriteAllText(Path.Combine(dir,filename+".csv"),log.ToString());
                Debug.Log("ATT_P8_TIMED "+filename);
            }
        }
        Eye.targetTexture=null;rt.Release();Destroy(rt);
    }
}
public partial class ATTP4 {
    internal void Resume8(string dir)=>ResumeAll(dir);
    internal void SaveHome8(){Sim(Vector2.zero,.38f);last=null;Save4("Home");}
}
}
