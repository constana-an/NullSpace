using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class ModelCityCandidateProfile : MonoBehaviour
{
    // Opt-in local QA only. It never runs in ordinary launches and must have an isolated save path.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartProfile()
    {
        var a=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(a,"-city-p3u-profile");
        if(!ModelCityChapterStitch.Active || ModelCityChapterStitch.Phase!="p3u-profile" || i<0 || i+4>=a.Length)
            return;
        if(!int.TryParse(a[i+2],out int w)||!int.TryParse(a[i+3],out int h)||w<800||h<500) {
            ModelCityChapterStitch.Finish(87,"FAIL: required profile resolution");return;
        }
        var holder=new GameObject("Local opt-in Model City candidate profile");
        DontDestroyOnLoad(holder);
        var run=holder.AddComponent<ModelCityCandidateProfile>();
        run.StartCoroutine(run.Benchmark(a[i+1],w,h,a[i+4]=="low"));
    }

    Camera eye;
    int draws;
    void OnPost(Camera c){if(c==eye)draws++;}
    const int Samples=600;
    static string Number(double x)=>x.ToString("F5",CultureInfo.InvariantCulture);
    IEnumerator Benchmark(string scene,int w,int h,bool light)
    {
        if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Metal){
            ModelCityChapterStitch.Finish(87,"FAIL: profiling expected a rendered Metal device");yield break;
        }
        Application.runInBackground=true;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        Screen.SetResolution(w,h,FullScreenMode.Windowed);
        var until=Time.realtimeSinceStartupAsDouble+22;
        ModelCityP0 c=null; ModelCityQ056 q=null;
        while(Time.realtimeSinceStartupAsDouble<until)
        {
            if(scene=="canyon"){
                c=FindAnyObjectByType<ModelCityP0>();
                if(c && c.State!=null && c.State.stage==10 && c.State.at=="penW" && c.Zone==1)break;
            }else{
                q=FindAnyObjectByType<ModelCityQ056>();
                if(q&&q.Ready)break;
            }
            yield return null;
        }
        int at=scene=="glass"?0:scene=="sun"?3:scene=="north"?6:scene=="outside"?21:-1;
        if((scene=="canyon"&&(!c||c.State==null||c.State.stage!=10||c.State.at!="penW"||c.Zone!=1))||
           (scene!="canyon"&&(!q||!q.Ready||at<0||q.Anchor!=at))){
           ModelCityChapterStitch.Finish(87,"FAIL: actual saved checkpoint was not restored: "+scene);yield break;
        }
        if(q&&light)q.SetLow(true);
        var body=c?c.Body:q.Body;
        eye=c?c.playerCamera:q.Eyes;
        Camera.onPostRender+=OnPost;
        // Same registered landing and ordinary player eye. No separate cinematic camera or frame writes while timing.
        float center=scene=="glass"?69:scene=="sun"?183:scene=="north"?177:scene=="outside"?35:90;
        float tilt=scene=="glass"?-13:scene=="sun"?11:scene=="north"?3:scene=="outside"?-5:6;
        var e=new WaitForEndOfFrame();
        void Look(float angle){
            body.rotation=Quaternion.Euler(0,angle,0);
            eye.transform.localRotation=Quaternion.Euler(tilt,0,0);
        }
        Look(center); double warm=Time.realtimeSinceStartupAsDouble+1.6;
        int initialDraws=draws;
        while(Time.realtimeSinceStartupAsDouble<warm||draws-initialDraws<90){
            if(Time.realtimeSinceStartupAsDouble>until){
                ModelCityChapterStitch.Finish(87,"FAIL: no actual world-camera display frames");yield break;
            }
            Look(center);yield return e;
        }
        if(Screen.width!=w||Screen.height!=h){
            ModelCityChapterStitch.Finish(87,$"FAIL: actual viewport {Screen.width}x{Screen.height} not requested {w}x{h}");yield break;
        }
        var footprint=body.position; int d0=draws;
        var ticks=new long[Samples+1];
        var cache=new FrameTiming[1];
        var cpu=new double[Samples];var gpu=new double[Samples];
        var platform=SystemInfo.operatingSystem;
        for(int n=0;n<=Samples;n++){
            float orbit=Mathf.Sin(n*Mathf.PI*4f/Samples)*18f;
            Look(center+orbit);
            FrameTimingManager.CaptureFrameTimings();
            yield return e;
            ticks[n]=Stopwatch.GetTimestamp();
            if(n>0&&FrameTimingManager.GetLatestTimings(1,cache)==1){
                cpu[n-1]=cache[0].cpuFrameTime;gpu[n-1]=cache[0].gpuFrameTime;
            }
        }
        int rendered=draws-d0;
        float drift=Vector3.Distance(body.position,footprint);
        if(rendered<Samples||drift>.08f||!eye.enabled) {
            ModelCityChapterStitch.Finish(87,$"FAIL: render {rendered}, drift {drift:F4}, valid active camera {eye.enabled}");yield break;
        }
        string basePath=Path.GetDirectoryName(ModelCityChapterStitch.Report);
        using(var csv=new StreamWriter(Path.Combine(basePath,"frames.csv"))){
            csv.WriteLine("frame,wall_ms,engine_cpu_ms,engine_gpu_ms"); 
            for(int n=1;n<=Samples;n++){
                double ms=1000d*(ticks[n]-ticks[n-1])/Stopwatch.Frequency;
                csv.WriteLine($"{n},{Number(ms)},{Number(cpu[n-1])},{Number(gpu[n-1])}");
            }
        }
        Camera.onPostRender-=OnPost;
        Look(center);yield return e;
        var shot=new Texture2D(w,h,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,w,h),0,0,false);
        shot.Apply(false);
        File.WriteAllBytes(Path.Combine(basePath,"actual-window.jpg"),shot.EncodeToJPG(93));
        Destroy(shot);
        ModelCityChapterStitch.Finish(0,
             $"PASS: {scene} actual {w}x{h} Metal native window, {rendered} rendered world-camera passes, {Samples} measured intervals and {drift:F4} m standing drift. Quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, shadows {QualitySettings.shadows}. macOS {platform}; GPU {SystemInfo.graphicsDeviceName}. Screenshots only after timing. vSync off, no frame limit.");
    }
}
