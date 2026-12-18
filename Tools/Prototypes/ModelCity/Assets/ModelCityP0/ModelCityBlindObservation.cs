using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>Only counts in-game landmarks. It never persists player transforms or raw input.</summary>
public sealed class ModelCityBlindObservation {

  public const float WindowSeconds=45f, GlanceSeconds=.35f, HoldSeconds=1.5f;
  public readonly struct Mark {
    public readonly string name,detail;
    public readonly float atSeconds;
    public readonly int stage;
    public Mark(string name,string detail,float time,int stage){this.name=name;this.detail=detail;this.atSeconds=time;this.stage=stage;}
  }
  readonly Action<Mark> report;
  public float Seconds {get;private set;}
  public bool Gate {get;private set;}
  public bool Glance {get;private set;}
  public bool Held {get;private set;}
  public bool Closed {get;private set;}
  public float MaxHold {get;private set;}
  public bool PlayerFinished {get;private set;}
  float finishTime,dwell;
  int lastStage;
  public ModelCityBlindObservation(Action<Mark> report) {this.report=report??throw new ArgumentNullException(nameof(report));}
  public int HintCount {get;private set;}
  public int SolutionHintCount {get;private set;}
  void M(string name,string note=""){report(new Mark(name,note,Seconds,lastStage));}
  public void Hint(int level,int stage){
     if(Closed||stage<0||stage>10||(level!=1&&level!=2))return;
     lastStage=stage;HintCount++;
     if(level==2)SolutionHintCount++;
     M("optional_hint",level==1?"observation":"direction");
  }
  public void Start(){M("session_start","neutral ending; opt-in");}
  public void Use(string interaction,int stage,Vector3 feet,int zone) {
     if(Closed)return;lastStage=stage;M("interaction",interaction);
     if(interaction!="finish"||PlayerFinished||stage!=11)return;
     PlayerFinished=true;finishTime=Seconds;M("completion");
     if(InViewingBay(feet,zone)){
        Gate=true;M("already_beyond_frame_at_completion");
     }
  }
  static bool InViewingBay(Vector3 feet,int zone)=>zone==1&&feet.x>=87.18f&&feet.x<89.4f&&
       Mathf.Abs(feet.z-31f)<1.13f&&feet.y>=-.14f&&feet.y<.41f;
  // A head-direction proxy, not eye tracking. The camera must actually face *through*
  // the old red frame, not merely point west from anywhere in the level.
  public static bool ViewThroughFrame(Vector3 feet,Vector3 eye,Vector3 gaze,int zone) {
     if(!InViewingBay(feet,zone)||!float.IsFinite(gaze.x)||!float.IsFinite(gaze.y)||!float.IsFinite(gaze.z))return false;
     var ray=gaze.normalized;if(ray.x>-.44f)return false;
     float cross=(86.78f-eye.x)/ray.x;
     if(cross<=0f)return false;
     var v=eye+ray*cross;
     if(v.y<.22f||v.y>2.22f||Mathf.Abs(v.z-31f)>.77f)return false;
     Vector3 axis=(new Vector3(62.4f,2.75f,31f)-eye).normalized;
     return Vector3.Dot(ray,axis)>.79f;
  }
  public void Sample(float dt,bool focused,int zone,int stage,Vector3 feet,Vector3 eye,Vector3 gaze) {
     if(Closed)return;
     lastStage=stage;
     if(!focused){dwell=0;return;}
     if(!float.IsFinite(dt)||dt<=0)return;
     dt=Mathf.Min(dt,.10f);
     Seconds+=dt;
     if(!PlayerFinished)return;
     if(Seconds-finishTime>=WindowSeconds){End("observation_window_elapsed");return;}
     if(!InViewingBay(feet,zone)){dwell=0;return;}
     if(!Gate){Gate=true;M("passed_frame_after_completion");}
     if(!ViewThroughFrame(feet,eye,gaze,zone)){dwell=0;return;}
     dwell+=dt;MaxHold=Mathf.Max(MaxHold,dwell);
     if(!Glance&&dwell>=GlanceSeconds){Glance=true;M("lookback_glance");}
     if(!Held&&dwell>=HoldSeconds){Held=true;M("lookback_hold");}
  }
  public void End(string reason) {
     if(Closed)return;
     Closed=true;
     M("session_end",reason);
  }
}

