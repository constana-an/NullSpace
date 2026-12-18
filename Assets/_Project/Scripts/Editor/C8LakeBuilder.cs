using NullSpace.Playtests;
using UnityEngine;
using static NullSpace.Core.NullSpacePalette;
using Object = UnityEngine.Object;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        Material indigo, amber, moonlight;

        void BuildLake(C8Courtyard court, Camera camera)
        {
            indigo = Tone("Indigo",NavyViolet,true);
            amber = Tone("Amber",Color.Lerp(Peach,Ivory,.5f),true);
            moonlight = Tone("Moon",Ivory,true);
            var t = court.trial;
            var input = court.window.input;
            BoxCollider Slab(string name,float lo,float hi,float y,float width,float z=0,Material finish=null)
                => Box(yard,name,new((lo+hi)/2,y-.18f,z),new(hi-lo,.36f,width),finish ? finish : floor);
            t.lakeBank = Slab("LakeBank",63.5f,68,3.6f,6);
            t.island = Slab("Island",81,91.8f,3.6f,6);
            t.terrace = Slab("Terrace",91.8f,99,7.2f,6);
            t.upper = Slab("Upper",103.8f,106.5f,10.8f,3);
            t.hall = Slab("Hall",106.5f,113,10.8f,3);
            t.nightPath = Slab("NightPath",64,67,3.6f,8,7,ink);
            t.nightCourt = Slab("NightCourt",64,79,3.6f,6,14,indigo);
            Box(yard,"House",new(95.4f,3.26f,0),new(7.2f,7.1f,6),stone);
            Box(yard,"StairStop",new(83.6f,6.3f,0),new(.46f,6,2.7f),stone);
            Box(yard,"Cap",new(83.6f,9.34f,0),new(.82f,.18f,3),ink);
            for (int i=-2;i<=2;i++)
                Box(yard,"Shadow",new(83.86f,6.25f,i*.48f),new(.07f,5.6f,.06f),ink,false);
            // The screen cuts only the reversed flight. Either side remains walkable.
            foreach (int sign in new[]{-1,1})
            {
                Box(yard,"ScreenMark",new(83.6f,5.04f,sign*1.36f),new(.47f,2.6f,.04f),wood,false);
                Box(yard,"Pylon",new(92.18f,3.4f,sign*1.2f),new(.48f,7.4f,.48f),ink);
            }
            Lamp(yard,new(92.18f,8.32f,1.2f),0);
            Lamp(yard,new(92.18f,8.32f,-1.2f),0);
            void Remote(string station,C8Window w,float x,float h,float z)
            {
                var mount = Group(station,yard);
                mount.position = new(x,h+1.3f,z);
                ReturnPanel(mount,w,0);
            }
            var e = court.crossing = FlowerWindow("E",66.5f,-2.85f,new(68,3.6f,0),input,camera);
            var f = court.moon = FlowerWindow("F",86,-2.85f,new(87,3.6f,0),input,camera);
            var g = court.pavilion = FlowerWindow("G",97.5f,-2.85f,new(99,7.2f,0),input,camera);
            Remote("IslandPanel",e,85.75f,3.6f,2.92f);
            Remote("TerraceBridge",e,93.6f,7.2f,2.92f);
            Remote("TerraceStair",f,95.1f,7.2f,2.92f);
            Remote("GatePavilion",g,105,10.8f,1.4f);

            e.stairs = MakeOption(e,"LakeSteps",new(62,3.6f,-10),data.run,Stairs);
            e.bridge = MakeOption(e,"LakeBridge",new(68,3.6f,-10),data.span,Bridge);
            Box(yard,"WestShore",new(71,1.1f,-10),new(21,5,4),stone,false);
            e.overview.transform.rotation = Quaternion.Euler(42,0,0);
            e.overview.transform.position = new Vector3(73,4.8f,-5)-e.overview.transform.forward*35;

            var night = MakeOption(f,"OpenStair",new(71,3.6f,12),data.run,root=>{
                Stairs(root);
                Lamp(root,new(4.49f,4.72f,-.96f),17);
            });
            var day = MakeOption(f,"FoldedStair",new(84,3.6f,-10),data.run,root=>{
                for (int i=0;i<9;i++)
                    Box(root,"Fold",new(.14f+i*.27f,.21f,0),new(.22f,.42f,1.5f),i%2==0?stone:wood);
                Lamp(root,new(2.25f,1.2f,-.96f),17);
            });
            Box(yard,"DayWall",new(86,1,-10),new(6,5.2f,3),stone,false);
            C8Window.Option Turn(C8Window.Option original)
            {
                var copy = CopyOption(f,original);
                copy.solid.transform.localRotation = copy.preview.transform.localRotation = Quaternion.Euler(0,180,0);
                return copy;
            }
            f.first = Piece.DayBack;
            f.crops = new[]{Turn(day),day,Turn(night),night};
            Detail(f,new(85.7f,5.2f,0),10);
            f.ring = Ring("MoonDial",new(86,5,-2.7f),1.13f,wood);
            Box(f.ring,"Pointer",new(.98f,0,0),new(.43f,.15f,.14f),accent,false);
            f.ring.localRotation = Quaternion.Euler(0,0,180);

            g.first = Piece.Pavilion;
            g.crops = new[]{MakeOption(g,"Pavilion",new(98,7.2f,-13),8,Pavilion)};
            Box(yard,"PavilionBase",new(102,3.35f,-13),new(9,7.7f,5),stone,false);
            Detail(g,new(102,10.2f,0),9);
            g.overview.transform.rotation=Quaternion.Euler(16,39,0);
            g.overview.transform.position=new Vector3(102,10.2f,0)-g.overview.transform.forward*38;
            g.overview.nearClipPlane=31;
            PineGate();
            MirrorGarden(night.source.transform);
        }

        void Detail(C8Window w,Vector3 aim,float size)
        {
            var view = w.overview;
            view.transform.rotation = Quaternion.Euler(24,-17,0);
            view.transform.position = aim-view.transform.forward*38;
            view.orthographicSize = size*.65f;
            var inset = w.detail = Group("SourceView_"+w.Id,yard).gameObject.AddComponent<Camera>();
            inset.enabled = false;
            inset.clearFlags = CameraClearFlags.SolidColor;
            inset.backgroundColor = view.backgroundColor;
            inset.orthographic = true;
            inset.rect = new Rect(.02f,.53f,.265f,.33f);
            inset.depth = view.depth+1;
            inset.nearClipPlane=11;
            inset.farClipPlane=21;
            inset.transform.rotation = Quaternion.Euler(18,0,0);
            foreach (var option in w.crops)
            {
                option.width = w.Dial ? 3.2f : 4.8f;
                option.focalPoint = option.source.transform.position + (w.Dial ? new Vector3(2.4f,2,0) : new Vector3(4,3,0));
            }
        }

        Transform Ring(string name,Vector3 center,float radius,Material mat)
        {
            var ring = Group(name,yard);
            ring.position = center;
            const int n=36;
            for (int i=0;i<n;i++)
            {
                float a = i*360f/n;
                Vector3 p = Quaternion.Euler(0,0,a)*Vector3.right*radius;
                Box(ring,"Segment",p,new(.12f,radius*.18f,.14f),mat,false,a);
            }
            return ring;
        }

        void Lamp(Transform parent,Vector3 center,float angle)
        {
            var lamp = Group("LeaningLantern",parent);
            lamp.localPosition = center;
            lamp.localRotation = Quaternion.Euler(0,0,angle);
            Box(lamp,"Stem",new(0,-.69f,0),new(.068f,1.37f,.068f),ink,false);
            Box(lamp,"Light",Vector3.zero,new(.32f,.52f,.32f),amber,false);
            foreach (int sign in new[]{-1,1})
                Box(lamp,"Rim",new(0,.29f*sign,0),new(.41f,.07f,.41f),accent,false);
        }

        void Pavilion(Transform root)
        {
            Stairs(root);
            foreach (int side in new[]{-1,1})
            {
                Box(root,"Column",new(4.59f,4.8f,side*1.08f),new(.17f,3.42f,.17f),accent);
                Box(root,"Rafter",new(5,6.4f,side*1.15f),new(6,.24f,.34f),ink);
                Lamp(root,new(4.57f,5.86f,side*1.08f),0);
            }
            Box(root,"Roof",new(5,6.71f,0),new(6.45f,.36f,3.38f),ink);
            Box(root,"Ridge",new(5,7.04f,0),new(5.68f,.38f,2.16f),jade);
            // The hanging panel overlaps the jambs, the sill and the lintel.
            Box(root,"HangingPanel",new(7.43f,4.99f,0),new(.34f,3.12f,3.18f),wood);
            for (int i=-5;i<=5;i++)
                Box(root,"Slat",new(7.24f,4.99f,i*.26f),new(.07f,3,.05f),ink,false);
            Box(root,"Seal",new(7.19f,5.1f,0),new(.07f,.54f,.54f),accent,false);
        }

        void PineGate()
        {
            // The passage is physically bounded on both sides, including above the return panel.
            foreach (int sign in new[]{-1,1})
            {
                if (Garden && sign>0)
                {
                    Box(yard,"Cheek",new(108.05f,12.49f,1.62f),new(3.5f,3.94f,.24f),stone);
                    Box(yard,"Cheek",new(112.6f,12.49f,1.62f),new(.8f,3.94f,.24f),stone);
                }
                else Box(yard,"Cheek",new(109.65f,12.49f,sign*1.62f),new(6.7f,3.94f,.24f),stone);
                Box(yard,"Parapet",new(105.05f,11.05f,sign*1.62f),new(2.5f,1.06f,.24f),stone);
                Box(yard,"Rail",new(105.05f,11.61f,sign*1.62f),new(2.5f,.12f,.26f),ink);
                for (int i=0;i<4;i++)
                    Box(yard,"Lattice",new(103.86f+.72f*i,12.64f,sign*1.62f),new(.08f,2.2f,.16f),ink);
                Box(yard,"Jamb",new(106.5f,12.2f,sign*1.32f),new(.48f,2.8f,.36f),ink);
                for (int i=0;i<(Garden && sign>0 ? 2 : 4);i++)
                    Box(yard,"GalleryRib",new(107.8f+i*1.47f,12.2f,sign*1.43f),new(.13f,2.8f,.12f),ink,false);
            }
            Box(yard,"Soffit",new(108.4f,13.93f,0),new(9.2f,.5f,3.26f),ink);
            if (Campaign) BankRail(new(113.04f,10.8f,0),3,90);
            else Box(yard,"EndGlass",new(113,12.29f,0),new(.12f,3.1f,3),null);
            Ring("GalleryMoon",new(106.21f,12.15f,0),1.37f,wood).rotation=Quaternion.Euler(0,90,0);
            var pine=Group("BentPine",yard);
            pine.position=new(115,10.46f,0);
            pine.rotation=Quaternion.Euler(0,90,0);
            Box(pine,"Trunk",new(-.43f,1.45f,0),new(.22f,4.3f,.27f),ink,false,24);
            for (int i=0;i<5;i++)
            {
                float x=(i%2==0 ? 1 : -1)*(.85f+i*.13f)-i*.12f;
                Box(pine,"Limb",new(x*.5f,1.37f+.48f*i,0),new(2,.08f,.15f),ink,false,x>0 ? 17 : -17);
                Box(pine,"Crown",new(x,1.8f+.48f*i,0),new(1.67f,.36f,.64f),i%2==0 ? jade : moss,false);
            }
            // A low bough seen through the round opening before the borrowed screen covers it.
            var bough=Group("Overhang",yard);
            bough.position=new(107.8f,13,0);
            bough.rotation=Quaternion.Euler(0,90,0);
            Box(bough,"Limb",new(-.48f,-.34f,0),new(2.9f,.12f,.12f),ink,false,23);
            Box(bough,"Twig",new(-.29f,-.02f,0),new(.9f,.085f,.14f),ink,false,-34);
            Box(bough,"Needles",new(.57f,.17f,0),new(1.05f,.31f,.44f),jade,false);
            Box(bough,"Needles",new(-.63f,.23f,0),new(.87f,.24f,.45f),moss,false);
            Box(yard,"Rock",new(115,8.4f,0),new(4,4.2f,4.5f),stone,false);
        }

        void MirrorGarden(Transform stair)
        {
            // Mirror the immutable night source across the lake plane. No reflected collider is live.
            const float level = 3.35f;
            var court=Group("NightGarden",yard);
            Box(court,"NightSky",new(72,8,17.3f),new(20,12,.36f),indigo);
            Box(court,"Moon",new(73,9.6f,16.9f),new(2.46f,2.46f,.2f),moonlight,false,45);
            Box(court,"LitLanding",new(76.7f,7.03f,12),new(1.8f,.34f,2.1f),wood);
            foreach (int sign in new[]{-1,1})
            {
                Box(court,"Post",new(76.7f+sign*.75f,7.98f,12.96f),new(.16f,2.2f,.16f),accent);
                Lamp(court,new(76.7f+sign*.62f,8.55f,12.6f),0);
            }
            Box(court,"Roof",new(76.7f,9.2f,12),new(3,.29f,2.82f),ink);
            for (int i=0;i<6;i++) Lamp(court,new(64.22f,4.64f,3.54f+i*1.29f),0);
            var reflection=Group("NightReflection",yard);
            reflection.position=Vector3.up*(level*2);
            reflection.localScale=new(1,-1,1);
            foreach (var source in new[]{court,stair})
            {
                var replica=Object.Instantiate(source,reflection,false);
                foreach (var shape in replica.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(shape);
            }
            // A reflected arch below the span. The deck itself cuts across the sightline.
            var arch=Ring("ReflectedArch",new(74.4f,1.66f,0),1.36f,wood);
            arch.rotation=Quaternion.Euler(0,90,0);
            arch.SetParent(reflection,true);
            Box(reflection,"ArchBacking",new(74.25f,5.04f,0),new(.13f,3.23f,3.72f),indigo,false);
            foreach (int sign in new[]{-1,1})
                Lamp(reflection,new(74.6f,5.65f,sign*1.62f),0);
            // From the island the view down through the clear lake reaches x 30: past the old 34 m bed it
            // showed open sky, cut into steps by the submerged rock (playtest 2026-12-18). Render-only.
            Box(yard,"LakeBed",new(66,-8.1f,1),new(76,.16f,70),indigo,false);
            for (int i=0;i<45;i++)
                Box(yard,"Glint",new(68.3f+(i*17%38)*.32f,level,(i*23%41)*.46f-8),new(.62f+i%4*.3f,.014f,.043f),i%3==0?wood:stone,false);
        }
    }
}
