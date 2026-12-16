using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // The five bays travel as a single mesh, shared by A, B and E.
        // The source across the water and the framing ghost keep their silhouettes.
        const float BayPitch = 2.5f;
        Mesh bridgeJoinery;

        void FitBridgeBays(Transform bridge)
        {
            // Preserve both red Notch renderers, stringers, roof and the separate
            // collision hierarchy. The paving includes its own recessed bed.
            var geometry=bridge.Find("Geometry");
            foreach(var child in geometry.Cast<Transform>().ToArray())
                if (child.name is "Deck" or "Post" or "Bar" or "Rail")
                    Object.DestroyImmediate(child.gameObject);

            var bay=Group("Bay joinery",bridge);
            bay.localPosition=new(data.span*.5f,0,0);
            if (!bridgeJoinery) bridgeJoinery=new GardenJoinery(this,fineRings:true).Build();
            bay.gameObject.AddComponent<MeshFilter>().sharedMesh=bridgeJoinery;
            bay.gameObject.AddComponent<MeshRenderer>().sharedMaterial=art.Surface("BridgeBay");
        }

        // Assemble in metres about the midpoint. Alpha encodes the finish.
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

            bool plainBay;
            readonly bool fineRings;
            public GardenJoinery(C8P0aBuilder builder,bool fineRings=false)
            {
                this.builder=builder;
                this.fineRings=fineRings;
            }

            void Block(Vector3 at,Vector3 size,Color32 finish,Quaternion? rotation=null)
            {
                var orientation=rotation??Quaternion.identity;
                // Keep the full chamfers for stone, columns and rails. On the
                // flanking bays the thin inlays and slats have a square section.
                var profile=plainBay && finish.a<160 && Min(size.x,Min(size.y,size.z))<.08f
                    ? Resources.GetBuiltinResource<Mesh>("Cube.fbx") : builder.Profile(size);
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
                int steps=(fineRings && !plainBay) || radius>.106f ? 16 : radius>.037f ? 10 : 6;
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

            void Paving(float center)
            {
                // Slight tonal variation ties the stones to the span, not to
                // a repeating panel. All top faces remain at the walk plane.
                // The gaps are below the walk plane. Narrow edge courses carry
                // the drip line, and half stones stagger the three middle courses.
                void Slab(float a,float b,float z,float width,int value)
                {
                    value+=RoundToInt(6*Sin((center+a)*4.9f+z*7.2f));
                    Block(new(center+(a+b)*.5f,-.024f,z),new(b-a-.006f,.048f,width-.006f),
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

            void Column(float x,int side)
            {
                float z=side*1.15f;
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
                if (!(side==1 && (x==-1.25f || x==-3.75f)))
                {
                    Layer(1,.182f,.216f,Walnut);
                    foreach(int s in Signs) Layer(1+s*.084f,.014f,.222f,Bronze);
                }
                // Stepped corbel and diagonal knee, facing down the bridge.
                bool terminal=Abs(x)==6.25f;
                Block(new(x,2.733f,z),new(terminal?.39f:.49f,.166f,.296f),Red);
                Block(new(x,2.83f,z),new(terminal?.43f:.68f,.049f,.312f),Teal);
                Block(new(x,2.852f,z),new(terminal?.45f:.71f,.016f,.322f),Brass);
                foreach(int dir in Signs)
                {
                    if (x*dir>=6.25f) continue;
                    Strip(new(x,2.28f,z),new(x+dir*.5f,2.79f,z),.107f,.178f,Walnut);
                    Strip(new(x+dir*.08f,2.4f,z-side*.091f),new(x+dir*.45f,2.776f,z-side*.091f),
                        .023f,.016f,Bronze);
                }
                // The copper pin sits proud of its square washer.
                if (plainBay) return;
                foreach(float y in new[]{.39f,2.735f})
                {
                    float face=z-side*(y<1?.112f:.15f);
                    Block(new(x,y,face),new(.061f,.061f,.014f),Bronze,Quaternion.Euler(0,0,45));
                    Stud(new(x,y,face-side*.007f),side);
                }
            }

            void Railing(float center,int side)
            {
                float z=side*1.15f;
                void Rail(float y,float h,float d,Color32 c) =>
                    Block(new(center,y,z),new(2.31f,h,d),c);
                Rail(.132f,.108f,.131f,Walnut);
                Rail(.196f,.027f,.142f,Teal);
                Rail(.927f,.053f,.117f,Ebony);
                Rail(.962f,.021f,.156f,Bronze);
                Rail(1.012f,.095f,.158f,Walnut);
                Turn(new(center,1.049f,z),Vector3.right,Cedar,.63f,
                    new(-1.11f,.055f),new(-1.03f,.069f),new(1.03f,.069f),new(1.11f,.055f));
                Rail(2.357f,.083f,.104f,Teal);
                Rail(2.306f,.021f,.115f,Bronze);
                for(int i=0;i<4;i++)
                {
                    float u=center-.75f+i*.5f;
                    if(plainBay && Abs(center)<4 && (i==1 || i==2))
                    {
                        Block(new(u,.532f,z),new(.052f,.779f,.075f),Walnut);
                        Block(new(u,2.617f,z),new(.052f,.617f,.075f),Walnut);
                    }
                    else Block(new(u,1.534f,z),new(.052f,2.79f,.075f),Walnut);
                    if (plainBay)
                    {
                        Block(new(u,1.103f,z),new(.078f,.061f,.095f),Bronze);
                        Block(new(u,.241f,z),new(.078f,.078f,.095f),Red);
                        continue;
                    }
                    Block(new(u,1.092f,z),new(.093f,.031f,.111f),Ebony);
                    foreach(float y in new[]{.246f,.859f,1.122f,2.25f})
                        Block(new(u,y,z),new(.081f,.089f,.095f),y>1?Bronze:Red);
                }
                // The bank bays get a low comb. In the next pair the
                // two middle bars stop at the sill, opening a moon fan.
                if(plainBay && Abs(center)>4)
                {
                    foreach(int d in Signs)
                    for(int k=0;k<3;k++)
                    {
                        float x=center+d*(.195f+.171f*k);
                        Block(new(x,.556f,z),new(.027f,.69f,.046f),Teal);
                    }
                    Rail(.66f,.041f,.063f,Red);
                }
                if(plainBay && Abs(center)<4)
                {
                    Hoop(new(center,1.69f,z),.559f,.039f,.061f,Teal,24);
                    Hoop(new(center,1.69f,z),.531f,.009f,.052f,Brass,24);
                    foreach(int d in Signs)
                    foreach(int e in Signs)
                        Strip(new(center+d*.396f,1.69f+e*.396f,z),
                            new(center+d*.75f,1.69f+e*.569f,z),.046f,.058f,Red);
                }
                // Pierced lozenges frame only the central lotus.
                if (!plainBay)
                {
                    for(int i=-1;i<=1;i++)
                    foreach(int a in Signs)
                    foreach(int b in Signs)
                        Strip(new(i*.5f,2.609f+a*.208f,z),new(i*.5f+b*.25f,2.609f,z),.037f,.065f,Red);
                }
                foreach(int s in Signs)
                {
                    float u=center+s*1.098f;
                    Block(new(u,1,z),new(.117f,.18f,.185f),Teal);
                    Block(new(u-s*.057f,1,z),new(.022f,.197f,.196f),Bronze);
                    Strip(new(center+s*1.16f,.57f,z),new(center+s*.84f,.93f,z),.073f,.11f,Red);
                    if (plainBay) continue;
                    Stud(new(u,1,z-side*.094f),side);
                    // Cap the end grain of the rolled handrail at the socket.
                    Turn(new(u,1.049f,z),Vector3.right*s,Bronze,.68f,
                        new(-.075f,.071f),new(-.056f,.082f),new(-.04f,.076f));
                }
            }

            void Soffit(float center)
            {
                for(int i=-5;i<=5;i++)
                    Block(new(center+i*.22f,3.154f,0),new(.218f,.076f,2.15f),i%3==0?Walnut:Ebony);
                for(int i=-4;i<=4;i++)
                    Block(new(center+i*.24f,3.071f,0),new(.076f,.111f,2.23f),Cedar);
                foreach(int side in Signs)
                {
                    Block(new(center,2.982f,side*.632f),new(2.43f,.133f,.126f),Red);
                    Block(new(center,2.917f,side*.632f),new(2.46f,.023f,.142f),Bronze);
                }
            }

            // One tie per column pair. Adjacent bays meet on this same timber.
            void Tie(float x)
            {
                int s=x<0 ? -1 : 1;
                Block(new(x,2.878f,0),new(.206f,.246f,2.96f),Walnut);
                Block(new(x,2.766f,0),new(.223f,.064f,2.91f),Teal);
                Block(new(x,2.824f,0),new(.217f,.019f,2.96f),Brass);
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
                    if (plainBay) continue;
                    foreach(var pin in new[]{.12f,.84f})
                        Turn(Vector3.Lerp(toe,head,pin),Vector3.left*s,Brass,1,
                            new(0,.022f),new(.011f,.024f),new(.02f,.012f));
                }
            }

            void Lotus()
            {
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

            void Threshold(int end)
            {
                // Quarter-metre end stones sit between the last column and the
                // bank. A short return closes the exposed end of the ceiling.
                foreach(int side in Signs)
                {
                    Block(new(end*6.375f,-.024f,side*.5f),new(.244f,.048f,.994f),new(128,133,132,255));
                    Block(new(end*6.375f,3.119f,side*.52f),new(.25f,.122f,1.04f),Walnut);
                    Block(new(end*6.455f,2.88f,side*1.15f),new(.026f,.27f,.271f),Teal);
                }
                Block(new(end*6.453f,3.056f,0),new(.072f,.087f,2.72f),Red);
                Block(new(end*6.453f,3.013f,0),new(.076f,.018f,2.74f),Bronze);
            }

            public Mesh Build()
            {
                Block(new(0,-.17f,0),new(builder.data.span,.26f,2),new(49,52,50,170));
                for(int i=-2;i<=2;i++)
                {
                    plainBay=i!=0;
                    float center=i*BayPitch;
                    Paving(center);
                    Soffit(center);
                    foreach(int side in Signs)
                    {
                        // The second bay is open on the two red markers' side.
                        if (i==-1 && side==1) continue;
                        Railing(center,side);
                    }
                    if (i==0) Lotus();
                }
                for(int i=0;i<6;i++)
                {
                    float x=(i-2.5f)*BayPitch;
                    plainBay=Abs(x)>1.25f;
                    foreach(int side in Signs) Column(x,side);
                    Tie(x);
                }
                foreach(int end in Signs) Threshold(end);
                return Bake("Covered bridge five bays");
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
