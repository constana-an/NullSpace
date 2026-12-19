using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityP0
{
    void P4QWorkingSectionEye(string qa,string tag){
       if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4q-film")<0)return;
       var a=studio.GetComponentsInChildren<ModelCityOpeningWorkingSection>(true).Single();
       var rs=studio.GetComponentsInChildren<MeshRenderer>(true);
       var lamp=rs.Single(r=>r.name=="Same spun brass lamp at workshop scale");
       var rule=rs.Single(r=>r.name=="P3H actual hand-size folding square");
       var sheet=studio.GetComponentsInChildren<ModelCityOpeningWorkingTable>(true).Single().newPage;
       var gate=firstGateRegister.arm.GetComponent<MeshRenderer>();
       var cam=playerCamera;var old=cam.transform.position;var body=Body.position;var dir=cam.transform.rotation;
       using var f=new P3LSheetProofFrames(cam,Path.Combine(qa,"p4q-workbench-replay"));
       try{
          for(int i=0;i<3;i++){
             a.Select(i);f.Still(Path.Combine(qa,$"p4q-opening-{tag}-{i}.jpg"));
             File.AppendAllText(Path.Combine(qa,"p4q-opening.txt"),FormattableString.Invariant(
                $"{tag}|{i}|{body:F5}|{old:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{State.stage}|{f.Mask(a.halfBuilt)}|{f.Mask(a.temporaryLid)}|{f.Mask(a.previous.openedShell)}|{f.Mask(rule)}|{f.Mask(gate)}|{f.Mask(lamp)}|{f.Mask(sheet)}\n"));
          }
       }finally{a.Select(1);}
       if(f.Fov!=64||Vector3.Distance(body,Body.position)>.0001f||Vector3.Distance(old,cam.transform.position)>.0001f||
         Quaternion.Angle(dir,cam.transform.rotation)>.003f)
           throw new InvalidOperationException("P4Q actual input and 64 degree optics must not be replaced");
    }
}
