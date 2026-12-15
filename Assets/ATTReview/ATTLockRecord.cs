using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ATT {
public partial class ATTLock {
    IEnumerable<int> SeamDemo() {
        tick=0;
        var start=Dock("helm",2,true);start.z=10;
        Restore(start);Mark("trial start");
        Active(blockHigh,true);Physics.SyncTransforms();
        foreach(int i in Hold(1.4f,0,6,1))yield return i;
        Need(s.z==11.75f&&!s.upper,"demo blocked");Mark("blocked");
        foreach(int i in Hold(.6f,0,6))yield return i;
        Active(blockHigh,false);Physics.SyncTransforms();
        foreach(int i in Hold(.42f,0,6,1))yield return i;
        foreach(int i in Hold(.9f,0,8))yield return i;
        Need(s.Reserved&&!s.upper && s.speed==0,"demo stop");Mark("stopped astride");
        foreach(int i in Hold(.82f,0,6,1))yield return i;
        foreach(int i in Hold(.91f,0,10))yield return i;
        Need(s.upper && s.Reserved,"demo reverse");Mark("upper reverse");
        foreach(int i in Hold(2.04f,0,7,-1))yield return i;
        foreach(int i in Hold(.8f,0,7))yield return i;
        Need(!s.upper && !s.Reserved && s.transfers==2,"demo finish");Mark("lower again");
    }
    IEnumerator Record(string dir) {
        Directory.CreateDirectory(dir);
        var rt=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
        rt.Create();eye.enabled=false;eye.targetTexture=rt;eye.aspect=16f/9;
        var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        var rows=new List<string>{"clip,frame,tick,stage,x,y,z,water,valve,boatZ,deckY,rail,free,ladder,gate,helm,reserved,upper,transfers,grounded,rescues"};
        yield return null;
        int errors=0;
        foreach(string clip in new[]{"Main","Seam","Salt"}){
            using(var path=(clip=="Seam"?SeamDemo():Route(clip=="Salt",clip=="Main")).GetEnumerator()) {
                int n=0;
                while(true) {
                    try {
                        if(!path.MoveNext())break;
                        if(path.Current%4!=0)continue;
                        Window();eye.Render();var old=RenderTexture.active;RenderTexture.active=rt;
                        tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();RenderTexture.active=old;
                        File.WriteAllBytes(Path.Combine(dir,clip+n.ToString("D4")+".jpg"),tex.EncodeToJPG(91));
                        var p=Feet;
                        rows.Add(FormattableString.Invariant($"{clip},{n},{tick},{stage},{p.x:F3},{p.y:F3},{p.z:F3},{s.water:F3},{s.valve},{s.z:F3},{boat.position.y:F3},{s.Rail},{s.free},{s.ladder},{s.side},{s.helm},{s.Reserved},{s.upper},{s.transfers},{motor.IsGrounded},{rescues}"));
                        n++;
                    } catch(Exception ex){Debug.LogError(ex.ToString());errors++;break;}
                    yield return null;
                }
                Debug.Log("ATT_LOCK_CLIP "+clip+" frames="+n+" errors="+errors);
            }
        }
        File.WriteAllLines(Path.Combine(dir,"Replay.csv"),rows);
        eye.targetTexture=null;rt.Release();Destroy(tex);
        Debug.Log("ATT_LOCK_RECORD errors="+errors);Application.Quit(errors);
    }
}
}
