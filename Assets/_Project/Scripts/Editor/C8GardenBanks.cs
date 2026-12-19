using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void Bank(string tone,float x,float z,float length,float width,float top,float bottom=-12) =>
            Member(scenery,tone,new(x,(top+bottom)/2,z),new(length,top-bottom,width),backdrop:true);

        void BankPlant(string piece, Vector3 at, float size, float yaw=0)
        {
            if (piece=="Plum") { BlossomTree(at,size,yaw); return; }
            if (piece=="Willow") { Willow(scenery,at,size,yaw,Mathf.RoundToInt(at.x*11+at.z*5),true); return; }
            art.Place(scenery,piece,at,scale:Vector3.one*size,yaw:yaw,split:true,vista:true);
        }

        // The imported plum (ball canopy) is matched in height by the procedural tree at 1.15x.
        void BlossomTree(Vector3 at, float size, float yaw) =>
            FloweringPlum(at,size*1.15f,Mathf.RoundToInt(at.x*7+at.z*13),2.25f,yaw);

        void Wall(float x,float z,float run,float top,float foot,bool alongZ=false,bool solid=false)
        {
            var wall=Group("Courtyard wall",scenery);
            wall.SetLocalPositionAndRotation(new(x,foot,z),Quaternion.Euler(0,alongZ?90:0,0));
            float height=top-foot;
            Member(wall,"Limewash",new(0,height*.5f,0),new(run,height,.31f),backdrop:true);
            Member(wall,"masonry",new(0,.18f,0),new(run+.02f,.42f,.42f),backdrop:true);
            Member(wall,"stone",new(0,.41f,0),new(run+.05f,.08f,.46f),backdrop:true);
            Member(wall,"timber",new(0,height-.07f,0),new(run+.03f,.17f,.38f),backdrop:true);
            if (solid) Box(yard,"Court wall",new(x,foot+height*.5f,z),
                alongZ ? new(.31f,height,run) : new(run,height,.31f),null);
            int bays=CeilToInt(run/5);
            for (int i=0;i<bays;i++)
                art.Place(wall,"Roof",new(-run/2+(i+.5f)*run/bays,height,0),
                    scale:new((run/bays+.15f)/5,.27f,.79f/2.8f),
                    select:n=>!n.EndsWith("_paint_4"),split:true,vista:true);
        }

        void CourtEdges()
        {
            // West entrance and the watercourse seen through A. The early ascent
            // runs from z=5 to 17 at x=-5.6; keep both ends of that ramp open.
            Wall(-15,0,15,3.06f,-.36f,true,true);
            foreach(int sign in new[]{-1,1})
            {
                Wall(-11.6f,sign*6.85f,6.93f,2.93f,-.38f,solid:true);
                // The paving is now continuous. Only the raised planting bed
                // and the visible wings beside the gate interrupt it.
                Box(yard,"Planting bed",new(-12.15f,.205f,sign*4.97f),new(3.66f,.41f,3.16f),null);
                Member(yard,"masonry",new(-12.15f,.19f,sign*4.97f),new(3.6f,.38f,3.1f));
                Member(yard,"stone",new(-12.15f,.38f,sign*4.97f),new(3.66f,.06f,3.16f));
                BankPlant("Bamboo",new(-13.61f,.34f,sign*3.75f),1.25f,sign*83);
                BankPlant("Grass",new(-11,.38f,sign*3.62f),.68f,sign*71);
                Rock(-12.17f,sign*4.97f,1.34f,1.24f,1.46f);
            }
            Bank("masonry",-8.78f,0,11.33f,6.2f,-.44f);
            Wall(-7.91f,-12.14f,11.2f,3.73f,-.72f,true);
            Wall(4.49f,-19.31f,26,4,-.92f);
            Wall(18.44f,-15.7f,7.88f,3.91f,-.94f,true);
            Wall(7.6f,5.39f,23.51f,2.78f,-.53f,solid:true);
            Wall(23.64f,5.48f,8.55f,6.18f,3.1f,solid:true);
            Bank("masonry",7.5f,-19,31,3,-.71f);
            Bank("masonry",4,6.26f,31,2.36f,-.5f);
            Bank("masonry",24,4.9f,8,2.4f,3.48f);
            Bank("masonry",18.4f,-7.43f,8.58f,9.26f,-.87f);
            Bank("pool",18.95f,-7.32f,7.9f,8.96f,-.55f,-.71f); // ends under the east wall (x 22.7), P8_R2_Canyon.md
            Wall(22.7f,-9,6.5f,5.2f,-.73f,true);
            for (int i=0;i<11;i++)
            {
                float x=-3+i*2.1f;
                Rock(x,7.9f,2.22f,2.35f,1.01f+Sin(i));
                if (i%3==0) BankPlant("Bamboo",new(x,.95f+Sin(i),7.9f),1.2f,i*56);
                if (i%4==1) BankPlant("Plum",new(x,.89f+Sin(i),8.1f),1.19f,i*73);
                if (i%2==0) BankPlant("Bamboo",new(x,-.2f,-19.91f),1.42f,39*i);
            }
            for (int i=0;i<7;i++)
            {
                float z=-11.6f+i*1.68f;
                Rock(-6.51f,z,2.09f,2.26f,z> -4 ? -.32f : .27f+.59f*Cos(i*6));
                Rock(18.78f,z,1.36f,1.56f,Min(.24f+.58f*Cos(3*i),z> -4 ? -.31f : 2));
            }
            BankPlant("Willow",new(-5.86f,.32f,-8.62f),1.06f,44);
            BankPlant("Plum",new(18.73f,.27f,-8.4f),1.2f);
            for (int i=0;i<5;i++)
                BankPlant("Bamboo",new(19+i*1.59f,2.7f,-5.6f),1.21f+Sin(i)*.22f,54*i);

            // A roofline over layered gardens below the return balcony.
            for (int i=0;i<4;i++)
            {
                float x=-.47f+i*5.56f;
                Bank("Limewash",x,13,5.57f,4.65f,3.98f,-1.4f);
                Eaves(scenery,new(x,3.98f,13),5.86f,5.89f,1.58f);
                Bank("timber",x,18.29f,.41f,2.23f,7.71f,4.1f);
                Bank("stone",x,18.29f,.63f,2.29f,5.07f);
            }
            for (int i=0;i<4;i++)
                Bank("masonry",-5.61f,6.79f+3*i,2.14f,.51f,1.01f+i*2);
            Bank("timber",-5.5f,18.29f,.61f,2.23f,7.71f,3.1f);
            Rock(-11,12,4.6f,7,4.82f);
            Pine(-11,4.77f,12,1.77f,133);
            Rock(-16,21,7,9,9.2f);
            Rock(-24,-7,8,15,6.1f);
            Rock(23,-7,3.3f,3.65f,2.97f);
            Rock(20,-5,3.7f,1.74f,2.93f);
            Rock(25,-5,2.57f,1.72f,3.12f);
            Rock(11.84f,4.68f,1.3f,.92f,-.32f);
            for(int i=0;i<19;i++)
            {
                float x=.54f+i*.658f;
                float lip=-.51f+.23f*Sin(i*5);
                Rock(x,4.83f,.58f,.49f,lip,-1.21f);
                if (lip>-.53f) Understory(new(x,lip-.075f,4.75f),.67f+.24f*Cos(i),i);
                if(i%3==1) BankPlant("Grass",new(x,-.38f,4.54f),.51f,i*37);
            }
            Lotus(3,4,-.5f,11);
            Lotus(9,4,-.5f,15);
            Lotus(5,-10,-.535f,19);
            Lotus(10,-8,-.535f,13);
            FlushLandscape("Rain court");
        }

        void Ravine()
        {
            // Stone source at (33,-12.25) must read through C and D from opposite sides.
            Rock(32,-12.9f,4.76f,3.12f,4.1f);
            Rock(33,-22,8.72f,5.64f,3.21f);
            Rock(26,-16,3.51f,4.24f,5.34f);
            Rock(39,-17,3.41f,4.18f,6.48f);
            Pine(39,6.39f,-17,1.36f,4);
            for (int i=0;i<10;i++)
            {
                float x=30+i*3.36f;
                if(i==7 || i==8) continue; // Open the stream bed above the lower shelf.
                float h=2.21f+1.24f*Cos(i*4);
                Rock(x,12.11f,4,4.6f,h);
                if(i<6) Rock(x,16,4.23f,4.1f,7+4*Sin(i*5));
                if(i%2==0) Pine(x,h-.08f,12.11f,1.08f,19*i);
            }
            for (int i=0;i<8;i++)
            {
                float x=42+i*2.52f;
                float h=4.86f+3.4f*Sin(i*1.12f);
                Rock(x,-12.8f,3.39f,4.61f,h);
                // Step down towards the water, leaving an uneven skyline behind C/D.
                Rock(x,-18,4.3f,6,7.2f+2.28f*Cos(i));
                if(i==1 || i==7) Pine(x,h-.06f,-12.8f,1.05f,51*i);
            }
            // Narrow fluted pinnacles above the broader base. The notch is
            // visible both from the lake and over the shoulder of the high walk.
            RidgePeak(Patch(cliffs,42,-22),42,-22,5,5.71f,13.7f,51);
            RidgePeak(Patch(cliffs,45,-21),45,-21,3.19f,3.71f,16.2f,17);
            RidgePeak(Patch(cliffs,51,-23),51,-23,6.89f,5.41f,10.8f,11);
            RidgePeak(Patch(cliffs,58,-21),58,-21,4.5f,5.3f,14.83f,52);
            Rock(57,-18,2.6f,2.34f,11.3f,-9,1.81f);
            Pine(58.81f,11.21f,-18,.86f,-29);
            Rock(29,3.65f,2.48f,2.37f,3.19f);
            Rock(28,-3.94f,1.89f,2.04f,3.45f);
            foreach(float x in new[]{40f,61f})
            {
                Rock(x,0,2.64f,4.19f,2.79f);
                foreach(int s in new[]{-1,1})
                {
                    Rock(x,s*3.46f,1.96f,1.62f,3.06f);
                    Rock(x+1.1f,s*4.17f,.99f,1.61f,3.89f);
                }
            }
            // Both streams emerge from a cleft above the gallery and meet the pool.
            Waterfalls();
            Rock(55,15.49f,5.2f,4.72f,14.27f);
            Rock(52.61f,13.68f,1.93f,2.97f,15.39f);
            Rock(58.23f,14.21f,2.46f,3.23f,12.94f);
            Pine(52.7f,15.27f,13.67f,1.31f,80);
            Rock(62,6.59f,3.14f,3.68f,3.34f);
            Rock(63,-5.72f,3.13f,3.67f,3.41f);
            Rock(59.9f,-7.51f,3,4.17f,7.57f);
            Pine(59.9f,7.45f,-7.51f,1.3f,-66);
            for(int i=0;i<21;i++)
            {
                float x=29.66f+1.47f*i;
                float h=-.75f+.56f*Sin(i*41);
                if(x<52 || x>57.6f) Rock(x,8.63f,.98f,1.41f,h,-4);
                Rock(x,-9.27f,.95f,1.77f,h,-5);
                if(i%3==0 && i<15)
                    BankPlant("Grass",new(x,h-.11f,8.32f),.86f,67*i);
            }
            for (int i=0;i<6;i++)
            {
                float x=43+i*3;
                float h=4+1.68f*Cos(i*5);
                Rock(x,-9.57f,1.33f,2.31f,h);
                if (i==0 || i==4) Pine(x,h,-9.32f,.72f,116*i);
            }
            Ledge(43.32f,3.72f,-9.61f,1.86f,1.21f,2);
            Ledge(46.74f,6.84f,-12.76f,2.12f,1.91f,3);
            Ledge(50.17f,2.91f,-10.29f,2.97f,1.61f,5);
            Ledge(54.96f,4.1f,-10.26f,3.7f,1.55f,8);
            Ledge(57.33f,5.91f,-12.58f,2.14f,1.47f,4);
            Ledge(60.12f,6.37f,-7.94f,2.4f,1.61f,12);
            BankPlant("Plum",new(47.04f,7.41f,-12.9f),.95f,32);
            BankPlant("Plum",new(57.12f,6.19f,-12.7f),.81f,58);
            FlushLandscape("Ravine");
        }

        // Stone arch ring and spandrels. The lower intrados is visible from the lake.
        void Viaduct(float x,float z)
        {
            const int segments=22;
            Color stone=new(.64f,.61f,.53f);
            for(int i=0;i<segments;i++)
            {
                int start=foliage.Count;
                for(int j=0;j<=1;j++)
                {
                    float a=PI*(i+j)/(float)segments;
                    float dx=3.26f*Cos(a);
                    float y=4.43f+2.34f*Sin(a);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Color tint=stone*(.85f+.11f*Sin(i*17));
                        foliage.Point(new(x+dx,y,z+side*.98f),tint*.76f);
                        foliage.Point(new(x+dx,y+.31f,z+side*1.08f),tint);
                        foliage.Point(new(x+dx,7.64f,z+side*1.04f),stone*.81f);
                    }
                }
                void Quad(int a,int b,int c,int d)
                {
                    foliage.Triangle(start+a,start+b,start+c);
                    foliage.Triangle(start+c,start+d,start+a);
                }
                Quad(0,6,7,1);
                Quad(1,7,8,2);
                Quad(3,4,10,9);
                Quad(4,5,11,10);
                Quad(0,3,9,6);
            }
        }

        // Leave a notch in each pad. Build pads and flowers into the local shore mesh.
        void Lotus(float x,float z,float y,int count)
        {
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f+x;
                float r=.37f*Sqrt(i);
                var center=new Vector3(x+r*Cos(a),y+.024f+.004f*(i%5),z+.58f*r*Sin(a));
                float radius=.195f+.093f*Cos(i*3+z);
                Color leaf=Color.Lerp(new(.24f,.47f,.31f),new(.59f,.71f,.29f),.5f+.48f*Sin(a));
                int start=foliage.Count;
                foliage.Point(center,leaf*.79f);
                for(int j=0;j<=13;j++)
                {
                    float b=a+j*.45f;
                    var rim=new Vector3(Cos(b),.075f+.034f*Cos(3*b),Sin(b));
                    foliage.Point(center+rim*radius,leaf);
                    if(j!=0) foliage.Triangle(start,start+j+1,start+j);
                }
                if(i%7!=1) continue;
                for(int j=0;j<12;j++)
                {
                    float b=j*2.4f;
                    var dir=new Vector3(Cos(b),0,Sin(b));
                    var side=new Vector3(-dir.z,0,dir.x)*.039f;
                    var mid=center+dir*.056f+Vector3.up*.094f;
                    var tip=center+dir*(.128f-.007f*j)+Vector3.up*(.13f+.009f*j);
                    int petal=foliage.Count;
                    for(int k=0;k<2;k++)
                    {
                        Color blush=new(.97f,.49f,.54f);
                        foliage.Point(k==0?center:tip,blush);
                        foliage.Point(mid+(k==0?side:-side),new Color(1,.89f,.77f));
                    }
                    for(int k=0;k<4;k++) foliage.Triangle(petal+k,petal+(k+1)%4,petal+(k+2)%4);
                }
            }
        }

        void LakeEdges()
        {
            // A closed basin around the negative-scale replica. Keep the interior
            // empty from the film at 3.35 m down to the reflected arch and lights.
            Bank("masonry",60.57f,1,1.65f,33,3.33f,-13);
            Bank("masonry",93.7f,1,1.88f,34,3.59f,-13);
            Bank("masonry",77,-15.26f,34,1.67f,3.54f,-13);
            Bank("masonry",77,18,34,2.54f,3.63f,-13);
            for (int i=0;i<13;i++)
            {
                float x=61+i*2.71f;
                float h=4.67f+1.25f*Cos(i*3);
                Rock(x,-15.36f,3.21f,3.25f,h);
                if(i%3==0) Pine(x,h,-15.36f,1.21f,89*i);
                if(i%3==1) BankPlant("Bamboo",new(x,h,-15.33f),1.36f,i*77);
            }
            for(int i=0;i<7;i++)
            {
                float x=82.6f+i*1.78f;
                Rock(x,15,2.46f,4.41f,4.68f+Cos(i*2));
                Rock(92,5.58f+i*1.52f,2.94f,2.58f,4.34f+.96f*Cos(i));
            }
            foreach(float x in new[]{62.3f,80.96f,88.2f})
                Rock(x,x<70?-5.49f:4.51f,1.68f,1.57f,3.51f);
            BankPlant("Willow",new(84.6f,4.14f,15.17f),1.08f,121);
            BankPlant("Plum",new(92,4.62f,12.83f),.93f,22);
            Rock(99,-13,7.9f,6.3f,6.8f);
            Rock(106,-15,6.31f,7.14f,7);
            Rock(111,-9,5.67f,9.3f,11.36f);
            Pine(111,11.29f,-9,1.51f,31);
            Rock(114,0,4.11f,6.7f,10.05f);
            Rock(110,6.27f,4.65f,5.23f,10.32f);
            // Broken shoulders beneath the landing. The crown stays clear
            // of both the ramp and the sightline to the pine at the turn.
            Rock(112.85f,8.36f,1.96f,2.72f,10.41f);
            Rock(108.48f,10.81f,2.49f,2.73f,9.64f);
            Rock(105.74f,12.42f,1.75f,1.89f,9.08f);
            Pine(105.74f,9.02f,12.42f,.94f,127);
            Rock(107,15.49f,9,6.22f,10.14f);
            Rock(97,14,6.38f,7.13f,7.47f);
            Pine(107,10.03f,15.49f,1.7f,194);
            Pine(97,7.29f,14,1.07f,116);
            // Split the two blank slabs behind the returning stair.
            Rock(105.83f,-3.94f,.95f,1.23f,9.41f,2,-.39f);
            Rock(103.21f,-3.32f,1.34f,1.57f,7.48f,1,-.23f);
            Rock(102.98f,3.61f,1.63f,1.69f,8.1f,1,.28f);
            Ledge(103.27f,7.72f,3.64f,1.36f,1.14f,21);
            Ledge(103.44f,7.06f,-3.42f,1.49f,.85f,9);
            Pine(103.15f,8.05f,3.65f,.67f,56);
            Pine(103.01f,7.44f,-3.33f,.56f,219);
            Rock(101,0,3.14f,4.02f,5.57f);
            // The two shoulders break at different courses below the borrowed steps.
            Rock(103.67f,1.82f,.86f,.87f,7.24f,3.36f,-.11f);
            Rock(103.75f,-1.65f,.76f,.94f,6.38f,3.54f,.14f);
            Ledge(103.57f,6.92f,1.92f,1.57f,.64f,13);
            Ledge(103.44f,6.17f,-1.93f,1.36f,.52f,8);
            Rock(106,-3.42f,2.75f,3.54f,8.74f);
            Rock(102,6.11f,4.14f,4.5f,7.47f);
            for(int i=0;i<10;i++)
            {
                float x=29.6f+i*7.2f;
                if (i==5) x=63.46f; // Clear the entire 3 m night path, not just its centerline.
                if (i!=5 && i!=6) Bank("stone",x,8,.75f,2.13f,7.68f);
                else Bank("timber",x,8,.48f,1.77f,7.68f,3.45f);
                Bank("timber",x,8,2.54f,2.34f,7.66f,7.19f);
            }
            for(int i=0;i<9;i++)
            {
                if (i==4 || i==5) continue; // The curving night path crosses under these bays.
                Viaduct(33.2f+i*7.2f,8);
            }
            Lotus(68.74f,8.8f,3.35f,17);
            Lotus(78.9f,5.17f,3.35f,22);
            Lotus(83.44f,6.17f,3.35f,15);
            Lotus(69.6f,-5.16f,3.35f,12);
            Lotus(74,-6.2f,3.35f,17);
            for(int i=0;i<18;i++)
            {
                float x=62.2f+1.42f*i;
                float h=3.34f+.41f*Cos(i*6);
                Rock(x,-8.17f,.98f,.77f,h,-2);
                if (h>3.32f) Understory(new(x,h-.04f,-8.06f),.81f,i*3.29f);
                if (i%3==0) BankPlant("Grass",new(x,h,-8.12f),.71f,47*i);
            }
            FlushLandscape("Mirror Lake");
        }
    }
}
