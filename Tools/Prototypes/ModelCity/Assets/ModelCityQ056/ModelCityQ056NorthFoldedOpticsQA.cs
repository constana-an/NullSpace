using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ModelCityQ056
{
    void P4LFoldedWindowAtEye(string dir,string tag)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4l-film")<0)return;
        var objects=SceneManager.GetActiveScene().GetRootGameObjects();
        var proof=objects.SelectMany(o=>o.GetComponentsInChildren<ModelCityNorthFoldedOptics>(true)).Single();
        var all=objects.SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
        var bowl=all.Single(r=>r.name=="Sun Court turned enamel bowl, mounted on the original inclined arm");
        var originals=all.Where(r=>r.name is "Sun Court turned enamel bowl, mounted on the original inclined arm" or
            "Opal disc recessed within the true shade thickness" or "Dark cap fixed to moving bowl" or
            "P3S repaired cuff rotates with the single actual lamp").ToArray();
        var oldtable=northGallery.scaleBeam.position;
        var old=proof.legacy;var mirror=proof.upper;
        var r0=mirror.GetComponent<MeshRenderer>();
        var e=Eyes.transform.position;var f=Body.position;var q=Eyes.transform.rotation;int count=mirror.RenderCount;
        bool fit=mirror.ReflectsIntoPane(e,bowl.bounds.center,out var point);
        bool prior=old.ReflectsIntoPane(e,oldtable,out var where);
        bool lowerInCut=old.transform.InverseTransformPoint(where).y<.185f;
        using var record=new P3LSheetProofFrames(Eyes,Path.Combine(dir,"p4l-stills"));
        try{proof.ForReview(false);record.Still(Path.Combine(dir,$"p4l-{tag}-before.jpg"));}
        finally{proof.ForReview(true);}
        var changed=record.SurfaceAppearanceDifference(r0,originals);
        var legacyProof=record.SurfaceAppearanceDifference(old.GetComponent<MeshRenderer>(),
                           northGallery.scaleBeam.GetComponentsInChildren<MeshRenderer>(true));
        record.Still(Path.Combine(dir,$"p4l-{tag}-after.jpg"));
        File.AppendAllText(Path.Combine(dir,"p4l-reflection.txt"),FormattableString.Invariant(
            $"{tag}|{f:F4}|{e:F4}|{Body.eulerAngles.y:F2}|{pitch:F2}|upper aperture {fit}|original lower ray {prior}/{lowerInCut}|actual reflected lamp {changed.definite}/{changed.pane}|old actual table beam {legacyProof.definite}/{legacyProof.pane}|upper renders {mirror.RenderCount-count}|law intersection {point:F4}\n"));
        NorthNeed(Vector3.Distance(e,Eyes.transform.position)<.0001f&&Vector3.Distance(f,Body.position)<.0001f&&
            Quaternion.Angle(q,Eyes.transform.rotation)<.002f&&record.Fov==64&&prior&&lowerInCut&&old.Source==Eyes&&mirror.Source==Eyes,
            "ordinary first-person position and legacy table sightline must be untouched");
    }
}
