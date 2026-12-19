using UnityEngine;
public sealed partial class ModelCityQ056
{
   struct AudioState
   {
      public int left,right,notch,crease,shelf,hand,installed,fault,anchor;
      public bool joint,turn,shadow,northLoose,fold,paperReady,shipping,gate,door,opening;
   }
   AudioState SoundState()=>new AudioState{
      anchor=Anchor,left=(int)glass.State.left,right=(int)glass.State.right,joint=glass.HasJoint,turn=sun.Moving,shadow=sun.ActiveBridge,
      northLoose=northGallery&&northGallery.State.released,notch=northGallery?northGallery.State.notch:0,
      fold=desk&&desk.Moving,paperReady=desk&&desk.ReadyFloor&&desk.floor&&desk.floor.enabled&&
            desk.catchGate&&!desk.catchGate.gameObject.activeSelf,crease=desk?desk.State.crease:0,
      shipping=cargo&&cargo.Moving,shelf=cargo?cargo.State.shelf:0,
      hand=exhibit?exhibit.State.hand:0,installed=exhibit?exhibit.State.installed:0,
      fault=exhibit?exhibit.LastFault:0,gate=exhibit&&exhibit.State.paired,
      door=beyond&&beyond.State.open,opening=beyond&&beyond.Opening
   };
   const float GlassSeatDelay=.136f;
   float pendingGlassSeat;
   Vector3 pendingGlassSource;
   void MoveSound(Vector3 before,Vector3 input,float dt)
   {
      int bed=beyond&&beyond.Active?(Body.position.z<=174.18f&&beyond.State.open?5:0):
              exhibit&&exhibit.InHall||cargo&&cargo.Active||desk&&desk.Active?4:
              northGallery&&northGallery.Active?2:OnSunSide?3:2;
      Collider floor=beyond&&beyond.Active?beyond.mat.GetComponent<Collider>():null;
      Collider shade=sun.bridgeCollision!=null&&sun.bridgeCollision.Length>0?sun.bridgeCollision[0]:null;
      int mask=beyond&&beyond.Active?1<<ModelCityBeyond.ArtLayer:Physics.DefaultRaycastLayers&~(1<<ModelCityBeyond.ArtLayer);
      float aperture=-1f,depth=1f;string condition="none";
      var p=Body.position;
      if((bed==2||bed==3)&&!(northGallery&&northGallery.Active)&&Mathf.Abs(p.x-109f)<1.47f&&p.z>41.53f&&p.z<48.74f){
          aperture=Mathf.SmoothStep(0,1,Mathf.InverseLerp(41.54f,48.72f,p.z));
          // A shallow volume valley at the actual masonry passage, not a trigger
          // that changes movement, the optical mechanism, or the foot material.
          depth=1f-.24f*Mathf.Sin(Mathf.PI*aperture);condition="ramp";
      }
      if(bed==3&&sun.Moving){depth*=.64f;condition="dial-motion";}
      if(bed==3&&sun.ActiveBridge&&shade&&shade.enabled&&p.y>=3.97f&&p.y<=4.55f){
          float along=Mathf.SmoothStep(0,1,Mathf.InverseLerp(51.91f,53.54f,p.z))*
                      Mathf.SmoothStep(0,1,Mathf.InverseLerp(60.09f,58.52f,p.z));
          float across=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.98f,.49f,Mathf.Abs(p.x-109f)));
          if(along*across>.00002f){
              depth*=1f-.61f*along*across;condition="supported-shadow";
          }
      }
      ModelCitySound.Move(glass.player,Eyes,before,input,dt,bed,mask,shade,floor,desk?desk.floor:null,bed==2?glass.seats:null,aperture,depth,condition);
   }
   void SoundAction(AudioState a,Vector3 before,bool accepted)
   {
      var b=SoundState();Vector3 at=before+Vector3.up*.77f+Eyes.transform.forward*.51f;
      void Emit(string clip,string tangible,float pitch=1f,float gain=1f)=>ModelCitySound.Cue(clip,at,Eyes,gain,pitch,tangible);
      if(!accepted){if(b.fault!=0&&b.fault!=a.fault)Emit("sample_reject","wrong template dropped back into actual tray",.89f,.64f);return;}
      if(a.left!=b.left||a.right!=b.right){
         bool outPart=b.left<a.left&&b.left==0||b.right<a.right&&b.right==0;
         int slot=glass.Nearby(out bool upper);
         var handles=upper?glass.handlesNorth:glass.handlesWest;
         var handle=handles!=null&&slot>=0&&slot<handles.Length?handles[slot]:null;
         Vector3 source=handle?handle.position:at;
         ModelCitySound.Cue(outPart?"glass_lift":"glass_fit",source,Eyes,.68f,1f,
               outPart?"actual plate withdrew at brass handle":"actual plate contacted the brass slot");
         if(a.joint&&!b.joint)pendingGlassSeat=0;
         if(b.joint&&!a.joint){pendingGlassSeat=GlassSeatDelay;pendingGlassSource=source;}
      }
      else if(b.turn&&!a.turn){
         bool available=sun.AtConsole(out bool upper);
         var fixture=available?sun.console[upper?1:0]:null;
         ModelCitySound.Cue("dial_travel",fixture?fixture.position:at,Eyes,.79f,1.24f,"actual brass dial motion, short dry tail");
      }
      else if(b.northLoose!=a.northLoose)Emit("north_release","actual gallery latch released",b.northLoose?1:.92f);
      else if(b.notch!=a.notch)Emit("bench_notch","moving the real wooden beam",.89f);
      else if(b.fold&&!a.fold){
         // Wrong and right folds are treated alike while the paper is still moving.
         var source=desk.goodFlap.position;
         ModelCitySound.Cue(a.crease!=0?"paper_unfold":"paper_fold",source,Eyes,.82f,1.10f,
              "real paper started moving; no clue about the eventual result yet");
      }
      else if(b.shipping&&!a.shipping){
         if(a.shelf==0){
            ModelCitySound.Cue("press_run",cargo.bearing.position,Eyes,.88f,1f,"actual one-room press drive from the source tray");
            ModelCitySound.LateWitness("drive","source engaged at shelf 0");
         }else{
            // No motor on the hand-operated lateral fit. Its real seat is the
            // indication, not a second fictitious pass through the scale lock.
            ModelCitySound.LateWitness("slide","hand slide began at shelf 1; no press cue");
         }
      }
      else if(b.installed!=a.installed)Emit("sample_seat","physical template placed or withdrawn",b.installed>a.installed?1:.84f);
      else if(b.hand!=a.hand&&b.hand!=0)Emit("sample_pick","real sample lifted",1.08f,.63f);
      else if(b.gate&&!a.gate)Emit("threshold_held","all physical seats allowed the actual red gate",.96f,.68f);
      else if(b.opening&&!a.opening)Emit("threshold_open","true workshop door hinge starts",.82f,.86f);
      else if(Vector3.Distance(Body.position,before)>1.2f)
          // An open paired route may relocate the avatar but no latch has moved.
          // Keep source/floor/real mechanism sounds, and do not fake a hinge.
          ModelCitySound.LateWitness("silent-passage",$"existing paired route {a.anchor} to {b.anchor}; no moving hardware");
   }
   void SoundTick(AudioState a,float dt)
   {
      var b=SoundState();
      if(pendingGlassSeat>0){
         pendingGlassSeat=b.joint?Mathf.Max(0,pendingGlassSeat-dt):0;
         if(pendingGlassSeat<=0&&b.joint)
            ModelCitySound.Cue("glass_lock",pendingGlassSource,Eyes,.84f,1f,"A-left/B-right real joint settled after contact");
      }
      if(b.shadow&&!a.shadow){
         var near=sun.nearRegister.shoe.position;
         var far=sun.farRegister.shoe.position;
         ModelCitySound.Cue("pin_drop",near,Eyes,.79f,.97f,"near matched pin: actual bridge became walkable");
         ModelCitySound.Cue("pin_drop",far,Eyes,.64f,1.06f,"far matched pin: actual bridge became walkable");
      }
      if(a.fold&&!b.fold&&b.paperReady&&!a.paperReady&&b.crease==2){
         var at=desk.floor.bounds.ClosestPoint(Body.position+Vector3.up*.46f);
         ModelCitySound.Cue("wood_seat",at,Eyes,.38f,1.17f,"paper deck actually settled on its original wood stop and now bears weight");
         ModelCitySound.LateWitness("fold-seat","crease 2, original floor enabled and original blocker lifted");
      }
      if(a.shipping&&!b.shipping&&b.shelf==a.shelf+1){
         var at=cargo.shell.position;
         if(b.shelf==1){
            ModelCitySound.Cue("cargo_arrive",at,Eyes,.79f,.91f,"same press-driven shell reached the true receiver");
            ModelCitySound.LateWitness("receive","shelf 0 to 1 with original shutter still closed");
         }else if(b.shelf==2&&cargo.frontShutter&&!cargo.frontShutter.gameObject.activeSelf){
            ModelCitySound.Cue("sample_seat",at,Eyes,.55f,.89f,"hand-placed shell seated in the true recess and shutter released");
            ModelCitySound.LateWitness("mount","shelf 1 to 2, original shutter opens; no press sound");
         }
      }
      if(b.door&&!a.door)
         ModelCitySound.Cue("threshold_held",beyond.doorPivot.position+Vector3.up*.76f,Eyes,.63f,.81f,"physical hinge finished; not an ending cue");
   }
}
