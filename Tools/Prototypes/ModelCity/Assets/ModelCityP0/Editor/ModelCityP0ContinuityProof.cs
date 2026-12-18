using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0ContinuityProof
{
   static void Need(bool ok,string what){if(!ok)throw new Exception("P0R continuity: "+what);}
   public static void Review(ModelCityP0 p,string work)
   {
      var dir=Path.Combine(work,"qa","continuity");
      bool video=Environment.GetCommandLineArgs().Contains("-continuity-video");
      bool canyonVideo=Environment.GetCommandLineArgs().Contains("-canyon-video-only");
      Directory.CreateDirectory(dir);if(video)Directory.CreateDirectory(Path.Combine(dir,"replay"));
      var notes=new List<string>{"shot,stage,zone,frames,x,y,z,yaw,pitch,fov,lamp_pixels"};
      var cam=p.playerCamera;const float dt=.02f;
      var hi=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);
      var lo=new RenderTexture(832,494,24,RenderTextureFormat.ARGB32);
      var sel=new RenderTexture(640,380,24,RenderTextureFormat.ARGB32);
      var pic=new Texture2D(1280,760,TextureFormat.RGB24,false);
      var mov=new Texture2D(832,494,TextureFormat.RGB24,false);
      var mask=new Texture2D(640,380,TextureFormat.RGB24,false);
      var mat=new Material(Shader.Find("Unlit/Color"));mat.color=new Color(1,0,1,1);
      var roofs=p.city.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Q03_LiftedRoofPanel")).ToArray();
      var tiny=p.city.GetComponentsInChildren<Transform>(true).Single(t=>t.name.Contains("Q03_SelfModel_TrackedRoof"));
      var lights=p.city.GetComponentsInChildren<Renderer>(true).Where(t=>t.name.StartsWith("The same lamp now fills the sky",StringComparison.Ordinal)).ToArray();
      var desk=p.studio.GetComponentsInChildren<Renderer>(true).Where(t=>t.name.StartsWith("Same spun brass lamp at workshop scale",StringComparison.Ordinal)).ToArray();
      var largeMeasure=new List<int>();
      var lampScan=new List<string>();
      var timings=new List<string>();
      var worldFrames=new List<string>{"frame,zone,stage,x,y,z,eyeY,yaw,pitch"};
      int tick=0,frame=0;
      bool roofVideo=Environment.GetCommandLineArgs().Contains("-roof-video-only");
      bool thresholdVideo=Environment.GetCommandLineArgs().Contains("-threshold-video-only");
      bool closeVideo=Environment.GetCommandLineArgs().Contains("-close-video");
      Vector3 At(int zone,float x,float y,float z)=>ModelCityP0.At(zone,x,z,y);
      void Render(RenderTexture rt,Texture2D tex,string file) {
         var a=RenderTexture.active;var prev=cam.targetTexture;
         try {
            cam.targetTexture=rt;
            cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            if(file!=null)File.WriteAllBytes(file,file.EndsWith(".jpg")?tex.EncodeToJPG(93):tex.EncodeToPNG());
         }finally{cam.targetTexture=prev;RenderTexture.active=a;}
      }
      int Count(Renderer[] selected) {
         Need(selected.Length==3,"missing matching geometry");
         var before=selected.Select(t=>t.sharedMaterials).ToArray();
         try {
            for(int i=0;i<selected.Length;i++)selected[i].sharedMaterials=before[i].Select(_=>mat).ToArray();
            Render(sel,mask,null);
            return mask.GetPixels32().Count(v=>v.r>247&&v.g<9&&v.b>247);
         }finally{for(int i=0;i<selected.Length;i++)selected[i].sharedMaterials=before[i];}
      }
      void ScanLamp(string shot) {
        if(!Environment.GetCommandLineArgs().Contains("-continuity-lamp-scan"))return;
        var group=lights[0].transform.parent;var home=group.position;
        for(int xi=0;xi<5;xi++)for(int zi=0;zi<9;zi++) {
           float x=72+xi*12,z=-19+zi*9;
           group.position=home+new Vector3(x-100.50f,0,z-44f);
           int count=Count(lights);
           if(count>200)lampScan.Add($"{shot},{x},{z},{count}");
        }
        group.position=home;
      }
      void Snap(string name,Renderer[] capture=null,bool savePhoto=true) {
         int e=capture!=null?Count(capture):-1;
         if(capture==lights)largeMeasure.Add(e);
         var pos=cam.transform.position;var angles=cam.transform.eulerAngles;
         notes.Add(FormattableString.Invariant($"{name},{p.State.stage},{p.Zone},{frame},{pos.x:F4},{pos.y:F4},{pos.z:F4},{angles.y:F3},{angles.x:F3},{cam.fieldOfView},{e}"));
         if(savePhoto){
            Render(hi,pic,null);
            Render(hi,pic,Path.Combine(dir,name+".png"));
         }
         if(p.State.stage<12)Need(cam.fieldOfView==64f,"production FOV changed");
      }
      void Aim(float yaw,float pitch){
         var y=Mathf.MoveTowardsAngle(p.Body.eulerAngles.y,yaw,dt*70);
         var x=Mathf.MoveTowardsAngle(cam.transform.localEulerAngles.x,pitch,dt*65);
         p.Body.rotation=Quaternion.Euler(0,y,0);
         cam.transform.localRotation=Quaternion.Euler(x,0,0);
      }
      void Step(Vector3 delta,float yaw,float pitch) {
         Aim(yaw,pitch);
         p.SimMove(delta,dt);
         p.AdvanceRoofMotion(dt);p.AdvanceJointMotion(dt);p.AdvanceExteriorMotion(dt);p.finaleLook?.Advance(dt);Physics.SyncTransforms();
         var q=p.Body.position;var e=cam.transform.position;var a=cam.transform.eulerAngles;
         Need(p.State.stage>=0&&q.y>-.24f&&Mathf.Abs(e.y-q.y-1.65f)<.02f,"fell or did not use original eyes "+q.ToString("F3"));
         if(tick++%4==0) {
            if(video&&(!canyonVideo||frame>=640&&frame<=861)&&(!roofVideo||frame>=401&&frame<=572)&&(!thresholdVideo||frame<=124)&&(!closeVideo||frame<=117||frame>=407&&frame<=543))Render(lo,mov,Path.Combine(dir,"replay",$"{frame:D5}.jpg"));
            worldFrames.Add(FormattableString.Invariant($"{frame},{p.Zone},{p.State.stage},{q.x:F4},{q.y:F4},{q.z:F4},{e.y:F4},{a.y:F3},{a.x:F3}"));
            frame++;
         }
      }
      void Wait(float seconds,float yaw,float pitch=0){
         for(int i=0;i<Mathf.RoundToInt(seconds/dt);i++)Step(Vector3.zero,yaw,pitch);
      }
      void Walk(int zone,float x,float z,float y=0,float? direction=null,float tilt=0,float pace=1f) {
         Need(zone==p.Zone,"unapproved scale warp");
         var dst=At(zone,x,y,z);Vector3 d=dst-p.Body.position;d.y=0;
         float yaw=direction??Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
         int i;
         for(i=0;i<660;i++) {
             d=dst-p.Body.position;d.y=0;
             if(d.magnitude<=.055f)break;
             Step(d.normalized*Mathf.Min(pace,d.magnitude*9f),yaw,tilt);
         }
         for(int settling=0;settling<7;settling++)Step(Vector3.zero,yaw,tilt);
         Need(i<660&&Mathf.Abs(p.Body.position.y-y)<.13f,"no ground at "+dst.ToString("F3")+" actual "+p.Body.position.ToString("F3"));
      }
      void Use(string id,int stage) {
         Need(p.InteractById(id,true)&&p.State.stage==stage,"same world proximity for "+id);
         timings.Add($"{frame}\t{id}\t{p.State.stage}");
      }
      void Studio(float x,float z) {
         Walk(0,-3.36f,-1.93f);Walk(0,-2.83f,.74f);Walk(0,x,z,0,0,12);
      }
      void Return() {
         Walk(0,-1.03f,-.75f);Walk(0,1.39f,-1.57f);Walk(0,2.73f,-2.42f);Use("resume",p.State.stage);
      }
      try {
         p.Initialize(true);
         cam.transform.localRotation=Quaternion.identity;
         Render(lo,mov,null);
         // Inside the studio on real paving, glance across the lamp on the way to the portal.
         Walk(0,-4.24f,-4.94f,0,26,0);Wait(.70f,42,-1);Snap("01_Studio_Lamp",desk);
         Walk(0,-5.85f,-3.48f,0,0);Use("enter",1);
         cam.transform.localRotation=Quaternion.identity;
         Snap("02_Entry_Shadow",lights);
         Walk(1,13.15f,15.52f,0,58,0);Walk(1,16.02f,16.73f,0,61,0);
         Snap("03_Under_The_Cut",lights);
         Walk(1,18.31f,17.84f,0,62,0);Snap("04_Lamp_At_The_Opening",lights);ScanLamp("04");
         Walk(1,20.02f,19.48f,0,64,0);Snap("05_Lamp_Over_The_Street",lights);ScanLamp("05");
         Walk(1,22.42f,18.90f,0,66,0);Walk(1,24.10f,18.00f,0,73,0);
         Snap("06_Move_On",lights);ScanLamp("06");
         if(Environment.GetCommandLineArgs().Contains("-continuity-lamp-scan")){File.WriteAllLines(Path.Combine(work,"qa","lamp-scan.csv"),lampScan);return;}
         Walk(1,30.65f,18);Use("wood_seen",2);Walk(1,29.75f,19.17f);Use("wood_back",2);
         Studio(-1.94f,1.25f);Use("wood_install",3);Wait(.34f,0,10);Return();
         Walk(1,29.15f,18);Walk(1,37.72f,18);Walk(1,42.92f,19);Walk(1,43.08f,21.36f);Walk(1,43.42f,24.04f);
         Use("house_seen",4);Use("house_back",4);Studio(-1.13f,1.25f);Use("house_work",5);Wait(.52f,0,12);
         Use("house_work",6);Wait(.49f,0,12);Use("house_work",7);Wait(.61f,0,12);Return();
         Walk(1,43.64f,26.10f);Walk(1,51.04f,26.10f,2.7f,88,-4);Walk(1,50.79f,27.45f,2.7f,52,5);
         Wait(1.70f,314,-10);Snap("07_Closed_Roof_And_Stair");
         var roofY=roofs.First().position.y;var smallY=tiny.position.y;
         Vector3 beforeRoof=p.Body.position;Quaternion sameLook=cam.transform.rotation;
         Use("roof",8);Wait(.40f,314,-10);
         Need(roofs.First().position.y>roofY+.20f&&roofs.First().position.y<roofY+1.80f,"real intermediate roof animation");
         Snap("08_Moving_Roof_And_Stair");
         Wait(.70f,314,-10);Snap("09_Open_Roof_And_Stair");
         Need(Quaternion.Angle(sameLook,cam.transform.rotation)<.03f&&Vector3.Distance(p.Body.position,beforeRoof)<.03f&&Mathf.Abs(roofs.First().position.y-roofY-2.4f)<.001f&&Mathf.Abs(tiny.position.y-smallY-.048f)<.001f,
              "roof tracks must keep original 50x movement and fixed body");
         Walk(1,50.66f,29.40f,2.7f,0,-8);Walk(1,44.07f,29.40f,5.4f,270,-4);
         Walk(1,44.09f,33.22f,5.4f);Walk(1,55.63f,33.18f,5.4f,90,0);
         Snap("10_Top_Landing_Towards_Descent");
         Walk(1,56.08f,28.80f,5.4f);Walk(1,63.30f,28.80f,2.7f,90,6);Walk(1,62.87f,28.80f,2.7f);
         Walk(1,62.87f,31.10f,2.7f);Walk(1,70.82f,31.10f,0,90,8);
         Walk(1,72.65f,31,0,90,7);Snap("11_The_Empty_Saddles");Use("pencil_seen",9);
         Walk(1,71.42f,33.02f);Use("pencil_back",9);
         Studio(-.32f,1.47f);Wait(.75f,0,22);Snap("12_The_Pencil_On_The_Bench");
         Use("pencil_install",10);Wait(.85f,0,22);Snap("13_The_Pencil_Seated");
         Return();Walk(1,73.37f,31,0,90,9);
         Walk(1,77.20f,31,0,90,6);Snap("14_Crossing_The_Same_Pencil");
         Walk(1,82.98f,31,0,90,0);Walk(1,85.69f,31,0,90,0);Use("finish",11);
         Walk(1,88.22f,31,0,90,0);Snap("15_First_Small_Gate");
         Walk(1,92.98f,31,0,90,0);Snap("16_Then_The_Pencil");
         Wait(.66f,90,8);Wait(2.75f,270,2);Walk(1,88.22f,31,0,270,2);Snap("17_Look_Back_From_The_Street");
         Need(p.Events.Count==17,"exactly 17 canonical interactions");
         int recorded=frame;
         var save=p.TestSerialization();
         Need(p.TestLoad(save)&&p.State.stage==11,"registered finish save replays");
         if(Environment.GetCommandLineArgs().Contains("-continuity-look"))
            Need(largeMeasure[0]<80&&largeMeasure.Skip(2).Max()>=750,"natural large lamp reveal contrast: "+string.Join(",",largeMeasure));
         var qs=QualitySettings.GetQualityLevel();var sh=QualitySettings.shadows;var px=QualitySettings.pixelLightCount;
         try {
            // Actual runtime quality is left alone. Stress direct and diffuse shape with shadows disabled.
            QualitySettings.shadows=ShadowQuality.Disable;QualitySettings.pixelLightCount=1;
            Walk(1,88.22f,31,0,90,0);Walk(1,92.98f,31,0,90,0);Snap("18_Low_Quality_Street");
         }finally{QualitySettings.SetQualityLevel(qs,false);QualitySettings.shadows=sh;QualitySettings.pixelLightCount=px;}
         File.WriteAllLines(Path.Combine(dir,"same_eyes.csv"),notes);
         File.WriteAllLines(Path.Combine(dir,"main_route.tsv"),timings);
         File.WriteAllLines(Path.Combine(dir,"player_eyes.csv"),worldFrames.Take(recorded+1));
         File.WriteAllText(Path.Combine(dir,"pass.txt"),$"Full walk plus regular E interactions: 11 stages / 17 interactions / {recorded} frames at 12.5 fps ({recorded/12.5f:F2} s). Original eye/FOV; held roof camera during 2.4 m and 48 mm travel; after final save, late street tested with shadows off. Lamp counts: "+string.Join(",",largeMeasure)+". Render count measures screen visibility, not gaze.\n");
         Debug.Log("P0R_CONTINUITY PASS: full route, synchronized roof, original eye, full completion save, street retreat and low quality witness.");
      }finally {
         foreach(var d in new RenderTexture[]{hi,lo,sel}){d.Release();UnityEngine.Object.DestroyImmediate(d);}
         foreach(var d in new UnityEngine.Object[]{pic,mov,mask,mat})UnityEngine.Object.DestroyImmediate(d);
      }
   }
}
