using NullSpace.Playtests;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void BuildGarden(C8Courtyard court)
        {
            var trial=court.trial;
            BoxCollider Deck(string id,float x,float y,float z,float length,float width) =>
                Box(yard,id,new(x,y-.18f,z),new(length,.36f,width),floor);
            void Slope(Vector3 start,float yaw,float run,float rise)
            {
                var section=Group("Incline",yard);
                section.SetPositionAndRotation(start,Quaternion.Euler(0,yaw,0));
                float angle=Mathf.Atan2(rise,run)*Mathf.Rad2Deg;
                var delta=new Vector3(run,rise,0);
                var down=Quaternion.Euler(0,0,angle)*Vector3.down;
                Box(section,"Ramp",delta*.5f+down*.12f,new(delta.magnitude,.24f,2.4f),wood,true,angle);
                for (int i=1;i<run;i++)
                    Box(section,"Seam",delta*(i/run)-down*.003f,new(.047f,.005f,2.4f),ink,false,angle);
            }

            // Keep the same checkpoint collider all the way to the courtyard walls.
            trial.outside=Campaign ? Deck("Outside",-11.5f,0,0,7,13.7f) : Deck("Outside",-10.5f,0,0,5,5);
            RainGate(court);
            if (!Campaign) Box(yard,"Back",new(12.65f,3,5.15f),new(33.7f,10,.3f),null);
            Box(yard,"Parapet",new(12.65f,-.45f,5.15f),new(33.7f,2.1f,.3f),stone,Campaign);
            Box(yard,"WestWing",new(-7.6f,1.4f,5),new(1.55f,3.8f,.26f),ink);
            Slope(new(-5.6f,0,5),-90,12,8);
            trial.high=Deck("High",7.3f,8,18.25f,25.8f,2.5f);
            Deck("Turn",-6.2f,8,18.25f,1.2f,2.5f);
            for (int i=0;i<11;i++)
            {
                float x=-5.6f+i*2.4f;
                Box(yard,"RainPost",new(x,9.42f,19.45f),new(.11f,2.9f,.11f),accent);
                Box(yard,"Slat",new(x,8.36f,17.08f),new(.11f,.75f,.11f),ink,false);
            }
            Box(yard,"GalleryRoof",new(6.7f,10.95f,18.25f),new(27,.23f,3),jade);
            Box(yard,"Balustrade",new(8.5f,8.73f,17.08f),new(23.4f,.08f,.1f),ink);
            // A continuous upper passage, above the night lane. Its two bends lead behind the desk.
            Deck("East",111,10.8f,4.15f,2.4f,5.3f);
            Deck("EastTurn",109.1f,10.8f,8,6.2f,2.4f);
            Slope(new(106,10.8f,8),180,6,-2.8f);
            trial.longWalk=Deck("Passage",63.6f,8,8,72.8f,2.4f);
            Deck("BackLane",28.4f,8,12.95f,2.4f,7.5f);
            trial.rear=Deck("Rear",28.1f,8,19.55f,3,5.7f);
            for (int i=0;i<20;i++)
            {
                float x=29.6f+i*3.6f;
                foreach (int sign in new[]{-1,1})
                    Box(yard,"Bay",new(x,9.56f,8+sign*1.18f),new(.14f,3.12f,.14f),i%4==0?accent:ink);
                if (i%3==0) Lamp(yard,new(x,10.53f,9.03f),0);
            }
            Box(yard,"Eave",new(63.6f,11.23f,8),new(72.8f,.24f,2.79f),ink);
            foreach (int sign in new[]{-1,1})
                Box(yard,"Rail",new(64.8f,8.65f,8+sign*1.19f),new(70.4f,.12f,.12f),wood);
            // Both ends meet solid walls. The deck of a sideways projection cannot slip behind the shutter.
            Box(yard,"Partition",new(26.68f,9.76f,13.55f),new(.16f,4.4f,9.5f),ink);
            Box(yard,"Partition",new(26.68f,9.76f,21.63f),new(.16f,4.4f,1.74f),ink);
            Box(yard,"RearSide",new(29.68f,9.76f,15.8f),new(.16f,4.4f,13.4f),jade);
            Box(yard,"RearWall",new(28.11f,9.76f,22.34f),new(3.02f,4.4f,.12f),ink);
            Box(yard,"Transom",new(26.68f,11.26f,19.53f),new(.16f,1.4f,2.46f),ink);
            var door=Group("Shortcut",yard);
            Box(door,"Leaf",new(26.68f,9.26f,19.53f),new(.16f,2.64f,2.46f),wood);
            for(int i=-3;i<=3;i++)
                Box(door,"Screen",new(26.68f,9.26f,19.53f+i*.32f),new(.21f,2.64f,.06f),ink,false);
            var plate=Box(yard,"Axis",new(28.4f,9.35f,21.89f),new(1.75f,2.7f,.28f),jade);
            var axis=court.model.axis=plate.gameObject.AddComponent<C8GardenAxis>();
            axis.window=court.model;
            axis.rear=trial.rear;
            axis.shutter=door.gameObject;
            Ring("Dial",new(28.4f,9.4f,21.64f),.72f,wood);
            axis.turntable=Group("Turntable",yard);
            var crop=court.model.Of(C8Window.Piece.Garden);
            axis.turntable.position=crop.focalPoint;
            crop.source.transform.SetParent(axis.turntable,true);
            crop.outline.transform.SetParent(axis.turntable,true);
            court.model.Of(C8Window.Piece.GardenSide).outline.transform.SetParent(axis.turntable,true);
            axis.pointer=Group("Index",yard);
            axis.pointer.position=new(28.4f,9.4f,21.51f);
            Box(axis.pointer,"Hand",new(0,.31f,0),new(.13f,.74f,.11f),accent,false);
            Box(axis.pointer,"Tip",new(0,.62f,0),new(.24f,.24f,.13f),moonlight,false,45);
            axis.pointer.localRotation=Quaternion.Euler(0,0,-90);

            var frame=Group("Octagon",yard);
            frame.position=new(23.4f,9.52f,22.26f);
            for(int i=0;i<8;i++)
            {
                float a=45*i;
                var pos=Quaternion.Euler(0,0,a)*Vector3.up*1.67f;
                Box(frame,"Facet",pos,new(1.42f,.16f,.18f),i%2==0?ink:wood,false,a);
            }
            foreach (int sign in new[]{-1,1})
            {
                Box(yard,"StudyWall",new(23.4f+sign*2.35f,9.55f,22.33f),new(1.7f,3.6f,.14f),jade);
                Lamp(yard,new(23.4f+sign*1.88f,10.21f,22.04f),0);
            }
            Box(yard,"StudyRoof",new(23.4f,11.51f,19.65f),new(6.66f,.3f,6.02f),ink);
            Box(yard,"Plinth",new(23.4f,7.51f,71),new(9,.94f,9),stone);
            for (int i=0;i<7;i++)
            {
                float width=6-i*.62f, h=8+i*2.6f;
                Box(yard,"Floor",new(23.4f,h+1.18f,71),new(width,2.36f,width),accent);
                Box(yard,"Window",new(23.4f,h+1.34f,71),new(width+.07f,.84f,width+.07f),ink,false);
                for (int k=-2;k<=2;k++)
                    Box(yard,"Light",new(23.4f+width*k*.18f,h+1.34f,71-width/2-.06f),new(.19f,.7f,.12f),amber,false);
                Box(yard,"Roof",new(23.4f,h+2.46f,71),new(width+1.74f,.38f,width+1.74f),jade);
                foreach(int sign in new[]{-1,1})
                    Box(yard,"Tip",new(23.4f+sign*(width/2+.98f),h+2.67f,71),new(.92f,.2f,width+1.73f),ink,false,sign*24);
            }
            Box(yard,"Finial",new(23.4f,27.24f,71),new(.32f,3,.32f),wood,false);
            LookBack(court);
            for(int i=0;i<34;i++)
                Box(yard,"Mist",new(23+(i%2==0?1:-1)*(9+i%11*2),2-i%6,24+i*13%52),
                    new(16+i%9,.19f,2+i%6),i%3==0?moonlight:floor,false);
        }

        void LookBack(C8Courtyard court)
        {
            var frame=Group("LookBack",yard);
            frame.position=new(20.62f,9.52f,61.84f);
            foreach (int sign in new[]{-1,1})
            {
                Box(frame,"Jamb",new(sign*1.64f,0,0),new(.16f,3.24f,.3f),accent);
                Box(frame,"Beam",new(0,sign*1.36f,0),new(3.32f,.16f,.26f),ink);
            }
            Box(frame,"Ridge",new(0,1.62f,0),new(3.92f,.25f,.84f),jade);
            Box(frame,"Backing",new(0,0,-.08f),new(3.24f,2.7f,.12f),ink);
            var screen=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.name="RainCourt";
            screen.transform.SetParent(frame,false);
            screen.transform.localRotation=Quaternion.Euler(0,180,0);
            screen.transform.localScale=new(3.16f,2.64f,1);
            var view=frame.gameObject.AddComponent<C8GardenView>();
            view.player=court.window.input.transform;
            view.screen=screen.GetComponent<Renderer>();
            view.screen.sharedMaterial=moonlight;
            var cam=view.entrance=Group("EntranceView",yard).gameObject.AddComponent<Camera>();
            cam.enabled=false;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=court.model.overview.backgroundColor;
            cam.fieldOfView=60;
            cam.farClipPlane=42;
            cam.depth=-3;
            cam.transform.SetPositionAndRotation(new(-11.62f,1.61f,0),Quaternion.Euler(0,90,0));
        }

        // Collision belongs to the visible stone and wood. There is no full-height
        // plane above the handrail or between the two banks.
        void BankRail(Vector3 center,float length,float yaw=0)
        {
            var root=Group("Bank rail",yard);
            root.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
            Box(root,"Base",new(0,-.19f,0),new(length,.62f,.2f),stone);
            Box(root,"Rail",new(0,.82f,0),new(length,.1f,.16f),wood);
            Box(root,"Rail",new(0,.35f,0),new(length,.07f,.09f),wood);
            int bays=Mathf.CeilToInt(length/1.8f);
            for(int i=0;i<=bays;i++)
            {
                float x=(length-.16f)*(i/(float)bays-.5f);
                Box(root,"Post",new(x,.445f,0),new(.12f,.65f,.12f),accent);
                Box(root,"StoneSill",new(x,.19f,0),new(.16f,.14f,.16f),stone,false);
                Box(root,"Rim",new(x,.735f,0),new(.132f,.036f,.132f),wood,false);
            }
        }

        void RainGate(C8Courtyard court)
        {
            var root=Group("RainGate",yard);
            root.SetPositionAndRotation(new(-8,0,0),Quaternion.Euler(0,90,0));
            foreach(int sign in new[]{-1,1})
                Box(root,"Jamb",new(sign*1.61f,1.62f,0),new(.18f,3.24f,.2f),accent);
            Box(root,"Ridge",new(0,3.31f,0),new(4.2f,.28f,.8f),jade);
            for(int i=0;i<17;i++)
                Box(root,"Rain",new((i-8)*.18f,2.98f-i%5*.32f,.03f),new(.016f,.28f,.02f),stone,false);
            Box(root,"Stem",new(-1.25f,1.47f,-.1f),new(.064f,3.14f,.08f),ink,false,-13);
            for (int i=0;i<3;i++)
            {
                var leaf=Object.Instantiate(court.leaf.Of(C8Window.Piece.Leaf).source.transform,root,false);
                foreach(var c in leaf.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                leaf.localPosition=new(-1.25f+i*.08f,1.43f+i*.36f,-.16f);
                leaf.localRotation=Quaternion.Euler(0,0,i*27-24)*Quaternion.Euler(-90,0,0);
                leaf.localScale=Vector3.one*(i==1 ? 1.7f : 1.17f);
            }
        }

        void ModelLandmarks(Transform garden)
        {
            // Model dimensions in metres. Decorative trim stays outside the 1.6 m walk.
            for (int i=0;i<5;i++)
            {
                float z=.018f+i*.086f;
                float x=i==0 || i==4 ? 0 : .06f;
                foreach(int sign in new[]{-1,1})
                    Box(garden,"Pier",new(x+sign*.009f,.013f,z),new(.0015f,.026f,.0015f),accent,false);
            }
            Box(garden,"Chip",new(-.009f,.002f,.018f),new(.003f,.004f,.004f),wood,false);
            Box(garden,"Ridge",new(0,.028f,.018f),new(.028f,.003f,.011f),jade,false);
            Box(garden,"Lake",new(.026f,-.014f,.19f),new(.042f,.001f,.115f),indigo,false);
            var moon=Ring("SmallMoon",Vector3.zero,1,wood);
            moon.SetParent(garden,false);
            moon.localPosition=new(0,.013f,.382f);
            moon.localScale=Vector3.one*.013f;
            Box(garden,"Pine",new(.018f,.014f,.38f),new(.002f,.036f,.002f),ink,false,23);
            for(int i=0;i<3;i++)
                Box(garden,"Limb",new(.019f-i*.004f,.017f+i*.007f,.38f),new(.016f,.003f,.005f),i==0?moss:jade,false);
        }
    }
}
