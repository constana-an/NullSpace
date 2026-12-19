using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056 {
    bool SameDeskFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3t-film")>=0;
    static Vector3 SD(float x,float y,float z)=>new(x,y,z);
    MeshRenderer SameSource,SameInside,SameSheet;
    float sourceScale;
    int cargoSourcePixels,deskInsidePixels;
    int assemblyStart,assemblyEnd;
    static MeshRenderer In(Transform parent,string n)=>parent.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name==n);
    void SameDeskSourceVerified(string qa,Transform retained){
       if(!SameDeskFilm)return;
       SameSource=In(retained,"P3T same corner is attached to the one moving shell");
       SameInside=GameObject.Find("P3T the room size version of the actual carried corner").GetComponent<MeshRenderer>();
       sourceScale=SameSource.transform.lossyScale.x;
       CargoNeed(SameSource.transform.parent==retained&&SameSource.GetComponent<MeshFilter>().sharedMesh==SameInside.GetComponent<MeshFilter>().sharedMesh&&
          SameSource.sharedMaterial==SameInside.sharedMaterial&&Mathf.Abs(SameInside.transform.lossyScale.x/sourceScale-50f)<.0005f,
          "same full-size room mark rides source body at exactly 50 to one");
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"p3t-cargo-proof"));
       var a=Body.rotation;float p=pitch;
       RegisterLook(SameSource.bounds.center);
       cargoSourcePixels=f.Mask(SameSource);f.Still(Path.Combine(qa,"p3t-native-actual-carried-mark.jpg"));
       CargoNeed(cargoSourcePixels>=5,"folded corner must actually be readable on the front of the only R09 shell from the source reach: "+cargoSourcePixels);
       Body.rotation=a;pitch=p;Eyes.transform.localRotation=Quaternion.Euler(p,0,0);
    }
    void SameDeskBeginCarry(){
       if(SameDeskFilm&&R09FilmOn)ModelCitySound.Begin("p3t-carry",24f);
    }
    void SameDeskFinishCarry(string qa,int first,int last){
       if(!SameDeskFilm)return;
       ModelCitySound.End();
       var folder=Path.Combine(qa,"movie-p3t-carry");Directory.CreateDirectory(folder);
       for(int i=first;i<last;i++)
          File.Copy(Path.Combine(qa,"movie-r09",$"{i:D04}.jpg"),Path.Combine(folder,$"{i-first:D04}.jpg"),true);
    }
    void SameDeskCargoAt12mm(Transform retained){
       if(!SameDeskFilm)return;
       CargoNeed(SameSource&&SameSource.transform.parent==retained&&
         Mathf.Abs(SameSource.transform.lossyScale.x/sourceScale-.02f)<.000025f,
           "the exposed section has to shrink with the one original tray object, not substitute a proxy");
    }
    void SameDeskOccupied(string qa){
       if(!SameDeskFilm)return;
       CargoNeed(cargo.InRoom&&cargo.State.shelf==2&&cargo.State.entered&&
          Mathf.Abs(SameSource.transform.lossyScale.x-sourceScale)<.000025f,"actual room is entered at the same original state");
       CargoTo(156.64f,6.35f,59.92f);
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3t-r09"));
       ModelCitySound.Begin("p3t-r09",25f);
       int shape,wall;
       try{
          RegisterLook(SD(159.69f,7.64f,59.55f));
          for(int i=0;i<9;i++)f.Frame();
          var v=SD(158.27f,6.35f,59.88f);
          // Stop before the actual pass detector: return the downstream semantic test to its normal route.
          v.x=157.92f;
          RegisterWalk(f,v,99.4f,2.8f);
          var at=SameInside.bounds.center;
          var d=at-Eyes.transform.position;
          float h=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,look=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
          RegisterTurn(f,h,look,17);
          shape=f.Mask(SameInside);
          var pocket=GameObject.Find("P3T physical tool pockets in the old R09 wall").GetComponent<MeshRenderer>();
          var w=SD(157.80f,7.45f,58.02f)-Eyes.transform.position;
          float h2=Mathf.Atan2(w.x,w.z)*Mathf.Rad2Deg,p2=-Mathf.Atan2(w.y,new Vector2(w.x,w.z).magnitude)*Mathf.Rad2Deg;
          RegisterTurn(f,h2,p2,21);
          wall=f.Mask(pocket);
          f.Still(Path.Combine(qa,"p3t-native-same-room-pockets.jpg"));
       }finally{ModelCitySound.End();}
       CargoNeed(shape>160&&wall>1500&&cargo.Falls==0,
         $"the matching join and real new pockets must appear from reachable room feet; {cargoSourcePixels}/{shape}, {wall}");
       File.WriteAllText(Path.Combine(qa,"p3t-room-native.txt"),$"PASS: world-visible repair {shape} px and joined pockets {wall} px from actual R09 steps. Same mesh and materials exactly 50:1 on the only shell; follows .60 -> .012 -> .60 with actual shell and matching mounted state. Source view sample {cargoSourcePixels} px; no bounds or movement edits.\n");
    }
    void SameDeskAssemblyMissing(string qa,P3LSheetProofFrames f){
       if(!SameDeskFilm)return;
       var r=In(exhibit.assembly[1],"P3T the missing surface carries its own bridge registration");
       ExpoNeed(!r.gameObject.activeInHierarchy&&f.Mask(r)==0,"new marking can't exist until the old footway actually seats");
    }
    void SameDeskAssemblyFitted(string qa,P3LSheetProofFrames f,bool frame){
       if(!SameDeskFilm)return;
       foreach(var t in exhibit.assembly)ExpoNeed(t.gameObject.activeSelf,"the original pieces alone seat this view");
       if(!frame){
          assemblyStart=f.Count;
          var r=In(exhibit.assembly[1],"P3T the missing surface carries its own bridge registration");
          ExpoNeed(f.Mask(r)>80,"the actual installed bridge shows its double interrupted line at the upper arrival");
          f.Still(Path.Combine(qa,"p3t-native-installed-sill.jpg"));return;
       }
       assemblyEnd=f.Count;
       var profile=In(exhibit.assembly[2],"P3T the last installed opening has the same folded corner");
       ExpoNeed(SameInside&&profile.GetComponent<MeshFilter>().sharedMesh==SameInside.GetComponent<MeshFilter>().sharedMesh&&
          profile.sharedMaterial==SameInside.sharedMaterial,"actual frame now uses same motif on real shared mesh as carried R09");
       var h=Body.rotation;float p=pitch;
       RegisterLook(profile.bounds.center);
       int visible=f.Mask(profile);
       f.Still(Path.Combine(qa,"p3t-native-actual-last-frame.jpg"));
       Body.rotation=h;pitch=p;Eyes.transform.localRotation=Quaternion.Euler(p,0,0);
       ExpoNeed(visible>90&&exhibit.State.installed==7&&!exhibit.State.exited,"fitted original frame is visible before walking through, "+visible);
       File.WriteAllText(Path.Combine(qa,"p3t-assembly-native.txt"),
                $"PASS: missing bridge has no added render or physics; after the original components fitted, their registered edges and real final frame are seen. Actual frame has same return mitre asset as the room's living carried corner ({visible} visible px). Connection and walk continue afterward.\n");
       File.WriteAllText(Path.Combine(qa,"p3t-assembly-frames.txt"),$"{assemblyStart}\n{assemblyEnd}\n");
    }
    void SameDeskInside(string qa){
       if(!SameDeskFilm)return;
       SameSheet=In(beyond.exactStudio,"P3T return / P3R one foundation drawing across the actual three work stations");
       var a=Body.rotation;float p=pitch;
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"p3t-desk-masks"));
       RegisterLook(SameSheet.bounds.center);
       deskInsidePixels=f.Mask(SameSheet);
       f.Still(Path.Combine(qa,"p3t-native-returned-inside-desk.jpg"));
       EndNeed(deskInsidePixels>2600,"the full original sheet should be visible from the true original worktable "+deskInsidePixels);
       Body.rotation=a;pitch=p;Eyes.transform.localRotation=Quaternion.Euler(p,0,0);
    }
    void SameDeskOutside(string qa){
       if(!SameDeskFilm)return;
       var room=beyond;
       EndNeed(room.State.open&&room.State.finished&&SameSheet&&SameSheet.transform.IsChildOf(room.exactStudio),"original door open and completed without a view cut");
       var a=VEnd(-1.64f,-.24f,-8.71f);var b=VEnd(-2.32f,-.24f,-9.32f);
       EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(a);
       var feet=Body.position;
       var setup=VEnd(-1.10f,1.06f,2.35f);
       var desk=In(room.exactStudio,"SM_MC_L0_ToolSideShelf_Main");
       var red=In(room.exactStudio.parent,"Original red lintel remains the way back");
       var outer=In(room.exactStudio.parent,"One complete drawing folds over the actual worktable");
       using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3t-desk"));
       int direct,second,door,insideDesk;
       ModelCitySound.Begin("p3t-desk",25f);
       try {
          RegisterAim(177,11);
          for(int j=0;j<12;j++)f.Frame();
          var d=setup-Eyes.transform.position;
          var angle=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;var tilt=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
          RegisterTurn(f,angle,tilt,37);
          direct=f.Mask(SameSheet);insideDesk=f.Mask(desk);door=f.Mask(red);
          f.Still(Path.Combine(qa,"p3t-native-look-back-into-the-real-room.jpg"));
          EndNeed(Vector3.Distance(Body.position,feet)<.001f,"first real turn must be without moving any feet");
          RegisterWalk(f,b,5f,tilt);
          RegisterLook(setup);
          for(int j=0;j<20;j++)f.Frame();
          second=f.Mask(SameSheet);
          f.Still(Path.Combine(qa,"p3t-native-offset-same-paper.jpg"));
          RegisterWalk(f,VEnd(-3.62f,-.24f,-8.27f),17,3);
          RegisterWalk(f,ModelCityBeyond.OutFeet,35,-4);
          RegisterLook(VEnd(1.09f,1.52f,-.56f));
          var page=f.Mask(outer);
          f.Still(Path.Combine(qa,"p3t-native-same-room-in-the-bigger-drawing.jpg"));
          for(int j=0;j<15;j++)f.Frame();
          EndNeed(page>1300,"real owned parent draft remains in same scale shot");
       }finally {ModelCitySound.End();}
       EndNeed(direct>90&&second>85&&insideDesk>150&&door>180,
          $"return must reveal real original desk in addition to own red door and identifiable paper {direct}/{second}/{insideDesk}/{door}");
       File.WriteAllText(Path.Combine(qa,"p3t-return-native.txt"),$"PASS: same opening paper was {deskInsidePixels} visible px from the true returned bench. {f.Count} actual 64 degree frames from physically walked points through original red door; paper visible in outward ordinary look-back and offset {direct}/{second} px with actual desk {insideDesk}, door {door}. Farther real mat and giant parent drawing remain in scope. No changes to live camera, poses or route.\n");
    }
}
