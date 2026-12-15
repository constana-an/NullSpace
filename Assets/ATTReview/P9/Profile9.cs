using System;
using System.IO;
using UnityEngine;
namespace ATT {
public partial class ATTP4 {
    [Serializable] sealed class Profile9 {
        public int version=1;
        public string main, replay;
    }
    string Path9=>Path.Combine(folder,"tideglass.json");
    internal bool Empty9=>!File.Exists(Path9)&&!protectedFile&&!replay;
    string prior9="";
    static void Validate9(string main,string before){
        ChapterSave.Parse(main);
        if(before=="")return;
        var p=ChapterSave.Parse(before);
        if(!p.states[4].Intersect||p.states[4].dry||p.completed)throw new InvalidDataException("Expected pre-ebb");
    }
    void Store9(string main,string before,bool create=false){
        Validate9(main,before);
        string file=Path9,tmp=file+".new";
        string json=JsonUtility.ToJson(new Profile9{main=main,replay=before});
        Directory.CreateDirectory(folder);
        File.WriteAllText(tmp,json);
        if(!create&&File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        prior9=before;
    }
    void Commit9(string data,bool before){
        if(before)Store9(last,data);else Store9(data,prior9);
    }
    void Restart9(){
        reset=0;
        if(replay||protectedFile){Pause4(false);Tip("请先按 F5 返回主线");return;}
        var home=Fresh9();
        try{Store9(JsonUtility.ToJson(home),"");}
        catch(Exception){Pause4(false);Tip("重开失败，原进度已保留");return;}
        Restore4(home);Pause4(false);
    }
    bool Load9(bool before){
        ChapterSave state;
        string extra="";
        try{
            if(!File.Exists(Path9)){
                if(before){Tip("还没有退潮前的记录");return false;}
                state=Fresh9();
            }else{
                string raw=File.ReadAllText(Path9);
                var data=JsonUtility.FromJson<Profile9>(raw);
                if(data==null||data.version!=1||JsonUtility.ToJson(data)!=raw)throw new InvalidDataException();
                Validate9(data.main,data.replay);
                extra=data.replay;
                if(before&&extra==""){Tip("还没有退潮前的记录");return false;}
                state=ChapterSave.Parse(before?extra:data.main);
            }
        }catch(Exception ex){
            Debug.LogWarning("ATT_P9_READ "+ex.GetType().Name);
            protectedFile=true;
            if(!before&&(ex is ArgumentException||ex is InvalidDataException)){
                try{File.Move(Path9,Path9+".bad-"+Guid.NewGuid().ToString("N"));protectedFile=false;}
                catch(Exception){protectedFile=true;}
            }
            if(!before){replay=false;prior9="";Restore4(Fresh9());}
            Tip(protectedFile?"无法读取存档，已暂停写入":"原存档已备份，从头开始");return false;
        }
        protectedFile=false;replay=before;prior9=extra;Restore4(state);return true;
    }
    bool Import9(string source){
        if(!Empty9)return false;
        try{
            string a=Path.Combine(source,"chapter.json"),b=Path.Combine(source,"before.json");
            string main=File.ReadAllText(a),extra=File.Exists(b)?File.ReadAllText(b):"";
            if(File.Exists(b)&&extra=="")return false;
            var d=ChapterSave.Parse(main);
            // A pre-warehouse B11 checkpoint has no record of an explicit connection.
            if(!d.landed&&!d.dock.side&&d.dock.place!="helm"&&d.feet.x< -90){
                d.alley=true;main=JsonUtility.ToJson(d);
            }
            Store9(main,extra,true);
        }catch(Exception ex){Debug.LogWarning("ATT_P9_IMPORT "+ex.GetType().Name);return false;}
        return Load9(false);
    }
}
}
