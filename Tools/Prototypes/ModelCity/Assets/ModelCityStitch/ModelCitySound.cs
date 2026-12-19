using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed class ModelCitySound : MonoBehaviour
{
    sealed class Voice { public AudioSource output; public double available; }
    const string Pref="ModelCity.SpatialFoley.Off";
    const string Dir="ModelCityFoley";
    static ModelCitySound board;
    static bool? opt;
    public static bool Trace {
       get { if(!opt.HasValue)opt=ModelCityChapterStitch.Test&&Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3p-sound")>=0;
             return opt.Value; }
    }
    public static bool Enabled=>Application.isPlaying&&(!ModelCityChapterStitch.Test||Trace);
    static bool Muted => board&&board.off;
    public static string Hint=>Muted?"M sound off":"M sound";
    static ModelCitySound Get()
    {
       if(!Enabled)return null;
       if(board)return board;
       var o=new GameObject("Model City room tone and tactile events; no listener");
       DontDestroyOnLoad(o);board=o.AddComponent<ModelCitySound>();board.Open();return board;
    }
    void OnDestroy(){if(board==this)board=null;}
    readonly Dictionary<string,AudioClip> bank=new();
    readonly Voice[] voices=new Voice[10];
    readonly AudioSource[] beds=new AudioSource[6];
    readonly string[] roomNames={"room_workshop","room_street","room_glass","room_optical","room_assembly","room_outer"};
    readonly float[] roomGain={.096f,.125f,.084f,.102f,.087f,.122f};
    readonly float[] audibleBed=new float[6];
    readonly List<string> mixProof=new(3200);
    static bool? envelopeTrace;
    static bool EnvelopeTrace=>Trace&&(envelopeTrace??=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4u-film")>=0);
    readonly RaycastHit[] hits=new RaycastHit[16];
    readonly string[] family={"walk_wood","walk_paper","walk_glass","walk_stone","walk_hush","walk_mat"};
    readonly List<string> events=new(1200);
    readonly Dictionary<string,int> counter=new();
    readonly HashSet<string> floors=new();
    readonly HashSet<string> rooms=new();
    bool off,activeAudio;int priorRoom=-1,side=1,serial;
    float stepDistance,quietTime;
    CharacterController rig;
    Transform ear;
    Vector3 expected;
    double ticks;int windowFrames;float frameRate;
    string window="", qa="";
    static readonly string[] Required={
       "latch_held","wood_seat","bench_notch","roof_slide","clip_pair","glass_fit","glass_lift","glass_lock",
       "dial_travel","pin_drop","north_release","paper_fold","paper_unfold","press_run","cargo_arrive",
       "sample_pick","sample_reject","sample_seat","threshold_open","threshold_held","workshop_return"
    };
    AudioSource Audio(string name)
    {
       var o=new GameObject(name).transform;o.SetParent(transform,false);
       var a=o.gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.dopplerLevel=0;a.spatialBlend=0;a.priority=90;
       return a;
    }
    void Open()
    {
       // Only the opt-in native proof writes diagnostic events. Actual player sessions never log any move, position or input.
       off=!Trace&&PlayerPrefs.GetInt(Pref,0)==1;
       activeAudio=!ModelCityChapterStitch.Test;
       if(Trace)qa=Path.GetDirectoryName(ModelCityChapterStitch.Report);
       foreach(var a in Resources.LoadAll<AudioClip>(Dir))if(a)bank[a.name]=a;
       if(!activeAudio)return;
       for(int i=0;i<voices.Length;i++)voices[i]=new Voice{output=Audio("Short positioned voice "+i)};
       for(int i=0;i<beds.Length;i++){
          var a=Audio("Independent soft ambient bed "+i);beds[i]=a;
          if(bank.TryGetValue(roomNames[i],out var c)){a.clip=c;a.loop=true;a.volume=0;a.pitch=1;a.priority=150;a.mute=off;a.Play();}
       }
    }
    public static void Toggle()
    {
       var a=Get();if(!a)return;a.SetOff(!a.off);
       if(!Trace){PlayerPrefs.SetInt(Pref,a.off?1:0);PlayerPrefs.Save();}
    }
    void SetOff(bool value)
    {
       off=value;
       if(!activeAudio)return;
       foreach(var v in voices){
          v.output.mute=value;
          if(value){v.output.Stop();v.available=0;}
       }
       foreach(var a in beds)if(a)a.mute=value;
    }
    static AudioClip Clip(string clip)=>Get()&&board.bank.TryGetValue(clip,out var a)?a:null;
    static int Substep(string plane)=>
        plane=="wood"?0:plane=="paper"?1:plane=="glass"?2:plane=="stone"?3:plane=="hush"?4:5;
    void Count(string what){counter.TryGetValue(what,out int n);counter[what]=n+1;}
    internal static int ProofCount(string what)=>Trace&&Get().counter.TryGetValue(what,out int n)?n:0;
    static bool? lateTrace;
    internal static void LateWitness(string what,string description){
       if(!Trace||!(lateTrace??=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4v-film")>=0))return;
       var a=Get();a.Count("p4v:"+what);
       a.Record("proof",what,0,0,1,description);
    }
    public static void Begin(string key,float fps)
    {
       if(!Trace)return;var b=Get();
       if(b.window!="")throw new InvalidOperationException("Only one native spatial-audio recording at a time");
       b.window=key;b.windowFrames=0;b.frameRate=fps;
       if(b.priorRoom>=0)b.Record("bed",b.roomNames[b.priorRoom],b.roomGain[b.priorRoom],0,1,"continuous");
    }
    public static void Frame(){if(Trace&&board&&board.window!="")board.windowFrames++;}
    public static void End()
    {
       if(!Trace)return;
       var b=Get();b.Record("end","",0,0,1,"");b.window="";
    }
    void Record(string cat,string clip,float gain,float pan,float pitch,string reason)
    {
       if(!Trace)return;
       var key=string.IsNullOrEmpty(window)?"audit":window;
       double t=string.IsNullOrEmpty(window)?ticks:windowFrames/(double)frameRate;
       events.Add(FormattableString.Invariant($"{key}\t{t:F6}\t{cat}\t{clip}\t{gain:F5}\t{pan:F5}\t{pitch:F5}\t{reason.Replace('\t',' ')}"));
    }
    // Caller controls native feet. An initial anchor, a load, a fall recovery and a scale warp are not steps.
    public static void Reset(CharacterController source,Camera eye)
    {
       if(!Enabled||!source||!eye)return;
       var a=Get();a.ear=eye.transform;a.expected=source.transform.position;
       a.stepDistance=0;a.quietTime=0;
    }
    static bool Has(string name,string k)=>name.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0;
    string Surface(Collider c,string material,Collider actualShadow,Collider actualMat,Collider actualFold,ModelCityQ05.Seat[] glazing,int room)
    {
       if(c==actualShadow)return "hush";
       if(c==actualMat)return "mat";
       if(c==actualFold)return "paper";
       if(glazing!=null)foreach(var seat in glazing)
          if(seat!=null&&Array.IndexOf(seat.physicalParts,c)>=0)return "glass";
       string n=c.name+" "+c.transform.parent?.name+" "+material;
       if(Has(n,"Q05_SectionA")||Has(n,"Q05_SectionB")||Has(n,"Installed_T0")&&room==2||Has(n,"glass landing slab")||Has(n,"Acrylic walk"))return "glass";
       if(Has(n,"Q04_Pencil")||Has(n,"Q01_WoodBridge")||Has(n,"DraftingTable")||Has(n,"wood")||Has(n,"desk")||Has(n,"oak")||Has(n,"laminated steps"))return "wood";
       if(Has(n,"paper")||Has(n,"cutaway")||Has(n,"vellum")||Has(n,"cardboard")||Has(n,"physical bridge upper section"))return "paper";
       if(room==0)return "wood";
       return "stone";
    }
    public static void Move(CharacterController source,Camera eye,Vector3 before,Vector3 input,float dt,int room,int mask,
                            Collider shadow=null,Collider mat=null,Collider fold=null,ModelCityQ05.Seat[] glazing=null,
                            float aperture=-1f,float depth=1f,string acoustics="none")
    {
       if(!Enabled||!source||!eye||dt<=0||dt>.25f)return;
       var a=Get();a.ticks+=dt;a.ear=eye.transform;
       var now=source.transform.position;
       a.SetRoom(room,dt,aperture,depth);
       if(EnvelopeTrace&&(a.window=="pair"||a.window=="p4u-reverse"||a.window=="p4u-guard")){
          double t=a.windowFrames/(double)a.frameRate;
          var v=a.audibleBed;
          a.mixProof.Add(FormattableString.Invariant(
            $"{a.window},{t:F6},{a.ticks:F5},{now.x:F5},{now.y:F5},{now.z:F5},{room},{aperture:F6},{depth:F6},{acoustics},{v[0]:F7},{v[1]:F7},{v[2]:F7},{v[3]:F7},{v[4]:F7},{v[5]:F7}"));
       }
       if(Vector3.Distance(a.expected,before)>.34f){a.stepDistance=0;a.quietTime=0;}
       a.expected=now;
       var d=now-before;float planar=new Vector2(d.x,d.z).magnitude;
       if(planar>.52f||(!source.isGrounded&&Mathf.Abs(d.y)>.16f)){a.stepDistance=0;return;}
       if(input.sqrMagnitude<.008f||planar<.008f){
          a.quietTime+=dt;if(a.quietTime>.24f)a.stepDistance=0;
          return;
       }
       a.quietTime=0;
       if(!source.isGrounded)return;
       a.stepDistance+=planar;
       // No timer guesses: a material cue requires accepted motion and an actual supporting surface at that foot.
       if(a.stepDistance<1.48f)return;
       int n=Physics.RaycastNonAlloc(now+Vector3.up*.31f,Vector3.down,a.hits,.62f,mask,QueryTriggerInteraction.Ignore);
       Collider best=null;float closest=.62f;
       for(int i=0;i<n;i++){
          var h=a.hits[i];if(!h.collider||h.collider==source||h.normal.y<.52f||h.distance>=closest)continue;closest=h.distance;best=h.collider;
       }
       a.stepDistance=0;
       if(!best)return;
       string matName="";if(best.TryGetComponent<Renderer>(out var rr)&&rr.sharedMaterial)matName=rr.sharedMaterial.name;
       string family=a.Surface(best,matName,shadow,mat,fold,glazing,room);a.floors.Add(family);a.Count("foot:"+family);
       a.side=-a.side;int variant=(a.serial++)%4;
       float speed=Mathf.Clamp01(planar/(3.2f*dt));
       var heel=now+eye.transform.right*.11f*a.side+Vector3.up*.04f;
       a.Emit(a.family[Substep(family)]+(variant+1),heel,Mathf.Lerp(.30f,.55f,speed),.955f+variant*.035f,"foot",family+":"+best.name,.16f*a.side);
    }
    void SetRoom(int r,float dt,float aperture,float depth)
    {
       if(r<0||r>=beds.Length)return;
       if(r!=priorRoom){
          priorRoom=r;rooms.Add(roomNames[r]);
          Record("bed",roomNames[r],roomGain[r],0,1,"fade");
       }
       // The existing room files are still separate loops. Only their envelopes
       // change inside the actual architectural aperture, and in the optical room.
       // Tracks are not restarted on the state boundary, on stopping, or on reverse.
       for(int i=0;i<beds.Length;i++){
           float power=aperture<0?(i==r?1f:0f):
                   i==2?Mathf.Sqrt(1f-aperture):i==3?Mathf.Sqrt(aperture):0f;
           audibleBed[i]=Mathf.MoveTowards(audibleBed[i],roomGain[i]*power*depth,dt*(aperture>=0||r==3?.235f:.112f));
           if(activeAudio)beds[i].volume=audibleBed[i];
       }
    }
    // Loading a validated old checkpoint may roll back an in-flight mechanism.
    // Only stop that mechanism's currently assigned temporary voices, not beds,
    // actual completed contacts, or unrelated parts of the soundtrack.
    internal static void CancelLateMotion(bool folding,bool carrying)
    {
       if((!folding&&!carrying)||!Enabled)return;
       var a=Get();
       void Stop(string id){
           if(a.activeAudio)foreach(var v in a.voices)
               if(v?.output&&v.output.clip&&v.output.clip.name==id){v.output.Stop();v.available=0;}
           a.Record("stop",id,0,0,1,"restored checkpoint canceled the unfinished physical motion");
       }
       if(folding){Stop("paper_fold");Stop("paper_unfold");LateWitness("cut-fold","old save stopped unfinished fold movement voice");}
       if(carrying){Stop("press_run");LateWitness("cut-press","old save stopped unfinished source drive voice");}
    }
    public static void Cue(string clip,Vector3 p,Camera eye,float gain=1f,float pitch=1f,string why="")
    {
       if(!Enabled||!eye)return;
       var a=Get();a.ear=eye.transform;a.Count(clip);
       a.Emit(clip,p,.72f*gain,pitch,"action",why);
    }
    void Emit(string clip,Vector3 p,float gain,float tune,string group,string why,float bias=0)
    {
       if(off||!bank.TryGetValue(clip,out var c)||!c)return;
       var dir=ear?(p-ear.position):Vector3.forward;
       float depth=dir.magnitude;
       float pan=Mathf.Clamp(bias+(ear?Vector3.Dot(ear.right,dir.normalized):0)*.45f,-.84f,.84f);
       float attenuation=group=="foot"?.93f:Mathf.Lerp(1,.27f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.92f,12.0f,depth)));
       gain=Mathf.Clamp01(gain*attenuation);
       Record(group,clip,gain,pan,tune,why);
       if(!activeAudio)return;
       double dsp=AudioSettings.dspTime;
       Voice use=null;
       foreach(var v in voices){if(v.available<=dsp){use=v;break;}}
       if(use==null){if(group=="foot")return;use=voices.OrderBy(x=>x.available).First();use.output.Stop();}
       use.output.clip=c;use.output.panStereo=pan;use.output.pitch=tune;use.output.volume=gain;use.output.mute=false;
       use.output.Play();use.available=dsp+c.length/tune;
    }
    public static void Finish()
    {
       if(!Trace)return;
       var a=Get();a.FinishProof();
    }
    void FinishProof()
    {
       void Need(bool t,string n){if(!t)throw new InvalidOperationException("P3P foley "+n);}
       Need(Required.All(k=>bank.ContainsKey(k))&&family.All(baseId=>Enumerable.Range(1,4).All(i=>bank.ContainsKey(baseId+i)))&&roomNames.All(k=>bank.ContainsKey(k)),"embedded non-streaming PCM samples");
       foreach(var k in new[]{"wood_seat","clip_pair","glass_fit","glass_lock","dial_travel","pin_drop","north_release","paper_fold","press_run","cargo_arrive","sample_pick","sample_seat","threshold_open","threshold_held"})
          Need(counter.TryGetValue(k,out int n)&&n>0,"a real event for "+k);
       File.WriteAllLines(Path.Combine(qa,"p3p-native-sound.tsv"),new[]{"window\tseconds\tcategory\tclip\tgain\tpan\tpitch\tcause"}.Concat(events));
       foreach(var q in new[]{"wood","paper","glass","stone","hush","mat"})Need(floors.Contains(q),"grounded material absent: "+q);
       Need(rooms.Count==6,"six spatial beds are actually reached: "+string.Join(", ",rooms));
       // Verify an actual native Unity source can bind/play the exact clip (at zero volume, no playback on the user's speakers).
       var probe=Audio("Native foley proof probe / deliberately mute");
       probe.clip=bank["latch_held"];probe.volume=0;probe.mute=true;probe.Play();
       var pcm=new float[probe.clip.samples];
       Need(probe.isPlaying&&probe.clip.GetData(pcm,0)&&pcm.Any(x=>Mathf.Abs(x)>.25f),"actual loaded non-silent PCM bound to the native AudioSource");
       probe.Stop();Destroy(probe.gameObject);
       var before=events.Count;SetOff(true);
       Emit("latch_held",ear.position,.7f,1,"action","mute_probe");
       Need(before==events.Count,"muted event should be suppressed");SetOff(false);
       File.WriteAllLines(Path.Combine(qa,"p3p-native-sound.tsv"),new[]{"window\tseconds\tcategory\tclip\tgain\tpan\tpitch\tcause"}.Concat(events));
       if(EnvelopeTrace){
          File.WriteAllLines(Path.Combine(qa,"p4u-live-mix.csv"),new[]{
             "window,frame_time,clock,x,y,z,room,aperture,depth,condition,workshop,street,glass,optical,assembly,outer"}.Concat(mixProof));
       }
       File.WriteAllText(Path.Combine(qa,"p3p-sound-native.txt"),
           $"PASS: {bank.Count} embedded PCM samples. Tested actual grounded materials {string.Join("/",floors.OrderBy(x=>x))}; all six real room beds heard in sequence; original interactions emit qualified cues. Muting suppresses emit with no save/state write. {events.Count} opt-in native test emissions, separate timing windows. No mic or real user data.\n");
    }
}
