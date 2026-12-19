using System.Linq;
using NullSpace.Playtests;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // Attach the metalwork to its owner, never to a preview, collider or world-space
        // batch. In particular the two faces of a borrowed stair share the same dies.
        void FitMechanisms(C8Courtyard court)
        {
            var finish=art.Surface("GardenCraft");
            void Face(Transform part,Mesh mesh)
            {
                part.localScale=Vector3.one;
                part.GetComponent<MeshFilter>().sharedMesh=mesh;
                part.GetComponent<MeshRenderer>().sharedMaterial=finish;
            }

            var seat=Craft("Return escutcheon",j=>j.Escutcheon());
            var mark=Craft("Cinnabar tally",j=>j.Tally());
            var lights=Craft("Loan lights",j=>j.LoanLights());
            var frame=Craft("Station casing",j=>j.StationFrame());
            foreach(var panel in yard.GetComponentsInChildren<C8ReturnPanel>())
            {
                var root=panel.transform.parent.parent;
                var geometry=root.Find("Geometry");
                foreach(var child in geometry.Cast<Transform>().ToArray())
                {
                    if (child.name=="Diamond") Object.DestroyImmediate(child.gameObject);
                    else if (child.name=="Notch")
                    {
                        // Fit the seven tablets of the pavilion within the rails.
                        if (panel.window==court.pavilion)
                            child.localPosition+=Vector3.down*child.localPosition.y*.125f;
                        Face(child,mark);
                    }
                }
                Install(root,seat);
                panel.loanLights=Install(root,lights).GetComponent<MeshRenderer>();
                panel.loanLights.enabled=false;
                panel.loanLights.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if (panel.Station is not ("TerraceBridge" or "TerraceStair" or "GatePavilion"))
                    Install(root,frame,backdrop:true);
            }

            var tab=Craft("Window tally",j=>j.WindowTab());
            var pull=Craft("Sliding pull",j=>j.Pull());
            foreach (var w in yard.GetComponentsInChildren<C8Window>())
            {
                if (w==court.model) continue;
                var mount=yard.Find("Lattice_"+w.Id);
                foreach(Transform t in mount.Find("Geometry"))
                {
                    if (t.name!="Notch") continue;
                    if (w==court.moon)
                    {
                        // Three marks on either side of the spindle's two stops.
                        var pos=t.localPosition;
                        pos.y=pos.y-.25f+Sign(pos.y-.25f)*.119f;
                        t.localPosition=pos;
                    }
                    Face(t,tab);
                }
                var handle=mount.Find("Slider/SM_C8_Proxy_B02_signal");
                if (handle)
                {
                    var p=mount.InverseTransformPoint(handle.GetComponent<MeshRenderer>().bounds.center);
                    Object.DestroyImmediate(handle.gameObject);
                    Install(mount,pull,new(p.x,p.y,.104f));
                }
            }
            var collar=Craft("Open bay ferrule",j=>j.Ferrule());
            var chip=Craft("Broken step insert",j=>j.StairInsert());
            var lockPlate=Craft("Pavilion seal",j=>j.SealPlate());
            // A and B share sources, as do the two orientations of each moon stair.
            var groups=new[]{court.window,court.secondWindow,court.crossing,court.moon,court.pavilion}
                .SelectMany(w=>w.HasOptions ? w.crops : new[]{w.bridge,w.stairs})
                .SelectMany(o=>new[]{o.source,o.solid}).Distinct();
            foreach(var group in groups)
            {
                var geometry=group.transform.Find("Geometry");
                if (!geometry) continue;
                foreach(Transform t in geometry)
                {
                    if (t.name=="Notch") Face(t,collar);
                    if (t.name=="Chip") Face(t,chip);
                    if (t.name=="Seal")
                    {
                        Face(t,lockPlate);
                        t.localRotation=Quaternion.Euler(0,90,0);
                    }
                }
            }

            Face(yard.Find("NightReflection/Source_OpenStair(Clone)/Geometry/Chip"),chip);
            Face(court.moon.ring.Find("Geometry/Pointer"),Craft("Moon key",j=>j.MoonKey()));
            Install(yard,Craft("Tray latch",j=>j.TrayLatch()),new(21.38f,8.88f,21.0229f),backdrop:true);
            // The octagon is rasterised into collision. Mount the two insets at
            // the same origin, outside that hierarchy, like the tray fittings.
            Install(yard,Craft("Compass stops",j=>j.Stops()),yard.Find("Octagon").localPosition);
            Install(yard.Find("Dial"),Craft("Star dial",j=>j.StarDial()));
            var hand=court.model.axis.pointer;
            Object.DestroyImmediate(hand.Find("Geometry/Hand").gameObject);
            Object.DestroyImmediate(hand.Find("Geometry/Tip").gameObject);
            Install(hand,Craft("Garden needle",j=>j.GardenNeedle()));
            Install(scenery,Craft("Silk screen case",j=>j.ScreenCase()),new(83.6f,6.38f,0),backdrop:true);
        }

        sealed partial class GardenJoinery
        {
            static readonly Color32 Lacquer=new(202,44,24,226), Oxblood=new(102,24,18,226),
                BlackLacquer=new(33,50,48,226), Celadon=new(73,126,111,226);
            // All inlays face local -Z, with positive depth out of the timber.
            void Plate(float x,float y,float depth,float w,float h,float thickness,Color32 c,float angle=0) =>
                Block(new(x,y,-depth),new(w,h,thickness),c,Quaternion.Euler(0,0,angle));

            void Pin(float x,float y,float d,float r)
            {
                Band(new(x,y,-d),Vector3.back,r,.013f,Bronze);
                Band(new(x,y,-d-.007f),Vector3.back,r*.62f,.009f,Gold);
            }

            void Border(float w,float h,float depth,float gauge,Color32 color)
            {
                foreach(int s in Signs)
                {
                    Plate(0,h*s,depth,2*w+gauge,gauge,.014f,color);
                    Plate(w*s,0,depth,gauge,2*h-gauge,.014f,color);
                }
            }

            // Eight mitred corners on a recessed bed, with a pair of opposing
            // cloud scrolls. Keep the entire central register clear for 1–7 marks.
            public void Escutcheon()
            {
                Plate(0,0,.071f,1.095f,1.335f,.036f,Ebony);
                Plate(0,0,.092f,1.032f,1.283f,.016f,Teal);
                Border(.53f,.65f,.105f,.031f,Bronze);
                Border(.497f,.619f,.104f,.009f,Gold);
                foreach(int s in Signs)
                {
                    for(int i=0;i<7;i++)
                        Plate(s*(.149f+.051f*i),0,.101f,.043f,1.19f,.012f,BlackLacquer);
                    foreach(int t in Signs)
                    {
                        float x=.405f*s,y=.531f*t;
                        Plate(x,y,.113f,.181f,.017f,.019f,Brass);
                        Plate(x-.081f*s,y+.039f*t,.114f,.019f,.091f,.02f,Brass);
                        Plate(x,y-.087f*t,.113f,.018f,.19f,.02f,Bronze);
                        Pin(.45f*s,.574f*t,.118f,.023f);
                        Plate(.262f*s,.255f*t,.122f,.674f,.065f,.033f,Bronze,-45*s*t);
                        Plate(.262f*s,.255f*t,.141f,.676f,.012f,.008f,Gold,-45*s*t);
                    }
                    for(int k=0;k<2;k++)
                    {
                        float r=k==0?.168f:.132f;
                        Hoop(new(.302f*s,0,-.134f),r,k==0?.027f:.009f,.034f,k==0?Bronze:Gold,8);
                    }
                    Band(new(.302f*s,0,-.127f),Vector3.back,.146f,.036f,Jade);
                    Rosette(new(.302f*s,0,-.153f),Vector3.back,.108f,8);
                    Band(new(.302f*s,0,-.172f),Vector3.back,.04f,.033f,BlackLacquer);
                    foreach(int t in Signs)
                    {
                        var a=new Vector3(.303f*s,.166f*t,-.129f);
                        for(int j=1;j<=21;j++)
                        {
                            float phase=j*.311f;
                            float r=.117f-.00394f*j;
                            var b=new Vector3((.301f+Sin(phase)*r)*s,(.282f-Cos(phase)*r)*t,-.129f);
                            Rod(a,b,.0085f,Brass);
                            a=b;
                        }
                        Pin(.301f*s,.252f*t,.138f,.017f);
                    }
                }
                Plate(0,0,.135f,.249f,1.34f,.05f,Ebony);
                Border(.122f,.663f,.158f,.017f,Brass);
                Plate(0,0,.158f,.204f,1.307f,.014f,BlackLacquer);
            }

            public void LoanLights()
            {
                foreach(int s in Signs)
                {
                    var p=new Vector3(.302f*s,0,-.193f);
                    Band(p,Vector3.back,.036f,.016f,new Color32(246,153,62,230));
                    Band(p+Vector3.back*.01f,Vector3.back,.026f,.012f,new Color32(255,235,161,230));
                }
            }

            public void Tally()
            {
                Plate(0,0,.101f,.223f,.151f,.045f,Bronze);
                Plate(0,0,.124f,.204f,.135f,.016f,Gold);
                Plate(0,0,.138f,.187f,.119f,.024f,Oxblood);
                Plate(0,0,.151f,.169f,.102f,.018f,Lacquer);
                Plate(0,0,.163f,.042f,.042f,.007f,Gold,45);
                foreach(int s in Signs)
                    Plate(.054f*s,0,.162f,.034f,.007f,.005f,Brass);
            }

            public void WindowTab()
            {
                Block(Vector3.zero,new(.204f,.148f,.213f),Bronze);
                foreach(int s in Signs)
                {
                    Block(new(0,0,.111f*s),new(.197f,.132f,.021f),Gold);
                    Block(new(0,0,.128f*s),new(.181f,.113f,.023f),Lacquer);
                    Block(new(0,0,.142f*s),new(.039f,.039f,.011f),Brass,Quaternion.Euler(0,0,45));
                    Block(new(.106f*s,0,0),new(.019f,.12f,.17f),Oxblood);
                    Band(new(.117f*s,0,0),Vector3.right,.028f,.011f,Gold);
                }
            }

            public void Pull()
            {
                Block(Vector3.zero,new(.129f,.566f,.058f),BlackLacquer);
                foreach(int s in Signs)
                {
                    var basePoint=new Vector3(0,s*.216f,.05f);
                    Block(basePoint,new(.14f,.12f,.07f),Bronze);
                    Band(basePoint,Vector3.forward,.049f,.133f,Brass);
                    Block(basePoint+Vector3.forward*.073f,new(.089f,.089f,.041f),Jade,Quaternion.Euler(0,0,45));
                    Band(basePoint+Vector3.forward*.093f,Vector3.forward,.024f,.026f,Gold);
                }
                Turn(new(0,0,.108f),Vector3.up,Oxblood,1,new(-.218f,.031f),new(-.146f,.042f),new(.146f,.042f),new(.218f,.031f));
                foreach(int s in Signs)
                    Band(new(0,.142f*s,.108f),Vector3.up,.046f,.036f,Brass);
            }

            public void Ferrule()
            {
                Block(Vector3.zero,new(.243f,.234f,.243f),Lacquer);
                foreach(int s in Signs)
                {
                    Block(new(0,s*.111f,0),new(.252f,.032f,.252f),Bronze);
                    Block(new(0,s*.088f,0),new(.247f,.009f,.247f),Gold);
                }
                for(int k=0;k<4;k++)
                {
                    var spin=Quaternion.Euler(0,k*90,0);
                    var axis=spin*Vector3.back;
                    Block(.127f*axis,new(.098f,.098f,.018f),Brass,spin*Quaternion.Euler(0,0,45));
                    Block(.139f*axis,new(.074f,.074f,.013f),Teal,spin*Quaternion.Euler(0,0,45));
                    Band(axis*.149f,axis,.021f,.012f,Gold);
                    foreach(int s in Signs)
                        Band(axis*.124f+spin*Vector3.right*(s*.09f),axis,.012f,.014f,Bronze);
                }
            }

            // P8 round 3 (frame 06060): the red chip under the H corridor's posts read as a flat red box at full
            // size. A lacquered drum base in a unit cube; the chip keeps its own scale, position and red cue.
            public void PierSocket()
            {
                Block(new(0,-.43f,0),new(1,.14f,1),Slate);
                Block(new(0,-.335f,0),new(.94f,.05f,.94f),Bronze);
                Block(new(0,-.02f,0),new(.86f,.58f,.86f),Red);
                Block(new(0,.29f,0),new(.9f,.05f,.9f),Bronze);
                Block(new(0,.405f,0),new(.8f,.17f,.8f),Lacquer);
                foreach(int s in Signs)
                {
                    Block(new(s*.435f,-.02f,0),new(.02f,.2f,.2f),Brass,Quaternion.Euler(45,0,0));
                    Block(new(0,-.02f,s*.435f),new(.2f,.2f,.02f),Brass,Quaternion.Euler(0,0,45));
                }
            }

            public void StairInsert()
            {
                Block(Vector3.zero,new(.262f,.198f,.319f),Oxblood);
                Block(new(0,.084f,0),new(.26f,.035f,.315f),Lacquer);
                foreach(int s in Signs)
                {
                    Block(new(.106f*s,.097f,0),new(.016f,.013f,.315f),Brass);
                    Block(new(.106f*s,0,.158f),new(.016f,.182f,.01f),Bronze);
                }
                Rosette(new(0,.103f,0),Vector3.up,.057f,6);
            }

            public void SealPlate()
            {
                // The keeper spans three slats. The square stamp sits above the
                // round backplate, leaving the silk and its shadow visible either side.
                Plate(0,0,.026f,1.22f,.26f,.064f,Walnut);
                foreach (int s in Signs)
                {
                    Plate(0,.123f*s,.064f,1.23f,.026f,.02f,Brass);
                    Plate(.566f*s,0,.066f,.185f,.185f,.054f,Bronze,45);
                    Pin(.566f*s,0,.097f,.047f);
                }
                Band(new(0,0,-.068f),Vector3.back,.457f,.066f,Teal);
                Hoop(new(0,0,-.102f),.437f,.047f,.034f,Bronze,48);
                Hoop(new(0,0,-.118f),.447f,.009f,.01f,Gold,48);
                for (int k=0;k<32;k++)
                {
                    float a=k*PI/16;
                    Pin(.403f*Cos(a),.403f*Sin(a),.106f,.012f);
                }
                Plate(0,0,.118f,.56f,.56f,.058f,Ebony);
                Plate(0,0,.15f,.541f,.541f,.033f,Bronze);
                Plate(0,0,.173f,.509f,.509f,.028f,Oxblood);
                Plate(0,0,.189f,.479f,.479f,.018f,Lacquer);
                Border(.232f,.232f,.199f,.011f,Gold);
                foreach(int s in Signs)
                foreach(int t in Signs)
                {
                    Plate(.213f*s,.185f*t,.202f,.042f,.01f,.01f,Gold);
                    Plate(.185f*s,.209f*t,.202f,.01f,.058f,.01f,Gold);
                }
                // Cast seal-script 景, read from the stair side.
                void Stroke(float x,float y,float w,float h) => Plate(x,y,.205f,w,h,.016f,Gold);
                foreach(int s in Signs)
                {
                    Stroke(s*.109f,.124f,.021f,.121f);
                    Stroke(s*.118f,-.04f,.021f,.082f);
                    Plate(s*.103f,-.14f,.205f,.107f,.023f,.016f,Gold,35*s);
                }
                foreach(float y in new[]{.177f,.125f,.073f}) Stroke(0,y,.211f,.02f);
                Stroke(0,.057f,.025f,.028f);
                Stroke(0,.036f,.346f,.022f);
                Stroke(0,-.008f,.235f,.019f);
                Stroke(0,-.076f,.235f,.021f);
                Stroke(0,-.135f,.024f,.108f);
                Stroke(-.019f,-.182f,.058f,.019f);
            }

            public void MoonKey()
            {
                Block(Vector3.zero,new(.404f,.181f,.223f),Bronze);
                Block(new(0,0,.121f),new(.401f,.15f,.03f),BlackLacquer);
                Block(new(-.027f,0,.146f),new(.308f,.113f,.04f),Lacquer);
                Band(new(.133f,0,.142f),Vector3.forward,.104f,.073f,Brass);
                Band(new(.133f,0,.183f),Vector3.forward,.081f,.033f,Oxblood);
                Rosette(new(.133f,0,.205f),Vector3.forward,.058f,8);
                foreach(int sign in Signs)
                    Beam(new(-.168f,0,.171f),new(-.082f,.047f*sign,.171f),.022f,.019f,Gold);
            }

            public void TrayLatch()
            {
                // Match the cinnabar register on the full-size compass.
                foreach(int s in Signs)
                {
                    Block(new(.427f*s,-.052f,0),new(.012f,.055f,.411f),BlackLacquer);
                    Block(new(.434f*s,-.071f,0),new(.009f,.008f,.418f),Brass);
                    foreach(int v in Signs)
                    {
                        Block(new(.436f*s,-.049f,v*.183f),new(.013f,.063f,.048f),Bronze);
                        Band(new(.444f*s,-.052f,v*.183f),Vector3.right,.012f,.008f,Gold);
                        Block(new(.402f*s,-.035f,.207f*v),new(.064f,.071f,.015f),Brass);
                    }
                    var center=new Vector3(.437f*s,-.035f,0);
                    Band(center,Vector3.right,.048f,.01f,Brass);
                    Band(center+Vector3.right*(.008f*s),Vector3.right,.039f,.01f,Lacquer);
                    Rosette(center+Vector3.right*(.015f*s),Vector3.right*s,.029f,8);
                }
            }

            public void Stops()
            {
                // Radial alignment marks sit outside the view through the octagon.
                foreach(int s in Signs)
                {
                    float x=1.56f*s;
                    Plate(x,0,.221f,.193f,.288f,.035f,Bronze);
                    Plate(x,0,.245f,.164f,.254f,.022f,BlackLacquer);
                    Plate(x,0,.264f,.107f,.107f,.018f,Brass,45);
                    Plate(x,0,.277f,.083f,.083f,.015f,Lacquer,45);
                    Pin(x,0,.289f,.021f);
                    foreach(int v in Signs) Pin(x,.102f*v,.258f,.012f);
                }
            }

            public void StarDial()
            {
                // Stationary lunar scale. The hand and hub are on Index, below.
                Band(new(0,0,-.147f),Vector3.back,.609f,.054f,BlackLacquer);
                Hoop(new(0,0,-.185f),.577f,.027f,.019f,Bronze,64);
                Hoop(new(0,0,-.184f),.452f,.012f,.015f,Brass,64);
                Hoop(new(0,0,-.186f),.214f,.014f,.017f,Bronze,48);
                for(int k=0;k<48;k++)
                {
                    float a=k*PI/24;
                    var radial=new Vector3(Cos(a),Sin(a),0);
                    var rot=Quaternion.Euler(0,0,7.5f*k);
                    Block(radial*.514f+Vector3.back*.19f,
                        new(k%4==0?.084f:.036f,k%4==0?.018f:.011f,.016f),k%4==0?Gold:Brass,rot);
                    if (k%3!=0) continue;
                    var p=radial*.394f+Vector3.back*.188f;
                    var q=radial*.206f+Vector3.back*.188f;
                    var v=rot*Vector3.up*.051f;
                    foreach(int s in Signs)
                    {
                        Rod(p,(p+q)*.5f+v*s,.009f,Brass);
                        Rod(q,(p+q)*.5f+v*s,.009f,Bronze);
                    }
                    Band(p,Vector3.back,.019f,.017f,k%6==0?Paper:Gold);
                }
                foreach(int x in Signs)
                foreach(int y in Signs)
                {
                    float u=.687f*x,v=.793f*y;
                    Plate(u,v,.143f,.174f,.174f,.035f,BlackLacquer,45);
                    Rosette(new(u,v,-.167f),Vector3.back,.084f,8);
                }
            }

            public void GardenNeedle()
            {
                Plate(0,.196f,.018f,.105f,.892f,.079f,Bronze);
                Plate(0,.225f,.065f,.072f,.833f,.033f,Lacquer);
                Plate(0,.308f,.083f,.011f,.446f,.011f,Gold);
                Band(new(0,-.211f,-.064f),Vector3.back,.085f,.062f,Brass);
                Band(new(0,-.211f,-.099f),Vector3.back,.062f,.029f,Jade);
                Pin(0,-.211f,.121f,.024f);
                Band(new(0,0,-.082f),Vector3.back,.155f,.085f,Bronze);
                Band(new(0,0,-.131f),Vector3.back,.128f,.036f,BlackLacquer);
                Rosette(new(0,0,-.164f),Vector3.back,.103f,8);
                Plate(0,.62f,.041f,.248f,.248f,.074f,Gold,45);
                Plate(0,.62f,.084f,.208f,.208f,.038f,Oxblood,45);
                Plate(0,.62f,.113f,.151f,.151f,.03f,Paper,45);
                Pin(0,.62f,.135f,.03f);
            }

            public void ScreenCase()
            {
                foreach(int s in Signs)
                {
                    Block(new(0,0,s*1.302f),new(.532f,5.433f,.133f),Walnut);
                    Block(new(0,-2.557f,s*1.22f),new(.776f,.446f,.346f),Slate);
                    Block(new(0,-2.323f,s*1.22f),new(.678f,.066f,.287f),Brass);
                    Block(new(0,2.617f*s,0),new(.518f,.132f,2.691f),Walnut);
                    foreach(int t in Signs)
                    {
                        Block(new(.24f*t,0,s*1.138f),new(.035f,4.88f,.045f),Bronze);
                        Block(new(.242f*t,s*2.41f,0),new(.035f,.042f,2.293f),Bronze);
                        for(int i=-2;i<=2;i++)
                            Band(new(.274f*t,i*1.095f,s*1.305f),Vector3.right,.036f,.031f,Gold);
                        foreach(int end in Signs)
                        {
                            Block(new(.269f*t,2.51f*end,1.28f*s),new(.047f,.246f,.173f),Bronze);
                            Block(new(.269f*t,2.55f*end,1.147f*s),new(.056f,.098f,.29f),Brass);
                            Rosette(new(.301f*t,2.503f*end,s*1.254f),Vector3.right*t,.068f,6);
                        }
                    }
                }
                Block(new(0,2.744f,0),new(.62f,.071f,2.864f),Teal);
                Block(new(0,2.796f,0),new(.63f,.036f,2.9f),Brass);
                Block(new(0,-2.682f,0),new(.73f,.18f,2.801f),Slate);
            }
        }
    }
}
