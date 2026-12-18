using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

public static partial class ModelCityHeroArt
{
    public static void ContinuityPass(Transform studio,Transform city)
    {
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        var fingerprint=PhysicsMark(new[]{studio,city});
        var timber=M("MC_P0R_SectionTimber","ad8861","6f5337",1,.48f,0,.22f,.60f);
        var charcoal=M("MC_P0R_CutCore","37404a","282e36",2,.45f,0,.17f,.78f);
        var shell=M("MC_P0R_LampEnamel","49616c","273b46",5,.36f,.29f,.46f,.68f);
        var collar=M("MC_P0R_SingleWornCopper","a97d50","684529",5,.43f,.30f,.43f,.66f);
        var pale=M("MC_P0R_FibredCard","cfbda2","a68f73",2,.52f,0,.23f,.60f);
        var dark=M("MC_P0R_PepperPly","6b6052","4d4137",1,.49f,0,.18f,.74f);
        var lane=M("MC_P0R_LandingStone","6c7c80","4a5a60",2,.43f,0,.20f,.46f);
        var note=M("MC_P0R_SaddlesBlue","3a6979","284652",4,.31f,0,.21f,.59f);
        Transform Find(Transform r,string name)=>r.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
        // Same lamp, same 50x dimensions. The near open sky now holds the shade, rather than the back of the blue row.
        var large=Find(city,"Witness / exact optical 50x drafting lamp");
        var small=Find(studio,"Witness / tabletop lamp at original anchor");
        large.position+=new Vector3(-16.50f,0,-58f);
        small.position+=new Vector3(-2.18f,-.014f,-.75f);
        foreach(var root in new[]{small,large})
        {
           float s=root==small?1f:50f;
           string sname=root==small?"Same spun brass lamp at workshop scale":"The same lamp now fills the sky";
           var cap=Find(root,sname);
           cap.GetComponent<Renderer>().sharedMaterial=shell;
           Find(root,sname+"_warm_diffuser").GetComponent<Renderer>().sharedMaterial=SoftPanel("MC_P0R_OpalReadInDaylight","dcc8a0");
           var collarCap=Find(root,sname+"_spun_collar");
           collarCap.GetComponent<Renderer>().sharedMaterial=collar;
           // Shared two-tone silhouette. Scaled 50 exactly and mounted under the physical rolled lip.
           var bolt=cap.position+new Vector3(-.154f,-.012f,-.104f)*s;
           Cyl("Copper lamp hinge tab shared scale",root,bolt,new Vector3(.033f,.009f,.033f)*s,collar,Quaternion.Euler(0,0,90));
        }
        // Expose the roof's actual two lifting tracks so the open section has thickness and a visible destination.
        var section=Group("P0R / roof carriage and landing rim",city,9);
        foreach(float x in new[]{43.36f,56.57f})
        {
           bool west=x<50;
           float z=west?33.51f:25.57f;
           V("Section column load path "+x,section,P(x,6.08f,z),P(.38f,3.36f,.35f),dark,true);
           V("Reglet inset within lift column "+x,section,P(x+(west?.204f:-.204f),6.47f,z),P(.036f,2.99f,.162f),charcoal,true);
           V("Stopped pale carved bearing "+x,section,P(x,7.577f,z),P(.55f,.19f,.44f),pale,true);
           V("Floor footing follows existing pier "+x,section,P(x,4.57f,z),P(.49f,.21f,.48f),timber,true);
        }
        // Over the original north wall rather than over the stair run.
        V("North parapet cap proper depth",section,P(48.95f,5.746f,35.81f),P(13.15f,.135f,.452f),timber,true);
        V("Readable cut apron beneath the cap",section,P(48.95f,5.547f,35.626f),P(13.12f,.205f,.076f),dark,true);
        var panel=Find(city,"Matched overhead red wing 1 quarter exposed roof");
        V("Red wing's deep underside end grain",panel.parent,P(56.306f,7.745f,29.55f),P(.057f,.19f,7.63f),pale,true);
        V("Roof carriage near the east guide",panel.parent,P(56.40f,7.845f,25.57f),P(.36f,.19f,.31f),collar,true);
        var westPanel=Find(city,"Matched overhead red wing 0 quarter exposed roof");
        V("West wing underside cut follows carrier",westPanel.parent,P(44.718f,7.743f,29.55f),P(.057f,.186f,7.61f),pale,true);
        // Quiet outside walls in the canyon, not another highlight across the route.
        // Use the same deep blue on the keys, matched to the pencil rather than unrelated gold on two banks.
        var keyed=new[]{studio,city}.SelectMany(root=>root.GetComponentsInChildren<MeshRenderer>(true)).Where(x=>x.enabled&&x.name=="Arm seats the same pencil against a visible felt edge").ToArray();
        if(keyed.Length!=8)throw new Exception("Missing the four anchors at both scales: "+keyed.Length);
        foreach(var k in keyed) k.sharedMaterial=note;
        var westBank=Group("P0R / canyon scale surround",city,9);
        foreach(float z in new[]{29.31f,32.69f})
        {
           // Fixed cladding skims the pre-existing banks. Cannot be mistaken for a walkable support.
           V("Bank edge below route plane "+z,westBank,P(73.10f,-.575f,z),P(.096f,.53f,1.102f),lane,true);
           V("Return grain beneath far seat "+z,westBank,P(82.98f,-.548f,z),P(.095f,.55f,1.19f),pale,true);
        }
        if(fingerprint!=PhysicsMark(new[]{studio,city}))throw new Exception("P0R changed collision.");
        Debug.Log("P0R CONTINUITY_ART: original collision records unchanged; no lights or gameplay camera edited.");
        AssetDatabase.SaveAssets();
    }
}
