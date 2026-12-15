using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Profiling;
namespace ATT {
public partial class ATTP4 {
    internal void Input5(bool live){batch=!live;}
    internal int Falls5=>falls;
    internal void Idle5(){Sim(Vector2.zero,Mathf.Min(.1f,Time.deltaTime));}
}
public partial class Meridian {
    // Isolated scale lineup using the actual meshes. No actors or colliders added to the chapter.
    public Material slate;
    void Scale5(Action<string> shot){
        var panel=new GameObject("Scale reference");
        panel.transform.position=new Vector3(-250,72,0);
        void Copy(string id,Vector3 position,float angle=0){
            var original=Array.Find(crafted,o=>o.name==id);
            var model=Instantiate(original,panel.transform,false);
            model.transform.localPosition=position;model.transform.localRotation=Quaternion.Euler(0,angle,0);
        }
        Copy("PortaRossa",new Vector3(-3.53f,0,0));
        Copy("Ottone",new Vector3(-1.99f,1.27f,-.43f));
        Copy("Loggia",new Vector3(.34f,0,7.82f),180);
        Copy("Gozzo",new Vector3(3.83f,.55f,0),90);
        void Mark(Vector3 position,Vector3 size,Material m){
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());g.transform.SetParent(panel.transform,false);
            g.transform.localPosition=position;g.transform.localScale=size;
            g.GetComponent<Renderer>().sharedMaterial=m;
        }
        var bronze=Cafe.ready;
        Mark(new Vector3(0,-.084f,0),new Vector3(15,.152f,9),slate);
        Mark(new Vector3(0,2.5f,2),new Vector3(16,6,.1f),slate);
        for(int i=0;i<=6;i++){
            float y=.5f*i;
            Mark(new Vector3(0,y,1.89f),new Vector3(15,i==6?.047f:.009f,.025f),bronze);
        }
        Mark(new Vector3(-1.633f,.826f,-.34f),new Vector3(.058f,1.65f,.058f),bronze);
        Mark(new Vector3(-1.633f,1.65f,-.34f),new Vector3(.276f,.044f,.044f),bronze);
        Eye.transform.SetPositionAndRotation(panel.transform.position+new Vector3(0,1.65f,-9.6f),Quaternion.identity);
        float old=Eye.fieldOfView;Eye.fieldOfView=39;
        shot("10-Scale");
        panel.SetActive(false);Destroy(panel);Eye.fieldOfView=old;
    }
    IEnumerator Trial(string dir,RenderTexture rt,Texture2D tex){
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();mouse.MakeCurrent();
        Time.captureDeltaTime=1f/30;
        chapter.Input5(true);
        var approach=new Vector3(-200.08f,3.3f,4);
        var finish=new Vector3(-189.86f,3.3f,4);
        int step=0,wait=0;
        var rows=new System.Text.StringBuilder("frame,key,dx,dy,x,y,z,angle,blocked,deck,falls\n");
        for(int i=0;i<360;i++){
            Vector3 p=Eye.transform.position;
            var delta=Vector2.zero;
            Key key=Key.None;
            void Look(Vector3 dir,float speed=3.2f){
                var goal=Quaternion.LookRotation(dir).eulerAngles;
                var now=Eye.transform.eulerAngles;
                delta=new Vector2(Mathf.DeltaAngle(now.y,goal.y),-Mathf.DeltaAngle(now.x,goal.x));
                delta=Vector2.ClampMagnitude(delta,speed)/.095f;
            }
            switch(step){
                case 0: if(++wait>36){wait=0;step++;}break;
                case 1:
                    Look(approach+Vector3.up*1.47f-p,1.4f);
                    if(++wait>=18){step++;wait=0;}break;
                case 2:
                    if(p.x<approach.x-.049f)key=Key.W;else step++;break;
                case 3:
                    Look(Cafe.wheel.position-p,2.55f);
                    if(++wait>26&&Cafe.AtWheel){step++;wait=0;key=Key.E;}break;
                case 4:
                    if(++wait>4)Look(new Vector3(1,-.16f,0),2.35f);
                    if(wait>78&&Cafe.Raised){step++;wait=0;}break;
                case 5:
                    Look(finish+Vector3.up*1.38f-p,1.31f);
                    if(p.x<finish.x-.09f)key=Key.W;else step++;break;
                case 6:
                    Look(Cafe.frame.position+Vector3.up*1.4f-p,3.3f);
                    if(++wait>75)step++;break;
            }
            InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
            InputSystem.QueueStateEvent(mouse,new MouseState{delta=delta});
            yield return null;
            chapter.Frame5();elapsed+=Time.deltaTime;Render5();Play5();DrawHud();
            p=Eye.transform.position;
            rows.AppendLine(FormattableString.Invariant($"{i},{key},{delta.x:F3},{delta.y:F3},{p.x:F3},{p.y:F3},{p.z:F3},{Cafe.Dial5*90:F2},{Cafe.stop.enabled},{Cafe.deck.enabled},{chapter.Falls5}"));
            Eye.Render();var prev=RenderTexture.active;RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();RenderTexture.active=prev;
            File.WriteAllBytes(Path.Combine(dir,"frame"+i.ToString("D4")+".jpg"),tex.EncodeToJPG(92));
            if(step==7)break;
        }
        File.WriteAllText(Path.Combine(dir,"Input.csv"),rows.ToString());
        InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);Time.captureDeltaTime=0;
        bool ok=step==7&&Cafe.Raised&&chapter.Falls5==0;
        Debug.Log("ATT_P5_INPUT "+(ok?"PASS":"FAIL")+" step="+step+" "+Eye.transform.position);
        Application.Quit(ok?0:1);
    }
    IEnumerator Benchmark(string dir){
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
        rt.Create();Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var timing=new FrameTiming[1];
        Debug.Log($"ATT_P5_TIMING {SystemInfo.deviceModel} / {SystemInfo.graphicsDeviceName} / {SystemInfo.batteryStatus} / {QualitySettings.names[QualitySettings.GetQualityLevel()]} / {SystemInfo.operatingSystem} / {FrameTimingManager.IsFeatureEnabled()}");
        Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        for(int r=0;r<3;r++){
            chapter.Cafe5();
            var log=new System.Text.StringBuilder("s,frame_ms,cpu_ms,gpu_ms,allocated_bytes,reserved_bytes\n",1024*1024);
            double t0=clock.Elapsed.TotalSeconds+4,prev=t0;
            while(clock.Elapsed.TotalSeconds-t0<60){
                elapsed=Time.realtimeSinceStartup;
                chapter.Idle5();Render5();Play5();DrawHud();Eye.Render();
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                double now=clock.Elapsed.TotalSeconds;
                if(now>=t0&&prev>=t0){
                    uint n=FrameTimingManager.GetLatestTimings(1,timing);
                    var f=n>0?timing[0]:default;
                    log.AppendLine(FormattableString.Invariant($"{now-t0:F5},{(now-prev)*1000:F4},{f.cpuFrameTime:F4},{f.gpuFrameTime:F4},{Profiler.GetTotalAllocatedMemoryLong()},{Profiler.GetTotalReservedMemoryLong()}"));
                }
                prev=now;
            }
            File.WriteAllText(Path.Combine(dir,"Cafe"+(r+1)+".csv"),log.ToString());
            Debug.Log("ATT_P5_BENCH "+(r+1));
        }
        Eye.targetTexture=null;rt.Release();Destroy(rt);Application.Quit();
    }
}
}
