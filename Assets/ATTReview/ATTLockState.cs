using UnityEngine;
using System;
using System.IO;
using System.Text;

namespace ATT {
[Serializable]
public sealed class LockSave {
    public int version=1;
    public int level=1;
    public bool free,rail,ladder,bolt,side;
    public string place="quay";
    public float z=LockState.Berth;
    public bool Valid() {
        if(version!=1||level<0||level>2||rail&&!free||ladder&&!rail||bolt&&!free||
           side&&(!ladder||level!=2)||!(z>=LockState.Berth&&z<=LockState.End))return false;
        if(place!="helm" && z!=LockState.Berth)return false;
        switch(place) {
            case "quay":return true;
            case "arch":return level==0;
            case "boat":return rail&&level>=1;
            case "store":return ladder||rail&&level==2;
            case "helm":return level==2 && ladder && Mathf.Abs(z-6)>=LockState.Half+.2f && Mathf.Abs(z-LockState.Seam)>=LockState.Reserve;
            default:return false;
        }
    }
    public static LockSave Read(string file,out string reason) {
        reason=null;
        if(!File.Exists(file))return null;
        try {
            var json=File.ReadAllText(file);
            var data=JsonUtility.FromJson<LockSave>(json);
            if(data!=null && data.Valid() && JsonUtility.ToJson(data)==json)return data;
            reason="存档版本或内容不匹配";
        } catch(Exception ex){reason=ex.Message;}
        return null;
    }
    public void Write(string file) {
        if(!Valid())throw new InvalidOperationException("Unsafe lock snapshot");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var temp=file+".tmp";
        File.WriteAllText(temp,JsonUtility.ToJson(this),new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(temp,file,null);
        else File.Move(temp,file);
    }
}

public sealed class LockState {
    public const float Berth=-1.3f, Track=2.32f, Seam=14, End=24, Half=1.8f, Reserve=2.25f;
    public enum Valve { Closed,Switching,Well,Head }
    public Valve valve;
    public float water=1.5f,target=1.5f,tow,z=Berth,speed,lateral;
    public bool free,ladder,bolt,side,towing,helm,upper,jam;
    public int transfers;
    float switchTime;
    public bool Idle=>valve==Valve.Closed&&!towing;
    public bool Rail=>tow==1;
    public int Level=>Mathf.RoundToInt(water/1.5f);
    public bool Reserved=>Mathf.Abs(z-Seam)<Reserve;
    public bool AtGate=>Mathf.Abs(z-6)<Half+.2f;
    public bool Traffic=>Reserved||AtGate;
    public float Deck=>water+.3f;
    public bool Mid=>Idle && Rail && Level==1;
    public bool Full=>Idle && Rail && Level==2 && !helm;
    public bool Route(int direction,bool areaOccupied,bool rider) {
        if(direction!=1 && direction!=-1 || helm||side||areaOccupied||towing)return false;
        if(!Idle && !(jam&&direction<0))return false;
        if(rider && (!Rail || direction>0 && Level!=1 || direction<0 && water<=1.5f))return false;
        float next=jam?1.5f:water+direction*1.5f;
        if(next<0 || next>3 || next==water)return false;
        jam=false;
        target=next;
        // Closed dwell between endpoints. There is never an instant with both feeds open.
        valve=Valve.Switching; switchTime=.28f;
        return true;
    }
    public bool Tow() {
        if(!Idle||Level!=1||!free||Rail)return false;
        return towing=true;
    }
    public void Advance(float dt,Func<float,bool> blocked) {
        if(towing) {
            tow=Mathf.MoveTowards(tow,1,dt/2.2f);
            towing=tow<1;
            return;
        }
        if(valve==Valve.Closed)return;
        if(valve==Valve.Switching) {
            switchTime-=dt;
            if(switchTime<=0)valve=target>water?Valve.Head:Valve.Well;
            return;
        }
        float next=Mathf.MoveTowards(water,target,dt*.72f);
        jam=next>water&&blocked(next);
        if(jam)return;
        water=next;
        if(water==target)valve=Valve.Closed;
    }
    public bool Gate() {
        if(!Idle||!ladder||Level!=2||Traffic||(!helm && z!=Berth))return false;
        side=!side;return true;
    }
    // Track-space coordinates are continuous across the two mouths. Only the owner changes.
    public void Sail(float dt,Vector2 input,Func<bool,bool> blocked) {
        if(!helm)return;
        speed=Mathf.MoveTowards(speed,Mathf.Clamp(input.y,-1,1)*3.1f,dt*7);
        float next=Mathf.Clamp(z+speed*dt,Berth,End);
        if(!side && Mathf.Abs(next-6)<Half+.21f){
            speed=0;return;
        }
        bool entering=z<=Seam-Reserve&&next>Seam-Reserve || z>=Seam+Reserve&&next<Seam+Reserve;
        if(entering && blocked(!upper)) {
            z=Seam+(upper?Reserve:-Reserve);
            speed=0;return;
        }
        // Enter the guide before the bow reaches the lintel, allow steering in the open canal.
        float clearance=.55f*Mathf.Clamp01((Mathf.Min(Mathf.Abs(next-Seam),Mathf.Abs(next-6))-Reserve)/2f);
        clearance*=Mathf.Clamp01((next-Berth)/3);
        lateral=Mathf.Clamp(lateral+input.x*dt*.75f,-clearance,clearance);
        if(next==End||next==Berth)speed=0;
        z=next;
        if(upper?z<Seam:z>=Seam){upper=!upper;transfers++;}
    }
    public static LockState Restore(LockSave s) {
        if(!s.Valid())throw new InvalidDataException("Invalid lock checkpoint");
        return new LockState {water=s.level*1.5f,target=s.level*1.5f,free=s.free,tow=s.rail?1:0,ladder=s.ladder,
            bolt=s.bolt,side=s.side,helm=s.place=="helm",z=s.z,upper=s.z>Seam};
    }
}
}