/// <summary>Optional local file. Anonymous code; never sends anything across the network.</summary>
public sealed class ModelCityBlindLocalRecord {
   static string Round=>Application.identifier.EndsWith(".p0finishreview",StringComparison.Ordinal)?"P0-FINISH-REVIEW":Application.identifier.EndsWith(".p0artreview",StringComparison.Ordinal)?"P0-ART-REVIEW":Application.identifier.EndsWith(".p0firstplay",StringComparison.Ordinal)?"P0-FIRSTPLAY":Application.identifier.EndsWith(".p0m",StringComparison.Ordinal)?"P0M":Application.identifier.EndsWith(".p0l",StringComparison.Ordinal)?"P0L":Application.identifier.EndsWith(".p0k",StringComparison.Ordinal)?"P0K":Application.identifier.EndsWith(".p0j",StringComparison.Ordinal)?"P0J":"P0I";
  [Serializable] sealed class Row {
    public string session,name,detail;public float activeSeconds;public int stage;
  }
  readonly string code,path,summary;
  public bool Broken {get;private set;}
  public ModelCityBlindObservation Progress {get;}
  public string SessionCode=>code;
  public string LogPath=>path;
  public string SummaryPath=>summary;
  public ModelCityBlindLocalRecord(string folder,bool optIn,string suppliedCode=null) {
     if(!optIn)throw new InvalidOperationException("A declined playtest must not construct a recorder.");
     code=suppliedCode??Guid.NewGuid().ToString("N")[..10];
     Directory.CreateDirectory(folder);path=Path.Combine(folder,Round+"-"+code+".jsonl");summary=Path.Combine(folder,Round+"-"+code+"-summary.txt");
     using(var fs=new FileStream(path,FileMode.CreateNew,FileAccess.Write)){}
     Progress=new ModelCityBlindObservation(Write);
     Progress.Start();
  }
  void Write(ModelCityBlindObservation.Mark e) {
    if(Broken)return;
    try {
      var row=new Row{session=code,name=e.name,detail=e.detail,activeSeconds=Mathf.Round(e.atSeconds*1000f)/1000f,stage=e.stage};
      File.AppendAllText(path,JsonUtility.ToJson(row)+Environment.NewLine);
      var pre=e.name=="session_end"?"Closed: "+e.detail:"In progress; final observation not yet closed.";
      string Yes(bool flag)=>flag?"Yes":"No";
      File.WriteAllLines(summary,new[]{
         "The Model City / "+Round+" / "+code,pre,
         "Completed main route: "+Yes(Progress.PlayerFinished),
         "Reached far side of red frame: "+Yes(Progress.Gate),
         "Turned towards the route through frame (0.35 s): "+Yes(Progress.Glance),
         "Held that head direction (1.5 s): "+Yes(Progress.Held),
         "Longest valid look (s): "+Progress.MaxHold.ToString("F2",CultureInfo.InvariantCulture),
         "Active play elapsed (s): "+Progress.Seconds.ToString("F1",CultureInfo.InvariantCulture),
         "Requested hints: "+Progress.HintCount+"; direct hints: "+Progress.SolutionHintCount,
         "Head direction is a proxy. This file contains no names, raw positions, keystrokes, screenshots or audio.",
         "Nothing is transmitted automatically. You decide whether to share these files."
      });
    }catch(Exception e1) when (e1 is IOException || e1 is UnauthorizedAccessException) {Broken=true;}
  }
}
