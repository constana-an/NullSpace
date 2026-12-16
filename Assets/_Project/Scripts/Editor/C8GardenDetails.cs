using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // Flower stems and pads share a plan in metres, local to the pond.
        static readonly Vector3[] LotusRoots={
            new(-.37f,0,-2.42f),new(.74f,0,-.37f),new(-.42f,0,2.16f)
        };

        // Group fixed detail by wall, shore or gallery. The miniature has its own mesh
        // in each borrowed copy, so its renderers follow the window transaction.
        sealed partial class GardenTrim
        {
            readonly LandscapeMesh mesh=new();
            static readonly Color dark=new(.21f,.164f,.128f);
            static readonly Color wood=new(.53f,.28f,.154f);
            static readonly Color gold=new(.93f,.71f,.369f);
            static readonly Color blue=new(.238f,.444f,.428f);
            static readonly Color grey=new(.59f,.624f,.584f);

            public void Finish(Transform parent,Material paint,string name)
            {
                mesh.Emit(parent,name,paint,true);
            }

            // Closed rectangular section. The narrower axis is normal to the facade.
            void Bar(Vector3 a,Vector3 b,float width,float depth,Color color)
            {
                var axis=(b-a).normalized;
                var across=Vector3.Cross(axis,Abs(axis.z)>.99f ? Vector3.up : Vector3.forward).normalized;
                var back=Vector3.Cross(across,axis)*(.5f*depth);
                across*=.5f*width;
                int start=mesh.Count;
                for (int end=0;end<2;end++)
                {
                    var p=end==0?a:b;
                    mesh.Point(p-across-back,color);
                    mesh.Point(p+across-back,color);
                    mesh.Point(p+across+back,color);
                    mesh.Point(p-across+back,color);
                }
                mesh.Strip(start+4,4,true);
                mesh.Triangle(start,start+1,start+2);
                mesh.Triangle(start,start+2,start+3);
                mesh.Triangle(start+4,start+6,start+5);
                mesh.Triangle(start+4,start+7,start+6);
            }

            static Vector3 Polar(float a,float r) => new(Cos(a)*r,Sin(a)*r,0);

            void Roundel(Vector3 center,float radius)
            {
                const int sides=40;
                int start=mesh.Count;
                mesh.Point(center,dark);
                for (int i=0;i<sides;i++)
                {
                    float a=i*2*PI/sides,b=(i+1)*2*PI/sides;
                    var u=Polar(a,radius);
                    var v=Polar(b,radius);
                    mesh.Point(center+u,blue*.84f);
                    mesh.Triangle(start,start+1+(i+1)%sides,start+1+i);
                    var lip=center-.04f*Vector3.forward;
                    Bar(lip+u,lip+v,.099f,.12f,grey);
                    Bar(lip+.89f*u,lip+.89f*v,.058f,.084f,wood);
                }
                // Eight petals, a central boss and an outer band of short spokes.
                var face=center-.061f*Vector3.forward;
                for (int i=0;i<8;i++)
                {
                    float a=i*PI/4;
                    var tip=face+Polar(a,.74f*radius);
                    var foot=face+Polar(a,.18f*radius);
                    Bar(foot,face+Polar(a+PI/4,.18f*radius),.042f,.05f,gold);
                    Bar(tip,face+Polar(a,.9f*radius),.044f,.056f,wood);
                    foreach (int sign in new[]{-1,1})
                    {
                        var joint=face+Polar(a+.35f*sign,.46f*radius);
                        Bar(foot,joint,.051f,.051f,grey);
                        Bar(joint,tip,.048f,.05f,grey);
                        Bar(joint,face+Polar(a+.3927f*sign,.88f*radius),.021f,.03f,wood);
                    }
                }
            }

            public void Court()
            {
                foreach (float x in new[]{1.6f,6.6f,11.6f})
                    Roundel(new(x,1.63f,5.208f),.77f);
                for (int i=0;i<16;i++)
                {
                    float x=-1.4f+i*1.11f;
                    Bar(new(x,.584f,4.99f),new(x+1.1f,.584f,4.99f),.1f,.22f,grey*(.96f+.09f*Sin(i*13)));
                }
                Bar(new(-1.5f,2.52f,5.176f),new(15.7f,2.52f,5.176f),.065f,.084f,dark);
                foreach (float x in new[]{-.9f,4.1f,9.1f,14.1f})
                {
                    Bar(new(x,.63f,5.14f),new(x,2.62f,5.14f),.133f,.142f,wood);
                    Bar(new(x-.27f,2.43f,5.123f),new(x+.27f,2.43f,5.123f),.108f,.17f,dark);
                    Bar(new(x,.61f,5.135f),new(x,.94f,5.135f),.248f,.175f,grey);
                }
            }

            // The posts are 3.6 m apart. Keep the centre of each opening clear
            // above the existing handrail, including the view down to the moon dial.
            public void Gallery(int span)
            {
                for (int i=span*4;i<Min(19,span*4+4);i++)
                {
                    float x=31.4f+i*3.6f;
                    foreach (int s in new[]{-1,1})
                    {
                        float z=8+s*1.196f;
                        Vector3 At(float dx,float h) => new(x+dx,h,z);
                        Bar(At(-1.8f,8.12f),At(1.8f,8.12f),.071f,.077f,wood);
                        Bar(At(-1.8f,8.572f),At(1.8f,8.572f),.028f,.085f,gold);
                        Bar(At(-1.8f,10.91f),At(1.8f,10.91f),.15f,.114f,blue);
                        Bar(At(-1.8f,10.82f),At(1.8f,10.82f),.032f,.118f,gold);
                        // Water, bamboo, and pierced lozenges. Keep the view
                        // out over the falls open between the narrow uprights.
                        if(i<5)
                        {
                            for(int k=-3;k<=3;k++)
                            {
                                float u=.48f*k;
                                Bar(At(u-.211f,8.355f),At(u+.211f,8.355f),.034f,.047f,blue);
                                foreach(int d in new[]{-1,1})
                                {
                                    float v=u+d*.156f;
                                    Bar(At(v,8.15f),At(v,8.56f),.037f,.05f,wood);
                                    Bar(At(u,8.355f),At(u+d*.156f,8.355f+.19f*d),.029f,.041f,dark);
                                }
                            }
                        }
                        else if(i<=9)
                        {
                            Bar(At(-1.8f,8.291f),At(1.8f,8.291f),.039f,.049f,blue);
                            for(int k=-2;k<=2;k++)
                            foreach(int d in new[]{-1,1})
                            {
                                float u=.66f*k+.067f*d;
                                Bar(At(u,8.139f),At(u,8.571f),.034f,.063f,wood);
                            }
                        }
                        else for (int k=-2;k<=2;k++)
                        {
                            float dx=.61f*k;
                            Bar(At(dx,8.14f),At(dx,8.57f),.043f,.055f,wood);
                            foreach (int side in new[]{-1,1})
                            {
                                var corner=At(dx+.186f*side,8.354f);
                                Bar(At(dx,8.147f),corner,.033f,.044f,dark);
                                Bar(At(dx,8.561f),corner,.033f,.044f,dark);
                            }
                        }
                        foreach (int side in new[]{-1,1})
                        {
                            Bar(At(side*1.73f,10.32f),At(side*1.17f,10.83f),.069f,.095f,wood);
                            Bar(At(side*1.73f,10.58f),At(side*1.47f,10.83f),.052f,.09f,gold);
                        }
                    }
                    for (int j=-2;j<=2;j++)
                    {
                        float u=x+.69f*j;
                        Bar(new(u,11.046f,6.68f),new(u,11.046f,9.32f),.097f,.13f,dark);
                    }
                }
            }

            public void Arcade(float x,bool woodPier)
            {
                float width=woodPier ? .39f : .52f;
                for(int side=-1;side<=1;side+=2)
                {
                    float z=8+side*(woodPier ? .914f : 1.089f);
                    Vector3 At(float dx,float y) => new(x+dx,y,z);
                    Bar(At(-width,3.54f),At(width,3.54f),.43f,.19f,grey*.62f);
                    Bar(At(-width-.055f,3.78f),At(width+.055f,3.78f),.095f,.25f,grey);
                    Bar(At(-width,7.08f),At(width,7.08f),.19f,.17f,wood);
                    Bar(At(-width-.24f,7.21f),At(width+.24f,7.21f),.098f,.23f,blue);
                    Bar(At(-1.3f,7.54f),At(1.3f,7.54f),.075f,.21f,gold);
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        Bar(At(.25f*sign,6.37f),At(1.04f*sign,7.19f),.135f,.16f,wood);
                        Bar(At(.25f*sign,6.78f),At(.69f*sign,7.19f),.092f,.13f,blue);
                    }
                }
            }

            public void Arch(float x)
            {
                for (int side=-1;side<=1;side+=2)
                {
                    Vector3 At(float a) => new(x+3.26f*Cos(a),4.59f+2.34f*Sin(a),8+side*1.093f);
                    for (int k=0;k<22;k++)
                    {
                        var p=At(k*PI/22);
                        var q=At((k+1)*PI/22);
                        Bar(p,q,.265f,.093f,grey*(.89f+.115f*Cos(k*7)));
                        Bar(p+Vector3.up*.19f,q+Vector3.up*.19f,.053f,.079f,dark);
                    }
                    var top=At(PI*.5f);
                    Bar(top-Vector3.up*.197f,top+Vector3.up*.35f,.395f,.132f,grey*1.13f);
                }
            }

            // Shallow shelves of stones, reeds and seed heads break up straight banks.
            public void Reeds(float x,float y,float z,int bunches,float size)
            {
                for(int i=0;i<bunches;i++)
                {
                    float a=i*2.4f+x*.41f;
                    var root=new Vector3(x+.27f*size*Cos(a),y-.068f,z+.19f*size*Sin(a));
                    for(int j=0;j<10;j++)
                    {
                        float t=a+j*2.4f;
                        var radial=new Vector3(Cos(t),0,Sin(t));
                        float h=size*(.34f+.29f*Cos(j*3+2*i)+.27f);
                        var tip=root+h*(Vector3.up+radial*(.2f+.23f*Sin(i+j)));
                        var blade=Vector3.Cross(radial,Vector3.up)*(.035f*size);
                        var mid=Vector3.Lerp(root,tip,.5f)+Vector3.up*.095f;
                        Color shade=Color.Lerp(new(.228f,.382f,.183f),new(.73f,.81f,.336f),.46f+.39f*Sin(t));
                        int first=mesh.Count;
                        mesh.Point(root,shade*.57f);
                        mesh.Point(mid-blade,shade);
                        mesh.Point(mid+blade,shade);
                        mesh.Point(tip,shade*1.24f);
                        mesh.Triangle(first,first+1,first+2);
                        mesh.Triangle(first+2,first+1,first+3);
                        mesh.Triangle(first,first+2,first+1);
                        mesh.Triangle(first+1,first+2,first+3);
                    }
                    if (i%2==1)
                    {
                        var top=root+size*new Vector3(.11f*Cos(a),1.02f+.22f*Sin(i+x),.1f*Sin(a));
                        Bar(root,top,.016f,.016f,blue);
                        var axis=new Vector3(.09f*Cos(a),1,.1f*Sin(a))*size;
                        var ear=top+axis*(.12f+.035f*Cos(3*i+x));
                        Bar(top,ear,.024f,.028f,new(.61f,.373f,.159f));
                        Bar(ear,ear+axis*.059f,.009f,.01f,new(.79f,.614f,.35f));
                    }
                }
            }

            public void Quay(Vector3 start,Vector3 end,int count)
            {
                var run=(end-start)/count;
                for (int i=0;i<count;i++)
                {
                    var p=start+run*i;
                    Bar(p,p+run*.988f,.104f,.104f,grey*(.79f+.11f*Sin(i*14+p.x)));
                    var wet=p-Vector3.up*.143f;
                    Bar(wet,wet+run*.995f,.169f,.073f,blue*.56f);
                }
            }

            // The desk garden is 1:100. Draw in metres so the lake keeps its
            // silhouette at both sizes. All banks sit below the folded walk.
            // xy: water depth and wet flag. zw: bank face and local height, or leaf UV.
            public readonly System.Collections.Generic.List<Vector4> PondUV=new();

            // Thin, curling blades with a folded midrib. Give the back its own
            // normals so the two sides do not cancel in RecalculateNormals.
            void Rushes(Vector3 root,float phase,float size)
            {
                for(int i=0;i<22;i++)
                {
                    float a=phase+i*2.4f;
                    var outDir=new Vector3(Cos(a),0,Sin(a));
                    var side=Vector3.Cross(Vector3.up,outDir);
                    var basePoint=root+.075f*outDir-Vector3.up*.04f;
                    float length=size*(.69f+.26f*Sin(phase+i*3.8f));
                    float bend=.22f+.41f*Abs(Cos(i*2.77f));
                    Color shade=Color.Lerp(new(.225f,.393f,.24f),new(.60f,.73f,.254f),.5f+.49f*Sin(a*7));
                    for(int face=0;face<2;face++)
                    for(int j=0;j<=4;j++)
                    {
                        float u=j*.25f;
                        float w=.019f*(1-u*u)+.0006f;
                        var c=basePoint+length*(outDir*(u*u*bend)+Vector3.up*(u-.69f*bend*u*u*u));
                        var edge=w*(side+.49f*u*outDir);
                        var color=shade*(.53f+.59f*u);
                        mesh.Point(c-edge,color*.92f);
                        mesh.Point(c+outDir*(w*.49f),color*1.33f);
                        mesh.Point(c+edge,color);
                        if(j==0) continue;
                        for(int b=mesh.Count-3;b<mesh.Count-1;b++)
                        {
                            if(face==0) { mesh.Triangle(b-3,b,b+1);mesh.Triangle(b-3,b+1,b-2); }
                            else { mesh.Triangle(b-3,b+1,b);mesh.Triangle(b-3,b-2,b+1); }
                        }
                    }
                }
                for(int i=0;i<2+(phase>50?1:0);i++)
                {
                    var lean=new Vector3(Cos(phase+2*i),0,Sin(phase+2*i));
                    var tip=root+lean*.11f+Vector3.up*size*(.71f+.18f*Cos(phase+i));
                    Bar(root-Vector3.up*.05f,tip,.009f,.009f,new(.39f,.47f,.21f));
                    // Tapered cinnamon-coloured seed spikes.
                    for(int j=0;j<4;j++)
                    for(int k=0;k<6;k++)
                    {
                        float a=k*PI/3, h=.034f*j, r=j==0 || j==3?.006f:.017f;
                        var c=tip+(Vector3.up+.18f*lean)*h;
                        int n=mesh.Count;
                        mesh.Point(c+new Vector3(Cos(a)*r,0,Sin(a)*r),
                            Color.Lerp(new(.35f,.206f,.094f),new(.83f,.65f,.29f),j/3f));
                        if(j==0) continue;
                        int next=k==5?n-5:n+1;
                        mesh.Triangle(n-6,n,next);
                        mesh.Triangle(n-6,next,next-6);
                    }
                }
            }

            public void ModelPond()
            {
                const int n=96;
                Vector3 Edge(float a)
                {
                    float r=1+.064f*Cos(3*a)+.052f*Sin(7*a);
                    return new(1.95f*r*Cos(a)+.23f*Sin(2*a),0,5.04f*r*Sin(a));
                }
                Vector3 Outward(float a)
                {
                    var tangent=Edge(a+.001f)-Edge(a-.001f);
                    return new Vector3(tangent.z,0,-tangent.x).normalized;
                }

                // Lid appends its centre after the first ring.
                int previous=mesh.Count;
                // Follow the same closed bank through the waterline, undercut
                // and tapered keel. Keep a single watertight shell at both scales.
                float[] widths={.32f,.70f,.961f,1,1.041f,1.065f,1.018f,.955f,.78f,.61f};
                for(int j=0;j<widths.Length;j++)
                {
                    int start=mesh.Count;
                    for(int i=0;i<n;i++)
                    {
                        float a=i*2*PI/n;
                        float vein=.48f*Sin(7*a)+.32f*Sin(13*a+1)+.2f*Sin(21*a+.7f);
                        float h=j switch {
                            0 or 1 or 2=>0,3=>.017f,4=>.056f+.021f*vein,5=>.026f+.022f*vein,
                            6=>-.14f+.067f*vein,7=>-.26f+.057f*vein,8=>-.68f+.11f*vein,_=>-.915f};
                        float variation=.88f+.105f*vein+.057f*Sin(a*19+j*.4f);
                        var color=j switch {
                            0=>new Color(.22f,.433f,.447f),1=>new Color(.246f,.48f,.437f),
                            2=>new Color(.112f,.232f,.203f),3=>grey*.48f,4=>grey*variation,
                            5=>grey*(.79f*variation),6=>grey*(.48f*variation),
                            7=>grey*(.65f*variation),8=>grey*(.55f*variation),_=>grey*.35f};
                        // Vary the shelf width without moving the shoreline. The
                        // shallow ring is wider where the bank turns away.
                        var point=Edge(a);
                        float width=widths[j];
                        float inlet=.5f+.32f*Cos(3*a+.64f)+.18f*Sin(7*a);
                        if (j==1) width=.80f-.23f*inlet;
                        if (j==2) width=.982f;
                        var pos=point*width;
                        if (j==4 || j==5) pos=point+Outward(a)*(j==4?.058f:.095f);
                        mesh.Point(pos+Vector3.up*h,color);
                        if(j<3)
                            PondUV.Add(new(j==0?.90f+.06f*vein:j==1?.62f-.34f*inlet+.055f*vein:.012f,-2,pos.x,pos.z));
                    }
                    if(j==0)
                    {
                        mesh.Lid(n,Vector3.zero,new(.192f,.393f,.413f));
                        PondUV.Add(new(1,-2,0,0));
                    }
                    // Rings run from the centre out, opposite to an ascending cliff.
                    else for(int i=0;i<n;i++)
                    {
                        int a=start+i,b=start+(i+1)%n;
                        mesh.Triangle(previous+i,b,a);
                        mesh.Triangle(previous+i,previous+(i+1)%n,b);
                    }
                    previous=start;
                }
                int bottom=mesh.Count;
                mesh.Point(Vector3.down*1.013f,dark);
                for(int i=0;i<n;i++)
                {
                    mesh.Triangle(bottom-n+i,bottom-n+(i+1)%n,bottom);
                    var p=Edge(2*PI*i/n);
                    if(i==4 || i==18 || i==23 || i==49 || i==69 || i==78 || i==81)
                        Rushes(p-Outward(i*2*PI/n)*.29f,i*1.37f,.54f+.14f*Sin(i*2));
                }
                // Lay the coping out in metres. Subdivide the angular samples
                // for arc length only; the welded bowl above keeps its topology.
                const int samples=4*n;
                var distance=new float[samples+1];
                for (int i=1;i<=samples;i++)
                    distance[i]=distance[i-1]+Vector3.Distance(Edge((i-1)*2*PI/samples),Edge(i*2*PI/samples));
                float Angle(float d)
                {
                    int k=System.Array.BinarySearch(distance,d);
                    if (k>=0) return 2*PI*k/samples;
                    k=Clamp(~k,1,samples);
                    return (k-1+InverseLerp(distance[k-1],distance[k],d))*2*PI/samples;
                }
                void Mark(float code,float v)
                {
                    while (PondUV.Count<mesh.Count-1) PondUV.Add(Vector4.zero);
                    PondUV.Add(new(0,0,code,v));
                }
                // Hard edges between faces, not across them. A deep rebate
                // under the cap reveals a strip of shadow above the water.
                void StoneFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
                {
                    int k=mesh.Count;
                    void V(Vector3 p) { mesh.Point(p,color); Mark(-6,p.y); }
                    V(a);V(b);V(c);V(d);
                    mesh.Triangle(k,k+1,k+2);
                    mesh.Triangle(k,k+2,k+3);
                }
                float perimeter=distance[samples];
                float cursor=0;
                for(int block=0;cursor<perimeter-.001f;block++)
                {
                    float a=Angle(cursor);
                    float bend=Vector3.Angle(Outward(a),Outward(Angle(Min(perimeter,cursor+.54f))));
                    float pitch=Lerp(.64f,.31f,InverseLerp(6,42,bend))+.058f*Sin(block*3.86f);
                    float end=perimeter-cursor < pitch+.21f ? perimeter : cursor+pitch;
                    float seed=Sin(block*5.21f+.82f);
                    float top=.192f+.026f*seed+.012f*Cos(block*1.4f);
                    float bevel=.025f+.009f*Cos(4.49f*block);
                    float lift=.059f+.017f*Sin(block*1.68f);
                    Color face=grey*(.95f+.111f*Cos(block*2.37f)+.07f*seed);
                    // Make two cuts normal to the path. The ends taper on tight
                    // bends and retain a narrow joint even on the short side.
                    Vector3[] Section(float d)
                    {
                        float angle=Angle(d);
                        var lip=Edge(angle);
                        var normal=Outward(angle);
                        float width=.163f+.021f*seed+.009f*Cos(3*d);
                        float crown=top+.009f*Sin(6*d+block);
                        Vector3 V(float x,float y)=>lip+x*normal+y*Vector3.up;
                        return new[]{
                            V(-width+.043f,-.105f),V(-width+.043f,lift),
                            V(-width,lift+.022f),V(-width,crown-bevel),V(-width+bevel,crown),
                            V(width-.012f,crown-.006f),V(width+.012f,crown-.006f-bevel),
                            V(width+.012f,.072f),V(width-.013f,.052f),V(width-.013f,-.122f)
                        };
                    }
                    float[] values={.72f,.39f,.9f,1.16f,1,.99f,.8f,.56f,.63f,.36f};
                    var first=Section(cursor+.009f);
                    var last=Section(end-.009f);
                    var mid=Section((end+cursor)*.5f);
                    for(int k=0;k<first.Length;k++)
                    {
                        int j=(k+1)%first.Length;
                        StoneFace(first[k],mid[k],mid[j],first[j],face*values[k]);
                        StoneFace(mid[k],last[k],last[j],mid[j],face*values[k]);
                    }
                    // End faces follow the stepped profile; they do not bridge the joint.
                    for(int k=0;k<4;k++)
                    {
                        int j=9-k;
                        StoneFace(first[k],first[k+1],first[j-1],first[j],face*.57f);
                        StoneFace(last[j],last[j-1],last[k+1],last[k],face*.61f);
                    }
                    // Recessed mortar closes the narrow daylight slits between
                    // stones without joining the coping to the sealed water shell.
                    var joint=Edge(a);
                    var outward=Outward(a);
                    var tangent=Vector3.Cross(outward,Vector3.up);
                    var grout=grey*.42f;
                    foreach(int side in new[]{-1,1})
                    {
                        var foot=joint+side*.129f*outward;
                        var u=side*.03f*tangent;
                        StoneFace(foot-u-.135f*Vector3.up,foot-u+.126f*Vector3.up,
                            foot+u+.126f*Vector3.up,foot+u-.135f*Vector3.up,grout);
                    }
                    var topJoint=joint+.126f*Vector3.up;
                    var along=tangent*.03f;
                    var across=outward*.129f;
                    StoneFace(topJoint-along-across,topJoint+along-across,
                        topJoint+along+across,topJoint-along+across,grout);
                    cursor=end;
                }

                // Leave open water between three asymmetrical clumps. Larger
                // raised leaves shelter the buds; younger pads ride the water.
                for(int i=0;i<22;i++)
                {
                    int group=i%LotusRoots.Length;
                    int rank=i/LotusRoots.Length;
                    float bearing=rank*2.4f+group*1.79f;
                    float reach=.218f+.107f*rank;
                    var center=LotusRoots[group]+new Vector3(reach*Cos(bearing),0,reach*Sin(bearing));
                    bool lifted=rank==1 || rank==3;
                    center.y=lifted?.111f+.042f*Cos(i):.013f+.003f*(i%3);
                    float radius=(lifted?.222f:.171f)+.037f*Sin(4*i)-.008f*rank;
                    var pad=Color.Lerp(new(.19f,.411f,.225f),new(.413f,.614f,.197f),.48f+.41f*Cos(5.74f*i));
                    if(lifted) Bar(center-Vector3.up*.17f,center,.013f,.013f,dark);
                    int root=mesh.Count;
                    mesh.Point(center,pad*1.16f);
                    Mark(-9,0);
                    for(int j=0;j<=28;j++)
                    {
                        float a=(2*PI-.23f)*j/28+1.88f*i;
                        var dir=new Vector3(Cos(a),0,Sin(a));
                        float rim=radius*(.963f+.048f*Cos(7*a+i)+.042f*Sin(4*a));
                        float incline=lifted?.06f*Cos(a+i):.009f*Cos(a+2*i);
                        float fold=(lifted?.047f:.017f)+.016f*Sin(3*a)+.007f*Cos(9*a);
                        int b=mesh.Count;
                        mesh.Point(center+dir*(rim*.67f)+Vector3.up*(incline*.67f+fold*.22f),
                            pad*(j%3==0?1.11f:.95f));
                        Mark(-9+.67f*Cos(a),.67f*Sin(a));
                        mesh.Point(center+dir*rim+Vector3.up*(incline+fold),pad*1.08f);
                        Mark(-9+Cos(a),Sin(a));
                        if(j==0) continue;
                        mesh.Triangle(root,b,b-2);
                        mesh.Triangle(b-2,b,b+1);
                        mesh.Triangle(b-2,b+1,b-1);
                    }
                }
            }

            public void Hall()
            {
                // Recesses flank the glowing landing. No extra bright silhouettes
                // behind the crooked lantern, and no changes to its reflected stair.
                foreach(int side in new[]{-1,1})
                {
                    float x=72+side*7.88f;
                    for(int tier=0;tier<3;tier++)
                    {
                        float y=5.6f+tier*3.25f;
                        Vector3 At(float u,float v) => new(x+u,y+v,16.82f);
                        for(int i=-2;i<=2;i++)
                        {
                            float u=i*.46f;
                            Bar(At(u-.17f,.68f),At(u+.17f,.68f),.025f,.042f,gold);
                            Bar(At(u-.17f,-.68f),At(u+.17f,-.68f),.024f,.04f,blue);
                            for(int s=-1;s<=1;s+=2)
                                Bar(At(u,.69f),At(u+.148f*s,.9f),.028f,.041f,wood);
                        }
                        Bar(At(-1.7f,1.23f),At(1.7f,1.23f),.211f,.35f,blue);
                        Bar(At(-1.78f,1.36f),At(1.78f,1.36f),.095f,.42f,dark);
                    }
                }
            }
        }

        void DressModelLake(Transform model)
        {
            var lake=model.Find("Geometry/Lake");
            var trim=new GardenTrim();
            trim.ModelPond();
            trim.Finish(lake.parent,art.Surface("paint"),"Garden pond");
            var pond=lake.parent.Find("Garden pond");
            // Mark the first three rings only. Keep the bank welded to the water,
            // and exclude reeds, lilies and the underside from the sky reflection.
            var shell=pond.GetComponent<MeshFilter>().sharedMesh;
            shell.SetUVs(0,trim.PondUV);
            pond.gameObject.layer=lake.gameObject.layer;
            pond.localPosition=lake.localPosition;
            pond.localScale=Vector3.one*.01f;
            Object.DestroyImmediate(lake.gameObject);
        }

        void DetailBanks()
        {
            var paint=art.Surface("paint");
            var west=new GardenTrim();
            west.Court();
            west.Quay(new(0,.54f,4.97f),new(13,.54f,4.97f),14);
            west.Quay(new(.026f,-.139f,-3),new(.026f,-.139f,4.9f),10);
            west.Quay(new(12.974f,-.13f,-3),new(12.974f,-.13f,4.9f),10);
            // The deck ends above the water. Close the dark slit below its edge.
            Bank("masonry",-.17f,1,.34f,8,-.18f,-1);
            Bank("masonry",13.18f,1,.36f,8,-.18f,-1);
            foreach(float x in new[]{.54f,2.3f,5.7f,8.84f,12.3f})
                west.Reeds(x,-.5f,4.24f,6,.81f+.21f*Sin(x*2));
            west.Finish(scenery,paint,"Rain court tracery");

            var lake=new GardenTrim();
            lake.Quay(new(67.015f,3.507f,3),new(67.015f,3.507f,11),10);
            lake.Quay(new(67,3.507f,10.985f),new(79,3.507f,10.985f),15);
            lake.Quay(new(80.985f,3.507f,-3),new(80.985f,3.507f,3),8);
            lake.Quay(new(68.015f,3.507f,-3),new(68.015f,3.507f,3),8);
            lake.Quay(new(81,3.507f,3.015f),new(91.8f,3.507f,3.015f),13);
            foreach (float x in new[]{63.46f,72.8f,80,87.2f}) lake.Arcade(x,x<79);
            foreach (float x in new[]{76.4f,83.6f,90.8f}) lake.Arch(x);
            lake.Hall();
            lake.Finish(scenery,paint,"Night hall and quay");

            var bed=new GardenTrim();
            void Edge(float x,float z,float size)
            {
                for(int i=0;i<7;i++)
                {
                    float a=i*2.4f+x;
                    float r=size*(.33f+.12f*Sin(a));
                    Rock(x+Cos(a)*size*.48f,z+Sin(a)*size*.31f,r,r*.84f,3.42f+.38f*r+.078f*Cos(i*5),2.92f);
                }
                bed.Reeds(x,3.49f,z,6,size);
            }
            Edge(67.96f,8.86f,.96f);
            Edge(78.96f,9.84f,.92f);
            Edge(80.22f,5.15f,1.16f);
            Edge(84.09f,3.63f,.73f);
            Edge(87.68f,3.64f,.81f);
            // Keep the island below the walkway. No new walkable surface.
            for (int i=0;i<9;i++)
            {
                float a=i*2.4f;
                float r=.29f+.09f*Sin(i*7);
                Rock(88.4f+.54f*Cos(a),4.36f+.48f*Sin(a),r,r*.78f,3.63f+.13f*Cos(a*3),3.09f);
            }
            Edge(65.81f,-3.85f,.76f);
            Edge(81.24f,-4.01f,.86f);
            Edge(73.54f,-7.61f,1.06f);
            bed.Finish(scenery,paint,"Reeds");
            FlushLandscape("Waterline");
            for(int i=0;i<5;i++)
            {
                var detail=new GardenTrim();
                detail.Gallery(i);
                string label="Gallery fretwork "+i;
                detail.Finish(scenery,paint,label);
                var screen=scenery.Find(label);
                var lod=screen.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.14f,new[]{screen.GetComponent<MeshRenderer>()})});
                lod.RecalculateBounds();
            }
        }
    }
}
