using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class Archipelago {
    IEnumerator Record6(string dir,bool route){
        Directory.CreateDirectory(dir);
        yield return null;
        int width=route?960:1440,height=width*9/16;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);rt.Create();
        var file=new Texture2D(width,height,TextureFormat.RGB24,false);
        Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var table=new List<string>{"image,section,tick,x,y,z,fov,detail,ropes,roll"};
        int tick=0;
        void Shot(string id,int fov=66){
            Eye.fieldOfView=fov;Draw6();Eye.fieldOfView=fov;
            Eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            file.ReadPixels(new Rect(0,0,width,height),0,0);file.Apply();RenderTexture.active=old;
            File.WriteAllBytes(Path.Combine(dir,id+".jpg"),file.EncodeToJPG(route?89:96));
            var v=Eye.transform.position;
            table.Add(FormattableString.Invariant($"{id},{C.Segment6},{tick},{v.x:F3},{v.y:F3},{v.z:F3},{fov},{quality},{ropeL.gameObject.activeSelf},{Sea.Roll4:F1}"));
        }
        void View(string id,Vector3 pos,Vector3 point,int fov=66){
            Eye.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(point-pos));
            Shot(id,fov);
        }
        if(route){
            var args=Environment.GetCommandLineArgs();
            quality=Array.IndexOf(args,"-attLow")>=0?0:Array.IndexOf(args,"-attMedium")>=0?1:2;
            C.Cost5(quality==0);
            int n=0;
            string last="";
            foreach(int frame in C.Visit6()){
                tick=frame;
                time6=frame/60f;
                if(last!=C.Segment6){last=C.Segment6;Debug.Log("ATT_P6_ROUTE "+last+" "+tick);}
                if(frame%120==0)yield return null;
                if(last=="Ladder"||last=="Lift"||last=="Laundry"||last=="Bay"||last=="Port"||last=="Pools"||last=="Canal"||last=="Link"||last=="Tower"||last=="Loop"){
                    if(frame%18==0&&(quality==2||last=="Bay"||last=="Laundry"))Shot("run"+(n++).ToString("D4"));
                }
            }
            File.WriteAllLines(Path.Combine(dir,"Actions.csv"),C.Actions6());
            File.WriteAllLines(Path.Combine(dir,"Times.csv"),C.Times6());
            Debug.Log("ATT_P6_VISIT PASS "+n+" captured, falls="+C.Falls5);
        }else{
            time6=1.47f;
            var v=ATTP4.Sample(2);C.Test6(v);Shot("01-Portal");
            v.dock.z=17;C.Test6(v);Shot("02-Roof");
            v.dock.z=24;C.Test6(v);Shot("03-Berth");
            View("03-Rings",Balcony+P(0,1.318f,10.17f),Balcony+P(0,.6f,12.12f),82);
            if(!ropeR.gameObject.activeSelf||!ropeL.gameObject.activeSelf)throw new Exception("Lines");
            v=ATTP4.Sample(3);C.Test6(v);Shot("04-Water");
            View("05-Cascade",Pool+P(-3.88f,4.46f,-2.67f),Pool+P(1,1,9));
            v.states[0].filled=v.states[0].tied=true;C.Test6(v);
            View("06-Fill",Pool+P(0,3.13f,2.84f),Pool+P(.1f,1.46f,10));
            v=ATTP4.Sample(4);C.Test6(v);Shot("07-Port");
            View("08-Ceiling",Port+P(-5.7f,1.66f,-1),Port+P(-.31f,7.4f,1.86f),80);
            v.states[1].turns=1;C.Test6(v);Shot("09-Turn");
            v.states[1].turns=2;v.states[1].port=v.states[1].launched=true;C.Test6(v);
            View("10-Tender",Port+P(-5.7f,1.69f,5.65f),Port+P(.7f,.81f,6));
            v=ATTP4.Sample(5);C.Test6(v);Shot("11-Broken");
            View("11-Shore",Bay+P(-1.19f,1.66f,2.196f),Bay+P(5.67f,-1.74f,16),76);
            var b=v.states[2];b.tide=1;b.ring=0;b.left=true;C.Test6(v);
            for(int q=0;q<=2;q++){
                quality=q;View("12-Reflection"+q,Bay+P(0,1.66f,-3.71f),Bay+P(0,-1,9));
            }
            b.right=b.bridge=true;C.Test6(v);Shot("13-Complete");
            b.crossed=true;v.feet=Bay+P(0,0,13);C.Test6(v);Shot("14-Vespers");
            v.laundry=true;v.feet=P(-14,6.3f,163.2f);v.pitch=1;v.yaw=180;C.Test6(v);Shot("15-Laundry");
            C.Test6(ATTP4.Sample(6));Shot("16-Channel");
            View("17-Loop",P(146,61,37),P(208,16,115),52);
            View("18-Descending",P(186,24.63f,144),P(226,21.34f,144));
            v=ATTP4.Sample(7);C.Test6(v);Shot("19-Beam");
            View("20-Sisters",P(207,38,58),P(240,25,70),62);
            View("21-Fresnel",Landing+P(0,1.65f,0),Coast(5.71f,38.28f,2.54f));
            v.seaTower=v.states[4].atB=true;v.feet=BDoor;v.yaw=Quaternion.LookRotation(-Axis).eulerAngles.y;
            C.Test6(v);Shot("22-Offshore");
            C.Test6(new ChapterSave());
            var sites=JsonUtility.FromJson<Survey>(survey.text).views;
            for(int j=0;j<sites.Length;j++){
                if(j==1)C.Test6(ATTP4.Sample(1));
                if(j==2)C.Test6(ATTP4.Sample(3));
                if(j==4)C.Test6(ATTP4.Sample(5));
                if(j==5)C.Test6(ATTP4.Sample(6));
                if(j==6)C.Test6(ATTP4.Sample(7));
                if(j==7){
                    var end=ATTP4.Sample(7);var st=end.states[4];
                    st.aimA=st.aimB=1;
                    st.split=st.lockA=st.lockB=st.gateA=st.gateB=st.dry=st.street=true;
                    end.feet=Coast(200,-29);C.Test6(end);
                }
                var s=sites[j];View("V"+(j+1).ToString("D2"),s.p,s.p+s.dir,75);
            }
        }
        File.WriteAllLines(Path.Combine(dir,"Cameras.csv"),table);
        Eye.targetTexture=null;rt.Release();Destroy(rt);Destroy(file);
        Debug.Log("ATT_P6_CAPTURE PASS "+(table.Count-1));Application.Quit();
    }
}
}
