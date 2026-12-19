using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4OPenumbraFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4o-film")>=0;
    void P4OShadowEye(string q,string tag,P3LSheetProofFrames f){
       if(!P4OPenumbraFilm)return;
       var v=GetComponent<ModelCityShadowPenumbra>();
       if(!v)throw new InvalidOperationException("P4O authentic linked shadow renderer");
       var cam=Eyes;var pos=cam.transform.position;var rot=cam.transform.rotation;var feet=Body.position;
       bool active=sun.ActiveBridge, lower=shadowLook.LowerIsVisible, waiting=sun.Moving, crossed=sun.State.crossed;
       bool floor=Physics.Raycast(new Vector3(109,4.64f,56),Vector3.down,out var hit,.60f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
       if(active!=(floor&&hit.collider==sun.bridgeCollision.Single())||v.walk.enabled!=active)
          throw new InvalidOperationException("P4O sole support contract before rendering at "+tag);
       try{
          for(int i=0;i<3;i++){
             v.Select(i);f.Still(Path.Combine(q,$"p4o-shadow-{tag}-{i}.jpg"));
             var a=f.DarkContribution(v.near);var b=f.DarkContribution(v.far);var c=f.DarkContribution(v.walk);
             var visible=f.Mask(v.walk);
             File.AppendAllText(Path.Combine(q,"p4o-shadow.txt"),FormattableString.Invariant(
                  $"{tag}|{i}|{feet:F5}|{pos:F5}|{Body.eulerAngles.y:F3}|{cam.transform.localEulerAngles.x:F3}|{sun.State.angle}|{active}|{waiting}|{lower}|{floor}|{crossed}|{a.pixels}/{a.mean:F3}|{b.pixels}/{b.mean:F3}|{c.pixels}/{c.mean:F3}|{visible}\n"));
          }
       }finally{v.Select(1);}
       if(Vector3.Distance(pos,cam.transform.position)>.0001f||Vector3.Distance(feet,Body.position)>.0001f||
         Quaternion.Angle(rot,cam.transform.rotation)>.003f||f.Fov!=64||sun.ActiveBridge!=active)
            throw new InvalidOperationException("P4O only optics, no camera, state, timing or physics.");
    }
}
