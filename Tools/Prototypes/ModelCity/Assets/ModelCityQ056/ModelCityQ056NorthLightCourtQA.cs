using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ModelCityQ056 {
   bool P3WProof=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3w-film")>=0||(ModelCityChapterStitch.Phase=="p3w-look"||ModelCityChapterStitch.Phase=="p3x-look");
   void P3WNorthCourt(string qa){
      if(!P3WProof)return;
      var restore=Body.position;var rotation=Body.rotation;float previousPitch=pitch;
      var g=northGallery;int falls=g.Falls;
      var masons=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
      MeshRenderer Pick(string n)=>masons.Single(x=>x.name==n);
      var lamp=Pick("Sun Court turned enamel bowl, mounted on the original inclined arm");
      var shadow=sun.bridgeSurface.Single() as MeshRenderer;
      var mainGate=Pick("P3W deep oak lookout cut and open roof above the existing beam");
      var far=Pick("P3W second stone opening frames actual light beyond the lamp");
      var farDepth=Pick("P3W third depth in the sunlit paper court, not a wall card");
      var bench=Pick("P3W grounded binding bench visibly beneath the actual scale workstation");
      var small=g.scaleBeam.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="Mini blue beam");
      var top=g.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="Solid table top");
      NorthNeed(g.Seated&&g.State.crossed&&g.Inner&&sun.ActiveBridge&&sun.State.crossed&&PhysicalNorthBridge()&&shadow.enabled&&lamp.enabled,
          "must begin from the two original physically earned bridges");
      NorthTo(124.03f,8.4f,71.83f);
      NorthNeed(g.BridgeOccupied&&Physics.Raycast(Body.position+Vector3.up*.25f,Vector3.down,out var hit,.50f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider==g.bridge,
          "new transition begins with actual feet on the narrow moving blue beam");
      var before=Body.position;float actualFov=Eyes.fieldOfView;
      using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3w-court"));
      var caps=new System.Collections.Generic.List<string>();
      int head,nearLamp,nearFoot,nearArch,farLamp,farFoot,farArch,deepPixels,tableA,tableB,benchA,benchB,originalMini;
      int firstTurn=0,secondTurn=0;
      ModelCitySound.Begin("p3w-court",50f/3f);
      try{
         var walk=HL(124.08f,9.72f,80.53f);
         MakingAim(walk,1);
         MakingHold(walk,22,f);
         f.Still(Path.Combine(qa,"p3w-01-original-bridge-approach.jpg"));
         P4JNorthPair(qa,f,masons,"01");
         P4KNorthPair(qa,f,masons,"01");
         MakingWalk(124.17f,8.4f,75.93f,walk,f,.83f);
         MakingHold(walk,23,f);
         head=f.Mask(mainGate);
         f.Still(Path.Combine(qa,"p3w-02-forward-from-unchanged-far-landing.jpg"));
         P3XSurvey(masons,qa,"02");
         P4JNorthPair(qa,f,masons,"02");
         P4KNorthPair(qa,f,masons,"02");
         firstTurn=f.Count;
         var exactQ06=HL(111.43f,6.67f,57.10f);
         MakingWalk(123.86f,8.4f,75.43f,exactQ06,f,.74f);
         MakingHold(exactQ06,41,f);
         nearLamp=f.Mask(lamp);nearFoot=f.Mask(shadow);nearArch=f.Mask(far);
         f.Still(Path.Combine(qa,"p3w-03-original-light-direct.jpg"));
         P3XSurvey(masons,qa,"03");
         P4JNorthPair(qa,f,masons,"03");
         P4KNorthPair(qa,f,masons,"03");
         if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4d-film")>=0){
            var drawing=Pick("P4D real working print set on the same far lower table");
            var existing=g.bridge.GetComponent<MeshRenderer>();
            NorthNeed(existing&&existing.enabled,"same original physically present blue support beneath feet");
            int print=f.Mask(drawing),beam=f.Mask(existing);
            File.WriteAllText(Path.Combine(qa,"p4d-north-three-depths.txt"),FormattableString.Invariant(
             $"Shared ordinary north eye {Eyes.transform.position:F4} at FOV {f.Fov}: foreground bridge {beam}px + lower paper {print}px + far real aperture {nearArch}px; original lamp {nearLamp}px, actual Q06 footprint {nearFoot}px.\n"));
            NorthNeed(print>=750&&beam>=500&&nearArch>=5000&&nearLamp>=350&&nearFoot>=290,
               "one same-eye figure must contain actual near feet context, workbench below, and far real depth: "+beam+"/"+print+"/"+nearArch);
         }
         caps.Add(FormattableString.Invariant($"central high eye {Eyes.transform.position:F4} yaw {Body.eulerAngles.y:F2}: {nearLamp}/{nearFoot}/{nearArch}"));
         MakingWalk(122.92f,8.4f,76.55f,exactQ06,f,.73f);
         MakingHold(exactQ06,36,f);
         farLamp=f.Mask(lamp);farFoot=f.Mask(shadow);farArch=f.Mask(far);deepPixels=f.Mask(farDepth);
         f.Still(Path.Combine(qa,"p3w-04-original-light-offset.jpg"));
         P3XSurvey(masons,qa,"04");
         P4JNorthPair(qa,f,masons,"04");
         P4KNorthPair(qa,f,masons,"04");
         caps.Add(FormattableString.Invariant($"offset high eye {Eyes.transform.position:F4} yaw {Body.eulerAngles.y:F2}: {farLamp}/{farFoot}/{farArch}/{deepPixels}"));
         var table=HL(110.92f,5.15f,71.52f);secondTurn=f.Count;
         MakingHold(table,42,f);
         tableA=f.Mask(top);benchA=f.Mask(bench);originalMini=f.Mask(small);
         f.Still(Path.Combine(qa,"p3w-05-same-model-in-the-lower-room.jpg"));
         P3XSurvey(masons,qa,"05");
         P4JNorthPair(qa,f,masons,"05");
         P4KNorthPair(qa,f,masons,"05");
         MakingWalk(123.23f,8.4f,77.31f,table,f,.66f);
         MakingHold(table,33,f);
         tableB=f.Mask(top);benchB=f.Mask(bench);
         f.Still(Path.Combine(qa,"p3w-06-lower-workroom-through-offset-opening.jpg"));
         P3XSurvey(masons,qa,"06");
         P4JNorthPair(qa,f,masons,"06");
         P4KNorthPair(qa,f,masons,"06");
      }finally{ModelCitySound.End();}
      P4JGuardWalkingProof(qa);
      NorthTo(restore.x,restore.y,restore.z);Body.rotation=rotation;pitch=previousPitch;Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
      string measurements=$"front {head}; original lamp {nearLamp}/{farLamp}; original physical shadow {nearFoot}/{farFoot}; actual arch {nearArch}/{farArch}; third depth {deepPixels}; actual old table {tableA}/{tableB}; lower bench {benchA}/{benchB}; existing mini beam {originalMini}";
      File.WriteAllText(Path.Combine(qa,"p3w-geometry-measurements.txt"),measurements+"\n"+string.Join("\n",caps)+"\n");
      NorthNeed(head>180&&nearLamp>380&&farLamp>350&&nearFoot>295&&farFoot>275&&nearArch>500&&farArch>650&&deepPixels>450&&
          tableA>75&&tableB>75&&benchA>2500&&benchB>1800&&originalMini>70&&Mathf.Approximately(actualFov,64)&&g.Falls==falls,
          "three visible real depths from actual walking camera: "+measurements);
      NorthNeed(Vector3.Distance(before,restore)>2f&&f.Count>110&&g.Seated&&g.State.crossed&&Anchor==6,"ordinary traversable high gate and original resolution");
      File.WriteAllText(Path.Combine(qa,"p3w-native.txt"),$"PASS: {f.Count} continuous frames at native 64 degree FOV from real support to the two lookout lines. {measurements}. No camera change in ordinary play, no fake depth or replica lamp/table/bridge.\n");
      File.WriteAllText(Path.Combine(qa,"p3w-range.txt"),$"{firstTurn}\n{secondTurn}\n{f.Count}\n");
   }
}
