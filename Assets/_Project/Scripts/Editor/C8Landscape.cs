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

        // Keep each outcrop and its crown intact. No cuts through shared rings,
        // no cracks, and a view of one shore no longer submits the whole ridge.
        readonly SortedDictionary<(int x,int z),LandscapeMesh> cliffs=new(), pines=new();
        readonly LandscapeMesh foliage=new(), distant=new();

        static LandscapeMesh Patch(SortedDictionary<(int x,int z),LandscapeMesh> tiles,float x,float z)
        {
            var key=(FloorToInt(x/18),FloorToInt(z/18));
            if (!tiles.TryGetValue(key,out var patch)) tiles.Add(key,patch=new LandscapeMesh());
            return patch;
        }
        Transform scenery;

        // A broken vertical grain continues through the ledges of each outcrop.
        // The last ring rounds over into a small crown. Top is an absolute elevation.
        static void Outcrop(LandscapeMesh mesh, float x, float z, float rx, float rz,
            float top, float foot, float crown, Color tint, float lean=0)
        {
            int sides=rx<1 ? 8 : 17;
            float seed=x*1.31f+z*3.47f;
            // Stagger the seam height and cut one shoulder lower. Keep the
            // original foot and crest so banks still meet their plant sockets.
            float shelf=.095f*Sin(seed*1.8f);
            float bevel=.5f+.5f*Cos(seed*.73f);
            float cut=seed*2.33f;
            for (int j=0; j<=8; j++)
            {
                if (sides==8 && j is 1 or 3 or 4 or 5 or 7) continue;
                float t=j switch { 0=>0, 1=>.32f, 2=>.58f, 3=>.67f, 4=>.71f, 5=>.86f, 6=>.92f, 7=>.977f, _=>.998f };
                float spread=j switch { 0=>1.27f, 1=>1.11f, 2=>1, 3=>1.014f, 4=>.91f,
                    5=>.88f, 6=>.83f, 7=>.62f, _=>.32f };
                if (sides>8) t+=shelf*Sin(PI*t);
                int first=mesh.Count;
                for (int i=0; i<sides; i++)
                {
                    float a=2*PI*i/sides;
                    float r=spread*(1+.126f*Sin(3*a+seed)+.093f*Sin(7*a-seed)+
                        .065f*Sin(5*a+seed+3*t)+.041f*Cos(i*41-j*8+seed));
                    float level=t+.081f*Sin(a*2+seed+t*3)*Sin(PI*t);
                    float notch=0;
                    if (sides>8)
                    {
                        float ridge=Cos(a-cut);
                        notch=SmoothStep(0,1,InverseLerp(.23f,.97f,ridge));
                        float shoulder=SmoothStep(0,1,InverseLerp(.6f,1,t));
                        level-=notch*shoulder*(.025f+.096f*bevel);
                        r*=1+shoulder*(.11f*Cos(a*4+seed)-.24f*notch*bevel);
                    }
                    // Cut flutes into the larger shoulders. Stay inside the
                    // original radius and preserve the crown and planting sites.
                    if (rx>2.4f && rz>2.4f && j>0 && j<8)
                    {
                        float cleft=Max(0,Cos(6*a+seed+.41f*Sin(4*t+seed)));
                        r*=1-.185f*cleft*cleft*SmoothStep(0,1,InverseLerp(.23f,.74f,t));
                    }
                    float y=Lerp(foot,top,level);
                    mesh.Point(new Vector3(x+lean*t+r*Cos(a)*rx,y,z+r*Sin(a)*rz),
                        tint*(.67f+.32f*t+.084f*Cos(seed+i*5)-.13f*notch));
                }
                if (j!=0) mesh.Strip(first,sides,true);
            }
            mesh.Lid(sides,new(x+lean,top+crown,z),tint);
        }

        void Rock(float x,float z,float rx,float rz,float top,float foot=-16,float lean=0) =>
            Outcrop(Patch(cliffs,x,z),x,z,rx,rz,top,foot,.03f,Color.white,lean);

        // Wind-shaped pines with tapering trunks and staggered fans of needles.
        void Pine(float x,float y,float z,float size,float yaw)
        {
            var needles=Patch(pines,x,z);
            float phase=x*.71f+z*1.27f;
            float wind=.97f+.39f*Sin(phase);
            float height=.95f+.16f*Cos(phase*3);
            var root=new Vector3(x,y,z);
            var rotation=Quaternion.Euler(0,yaw,0);
            Vector3 At(float u,float h,float v) => root+rotation*new Vector3(u*wind,h*height,v+.12f*Sin(h*2+phase))*size;
            Color bark=new(.36f,.248f,.175f);
            void Branch(Vector3 a,Vector3 b,float thickness)
            {
                Vector3 delta=(b-a).normalized;
                Vector3 axis=Vector3.Cross(delta,Vector3.forward);
                if (axis.sqrMagnitude<.001f) axis=Vector3.right;
                axis.Normalize();
                for (int k=0;k<2;k++)
                {
                    int first=needles.Count;
                    for (int i=0;i<6;i++)
                        needles.Point((k==0?a:b)+Quaternion.AngleAxis(i*(-60),delta)*axis*
                            (size*thickness*(k==0?1:.63f)),bark*(.91f+.13f*Sin(i*7+phase)));
                    if (k==1) needles.Strip(first,6,true);
                }
            }
            // The roots fork over the rock before diving into it.
            for (int k=0;k<4;k++)
            {
                float a=phase+1.57f*k;
                var knee=At(.36f*Cos(a),-.03f,.39f*Sin(a));
                Branch(At(.09f,.27f,0),knee,.11f);
                var ankle=At(.68f*Cos(a),-.47f,.71f*Sin(a));
                Branch(knee,ankle,.072f);
                var fork=Vector3.Lerp(knee,ankle,.41f);
                Branch(fork,At(.83f*Cos(a+.39f),-.43f,.86f*Sin(a+.39f)),.041f);
                Branch(knee,At(.6f*Cos(a-.42f),-.22f,.63f*Sin(a-.42f)),.032f);
            }
            Vector3 elbow=At(.61f,1.41f,0), joint=At(.39f,2.21f,.07f);
            Branch(At(0,-.36f,0),elbow,.184f);
            Branch(elbow,joint,.134f);
            Branch(joint,At(1,3.08f,0),.087f);
            for (int i=0;i<6;i++)
            {
                if (i==1 && wind>1.15f) continue;
                float h=1.54f+i*.304f+.12f*Sin(phase+5*i);
                float offset=i switch { 0=>1.99f,1=>-.96f,2=>.56f,3=>1.83f,4=>-.28f,_=>1 };
                offset+=.26f*Sin(phase+i*7);
                var end=At(offset,h,i==2?.96f:.56f*Sin(i*11+phase));
                Branch(i<3?elbow:joint,end,.067f);
                int fans=Cos(phase+i*11)>.23f ? 4 : 3;
                for (int j=0;j<fans;j++)
                {
                    float a=phase+2.4f*j+2*i;
                    float r=size*(.49f+.146f*Cos(j*3+i+phase));
                    var p=end+new Vector3(Cos(a)*.51f,.22f*Sin(a*4),Sin(a)*.38f)*size;
                    Branch(end,p,.039f);
                    // Jagged leaf sprays, lit tips and a shaded underside. Avoid a
                    // flat open base when the canopy is seen from the valley floor.
                    Color green=Color.Lerp(new(.096f,.197f,.157f),new(.37f,.51f,.198f),
                        .38f+.25f*Cos(a)+.14f*Sin(phase)+.04f*i);
                    int start=needles.Count;
                    needles.Point(p-Vector3.up*(r*.23f),green*.65f);
                    const int tips=16;
                    for (int k=0;k<tips;k++)
                    {
                        float b=k*(2*PI/tips);
                        float spread=r*(.94f+.14f*Sin(a+3*b)+.19f*Cos(k*PI)+.085f*Sin(7*b+phase));
                        var ray=new Vector3(1.36f*Cos(b),.22f*Sin(a+4*b)+.09f*Cos(7*b+i),Sin(b));
                        needles.Point(p+spread*ray,green*(.87f+.23f*Cos(k+a)));
                        needles.Triangle(start,start+1+k,start+1+(k+1)%tips);
                    }
                    for (int k=0;k<tips;k++)
                    {
                        float b=k*(2*PI/tips);
                        var rim=new Vector3(.84f*Cos(b),.23f+.21f*Cos(a+3*b),.59f*Sin(b));
                        needles.Point(p+r*rim,green*(1.04f+.12f*Cos(b*5)));
                    }
                    needles.Strip(start+1+tips,tips,true);
                    needles.Lid(tips,p+Vector3.up*(r*.48f),green*1.19f);
                }
            }
        }

        void CloudSea()
        {
            // The old Mist plane started behind the summit. A single rolling sheet now
            // runs under both shores, rising into cloud banks only outside the garden.
            var sea=new LandscapeMesh();
            const int width=108;
            for (int row=0;row<98;row++)
            {
                float z=3*row-112;
                int start=sea.Count;
                for (int i=0;i<width;i++)
                {
                    float x=3*i-110;
                    float swell=PerlinNoise(18+x*.054f,42+z*.081f);
                    float grain=PerlinNoise(70+x*.148f,91+z*.219f);
                    float outer=SmoothStep(0,1,InverseLerp(20,39,z));
                    float y=Lerp(-11.7f,-4.4f,outer)+(swell-.43f)*5.4f+grain*1.56f;
                    sea.Point(new(x,y,z),Color.white);
                }
                if (row>0) sea.Strip(start,width,false);
            }
            sea.Emit(scenery,"Sea of clouds",art.Surface("CloudBank"));

            // Open the skyline directly behind the pagoda. Separate the nearer,
            // asymmetric shoulders from the pale mass of the far mountains.
            // The old 204k-face backdrop was one mesh over 348 metres wide.
            // Only the skyline reads at this distance. Keep the notch behind the spire.
            for (int i=0;i<29;i++)
            {
                float x=-145+12*i;
                float z=131+17*Cos(i*7);
                float top=Abs(x-23)<19 ? 5 : 12+8*Sin(i*9)+4*Sin(i*2);
                RidgePeak(distant,x,z,15+4*Sin(i*5),12,top,i+1);
            }
            for (int i=0;i<44;i++)
            {
                float a=i*PI/22;
                float x=32+Cos(a)*(91+14*Sin(7*a));
                float z=35+Sin(a)*(64+11*Cos(3*a));
                if (z<26 || (z>74 && Abs(x-23)<17)) continue;
                float peak=14+11*Sin(i*7)+4*Cos(i*3);
                RidgePeak(distant,x,z,9+3*Cos(i),10,peak,i+33);
                if(i%3==0) RidgePeak(distant,x+6,z-4,4,5,peak*.72f,i+12);
            }
            distant.Emit(scenery,"Horizon",art.Surface("Cliff"));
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
            Rock(-7,45,8,10,13,-18,1);
            Pine(-6,12.96f,45,1.28f,18);
            Rock(3,42,5,5,8);
            Pine(3,7.94f,42,1.14f,55);
            // Narrow fluted buttresses interrupt the larger, rounded shoulders.
            Rock(6.3f,39.1f,1.48f,2.17f,8.86f,-11,-.83f);
            Rock(7.3f,40.9f,1.24f,1.49f,5.87f,-13,-.36f);
            Rock(11.3f,57.8f,1.63f,2.04f,4.79f,-12,-.62f);
            Rock(37.6f,55,2.14f,3.65f,9.21f,-13,1.67f);
            Rock(36.3f,53,1.26f,1.45f,5.71f,-9,.63f);
            Pine(39.27f,9.19f,55,.84f,153);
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
            // Stagger the middle distance on the two sides of the crossing.
            foreach (int side in new[]{-1,1})
            for (int i=0;i<6;i++)
            {
                float x=23.4f+side*(34+5*Cos(i*17+side));
                float z=36+8*i+3*Sin(i);
                float h=11+6*Cos(i*5+side)+3*Sin(i*7);
                RidgePeak(Patch(cliffs,x,z),x,z,5.4f+Sin(i),5.4f,h,11*i+side);
                RidgePeak(Patch(cliffs,x,z),x+side*3,z+3,3.48f,4.2f,h*.79f,i*4+side);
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
            foreach (var tile in cliffs)
                tile.Value.Emit(scenery,$"{name} limestone {tile.Key}",art.Surface("Cliff"));
            cliffs.Clear();
            foreach (var tile in pines)
                tile.Value.Emit(scenery,$"{name} pine {tile.Key}",art.Surface("paint"),true);
            pines.Clear();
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
            DetailBanks();
            TerraceFace();
        }
    }
}
