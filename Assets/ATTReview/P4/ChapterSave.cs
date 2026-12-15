using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace ATT {
[Serializable] public sealed class ChapterSave {
    public int version=4;
    public string point="Home";
    public Vector3 feet=Route4.Home;
    public float yaw=180,pitch=12;
    public bool open,alley,landed,salt,laundry,cage,up,seaTower,completed;
    public LockSave dock=new LockSave();
    public P3State[] states={new P3State{level=3},new P3State{level=4},new P3State{level=5},new P3State{level=6},new P3State{level=7}};
    public bool Valid(){
        if(version!=4||string.IsNullOrEmpty(point)||dock==null||!dock.Valid()||states==null||states.Length!=5||
            !(feet.sqrMagnitude<400000)||feet.y< -31||feet.y>38||!(Mathf.Abs(pitch)<=86)||!(Mathf.Abs(yaw)<=360))return false;
        for(int i=0;i<5;i++)if(states[i]==null||!states[i].Valid(i+3))return false;
        if(landed&&(dock.place!="helm"||dock.z!=LockState.End||alley)||up&&!cage||
           salt&&!dock.bolt||completed&&!states[4].dry||states[4].atB!=seaTower)return false;
        if(landed && !dock.ladder || (states[4].dry||seaTower)&&!states[3].towerRoute)return false;
        return true;
    }
    public static ChapterSave Parse(string json){
        var a=JsonUtility.FromJson<ChapterSave>(json);
        if(a==null||!a.Valid()||JsonUtility.ToJson(a)!=json)throw new InvalidDataException("Invalid chapter save");
        return a;
    }
    public static void Write(string file,string json){
        Parse(json);Directory.CreateDirectory(Path.GetDirectoryName(file));
        var tmp=file+".new";
        File.WriteAllText(tmp,json,new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
}
public static class Route4 {
    public static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    public static readonly Vector3 Home=P(-212,35,155),Dock=P(-128,0,48),Pool=P(-80,12.3f,88),
        Port=P(-37.55f,3.3f,115),Bay=P(0,6.3f,130),Canal=P(180,24,84),
        Balcony=P(-80,12,62),Wrong=P(-163,3,62),Lift=P(-40,3.3f,99);
    public static readonly Vector3 Axis=P(-335,0,-202).normalized;
    public static Vector3 Coast(float d,float h,float offset=0)=>ATTP3.Coast(d,h,offset);
    public const int Count=112;
    public static Vector3 Turn(float index){
        float a=4*Mathf.PI*index/Count;
        return P(240,36-26*index/Count,70)+6.85f*(Axis*Mathf.Cos(a)+Vector3.Cross(Vector3.up,Axis)*Mathf.Sin(a));
    }
    public static Vector3 Landing=>Coast(5,36);
    public static Vector3 BDoor=>Coast(383,-3);
    public static Vector3[] Promenade(){
        return new[]{P(-212,35,157),P(-212,35,156),P(-212,27.5f,144),P(-212,27.5f,140),P(-212,21.5f,128),P(-212,21.5f,124),P(-212,15.5f,112),P(-212,15.5f,108),P(-212,9.5f,96),P(-212,9.5f,92),P(-212,3.3f,80),P(-212,3.3f,41),P(-208,3.3f,37),P(-208,3.3f,2),P(-205.9f,3.3f,2)};
    }
}
}
