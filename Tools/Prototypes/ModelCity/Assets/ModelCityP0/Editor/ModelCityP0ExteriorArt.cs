using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ModelCityHeroArt {
    public static void ExteriorPass(Transform studio,Transform city,Transform oldStep) {
       // Layered workshop model: warm birch nosing, aged burnt copper, oxidized shadow;
       // the city opening is a real cut in wood and plaster, lit by the existing high workshop daylight.
       var mark=PhysicsMark(new[]{studio,city});
       var bench=Group("P0F / install the exterior stair as one cassette",studio,8);
       var location=Group("P0F / the house descends to the pencil ravine",city,9);
       var birch=M("MC_P0F_Flight_Oat","c8a677","8b6543",1,.45f,0,.23f,.68f);
       var oxidized=M("MC_P0F_Folded_Oxide","8a5438","56372b",2,.43f,0,.24f,.77f);
       var ply=M("MC_P0F_Dark_Section","594437","3f2e2a",1,.42f,0,.21f,.66f);
       var edge=M("MC_P0F_Exposed_Ply","d6b688","a68559",1,.43f,0,.20f,.55f);
       var shadow=M("MC_P0F_Recess","343537","1d222a",0,.38f,0,.18f,.66f);
       var brass=M("MC_P0F_Connector_Brass","b3834e","70482d",5,.49f,.23f,.25f,.64f);
       var birchMini=M("MC_P0F_Flight_Oat_Scale","c8a677","8b6543",1,.45f,0,.23f,34f);
       var oxidMini=M("MC_P0F_Folded_Oxide_Scale","8a5438","56372b",2,.43f,0,.24f,38.5f);
       var plyMini=M("MC_P0F_Dark_Section_Scale","594437","3f2e2a",1,.42f,0,.21f,33f);
       var edgeMini=M("MC_P0F_Exposed_Ply_Scale","d6b688","a68559",1,.43f,0,.20f,27.5f);
       Vector3 X(float x,float y,float z)=>new Vector3(x,y,z);
       Transform[] all=city.GetComponentsInChildren<Transform>(true);
       var intermediate=all.Where(t=>t.name.Contains("Q03_DownLanding")&&t.GetComponent<Renderer>()).ToArray();
       if(intermediate.Length!=1)throw new Exception("P0F: can't identify the original exterior flight landing ("+intermediate.Length+")");
       var first=all.Where(t=>t.name.Contains("Q03_OutsideDown_A_T")&&t.GetComponent<Renderer>()).OrderBy(t=>t.name).ToArray();
       var second=all.Where(t=>t.name.Contains("Q03_OutsideDown_B_T")&&t.GetComponent<Renderer>()).OrderBy(t=>t.name).ToArray();
       if(first.Length!=16||second.Length!=16)throw new Exception("P0F: can't identify both original runs");
       var a0=first[0].GetComponent<Renderer>().bounds;
       var a1=first[^1].GetComponent<Renderer>().bounds;
       var b0=second[0].GetComponent<Renderer>().bounds;
       var b1=second[^1].GetComponent<Renderer>().bounds;
       var landingBound=intermediate[0].GetComponent<Renderer>().bounds;
       Debug.Log($"P0F stair actual A {a0.min:F3} to {a1.max:F3}; B {b0.min:F3} to {b1.max:F3}; turn {landingBound.min:F3} .. {landingBound.max:F3}");
       // Same fabricated section: twenty-millimetre model assembly by the old slot, full-scale
       // assembly using the actual imported tread bounds. Render-only parts never enter the headroom.
       foreach(var t in oldStep.GetComponentsInChildren<Renderer>(true))t.enabled=false;
       var kit=Group("P0F_Work_Exterior_Cassette",bench,8);
       var modelEnd=oldStep.position+X(-.037f,0,-.012f);
       var modelOrigin=X(a0.min.x,0,a0.center.z);
       var offset=modelEnd-X(0,modelEnd.y-1.032f,0);
       kit.position=offset;
       var socket=Group("P0F_Work_Exterior_Seat",bench,8);
       const float scale=.02f;
       Vector3 Mini(Vector3 cityPoint)=>offset+(cityPoint-modelOrigin)*scale;
       void Mapped(string n,Transform large,Vector3 position,Vector3 size,Material world,Material small,bool noShadows=false) {
          var a=V(n,large,position,size,world,true);
          var b=V(n+" at 1 to 50",kit,Mini(position),size*scale,small,true);
          if(noShadows){NoShadow(a);NoShadow(b);}
       }
       void Stringer(Transform parent,Bounds start,Bounds end,float anchorZ,int group) {
          // On the underside with shallow chipped plywood and open construction, not fake guardrails.
          var p=X(start.min.x+.085f,start.max.y-.255f,anchorZ);
          var q=X(end.max.x-.055f,end.max.y-.255f,anchorZ);
          Vector3 mid=(p+q)*.5f,u=q-p;
          var bulk=V("Folded outer apron of flight "+group,parent,mid,X(u.magnitude,.343f,.104f),oxidized,true);
          var replica=V("Folded apron in miniature "+group,kit,Mini(mid),X(u.magnitude,.343f,.104f)*scale,oxidMini,true);
          var rot=Quaternion.FromToRotation(Vector3.right,u.normalized);bulk.transform.rotation=rot;replica.transform.rotation=rot;
          var lip=V("Recessed pale veneer of flight "+group,parent,mid+X(0,-.096f,-.057f),X(u.magnitude*.977f,.034f,.028f),edge,true);
          var lipMini=V("Pale veneer in miniature "+group,kit,Mini(mid+X(0,-.096f,-.057f)),X(u.magnitude*.977f,.034f,.028f)*scale,edgeMini,true);
          lip.transform.rotation=rot;lipMini.transform.rotation=rot;
       }
       void Flight(Transform[] steps,int id) {
          for(int i=0;i<steps.Length;i++){
             var t=steps[i];var r=t.GetComponent<Renderer>();var b=r.bounds;
             r.sharedMaterials=r.sharedMaterials.Select(_=>i<=1?edge:birch).ToArray();
             // Remove old P0D decoration only on the first exterior flight.
             foreach(var p in t.GetComponentsInChildren<Renderer>(true).Where(x=>x.name.StartsWith("Read the real tread riser")))p.enabled=false;
             V("Full step at exact ratio "+id+"/"+i,kit,Mini(b.center),b.size*scale,i<=1?edgeMini:birchMini,true);
             Vector3 p0=X(b.center.x,b.max.y-.074f,b.center.z);
             Mapped("Single leading edge "+id+"/"+i,t,p0+X(b.extents.x-.008f,0,0),X(.048f,.138f,b.size.z*.988f),edge,edgeMini);
             // An inboard, low sheet pin registers the distinctive shared path without a UI arrow.
             Mapped("Cut copper border "+id+"/"+i,t,X(b.center.x,b.max.y+.009f,b.min.z+.097f),X(b.size.x*.948f,.016f,.143f),oxidized,oxidMini,true);
             if(i==0||i==7||i==15){
                Mapped("Keyed cap on the copper border "+id+"/"+i,t,X(b.center.x,b.max.y+.018f,b.min.z+.097f),X(.118f,.016f,.102f),brass,oxidMini,true);
             }
          }
          var s=steps[0].GetComponent<Renderer>().bounds;
          var e=steps[^1].GetComponent<Renderer>().bounds;
          // Attach to active-state children instead of changing the original collision or seasonal geometry.
          Stringer(steps[0],s,e,s.min.z+.044f,id);
          Stringer(steps[0],s,e,s.max.z-.044f,id+2);
       }
       Flight(first,0);Flight(second,1);
       var rails=all.Where(t=>t.name.Contains("Q03_OutsideDown_")&&(t.name.Contains("_post")||t.name.EndsWith("_cap"))&&t.GetComponent<MeshFilter>()).ToArray();
       if(rails.Length!=24)throw new Exception("P0F: cannot match the original 24 outer rails and posts.");
       foreach(var t in rails) {
          var model=new GameObject("Matched rail at 1 to 50: "+t.name);
          model.transform.position=Mini(t.position);model.transform.rotation=t.rotation;model.transform.localScale=t.lossyScale*scale;
          model.transform.SetParent(kit,true);model.layer=8;
          model.AddComponent<MeshFilter>().sharedMesh=t.GetComponent<MeshFilter>().sharedMesh;
          model.AddComponent<MeshRenderer>().sharedMaterial=oxidMini;
          var rr=t.GetComponent<Renderer>();rr.sharedMaterials=rr.sharedMaterials.Select(_=>oxidized).ToArray();
       }
       // The two battered plaster edges frame the break; the real east boundary stays in exactly the same place.
       // Making them sober keeps the sunlit wood descent legible instead of competing with white slabs.
       var face=M("MC_P0F_Section_Plaster","afaaa0","8e8e88",0,.38f,0,.20f,.64f);
       var backing=M("MC_P0F_Section_Cut_Timber","856e5b","5a4639",1,.42f,0,.23f,.60f);
       var deck=M("MC_P0F_Shadow_of_Red_Roof","969187","756652",2,.42f,0,.22f,.60f);
       foreach(var t in all.Where(t=>t.name=="Q03 east rim south return"||t.name=="Q03 east rim north solid")){
          var rr=t.GetComponent<Renderer>();rr.sharedMaterial=face;
          var d=rr.bounds;
          V("Lower cut dado in the house's actual wall",location,X(d.center.x,d.min.y+.106f,d.center.z),X(d.size.x+.013f,.213f,d.size.z+.006f),backing,true);
          float sign=t.name.Contains("south")?1:-1;
          V("One casement cheek faces the cut where the stair crosses the wall",location,X(d.center.x,d.center.y,d.center.z+sign*(d.extents.z+.010f)),X(d.size.x*.943f,d.size.y*.992f,.024f),backing,true);
       }
       var upper=all.Single(t=>t.name.EndsWith("Q03_DaylightTread")&&t.GetComponent<Renderer>());
       var upperRenderer=upper.GetComponent<Renderer>();
       upperRenderer.sharedMaterials=upperRenderer.sharedMaterials.Select(_=>deck).ToArray();
       var turn=Group("P0F_City_Intermediate_Fit",location,9);
       var fittedLead=Group("P0F_City_Exterior_Threshold",location,9);
       // The brass return ends at the genuine first tread, not out in the void or down the other stair.
       NoShadow(V("Copper join leaf visible when turning towards the outside",fittedLead,X(56.07f,5.410f,28.80f),X(.245f,.015f,1.636f),oxidized,true));
       NoShadow(V("Bare timber on the indoor side of the actual break",fittedLead,X(55.86f,5.408f,28.80f),X(.180f,.012f,1.64f),edge,true));
       // Genuine intermediate floor; existing collision does not change.
       var l=landingBound;
       Mapped("Offset tread turn cut from the same material as both runs",turn,X(l.center.x,l.max.y+.0075f,l.center.z),X(l.size.x*.974f,.016f,l.size.z*.974f),birch,birchMini,true);
       Mapped("Shallow fixed copper edging along the offset",turn,X(l.min.x+.077f,l.max.y+.019f,l.center.z),X(.092f,.014f,l.size.z*.973f),oxidized,oxidMini,true);
       Mapped("Visible exterior cut-edge below the turn",turn,X(l.max.x-.012f,l.max.y-.091f,l.center.z),X(.039f,.132f,l.size.z*.987f),ply,plyMini);
       // Bench housing is a physical raised edge/small slot, not an extra doorway.
       var at=Mini(X(a0.min.x,5.4f,a0.center.z)); const float tY=1.034f;
       V("Half model plaster key at the wall",socket,X(at.x-.028f,tY+.030f,at.z+.004f),X(.054f,.079f,.078f),plyMini,true);
       V("Open recessed slot face behind the piece",socket,X(at.x-.003f,at.y-.012f,at.z),X(.012f,.033f,.043f),shadow,true);
       V("Cut face outlines the empty exterior edge",socket,X(at.x-.004f,at.y+.007f,at.z),X(.016f,.013f,.067f),edgeMini,true);
       V("Empty lower lane is a narrow stack of plywood",socket,X(at.x+.15f,tY-.009f,at.z+.032f),X(.303f,.024f,.111f),plyMini,true);
       // Two workshop kneels actually touch the parked cassette's stringers. The isolated loose part
       // has daylight between itself and the wall, rather than appearing half slotted before E.
       var parkedAt=offset+X(.015f,0,-.174f);
       var parkedYaw=Quaternion.Euler(0,-22f,0);
       foreach(var b in new[]{a0,b1}){
          var foot=parkedAt+parkedYaw*((X(b.center.x,b.max.y-.418f,b.center.z)-modelOrigin)*scale);
          const float pedestal=1.004f;
          var stop=V("Workshop kneel supports the parked cassette",socket,X(foot.x,(foot.y+pedestal)*.5f,foot.z),
             X(.037f,foot.y-pedestal,.047f),plyMini,true);
          stop.transform.rotation=parkedYaw;
          V("Fine worn face on the resting jig",socket,X(foot.x,foot.y-.003f,foot.z),X(.039f,.007f,.048f),edgeMini,true).transform.rotation=parkedYaw;
       }
       foreach(float sign in new[]{-1f,1f}){
          V("Two paired exposed anchor faces "+sign,location,X(a0.min.x-.088f,5.307f,a0.center.z+sign*.63f),X(.108f,.128f,.237f),shadow,true);
          V("Two paired bronze joinery faces "+sign,location,X(a0.min.x-.103f,5.367f,a0.center.z+sign*.63f),X(.153f,.098f,.199f),brass,true);
          V("Cassette sits under the brass lip "+sign,fittedLead,X(a0.min.x+.055f,5.307f,a0.center.z+sign*.63f),X(.190f,.124f,.233f),oxidized,true);
          V("Same insert tabs on the only loose tool-shaped piece "+sign,kit,Mini(X(a0.min.x+.034f,5.307f,a0.center.z+sign*.63f)),X(.190f,.124f,.233f)*scale,oxidMini,true);
       }
       if(PhysicsMark(new[]{studio,city})!=mark)throw new Exception("P0F exterior artwork changed a collider or its transform");
       Debug.Log("P0F_EXTERIOR_ART original route, doors and collision fingerprint unchanged.");
       AssetDatabase.SaveAssets();
    }
}
