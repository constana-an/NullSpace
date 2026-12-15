using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class Archipelago {
    public AudioClip[] waves;
    AudioSource[] beds;
    AudioSource spot;
    bool previousDoor,previousBoat,previousTied,previousSwitch;
    float drip;
    bool wasHere;
    int priorDistrict;
    partial void StartSound6(){
        beds=new AudioSource[4];
        for(int i=0;i<4;i++){
            var a=new GameObject(waves[i].name).AddComponent<AudioSource>();
            a.transform.SetParent(transform,false);a.clip=waves[i];
            a.loop=true;a.playOnAwake=false;a.volume=0;
            a.spatialBlend=i==0?0:.47f;
            a.dopplerLevel=0;a.minDistance=4;a.maxDistance=50;a.rolloffMode=AudioRolloffMode.Linear;
            a.Play();beds[i]=a;
        }
        spot=new GameObject("Echo").AddComponent<AudioSource>();
        spot.transform.SetParent(transform,false);
        spot.rolloffMode=AudioRolloffMode.Linear;spot.minDistance=2;spot.maxDistance=25;
        spot.dopplerLevel=0;spot.spatialBlend=.74f;
        Sea.horn.clip=waves[7];Sea.horn.volume=.72f;
        priorDistrict=-1;drip=1.78f;
    }
    void Cue6(Vector3 pos,int clip,float gain){
        spot.transform.position=pos;spot.PlayOneShot(waves[clip],gain);
    }
    partial void RegionSound6(){
        if(C.Paused5||beds==null)return;
        var pos=Eye.transform.position;
        int d=C.District;
        var w=C.Story;
        bool port=d==4;
        bool ferry=d==2&&C.ship.IsPilot;
        var line=d==9?P(-14,8,161.4f):ferry?Balcony+P(0,4,9):Home+P(-1.25f,1,0);
        float dist=Vector3.Distance(pos,line);
        void Send(int i,float goal,Vector3 anchor){
            var a=beds[i];a.transform.position=anchor;
            a.volume=Mathf.MoveTowards(a.volume,goal,Time.deltaTime*.248f);
        }
        Send(0,port?.011f:d==7||d==6?.316f:d==1?.05f:.136f,pos);
        Send(1,.51f*Mathf.Clamp01(1-dist/18),line);
        Send(2,port?.443f:0,Port+P(0,6,0));
        Send(3,d==3||d==5||d==6||ferry?.414f:d==7?.18f:.053f,pos+P(1,-1.4f,3.66f));
        if(port&&(drip-=Time.deltaTime)<=0){
            Cue6(pos+P(-1.2f,1,2),4,.45f);drip=2.36f+.76f*Mathf.Sin(time6*.39f);
        }
        bool anchored=C.ship.BerthHigh||w.landed;
        if(wasHere){
            if(w.completed&&!previousDoor)Cue6(C.cafe.frame.position+P(-1.95f,1,2.25f),5,.66f);
            if(!previousBoat&&anchored)Cue6(Balcony+P(0,1,11),6,.44f);
            if(!previousTied&&w.states[0].tied)Cue6(Pool+P(-1,1,0),6,.58f);
            if(!previousSwitch&&w.states[2].bridge)Cue6(Bay+P(0,1,2),6,.57f);
            if(d==9&&priorDistrict!=9)Cue6(line,4,.38f);
        }
        previousBoat=anchored;previousDoor=w.completed;previousTied=w.states[0].tied;
        previousSwitch=w.states[2].bridge;priorDistrict=d;wasHere=true;
    }
    partial void StopSound6(){
        if(beds==null)return;
        foreach(var a in beds)if(a)Destroy(a.gameObject);
        if(spot)Destroy(spot.gameObject);
    }
}
}
