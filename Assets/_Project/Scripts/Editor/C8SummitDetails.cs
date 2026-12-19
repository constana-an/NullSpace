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
                if (option==court.model.crops[1].source) Install(t,rim,new(0,.013f,.382f),.0118f);
            }
            var lining=Install(yard.Find("Octagon"),Craft("Octagonal fillet",j=>j.OctagonalFillet()),new(0,0,-.12f));
            DressWritingDesk(yard.Find("Desk"),lining.GetComponent<MeshRenderer>());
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
                // A new finish code for the plan only. The broad joints stay
                // aligned with their stones when H rotates the whole model.
                Color32 Paver(int index,bool edge=false)
                {
                    int v=(edge?104:142)+RoundToInt(11*Sin(index*2.87f)+7*Cos(index*.74f));
                    return new((byte)(v-7),(byte)v,(byte)(v+2),(byte)(single?196:194));
                }
                var fillet=new Color32(168,111,54,85);
                var lacquer=single?Teal:Red;
                void Post(float x,float z)
                {
                    void Layer(float y,float height,float width,Color32 c) =>
                        Block(new(x,y,z),new(width,height,width),c);
                    // Cool lacquer around the water and red lacquer approaching the tower.
                    var post=!single && x>4 ? Teal : lacquer;
                    Layer(1.285f,2.40f,.142f,post);
                    if(!single && z>28)
                    {
                        Layer(.417f,.185f,.152f,Walnut);
                        Layer(.523f,.026f,.16f,Brass);
                        Layer(1.953f,.037f,.168f,Bronze);
                    }
                    Layer(.052f,.138f,.222f,Slate);
                    Layer(.15f,.09f,.197f,Stone);
                    Layer(.217f,.046f,.216f,Slate);
                    Layer(.263f,.054f,.191f,Teal);
                    Layer(.299f,.019f,.184f,Brass);
                    Layer(2.063f,.042f,.163f,fillet);
                    Layer(2.116f,.072f,.198f,Teal);
                    Layer(2.187f,.076f,.274f,Walnut);
                    Layer(2.235f,.022f,.292f,Brass);
                    Layer(2.299f,.113f,.334f,Jade);
                    Layer(2.38f,.051f,.39f,Walnut);
                }
                // A continuous crosshead sits under BOTH stones, including at a
                // return. Its top (-12 mm) beds into the foot (-17 mm), with
                // 43 mm of bearing past each face. The lower key laps the girder.
                const float postOffset=.919f;
                void Crosshead(Vector3 center,bool across)
                {
                    void Seat(float u,float y,float w,float h,float d,Color32 c) =>
                        Block(center+(across?Vector3.back:Vector3.right)*u+Vector3.up*y,
                              across?new(d,h,w):new(w,h,d),c);
                    Seat(0,-.142f,2.148f,.26f,.308f,Walnut);
                    Seat(0,-.291f,2.004f,.05f,.265f,Teal);
                    foreach(int sign in Signs)
                    {
                        Seat(sign*.921f,-.058f,.315f,.018f,.322f,Bronze);
                        Seat(sign*.921f,-.034f,.284f,.034f,.287f,Ebony);
                        Seat(sign*1.06f,-.164f,.056f,.158f,.246f,Red);
                        Seat(sign*1.087f,-.164f,.018f,.092f,.151f,fillet);
                    }
                }
                void Run(float x,float z,float length,bool across,params float[] stations)
                {
                    Vector3 P(float u,float y,float v)=>across ? new(x+v,y,z-u) : new(x+u,y,z+v);
                    void Board(float u,float y,float v,float w,float h,float d,Color32 c) =>
                        Block(P(u,y,v),across?new(d,h,w):new(w,h,d),c);
                    // A recessed bed keeps the timber below from shining
                    // through mortar joints where the crossheads meet.
                    Board(0,-.009f,length*.5f,1.58f,.011f,length,Ink);
                    int count=RoundToInt(length/.81f);
                    float pitch=length/count;
                    foreach(int s in Signs)
                    {
                        // Unequal end courses on the two sides of a running bond.
                        for(int i=s<0?-1:0;i<count;i++)
                        {
                            float u=(i+(s<0?.5f:0))*pitch;
                            float a=Max(0,u),b=Min(length,u+pitch);
                            Board(s*.324f,-.026f,(a+b)*.5f,.639f,.068f,b-a-.01f,
                                Paver(i+13*s+RoundToInt(z*11)));
                        }
                        int blocks=RoundToInt(length/.61f);
                        for(int i=0;i<blocks;i++)
                            Board(s*.732f,-.028f,(i+.5f)*length/blocks,.126f,.077f,length/blocks-.008f,
                                Paver(i+11*s,true));
                        Board(s*.659f,-.009f,length*.5f,.013f,.034f,length,fillet);
                        Board(s*.554f,2.38f,length*.5f,.124f,.14f,length,lacquer);
                        // Break the lining at each actual tie. The tie covers the
                        // cut ends. A domed pin seats just outside each shoulder.
                        float start=0;
                        for(int bay=0;bay<=stations.Length;bay++)
                        {
                            float end=bay<stations.Length?stations[bay]:length;
                            float a=start+(bay==0?.003f:.084f);
                            float b=end-(bay==stations.Length?.003f:.084f);
                            float mid=(a+b)*.5f;
                            float u=s*.554f;
                            var plate=new Color32(159,102,54,101);
                            int first=points.Count;
                            Board(u,2.302f,mid,.126f,.018f,b-a,plate);
                            // Store signed width and both end distances in metres.
                            // The regular block UVs stretch with the span.
                            for(int k=first;k<points.Count;k++)
                            {
                                var offset=points[k]-P(u,0,mid);
                                float v=mid+(across?offset.x:offset.z);
                                grain[k]=new(grain[k].x,across?-offset.z:offset.x,v-a,b-v);
                            }
                            foreach(float v in new[]{a+.094f,b-.094f})
                                Turn(P(u,2.293f,v),Vector3.down,Brass,1,
                                    new(-.002f,.016f),new(.005f,.015f),new(.011f,.008f));
                            start=end;
                        }
                        Board(s*.86f,2.476f,length*.5f,.124f,.094f,length,Teal);
                        Board(s*.707f,-.308f,length*.5f,.213f,.232f,length,Walnut);
                        Board(s*.825f,-.206f,length*.5f,.069f,.119f,length,Red);
                        Board(s*.821f,-.373f,length*.5f,.051f,.035f,length,Bronze);
                        Board(s*.826f,2.604f,length*.5f,.115f,.185f,length,Walnut);
                        Board(s*.872f,2.679f,length*.5f,.114f,.067f,length,Slate);
                    }
                    // Independent rafter rhythm. Leave the span between posts
                    // open to the lake, including at the returns.
                    int rafters=RoundToInt(length/.306f);
                    for(int i=0;i<rafters;i++)
                    {
                        float v=(i+.5f)*length/rafters;
                        Board(0,2.493f,v,1.876f,.093f,.074f,Cedar);
                        Board(0,2.565f,v,1.694f,.054f,length/rafters-.006f,i%3==0?Walnut:Ebony);
                    }
                    foreach(float v in stations)
                    {
                        Crosshead(P(0,0,v),across);
                        Board(0,2.318f,v,2.162f,.153f,.175f,Walnut);
                        Board(0,2.241f,v,2.118f,.034f,.193f,Teal);
                        Board(0,2.285f,v,2.172f,.016f,.185f,fillet);
                        foreach(int s in Signs)
                        {
                            var foot=P(s*postOffset,0,v);
                            Post(foot.x,foot.z);
                            Beam(P(s*.86f,2.063f,v),P(s*.54f,2.28f,v),.085f,.091f,Red);
                            Board(s*.804f,2.205f,v,.392f,.068f,.28f,Teal);
                            foreach(int d in Signs)
                                Beam(P(s*.913f,2.077f,v),P(s*.865f,2.461f,v+d*.436f),.074f,.084f,Walnut);
                        }
                    }
                    // The short, open end must stay legible as a different loan.
                    // Dress only the complete route, in the same coordinates as
                    // the model, its two orientations and the enlarged gallery.
                    if(single) return;
                    bool lake=length>12, tower=z>29;
                    bool previous=plainBay;
                    plainBay=true;
                    // Under the eaves: one lamp hanging beyond the walking width.
                    void Lantern(int side,float v)
                    {
                        var p=P(side*.958f,1.781f,v);
                        Block(P(side*.913f,2.327f,v),new(.202f,.085f,.197f),Teal);
                        Rod(p+Vector3.up*.24f,p+Vector3.up*.565f,.013f,Bronze);
                        Turn(p,Vector3.up,Paper,1,new(-.177f,.082f),new(-.128f,.122f),
                            new(.127f,.122f),new(.172f,.083f));
                        foreach(int d in Signs)
                        {
                            Band(p+Vector3.up*(.177f*d),Vector3.up,.104f,.048f,Walnut);
                            Band(p+Vector3.up*(.153f*d),Vector3.up,.11f,.013f,Gold);
                            Band(p+Vector3.up*(.215f*d),Vector3.up,.067f,.036f,Bronze);
                        }
                        for(int j=0;j<8;j++)
                        {
                            float angle=j*PI/4;
                            var off=new Vector3(Cos(angle),0,Sin(angle))*.121f;
                            Rod(p+off-Vector3.up*.137f,p+off+Vector3.up*.137f,.006f,Ebony);
                        }
                        Turn(p-Vector3.up*.23f,Vector3.down,Red,1,
                            new(0,.009f),new(.036f,.024f),new(.061f,.013f),new(.178f,.028f));
                    }
                    if(!across)
                    {
                        for(int j=0;j<stations.Length-1;j++)
                        {
                            float left=stations[j]+.059f,right=stations[j+1]-.059f;
                            float width=right-left,mid=(left+right)*.5f;
                            int side=lake?1:tower?-1:1;
                            // Use an open sill on the pond side. On the opposite
                            // side frame selected views with curved timber spandrels.
                            if(lake || j==0)
                            {
                                Board(side*.919f,.52f,mid,.097f,.076f,width,Walnut);
                                Board(side*.919f,.47f,mid,.079f,.019f,width,Bronze);
                                Board(side*.919f,.151f,mid,.077f,.065f,width,Teal);
                                for(int k=1;k<6;k++)
                                {
                                    float v=left+width*k/6;
                                    Board(side*.919f,.319f,v,.059f,.313f,.053f,Red);
                                    Board(side*.919f,.411f,v,.071f,.042f,.088f,Brass);
                                }
                            }
                            if(lake && j==1) continue;
                            if((j==0 && !lake) || (lake && j==2))
                                Lantern(-side,mid);
                            if(!lake || j==0 || j==3)
                            {
                                Board(side*.92f,2.184f,mid,.097f,.079f,width,Teal);
                                Board(side*.92f,2.132f,mid,.086f,.025f,width,Bronze);
                                foreach(int d in Signs)
                                {
                                    var a=P(side*.92f,1.483f,mid+d*.5f*width);
                                    for(int k=1;k<=8;k++)
                                    {
                                        float angle=k*PI/16;
                                        var b=P(side*.92f,1.483f+.647f*Sin(angle),mid+d*.5f*width*Cos(angle));
                                        Beam(a,b,.047f,.052f,Walnut);
                                        if(k<6)
                                            Beam(b,P(side*.92f,2.144f,mid+d*width*.473f),.017f,.019f,k==4?Gold:Red);
                                        a=b;
                                    }
                                }
                            }
                        }
                    }
                    // Recessed panels change the density of the ceiling at a turn.
                    if(across || tower)
                    {
                        float centre=stations[0];
                        foreach(int d in Signs)
                        {
                            float mid=centre+d*.759f;
                            Board(0,2.417f,mid,.984f,.055f,1.159f,Teal);
                            foreach(int e in Signs)
                            {
                                Board(e*.454f,2.38f,mid,.019f,.028f,1.08f,Gold);
                                Board(0,2.38f,mid+e*.539f,.924f,.028f,.019f,Gold);
                                foreach(int f in Signs)
                                    Beam(P(e*.423f,2.372f,mid),P(0,2.372f,mid+f*.485f),.038f,.042f,Red);
                            }
                            Rosette(P(0,2.381f,mid),Vector3.down,.171f,8);
                        }
                    }
                    plainBay=previous;
                }

                // The 1.6 m square at a bend belongs to neither adjacent run.
                // Both borders stop at its kerb. Two ties cradle the turned ceiling.
                void Elbow(float x,float z,int outsideX,int outsideZ)
                {
                    void B(float u,float y,float v,float w,float h,float d,Color32 c)=>
                        Block(new(x+u,y,z+v),new(w,h,d),c);
                    B(0,-.009f,0,1.59f,.011f,1.59f,Ink);
                    B(0,-.026f,0,.89f,.068f,.89f,Paver(19));
                    foreach(int s in Signs)
                    {
                        B(.555f*s,-.026f,0,.201f,.068f,.89f,Paver(6+s));
                        B(0,-.026f,.555f*s,.89f,.068f,.201f,Paver(8+s));
                        foreach(int d in Signs)
                            B(.555f*s,-.026f,.555f*d,.201f,.068f,.201f,Paver(9+s*d));
                        B(.73f*s,-.026f,0,.132f,.068f,1.593f,Paver(2+s,s==outsideX));
                        B(0,-.026f,.73f*s,1.32f,.068f,.132f,Paver(4+s,s==outsideZ));
                        B(.456f*s,.006f,0,.012f,.01f,.92f,fillet);
                        B(0,.006f,.456f*s,.89f,.01f,.012f,fillet);
                        B(s*.714f,-.286f,0,.20f,.232f,1.864f,Walnut);
                        Crosshead(new(x,0,z+s*postOffset),false);
                        B(0,2.351f,s*.89f,2.146f,.185f,.167f,Walnut);
                        B(0,2.247f,s*.89f,2.152f,.026f,.174f,fillet);
                        B(s*.89f,2.41f,0,.164f,.137f,2.09f,Red);
                        // The shorter return uses the same folded copper edge.
                        int first=points.Count;
                        B(s*.89f,2.335f,0,.182f,.022f,2.10f,new Color32(159,102,54,101));
                        for(int k=first;k<points.Count;k++)
                        {
                            var offset=points[k]-new Vector3(x+s*.89f,0,z);
                            grain[k]=new(grain[k].x,offset.x*(.126f/.182f),1.05f+offset.z,1.05f-offset.z);
                        }
                        foreach(int d in Signs)
                            Turn(new(x+s*.89f,2.324f,z+d*.956f),Vector3.down,Brass,1,
                                new(-.002f,.016f),new(.005f,.015f),new(.011f,.008f));
                        B(s*.595f,2.416f,0,.113f,.145f,1.66f,Teal);
                        B(0,2.416f,s*.595f,1.08f,.145f,.113f,Teal);
                        foreach(int d in Signs)
                        {
                            // The brass returns echo the coffer above, clear of the joints.
                            B(.353f*s,.008f,.384f*d,.084f,.003f,.012f,Bronze);
                            B(.384f*s,.008f,.353f*d,.012f,.003f,.072f,Bronze);
                            B(.337f*s,.008f,.337f*d,.028f,.003f,.028f,fillet);
                            Post(x+s*postOffset,z+d*postOffset);
                            Beam(new(x+s*.859f,2.073f,z+d*.905f),new(x+s*.54f,2.322f,z+d*.905f),.087f,.093f,Red);
                            Beam(new(x+s*.905f,2.073f,z+d*.859f),new(x+s*.905f,2.368f,z+d*.51f),.09f,.089f,Walnut);
                        }
                    }
                    B(0,-.015f,outsideZ*.923f,1.544f,.039f,.222f,Paver(78,true));
                    B(0,-.196f,outsideZ*.753f,1.56f,.137f,.064f,Red);
                    B(outsideX*.817f,-.207f,0,.076f,.133f,1.60f,Red);
                    B(0,2.586f,outsideZ*.833f,1.832f,.204f,.124f,Walnut);
                    B(outsideX*.833f,2.586f,0,.124f,.204f,1.832f,Walnut);
                    for(int i=-3;i<=3;i++)
                        B(0,2.542f,i*.227f,1.627f,.105f,.222f,i%2==0?Cedar:Walnut);
                    // A small lozenge in the soffit marks a change of direction.
                    foreach(int s in Signs)
                    foreach(int d in Signs)
                    {
                        Beam(new(x+s*.498f,2.447f,z),new(x,2.447f,z+d*.498f),.068f,.063f,Teal);
                        Beam(new(x+s*.427f,2.451f,z),new(x,2.451f,z+d*.427f),.045f,.034f,Brass);
                    }
                    B(0,2.473f,0,.15f,.059f,.15f,Teal);
                    Band(new(x,2.438f,z),Vector3.down,.056f,.028f,Brass);
                }

                if(single)
                {
                    Run(0,0,19.2f,false,1.6f,4.8f,8,11.2f,14.4f,17.6f);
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
                Run(0,0,9.2f,false,1.8f,4.48f,7.13f);
                Run(.8f,10,4.4f,true,2.2f);
                Run(6,10.8f,17.6f,false,2.35f,5.31f,8.2f,11.29f,14.73f);
                Run(.8f,29.2f,4.4f,true,2.2f);
                Run(0,30,9.2f,false,1.83f,4.03f,6.2f);
                foreach(int side in Signs)
                {
                    Elbow(0,19.6f+9.6f*side,-1,side);
                    Elbow(6,19.6f+9.6f*side,1,-side);
                }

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
                for(int i=0;i<LotusRoots.Length;i++)
                {
                    var root=LotusRoots[i];
                    var center=root+new Vector3(.044f*Cos(i*3),i==1?.192f:.266f,.049f*Sin(i*5));
                    Rod(root-Vector3.up*.042f,center,.014f,Moss,.78f);
                    for(int layer=0;layer<3;layer++)
                    {
                        int count=10-layer*2;
                        for(int k=0;k<count;k++)
                        {
                            float a=k*2*PI/count+layer*.49f+i;
                            float lift=.26f+.41f*layer+.10f*Sin(7*a+i)+(i==1?.29f:0);
                            var axis=new Vector3(Cos(a),lift,Sin(a)).normalized;
                            var tone=layer==0 ? new Color32(212,92,111,215) :
                                layer==1 ? new Color32(244,153,163,215) : new Color32(255,215,182,215);
                            float length=(.222f-.036f*layer+.011f*Cos(a*3))*(i==1?.81f:1);
                            Turn(center,axis,tone,.32f,new(0,.013f),new(length*.54f,.063f),
                                new(length*.81f,.039f),new(length,.002f));
                        }
                    }
                    Band(center+Vector3.up*.092f,Vector3.up,.042f,.043f,Gold);
                    for(int j=0;j<8;j++)
                    {
                        float a=j*PI/4;
                        Rod(center+Vector3.up*.054f,center+new Vector3(.056f*Cos(a),.116f,.056f*Sin(a)),
                            .008f,Gold,.66f);
                    }
                    // A smaller closed bud rises above the leaf on the shaded side.
                    if(i==1) continue;
                    var basePoint=root+new Vector3(-.27f,0,.208f);
                    var tip=basePoint+new Vector3(-.084f,.282f,.047f);
                    Rod(basePoint,tip,.011f,Moss);
                    Turn(tip,(tip-basePoint).normalized,new(222,113,138,215),1,
                        new(0,.018f),new(.054f,.054f),new(.109f,.035f),new(.156f,.003f));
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

            // A closed round section reflects the sky over the upper shoulder
            // and the darker threshold on the underside. No open end caps.
            void DoorPull(Vector3 origin)
            {
                const int around=56,section=12;
                int start=points.Count;
                for(int j=0;j<around;j++)
                {
                    float a=2*PI*j/around;
                    var radial=new Vector3(Cos(a),Sin(a),0);
                    float grip=.021f+.005f*Pow(Max(0,-radial.y),4);
                    for(int k=0;k<section;k++)
                    {
                        float b=2*PI*k/section;
                        var surface=radial*Cos(b)+Vector3.forward*Sin(b);
                        points.Add(origin+radial*.122f+surface*grip);
                        grain.Add(new(.122f*radial.x,.122f*radial.y,.0f,.0f));
                        finishes.Add(new(218,159,76,94));
                        int v=start+j*section,w=start+(j+1)%around*section,t=(k+1)%section;
                        triangles.Add(v+k); triangles.Add(w+k); triangles.Add(w+t);
                        triangles.Add(v+k); triangles.Add(w+t); triangles.Add(v+t);
                    }
                }
            }

            public void Plinth()
            {
                // All vertical carving is set against the existing tower stonework.
                // Only flush inlay crosses the free terrace in front of the doorway.
                // The front of the octagonal bed is only 3.1 m wide.
                // Turn the two wings back along the stone instead of leaving
                // a freestanding strip beyond the corners.
                for(int k=-2;k<=2;k++)
                {
                    float x=k*.62f;
                    Block(new(x,.104f,.014f),new(.611f,.204f,.135f),Slate);
                    Block(new(x,.209f,.006f),new(.617f,.04f,.174f),Ash);
                    Block(new(x,.119f,-.052f),new(.511f,.078f,.028f),Stone);
                    foreach(int s in Signs)
                        Block(new(x+s*.254f,.111f,-.077f),new(.061f,.061f,.03f),Bronze,Quaternion.Euler(0,0,45));
                }
                // A deep sill bridges between the post shoes and meets
                // the 363 mm stone platform. Leave the outer apron flush.
                Block(new(0,.395f,.374f),new(2.055f,.066f,.35f),Ebony);
                Block(new(0,.452f,.362f),new(2.046f,.068f,.332f),Walnut);
                Block(new(0,.481f,.224f),new(2.091f,.036f,.061f),Bronze);
                Block(new(0,1.411f,.527f),new(.038f,1.821f,.083f),Walnut);
                for(int j=-2;j<=2;j++)
                    Block(new(.582f*j,.294f,.015f),new(.575f,.132f,.157f),Bed);
                foreach(int s in Signs)
                {
                    var turn=Quaternion.Euler(0,-45*s,0);
                    for(int j=0;j<5;j++)
                    {
                        var axis=new Vector3(s*1.56f,0,.011f)+turn*new Vector3(s*(.309f+.618f*j),0,0);
                        Block(axis+Vector3.up*.149f,new(.607f,.289f,.137f),Bed,turn);
                        Block(axis+Vector3.up*.313f,new(.613f,.058f,.162f),Dry,turn);
                    }
                    float x=s*.352f;
                    Block(new(x,.645f,.534f),new(.687f,.334f,.061f),Ebony);
                    Block(new(x,.643f,.503f),new(.603f,.216f,.034f),Red);
                    foreach(int side in Signs)
                    {
                        Block(new(x,.646f+side*.124f,.481f),new(.634f,.024f,.034f),Cedar);
                        Block(new(x+side*.305f,.646f,.482f),new(.025f,.231f,.037f),Cedar);
                        Band(new(x+side*.235f,.646f,.471f),Vector3.back,.021f,.032f,Brass);
                    }
                    Block(new(x,.644f,.467f),new(.139f,.139f,.031f),Teal,Quaternion.Euler(0,0,45));
                    Rosette(new(x,.645f,.442f),Vector3.back,.083f,8);
                    Block(new(s*.819f,.564f,.466f),new(.22f,.214f,.141f),Teal);
                    Block(new(s*.819f,.682f,.463f),new(.235f,.031f,.157f),Bronze);
                    // Carry the eave back onto the post under the deep overhang.
                    Block(new(s*1.12f,2.802f,.166f),new(.443f,.158f,.799f),Red);
                    Block(new(s*1.12f,2.705f,.19f),new(.391f,.046f,.646f),Bronze);
                    Beam(new(s*1.09f,2.313f,.377f),new(s*1.09f,2.77f,-.132f),.151f,.124f,Teal);
                    Block(new(s*1.11f,2.87f,-.191f),new(.306f,.103f,.21f),Walnut);
                }
                // Bronze pulls inside the two door stiles, framed by a timber transom.
                foreach(int s in Signs)
                {
                    Block(new(s*1.076f,1.615f,.408f),new(.135f,2.83f,.173f),Red);
                    Block(new(s*1.076f,.57f,.401f),new(.156f,.14f,.202f),Bronze);
                    Block(new(s*1.076f,2.771f,.398f),new(.174f,.089f,.237f),Brass);
                    Block(new(s*.32f,1.552f,.534f),new(.204f,.224f,.111f),Teal,Quaternion.Euler(0,0,45));
                    Band(new(s*.32f,1.546f,.459f),Vector3.back,.065f,.131f,Gold);
                    // A recessed lacquer shield against the translucent silk.
                    Vector3 seat=new(s*.32f,1.437f,.494f);
                    Band(seat,Vector3.back,.181f,.023f,Ebony);
                    Band(seat+Vector3.back*.019f,Vector3.back,.171f,.012f,Bronze);
                    Band(seat+Vector3.back*.028f,Vector3.back,.158f,.014f,Teal);
                    for(int i=0;i<8;i++)
                    {
                        float a=PI*(i+.5f)*.25f;
                        Band(seat+new Vector3(.161f*Cos(a),.161f*Sin(a),-.037f),
                            Vector3.back,.009f,.012f,Gold);
                    }
                    DoorPull(new(s*.32f,1.437f,.384f));
                }
                // The front soffit rests on the existing two cantilevers.
                Block(new(0,2.936f,-.165f),new(3.12f,.089f,.158f),Teal);
                Block(new(0,2.903f,-.244f),new(3.14f,.026f,.028f),Bronze);
                for(int j=-7;j<=7;j++)
                {
                    float u=j*.201f;
                    Block(new(u,3.012f,.017f),new(.097f,.115f,.992f),Cedar);
                    Block(new(u,3.012f,-.482f),new(.104f,.118f,.038f),Red);
                    Band(new(u,3.014f,-.511f),Vector3.back,.024f,.022f,Brass);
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
