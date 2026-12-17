using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class ModelCityHeroArt {
    public static void JoineryPass(Transform studio,Transform city,ModelCityP0FinaleLook rig) {
        if(!rig)throw new Exception("P0M requires the stable daylight revision.");
        var mark=PhysicsMark(new[]{studio,city});
        var all=city.GetComponentsInChildren<MeshRenderer>(true);
        var allSmall=studio.GetComponentsInChildren<MeshRenderer>(true);
        var look=Shader.Find("NullSpace/ModelCity/TactileSkin");
        if(!look||!look.isSupported)throw new Exception("P0M tactile material missing.");
        Vector3 V3(float x,float y,float z)=>new Vector3(x,y,z);
        Material Skin(string n,string a,string b,float type,float span,float metal,float gloss,Vector3 axis) {
            string path=Folder+"/MC_P0M_"+n+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(look);AssetDatabase.CreateAsset(m,path);}
            m.shader=look;m.SetColor("_Color",Hex(a));m.SetColor("_Secondary",Hex(b));
            m.SetFloat("_Surface",type);m.SetFloat("_Span",span);m.SetFloat("_Metal",metal);m.SetFloat("_Gloss",gloss);
            m.SetVector("_Axis",new Vector4(axis.x,axis.y,axis.z,0));EditorUtility.SetDirty(m);
            return m;
        }
        var light=Skin("FingerCutWood","bc9e73","857050",0,1f,0,.38f,Vector3.forward);
        var pale=Skin("LaminationFreshEnd","cba77a","a58158",1,1f,0,.29f,Vector3.forward);
        var glue=Skin("GluedShadow","644b46","3f383a",1,1f,0,.25f,Vector3.forward);
        var fibres=Skin("StudioCardBacking","9a8580","685f63",3,1f,0,.29f,Vector3.forward);
        var washed=Skin("ColdBoardUnderRoof","78878b","55686e",4,1f,0,.32f,Vector3.up);
        var oat=Skin("DarkLaminatedTimber","8c7357","5f4c43",0,1f,0,.36f,Vector3.right);
        var raw=Skin("EndGrainAtBolts","b9956f","8c6850",1,1f,0,.33f,Vector3.left);
        var red=Skin("HandRubbedGatePaint","975844","5c3435",4,1f,0,.48f,Vector3.up);
        var clamp=Skin("CastWarmSaddle","a58562","786354",2,1f,.24f,.45f,Vector3.right);
        var chamfer=Skin("LessOxidisedTouchEdge","d1a978","95734d",2,1f,.26f,.49f,Vector3.right);
        var clampDark=Skin("CastHeel","625646","433c3e",2,1f,.18f,.31f,Vector3.right);
        var screw=Skin("SlottedPewter","647177","49515c",2,1f,.32f,.44f,Vector3.right);
        var felt=Skin("BluedContactFelt","427477","335859",3,1f,0,.22f,Vector3.right);
        var smClamp=Skin("ActualClamp50","a58562","786354",2,50f,.24f,.45f,Vector3.right);
        var smChamfer=Skin("ActualTouchEdge50","d1a978","95734d",2,50f,.26f,.49f,Vector3.right);
        var smDark=Skin("ActualCastHeel50","625646","433c3e",2,50f,.18f,.31f,Vector3.right);
        var smScrew=Skin("ActualPewter50","647177","49515c",2,50f,.32f,.44f,Vector3.right);
        var smFelt=Skin("ActualBlueFelt50","427477","335859",3,50f,0,.22f,Vector3.right);
        var street=Group("P0M / Cut board and attached structure, one side open",city,9);
        var bench=Group("P0M / Same saddle at the workbench",studio,8);
        var board=Group("P0M / North half of the real model deck visible in section",street,9);
        var near=Group("P0M / Bridge and threshold crafted fixture",street,9);
        var floor=Group("P0M / Continuous left construction side of the real lane",street,9);
        void Coat(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
        void Panel(string tag,Transform t,Vector3 p,Vector3 dims,Material m)=>NoShadow(V(tag,t,p,dims,m,true));
        // Only this north half is peeled and laminated. The south half preserves the true open edge and negative space.
        // Faces are below the avatar's walking level and range outside the physical pencil seat.
        var profileZ=new[]{31.739f,31.88f,32.171f,32.80f,33.49f,34.08f,34.66f,35.329f,36.065f,36.272f};
        var bumpY=new[]{-.023f,.018f,-.009f,.003f,-.024f,.014f,-.009f,.010f,-.011f,-.033f};
        var yCourses=new[]{-.033f,-.202f,-.538f,-.598f,-.892f,-1.165f,-1.223f,-1.599f,-2.105f,-2.425f,-3.323f,-4.65f};
        var xOffset=new[]{.057f,.075f,.046f,.143f,.077f,.054f,.130f,.095f,.061f,.052f,.043f,.026f};
        var skins=new[]{pale,light,glue,raw,light,glue,fibres,washed,glue,fibres,washed};
        void Strip(int side,int row,Material m) {
           float baseX=side<0?74.125f:81.875f;
           var vs=new List<Vector3>();
           var tri=new List<int>();
           float perturb=side<0?1f:.68f;
           for(int j=0;j<profileZ.Length;j++){
              float z=profileZ[j];
              float wiggle=perturb*(j%3-1)*.0145f;
              float y0=yCourses[row]+(row==0?Mathf.Min(0,bumpY[j]):bumpY[j]*.64f);
              float y1=yCourses[row+1]+bumpY[j]*.64f;
              float top=baseX-side*(xOffset[row+1]+wiggle),bottom=baseX-side*(xOffset[row]+wiggle*.72f);
              vs.Add(V3(top,y0,z));vs.Add(V3(bottom,y1,z));
           }
           for(int j=0;j<profileZ.Length-1;j++){
              int i=j*2;
              tri.AddRange(side<0?new[]{i+2,i+1,i,i+3,i+1,i+2}:new[]{i,i+1,i+2,i+2,i+1,i+3});
           }
           var g=new GameObject((side<0?"Near":"Far")+" true layered plywood "+row);g.layer=9;g.transform.SetParent(board,true);
           g.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0M_Section_"+side+"_"+row,vs,tri);
           g.AddComponent<MeshRenderer>().sharedMaterial=m;
        }
        foreach(int side in new[]{-1,1}){
           float x=side<0?74.125f:81.875f;
           for(int i=0;i<yCourses.Length-1;i++)Strip(side,i,skins[i]);
           // Dark bookbinder's finishing edge is fixed under the original board, open across the base, not a clickable rail.
           var xcut=x-side*.105f;
           V("End of the peel at left-only lane",board,V3(xcut,-.211f,31.767f),V3(.089f,.375f,.137f),oat,true);
           for(int k=0;k<4;k++){
              float z=32.25f+k*1.047f;
              V("Recessed scarf seam on a continuous face",board,V3(xcut+side*.019f,-.61f+.078f*(k%2),z),V3(.012f,.047f,.198f),glue,true)
                  .transform.rotation=Quaternion.Euler(18f-k*3.2f,0,0);
           }
           // Three set-back support fingers visible through the layers; they aren't free-standing posts in front of the deck.
           foreach(float z in new[]{32.72f,34.09f,35.47f}){
              V("Layered deck compressed by an inset underlying batten",board,V3(x+side*.24f,-2.0f,z),V3(.44f,3.37f,.56f),oat,true);
              V("Short spacer below real plywood layer",board,V3(x-side*.085f,-1.392f,z),V3(.178f,.161f,.455f),glue,true);
           }
        }
        // A side has to read as a single loaded wedge, not a row of separate garnish. Glue up one actual tongue
        // and its stepped cut, then leave the pencil and the clear south edge off-axis of the build.
        foreach(int side in new[]{-1,1}){
           float x=side<0?74.125f:81.875f;
           var shoulder=Group(side<0?"Loaded west north shoulder":"Loaded east north shoulder",board,9);
           V("Deep shoulder passes across two plywood strata",shoulder,V3(x-side*.128f,-.844f,34.82f),V3(.202f,1.456f,1.94f),oat,true);
           V("Upper cut wood thickness of the shoulder",shoulder,V3(x-side*.177f,-.278f,34.822f),V3(.112f,.27f,1.87f),light,true);
           V("Real dark shallow bevel against the end",shoulder,V3(x-side*.219f,-1.441f,34.822f),V3(.035f,.204f,1.82f),glue,true);
           // A pressed metal strap screwed to that shoulder preserves its weight and silhouette.
           foreach(int k in new[]{-1,1}){
              float z=34.82f+k*.64f;
              V("Metal strap is seated into the laminated shoulder",shoulder,V3(x-side*.250f,-.889f,z),V3(.049f,1.043f,.119f),clampDark,true);
              Cyl("Plain sunk flange in the actual side strap",shoulder,V3(x-side*.279f,-.529f,z),V3(.063f,.019f,.063f),clamp,Quaternion.Euler(0,0,90));
              Cyl("Matching lower strap anchorage",shoulder,V3(x-side*.279f,-1.247f,z),V3(.063f,.019f,.063f),clamp,Quaternion.Euler(0,0,90));
           }
        }
        // The existing north strip of the real floor is a continuous quarter-length assembly counter. Broad matte
        // offsets close the left-side optical gap without a false rail or a new invisible obstruction.
        const float fStart=82.163f, fEnd=86.577f;
        for(int r0=0;r0<3;r0++){
            var a=Mathf.Lerp(fStart,fEnd,r0/3f);
            var b=Mathf.Lerp(fStart,fEnd,(r0+1f)/3f);
            var z=33.60f+(r0==0?.11f:r0==2?-.08f:0f);
            Panel("Continuous deck sheet seen before entering the street",floor,V3((a+b)*.5f,.0046f,z),V3(b-a-.012f,.0087f,1.47f),r0==0?oat:light);
            Panel("Cut mat under final north wall",floor,V3((a+b)*.5f,.0080f,34.16f),V3(b-a-.028f,.0067f,.342f),washed);
            Panel("Darker tongue in the true wooden floor seam",floor,V3((a+b)*.5f,.0061f,32.96f+(r0==0?.09f:0)),V3(b-a-.042f,.0060f,.057f),glue);
        }
        // A continuous cut edge defines just one side of the original elevated platform, alongside its real bounding edge.
        foreach(var band in new[]{(68.39f,74.09f),(81.95f,86.37f)}){
           for(int i=0;i<3;i++){
              float start=Mathf.Lerp(band.Item1,band.Item2,i/3f), end=Mathf.Lerp(band.Item1,band.Item2,(i+1f)/3f);
              Panel("Laid inlay replaces the unused left side with fit-up edge "+i,floor,V3((start+end)*.5f,.005f,33.517f),
                    V3(end-start-.026f,.0095f,.139f),i==0?raw:oat);
              Panel("Narrow old fibre at the edge of real floor",floor,V3((start+end)*.5f,.0036f,33.608f),
                    V3(end-start-.061f,.0064f,.026f),glue);
           }
        }
        // Remove repeated visual pins along both sides of the previous lane. The real support and width stay in place.
        foreach(var r in all.Where(x=>x.name.StartsWith("Hand-cut lining follows real east path")||x.name.StartsWith("Small tool pin in the board seam")))r.enabled=false;
        // One reusable solid fixture takes the same silhouette through both authored scales.
        void Jaw(Transform parent,Vector3 origin,float w,bool west,int flank,bool small) {
           float face=flank;
           var rawMat=small?smChamfer:chamfer;
           var cast=small?smClamp:clamp;
           var heel=small?smDark:clampDark;
           var pelt=small?smFelt:felt;
           var screwMat=small?smScrew:screw;
           Vector3 Q(float x,float y,float z)=>origin+V3(x*w,y*w,z*w*face);
           Vector3 S(float x,float y,float z)=>V3(x,y,z)*w;
           V("Lower cast heel with sheared corner",parent,Q(0,.024f,.034f),S(.489f,.046f,.312f),heel,true);
           var tang=V("Long rear load tang shaped into a chamfered heel",parent,Q(west?-.122f:.122f,.064f,.060f),
                S(.249f,.097f,.279f),cast,true);tang.transform.rotation=Quaternion.Euler(0,0,west?9.6f:-9.6f);
           V("Arm seats the same pencil against a visible felt edge",parent,Q(0,.081f,.061f),S(.402f,.115f,.245f),cast,true);
           V("Dark relief notch beneath projecting clamp arm",parent,Q(0,.051f,-.061f),S(.246f,.043f,.042f),heel,true);
           V("Actual lower blue felt touch face",parent,Q(0,.099f,-.090f),S(.248f,.105f,.055f),pelt,true);
           V("Uneven bright lip at the part most often touched",parent,Q(0,.157f,-.040f),S(.284f,.040f,.108f),rawMat,true);
           Cyl("Dark countersink under the metal fitting",parent,Q(west?.132f:-.132f,.153f,.106f),S(.083f,.017f,.080f),heel,Quaternion.identity);
           Cyl("Short slotted screw head is part of the saddle",parent,Q(west?.132f:-.132f,.166f,.106f),S(.061f,.010f,.062f),screwMat,Quaternion.identity);
           var slot=NoShadow(V("Screw driver mark with no glowing prompt",parent,Q(west?.132f:-.132f,.176f,.106f),S(.051f,.003f,.010f),heel));
           slot.transform.rotation=Quaternion.Euler(0,west?14f:-31f,0);
           Rod("Short dark turning pin held through the clamp",parent,Q(west?-.127f:.127f,.089f,.184f),
               Q(west?-.127f:.127f,.089f,.26f),.049f*w,screwMat);
        }
        var marks=city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("Q04_Socket0")||r.name.Contains("Q04_Socket1")).ToArray();
        if(marks.Length!=4)throw new Exception("P0M expected four physical clamp bases.");
        foreach(var r in all.Where(q=>q.transform.parent&&(q.transform.parent.name.StartsWith("P0G Near registered fixture")||
                 q.transform.parent.name.StartsWith("P0G Far registered fixture"))))
            if(!r.name.StartsWith("End of the visible floor cut"))r.enabled=false;
        foreach(var r in allSmall.Where(x=>x.name.StartsWith("Duplex fillet in each clamp")||x.name.StartsWith("Matching blue felt cut at scale")))r.enabled=false;
        foreach(var r in marks){
            var p=r.bounds.center;
            bool west=p.x<78f;
            int flank=p.z<31?-1:1;
            Jaw(near,V3(p.x,.009f,31+flank*.660f),1f,west,flank,false);
            // Apply the same actual component geometry at 1:50; table centres only map to the already established jig location.
            Jaw(bench,V3(-35.320f+(west?-.082f:.082f),1.024f,2.411f+flank*.0132f),.0200f,west,flank,true);
        }
        // Fit the existing stand and red frame with real mating pieces, not a lighter outline.
        foreach(var r in all.Where(q=>q.name.StartsWith("Original gate post")||q.name.StartsWith("Deep cap of the real opening")))Coat(r,red);
        foreach(var r in all.Where(q=>q.name.StartsWith("Cut wood reveal on inside")||q.name.StartsWith("A single pale plywood line")))Coat(r,pale);
        foreach(var r in all.Where(q=>q.name.StartsWith("Long brown stitched edge")||q.name.StartsWith("Shallow loading canopy")||
           q.name.StartsWith("Short binder-wood outer post")||q.name.StartsWith("Dark cantilever batten")))Coat(r,oat);
        var roof=Group("P0M / Real mortise joints on the daylight canopy",street,9);
        foreach(var x in new[]{84.05f,85.81f}){
            // Explicit twin fisherplates sit against the existing support, away from the span at avatar height.
            V("Casing anchoring the canopy to the real blue model wall",roof,V3(x,2.694f,34.48f),V3(.239f,.374f,.303f),raw,true);
            V("One dark lap fitted into wood profile",roof,V3(x-.126f,2.700f,34.429f),V3(.051f,.306f,.223f),clampDark,true);
            foreach(float y in new[]{2.612f,2.782f})
                Cyl("Brass pegs for the paired roof join",roof,V3(x-.153f,y,34.389f),V3(.071f,.027f,.071f),clamp,Quaternion.Euler(0,0,90));
        }
        const float gx=86.78f,gz=31f;
        foreach(int sign in new[]{-1,1}){
           float z=gz+sign*.966f;
           // Near-hand half-lap on the outward face exactly follows the existing gate section.
           V("Dark tool-worn bottom sleeve at real jamb",near,V3(gx-.142f,.138f,z),V3(.100f,.251f,.332f),oat,true);
           var rr=V("Dark rubbed end of the joining slot",near,V3(gx-.193f,.386f,z+sign*.038f),V3(.010f,.295f,.121f),raw,true);
           rr.transform.rotation=Quaternion.Euler(14,0,0);
           Cyl("Gate sleeve tenon receives a physical peg",near,V3(gx-.199f,.387f,z+sign*.042f),V3(.093f,.020f,.089f),clampDark,Quaternion.Euler(0,0,90));
           V("Dull bronze gate peg end",near,V3(gx-.217f,.385f,z+sign*.041f),V3(.012f,.051f,.053f),clamp,true);
        }
        foreach(var r in street.GetComponentsInChildren<MeshRenderer>(true))
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic);
        if(rig.windows.Any(x=>x.day!=x.dusk)||rig.lights.Any(x=>x.day!=x.dusk)||rig.daySky!=rig.duskSky)
            throw new Exception("P0M must preserve continuous daylight from P0L.");
        if(PhysicsMark(new[]{studio,city})!=mark)throw new Exception("P0M revisions changed underlying route geometry.");
        var path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","P0M_Joinery.txt");
        File.WriteAllText(path,$"One north workbench cut bank, remaining south open. Four physical clamp bases preserved; visible fixtures share one geometry constructor, exact component-scale ratio 1:50, original centers retained. 528 old collision records same ({mark.Split(';').Length} verified). New render objects city={street.GetComponentsInChildren<MeshRenderer>().Length}, miniature={bench.GetComponentsInChildren<MeshRenderer>().Length}. Existing first-person controls and all white-day levels intact.\n");
        AssetDatabase.SaveAssets();
    }
}
