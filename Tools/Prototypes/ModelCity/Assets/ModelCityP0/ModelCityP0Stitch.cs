using System;
using UnityEngine;

public sealed partial class ModelCityP0
{
    public bool AtStudyGate() => State.stage==11 && Zone==1 &&
        Math.Abs(Body.position.x-86.48f)<1.35f && Math.Abs(Body.position.z-31f)<.91f &&
        Math.Abs(Body.position.y)<.25f;

    public string StudyDoorCheckpoint() => JsonUtility.ToJson(new Progress{
        stage=State.stage, at="end", returnFrom=State.returnFrom
    });

    void BeginChapterStitch()
    {
        ModelCityChapterStitch.Arrived();
        if(ModelCityChapterStitch.NextIsPair){ModelCityChapterStitch.ReadSavedRoom();return;}
        BeginBlind(false); // Internal package has no observer and makes no recruitment/measurement claims.
        bool loaded=!string.IsNullOrEmpty(ModelCityChapterStitch.CityJson) && TestLoad(ModelCityChapterStitch.CityJson);
        switch(ModelCityChapterStitch.Phase)
        {
            case "p5a-opening": P5AOpeningReplay();return;

            case "resume":
                NeedStitch(loaded&&AtStudyGate()&&State.at=="end"&&pencil.Length>0&&pencil[0].activeInHierarchy,
                           "Return did not restore completed P0 and its original pencil.");
                ModelCityChapterStitch.Finish(0,"PASS: restarted on Q06 far bank; walked back through Q05; F-equivalent restored the finished red gate to the correct side, with P0 pencil still installed.");
                break;
            case "roundtrip":
                NeedStitch(loaded&&AtStudyGate()&&ModelCityChapterStitch.Forward(this),"Re-entry not available at restored gate.");
                break;
            case "invalid":
                NeedStitch(!loaded&&State.stage==0&&Zone==0&&!ModelCityChapterStitch.Forward(this),
                           "Invalid checkpoint bypassed P0.");
                ModelCityChapterStitch.Finish(0,"PASS: corrupted checkpoint cannot unlock late scenes; falls back to the workshop.");
                break;
        }
    }

    static void NeedStitch(bool test,string note)
    {
        if(test)return;
        ModelCityChapterStitch.Finish(79,"FAIL: "+note);
        throw new InvalidOperationException(note);
    }
}
