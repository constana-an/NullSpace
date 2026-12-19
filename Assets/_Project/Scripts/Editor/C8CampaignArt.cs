using System.Collections.Generic;
using System.Linq;
using NullSpace.Playtests;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        C8ArtLibrary art;
        readonly Dictionary<Vector3,Mesh> profiles = new();

        void DressCampaign(C8Courtyard court, Camera player, Light sun)
        {
            art = new C8ArtLibrary();
            try
            {
                RenderSettings.skybox = art.Surface("MorningSky");
                RenderSettings.sun = sun;
                C8Look.Apply(sun,yard);
                sun.shadowBias = .23f;
                sun.shadowNormalBias = .27f;
                var shade=yard.gameObject.AddComponent<C8ContactShade>();
                shade.viewer=player;
                // Only the walking view needs edge filtering. Framing and reflection
                // cameras can change discontinuously and feed the main view.
                var view=player.GetUniversalAdditionalCameraData();
                view.renderPostProcessing=true;
                view.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
                if (PrefabUtility.IsPartOfPrefabInstance(view))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                player.clearFlags = CameraClearFlags.Skybox;
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                foreach (var c in yard.GetComponentsInChildren<Camera>(true))
                    if (c.orthographic)
                    {
                        c.cullingMask &= ~(1<<1);
                        c.backgroundColor = new Color(.14f,.21f,.24f);
                    }

                var previews = new HashSet<Transform>();
                foreach (var w in yard.GetComponentsInChildren<C8Window>())
                    foreach (var o in w.HasOptions ? w.crops : new[]{w.bridge,w.stairs})
                        previews.Add(o.preview.transform);
                // Work on the old renderers only. Collision, source transforms and the preview
                // roots remain owned by the original generator and C8Window.
                foreach (var leaf in yard.Find("RainGate").GetComponentsInChildren<Transform>(true)
                    .Where(t=>t.name.StartsWith("Source_Leaf")).ToArray())
                    Object.DestroyImmediate(leaf.gameObject);
                foreach (var r in yard.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name=="RainCourt") continue;
                    var p = r.transform.parent;
                    bool preview = false;
                    while (p && p!=yard)
                    {
                        if (previews.Contains(p)) { preview=true; break; }
                        p=p.parent;
                    }
                    if (preview)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                        continue;
                    }
                    FinishMember(r);
                }
                RainAndBamboo(court);
                BeyondCourt(court);
                if (P32Light) art.Surface("GardenCraft").SetFloat("_P32Light",1);
                DressModelLake(court.model.crops[1].source.transform);
                DressModelLake(court.model.crops[1].solid.transform);
                DressModelLake(court.model.crops[2].solid.transform);
                MountainDetails(court);
                LakeDetails(court,previews);
                SummitDetails(court);
                var stone=ReturnPassage();
                // Round 2: the stair body for both copies of the borrowed pavilion (source on the podium, loaned solid).
                foreach (var t in new[]{court.pavilion.crops[0].source.transform,court.pavilion.crops[0].solid.transform})
                    R2Blockout(art.Place(t,"PavStair",Vector3.zero,split:true));
                shade.material=new C8GardenBounce().Bake(yard,sun,art.Surface("ContactShade"),art.PassageMasses);
                PaveBanks(stone);
                BatchGalleryPosts();
                BatchJoinery(previews);
                FitMechanisms(court);
                // The bake needs the individual posts and shutters, not the
                // bounding box of the whole facade. Batch only after baking.
                foreach (var path in new[]{"NightGarden","NightReflection/NightGarden(Clone)"})
                {
                    var frame=yard.Find(path+"/Hall frame");
                    JoinDetails(frame);
                    foreach (Transform part in frame)
                    {
                        part.gameObject.layer=1;
                        if (path.StartsWith("NightReflection"))
                            part.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
                    }
                }
            }
            finally { art.Finish(); }
        }

        // From the return landing both bridges, the dial, and the bank are
        // in view together. Combine only the repeated chamfered members of
        // one assembly, after baking. Its pivot, render layer and visibility
        // switch still belong to that assembly. Leave markers and colliders alone.
        void BatchJoinery(HashSet<Transform> previews)
        {
            var members=profiles.Values.ToHashSet();
            bool Eligible(MeshRenderer r)
            {
                var t=r.transform;
                if (t.childCount!=0 || !r.enabled || !t.gameObject.activeSelf) return false;
                if (t.parent.name=="Geometry")
                {
                    if (r.name is not ("Bar" or "Rail" or "Post" or "Segment" or "Diamond" or
                        "Slat" or "RainPost" or "StoneSill" or "Rim" or "Seam" or "Pier")) return false;
                }
                else if (t.parent.name is not ("Source_Bridge" or "Source_LakeBridge") ||
                         r.name is not ("bronze" or "timber" or "stone")) return false;
                for (var root=t.parent;root && root!=yard;root=root.parent)
                    if (previews.Contains(root)) return false;
                var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                // The smaller dial uses plain blocks for its brass rim.
                return members.Contains(mesh) || (r.name=="Segment" && mesh.isReadable);
            }

            var groups=yard.GetComponentsInChildren<MeshRenderer>(true).Where(Eligible)
                .GroupBy(r=>(r.transform.parent,r.name,r.sharedMaterial,r.gameObject.layer,
                             r.shadowCastingMode,r.receiveShadows)).ToArray();
            foreach (var group in groups)
            {
                if (group.Count()<3) continue;
                var key=group.Key;
                var renderer=CombineMembers(key.parent,key.name,group,key.sharedMaterial);
                renderer.gameObject.layer=key.layer;
                renderer.shadowCastingMode=key.shadowCastingMode;
                renderer.receiveShadows=key.receiveShadows;
            }
        }

        // The P32 sample can be generated in isolation as composition-only
        // (1), light and finishes only (2), or combined (default; 3).
        // No runtime flags and no changes to other scenes/checkpoint data.
        static int P32Look => int.TryParse(System.Environment.GetEnvironmentVariable("NULLSPACE_C8_P32_PASS"),
            out var bits) ? bits & 3 : 3;
        static bool P32Composition => (P32Look & 1) != 0;
        static bool P32Light => (P32Look & 2) != 0;

        Material ReturnPassage()
        {
            // Only replace the visual siblings. The support planes, the
            // shutter trigger and the axis remain owned by BuildGarden.
            var geometry=yard.Find("Geometry");
            foreach (var r in geometry.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name is "Hall" or "GalleryRib" or "East" or "EastTurn" or "Rear" or "BackLane" or "RearSide" or "Partition" ||
                    r.name=="Cheek" && r.transform.localPosition.x>106)
                    Object.DestroyImmediate(r.gameObject);
            }

            var flags=PassageStone();
            if (P32Light) flags.SetFloat("_P32Light",1);
            ReturnGallery(flags);
            foreach (var group in new[]{"PineHall","CloudLanding","StudyWalk","SlidingLeaf"})
            {
                var parent=group=="SlidingLeaf" ? yard.Find("Shortcut") : yard;
                var batch=art.Place(parent,group,Vector3.zero,split:true);
                if(group=="StudyWalk")
                {
                    Object.DestroyImmediate(batch.Find("SM_C8_P6_StudyWalk_silk").gameObject);
                    var entryScreen=Install(scenery,Craft("Study lights and sill",j=>j.StudyScreens()),backdrop:true);
                    if(P32Light)
                    {
                        // Only the existing return solids receive this
                        // variant. Preserve names consumed by the indirect bake.
                        void BendFinish(MeshRenderer renderer)
                        {
                            var material=new Material(renderer.sharedMaterial){name=renderer.sharedMaterial.name};
                            material.EnableKeyword("_C8_RETURN_BEND");
                            renderer.sharedMaterial=material;
                        }
                        BendFinish(batch.Find("SM_C8_P6_StudyWalk_Limewash").GetComponent<MeshRenderer>());
                        BendFinish(entryScreen.GetComponent<MeshRenderer>());
                    }
                }
                if(group=="SlidingLeaf" && P32Light)
                {
                    // Use the original moving paper slab. Its frame, parent,
                    // collider, and open-state logic are unchanged.
                    var paper=parent.Find("Geometry/Leaf").GetComponent<MeshRenderer>();
                    var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/GardenP5/Study.shader");
                    var sheath=new Material(shader) {name="H shutter / paper from behind"};
                    sheath.SetFloat("_Finish",9);
                    sheath.SetTexture("_GardenGrid",art.Surface("GardenCraft").GetTexture("_GardenGrid"));
                    paper.sharedMaterial=sheath;
                }
                // Keep the new architecture out of the orthographic puzzle views.
                foreach (Transform part in batch)
                {
                    part.gameObject.layer=1;
                    if (part.name.EndsWith("_stone")) part.GetComponent<MeshRenderer>().sharedMaterial=flags;
                }
            }

            // P8 (approved 2026-12-17, P8_Review.md): the door hood at the study lane and the furnished study.
            // StudyFurnish receives colliders from C8PropCollision; StudyDress stays soft or overhead.
            // BambooWall/BambooFoot (P8 §3) dress the retaining wall where stair B lands; visual only.
            foreach (var group in new[]{"StudyDress","StudyFurnish","BambooWall","BambooFoot"})
            {
                var batch=art.Place(yard,group,Vector3.zero,split:true);
                foreach (Transform part in batch) part.gameObject.layer=1;
            }
            // P8 round 2, 还亭登塔 (P8_R2_Pavilion.md): dressed podium under the source pavilion, ashlar shaft under the
            // return terrace, and the stair body for every copy of the borrowed pavilion. Visual only; the colliders,
            // the hanging panel and the ramp are untouched.
            // 夜园门墙 / 镜湖广场 (P8_R2_Night.md): NightGate dresses the pier where stair F lands and the two lamp posts;
            // IslandCourt inlays the kerb band and the mirror-lake medallion over the island flags.
            foreach (var group in new[]{"PavPodium","PavShaft","NightGate","IslandCourt","GorgePierD","GorgePierGate"})
            {
                var batch=art.Place(yard,group,Vector3.zero,split:true);
                foreach (Transform part in batch) part.gameObject.layer=1;
                R2Blockout(batch);
            }
            // P8 round 3 (P8_R3.md): lettered board and two eave lanterns at the tower door; visual only.
            foreach (Transform part in art.Place(yard,"TowerFront",Vector3.zero,split:true))
                part.gameObject.layer=1;
            // Round 3 blockouts (relief in the bamboo stair bay, corridor panels) only while awaiting approval.
            if (System.Environment.GetEnvironmentVariable("NULLSPACE_C8_R3_BLOCKOUT")=="1")
            {
                var clay=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GardenM2/clay.mat");
                // The 12 mm relief would vanish in clay on the bluestone; show its layout in limewash.
                foreach (var group in new[]{"BambooRelief","CorridorPanels"})
                foreach (Transform part in art.Place(yard,group,Vector3.zero,split:true))
                {
                    part.gameObject.layer=1;
                    part.GetComponent<MeshRenderer>().sharedMaterial=group=="BambooRelief" ? art.Surface("Limewash") : clay;
                }
            }
            var podium=yard.Find("Geometry/PavilionBase");
            if (podium && !podium.GetComponent<Collider>())
            {
                Object.DestroyImmediate(podium.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(podium.GetComponent<MeshFilter>());
            }

            foreach (var center in art.StudyLights)
            {
                var lamp=Group("Study lantern",yard);
                lamp.localPosition=center;
                var light=lamp.gameObject.AddComponent<Light>();
                light.type=LightType.Point;
                light.color=new(1,.72f,.43f);
                light.intensity=(center.z>15 ? 1.6f : 1.3f)*C8Look.Lantern;
                light.range=(center.z>15 ? 5.5f : 4.5f)*C8Look.LanternRange;
                light.shadows=LightShadows.None;
            }

            foreach (var center in art.PassageLights)
            {
                var lamp=Group("Passage lantern",yard);
                lamp.localPosition=center;
                var light=lamp.gameObject.AddComponent<Light>();
                light.type=LightType.Point;
                light.color=new(1,.72f,.43f);
                light.intensity=1.54f*C8Look.Lantern;
                light.range=3.25f*C8Look.LanternRange;
                light.shadows=LightShadows.None;
            }
            return flags;
        }

        // Small chamfers catch grazing light. UV0 follows the physical length of each face
        // so long runs of paving share the same texel density as the stair treads.
        Mesh Profile(Vector3 size)
        {
            if (profiles.TryGetValue(size,out var cached)) return cached;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            var half = size*.5f;
            var bevel = Mathf.Min(.013f,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.19f);
            var inner = half - Vector3.one*bevel;
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool tri=false)
            {
                int start=vertices.Count;
                bool flip=Vector3.Dot(Vector3.Cross(b-a,c-a),a)<0;
                var u=(b-a).normalized;
                var v=Vector3.Cross(Vector3.Cross(u,c-a),u).normalized;
                foreach(var point in tri ? new[]{a,b,c} : new[]{a,b,c,d})
                {
                    vertices.Add(new(point.x/size.x,point.y/size.y,point.z/size.z));
                    uv.Add(new Vector2(Vector3.Dot(u,point),Vector3.Dot(v,point))*.56f);
                }
                void Triangle(int i,int j)
                {
                    indices.Add(start);
                    indices.Add(start+(flip?j:i));
                    indices.Add(start+(flip?i:j));
                }
                Triangle(1,2);
                if (!tri) Triangle(2,3);
            }
            var axes = new[]{Vector3.right,Vector3.up,Vector3.forward};
            var signs = new[]{-1,1};
            for (int i=0;i<3;i++)
            foreach (int sign in signs)
            {
                int j=(i+1)%3,k=(i+2)%3;
                var n=axes[i]*sign;
                var center=n*half[i];
                var u=axes[j]*inner[j];
                var v=axes[k]*inner[k];
                Face(center-u-v,center+u-v,center+u+v,center-u+v);
                foreach (int side in signs)
                {
                    var a=center+side*u;
                    var b=n*inner[i]+axes[j]*side*half[j];
                    Face(a-v,a+v,b+v,b-v);
                }
            }
            foreach (int x in signs)
            foreach (int y in signs)
            foreach (int z in signs)
            {
                var p=Vector3.Scale(inner,new(x,y,z));
                Face(p+Vector3.right*(bevel*x),p+Vector3.up*(bevel*y),p+Vector3.forward*(bevel*z),default,true);
            }
            var m = new Mesh { name="C8 joinery "+size };
            m.SetVertices(vertices);
            m.SetUVs(0,uv);
            m.SetTriangles(indices,0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            profiles.Add(size,m);
            return m;
        }

        void Member(Transform root, string tone, Vector3 at, Vector3 size, float angle=0, bool backdrop=false)
        {
            var t=Group(tone,root);
            t.SetLocalPositionAndRotation(at,Quaternion.Euler(0,0,angle));
            t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Profile(size);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=art.Surface(tone);
            if (backdrop) t.gameObject.layer=1;
        }

        void FinishMember(MeshRenderer r)
        {
            var t=r.transform;
            var parent=t.parent;
            var family=parent.parent.name;
            if (t.IsChildOf(yard.Find("Source_Stone/Source_Passage")) &&
                !t.IsChildOf(yard.Find("Source_Stone/Source_Passage/Source_Leaf")))
            {
                Object.DestroyImmediate(r.gameObject);
                return;
            }
            bool main=parent.parent==yard;
            var id=r.name;
            if (family=="Source_Stone" && id=="Plinth" || family is "SmallMoon" or "Grove" or "Ridge" or "RainGate" or "BentPine" or "Overhang" ||
                family.StartsWith("ModelCorridor") && id is "Pine" or "Limb" or "Ridge" ||
                main && id is "Mist" or "Crag" or "Ripple" or "Glint" or "Floor" or "Window" or "Light" or
                    "Roof" or "Tip" or "Finial" or "Plinth" or "I02 apron 3" or "Desk" or "Tray" or "RidgeCap" or "Wing" or "WingTip" ||
                family is "GalleryMoon" or "MoonDial" && id=="Segment" ||
                family.StartsWith("Lattice_") && id=="Key" ||
                family.StartsWith("Source_Stone") && id is "Cap" or "Crest" or "Shoulder" or "Flank" or "Foot")
            {
                Object.DestroyImmediate(r.gameObject);
                return;
            }
            string tone = id switch {
                "Lamina" => "jadeleaf", "Vein" or "Rib" => "rib",
                "Cheek" when !main => "karst",
                "Water" or "Pool" => "Shallows",
                "Screen" when main => "Limewash",
                "StudyWall" or "WestWing" or "Cheek" or "RearWall" or "RearSide" or "Partition" or "Backing" => "Limewash",
                "Roof" or "Soffit" or "GalleryRoof" or "StudyRoof" or "Eave" or "Ceiling" or "Ridge" or "Cap" or "Crown" => "tile",
                "House" or "Buttress" or "WestShore" or "DayWall" or "PavilionBase" or "Quay" or "Parapet" or "Pedestal" or "Base" => "masonry",
                "Groove" or "Walk" or "Deck" or "Ramp" => "stone",
                "LakeBed" or "ArchBacking" => "blue",
                "StairStop" => "LandscapeScreen",
                "NightSky" => "Twilight",
                "NightCourt" or "NightPath" => "paver",
                "Light" or "Moon" or "Tip" => "paper",
                "Diamond" or "Lip" or "Slip" or "Edge" or "Rim" or "Seam" or "Key" or "ScreenMark" or "Segment" or "Hand" => "bronze",
                "Notch" or "Chip" or "Pointer" or "Seal" or "Mark" => "signal",
                "Post" or "RainPost" or "Gatepost" or "Column" or "Pier" => "lacquer",
                "HangingPanel" or "Leaf" => "silk",
                "Rock" or "Vault" or "Plinth" or "Cornice" or "StoneSill" => "stone",
                "Panel" or "Axis" => "tile",
                "Lake" or "Rill" or "Watermark" => "lakelet",
                _ when id.StartsWith("Tread_") || r.sharedMaterial==floor => "paver",
                _ => "timber"
            };
            if (id=="Rain" || family.StartsWith("Selected_") || family=="CropEdge" || family=="Frame")
            {
                r.shadowCastingMode=ShadowCastingMode.Off;
                return;
            }
            r.sharedMaterial=art.Surface(tone);
            if (family is "Lattice_C" or "Lattice_D" && id is "Notch" or "Jamb")
            {
                var pos=t.localPosition;
                pos.x*=1.17f;
                t.localPosition=pos;
            }
            // Set the masonry back behind the carved panels. Only the renderer
            // moves. The trim and sill stay behind the original x=91.8 face.
            if (id=="House" && main)
            {
                t.localPosition+=Vector3.right*.085f;
                t.localScale-=Vector3.right*.17f;
            }
            if (id=="ArchBacking" && family=="NightReflection")
            {
                // Fit the inset inside the mirrored ring, including from the west bank.
                t.localPosition=new(74.4f,5.04f,0);
                t.localRotation=Quaternion.Euler(0,0,90);
                var disk=Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                var extent=disk.bounds.extents;
                t.localScale=new(1.34f/extent.x,.024f/extent.y,1.34f/extent.z);
                t.GetComponent<MeshFilter>().sharedMesh=disk;
            }
            else if (t.localScale.magnitude>.26f) t.GetComponent<MeshFilter>().sharedMesh=Profile(t.localScale);
            if (main && id is "Eave" or "StudyRoof" or "GalleryRoof" or "High" or "Turn" or
                "Balustrade" or "RainPost" or "Slat" or "Passage" or "Bay" or "Rail" ||
                family=="Incline") r.gameObject.layer=1;
            if (family=="NightReflection" || t.IsChildOf(yard.Find("NightReflection")))
                r.shadowCastingMode=ShadowCastingMode.Off;
        }

        // Blockout review only (NULLSPACE_C8_R2_BLOCKOUT=1): show round-2 pieces in one clay tone.
        void R2Blockout(Transform batch)
        {
            if (System.Environment.GetEnvironmentVariable("NULLSPACE_C8_R2_BLOCKOUT")!="1") return;
            var clay=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GardenM2/clay.mat");
            foreach (var r in batch.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=clay;
        }

        void Plant(string piece, Vector3 at, float size=1, float yaw=0)
        {
            if (piece=="Plum") { BlossomTree(at,size,yaw); return; }
            if (piece=="Willow") { Willow(yard,at,size,yaw,Mathf.RoundToInt(at.x*11+at.z*5),true); return; }
            art.Place(yard,piece,at,scale:Vector3.one*size,yaw:yaw,split:true,vista:true);
        }

        void Eaves(Transform parent, Vector3 at, float length, float width, float height=1, float yaw=0)
        {
            art.Place(parent,"Roof",at,scale:new(length/5,height,width/2.8f),yaw:yaw,split:true,vista:true);
        }

        void RainAndBamboo(C8Courtyard court)
        {
            var entry=yard.Find("RainGate");
            Install(entry,Craft("Gate shoes and brackets",j=>j.RainFootings()),backdrop:true);
            var steps=Craft("Borrowed stair ends",j=>j.StairEnds(data.steps,data.run/data.steps,data.rise/data.steps));
            foreach(var part in new[]{court.window.stairs.source,court.window.stairs.solid,court.secondWindow.stairs.solid})
            {
                foreach(var r in part.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.name.StartsWith("Tread_")) Object.DestroyImmediate(r.gameObject);
                // Set the drawn stringer below the rear edge of the flags.
                // The collision ramp remains tangent to the top landing.
                part.transform.Find("Geometry/Spine").localPosition-=Vector3.up*.044f;
                Install(part.transform,steps);
            }
            Vector3 gate=new(-21,0,-16);
            foreach (var group in new[]{"Garden","Carved","Rain"})
                art.Place(entry,group,Vector3.zero,gate,select:n=>n.Contains("A01_"));
            Eaves(entry,new(0,3.2f,0),5,2.8f);
            foreach (int s in new[]{-1,1})
            {
                var wing=new Vector3(s*4.34f,1.46f,0);
                var size=new Vector3(5.18f,2.92f,.32f);
                Member(entry,"Limewash",wing,size);
                Box(entry,"Gate wing",wing,size,null);
                Member(entry,"masonry",new(s*4.34f,.17f,0),new(5.2f,.34f,.38f));
                Eaves(entry,new(s*4.62f,2.91f,0),5.62f,.72f,.29f);
            }
            art.Place(entry,"Garden",Vector3.zero,gate,select:n=>n.Contains("A04_")||n.Contains("A05_"));
            art.Place(entry,"Fronds",Vector3.zero,gate,select:n=>n.Contains("A04_"));
            art.Place(entry,"Rain",Vector3.zero,gate,select:n=>n.Contains("A04_"));
            foreach (var w in yard.GetComponentsInChildren<C8Window>())
            {
                if (w.Id=="H") continue;
                var mount=yard.Find("Lattice_"+w.Id);
                float width=w.Id=="B"?3.9f:w.Id is "C" or "D"?3.05f:2.6f;
                var slider=art.Place(mount,"Slider",new(0,-1.31f,0),new(-21,0,-4),new(width/2.51f,1.06f,.67f),180);
                if(w.Id=="A")
                {
                    Object.DestroyImmediate(slider.Find("SM_C8_Proxy_B02_bronze").gameObject);
                    Install(slider,Craft("Octagonal slide",j=>j.SliderRim()),new(0,1.25f,0));
                }
                Eaves(mount,new(0,1.46f,0),width+.58f,.94f,.4f);
                foreach(int side in new[]{-1,1})
                    Member(mount,"bronze",new(0,side*1.18f,.092f),new(width,.036f,.045f));
            }
            art.Place(yard,"Bamboo",new(6.12f,-.26f,-18.3f),new(-18.5f,0,-9),new(2.69f,1.49f,1),
                select:n=>n.Contains("B03_"),vista:true);
            Member(yard,"masonry",new(4,-4.36f,-23),new(37,7,.3f),backdrop:true);
            Member(yard,"masonry",new(4,-3.34f,-15),new(25,5.3f,6),backdrop:true);
            // Ends under the rain court's east wall (x 22.7). It used to run on to x 26.5 and
            // hang as a loose sheet over the ravine (P8_R2_Canyon.md).
            Member(yard,"Shallows",new(4.2f,-.58f,-8),new(37.4f,.09f,10),backdrop:true);
            Plant("Bamboo",new(-6.52f,0,-2.47f),.91f);
            Plant("Bamboo",new(-7.1f,0,3.23f),1.12f,78);
            Plant("Bamboo",new(-9,0,2.68f),.85f,83);
            Plant("Grass",new(-5.35f,0,-2.65f));
            Plant("Plum",new(-3.1f,0,4.61f),1.05f);
            Plant("Willow",new(11.9f,-.46f,4.9f));
            Plant("Grass",new(13.91f,0,4.23f));
            Member(yard,"masonry",new(24,1.34f,0),new(7.95f,3.88f,5.86f),backdrop:true);
            foreach(int side in new[]{-1,1})
                Member(yard,"masonry",new(24,1.32f,side*3.64f),new(8.04f,4.23f,1.34f),backdrop:true);
            Plant("Bamboo",new(21.4f,3.58f,-3.57f),1.25f);
            Plant("Bamboo",new(23.3f,3.58f,-3.47f),.85f,173);
            for(int i=0;i<4;i++)
                Plant("Bamboo",new(20.3f+i*2,3.5f,3.77f),.95f+i*.1f,i*77);
            Plant("Grass",new(23.5f,3.6f,2.71f),.84f);
            Plant("Grass",new(23.2f,3.6f,-2.63f),.68f);
            // A and B share their original bridge, but each has its own borrowed span.
            void DressBridge(GameObject bridge,bool borrowed)
            {
                var tr=bridge.transform;
                if (borrowed) FitBridgeBays(tr);
                Eaves(tr,new(6.5f,3.4f,0),13.32f,3.2f,.88f);
                foreach(int s in new[]{-1,1})
                {
                    Member(tr,"bronze",new(6.5f,2.88f,s*1.15f),new(13,.053f,.22f));
                    Member(tr,"timber",new(6.5f,3.05f,s*1.15f),new(13,.28f,.22f));
                    if (borrowed) continue;
                    for(int i=0;i<6;i++)
                    {
                        float x=.25f+i*2.5f;
                        Member(tr,"stone",new(x,.14f,1.15f*s),new(.28f,.28f,.28f));
                        Member(tr,"bronze",new(x,.32f,1.15f*s),new(.24f,.074f,.24f));
                        Member(tr,"timber",new(x,2.78f,1.15f*s),new(.66f,.18f,.26f));
                    }
                }
            }
            DressBridge(court.window.bridge.source,false);
            DressBridge(court.window.bridge.solid,true);
            DressBridge(court.secondWindow.bridge.solid,true);
            DressBridge(court.crossing.bridge.source,false);
            DressBridge(court.crossing.bridge.solid,true);
        }
    }
}
