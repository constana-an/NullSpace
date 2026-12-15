using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class Afterlight {
    internal void Lens11(bool on){lens=on;}
    internal void Open11(float at){if(at==0)BeginDoor();opened=at;}
}
public partial class Harbour {
    IEnumerator Run11(string dir,string mode,string path){
        yield return null;
        Debug.Log("ATT_P11_ID "+Application.buildGUID+" "+SystemInfo.graphicsDeviceName+" "+Application.unityVersion);
        var it=mode=="profile"?Profile11(dir):mode=="ebb"||mode=="film"?Ebb11(dir,mode=="film"):Run10(dir,mode,path);
        while(it.MoveNext())yield return it.Current;
        Debug.Log("ATT_P11_PASS "+mode);Application.Quit();
    }
    IEnumerator Profile11(string dir){
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);rt.Create();
        Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        C.Rehearse7(true);stage.coast.Quality8(2);
        var rows=new List<string>{"view,frame,ms"};
        QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        foreach(var id in new[]{"Tower","Ropes","Door"}){
            bool door=id=="Door";
            C.Test6(ATTP4.Site7(door?9:8));C.Tick7(.32f);
            if(door)stage.Open11(0);
            else{Require8(C.Gate7(),"profile");C.Turn7(LastLight.Yaw,LastLight.Pitch);}
            stage.Lens11(id=="Ropes");
            ResetViews();
            var prev=watch.Elapsed.TotalSeconds;
            for(int j=-60;j<300;j++){
                for(int step=0;step<(door?1:5);step++)C.Tick7(1f/60);
                float t=(j+60)/60f;
                if(door)stage.Open11(t);
                stage.Frame8(this,true,door?t:t*5);
                Eye.Render();yield return null;
                double now=watch.Elapsed.TotalSeconds;
                if(j>=0)rows.Add(FormattableString.Invariant($"{id},{j},{1000*(now-prev):F4}"));
                prev=now;
            }
        }
        Eye.targetTexture=null;rt.Release();Destroy(rt);
        File.WriteAllLines(Path.Combine(dir,"Timing.csv"),rows);
    }
    IEnumerator Ebb11(string dir,bool film){
        int width=film?1280:1600,height=width*9/16,index=0;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        rt.Create();Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var jpg=new Texture2D(width,height,TextureFormat.RGB24,false);
        var csv=new List<string>{"frame,seconds,seaY,boatY,sag,lengthError,street,gate"};
        var k=C.lastLight;
        var eye=Eye.transform;
        C.Rehearse7(true);stage.coast.Quality8(2);
        void Step(int n){for(int j=0;j<n;j++)C.Tick7(1f/60);}
        void Save(string id,float t){
            stage.Frame8(this,true,t);Eye.Render();
            var old=RenderTexture.active;RenderTexture.active=rt;
            jpg.ReadPixels(new Rect(0,0,width,height),0,0);jpg.Apply();RenderTexture.active=old;
            var name=film?"f"+index.ToString("D4"):id;index++;
            File.WriteAllBytes(Path.Combine(dir,name+".jpg"),jpg.EncodeToJPG(film?92:96));
        }
        C.Test6(ATTP4.Site7(8));Step(20);
        Require8(C.Armed7&&C.Gate7(),"aligned");
        C.Turn7(LastLight.Yaw,LastLight.Pitch);
        for(int i=0;i<=1920;i++){
            if(i>0)Step(1);
            float t=i/60f,y=S.sea.position.y+.12f;
            k.Move(stage,y,t,C.Quiet5);
            bool street=S.streetFloor.gameObject.activeSelf,gate=C.flood.gameObject.activeSelf;
            Require8(street==(i==1920)&&gate!=street,"street "+i);
            Require8(k.lengthError<.003f,"rope length "+i+" "+k.lengthError);
            if(i>=720)Require8(Mathf.Abs(stage.boat.position.y-LastLight.Rest)<.002f&&k.sag<.05f,"moor "+i);
            csv.Add(FormattableString.Invariant($"{i},{t:F4},{y:F5},{stage.boat.position.y:F5},{k.sag:F5},{k.lengthError:F6},{street},{gate}"));
            if(i==600){
                float held=S.sea.position.y,clock=S.TideTime;
                C.Pause7(true);Step(35);
                Require8(held==S.sea.position.y&&clock==S.TideTime&&C.Locked7,"pause "+held+" "+S.sea.position.y+" "+clock+" "+S.TideTime);
                C.Pause7(false);
            }
            if(film?i%3==0:i%180==0||i==1920||i==1680){
                var id=(i/60).ToString("D2");
                Save("T"+id,t);
                var screen=Eye.WorldToViewportPoint(stage.boat.position);
                Require8(screen.x>.1f&&screen.x<.9f&&screen.y>.06f&&screen.y<.94f&&screen.z>0,"framing "+screen);
                if(!film&&(i%720==0||i==1920)){
                    var p=eye.position;var q=eye.rotation;
                    stage.Lens11(true);Save("Z"+id,t);stage.Lens11(false);
                    eye.SetPositionAndRotation(p,q);
                }
            }
            if(i%30==0)yield return null;
        }
        File.WriteAllLines(Path.Combine(dir,"Ebb.csv"),csv);
        if(!film){
            void View(string id,Vector3 pos,Vector3 aim){
                eye.SetPositionAndRotation(pos,Quaternion.LookRotation(aim-pos));Save(id,33);
            }
            View("Square",Coast(91,-27.35f),Coast(128,-20));
            View("Boat",Coast(104,-27.35f,-2),stage.boat.position);
            View("Lane",Coast(131,-27.35f),Coast(190,-20));
        }
        C.Test6(ATTP4.Site7(9));Step(20);
        Require8(C.Door7,"door");
        for(int j=-13;j<39;j++){
            float at=j<0?-1:j/20f;
            stage.Open11(at);var sea=S.sea.position;
            if(film||j==-1||j==13||j==30)Save(j<0?"Last":j<20?"Push":"Open",34+j/20f);
            Require8(S.sea.position==sea&&!C.Story.completed,"door leaked");
            if(j%8==0)yield return null;
        }
        Require8(C.End7(),"noon");stage.Open11(-1);Step(20);
        Require8(C.Story.completed&&!C.End7()&&Mathf.Abs(S.sea.position.y+.12f)<.001f,"return");
        for(int j=0;j<(film?64:1);j++){Save("Noon",36+j/20f);if(j%8==0)yield return null;}
        Eye.targetTexture=null;rt.Release();Destroy(rt);Destroy(jpg);
        Debug.Log("ATT_P11_SHOTS "+index);
    }
}
}
