using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
public sealed partial class ModelCityQ056 {
   bool P3ZFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3z-film")>=0;
   bool P3ZOld=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3z-old-view")>=0;
   bool P4BProof=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4b-film")>=0;
   int P4BSourceRed,P4BReceiverRed;
   MeshRenderer zMini,zInside;
   P3LSheetProofFrames zSource,zMount;
   Quaternion zYaw,zMountYaw;
   float zPitch,zMountPitch,zFull,zTiny,zMounted;
   int zNearPictures,zMountedPicture,zTransportFrames,zMountFrames;
   static Vector3 Z(float x,float y,float z)=>new(x,y,z);
   void ZWay(Quaternion r,float e){Body.rotation=r;pitch=e;Eyes.transform.localRotation=Quaternion.Euler(e,0,0);}
   void P3ZStart(string qa,Transform item){
      if(!P3ZFilm)return;
      CargoNeed(!R09FilmOn,"separate cinematography modes cannot both own the old lock timing");
      zMini=item.GetComponentsInChildren<MeshRenderer>(true).SingleOrDefault(r=>r.name=="P3Z worn proof sheet clipped inside the original transportable room");
      zInside=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<MeshRenderer>(true))
        .SingleOrDefault(r=>r.name=="P3Z same worn proof sheet at the occupied room's real left wall");
      CargoNeed(P3ZOld?(!zMini&&!zInside):zMini&&zInside&&zMini.transform.parent==item&&
        zMini.GetComponent<MeshFilter>().sharedMesh==zInside.GetComponent<MeshFilter>().sharedMesh&&zMini.sharedMaterials.SequenceEqual(zInside.sharedMaterials),
        "the old/new comparison mode is correct and the actual transport child has the exact same room mesh");
      if(!P4AChapterMovie)CargoTo(142.98f,6.35f,58.34f);
      zYaw=Body.rotation;zPitch=pitch;
      zSource=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3z-transport"));
      ModelCitySound.Begin("p3z-transport",50f/3f);
      var aim=Z(142.90f,7.36f,58.99f);
      MakingAim(aim,1f);MakingHold(aim,35,zSource);
      if(!P3ZOld) {
         zNearPictures=zSource.Mask(zMini);zFull=zMini.transform.lossyScale.x;
         if(P4AChapterMovie){
            int red=zSource.MaskSubmesh(zMini,1);
            if(P4BProof) {
                P4BSourceRed=red;
                CargoNeed(red>=100&&zNearPictures>=400,"ordinary source has enough live surface to read the shared fabric, not only the cap: "+red+"/"+zNearPictures);
            }
            File.WriteAllText(Path.Combine(qa,"p4a-r09-natural-eye.txt"),
                FormattableString.Invariant($"Plain original operating eye {Eyes.transform.position:F4} at native 64 degrees: {red} actual red hem pixels out of {zNearPictures} wearing the same physical mesh. No zoom, volume preview or closer approach.\n"));
            CargoNeed(red>8,"red folded paper must be directly visible from the original operation, not only in a close photo: "+red);
         }
         CargoNeed(zNearPictures>=120&&Mathf.Abs(zInside.transform.lossyScale.x/zFull-50)<.003f,
            "recognizable real figure visible on the source; same 50:1 material, posture and fold "+zNearPictures);
      }
      zSource.Still(Path.Combine(qa,"p3z-01-the-real-source-room.jpg"));P4TCargoWitness(qa,zSource,"source-before-original-feed");
   }
   bool P3ZTransit(string qa,Transform item){
      if(!P3ZFilm)return false;
      try{
         for(int i=0;i<43;i++){
           Step(Vector3.zero,.02f);
           MakingAim(item.position+.03f*Vector3.up,i<12?.15f:.21f);
           if(i%3==0)zSource.Frame();
           if(i==14)P4TCargoWitness(qa,zSource,"moving-same-shell-while-shrinking");
         }
         CheckOneShell(item,ModelCityCargo.RailSize);P4TCargoWitness(qa,zSource,"true-12mm-under-old-guide");
         if(!P3ZOld){
            zTiny=zMini.transform.lossyScale.x;
            CargoNeed(zMini.transform.parent==item&&Mathf.Abs(zTiny/zFull-.02f)<.00008f,
              "the shape follows the same object down to original 12mm; do not demand that 1mm folded edges fill gameplay pixels");
         }
         MakingHold(item.position,17,zSource);
         zSource.Still(Path.Combine(qa,"p3z-02-same-object-on-the-12mm-lock.jpg"));
         zTransportFrames=zSource.Count;
      }finally{ModelCitySound.End();zSource.Dispose();ZWay(zYaw,zPitch);}
      return true;
   }
   void P3ZBeforeMount(string qa,Transform item){
      if(!P3ZFilm)return;
      CargoNeed(cargo.State.shelf==1&&cargo.frontShutter.gameObject.activeSelf,"once actual item is at the real receiver, before its original mount");
      zMountYaw=Body.rotation;zMountPitch=pitch;
      zMount=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3z-mount"));
      ModelCitySound.Begin("p3z-mount",50f/3f);
      MakingAim(Z(143.0f,7.424f,64.91f),1f);MakingHold(Z(143.0f,7.424f,64.91f),24,zMount);P4TCargoWitness(qa,zMount,"original-shell-from-distant-mount-station");
   }
   bool P3ZAfterMount(string qa,Transform item){
      if(!P3ZFilm)return false;
      try{
         for(int i=0;i<35;i++){
           Step(Vector3.zero,.02f);MakingAim(item.position+Z(-.071f,.095f,-.185f),.21f);if(i%3==0)zMount.Frame();
         }
         CargoNeed(cargo.State.shelf==2&&!cargo.frontShutter.gameObject.activeSelf,"matching seat actually unlocks original corresponding doorway");
         MakingHold(item.position+Z(-.071f,.093f,-.181f),30,zMount);
         if(!P3ZOld){zMounted=zMini.transform.lossyScale.x;zMountedPicture=zMount.Mask(zMini);
            if(P4BProof){
               P4BReceiverRed=zMount.MaskSubmesh(zMini,1);
               CargoNeed(P4BReceiverRed>=50,"recognizable red material still faces the ordinary receiving side: "+P4BReceiverRed);
            }
            CargoNeed(zMountedPicture>=105&&Mathf.Abs(zMounted-zFull)<.000025f&&zMini.transform.parent==item,"original room and the old transport asset have actually come back to full scale: "+zMountedPicture);}
         zMount.Still(Path.Combine(qa,"p3z-03-seated-at-the-original-recess.jpg"));P4TCargoWitness(qa,zMount,"same-shell-full-and-seated");
         zMountFrames=zMount.Count;
      }finally{ModelCitySound.End();zMount.Dispose();ZWay(zMountYaw,zMountPitch);}
      return true;
   }
   void P3ZEnter(string qa,Transform item){
      if(!P3ZFilm)return;
      CargoNeed(Anchor==12&&cargo.InRoom&&cargo.State.entered&&cargo.State.shelf==2&&!cargo.State.passed&&!cargo.Moving,
         "at the original room header, after organically using original R09 door, with anchors preserved");
      var start=Body.position;var ang=Body.rotation;float ep=pitch;int falls=cargo.Falls;
      var mark=Z(155.15f,7.628f,58.48f);
      using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3z-room"));
      var poses=new System.Collections.Generic.List<string>();
      int front=0,offset=0,walk=0;
      ModelCitySound.Begin("p3z-room",50f/3f);
      try{
         var prior=Z(156.58f,7.76f,59.18f);
         MakingAim(prior,1f);MakingHold(prior,21,f);
         MakingWalk(153.68f,6.35f,59.96f,mark,f,.72f);
         MakingHold(mark,51,f);
         if(!P3ZOld)front=f.Mask(zInside);
         poses.Add(FormattableString.Invariant($"first {Eyes.transform.position:F5}, {Eyes.transform.eulerAngles:F5}"));
         f.Still(Path.Combine(qa,"p3z-04-recognize-the-paper-in-the-lived-room.jpg"));P4TCargoWitness(qa,f,"interior-on-actual-floor");
         CargoNeed(Physics.Raycast(Body.position+Vector3.up*.25f,Vector3.down,out var hit,.55f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
             &&hit.collider.name=="L2 continuous fixed floor (not part of the scaled cargo object)","standing on the exact actual old floor, not a gallery pose");
         MakingWalk(156.78f,6.35f,60.31f,mark,f,.73f);
         MakingHold(mark,47,f);
         if(!P3ZOld)offset=f.Mask(zInside);
         poses.Add(FormattableString.Invariant($"offset {Eyes.transform.position:F5}, {Eyes.transform.eulerAngles:F5}"));
         f.Still(Path.Combine(qa,"p3z-05-same-paper-over-the-side-sill.jpg"));P4TCargoWitness(qa,f,"interior-from-offset");
         MakingHold(Z(152.81f,7.51f,59.56f),34,f);
         f.Still(Path.Combine(qa,"p3z-06-turn-back-to-the-same-entry.jpg"));
         walk=f.Count;
         if(P4BProof){
            CargoNeed(front>12000&&offset>8000,"the same real proof survives two ordinary room depths");
            File.WriteAllText(Path.Combine(qa,"p4b-r09-physical-proof.txt"),
                 FormattableString.Invariant($"PASS: source {P4BSourceRed} red, receiving {P4BReceiverRed} red; actual room {front}/{offset} surface pixels; exact 50:1 mesh and paints. Original yaw, shutter, small size and safe returns remain.\n"));
         }
      }finally{ModelCitySound.End();}
      CargoNeed(!cargo.State.passed&&cargo.Falls==falls&&f.Fov==64,"same event sequence and safe real movement; no early far-room unlock");
      CargoTo(start.x,6.35f,start.z);ZWay(ang,ep);
      string counts=$"old={P3ZOld}; real source={zNearPictures}; restored seated={zMountedPicture}; real room={front}/{offset}; actual scales={zFull:F6}/{zTiny:F6}/{zMounted:F6}; route lens={f.Fov}; frames={zTransportFrames}/{zMountFrames}/{walk}";
      File.WriteAllText(Path.Combine(qa,"p3z-paper-measurements.txt"),counts+"\n"+string.Join("\n",poses)+"\n");
      if(!P3ZOld)CargoNeed(front>12000&&offset>8000&&zTransportFrames>28&&zMountFrames>25&&walk>74,
          "old access route actually sees the same registered fold and two clips at two human heights: "+counts);
      File.WriteAllText(Path.Combine(qa,"p3z-native.txt"),
         "PASS: real safe source, the same model inside 12mm rail, seated true shutter, two real full-size viewpoints and ordinary return. "+counts+"\n");
   }
}
