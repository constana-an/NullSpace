using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ModelCityQ056
{
    bool P4KFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4k-film")>=0;
    void P4KNorthPair(string dir,P3LSheetProofFrames film,MeshRenderer[] art,string stage)
    {
        if(!P4KFilm)return;
        var proof=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<ModelCityNorthTraceCut>(true)).Single();
        MeshRenderer R0(string n)=>art.Single(r=>r.name==n);
        var bowl=R0("Sun Court turned enamel bowl, mounted on the original inclined arm");
        var arm=R0("Longer physical arm pulls the lamp into the playable axis");
        var arch=R0("P3W second stone opening frames actual light beyond the lamp");
        var back=R0("P3W third depth in the sunlit paper court, not a wall card");
        var glass=R0("Protected cut across original barrier, almost invisible glazing");
        var print=R0("P4D real working print set on the same far lower table");
        var vase=northGallery.scaleBeam.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="Mini blue beam");
        var large=R0("L2 floor collider exactly follows the visible beam");
        var shadow=(MeshRenderer)sun.bridgeSurface.Single();
        var eye=Eyes.transform.position;var feet=Body.position;var facing=Eyes.transform.rotation;
        void Draw(string n,bool current){
            var hood=current?proof.shapedHead:proof.head;
            film.Still(Path.Combine(dir,$"p4k-{stage}-{n}.jpg"));
            int head=film.Mask(bowl), joint=film.Mask(arm), behind=film.Mask(back), collar=film.Mask(arch),
               sheet=film.Mask(print),mini=film.Mask(vase),bridge=film.Mask(large),floor=film.Mask(shadow),d=film.Mask(hood),shade=film.Mask(proof.shutter);
            File.AppendAllText(Path.Combine(dir,"p4k-native-masks.txt"),FormattableString.Invariant(
                $"{stage}|{n}|{feet:F5}|{eye:F5}|{Body.eulerAngles.y:F3}|{pitch:F3}|{head}|{joint}|{behind}|{collar}|{sheet}|{mini}|{bridge}|{floor}|{d}|{shade}\n"));
        }
        try{
            proof.ForReview(false);Draw("before",false);
        }finally{proof.ForReview(true);}
        Draw("after",true);
        NorthNeed(Vector3.Distance(eye,Eyes.transform.position)<.0001f&&Vector3.Distance(feet,Body.position)<.0001f&&
            Quaternion.Angle(facing,Eyes.transform.rotation)<.003f&&film.Fov==64&&glass.enabled&&sun.bridgeCollision[0].enabled&&PhysicalNorthBridge(),
            "retain actual camera, lower real glaze, lamp puzzle and both functional bridges");
    }
}
