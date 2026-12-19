using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4PCourtFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4p-film")>=0;
    void P4PCourtEye(string qa,string tag,P3LSheetProofFrames f){
       if(!P4PCourtFilm)return;
       var part=GetComponentInChildren<ModelCityReceiverTracingFold>(true);
       var lamp=GameObject.Find("Sun Court turned enamel bowl, mounted on the original inclined arm").GetComponent<MeshRenderer>();
       var opal=GameObject.Find("Opal disc recessed within the true shade thickness").GetComponent<MeshRenderer>();
       var existing=GameObject.Find("Well base visible below both ends, never a walking shadow").GetComponent<MeshRenderer>();
       if(!part||!lamp||!existing||!opal)throw new InvalidOperationException("P4P original hardware and lower paper reference");
       var eye=Eyes.transform.position;var feet=Body.position;var rot=Eyes.transform.rotation;
       bool active=sun.ActiveBridge;
       File.AppendAllText(Path.Combine(qa,"p4p-q06-lamp-ray.txt"),FormattableString.Invariant(
         $"{tag}|{part.originalLamp.transform.position:F4}|{part.originalLamp.transform.forward:F5}|{part.originalLamp.spotAngle:F3}|{part.originalLamp.intensity:F4}\n"));

       try{
          for(int i=0;i<2;i++){
             part.Select(i==1);f.Still(Path.Combine(qa,$"p4p-q06-{tag}-{i}.jpg"));
             int fold=f.Mask(part.continuousSheet),cut=f.Mask(part.scores),source=f.Mask(lamp),disc=f.Mask(opal),old=f.Mask(existing);
             var glow=f.RealLightContribution(part.originalLamp,part.continuousSheet);
             var oldglow=f.RealLightContribution(part.originalLamp,existing);
             int span=f.Mask((MeshRenderer)sun.bridgeSurface.Single());
             if(i==1&&(tag=="near-bank-lamp-and-paper-ordinary-look"||tag=="far-bank-same-side-step-looking-across-light")){
                try{
                   part.originalLamp.enabled=false;
                   f.Still(Path.Combine(qa,$"p4p-q06-{tag}-only-real-lamp-off.jpg"));
                }finally{part.originalLamp.enabled=true;}
             }
             File.AppendAllText(Path.Combine(qa,"p4p-q06.txt"),FormattableString.Invariant(
                $"{tag}|{i}|{feet:F5}|{eye:F5}|{Body.eulerAngles.y:F3}|{Eyes.transform.localEulerAngles.x:F3}|{sun.State.angle}|{active}|{shadowLook.LowerIsVisible}|{source}|{disc}|{fold}|{cut}|{old}|{span}|{glow.strong}/{glow.visible}|{oldglow.strong}/{oldglow.visible}\n"));
          }
       }finally{part.Select(true);}
       if(Vector3.Distance(eye,Eyes.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
         Quaternion.Angle(rot,Eyes.transform.rotation)>.003f||f.Fov!=64||sun.ActiveBridge!=active)
          throw new InvalidOperationException("P4P actual unchanged camera, support and local lighting state.");
    }
}
