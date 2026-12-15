using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // Lean and taper the far ridges independently of the outcrops carrying
        // trees or platforms. The high side of each ridge faces a different way.
        static void RidgePeak(LandscapeMesh mesh,float x,float z,float rx,float rz,float height,float seed)
        {
            int sides=rx>=9 ? 17 : 24;
            float bearing=seed*2.4f;
            // Alternate broad, sheared beds with thinner needles, preserving
            // the foot and the location of the high point.
            float needle=.5f+.5f*Sin(seed*3.29f);
            float neck=Lerp(.155f,.56f,needle);
            float tilt=.47f*Cos(seed*5);
            float rake=.31f*Sin(seed);
            // A summit can be a spur or a broad tilted table. Two narrow
            // setbacks expose ledges without widening the valley floor.
            float table=.5f+.5f*Sin(seed*4);
            // Four different crest profiles. Keep the root ring and the
            // pagoda sightline, sculpt only the upper part of each outcrop.
            int form=FloorToInt(4*Repeat(Abs(seed)*.618034f+.17f,1));
            float breakAt=.55f+.12f*Cos(seed*3);
            for(int j=0;j<=10;j++)
            {
                int start=mesh.Count;
                float t=j switch { 0=>0,1=>.24f,2=>.37f,3=>breakAt,4=>breakAt+.017f,
                    5=>.735f,6=>.81f,7=>.83f,8=>.915f,9=>.975f,_=>1 };
                float span=j switch {
                    0=>1.27f,1=>1.03f,2=>.96f,3=>.93f,4=>.77f,5=>.73f,
                    6=>.69f,7=>.55f,8=>neck+.08f,9=>neck,_=>neck*(.37f+.48f*table) };
                for(int i=0;i<sides;i++)
                {
                    float a=2*PI*i/sides;
                    float flute=.114f*Sin(5*a+seed)+.066f*Cos(9*a-seed)+.1f*Sin(3*a+2*t);
                    float cleft=Max(0,Cos(4*a+bearing+.37f*t));
                    float taper=1-.31f*(1-needle)*SmoothStep(0,1,InverseLerp(.36f,.85f,t));
                    float r=taper*span*(1+flute+.041f*Cos(j*7+i*13)-.23f*cleft*cleft);
                    // Vary the elevation along the crest. The notch continues
                    // down the face as a crease instead of ending at the rim.
                    float shoulder=Max(0,Cos(a-bearing));
                    float saddle=Max(0,Cos(2*a+seed));
                    float loss=(.14f+.21f*needle)*shoulder*shoulder+.14f*saddle*saddle+.052f*cleft;
                    float h=t-loss*t*t*(1-.4f*table)+.036f*Sin(2*a+seed)*Sin(PI*t);
                    // A tilted crest fractures along the same strike down the face.
                    float fault=Max(0,Cos(3*a+bearing+.53f*t));
                    float gap=fault*fault*fault;
                    r*=1-.32f*gap-.12f*Abs(Cos(a-bearing));
                    h-=.13f*gap*t*t*(1-.85f*SmoothStep(0,1,InverseLerp(.91f,1f,t)));
                    // Beds cant in the direction of the dip and break into
                    // shoulders at different heights along the same fault.
                    float dip=Cos(a-bearing+.35f*t);
                    float bed=SmoothStep(0,1,InverseLerp(.48f+.18f*table,.68f+.18f*table,t));
                    float shear=bed*dip*(1-t)*(.19f+.46f*needle);
                    r*=1+shear-.12f*gap*bed;
                    h-=.087f*bed*Max(0,-dip)*(.52f+.48f*Cos(5*a+seed));
                    float crown=SmoothStep(0,1,InverseLerp(.42f,1,t));
                    float spur=Cos(a-bearing+1.1f);
                    float axis=Sin(a-bearing+1.1f);
                    float shoulderCut=Max(0,-spur);
                    float run=0;
                    switch(form)
                    {
                        case 0: // Long sloping shoulder, shallow upper bench.
                            r*=1+crown*(.37f-.62f*Abs(axis));
                            h-=.19f*crown*shoulderCut;
                            run=.17f*crown;
                            break;
                        case 1: // Narrow, leaning spur with a broken lip.
                            r*=1-.43f*crown;
                            run=-.28f*crown;
                            h-=.14f*crown*gap;
                            break;
                        case 2: // Flat bed with a pair of incised gullies.
                            r*=1+crown*(.43f-.37f*gap);
                            h=Lerp(h,t-.08f*gap,.63f*crown);
                            break;
                        default: // Stepped crag, sheared down one face.
                            r*=1-.33f*bed*shoulderCut;
                            h-=.13f*bed*Abs(axis);
                            run=.12f*bed;
                            break;
                    }
                    float light=.74f+.17f*shear-.23f*gap+.26f*t+.34f*flute-.21f*cleft;
                    mesh.Point(new(x+rx*(tilt*t+run+r*Cos(a)),Lerp(-12,height,h),
                        z+rz*(r*Sin(a)+rake*t)),Color.white*light);
                }
                if(j>0) mesh.Strip(start,sides,true);
            }
            float offset=form switch {0=>.17f,1=>-.28f,2=>0,_=>.12f};
            mesh.Lid(sides,new(x+rx*(tilt+offset),height-.41f,z+rz*rake),Color.white);
        }

        // Follow the rock shelf behind the gallery, then spill through the
        // open arch. Both sheets and the spray share one transparent draw.
        void Waterfalls()
        {
            var water=new LandscapeMesh();
            void Sheet(Vector3 top,Vector3 foot,float width,float seed,bool shelf=false)
            {
                const int across=13;
                for(int row=0;row<=22;row++)
                {
                    int start=water.Count;
                    float t=row/22f;
                    var center=Vector3.Lerp(top,foot,t);
                    // The second sheet runs across the ledge before it drops.
                    float fall=shelf ? Max(0,(t-.41f)/.59f) : t;
                    float run=shelf ? .16f*t+.84f*fall*fall : t*t;
                    center.y=Lerp(top.y,foot.y,run);
                    for(int i=0;i<across;i++)
                    {
                        float u=i/(across-1f);
                        float x=(u-.5f)*width*(1-.25f*Sin(t*PI)+.14f*t)+.041f*Sin(13*t+seed*19);
                        float z=.061f*Cos(u*21+seed*31+t)+.24f*(u-.5f)*(u-.5f);
                        water.Point(center+new Vector3(x,0,z),new(u,t,0,seed));
                    }
                    if(row!=0) water.Strip(start,across,false);
                }
            }
            void Spray(Vector3 center,Vector3 right,Vector3 up,float kind)
            {
                int start=water.Count;
                for(int j=0;j<2;j++)
                for(int i=0;i<2;i++)
                    water.Point(center+(2*i-1)*right+(2*j-1)*up,new(i,j,kind,1));
                water.Strip(start+2,2,false);
            }
            foreach(int sign in new[]{-1,1})
            {
                float x=54.84f+sign*1.24f;
                float h=sign<0?12.36f:11.13f;
                float width=sign<0?1.86f:1.33f;
                var lip=new Vector3(x,h,10.65f);
                var shelf=new Vector3(x,2.46f,9.51f);
                Rock(x,12.55f,1.59f,2.02f,h-.04f);
                Rock(x,9.75f,1.48f,1.75f,2.38f);
                Rock(x,8.07f,1.33f,1.05f,2.08f);
                Sheet(lip+Vector3.forward*.77f,shelf-Vector3.up*.58f,width,.47f+.17f*sign);
                Spray(shelf+Vector3.up*.152f,Vector3.right*width*.72f,Vector3.up*.85f,1);
                Vector3 end=new(x-sign*.14f,-1.28f,5.19f+.23f*sign);
                Sheet(shelf+Vector3.forward*.48f+Vector3.up*.16f,end,width*1.13f,.34f+.28f*sign,true);
                Sheet(shelf+new Vector3(.44f*sign,.11f,.33f),end+new Vector3(sign*.55f,0,.23f),.55f,.93f,true);
                // The lower fall strikes the projecting ledge before the pool.
                // Keep the spray on the water mesh so its edges move with the current.
                for(int i=0;i<5;i++)
                {
                    float a=sign*1.31f+i*2.4f;
                    Vector3 hit=shelf+new Vector3(Cos(a)*width*.36f,.21f+.11f*Sin(2*a),-.64f+.36f*Sin(a));
                    Spray(hit,new Vector3(.44f,0,Sin(a)*.4f),new Vector3(.13f*Cos(a),.57f,0),1);
                    Spray(end+new Vector3(.63f*Cos(a),.55f,.58f*Sin(a)),new Vector3(.55f,0,.22f*Sin(a)),
                        new Vector3(.15f*Sin(a),.73f,0),1);
                }
                end.y=-1.025f;
                Spray(end,Vector3.right*1.55f,Vector3.forward*1.94f,.7f);
                Spray(end+Vector3.up*.29f,Vector3.right*1.32f,Vector3.up*.98f,1);
                Spray(end+Vector3.up*.19f,Vector3.forward*1.25f,Vector3.up*.86f,1);
                for(int i=0;i<8;i++)
                {
                    float r=.21f+.15f*Cos(i*4);
                    Rock(x+sign*(1.02f+.33f*Cos(i)),4.4f+.41f*i,r,r*1.4f,-.94f+.52f*r,-2);
                }
            }
            Rock(54.88f,8.47f,.61f,1.46f,3.21f);
            Rock(54.94f,6.84f,.42f,.92f,1.13f);
            water.Emit(scenery,"Twin cascades",art.Surface("Cascade"));
        }

        sealed partial class GardenTrim
        {
            // In the local XY plane of the east abutment. Nothing projects
            // into the middle 2.5 metres needed by the borrowed flight.
            public void Abutment()
            {
                foreach(int s in new[]{-1,1})
                {
                    Vector3 At(float x,float y,float z=0) => new(s*x,y,z);
                    foreach(float x in new[]{1.43f,2.84f})
                    {
                        Bar(At(x,3.61f),At(x,6.71f),.174f,.145f,grey*.64f);
                        Bar(At(x,3.65f),At(x,4.02f),.31f,.22f,grey);
                        Bar(At(x,6.33f),At(x,6.66f),.32f,.218f,grey);
                        Bar(At(x,4.06f),At(x,4.13f),.26f,.217f,blue);
                    }
                    Bar(At(1.27f,6.73f),At(3,6.73f),.22f,.28f,wood);
                    Bar(At(1.27f,6.56f),At(3,6.56f),.08f,.23f,gold);
                    Bar(At(1.27f,4.23f),At(3,4.23f),.17f,.14f,grey);
                    Bar(At(2.13f,4.31f),At(2.13f,6.46f),1.15f,.07f,dark);
                    for(int k=-3;k<=3;k++)
                    {
                        float u=2.13f+.154f*k;
                        Bar(At(u,4.38f,.056f),At(u,6.37f,.056f),.13f,.036f,blue*.72f);
                    }
                    for(int k=0;k<8;k++)
                    {
                        Vector3 Corner(int i,float r)
                        {
                            float a=i*PI/4;
                            return At(2.13f+r*Cos(a),5.39f+r*Sin(a),.107f);
                        }
                        Bar(Corner(k,.49f),Corner(k+1,.49f),.06f,.055f,grey);
                        Bar(Corner(k,.38f),Corner(k+1,.38f),.03f,.04f,gold);
                        Bar(Corner(k,.38f),Corner(k+2,.38f),.025f,.036f,wood);
                    }
                }
            }

            public void Shutters()
            {
                foreach(int side in new[]{-1,1})
                for(int floor=0;floor<3;floor++)
                {
                    float x=72+side*3.94f, y=5.6f+3.2f*floor;
                    Vector3 At(float u,float h,float depth=0) => new(x+u,y+h,17.01f-depth);
                    for(int i=-4;i<=4;i++)
                    {
                        float u=i*.286f;
                        Bar(At(u,-.88f),At(u,.88f),i%4==0 ? .084f : .038f,.091f,dark);
                        if(i==4) continue;
                        Bar(At(u,.52f),At(u+.143f,.72f),.027f,.068f,wood);
                        Bar(At(u+.143f,.72f),At(u+.286f,.52f),.027f,.068f,wood);
                    }
                    foreach(float h in new[]{-.84f,-.56f,.51f,.85f})
                        Bar(At(-1.18f,h),At(1.18f,h),.069f,.121f,wood);
                    Bar(At(-1.44f,1.04f),At(1.44f,1.04f),.14f,.48f,blue*.69f);
                    Bar(At(-1.46f,.96f,.22f),At(1.46f,.96f,.22f),.032f,.044f,gold);
                    Bar(At(-1.35f,-.95f),At(1.35f,-.95f),.12f,.29f,grey);
                    foreach(int s in new[]{-1,1})
                        Bar(At(s*1.31f,.72f),At(s*1.58f,1.04f),.12f,.14f,wood);
                }
            }
        }

        void TerraceFace()
        {
            var wall=Group("East abutment",scenery);
            wall.SetLocalPositionAndRotation(new(91.96f,0,0),Quaternion.Euler(0,-90,0));
            Bank("masonry",91.9f,0,.2f,6,3.60f,-.29f);
            var trim=new GardenTrim();
            trim.Abutment();
            trim.Finish(wall,art.Surface("paint"),"Stone and bronze panels");
        }

        void ShutterBays(Transform night)
        {
            var detail=new GardenTrim();
            detail.Shutters();
            detail.Finish(night,art.Surface("paint"),"Lantern bays");
        }
    }
}
