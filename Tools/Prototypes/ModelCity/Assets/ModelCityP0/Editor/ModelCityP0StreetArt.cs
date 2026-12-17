using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt {
    // Handmade daylight city. Use the existing palette and paths: a short cool eave, a
    // shell of painted card and timber, and one daylight reveal above the far stairs.
    public static void StreetPass(Transform studio, Transform city, ModelCityP0FinaleLook rig){
        if(!rig)throw new Exception("P0N requires the established daylight pass.");
        string fingerprint=PhysicsMark(new[]{studio,city});
        var old=city.GetComponentsInChildren<MeshRenderer>(true);
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        var root=Group("P0N folded east street and roof court",city,9);
        var front=Group("A single timber eave ties the street together",root,9);
        var deep=Group("An assembled street past the original gate",root,9);
        var far=Group("Daylit paper lantern workshop, permanently glazed",root,9);
        var presentation=Group("Dark paper keeps the bench in the background",root,9);
        var sky=rig.daySky;var lights=string.Join(";",rig.lights.Select(m=>$"{m.source.name}/{m.day:R}/{m.dusk:R}/{m.source.color}/{m.source.transform.rotation}"));
        var ink=M("MC_P0N_LaminatedIndigo","4d5a5d","35434a",2,.65f,0,.28f,.89f);
        var board=M("MC_P0N_CoolGreyCard","768982","455e63",2,.68f,0,.25f,.95f);
        var rim=M("MC_P0N_RubbedBirch","b9a07e","8b735b",1,.63f,0,.31f,.9f);
        var warm=M("MC_P0N_BuffCutPaper","c4aa82","997957",2,.64f,0,.27f,.96f);
        var umber=M("MC_P0N_FinishedWalnut","775849","50423b",1,.64f,0,.27f,.95f);
        var roof=M("MC_P0N_OxidisedRoof","91634f","66494a",4,.58f,0,.32f,.92f);
        var soot=M("MC_P0N_PlanGuard","596260","434a48",3,.62f,0,.22f,1f);
        var slate=M("MC_P0N_GraphiteFelt","696e65","565c53",3,.64f,0,.24f,.97f);
        var mica=M("MC_P0N_DayPaintedPane","849b9c","54696e",2,.60f,0,.32f,.85f);
        var walkCard=M("MC_P0N_StreetSurface","a09787","706f66",1,.55f,0,.17f,.64f);
        var walkRest=M("MC_P0N_ForecourtReturn","8d9081","6c726a",1,.55f,0,.19f,.69f);
        var window=M("MC_P0N_PaperThatCatchesSun","d5c6a2","9da59a",2,.58f,0,.37f,.9f);
        foreach(var m in new[]{ink,board,rim,warm,umber,roof,soot,slate,mica,window,walkCard,walkRest}){m.SetFloat("_HandFinish",.83f);EditorUtility.SetDirty(m);}
        GameObject B(string n,Transform p,Vector3 at,Vector3 s,Material m)=>V(n,p,at,s,m,true);
        void Quiet(string n,Transform p,Vector3 at,Vector3 s,Material m)=>NoShadow(B(n,p,at,s,m));
        void Paint(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
        void Slope(string n,Transform parent,float x0,float x1,float z0,float z1,float y0,float y1,float t,Material m){
            var o=B(n,parent,P((x0+x1)*.5f,(y0+y1)*.5f,(z0+z1)*.5f),P(x1-x0,t,Mathf.Sqrt(Mathf.Pow(z1-z0,2)+Mathf.Pow(y1-y0,2))),m);
            o.transform.rotation=Quaternion.Euler(-Mathf.Atan2(y1-y0,z1-z0)*Mathf.Rad2Deg,0,0);
        }

        // Strip the repetitive slat ceiling without moving the old supports or the original door.
        // The deeper wing is attached to the north wall; the open south side still receives window light.
        var oldCanopy=city.GetComponentsInChildren<Transform>(true).Single(x=>x.name.StartsWith("P0L Shallow loading canopy"));
        foreach(var r in oldCanopy.GetComponentsInChildren<MeshRenderer>()){
            if(!r.name.StartsWith("Short binder-wood")&&!r.name.StartsWith("Dark knees"))r.enabled=false;
        }
        // One single plane with a step on its south edge, not two unsupported, disconnected shelves.
        // A rectangular open skylight is bounded by continuous structural beams on all four sides.
        float Y(float z)=>2.93f+(z-29.48f)*.114f;
        Slope("North long lap of a single timber eave",front,82.93f,86.56f,33.42f,34.58f,Y(33.42f),Y(34.58f),.130f,board);
        Slope("South long lap of a single timber eave",front,84.07f,86.56f,29.45f,32.02f,Y(29.45f),Y(32.02f),.139f,umber);
        Slope("Bridge-facing transverse header around open skylight",front,84.065f,84.39f,31.99f,33.44f,Y(31.99f),Y(33.44f),.146f,umber);
        Slope("Portal-end transverse header around open skylight",front,85.58f,86.56f,31.99f,33.44f,Y(31.99f),Y(33.44f),.139f,umber);
        Slope("One continuous plywood face under the structural step",front,84.024f,84.115f,29.42f,33.47f,Y(29.42f)-.045f,Y(33.47f)-.045f,.111f,rim);
        Slope("Weather edge where timber already meets the north facade",front,82.885f,82.986f,33.37f,34.61f,Y(33.37f)-.030f,Y(34.61f)-.030f,.115f,rim);
        foreach(var x in new[]{84.14f,86.42f})
             Rod("Real cantilever reaches from the existing north wall",front,P(x,Y(29.44f)-.105f,29.44f),P(x,Y(34.61f)-.105f,34.61f),.089f,ink);
        foreach(float z in new[]{32.02f,33.42f}){
             Rod("Skylight rim runs unbroken to timber headers",front,P(84.105f,Y(z)-.091f,z),P(86.56f,Y(z)-.091f,z),.071f,umber);
        }
        Rod("Near wing knee already framed by the solid building",front,P(83.00f,2.46f,34.60f),P(83.00f,Y(33.49f)-.105f,33.49f),.109f,umber);

        // Q05 has solid construction at these positions. Keep the originals' physics and use their
        // own footprint for the new visible paper buildings. None of the rebates is a route.
        foreach(int index in new[]{0,1,2,3,4}){
            var q=old.Single(r=>r.name.EndsWith("Q05_AcrylicPane"+index));var b=q.bounds;
            var g=Group("Continuous lapped card jacket on existing Q05 bay "+index,deep,9);
            Paint(q,index is 0 or 3?ink:index==2?warm:board);
            float z=b.min.z-.026f, x=b.center.x, length=b.size.x;
            bool isHero=index==2;
            if(isHero)Paint(q,board);
            B("Built-up recessed foot",g,P(x,.251f,z),P(length,.392f,.190f),index==2?umber:ink);
            B("Cut-hand cornice continuous through the real board",g,P(x,b.max.y-.14f,z-.035f),P(length+.092f,.182f,.24f),index==2?rim:umber);
            // Taller than a person; this reads as upper glazing, not an alternative exit.
            for(int k=0;k<(length>4?3:2);k++){
               int count=length>4?3:2;
               float wx=Mathf.Lerp(b.min.x+.09f,b.max.x-.09f,(k+.5f)/count);
               float h=isHero?1.23f:.98f+(k%2)*.20f;
               float yy=b.max.y-.80f-h*.50f;
               float ww=(length-.24f)/count*.65f;
               B("Deep rectangular paper pocket on wall "+k,g,P(wx,yy,z-.069f),P(ww+.075f,h+.089f,.217f),isHero?umber:ink);
               Quiet("Backed waxed daylight pane "+k,g,P(wx,yy,z-.185f),P(ww-.064f,h-.064f,.018f),isHero&&k==0?window:mica);
               B("Wide wooden frame bevel "+k,g,P(wx,yy-h*.523f,z-.19f),P(ww+.164f,.102f,.20f),isHero?rim:umber);
               Quiet("Mullion cut on the actual pane "+k,g,P(wx,yy,z-.202f),P(.056f,h-.05f,.026f),isHero?umber:ink);
            }
            // Strongest cross-section is exposed end-on along the player's real aisle.
            B("Exposed folded cheek along the normal eastward sightline",g,P(b.min.x+.034f,b.max.y*.496f,b.center.z),P(.090f,b.max.y*.992f,.214f),index==2?ink:umber);
            B("Shallow independent eave with a real return thickness",g,P(x+.015f,b.max.y-.012f,b.center.z+.12f),P(length+.194f,.221f,.723f),isHero?roof:ink);
            if(index==0){
                B("Short loft cap catches daylight on one side only",g,P(x+.12f,b.max.y+.23f,b.center.z+.31f),P(length*.69f,.26f,.655f),isHero?roof:board);
            }
        }
        // The old south background was an arbitrary screen. Give this deep physical mass a distinctive
        // paired roof silhouette and a pale upper workshop's recessed windows; no path-facing obstacles.
        var blk=old.Single(r=>r.name.EndsWith("Q04_ForegroundCutout1"));var bb=blk.bounds;
        Paint(blk,board);
        float e=bb.max.y, zs=bb.max.z, zm=bb.center.z, xx=bb.center.x;
        Slope("South paper workshop roof facing the bridge sunlight",deep,bb.min.x-.10f,bb.max.x+.156f,bb.min.z-.103f,zm,e+.08f,e+1.09f,.151f,roof);
        Slope("South paper workshop roof facing the covered lane",deep,bb.min.x-.10f,bb.max.x+.156f,zm,zs+.14f,e+1.088f,e+.077f,.150f,ink);
        // Existing block has a finished west cheek; a solid triangular folded end fits the two real roof panels.
        var gable=new GameObject("West end of the workshop is genuinely closed");gable.transform.SetParent(deep,true);gable.layer=9;
        gable.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0N_SouthRoofGable",
            new List<Vector3>{P(bb.min.x-.026f,e-.014f,bb.min.z),P(bb.min.x-.026f,e-.014f,zs),P(bb.min.x-.026f,e+1.075f,zm)},
            new List<int>{0,1,2});
        gable.AddComponent<MeshRenderer>().sharedMaterial=warm;
        Rod("Long ridge made from a folded lip",deep,P(bb.min.x-.085f,e+1.09f,zm),P(bb.max.x+.12f,e+1.09f,zm),.075f,umber);

        foreach(var r in old.Where(r=>r.name.Contains("_Q05_SectionA_Installed_T")))Paint(r,umber);
        foreach(var r in old.Where(r=>r.name.Contains("_Q05_SectionA_Installed_")&&!r.name.Contains("_T")))Paint(r,ink);
        // Sloped wooden cheek attached below the existing full flight, stops at the already-installed landing.
        foreach(var z in new[]{31.948f,33.652f}){
           var f=B("Rectangular timber stringer seats each real tread",deep,P(97.01f,1.601f,z),P(6.69f,.198f,.125f),z<32?umber:ink);
           f.transform.rotation=Quaternion.Euler(0,0,28.18f);
        }

        // Broad cuts across the existing solid forecourt have shallow actual joints rather than a
        // high-frequency marks on otherwise featureless floor. The full width remains walkable.
        var floor=old.Single(r=>r.name.EndsWith("_S14_Foyer"));
        Paint(floor,walkRest);
        foreach(var block in new[]{(91.055f,94.97f),(95.003f,98.53f),(98.56f,102.13f),(102.16f,108.965f)}){
           float x=(block.Item1+block.Item2)*.5f,w=block.Item2-block.Item1;
           Quiet("Expansive cut-card slab with a real dark joint in the original court",
                 deep,P(x,.0035f,34.08f),P(w,.008f,9.99f),walkCard);
        }

        // Far city sits behind Q05 on its own ground; dark floor edge shows where the finished playable area ends.
        // As the player emerges, the upper panes are revealed above the foreground roof by real parallax.
        B("Rear city block base actually rests on the display board",far,P(113.30f,-1.15f,33.44f),P(8.55f,2.38f,12.55f),ink);
        B("Retaining wall and raised planted terrace",far,P(112.87f,.87f,32.38f),P(7.67f,1.83f,9.17f),board);
        B("Buff paper wall laid up in front of the workbench storage",far,P(113.06f,3.81f,32.35f),P(3.792f,4.14f,8.59f),warm);
        foreach(var segment in new[]{(29.0f,30.42f),(31.82f,36.64f)})
            B("Cream shoulder wood grounds the deep open work-bay",far,P(110.59f,4.59f,(segment.Item1+segment.Item2)*.5f),P(.86f,2.564f,segment.Item2-segment.Item1),warm);
        B("Raised room floor true connection below the open bay",far,P(110.59f,3.16f,32.33f),P(1.40f,.343f,8.57f),warm);
        // Purposefully asymmetric glazing: large upper daylight bay and a connected shallow north wing.
        B("Pavilion floor bracket conforms to the real cornice",far,P(109.69f,3.259f,31.27f),P(.98f,.199f,5.82f),umber);

        foreach(int i in new[]{0,1,2}){
           var z=29.74f+i*1.39f;
           if(i==1)continue;
           B("Side panes are fixed, central bay is a real shaded recess "+i,far,P(109.984f,4.38f,z),P(.462f,2.00f,1.31f),ink);
           B("Recessed east courtyard's daylit paper "+i,far,P(109.727f,4.437f,z),P(.061f,1.50f,1.20f),mica);
           B("Lower shaded rail repeats once between real panes "+i,far,P(109.674f,4.051f,z),P(.092f,.054f,1.19f),umber);
        }
        foreach(var z in new[]{29.061f,30.435f,31.825f,33.213f})
           B("Stained folded structural mullion",far,P(109.662f,4.401f,z),P(.099f,1.88f,.095f),rim);
        B("Permanent low timber front of the raised open workshop",far,P(109.70f,3.51f,31.135f),P(.192f,.564f,1.278f),umber);
        B("Clear backing for the deeply set workbench scale drawing",far,P(111.13f,4.267f,31.126f),P(.091f,1.08f,1.10f),ink);
        var workPaper=B("One folded drawing sheet on the lit rear shelf",far,P(110.999f,4.295f,31.11f),P(.112f,.635f,.846f),window);
        workPaper.transform.Rotate(Vector3.up,-7.8f);
        B("Real shelf under the paper with more than a metre of recess",far,P(110.59f,3.88f,31.12f),P(1.42f,.093f,1.286f),umber);
        B("Top oak beam sits on both masonry shoulders",far,P(109.723f,5.555f,31.18f),P(.726f,.248f,5.49f),umber);
        Slope("Oxide shed roof folds towards the low wing",far,109.19f,115.083f,27.79f,32.31f,5.87f,7.33f,.197f,roof);
        Slope("Pavilion's narrow upper roof",far,109.19f,115.09f,32.30f,36.99f,7.33f,5.85f,.178f,ink);
        var farG=new GameObject("Workshop pitched west end carved wood");farG.layer=9;farG.transform.SetParent(far,true);
        farG.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0N_FarRoofGable",new List<Vector3>{P(109.34f,5.79f,28f),P(109.34f,5.79f,36.83f),P(109.34f,7.26f,32.31f)},new List<int>{0,1,2});
        farG.AddComponent<MeshRenderer>().sharedMaterial=warm;
        B("North wall of the small workshop pavilion",far,P(115.10f,2.68f,37.69f),P(7.30f,5.14f,4.36f),board);
        Slope("A subordinate tiled side roof",far,111.28f,119.0f,35.35f,40.02f,5.38f,4.91f,.151f,ink);

        // One offset daylight lantern, fixed to framing and readable as a built room rather than a sign.
        B("High daylight lantern borrows light on the sunward slope",far,P(111.43f,7.125f,30.82f),P(2.78f,.822f,3.21f),umber);
        B("Lantern front lit by the workshop window",far,P(110.009f,7.174f,30.82f),P(.079f,.566f,2.96f),window);
        foreach(float z in new[]{29.38f,30.78f,32.30f})
           B("Glazing fixed into the cut upper deck",far,P(109.955f,7.168f,z),P(.096f,.714f,.078f),umber);
        Slope("Thin folded zinc cap meets three framed panes",far,109.93f,112.89f,29.09f,32.556f,7.578f,7.735f,.114f,ink);
        far.RotateAround(P(111.20f,0,32.20f),Vector3.up,11.5f);
        far.position+=P(-.30f,0,-2.26f);
        // Refinish the actual large display plinth, not a mat five metres under an opaque plinth.
        // The laminate remains readable at the miniature edge yet doesn't outshine the pencil and street.
        var plinth=old.Single(r=>r.name=="East city plinth deliberately begins beyond the pencil cut");
        var pb=plinth.bounds;
        Paint(plinth,soot);
        float surface=pb.max.y;
        foreach(var seg in new[]{(pb.min.z+.019f,25.69f),(36.295f,pb.max.z-.029f)}){
            float mid=(seg.Item1+seg.Item2)*.5f,len=seg.Item2-seg.Item1;
            B("Oil-darkened plinth true finger seam",presentation,P(pb.min.x-.004f,surface-.595f,mid),P(.030f,.056f,len),umber);
            B("Clipped card cover sits on the existing presentation board",presentation,
                P((pb.min.x+pb.max.x)*.50f,surface+.010f,mid),P(pb.size.x-.034f,.023f,len),slate);
        }
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
           if(!r.sharedMaterial||r.sharedMaterial.name.StartsWith("Default"))throw new Exception("P0N unpainted model part.");
           GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic);
        }
        if(PhysicsMark(new[]{studio,city})!=fingerprint)throw new Exception("P0N changed collision.");
        if(sky!=rig.daySky||rig.daySky!=rig.duskSky||
           string.Join(";",rig.lights.Select(m=>$"{m.source.name}/{m.day:R}/{m.dusk:R}/{m.source.color}/{m.source.transform.rotation}"))!=lights)
           throw new Exception("P0N altered the established daylight rig.");
        File.WriteAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","P0N_Street.txt"),
           $"{root.GetComponentsInChildren<MeshRenderer>().Length} in-scene daylit construction surfaces; {fingerprint.Split(';').Length} original collider records exactly unchanged. Daylight lighting, lamps, puzzle, camera, and floor-level support unchanged. New permanent upper glazing is not a portal.\n");
        AssetDatabase.SaveAssets();
    }
}
