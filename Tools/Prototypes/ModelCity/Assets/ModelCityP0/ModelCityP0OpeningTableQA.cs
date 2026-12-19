using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityP0
{
    bool P4MFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4m-film")>=0;
    void P4MTablePair(string qa,string k)
    {
        P4OHighGlassEye(qa,k);
        P4PMiniatureEye(qa,k);
        if(!P4MFilm)return;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4n-film")>=0){P4NPair(qa,k);return;}
        var b=studio.GetComponentsInChildren<ModelCityOpeningWorkingTable>(true).Single();
        var all=studio.GetComponentsInChildren<MeshRenderer>(true);
        var lamp=all.Single(r=>r.name=="Same spun brass lamp at workshop scale");
        var desk=all.Single(r=>r.name=="The actual reachable edge of the solid working table");
        var legs=all.Where(r=>r.name=="Solid end bearer gives workbench real obstruction").ToArray();
        var rule=all.Single(r=>r.name=="P3H actual hand-size folding square");
        var door=firstGateRegister.arm.GetComponent<MeshRenderer>();
        var cam=playerCamera;var p=cam.transform.position;var rot=cam.transform.rotation;var feet=Body.position;
        using var f=new P3LSheetProofFrames(cam,Path.Combine(qa,"p4m-native-review"));
        void Measure(string v) {
            f.Still(Path.Combine(qa,$"p4m-{k}-{v}.jpg"));
            var a=f.Mask(desk);var c=f.Mask(lamp);var d=f.Mask(rule);var dr=f.Mask(door);var s=f.Mask(b.newPage);var support=f.MaskTogether(legs);
            File.AppendAllText(Path.Combine(qa,"p4m-opening-masks.txt"),FormattableString.Invariant(
                $"{k}|{v}|{feet:F5}|{p:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{a}|{c}|{d}|{dr}|{s}|{support}\n"));
        }
        try{
            b.ForReview(false);Measure("before");
        }finally{b.ForReview(true);}
        Measure("after");
        if(Vector3.Distance(p,cam.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
           Quaternion.Angle(rot,cam.transform.rotation)>.003f||f.Fov!=64)
           throw new InvalidOperationException("same original native feet/FOV/pose with no camera pose replacement");
    }

    void P4NPair(string qa,string k)
    {
        var v=studio.GetComponentsInChildren<ModelCityOpeningWorkbenchSiting>(true).Single();
        var w=studio.GetComponentsInChildren<ModelCityOpeningWorkingTable>(true).Single();
        var rs=studio.GetComponentsInChildren<MeshRenderer>(true);
        var lamp=rs.Single(r=>r.name=="Same spun brass lamp at workshop scale");
        var desk=rs.Single(r=>r.name=="The actual reachable edge of the solid working table");
        var rule=rs.Single(r=>r.name=="P3H actual hand-size folding square");
        var sash=rs.Single(r=>r.name=="P4C actual repaired sash before the red door");
        var gate=firstGateRegister.arm.GetComponent<MeshRenderer>();
        var cam=playerCamera;var pos=cam.transform.position;var rot=cam.transform.rotation;var feet=Body.position;
        using var f=new P3LSheetProofFrames(cam,Path.Combine(qa,"p4n-native-review"));
        try{
            for(int i=0;i<=3;i++){
                v.Select(i);f.Still(Path.Combine(qa,$"p4n-{k}-{i}.jpg"));
                int a=f.Mask(desk),b=f.Mask(lamp),c=f.Mask(rule),d=f.Mask(sash),g=f.Mask(gate),page=f.Mask(w.newPage);
                File.AppendAllText(Path.Combine(qa,"p4n-native-masks.txt"),FormattableString.Invariant($"{k}|{i}|{feet:F5}|{pos:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{a}|{b}|{c}|{d}|{g}|{page}\n"));
            }
        }finally{v.Select(1);}
        if(Vector3.Distance(pos,cam.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
           Quaternion.Angle(rot,cam.transform.rotation)>.003f||f.Fov!=64)
           throw new InvalidOperationException("same original native feet/FOV/pose with no camera replacement");
    }
}
