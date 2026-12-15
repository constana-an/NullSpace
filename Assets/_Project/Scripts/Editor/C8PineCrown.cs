using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // H05 fork centres in metres from the Study pivot (26.6, 8, 24).
        // Each fork on the original timber mesh ends in four short twigs.
        static readonly Vector3[] PineForks={
            new(-1.0131f,1.2626f,-.3512f),new(1.1873f,1.1532f,.0744f),
            new(-.7525f,1.7681f,.1201f),new(1.2172f,1.7074f,-.0869f),
            new(-1.2847f,2.4320f,.0951f),new(.5958f,2.3523f,.5165f),
            new(-1.2520f,2.8780f,-.0742f),new(.3764f,2.8245f,.4789f),
            new(-1.6355f,3.3636f,.7461f),new(-.1415f,3.3053f,-.3578f)
        };

        readonly SortedDictionary<(int,int),PineCrown> crowns=new();
        Mesh leaningCrown, rootFan;
        Material spray,bark;

        void LeaningPine(Transform parent,Vector3 at,bool lake)
        {
            var root=art.Place(parent,"Study",at,new(26.6f,8,24),lake ? Vector3.one : Vector3.one*.009f,
                lake?90:0,n=>n.Contains("H05_Pine_") && (n.EndsWith("_stone") || n.EndsWith("_masonry") ||
                    n.EndsWith("_timber") || lake && n.EndsWith("_lakelet")),vista:lake);
            if (!leaningCrown)
            {
                var crown=new PineCrown();
                for(int i=0;i<PineForks.Length;i++)
                for(int j=0;j<4;j++)
                {
                    float angle=j*1.83f;
                    var tip=PineForks[i]+.991f*new Vector3(.33f*Cos(angle),
                        .108f+.14f*(j%2)+.023f*j+.0062f*i,.29f*Sin(angle));
                    float radius=.47f+.054f*Sin(7*i+4*j);
                    crown.Bough(tip,Min(radius,.88f*(tip.x+2.43f)),angle+i*2.4f,8);
                }
                leaningCrown=crown.Bake("H05 needle sprays");
            }
            if (!bark)
            {
                bark=new Material(art.Surface("paint")) { name="Pine bark" };
                bark.SetFloat("_Bark",1);
            }
            root.Find("SM_C8_M5_H05_Pine_timber").GetComponent<MeshRenderer>().sharedMaterial=bark;
            if (!rootFan) rootFan=Craft("H05 root fan",j=>j.RootFan());
            Install(root,rootFan,backdrop:lake);
            PlantCrown(root,leaningCrown,lake);
        }

        sealed partial class GardenJoinery
        {
            public void RootFan()
            {
                // Local pivot of the H05 timber, above its existing stone socket.
                var foot=new Vector3(.30f,.05f,-.08f);
                for(int i=0;i<8;i++)
                {
                    float a=i*2.4f;
                    var radial=new Vector3(Cos(a),0,Sin(a));
                    var side=Vector3.Cross(radial,Vector3.up);
                    var start=foot+Vector3.up*(.44f+.13f*Cos(i*5));
                    var knee=foot+.31f*radial+.056f*side+Vector3.up*(.29f+.052f*Sin(i*7));
                    var heel=knee+.26f*radial-.08f*side-.17f*Vector3.up;
                    Rod(start,knee,.109f,Walnut,.61f);
                    Rod(knee,heel,.068f,Walnut,.57f);
                    Rod(heel,heel+.19f*radial-.18f*Vector3.up,.041f,Ebony,.26f);
                    Rod(knee,knee+.28f*side+.17f*radial-.18f*Vector3.up,.037f,Walnut,.33f);
                    if(i%3==0) continue;
                    var soil=foot+radial*.78f;
                    for(int j=0;j<9;j++)
                    {
                        var dir=Quaternion.AngleAxis(j*137,Vector3.up)*side;
                        var stalk=dir*.17f+Vector3.up*(.29f+.11f*Sin(i+j*5));
                        Turn(soil-.1f*Vector3.up,stalk.normalized,Moss,.22f,
                            new(0,.006f),new(.63f*stalk.magnitude,.023f),new(stalk.magnitude,.001f));
                    }
                }
            }
        }

        void PlantCrown(Transform parent,Mesh mesh,bool backdrop)
        {
            if (!spray)
            {
                spray=new Material(Shader.Find("NullSpace/C8/P5/PineSpray")) { name="Pine sprays" };
                spray.mainTexture=NeedleMap();
            }
            var node=Group(mesh.name,parent).gameObject;
            if (backdrop) node.layer=1;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.AddComponent<MeshRenderer>().sharedMaterial=spray;
        }

        // Radial sprays have fixed world orientations. The base lies inside a
        // twig, the distal end turns up to catch light above the next tier.
        sealed class PineCrown
        {
            readonly List<Vector3> points=new(), normals=new();
            readonly List<Color32> tones=new();
            readonly List<Vector2> uv=new();
            readonly List<int> faces=new();

            public void Bough(Vector3 tip,float radius,float phase,int count)
            {
                for(int j=0;j<count;j++)
                {
                    float angle=phase+j*2.39996f;
                    var axis=new Vector3(Cos(angle),0,Sin(angle));
                    var side=Vector3.Cross(Vector3.up,axis);
                    float scale=radius*(.94f+.16f*Cos(phase*3+j*7));
                    float rise=j==0?.56f:.115f+.37f*Sin(4*angle);
                    var end=tip+scale*(axis*(j==0?.55f:1)+Vector3.up*rise);
                    var width=(side+Vector3.up*(.52f*Sin(3*angle)))*(.42f*scale);
                    int start=points.Count;
                    float tone=.82f+.19f*Sin(angle*7)+.15f*rise;
                    for(int row=0;row<=3;row++)
                    {
                        float t=row/3f;
                        var center=Vector3.Lerp(tip-axis*scale*.17f,end,t)
                            +Vector3.up*(scale*(t*t-.84f*t)*.40f);
                        // Raise the spine, droop the tips and fold the outer
                        // needles away from the midrib even when viewed edge on.
                        float arch=Sin(PI*t);
                        for(int k=0;k<3;k++)
                        {
                            float sign=k-1;
                            var spread=sign*width*(.81f+.19f*arch);
                            points.Add(center+spread-Vector3.up*(Abs(sign)*scale*(.045f+.094f*arch)));
                            normals.Add((Vector3.up+axis*(.25f+t*.46f)+side*sign*(.36f+.32f*arch)).normalized);
                            uv.Add(new(k*.5f,t));
                            tones.Add(Color.white*(tone*(.56f+.54f*t)));
                            if(row==0 || k==0) continue;
                            int a=start+row*3+k;
                            faces.Add(a-4); faces.Add(a-1); faces.Add(a-3);
                            faces.Add(a-3); faces.Add(a-1); faces.Add(a);
                        }
                    }
                }
            }

            public Mesh Bake(string name)
            {
                var mesh=new Mesh {name=name};
                if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetUVs(0,uv);
                mesh.SetColors(tones);
                mesh.SetTriangles(faces,0);
                return mesh;
            }
        }

        // Bake a single twig at scene generation. A dark stem forks into
        // progressively shorter shoots, each with its own fan of needles.
        static Texture2D NeedleMap()
        {
            const int n=384;
            var pixels=new Color32[n*n];
            var random=new System.Random(9183);
            float Unit()=>(float)random.NextDouble();
            void Stroke(Vector2 a,Vector2 b,float radius,float light)
            {
                int steps=CeilToInt(Vector2.Distance(a,b)*1.3f);
                int r=CeilToInt(radius);
                for(int i=0;i<=steps;i++)
                {
                    var p=Vector2.Lerp(a,b,(float)i/Max(steps,1));
                    int x=RoundToInt(p.x),y=RoundToInt(p.y);
                    for(int u=-r;u<=r;u++)
                    for(int v=-r;v<=r;v++)
                    {
                        if(x+u<2 || x+u>=n-2 || y+v<2 || y+v>=n-2) continue;
                        float coverage=Clamp01(radius+.5f-Sqrt((x+u-p.x)*(x+u-p.x)+(y+v-p.y)*(y+v-p.y)));
                        int index=(y+v)*n+x+u;
                        if(coverage*255>=pixels[index].a)
                            pixels[index]=new Color(light,light,light,coverage);
                    }
                }
            }
            for(int i=0;i<15;i++)
            {
                float t=i/15f;
                var start=new Vector2(n*.5f,12+260*t);
                int sign=i%2==0?1:-1;
                var end=start+new Vector2(sign*(111-88*t+20*Unit()),52+25*Unit());
                Stroke(start,end,3,.19f);
                for(int j=0;j<5;j++)
                {
                    var bud=Vector2.Lerp(start,end,.17f+.2f*j);
                    float fan=sign*(.28f+.81f*Unit());
                    for(int k=0;k<34;k++)
                    {
                        float a=fan+(Unit()-.5f)*2.48f;
                        var d=new Vector2(Sin(a),Cos(a));
                        Stroke(bud,bud+d*(20+37*Unit()),.55f+Unit()*.61f,.22f+.50f*Unit()+.25f*t);
                    }
                }
            }
            Stroke(new(n*.5f,3),new(n*.5f,275),3.6f,.18f);
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,true)
                {name="Pine twig",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}
