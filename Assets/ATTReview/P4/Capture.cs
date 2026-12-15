using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ATT {
public partial class ATTP4 {
    void ResumeAll(string path){
        int count=0;
        foreach(var file in Directory.GetFiles(path,"*.json")){
            string input=File.ReadAllText(file);
            var sample=ChapterSave.Parse(input);
            Restore4(sample);string id=Path.GetFileNameWithoutExtension(file);
            var place=Feet;
            for(int i=0;i<32;i++)Tick4(Vector2.zero);
            Require(Pilot||actor.IsGrounded,"ungrounded "+id);
            Require(Vector3.Distance(place,Feet)<.4f,"drift "+id);
            Require(ship.door.gameObject.activeSelf==!sample.dock.bolt&&shutter.gameObject.activeSelf==!sample.laundry,"side routes "+id);
            Require(space.bridge.gameObject.activeSelf==State(5).bridge&&flood.gameObject.activeSelf!=Tower.dry,"world "+id);
            Require(ship.ladder.gameObject.activeSelf==sample.dock.ladder&&sample.seaTower==Tower.atB,"tower "+id);
            Require(cafe.Raised==(sample.open&&!sample.completed)&&sample.up==(cabin.transform.position.y>10),"lift "+id);
            if(id.EndsWith("-Before")){
                Hit(Press.G);
                for(int i=0;i<1080;i++)Tick4(Vector2.zero);
                Require(!Tower.dry&&flood.gameObject.activeSelf&&During&&ChapterSave.Parse(last).states[4].Intersect,"mid ebb");
            }
            Debug.Log("ATT_P4_RESUMED "+id+" "+Feet.ToString("F2"));count++;
        }
        Require(count>=50,"count "+count);
        Debug.Log("ATT_P4_ALL_SAVES "+count);
    }
    IEnumerator Record4(string path,string mode){
        string saves=Path.Combine(path,"Snapshots");
        int errors=0;
        yield return null;
        if(mode=="resume"){
            try{ResumeAll(saves);}catch(Exception e){Debug.LogError(e);errors++;}
            Application.Quit(errors);yield break;
        }
        Directory.CreateDirectory(saves);
        var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
        rt.Create();eye.enabled=false;eye.targetTexture=rt;eye.aspect=16f/9;
        var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        var rows=new List<string>{"route,frame,section,tick,x,y,z,grounded,pilot,water,sea,ebb,falls,point"};
        void Capture(string name){
            DrawWorld();eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();RenderTexture.active=old;
            File.WriteAllBytes(Path.Combine(path,name+".jpg"),tex.EncodeToJPG(91));
        }
        foreach(bool side in new[]{false,true}){
            int frame=0,ebbFrame=0;
            using(var path4=Journey(side).GetEnumerator()){
                while(true){
                    try{
                        if(!path4.MoveNext())break;
                        if(mode=="probe")continue;
                        if(tick%16==0){
                            string filename=RouteName+frame.ToString("D4");
                            Capture(filename);
                            var p=Feet;
                            rows.Add(FormattableString.Invariant($"{RouteName},{frame},{section},{tick},{p.x:F3},{p.y:F3},{p.z:F3},{actor.IsGrounded},{Pilot},{w.dock.level},{space.WaterY:F3},{space.TideTime:F3},{falls},{w.point}"));
                            frame++;
                        } else if(side||section!="Ebb")continue;
                        if(!side&&section=="Ebb"&&ebbFrame<480){
                            int local=tick-ebbStart;
                            if(local%4!=0&&tick%16!=0)continue;
                            if(local%4==0){Capture("Tide"+ebbFrame.ToString("D4"));ebbFrame++;}
                        }

                    }catch(Exception ex){Debug.LogError(ex);errors++;break;}
                    yield return null;
                }
            }
            Debug.Log("ATT_P4_CLIP "+RouteName+" frames="+frame+" ebb="+ebbFrame+" falls="+falls);
            if(errors>0)break;
        }
        foreach(var pair in spots)ChapterSave.Write(Path.Combine(saves,pair.Key+".json"),pair.Value);
        File.WriteAllLines(Path.Combine(path,"Timing.csv"),timings);
        File.WriteAllLines(Path.Combine(path,"Actions.csv"),actions);
        File.WriteAllLines(Path.Combine(path,"Replay.csv"),rows);
        var clip=space.horn.clip;
        if(clip){
            var samples=new float[clip.samples];clip.GetData(samples,0);
            using(var w2=new BinaryWriter(File.Create(Path.Combine(path,"Horn.raw"))))foreach(float sample in samples)w2.Write(sample);
        }
        eye.targetTexture=null;rt.Release();Destroy(tex);
        Debug.Log("ATT_P4_FILM errors="+errors+" saves="+spots.Count);Application.Quit(errors);
    }
}
}
