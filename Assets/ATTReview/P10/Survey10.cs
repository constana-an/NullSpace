using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class ATTP4 {
    internal void Transfer10(string dir){
        void Check(bool ok){if(!ok)throw new IOException("B12 migration");}
        var old=folder;var src=Path.Combine(dir,"B12");
        folder=src;Store9(JsonUtility.ToJson(Site7(9)),JsonUtility.ToJson(Site7(8)));
        var raw=File.ReadAllText(Path9);folder=old;prior9="";
        Check(Import8(src)&&!Import8(src)&&w.point=="Last"&&File.ReadAllText(Path9)==raw);
        Check(Load8(true)&&w.point=="Aligned"&&replay);
        Check(Load8()&&!replay&&w.point=="Last"&&File.ReadAllText(Path.Combine(src,"tideglass.json"))==raw);
    }
}
public partial class Harbour {
    IEnumerator Run10(string dir,string mode,string path){
        yield return null;
        Debug.Log("ATT_P10_ID "+Application.buildGUID+" "+SystemInfo.graphicsDeviceName+" "+Application.unityVersion);
        if(mode=="timing"){
            var it=Timing10(dir);while(it.MoveNext())yield return it.Current;
        }else if(mode=="migrate")C.Transfer10(dir);
        else if(mode=="survey"){
            var it=Survey10(dir);while(it.MoveNext())yield return it.Current;
        }else{
            var it=Run9(dir,mode,path);while(it.MoveNext())yield return it.Current;
        }
        Debug.Log("ATT_P10_PASS "+mode);Application.Quit();
    }
    IEnumerator Timing10(string dir){
        var r=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);r.Create();
        Eye.enabled=false;Eye.targetTexture=r;Eye.aspect=16f/9;
        C.Rehearse7(true);stage.coast.Quality8(2);
        var log=new List<string>{"view,frame,ms"};
        var watch=System.Diagnostics.Stopwatch.StartNew();
        QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
        foreach(var name in new[]{"Street","Pools","Port","Twilight","Quay"}){
            Vector3 pos,dirn;
            ChapterSave v;
            switch(name){
                case "Street":v=ATTP4.Sample(1);v.open=true;pos=P(-178.84f,4.95f,4.72f);dirn=P(-175,5.3f,.71f);break;
                case "Pools":v=ATTP4.Sample(3);pos=Pool+P(0,1.65f,-2.7f);dirn=Pool+P(0,1.5f,7);break;
                case "Port":v=ATTP4.Sample(4);pos=Port+P(-2.45f,1.65f,-6.1f);dirn=Port+P(.15f,3.87f,0);break;
                case "Twilight":v=ATTP4.Sample(6);pos=P(30,7.95f,135);dirn=P(29.3f,8.16f,119);break;
                default:v=ATTP4.Site7(9);pos=Coast(165,-27.35f,.98f);dirn=Coast(169.55f,-26.92f,-5.49f);break;
            }
            v.feet=pos-Vector3.up*1.65f;C.Test6(v);C.Tick7(.32f);ResetViews();
            var rot=Quaternion.LookRotation(dirn-pos);
            double prev=watch.Elapsed.TotalSeconds;
            for(int j=-60;j<300;j++){
                C.Tick7(1f/60);
                Eye.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,22*Mathf.Sin(j*Mathf.PI/150),0)*rot);
                Eye.fieldOfView=66;
                stage.Frame8(this,true,(j+60)/60f);
                Eye.fieldOfView=66;Eye.Render();yield return null;
                double now=watch.Elapsed.TotalSeconds;
                if(j>=0)log.Add(FormattableString.Invariant($"{name},{j},{1000*(now-prev):F4}"));
                prev=now;
            }
            Debug.Log("ATT_P10_TIME "+name);
        }
        Eye.targetTexture=null;r.Release();Destroy(r);
        File.WriteAllLines(Path.Combine(dir,"Timing.csv"),log);
    }
    IEnumerator Survey10(string dir){
        var n=C.salt;
        C.Rehearse7(true);
        var shots=new List<string>{"image,x,y,z,pitch,yaw,fov"};
        var checks=new List<string>{"step,A,B,markA,markB"};
        var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);rt.Create();
        Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var jpg=new Texture2D(1600,900,TextureFormat.RGB24,false);
        void Steps(int count){for(int k=0;k<count;k++)C.Tick7(1f/60);}
        void Shot(string id,Vector3 pos,Vector3 aim,float fov=66){
            var rotation=Quaternion.LookRotation(aim-pos);
            foreach(bool yes in new[]{false,true}){
                n.Show(yes);ResetViews();
                Eye.transform.SetPositionAndRotation(pos,rotation);Eye.fieldOfView=fov;
                stage.Frame8(this,true,5.3f);Eye.fieldOfView=fov;
                Eye.Render();
                var old=RenderTexture.active;RenderTexture.active=rt;
                jpg.ReadPixels(new Rect(0,0,1600,900),0,0);jpg.Apply();RenderTexture.active=old;
                var name=id+(yes?"-B":"-A");
                File.WriteAllBytes(Path.Combine(dir,name+".jpg"),jpg.EncodeToJPG(95));
                shots.Add(FormattableString.Invariant($"{name},{pos.x:F3},{pos.y:F3},{pos.z:F3},{rotation.eulerAngles.x:F2},{rotation.eulerAngles.y:F2},{fov}"));
            }
        }
        void Aim(string id,Vector3 v){var p=Eye.transform.position;Shot(id,p,v);}
        C.Test6(new ChapterSave{alley=true});Steps(16);
        Aim("01-Home",Home+P(0,.45f,-6));
        Shot("02-Descent",P(-212,4.95f,73.95f),P(-212,4.51f,52));
        var v=ATTP4.Sample(1);v.feet=P(-181,3.3f,4);v.open=true;C.Test6(v);Steps(16);
        Shot("03-Cafe",P(-178.84f,4.95f,4.72f),P(-175,5.3f,.71f));
        Shot("04-Linen",P(-169.65f,4.95f,4.94f),P(-164.15f,7.03f,.37f));
        Shot("05-Bell",P(-159.16f,4.95f,4.95f),P(-154.89f,10.86f,.39f));
        yield return null;
        v=ATTP4.Sample(3);C.Test6(v);Steps(18);
        Aim("06-Pools",Pool+P(0,1.5f,7));
        v=ATTP4.Sample(3);v.feet=Pool+P(0,1.5f,9);v.states[0].tied=v.states[0].filled=true;
        C.Test6(v);Steps(20);Aim("07-Equal",Pool+P(1.02f,3.7f,13.58f));
        Require8(C.TestAction10(0),"start transfer");
        for(int j=1;j<=280;j++){
            Steps(1);n.Dress(C,5.3f,-.12f);
            float a=S.a.transform.localPosition.y+.12f,b=S.b.transform.localPosition.y+.12f;
            float ma=n.needles[0].localPosition.y,mb=n.needles[1].localPosition.y;
            Require8(Mathf.Abs(a+b-3)<.002f&&Mathf.Abs((ma-.42f)/.55f-a)<.001f&&Mathf.Abs((mb-.42f)/.55f-b)<.001f,"gauge");
            checks.Add(FormattableString.Invariant($"{j},{a:F4},{b:F4},{ma:F4},{mb:F4}"));
            if(j==66)Aim("08-Flow",Pool+P(1.02f,3.7f,13.58f));
            if(j==140){
                Aim("09-Rise",Pool+P(1.02f,3.7f,13.58f));
                Require8(b>2.99f&&C.TestAction10(1),"start return");
            }
        }
        Require8(!C.Story.states[0].lifted,"backflow");
        yield return null;
        v=ATTP4.Sample(4);C.Test6(v);Steps(16);
        Aim("10-Inverted",Port+P(.15f,3.87f,0));
        Require8(C.TestAction10(0),"rotate");Steps(100);
        Aim("11-Cross",Port+P(.15f,3.87f,0));
        Require8(C.TestAction10(0),"upright");Steps(100);
        Require8(C.TestAction10(2),"wrong gate");Steps(130);
        Require8(!C.Story.states[1].launched&&C.TestAction10(1),"wrong port safe");
        Aim("12-Gate",Port+P(.15f,2.35f,0));
        Require8(C.TestAction10(2),"launch");Steps(172);
        Require8(C.Story.states[1].launched,"port recovery");
        yield return null;
        v=ATTP4.Sample(5);C.Test6(v);Steps(16);Aim("13-Bay",Bay+P(0,.89f,7));
        v=ATTP4.Sample(6);v.feet=P(30,6.3f,137);C.Test6(v);Steps(16);
        Shot("14-Night",P(30,7.95f,135),P(29.3f,8.16f,119));
        v=ATTP4.Sample(7);v.feet=Coast(9.98f,23);C.Test6(v);Steps(16);
        Aim("15-Flight",Coast(17.61f,26.7f));
        yield return null;
        v=ATTP4.Site7(9);v.feet=Coast(161,-29);C.Test6(v);Steps(16);
        Shot("16-Quay",Coast(155,-27.35f),Coast(180,-25.51f,-3.34f));
        Shot("17-Cafe",Coast(164.46f,-27.35f,.98f),Coast(169.55f,-26.92f,-5.49f));
        Shot("18-Linen",Coast(174.96f,-27.35f,1),Coast(180.06f,-25.18f,-5.41f));
        Shot("19-Bell",Coast(181.34f,-27.35f,0),Coast(190.48f,-23.17f,-5.84f));
        File.WriteAllLines(Path.Combine(dir,"Shots.csv"),shots);
        File.WriteAllLines(Path.Combine(dir,"Levels.csv"),checks);
        Eye.targetTexture=null;rt.Release();Destroy(rt);Destroy(jpg);
        Debug.Log("ATT_P10_SURVEY shots="+(shots.Count-1)+" gauges="+(checks.Count-1));
    }
}
}
