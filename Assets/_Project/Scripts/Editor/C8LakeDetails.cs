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
            // Replace the square light together with its reflection. The
            // wood bars are local to the night garden, outside the loan.
            var moonScreen=Craft("Moon window",j=>j.MoonScreen());
            foreach(var room in new[]{bank,imageBank})
            {
                Object.DestroyImmediate(room.Find("Geometry/Moon").gameObject);
                Install(room,moonScreen,new(72.35f,11.47f,16.92f),reflected:room==imageBank);
            }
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
            var posts=Craft("Pavilion lacquer timber",j=>j.PavilionTimber());
            foreach(var t in new[]{court.pavilion.crops[0].source,court.pavilion.crops[0].solid})
            {
                Install(t.transform,screen);
                // Replace the skin of the two existing posts only. Their
                // world envelope, fixed plinth and loan hierarchy stay put.
                foreach(Transform rendering in t.transform.Find("Geometry"))
                {
                    if(rendering.name!="Column") continue;
                    rendering.GetComponent<MeshFilter>().sharedMesh=posts;
                    rendering.GetComponent<MeshRenderer>().sharedMaterial=art.Surface("GardenCraft");
                    rendering.localScale=Vector3.one;
                }
            }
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
            Install(scenery,Craft("Mirror lake coping",j=>j.LakeCoping()),backdrop:true);
            var bay=Craft("Gallery rafters",j=>j.Gallery());
            for(int i=0;i<19;i++)
            {
                var parts=Install(scenery,bay,new(31.4f+i*3.6f,8,8),backdrop:true);
                var lod=parts.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.052f,new[]{parts.GetComponent<MeshRenderer>()})});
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
                    // Dress the riser inside its original outline, including
                    // the clipped final tread. The same mesh turns with F.
                    Block(new(x-.004f,y-dy*.58f,z),new(.015f,dy*.67f,width-.018f),Bed);
                    foreach(int side in Signs)
                    {
                        float u=z+side*(width*.5f-.102f);
                        Block(new(x-.014f,y-dy*.62f,u),new(.021f,dy*.62f,.17f),Teal);
                        Block(new(x+dx*.54f,y-.003f,u),new(dx*.84f,.012f,.16f),Dry);
                        Block(new(x+dx*.54f,y-.002f,u-side*.076f),new(dx*.85f,.017f,.013f),Bronze);
                    }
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
                // The reflection gets these exact brackets, fascia and panels.
                Block(new(0,-.24f,-1.053f),new(1.83f,.18f,.116f),Teal);
                Block(new(0,-.132f,-1.067f),new(1.85f,.034f,.129f),Brass);
                for(int i=-3;i<=3;i++)
                {
                    Block(new(i*.24f,-.238f,-1.116f),new(.091f,.091f,.032f),Bronze,Quaternion.Euler(0,0,45));
                    Block(new(i*.24f,1.481f,-.9f),new(.114f,.164f,.103f),Walnut);
                }
                Block(new(0,1.38f,-.9f),new(1.76f,.061f,.136f),Red);
                foreach(int s in Signs)
                {
                    Block(new(s*.758f,-.39f,-.23f),new(.171f,.19f,1.73f),Red);
                    Beam(new(s*.757f,-.96f,.45f),new(s*.757f,-.41f,-.57f),.125f,.116f,Walnut);
                    Block(new(s*.755f,-.64f,.43f),new(.177f,.81f,.191f),Teal);
                    Block(new(s*.755f,-1.05f,.43f),new(.198f,.049f,.209f),Brass);
                }
                Block(new(0,1.665f,-.9f),new(2.74f,.16f,.158f),Teal);
                Block(new(0,1.57f,-.9f),new(2.77f,.024f,.162f),Brass);
            }

            public void MoonScreen()
            {
                Band(Vector3.zero,Vector3.back,1.24f,.112f,Paper);
                Hoop(Vector3.zero,1.251f,.102f,.213f,Walnut,48);
                Hoop(Vector3.back*.069f,1.183f,.032f,.082f,Brass,48);
                for(int j=-4;j<=4;j++)
                {
                    float x=j*.244f,h=Sqrt(1.4f-x*x);
                    Block(new(x,0,-.078f),new(j%3==0?.057f:.025f,2*h,.052f),Teal);
                }
                foreach(int d in Signs)
                {
                    Block(new(0,d*.687f,-.106f),new(1.93f,.048f,.037f),Red);
                    Block(new(0,d*.747f,-.103f),new(1.84f,.018f,.028f),Bronze);
                    foreach(int e in Signs)
                        Beam(new(d*.24f,0,-.087f),new(0,.237f*e,-.087f),.037f,.054f,Walnut);
                }
                Rosette(Vector3.back*.13f,Vector3.back,.139f,7);
            }

            public void PavilionTimber()
            {
                // Original .17 x 3.42 x .17 post with its square chamfer.
                // Keep the glaze broken at the collar and seat, but let the
                // upper timber pick up the warm shade of the existing lamp.
                float[] levels={-1.71f,-1.697f,-1.31f,-.83f,-.17f,.69f,1.06f,1.47f,1.697f,1.71f};
                Color32[] stain={
                    new(69,36,27,226),new(74,37,27,226),new(87,38,30,226),
                    new(104,45,35,226),new(116,50,38,226),new(128,57,40,226),
                    new(140,66,43,226),new(124,53,37,226),new(102,48,36,226),new(97,44,34,226)
                };
                Vector3 Corner(int k,int corner)
                {
                    float h=k==0 || k==levels.Length-1?.073f:.085f;
                    float f=h-.013f;
                    Vector2 c=(corner&7) switch {
                        0=>new(h,f),1=>new(f,h),2=>new(-f,h),3=>new(-h,f),
                        4=>new(-h,-f),5=>new(-f,-h),6=>new(f,-h),_=>new(h,-f)
                    };
                    return new(c.x,levels[k],c.y);
                }
                int Add(int row,int side,int corner,float across)
                {
                    var v=Corner(row,corner);
                    points.Add(v);
                    // Longitudinal grain down each hand, not square texture
                    // stretched from the thin edge of the input cube.
                    grain.Add(new(v.y+side*.36f,side*.091f+across*.085f,v.y/3.42f,across));
                    var c=stain[row];
                    int shade=side is 2 or 3 or 4 ? 5 : side%2==0 ? 0 : 3;
                    finishes.Add(new((byte)(c.r-shade),(byte)(c.g-shade),(byte)(c.b-shade/2),c.a));
                    return points.Count-1;
                }
                for(int side=0;side<8;side++)
                {
                    int first=points.Count;
                    for(int k=0;k<levels.Length;k++)
                    {
                        Add(k,side,side,-.5f);
                        Add(k,side,side+1,.5f);
                        if(k==0) continue;
                        int a=first+(k-1)*2;
                        triangles.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});
                    }
                }
                // Caps retain the old overall envelope and are not luminous.
                foreach(bool top in new[]{false,true})
                {
                    int row=top?levels.Length-1:0;
                    int first=points.Count;
                    for(int j=0;j<8;j++) Add(row,j,j,0);
                    for(int j=1;j<7;j++)
                        if(top) triangles.AddRange(new[]{first,first+j+1,first+j});
                        else triangles.AddRange(new[]{first,first+j,first+j+1});
                }
            }

            public void PavilionCarving()
            {
                // The seal faces the stair. Seen from behind, the same sliding
                // screen carries a moon and a cut-out pine on the silk backing.
                Vector3 At(float u,float v,float depth=0)=>new(7.625f+depth,5.034f+v,u);
                foreach(int side in Signs)
                {
                    Block(At(side*1.118f,0),new(.069f,2.93f,.113f),Walnut);
                    Block(At(side*1.053f,0),new(.048f,2.92f,.022f),Brass);
                    Block(At(0,side*1.18f),new(.072f,.149f,2.26f),Teal);
                    Block(At(0,side*1.096f),new(.059f,.019f,2.18f),Bronze);
                    for(int n=-4;n<=4;n++)
                        Block(At(n*.229f,side*1.339f),new(.057f,.18f,.035f),Cedar);
                    for(int n=-3;n<=3;n++)
                        Block(At(side*1.003f,n*.306f),new(.043f,.273f,.049f),Teal);
                }
                void Rim(float r,float w,Color32 finish)
                {
                    for(int j=0;j<48;j++)
                    {
                        float a=2*j*PI/48,b=2*(j+1)*PI/48;
                        Beam(At(r*Cos(a),r*Sin(a),.018f),At(r*Cos(b),r*Sin(b),.018f),w,w,finish);
                    }
                }
                Rim(.903f,.061f,Walnut);
                Rim(.853f,.016f,Brass);
                for(int j=0;j<16;j++)
                {
                    float a=j*PI/8;
                    Band(At(.902f*Cos(a),.902f*Sin(a),.052f),Vector3.right,.016f,.008f,Bronze);
                }
                // Pine boughs in low relief and the sun behind them.
                Band(At(-.315f,.331f,.005f),Vector3.right,.189f,.031f,Red);
                for(int j=0;j<7;j++)
                {
                    float u=.32f+.139f*Sin(j*1.46f),v=-.834f+.175f*j;
                    float t=.095f-.009f*j;
                    Rod(At(u,v),At(.32f+.139f*Sin((j+1)*1.46f),v+.175f),t*.57f,Ebony,.79f);
                    if(j<2) continue;
                    int d=j%2==0?-1:1;
                    float end=u+d*(d<0?.53f:.34f);
                    Rod(At(u,v),At(end,v+.125f),.023f,Walnut,.46f);
                    for(int k=0;k<7;k++)
                    {
                        float dx=(k-3)*.052f;
                        Beam(At(end+dx,v+.124f),At(end+dx+.038f,v+.211f-.021f*Abs(k-3)),
                            .058f,.04f,k%3==1?Jade:Teal);
                    }
                }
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

            public void LakeCoping()
            {
                // Stop at the bridge mouth. All facing stones lie on the
                // waterside of the slab and turn around its exposed corners.
                foreach(int sign in Signs)
                for(int k=0;k<3;k++)
                foreach(int bank in Signs)
                {
                    float x=bank<0?68:81;
                    float z=sign*(1.08f+(k+.5f)*.64f);
                    Block(new(x-bank*.086f,3.407f,z),new(.224f,.257f,.626f),Bed);
                    Block(new(x-bank*.069f,3.554f,z),new(.309f,.091f,.632f),Dry);
                    Block(new(x-bank*.205f,3.48f,z),new(.033f,.031f,.62f),Slate);
                }
                // The island's southwest elbow underlaps the fixed coping.
                // Scarf the footing into the return before the next bay; the
                // original paving and bridge opening stay at their dimensions.
                var socket=new Color32(95,113,105,152);
                var fractured=new Color32(109,119,108,152);
                float[] faceJoints={1.095f,1.70f,2.37f,3.062f};
                float[] returnJoints={80.94f,81.54f,82.21f,82.89f};
                for(int j=0;j<3;j++)
                {
                    float lo=faceJoints[j],hi=faceJoints[j+1];
                    float outer=80.862f+.013f*j;
                    Block(new(outer,3.299f+.007f*j,-(lo+hi)*.5f),
                        new(.224f,.255f,hi-lo-.012f),j==1?fractured:socket);
                    lo=returnJoints[j]; hi=returnJoints[j+1];
                    // Last block sinks back into the original straight bank.
                    Block(new((lo+hi)*.5f,3.304f+.004f*j,-3.062f+.037f*j),
                        new(hi-lo-.013f,.223f,.278f-.018f*j),j==1?socket:fractured);
                }
                for(int k=0;k<15;k++)
                {
                    float x=81.36f+.72f*k;
                    Block(new(x,3.41f,3.092f),new(.708f,.24f,.221f),Bed);
                    Block(new(x,3.554f,3.066f),new(.712f,.089f,.302f),Dry);
                }
            }

            public void Gallery()
            {
                // One transverse frame every 3.6 m. The post belongs to
                // the left end only, so adjacent bays never double the joint.
                const float post=-1.8f;
                Block(new(post,2.723f,0),new(.187f,.061f,1.48f),Teal);
                Block(new(post,2.686f,0),new(.151f,.019f,1.53f),Bronze);
                foreach(int side in Signs)
                {
                    float z=side*1.18f;
                    void Collar(float h,float height,float width,Color32 c) =>
                        Block(new(post,h,z),new(width,height,width),c);
                    Collar(.135f,.224f,.243f,Bed);
                    Collar(.258f,.045f,.256f,Dry);
                    Collar(.348f,.059f,.209f,Teal);
                    Collar(.682f,.202f,.211f,Teal);
                    Collar(.799f,.029f,.219f,Brass);
                    Collar(2.413f,.137f,.2f,Teal);
                    Collar(2.329f,.034f,.212f,Brass);
                    Collar(2.633f,.104f,.289f,Red);
                    foreach(float h in new[]{.69f,2.405f})
                        Band(new(post,h,z-side*.11f),Vector3.forward,.041f,.026f,Gold);
                    Block(new(post,2.656f,side*.746f),new(.238f,.084f,.279f),Red);
                    Block(new(post,2.581f,side*.797f),new(.215f,.073f,.19f),Bronze);
                    Block(new(post,2.51f,side*.896f),new(.171f,.088f,.157f),Teal);
                    Beam(new(post,2.31f,z),new(post,2.687f,side*.58f),.077f,.096f,Walnut);
                    // A rubbed cap above the fretwork, interrupted by ferrules
                    // where the stile meets the five vertical bars.
                    Block(new(0,.758f,side*1.203f),new(3.398f,.053f,.157f),Walnut);
                    Block(new(0,.784f,side*1.203f),new(3.39f,.016f,.094f),Cedar);
                    for(int k=-2;k<=2;k++)
                    {
                        float x=k*.61f;
                        Block(new(x,.606f,z),new(.081f,.062f,.123f),Teal);
                        Block(new(x,.354f,z),new(.089f,.089f,.096f),Red,Quaternion.Euler(0,0,45));
                        Band(new(x,.354f,z-side*.052f),Vector3.forward,.023f,.02f,Brass);
                    }
                    // Conceal the butt ends of the rafters with a recessed frieze.
                    Block(new(0,2.786f,z),new(3.596f,.133f,.138f),Teal);
                    Block(new(0,2.706f,z),new(3.595f,.03f,.15f),Bronze);
                    for(int k=-3;k<=3;k++)
                        Block(new(k*.446f,2.774f,z-side*.075f),new(.098f,.073f,.021f),Jade,Quaternion.Euler(0,0,45));
                }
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
