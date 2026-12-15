using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class Afterlight {
    IEnumerator Inspect(string dir,string mode,string path){
        Directory.CreateDirectory(dir);
        yield return null;
        bool film=mode=="film"||mode=="lens";lens=mode=="lens";
        int width=film?1280:1600,height=width*9/16;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        rt.Create();var jpg=new Texture2D(width,height,TextureFormat.RGB24,false);
        Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
        var csv=new List<string>{"frame,seconds,seaY,boatY,cables,street,gate,eyeX,eyeY,eyeZ,pitch,yaw,fov"};
        var file=Path.Combine(path,"chapter.json");
        var prior=Path.Combine(path,"before.json");
        void Check(bool ok,string label){
            if(!ok){Debug.LogError("ATT_P7_FAIL "+label+" "+C.Story.point+" "+Height+" "+Tide);Application.Quit(7);throw new Exception(label);}
        }
        void Save(string id){
            Paint();Eye.Render();
            var back=RenderTexture.active;RenderTexture.active=rt;
            jpg.ReadPixels(new Rect(0,0,width,height),0,0);jpg.Apply();RenderTexture.active=back;
            File.WriteAllBytes(Path.Combine(dir,id+".jpg"),jpg.EncodeToJPG(film?91:96));
            var p=Eye.transform.position;var a=Eye.transform.eulerAngles;
            csv.Add(FormattableString.Invariant($"{id},{Tide:F4},{Height:F4},{boat.position.y:F4},{cables[0].gameObject.activeSelf&&cables[1].gameObject.activeSelf},{S.streetFloor.gameObject.activeSelf},{C.flood.gameObject.activeSelf},{p.x:F3},{p.y:F3},{p.z:F3},{a.x:F3},{a.y:F3},{Eye.fieldOfView:F2}"));
        }
        void View(string id,Vector3 position,Vector3 target){
            Eye.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));Save(id);
        }
        void Settle(){for(int j=0;j<20;j++)C.Tick7(1f/60);}
        void Prime(){
            Settle();Check(C.Armed7&&C.Locked7&&Tide==0,"resume before lever");
            Check(C.Gate7(),"pull");C.Turn7(0,16);
            Check(File.Exists(file)&&File.Exists(prior),"stable save");
            Check(ChapterSave.Parse(File.ReadAllText(prior)).states[4].Intersect,"prior");
        }
        Debug.Log("ATT_P7_START "+mode+" "+C.Story.point);
        if(mode=="tour"){
            C.Rehearse7(true);
            foreach(var tick in C.Visit6()){
                if(tick%600==0)yield return null;
                if(tick%240==0)Paint();
            }
            Check(C.Rescue7==0&&C.Story.completed&&C.Story.point=="End","route");
            File.WriteAllLines(Path.Combine(dir,"Journey.csv"),C.Times6());
        }else if(mode=="end"){
            Check(C.Story.completed&&C.Story.point=="End","continued completion");
            var json=File.ReadAllText(file);
            Settle();Check(!C.End7(),"duplicate");Save("EndLoaded");
            C.Recover7();Settle();Check(C.Armed7&&C.Locked7&&C.Gate7(),"replay");
            for(int i=0;i<1930;i++)C.Tick7(1f/60);
            Check(C.Story.states[4].dry&&File.ReadAllText(file)==json,"protected completion");
        }else if(mode=="return"){
            Settle();Check(C.Story.point=="Last"&&C.Door7,"last checkpoint");
            Save("LastLoaded");
            BeginDoor();opened=1.41f;Save("Opened");
            Check(C.End7()&&C.Story.completed,"finish");opened=-1;Settle();
            Save("Coffee");Check(Height>-.01f&&ChapterSave.Parse(File.ReadAllText(file)).completed,"noon");
        }else if(mode=="continue"){
            Settle();Check(C.Story.states[4].dry&&!C.Locked7&&C.Story.point=="Dusk","dry resume");
            // Follow the original spiral with the same controller used in play.
            foreach(int tick in C.Descent7()){
                if(tick%300==0)yield return null;
                if(tick==720)Save("Spiral");
            }
            Check(C.Rescue7==0&&C.Door7&&C.Story.point=="Last","walk to gate");
            Check(ChapterSave.Parse(File.ReadAllText(file)).point=="Last","last written");
        }else if(mode.StartsWith("exit")){
            int second=int.Parse(mode.Substring(4));
            Prime();
            var json=File.ReadAllText(file);
            for(int j=0;j<second*60;j++)C.Tick7(1f/60);
            C.Turn7(168,2);C.Pause7(true);
            float held=Height;float gate=S.TideTime;
            for(int j=0;j<45;j++)C.Tick7(1f/60);
            Check(held==Height&&gate==S.TideTime&&C.Locked7,"pause");
            C.Pause7(false);C.Turn7(0,16);
            Check(json==File.ReadAllText(file)&&C.Armed7&&C.Locked7,"no mid-save");Save("Exit"+second);
        }else{
            Prime();
            int n=0;
            for(int frame=0;frame<=1920;frame++){
                if(frame!=0)C.Tick7(1f/60);
                time=frame/60f;
                if(frame==1)C.Turn7(0,16);
                if(frame<1920)Check(!C.Story.states[4].dry&&C.Locked7,"gate too early "+frame);
                if(film){
                    if(frame%3==0&&frame<1920)Save("f"+(n++).ToString("D4"));
                }else if(frame%240==0||frame==1||frame==1860){
                    Save(frame==1?"First":"T"+(frame/60).ToString("D2"));
                    if(frame%240==0){
                        var main=Eye.transform.position;lens=true;
                        Save("Z"+(frame/60).ToString("D2"));lens=false;Eye.transform.position=main;
                    }
                    if(frame==720||frame==1920){
                        var e=Eye.transform;var pos=e.position;var rot=e.rotation;
                        View("Hull"+frame,Coast(110,-17.02f,.44f),boat.position);
                        e.SetPositionAndRotation(pos,rot);
                    }
                }
                if(frame%60==0)yield return null;
            }
            Check(C.Story.states[4].dry&&S.streetFloor.gameObject.activeSelf&&!C.flood.gameObject.activeSelf,"open at 32");
            Settle();Check(ChapterSave.Parse(File.ReadAllText(file)).states[4].dry,"dry write");
            if(!film&&mode=="stills"){
                View("Vista",Coast(30,10,4),Coast(175,-22));
                View("Arcade",Coast(106,-27.34f),Coast(156,-21));
                View("Boat",Coast(111,-27.34f,-.27f),boat.position);
                View("OldTown",Coast(131,-27.34f),Coast(231,-20));
                View("Scuff",Coast(117,-20.14f,-.64f),boat.position+P(0,-.26f,0));
                View("Window",Coast(106,-27.34f,-1.69f),Coast(104.67f,-26.9f,-7));
                View("Laundry",Coast(126,-27.34f),Coast(144,-13));
                View("Vows",Coast(139,-27.33f),Coast(144,-12));
                View("Tower",Coast(342,-27.34f),Coast(390,-17));
                View("Threshold",Coast(378,-27.88f),Coast(386,-28.35f));
                C.Load7(9);Settle();Save("Last");BeginDoor();opened=.59f;Save("Push");opened=1.42f;Save("Portal");
                Check(C.End7(),"enter");opened=-1;Settle();time=1.7f;Save("Noon");
                C.NoonShot7();Settle();Save("Original");
                C.Test6(ATTP4.Sample(2));
                View("Paint",cShip()+P(2.72f,.33f,.5f),cShip()+P(0,-.192f,0));
                Vector3 cShip()=>C.ship.skin.position;
                C.Test6(new ChapterSave());
                View("Home",P(-211.3f,36.66f,155.82f),P(-213.66f,36.42f,154.14f));
                var laundry=ATTP4.Sample(6);laundry.laundry=true;laundry.feet=P(-14,6.3f,163.21f);C.Test6(laundry);
                View("Torn",P(-14,7.96f,163.21f),P(-14,8.14f,161));
            }
        }
        File.WriteAllLines(Path.Combine(dir,mode+".csv"),csv);
        Debug.Log("ATT_P7_PASS "+mode+" frames="+(csv.Count-1)+" falls="+C.Rescue7+" point="+C.Story.point);
        Eye.targetTexture=null;rt.Release();Destroy(rt);Destroy(jpg);Application.Quit();
    }
}
public partial class ATTP4 {
    internal IEnumerable<int> Descent7(){
        int frames=0;
        var points=new List<Vector3>();
        for(int i=0;i<=Count;i++)points.Add(Turn(i));
        points.Add(Coast(12,10));points.Add(Coast(94,-29));points.Add(Coast(200,-29));points.Add(Coast(383.76f,-30));
        foreach(var point in points){
            for(int j=0;j<3500;j++){
                var delta=point-Feet;delta.y=0;
                if(delta.magnitude<(point.y>10?.196f:.08f))break;
                yaw=Direction(delta);pitch=9;Tick4(new Vector2(0,Mathf.Min(1,delta.magnitude*8)));yield return ++frames;
            }
        }
    }
}
}
