using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace ATT {
public partial class ATTP3 {
    void Probe(string id,string mode){
        int fail=0;
        try{
            folder=Path.Combine(Application.temporaryCachePath,"ATT_"+Guid.Parse(id).ToString("N"));
            if(mode=="seed"){
                foreach(var route in new[]{PoolsRoute(),DockRoute(),BayRoute(),CanalRoute(),TowerRoute()})
                    foreach(int tickIndex in route){if(Level==5&&s.crossed&&s.spot==1&&!Busy)break;}
                Use(Key.Master);Rest(18);Need(!s.dry,"mid-ebb");
            }else{
                for(int level=3;level<=7;level++){
                    Select(level);Rest(.4f);
                    Need(motor.IsGrounded&&(level==3?s.spot==3:level==4?s.spot==3:level==5?s.bridge&&s.crossed&&s.spot==1:level==6?s.towerRoute&&s.laps==2:s.Intersect&&!s.dry&&ebb<0),"relaunch");
                    if(level==5){quiet=lowCost=true;foreach(int i in Go(0,6,180)){}Need(!s.crossed,"reopen");}
                }
                Use(Key.Master);Rest(32.2f);Need(s.dry,"dry replay");Use();Rest(.6f);
                Select(7);Rest(.3f);Need(s.street&&motor.IsGrounded,"street load");
                Select(7,false,true);Need(!s.dry&&s.Intersect&&!s.street,"pre-ebb");
                Rest(1);Select(7);Need(s.dry&&s.street,"replay preserves normal save");
            }
            Debug.Log("ATT_P3_PROBE "+mode+" OK");
        }catch(Exception ex){Debug.LogError(ex.ToString());fail++;}
        Application.Quit(fail);
    }
    IEnumerable<int> TideRoute(){
        tick=0;Use(Key.Master);
        for(int i=0;i<1920;i++){Tick(Vector2.zero);yield return tick;}
        Need(s.dry,"32s gate");
    }
    IEnumerator Record(string dirPath){
        Directory.CreateDirectory(dirPath);
        var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
        rt.Create();eye.enabled=false;eye.targetTexture=rt;eye.aspect=16f/9;
        var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        var rows=new List<string>{"clip,frame,tick,x,y,z,grounded,rescues,waterA,waterB,turns,bridge,crossed,laps,tabs,aimA,aimB,both,sea,boatY,ropes,street,gate"};
        void Snap(string file){
            Mirror();eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();RenderTexture.active=old;
            File.WriteAllBytes(Path.Combine(dirPath,file+".jpg"),tex.EncodeToJPG(93));
        }
        yield return null;
        int errors=0,index=0;
        string[] names={"Water","Dock","Bay","Canal","Towers","Ebb"};
        foreach(var route in new[]{PoolsRoute(),DockRoute(),BayRoute(),CanalRoute(),TowerRoute(),TideRoute()}){
            string clip=names[index++];int n=0;
            using(var path=route.GetEnumerator()){
                while(true){
                    try{
                        if(!path.MoveNext())break;
                        if(path.Current%(clip=="Canal"?24:4)!=0)continue;
                        if(clip=="Bay"&&n==0){
                            float old=pitch;pitch=16;Pose();
                            lake.enabled=false;Snap("Shore");lake.enabled=true;Snap("Mirror");
                            lowCost=true;Refresh(0);Snap("Low");lowCost=false;Refresh(0);pitch=old;Pose();
                        }
                        if(clip=="Ebb"){
                            eye.transform.SetPositionAndRotation(Coast(200,Mathf.Max(-13.7f,SeaY+3),1.5f),Quaternion.LookRotation(dir+Vector3.down*.39f));
                            Snap("Near"+n.ToString("D4"));
                            if(n==0||n==179||n==329||n==479)Snap("Boat"+n);
                            Pose();
                        }
                        Snap(clip+n.ToString("D4"));
                        var p=Feet;
                        rows.Add(FormattableString.Invariant($"{clip},{n},{tick},{p.x:F3},{p.y:F3},{p.z:F3},{motor.IsGrounded},{rescues},{AHeight:F3},{1.5f+Transfer:F3},{s.turns},{s.bridge},{s.crossed},{s.laps},{s.tabs},{s.aimA},{s.aimB},{s.Intersect},{SeaY:F4},{skiff.position.y:F3},{ropes.gameObject.activeSelf},{streetFloor.gameObject.activeInHierarchy},{exitSeal.gameObject.activeInHierarchy}"));
                        n++;
                    }catch(Exception ex){Debug.LogError(ex.ToString());errors++;break;}
                    yield return null;
                }
            }
            Debug.Log("ATT_P3_CLIP "+clip+" frames="+n+" errors="+errors);
            if(errors>0)break;
        }
        if(errors==0){
            int j=0;
            foreach(int frame in StreetRoute()){
                if(frame%12!=0)continue;
                if(j==0)Snap("Street");
                Snap("StreetWalk"+j.ToString("D4"));j++;
                yield return null;
            }
            Snap("Door");Debug.Log("ATT_P3_CLIP StreetWalk frames="+j);
            using(var writer=new BinaryWriter(File.Create(Path.Combine(dirPath,"Horn.raw"))))
                foreach(float sample in sound)writer.Write(sample);
        }
        File.WriteAllLines(Path.Combine(dirPath,"Replay.csv"),rows);
        eye.targetTexture=null;rt.Release();Destroy(tex);
        Debug.Log("ATT_P3_FILM errors="+errors);Application.Quit(errors);
    }
}
}
