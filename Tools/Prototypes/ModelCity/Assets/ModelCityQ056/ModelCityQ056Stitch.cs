using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    public bool AtCityGate => Ready&&!OnSunSide &&
        Math.Abs(Body.position.x-92.43f)<.72f && Math.Abs(Body.position.z-34.27f)<.72f &&
        Math.Abs(Body.position.y)<.20f;

    void BeginChapterStitch()
    {
        ModelCityChapterStitch.Arrived();
        switch(ModelCityChapterStitch.Phase)
        {
            case "fresh":
            case "north":
            case "desk":
            case "cargo":
            case "exhibit":
            case "beyond": NativeSmoke(true);return;
            case "p5a-north": Initialize(true);P5ANorthReplay();return;

            case "p3x-look": Initialize(true);P3WNorthCourt(Path.GetDirectoryName(ModelCityChapterStitch.Report));ModelCityChapterStitch.Finish(0,"PASS: isolated north foreground replay.");return;
            case "p3w-look": Initialize(true);P3WNorthCourt(Path.GetDirectoryName(ModelCityChapterStitch.Report));ModelCityChapterStitch.Finish(0,"PASS: isolated native north perspective replay.");return;
            case "beyond-reload": LoadBeyondNative();return;
            case "exhibit-prereload": LoadExhibitNative(false);return;
            case "exhibit-exit-reload": LoadExhibitNative(true);return;
            case "cargo-reload": LoadCargoNative(false);return;
            case "cargo-transit-reload": LoadCargoNative(true);return;
            case "desk-reload": LoadDeskNative();return;
            case "north-reload": LoadNorthNative();return;
            case "resume": RevisitCity();return;
            case "roundtrip":
                Initialize(true);
                bool kept=Anchor==0&&AtCityGate&&glass.HasJoint&&sun.ActiveBridge&&sun.State.crossed;
                ModelCityChapterStitch.Finish(kept?0:75, kept?
                    "PASS: re-entered the gallery from a separately launched city. Q05 layout and Q06 crossing are retained at the safe entrance; no duplicate gameplay input.":
                    "FAIL: the two solved rooms or entry anchor were lost on re-entry.");
                return;
            default: Initialize(false);return;
        }
    }

    void RevisitCity()
    {
        void Need(bool ok,string note){if(!ok)throw new InvalidOperationException(note);}
        void To(float x,float y,float z)
        {
            var target=new Vector3(x,y,z); int n;
            int a=glass.Recoveries,b=sun.Recoveries;
            for(n=0;n<700;n++)
            {
                var d=target-Body.position;d.y=0;if(d.magnitude<.05f)break;
                Step(d.normalized*Mathf.Min(1,d.magnitude*9f),.02f);
            }
            for(int k=0;k<8;k++)Step(Vector3.zero,.02f);
            Need(n<700&&Math.Abs(Body.position.y-y)<.15f&&a==glass.Recoveries&&b==sun.Recoveries,
                "walk "+target.ToString("F3")+" actual "+Body.position.ToString("F3"));
        }
        try {
            Initialize(true);
            Need(Anchor==3&&OnSunSide&&glass.HasJoint&&sun.ActiveBridge&&sun.State.crossed&&
                 !shadowLook.LowerIsVisible,"checkpoint after restart failed to restore loaded boards and bridge");
            Need(!ModelCityChapterStitch.Back(this),"return available on the wrong side");
            To(109,4.2f,60.43f);To(109,4.2f,52.01f);To(109,4.2f,49.12f);
            To(109,3.81f,45.25f);To(109,3.44f,42.66f);To(108.77f,3.26f,41.55f);
            To(108.27f,3.2f,34.55f);To(108.20f,3.2f,33.64f);To(102.14f,3.2f,33.64f);
            To(102.14f,3.2f,35.41f);To(95.14f,0,35.41f);To(94.73f,0,33.71f);To(92.43f,0,34.27f);
            Need(Traversals==1&&Anchor==0&&glass.HasJoint&&sun.State.crossed&&AtCityGate,
                "normal reverse route did not arrive at the safe gate");
            Need(ModelCityChapterStitch.Back(this),"return did not activate at the gate");
        } catch(Exception ex) {ModelCityChapterStitch.Finish(75,"FAIL: "+ex);}
    }
}
