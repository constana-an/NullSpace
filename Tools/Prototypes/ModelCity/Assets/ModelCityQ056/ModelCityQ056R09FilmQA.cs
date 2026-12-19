using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    RenderTexture r09RT;
    Texture2D r09Image;
    int r09Frames;
    bool R09FilmOn=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p2-r09-movie")>=0;
    void R09Frame(string qa,Vector3 gaze)
    {
        if(!r09RT){
           Directory.CreateDirectory(Path.Combine(qa,"movie-r09"));
           r09RT=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};r09RT.Create();
           r09Image=new Texture2D(768,432,TextureFormat.RGB24,false);
        }
        var d=gaze-Eyes.transform.position;
        float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
        pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
        Body.rotation=Quaternion.Euler(0,yaw,0);Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
        Eyes.targetTexture=r09RT;Eyes.Render();RenderTexture.active=r09RT;
        r09Image.ReadPixels(new Rect(0,0,768,432),0,0,false);r09Image.Apply();
        File.WriteAllBytes(Path.Combine(qa,"movie-r09",$"{r09Frames++:D04}.jpg"),r09Image.EncodeToJPG(94));ModelCitySound.Frame();
        Eyes.targetTexture=null;RenderTexture.active=null;
    }
    bool RecordR09AtFeed(string qa,Transform item)
    {
        if(!R09FilmOn)return false;
        // The 43 simulation ticks and real transfer are the same as in the unrecorded case.
        var focus=item.position+Vector3.up*.084f;int start=r09Frames;
        for(int i=0;i<18;i++)R09Frame(qa,focus);
        for(int i=0;i<43;i++){
           Step(Vector3.zero,.02f);if(i%2==0)R09Frame(qa,Vector3.Lerp(focus,item.position,.63f));
        }
        CargoNeed(item==cargo.shell&&Mathf.Abs(item.localScale.x-ModelCityCargo.RailSize)<.000025f,"video actually saw the real unique cargo at 12 mm");
        for(int i=0;i<12;i++)R09Frame(qa,item.position);
        SameDeskFinishCarry(qa,start,r09Frames);
        return true;
    }
    void RecordR09Mount(string qa,Transform item)
    {
        if(!R09FilmOn)return;
        CargoNeed(item==cargo.shell&&cargo.State.shelf==2&&!cargo.frontShutter.gameObject.activeSelf,"show only the true mounted shell and corresponding open image");
        var start=item.position+Vector3.up*.091f;
        for(int i=0;i<16;i++)R09Frame(qa,start);
        for(int i=1;i<=41;i++)R09Frame(qa,Vector3.Lerp(start,new Vector3(148.327f,7.71f,63.78f),Mathf.SmoothStep(0,1,i/41f)));
        for(int i=0;i<14;i++)R09Frame(qa,new Vector3(148.327f,7.71f,63.78f));
    }
    void RecordR09Interior(string qa,Transform item)
    {
        if(!R09FilmOn)return;
        CargoNeed(cargo.InRoom&&cargo.State.entered&&item==cargo.shell&&Anchor==12,"the real same-ID doorway was physically used by the native test");
        var sill = new Vector3(156.67f,7.46f,63.83f);
        var ahead=new Vector3(160.03f,7.74f,59.56f);
        var snapshots = Path.Combine(qa,"r09-walkstills");Directory.CreateDirectory(snapshots);
        void Save(string n){File.WriteAllBytes(Path.Combine(snapshots,n+".jpg"),r09Image.EncodeToJPG(94));}
        void Walk(Vector3 dir, Vector3 goal, Vector3 focus, float turn=0f) {
          Vector3 start=Body.position;
          int count=0;
          while (Vector3.Distance(Body.position,goal)>.14f && count++<200) {
            var prev=Body.position;
            Step(dir.normalized,1f/24f);
            var blend=Mathf.Clamp01(Vector3.Distance(start,Body.position)/Mathf.Max(.5f,Vector3.Distance(start,goal)));
            R09Frame(qa, Vector3.Lerp(focus,sill,turn*Mathf.SmoothStep(0,1,blend)));
            CargoNeed(Vector3.Distance(prev,Body.position)<.18f&&Mathf.Abs(Body.position.y-6.35f)<.1f&&cargo.Falls==0,"real walk at standard eye height");
          }
          CargoNeed(count<200,"visual review reached true offset anchor");
        }
        for(int i=0;i<12;i++)R09Frame(qa,ahead);Save("01_entry");
        Walk(Vector3.right,new Vector3(154.68f,6.35f,59.55f),ahead);
        Save("02_ordinary_forward");
        CargoNeed((Eyes.cullingMask & (1<<26))!=0,"R09 workshop drawable only in the occupied room");
        // Optional QA gaze never runs in normal player mode; movement uses original feet.
        Walk(new Vector3(1,0,.20f),new Vector3(156.64f,6.35f,59.93f),ahead,.50f);
        Save("03_offset");
        for(int i=1;i<=41;i++)R09Frame(qa,Vector3.Lerp(ahead,sill,.5f+.5f*Mathf.SmoothStep(0,1,i/41f)));
        Save("04_at_the_cut");
        for(int i=1;i<=16;i++)R09Frame(qa,sill);
        var eye=Eyes.transform.position;
        for(int i=1;i<=42;i++){
           float t=Mathf.SmoothStep(0,1,i/42f),yaw=Mathf.Lerp(Mathf.Atan2(sill.x-eye.x,sill.z-eye.z)*Mathf.Rad2Deg,-91f,t)*Mathf.Deg2Rad;
           var g=eye+new Vector3(Mathf.Sin(yaw),-.075f,Mathf.Cos(yaw))*2.85f;R09Frame(qa,g);
        }
        var rear=new Vector3(152.10f,7.61f,59.58f);
        for(int i=0;i<24;i++)R09Frame(qa,rear);Save("05_same_door_lookback");
        var p=Eyes.WorldToViewportPoint(rear);
        CargoNeed(p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1,"actual returning cut visible in standard view");
        MakingTagRoom(qa);
        File.WriteAllText(Path.Combine(qa,"r09-native-movie.txt"),FormattableString.Invariant($"PASS: {r09Frames} real Mac frames at 24 fps with {Eyes.fieldOfView:F0} degrees; one R09 source shell at 0.60 m physically animated to 0.012 m on the original track; same ID mounted and passage activated normally before taking real steps and looking back inside. Same native player session, with cuts between the three observed stations, no forced view in a normal run. Returning profile projected at {p:F3}.\n"));
        r09RT.Release();Destroy(r09RT);Destroy(r09Image);r09RT=null;r09Image=null;
    }
}
