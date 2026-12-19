using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool MakingFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3m-film")>=0;
    static Vector3 M(float x,float y,float z)=>new(x,y,z);
    Transform MakingChild(Transform p,string label)=>p.GetComponentsInChildren<Transform>(true).Single(t=>t.name==label);
    void MakingAim(Vector3 at,float weight)
    {
       var d=at-Eyes.transform.position;
       float target=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
       float down=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
       Body.rotation=Quaternion.Euler(0,Mathf.LerpAngle(Body.eulerAngles.y,target,weight),0);
       pitch=Mathf.DeltaAngle(0,Mathf.LerpAngle(Eyes.transform.localEulerAngles.x,Mathf.Clamp(down,-72f,72f),weight));
       Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
    }
    void MakingWalk(float x,float y,float z,Vector3 aim,P3LSheetProofFrames shot,float pace=1f)
    {
       var goal=M(x,y,z);int i;var a=glass.Recoveries;var b=sun.Recoveries;var c=northGallery.Falls;var f=desk.Falls;
       for(i=0;i<800;i++){
          var off=goal-Body.position;off.y=0;if(off.magnitude<.048f)break;
          var p=Body.position;Step(off.normalized*Mathf.Min(pace,off.magnitude*9f),.02f);
          if(Vector3.Distance(p,Body.position)>.21f)throw new InvalidOperationException("P3M must record genuine physical walking outside original door changes");
          MakingAim(aim,.103f);if(i%3==0)shot.Frame();
       }
       for(int j=0;j<7;j++)Step(Vector3.zero,.02f);
       if(i>=800||Mathf.Abs(Body.position.y-y)>.16f||a!=glass.Recoveries||b!=sun.Recoveries||c!=northGallery.Falls||f!=desk.Falls)
          throw new InvalidOperationException($"P3M physical route blocked before {goal:F3} at {Body.position:F3}");
    }
    void MakingHold(Vector3 at,int steps,P3LSheetProofFrames shot)
    {
       for(int i=0;i<steps;i++){Step(Vector3.zero,.02f);MakingAim(at,i==steps-1?1f:.157f);if(i%3==0)shot.Frame();}
    }
    bool MakingNorthTable(string q)
    {
       if(!MakingFilm)return false;
       var drawer=MakingChild(northGallery.transform,"P3M true filled apron under the north gallery table").GetComponent<MeshRenderer>();
       using var shot=new P3LSheetProofFrames(Eyes,Path.Combine(q,"movie-p3m-table"));
       NorthNeed(!northGallery.Inner&&northGallery.State.released&&!northGallery.Seated,"actual playable table after the original far clamp release");
       MakingWalk(108.36f,4.2f,70.34f,M(110.35f,4.98f,71.28f),shot);
       MakingWalk(109.34f,4.2f,71.52f,M(110.22f,5.102f,71.595f),shot);
       MakingHold(M(110.27f,4.965f,71.590f),13,shot);
       int lip=shot.Mask(drawer);shot.Still(Path.Combine(q,"p3m-table-native.jpg"));
       NorthNeed(lip>950&&Operate(false),"under the actual worktop, drawer visible and ordinary notch activation works");
       MakingHold(M(110.86f,5.38f,71.64f),41,shot);
       NorthNeed(northGallery.Seated&&PhysicalNorthBridge(),"original small slot still drives real upper support");
       shot.Still(Path.Combine(q,"p3m-notch-native.jpg"));
       File.WriteAllText(Path.Combine(q,"p3m-north-work-native.txt"),FormattableString.Invariant(
         $"PASS: {shot.Count} native frames at 50/3 fps, physically approached original L1 table after releasing original L2 clamp. Real drawer sampled {lip} px; one ordinary notch creates original upper support. Legacy true mirror and supported crossing are independently captured afterwards.\n"));
       return true;
    }
    bool MakingRulerApproach(string q)
    {
       if(!MakingFilm)return false;
       var rr=MakingChild(desk.transform,"P3M actual used open reel on the same original tape").GetComponent<MeshRenderer>();
       NorthNeed(desk.Unlocked&&!northGallery.Inner,"proceed only after actual Q07 crossing and return through G12");
       using var shot=new P3LSheetProofFrames(Eyes,Path.Combine(q,"movie-p3m-ruler"));
       MakingWalk(109.96f,4.2f,73.69f,M(115.58f,4.72f,73.99f),shot);
       MakingWalk(112.29f,4.2f,73.69f,M(116.56f,4.32f,74.41f),shot);
       MakingWalk(114.19f,4.2f,73.69f,M(115.55f,4.0f,74.98f),shot,.87f);
       MakingHold(M(115.53f,3.94f,75.04f),14,shot);
       int reel=shot.Mask(rr);shot.Still(Path.Combine(q,"p3m-tape-native.jpg"));
       DeskNeed(reel>3000&&desk.Active&&!northGallery.Inner,"original side door and genuinely visible off-path ruler reel");
       MakingWalk(119.10f,4.98f,73.69f,M(122.22f,5.35f,73.86f),shot);
       MakingWalk(121.51f,5.4f,73.69f,M(122.90f,5.84f,71.94f),shot);
       MakingWalk(122.37f,5.4f,73.69f,M(122.37f,6.08f,68.12f),shot);
       MakingWalk(122.37f,5.79f,69.10f,M(122.37f,6.91f,64.58f),shot);
       MakingWalk(122.37f,6.35f,64.34f,M(124.80f,7.46f,63.55f),shot);
       MakingWalk(122.43f,6.35f,63.71f,M(127.34f,7.13f,63.83f),shot);
       MakingWalk(125.62f,6.35f,63.70f,M(131.31f,7.10f,63.73f),shot,.93f);
       MakingHold(M(131.31f,6.8f,63.73f),15,shot);
       DeskNeed(Anchor==8&&desk.State.crease==0&&!ActualDeskFloor(),"same original ramp and undisturbed empty fold station");
       var r=MakingChild(desk.goodFlap,"P3M binding rises on the same real folding card");
       DeskNeed(r.parent==desk.goodFlap&&r.localPosition==Vector3.zero,"rendered edge sewn to original physical fold pivot");
       File.WriteAllText(Path.Combine(q,"p3m-ruler-native.txt"),FormattableString.Invariant(
         $"PASS: {shot.Count} native 50/3 fps frames on the original G1S passage, displayed reel {reel} px, original continuous tape and folder reach actual flat paper. New binding follows same animated source transform. Wrong/flat/correct and real settled floor captured in the independent fold test.\n"));
       return true;
    }
    MeshRenderer makingSmall,makingLarge;
    float makingFull;
    int makingSmallPixels;
    void MakingTagSource(string q,Transform retained)
    {
       if(!MakingFilm)return;
       makingSmall=MakingChild(retained,"P3M one copper tag remains on actual transporting shell").GetComponent<MeshRenderer>();
       makingLarge=MakingChild(cargo.transform,"P3M same copper tag lives on the inner R09 work surface").GetComponent<MeshRenderer>();
       makingFull=makingSmall.transform.lossyScale.x;
       CargoNeed(makingSmall.transform.parent==retained&&makingSmall.GetComponent<MeshFilter>().sharedMesh==makingLarge.GetComponent<MeshFilter>().sharedMesh&&
          Mathf.Abs(makingLarge.transform.lossyScale.x/makingFull-50f)<.001f,"piece is the same exact index mesh at full size and on the actual shell");
       using var photo=new P3LSheetProofFrames(Eyes,Path.Combine(q,"p3m-tag-proof-source"));
       MakingAim(makingSmall.bounds.center,1f);makingSmallPixels=photo.Mask(makingSmall);
       CargoNeed(makingSmallPixels>42,$"tag must be independently visible on the source shell at normal reach: {makingSmallPixels}");
       photo.Still(Path.Combine(q,"p3m-tag-native-source.jpg"));
    }
    void MakingTagCheckAt12mm(Transform retained)
    {
       if(!MakingFilm)return;
       CargoNeed(makingSmall&&makingSmall.transform.parent==retained&&Mathf.Abs(makingSmall.transform.lossyScale.x/makingFull-.02f)<.00007f,
          "identical copper leaf physically scales with the one original shell");
    }
    void MakingTagRoom(string q)
    {
       if(!MakingFilm)return;
       var target=makingLarge.bounds.center;var start=M(152.10f,7.61f,59.58f);
       for(int i=0;i<24;i++)R09Frame(q,Vector3.Lerp(start,target,Mathf.SmoothStep(0,1,(i+1)/24f)));
       for(int i=0;i<15;i++)R09Frame(q,target);
       using var photo=new P3LSheetProofFrames(Eyes,Path.Combine(q,"p3m-tag-proof-room"));
       int shown=photo.Mask(makingLarge);photo.Still(Path.Combine(q,"p3m-tag-native-room.jpg"));
       CargoNeed(shown>3300&&cargo.InRoom&&makingSmall.transform.parent==cargo.shell&&
          Mathf.Abs(makingSmall.transform.lossyScale.x-makingFull)<.00008f&&makingLarge.GetComponent<MeshFilter>().sharedMesh==makingSmall.GetComponent<MeshFilter>().sharedMesh,
          $"tag survives the 12 mm travel on exactly one shell and can be seen at the true indoor position {shown}");
       File.WriteAllText(Path.Combine(q,"p3m-tag-native.txt"),FormattableString.Invariant(
         $"PASS: single shared folded index geometry attached to the one R09 shell across the actual 0.600 → 0.012 → 0.600 m transport, scale 50:1 at original occupied R09 room. Source/room pixels {makingSmallPixels}/{shown}, physically reached by original gates with the same yaw/pitch preserved. Neither witness can act as support.\n"));
    }
}
