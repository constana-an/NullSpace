using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ModelCityQ056
{
    bool P4JNorthFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4j-film")>=0;
    void P4JNorthPair(string qa,P3LSheetProofFrames film,MeshRenderer[] masons,string stage)
    {
        if(!P4JNorthFilm)return;
        var refs=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityNorthClearSection>(true)).Single();
        var glass=masons.Single(r=>r.name=="Actual protective glass exactly over the original wall");
        var guard=masons.Single(r=>r.name=="True low railing around the floor"&&r.bounds.center.x<122.5f&&r.bounds.center.z>75);
        var cb=guard.GetComponent<BoxCollider>();
        var transom=masons.Single(r=>r.name=="West window physical transom shows parallax");
        var lamp=masons.Single(r=>r.name=="Sun Court turned enamel bowl, mounted on the original inclined arm");
        var print=masons.Single(r=>r.name=="P4D real working print set on the same far lower table");
        var top=masons.Single(r=>r.name=="Solid table top");
        var beam=northGallery.bridge.GetComponent<MeshRenderer>();
        var shell=masons.Single(r=>r.name=="P3W second stone opening frames actual light beyond the lamp");
        var floor=(MeshRenderer)sun.bridgeSurface.Single();
        Vector3 e=Eyes.transform.position,f=Body.position;
        Quaternion q=Eyes.transform.rotation;
        void Read(string k,bool current){
            var fixedRoof=new[]{transom};
            var arts=current?new[]{refs.roof}:new[]{refs.oldAsh,refs.oldGrid,refs.oldCap,refs.oldApproach};
            var rail=current?refs.rail:refs.oldRail;
            int pixels=film.Mask(rail),view=film.Mask(print),light=film.Mask(lamp),bridge=film.Mask(beam),shadow=film.Mask(floor),
               depth=film.Mask(shell),tables=film.Mask(top),ribbon=film.MaskTogether(arts),trans=film.MaskTogether(fixedRoof);
            File.AppendAllText(Path.Combine(qa,"p4j-native-masks.txt"),FormattableString.Invariant(
                $"{stage}|{k}|{f:F5}|{e:F5}|{Body.eulerAngles.y:F3}|{pitch:F3}|{pixels}|{ribbon}|{trans}|{view}|{light}|{bridge}|{shadow}|{depth}|{tables}\n"));
            film.Still(Path.Combine(qa,$"p4j-{stage}-{k}.jpg"));
        }
        try{
            refs.ForReview(false);Read("before",false);
        }finally{refs.ForReview(true);}
        Read("after",true);
        NorthNeed(Vector3.Distance(e,Eyes.transform.position)<.0001f&&Vector3.Distance(f,Body.position)<.0001f&&
             Quaternion.Angle(q,Eyes.transform.rotation)<.003f&&film.Fov==64&&cb&&cb.enabled&&!guard.enabled&&glass.enabled&&
             transom.GetComponent<Collider>().enabled&&beam.enabled&&sun.bridgeCollision.Single().enabled,
             "exact prior native camera, real protected rail/glass, real transom and both earned physical bridges");
        if(stage=="06"){
             // The invisible collider is not a hidden wall: there is an unbroken, visible
             // shaped handhold and unchanged real pane along its exact length.
             float z=(cb.bounds.min.z+cb.bounds.max.z)*.5f;
             bool hit=Physics.Raycast(V3(cb.bounds.max.x+.45f,8.92f,z),Vector3.left,out var ray,1.0f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&ray.collider==cb;
             NorthNeed(hit&&refs.rail.bounds.size.z>=cb.bounds.size.z-.005f&&
                   refs.rail.bounds.max.y>=cb.bounds.max.y&&glass.bounds.size.z>6.80f,
                   "repeat actual no-step side probe along guard at standing body height");
        }
    }
    void P4JGuardWalkingProof(string qa)
    {
        if(!P4JNorthFilm)return;
        var initial=Body.position;int falls=northGallery.Falls;
        float left=initial.x;
        for(int i=0;i<64;i++){Step(Vector3.left*.93f,1f/48f);left=Mathf.Min(left,Body.position.x);}
        var at=Body.position;
        for(int i=0;i<17;i++)Step(Vector3.right*.61f,1f/48f);
        var away=Body.position;
        NorthNeed(initial.x-left>.23f&&left>=122.425f&&left<=122.83f&&
             Mathf.Abs(at.y-initial.y)<.026f&&away.x-at.x>.23f&&Mathf.Abs(away.y-initial.y)<.026f&&northGallery.Falls==falls,
             "real player motor stays on the old deck against the full visible guard, then reverses safely");
        File.WriteAllText(Path.Combine(qa,"p4j-native-guard.txt"),FormattableString.Invariant(
            $"PASS: actual held movement toward the old glazed barrier for 64 physics steps. Original landing body {initial:F4}, closest x={left:F4}, blocked at {at:F4}, freely moved away to {away:F4}; no falls and no route change.\n"));
    }

    static Vector3 V3(float x,float y,float z)=>new Vector3(x,y,z);
}
