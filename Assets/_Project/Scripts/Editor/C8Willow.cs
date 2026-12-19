using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // Weeping willow (P8 round 3, 2026-12-18). The imported willow hung flat
        // diamond-shaped leaves ("rhombus cards", playtest frames 02640, 02820).
        // This one hangs long, narrow strand cards: each strand is a ribbon whose
        // texture is a twig with alternate lanceolate leaves, alpha-clipped, two
        // crossed ribbons per strand. Trunk and scaffold limbs are bark geometry
        // like FloweringPlum. Matches the imported tree's envelope at size 1
        // (about 5.2 m tall, 6.4 x 7.1 m crown). Rendering only, no collider.
        static Material willowStrands;

        void Willow(Transform parent,Vector3 foot,float size,float yaw,int seed,bool backdrop)
        {
            var bark=new LandscapeMesh();
            var rng=new System.Random(seed);
            float Pick(float lo,float hi)=>Lerp(lo,hi,(float)rng.NextDouble());
            var up=Vector3.up;
            var barkTone=new Color(.30f,.215f,.16f);

            void Limb(Vector3 a,Vector3 b,float r0,float r1,int sides=7)
            {
                var axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Abs(axis.y)<.95f ? up : Vector3.right).normalized;
                var z=Vector3.Cross(x,axis);
                const int rings=4;
                for(int k=0;k<=rings;k++)
                {
                    float t=(float)k/rings;
                    var p=Vector3.Lerp(a-axis*r0*.5f,b+axis*r1*.5f,t);
                    float r=Lerp(r0,r1,t);
                    int start=bark.Count;
                    for(int j=0;j<sides;j++)
                    {
                        float u=j*2*PI/sides;
                        float ridge=.5f+.5f*Cos(5*u+3*t);
                        bark.Point(p+(x*Cos(u)+z*Sin(u))*r*(.9f+.16f*ridge),barkTone*(.6f+.5f*ridge+.15f*t));
                    }
                    if(k>0) bark.Strip(start,sides,true);
                }
                bark.Lid(sides,b+axis*r1*.6f,barkTone);
            }

            // Leaning, slightly twisted trunk, forking at 2.1 m into five limbs that
            // rise and arch outward. Strands hang from the outer half of each limb.
            var lean=new Vector3(Pick(-.35f,.35f),0,Pick(-.35f,.35f));
            Vector3[] trunk={Vector3.zero,lean*.25f+up*.8f,lean*.55f+up*1.5f,lean*.8f+up*2.1f};
            for(int k=0;k<trunk.Length-1;k++) Limb(trunk[k],trunk[k+1],.24f-.035f*k,.21f-.035f*k,10);
            var crown=trunk[^1];
            var anchors=new List<(Vector3 p,Vector3 out_)>();
            for(int i=0;i<5;i++)
            {
                float a=i*2*PI/5+Pick(-.3f,.3f);
                var dir=new Vector3(Cos(a),0,Sin(a));
                var mid=crown+dir*Pick(.7f,1.1f)+up*Pick(1.2f,1.7f);
                var tip=mid+dir*Pick(1.2f,1.8f)+up*Pick(.2f,.6f);
                Limb(crown,mid,.13f,.085f);
                Limb(mid,tip,.085f,.022f,5);
                for(int k=0;k<22;k++)
                {
                    float t=Pick(.2f,1.04f);
                    var p=t<.5f ? Vector3.Lerp(crown,mid,.5f+t) : Vector3.LerpUnclamped(mid,tip,(t-.5f)*2);
                    anchors.Add((p,dir));
                }
                // Two arching side branches per limb fill the crown between the
                // scaffold limbs, so no limb ends as a bare fork against the sky.
                foreach(int side in new[]{-1,1})
                {
                    float b=a+side*Pick(.45f,.7f);
                    var bdir=new Vector3(Cos(b),0,Sin(b));
                    var from=side<0 ? Vector3.Lerp(crown,mid,Pick(.6f,.85f)) : Vector3.Lerp(mid,tip,Pick(.2f,.45f));
                    var bend=from+bdir*Pick(.5f,.8f)+up*Pick(.15f,.35f);
                    var end=bend+bdir*Pick(.5f,.8f)-up*Pick(.05f,.3f);
                    Limb(from,bend,.05f,.03f,5);
                    Limb(bend,end,.03f,.014f,4);
                    for(int k=0;k<12;k++)
                    {
                        float t=Pick(.1f,1.02f);
                        var p=t<.5f ? Vector3.Lerp(from,bend,2*t) : Vector3.LerpUnclamped(bend,end,(t-.5f)*2);
                        anchors.Add((p,bdir));
                    }
                }
            }

            // Strand ribbons. uv.y runs 0 at the attachment to `length` metres at the
            // tip (the texture tiles every .6 m); uv.x 0..1 across .16 m.
            var points=new List<Vector3>();
            var normals=new List<Vector3>();
            var uv=new List<Vector2>();
            var tones=new List<Color32>();
            var faces=new List<int>();
            const float width=.16f;
            foreach(var (p,dir) in anchors)
            {
                for(int s=0;s<2;s++)
                {
                    float length=Pick(1.6f,3.3f)*(p.y>3.6f ? 1 : .8f);
                    // Keep the tips above the ground or the water at the foot.
                    length=Min(length,p.y-.45f);
                    var start=p+new Vector3(Pick(-.12f,.12f),0,Pick(-.12f,.12f));
                    var drift=dir*Pick(.15f,.45f)+new Vector3(Pick(-.1f,.1f),0,Pick(-.1f,.1f));
                    float turn=Pick(0,PI);
                    byte tone=(byte)Pick(150,255);
                    for(int plane=0;plane<2;plane++)
                    {
                        float a=turn+plane*PI*.5f;
                        var side=new Vector3(Cos(a),0,Sin(a))*width*.5f;
                        var face=Vector3.Cross(side,up).normalized;
                        const int segments=6;
                        int first=points.Count;
                        for(int k=0;k<=segments;k++)
                        {
                            float t=(float)k/segments;
                            // Out a little, then straight down under gravity.
                            var c=start+drift*Sin(t*PI*.5f)-up*length*t;
                            float w=Lerp(1,.55f,t);
                            points.Add(c-side*w); points.Add(c+side*w);
                            normals.Add(face); normals.Add(face);
                            uv.Add(new(0,length*t/.6f)); uv.Add(new(1,length*t/.6f));
                            var col=new Color32(tone,(byte)(255*t),0,255);
                            tones.Add(col); tones.Add(col);
                            if(k>0)
                            {
                                int i0=first+2*(k-1);
                                faces.AddRange(new[]{i0,i0+2,i0+1,i0+1,i0+2,i0+3});
                            }
                        }
                    }
                }
            }

            var root=Group("Willow",parent);
            root.localPosition=foot;
            root.localRotation=Quaternion.Euler(0,yaw,0);
            root.localScale=Vector3.one*size;
            if(backdrop) root.gameObject.layer=1;
            bark.Emit(root,"Willow trunk",art.Surface("paint"),true);
            var mesh=new Mesh{ name="Willow strands" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetColors(tones);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateBounds();
            if(!willowStrands)
            {
                willowStrands=new Material(Shader.Find("NullSpace/C8/P8/WillowStrand")){ name="Willow strands" };
                willowStrands.mainTexture=WillowStrandMap();
            }
            var node=Group("Willow strands",root).gameObject;
            node.layer=1;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.AddComponent<MeshRenderer>();
            r.sharedMaterial=willowStrands;
            r.shadowCastingMode=ShadowCastingMode.TwoSided;
        }

        // One .6 m length of strand on a 128 x 480 tile: a thin twig down the middle
        // and alternate narrow leaves (10-13 cm x 1.3 cm) angled down and out.
        static Texture2D WillowStrandMap()
        {
            const int w=128,h=480;
            var px=new Color32[w*h];
            var random=new System.Random(4271);
            float Unit()=>(float)random.NextDouble();
            void Dab(float cx,float cy,float r,float light)
            {
                int x0=FloorToInt(cx-r-1),x1=CeilToInt(cx+r+1),y0=FloorToInt(cy-r-1),y1=CeilToInt(cy+r+1);
                for(int y=y0;y<=y1;y++)
                for(int x=x0;x<=x1;x++)
                {
                    if(x<1 || x>=w-1) continue;
                    int yy=((y%h)+h)%h;
                    float cover=Clamp01(r+.5f-Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy)));
                    int i=yy*w+x;
                    if(cover*255>=px[i].a) px[i]=new Color(light,light,light,cover);
                }
            }
            for(int y=0;y<h;y++) Dab(w*.5f+1.2f*Sin(y*.05f),y,1.3f,.32f);
            for(int i=0;i<16;i++)
            {
                float y=i*h/16f+Unit()*8;
                int sign=i%2==0?1:-1;
                float len=80+24*Unit();
                float ang=(18+10*Unit())*Deg2Rad;
                var d=new Vector2(sign*Sin(ang),Cos(ang));
                var start=new Vector2(w*.5f,y);
                float light=.45f+.5f*Unit();
                for(float t=0;t<=1;t+=1f/len)
                {
                    // Lanceolate: widest at a third of the length, long tapering point.
                    float half=5.4f*Sin(PI*Pow(t,.62f))*(1-.25f*t);
                    var p=start+d*len*t;
                    Dab(p.x,p.y,Max(.6f,half),light*(.82f+.3f*t));
                }
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true){ name="Willow strand",wrapMode=TextureWrapMode.Repeat,anisoLevel=4 };
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }
    }
}
