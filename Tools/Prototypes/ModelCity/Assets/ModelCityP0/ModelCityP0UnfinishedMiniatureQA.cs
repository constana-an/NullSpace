using System;
using System.IO;
using System.Linq;
using UnityEngine;
public sealed partial class ModelCityP0
{
    bool P4PFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4p-film")>=0;
    void P4PMiniatureEye(string qa,string tag){
       P4QWorkingSectionEye(qa,tag);
       if(!P4PFilm)return;
       var a=studio.GetComponentsInChildren<ModelCityOpeningUnfinishedMiniature>(true).Single();
       var seats=studio.GetComponentsInChildren<MeshRenderer>(true);
       var lamp=seats.Single(r=>r.name=="Same spun brass lamp at workshop scale");
       var table=seats.Single(r=>r.name=="The actual reachable edge of the solid working table");
       var rule=seats.Single(r=>r.name=="P3H actual hand-size folding square");
       var paper=studio.GetComponentsInChildren<ModelCityOpeningWorkingTable>(true).Single().newPage;
       var gate=firstGateRegister.arm.GetComponent<MeshRenderer>();
       var cam=playerCamera;var from=cam.transform.position;var rot=cam.transform.rotation;var feet=Body.position;
       using var f=new P3LSheetProofFrames(cam,Path.Combine(qa,"p4p-actual-studio-and-return"));
       try{
          for(int i=0;i<2;i++){
             a.Select(i==1);f.Still(Path.Combine(qa,$"p4p-studio-{tag}-{i}.jpg"));
             int shell=f.Mask(a.openedShell),closed=f.Mask(a.oldRoof),latched=f.Mask(gate),t=f.Mask(table),sq=f.Mask(rule),page=f.Mask(paper),ply=f.Mask(a.actualDoorPly),l=f.Mask(lamp);
             File.AppendAllText(Path.Combine(qa,"p4p-studio.txt"),FormattableString.Invariant(
                 $"{tag}|{i}|{feet:F5}|{from:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{State.stage}|{shell}|{closed}|{latched}|{t}|{sq}|{page}|{ply}|{l}\n"));
          }
       }finally{a.Select(true);}
       if(Vector3.Distance(from,cam.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
         Quaternion.Angle(rot,cam.transform.rotation)>.003f||f.Fov!=64)
          throw new InvalidOperationException("P4P no replacement of ordinary studio foot mark or lens.");
    }
}
