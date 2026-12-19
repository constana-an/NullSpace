using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056 : MonoBehaviour
{
    [Serializable] public sealed class State {
       public string glass;
       public string sun;
       public int anchor;
       public ModelCityNorthGallery.Record north;
       public ModelCityDesk.Record desk;
       public ModelCityCargo.Record cargo;
       public ModelCityExhibit.Record exhibit;
       public ModelCityBeyond.Record beyond;
    }
    public ModelCityQ05 glass;
    public ModelCityQ06 sun;
    public LinkedShadowProof shadowLook;
    public SunCourtExpression expression;
    public SunCourtObservation observation;
    public ModelCityNorthGallery northGallery;
    public ModelCityDesk desk;
    public ModelCityCargo cargo;
    public ModelCityExhibit exhibit;
    public ModelCityBeyond beyond;
    public Transform Body=>glass.player.transform;
    public Camera Eyes=>glass.eyes;
    public bool OnSunSide=>Body.position.z>=42.40f;
    public int Anchor {get;private set;}
    public bool LowGraphics {get;private set;}
    public bool Ready {get;private set;}
    public string Notice {get;private set;}="";
    public int Traversals {get;private set;}
    const string GlassDefault="{\"left\":0,\"right\":0,\"lastBank\":0,\"visitNorth\":false}";
    const string SunDefault="{\"angle\":0,\"bank\":0,\"crossed\":false}";
    static readonly Vector3[] Anchors={
      new Vector3(92.43f,0,34.27f),
      new Vector3(108.65f,3.2f,40.20f),
      new Vector3(109f,4.2f,49.87f),
      new Vector3(109f,4.2f,61.92f),
      ModelCityNorthGallery.L1Yard,ModelCityNorthGallery.L2Entry,ModelCityNorthGallery.L2ExitBank,
      ModelCityDesk.DoorFeet,ModelCityDesk.PrinterFeet,ModelCityDesk.InsideFeet,
      ModelCityCargo.Q09Entry,ModelCityCargo.Q09Source,ModelCityCargo.Q09Inside,ModelCityCargo.Q09Out,
      ModelCityExhibit.Entry,ModelCityExhibit.UpperFeet,ModelCityExhibit.FarFeet,ModelCityExhibit.ExitFeet,
      ModelCityBeyond.ReturnFeet,ModelCityBeyond.DoorFeet,ModelCityBeyond.MatFeet,ModelCityBeyond.OutFeet
    };
    static readonly float[] Headings={70f,3f,0f,180f,0f,0f,0f,90f,90f,90f,90f,180f,90f,90f,90f,90f,90f,90f,270f,180f,180f,0f};
    string scratchSave;
    long lastSignature=-1;
    string FilePath=>scratchSave??Path.Combine(Application.persistentDataPath,"model-city-q056-v1.json");
    float pitch,noticeUntil,confirmUntil;
    bool quiet;
    ShadowQuality originalShadows;
    int originalLights;
    void Start(){
      if(Array.IndexOf(Environment.GetCommandLineArgs(),"-q056-player-smoke")>=0){NativeSmoke();return;}
      if(ModelCityChapterStitch.Active){BeginChapterStitch();return;}
      Initialize(false);
    }
    bool cargoMaskReady;
    int cargoDefaultMask;
    public void RefreshCargoLabels(){
      if(!cargo)return;
      if(!cargoMaskReady){cargoDefaultMask=Eyes.cullingMask;cargoMaskReady=true;}
      if(beyond&&beyond.Active){Eyes.cullingMask=1<<ModelCityBeyond.ArtLayer;return;}
      int earlier=cargoDefaultMask;
      if(!cargo.InRoom)earlier&=~(1<<26);
      if(beyond)earlier&=~(1<<ModelCityBeyond.ArtLayer);
      Eyes.cullingMask=(cargo.Active||(exhibit&&exhibit.InHall))?earlier&~(1<<30):earlier;
    }
    public void Initialize(bool verify){
       Ready=true;quiet=verify;Traversals=0;Anchor=0;
       originalShadows=QualitySettings.shadows;originalLights=QualitySettings.pixelLightCount;
       bool loaded=false;
       if(ModelCityChapterStitch.Active)loaded=!string.IsNullOrEmpty(ModelCityChapterStitch.PairJson)&&Load(ModelCityChapterStitch.PairJson);
       else if(!quiet)try{if(File.Exists(FilePath))loaded=Load(File.ReadAllText(FilePath));}catch(IOException){}catch(ArgumentException){}
       if(!loaded)Apply(new State{glass=GlassDefault,sun=SunDefault,anchor=0},true);
    }
    bool Valid(State s){
        if(s==null||s.anchor<0||s.anchor>=Anchors.Length)return false;
        try{
           var g=JsonUtility.FromJson<ModelCityQ05.Layout>(s.glass);
           var l=JsonUtility.FromJson<ModelCityQ06.Record>(s.sun);
           if(g==null||l==null)return false;
           if(northGallery){
               int northAnchor=s.anchor>=ModelCityDesk.DoorAnchor?ModelCityNorthGallery.YardAnchor:s.anchor;
               if(!ModelCityNorthGallery.Valid(s.north??new ModelCityNorthGallery.Record(),northAnchor,l.crossed))return false;
           }
           else if(s.anchor>=ModelCityNorthGallery.YardAnchor)return false;
           if(desk){
              int deskAnchor=s.anchor>=ModelCityCargo.EntryAnchor?ModelCityDesk.PrinterAnchor:s.anchor;
              if(!ModelCityDesk.Valid(s.desk??new ModelCityDesk.Record(),deskAnchor,s.north!=null&&s.north.crossed))return false;
           }
           else if(s.anchor>=ModelCityDesk.DoorAnchor)return false;
           if(cargo){
              int cargoAnchor=s.anchor>=ModelCityExhibit.EntryAnchor?ModelCityCargo.EntryAnchor:s.anchor;
              if(!ModelCityCargo.Valid(s.cargo??new ModelCityCargo.Record(),cargoAnchor,s.desk!=null&&s.desk.passed))return false;
           }
           else if(s.anchor>=ModelCityCargo.EntryAnchor)return false;
           if(exhibit){
              int expoAnchor=s.anchor>=ModelCityBeyond.StudioAnchor?ModelCityExhibit.ExitAnchor:s.anchor;
              if(!ModelCityExhibit.Valid(s.exhibit??new ModelCityExhibit.Record(),expoAnchor,s.cargo!=null&&s.cargo.passed))return false;
           }
           else if(s.anchor>=ModelCityExhibit.EntryAnchor)return false;
           if(beyond){if(!ModelCityBeyond.Valid(s.beyond??new ModelCityBeyond.Record(),s.anchor,s.exhibit!=null&&s.exhibit.exited))return false;}
           else if(s.anchor>=ModelCityBeyond.StudioAnchor)return false;
           return g.left>=ModelCityQ05.Plate.Empty&&g.left<=ModelCityQ05.Plate.Offset&&g.right>=ModelCityQ05.Plate.Empty&&g.right<=ModelCityQ05.Plate.Offset&&
                  (g.left==ModelCityQ05.Plate.Empty||g.left!=g.right)&&g.lastBank>=0&&g.lastBank<=1&&
                  l.angle>=ModelCityQ06.Detent.High&&l.angle<=ModelCityQ06.Detent.Low&&l.bank>=0&&l.bank<=1;
        }catch(ArgumentException){return false;}
    }
    bool Apply(State s,bool place){
      if(!Valid(s)||!glass.BindLink(s.glass)||!sun.BindLink(s.sun))return false;
      ModelCitySound.CancelLateMotion(desk&&desk.Moving,cargo&&cargo.Moving&&cargo.State.shelf==0);
      Anchor=s.anchor;
      if(northGallery)northGallery.Restore(s.north);
      if(desk)desk.Restore(s.desk);
      if(cargo)cargo.Restore(s.cargo);
      if(exhibit)exhibit.Restore(s.exhibit);
      if(beyond)beyond.Restore(s.beyond);
      if(place)Place();
      RefreshCargoLabels();
      shadowLook.Sync(0f,true);
      if(expression)expression.RestoreCue();
      lastSignature=Signature();
      return true;
    }
    public string Encode()=>JsonUtility.ToJson(new State{glass=glass.Encode(),sun=sun.Encode(),anchor=Anchor,north=northGallery?northGallery.State:null,desk=desk?desk.State:null,cargo=cargo?cargo.State:null,exhibit=exhibit?exhibit.State:null,beyond=beyond?beyond.State:null});
    public bool Load(string json){
      try{return Apply(JsonUtility.FromJson<State>(json),true);}catch(ArgumentException){return false;}
    }
    void Place()=>PlaceAt(Anchors[Anchor],Headings[Anchor]);
    void PlaceAt(Vector3 feet,float heading){
      glass.player.enabled=false;Body.SetPositionAndRotation(feet,Quaternion.Euler(0,heading,0));
      pitch=0;Eyes.transform.localRotation=Quaternion.identity;glass.player.enabled=true;Physics.SyncTransforms();
      pendingGlassSeat=0;
      ModelCitySound.Reset(glass.player,Eyes);
    }
    public void NorthWarp(int anchor,Vector3 feet,float heading){
      Anchor=anchor;PlaceAt(feet,heading);Save();
    }
    public void CargoWarp(int anchor,Vector3 feet){
      float carriedPitch=pitch,carriedYaw=Body.eulerAngles.y;
      Anchor=anchor;PlaceAt(feet,carriedYaw);pitch=carriedPitch;
      Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);RefreshCargoLabels();Save();
    }
    public void Recover(){
      Place();Say("Back at the last safe landing. Both rooms keep their settings.");
    }
    long Signature() => (int)glass.State.left+((int)glass.State.right<<2)+(glass.State.lastBank<<4)+(glass.State.visitNorth?32:0)+
              ((int)sun.State.angle<<6)+(sun.State.bank<<8)+(sun.State.crossed?512:0)+(Anchor<<10)+((northGallery?northGallery.Mask:0)<<16)+((desk?desk.Mask:0)<<23)+((cargo?cargo.Mask:0)<<27)+((exhibit?exhibit.Mask:0L)<<31)+((beyond?beyond.Mask:0L)<<43);
    void Save(){
      var key=Signature();
      if(key==lastSignature)return;
      if(ModelCityChapterStitch.Active){if(ModelCityChapterStitch.SavePair(Encode()))lastSignature=key;return;}
      if(quiet&&scratchSave==null){lastSignature=key;return;}
      var text=Encode();
      try{
          var f=FilePath;File.WriteAllText(f+".tmp",text);
          if(File.Exists(f))File.Replace(f+".tmp",f,null);else File.Move(f+".tmp",f);
          lastSignature=key;
      }catch(IOException){Say("Settings kept, but the local checkpoint could not be written.");}
       catch(UnauthorizedAccessException){Say("Settings kept, but the local checkpoint could not be written.");}
    }
    void Say(string text){Notice=text;noticeUntil=Time.unscaledTime+4.25f;}
    public void Step(Vector3 world,float dt){
       bool was=OnSunSide;var p=Body.position;var soundFeet=p;var soundBefore=ModelCitySound.Enabled?SoundState():default;
       bool inBeyond=beyond&&beyond.Active;
       bool inExhibit=exhibit&&exhibit.InHall;
       bool cargoSide=cargo&&cargo.Active;
       bool table=desk&&desk.Active;
       bool gallery=northGallery&&northGallery.Active;
       if(northGallery)northGallery.Animate(dt);
       if(desk)desk.Advance(dt);
       if(cargo)cargo.Advance(dt);
       if(inBeyond){beyond.Step(world,dt);}
       else if(inExhibit){exhibit.Step(world,dt);if(sun.Moving)sun.AdvanceLinkedMotion(dt);}
       else if(cargoSide){cargo.Step(world,dt);if(sun.Moving)sun.AdvanceLinkedMotion(dt);}
       else if(table){desk.Step(world,dt);if(sun.Moving)sun.AdvanceLinkedMotion(dt);}
       else if(gallery){northGallery.Step(world,dt);if(sun.Moving)sun.AdvanceLinkedMotion(dt);}
       else if(was)sun.Step(world,dt);else{
          glass.Step(world,dt);
          // A lamp motion started at a reachable station may settle even if the player walks back down the ramp.
          if(sun.Moving)sun.AdvanceLinkedMotion(dt);
       }
       shadowLook.Sync(dt);
       if(expression)expression.UpdateCue(dt);
       if(observation&&!quiet)observation.Sample(dt);
       if(was!=OnSunSide&&Vector3.Distance(p,Body.position)<.20f)Traversals++;
       p=Body.position;
       if(beyond&&beyond.Active) {int q=beyond.CurrentAnchor;if(q>=0)Anchor=q;}
       else if(exhibit&&exhibit.InHall) {int q=exhibit.CurrentAnchor;if(q>=0)Anchor=q;}
       else if(cargo&&cargo.Active) {int q=cargo.CurrentAnchor;if(q>=0)Anchor=q;}
       else if(desk&&desk.Active) {int q=desk.Anchor;if(q>=0)Anchor=q;}
       else if(northGallery&&northGallery.Active) {
          int q=northGallery.CurrentAnchor;if(q>=0)Anchor=q;
       }
       else if(p.y<.16f&&p.x<95.40f&&p.z<38f)Anchor=0;
       else if(p.y>3.04f&&p.y<3.56f&&p.z>=39.62f&&p.z<42.45f&&p.x>107.35f&&p.x<110.15f)Anchor=1;
       else if(p.y>4.04f&&p.z>=48.75f&&p.z<51.72f)Anchor=2;
       else if(p.y>4.05f&&p.z>=60.29f)Anchor=3;
       if(exhibit)exhibit.UpdatePieces();
       RefreshCargoLabels();Save();
       if(ModelCitySound.Enabled){
          MoveSound(soundFeet,world,dt);
          SoundTick(soundBefore,dt);
       }
    }
    public bool Operate(bool back){
       if(!ModelCitySound.Enabled)return OperateCore(back);
       var snapshot=SoundState();var here=Body.position;
       bool accepted=OperateCore(back);
       SoundAction(snapshot,here,accepted);
       return accepted;
    }
    bool OperateCore(bool back){
      if(beyond&&beyond.Try(back,out bool ending)){Say(beyond.Notice);Save();return ending;}
      if(exhibit&&exhibit.Try(back,out bool demo)){Say(exhibit.Notice);Save();return demo;}
      if(cargo&&cargo.Active){bool shipped=cargo.Operate(back);Say(cargo.Notice);Save();return shipped;}
      if(desk&&desk.Active){bool made=desk.Operate(back);Say(desk.Notice);Save();return made;}
      if(northGallery&&northGallery.Active){bool used=northGallery.Operate(back);Say(northGallery.Notice);Save();return used;}
      bool ok=OnSunSide?sun.Turn(back?-1:1):glass.NearbyCommand(back);
      Say(OnSunSide?sun.Notice:glass.LastNotice);Save();return ok;
    }
    public void SetLow(bool enabled){
      LowGraphics=enabled;
      QualitySettings.shadows=enabled?ShadowQuality.Disable:originalShadows;
      QualitySettings.pixelLightCount=enabled?0:originalLights;
    }
    void Update(){
      if(!Ready||quiet)return;
      var dt=Mathf.Min(.04f,Time.deltaTime);
      float h=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
      float v=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
      float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
      float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
      if(Input.GetMouseButtonDown(0))Cursor.lockState=CursorLockMode.Locked;
      if(Input.GetKeyDown(KeyCode.Escape))Cursor.lockState=CursorLockMode.None;
      var mx=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse X"):0f;
      var my=Cursor.lockState==CursorLockMode.Locked?Input.GetAxisRaw("Mouse Y"):0f;
      Body.Rotate(0,h*70*dt+mx*2.1f,0);pitch=Mathf.Clamp(pitch-v*65*dt-my*2.1f,-78,78);
      Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
      Step(Body.right*x+Body.forward*z,dt);
      if(Input.GetKeyDown(KeyCode.Alpha1))glass.Select(ModelCityQ05.Plate.Stair);
      if(Input.GetKeyDown(KeyCode.Alpha2))glass.Select(ModelCityQ05.Plate.Span);
      if(Input.GetKeyDown(KeyCode.Alpha3))glass.Select(ModelCityQ05.Plate.Offset);
      if(Input.GetKeyDown(KeyCode.E))Operate(false);
      if(Input.GetKeyDown(KeyCode.F)){
         if(ModelCityChapterStitch.Active&&AtCityGate&&ModelCityChapterStitch.Back(this))return;
         Operate(true);
      }
      if(Input.GetKeyDown(KeyCode.R))Recover();
      if(Input.GetKeyDown(KeyCode.M))ModelCitySound.Toggle();
      if(Input.GetKeyDown(KeyCode.V))SetLow(!LowGraphics);
      if(Input.GetKeyDown(KeyCode.G)&&observation&&!ModelCityChapterStitch.Active){
        bool on=observation.Toggle();
        Say(on?"Local first-play summary enabled. No recording is sent.":"Local first-play summary is off or finished.");
      }
      if(Input.GetKeyDown(KeyCode.N)){
         if(Time.unscaledTime<confirmUntil&&!sun.BridgeProtected()&&!(northGallery&&northGallery.BridgeOccupied)&&!(desk&&desk.BridgeOccupied)&&!(exhibit&&exhibit.FootingGuard)){
           Apply(new State{glass=GlassDefault,sun=SunDefault,anchor=0},true);lastSignature=-1;Save();
         }else{confirmUntil=Time.unscaledTime+1.5f;Say("Press N again from a landing to reset this linked study.");}
      }
    }
    void OnGUI(){
      if(!Ready||quiet)return;
      var style=new GUIStyle(GUI.skin.label){fontSize=16,wordWrap=true,normal={textColor=new Color(.93f,.92f,.85f)}};
      string finalePrompt=beyond?beyond.Prompt():"";
      if(beyond&&beyond.Active){
          if(finalePrompt!=""){
              var last=new GUIStyle(GUI.skin.label){fontSize=16,alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(.94f,.9f,.81f)}};
              GUI.Label(new Rect(Mathf.Max(16,Screen.width*.5f-225),Screen.height-78,Mathf.Min(450,Screen.width-32),37),finalePrompt,last);
          }
          return; // no corridor HUD, including its empty backdrop rectangles, over the final reveal
      }
      float panelWidth=Mathf.Min(593f,Screen.width-44f);
      float controlWidth=Mathf.Min(1014f,Screen.width-44f);
      bool twoLines=controlWidth<850f;
      float controlHeight=twoLines?53f:44f, controlTop=Screen.height-21f-controlHeight;
      GUI.color=new Color(.060f,.076f,.093f,.89f);
      GUI.DrawTexture(new Rect(22,23,panelWidth,75),Texture2D.whiteTexture);
      GUI.DrawTexture(new Rect(22,controlTop,controlWidth,controlHeight),Texture2D.whiteTexture);
      GUI.color=Color.white;
      bool exhibitHall=exhibit&&exhibit.InHall;
      string expo=finalePrompt!=""?finalePrompt:exhibit?exhibit.Prompt():"";
      bool atCargo=!exhibitHall&&cargo&&cargo.Active;
      bool atDesk=!atCargo&&desk&&desk.Active;
      bool inNorth=!atCargo&&!atDesk&&northGallery&&northGallery.Active;
      GUI.Label(new Rect(38,31,panelWidth-32,23),exhibitHall?"THE MODEL CITY    /    THE INFINITE EXHIBITION":atCargo?(cargo.InRoom?"THE MODEL CITY    /    INSIDE R09":cargo.SourceSide?"THE MODEL CITY    /    SOURCE WORKBENCH":"THE MODEL CITY    /    SCALE LOCK"):atDesk?"THE MODEL CITY    /    THE GIANT’S ROOM":inNorth?(northGallery.Inner?"THE MODEL CITY    /    INNER GALLERY":"THE MODEL CITY    /    NORTH MUSEUM"):OnSunSide?"THE MODEL CITY    /    ARTIFICIAL SUN":"THE MODEL CITY    /    ACRYLIC GALLERY",style);
      bool allowNotice=exhibitHall||expo!=""||atCargo||atDesk||inNorth||!(OnSunSide&&observation)||Notice.StartsWith("Step off",StringComparison.Ordinal)||
         Notice.StartsWith("Back at",StringComparison.Ordinal)||Notice.StartsWith("Walk to",StringComparison.Ordinal)||Notice.Contains("summary");
      GUI.Label(new Rect(38,57,panelWidth-32,35),noticeUntil>Time.unscaledTime&&allowNotice?Notice:
           expo!=""?expo:atCargo?cargo.Prompt():atDesk?desk.Prompt():inNorth?northGallery.Prompt():OnSunSide?(sun.Moving?"The two projectors are moving.":ModelCityQ06.Label(sun.State.angle)):
             "SELECTED: "+ModelCityQ05.Label(glass.Picked),style);
      string moveControls="WASD walk · Mouse/Arrows look · E/F interact";
      string otherControls="1/2/3 select · R recover · "+
          (ModelCityChapterStitch.Active?"V shadows · ":"V shadows · G local test log · ")+ModelCitySound.Hint;
      GUI.Label(new Rect(38,controlTop+5,controlWidth-32,controlHeight-5),
          moveControls+(twoLines?"\n":" · ")+otherControls,style);
      if(expo!=""&&noticeUntil>Time.unscaledTime)
         GUI.Label(new Rect(24,controlTop-35,Mathf.Min(750,Screen.width-48),34),expo,style);
      if(atCargo&&cargo.Prompt()!=""&&noticeUntil>Time.unscaledTime)
         GUI.Label(new Rect(24,controlTop-35,Mathf.Min(730,Screen.width-48),34),cargo.Prompt(),style);
      if(atDesk&&desk.Prompt()!=""&&noticeUntil>Time.unscaledTime)
         GUI.Label(new Rect(24,controlTop-35,Mathf.Min(730,Screen.width-48),34),desk.Prompt(),style);
      if(inNorth&&northGallery.Prompt()!=""&&noticeUntil>Time.unscaledTime)
         GUI.Label(new Rect(24,controlTop-35,Mathf.Min(580,Screen.width-48),34),northGallery.Prompt(),style);
      if(ModelCityChapterStitch.Active&&AtCityGate)
         GUI.Label(new Rect(24,controlTop-35,Mathf.Min(565,Screen.width-48),32),"[ F ]   Return through the red gate",style);
      GUI.DrawTexture(new Rect(Screen.width/2-1,Screen.height/2-1,2,2),Texture2D.whiteTexture);
    }
}
