using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ModelCityHeroArt {
    // Finishes, not a different game: all geometry fit around existing playable surfaces.
    public static ModelCityP0FinaleLook FinalePass(Transform studio,Transform city,Camera cam){
        var proof=PhysicsMark(new[]{studio,city});
        var c=Group("P0J / The city after the workday",city,9);
        var s=Group("P0J / Pencil setting station",studio,8);
        var ss=studio.GetComponentsInChildren<MeshRenderer>(true);
        var cc=city.GetComponentsInChildren<MeshRenderer>(true);
        var ash=M("MC_P0J_FumedAsh","6f5948","3b302e",1,.75f,0,.42f,.60f);
        var ink=M("MC_P0J_InkDarkLumber","4b5657","252f3b",1,.64f,0,.31f,.57f);
        var ecru=M("MC_P0J_EnglishCard","baab8d","776654",2,.63f,.0f,.24f,.95f);
        var teal=M("MC_P0J_StainedBoard","728884","455557",1,.73f,0,.33f,.82f);
        var lead=M("MC_P0J_GrayCard","95a6a2","596c71",2,.68f,0,.30f,1.08f);
        var roof=M("MC_P0J_Zinc","59666a","343b45",3,.72f,.10f,.31f,.7f);
        var paper=M("MC_P0J_DarkBristol","80766b","4f4c4b",2,.78f,0,.37f,1.16f);
        var end=M("MC_P0J_EndGrain","b2946e","765842",1,.61f,0,.31f,.9f);
        var oxide=M("MC_P0J_RedLacquer","b26450","632e2e",3,.55f,.01f,.44f,.75f);
        var green=M("MC_P0J_GraphiteFelt","4c6a62","253d38",2,.70f,0,.22f,24);
        var glass=SoftPanel("MC_P0J_OiledVellum","b48c5e");
        var inactive=SoftPanel("MC_P0J_QuietVellum","536669");
        var bronze=M("MC_P0J_PatinatedBrass","987446","543824",5,.62f,.26f,.43f,.85f);
        var lightWood=M("MC_P0J_BurnishedPly","aa906e","6b5145",1,.76f,0,.34f,.92f);
        var path=M("MC_P0J_HandRubbedDeck","988670","574c45",1,.64f,.0f,.52f,.73f);
        var pathAlt=M("MC_P0J_PaperLacqueredDeck","8c7b6c","615451",1,.73f,.03f,.54f,.82f);
        foreach(var k in new[]{ash,ink,ecru,teal,lead,roof,paper,end,oxide,green,bronze,lightWood,path,pathAlt}) {
           k.SetFloat("_HandFinish",k==green?.52f:.83f);EditorUtility.SetDirty(k);
        }
        var leadBlue=M("MC_P0J_BluePencilScaled","457783","254855",3,.56f,.0f,.41f,.83f);
        var leadBlueSmall=M("MC_P0J_BluePencilTrueScale","457783","254855",3,.56f,0,.41f,41.5f);
        var paleChip=M("MC_P0J_ExposedBareWood","d2ac79","936442",1,.68f,.0f,.32f,.78f);
        var lampLight=SoftPanel("MC_P0J_ShadedDiffuser","f0c98d");
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        void Flat(string n,Transform t,Vector3 o,Vector3 size,Material m)=>NoShadow(V(n,t,o,size,m));
        void Set(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
        var foyer=Group("Model builders' East Street",c,9);
        var near=Group("Workshop Red Review Frame",c,9);
        var left=P(86.78f,0,30.034f);
        var right=P(86.78f,0,31.966f);
        foreach(var r in cc.Where(r=>r.name.StartsWith("Original gate post")||r.name.StartsWith("Deep cap"))) Set(r,oxide);
        foreach(var r in cc.Where(r=>r.name.StartsWith("A single pale plywood line")))Set(r,lightWood);
        foreach(var r in cc.Where(r=>r.name.StartsWith("Mortise collars")||r.name.StartsWith("Tower pencil-level")))Set(r,ink);
        foreach(var r in cc.Where(r=>r.name.Contains("UnfinishedTower_")))Set(r,r.name.Contains("_Slab")?ash:r.name.Contains("_Pad")?path:ink);
        // Turn the edge of existing feet into two cleated floor-level braces. They never enter the doorway.
        foreach(var p in new[]{left,right}){
            V("Joinery work-worn wedge shoe",near,p+P(.10f,.074f,0),P(.46f,.146f,.364f),ink,true);
            Flat("Joinery paler recessed key line",near,p+P(.327f,.079f,0),P(.009f,.064f,.185f),end);
        }
        // Match the true clearance of the tower. The dark undersill sits on its own real bay.
        Flat("Unfinished jig same floor dark cork bed",near,P(87.58f,.048f,32.88f),P(3.01f,.008f,1.48f),ink);
        // Old placeholder look went away with the wall faces, not by hiding the colliders.
        var lots=new[]{(6,1,2,teal,.68f),(7,-1,3,ecru,.62f),(8,1,4,teal,.92f),(9,1,3,lead,.62f),(10,-1,2,teal,.66f),(11,1,3,paper,.72f)};
        foreach (var (num,side,bays,wall,peak) in lots){
            var mass=cc.Single(r=>r.name.EndsWith("StreetMass"+num.ToString("D2")));
            var coping=cc.Single(r=>r.name.EndsWith("StreetCoping"+num.ToString("D2")));
            Set(mass,wall); coping.enabled=false;
            var b=mass.bounds;
            float face=side==1?b.min.z:b.max.z; // the street-facing face looks toward the real route
            float zz=face-side*.036f, baseY=b.min.y, hi=b.max.y, w=b.size.x, d=b.size.z;
            var group=Group("Fitted model frontage "+num,foyer,9);
            Flat("Rough-built card foundation",group,P(b.center.x,baseY+.123f,zz),P(w,.245f,.074f),ink);
            // Narrow corner boards and a double sill; no decorative lights at floor height to read as a path.
            foreach(int endSide in new[]{-1,1})V("Brown wood facade edge seam",group,P(b.center.x+endSide*(w/2-.10f),hi*.5f,zz-side*.018f),P(.128f,hi,.108f),ash,true);
            Flat("Whole layer exposed at eave",group,P(b.center.x,hi-.116f,zz),P(w-.085f,.078f,.098f),lightWood);
            Flat("Dark return above each facade",group,P(b.center.x,hi-.235f,zz+side*.012f),P(w,.097f,.092f),ink);
            for(int j=0;j<bays;j++){
                float dx=(j+.5f)/bays, x=Mathf.Lerp(b.min.x+.18f,b.max.x-.18f,dx);
                float sw=Mathf.Min(.65f,w/bays*.54f);
                float yy=hi*.62f+(j==1&&num==8?.19f:0), wh=hi*(num==6?.31f:.32f);
                V("Dark recess cut into card "+j,group,P(x,yy,zz-side*.014f),P(sw+.17f,wh+.13f,.089f),ink,true);
                var pane=(num==7&&j==0||num==8&&j==3||num==6&&j==1||num==10&&j==0)?glass:inactive;
                Flat("Inset waxed vellum "+j,group,P(x,yy,zz-side*.061f),P(sw,wh,.018f),pane);
                Flat("Tall paper window slit "+j,group,P(x,yy,zz-side*.075f),P(.039f,wh,.019f),ash);
                Flat("Short paper window sash "+j,group,P(x,yy+.086f,zz-side*.079f),P(sw,.055f,.023f),ash);
                V("Visible old window sill "+j,group,P(x,yy-wh*.52f,zz-side*.074f),P(sw+.21f,.074f,.14f),lightWood,true);
                if((num+j)%3==0){
                    V("Boarded lower panel "+j,group,P(x,baseY+.49f,zz-side*.004f),P(sw*.71f,.47f,.066f),roof,true);
                }
            }
            // A cut-card roof profile with two actual surfaces, asymmetric east and west tails.
            float half=(d+.232f)*.50f, length=w+.23f, slope=Mathf.Atan2(peak,half)*Mathf.Rad2Deg;
            foreach(int k in new[]{-1,1}){
                var at=P(b.center.x,hi+peak*.50f+.085f,b.center.z+k*half*.50f);
                var g=V("Folded zinc roof leaf "+k,group,at,P(length,.12f,Mathf.Sqrt(half*half+peak*peak)+.04f),roof,true);
                g.transform.rotation=Quaternion.Euler(k*slope,0,0);
                // Actual folded seam lines are less bright than the roof cut; not an emissive.
                for(int f=0;f<3;f++){
                   var seam=V("Raised rolled joint "+k+"/"+f,group,at+P((f-1)*length*.245f,.077f,0),P(.039f,.055f,Mathf.Sqrt(half*half+peak*peak)-.085f),ink,true);
                   seam.transform.rotation=g.transform.rotation;
                }
            }
            foreach(int k in new[]{-1,1}){
               // Closed opaque gable with thick painted chamfer. Its cut profile matches both physical roof leaves.
               float x=b.center.x+k*w*.5f;
               var verts=new List<Vector3>{P(x,hi,b.min.z-.082f),P(x,hi,b.max.z+.082f),P(x,hi+peak+.069f,b.center.z)};
               var go=new GameObject("Closed roof end card "+k);go.transform.SetParent(group,true);go.layer=9;
               go.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0J_Gable"+num+"_"+k,verts,k>0?new List<int>{0,2,1}:new List<int>{0,1,2});
               go.AddComponent<MeshRenderer>().sharedMaterial=wall;
            }
            Rod("Dull ridge lock seam",group,P(b.min.x-.10f,hi+peak+.12f,b.center.z),P(b.max.x+.095f,hi+peak+.12f,b.center.z),.074f,ink);
            if(num==6||num==8||num==10){
               var x=b.center.x+w*.26f; var z=b.center.z+.17f;
               V("Narrow chimney on occupied workshop",group,P(x,hi+peak+.17f,z),P(.24f,.69f,.24f),ash,true);
               V("Unpainted folded chimney cap",group,P(x,hi+peak+.510f,z),P(.32f,.091f,.31f),ink,true);
            }
        }
        // The broad faces were the strongest white areas in Draft 1. Rework the real volumes
        // in depth, then let their natural profiles flank the route rather than painting a black vignette.
        var screens=cc.Where(r=>r.name.Contains("Q04_ForegroundCutout")).OrderBy(r=>r.name).ToArray();
        foreach(var wall in screens){
            var b=wall.bounds;var thick=Group("Folded polyboard around "+wall.name,foyer,9);
            Set(wall,wall.name.EndsWith("0")?teal:ink);
            float face=b.max.z+.011f,w=b.size.x, h=b.size.y;
            Flat("Deep dado card",thick,P(b.center.x,b.min.y+.275f,face),P(w-.09f,.54f,.041f),ink);
            V("Double-cut under the wooden top",thick,P(b.center.x,b.max.y-.19f,face+.016f),P(w-.05f,.083f,.101f),ash,true);
            V("Dark roof cross-section carried through the corner",thick,P(b.center.x,b.max.y+.043f,b.center.z),P(w+.13f,.105f,b.size.z+.17f),ash,true);
            int fields=wall.name.EndsWith("1")?4:2;
            for(int k=0;k<fields;k++){
                float u=(k+.50f)/fields, x=Mathf.Lerp(b.min.x+.04f,b.max.x-.04f,u);
                float m=(w/fields)*.62f, y=b.min.y+h*.52f;
                V("Framed inset board (quiet profile)",thick,P(x,y,face+.005f),P(m,h*.53f,.056f),ash,true);
                Flat("Deep paper backing in actual wall bay",thick,P(x,y,face+.039f),P(m*.83f,h*.445f,.021f),k==0?lead:paper);
                Flat("Tall facing brush joint",thick,P(x+m*.14f,y,face+.051f),P(.034f,h*.442f,.009f),ash);
                Flat("Lower side trace of stacked card",thick,P(x,y-h*.193f,face+.054f),P(m*.77f,.037f,.012f),teal);
            }
        }
        // The original house wall is the distant focal backdrop, not a white cuboid.
        var core=cc.Single(r=>r.name=="Q03 east rim north solid"); Set(core,lead);
        var hb=core.bounds;
        for(int h=0;h<3;h++){
            float z=hb.min.z+.96f+h*1.79f;
            V("Deep blue stained house caisson "+h,foyer,P(hb.max.x+.018f,3.25f,z),P(.078f,3.61f,1.56f),teal,true);
            Flat("Paper layer in the actual house cut",foyer,P(hb.max.x+.061f,3.24f,z),P(.024f,3.31f,1.321f),h==0?lead:paper);
            Flat("Drawn closer at the floor than the roof",foyer,P(hb.max.x+.078f,1.748f,z),P(.031f,.064f,1.304f),ash);
        }
        V("Raised roof has an independent deep cornice below",foyer,P(hb.max.x+.006f,5.575f,hb.center.z),P(.128f,.108f,5.664f),ash,true);
        // Corner of the viewing bay is tactile, as the boards under the player keep the original silhouette.
        var wick=Group("Low work lamp, recessed into the previous jig",near,9);
        V("Bronze wall pocket at near edge of the shelf",wick,P(88.09f,1.78f,32.126f),P(.265f,.193f,.104f),ash,true);
        V("Shaded mica pane below the ceiling",wick,P(88.09f,1.77f,32.064f),P(.156f,.082f,.025f),lampLight,true);
        foreach(var r in cc.Where(q=>q.name.Contains("_Q05_AcrylicPane")))Set(r,teal);
        foreach(var r in cc.Where(q=>q.name.Contains("S14_Foyer")))Set(r,path);
        // The end of the unplayable-facing workshop has muted depth, not a second fake objective.
        foreach(var r in cc.Where(q=>q.name.StartsWith("Cabinet below workshop east")))Set(r,ink);
        foreach(var r in cc.Where(q=>q.name.StartsWith("Scratch shadow drawer")))Set(r,ash);
        foreach(int z in new[]{2,19,42,61}){
            V("Far end cabinet stiles farther back than the whole city",foyer,P(-21.5f,8f,z),P(2.9f,16f,2.74f),ash,true);
        }
        V("Lower west window large cased rail",foyer,P(-25.69f,13.6f,19f),P(1.16f,1.1f,101f),ink,true);
        V("Upper west window large join line",foyer,P(-25.72f,25.1f,19f),P(1.12f,.88f,101f),ash,true);
        // Build a true near/intermediate/far composition, supported by the bays the player already passes.
        // The sill and roofing sit outside the existing path envelope; none of this block has collision.
        var returned=Group("Frame bay reveals back toward the built city",near,9);
        V("Long oak underside after the red frame",returned,P(87.573f,2.564f,31f),P(1.59f,.121f,1.90f),ink,true);
        for(int i=0;i<7;i++){
            V("Separate transverse lath behind the original head",returned,P(86.976f+i*.210f,2.499f,31),P(.072f,.051f,1.89f),ash,true);
        }
        V("North jamb head joined to the timber jig",returned,P(87.59f,2.565f,31.997f),P(1.61f,.207f,.193f),ash,true);
        V("South view-bench edge carried from the real portal",returned,P(87.56f,2.56f,30f),P(1.61f,.194f,.175f),ink,true);
        // Workshop lantern is not a marker: it is a deep rectangular hood tied to the uprights above the gate.
        V("Penumbra baffle in actual tower frame",returned,P(86.04f,3.018f,31.81f),P(.359f,.296f,.232f),ink,true);
        V("Downward-facing opal under baffle",returned,P(86.04f,2.864f,31.81f),P(.245f,.024f,.137f),lampLight,true);
        var screenSkin=M("MC_P0J_BookbinderBlueInk","657374","333b4a",1,.77f,0,.28f,.91f);
        var wallCut=M("MC_P0J_LaminateEdgeWarm","a78663","59473d",1,.72f,0,.37f,.82f);
        // Visible tower studs and run of inclined braces tells you this is an unfinished miniature, not concrete.
        foreach(int i in new[]{0,1,2}){
            float y=1.96f+i*1.69f, x1=86.10f, z1=32.32f, z2=33.95f;
            Rod("Tower's braced edge reads in profile",returned,P(x1,y,z1),P(x1,y+1.08f,z2),.082f,wallCut);
            Rod("Dark graphite secondary binding",returned,P(x1+.028f,y+.079f,z1),P(x1+.028f,y+1.16f,z2),.026f,ash);
        }
        // Shape the already present next zone from a bright work-in-progress stair into a quiet backdrop.
        foreach(var r in cc.Where(q=>q.name.Contains("_Q05_Section")||q.name.Contains("_Q05_Visible")))Set(r,r.name.Contains("_cap")||r.name.Contains("_post")?ink:ash);
        foreach(var r in cc.Where(q=>q.name.Contains("_Q05_AcrylicPane")||q.name.Contains("_Q05_HighExit")))Set(r,screenSkin);
        // Arc of warm model windows on the actual western street, not stars or pixels hung in space.
        var recessed=Group("Lived-in little workshops along the lower landing",foyer,9);
        foreach(var spec in new[]{(65.79f,1.66f,27.147f,.46f),(68.73f,1.70f,27.147f,.56f),(70.55f,2.01f,34.548f,.51f)}){
            float x=spec.Item1,y=spec.Item2,z=spec.Item3,w=spec.Item4;
            float side=z<31?1:-1;
            V("Copper sleeve around a proper recessed model window",recessed,P(x,y,z),P(w+.08f,.88f,.109f),ash,true);
            Flat("Paper diffuser warm through a pair of model panes",recessed,P(x,y,z+side*.059f),P(w,.713f,.012f),glass);
            Flat("The painted sash is in front of that paper",recessed,P(x,y,z+side*.069f),P(.048f,.718f,.014f),ink);
            Flat("Window reveal catches a thin edge",recessed,P(x,y-.387f,z+side*.063f),P(w+.11f,.079f,.064f),end);
        }
        // Quiet silhouette behind the real raised roof, offset from the player's stair, breaks the pale grid.
        var backcloth=Group("Drawings stored behind the model city",foyer,9);
        foreach(var a in new[]{(4.3f,8.8f,21.4f,7.1f,15.4f,-11f),(2.6f,8.6f,40.5f,6.8f,11.7f,8f),(-4.4f,11.65f,50.5f,5.4f,16.3f,-6f)}){
            var sheet=V("One mounted rolled design at workshop scale",backcloth,P(a.Item1,a.Item2,a.Item3),P(.392f,a.Item5,a.Item4),screenSkin,true);
            sheet.transform.rotation=Quaternion.Euler(a.Item6,0,a.Item6*.38f);
        }
        // Refinish real bank surfaces. Individually cut sections are recessed and stop at the true cliff line.
        foreach(var r in cc.Where(q=>q.name.EndsWith("S13_WLab")||q.name.EndsWith("S13_ELab")))Set(r,path);
        foreach(var r in cc.Where(q=>q.name.Contains("Pencil west wing concrete")))Set(r,teal);
        foreach(var r in cc.Where(q=>q.name.Contains("Q03_OutsideDown_")&&q.name.Contains("_T")))Set(r,lightWood);
        foreach(var r in cc.Where(q=>q.name.StartsWith("Matched overhead red wing")&&q.name.Contains("exposed roof")))Set(r,oxide);
        // Restrained join lines and hand-lapped cards signal the model substrate even with light turned down.
        foreach(var bank in new[]{(70.91f,73.90f),(82.00f,85.83f)}){
            float mid=(bank.Item1+bank.Item2)/2;
            foreach(float z in new[]{29.38f,30.10f,31.95f,33.04f}){
                Flat("Long seams in the bank substrate",foyer,P(mid,.0036f,z),P(bank.Item2-bank.Item1,.006f,.022f),ink);
            }
            // Same playable floor beneath wider hand-varnished cards. Real painted fibres
            // run along the lane, with staggered ends rather than a tiled checker.
            for(int band=0;band<4;band++){
               float z0=29.42f+band*.83f;
               var cuts=band%2==0?new[]{0f,.30f,.82f,1f}:new[]{0f,.43f,.66f,1f};
               for(int i=0;i<cuts.Length-1;i++){
                  float a=Mathf.Lerp(bank.Item1,bank.Item2,cuts[i]),b=Mathf.Lerp(bank.Item1,bank.Item2,cuts[i+1]);
                  Flat("Hand-finished floor card "+band+"/"+i,foyer,P((a+b)*.5f,.0018f,z0),P(b-a-.022f,.0016f,.79f),(band+i)%3==0?pathAlt:path);
               }
            }
            for(int q=0;q<5;q++){
                float x=Mathf.Lerp(bank.Item1,bank.Item2,(q+.33f)*.192f);
                Flat("Offset join in waxed board A "+q,foyer,P(x,.0037f,29.73f),P(.022f,.006f,.69f),ash);
                Flat("Offset join in waxed board B "+q,foyer,P(x+.14f,.0037f,32.46f),P(.022f,.006f,.92f),ash);
            }
        }
        // Original pencil mesh geometry still provides the 11.5m overall matching profile and collisions.
        foreach(var r in cc.Where(x=>x.name.Contains("Q04_Pencil_"))) {
            if(r.name.EndsWith("Azure")) Set(r,leadBlue);
            if(r.name.EndsWith("Cut")||r.name.EndsWith("WitnessChip"))Set(r,paleChip);
            if(r.name.EndsWith("Vermilion"))Set(r,oxide);
            if(r.name.EndsWith("Brass"))Set(r,bronze);
        }
        var pencil=Group("Actual 1:1 copy of the spanning tool",s,8);
        var resting=P(-35.32f,1.035f,2.411f);
        pencil.position=resting;
        var originalDesk=ss.Where(q=>q.name.Contains("_DeskPencil_")).ToArray();
        if(originalDesk.Length!=6)throw new Exception("P0J lost the original six pencil meshes");
        Vector3 originalCenter=P(-35.32f,.997f,2.37f);
        foreach(var r in originalDesk){
            var go=new GameObject("Exact original pencil geometry "+r.name.Split('_').Last());
            go.layer=8;go.transform.SetPositionAndRotation(r.transform.position+(resting-originalCenter),r.transform.rotation);go.transform.localScale=r.transform.lossyScale;go.transform.SetParent(pencil,true);
            go.AddComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            var rr=go.AddComponent<MeshRenderer>();rr.sharedMaterials=r.sharedMaterials;
            var suffix=r.name.Split('_').Last();
            if(suffix=="Azure")Set(rr,leadBlueSmall);
            if(suffix=="Vermilion")Set(rr,oxide);
            if(suffix=="Brass")Set(rr,bronze);
            if(suffix=="Cut"||suffix=="WitnessChip")Set(rr,paleChip);
            r.enabled=false;
        }
        foreach(var r in ss.Where(q=>q.name.Contains("DeskSeat_")&&!q.name.EndsWith("PENCIL")))Set(r,M("MC_P0J_OffsideQuiet","80766b","64584b",2,.46f,0,.30f,.7f));
        foreach(var r in ss.Where(q=>q.name.Contains("_Mini_L1_Q04_Pencil_")&&q.name.EndsWith("Azure")))Set(r,leadBlueSmall);
        var oldPad=ss.Single(q=>q.name.EndsWith("DeskSeat_PENCIL"));Set(oldPad,ash);
        var desk=Group("Dark green two-clamp assembly station",s,8);
        V("Fitted glue-stained leather work surface",desk,P(-35.320f,1.004f,2.38f),P(.533f,.018f,.431f),green,true);
        V("Clamp station book-stocking strip",desk,P(-35.320f,1.014f,2.426f),P(.282f,.012f,.089f),ash,true);
        var registration=Group("Blank seat inside the two jaws",desk,8);
        Flat("Ink cut under Broad Blue pencil",registration,P(-35.320f,1.021f,2.411f),P(.210f,.003f,.021f),ink);
        foreach(int endSide in new[]{-1,1}){
            float x=-35.320f+endSide*.083f;
            V("Duplex fillet in each clamp",desk,P(x,1.027f,2.411f),P(.032f,.017f,.063f),bronze,true);
            foreach(int flank in new[]{-1,1})
                V("Matching blue felt cut at scale",desk,P(x,1.040f,2.411f+flank*.018f),P(.034f,.022f,.013f),leadBlueSmall,true);
        }
        for(int q=0;q<9;q++){
            float x=-35.45f+q*.0325f;
            Flat("Graphite gauge cut in the tabletop",desk,P(x,1.015f,2.496f),P(.0018f,.0017f,q%4==0?.018f:.009f),end);
        }
        var diagram=Group("Actual pencil-section miniature plan",desk,8);
        diagram.position=P(-35.126f,1.021f,2.353f);
        V("Doubled tracing paper with actual matching section",diagram,diagram.position+P(0,-.007f,0),P(.101f,.006f,.138f),ecru,true);
        for(int i=0;i<5;i++){
            Flat("Draft gauge grid x",diagram,diagram.position+P(-.035f+i*.0175f,0,0),P(.0009f,.0009f,.105f),ash);
            Flat("Draft gauge grid z",diagram,diagram.position+P(0,.0002f,-.046f+i*.023f),P(.077f,.0010f,.0015f),ash);
        }
        foreach(int side in new[]{-1,1})Flat("The plan shows both actual clamp cuts",diagram,diagram.position+P(side*.027f,.0007f,.0028f),P(.0136f,.0023f,.0198f),bronze);
        Flat("The plan shows the same continuous blue span",diagram,diagram.position+P(0,.0012f,.0027f),P(.0635f,.0022f,.0074f),leadBlueSmall);
        diagram.rotation=Quaternion.Euler(0,9,0);
        // A real small shade just beside the station, at the world pose the lighting naturally uses.
        var benchLamp=Group("Actual work lamp over the pencil",s,8);
        Shade("Small spun clamp lamp",benchLamp,P(-35.70f,1.495f,2.454f),.58f,ink,bronze,lampLight);
        Rod("Lamp's articulated arm",benchLamp,P(-35.774f,1.507f,2.504f),P(-35.706f,1.528f,2.454f),.020f,ash);
        Rod("Lamp mast seated into its clamp",benchLamp,P(-35.772f,1.011f,2.504f),P(-35.774f,1.510f,2.504f),.029f,ink);
        Cyl("Lamp spring collar",benchLamp,P(-35.772f,1.025f,2.504f),P(.063f,.025f,.063f),bronze,Quaternion.identity);
        // Local forward PBR light with soft shadows. All transitions change lighting, not the player eye.
        var weights=new List<ModelCityP0FinaleLook.LightMix>();
        void Weight(Light l,float day,float dusk)=>weights.Add(new ModelCityP0FinaleLook.LightMix{source=l,day=day,dusk=dusk});
        var existing=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach(var l in existing){
            var level=l.name switch{
             "P0 daylight"=>.23f,"Studio window late-afternoon sunlight"=>.13f,
             "Macro drafting light reaches model near second gap"=>.36f,
             "Pencil cross section window bounce"=>.84f,
             "Studio model table warm pool"=>.58f,
             "Studio weak bounce below glazed panel"=>.29f,
             _=>l.intensity*.69f};
            Weight(l,l.intensity,level);
        }
        var lm=Key("Actual desk lamp with cream beam",P(-35.701f,1.438f,2.454f),P(-35.30f,1.02f,2.37f),Hex("ffd69c"),0,2.45f,102f,8,true);
        Weight(lm,0,2.36f);
        var route=Key("Cool workshop window skims the physical pencil",P(73.9f,8.5f,25.10f),P(79.0f,.0f,31f),Hex("bedde5"),0,21,61,9,true);
        Weight(route,0,1.91f);
        var exit=Key("Warm side of the real red frame",P(88.3f,3.55f,28.33f),P(86.0f,1.02f,31.12f),Hex("f3bc7b"),0,13f,71f,9,true);
        Weight(exit,0,1.42f);
        var high=Key("Evening roof and exterior stair surface",P(66.8f,12.7f,23.4f),P(55.2f,3.1f,29.3f),Hex("ffd0a1"),0,46f,68f,9,true);
        Weight(high,0,2.52f);
        var westAir=Key("Blue air behind the near bank",P(68f,6.40f,42.4f),P(66.2f,1.15f,30.6f),Hex("95b5d1"),0,25f,77,9);
        Weight(westAir,0,.67f);
        var wallwash=Key("Reflected cobalt on occupied frontages",P(78.55f,5.8f,31.4f),P(70f,1.38f,34.8f),Hex("afcfe1"),0,22f,73,9);
        Weight(wallwash,0,.65f);
        var thresholdBounce=Key("Small built-in work lamp shapes the bay edge",P(88.11f,1.73f,32.01f),P(87.7f,.1f,31.3f),Hex("ffc78f"),0,3.7f,92,9);
        Weight(thresholdBounce,0,.88f);
        var doorwaySpot=Key("Unfinished tower's opal lamp warms the sill",P(86.04f,2.84f,31.81f),P(85.20f,.02f,30.90f),Hex("ffd095"),0,8f,94f,9,true);
        Weight(doorwaySpot,0,2.95f);
        var lowerBank=Key("Red roof reflects into the lower workshop floor",P(72.1f,5.9f,26.0f),P(66.3f,1.15f,30.5f),Hex("ecab73"),0,16.5f,73,9,true);
        Weight(lowerBank,0,1.48f);
        var stage=new GameObject("P0J / Light fades when the model is ready");
        var rig=stage.AddComponent<ModelCityP0FinaleLook>();
        rig.lights=weights.ToArray();rig.view=cam;rig.pencil=pencil;rig.pencilSeated=resting;rig.pencilWaiting=resting+P(.012f,.005f,-.151f);rig.emptyMark=registration.gameObject;
        rig.daySky=RenderSettings.ambientSkyColor;rig.dayEquator=RenderSettings.ambientEquatorColor;rig.dayGround=RenderSettings.ambientGroundColor;rig.dayClear=cam.backgroundColor;
        rig.duskSky=Hex("536f90");rig.duskEquator=Hex("394157");rig.duskGround=Hex("252733");rig.duskClear=Hex("242e43");
        rig.windows=cc.Concat(ss).Where(r=>r.enabled&&r.sharedMaterial&&r.sharedMaterial.shader.name=="Unlit/Color"&&
          (r.name.Contains("Outside east panel")||r.name.Contains("Outer atelier high-lit glazing")||
           r.name.Contains("Studio exterior daylight wash")||r.name.Contains("Studio soft cool daylight edge")||r.name.Contains("Window panel")||r.name.Contains("Cold courtyard outside thin glass")||
           r.name.Contains("Window pale translucent backing")||r.name.Contains("Window room cool"))).Select(r=>{
            bool studioPanel=r.name.StartsWith("Studio");
            Vector3 world=r.bounds.center;
            string hue=studioPanel?(r.name.Contains("daylight wash")?"374b62":"4b6178"):
                 world.x<0?(world.z<25?"455671":world.z<47?"536684":"485975"):
                 (world.z>49?"5b7188":"516981");
            return new ModelCityP0FinaleLook.WindowMix{panel=r,day=r.sharedMaterial.color,dusk=Hex(hue)};
          }).ToArray();
        rig.SetStage(0,true);
        int added=city.GetComponentsInChildren<Transform>(true).Length+studio.GetComponentsInChildren<Transform>(true).Length;
        if(PhysicsMark(new[]{studio,city})!=proof)throw new Exception("P0J altered the existing windows, routes, stops or original collider records.");
        var checksum=System.Security.Cryptography.SHA256.Create().ComputeHash(System.Text.Encoding.UTF8.GetBytes(proof));
        var dir=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"P0J_Collision.txt"),$"SHA256 {BitConverter.ToString(checksum).Replace("-","").ToLowerInvariant()}\n{proof.Split(';').Length} exact records before/after, art-only. Animated bench pencil is collision-free.\n");
        Debug.Log($"P0J rebuilt six mounted street frontages and the matching workbench pencil without collision changes. {rig.windows.Length} genuine glazing surfaces dim after the pencil is found.");
        AssetDatabase.SaveAssets();
        return rig;
    }
}
