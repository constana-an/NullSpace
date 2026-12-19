using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4IFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4i-film")>=0;
    void P4IAnglePair(string qa,P3LSheetProofFrames film,string stage)
    {
        if(!P4IFilm)return;
        var all=beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
        var refs=beyond.exactStudio.parent.GetComponentsInChildren<ModelCityReturnFoldVisual>(true).Single();
        var props=P4HProps();var lamp=props.desk.Where(r=>r.name.StartsWith("Same spun brass lamp at workshop scale",StringComparison.Ordinal)
           ||r.name is "L0 mast" or "L0 hinged arm" or "L0 weighted lamp foot").ToArray();
        var inner=all.Where(r=>(r.name.StartsWith("SM_MC_L0_G01_A_",StringComparison.Ordinal)||r.name.StartsWith("SM_MC_L0_G1E_B_",StringComparison.Ordinal))&&!r.name.Contains("Stud")
            ||r.name.StartsWith("L0 G01 split lacquer post",StringComparison.Ordinal)||r.name=="L0 G01 head raised edge").ToArray();
        Vector3 e=Eyes.transform.position,f=Body.position;Quaternion q=Eyes.transform.rotation;
        void Read(string n) {
            int desk=film.MaskTogether(props.desk),light=film.MaskTogether(lamp),red=film.MaskTogether(props.door),
              both=film.MaskTogether(inner),heel=film.Mask(refs.fold.GetComponent<MeshRenderer>());
            int chair=film.MaskTogether(new[]{props.seat,props.chair}),floor=film.Mask(props.floor);
            var real=film.NativeAppearanceDifference(lamp);
            string k=FormattableString.Invariant($"{stage}|{n}|{f:F5}|{e:F5}|{Body.eulerAngles.y:F2}|{pitch:F2}|{desk}|{light}|{real.definite}|{red}|{both}|{chair}|{floor}|{heel}");
            File.AppendAllText(Path.Combine(qa,"p4i-masks.txt"),k+"\n");
            film.Still(Path.Combine(qa,$"p4i-{stage}-{n}.jpg"));
        }
        try{
            refs.ForReview(false);Read("before");
        }finally{refs.ForReview(true);}
        Read("after");
        EndNeed(Vector3.Distance(e,Eyes.transform.position)<.0001f&&Vector3.Distance(f,Body.position)<.0001f&&
             Quaternion.Angle(q,Eyes.transform.rotation)<.003f&&film.Fov==64,"same actual feet and eyes for each genuine cutaway impression");
    }
}
