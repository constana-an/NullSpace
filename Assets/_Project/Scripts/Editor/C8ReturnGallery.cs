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
            var backs=Craft("Terrace screens",j=>j.ScreenBack());
            foreach (var station in new[]{"TerraceBridge","TerraceStair"})
                Install(scenery,backs,yard.Find(station).localPosition,backdrop:true);
            Install(scenery,backs,yard.Find("GatePavilion").localPosition+Vector3.forward*.095f,backdrop:true);
            Install(scenery,Craft("Pavilion abutment",j=>j.Abutment()),new(105,10.8f,1.42f),backdrop:true);
            Install(scenery,Craft("Terrace wall head",j=>j.WallHead()),new(94.35f,7.2f,2.92f),backdrop:true);
            Eaves(scenery,new(94.35f,10.68f,2.94f),3.42f,.97f,.35f);
            Install(scenery,Craft("Gallery portal",j=>j.Portal()),new(100,8,8),backdrop:true);

            GalleryPaving(flags);
            // The entrance gallery has a single load-bearing post row. The
            // outer eave is cantilevered; keep the open side and handrail clear.
            Install(scenery,Craft("Rain gallery frame",j=>j.RainGallery()),backdrop:true);
            Install(scenery,Craft("Bamboo retaining courses",j=>j.RetainingFace(19.91f,5.88f,3.28f,8)),backdrop:true);
            Install(scenery,Craft("Pavilion retaining courses",j=>j.RetainingFace(103.876f,2.84f,10.435f,24)),backdrop:true);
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
            var geometry=yard.Find("Geometry");
            foreach (var id in new[]{"Outside","Near","Paving","Bamboo","Cliff","Gate",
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
                cap.gameObject.AddComponent<MeshRenderer>().sharedMaterial=court;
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
                    Block(new(x,-3.48f,.008f),new(.398f,5.951f,.296f),Slate);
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
                            new(v,(byte)(v+8),(byte)(v+5),170));
                    }
                }
                Block(new(x-.019f,top-.1f,0),new(.164f,.195f,width+.07f),Slate);
                foreach(int side in Signs)
                {
                    float z=side*(width/2-.136f);
                    float h=rows*pitch;
                    Block(new(x-.064f,top-h/2,z),new(.24f,h,.256f),Slate);
                    for(int k=0;k<rows;k+=4)
                        Block(new(x-.092f,top-.148f-k*pitch,z),new(.279f,.27f,.315f),Stone);
                    if(high)
                        Block(new(x+1.18f,top-.15f,z),new(2.47f,.258f,.332f),Stone);
                }
                if(!high)
                    Block(new(x-.037f,.103f,0),new(.226f,.231f,width),Slate);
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
