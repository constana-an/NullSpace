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
        readonly LandscapeMesh foliage=new();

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
            int sides=rx<1 ? 8 : rx>2.4f && rz>2.4f ? 32 : 18;
            float seed=x*1.31f+z*3.47f;
            // Stagger the seam height and cut one shoulder lower. Keep the
            // original foot and crest so banks still meet their plant sockets.
            float shelf=.095f*Sin(seed*1.8f);
            float bevel=.5f+.5f*Cos(seed*.73f);
            float cut=seed*2.33f;
            // A sloping limestone bed breaks into upright slabs. Sharper corners
            // on its cross section leave flat planes between the gullies.
            float fault=seed*.78f;
            float bedding=.13f+.14f*bevel;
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
                    if (sides==32 && j>0)
                    {
                        float cleft=Max(0,Cos(6*a+seed+.41f*Sin(4*t+seed)));
                        float face=SmoothStep(0,1,InverseLerp(.23f,.74f,t));
                        float recess=Max(0,Sin(3*a+seed*1.74f));
                        r*=1-face*(.24f*cleft*cleft+.16f*recess);
                        if (j>=5) r*=1-.16f*bevel;
                        level-=face*(.083f*recess+.038f*cleft)*(j==8?.37f:1);
                        notch+=face*(.47f*cleft+.2f*recess);
                    }
                    if (sides>8)
                    {
                        float strike=a-fault;
                        float slab=Max(Abs(Cos(strike)),Abs(Sin(strike)));
                        float cleave=Max(0,Cos(5*strike+.5f*t));
                        float channel=cleave*cleave*cleave*cleave;
                        float split=SmoothStep(0,1,InverseLerp(.17f,.71f,t))*channel;
                        float cant=Sin(strike)*bedding;
                        level+=cant*t*(1-t)*.69f;
                        // A narrow recess leaves a lip with an unlit underside.
                        float ledge=j==4 || j==6 ? 1 : 0;
                        r*=Lerp(1,.81f/slab,.61f)*(1-.26f*split-.075f*ledge);
                        notch+=split*.75f+ledge*.52f;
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

        // Buttress the two exposed walls with overlapping broken strata.
        // All offshoots grow into the existing face, well outside the walk.
        void Ledge(float x,float y,float z,float width,float depth,float seed)
        {
            var patch=Patch(cliffs,x,z);
            for(int j=0;j<5;j++)
            {
                float a=seed+j*2.41f;
                float u=(j-2)*.31f*width;
                float top=y-.22f*Abs(u)+.21f*Sin(a);
                float w=width*(.27f+.09f*Sin(5*a));
                float v=z+.18f*depth*Sin(a);
                float drop=1.3f+.91f*Cos(7*a);
                Outcrop(patch,x+u,v,w,depth,top,top-drop,.06f,
                    Color.white*(.77f+.16f*Cos(a)),.13f*Sin(a));
                if (j%2==0) Understory(new(x+u,top-.08f,v),.53f+.24f*Cos(3*a),a);
            }
        }

        // Wind-shaped pines with tapering trunks and staggered fans of needles.
        void Pine(float x,float y,float z,float size,float yaw)
        {
            var needles=Patch(pines,x,z);
            var tile=(FloorToInt(x/18),FloorToInt(z/18));
            if (!crowns.TryGetValue(tile,out var crown)) crowns.Add(tile,crown=new PineCrown());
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
                int sides=thickness>.08f ? 10 : 5;
                int spans=thickness>.08f ? 4 : 1;
                float seed=phase+a.x*3.71f+a.z;
                var bend=Vector3.Cross(delta,axis)*(.13f*Sin(seed)*Vector3.Distance(a,b));
                for (int k=0;k<=spans;k++)
                {
                    float t=(float)k/spans;
                    var spine=Vector3.Lerp(a,b,t)+bend*Sin(PI*t);
                    float girth=size*thickness*(1-.37f*t+.12f*Cos(5*t+seed));
                    int first=needles.Count;
                    for (int i=0;i<sides;i++)
                    {
                        float rib=Cos(i*7+seed+1.4f*t);
                        var normal=Quaternion.AngleAxis(-360f*i/sides+15*t,delta)*axis;
                        needles.Point(spine+normal*(girth*(1+.12f*rib)),
                            bark*(.88f+.21f*rib+.09f*t));
                    }
                    if (k>0) needles.Strip(first,sides,true);
                }
            }
            // Anchor the roots on broken ledges, including leeward slopes.
            Outcrop(Patch(cliffs,x,z),x,z,.72f*size,.68f*size,y+.02f*size,
                y-1.36f*size,.08f*size,new Color(.79f,.79f,.79f));
            if (size>.61f)
            {
                // Mount low plants on the same rock socket as the roots.
                for (int k=0;k<3;k++)
                {
                    float angle=phase+2.4f*k;
                    var p=root+new Vector3(.32f*Cos(angle),-.16f,.31f*Sin(angle))*size;
                    Understory(p,size*(.63f+.14f*k),angle);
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
                    crown.Bough(p,r*1.32f,a,size<1 ? 5 : 7);
                }
            }
        }

        // Folded leaves, small rock flakes and dark axils at the waterline.
        // Share the existing patch batches, including their visibility bounds.
        void Understory(Vector3 root,float scale,float seed)
        {
            var leaf=Patch(pines,root.x,root.z);
            for (int j=0;j<3;j++)
            {
                float a=seed+2.4f*j;
                var stone=root+scale*new Vector3(.21f*Cos(a),0,.16f*Sin(a));
                Outcrop(Patch(cliffs,stone.x,stone.z),stone.x,stone.z,.19f*scale,.14f*scale,
                    stone.y+scale*(.13f+.057f*Sin(5*a)),stone.y-.33f*scale,.03f*scale,
                    new Color(.74f,.75f,.66f),scale*.067f*Cos(a));
            }
            for(int i=0;i<17;i++)
            {
                float a=i*2.4f+seed;
                float length=scale*(.37f+.18f*Sin(17*a));
                var side=new Vector3(-Sin(a),0,Cos(a));
                var stem=new Vector3(Cos(a),.44f+.43f*Sin(7*a),Sin(a))*length;
                var mid=root+stem*.55f+Vector3.up*(.33f*scale);
                var tip=root+stem+Vector3.up*(scale*.22f);
                var tone=Color.Lerp(new(.19f,.36f,.27f),new(.55f,.63f,.23f),.48f+.46f*Cos(5*a));
                int v=leaf.Count;
                leaf.Point(root,tone*.45f);
                leaf.Point(mid-side*(.054f*scale),tone);
                leaf.Point(mid+Vector3.up*(.039f*scale),tone*1.16f);
                leaf.Point(mid+side*(.054f*scale),tone*.85f);
                leaf.Point(tip,tone*1.09f);
                for(int j=1;j<=2;j++)
                {
                    leaf.Triangle(v,v+j+1,v+j);
                    leaf.Triangle(v+4,v+j,v+j+1);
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
                    float y=Lerp(-12.25f,-5.26f,outer)+(swell-.43f)*4.74f+grain*1.36f;
                    sea.Point(new(x,y,z),Color.white);
                }
                if (row>0) sea.Strip(start,width,false);
            }
            sea.Emit(scenery,"Sea of clouds",art.Surface("CloudBank"));

            // Cull intact groups of peaks, including their lower shoulders,
            // without seams or distance switches in the middle of a view.
            var skyline=new SortedDictionary<(int x,int z),LandscapeMesh>();
            LandscapeMesh Sector(float x,float z)
            {
                var key=(FloorToInt((x+10)/58),FloorToInt(z/84));
                if(!skyline.TryGetValue(key,out var m)) skyline.Add(key,m=new LandscapeMesh());
                return m;
            }

            // Open the skyline directly behind the pagoda. Separate the nearer,
            // asymmetric shoulders from the pale mass of the far mountains.
            // The old 204k-face backdrop was one mesh over 348 metres wide.
            // Only the skyline reads at this distance. Keep the notch behind the spire.
            for (int i=0;i<29;i++)
            {
                float x=-145+12*i;
                float z=131+17*Cos(i*7);
                float top=Abs(x-23)<19 ? 5 : 12+8*Sin(i*9)+4*Sin(i*2);
                RidgePeak(Sector(x,z),x,z,15+4*Sin(i*5),12,top,i+1);
                if (Abs(x-23)>28 && top>15)
                    RidgePeak(Sector(x,z),x+6,z-6,4.6f,7,top-3.5f,i+31);
            }
            for (int i=0;i<44;i++)
            {
                float a=i*PI/22;
                float x=32+Cos(a)*(91+14*Sin(7*a));
                float z=35+Sin(a)*(64+11*Cos(3*a));
                if (z<26 || (z>74 && Abs(x-23)<17)) continue;
                float peak=14+11*Sin(i*7)+4*Cos(i*3);
                RidgePeak(Sector(x,z),x,z,9+3*Cos(i),10,peak,i+33);
                if(i%3==0) RidgePeak(Sector(x,z),x+6,z-4,4,5,peak*.72f,i+12);
            }
            // Lower spurs overlap the two separate massifs seen when looking
            // across the switchback. Leave the valley under the tower open.
            void Spur(float x,float z,float dx,float dz,float height,float seed)
            {
                for (int i=0;i<5;i++)
                {
                    float t=i*.25f;
                    float r=Lerp(11,4,t);
                    float h=height*(1-.74f*t)+2.15f*Sin(seed+10*t);
                    RidgePeak(Sector(x,z),x+t*dx,z+t*dz+3*Sin(seed+5*t),r,r*.84f,h,seed+3*i);
                }
            }
            Spur(-31,84,29,-19,17,46);
            Spur(86,79,-35,-17,19,87);
            Spur(-26,32,14,22,12,39);
            foreach(var ridge in skyline.Values) ridge.Emit(scenery,"Horizon",art.Surface("Cliff"));
        }

        // The southern skyline seen over the return panels. Fold two continuous
        // limestone beds along different spines. Their valleys never coincide.
        void SouthRange()
        {
            void Crest(bool near, params Vector2[] profile)
            {
                const int steps=6;
                // Split at the bends, with a shared ring on both sides of each cut.
                for (int first=0;first<profile.Length-1;)
                {
                    int last=first+1;
                    while(last+1<profile.Length && profile[last+1].x-profile[first].x<54) last++;
                    Section(first,last);
                    first=last;
                }

                void Section(int first,int last)
                {
                    int width=(last-first)*steps+1;
                    var ridge=new LandscapeMesh();
                    // Back slope, scarp, two shelves and the submerged foot.
                    foreach (var (depth,fraction) in new (float,float)[] {
                        (-13,0),(-7,.63f),(-2,.94f),(0,1),(1.4f,.945f),(2.2f,.78f),
                        (4.6f,.74f),(5.1f,.59f),(8.3f,.5f),(13,0) })
                    {
                        int start=ridge.Count;
                        for(int j=0;j<width;j++)
                        {
                            int k=Min(first+j/steps,profile.Length-2);
                            var point=Vector2.Lerp(profile[k],profile[k+1],(j-(k-first)*steps)/(float)steps);
                            float x=point.x;
                            float phase=near ? 1.7f : 5.1f;
                            float fault=Sin(.49f*x+phase+fraction*.83f);
                            float cut=Pow(Max(0,fault),6);
                            float fold=Sin(.152f*x+phase);
                            float z=(near ? -48 : -77)+6*fold+depth+2.4f*Sin(.28f*x+phase)-2.6f*cut;
                            float h=Lerp(-15,point.y,fraction)+fraction*(.84f*Sin(x*1.43f)-1.9f*cut);
                            float light=.61f+.36f*fraction-.23f*cut+.04f*fold;
                            ridge.Point(new(x+fraction*1.84f*fold,h,z),Color.white*light);
                        }
                        if(start!=0) ridge.Strip(start,width,false);
                    }
                    ridge.Emit(scenery,"South range "+(near?"scarp ":"crest ")+first,art.Surface("Cliff"));
                }
            }
            Crest(false,new(-92,7),new(-54,21),new(-41,16),new(-24,28),new(-21,23),
                new(-2,12),new(14,22),new(19,20),new(28,30),new(36,16),new(54,12),
                new(71,21),new(83,24),new(97,17),new(115,27),new(129,15),new(179,9));
            Crest(true,new(-90,4),new(-47,10),new(-25,9),new(-10,17),new(-5,16),
                new(6,7),new(23,14),new(32,9),new(44,6),new(56,14),new(62,15),
                new(67,20),new(70,12),new(81,6),new(96,13),new(108,8),new(119,17),new(166,4));
            // Isolated blades break away from the fault towards the lake.
            foreach (var (x,z,r,h) in new (float,float,float,float)[] {
                (3,-36,4,13),(24,-42,4.5f,15),(53,-38,6.3f,12),
                (63,-41,4.9f,20),(67,-39,3.1f,14),(92,-36,6.4f,9),(114,-41,6,14) })
                RidgePeak(Patch(cliffs,x,z),x,z,r,r*1.28f,h,x*.51f);
            FlushLandscape("South spur");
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
            Ledge(8.4f,4.1f,60.6f,3.4f,1.4f,6);
            Ledge(7.1f,5.36f,61.2f,1.9f,1.26f,7);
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
            Ledge(38.97f,8.37f,55.4f,1.97f,1.29f,1);
            Ledge(37.58f,6.88f,54.8f,2.52f,1.73f,2);
            for (int i=0;i<13;i++)
            {
                float x=15.4f+i*1.33f;
                float h=7.39f+.38f*Sin(i*24);
                Rock(x,61.9f,.88f,1.15f,h,2);
                if (i==1) Pine(x,h-.46f,60.99f,.43f,90);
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
                if (i%2==0)
                    RidgePeak(Patch(cliffs,x,z),x-side*3.6f,z-2.4f,2.1f,2.6f,h*.82f,i*7+side);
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
            // Long beds lead to a broken crest, then drop to a saddle above
            // the lake. The low course seals the far edge of the basin.
            for (int i=0;i<12;i++)
            {
                float x=34+i*6.75f;
                Rock(x,24.8f+1.4f*Sin(i*5),6.7f,5.16f,5.31f+1.24f*Cos(2*i));
            }
            void Crag(float x,float z,float width,float depth,float top,float lean,float tree=0)
            {
                Rock(x,z,width,depth,top,-10,lean);
                if (tree>0) Pine(x+lean,top-.13f,z,tree,x*51);
            }
            Crag(36,25,5,4.8f,10.3f,1,.87f);
            Crag(42,24,6.3f,5,8.4f,1.4f);
            Crag(49,27,7.4f,5,13.83f,-2,.92f);
            Crag(52,24,3.4f,3.2f,11.31f,-1);
            Crag(58,27,5,4.6f,9.7f,-1,.68f);
            Crag(66,25,7,5,8.29f,1.85f);
            Crag(72,26,4.2f,3,12.14f,1.49f,1.21f);
            Crag(77,28,6,6,14.21f,2);
            Crag(82,25,3.6f,4.45f,11.62f,1.71f);
            Crag(86,22.7f,4.1f,3.09f,8.51f,1,.89f);
            // Second shoulder across the open notch, well behind the lake.
            RidgePeak(Patch(cliffs,79,37),79,37,8.4f,7.9f,10.05f,6);
            RidgePeak(Patch(cliffs,85,38),85,38,4.82f,5.75f,8.29f,12);
            Crag(94,25,6,4,7.03f,-2);
            Crag(100,27,4.22f,5,10.39f,-2,.69f);
            Crag(109,25.5f,7.46f,6.42f,8.2f,-1.85f);
            Crag(113,27,3.8f,3.51f,12.32f,1.23f,1.12f);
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
            foreach (var tile in crowns)
                PlantCrown(scenery,tile.Value.Bake($"{name} sprays {tile.Key}"),true);
            crowns.Clear();
            foliage.Emit(scenery,name+" canopy",art.Surface("paint"),true);
        }

        void DressLandscape()
        {
            scenery=Group("Outer scenery",yard);
            CloudSea();
            SouthRange();
            Summit();
            CourtEdges();
            Ravine();
            LakeEdges();
            DetailBanks();
            TerraceFace();
        }
    }
}
