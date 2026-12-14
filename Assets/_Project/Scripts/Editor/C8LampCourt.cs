using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        sealed partial class GardenJoinery
        {
            public void BankLantern(bool distant=false)
            {
                if(distant) DistantLantern();
                else Lantern();
                var up=Vector3.up;
                Rod(-up*1.012f,-up*.286f,.045f,Walnut,.71f);
                if(distant) return;
                Turn(-up*1.004f,up,Ink,1,new(0,.083f),new(.052f,.083f),
                    new(.071f,.061f),new(.132f,.05f));
                foreach(float y in new[]{.506f,.866f,.961f}) Band(-up*y,up,.054f,.021f,Bronze);
                // Narrow upper and lower guides sit proud of the curved silk.
                for(int i=0;i<8;i++)
                {
                    var dir=Quaternion.Euler(0,i*45,0)*Vector3.right;
                    foreach(int s in Signs)
                        Rod(dir*.206f+up*(.148f*s),dir*.189f+up*(.208f*s),.007f,Ebony);
                }
            }

            // Local origin is the south-west corner of NightPath. All joints
            // stay below the walking tolerance or outside the 3 m clear span.
            public void LampWalk()
            {
                // Stagger the joints. The four runs end at the same thresholds.
                for(int col=0;col<4;col++)
                {
                    float start=0;
                    for(int j=0;start<8;j++)
                    {
                        float end=start+(j==0 && col%2==1 ? .43f : .82f+.105f*Sin(14*col+4.31f*j));
                        if(end>7.64f) end=8;
                        byte g=(byte)(105+12*Sin(j*7.77f+col*56));
                        Block(new(.623f+col*.585f,-.044f,(start+end)/2),
                            new(.577f,.100f,end-start-.009f),new((byte)(g-7),g,(byte)(g+4),135));
                        start=end;
                    }
                }
                // Transitional thresholds catch the open sky at either end.
                foreach(float z in new[]{-.124f,8.124f})
                for(int j=0;j<3;j++)
                {
                    Block(new(j+.5f,-.036f,z),new(.992f,.088f,.243f),Stone);
                    Block(new(j+.5f,.008f,z<0?-.018f:8.018f),new(.956f,.004f,.017f),Bronze);
                }
                // Only the outboard edge projects over the reflected water.
                for(int i=0;i<12;i++)
                {
                    float z=(i+.5f)*8/12;
                    Block(new(.157f,-.047f,z),new(.29f,.105f,.658f),i%3==0?Stone:Slate);
                    Block(new(2.858f,-.057f,z),new(.34f,.132f,.659f),i%4==0?Ash:Stone);
                    foreach(float x in new[]{.321f,2.68f})
                        Block(new(x,.001f,z),new(.021f,.012f,.658f),Bronze);
                    Block(new(3.027f,-.099f,z),new(.021f,.035f,.657f),Slate);
                }
                for(int j=0;j<6;j++)
                {
                    float z=.54f+j*1.29f;
                    Block(new(.22f,.015f,z),new(.296f,.024f,.31f),Ink);
                    Band(new(.22f,.033f,z),Vector3.up,.116f,.017f,Bronze);
                    foreach(int s in Signs)
                    foreach(int t in Signs)
                        Band(new(.22f+s*.119f,.028f,z+t*.117f),Vector3.up,.012f,.007f,Brass);
                }
            }

            public void NightLanding()
            {
                // Meet the north threshold and the foot of the staircase without
                // covering the first riser. This is dressing over NightCourt only.
                for(int col=0;col<20;col++)
                {
                    float start=col<4?8.25f:8;
                    for(int j=0;start<14;j++)
                    {
                        float end=start+(j==0 && col%2==0?.47f:.91f+.112f*Sin(15.1f*col+j*6.88f));
                        if(end>13.69f) end=14;
                        byte g=(byte)(112+11*Sin(col*4.63f+8.41f*j));
                        Block(new((col+.5f)*.75f,-.041f,(start+end)/2),new(.742f,.094f,end-start-.009f),
                              new((byte)(g-7),g,(byte)(g+4),135));
                        start=end;
                    }
                }
            }

            public void LakeScreens()
            {
                // Bed the sill in running bond, with a darker plinth down into the lake.
                for(int row=0;row<7;row++)
                {
                    float z0=0;
                    for(int k=0;z0<8;k++)
                    {
                        float z1=z0+(row%2==0 && k==0?.31f:.635f+.053f*Cos(4*row+k*7));
                        if(z1>7.79f) z1=8;
                        byte c=(byte)(row<2 ? 72 : 123+15*Sin(5*row+11*k));
                        Block(new(-.21f,-.324f+row*.196f,(z0+z1)/2),new(.387f,.189f,z1-z0-.008f),
                            new(c,(byte)(c+5),(byte)(c+6),170));
                        z0=z1;
                    }
                }
                Block(new(-.22f,.975f,4),new(.44f,.092f,8.03f),Slate);
                Block(new(-.22f,1.043f,4),new(.397f,.062f,8.02f),Cedar);
                // Three open bays beside the existing timber pier. A double
                // circular lattice frames the rock face rather than hiding it.
                float[] posts={.08f,2.18f,4,6,7.92f};
                foreach(float z in posts)
                {
                    var at=new Vector3(-.159f,1.042f,z);
                    Block(at+Vector3.up*.928f,new(.208f,1.885f,.16f),Walnut);
                    foreach(float y in new[]{.07f,1.74f})
                        Block(at+Vector3.up*y,new(.226f,.066f,.187f),Bronze);
                    Block(at+Vector3.up*1.695f,new(.393f,.135f,.257f),Teal);
                    Beam(at+Vector3.up*1.38f,at+new Vector3(.423f,1.938f,0),.10f,.097f,Cedar);
                }
                for(int bay=0;bay<4;bay++)
                {
                    float z=(posts[bay]+posts[bay+1])/2, span=posts[bay+1]-posts[bay];
                    Vector3 Frame(float u,float y) => new(-.178f,1.909f+y,z+u);
                    foreach(int sign in Signs)
                    {
                        Block(Frame(0,.77f*sign),new(.116f,.092f,span-.14f),Red);
                        Block(Frame(0,.709f*sign),new(.104f,.026f,span-.14f),Brass);
                        Block(Frame(sign*(span/2-.154f),0),new(.081f,1.49f,.039f),Cedar);
                    }
                    // Leave the back of the load-bearing pier in deep shade.
                    if(bay==2)
                    {
                        for(int k=-3;k<=3;k++)
                            Block(Frame(k*.245f,0),new(.092f,1.47f,.241f),Walnut);
                        Block(Frame(0,0)+Vector3.right*.062f,new(.064f,1.51f,.19f),Red);
                        Rosette(Frame(0,.16f)+Vector3.right*.10f,Vector3.right,.079f,8);
                        continue;
                    }
                    for(int j=0;j<24;j++)
                    {
                        float a=j*PI/12;
                        foreach(float radius in new[]{.558f,.644f})
                            Block(Frame(radius*Sin(a),radius*Cos(a)),new(.061f,.043f,2*Tan(PI/24)*(radius+.021f)),
                                  Walnut,Quaternion.Euler(j*15,0,0));
                        if(j%3==0) Rod(Frame(.55f*Sin(a),.55f*Cos(a)),Frame(.654f*Sin(a),.654f*Cos(a)),.019f,Bronze);
                    }
                    foreach(int s in Signs)
                    {
                        Beam(Frame(.63f*s,0),Frame((span/2-.12f)*s,0),.057f,.051f,Walnut);
                        foreach(int t in Signs)
                            Beam(Frame(.455f*s,.455f*t),Frame(.71f*s,.71f*t),.045f,.044f,Cedar);
                    }
                    for(int j=-2;j<=2;j++)
                    {
                        float u=j*.182f,h=Sqrt(.556f*.556f-u*u);
                        Block(Frame(u,0),new(.031f,h*2,.029f),Red);
                    }
                }
                Block(new(-.185f,2.866f,4),new(.26f,.175f,8.11f),Walnut);
                Block(new(-.16f,2.927f,4),new(.251f,.028f,8.12f),Bronze);
                Block(new(-.13f,3.061f,4),new(1.195f,.132f,8.21f),Ebony);
                Block(new(.46f,2.982f,4),new(.098f,.137f,8.25f),Teal);
                for(int i=0;i<=40;i++)
                {
                    float z=i*.202f-.04f;
                    Block(new(-.131f,2.967f,z),new(1.29f,.082f,.082f),Cedar);
                    Block(new(-.138f,3.155f,z),new(1.33f,.069f,.194f),Slate);
                    Rod(new(-.81f,3.196f,z-.1f),new(.545f,3.196f,z-.1f),.046f,Ink);
                }
            }

            public void GallerySoffit()
            {
                // The high walk crosses the path from x=-.54 to x=8.8. Hide
                // the slab underside with boards spanning between its supports.
                for(int i=0;i<13;i++)
                    Block(new(4.13f,3.999f,3.89f+(i+.5f)*2.22f/13),
                        new(9.47f,.085f,.166f),i%4==0?Walnut:Ebony);
                for(int i=0;i<24;i++)
                    Block(new(-.405f+i*.395f,3.907f,5),new(.092f,.122f,2.37f),Cedar);
                foreach(int s in Signs)
                {
                    float z=5+s*1.156f;
                    Block(new(4.13f,3.958f,z),new(9.52f,.354f,.181f),Walnut);
                    Block(new(4.13f,3.802f,z),new(9.54f,.045f,.196f),Teal);
                    Block(new(4.13f,3.837f,z),new(9.54f,.018f,.19f),Brass);
                    Block(new(4.13f,3.815f,5+s*.565f),new(9.43f,.143f,.147f),Red);
                }
                foreach(float x in new[]{-.54f,8.8f})
                {
                    Block(new(x,1.84f,5),new(.57f,3.66f,1.826f),Walnut);
                    Block(new(x,-.05f,5),new(.687f,.74f,1.99f),Slate);
                    Block(new(x,.335f,5),new(.73f,.113f,2.06f),Stone);
                    Block(new(x,.472f,5),new(.587f,.069f,1.863f),Bronze);
                    // Exposed pier faces above the water line.
                    foreach(int side in Signs)
                    {
                        float face=x+side*.293f;
                        foreach(float offset in new[]{-.79f,.79f})
                            Block(new(face,1.92f,5+offset),new(.084f,2.91f,.117f),Red);
                        foreach(float y in new[]{.63f,3.18f})
                        {
                            Block(new(face,y,5),new(.08f,.127f,1.67f),Teal);
                            foreach(float offset in new[]{-.74f,0,.74f})
                                Band(new(face+.043f*side,y,5+offset),Vector3.right,.039f,.024f,Bronze);
                        }
                    }
                    Block(new(x,3.36f,5),new(.689f,.168f,2.02f),Red);
                    Block(new(x,3.496f,5),new(.942f,.132f,2.126f),Teal);
                }
            }
        }
    }
}
