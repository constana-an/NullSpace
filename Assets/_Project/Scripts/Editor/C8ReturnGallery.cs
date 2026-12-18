using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // The two return stations are separate interaction targets. Their backs share
        // a sill and a rain cap. Nothing crosses the faces or the gap at hand height.
        void ReturnGallery(Material flags)
        {
            var front=Craft("Return station jambs",j=>j.StationFrame());
            foreach(var station in new[]{"TerraceBridge","TerraceStair","GatePavilion"})
                Install(scenery,front,yard.Find(station).localPosition,backdrop:true);
            var backs=Craft("Terrace screens",j=>j.ScreenBack());
            foreach (var station in new[]{"TerraceBridge","TerraceStair"})
                Install(scenery,backs,yard.Find(station).localPosition,backdrop:true);
            Install(scenery,backs,yard.Find("GatePavilion").localPosition+Vector3.forward*.095f,backdrop:true);
            Install(scenery,Craft("Pavilion abutment",j=>j.Abutment()),new(105,10.8f,1.42f),backdrop:true);
            Install(scenery,Craft("Moon stair wall",j=>j.MoonAbutment()),new(91.8f,3.6f,0),backdrop:true);
            Install(scenery,Craft("Terrace wall head",j=>j.WallHead()),new(94.35f,7.2f,2.92f),backdrop:true);
            Eaves(scenery,new(94.35f,10.68f,2.94f),3.42f,.97f,.35f);
            Install(scenery,Craft("Gallery portal",j=>j.Portal()),new(100,8,8),backdrop:true);

            GalleryPaving(flags);
            for(int i=0;i<3;i++)
                Install(scenery,Craft("Overlook "+i,j=>j.Overlook(i)),backdrop:true);
            // The entrance gallery has a single load-bearing post row. The
            // outer eave is cantilevered; keep the open side and handrail clear.
            Install(scenery,Craft("Rain gallery frame",j=>j.RainGallery()),backdrop:true);
            // The bamboo court face is the P8 Blender batch "BambooWall" (C8CampaignArt.ReturnPassage).
            // The shaft under the return terrace is the P8 Blender batch "PavShaft" (C8CampaignArt, round 2).
            Install(scenery,Craft("Study apron",j=>j.Apron()),backdrop:true);
            Install(scenery,Craft("Study foundation",j=>j.StudyFoundation()),backdrop:true);

            // Replace only the drawn incline. Keep the original uninterrupted
            // collision surface. Short stone courses seat against the bronze strips.
            var ramp=yard.GetComponentsInChildren<Transform>()
                .Single(t=>t.name=="Incline" && t.localPosition.x>100).Find("Geometry/Ramp");
            var bed=ramp.GetComponent<MeshRenderer>();
            bed.sharedMaterial=art.Surface("tile");
            ramp.localPosition-=ramp.localRotation*Vector3.up*.022f;
            var slabs=Group("Ramp paving",scenery);
            float length=new Vector2(6,2.8f).magnitude;
            float pitch=length/12;
            float angle=Atan2(2.8f,6)*Rad2Deg;
            var tilt=Quaternion.Euler(0,0,angle);
            Install(scenery,Craft("Incline kerbs",j=>j.RampEdges(pitch,tilt)),backdrop:true);
            // The generic incline lays a bronze seam every metre; under the stone
            // courses they read as road markings (playtest 2026-12-18). Render-only, no collider.
            foreach(Transform part in ramp.parent.Cast<Transform>().Where(t=>t.name=="Seam").ToArray())
                Object.DestroyImmediate(part.gameObject);
            // Seen from the pavilion the deck was a bare 0.24 m plate. Give it a
            // masonry body under the kerbs, a stone soffit band, render-only.
            var under=Group("Ramp body",scenery);
            Member(under,"masonry",new Vector3(103,9.4f,8)+tilt*new Vector3(0,-.47f,0),new(6.9f,.62f,2.22f),angle,backdrop:true);
            Member(under,"stone",new Vector3(103,9.4f,8)+tilt*new Vector3(0,-.805f,0),new(6.96f,.07f,2.31f),angle,backdrop:true);
            for(int i=0;i<12;i++)
            {
                float joint=i%2==0 ? .27f : -.27f;
                foreach(int side in new[]{-1,1})
                {
                    float z=side*.915f;
                    var p=new Vector3(103,9.4f,8)+tilt*new Vector3((i-5.5f)*pitch,-.034f,(joint+z)*.5f);
                    Member(slabs,"stone",p,new(pitch-.009f,.068f,Abs(z-joint)-.008f),angle);
                }
            }
            JoinDetails(slabs);
            var paving=slabs.GetChild(0);
            paving.gameObject.layer=1;
            paving.GetComponent<MeshRenderer>().sharedMaterial=flags;
        }

        // Five four-bay sections follow the existing bracket groups. Keep the
        // original deck as the mortar bed. Only its visual top is recessed.
        void GalleryPaving(Material flags)
        {
            var bed=yard.Find("Geometry/Passage");
            bed.localPosition-=Vector3.up*.018f;
            bed.GetComponent<MeshRenderer>().sharedMaterial=art.Surface("tile");
            for (int span=0;span<5;span++)
            {
                var group=Group("Gallery paving "+span,scenery);
                // Six courses per 3.6 m bay and a longer course at the ramp.
                float start=27.2f+span*14.4f;
                int rows=span==4 ? 25 : 24;
                for(int j=0;j<rows;j++)
                {
                    if (span==0 && j<7) continue; // laid into the true right turn below
                    float width=j==24 ? .8f : .6f;
                    float x=start+j*.6f+width*.5f;
                    float shift=(j%2==0 ? .15f : -.15f);
                    void Flag(float left,float right) =>
                        Member(group,"stone",new(x,7.966f,8+(left+right)*.5f),
                            new(width-.008f,.068f,right-left-.008f));
                    Flag(-1.2f,-.4f+shift);
                    Flag(-.4f+shift,.4f+shift);
                    Flag(.4f+shift,1.2f);
                }
                JoinDetails(group);
                var stones=group.GetChild(0);
                stones.gameObject.layer=1;
                stones.GetComponent<MeshRenderer>().sharedMaterial=flags;
            }
            TerminalTurnFlags(flags);
        }

        // The floor finishes, but a player can still step down over the real
        // west brink. Dress the visible cross-section at that edge rather
        // than drawing a blocking rail there. At the walkable north turn, the
        // masonry courses rotate through a consistent quarter-joint.
        void TerminalTurnFlags(Material flags)
        {
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var hues=new List<Color32>();
            var tris=new List<int>();
            var dry=new Material(flags){name="Dressed high-gallery turn stone"};
            dry.SetFloat("_TurnDressing",1);
            const float left=27.53f, right=29.6f, outer=7.047f, open=9.2f;
            void Face(Vector3[] points,Color32 hue,Vector3 normal)
            {
                int k=vertices.Count;
                foreach(var p in points)
                {
                    vertices.Add(p);
                    uv.Add(new(p.x*.63f+p.y*.38f,p.z*.63f+p.y*.25f));
                    hues.Add(hue);
                }
                var flip=Vector3.Dot(Vector3.Cross(points[1]-points[0],points[2]-points[0]),normal)<0;
                for(int j=1;j+1<points.Length;j++)
                {
                    tris.Add(k);
                    tris.Add(k+(flip?j+1:j));
                    tris.Add(k+(flip?j:j+1));
                }
            }

            void Flag(Vector2[] polygon,float tone,float wet,float thickness=.066f)
            {
                var c=Vector2.zero;
                foreach(var p in polygon) c+=p;
                c/=polygon.Length;
                var top=new Vector3[polygon.Length];
                var bevel=new Vector3[top.Length];
                var sole=new Vector3[top.Length];
                var tint=new Color32((byte)RoundToInt(255*tone),0,(byte)RoundToInt(255*wet),255);
                for(int i=0;i<top.Length;i++)
                {
                    var p=polygon[i];
                    var bound=Vector2.MoveTowards(p,c,.0045f);
                    var finish=Vector2.MoveTowards(p,c,.0145f);
                    bevel[i]=new(bound.x,7.987f,bound.y);
                    sole[i]=new(bound.x,8-thickness,bound.y);
                    top[i]=new(finish.x,8,finish.y);
                }
                Face(top,tint,Vector3.up);
                Face(sole,tint,Vector3.down);
                for(int i=0;i<top.Length;i++)
                {
                    int j=(i+1)%top.Length;
                    var normal=(bevel[i]+bevel[j])*.5f-new Vector3(c.x,7.987f,c.y);
                    Face(new[]{top[i],bevel[i],bevel[j],top[j]},tint,normal);
                    Face(new[]{bevel[i],sole[i],sole[j],bevel[j]},tint,normal);
                }
            }
            void Rect(float x,float y,float z,float w,float tone,float wet,float thickness=.066f) =>
                Flag(new[]{new Vector2(x,z),new(x,w),new(y,w),new(y,z)},tone,wet,thickness);

            // Broadly dressed stone, flush with the deck. The exterior face
            // has a real cut nose 18 mm past the old bed, not a raised curb.
            float[] cap={6.784f,7.448f,8.325f,9.20f};
            for(int k=0;k+1<cap.Length;k++)
                Rect(27.182f,left,cap[k],cap[k+1],.87f-.049f*k,.29f,.225f);
            int strips=5;
            for(int k=0;k<strips;k++)
                Rect(Lerp(left,31.4f,k/(float)strips),Lerp(left,31.4f,(k+1)/(float)strips),
                    6.784f,outer,.66f+.07f*(k%3),.36f,.136f);

            float[] rings={.008f,.60f,1.20f,1.80f};
            float corner=Atan2(right-left,open-outer)*Rad2Deg;
            Vector2 At(float r,float angle)
            {
                var t=angle*Deg2Rad;
                return new(right-r*Sin(t),open-r*Cos(t));
            }
            float AtEdge(float deg)
            {
                var a=deg*Deg2Rad;
                return Min((right-left)/Max(.0001f,Sin(a)),(open-outer)/Max(.0001f,Cos(a)));
            }
            // All neighbouring courses share the same chord endpoints;
            // otherwise their shallow arc seams could intersect after bevel.
            float[] steps={0f,20f,corner,64f,90f};
            for(int band=0;band<4;band++)
            {
                for(int k=0;k+1<steps.Length;k++)
                {
                    float a=steps[k], b=steps[k+1];
                    float ia=rings[band], oa=band==3?AtEdge(a):rings[band+1];
                    float ob=band==3?AtEdge(b):rings[band+1];
                    float tone=(band==0?.57f:band==3?.36f:.67f)+.047f*(k%3-1);
                    Flag(new[]{At(ia,a),At(oa,a),At(ob,b),At(ia,b)},tone,.65f+.07f*(k%4));
                }
            }

            // Original paving meets the rotated courses gradually. The inner
            // study deck starts at z=9.20 on exactly the same y=8.00 plane.
            float[] seams={outer,7.4f,8f,8.6f,open};
            for(int row=0;row<3;row++)
                for(int k=0;k+1<seams.Length;k++)
                {
                    float a=right+row*.6f;
                    float tone=Lerp(k==1 || k==2?.66f:.42f,.43f,row*.33f);
                    Rect(a,a+.60f,seams[k],seams[k+1],tone,.77f-.06f*(row%2));
                }

            var shape=new Mesh { name="High gallery turning flags" };
            shape.SetVertices(vertices);
            shape.SetUVs(0,uv);
            shape.SetColors(hues);
            shape.SetTriangles(tris,0);
            shape.RecalculateNormals();
            shape.RecalculateBounds();
            Install(scenery,shape,backdrop:true).GetComponent<MeshRenderer>().sharedMaterial=dry;
        }

        // Bake first so that a whole colonnade never casts a solid wall of
        // indirect shade. Collision/Bay, the railings and the lamps stay separate.
        void BatchGalleryPosts()
        {
            JoinDetails(yard.Find("Study ties"));
            var geometry=yard.Find("Geometry");
            var posts=geometry.Cast<Transform>().Where(t=>t.name=="Bay").ToArray();
            foreach (var span in posts.GroupBy(t=>FloorToInt((t.localPosition.x-29)/14.4f)))
            {
                var group=Group("Gallery posts "+span.Key,geometry);
                foreach (var post in span) post.SetParent(group,false);
                JoinDetails(group);
                foreach (Transform part in group) part.gameObject.layer=1;
            }
        }

        // One 16 KiB lattice for both the wet landing and the open courts.
        // Match CloudHash in C8Mist.hlsl. The shader filters four neighbouring
        // values in a single bilinear read, instead of hashing each corner.
        static Texture2D SkyLattice()
        {
            const int side=128;
            var tex=new Texture2D(side,side,TextureFormat.R8,false,true) {
                name="Paving sky lattice",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
            };
            var samples=new byte[side*side];
            static float Frac(float v) => v-Floor(v);
            for (int y=0;y<side;y++)
            for (int x=0;x<side;x++)
            {
                float a=x-side/2,b=y-side/2;
                var q=new Vector3(Frac(a*.109f),Frac(b*.137f),Frac(a*.123f));
                q+=Vector3.one*Vector3.Dot(q,new Vector3(q.y,q.z,q.x)+Vector3.one*19.19f);
                samples[y*side+x]=(byte)RoundToInt(255*Frac((q.x+q.y)*q.z));
            }
            tex.SetPixelData(samples,0);
            tex.Apply(false,false);
            return tex;
        }

        // Pave just the fixed landings. Use the existing finish height, including
        // the 12 mm recess below the borrowed stairs. Original colliders, moving
        // pieces and framing layers stay intact. Batch one mesh per landing.
        void PaveBanks(Material stone)
        {
            var court=new Material(stone) { name="Court stone" };
            court.SetFloat("_Court",1);
            var porch=new Material(stone) { name="Window terrace" };
            porch.SetFloat("_Court",2);
            var geometry=yard.Find("Geometry");
            foreach (var id in new[]{"H01 Study","Outside","Near","Paving","Bamboo","Cliff","Gate",
                                     "LakeBank","Island","Terrace","Upper"})
            {
                var bed=geometry.Find(id);
                var size=bed.localScale;
                var center=bed.localPosition;
                const float recess=.018f, thickness=.058f;
                var cap=Group("Flags "+id,scenery);
                cap.localPosition=center+Vector3.up*(size.y*.5f);
                bed.localPosition=center-Vector3.up*(recess*.5f);
                bed.localScale=size-Vector3.up*recess;
                int rows=Max(1,RoundToInt(size.x/.56f));
                int runs=Max(1,RoundToInt(size.z/.84f));
                float pitch=size.x/rows,width=size.z/runs;
                var blocks=new System.Collections.Generic.List<CombineInstance>();
                for (int row=0;row<rows;row++)
                {
                    float x=(row+.5f)*pitch-size.x*.5f;
                    bool offset=(row&1)!=0;
                    int count=runs+(offset?1:0);
                    for (int i=0;i<count;i++)
                    {
                        float z0=Max(0,(i-(offset ? .5f : 0))*width);
                        float z1=Min(size.z,(i+(offset ? .5f : 1))*width);
                        var p=new Vector3(x,-thickness*.5f,(z0+z1-size.z)*.5f);
                        var scale=new Vector3(pitch-.007f,thickness,z1-z0-.007f);
                        blocks.Add(new CombineInstance { mesh=Profile(scale),
                            transform=Matrix4x4.TRS(p,Quaternion.identity,scale) });
                    }
                }
                var mesh=new Mesh { name=cap.name };
                mesh.CombineMeshes(blocks.ToArray());
                cap.gameObject.layer=1;
                cap.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                cap.gameObject.AddComponent<MeshRenderer>().sharedMaterial=id=="H01 Study" ? porch : court;
            }
        }

        Material PassageStone()
        {
            var shader=Shader.Find("NullSpace/C8/Return stone");
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new System.IO.InvalidDataException("C8 return stone shader");
            var source=art.Surface("stone");
            var flags=new Material(shader) {name="Return stone"};
            flags.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
            flags.SetTexture("_BumpMap",source.GetTexture("_BumpMap"));
            var polish=source.GetTexture("_MetallicGlossMap");
            if (!polish) throw new System.IO.InvalidDataException("C8 stone smoothness");
            flags.SetTexture("_Polish",polish);
            flags.SetTexture("_SkyNoise",SkyLattice());
            // Use the lamp positions from the same manifest as the fixtures.
            int i=0;
            foreach (var position in art.PassageLights) flags.SetVector("_Lamp"+i++,position);
            return flags;
        }

        sealed partial class GardenJoinery
        {
            // The two beads, rebate and throat are continuous mitred sections.
            // Preserve the .89 m clear apothem on every side of the aperture.
            public void SliderRim()
            {
                Vector2[] section={
                    new(.89f,-.091f),new(.897f,-.103f),new(.911f,-.103f),
                    new(.916f,-.096f),new(.921f,-.096f),new(.926f,-.10f),
                    new(.988f,-.10f),new(.994f,-.093f),new(1.001f,-.093f),
                    new(1.006f,-.103f),new(1.016f,-.103f),new(1.02f,-.094f)
                };
                Color32 worn=new(192,143,78,107), face=new(148,103,58,107), recess=new(62,66,51,108);
                for(int side=0;side<8;side++)
                {
                    var rot=Quaternion.Euler(0,0,side*45);
                    void Facet(Vector2 a,Vector2 b,Color32 color)
                    {
                        int first=points.Count;
                        void Corner(Vector2 p,int end,float across)
                        {
                            float u=p.x*.41421356f*end;
                            points.Add(rot*new Vector3(u,p.x,p.y));
                            grain.Add(new(u+side,p.y+p.x,p.x,across));
                            finishes.Add(color);
                        }
                        Corner(a,-1,0); Corner(a,1,0); Corner(b,1,1); Corner(b,-1,1);
                        triangles.AddRange(new[]{first,first+2,first+1,first,first+3,first+2});
                    }
                    for(int k=1;k<section.Length;k++)
                    {
                        var a=section[k-1]; var b=section[k];
                        var material=k is 3 or 4 or 7 or 8 ? recess : k==6 ? face : worn;
                        Facet(a,b,material);
                        Facet(new(b.x,-b.y),new(a.x,-a.y),material);
                    }
                    Facet(new(.89f,.091f),section[0],face);
                    Facet(section[^1],new(1.02f,.094f),recess);
                }
                foreach(int s in Signs)
                {
                    Block(new(0,-1.111f,s*.074f),new(2.39f,.051f,.039f),Ebony);
                    Block(new(0,-1.099f,s*.096f),new(2.36f,.018f,.017f),Bronze);
                    foreach(int end in Signs)
                        Block(new(end*.925f,-1.072f,s*.083f),new(.17f,.071f,.059f),Walnut);
                }
            }

            public void RainFootings()
            {
                foreach(int s in Signs)
                {
                    float x=1.5f*s;
                    Block(new(x,.052f,0),new(.629f,.103f,.906f),Bed);
                    Block(new(x,.133f,0),new(.58f,.063f,.856f),Dry);
                    Block(new(x,.18f,0),new(.562f,.028f,.809f),Slate);
                    Block(new(x,.239f,0),new(.513f,.058f,.756f),Cut);
                    Block(new(x,.289f,0),new(.398f,.05f,.66f),Ebony);
                    Block(new(x,.321f,0),new(.393f,.021f,.652f),Bronze);
                    // Front and back of the plinth carry the same recessed stud.
                    foreach(int end in Signs)
                    {
                        var dir=Vector3.forward*end;
                        Block(new(x,.127f,end*.431f),new(.36f,.058f,.019f),Slate);
                        for(int j=-1;j<=1;j++)
                            Band(new(x+j*.125f,.127f,end*.444f),dir,.019f,.018f,Brass);
                    }
                    Block(new(x,2.937f,-.373f),new(.259f,.373f,.117f),Ebony);
                    Block(new(x,3.081f,-.616f),new(.161f,.109f,.626f),Walnut);
                    Beam(new(x,2.84f,-.388f),new(x,3.066f,-.741f),.076f,.092f,Cedar);
                    Band(new(x,3.012f,-.838f),Vector3.up,.091f,.061f,Ebony);
                    foreach(int hand in Signs)
                        Block(new(x+hand*.102f,2.964f,-.485f),new(.031f,.215f,.149f),Cedar);
                    foreach(float y in new[]{.531f,2.12f})
                    {
                        Block(new(x,y,.312f),new(.215f,.135f,.051f),Ebony);
                        Band(new(x-s*.069f,y,.32f),Vector3.up,.041f,.194f,Bronze);
                    }
                    for(int k=0;k<6;k++)
                    {
                        float u=s*(1.76f+(k+.5f)*.862f);
                        Block(new(u,.135f,0),new(.855f,.27f,.423f),Bed);
                        Block(new(u,.292f,0),new(.855f,.04f,.413f),Slate);
                        Block(new(u,.34f,0),new(.854f,.053f,.445f),Dry);
                    }
                }
            }

            // Finishes 151–156 are shared with GardenCraft. Only 151 uses
            // footing height, 153–154 measure light from the vault portals.
            static readonly Color32 Bed=new(119,126,121,151), Dry=new(142,147,136,152),
                Cut=new(165,164,145,152), WalkStone=new(148,153,147,155);

            public void StairEnds(int count,float dx,float dy)
            {
                for(int i=0;i<count;i++)
                {
                    float y=(i+1)*dy;
                    float end=i==count-1?.48f:.8f;
                    float w=end+.8f,z=end-w*.5f;
                    // Lap the riser into the flag below. At a steep viewing
                    // angle even a hairline gap exposes the timber stringer.
                    var at=new Vector3(dx*(i+.5f),y,z);
                    Block(at+new Vector3(-.003f,-dy*.5f-.05f,0),new(dx+.005f,dy-.071f,w-.121f),Dry);
                    foreach(int s in Signs)
                    {
                        var cheek=at+new Vector3(0,-.146f,s*(w-.074f)*.5f);
                        Block(cheek,new(dx-.006f,.112f,.073f),Dry);
                    }
                    Block(at+new Vector3(.001f,-.082f,0),new(dx-.006f,.021f,w-.032f),Slate);
                    Block(at+new Vector3(.003f,-.036f,0),new(dx+.036f,.072f,w),WalkStone);
                    Block(at+new Vector3(-dx*.5f-.014f,-.032f,0),new(.015f,.037f,w-.017f),Cut);
                }
            }

            public void StationFrame()
            {
                foreach(int s in Signs)
                {
                    float x=s*.596f;
                    Block(new(x,.545f,-.062f),new(.093f,2.846f,.135f),Walnut);
                    Block(new(x,-1.114f,-.023f),new(.182f,.371f,.326f),Dry);
                    Block(new(x,-.914f,-.023f),new(.201f,.059f,.341f),Cut);
                    Block(new(x,-.843f,-.036f),new(.119f,.097f,.211f),Ebony);
                    Block(new(x,-.793f,-.041f),new(.128f,.021f,.211f),Bronze);
                    Block(new(x,.739f,-.089f),new(.118f,.11f,.138f),Cedar);
                    Block(new(x,1.765f,-.091f),new(.149f,.181f,.17f),Cedar);
                    Beam(new(x,1.482f,-.107f),new(s*.284f,1.817f,-.107f),.064f,.078f,Walnut);
                    Block(new(0,.69f*s,-.084f),new(1.173f,.067f,.068f),Ebony);
                }
                Block(new(0,-1.216f,-.087f),new(1.031f,.165f,.133f),Bed);
                Block(new(0,-.93f,-.082f),new(1.027f,.378f,.102f),Dry);
                Block(new(0,-.754f,-.101f),new(1.177f,.077f,.131f),Cut);
                Block(new(0,.791f,-.083f),new(1.12f,.115f,.068f),Walnut);
                Block(new(0,1.341f,-.069f),new(1.109f,.982f,.027f),Teal);
                for(int k=-3;k<=3;k++)
                    Block(new(k*.149f,1.348f,-.095f),new(.032f,.972f,.045f),Walnut);
                Block(new(0,1.873f,-.084f),new(1.384f,.125f,.208f),Walnut);
                Block(new(0,1.786f,-.095f),new(1.197f,.043f,.176f),Cedar);
            }

            public void RampEdges(float pitch,Quaternion tilt)
            {
                foreach(int s in Signs)
                {
                    for(int i=0;i<12;i++)
                    {
                        var p=new Vector3(103,9.4f,8)+tilt*new Vector3((i-5.5f)*pitch,.019f,s*1.101f);
                        Block(p,new(pitch-.009f,.088f,.201f),i%3==1?Dry:WalkStone,tilt);
                        Block(p+tilt*new Vector3(0,-.073f,s*.083f),new(pitch-.011f,.103f,.062f),Slate,tilt);
                    }
                    foreach(int end in Signs)
                    {
                        var p=new Vector3(103+end*3.24f,9.4f+end*1.4f,8+s*1.101f);
                        Block(p,new(.495f,.127f,.209f),Dry);
                        Block(p+new Vector3(end*.304f,0,-s*.054f),new(.121f,.126f,.316f),Cut);
                    }
                }
            }

            // This bay is part of the covered turn, not a window matched
            // to the shopfront. The retained stone knee wall and low timber
            // guard make the outside a view only. No motion or collision
            // component participates in this finish.
            void StudyCornerGuard()
            {
                const float x=29.656f, left=9.186f, right=10.76f;
                const float mid=(left+right)*.5f, width=right-left;
                Block(new(x-.026f,8.727f,mid),new(.239f,.074f,width+.041f),Slate);
                Block(new(x-.003f,9.057f,mid),new(.142f,.076f,width+.045f),Walnut);
                Block(new(x-.004f,9.103f,mid),new(.153f,.025f,width+.056f),Cedar);
                foreach(float z in new[]{left+.035f,9.643f,10.213f,right-.03f})
                {
                    Block(new(x-.006f,8.887f,z),new(.091f,.283f,.076f),Walnut);
                    Block(new(x-.006f,8.779f,z),new(.102f,.045f,.095f),Teal);
                }
                // Tie the existing wall lantern into the original post.
                // The open upper half has no lattice pretending to be glazing.
                Beam(new(29.545f,10.365f,10.122f),new(29.555f,10.112f,9.966f),.085f,.093f,Walnut);
                Block(new(29.535f,10.131f,9.966f),new(.143f,.067f,.206f),Ebony);

                // The visible elbow ties the last gallery column back into
                // the far jamb of the actual passage. Clear bottom is >2.50 m.
                Vector3 near=new(29.593f,10.82f,9.132f), far=new(27.154f,10.82f,9.568f);
                Beam(near,far,.244f,.242f,Walnut);
                Beam(near-Vector3.up*.142f,far-Vector3.up*.142f,.064f,.197f,Teal);
                Beam(near+Vector3.up*.158f,far+Vector3.up*.158f,.081f,.261f,Red);
                Block(new(27.12f,9.318f,9.573f),new(.171f,2.581f,.175f),Walnut);
                Block(new(27.115f,8.144f,9.572f),new(.218f,.284f,.228f),Dry);
                Beam(new(27.155f,10.337f,9.567f),new(27.521f,10.664f,9.508f),.103f,.129f,Red);
                Block(new(29.60f,10.671f,9.142f),new(.196f,.13f,.271f),Walnut);
            }

            public void StudyScreens()
            {
                StudyCornerGuard();
                for(int i=0;i<3;i++)
                foreach(int s in Signs)
                {
                    float z=10.51f+2.412f*i+.568f*s;
                    Block(new(27.173f,9.664f,z),new(.049f,1.327f,1.067f),new(241,202,144,233));
                    Block(new(27.218f,8.957f,z),new(.053f,.041f,1.079f),Cedar);
                    foreach(int end in Signs)
                    {
                        Block(new(27.224f,9.097f,z+end*.406f),new(.029f,.038f,.227f),Walnut);
                        Block(new(27.224f,9.181f,z+end*.31f),new(.029f,.171f,.032f),Walnut);
                    }
                }
                foreach(float position in new[]{10.1f,17.14f,20.66f})
                {
                    bool through=position<11;
                    float z=through?position-.134f:position;
                    if (through)
                    {
                        // A supported open cage shows the same silk from
                        // the approach. Its back is no longer a solid board.
                        foreach(int s in Signs)
                        {
                            Block(new(29.444f,9.864f+s*.306f,z),new(.117f,.052f,.392f),Ebony);
                            Block(new(29.501f,9.864f,z+s*.164f),new(.052f,.548f,.032f),Walnut);
                            Block(new(29.486f,9.864f+s*.207f,z),new(.083f,.027f,.34f),Bronze);
                        }
                    }
                    else
                    {
                        Block(new(29.445f,9.864f,z),new(.102f,.786f,.409f),Ebony);
                        Block(new(29.384f,9.864f,z),new(.049f,.732f,.367f),Walnut);
                    }
                    foreach(int s in Signs)
                    {
                        Block(new(29.334f,9.864f+s*.341f,z),new(.198f,.048f,.401f),Cedar);
                        Block(new(29.351f,9.864f,z+s*.178f),new(.036f,.673f,.026f),Bronze);
                    }
                    Beam(new(29.403f,9.443f,z),new(29.211f,9.651f,z),.059f,.076f,Walnut);
                    Block(new(29.286f,9.635f,z),new(.254f,.059f,.228f),Ebony);
                }
                // One sill between stone stops. Keep the moving leaf independent.
                Block(new(26.68f,8.006f,19.53f),new(.357f,.019f,2.46f),Ebony);
                foreach(int s in Signs)
                {
                    Block(new(26.68f+s*.134f,8.014f,19.53f),new(.071f,.024f,2.105f),Walnut);
                    Block(new(26.68f+s*.085f,8.015f,19.53f),new(.012f,.024f,2.105f),Bronze);
                    Block(new(26.68f,8.021f,19.53f+s*1.145f),new(.417f,.048f,.172f),Cut);
                    Block(new(26.68f,8.015f,19.53f+s*1.046f),new(.371f,.029f,.019f),Bronze);
                }
                Block(new(26.68f,8.013f,19.53f),new(.143f,.019f,2.082f),WalkStone);
            }


            public void ScreenBack()
            {
                // A recessed plaster field above a stone dado. The original dark
                // panel remains visible between the frame and the centre field.
                Block(new(0,-.985f,.103f),new(1.24f,.613f,.159f),Slate);
                Block(new(0,-.665f,.124f),new(1.26f,.08f,.217f),Ash);
                Block(new(0,.555f,.071f),new(1.09f,2.30f,.036f),Pearl);
                foreach(int s in Signs)
                {
                    Block(new(.571f*s,.34f,.072f),new(.109f,3.31f,.167f),Walnut);
                    Block(new(.569f*s,-.996f,.127f),new(.133f,.602f,.178f),Stone);
                    Block(new(.47f*s,.538f,.113f),new(.039f,2.157f,.05f),Cedar);
                    foreach(int k in Signs)
                    {
                        Block(new(.414f*s,.54f+k*.96f,.12f),new(.142f,.036f,.055f),Walnut);
                        Block(new(.36f*s,.54f+k*1.003f,.12f),new(.036f,.109f,.055f),Walnut);
                    }
                    Block(new(0,.54f+s*1.06f,.114f),new(.96f,.046f,.052f),Cedar);
                    Block(new(0,.54f+s*1.139f,.109f),new(1.047f,.109f,.1f),Walnut);
                }
                Block(new(0,1.843f,.11f),new(1.077f,.18f,.115f),Teal);
            }

            public void Abutment()
            {
                // A projecting stone table transfers the two timber uprights
                // to a pair of battered buttresses above the pool.
                Block(new(0,1.62f,.102f),new(1.207f,3.25f,.08f),Ebony);
                Block(new(0,-.292f,.053f),new(2.58f,.186f,.369f),Stone);
                Block(new(0,-.454f,.025f),new(2.48f,.153f,.308f),Slate);
                Block(new(0,3.318f,.063f),new(2.49f,.149f,.286f),Walnut);
                foreach (int s in Signs)
                {
                    float x=s*.949f;
                    for(int i=0;i<18;i++)
                    {
                        float depth=.354f+.018f*i;
                        Block(new(x,-1.26f-i*.552f,depth*.5f-.186f),
                            new(.405f+i*.013f,.544f,depth),i%3==1?Dry:Bed);
                    }
                    Block(new(x,-.138f,.053f),new(.482f,.131f,.48f),Cut);
                    Block(new(x,-.041f,.053f),new(.386f,.068f,.391f),Slate);
                    Block(new(x,-.681f,.044f),new(.526f,.315f,.424f),Stone);
                    Block(new(x,-.92f,.015f),new(.451f,.161f,.369f),Ash);
                    Block(new(x,2.99f,.06f),new(.17f,.43f,.214f),Cedar);
                    Beam(new(.653f*s,2.507f,.084f),new(1.162f*s,3.254f,.084f),.102f,.124f,Walnut);
                }
            }

            public void WallHead()
            {
                Block(new(0,3.337f,.043f),new(3.04f,.131f,.294f),Walnut);
                Block(new(0,3.437f,.028f),new(3.21f,.091f,.648f),Ebony);
                Block(new(0,-.055f,.151f),new(3.127f,.147f,.34f),Stone);
                foreach(int s in Signs)
                {
                    Block(new(1.312f*s,3.24f,.035f),new(.17f,.134f,.482f),Red);
                    Block(new(1.312f*s,3.16f,.11f),new(.136f,.072f,.313f),Walnut);
                }
            }

            // Distinct thresholds on the upper walk. From east to west:
            // lantern arcade, waterfall overlook, and the study's fan screen.
            // The clear opening below every head remains over 2.1 metres.
            public void Overlook(int section)
            {
                plainBay=true;
                void Across(float x,int motif)
                {
                    float y=motif==1?10.77f:10.62f;
                    void BeamAt(float h,float w,float d,float length,Color32 tint) =>
                        Block(new(x,h,8),new(w,d,length),tint);
                    BeamAt(11,.274f,.26f,2.68f,Walnut);
                    BeamAt(y,.195f,.12f,2.56f,motif==2?Red:Teal);
                    BeamAt(y-.063f,.203f,.019f,2.54f,Bronze);
                    BeamAt(y+.065f,.186f,.019f,2.33f,Brass);
                    foreach(int side in Signs)
                    {
                        Vector3 P(float offset,float h)=>new(x,h,8+side*offset);
                        Block(P(1.18f,10.27f),new(.216f,.099f,.213f),Teal);
                        Block(P(1.18f,10.19f),new(.188f,.055f,.186f),Brass);
                        Block(P(1.18f,10.49f),new(.268f,.188f,.24f),Red);
                        Block(P(1.18f,10.403f),new(.294f,.042f,.26f),Bronze);
                        // Three different bracket cuts. A wider sweep opens to the falls.
                        int cuts=motif==1?6:3;
                        Vector3 last=P(1.12f,10.17f);
                        for(int j=1;j<=cuts;j++)
                        {
                            float t=j*PI/(2*cuts);
                            var next=P(1.12f-(motif==1?.92f:.61f)*(1-Cos(t)),10.17f+(y-10.17f)*Sin(t));
                            Beam(last,next,.069f,.088f,motif==2?Ebony:Red);
                            foreach(int d in Signs)
                                Beam(last+Vector3.right*d*.048f,next+Vector3.right*d*.048f,.012f,.014f,Brass);
                            last=next;
                        }
                        for(int j=1;j<=3;j++)
                            Block(P(1.073f-j*.082f,y-.068f-j*.025f),new(.161f,.05f,.116f),j==2?Red:Teal);
                    }
                    if(motif==1) return;
                    // Pierced transom in the gap, open right through both faces.
                    for(int i=-3;i<=3;i++)
                    {
                        float z=8+i*.283f;
                        foreach(int d in Signs)
                        foreach(int e in Signs)
                            Beam(new(x,y+.163f+d*.101f,z),new(x,y+.163f,z+e*.14f),
                                .025f,.029f,i==0?Brass:Walnut);
                    }
                    Block(new(x,y+.154f,8),new(.239f,.319f,.353f),Teal);
                    foreach(int d in Signs)
                        Rosette(new(x+d*.124f,y+.154f,8),Vector3.right*d,.116f,motif==0?6:8);
                }
                void Screen(int bay,int side,bool fan)
                {
                    float x=31.4f+3.6f*bay,z=8+side*1.173f;
                    Vector3 P(float a,float y)=>new(x+a,y,z);
                    Block(P(0,10.68f),new(3.461f,.134f,.123f),Walnut);
                    Block(P(0,10.612f),new(3.448f,.025f,.139f),Bronze);
                    // Side wings rest on the existing handrail, never on the path.
                    foreach(int d in Signs)
                    {
                        float width=fan?.49f:.342f;
                        float start=1.728f-width;
                        Block(P(d*start,9.64f),new(.067f,1.957f,.082f),Red);
                        for(int j=0;j<4;j++)
                        {
                            float h=8.708f+.472f*j;
                            Block(P(d*(start+.5f*width),h),new(width,.042f,.056f),Teal);
                            foreach(int e in Signs)
                            {
                                var mid=P(d*(start+.5f*width),h+.232f);
                                var edge=P(d*(start+.5f*width+.5f*width*e),h+.232f);
                                Beam(mid+Vector3.up*.236f,edge,.029f,.038f,Walnut);
                                Beam(mid-Vector3.up*.236f,edge,.029f,.038f,Walnut);
                            }
                        }
                        if(!fan) continue;
                        // Graduated spokes ending in a segmental arch.
                        var prev=P(0,10.59f);
                        for(int j=1;j<=10;j++)
                        {
                            float a=j*PI/20;
                            var q=P(d*start*Sin(a),9.923f+.667f*Cos(a));
                            Beam(prev,q,.058f,.067f,Red);
                            if(j>3) Beam(q,P(d*start,10.59f),.021f,.026f,j==7?Brass:Walnut);
                            prev=q;
                        }
                    }
                    if(fan) return;
                    // Rolled reed shade with a stitched hem and two leather ties.
                    int drops=bay==16?18:10;
                    for(int j=0;j<drops;j++)
                        Block(P(0,10.574f-j*.038f),new(2.747f,.032f,.038f),j%4==1?Cedar:Walnut);
                    float baseY=10.57f-drops*.038f;
                    Rod(P(-1.38f,baseY),P(1.38f,baseY),.058f,Teal);
                    foreach(int d in Signs)
                    {
                        Block(P(d*.93f,(baseY+10.62f)*.5f),new(.037f,10.62f-baseY,.069f),Ebony);
                        Band(P(d*.93f,baseY),Vector3.right,.069f,.045f,Brass);
                    }
                }
                float X(int i)=>29.6f+i*3.6f;
                if(section==0)
                {
                    Across(X(1),0); Across(X(4),0);
                    Screen(1,1,true); Screen(2,1,true); Screen(3,-1,true);
                }
                else if(section==1)
                {
                    Across(X(6),1); Across(X(9),1);
                    Screen(6,1,false); Screen(8,1,false);
                }
                else
                {
                    Across(X(12),2); Across(X(17),2);
                    Screen(11,-1,false); Screen(13,1,true);
                    Screen(16,1,false); Screen(17,-1,true);
                }
            }

            public void RainGallery()
            {
                const float center=6.7f;
                foreach(int side in Signs)
                {
                    float z=18.25f+side*1.38f;
                    Block(new(center,10.68f,z),new(27,.208f,.16f),Walnut);
                    Block(new(center,10.574f,z),new(27,.052f,.178f),Teal);
                    Block(new(center,10.819f,z+side*.049f),new(27,.09f,.205f),Red);
                    Block(new(center,10.75f,18.25f+side*.51f),new(27,.118f,.14f),Cedar);
                    Block(new(center,7.56f,18.25f+side*1.155f),new(26.94f,.287f,.215f),Walnut);
                }
                for(int i=0;i<81;i++)
                    Block(new(center+(i-40)/3f,10.798f,18.25f),new(.078f,.096f,2.97f),i%3==0?Walnut:Cedar);
                for(int bay=0;bay<11;bay++)
                {
                    float x=-5.6f+bay*2.4f;
                    if(bay==1 || bay==5 || bay==9)
                    {
                        Block(new(x,10.27f,18.25f),new(.124f,.131f,2.78f),Teal);
                        Block(new(x,10.196f,18.25f),new(.131f,.022f,2.78f),Brass);
                        for(int k=-2;k<=2;k++)
                            Block(new(x,10.268f,18.25f+.43f*k),new(.139f,.094f,.094f),Bronze,Quaternion.Euler(45,0,0));
                    }
                    Block(new(x,10.475f,18.25f),new(.166f,.211f,2.92f),Walnut);
                    Block(new(x,10.362f,18.25f),new(.172f,.035f,2.945f),Red);
                    Block(new(x,10.257f,19.39f),new(.291f,.196f,.45f),Teal);
                    Block(new(x,10.135f,19.421f),new(.219f,.064f,.31f),Cedar);
                    Beam(new(x,10.142f,19.43f),new(x,10.46f,18.41f),.132f,.14f,Red);
                    Block(new(x,9.129f,19.53f),new(.157f,2.23f,.157f),Red);
                    Block(new(x,8.154f,19.561f),new(.237f,.323f,.237f),Slate);
                    Block(new(x,8.34f,19.55f),new(.213f,.063f,.213f),Bronze);
                    Block(new(x,7.515f,18.25f),new(.25f,.225f,2.69f),Cedar);
                    foreach(int sign in Signs)
                        Beam(new(x,9.942f,19.512f),new(x+sign*.625f,10.46f,19.512f),.098f,.115f,Walnut);
                }
            }

            // Each face lies behind the final tread of the moving stairs.
            // Keep the two jambs outside the contact width of the borrowed piece.
            // The open stair lands at x=91.8. Recess the dressed stones behind
            // that plane. Only the wings extend past it, outside the stair width.
            public void MoonAbutment()
            {
                for(int row=0;row<8;row++)
                {
                    float joint=.22f*(row%2==0?1:-1)+.073f*Sin(row*7);
                    foreach(int s in Signs)
                    {
                        float w=.956f-s*joint;
                        byte v=(byte)(129+11*Cos(11*row+s)-Max(0,3-row)*5);
                        Block(new(.105f,.201f+.402f*row,(joint+s*.956f)*.5f),
                            new(.141f,.391f,w-.012f),new(v,(byte)(v+9),(byte)(v+6),151));
                    }
                }
                Block(new(.068f,.089f,0),new(.119f,.17f,1.914f),Bed);
                Block(new(.067f,.187f,0),new(.104f,.029f,1.917f),Dry);
                Block(new(.054f,3.157f,0),new(.086f,.074f,1.91f),Dry);
                foreach(int s in Signs)
                {
                    float z=s*2.13f;
                    Block(new(-.015f,.691f,z),new(.207f,.116f,1.524f),Dry);
                    Block(new(.014f,.601f,z),new(.123f,.061f,1.49f),Slate);
                    Block(new(-.022f,2.964f,z),new(.186f,.128f,1.71f),Walnut);
                    Block(new(-.084f,2.909f,z),new(.091f,.034f,1.72f),Bronze);
                    for(int k=0;k<3;k++)
                        Block(new(-.024f,3.439f,s*(1.33f+.665f*k)),new(.047f,.276f,.65f),Dry);
                    Block(new(-.031f,3.275f,1.992f*s),new(.098f,.046f,2.002f),Bed);
                    Block(new(-.042f,3.576f,1.992f*s),new(.113f,.044f,2.006f),Cut);
                    foreach(int end in Signs)
                    {
                        float u=z+.705f*end;
                        Block(new(.012f,1.788f,u),new(.197f,2.298f,.153f),Walnut);
                        Block(new(-.076f,1.768f,u),new(.04f,1.798f,.074f),Cedar);
                        Block(new(-.033f,.831f,u),new(.198f,.176f,.203f),Bronze);
                        Block(new(-.029f,2.774f,u),new(.217f,.202f,.223f),Teal);
                        Band(new(-.143f,2.776f,u),Vector3.left,.048f,.036f,Brass);
                        Rod(new(-.041f,.781f,u),new(-.041f,1.097f,u-.313f*end),.039f,Walnut);
                        Rod(new(-.041f,2.822f,u),new(-.041f,2.511f,u-.311f*end),.039f,Walnut);
                    }
                    // A pierced lattice behind the original octagonal moulding.
                    var hub=new Vector3(.031f,1.79f,z);
                    for(int k=0;k<8;k++)
                    {
                        float a=k*PI/4;
                        var u=new Vector3(0,Cos(a),Sin(a));
                        var v=new Vector3(0,-Sin(a),Cos(a));
                        foreach(int hand in Signs)
                            Rod(hub+.088f*u,hub+.344f*u+.098f*hand*v,.014f,Brass);
                        Band(hub+.433f*u+Vector3.left*.033f,Vector3.left,.027f,.043f,Gold);
                    }
                    Band(hub,Vector3.left,.124f,.071f,Bronze);
                    Band(hub+Vector3.left*.039f,Vector3.left,.093f,.017f,Jade);
                    Rosette(hub+Vector3.left*.047f,Vector3.left,.085f,8);
                }
            }

            public void RetainingFace(float x,float width,float top,int rows)
            {
                bool high=top>8;
                float pitch=high?.474f:.415f;
                for(int r=0;r<rows;r++)
                {
                    float y=top-(r+.5f)*pitch;
                    int stones=high?3:6;
                    float dz=width/stones;
                    for(int j=0;j<stones+(r&1);j++)
                    {
                        float a=Max(0,j-.5f*(r&1))*dz;
                        float b=Min(width,(j+1-.5f*(r&1))*dz);
                        byte v=(byte)(124+13*Sin(13.4f*j+9.51f*r)-Min(17,r*2));
                        Block(new(x,y,(a+b-width)*.5f),new(.134f,pitch-.013f,b-a-.014f),
                            new(v,(byte)(v+8),(byte)(v+5),151));
                    }
                }
                // The old granite face meets a darker plinth course. Bed each
                // corner separately where the exposed rock rises into the wall.
                if(high)
                {
                    foreach(int s in Signs)
                    for(int k=0;k<3;k++)
                    {
                        float z=s*(1.24f+.11f*k);
                        float y=(s==1?7.51f:6.66f)-k*.323f;
                        Block(new(x-.11f,y,z),new(.41f+.18f*k,.312f,.58f+.21f*k),k==0?Cut:Bed);
                    }
                }
                int caps=high?3:5;
                float span=(width+.096f)/caps;
                Block(new(x-.053f,top-.194f,0),new(.162f,.07f,width+.074f),Ink);
                for(int i=0;i<caps;i++)
                {
                    float z=(i-(caps-1)*.5f)*span;
                    Block(new(x-.019f,top-.117f,z),new(.273f,.084f,span-.008f),Dry);
                    Block(new(x-.014f,top-.026f,z),new(.318f,.094f,span-.009f),Cut);
                }
                foreach(int side in Signs)
                {
                    float z=side*(width/2-.136f);
                    for(int k=0;k<rows;k++)
                        Block(new(x-.064f,top-(k+.5f)*pitch,z),new(.24f,pitch-.009f,.256f),Bed);
                    for(int k=0;k<rows;k+=4)
                        Block(new(x-.092f,top-.148f-k*pitch,z),new(.279f,.27f,.315f),Stone);
                    if(high)
                        Block(new(x+1.18f,top-.15f,z),new(2.47f,.258f,.332f),Stone);
                }
                if(high)
                {
                    // The cheeks widen into the cliff at different heights.
                    // Above the corbels the coping remains behind the landing.
                    foreach(int s in Signs)
                    {
                        float z=s*(width*.5f-.19f);
                        for(int k=0;k<3;k++)
                        {
                            float w=.66f-k*.094f;
                            Block(new(x-.074f,top-.304f-.163f*k,z),
                                new(w,.152f,w),k==1?Bed:Dry);
                        }
                        Block(new(x-.118f,top-.785f,z),new(.357f,.151f,.38f),Slate);
                        for(int k=0;k<4;k++)
                        {
                            float w=.47f+k*.133f;
                            float h=top-(s>0?17:18)*pitch-k*.453f;
                            Block(new(x-w*.25f,h,z),new(w,.441f,w),k==0?Dry:Bed);
                        }
                    }
                    for(int k=0;k<4;k++)
                    {
                        float w=width+.4f+k*.21f;
                        for(int i=-1;i<=1;i++)
                            Block(new(x-.157f-.085f*k,.865f-k*.42f,i*w/3),
                                new(.515f+k*.18f,.406f,w/3-.014f),k==0?Dry:Bed);
                    }
                }
                else
                    for(int i=0;i<6;i++)
                        Block(new(x-.037f,.103f,(i-2.5f)*width/6),new(.226f,.231f,width/6-.009f),Bed);
            }

            public void Apron()
            {
                // Close the visible underside without blocking the west approach,
                // study shutter, or the 39.2 m separation between the two banks.
                Block(new(23.4f,7.47f,19.59f),new(6.507f,.307f,5.61f),Slate);
                foreach(int end in Signs)
                {
                    float z=19.6f+end*2.667f;
                    Block(new(23.4f,7.241f,z),new(6.69f,.245f,.261f),Walnut);
                    Block(new(23.4f,7.73f,z+end*.102f),new(6.55f,.127f,.159f),Stone);
                    for(int i=0;i<=3;i++)
                    {
                        float x=20.5f+i*1.955f;
                        Block(new(x,5.3f,z),new(.429f,3.926f,.427f),Slate);
                        Block(new(x,7.022f,z),new(.564f,.226f,.548f),Stone);
                        Beam(new(x,6.09f,z),new(x+(i<2?1:-1)*.922f,7.27f,z),.166f,.23f,Red);
                    }
                }
                // The tower is approached from the south, framing the stone
                // threshold. Stop the string course flush with the landing.
                Block(new(23.4f,7.427f,61.87f),new(7.34f,.293f,.427f),Slate);
                for(int i=-3;i<=3;i++)
                {
                    float x=23.4f+i*.984f;
                    Block(new(x,7.69f,61.761f),new(.976f,.19f,.293f),Stone);
                    Block(new(x,7.163f,61.96f),new(.957f,.249f,.387f),Slate);
                }
            }

            public void StudyFoundation()
            {
                Block(new(29.595f,7.458f,15.76f),new(.54f,.25f,13.41f),Walnut);
                Block(new(29.68f,7.615f,15.76f),new(.448f,.084f,13.33f),Stone);
                Block(new(28.06f,7.472f,22.16f),new(3.16f,.248f,.37f),Walnut);
                foreach(float z in new[]{10.1f,13.62f,17.14f,20.66f})
                {
                    Block(new(29.22f,-3.65f,z),new(.79f,20.72f,.797f),Stone);
                    Block(new(29.22f,6.77f,z),new(.93f,.165f,.91f),Ash);
                    Block(new(29.22f,6.917f,z),new(.766f,.143f,.749f),Stone);
                    Block(new(28.42f,7.154f,z),new(3.34f,.364f,.326f),Walnut);
                    Beam(new(29.67f,7.14f,z),new(29.67f,7.43f,z+1.04f),.124f,.141f,Cedar);
                    Beam(new(29.67f,7.14f,z),new(29.67f,7.43f,z-1.04f),.124f,.141f,Cedar);
                }
            }

            public void Portal()
            {
                // Tie into the existing end fascia. The piers continue the line
                // of the handrails and leave the central two metres clear.
                Block(new(.094f,3.29f,0),new(.118f,.1f,2.969f),Walnut);
                Block(new(.092f,3.204f,0),new(.05f,.112f,2.79f),Teal);
                Block(new(-.242f,2.766f,0),new(.228f,.163f,2.77f),Walnut);
                Block(new(-.205f,2.666f,0),new(.176f,.048f,2.6f),Teal);
                foreach(int s in Signs)
                {
                    float z=s*1.268f;
                    Block(new(-.242f,1.43f,z),new(.16f,2.77f,.154f),Walnut);
                    Block(new(-.242f,.137f,z),new(.239f,.278f,.24f),Stone);
                    Block(new(-.242f,.304f,z),new(.203f,.063f,.198f),Bronze);
                    Block(new(-.242f,2.63f,z),new(.4f,.126f,.231f),Red);
                    Block(new(-.242f,2.536f,z),new(.232f,.072f,.205f),Cedar);
                    Block(new(-.23f,2.917f,z),new(.541f,.138f,.298f),Teal);
                    Block(new(-.224f,3.02f,z),new(.664f,.109f,.459f),Walnut);
                    Beam(new(-.242f,2.2f,z),new(-.242f,2.66f,s*.675f),.105f,.099f,Cedar);
                    Beam(new(-.242f,2.29f,z),new(-.808f,2.922f,z),.115f,.116f,Walnut);
                    Block(new(.116f,3.196f,z),new(.076f,.207f,.174f),Walnut);
                    Block(new(.12f,3.194f,s*1.369f),new(.067f,.238f,.08f),Ebony);
                }
            }
        }
    }
}
