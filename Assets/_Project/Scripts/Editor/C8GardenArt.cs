using System.Linq;
using NullSpace.Playtests;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void BeyondCourt(C8Courtyard court)
        {
            Gorge(court);
            WaterGarden(court);
            AboveLake(court);
            StudyAndTower(court);
            DressLandscape();
        }

        void Gorge(C8Courtyard court)
        {
            // ThreeBores is only the outer crop. Never insert it in the passage or leaf.
            var stone = court.tunnel.Of(C8Window.Piece.Stone);
            art.Place(stone.source.transform,"Garden",new(1.52f,-.01f,0),new(-24.18f,.66f,-17.17f),
                new(2.22f,1.33f,1.12f),90,n=>n.Contains("ThreeBores"));
            // The source leaf runs from -.04 to .785. Keep its full length in front
            // of the stone, on a narrow ledge just below the blade.
            Member(stone.source.transform,"stone",new(.45f,-.11f,0),new(1.1f,.22f,.57f));
            Plant("Grass",new(31.42f,4.48f,-11.63f),.58f);
            Plant("Grass",new(34.7f,4.48f,-11.73f),.57f);
            foreach (var go in new[]{stone.solid,court.leaf.Of(C8Window.Piece.Stone).solid})
                art.Place(go.transform,"Garden",new(1.25f,.24f,0),new(-24.2f,.66f,-17),
                    new(2.33f,.82f,1.84f),-90,n=>n.Contains("ThreeBores"));

            // Only the borrowed passage has full-size arches. The outer stone and
            // cutaway previews have their own silhouettes and must not inherit the trim.
            foreach (var window in new[]{court.tunnel,court.leaf})
            {
                var t=window.Of(C8Window.Piece.Passage).solid.transform;
                foreach(float x in new[]{.032f,2.468f})
                foreach(int side in new[]{-1,1})
                {
                    var face=Group("Arch spring",t);
                    face.SetLocalPositionAndRotation(new(x,0,0),Quaternion.Euler(0,90,0));
                    for(int i=0;i<8;i++)
                    {
                        float a=(i+.5f)*11.25f;
                        var at=Quaternion.Euler(0,0,a*side)*Vector3.right*side*.4f;
                        Member(face,"stone",at+Vector3.up*.418f,new(.119f,.078f,.073f),a*side);
                    }
                }
            }
            art.Place(yard,"Garden",new(36,-3,2),select:n=>n.Contains("SouthRange"),vista:true);
            art.Place(yard,"Stone",new(47,0,0),select:n=>n.Contains("Fall_cascade"),vista:true);
            // A foundation below the high path and a bank below each return station.
            foreach (float x in new[]{33f,40,61})
                Member(yard,"masonry",new(x,-5,x==33?-12.25f:0),new(3.58f,7.26f,2.9f),backdrop:true);
            Eaves(yard,new(62.2f,7.14f,0),4.65f,2.15f,.81f,90);
            foreach(int s in new[]{-1,1})
            {
                Member(yard,"stone",new(62.2f,3.8f,1.24f*s),new(.55f,.4f,.55f));
                Member(yard,"bronze",new(62.2f,4.06f,1.24f*s),new(.49f,.1f,.49f));
                Member(yard,"timber",new(62.2f,6.81f,1.24f*s),new(1.16f,.18f,.61f));
            }
        }

        // Give the high walk a view of a tiled hall instead of the thin edge of the
        // night sky. Its depth and lower wings lie behind or outside the playable court.
        void NightHall(Transform night)
        {
            void Trim(string finish, Vector3 at, Vector3 size) =>
                Member(night,finish,at,size,backdrop:true);

            Trim("NightPlaster",new(72,8,19.25f),new(19.96f,11.98f,3.6f));
            Trim("masonry",new(72,2.85f,19.1f),new(20.3f,1.5f,4.2f));
            Eaves(night,new(72,14,19),21.7f,5.6f);
            foreach (float y in new[]{4f,7.2f,10.4f,13.8f})
                Trim("timber",new(72,y,17.06f),new(20,.19f,.21f));
            foreach (int sign in new[]{-1,1})
            {
                float end=72+sign*10.02f;
                Trim("Limewash",new(end,8.7f,19.18f),new(.15f,10.42f,3.84f));
                foreach (float z in new[]{17.3f,19.1f,20.99f})
                    Trim("timber",new(end,8.6f,z),new(.28f,10.7f,.22f));
                foreach (float y in new[]{7.2f,10.4f,13.8f})
                    Trim("timber",new(end,y,19.1f),new(.3f,.19f,4.1f));
                // Recessed shutters behind the bright landing. Keep the central lantern lit.
                foreach (float y in new[]{5.6f,8.8f,12.1f})
                {
                    float bay=72+sign*7.88f;
                    Trim("timber",new(bay,y,17.04f),new(3.03f,2.1f,.18f));
                    foreach (float dx in new[]{-.92f,-.46f,0,.46f,.92f})
                        Trim("NightPlaster",new(bay+dx,y,16.93f),new(.32f,1.74f,.07f));
                    Trim("timber",new(bay,y+.44f,16.86f),new(3.1f,.1f,.11f));
                    Trim("stone",new(bay,y-1.09f,17),new(3.3f,.13f,.48f));
                }
                float x=end+sign*2;
                Trim("masonry",new(x,2.58f,17.6f),new(4.28f,2.04f,6.24f));
                Trim("Limewash",new(x,6,17.6f),new(4,4.8f,5.9f));
                Eaves(night,new(x,8.4f,17.6f),5.1f,7.2f,.8f);
                foreach (float u in new[]{-1.89f,0,1.89f})
                    Trim("timber",new(x+u,6,14.62f),new(.16f,4.8f,.21f));
                Trim("timber",new(x,8.25f,14.6f),new(4,.22f,.24f));
                foreach (float z in new[]{14.7f,17.6f,20.44f})
                    Trim("timber",new(x+sign*2,6,z),new(.15f,4.8f,.2f));
                Trim("stone",new(x,3.77f,14.6f),new(4,.34f,.28f));
            }
        }

        void WaterGarden(C8Courtyard court)
        {
            var reflection=yard.Find("NightReflection");
            var pool=Group("Wind on the lake",yard);
            pool.localPosition=new(77,3.35f,1);
            pool.localRotation=Quaternion.Euler(90,0,0);
            pool.localScale=new(33,32,1);
            pool.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var film=pool.gameObject.AddComponent<MeshRenderer>();
            film.sharedMaterial=art.Surface("Ripples");
            film.shadowCastingMode=ShadowCastingMode.Off;
            foreach (var night in new[]{yard.Find("NightGarden"),reflection.Find("NightGarden(Clone)")})
            {
                NightHall(night);
                for (int i=0;i<6;i++)
                    Member(night,"timber",new(62.15f+3.94f*i,8,17.3f),new(.22f,12.1f,.52f),backdrop:true);
                art.Place(night,"Glow",new(72,3.58f,15.48f),new(0,0,9.2f),new(.55f,.58f,.41f),vista:true);
                Eaves(night,new(76.7f,9.36f,12),3.36f,3,.56f);
            }
            foreach (var renderer in reflection.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            Plant("Willow",new(62.28f,3.37f,-5.51f),.81f);
            Plant("Willow",new(80.89f,3.43f,5.24f),.81f,150);
            Plant("Grass",new(66.97f,3.58f,2.8f),.62f);
            Plant("Plum",new(88.4f,3.54f,4.36f),.86f);
            art.Place(yard,"Banks",new(77,3.4f,-6.2f),new(6.4f,0,3),Vector3.one*.58f,
                select:n=>n.Contains("D06_"),vista:true);
            // Border the lake with stone and reeds. Keep the vista from the E landing clear.
            Member(yard,"masonry",new(71.5f,1.95f,14),new(14.9f,2.91f,5.91f),backdrop:true);
            Member(yard,"masonry",new(65.5f,1.95f,7),new(2.91f,2.91f,8),backdrop:true);
            Member(yard,"masonry",new(86.4f,1.95f,0),new(10.68f,2.91f,5.98f),backdrop:true);
            foreach (var x in new[]{70f,79f,88f})
                Plant("Grass",new(x,3.36f,9.81f),1.15f);
            var pivot = new Vector3(21.2f,5.1f,12);
            art.Place(court.moon.ring,"Ring",Vector3.zero,pivot,Vector3.one*.6f);
            art.Place(yard.Find("GalleryMoon"),"Ring",Vector3.zero,pivot,Vector3.one*.74f);
            foreach (var t in new[]{court.pavilion.crops[0].solid.transform,court.pavilion.crops[0].source.transform})
            {
                Eaves(t,new(5,6.86f,0),6.72f,3.84f);
                foreach(int s in new[]{-1,1})
                {
                    Member(t,"bronze",new(7.16f,4.99f,1.39f*s),new(.08f,3.05f,.089f));
                    Member(t,"lacquer",new(7.15f,4.99f+s*1.34f,0),new(.1f,.12f,3.1f));
                    Member(t,"bronze",new(7.13f,4.99f,s*.65f),new(.076f,1.64f,.064f));
                }
            }
            // Fixtures inherit the same tilt, turn and lifetime as their stair.
            foreach (var lamp in yard.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="LeaningLantern"))
            {
                if (lamp.IsChildOf(reflection)) continue;
                foreach(int s in new[]{-1,1})
                foreach(int k in new[]{-1,1})
                    Member(lamp,"bronze",new(.16f*s,0,.16f*k),new(.023f,.57f,.023f));
                Member(lamp,"lacquer",new(0,-.43f,0),new(.056f,.27f,.056f));
                if (lamp.parent==yard && lamp.localPosition.y>10 && lamp.localPosition.z>8)
                    foreach (var r in lamp.GetComponentsInChildren<Renderer>()) r.gameObject.layer=1;
            }
        }

        // Only direct children made with Member live under these roots. Leave
        // every moving base, collider, LOD and preview on its original transform.
        static void JoinDetails(Transform root)
        {
            foreach (var batch in root.Cast<Transform>().Select(t=>t.GetComponent<MeshRenderer>())
                         .GroupBy(r=>r.sharedMaterial).ToArray())
            {
                if (batch.Count()<2) continue;
                var mesh=new Mesh { name=root.name+" "+batch.Key.name };
                mesh.CombineMeshes(batch.Select(r=>new CombineInstance {
                    mesh=r.GetComponent<MeshFilter>().sharedMesh,
                    transform=Matrix4x4.TRS(r.transform.localPosition,r.transform.localRotation,r.transform.localScale)
                }).ToArray());
                var part=Group(batch.Key.name,root).gameObject;
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=batch.Key;
                foreach (var r in batch) Object.DestroyImmediate(r.gameObject);
            }
        }

        void AboveLake(C8Courtyard court)
        {
            Member(yard,"masonry",new(108.4f,4.3f,0),new(8.96f,12.27f,2.83f),backdrop:true);
            art.Place(yard,"Stone",new(172,-3,-1),scale:new(1.2f,.66f,1),yaw:-90,
                select:n=>n.EndsWith("Karst_jade"),vista:true);
            Eaves(yard,new(108.4f,14.18f,0),9.38f,3.74f,.79f);
            art.Place(yard,"Study",new(115,10.45f,0),new(26.6f,8,24),yaw:90,
                select:n=>n.Contains("H05_"),vista:true);
            Eaves(yard,new(6.7f,11.065f,18.25f),27.1f,3.36f,.9f);
            for(int i=0;i<5;i++)
                Eaves(yard,new(34.48f+i*14.56f,11.35f,8),14.56f,3.02f,.76f);
            // Brackets project only above head height. The spacing follows the P5 posts.
            for(int span=0;span<5;span++)
            {
                var beam=Group("Gallery brackets",yard);
                for(int i=span*4;i<(span+1)*4;i++)
                foreach(int side in new[]{-1,1})
                {
                    var p=new Vector3(29.6f+i*3.6f,8,8+side*1.18f);
                    Member(beam,"stone",p+Vector3.up*.14f,new(.226f,.28f,.213f));
                    Member(beam,"bronze",p+Vector3.up*.31f,new(.19f,.07f,.19f));
                    Member(beam,"timber",p+Vector3.up*2.87f,new(.74f,.18f,.29f));
                    Member(beam,"lacquer",p+Vector3.up*3.02f,new(1.14f,.12f,.32f));
                    foreach(int s in new[]{-1,1})
                        Member(beam,"timber",p+new Vector3(.23f*s,2.69f,0),new(.57f,.079f,.1f),s*38);
                }
                for(int i=span*2;i<(span+1)*2;i++)
                    Member(beam,"timber",new(31.4f+7.2f*i,11,8),new(.18f,.28f,2.62f));
                JoinDetails(beam);
            }
            Eaves(yard,new(28.12f,11.96f,15.81f),13.44f,3.81f,.72f,90);
            for(int i=0;i<4;i++)
            {
                Member(yard,"timber",new(28.1f,11.52f,10.1f+3.52f*i),new(3.12f,.26f,.2f));
                Member(yard,"timber",new(29.69f,9.76f,10.1f+3.52f*i),new(.24f,4.39f,.21f));
            }
            Member(yard,"bronze",new(28.4f,10.92f,21.67f),new(2.68f,.092f,.096f));
        }

        void OctagonalRim(Transform frame,float radius,float z)
        {
            for(int i=0;i<8;i++)
            {
                float angle=i*45;
                var direction=Quaternion.Euler(0,0,angle)*Vector3.up;
                Member(frame,"timber",direction*radius+Vector3.forward*z,new(radius*.84f,.185f,.177f),angle);
                Member(frame,"bronze",direction*(radius-.059f)+Vector3.forward*z,new(radius*.81f,.033f,.193f),angle);
            }
        }

        void StudyAndTower(C8Courtyard court)
        {
            var center=new Vector3(23.4f,8,22);
            art.Place(yard,"Study",center,center,select:n=>n.Contains("H02_"));
            OctagonalRim(yard.Find("Octagon"),1.57f,.12f);
            foreach(int s in new[]{-1,1})
            {
                Member(yard,"timber",new(23.4f+s*2.95f,9.63f,17.16f),new(.24f,3.5f,.24f));
                Member(yard,"bronze",new(23.4f+s*2.95f,8.29f,17.16f),new(.267f,.14f,.267f));
            }
            art.Place(yard,"Carved",center,center,select:n=>n.Contains("H02_"));
            art.Place(yard,"Desk",new(21.38f,8,21),split:true);
            art.Place(yard,"Study",Vector3.zero,select:n=>n.Contains("H04_") &&
                (n.EndsWith("_blue") || n.EndsWith("_lakelet") || n.EndsWith("_bronze")));
            Eaves(yard,new(23.4f,11.66f,19.65f),7.12f,6.5f);
            // Keep direct point lighting away from the 10 cm model and its magnified inset.
            var light=Group("Lamp on the writing desk",yard).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=new(1,.588f,.218f);
            light.range=2.4f;
            light.intensity=.32f;
            light.transform.position=new(21.45f,9.77f,21.86f);

            art.Place(yard,"Terrace",new(23.4f,8,69.6f),split:true);
            art.Place(yard,"Peak",new(23.4f,8,71),new(23.4f,8,69.5f),new(.954f,1,.954f));
            Member(yard,"masonry",new(23.4f,4.54f,69.6f),new(16.86f,5.34f,15.82f),backdrop:true);
            Plant("Plum",new(30,8,71),1.2f);
            Plant("Grass",new(29.23f,8,70.85f),1.37f);
            var back=yard.Find("LookBack");
            OctagonalRim(back,1.34f,.19f);
            Eaves(back,new(0,1.79f,0),4.36f,1.63f,.61f);
            art.Place(back,"Study",new(0,-1.46f,.19f),new(23.4f,8,21.83f),new(.61f,.85f,.69f),180,
                n=>n.Contains("H02_"));
            var view=back.GetComponent<C8GardenView>();
            view.entrance.clearFlags=CameraClearFlags.Skybox;
            // The entrance view stops long before the summit. The screen stays outside
            // every framing camera and cannot sample its own render target.
            view.screen.gameObject.layer=1;
            view.entrance.farClipPlane=42;

            foreach (var model in new[]{court.model.crops[1].source,court.model.crops[1].solid,court.model.crops[2].solid})
            {
                var t=model.transform;
                art.Place(t,"Study",new(.021f,0,.373f),new(26.6f,8,24),Vector3.one*.009f,
                    select:n=>n.Contains("H05_") && (n.EndsWith("timber") || n.EndsWith("leaf") || n.EndsWith("moss")));
                art.Place(t,"Ring",new(0,.013f,.382f),new(21.2f,5.1f,12),Vector3.one*.0069f);
                // Arched supports, lintels and end-grain trim are shared with the miniature.
                foreach (var walk in t.Find("Geometry").Cast<Transform>().Where(c=>c.name=="Walk"))
                {
                    var a=walk.localPosition;
                    bool longZ=walk.localScale.z>walk.localScale.x;
                    float len=longZ?walk.localScale.z:walk.localScale.x;
                    var section=Group("Folded bay",t);
                    section.SetLocalPositionAndRotation(a,Quaternion.Euler(0,longZ?0:90,0));
                    foreach(int s in new[]{-1,1})
                    {
                        Member(section,"bronze",new(.0078f*s,.0009f,0),new(.00032f,.00022f,len));
                        Member(section,"lacquer",new(.008f*s,.026f,0),new(.0011f,.0012f,len));
                    }
                    int count=Mathf.RoundToInt(len/.034f);
                    for (int b=0;b<count;b++)
                    {
                        float z=((b+.5f)/count-.5f)*len;
                        Member(section,"timber",new(0,.0255f,z),new(.019f,.0015f,.0013f));
                        foreach (int s in new[]{-1,1})
                            Member(section,"bronze",new(.0079f*s,.025f,z),new(.0024f,.001f,.002f));
                    }
                    JoinDetails(section);
                }
                var supports=Group("Folded piers",t);
                for(int i=0;i<5;i++)
                {
                    var pier=new Vector3(i==0 || i==4?0:.06f,0,.018f+.086f*i);
                    Eaves(t,pier+Vector3.up*.027f,.026f,.013f,.005f);
                    foreach(int sign in new[]{-1,1})
                    {
                        float chip=i==0 && sign<0?.004f:0;
                        Member(supports,"masonry",pier+new Vector3(.009f*sign,-.012f,0),
                            new(.004f,.024f-chip,.006f));
                        Member(supports,"bronze",pier+new Vector3(.009f*sign,.003f,0),new(.002f,.0006f,.002f));
                        for(int a=0;a<5;a++)
                        {
                            float angle=(a+.5f)*18*sign;
                            Vector3 voussoir=Quaternion.Euler(0,0,angle)*Vector3.right*sign*.009f;
                            Member(supports,"stone",pier+Vector3.down*.011f+voussoir,new(.0036f,.0029f,.005f),angle);
                        }
                    }
                }
                JoinDetails(supports);
            }
        }
    }
}
