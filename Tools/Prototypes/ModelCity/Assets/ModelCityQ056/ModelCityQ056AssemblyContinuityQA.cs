using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4TFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4t-film")>=0;
    ModelCityAssemblyContinuity P4TReal()=>cargo.GetComponentsInChildren<ModelCityAssemblyContinuity>(true).Single();
    bool p4tOrigins;
    void P4TCargoWitness(string q,P3LSheetProofFrames f,string step)
    {
      if(!P4TFilm)return;
      var a=P4TReal();var body=Body.position;var eye=Eyes.transform.position;var r=Eyes.transform.rotation;
      var actual=cargo.shell.GetComponentsInChildren<MeshRenderer>(true);
      var scales=cargo.shell.localScale;
      int beforeShell=0,afterShell=0,cut=0,brace=0,room=0;
      try{
         a.ScaleView(false);f.Still(Path.Combine(q,$"p4t-cargo-{step}-0.jpg"));
         beforeShell=f.MaskTogether(actual);
         a.ScaleView(true);f.Still(Path.Combine(q,$"p4t-cargo-{step}-1.jpg"));
         afterShell=f.MaskTogether(actual);cut=f.Mask(a.smallSection);brace=f.Mask(a.carriage);room=f.Mask(a.fullSection);
      }finally{a.ScaleView(true);}
      CargoNeed(Vector3.Distance(body,Body.position)<.00015f&&Quaternion.Angle(r,Eyes.transform.rotation)<.003f&&
                scales==cargo.shell.localScale&&(!cargo.Moving||Vector2.Distance(new Vector2(cargo.shell.position.x,cargo.shell.position.z),new Vector2(cargo.bearing.position.x,cargo.bearing.position.z))<.00016f)&&a.smallSection.transform.parent==cargo.shell&&a.carriage.transform.parent==cargo.bearing,
                "exact same actual first-person eye and live R09 state in A/B, no alternate shell");
      var point=Eyes.WorldToViewportPoint(cargo.shell.position);
      File.AppendAllText(Path.Combine(q,"p4t-cargo.txt"),FormattableString.Invariant(
        $"{step}|{body:F5}|{eye:F5}|{scales.x:F6}|{beforeShell}|{afterShell}|{cut}|{brace}|{room}|{cargo.State.shelf}|{cargo.Moving}|{cargo.frontShutter.gameObject.activeSelf}|{point:F6}\n"));
    }
    void P4TReceiverEye(string q,Transform item)
    {
       if(!P4TFilm)return;
       CargoNeed(cargo.State.shelf==1&&!cargo.Moving&&cargo.frontShutter.gameObject.activeSelf,
          "real existing return bank, before mounting or unlocking");
       var r=Body.rotation;float before=pitch;
       using var f=new P3LSheetProofFrames(Eyes,q);
       try{
          RegisterLook(item.position+Vector3.up*.137f);
          P4TCargoWitness(q,f,"received-original-full-before-mount");
       }finally{ZWay(r,before);}
    }
    void P4TExhibitState(string q,string phase)
    {
       if(!P4TFilm)return;
       var v=P4TReal();int on=0;
       for(int i=0;i<3;i++){
          int bit=1<<i;if(v.fittedSplints[i].gameObject.activeInHierarchy)on|=bit;
          ExpoNeed(v.fittedSplints[i].transform.parent==exhibit.assembly[i]&&v.sourceSplints[i].transform.parent==exhibit.item[i]&&
                   v.fittedSplints[i].GetComponent<MeshFilter>().sharedMesh==v.sourceSplints[i].GetComponent<MeshFilter>().sharedMesh,
               "the actual archived three source shapes reappear at the original three installed joints");
       }
       ExpoNeed(on==exhibit.State.installed,"the three finished material seams obey only original seated bitmask");
       File.AppendAllText(Path.Combine(q,"p4t-exhibit-states.txt"),
          $"{phase}|{exhibit.State.installed}|{on}|{exhibit.State.owned}|{exhibit.State.hand}|{exhibit.State.paired}|{exhibit.State.exited}|{exhibit.redLeaf.gameObject.activeSelf}\n");
    }
    void P4TExhibitSource(int index)
    {
       if(!P4TFilm||!p4tOrigins)return;
       var q=Path.GetDirectoryName(ModelCityChapterStitch.Report);var v=P4TReal();
       using var f=new P3LSheetProofFrames(Eyes,q);
       var old=Body.rotation;float dp=pitch;
       try{
          RegisterLook(v.sourceSplints[index].bounds.center);
          f.Still(Path.Combine(q,$"p4t-exhibit-actual-source-{index}.jpg"));
          int crop=f.Mask(v.sourceSplints[index]);
          File.AppendAllText(Path.Combine(q,"p4t-exhibit-sources.txt"),FormattableString.Invariant(
               $"{index}|{Body.position:F5}|{Eyes.transform.position:F5}|{Anchor}|{crop}\n"));
       }finally{ZWay(old,dp);}
    }
    void P4TExhibitRead(string q,P3LSheetProofFrames f,string phase)
    {
       if(!P4TFilm)return;
       var v=P4TReal();var eye=Eyes.transform.position;var body=Body.position;var rot=Eyes.transform.rotation;
       try{
          v.AssemblyView(false);f.Still(Path.Combine(q,$"p4t-exhibit-{phase}-0.jpg"));
          v.AssemblyView(true);f.Still(Path.Combine(q,$"p4t-exhibit-{phase}-1.jpg"));
          var p=v.fittedSplints.Select(f.Mask).ToArray();
          File.AppendAllText(Path.Combine(q,"p4t-exhibit-eyes.txt"),FormattableString.Invariant(
             $"{phase}|{body:F5}|{eye:F5}|{Body.eulerAngles.y:F2}|{pitch:F2}|{string.Join("|",p)}|{f.Mask(v.backing)}|{exhibit.State.installed}|{exhibit.State.paired}|{exhibit.redLeaf.gameObject.activeSelf}\n"));
       }finally{v.AssemblyView(true);}
       ExpoNeed(Vector3.Distance(eye,Eyes.transform.position)<.00014f&&Quaternion.Angle(rot,Eyes.transform.rotation)<.003f,
                "the original final frames have the same actual foot and no camera replacement");
    }
}
