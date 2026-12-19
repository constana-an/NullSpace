using System;
using System.IO;
using System.Linq;
using UnityEngine;
public sealed partial class ModelCityP0
{
    void P4OHighGlassEye(string qa,string tag){
       if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4o-film")<0)return;
       var glass=studio.GetComponentsInChildren<ModelCityOpeningHighGlass>(true).Single();
       var progress=studio.GetComponentsInChildren<ModelCityOpeningWorkingTable>(true).Single();
       var candidates=studio.GetComponentsInChildren<MeshRenderer>(true);
       var lamp=candidates.Single(r=>r.name=="Same spun brass lamp at workshop scale");
       var bench=candidates.Single(r=>r.name=="The actual reachable edge of the solid working table");
       var sash=candidates.Single(r=>r.name=="P4C actual repaired sash before the red door");
       var actualDepth=candidates.Single(r=>r.name=="P4C three real depths beyond the actual sash");
       var latch=firstGateRegister.arm.GetComponent<MeshRenderer>();
       var cam=playerCamera;var pos=cam.transform.position;var rot=cam.transform.rotation;var feet=Body.position;
       using var f=new P3LSheetProofFrames(cam,Path.Combine(qa,"p4o-native-opening"));
       try{
           for(int i=0;i<3;i++){
             glass.Select(i);f.Still(Path.Combine(qa,$"p4o-opening-{tag}-{i}.jpg"));
             File.AppendAllText(Path.Combine(qa,"p4o-opening.txt"),FormattableString.Invariant(
                $"{tag}|{i}|{feet:F5}|{pos:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{f.Mask(bench)}|{f.Mask(lamp)}|{f.Mask(latch)}|{f.Mask(sash)}|{f.Mask(progress.newPage)}|{f.Mask(actualDepth)}|{f.Mask(glass.highGlass)}\n"));
           }
       }finally{glass.Select(1);}
       if(Vector3.Distance(pos,cam.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
         Quaternion.Angle(rot,cam.transform.rotation)>.003f||f.Fov!=64)
          throw new InvalidOperationException("P4O compare gave up actual 64° camera, eye or original feet.");
    }
}
