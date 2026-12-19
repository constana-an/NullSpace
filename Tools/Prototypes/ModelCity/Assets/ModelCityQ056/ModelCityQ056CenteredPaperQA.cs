using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4QCenterFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4q-film")>=0;
    void P4QCenteredEye(string qa,string tag,P3LSheetProofFrames f){
       if(!P4QCenterFilm)return;
       var mode=GetComponentInChildren<ModelCityCenteredPaperReceiver>(true);
       if(!mode||!mode.oldSource)throw new InvalidOperationException("P4Q real inherited source and actual receiver");
       var parent=GetComponentInChildren<ModelCityReceiverTracingFold>(true);
       var opal=GameObject.Find("Opal disc recessed within the true shade thickness").GetComponent<MeshRenderer>();
       var bridge=(MeshRenderer)sun.bridgeSurface.Single();
       var feet=Body.position;var camera=Eyes.transform.position;var rot=Eyes.transform.rotation;var floor=sun.ActiveBridge;
       try{
          for(int i=0;i<2;i++){
             mode.Select(i==1);f.Still(Path.Combine(qa,$"p4q-q06-{tag}-{i}.jpg"));
             var rays=f.RealLightContribution(mode.oldSource,mode.curl);
             var earlier=f.RealLightContribution(mode.oldSource,parent.continuousSheet);
             int lamp=f.Mask(opal),foot=f.Mask(bridge);
             File.AppendAllText(Path.Combine(qa,"p4q-q06.txt"),FormattableString.Invariant(
                 $"{tag}|{i}|{feet:F5}|{camera:F5}|{Body.eulerAngles.y:F3}|{Eyes.transform.localEulerAngles.x:F3}|{sun.State.angle}|{floor}|{shadowLook.LowerIsVisible}|{lamp}|{foot}|{rays.strong}/{rays.visible}|{earlier.strong}/{earlier.visible}\n"));
             if(i==1&&(tag=="far-center-look-down"||tag=="far-center-look-level")){
                try{mode.oldSource.enabled=false;f.Still(Path.Combine(qa,$"p4q-q06-{tag}-qa-original-lamp-off.jpg"));}
                finally{mode.oldSource.enabled=true;}
             }
          }
       }finally{mode.Select(true);}
       if(Vector3.Distance(feet,Body.position)>.0001f||Vector3.Distance(camera,Eyes.transform.position)>.0001f||
          Quaternion.Angle(rot,Eyes.transform.rotation)>.003f||f.Fov!=64||floor!=sun.ActiveBridge)
             throw new InvalidOperationException("P4Q real repaired sight, no view or bridge-state replacement");
    }
}
