using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace ATT {
[Serializable] public class P3State {
    public int version=1,level,spot;
    public bool tied,filled,lifted,box;
    public int turns;
    public bool port,launched,raised;
    public int tide,ring=-1;
    public bool left,right,bridge,crossed;
    public int tabs,laps,next;
    public bool towerRoute;
    public int aimA,aimB=2;
    public bool split,lockA,lockB,gateA,gateB,atB,dry,street;
    public bool Aligned=>tide==1&&ring==0&&left&&right;
    public bool Intersect=>aimA==1&&aimB==aimA&&split&&lockA&&lockB&&gateA&&gateB;
    public bool Valid(int expected) {
        if(version!=1||level!=expected||level<3||level>7||spot<0||spot>5)return false;
        if(filled&&!tied||lifted&&!filled||box&&!lifted||turns<0||turns>2||
           launched&&(turns!=2||!port)||raised&&!launched)return false;
        if(tide<0||tide>2||ring< -1||ring>1||bridge&&!Aligned||crossed&&!bridge)return false;
        if(tabs<0||tabs>7||next<0||next>3||laps<0||towerRoute&&tabs!=7)return false;
        if(aimA<0||aimA>2||aimB<0||aimB>2||gateA&&!lockA||gateB&&!lockB||
           dry&&(!Intersect||atB)||street&&!dry)return false;
        return true;
    }
    public static void Write(string path,P3State value) {
        if(!value.Valid(value.level))throw new InvalidDataException("P3 state");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tmp=path+".new";
        File.WriteAllText(tmp,JsonUtility.ToJson(value),new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    public static P3State Read(string path,int level) {
        if(!File.Exists(path))return null;
        string json=File.ReadAllText(path);
        var state=JsonUtility.FromJson<P3State>(json);
        if(state==null || !state.Valid(level)||JsonUtility.ToJson(state)!=json)
            throw new InvalidDataException("P3 incompatible snapshot");
        return state;
    }
}
}
