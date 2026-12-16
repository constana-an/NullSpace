using System.Linq;
using NullSpace.Playtests;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void MountainDetails(C8Courtyard court)
        {
            // Give the original cavities and their borrowed counterparts the same
            // wet limestone surface. Mesh bounds and its three bores remain intact.
            Mesh limestone=null;
            foreach(var stone in new[]{court.tunnel.crops[0].source,court.tunnel.crops[0].solid,court.leaf.crops[0].solid})
            {
                var wall=stone.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("ThreeBores"));
                var filter=wall.GetComponent<MeshFilter>();
                if(!limestone) limestone=Weather(filter.sharedMesh);
                filter.sharedMesh=limestone;
                wall.sharedMaterial=art.Surface("GardenCraft");
            }

            static Mesh Weather(Mesh source)
            {
                var rock=Object.Instantiate(source);
                rock.name="Weathered limestone";
                var bounds=rock.bounds;
                var normals=rock.normals;
                var tint=new Color32[rock.vertexCount];
                var uv=new System.Collections.Generic.List<Vector4>();
                var verts=rock.vertices;
                for(int i=0;i<verts.Length;i++)
                {
                    var delta=verts[i]-bounds.center;
                    var normal=normals[i];
                    float top=Vector3.Dot(normal,Vector3.up);
                    float angle=Vector3.Dot(normal,delta.normalized);
                    var color=Color.Lerp(new Color(.23f,.31f,.29f),new Color(.61f,.64f,.55f),.56f+.55f*angle);
                    if(top>.45f) color=Color.Lerp(color,new Color(.37f,.48f,.21f),top*.8f);
                    color.a=170/255f;
                    tint[i]=color;
                    uv.Add(new(delta.x+.52f*delta.z,delta.y+.39f*delta.z,0,0));
                }
                rock.SetUVs(0,uv);
                rock.colors32=tint;
                return rock;
            }

            var vault=Craft("Moss vault",j=>j.Vault());
            var blade=Craft("Leaf venation",j=>j.Blade());
            // A leaf can also be seen inside the stone and passage crops. Its own
            // coordinates run from 0 to .825, with the bitten edge on the +Z side.
            var original=court.leaf.crops[0].source.transform;
            var solids=new[]{court.tunnel,court.leaf}.SelectMany(w=>w.crops).Select(o=>o.solid.transform);
            foreach(var root in solids.Prepend(original))
            {
                var leaf=root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t=>t.name.StartsWith("Source_Leaf"));
                if(!leaf) continue;
                foreach(var r in leaf.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.name is "Rib" or "Vein" or "Lamina") Object.DestroyImmediate(r.gameObject);
                Install(leaf,blade,scale:.05f);
            }
            foreach(var window in new[]{court.tunnel,court.leaf})
                Install(window.crops[1].solid.transform,vault,scale:.25f);
            DressCopingOnC(court.tunnel.Of(C8Window.Piece.Passage).solid.transform);
            DressGalleryCheekOnC(court.tunnel.Of(C8Window.Piece.Passage).solid.transform);
            Install(scenery,Craft("Bamboo culms",j=>j.Culms()),backdrop:true);
            var voussoirs=Craft("Gorge arch stones",j=>j.GorgeArch());
            for(int i=0;i<4;i++)
                Install(scenery,voussoirs,new(33.2f+7.2f*i,0,8),backdrop:true);
            Install(scenery,Craft("Vermilion gate",j=>j.RedGate()),new(62.2f,3.6f,0),backdrop:true);
        }

        void DressCopingOnC(Transform loan)
        {
            // This is C's real, borrowed passage (local scale four), not
            // the three-bore source, fixed cliff platform, or D's loan.
            // Collision is a separate sibling. Work on the visual vault
            // only and retain its underside height and both opening ends.
            var vault=loan.Find("Geometry/Vault");
            if (!vault || vault.GetComponent<Collider>())
                throw new System.InvalidOperationException("C coping needs the separate visual vault");
            const float topCourse=.063f;
            vault.localPosition-=Vector3.up*(topCourse*.5f);
            vault.localScale-=new Vector3(0,topCourse,.013f);
            Install(loan,Craft("C vault coping and drip",j=>j.CVaultCoping()),scale:.25f,backdrop:true);
        }

        void DressGalleryCheekOnC(Transform loan)
        {
            // Only the +Z face seen from the high walk. The artist's cheeks
            // are separate from the collision boxes; C and D shared this mesh.
            var geo=loan.Find("Geometry");
            var cheek=geo.Cast<Transform>().Single(t=>t.name=="Cheek" && t.localPosition.z>0);
            if (cheek.GetComponent<Collider>())
                throw new System.InvalidOperationException("C gallery cheek must be visual only");
            var filter=cheek.GetComponent<MeshFilter>();
            var backing=Object.Instantiate(filter.sharedMesh);
            backing.name="C gallery cheek recessed backing";
            var points=backing.vertices;
            const float setBack=.064f;
            float offset=setBack/(loan.lossyScale.z*cheek.localScale.z);
            // The stock profile's outer plane and its chamfers are in this
            // positive band. Leave the inside face, lamps, and collision alone.
            for(int i=0;i<points.Length;i++)
                if(points[i].z>.28f) points[i].z-=offset;
            backing.vertices=points;
            backing.RecalculateBounds();
            filter.sharedMesh=backing;
            Install(loan,Craft("C gallery cheek ashlar",j=>j.CGalleryCheek()),scale:.25f,backdrop:true);
        }

        sealed partial class GardenJoinery
        {
            public void CGalleryCheek()
            {
                // Four broad courses in metres, with staggered load-bearing
                // joints. The dark footing meets the old groove bed; the two
                // slightly deeper quoins return onto the ends, outside the bore.
                float[] heights={.026f,.423f,1.124f,2.037f,2.942f};
                float[][] courses={
                    new[]{-.006f,1.14f,3.22f,5.66f,7.55f,8.84f,10.006f},
                    new[]{-.006f,.64f,2.11f,3.87f,6.08f,7.91f,9.21f,10.006f},
                    new[]{-.006f,1.17f,2.74f,4.81f,6.45f,8.47f,9.11f,10.006f},
                    new[]{-.006f,.58f,2.42f,4.04f,5.81f,7.66f,9.43f,10.006f}
                };
                for(int row=0;row<4;row++)
                {
                    var joints=courses[row];
                    float l=heights[row]+(row==0?0:.013f),h=heights[row+1]-.013f;
                    for(int bay=0;bay<joints.Length-1;bay++)
                    {
                        bool shoulder=bay==0 || bay==joints.Length-2;
                        float a=joints[bay]+(bay==0?0:.016f);
                        float b=joints[bay+1]-(bay==joints.Length-2?0:.016f);
                        float z=(row==0?2.010f:2.002f)+.0047f*Sin(row*7.74f+bay*13.22f);
                        float depth=shoulder?.231f:.124f;
                        int tone=(row==0?99:125)+RoundToInt(5*Cos(row*1.22f+bay*2.67f))+
                            (shoulder && row>0 ? 4 : 0);
                        Block(new((a+b)*.5f,(l+h)*.5f,z-depth*.5f),new(b-a,h-l,depth),
                            new((byte)tone,(byte)(tone+9),(byte)(tone+7),170));
                    }
                }
            }

            public void CVaultCoping()
            {
                // Metres at the borrowed size. A bed under six large flags
                // keeps the mortar joints from exposing the sky. Each flank
                // drains outward, so the bridge still reads as a heavy vault.
                Block(new(5,3.408f,0),new(9.962f,.133f,3.9f),new(111,118,111,170));
                float[][] courses={new[]{.011f,3.02f,6.47f,9.99f},new[]{.014f,2.27f,6.91f,9.989f}};
                byte[] tint={154,145,151,147,157,143};
                for(int side=0;side<2;side++)
                {
                    float sign=side==0?-1:1;
                    var seams=courses[side];
                    for(int bay=0;bay<3;bay++)
                    {
                        float a=seams[bay]+(bay==0?0:.019f),b=seams[bay+1]-(bay==2?0:.019f);
                        float y=3.625f+.012f*Sin(2.16f*bay+1.86f*side);
                        byte t=tint[side*3+bay];
                        int first=points.Count;
                        Block(new((a+b)*.5f,(y+3.449f)*.5f,sign*1.008f),new(b-a,y-3.449f,1.969f),
                            new(t,(byte)(t+1),(byte)(t-7),170));
                        for(int k=first;k<points.Count;k++)
                        {
                            Vector3 q=points[k];
                            q.y-=.028f*Abs(q.z)*.5f;
                            points[k]=q;
                        }
                    }
                    // A compressed ashlar lip below the drip; it terminates
                    // before the end voussoirs and never wraps into the bore.
                    float[] joints={.056f,1.78f,4.39f,7.12f,9.944f};
                    for(int j=0;j<joints.Length-1;j++)
                    {
                        float a=joints[j],b=joints[j+1];
                        byte t=(byte)(101+RoundToInt(6*Sin(2.41f*j+side)));
                        Block(new((a+b)*.5f,3.263f,sign*1.969f),new(b-a-.021f,.167f,.096f),
                            new(t,(byte)(t+8),(byte)(t+6),170));
                    }
                }
            }

            public void Vault()
            {
                // The collision cheeks start 1.42 m from the centre. Recess the
                // courses into them and keep the two blue water marks exposed.
                foreach(int s in Signs)
                {
                    for(int row=0;row<5;row++)
                    for(int i=0;i<13;i++)
                    {
                        float x=i*.84f-(row%2)*.42f;
                        float a=Max(0,x),b=Min(10,x+.84f);
                        if (b-a<.05f) continue;
                        float y=row*.384f+.192f;
                        byte tone=(byte)(124+11*Sin(53*i+12*row+s));
                        Block(new((a+b)/2,y,s*1.456f),new(b-a-.013f,.371f,.14f+.025f*Cos(i*13)),
                            new(tone,(byte)(tone+10),(byte)(tone+9),153));
                    }
                    for(int k=0;k<5;k++)
                    {
                        float x=1.104f+1.948f*k;
                        Block(new(x,.121f,1.362f*s),new(1.759f,.233f,.183f),new(108,123,117,153));
                        Block(new(x,.248f,1.365f*s),new(1.727f,.037f,.191f),Slate);
                        Block(new(x,.538f,1.363f*s),new(1.784f,.062f,.124f),new(134,143,129,153));
                        Block(new(x,1.782f,1.37f*s),new(1.762f,.102f,.127f),new(132,135,124,153));
                    }
                    for(int i=0;i<10;i++)
                    {
                        Block(new(i+.5f,.017f,s*.84f),new(.99f,.034f,.22f),i%3==1?Stone:Slate);
                        // Lip and scupper cuts keep the blue marks readable in shadow.
                        Block(new(i+.5f,.018f,s*1.189f),new(.97f,.04f,.071f),Slate);
                        Block(new(i+.5f,.016f,s*.983f),new(.982f,.033f,.042f),Ash);
                        // The channel continues behind the rib bases. Recess a
                        // pair of short stone covers into each lip, clear of the path.
                        foreach(float offset in new[]{.218f,.782f})
                            Block(new(i+offset,.026f,s*1.083f),new(.108f,.026f,.176f),Slate);
                        Block(new(i+.5f,.683f,s*1.363f),new(.988f,.052f,.109f),Ash);
                    }
                }
                // Two pairs of bronze sconces are recessed behind the pilaster faces.
                // They share the vault mesh and its local lighting, including D's copy.
                foreach(float x in new[]{3.052f,6.948f})
                foreach(int s in Signs)
                {
                    Vector3 At(float u,float h,float z)=>new(x+u,1.22f+h,s*z);
                    Block(At(0,0,1.369f),new(.343f,.57f,.104f),Slate);
                    Block(At(0,0,1.31f),new(.289f,.51f,.054f),Bronze);
                    Block(At(0,0,1.269f),new(.212f,.382f,.054f),Paper);
                    foreach(int side in Signs)
                    {
                        Block(At(0,side*.214f,1.29f),new(.31f,.053f,.15f),Ebony);
                        Block(At(0,side*.184f,1.28f),new(.268f,.015f,.137f),Brass);
                        Block(At(side*.114f,0,1.26f),new(.024f,.386f,.071f),Walnut);
                        Block(At(0,side*.12f,1.232f),new(.2f,.011f,.017f),Bronze);
                    }
                    if(x<5) Block(At(0,0,1.23f),new(.013f,.38f,.013f),Bronze);
                    else
                    {
                        foreach(int a in Signs)
                        foreach(int b in Signs)
                            Beam(At(0,a*.116f,1.227f),At(b*.105f,0,1.227f),.012f,.014f,Bronze);
                    }
                    foreach(int side in Signs)
                    {
                        Block(At(side*.159f,0,1.311f),new(.022f,.498f,.104f),Teal);
                        Band(At(side*.123f,.217f,1.211f),Vector3.forward,.014f,.018f,Gold);
                        Band(At(side*.123f,-.217f,1.211f),Vector3.forward,.014f,.018f,Gold);
                    }
                }
                // Slabs sit below the leaf. End seams are offset from the
                // drain covers. Do not bridge either of the blue channels.
                for(int k=0;k<14;k++)
                {
                    byte t=(byte)(137+7*Sin(k*9.82f));
                    Block(new((k+.5f)*10/14,.001f,0),new(10f/14-.009f,.018f,1.453f),
                        new(t,(byte)(t+5),(byte)(t+4),156));
                }
                // Shared radial joints along an ellipse. The ribs carry
                // past the flat soffit at the portals and continue down to the plinth.
                for(int bay=0;bay<6;bay++)
                {
                    float x=.13f+bay*1.948f;
                    if(bay is 0 or 2 or 5)
                    foreach(int s in Signs)
                    {
                        var face=new Vector3(x,1.456f,s*1.24f);
                        Block(face,new(.211f,.211f,.031f),Teal,Quaternion.Euler(0,0,45));
                        Rosette(face-Vector3.forward*s*.017f,Vector3.back*s,.085f,bay==2?6:8);
                    }
                    foreach(int s in Signs)
                    {
                        Block(new(x,.119f,s*1.35f),new(.439f,.238f,.285f),new(110,121,114,154));
                        Block(new(x,.316f,s*1.34f),new(.38f,.144f,.251f),new(130,134,124,154));
                        Block(new(x,.422f,s*1.345f),new(.412f,.064f,.279f),new(162,156,133,154));
                        for(int j=0;j<3;j++)
                            Block(new(x,.649f+.397f*j,s*1.34f),new(.269f,.391f,.211f),new(151,151,138,154));
                        Block(new(x,1.599f,s*1.34f),new(.308f,.072f,.236f),Slate);
                        Block(new(x,1.653f,s*1.34f),new(.334f,.03f,.257f),Bronze);
                        Block(new(x,1.736f,s*1.344f),new(.363f,.124f,.268f),new(168,161,142,154));
                        Block(new(x,1.834f,s*1.352f),new(.412f,.071f,.291f),new(146,142,125,154));
                    }
                    for(int j=0;j<15;j++)
                    {
                        // Bend the chamfered profile onto concentric rings.
                        // Separate the bed faces by a 5 mm mortar joint.
                        float depth=j==7?.286f:.198f;
                        float pitch=PI/15;
                        float width=(pitch-.004f)*1.2f;
                        int start=points.Count;
                        Block(new(x,0,0),new(.275f,width,depth),
                            j==7 ? new(184,168,135,154) : (j+bay)%3==0 ? new(157,151,134,154) : new(145,145,135,154));
                        for(int k=start;k<points.Count;k++)
                        {
                            var p=points[k];
                            float angle=pitch*(j+.5f)+p.y/1.2f;
                            points[k]=new(p.x,1.86f+(1.02f+p.z)*Sin(angle),(1.35f+p.z)*Cos(angle));
                            var uv=grain[k];
                            grain[k]=new(uv.x+.217f*j,uv.y+.489f*bay,uv.z,uv.w);
                        }
                    }
                    if(bay==5) continue;
                    for(int i=-5;i<=5;i++)
                    {
                        float a=i*.277f;
                        float seam=.974f+.289f*Sin(i*4.1f+bay*1.43f);
                        for(int part=0;part<2;part++)
                        {
                            float lo=part==0?.122f:seam,hi=part==0?seam:1.826f;
                            byte t=(byte)(117+9*Cos(3*i+13*bay+5*part));
                            Block(new(x+(lo+hi)*.5f,1.86f+1.06f*Cos(a),1.365f*Sin(a)),
                                new(hi-lo-.01f,.158f,.395f),new(t,(byte)(t+10),(byte)(t+9),153),
                                Quaternion.Euler(a*Rad2Deg,0,0));
                        }
                    }
                }
            }

            public void Blade()
            {
                const int cuts=32;
                const float dx=16.5f/cuts;
                float Half(int i)=>.64f+1.22f*Sin(i*PI/(cuts-1));
                float Edge(int i,int side)=>Half(i)-(side>0 && i is 11 or 12?.78f:0);
                for(int i=0;i<cuts;i++)
                {
                    float w=Half(i),v=Edge(i,1),x=i*dx;
                    // Preserve the contact surface of the 32 collision slices.
                    int start=points.Count;
                    foreach(float u in new[]{x,x+dx})
                    foreach(float z in new[]{-w,v})
                    {
                        points.Add(new(u,0,z));
                        grain.Add(new(u,z,0,0));
                        finishes.Add(new(69,128,64,216));
                    }
                    triangles.AddRange(new[]{start,start+1,start+2,start+2,start+1,start+3});
                    Block(new(x+dx/2,-.126f,(v-w)/2),new(dx,.228f,w+v-.29f),new(37,73,48,215));
                    foreach(int side in Signs)
                    {
                        // Roll the margin down between adjacent slice corners,
                        // stopping at both cut ends of the missing bite.
                        bool Cut(int j)=>side>0 && j is 11 or 13;
                        int index=points.Count;
                        float width=Edge(i,side);
                        for(int j=i;j<=i+1;j++)
                        {
                            float outer=Cut(j) ? width : Max(Edge(Max(0,j-1),side),Edge(Min(cuts-1,j),side));
                            void Rim(float y,float d,Color32 tint)
                            {
                                points.Add(new(j*dx,y,d*side));
                                grain.Add(new(j*dx,d*side,0,0));
                                finishes.Add(tint);
                            }
                            Rim(0,width,new(76,123,52,217));
                            Rim(0,outer+.006f,new(76,123,52,217));
                            // Split the normal where the flat tissue turns down.
                            Rim(0,outer+.006f,new(114,147,58,218));
                            Rim(-.062f,outer-.011f,new(118,145,54,218));
                            Rim(-.168f,outer-.054f,new(47,85,44,218));
                            Rim(-.24f,width-.145f,new(37,73,48,218));
                        }
                        for(int j=index;j<index+5;j++)
                        {
                            if(j==index+1) continue;
                            int a=side>0?j+1:j+6,b=side>0?j+6:j+1;
                            triangles.AddRange(new[]{j,a,b,b,a,j+7});
                        }
                        if(Cut(i))
                        {
                            float prior=Edge(i-1,side);
                            Block(new(x,-.076f,(width+prior)/2),new(.021f,.157f,Abs(prior-width)+.024f),new(113,141,58,215));
                        }
                    }
                }
                Turn(new(0,-.016f,0),Vector3.right,new(181,179,81,215),.56f,
                    new(0,.084f),new(5,.066f),new(12,.049f),new(16.5f,.014f));
                for(int i=0;i<15;i++)
                foreach(int s in Signs)
                {
                    float x=.28f+i*.999f+(s==1?.16f:0)+.087f*Sin(13.8f*i+s*1.25f);
                    float sweep=Min(1.19f+.23f*Sin(3*i+s),16.13f-x);
                    // Fit each rib and its branches inside the narrowest crossed
                    // terrace. Include the fork tips on both sides of the notch.
                    float width=2;
                    for(int j=(int)(x/dx);j<=Min(cuts-1,(int)((x+sweep+.24f)/dx));j++)
                        width=Min(width,Edge(j,s));
                    Vector3 At(float u)=>new(x+sweep*(.38f*u+.62f*u*u),.001f,s*width*.958f*u);
                    byte hue=(byte)(143+19*Sin(7*i+3*s));
                    var straw=new Color32(hue,(byte)(hue+25),73,215);
                    var thread=new Color32(112,152,68,215);
                    for(int k=0;k<6;k++)
                    {
                        float u=k/6f;
                        float r=.004f+.024f*(1-u);
                        Rod(At(u),At(u+1/6f),r,straw,(r-.004f)/r);
                        foreach(int hand in Signs)
                        {
                            float v=u+(hand<0?.04f:.11f);
                            Vector3 p=Vector3.Lerp(At(u),At(u+1/6f),(v-u)*6);
                            float reach=Min(1-v,.19f+.05f*Sin(k*4+i));
                            Vector3 tip=At(v+reach)+Vector3.right*(hand*reach*1.21f);
                            Vector3 bend=Vector3.Lerp(p,tip,.47f)-Vector3.right*(hand*.026f);
                            Rod(p,bend,.009f-.004f*u,thread,.62f);
                            Rod(bend,tip,.0056f-.0025f*u,thread,.22f);
                        }
                    }
                }
            }

            public void Culms()
            {
                for(int i=0;i<12;i++)
                {
                    int s=i<7?1:-1;
                    var foot=new Vector3(20.6f+(i%7)*.61f,3.44f,s*(3.40f+.19f*Sin(12*i)));
                    Vector3 axis=new Vector3(.12f*Sin(i*5),1,s*.087f).normalized;
                    float h=.46f+.075f*Sin(i*13);
                    var reed=new Color32((byte)(77+16*Sin(i)),(byte)(113+i*3),54,215);
                    Rod(foot,foot+axis*h*9,.051f,reed,.57f);
                    for(int k=1;k<=8;k++)
                    {
                        var p=foot+axis*h*k;
                        float r=.058f-.0023f*k;
                        Band(p,axis,r,.039f,new(145,156,75,215));
                        if((k+i)%3!=0) continue;
                        var v=new Vector3(.42f*Cos(i*k),.32f,-.16f*s);
                        Rod(p,p+v,.018f,reed,.31f);
                        for(int j=-2;j<=2;j++)
                        {
                            var blade=new Vector3(j*.105f,.12f-.086f*Abs(j),.16f*Sin(i+j)).normalized;
                            Turn(p+v*(.9f+.04f*j),blade,Moss,.19f,new(0,.004f),new(.093f,.034f),new(.257f,.001f));
                        }
                    }
                }
            }

            public void GorgeArch()
            {
                // Extend the existing elliptical soffit through the face of the
                // bridge. Each wedge is closed and has a separate bearing edge.
                const int count=22;
                for(int k=0;k<count;k++)
                {
                    byte v=(byte)(138+15*Sin(k*13.1f));
                    Color32 tone=new(v,(byte)(v+2),(byte)(v-8),152);
                    Vector3 Corner(int index)
                    {
                        bool last=(index&1)!=0,outer=(index&2)!=0;
                        float a=PI*(k+(last?.985f:.015f))/count;
                        float r=outer?.344f:-.052f;
                        return new((3.26f+r)*Cos(a),4.43f+(2.34f+r)*Sin(a),(index<4?-1:1)*1.124f);
                    }
                    void Face(int a,int b,int c,int d,Color32 tint)
                    {
                        int first=points.Count;
                        foreach(int j in new[]{a,b,c,d})
                        {
                            var p=Corner(j);
                            points.Add(p);
                            float u=j==a || j==d?-.5f:.5f, w=j==a || j==b?-.5f:.5f;
                            grain.Add(new(u*Vector3.Distance(Corner(a),Corner(b))+k,
                                w*Vector3.Distance(Corner(a),Corner(d)),u,w));
                            finishes.Add(tint);
                        }
                        triangles.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
                    }
                    Face(0,1,3,2,tone);
                    Face(4,6,7,5,tone);
                    Face(0,4,5,1,Bed);
                    Face(2,3,7,6,Dry);
                    Face(0,2,6,4,Slate);
                    Face(1,5,7,3,Slate);
                }
                foreach(int s in Signs)
                {
                    float x=3.6f*s;
                    // Half a pilaster on each side of the joint.
                    for(int i=0;i<13;i++)
                    {
                        float h=4.29f-i*.406f;
                        Block(new(x-s*.201f,h,0),new(.394f,.396f,2.246f),i<8?Dry:Bed);
                    }
                    Block(new(x-s*.236f,4.405f,0),new(.461f,.194f,2.408f),Slate);
                    Block(new(x-s*.249f,4.56f,0),new(.491f,.122f,2.458f),Dry);
                    Block(new(x-s*.216f,5.91f,0),new(.421f,2.565f,2.238f),Bed);
                    foreach(int face in Signs)
                    {
                        Block(new(x-s*.626f,7.413f,face*1.18f),new(1.238f,.251f,.072f),Walnut);
                        Block(new(x-s*.626f,7.261f,face*1.18f),new(1.24f,.035f,.091f),Bronze);
                        foreach(float u in new[]{.22f,.97f})
                            Band(new(x-s*u,7.411f,face*1.223f),Vector3.forward,.052f,.028f,Brass);
                    }
                }
                Block(new(0,6.941f,0),new(.456f,.493f,2.336f),Dry);
                Block(new(0,7.19f,0),new(.524f,.087f,2.392f),Slate);
            }

            public void RedGate()
            {
                foreach(int s in Signs)
                {
                    float z=s*1.24f;
                    // Stop the lacquer short of the stone shoe. The two faces
                    // share the same sunken panels and corner straps.
                    Block(new(0,.21f,z),new(.58f,.31f,.579f),Bed);
                    Block(new(0,.386f,z),new(.594f,.056f,.59f),Dry);
                    Block(new(0,.546f,z),new(.486f,.066f,.484f),Teal);
                    foreach(int face in Signs)
                    {
                        float x=.233f*face;
                        Block(new(x,1.55f,z),new(.026f,1.924f,.435f),new(142,47,28,0));
                        foreach(int side in Signs)
                        {
                            Block(new(x*1.055f,1.55f,z+side*.182f),new(.041f,1.924f,.053f),Red);
                            Block(new(.296f*face,.207f,z+side*.16f),new(.029f,.133f,.092f),Slate,Quaternion.Euler(45,0,0));
                        }
                        foreach(float h in new[]{.674f,2.43f})
                        {
                            Block(new(x*1.064f,h,z),new(.036f,.125f,.322f),Walnut);
                            Band(new(face*.274f,h,z),Vector3.right,.036f,.033f,Brass);
                        }
                        Beam(new(.4f*face,2.58f,z),new(.4f*face,3.06f,s*.74f),.109f,.093f,Teal);
                        Block(new(.4f*face,2.6f,z),new(.45f,.146f,.29f),Red);
                    }
                    foreach(float y in new[]{2.59f,2.89f})
                    {
                        Block(new(0,y,z),new(.493f,.116f,.49f),Teal);
                        foreach(int b in Signs)
                            Block(new(0,y+b*.066f,z),new(.51f,.019f,.51f),Brass);
                    }
                    Block(new(0,3.21f,z),new(.74f,.19f,.81f),Jade);
                    Block(new(0,3.05f,z),new(.62f,.12f,.64f),Red);
                    foreach(int b in Signs)
                    {
                        Beam(new(b*.22f,2.59f,z),new(b*.62f,3.24f,z),.126f,.16f,Walnut);
                        Beam(new(b*.21f,2.70f,z),new(b*.21f,3.23f,s*.51f),.14f,.14f,Red);
                        foreach(float y in new[]{2.59f,2.89f})
                            Band(new(b*.255f,y,z),Vector3.right,.04f,.035f,Gold);
                    }
                }
                for(int k=-8;k<=8;k++)
                    Block(new(0,3.427f,k*.228f),new(1.94f,.113f,.092f),Cedar);
                foreach(int b in Signs)
                {
                    Block(new(.512f*b,3.26f,0),new(.13f,.39f,2.32f),Teal);
                    Block(new(.59f*b,3.25f,0),new(.055f,.52f,1.64f),Ebony);
                    foreach(int s in Signs)
                    {
                        Block(new(.634f*b,3.25f+s*.228f,0),new(.05f,.038f,1.61f),Brass);
                        Block(new(.634f*b,3.25f,s*.794f),new(.05f,.48f,.038f),Brass);
                        for(int k=0;k<3;k++)
                            Block(new(.64f*b,3.25f,s*(.31f+k*.166f)),new(.053f,.104f,.104f),
                                k==1?Jade:Bronze,Quaternion.Euler(45,0,0));
                    }
                    Rosette(new(.65f*b,3.25f,0),Vector3.right*b,.19f,8);
                }
            }
        }
    }
}
