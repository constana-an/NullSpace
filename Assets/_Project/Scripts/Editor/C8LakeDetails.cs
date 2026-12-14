using System.Collections.Generic;
using System.Linq;
using NullSpace.Playtests;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        void LakeDetails(C8Courtyard court,HashSet<Transform> previews)
        {
            var reflection=yard.Find("NightReflection");
            var courtFinish=art.Surface("LampCourt");
            // The existing slab remains behind the new courses as recessed
            // mortar. Only adjust its decorative twin under Geometry.
            foreach(string slab in new[]{"NightPath","NightCourt"})
            {
                var bed=yard.Find("Geometry/"+slab);
                bed.GetComponent<MeshRenderer>().sharedMaterial=art.Surface("tile");
                bed.localPosition-=Vector3.up*.015f;
            }
            var bank=yard.Find("NightGarden");
            var imageBank=reflection.Find("NightGarden(Clone)");
            var lamp=Craft("Silk lantern",j=>j.Lantern());
            var standard=Craft("Bank lantern",j=>j.BankLantern());
            var hanger=Craft("Lamp suspension",j=>j.Hanger());
            var lowStandard=Craft("Bank silhouette",j=>j.BankLantern(true));
            var distant=Craft("Lantern silhouette",j=>j.DistantLantern());
            foreach(var t in yard.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="LeaningLantern").ToArray())
            {
                if(previews.Any(p=>t.IsChildOf(p))) continue;
                // The flag, stem and head rotate together. NightReflection already
                // provides the negative scale so there is no second mirror transform.
                var geometry=t.Find("Geometry");
                foreach(var r in geometry.GetComponentsInChildren<MeshRenderer>())
                    if(r.name is "Light" or "Rim") Object.DestroyImmediate(r.gameObject);
                bool high=t.parent==yard && t.localPosition.y>10 && t.localPosition.z>8;
                bool image=t.IsChildOf(reflection);
                bool fixedLight=(t.parent==bank || t.parent==imageBank) && t.localPosition.x<65;
                var head=Install(t,fixedLight?standard:lamp,backdrop:high,reflected:image);
                var low=Install(t,fixedLight?lowStandard:distant,backdrop:high,reflected:image);
                // Only the fixed bank lamps have a paved surround. Borrowable
                // lights, including the leaning stair lamp, keep their own finish.
                if(fixedLight)
                {
                    Object.DestroyImmediate(geometry.Find("Stem").gameObject);
                    head.GetComponent<MeshRenderer>().sharedMaterial=courtFinish;
                    low.GetComponent<MeshRenderer>().sharedMaterial=courtFinish;
                }
                var lod=t.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{
                    new LOD(.045f,new[]{head.GetComponent<MeshRenderer>()}),
                    new LOD(0,new[]{low.GetComponent<MeshRenderer>()})
                });
                lod.RecalculateBounds();
                if(high)
                {
                    Object.DestroyImmediate(geometry.Find("Stem").gameObject);
                    Install(t,hanger,backdrop:true);
                }
            }
            var steps=Craft("Stair inlay",j=>j.StairEdges(data.run,data.rise,data.steps));
            var flight=court.moon.crops[3].source.transform;
            var mirror=reflection.Find(flight.name+"(Clone)");
            foreach(var t in new[]{flight,mirror,court.moon.crops[2].solid.transform,court.moon.crops[3].solid.transform,
                         court.pavilion.crops[0].source.transform,court.pavilion.crops[0].solid.transform})
                Install(t,steps,reflected:t==mirror);
            var landing=Craft("Landing brackets",j=>j.Landing());
            foreach(var t in new[]{yard.Find("NightGarden"),reflection.Find("NightGarden(Clone)")})
                Install(t,landing,new(76.7f,7.2f,12),reflected:t.IsChildOf(reflection));
            var screen=Craft("Pavilion carving",j=>j.PavilionCarving());
            foreach(var t in new[]{court.pavilion.crops[0].source,court.pavilion.crops[0].solid})
                Install(t.transform,screen);
            var moon=Craft("Moon inlay",j=>j.Moon());
            Install(court.moon.ring,moon,new(0,0,.04f));
            Install(yard.Find("GalleryMoon"),moon,new(0,0,.02f),1.22f);
            void Fit(string name,System.Action<GardenJoinery> draw)
            {
                var node=Install(scenery,Craft(name,draw),new(64,3.6f,3),backdrop:true);
                node.GetComponent<MeshRenderer>().sharedMaterial=courtFinish;
            }
            Fit("Lamp walk",j=>j.LampWalk());
            Fit("Landing stone",j=>j.NightLanding());
            Fit("Lake screens",j=>j.LakeScreens());
            Fit("Under the gallery",j=>j.GallerySoffit());
            var bay=Craft("Gallery rafters",j=>j.Gallery());
            for(int i=0;i<19;i++)
            {
                var parts=Install(scenery,bay,new(31.4f+i*3.6f,8,8),backdrop:true);
                var lod=parts.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.054f,new[]{parts.GetComponent<MeshRenderer>()})});
                lod.RecalculateBounds();
            }
        }

        sealed partial class GardenJoinery
        {
            public void DistantLantern()
            {
                Turn(Vector3.zero,Vector3.up,Paper,1,new(-.248f,.154f),new(0,.221f),new(.248f,.154f));
                foreach(int s in Signs)
                    Block(new(0,s*.277f,0),new(.285f,.066f,.285f),Ebony);
            }

            public void Lantern()
            {
                var up=Vector3.up;
                Turn(Vector3.zero,up,Paper,1,new(-.263f,.124f),new(-.204f,.188f),
                    new(-.142f,.207f),new(.142f,.207f),new(.204f,.188f),new(.263f,.124f));
                foreach(int s in Signs)
                {
                    Band(up*(s*.26f),up,.169f,.065f,Ebony);
                    Band(up*(s*.232f),up,.172f,.016f,Brass);
                    Band(up*(s*.161f),up,.207f,.013f,Red);
                    Band(up*(s*.304f),up,.104f,.036f,Bronze);
                }
                Turn(up*.319f,up,Brass,1,new(0,.063f),new(.026f,.046f),new(.059f,.027f));
                for(int i=0;i<8;i++)
                {
                    var dir=Quaternion.Euler(0,i*45,0)*Vector3.right;
                    Rod(dir*.204f-up*.155f,dir*.204f+up*.155f,.007f,Walnut);
                    foreach(int s in Signs)
                        Rod(dir*.204f+up*(s*.155f),dir*.159f+up*(s*.24f),.008f,Walnut);
                }
                Band(-up*.41f,up,.054f,.15f,Red);
                Band(-up*.46f,up,.058f,.016f,Gold);
            }

            public void StairEdges(float run,float rise,int count)
            {
                float dx=run/count,dy=rise/count;
                for(int i=0;i<count;i++)
                {
                    bool last=i==count-1;
                    float width=last?1.28f:1.6f;
                    float x=i*dx,y=(i+1)*dy,z=last?-.16f:0;
                    Block(new(x+.015f,y-.023f,z),new(.056f,.049f,width),Ash);
                    Block(new(x-.005f,y-.065f,z),new(.015f,.019f,width-.046f),Bronze);
                    foreach(int s in Signs)
                    {
                        float end=z+s*(width/2-.056f);
                        Block(new(x-.011f,y-.123f,end),new(.025f,.105f,.103f),Slate);
                        if(i%3==0)
                            Band(new(x-.024f,y-.121f,end),Vector3.left,.031f,.013f,Gold);
                    }
                }
            }

            public void Landing()
            {
                foreach(int s in Signs)
                {
                    float x=.75f*s;
                    Block(new(x,1.72f,0),new(.16f,.145f,2.71f),Walnut);
                    Block(new(x,1.61f,.94f),new(.28f,.124f,.46f),Jade);
                    Block(new(x,.165f,.96f),new(.24f,.33f,.245f),Slate);
                    Block(new(x,.35f,.96f),new(.255f,.053f,.25f),Brass);
                    Beam(new(x,1.21f,.96f),new(x,1.71f,.37f),.097f,.12f,Red);
                }
                for(int i=-5;i<=5;i++)
                    Block(new(0,1.815f,i*.234f),new(2.81f,.109f,.078f),Cedar);
                Block(new(0,1.665f,-.9f),new(2.74f,.16f,.158f),Teal);
                Block(new(0,1.57f,-.9f),new(2.77f,.024f,.162f),Brass);
            }

            public void PavilionCarving()
            {
                for(int i=-10;i<=10;i++)
                    Block(new(5+i*.29f,6.51f,0),new(.087f,.106f,3.24f),Cedar);
                foreach(int s in Signs)
                {
                    Block(new(4.59f,6.19f,s*1.08f),new(.64f,.14f,.29f),Jade);
                    Block(new(4.59f,6.09f,s*1.08f),new(.52f,.06f,.31f),Brass);
                    Block(new(4.59f,3.78f,s*1.08f),new(.33f,.41f,.33f),Stone);
                    Block(new(4.59f,4,s*1.08f),new(.34f,.064f,.34f),Bronze);
                    Beam(new(4.58f,5.68f,s*1.08f),new(3.95f,6.34f,s*1.08f),.13f,.14f,Red);
                    for(int k=-4;k<=4;k++)
                    {
                        Block(new(7.11f,5.1f+s*1.01f,.26f*k),new(.092f,.181f,.181f),Jade,Quaternion.Euler(45,0,0));
                        Band(new(7.053f,5.1f+s*1.01f,.26f*k),Vector3.left,.035f,.031f,Brass);
                    }
                }
            }

            public void Moon()
            {
                Hoop(Vector3.zero,1.062f,.049f,.105f,Teal,48);
                Hoop(Vector3.zero,1.103f,.025f,.123f,Brass,48);
                Hoop(Vector3.zero,.964f,.019f,.091f,Walnut,48);
                for(int k=0;k<24;k++)
                {
                    // Leave space for the existing vermilion pointer.
                    if(k==0) continue;
                    var axis=Quaternion.Euler(0,0,k*15);
                    float w=k%3==0?.085f:.042f;
                    Block(axis*new Vector3(1.02f,0,.068f),new(w,.018f,.033f),Gold,axis);
                    if(k%3==0) Band(axis*new Vector3(1.063f,0,.077f),Vector3.forward,.039f,.025f,Bronze);
                }
            }

            public void Hanger()
            {
                Rod(Vector3.up*.35f,Vector3.up*.59f,.016f,Bronze);
                Block(new(0,.551f,0),new(.18f,.086f,.19f),Teal);
                Rod(Vector3.down*.46f,Vector3.down*.517f,.014f,Red);
            }

            public void Gallery()
            {
                Block(new(-1.8f,2.861f,0),new(.186f,.19f,2.67f),Walnut);
                Block(new(-1.8f,2.761f,0),new(.194f,.026f,2.66f),Bronze);
                for(int k=-6;k<=6;k++)
                    Block(new(k*.27f,3.045f,0),new(.083f,.127f,2.47f),k%2==0?Cedar:Walnut);
                foreach(int s in Signs)
                {
                    Block(new(0,2.936f,s*.635f),new(3.60f,.142f,.122f),Red);
                    Block(new(0,2.861f,s*.635f),new(3.60f,.024f,.124f),Brass);
                    Block(new(-1.8f,2.74f,s*.94f),new(.37f,.113f,.61f),Jade);
                    Beam(new(-1.8f,2.35f,s*1.18f),new(-1.8f,2.74f,s*.61f),.115f,.135f,Red);
                    foreach(int end in Signs)
                    {
                        float x=end*1.73f;
                        Block(new(x,.46f,s*1.24f),new(.134f,.115f,.174f),Teal);
                        Block(new(x,.526f,s*1.24f),new(.137f,.023f,.18f),Brass);
                        Block(new(x,2.55f,s*1.18f),new(.15f,.08f,.19f),Bronze);
                        Block(new(x,.66f,s*1.24f),new(.158f,.158f,.164f),Walnut);
                        Band(new(x-end*.085f,.66f,s*1.204f),Vector3.right,.034f,.028f,Brass);
                    }
                    Rod(new(-1.66f,.704f,s*1.211f),new(1.66f,.704f,s*1.211f),.063f,Cedar);
                }
            }
        }
    }
}
