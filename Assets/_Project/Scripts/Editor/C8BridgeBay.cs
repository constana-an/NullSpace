using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // One centre bay, shared by the three movable bridges. Leave the originals
        // across the water light and recognisable, and the framing ghosts untouched.
        const int SampleBay = 2;
        const float BayPitch = 2.5f;
        const float BayStart = .25f + SampleBay * BayPitch;
        const float BayEnd = BayStart + BayPitch;
        Mesh bridgeJoinery;

        void FitBridgeBay(Transform bridge)
        {
            var geometry=bridge.Find("Geometry");
            // Renderer and collider hierarchies are independent. The deck outside
            // the bay keeps its original UV scale and finish on both approaches.
            var deck=geometry.Find("Deck");
            void Fit(Transform part,float left,float right)
            {
                part.localPosition=new((left+right)*.5f,-.15f,0);
                part.localScale=new(right-left,.3f,2);
                part.GetComponent<MeshFilter>().sharedMesh=Profile(part.localScale);
            }
            Fit(deck,0,BayStart);
            var farDeck=Object.Instantiate(deck,geometry,false);
            farDeck.name="Far deck";
            Fit(farDeck,BayEnd,data.span);
            foreach(var child in geometry.Cast<Transform>().ToArray())
            {
                float x=child.localPosition.x;
                if (x>=BayStart && x<=BayEnd && child.name is "Post" or "Bar" or "Rail")
                    Object.DestroyImmediate(child.gameObject);
            }
            var bay=Group("Bay joinery",bridge);
            bay.localPosition=new((BayStart+BayEnd)*.5f,0,0);
            if (!bridgeJoinery) bridgeJoinery=new GardenJoinery(this,fineRings:true).Build();
            bay.gameObject.AddComponent<MeshFilter>().sharedMesh=bridgeJoinery;
            bay.gameObject.AddComponent<MeshRenderer>().sharedMaterial=art.Surface("BridgeBay");
        }

        // Assemble in metres around the midpoint. Bevels are actual faces, even
        // along the narrow brass mouldings. Stamp all members into one mesh.
        sealed partial class GardenJoinery
        {
            readonly C8P0aBuilder builder;
            readonly List<Vector3> points=new();
            readonly List<Vector4> grain=new();
            readonly List<Color32> finishes=new();
            readonly List<int> triangles=new();
            static readonly int[] Signs={-1,1};

            // RGB is the surface colour. Alpha selects wood, bronze, stone or wet paving.
            static readonly Color32 Walnut=new(95,51,35,0), Red=new(137,51,38,0),
                Ebony=new(56,33,26,0), Cedar=new(134,82,51,0), Teal=new(39,81,77,0),
                Bronze=new(158,99,43,85), Brass=new(214,165,85,85),
                Stone=new(127,134,129,170), Slate=new(76,86,87,170);

            readonly bool fineRings;
            public GardenJoinery(C8P0aBuilder builder,bool fineRings=false)
            {
                this.builder=builder;
                this.fineRings=fineRings;
            }

            void Block(Vector3 at,Vector3 size,Color32 finish,Quaternion? rotation=null)
            {
                var orientation=rotation??Quaternion.identity;
                var profile=builder.Profile(size);
                int first=points.Count;
                var vertices=profile.vertices;
                var normals=profile.normals;
                // Map the long axis along the grain. Store normalised face coordinates
                // separately so colour wear stays at joints, not in repeating UVs.
                int axis=size.y>size.x ? 1 : 0;
                if (size.z>size[axis]) axis=2;
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=Vector3.Scale(vertices[i],size);
                    points.Add(at+orientation*p);
                    int u=axis, v=(u+1)%3, w=(u+2)%3;
                    var n=normals[i];
                    if (Abs(n[u])>.98f) u=w;
                    else if (Abs(n[v])>Abs(n[w])) v=w;
                    grain.Add(new(p[u]+at.x*.37f+at.z,p[v]+at.y+.24f*at.x,
                        vertices[i][u],vertices[i][v]));
                    finishes.Add(finish);
                }
                foreach(int t in profile.triangles) triangles.Add(first+t);
            }

            void Strip(Vector3 a,Vector3 b,float width,float depth,Color32 finish)
            {
                Vector3 dir=b-a;
                Block((a+b)*.5f,new(dir.magnitude,width,depth),finish,
                    Quaternion.Euler(0,0,Atan2(dir.y,dir.x)*Rad2Deg));
            }

            // A closed turned piece. Each sample describes axial position and
            // radius, so the same rings form rail caps, nail heads and petals.
            void Turn(Vector3 origin,Vector3 axis,Color32 finish,float flat,params Vector2[] rings)
            {
                // Tiny pins and leaf ribs do not need the handrail tessellation.
                float radius=0;
                foreach(var ring in rings) radius=Max(radius,ring.y);
                int steps=fineRings || radius>.106f ? 16 : radius>.037f ? 10 : 6;
                var across=Vector3.Cross(axis,Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
                var high=Vector3.Cross(axis,across);
                int first=points.Count;
                for(int j=0;j<rings.Length;j++)
                {
                    var ring=rings[j];
                    for(int k=0;k<=steps;k++)
                    {
                        float t=k/(float)steps;
                        float angle=2*PI*t;
                        var radial=Cos(angle)*across+Sin(angle)*high*flat;
                        points.Add(origin+axis*ring.x+ring.y*radial);
                        finishes.Add(finish);
                        grain.Add(new(ring.x,.38f*t,j/(rings.Length-1f)-.5f,0));
                        if (j==0 || k==0) continue;
                        int a=points.Count-1,b=a-steps-1;
                        triangles.Add(b-1); triangles.Add(b); triangles.Add(a);
                        triangles.Add(a); triangles.Add(a-1); triangles.Add(b-1);
                    }
                }
                int last=points.Count-steps-1;
                for(int k=1;k<steps-1;k++)
                {
                    triangles.Add(first); triangles.Add(first+k+1); triangles.Add(first+k);
                    triangles.Add(last); triangles.Add(last+k); triangles.Add(last+k+1);
                }
            }

            void Stud(Vector3 center,int side) =>
                Turn(center,Vector3.back*side,Brass,1,new(-.006f,.022f),new(.009f,.021f),new(.017f,.012f));

            void Paving()
            {
                Block(new(0,-.17f,0),new(2.5f,.26f,2),new(49,52,50,170));
                // The gaps are below the walk plane. Narrow edge courses carry
                // the drip line, and half stones stagger the three middle courses.
                void Slab(float a,float b,float z,float width,int value)
                {
                    Block(new((a+b)*.5f,-.024f,z),new(b-a-.006f,.048f,width-.006f),
                        new((byte)(value-6),(byte)value,(byte)(value+2),255));
                }
                for(int j=-1;j<=1;j++)
                for(int i=j==0 ? -1 : 0;i<4;i++)
                {
                    float a=-1.25f+(i+(j==0?.5f:0))*.625f;
                    Slab(Max(a,-1.25f),Min(a+.625f,1.25f),j*.52f,.52f,150+(i*7+j*11+20)%15);
                }
                foreach(int side in Signs)
                for(int i=0;i<5;i++)
                {
                    float a=-1.25f+i*.5f;
                    Slab(a,a+.5f,side*.89f,.22f,123+i*3);
                }
            }

            void Column(int end,int side)
            {
                float x=end*1.25f,z=side*1.15f;
                void Layer(float y,float h,float b,Color32 c) =>
                    Block(new(x,y,z),new(b,h,b),c);
                Layer(.047f,.112f,.296f,Slate);
                Layer(.123f,.047f,.286f,Stone);
                Layer(.189f,.096f,.252f,Stone);
                Layer(.252f,.043f,.277f,Stone);
                Layer(.295f,.057f,.246f,Bronze);
                Layer(.326f,.018f,.251f,Brass);
                Layer(1.747f,2.85f,.2f,Red);
                Layer(.393f,.118f,.214f,Teal);
                Layer(.451f,.016f,.219f,Bronze);
                Layer(2.507f,.046f,.226f,Bronze);
                Layer(2.569f,.08f,.253f,Teal);
                Layer(2.632f,.054f,.283f,Walnut);
                // Keep the red notch on the adjacent open bay completely visible.
                if (!(end==-1 && side==1))
                {
                    Layer(1,.182f,.216f,Walnut);
                    foreach(int s in Signs) Layer(1+s*.084f,.014f,.222f,Bronze);
                }
                // Stepped corbel and diagonal knee, facing down the bridge.
                Block(new(x,2.733f,z),new(.49f,.166f,.296f),Red);
                Block(new(x,2.83f,z),new(.68f,.049f,.312f),Teal);
                Block(new(x,2.852f,z),new(.71f,.016f,.322f),Brass);
                Strip(new(x,2.28f,z),new(x-end*.5f,2.79f,z),.107f,.178f,Walnut);
                Strip(new(x-end*.08f,2.4f,z-side*.091f),new(x-end*.45f,2.776f,z-side*.091f),
                    .023f,.016f,Bronze);
                // The copper pin sits proud of its square washer.
                foreach(float y in new[]{.39f,2.735f})
                {
                    float face=z-side*(y<1?.112f:.15f);
                    Block(new(x,y,face),new(.061f,.061f,.014f),Bronze,Quaternion.Euler(0,0,45));
                    Stud(new(x,y,face-side*.007f),side);
                }
            }

            void Railing(int side)
            {
                float z=side*1.15f;
                void Rail(float y,float h,float d,Color32 c) =>
                    Block(new(0,y,z),new(2.31f,h,d),c);
                Rail(.132f,.108f,.131f,Walnut);
                Rail(.196f,.027f,.142f,Teal);
                Rail(.927f,.053f,.117f,Ebony);
                Rail(.962f,.021f,.156f,Bronze);
                Rail(1.012f,.095f,.158f,Walnut);
                Turn(new(0,1.049f,z),Vector3.right,Cedar,.63f,
                    new(-1.11f,.055f),new(-1.03f,.069f),new(1.03f,.069f),new(1.11f,.055f));
                Rail(2.357f,.083f,.104f,Teal);
                Rail(2.306f,.021f,.115f,Bronze);
                for(int i=0;i<4;i++)
                {
                    float u=-.75f+i*.5f;
                    Block(new(u,1.534f,z),new(.052f,2.79f,.075f),Walnut);
                    Block(new(u,1.092f,z),new(.093f,.031f,.111f),Ebony);
                    foreach(float y in new[]{.246f,.859f,1.122f,2.25f})
                        Block(new(u,y,z),new(.081f,.089f,.095f),y>1?Bronze:Red);
                }
                // Pierced lozenges, set above eye height. Keep the lower view open.
                for(int i=-1;i<=1;i++)
                foreach(int a in Signs)
                foreach(int b in Signs)
                    Strip(new(i*.5f,2.609f+a*.208f,z),new(i*.5f+b*.25f,2.609f,z),.037f,.065f,Red);
                foreach(int s in Signs)
                {
                    float u=s*1.098f;
                    Block(new(u,1,z),new(.117f,.18f,.185f),Teal);
                    Block(new(u-s*.057f,1,z),new(.022f,.197f,.196f),Bronze);
                    Stud(new(u,1,z-side*.094f),side);
                    // Cap the end grain of the rolled handrail at the socket.
                    Turn(new(u,1.049f,z),Vector3.right*s,Bronze,.68f,
                        new(-.075f,.071f),new(-.056f,.082f),new(-.04f,.076f));
                    Strip(new(s*1.16f,.57f,z),new(s*.84f,.93f,z),.073f,.11f,Red);
                }
            }

            void Soffit()
            {
                for(int i=-5;i<=5;i++)
                    Block(new(i*.22f,3.154f,0),new(.218f,.076f,2.15f),i%3==0?Walnut:Ebony);
                for(int i=-4;i<=4;i++)
                    Block(new(i*.24f,3.071f,0),new(.076f,.111f,2.23f),Cedar);
                foreach(int s in Signs)
                {
                    float x=s*1.25f;
                    Block(new(x,2.878f,0),new(.206f,.246f,2.96f),Walnut);
                    Block(new(x,2.766f,0),new(.223f,.064f,2.91f),Teal);
                    Block(new(x,2.824f,0),new(.217f,.019f,2.96f),Brass);
                    Block(new(0,2.982f,s*.632f),new(2.43f,.133f,.126f),Red);
                    Block(new(0,2.917f,s*.632f),new(2.46f,.023f,.142f),Bronze);
                    foreach(int side in Signs)
                    {
                        Block(new(x,2.679f,side*.958f),new(.197f,.126f,.59f),Red);
                        Block(new(x,2.625f,side*.958f),new(.212f,.042f,.615f),Teal);
                        Block(new(x,2.562f,side*.991f),new(.18f,.094f,.36f),Walnut);
                        // Splayed bracket under the tie beam.
                        Block(new(x,2.52f,side*.819f),new(.122f,.101f,.776f),Red,
                            Quaternion.Euler(side*33,0,0));
                        // Recessed chevron on the inner cheek of each bracket.
                        var toe=new Vector3(x-s*.065f,2.35f,side*1.076f);
                        var head=new Vector3(x-s*.065f,2.71f,side*.522f);
                        Block((toe+head)*.5f,new(.018f,.041f,.655f),Teal,
                            Quaternion.Euler(side*33,0,0));
                        foreach(var pin in new[]{.12f,.84f})
                            Turn(Vector3.Lerp(toe,head,pin),Vector3.left*s,Brass,1,
                                new(0,.022f),new(.011f,.024f),new(.02f,.012f));
                    }
                }
                // Inset octagonal panel echoes the framing window and gate rosette.
                Block(new(0,2.994f,0),new(1.066f,.071f,1.066f),Teal);
                for(int i=0;i<8;i++)
                {
                    float a=i*45f;
                    Vector3 axis=Quaternion.Euler(0,a,0)*Vector3.forward;
                    void Piece(float radius,float y,float length,float width,float height,Color32 tone) =>
                        Block(axis*radius+Vector3.up*y,new(length,height,width),tone,Quaternion.Euler(0,a,0));
                    Piece(.449f,2.924f,.37f,.062f,.086f,Walnut);
                    Piece(.449f,2.882f,.366f,.019f,.017f,Brass);
                    Piece(.355f,2.946f,.297f,.022f,.036f,Bronze);
                    Turn(Vector3.up*2.946f,axis,Brass,.63f,new(.063f,.024f),
                        new(.151f,.057f),new(.212f,.061f),new(.269f,.038f),new(.321f,.005f));
                    var between=Quaternion.Euler(0,22.5f,0)*axis;
                    Turn(Vector3.up*2.953f,between,Bronze,.54f,new(.089f,.012f),
                        new(.19f,.04f),new(.251f,.024f),new(.284f,.005f));
                    Piece(.09f,2.905f,.082f,.046f,.052f,Bronze);
                }
                foreach(int u in Signs)
                foreach(int v in Signs)
                    Turn(new(.432f*u,2.965f,.432f*v),Vector3.down,Bronze,1,
                        new(0,.034f),new(.016f,.034f),new(.031f,.018f));
                Turn(Vector3.up*2.918f,Vector3.down,Brass,1,
                    new(0,.082f),new(.043f,.086f),new(.057f,.06f),new(.072f,.028f));
            }

            public Mesh Build()
            {
                Paving();
                foreach(int side in Signs)
                {
                    foreach(int end in Signs) Column(end,side);
                    Railing(side);
                }
                Soffit();
                return Bake("Covered bridge centre bay");
            }

            public Mesh Bake(string name)
            {
                var mesh=new Mesh { name=name };
                if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0,grain);
                mesh.SetColors(finishes);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                if(fineRings) mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
