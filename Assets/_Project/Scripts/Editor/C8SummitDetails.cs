using NullSpace.Playtests;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void SummitDetails(C8Courtyard court)
        {
            // The unscaled plan is only 392 mm long. Draw in full-size metres,
            // reduce once at the common root and let the window supply its own scale.
            var single=Craft("Single gallery",j=>j.FoldedGallery(true));
            foreach(var t in new[]{court.model.crops[0].source,court.model.crops[0].solid})
                Install(t.transform,single,scale:.0025f);
            var corridor=Craft("Folded gallery",j=>j.FoldedGallery());
            var pool=Craft("Pond blossoms",j=>j.PondBlossoms());
            var rim=Craft("Carved moon",j=>j.Moon());
            foreach(var option in new[]{court.model.crops[1].source,court.model.crops[1].solid,court.model.crops[2].solid})
            {
                var t=option.transform;
                Install(t,corridor,scale:.01f);
                Install(t,pool,new(.026f,-.014f,.19f),.01f);
                Install(t,rim,new(0,.013f,.382f),.0118f);
            }
            Install(yard.Find("Octagon"),Craft("Octagonal fillet",j=>j.OctagonalFillet()),new(0,0,-.12f));
            Install(yard.Find("LookBack"),Craft("Return fillet",j=>j.OctagonalFillet()),new(0,0,.27f),.85f)
                .localRotation=Quaternion.Euler(0,180,0);
            Install(yard.Find("Dial"),Craft("Compass bezel",j=>j.Dial()),new(0,0,-.075f));
            Install(yard,Craft("Ink and porcelain",j=>j.Desk()),new(21.38f,8.88f,21.0229f),backdrop:true);
            Install(yard,Craft("Study roof frame",j=>j.Study()),new(23.4f,8,19.65f),backdrop:true);
            Install(yard,Craft("Tower plinth",j=>j.Plinth()),new(23.4f,8,67.23f),backdrop:true);
        }

        sealed partial class GardenJoinery
        {
            public void FoldedGallery(bool single=false)
            {
                // Stop the trim at each elbow, including the two inside corners.
                void Run(float x,float z,float length,bool across)
                {
                    Vector3 P(float u,float y,float v)=>across ? new(x+v,y,z-u) : new(x+u,y,z+v);
                    void Board(float u,float y,float v,float w,float h,float d,Color32 finish) =>
                        Block(P(u,y,v),across?new(d,h,w):new(w,h,d),finish);
                    int count=RoundToInt(length/.63f);
                    float pitch=length/count;
                    for(int i=0;i<count;i++)
                    {
                        float v=(i+.5f)*pitch;
                        Board(0,-.024f,v,1.334f,.061f,pitch-.008f,i%3==1?Ash:Stone);
                        Board(0,2.462f,v,1.642f,.082f,.068f,Cedar);
                    }
                    foreach(int s in Signs)
                    {
                        Board(s*.706f,-.022f,length/2,.066f,.062f,length,Slate);
                        Board(s*.666f,.005f,length/2,.022f,.014f,length,Bronze);
                        Board(s*.54f,2.39f,length/2,.085f,.116f,length,single?Teal:Red);
                        Board(s*.54f,2.326f,length/2,.091f,.018f,length,Brass);
                        Board(s*.81f,2.476f,length/2,.094f,.082f,length,Teal);
                    }
                    // Bed timbers and a returned fascia, tucked below the walking surface.
                    foreach(int side in Signs)
                    {
                        Board(side*.707f,-.308f,length*.5f,.213f,.232f,length,Walnut);
                        Board(side*.825f,-.206f,length*.5f,.069f,.119f,length,Red);
                        Board(side*.821f,-.373f,length*.5f,.051f,.035f,length,Bronze);
                        Board(side*.826f,2.604f,length*.5f,.115f,.185f,length,Walnut);
                        Board(side*.872f,2.679f,length*.5f,.114f,.067f,length,Slate);
                    }
                    // Open sides with a low sill. No rail across the perpendicular path.
                    int posts=Max(1,RoundToInt(length/3.08f));
                    for(int k=0;k<posts;k++)
                    {
                        float v=(k+.5f)*length/posts;
                        Board(0,-.182f,v,1.99f,.275f,.237f,Walnut);
                        Board(0,-.336f,v,1.94f,.044f,.256f,Teal);
                        Board(0,2.376f,v,1.84f,.176f,.144f,Walnut);
                        Board(0,2.282f,v,1.86f,.026f,.153f,Gold);
                        foreach(int s in Signs)
                        {
                            Board(s*.862f,1.21f,v,.102f,2.43f,.117f,single?Teal:Red);
                            Board(s*.862f,.113f,v,.156f,.241f,.19f,Slate);
                            Board(s*.862f,.26f,v,.159f,.055f,.196f,Bronze);
                            Board(s*.862f,2.22f,v,.272f,.124f,.311f,Jade);
                            Board(s*.862f,2.142f,v,.216f,.035f,.249f,Brass);
                            Beam(P(s*.833f,2.042f,v),P(s*.51f,2.32f,v),.073f,.081f,Red);
                        }
                    }
                }
                if(single)
                {
                    Run(0,0,19.2f,false);
                    // The short bridge ends in open air. Mark the last supported
                    // course on the bridge itself, never beyond the 19.2 m edge.
                    Block(new(0,.012f,19.12f),new(1.58f,.014f,.14f),Brass);
                    foreach(int s in Signs)
                    {
                        Block(new(.78f*s,.37f,19.061f),new(.13f,.74f,.18f),Slate);
                        Block(new(.78f*s,.74f,19.061f),new(.17f,.081f,.208f),Red);
                    }
                    return;
                }
                Run(0,0,9.2f,false);
                Run(-.8f,10,7.6f,true);
                Run(6,10.8f,17.6f,false);
                Run(-.8f,29.2f,7.6f,true);
                Run(0,30,9.2f,false);

                PineSeat();
                // A continuous lower chord ties the two bends and carries the pool.
                // All dimensions use the unfolded, full-size garden, including the
                // split tenon at the near left springing. No visual pier touches ground.
                foreach(float z in new[]{10.4f,19,27.6f})
                {
                    Block(new(6,-2.28f,z),new(2.36f,.29f,.79f),Slate);
                    Block(new(6,-2.466f,z),new(2.02f,.094f,.61f),Stone);
                }
                foreach(int sign in Signs)
                {
                    float x=6+sign*.89f;
                    Block(new(x,-2.28f,19),new(.235f,.24f,17.2f),Walnut);
                    foreach(float center in new[]{14.7f,23.3f})
                    foreach(int end in Signs)
                    {
                        float foot=center+4.3f*end;
                        Beam(new(x,-2.24f,foot),new(x,-.43f,center+1.2f*end),.235f,.204f,Red);
                        Beam(new(x,-2.24f,foot),new(x,-.38f,foot-end*1.24f),.183f,.156f,Walnut);
                    }
                }
                // Return the lower chord round both corners. The transverse
                // frame and its knees travel with the loan in either orientation.
                foreach(int side in Signs)
                {
                    float bend=19.6f+9.6f*side;
                    float support=19+8.6f*side;
                    float anchor=19+17.2f*side;
                    foreach(int edge in Signs)
                    {
                        float x=.72f*edge;
                        float z=bend+.69f*edge;
                        Block(new(x,-2.245f,(anchor+bend)*.5f),new(.192f,.213f,Abs(anchor-bend)+1.54f),Walnut);
                        Beam(new(x,-2.18f,bend),new(x,-.356f,bend+side*2.49f),.19f,.207f,Red);
                        Block(new(3,-2.236f,z),new(7.61f,.237f,.217f),Walnut);
                        Block(new(6+.72f*edge,-2.248f,(support+bend)*.5f),new(.213f,.212f,Abs(bend-support)+1.54f),Walnut);
                        foreach(float foot in new[]{0f,6f})
                        {
                            Block(new(foot+.72f*edge,-1.32f,bend),new(.213f,1.91f,.232f),Red);
                            Beam(new(foot,-2.19f,z),new(foot==0?2.33f:3.67f,-.37f,z),.194f,.19f,Red);
                        }
                    }
                    Block(new(0,-2.35f,bend),new(1.96f,.247f,1.94f),Slate);
                }
                // Seat the model lake on transverse bearers instead of leaving it
                // as a free disc alongside the bridge. Brackets meet the same truss.
                // Set the outer shoulders back under the tapered bowl. The
                // crossheads terminate at the inner stringer, with short through tenons.
                foreach(float z in new[]{15.86f,19,22.14f})
                {
                    float left=z==19?1.16f:1.77f;
                    const float right=5.34f;
                    float half=(left+right)*.5f;
                    Block(new(half,-2.61f,z),new(right-left,.236f,.261f),Walnut);
                    Block(new(half,-2.46f,z),new(right-left-.082f,.078f,.315f),Red);
                    Block(new(left+.048f,-2.61f,z),new(.081f,.246f,.274f),Bronze);
                    Beam(new(left+.28f,-2.685f,z),new(5.08f,-3.52f,19),.172f,.18f,Walnut);
                    foreach(float x in new[]{2.04f,3.35f})
                    {
                        Block(new(x,-2.366f,z),new(.27f,.16f,.47f),Slate);
                        Block(new(x,-2.226f,z),new(.34f,.122f,.59f),Stone);
                    }
                }
                foreach(float x in new[]{2.04f,3.35f})
                    Block(new(x,-2.356f,19),new(.21f,.217f,7.37f),Walnut);
                Block(new(5.11f,-2.94f,19),new(.29f,1.38f,.32f),Walnut);
                Beam(new(5.11f,-3.53f,19),new(6.88f,-2.27f,19),.23f,.207f,Walnut);
                foreach(int side in Signs)
                {
                    float z=side==1?36.2f:1.8f;
                    Block(new(0,-2.268f,z),new(2.33f,.243f,.79f),Slate);
                    foreach(int edge in Signs)
                    {
                        float x=edge*.88f;
                        Beam(new(x,-2.19f,z),new(x,-.36f,z+side*1.54f),.18f,.16f,Walnut);
                        Beam(new(x,-2.19f,z),new(x,-.36f,z-side*4.04f),.232f,.186f,Red);
                    }
                }
                for(int i=0;i<5;i++)
                foreach(int s in Signs)
                {
                    float x=(i==0 || i==4?0:6)+s*.9f,z=1.8f+8.6f*i;
                    bool chipped=i==0 && s<0;
                    Block(new(x,-.215f,z),new(.452f,.198f,.69f),Slate);
                    float y=chipped?-1.84f:-2.14f;
                    Block(new(x,y,z),new(.48f,.174f,.677f),Stone);
                    Block(new(x,.42f,z),new(.173f,.074f,.179f),Brass);
                    Block(new(x,2.28f,z),new(.238f,.114f,.246f),Teal);
                    foreach(int end in Signs)
                        Beam(new(x,2.22f,z),new(x,2.53f,z+end*.44f),.088f,.093f,Walnut);
                }
            }

            void PineSeat()
            {
                // The H05 stone planter sits outside the walk. Carry its two
                // bearers back to the last pier in the shared full-size plan.
                Block(new(.91f,-.69f,37.04f),new(.27f,.24f,2.01f),Walnut);
                foreach(float z in new[]{36.53f,37.71f})
                {
                    Block(new(2.17f,-.674f,z),new(3.48f,.20f,.21f),Walnut);
                    Block(new(3.84f,-.674f,z),new(.067f,.214f,.224f),Bronze);
                    Beam(new(.90f,-1.86f,36.2f),new(3.53f,-.73f,z),.185f,.19f,Red);
                }

                var center=new Vector3(3.03f,0,37.12f);
                Block(center+Vector3.down*.061f,new(1.90f,.135f,2.11f),new(77,82,57,170));
                foreach(int sign in Signs)
                {
                    Block(center+new Vector3(sign*.961f,.018f,0),new(.116f,.143f,2.28f),Slate);
                    Block(center+new Vector3(0,.018f,sign*1.078f),new(1.81f,.143f,.116f),Slate);
                    Block(center+new Vector3(0,-.13f,sign*1.109f),new(1.99f,.031f,.04f),Bronze);
                }
                // Low islands of moss between the exposed roots and the stone lip.
                for(int i=0;i<17;i++)
                {
                    float r=.14f+.058f*Sin(7*i);
                    var p=center+new Vector3(.68f*Cos(i*2.4f),-.014f,.79f*Sin(i*2.4f));
                    Turn(p,Vector3.up,i%3==0?new Color32(99,121,65,215):Moss,.83f,
                        new(0,r),new(.052f,r*.89f),new(.081f,r*.46f),new(.09f,.002f));
                }
            }

            public void PondBlossoms()
            {
                // The common frame below the bent gallery now carries the bowl.
                for(int i=0;i<6;i++)
                {
                    var p=new Vector3(.72f*Sin(3.9f*i),.078f,-3.51f+i*1.38f);
                    // A small cupped leaf at the root of each flower.
                    p.y=.028f;
                    Turn(p,Vector3.up,Moss,.96f,new(0,.008f),new(.003f,.122f),new(.014f,.178f),new(.018f,.159f),new(.006f,.008f));
                    if(i%2==0) continue;
                    var center=p+new Vector3(.14f,.23f,0);
                    Rod(p+Vector3.down*.13f,center,.019f,Moss);
                    for(int k=0;k<10;k++)
                    {
                        var axis=Quaternion.Euler(0,k*36,0)*new Vector3(.76f,k%2==0?.75f:.34f,0).normalized;
                        Turn(center,axis,new(222,158,147,0),.53f,new(0,.013f),new(.076f,.057f),new(.164f,.006f));
                    }
                    Band(center+Vector3.up*.05f,Vector3.up,.049f,.047f,Gold);
                }
            }

            public void OctagonalFillet()
            {
                Hoop(Vector3.zero,1.486f,.033f,.167f,Brass,8);
                Hoop(Vector3.zero,1.548f,.081f,.176f,Teal,8);
                Hoop(Vector3.zero,1.608f,.024f,.17f,Walnut,8);
                for(int k=0;k<8;k++)
                {
                    var axis=Quaternion.Euler(0,0,22.5f+k*45);
                    var p=axis*new Vector3(1.667f,0,-.095f);
                    Block(p,new(.146f,.181f,.039f),Bronze,axis);
                    Rosette(p+Vector3.back*.024f,Vector3.back,.069f,6);
                    foreach(int sign in Signs)
                        Band(axis*new Vector3(1.548f,sign*.445f,-.098f),Vector3.back,.024f,.029f,Gold);
                }
            }

            public void Dial()
            {
                Hoop(Vector3.zero,.815f,.091f,.133f,Teal);
                Hoop(Vector3.zero,.763f,.024f,.148f,Brass);
                Hoop(Vector3.zero,.634f,.042f,.115f,Cedar);
                for(int k=0;k<32;k++)
                {
                    var turn=Quaternion.Euler(0,0,k*11.25f);
                    Block(turn*new Vector3(.661f,0,-.077f),new(k%4==0?.136f:.051f,.019f,.023f),
                        k%4==0?Gold:Bronze,turn);
                }
                foreach(int s in Signs)
                {
                    Block(new(s*.684f,1.178f,.024f),new(.14f,.374f,.128f),Red);
                    Block(new(0,s*1.067f,.03f),new(1.86f,.161f,.198f),Walnut);
                    Block(new(0,s*.978f,-.054f),new(1.88f,.022f,.052f),Brass);
                    Block(new(.873f*s,0,.023f),new(.088f,2.58f,.176f),Cedar);
                    foreach(int o in Signs)
                        Block(new(.681f*s,.773f*o,-.061f),new(.359f,.057f,.06f),Jade,Quaternion.Euler(0,0,-s*o*45));
                }
            }

            public void Desk()
            {
                foreach(int s in Signs)
                {
                    Block(new(.416f*s,.019f,0),new(.017f,.017f,.423f),Teal);
                    Block(new(.402f*s,.022f,0),new(.009f,.012f,.417f),Gold);
                    Block(new(0,.019f,.205f*s),new(.838f,.017f,.016f),Jade);
                    Block(new(0,.023f,.194f*s),new(.826f,.01f,.006f),Brass);
                    for(int i=-3;i<=3;i++)
                        Block(new(.426f*s,-.004f,.047f*i),new(.009f,.023f,.023f),
                            i%2==0?Brass:Jade,Quaternion.Euler(45,0,0));
                    foreach(int v in Signs)
                    {
                        var p=new Vector3(.389f*s,.025f,.178f*v);
                        Block(p,new(.058f,.013f,.059f),Bronze);
                        Rosette(p+Vector3.up*.008f,Vector3.up,.024f,6);
                    }
                }
                // Brush rest and an inkstone along the free edge of the scroll.
                var slab=new Vector3(-.258f,-.063f,-.353f);
                Block(slab,new(.169f,.035f,.109f),Ink);
                Band(slab+Vector3.up*.018f,Vector3.up,.046f,.009f,Slate);
                Band(slab+Vector3.up*.023f,Vector3.up,.036f,.004f,Ebony);
                var a=new Vector3(.048f,-.057f,-.335f);
                Rod(a,a+new Vector3(.312f,0,-.02f),.009f,Cedar);
                Band(a,Vector3.left,.011f,.043f,Brass);
                Turn(a+Vector3.left*.018f,Vector3.left,Ebony,1,new(0,.008f),new(.029f,.01f),new(.067f,.001f));
                foreach(float x in new[]{.13f,.32f})
                    Block(new(x,-.057f,-.316f),new(.025f,.049f,.078f),Jade);
            }

            public void Study()
            {
                Block(new(0,-.018f,2.487f),new(2.08f,.059f,.265f),Walnut);
                Block(new(0,.009f,2.374f),new(2.105f,.01f,.027f),Brass);
                for(int i=-9;i<=9;i++)
                    Block(new(0,3.316f,i*.312f),new(6.45f,.109f,.085f),Cedar);
                foreach(int s in Signs)
                {
                    Block(new(1.36f*s,3.218f,0),new(.184f,.174f,5.86f),Red);
                    Block(new(1.36f*s,3.117f,0),new(.196f,.035f,5.89f),Brass);
                    Block(new(0,3.056f,s*1.48f),new(6.39f,.214f,.181f),Walnut);
                    Block(new(0,2.928f,s*1.48f),new(6.41f,.048f,.211f),Jade);
                    Block(new(3.114f*s,2.911f,0),new(.174f,.253f,5.91f),Walnut);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float z=side*1.48f;
                        if(s<0)
                        {
                            Block(new(-3.12f,1.475f,z),new(.169f,2.95f,.198f),Walnut);
                            Block(new(-3.12f,.201f,z),new(.213f,.402f,.243f),Slate);
                            Block(new(-3.12f,.42f,z),new(.221f,.044f,.255f),Bronze);
                        }
                        Block(new(3.054f*s,2.798f,z),new(.296f,.214f,.369f),Jade);
                        Beam(new(3.136f*s,2.297f,z),new(2.43f*s,2.988f,z),.117f,.129f,Red);
                    }
                }
                // The right-hand rear opening leads to the shutter. Keep its floor clear.
                Block(new(3.117f,2.684f,0),new(.177f,.214f,5.81f),Teal);
                Block(new(3.117f,2.57f,0),new(.195f,.032f,5.81f),Brass);
                Block(new(0,3.166f,0),new(1.69f,.148f,1.69f),Teal);
                Rosette(new(0,3.073f,0),Vector3.down,.691f,12);
            }

            public void Plinth()
            {
                // All vertical carving is set against the existing tower stonework.
                // Only flush inlay crosses the free terrace in front of the doorway.
                for(int k=-5;k<=5;k++)
                {
                    float x=k*.66f;
                    Block(new(x,.104f,.014f),new(.647f,.204f,.135f),Slate);
                    Block(new(x,.209f,.006f),new(.654f,.04f,.174f),Ash);
                    Block(new(x,.119f,-.052f),new(.511f,.078f,.028f),Stone);
                    foreach(int s in Signs)
                        Block(new(x+s*.254f,.111f,-.077f),new(.061f,.061f,.03f),Bronze,Quaternion.Euler(0,0,45));
                }
                // Bronze pulls inside the two door stiles, framed by a timber transom.
                foreach(int s in Signs)
                {
                    Block(new(s*1.076f,1.615f,.408f),new(.135f,2.83f,.173f),Red);
                    Block(new(s*1.076f,.57f,.401f),new(.156f,.14f,.202f),Bronze);
                    Block(new(s*1.076f,2.771f,.398f),new(.174f,.089f,.237f),Brass);
                    Block(new(s*.32f,1.552f,.534f),new(.204f,.224f,.111f),Teal,Quaternion.Euler(0,0,45));
                    Band(new(s*.32f,1.546f,.459f),Vector3.back,.065f,.131f,Gold);
                    Hoop(new(s*.32f,1.437f,.384f),.122f,.036f,.044f,Brass,16);
                }
                Block(new(0,2.792f,.426f),new(2.36f,.135f,.17f),Teal);
                Block(new(0,2.696f,.415f),new(2.27f,.034f,.192f),Bronze);
                for(int k=0;k<24;k++)
                {
                    var turn=Quaternion.Euler(0,k*15,0);
                    var center=new Vector3(0,.005f,-2.71f);
                    Block(center+turn*new Vector3(0,0,1.566f),new(.404f,.012f,.04f),Bronze,turn);
                    Block(center+turn*new Vector3(0,0,1.484f),new(.384f,.009f,.079f),Slate,turn);
                    if(k%3!=0) continue;
                    Block(center+turn*new Vector3(0,0,1.305f),new(.124f,.014f,.124f),Brass,turn*Quaternion.Euler(0,45,0));
                }
            }
        }
    }
}
