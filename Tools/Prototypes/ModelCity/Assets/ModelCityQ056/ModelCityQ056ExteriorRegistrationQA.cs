using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4SFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4s-film")>=0;
    ModelCityExteriorRegistration P4SReal()=>beyond.exactStudio.parent.GetComponentsInChildren<ModelCityExteriorRegistration>(true).Single();
    void P4SReadExterior(string q,P3LSheetProofFrames f,string stage){
       if(!P4SFilm)return;
       var v=P4SReal();var p=P4HProps();
       var feet=Body.position;var eye=Eyes.transform.position;var rot=Eyes.transform.rotation;
       v.PrintForQA(false);
       try{
          f.Still(Path.Combine(q,$"p4s-exterior-{stage}-0.jpg"));
          v.PrintForQA(true);
          f.Still(Path.Combine(q,$"p4s-exterior-{stage}-1.jpg"));
          var images=v.Print.Select(m=>f.Mask(m)).ToArray();
          int front=f.Mask(v.originalFront),door=f.MaskTogether(p.door),desk=f.MaskTogether(p.desk);
          int chair=f.MaskTogether(new[]{p.seat,p.chair}),floor=f.Mask(p.floor);
          File.AppendAllText(Path.Combine(q,"p4s-exterior.txt"),FormattableString.Invariant(
              $"{stage}|{feet:F5}|{eye:F5}|{Body.eulerAngles.y:F3}|{Eyes.transform.localEulerAngles.x:F3}|{string.Join("|",images)}|{front}|{door}|{desk}|{chair}|{floor}\n"));
       }finally{v.PrintForQA(true);}
       EndNeed(f.Fov==64&&Vector3.Distance(feet,Body.position)<.0002f&&Vector3.Distance(eye,Eyes.transform.position)<.0002f&&Quaternion.Angle(rot,Eyes.transform.rotation)<.003f,"same real eye P4S when testing the appearance of the print");
    }
    void P4SGlassRead(string q,P3LSheetProofFrames f,string phase){
       if(!P4SFilm)return;
       var rs=P4SReal().glassLaminates;var a=rs.Select(g=>g.enabled).ToArray();
       var eye=Eyes.transform.position;var feet=Body.position;var rot=Eyes.transform.rotation;
       int edge=0;
       try{
          foreach(var m in rs)m.enabled=false;
          f.Still(Path.Combine(q,$"p4s-glass-{phase}-0.jpg"));
          for(int i=0;i<rs.Length;i++)rs[i].enabled=a[i];
          f.Still(Path.Combine(q,$"p4s-glass-{phase}-1.jpg"));
          edge=f.MaskTogether(rs.Where(x=>x.enabled).ToArray());
       }finally{for(int i=0;i<rs.Length;i++)rs[i].enabled=a[i];}
       EndNeed(Vector3.Distance(eye,Eyes.transform.position)<.0002f&&Quaternion.Angle(rot,Eyes.transform.rotation)<.003f,"exact same first-person Q05 pose");
       File.AppendAllText(Path.Combine(q,"p4s-glass.txt"),FormattableString.Invariant($"{phase}|{feet:F5}|{eye:F5}|{a.Count(x=>x)}|{edge}|{glass.HasJoint}|{glass.State.left}|{glass.State.right}\n"));
    }
    void P4SFoldRead(string q,P3LSheetProofFrames f,string phase){
       if(!P4SFilm)return;
       var h=P4SReal().foldedStock;var eye=Eyes.transform.position;Quaternion rot=desk.goodFlap.rotation;
       DeskNeed(h&&h.transform.parent==desk.goodFlap,"new cut side follows exact old paper transform");
       int edge=0;
       try{
          h.enabled=false;f.Still(Path.Combine(q,$"p4s-fold-{phase}-0.jpg"));
          h.enabled=true;f.Still(Path.Combine(q,$"p4s-fold-{phase}-1.jpg"));
          edge=f.Mask(h);
       }finally{h.enabled=true;}
       DeskNeed(Vector3.Distance(eye,Eyes.transform.position)<.0002f&&Quaternion.Angle(rot,desk.goodFlap.rotation)<.003f,"no alter to original paper animation");
       File.AppendAllText(Path.Combine(q,"p4s-fold.txt"),FormattableString.Invariant($"{phase}|{Body.position:F5}|{eye:F5}|{desk.State.crease}|{edge}|{ActualDeskFloor()}|{Quaternion.Angle(Quaternion.identity,rot):F4}\n"));
    }
}
