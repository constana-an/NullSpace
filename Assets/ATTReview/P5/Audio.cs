using UnityEngine;
using System;
namespace ATT {
public partial class ATTLock {
    internal LockState Locks5=>s;
}
public partial class Meridian {
    AudioSource wind,spray,flow,bridge,gear;
    AudioClip offshore,foam,tension,clasp,gate,board,cup,click;
    bool muted,rotating,towing,closed,side,free;
    float previousVolume;
    int gearIndex;
    const int Hz=24000;
    // Filtered surf and short resonances. No sampled sound files.
    AudioClip Make(string id,float seconds,Func<float,float,float> wave){
        var rng=new System.Random(727+id.Length);
        var data=new float[(int)(seconds*Hz)];
        float low=0,band=0;
        for(int i=0;i<data.Length;i++){
            float t=i/(float)Hz,noise=2*(float)rng.NextDouble()-1;
            low+=(noise-low)*.051f;band+=(noise-band)*.286f;
            float source=seconds>4?low*1.8f+.19f*band:band;
            float gain=Mathf.Min(1,Mathf.Min(t*(seconds>4?4:350),(seconds-t)*(seconds>4?4:75)));
            data[i]=Mathf.Clamp(wave(t,source)*gain,-.95f,.95f);
        }
        var clip=AudioClip.Create(id,data.Length,1,Hz,false);
        clip.SetData(data,0);return clip;
    }
    static float Tone(float t,float f)=>Mathf.Sin(6.283185f*t*f);
    AudioClip Tap(string id,float f,float decay){
        return Make(id,1.44f,(t,n)=>Mathf.Exp(-decay*t)*(.29f*Tone(t,f)+.138f*Tone(t,f*2.724f)+.084f*Tone(t,f*4.19f))+
            .75f*n*Mathf.Exp(-47*t));
    }
    AudioSource Source(Transform parent,AudioClip loop,float amplitude,Vector3 offset=default,bool global=false){
        var channel=new GameObject(loop?loop.name:"Hardware").AddComponent<AudioSource>();
        channel.transform.SetParent(parent,false);channel.transform.localPosition=offset;
        channel.spatialBlend=global?0:.91f;channel.rolloffMode=AudioRolloffMode.Linear;
        channel.maxDistance=14;channel.minDistance=1.1f;channel.dopplerLevel=0;
        channel.playOnAwake=false;channel.volume=amplitude;
        if(loop){channel.clip=loop;channel.loop=true;channel.Play();}
        return channel;
    }
    partial void BeginSound(){
        previousVolume=AudioListener.volume;
        offshore=Make("Offshore",13,(t,n)=>n*(.58f+.21f*Tone(t,.154f)+.14f*Tone(t,.41f)));
        wind=Source(transform,offshore,.154f,default,true);
        foam=Make("Backwash",9,(t,n)=>n*(.58f+.29f*Tone(t,.333f)+.16f*Tone(t,.782f)));
        spray=Source(Cafe.frame,foam,.28f,new Vector3(.68f,.3f,0));
        flow=Source(chapter.ship.transform,foam,.15f,new Vector3(0,2,-5));
        bridge=Source(Cafe.wheel,null,.69f);
        gear=Source(chapter.ship.transform,null,.71f,new Vector3(0,2.61f,-5.9f));
        tension=Make("Hawser",.92f,(t,n)=>Mathf.Sin(3.415f*t)*(.126f*Tone(t,163+87*t+1.4f*Tone(t,9))+.31f*n));
        clasp=Tap("Detent",569,7.3f);click=Tap("Pawl",223,27);
        gate=Tap("Gate",66,6);board=Tap("Planks",127,14);cup=Tap("Porcelain",1460,4.8f);
        closed=chapter.ship.Locks5.Idle;free=chapter.ship.Locks5.free;side=chapter.ship.Locks5.side;
        muted=PlayerPrefs.GetInt("ATT5.Mute",0)!=0;
        if(muted)AudioListener.volume=0;
        if((Eye.transform.position-Cafe.frame.position).sqrMagnitude<35)bridge.PlayOneShot(cup,.19f);
    }
    float knock;
    partial void Play5(){
        if(!wind)return;
        if(chapter.Paused5){AudioListener.pause=true;return;}
        AudioListener.pause=false;
        var s=chapter.ship.Locks5;
        spray.volume=Cafe.Moving?.48f:Cafe.Raised?.32f:.211f;
        flow.volume=s.Idle?.21f:.56f;
        if(rotating&&!Cafe.Moving){bridge.PlayOneShot(board);knock=.134f;}
        if(knock>0&&(knock-=Time.deltaTime)<=0){bridge.PlayOneShot(board,.71f);bridge.PlayOneShot(clasp,.51f);}
        int tooth=Mathf.RoundToInt(Cafe.Dial5*9);
        if(Cafe.Moving&&tooth!=gearIndex)bridge.PlayOneShot(click,.46f);
        rotating=Cafe.Moving;gearIndex=tooth;
        if(!closed&&s.Idle)gear.PlayOneShot(clasp);
        if((closed&&!s.Idle&&!s.towing)||side&&!s.side)gear.PlayOneShot(gate);
        if(s.towing&&!towing||s.free!=free||s.side&&!side)gear.PlayOneShot(tension);
        towing=s.towing;free=s.free;closed=s.Idle;side=s.side;
    }
    partial void EndSound(){
        if(!offshore)return;
        AudioListener.volume=previousVolume;AudioListener.pause=false;
        foreach(var clip in new[]{offshore,foam,tension,clasp,gate,board,cup,click})if(clip)Destroy(clip);
        foreach(var source in new[]{wind,spray,flow,bridge,gear})if(source)Destroy(source.gameObject);
    }
}
}
