using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        IEnumerator Perf(string dir)
        {
            Directory.CreateDirectory(dir);
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            hud.enabled=false;cam.enabled=false;
            var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);
            cam.targetTexture=rt;cam.aspect=16f/9;cam.fieldOfView=75;
            var surface=parts["Garden"].GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("_D05_"));
            // In batch mode there is no presentation fence. Force completion before
            // measuring the next frame, otherwise queued submissions look like FPS.
            bool sync=!Environment.GetCommandLineArgs().Contains("-queued");
            var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
            using var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
            using var tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
            using var tex=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Texture Memory");
            using var thread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread");
            var sample=new FrameTiming[1];
            var log=new List<string>{"mode\tshot\tn\tframe_ms\tsubmit_ms\tcpu_main_ms\tgpu_ms\tbatches\ttriangles\ttexture_bytes\treflections\tbank\tthread_ms"};
            File.WriteAllText(Path.Combine(dir,"device.txt"),$"{SystemInfo.processorType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {Application.unityVersion} / 1600×900 / {rt.format}");
            yield return null;
            foreach(string id in new[]{"glimpse","arch","study"}){
                var view=shots.Single(v=>v.name==id);
                foreach(int mode in new[]{3,0,2,1,4}){
                    State(view.scene);
                    showFacade=(mode&2)!=0 || mode==4;
                    surface.enabled=(mode&1)!=0 || mode==4;
                    pool.SetTexture("_Night",showFacade?reflection:Texture2D.blackTexture);
                    sun.shadows=mode==4?LightShadows.None:LightShadows.Soft;
                    if(!Refined && id=="study")parts["Peak"].SetActive(true);
                    var rot=Quaternion.Euler(-view.pitch,view.yaw,0);
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    for(int n=-24;n<120;n++){
                        double t=clock.Elapsed.TotalMilliseconds;
                        float x=Mathf.Sin(n*Mathf.PI/60)*.54f;
                        Vector3 eye=(id=="study"?Datum:view.eye)+x*Vector3.right;
                        cam.transform.SetPositionAndRotation(eye,rot);
                        FrameTower(eye);
                        int prev=captures,dayBefore=shoreCount;
                        DrawPool(eye,rot*Vector3.forward);
                        cam.Render();
                        double submit=clock.Elapsed.TotalMilliseconds-t;
                        if(sync){
                            var old=RenderTexture.active;
                            RenderTexture.active=rt;
                            pixel.ReadPixels(new Rect(800,450,1,1),0,0,false);
                            RenderTexture.active=old;
                        }
                        FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        double frame=clock.Elapsed.TotalMilliseconds-t;
                        if(n<0)continue;
                        bool measured=FrameTimingManager.GetLatestTimings(1,sample)>0;
                        double cpu=measured?sample[0].cpuMainThreadFrameTime:0,gpu=measured?sample[0].gpuFrameTime:0;
                        long memory=tex.Valid?tex.LastValue:0;
                        log.Add(FormattableString.Invariant($"{mode}\t{id}\t{n}\t{frame:F4}\t{submit:F4}\t{cpu:F4}\t{gpu:F4}\t{(batches.Valid?batches.LastValue:0)}\t{(tris.Valid?tris.LastValue:0)}\t{memory}\t{captures-prev}\t{shoreCount-dayBefore}\t{(thread.Valid?thread.LastValue/1e6:0):F4}"));
                    }
                    File.WriteAllLines(Path.Combine(dir,sync?"frames.tsv":"queued.tsv"),log);
                }
            }
            cam.targetTexture=null;rt.Release();Destroy(rt);Destroy(pixel);
            Application.Quit(0);
        }
    }
}
