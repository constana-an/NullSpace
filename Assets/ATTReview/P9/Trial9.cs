using System;
using System.IO;
using System.Collections;
using UnityEngine;
namespace ATT {
public partial class ATTP4 {
    internal string File9=>Path9;
    internal void Storage9(string sandbox){
        void Test(bool ok,string id){
            if(!ok)throw new IOException(id);
            Debug.Log("ATT_P9_CHECK "+id);
        }
        string source=Path.Combine(sandbox,"P8");
        Directory.CreateDirectory(source);
        string main=Path.Combine(source,"chapter.json"),other=Path.Combine(source,"before.json");
        string old=JsonUtility.ToJson(new ChapterSave()),b=JsonUtility.ToJson(Site7(8));
        Test(Empty9&&w.alley,"fresh-wrong-outlet");
        File.WriteAllText(main,old);File.WriteAllText(other,old);
        Test(!Import9(source)&&Empty9,"invalid-replay-rejected");
        File.WriteAllText(other,b);
        Directory.CreateDirectory(Path9+".new");
        Test(!Import9(source)&&Empty9,"interrupted-import");
        Directory.Delete(Path9+".new");
        Test(Import9(source)&&!Import9(source)&&w.alley,"import-once");
        string saved=File.ReadAllText(Path9);
        Test(Load9(true)&&replay&&Armed7,"replay-loaded");
        Restart9();Test(replay&&File.ReadAllText(Path9)==saved,"no-reset-from-preview");
        Test(Load9(false)&&!replay&&w.point=="Home","resume-main");
        Directory.CreateDirectory(Path9+".new");Restart9();
        Test(File.ReadAllText(Path9)==saved,"write-error-no-loss");
        Directory.Delete(Path9+".new");Restart9();
        Test(!Load9(true)&&w.point=="Home"&&w.alley,"restart-clears-replay");
        File.WriteAllText(Path9,"{broken");
        Test(!Load9(false)&&Empty9&&Directory.GetFiles(folder,"*.bad-*").Length==1,"corrupt-backup");
        Test(File.ReadAllText(main)==old&&File.ReadAllText(other)==b,"source-unchanged");
        File.WriteAllText(main,JsonUtility.ToJson(Site7(9)));File.Delete(other);
        Test(Import9(source)&&w.point=="Last"&&!Load9(true),"main-only");
    }
}
public partial class Harbour {
    IEnumerator Run9(string dir,string mode,string path){
        yield return null;
        Debug.Log("ATT_P9_ID "+Application.buildGUID+" "+Application.unityVersion+" "+SystemInfo.graphicsDeviceName);
        string saves=Path.Combine(dir,"Checkpoints");
        void Step(int n){for(int i=0;i<n;i++)C.Tick7(1f/60);}
        if(mode=="storage")C.Storage9(path);
        else if(mode=="comfort"){
            var csv=new System.Collections.Generic.List<string>{"fps,reduced,tick,roll,opacity"};
            foreach(int fps in new[]{30,60,120})foreach(bool reduced in new[]{false,true}){
                float start=0;
                int steps=Mathf.CeilToInt((reduced?.62f:Tideglass.Span)*fps);
                for(int i=0;i<=steps;i++){
                    float f=i/(float)steps,a=Tideglass.Roll(f,reduced),v=Tideglass.Shade(f);
                    Require8((!reduced||a==0)&&(v>.999f||Mathf.Abs(a-start)<9),"exposed angle");
                    Require8(f<.44f||f>.56f||v>.999f,"cover");
                    csv.Add(FormattableString.Invariant($"{fps},{reduced},{i},{a:F4},{v:F4}"));start=a;
                }
            }
            File.WriteAllLines(Path.Combine(dir,"Roll.csv"),csv);
            Debug.Log("ATT_P9_ANGLES "+(csv.Count-1));
        }
        else if(mode=="routes"){
            var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);
            var jpg=new Texture2D(1600,900,TextureFormat.RGB24,false);
            rt.Create();Eye.enabled=false;Eye.targetTexture=rt;Eye.aspect=16f/9;
            C.Rehearse7(true);int t=0;
            C.Shot9=id=>{
                stage.Frame8(this,true,t/60f);
                Eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
                jpg.ReadPixels(new Rect(0,0,1600,900),0,0);jpg.Apply();RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,id+".jpg"),jpg.EncodeToJPG(95));
            };
            foreach(bool side in new[]{false,true}){
                foreach(int tick in C.Route8(side)){
                    t=tick;
                    if(tick%90==0){stage.Frame8(this,true,tick/60f);yield return null;}
                }
                C.Shot9=null;
                Require8(C.Story.completed&&C.Story.point=="End"&&C.Rescue7==0,"route or fall");
            }
            Eye.targetTexture=null;rt.Release();Destroy(rt);Destroy(jpg);
            Require8(C.SaveCount8>=112,"checkpoints "+C.SaveCount8);
            File.WriteAllLines(Path.Combine(dir,"Routes.csv"),C.Times6());
            File.WriteAllLines(Path.Combine(dir,"Keys.csv"),C.Actions6());
            C.RoundTrip8(saves);
        }else if(mode=="resume"){
            C.Rehearse7(true);C.Resume8(saves);
        }else if(mode=="exit16"||mode=="dry"){
            if(mode=="exit16")C.Test6(ATTP4.Site7(8));
            Step(20);
            Require8(C.Armed7&&C.Locked7&&C.Gate7(),"pull");
            string saved=File.ReadAllText(C.File9);
            Step(960);C.Pause7(true);Step(45);C.Pause7(false);
            Require8(C.Locked7&&File.ReadAllText(C.File9)==saved,"mid-ebb");
            if(mode=="dry"){
                Step(970);Require8(C.Story.states[4].dry&&!C.Locked7&&C.Story.point=="Dusk","dry");
            }
        }else if(mode=="continue"){
            Step(20);Require8(C.Story.point=="Dusk"&&!C.Locked7,"dusk");
            foreach(int tick in C.Descent7())if(tick%300==0)yield return null;
            Require8(C.Rescue7==0&&C.Door7&&C.Story.point=="Last","last");
        }else if(mode=="return"){
            Step(20);Require8(C.Door7&&C.End7(),"return");Step(20);
            Require8(C.Story.completed&&C.Story.point=="End","end");
        }else if(mode=="end"){
            Step(20);Require8(C.Story.completed&&!C.End7(),"completed");
            string saved=File.ReadAllText(C.File9);
            Require8(C.Load8(true),"replay");Step(20);Require8(C.Gate7(),"replay pull");
            Step(1930);Require8(C.Story.states[4].dry&&File.ReadAllText(C.File9)==saved,"protected");
            Require8(C.Load8()&&C.Story.completed,"restore completed");
        }else throw new ArgumentException(mode);
        Debug.Log("ATT_P9_PASS "+mode);Application.Quit();
    }
}
}
