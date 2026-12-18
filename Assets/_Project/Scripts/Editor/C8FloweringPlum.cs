using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // Every blossom tree is built here, petals on twigs, never the imported
        // ball canopy (playtest 2026-12-18: "cotton balls"). Bank trees seen from
        // 10-40 m use bloom > 1: same flower count, larger flowers, so the crown
        // still reads as a mass at distance. All foliage stays out of framing.
        void FloweringPlum(Vector3 foot,float scale,int seed,float bloom=1,float yaw=0)
        {
            var m=new LandscapeMesh();
            var rng=new System.Random(seed);
            float Pick(float lo,float hi)=>Lerp(lo,hi,(float)rng.NextDouble());
            Vector3 Radial(float a)=>new(Cos(a),0,Sin(a));
            var bark=new Color(.36f,.218f,.157f);
            var up=Vector3.up;

            // Overlap the collars at forks. All rings along one shoot use
            // the same frame to avoid twisting the longitudinal bark ridges.
            Vector3 Stem(Vector3 a,Vector3 b,float bottom,float top,int sides=5)
            {
                var axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Abs(axis.x)<.82f ? Vector3.right : Vector3.forward).normalized;
                var z=Vector3.Cross(x,axis);
                var bend=x*Pick(-.12f,.12f)*(b-a).magnitude;
                int n=bottom>.075f ? 5 : 2;
                for(int k=0;k<=n;k++)
                {
                    float t=(float)k/n;
                    var p=Vector3.Lerp(a-axis*bottom*.56f,b+axis*top*.64f,t)+bend*Sin(t*PI);
                    float radius=Lerp(bottom,top,t)*(1+.105f*Sin(t*PI*3));
                    int start=m.Count;
                    for(int j=0;j<sides;j++)
                    {
                        float u=j*2*PI/sides;
                        var normal=x*Cos(u)+z*Sin(u);
                        float flute=.5f+.5f*Cos(4*u+t);
                        m.Point(p+normal*(radius*(.92f+.15f*flute)),bark*(.62f+.54f*flute+.12f*t));
                    }
                    if(k>0)m.Strip(start,sides,true);
                }
                m.Lid(sides,b+axis*top*.7f,bark);
                return bend;
            }

            void Flower(Vector3 p,Vector3 axis,float size,bool bud)
            {
                var x=Vector3.Cross(axis,Abs(axis.y)<.95f?up:Vector3.right).normalized;
                var z=Vector3.Cross(x,axis);
                // Bank trees (bloom > 1) are seen whole, in low sun: paler cherry pink, and a pink
                // heart, since the yellow centre spreads over the larger petals and read as orange.
                var pink=bloom>1 ? Color.Lerp(new Color(.95f,.58f,.66f),new Color(1,.9f,.91f),Pick(.2f,1))
                    : Color.Lerp(new(.85f,.31f,.39f),new(1,.845f,.83f),Pick(.18f,1));
                int sides=bud?5:15;
                int core=m.Count;
                m.Point(p-axis*size*.53f,new(.47f,.125f,.145f));
                m.Point(p+axis*size*.13f,bloom>1 ? new Color(1,.74f,.72f) : new Color(.99f,.705f,.29f));
                for(int k=0;k<sides;k++)
                {
                    float a=k*2*PI/sides;
                    bool cleft=k%3==0 && !bud;
                    var ray=x*Cos(a)+z*Sin(a);
                    int j=m.Count;
                    m.Point(p+size*(ray*(cleft?.52f:1)+axis*(cleft?.12f:Pick(.28f,.55f))),pink*(cleft?.86f:1));
                    int next=core+2+(k+1)%sides;
                    m.Triangle(core,j,next);
                    m.Triangle(core+1,next,j);
                }
            }

            for(int i=0;i<8;i++)
            {
                var v=Radial(i*2.4f);
                var elbow=v*Pick(.29f,.53f)+up*.09f;
                Stem(up*.29f,elbow,.145f,.071f,7);
                Stem(elbow,elbow+v*.38f-up*.21f,.082f,.024f);
            }
            Vector3[] knots={-up*.13f,new(-.21f,.71f,.08f),new(-.39f,1.29f,.07f),
                new(-.14f,1.64f,.13f),new(.21f,2.07f,.04f),new(.12f,2.52f,-.18f),new(.28f,2.97f,-.09f)};
            for(int j=0;j<knots.Length-1;j++)
                Stem(knots[j],knots[j+1],.226f-j*.03f,.205f-j*.03f,12);

            for(int i=0;i<11;i++)
            {
                float a=i*2.4f+seed;
                var start=knots[2+i%5];
                var fork=start+Radial(a)*Pick(.39f,.86f)+up*Pick(.18f,.64f);
                Stem(start,fork,.083f,.043f,7);
                for(int j=0;j<4;j++)
                {
                    var dir=Radial(a+Pick(-1.14f,1.14f));
                    var end=fork+dir*Pick(.38f,1.04f)+up*Pick(.16f,.82f);
                    var bend=Stem(fork,end,.042f,.014f);
                    var stem=(end-fork).normalized;
                    var first=fork-stem*(.042f*.56f);
                    var last=end+stem*(.014f*.64f);
                    for(int k=0;k<4;k++)
                    {
                        // Follow the actual two tapered segments, including the bend.
                        float t=.37f+.2f*k;
                        var twig=Vector3.Lerp(first,last,t)+bend*(1-Abs(2*t-1));
                        var v=Radial(a+Pick(-1.8f,1.8f));
                        var tip=twig+v*Pick(.16f,.51f)+up*Pick(.1f,.54f);
                        var offset=Stem(twig,tip,.014f,.003f);
                        var shoot=(tip-twig).normalized;
                        for(int n=0;n<(bloom>1?4:6);n++)  // bank trees: fewer, larger flowers (GPU, 2026-12-18 tour)
                        {
                            float f=Pick(.31f,1);
                            var axis=(Radial(a+n*2.4f)+up*Pick(-.8f,1.5f)).normalized;
                            var p=Vector3.Lerp(twig-shoot*(.014f*.56f),tip+shoot*(.003f*.64f),f)
                                +offset*(1-Abs(2*f-1));
                            bool bud=n==0 || f>.91f;
                            Flower(p+axis*(bud?.011f:.019f)*bloom,axis,(bud?.031f:Pick(.054f,.103f))*bloom,bud);
                        }
                    }
                }
            }
            var root=Group("Plum",yard);
            root.localPosition=foot;
            root.localRotation=Quaternion.Euler(0,yaw,0);
            root.localScale=Vector3.one*scale;
            // Bank trees are 10-40 m away; their shadows cost about 1 ms of GPU on the tour and are barely seen.
            m.Emit(root,"Plum branches and petals",art.Surface("paint"),bloom<=1);
        }
    }
}
