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
            Install(scenery,Craft("Bamboo culms",j=>j.Culms()),backdrop:true);
            Install(scenery,Craft("Vermilion gate",j=>j.RedGate()),new(62.2f,3.6f,0),backdrop:true);
        }

        sealed partial class GardenJoinery
        {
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
                        byte tone=(byte)(99+17*Sin(53*i+12*row+s));
                        Block(new((a+b)/2,y,s*1.456f),new(b-a-.013f,.371f,.14f+.025f*Cos(i*13)),
                            new(tone,(byte)(tone+17),(byte)(tone+14),170));
                    }
                    foreach(float y in new[]{.12f,.53f,1.78f})
                        Block(new(5,y,1.36f*s),new(10,.08f,.12f),y<1?Slate:Stone);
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
                // Each wedge is tangent to the elliptical vault. The ribs carry
                // past the flat soffit at the portals and continue down to the plinth.
                for(int bay=0;bay<6;bay++)
                {
                    float x=.13f+bay*1.948f;
                    foreach(int s in Signs)
                    {
                        Block(new(x,.96f,s*1.34f),new(.267f,1.92f,.205f),Stone);
                        Block(new(x,.21f,s*1.34f),new(.36f,.42f,.25f),Slate);
                        Block(new(x,1.776f,s*1.34f),new(.38f,.19f,.27f),Ash);
                        Block(new(x,1.65f,s*1.34f),new(.34f,.045f,.26f),Bronze);
                    }
                    for(int j=0;j<15;j++)
                    {
                        float a=PI*(j+.5f)/15;
                        float z=1.35f*Cos(a), y=1.86f+1.02f*Sin(a);
                        var tangent=new Vector3(0,1.02f*Cos(a),-1.35f*Sin(a));
                        Block(new(x,y,z),new(.275f,tangent.magnitude*PI/15-.004f,j==7?.295f:.197f),
                            j==7?Pearl:(j+bay)%3==0?Ash:Stone,
                            Quaternion.AngleAxis(Atan2(tangent.z,tangent.y)*Rad2Deg,Vector3.right));
                    }
                    if(bay==5) continue;
                    for(int i=-5;i<=5;i++)
                    {
                        float a=i*.277f;
                        Block(new(x+.974f,1.86f+1.06f*Cos(a),1.365f*Sin(a)),
                            new(1.76f,.158f,.395f),i%2==0?Slate:Stone,Quaternion.Euler(a*Rad2Deg,0,0));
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
                    // Keep the stepped silhouette dictated by the 32 collision slices,
                    // but use a continuous surface and UVs across all internal seams.
                    int start=points.Count;
                    foreach(float u in new[]{x,x+dx})
                    foreach(float z in new[]{-w,v})
                    {
                        points.Add(new(u,0,z));
                        grain.Add(new(u,z,0,0));
                        finishes.Add(new(79,142,63,215));
                    }
                    triangles.AddRange(new[]{start,start+1,start+2,start+2,start+1,start+3});
                    Block(new(x+dx/2,-.126f,(v-w)/2),new(dx,.228f,w+v),new(61,107,53,215));
                    foreach(int s in Signs)
                    {
                        float z=Edge(i,s)*s;
                        Block(new(x+dx/2,-.058f,z-s*.026f),new(dx,.124f,.052f),new(153,179,71,215));
                        if(i==0) continue;
                        float prior=Edge(i-1,s)*s;
                        Block(new(x,-.061f,(z+prior)/2),new(.029f,.126f,Abs(prior-z)+.036f),new(145,170,67,215));
                    }
                }
                Turn(new(0,-.016f,0),Vector3.right,new(193,193,86,215),.56f,
                    new(0,.084f),new(5,.066f),new(12,.049f),new(16.5f,.014f));
                for(int i=0;i<15;i++)
                foreach(int s in Signs)
                {
                    float x=.28f+i*.999f+(s==1?.16f:0);
                    float width=Edge(Clamp((int)((x+1.53f)/dx),0,31),s);
                    if(s==1 && i is 4 or 5 or 6) width=.86f;
                    float sweep=Min(1.19f+.23f*Sin(3*i+s),16.13f-x);
                    Vector3 At(float u)=>new(x+sweep*(.49f*u+.51f*u*u),.002f,s*width*.89f*u);
                    var straw=new Color32(185,197,94,215);
                    for(int k=0;k<3;k++)
                    {
                        float u=k/3f;
                        Rod(At(u),At(u+1/3f),.026f-.006f*k,straw,.73f);
                        var mid=Vector3.Lerp(At(u),At(u+1/3f),.37f);
                        var thread=new Color32(147,179,78,215);
                        Rod(mid,mid+new Vector3(-.07f,0,s*.22f),.012f,thread,.23f);
                        mid=Vector3.Lerp(At(u),At(u+1/3f),.7f);
                        Rod(mid,mid+new Vector3(.204f,0,s*.032f),.010f,thread,.21f);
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

            public void RedGate()
            {
                foreach(int s in Signs)
                {
                    float z=s*1.24f;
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
