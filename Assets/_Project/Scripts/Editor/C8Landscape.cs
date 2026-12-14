using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // World-space scenery is generated once, in the editor. Keep its meshes out of
        // the borrowable hierarchy, framing cameras, and physics (including raycasts).
        sealed class LandscapeMesh
        {
            readonly List<Vector3> points = new();
            readonly List<Color32> colors = new();
            readonly List<int> indices = new();

            public int Count => points.Count;

            public void Point(Vector3 p, Color color)
            {
                points.Add(p);
                colors.Add(color);
            }

            public void Triangle(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            // Join an XZ ring to the ring below, or a cloud row to the preceding row.
            public void Strip(int start, int stride, bool closed)
            {
                for (int i=0; i<(closed ? stride : stride-1); i++)
                {
                    int a=start+i, b=start+(i+1)%stride;
                    Triangle(a-stride,a,b);
                    Triangle(a-stride,b,b-stride);
                }
            }

            public void Lid(int sides, Vector3 center, Color color)
            {
                int start=Count-sides;
                for (int i=0; i<sides; i++)
                    Triangle(start+i,Count,start+(i+1)%sides);
                Point(center,color);
            }

            public void Emit(Transform parent, string id, Material material, bool shadows=false)
            {
                if (points.Count==0) return;
                var mesh=new Mesh { name=id };
                if (points.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                var node=Group(id,parent).gameObject;
                node.layer=1;
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                points.Clear();
                colors.Clear();
                indices.Clear();
            }
        }

        readonly LandscapeMesh limestone=new(), foliage=new(), distant=new();
        Transform scenery;

        // A broken vertical grain continues through the ledges of each outcrop.
        // The last ring rounds over into a small crown. Top is an absolute elevation.
        static void Outcrop(LandscapeMesh mesh, float x, float z, float rx, float rz,
            float top, float foot, float crown, Color tint, float lean=0)
        {
            int sides=rx<1 ? 8 : 17;
            float seed=x*1.31f+z*3.47f;
            for (int j=0; j<=8; j++)
            {
                if (sides==8 && j is 1 or 3 or 4 or 5 or 7) continue;
                float t=j switch { 0=>0, 1=>.32f, 2=>.58f, 3=>.67f, 4=>.71f, 5=>.86f, 6=>.92f, 7=>.977f, _=>.998f };
                float spread=j switch { 0=>1.27f, 1=>1.11f, 2=>1, 3=>1.014f, 4=>.91f,
                    5=>.88f, 6=>.83f, 7=>.62f, _=>.32f };
                int first=mesh.Count;
                for (int i=0; i<sides; i++)
                {
                    float a=2*PI*i/sides;
                    float r=spread*(1+.126f*Sin(3*a+seed)+.093f*Sin(7*a-seed)+
                        .065f*Sin(5*a+seed+3*t)+.041f*Cos(i*41-j*8+seed));
                    float level=t+.081f*Sin(a*2+seed+t*3)*Sin(PI*t);
                    float y=Lerp(foot,top,level);
                    mesh.Point(new Vector3(x+lean*t+r*Cos(a)*rx,y,z+r*Sin(a)*rz),
                        tint*(.68f+.32f*t+.071f*Cos(seed+i*5)));
                }
                if (j!=0) mesh.Strip(first,sides,true);
            }
            mesh.Lid(sides,new(x+lean,top+crown,z),tint);
        }

        void Rock(float x,float z,float rx,float rz,float top,float foot=-16,float lean=0) =>
            Outcrop(limestone,x,z,rx,rz,top,foot,.03f,Color.white,lean);

        // Wind-shaped pines with tapering trunks and staggered fans of needles.
        void Pine(float x,float y,float z,float size,float yaw)
        {
            var root=new Vector3(x,y,z);
            var rotation=Quaternion.Euler(0,yaw,0);
            Vector3 At(float u,float h,float v) => root+rotation*new Vector3(u,h,v)*size;
            Color bark=new(.36f,.248f,.175f);
            void Branch(Vector3 a,Vector3 b,float thickness)
            {
                Vector3 delta=(b-a).normalized;
                Vector3 axis=Vector3.Cross(delta,Vector3.forward);
                if (axis.sqrMagnitude<.001f) axis=Vector3.right;
                axis.Normalize();
                for (int k=0;k<2;k++)
                {
                    int first=foliage.Count;
                    for (int i=0;i<6;i++)
                        foliage.Point((k==0?a:b)+Quaternion.AngleAxis(i*(-60),delta)*axis*
                            (size*thickness*(k==0?1:.63f)),bark);
                    if (k==1) foliage.Strip(first,6,true);
                }
            }
            Vector3 elbow=At(.61f,1.41f,0), joint=At(.39f,2.21f,.07f);
            Branch(At(0,-.36f,0),elbow,.184f);
            Branch(elbow,joint,.134f);
            Branch(joint,At(1,3.08f,0),.087f);
            for (int i=0;i<6;i++)
            {
                float h=1.54f+i*.304f+.12f*Sin(yaw+5*i);
                float offset=i switch { 0=>1.99f,1=>-.96f,2=>.56f,3=>1.83f,4=>-.28f,_=>1 };
                var end=At(offset,h,i==2?.96f:.39f*Sin(i*11));
                Branch(i<3?elbow:joint,end,.067f);
                for (int j=0;j<4;j++)
                {
                    float a=yaw+1.9f*j+2*i;
                    float r=size*(.462f+.189f*Cos(j*3+i));
                    var p=end+new Vector3(Cos(a)*.51f,.14f*Sin(a*4),Sin(a)*.38f)*size;
                    Branch(end,p,.039f);
                    Outcrop(foliage,p.x,p.z,r*1.34f,r,p.y+.34f*r,p.y-.28f*r,.19f*r,
                        Color.Lerp(new(.108f,.219f,.171f),new(.402f,.528f,.235f),.47f+.4f*Cos(a)));
                }
            }
        }

        void CloudSea()
        {
            // The old Mist plane started behind the summit. A single rolling sheet now
            // runs under both shores, rising into cloud banks only outside the garden.
            var sea=new LandscapeMesh();
            const int width=161;
            for (int row=0;row<146;row++)
            {
                float z=2*row-112;
                int start=sea.Count;
                for (int i=0;i<width;i++)
                {
                    float x=2*i-110;
                    float swell=PerlinNoise(18+x*.054f,42+z*.081f);
                    float grain=PerlinNoise(70+x*.148f,91+z*.219f);
                    float outer=SmoothStep(0,1,InverseLerp(20,39,z));
                    float y=Lerp(-11.7f,-4.4f,outer)+(swell-.43f)*5.4f+grain*1.56f;
                    sea.Point(new(x,y,z),Color.white);
                }
                if (row>0) sea.Strip(start,width,false);
            }
            sea.Emit(scenery,"Sea of clouds",art.Surface("cloud"));

            // Open the skyline directly behind the pagoda. Separate the nearer,
            // asymmetric shoulders from the pale mass of the far mountains.
            art.Place(scenery,"Mist",new(0,-8,87),scale:new(1,.62f,1),
                select:n=>n.EndsWith("_inkstone"),vista:true);
            for (int i=0;i<44;i++)
            {
                float a=i*PI/22;
                float x=32+Cos(a)*(91+14*Sin(7*a));
                float z=35+Sin(a)*(64+11*Cos(3*a));
                if (z<26 || (z>74 && Abs(x-23)<17)) continue;
                Outcrop(distant,x,z,9+3*Cos(i),10,12+10*Sin(i*7)+3*Cos(i*3),-18,.5f,Color.white,4*Cos(i*13));
            }
            distant.Emit(scenery,"Horizon",art.Surface("inkstone"));
        }

        void Summit()
        {
            // Keep the 39.2 m gap open even when seen from the side.
            Rock(23.4f,70,13,11.1f,6.75f);
            Rock(15.5f,63,2.02f,2.87f,7.69f);
            Rock(30.83f,62.4f,2.94f,1.26f,7.83f);
            for(int i=0;i<19;i++)
            {
                float a=2*PI*i/19;
                float x=23.4f+Cos(a)*8.93f, z=69.8f+Sin(a)*8.16f;
                float h=Abs(x-23.4f)<4 ? 6.74f : 7.14f+.84f*Sin(i*13);
                Rock(x,z,2.33f+Sin(i),2.46f,h,-14,Sin(a));
            }
            Rock(33.7f,68,3.4f,5,7.7f);
            Pine(33.92f,7.64f,68,.86f,9);
            Rock(11,73,5,6,8.1f);
            Pine(11,8,73,1.45f,174);
            Rock(6,60,5.4f,5.9f,6.1f,-13,1);
            Pine(7,6,60,.8f,132);
            Rock(46,57,6,7,7,-14,-3);
            Rock(50,63,6.4f,7.1f,11,-17,-2);
            Pine(48,10.93f,63,.92f,42);
            Rock(-7,45,9,10,13,-18,4);
            Rock(3,42,5,5,8);
            Pine(3,8,42,1.14f,55);
            for (int i=0;i<13;i++)
            {
                float x=15.4f+i*1.33f;
                float h=7.39f+.38f*Sin(i*24);
                Rock(x,61.9f,.88f,1.15f,h,2);
                if (i==1) Pine(x,h-.46f,61.24f,.43f,90);
            }
            // Lower spurs split the silhouettes; leave the upper window clear.
            for (int i=0;i<12;i++)
            {
                float x=i<6 ? 3 : 43;
                float z=35+(i%6)*7;
                float h=3.5f+3*Sin(i*13)+2.6f*Cos(i*5);
                Rock(x+Sin(i*2)*3,z,3+Cos(i),5,h,-13,2*Sin(i));
            }
            FlushLandscape("Summit");

            // Broken stone apron beneath the study, with a second ridge hiding the
            // outside of the lake basin from the return journey.
            Rock(23,17,11,8.1f,7.51f);
            for (int i=0;i<13;i++)
            {
                float x=-6+3.1f*i;
                Rock(x,19+.7f*Cos(i),3.16f,4.27f,6.94f+.58f*Sin(i*7));
                if (i<8 && i%3==0) Pine(x,6.36f+.58f*Sin(i*7),21.29f,.87f,-43);
            }
            for (int i=0;i<19;i++)
            {
                float x=34+i*4.2f;
                float z=24+Sin(i)*1.55f;
                float top=10+3*Sin(i*7)+1.7f*Cos(i*5);
                Rock(x,z,5.62f,5.36f,top);
                if (i%2==1) Pine(x,top-.12f,z,1.1f+.36f*Sin(i),97*i);
            }
            for (int i=0;i<16;i++)
            {
                float x=-9+4.2f*i;
                float h=2.2f+3.32f*Sin(i*8)+.84f*Cos(i);
                Rock(x,23,3,4,h);
                if (i%3==0 && h>1.6f) Pine(x,h,24,.91f,i*46);
            }
            FlushLandscape("Back ridge");
        }

        void FlushLandscape(string name)
        {
            limestone.Emit(scenery,name+" limestone",art.Surface("Cliff"));
            foliage.Emit(scenery,name+" canopy",art.Surface("paint"),true);
        }

        void DressLandscape()
        {
            scenery=Group("Outer scenery",yard);
            CloudSea();
            Summit();
            CourtEdges();
            Ravine();
            LakeEdges();
        }
    }
}
