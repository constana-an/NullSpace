using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class ModelCitySoundBuild
{
    const int Hz=32000;
    const string Destination="Assets/ModelCityStitch/Resources/ModelCityFoley";
    const double Tau=2*Math.PI;
    sealed class Noise
    {
       uint v;public double Slow,Mid,Fast;
       public double Low=>Slow;public double Brush=>Mid-Slow;public double Grain=>Fast-Mid;
       public Noise(string seed){uint a=2166136261;foreach(char c in seed){a^=c;a*=16777619;}v=a==0?1:a;}
       public void Next(){
          v^=v<<13;v^=v>>17;v^=v<<5;
          double q=(v&65535)/32767.5-1;
          Slow+=.026*(q-Slow);Mid+=.12*(q-Mid);Fast+=.58*(q-Fast);
       }
    }
    static double C(double x)=>Math.Max(0,Math.Min(1,x));
    static double Tap(double t,double decay,double attack=.004)
    {if(t<0)return 0;return (1-Math.Exp(-t/attack))*Math.Exp(-t/decay);}
    static double S(double f,double t)=>Math.Sin(Tau*f*t);
    static double Soft(double k)=>k/(1+.35*Math.Abs(k));
    static double Foot(int kind,int variant,double t,Noise q)
    {
       double h=.88+variant*.074,lag=.030+.010*variant,foot=t-lag;
       double toe=Tap(foot,.075,.014),heel=Tap(t,.049,.0025);
       if(kind==0) return .21*heel*S(104*h,t)+.095*heel*S(196*h,t)+.23*q.Brush*heel+.14*q.Grain*toe+
                         .09*Tap(foot,.080)*S(156*h,foot);
       if(kind==1) return .105*heel*S(115*h,t)+(.34*q.Grain+.24*q.Brush)*toe+
                         .17*q.Grain*Tap(t-.083,.034,.004);
       if(kind==2) return .105*heel*S(198*h,t)+.09*Tap(t,.062)*S(382*h,t)+.064*Tap(t,.037)*S(656*h,t)+
                         .22*heel*q.Grain+.16*toe*q.Brush;
       if(kind==3) return .245*heel*S(84*h,t)+.10*heel*S(155*h,t)+.34*q.Grain*heel+.27*toe*q.Brush;
       if(kind==4) return .13*heel*S(102*h,t)+Tap(t,.111,.026)*(.23*q.Brush+.14*q.Grain)+.06*q.Low*toe;
       return .247*heel*S(67*h,t)+.15*heel*q.Low+.30*toe*q.Brush+.043*q.Grain*heel;
    }
    static double Mechanical(string name,double t,Noise q)
    {
       double Ring(double at,double f,double decay,double strength)
       {double a=t-at;return strength*Tap(a,decay)*(.66*S(f,a)+.24*S(1.57*f,a)+.10*S(2.79*f,a));}
       double Scratch(double at,double decay,double gain,double attack=.006)
       {double r=t-at;return gain*Tap(r,decay,attack)*(q.Brush*.48+q.Grain*.71);}
       double Strike(double at,double f,double decay,double c) => Ring(at,f,decay,c)+Scratch(at,decay*.52,c*.65);
       double Hinge(double at,double f,double d,double v)
       {double u=t-at;return u<0?0:v*Tap(u,d,.032)*(.58*q.Brush+.28*S(f+20*u,u)+.14*S(2.24*f,u));}
       switch(name){
         case "latch_held":return Strike(.002,163,.057,.26)+Strike(.057,279,.048,.17)+Scratch(.052,.116,.15);
         case "wood_seat":return Strike(0,112,.063,.32)+Strike(.081,167,.052,.23)+Scratch(.009,.061,.16);
         case "bench_notch":return Scratch(.002,.108,.23)+Hinge(0,82,.10,.09)+Strike(.122,172,.066,.235);
         case "roof_slide":return Hinge(.021,78,.227,.18)+Scratch(.037,.25,.24,.025)+Strike(.503,131,.05,.18);
         case "clip_pair":return Strike(.005,415,.049,.22)+Strike(.092,535,.065,.24)+Ring(.120,883,.040,.09);
         case "glass_fit":return Scratch(.005,.085,.21)+Strike(.052,361,.091,.23)+Ring(.059,695,.047,.050);
         case "glass_lift":return Scratch(.008,.11,.23)+Strike(.085,290,.063,.128);
         case "glass_lock":return Strike(.049,379,.067,.14)+Strike(.139,224,.092,.20);
         case "dial_travel":return Hinge(.0,86,.146,.18)+Scratch(.005,.232,.17)+Strike(.122,252,.056,.15)+Strike(.357,319,.058,.10);
         case "pin_drop":return Strike(.006,413,.070,.29)+Strike(.048,576,.042,.14)+Ring(.032,825,.041,.071);
         case "north_release":return Strike(.018,253,.091,.24)+Strike(.087,188,.12,.13)+Scratch(.081,.11,.12);
         case "paper_fold":return Scratch(.022,.189,.37,.035)+Scratch(.122,.154,.235,.021)+Scratch(.356,.098,.30,.012)+Strike(.585,117,.079,.15);
         case "paper_unfold":return Scratch(.022,.218,.32,.044)+Scratch(.167,.168,.23,.029)+Scratch(.365,.087,.16);
         case "press_run":return Strike(.011,96,.114,.23)+Hinge(.015,74,.204,.24)+Scratch(.043,.267,.17,.024)+Strike(.454,136,.073,.154);
         case "cargo_arrive":return Strike(.015,141,.079,.28)+Scratch(.065,.092,.13)+Strike(.154,257,.063,.116);
         case "sample_pick":return Scratch(.018,.085,.18)+Strike(.054,221,.057,.135);
         case "sample_reject":return Strike(.019,132,.070,.218)+Scratch(.027,.10,.13);
         case "sample_seat":return Strike(.007,188,.082,.24)+Strike(.063,219,.050,.147);
         case "threshold_open":return Strike(.009,151,.075,.193)+Hinge(.043,96,.35,.17)+Scratch(.055,.247,.193,.04);
         case "threshold_held":return Strike(.013,103,.095,.24)+Strike(.062,188,.074,.187)+Scratch(.1,.148,.118);
         case "workshop_return":return Strike(.007,139,.068,.225)+Ring(.059,261,.105,.16)+Scratch(.062,.108,.11);
       }
       throw new ArgumentException(name);
    }
    static double[] Bed(string seed,int kind,int count)
    {
       var q=new Noise(seed);
       var wind=new double[224];var fine=new double[2080];
       for(int j=0;j<wind.Length;j++){q.Next();wind[j]=q.Fast;}
       for(int j=0;j<fine.Length;j++){q.Next();fine[j]=q.Fast;}
       // True periodized estimates: first and last samples approach the same phase and slope.
       double Smooth(double[] k,double u){
          double a=u*k.Length;int j=(int)a;double s=a-j;s=s*s*(3-2*s);
          return (1-s)*k[j%k.Length]+s*k[(j+1)%k.Length];
       }
       var a=new double[count];double span=count/(double)Hz;
       for(int j=0;j<count;j++){
          double t=j/(double)Hz,u=j/(double)count;
          double cyclic=(.79+.21*S(.25,t+kind*1.45))*(.91+.09*S(.375,t+.4));
          double drone=0,sum=0;
          for(int k=0;k<6;k++){
             int w=41+kind*14+k*(9+kind%3);
             sum+=S(w/span,t+kind*.07+k*.23)*(.012-k*.00135);
          }
          double low=Smooth(wind,u),grain=Smooth(fine,u);
          drone=.093*low+.035*grain;
          if(kind==1||kind==5)drone=.133*low+.068*grain;
          if(kind==3)drone=.107*low+.047*grain+S(58,t+.175)*.011;
          a[j]=Soft(cyclic*(drone+sum));
       }
       return a;
    }
    static void Wav(string f,double[] pcm,double target)
    {
       double top=pcm.Max(s=>Math.Abs(s));if(top<.000001)throw new Exception("empty clip "+f);
       using var w=new BinaryWriter(File.Open(f,FileMode.Create,FileAccess.Write));
       void Tag(string id){foreach(char x in id)w.Write((byte)x);}
       Tag("RIFF");w.Write(36+pcm.Length*2);Tag("WAVE");Tag("fmt ");w.Write(16);w.Write((short)1);w.Write((short)1);
       w.Write(Hz);w.Write(2*Hz);w.Write((short)2);w.Write((short)16);Tag("data");w.Write(2*pcm.Length);
       double scale=target/top;
       foreach(double x in pcm)w.Write((short)Math.Round(Math.Max(-1,Math.Min(1,x*scale))*32767));
    }
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          Directory.CreateDirectory(Destination);
          string[] feet={"wood","paper","glass","stone","hush","mat"};
          var keys=new List<string>();
          void Write(string key,double duration,Func<double,Noise,double> sample,double target)
          {
             var p=new double[(int)(duration*Hz)];var n=new Noise(key);
             for(int j=0;j<p.Length;j++){
                n.Next();double t=j/(double)Hz,tail=C((duration-t)/.041);
                p[j]=Soft(sample(t,n))*tail*tail;
             }
             Wav(Path.Combine(Destination,key+".wav"),p,target);keys.Add(key);
          }
          for(int k=0;k<feet.Length;k++)for(int variant=0;variant<4;variant++){
             int kind=k,take=variant;
             Write("walk_"+feet[k]+(variant+1),.43,(t,q)=>Foot(kind,take,t,q),
                k==4?.26:k==1?.38:k==5?.40:.50);
          }
          var actions=new[]{"latch_held","wood_seat","bench_notch","roof_slide","clip_pair","glass_fit","glass_lift","glass_lock",
             "dial_travel","pin_drop","north_release","paper_fold","paper_unfold","press_run","cargo_arrive",
             "sample_pick","sample_reject","sample_seat","threshold_open","threshold_held","workshop_return"};
          foreach(string cue in actions)Write(cue,
              cue=="roof_slide"||cue=="paper_fold"||cue=="threshold_open"?.96:cue=="press_run"||cue=="dial_travel"||cue=="paper_unfold"?.78:.52,
              (t,q)=>Mechanical(cue,t,q),cue=="paper_fold"||cue=="paper_unfold"?.43:cue=="press_run"?.48:.55);
          var rooms=new[]{"room_workshop","room_street","room_glass","room_optical","room_assembly","room_outer"};
          for(int k=0;k<rooms.Length;k++){
             Wav(Path.Combine(Destination,rooms[k]+".wav"),Bed(rooms[k],k,Hz*8),.36);
             keys.Add(rooms[k]);
          }
          AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
          foreach(string key in keys){
             var f=Destination+"/"+key+".wav";var a=AssetImporter.GetAtPath(f) as AudioImporter;
             if(!a)throw new Exception("not imported "+f);
             var spec=a.defaultSampleSettings;spec.loadType=AudioClipLoadType.DecompressOnLoad;spec.compressionFormat=AudioCompressionFormat.PCM;spec.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
             a.defaultSampleSettings=spec;a.forceToMono=true;a.loadInBackground=false;
             a.SaveAndReimport();
          }
          if(keys.Count!=51||keys.Distinct().Count()!=keys.Count)throw new Exception("incomplete PCM bank");
          PlayerSettings.bundleVersion="0.66.0";AssetDatabase.SaveAssets();
          File.WriteAllText(Path.Combine(qa,"p3p-sound-build.txt"),"51 project-original WAVs: 24 material steps, 21 contact/mechanical one-shots, six soft loop beds. No speech, music, samples from outside the project, recording, mixer surgery, lights or scene assets modified.\n");
          EditorApplication.Exit(0);
       }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p3p-build-fail.txt"),e.ToString());EditorApplication.Exit(96);}
    }
}
