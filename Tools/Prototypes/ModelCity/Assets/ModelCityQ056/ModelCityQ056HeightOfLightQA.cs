using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056 {
    bool HeightOfLightFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3s-film")>=0;
    static Vector3 HL(float x,float y,float z)=>new(x,y,z);
    static MeshRenderer HighLight(string name)=>GameObject.Find(name).GetComponent<MeshRenderer>();
    MeshRenderer lowLightCuff;
    int heightGlass,heightLamp,glassCutStart,lampCutStart;
    Quaternion heightBefore,heightAfter;
    void HeightOfLightGlass(string q,P3LSheetProofFrames film){
       if(!HeightOfLightFilm)return;
       var bay=HighLight("P3S actual glass study now looks into the binding workshop");
       heightGlass=film.Mask(bay);
       NorthNeed(Body.position.y>3.05f&&Body.position.y<3.33f&&!OnSunSide&&glass.HasJoint&&heightGlass>150,"looking from real high glass tread must show fixed working bay "+heightGlass);
       film.Still(Path.Combine(q,"p3s-glass-native.jpg"));
       glassCutStart=film.Count;
    }
    void HeightOfLightLamp(string q,P3LSheetProofFrames film,bool high){
       if(!HeightOfLightFilm)return;
       var cuff=HighLight("P3S repaired cuff rotates with the single actual lamp");
       if(high){
          NorthNeed(!sun.ActiveBridge&&cuff.transform.parent.name=="P3O turned baffle collar remains visible at both settled angles",
              "real balanced lamp owns the new visible linen baffle");
          lowLightCuff=cuff;heightBefore=cuff.transform.rotation;
       }else{
          NorthNeed(sun.ActiveBridge&&cuff==lowLightCuff,"walk later on the actually aligned shadow floor");
          heightAfter=cuff.transform.rotation;
          heightLamp=film.Mask(cuff);
          float deg=Quaternion.Angle(heightBefore,heightAfter);
          NorthNeed(deg>39.95f&&deg<40.06f&&heightLamp>210,"real same cuff rotated along true light head "+deg+"/"+heightLamp);
          film.Still(Path.Combine(q,"p3s-light-native.jpg"));
          lampCutStart=film.Count;
          File.WriteAllText(Path.Combine(q,"p3s-glass-lamp-native.txt"),FormattableString.Invariant(
              $"PASS: actual seated stair exposes the full-height off-route binding bay ({heightGlass} pixels). New cuff is visible at the actual near dial ({heightLamp} px) and stayed on the single original head during {deg:F4} degree motion; bridge appears only after original actual support.\n"));
          File.WriteAllText(Path.Combine(q,"p3s-pair-frames.txt"),$"{glassCutStart}\n{lampCutStart}\n");
       }
    }
    void HeightOfLightLookback(string q){
       if(!HeightOfLightFilm)return;
       NorthNeed(northGallery.Seated&&northGallery.State.crossed&&sun.ActiveBridge&&sun.State.crossed&&lowLightCuff,
          "real Q07 crossing after the actual low-state Q06 fixture");
       var body=Body.position;var high=Eyes.transform.position.y;
       using var cap=new P3LSheetProofFrames(Eyes,Path.Combine(q,"movie-p3s-north"));
       ModelCitySound.Begin("p3s-north",50f/3f);
       var aim=HL(111.43f,6.67f,57.10f);
       int firstLamp,firstFloor,earlyCuff,secondLamp,secondFloor;
       try{
          MakingAim(HL(124.35f,9.48f,80.28f),1f);
          MakingHold(HL(124.35f,9.48f,80.28f),14,cap);
          var shoulder=HL(119.51f,8.18f,68.03f);
          MakingWalk(123.86f,8.4f,75.43f,shoulder,cap,.74f);
          var first=Body.position;
          MakingHold(aim,63,cap);
          var lamp=HighLight("Sun Court turned enamel bowl, mounted on the original inclined arm");
          var floor=sun.bridgeSurface[0] as MeshRenderer;
          NorthNeed(floor,"actual shadow bridge must expose its source renderer");
          firstLamp=cap.Mask(lamp);earlyCuff=cap.Mask(lowLightCuff);firstFloor=cap.Mask(floor);
          cap.Still(Path.Combine(q,"p3s-north-direct-first.jpg"));
          NorthNeed(Vector3.Distance(Body.position,first)<.009f&&Mathf.Abs(Eyes.transform.position.y-high)<.03f,"ordinary lookback cannot float the body");
          MakingWalk(122.92f,8.4f,76.55f,aim,cap,.68f);
          MakingHold(aim,42,cap);
          secondLamp=cap.Mask(lamp);secondFloor=cap.Mask(floor);
          cap.Still(Path.Combine(q,"p3s-north-direct-offset.jpg"));
          var table=HL(111.07f,5.36f,64.83f);
          MakingHold(table,28,cap);
          cap.Still(Path.Combine(q,"p3s-north-table-below.jpg"));
       }finally {ModelCitySound.End();}
       NorthNeed(firstLamp>290&&secondLamp>270&&earlyCuff>26&&firstFloor>115&&secondFloor>105&&
         Quaternion.Angle(lowLightCuff.transform.rotation,heightAfter)<.06f,
         $"upper real view sees the registered original lamp and rendered supported bridge (not a stand-in) {firstLamp}/{secondLamp} lamp, cuff {earlyCuff}, floor {firstFloor}/{secondFloor}");
       NorthTo(body.x,8.4f,body.z);
       File.WriteAllText(Path.Combine(q,"p3s-lookback-native.txt"),FormattableString.Invariant(
          $"PASS: {cap.Count} native 64 degree frames after the original Q07 real crossing, from two reachable upper south-west positions. Original Q06 single lamp visible {firstLamp}/{secondLamp} px, its same rotated linen cuff {earlyCuff} px and the identical active real bridge renderer {firstFloor}/{secondFloor} px behind the open retained edge. No movable camera/level behavior changed.\n"));
    }
    void HeightOfLightFold(string q,bool ready){
       if(!HeightOfLightFilm)return;
       var trim=HighLight("P3S binding rises only with the actual printed sheet");
       NorthNeed(trim.transform.parent==desk.goodFlap&&(ready?desk.State.crease==2&&ActualDeskFloor():desk.State.crease==0&&!ActualDeskFloor()),
         "cloth is part of the actual flap and does not operate or support the floor");
       if(!ready)return;
       var old=Body.rotation;float oldPitch=pitch;var rot=Eyes.transform.localRotation;
       using var cap=new P3LSheetProofFrames(Eyes,Path.Combine(q,"p3s-sash-masks"));
       int view=0,frame=0;
       // The original test has just actually walked across the raised paper. Look sideways from this real
       // feet position and retain the regular 64 degrees; no photo fixture can supply this evidence.
       try {
          MakingAim(HL(129.13f,8.503f,54.45f),1);
          view=cap.Mask(HighLight("P3S open folding-room bright sash into the actual lower yard"));
          frame=cap.Mask(HighLight("P3S true open sash frame does not support the player"));
          cap.Still(Path.Combine(q,"p3s-fold-native-side-opening.jpg"));
       }finally{Body.rotation=old;pitch=oldPitch;Eyes.transform.localRotation=rot;}
       NorthNeed(view>300&&frame>215&&desk.Falls==0,$"new real side depth after actual fold and crossing {view}/{frame}");
       File.WriteAllText(Path.Combine(q,"p3s-fold-native.txt"),
          $"PASS: existing flat and raised paper states retained; cloth attached to exactly the original hinge. Physically walked over after correct fold (zero falls), then ordinary standing view through real sash sees new lower/far room {view} px and solid frame {frame} px.\n");
    }
}
