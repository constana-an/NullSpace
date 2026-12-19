using System;
using UnityEngine;

public sealed partial class ModelCityP0 {
   [SerializeField] bool spoilerFree;
   int hintStage=-1, hintLevel;
   float hintUntil,hintPrimedAt;
   string reportFolder; // native regression redirects opt-in only, never writes into someone's test session.
   static readonly string[] Observation={
      "Look at the objects around the worktable, then look around the room.",
      "Follow the street until something interrupts it.",
      "Compare the empty place to the loose objects in the workshop.",
      "Look at where the stairs end and where the next opening begins.",
      "Check what on the little building can move.",
      "Look at the ends of the two loose sections.",
      "One model piece belongs against an outside edge.",
      "Compare the roof beside the landing to the one overhead.",
      "Look at both sides of the gap, especially at the edges.",
      "Try matching the spacing and shapes on the worktable.",
      "Follow the route you made to the far side."
   };
   string NeutralInteraction(Hot h) {
      return h.id switch {
          "enter"=>"Open the red door",
          "resume"=>"Return through the door",
          "home" or "wood_back" or "house_back" or "pencil_back"=>"Return to the workshop",
          "wood_seen" or "house_seen" or "pencil_seen"=>"Examine",
          "wood_install" or "pencil_install"=>"Fit the piece here",
          "house_work"=>State.stage==4?"Turn model core":State.stage==5?"Swap fitted sections":"Attach exterior step",
          "roof"=>"Lift small roof",
          "finish"=>"Continue",
          _=>"Interact"
      };
   }
   string NeutralHeading()=>State.stage==11?(ModelCityChapterStitch.Active&&!ModelCityChapterStitch.Test?
          "Red gate / Continue to the acrylic gallery":"Prototype complete."):"THE MODEL CITY";
   string CurrentHint()=>hintLevel==0||State.stage!=hintStage||Time.unscaledTime>=hintUntil
              ?"":hintLevel==1?Observation[hintStage]:Goals[hintStage];
   void ResetFirstPlayHints(){hintLevel=0;hintStage=-1;hintUntil=0;}
   void HideHint(){hintUntil=0;}
   void RequestHint(){
     if(!spoilerFree||State.stage<0||State.stage>=11)return;
     if(hintStage!=State.stage){hintStage=State.stage;hintLevel=0;}
     // A direct solution is never shown automatically, including on repeated runs or a quick double press.
     if(hintLevel==2&&Time.unscaledTime<hintUntil){HideHint();hintLevel=0;return;}
     if(hintLevel==1&&Time.unscaledTime<hintUntil){
        if(Time.unscaledTime<hintPrimedAt+.65f)return;
        hintLevel=2;
     }else{hintLevel=1;hintPrimedAt=Time.unscaledTime;}
     hintUntil=Time.unscaledTime+13f;
     blindRecord?.Progress.Hint(hintLevel,State.stage);
   }
   void DrawFirstPlay(float w,float h,Action<Rect> panel,GUIStyle s,GUIStyle small){
     float top=Mathf.Min(400,w-45);
     panel(new Rect(22,22,top,40));
     GUI.Label(new Rect(34,27,top-20,31),NeutralHeading(),s);
     if(ModelCityChapterStitch.Active&&AtStudyGate()){
       var gate=new Rect(w*.5f-200,h-158,400,42);
       panel(gate);s.alignment=TextAnchor.MiddleCenter;
       GUI.Label(gate,"[ E ]   Enter the acrylic gallery",s);
       s.alignment=TextAnchor.UpperLeft;
     }
     float bw=Mathf.Min(735,w-44);
     panel(new Rect(22,h-47,bw,34));
     GUI.Label(new Rect(34,h-41,bw-20,28),"WASD   move   ·   Mouse / arrows   look   ·   E   interact   ·   R   recover   ·   H   hint   ·   "+ModelCitySound.Hint,small);
     s.alignment=TextAnchor.MiddleCenter;
     float center=Mathf.Min(510,w-44),x=(w-center)*.5f;
     var near=Near();
     if(near!=null){
       panel(new Rect(x,h-110,center,42));
       GUI.Label(new Rect(x+8,h-110,center-16,42),"[ E ]  "+NeutralInteraction(near),s);
     }
     string issued=CurrentHint();
     if(!string.IsNullOrEmpty(issued)){
       float hy=h-209;
       panel(new Rect(x,hy,center,92));
       GUI.Label(new Rect(x+13,hy+3,center-26,47),issued,s);
       small.alignment=TextAnchor.MiddleCenter;
       GUI.Label(new Rect(x+10,hy+52,center-20,28),hintLevel==1?"H again: direct hint    ·    Esc: dismiss":"Esc or H: dismiss",small);
     }else if(Time.unscaledTime<noticeUntil&&notice.Length>0){
       panel(new Rect(x,h-158,center,42));
       GUI.Label(new Rect(x+6,h-158,center-12,42),notice,s);
     }
     GUI.DrawTexture(new Rect(w*.5f-1,h*.5f-1,2,2),Texture2D.whiteTexture);
   }
}
