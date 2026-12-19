using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ModelCityQ056 {
  bool P3YFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3y-film")>=0;
  bool P3YOld=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3y-old-view")>=0;
  void P3YSamePaperWindow(string qa){
    if(!P3YFilm)return;
    DeskNeed(Anchor==8&&!desk.Moving&&desk.State.crease==0&&!ActualDeskFloor(),"new recording begins level on the true apron with no support in the gap");
    var points=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
    var card=points.Single(x=>x.name=="Correct large paper carries the same red crease at both angles");
    var red=points.Single(x=>x.name=="Red printed datum visible from the underside where the player walks");
    var fixedDryer=points.SingleOrDefault(x=>x.name=="P3Y drying sheet behind the genuine moving hole");
    var movingTicks=points.SingleOrDefault(x=>x.name=="P3Y four pencil-cut ticks travel on the original wall");
    DeskNeed(P3YOld?!fixedDryer&&!movingTicks:fixedDryer&&movingTicks&&movingTicks.transform.parent==desk.goodFlap,"correct geometry for same-camera comparison");
    DeskNeed(card.transform.parent==desk.goodFlap&&red.transform.parent==desk.goodFlap,"same physical red drawing rides the existing crease");
    var prior=Encode();var p0=desk.goodFlap.rotation;int falls=desk.Falls;
    using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3y-fold"));
    var aperture=HL(130.44f,7.53f,62.565f);
    var start=HL(129.98f,6.45f,61.56f);
    var beyond=HL(134.63f,7.51f,63.73f);
    var target=HL(130.42f,6.43f,55.96f);
    var metrics=new System.Collections.Generic.List<string>();
    int flat=0,wrong=0,erect=0,peek=0,offset=0,covered=0;
    int beginFilm=0,solvedFrame=0,turnFrame=0,exitFrame=0;
    void Snap(string name)=>f.Still(Path.Combine(qa,"p3y-"+name+".jpg"));
    int Filled(){
       var go=new GameObject("QA only removable paper insert for the visual occlusion test");
       go.transform.SetParent(desk.goodFlap,false);go.layer=card.gameObject.layer;
       var m=new Mesh{name="diagnostic covering only the real window"};
       m.vertices=new[]{HL(-.624f,-.026f,-.775f),HL(1.000f,-.026f,-.775f),HL(1.000f,-.026f,-1.593f),HL(-.624f,-.026f,-1.593f)};
       m.triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0};m.RecalculateNormals();m.RecalculateBounds();
       go.AddComponent<MeshFilter>().sharedMesh=m;
       go.AddComponent<MeshRenderer>().sharedMaterial=card.sharedMaterials[0];
       try{return f.Mask(fixedDryer);}finally{go.SetActive(false);Destroy(go);Destroy(m);}
    }
    void CheckWindowRay(){
       var localEye=desk.goodFlap.InverseTransformPoint(Eyes.transform.position);
       var localTarget=desk.goodFlap.InverseTransformPoint(target);
       float t=(-.031f-localEye.y)/(localTarget.y-localEye.y);
       var point=Vector3.LerpUnclamped(localEye,localTarget,t);
       DeskNeed(t>.025f&&t<.44f&&point.x>-.60f&&point.x<.97f&&point.z>-1.575f&&point.z<-.787f,
           FormattableString.Invariant($"seeing outside requires ray through the original moving card at {point:F5}; t={t:F4}"));
       metrics.Add(FormattableString.Invariant($"real eye {Eyes.transform.position:F5}, local paper-aperture point {point:F5}"));
    }
    ModelCitySound.Begin("p3y-fold",50f/3f);
    try{
       MakingAim(start,1);
       MakingWalk(126.81f,6.35f,63.65f,start,f,.65f);
       MakingHold(start,30,f);flat=f.Mask(card);Snap("01-flat-at-the-original-plotter");P4SFoldRead(qa,f,"actual-flat");
       DeskNeed(Operate(true)&&desk.Moving&&!ActualDeskFloor(),"same original F fork without walking support");
       MakingHold(start,45,f);wrong=f.Mask(card);Snap("02-wrong-crease-still-blocked");P4SFoldRead(qa,f,"wrong-still-no-floor");
       DeskNeed(desk.State.crease==1&&!ActualDeskFloor()&&desk.catchGate.gameObject.activeSelf,"wrong fold keeps real bar and gap");
       DeskNeed(Operate(false),"flatten the wrong sheet");
       MakingHold(start,45,f);
       DeskNeed(desk.State.crease==0&&!ActualDeskFloor()&&Operate(false),"same E registration and unchanged moving floor lock");
       beginFilm=f.Count;
       MakingHold(HL(130.33f,7.21f,62.37f),54,f);
       DeskNeed(ActualDeskFloor()&&!desk.catchGate.gameObject.activeSelf&&desk.State.crease==2&&Mathf.Abs(Quaternion.Angle(p0,desk.goodFlap.rotation)-90)<.055f,
           "original pivot rotates 90 degrees, original floor and bar only settle after correct fold");
       erect=f.Mask(card);Snap("03-same-sheet-is-now-the-wall");P4SFoldRead(qa,f,"old-solved-wall");solvedFrame=f.Count;
       MakingWalk(127.08f,6.35f,63.74f,beyond,f,.94f);
       MakingWalk(129.45f,6.35f,63.74f,aperture,f,.88f);
       MakingWalk(130.28f,6.35f,63.74f,target,f,.66f);
       MakingHold(target,33,f);Snap("04-true-side-window-from-the-crossing");P4SFoldRead(qa,f,"ordinary-crossing-cut-window");
       P3XSurvey(points,qa,"paper-04");
       turnFrame=f.Count;
       DeskNeed(Physics.Raycast(Body.position+Vector3.up*.24f,Vector3.down,out var feet,.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&feet.collider==desk.floor,
           "lookout feet touch actual paper floor, not the new thin art");
       if(!P3YOld){CheckWindowRay();peek=f.Mask(fixedDryer);covered=Filled();}
       MakingWalk(131.35f,6.35f,64.15f,target,f,.75f);
       MakingHold(target,32,f);Snap("05-same-window-from-the-offset-side");P4SFoldRead(qa,f,"offset-crossing-cut-window");
       P3XSurvey(points,qa,"paper-05");
       if(!P3YOld){CheckWindowRay();offset=f.Mask(fixedDryer);}
       MakingWalk(134.13f,6.35f,63.74f,beyond,f,.91f);
       MakingHold(HL(129.99f,7.09f,63.12f),47,f);Snap("06-ordinary-look-back-from-far-paper");
       exitFrame=f.Count;
       DeskNeed(desk.State.passed&&Anchor==9&&!desk.endingGate.gameObject.activeSelf&&desk.Falls==falls,"ordinary traversal still opens existing cargo hatch with no falls");
    }finally{ModelCitySound.End();}
    File.WriteAllText(Path.Combine(qa,"p3y-film-measurements.txt"),
        $"64 degree: flat {flat}; wrong {wrong}; same actual erected card {erect}; real distant drying sheet {peek}/{offset}; covered hole {covered}; {f.Count} frames.\n"+string.Join("\n",metrics)+"\n");
    if(!P3YOld)DeskNeed(flat>2600&&wrong>2000&&erect>3000&&peek>650&&offset>450&&covered<peek*.30f&&f.Fov==64,
        $"the physical cut and two existing eye lines must show the new deeper real room, flat/wrong/erect={flat}/{wrong}/{erect}; varied aperture {peek}/{offset} masked to {covered}");
    File.WriteAllText(Path.Combine(qa,"p3y-cut-points.txt"),$"{beginFilm}\n{solvedFrame}\n{turnFrame}\n{exitFrame}\n");
    File.WriteAllText(Path.Combine(qa,"p3y-native.txt"),
       $"PASS: {f.Count} ordinary native camera frames. Same on-route paper generated the wall after 90-degree fold; actual supported floor, physical safety bar, original far hatch; {peek}/{offset} visible pixels from the out-of-route physical paper, {covered} when deliberately covered by the QA-only insert. New art can never support feet.\n");
    DeskNeed(Load(prior)&&Anchor==8&&!desk.Moving&&desk.State.crease==0&&!ActualDeskFloor(),"restore normal unsolved checkpoint after optional movie");
    AtPlotter();
  }
}
