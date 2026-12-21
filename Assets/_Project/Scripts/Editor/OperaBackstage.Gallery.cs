using System.Linq;
using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static partial class OperaBackstage
    {
        static Transform Block(Transform root, string name, Vector3 position, Vector3 size, Material material, bool solid = false)
        {
            var part = Part(root, name, PrimitiveType.Cube, position, size, material);
            if (solid) part.gameObject.AddComponent<BoxCollider>();
            return part;
        }

        static void BuildChandelier(LevelBuildContext ctx, Material side13)
        {
            const string roomId = "Room_STALLS";
            var rig = Mount(ctx.Rooms[roomId], "ChandelierGallery", new Vector3(3.3f, 0f, -9.8f));
            var iron = TheatreMaterial("ScenicIron");
            var brass = TheatreMaterial("Gold");
            var wood = TheatreMaterial("StageWood");
            const float height = 7.1f;
            var footboard = Mount(rig, "ChandelierFootboard", Vector3.zero);
            var lift = footboard.gameObject.AddComponent<MovingPlatform>();
            var spec = new PlatformLayout {
                id = "StallsChandelier", center = rig.localPosition + Vector3.up * .005f,
                size = new Vector3(1.75f,.14f,1.65f), stops = new List<float> { 0f, height },
                initialStop = 1, speed = 2f
            };
            ctx.Graph.AddScenePlatform(roomId,spec);
            lift.Box.size = spec.size;
            lift.GetComponent<Rigidbody>().isKinematic = true;
            lift.Configure(spec.id,roomId,spec.center-rig.localPosition + Vector3.up*(spec.size.y/2),
                Vector3.up,spec.stops,spec.initialStop,spec.speed,null);
            Block(footboard, "Tread", Vector3.zero, lift.Box.size, wood);
            Block(footboard, "Brass nosing", new Vector3(0,.065f,.78f), new Vector3(1.746f,.018f,.07f), brass); // ends inside the tread's
            Block(footboard, "Lamp bracket", new Vector3(1.05f,0,0), new Vector3(.85f,.13f,.25f), iron);
            // Keep the shoe above the bottom stop. The outer rails carry the
            // cantilever back into the wood without obstructing the rider.
            foreach (int side in new[] { -1, 1 })
            {
                Block(footboard, "Apron", new Vector3(0,-.015f,side*.821f), new Vector3(1.76f,.112f,.039f), iron);
                Block(footboard, "Bead", new Vector3(0,-.042f,side*.843f), new Vector3(1.744f,.015f,.013f), brass);
                Block(footboard, "Cleat", new Vector3(side*.864f,-.012f,0), new Vector3(.044f,.104f,1.625f), iron);
                var brace = Block(footboard, "Cantilever", new Vector3(1.138f,-.011f,side*.39f),
                    new Vector3(.844f,.115f,.061f), iron);
                brace.localRotation = Quaternion.Euler(0,side*46,0);
                foreach (float z in new[] { -.732f, -.45f, .45f, .732f })
                    Part(footboard, "Stud", PrimitiveType.Cylinder, new Vector3(side*.889f,-.009f,z),
                        new Vector3(.041f,.009f,.041f), brass).localRotation = Quaternion.Euler(0,0,90);
            }
            var chandelier = C7OperaDressing.SpawnProp("Chandelier", footboard).transform;
            chandelier.localScale = Vector3.one * .69f;
            chandelier.localPosition = new Vector3(1.65f,.84f,0);
            var crown = Mount(footboard, "Chain fastening", new Vector3(1.65f,2.55f,0));
            var pulley = Mount(rig, "Head pulley", new Vector3(1.65f,11.25f,0));
            Part(pulley, "Wheel", PrimitiveType.Sphere, Vector3.zero, new Vector3(.26f,.26f,.14f), brass);
            var cable = Block(rig, "Suspension cable", Vector3.zero, new Vector3(.035f,1,.035f), iron);
            var handle = Handle(footboard,"RiderPull",new Vector3(.69f,.98f,-.2f),lift,-1);
            handle.AttachCable(cable,pulley,crown);
            // The independent calls keep both ends usable after a fall or a checkpoint restore.
            var stallsCall = Handle(rig,"StallsCall",new Vector3(-1.28f,1.12f,-.23f),lift,0).transform;
            // review 2026-12-21: the stalls' call stood 8 cm off the carpet, a bare rod with a ball (through door 104 it
            // read as a stray slanted pole); a cast-iron foot and a brass collar stand it on the floor
            Part(stallsCall,"Cast foot",PrimitiveType.Cylinder,new Vector3(0,-1.12f+.017f,.07f),new Vector3(.22f,.015f,.22f),iron);
            Part(stallsCall,"Foot collar",PrimitiveType.Cylinder,new Vector3(0,-1.12f+.029f+.03f,.07f),new Vector3(.085f,.03f,.085f),brass);
            Handle(rig,"GalleryCall",new Vector3(-.76f,height+1.23f,1.48f),lift,1);
            float deckY = height + .075f;
            // Keep the original walk's collision and riding surface. The
            // fixed service bridge is narrow timber tread over iron, not a
            // single scenic board. Thin drainage joints break its underside
            // into real openings without implying a gap a foot can enter.
            var walk = Block(rig,"GalleryWalk",new Vector3(0,deckY,2.86f),new Vector3(1.75f,.14f,4.04f),wood,true);
            walk.GetComponent<MeshRenderer>().enabled = false;
            const int treads = 19;
            const float span = 4.04f, joint = .023f;
            const float treadPitch = span/treads;
            for (int i=0;i<treads;i++)
            {
                float z = .84f + treadPitch * (i + .5f);
                string label = $"Gallery tread {i+1:D2}";
                Block(rig,label,new Vector3(0,deckY+.025f,z),
                    new Vector3(1.716f,.09f,treadPitch-joint),wood);
            }
            foreach (float z in new[] { .845f,4.875f })
                Block(rig,"Gallery landing shoe",new Vector3(0,deckY+.038f,z),
                    new Vector3(1.733f,.064f,.009f),iron);
            // The fixed walk stays behind when the footboard descends. Keep
            // the last stretcher clear of the moving platform at the top stop.
            for (int bay = 0; bay < 4; bay++)
            {
                float z = 1.015f + bay*1.219f;
                Block(rig,"Stretcher",new Vector3(0,deckY-.106f,z),new Vector3(1.685f,.096f,.089f),iron);
                if (bay == 3) continue;
                Block(rig,"Diagonal tie",new Vector3(0,deckY-.093f,z+.608f),
                    new Vector3(1.94f,.064f,.06f),iron).localRotation = Quaternion.Euler(0,bay%2==0 ? 38 : -38,0);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .84f;
                Block(rig,"Stringer",new Vector3(x,deckY-.088f,2.86f),new Vector3(.089f,.18f,4.024f),iron);
                Block(rig,"Lower flange",new Vector3(x,deckY-.177f,2.86f),new Vector3(.112f,.021f,4.032f),iron);
                for (int i = 0; i < 4; i++)
                    Block(rig,"Baluster",new Vector3(x,deckY+.58f,.96f+i*1.26f),new Vector3(.055f,1.02f,.055f),iron);
                Block(rig,"Guard",new Vector3(x,deckY+.58f,2.86f),new Vector3(.045f,.055f,4.02f),brass,true);
                Block(rig,"Handrail",new Vector3(x,deckY+1.07f,2.86f),new Vector3(.075f,.07f,4.02f),brass,true);
            }
            Block(rig,"End rail",new Vector3(0,deckY+1.07f,4.84f),new Vector3(1.75f,.075f,.075f),brass,true);
            // the iron bar is drawn 2 mm thinner than the brass guards it crosses (their tops / bottoms were one plane);
            // its collider keeps the full 55 mm
            Transform endGuard = Block(rig,"End guard",new Vector3(0,deckY+.58f,4.84f),new Vector3(1.75f,.051f,.055f),iron,true);
            endGuard.GetComponent<BoxCollider>().size = new Vector3(1f, .055f / .051f, 1f);
            // A gilded ceiling medallion faces the viewer at the far end of the gallery.
            var rose = Mount(rig,"CeilingRose",new Vector3(0,10.9f,4.28f));
            rose.localRotation = Quaternion.Euler(-72f,0,0);
            // Close to, the painting has what the dome above lacks: the house in plan, with a thirteenth box.
            Side13(rose, "DomeFrame", Vector3.zero, side13).name = "Gilt moulding";
            var fresco = Mount(rose, "DomeFresco", new Vector3(0, 0, -.048f));
            fresco.localRotation = Quaternion.Euler(90f, 0, 0); // up = into the ceiling, as the old disc
            var painting = Side13(rose, "DomeFresco", Vector3.zero, Fresco13Material());
            painting.name = "Painting";
            painting.SetParent(fresco, true);
            PoolOfLight(rig,"Gallery work light",new Vector3(-.52f,9.1f,3.1f),4.5f,3f);
        }

        static OperaChandelierControl Handle(Transform root, string name, Vector3 position, MovingPlatform platform, int stop)
        {
            var brass = TheatreMaterial("Gold");
            var basePoint = Mount(root,name,position);
            Block(basePoint,"Stanchion",new Vector3(0,-.52f,.07f),new Vector3(.055f,1.04f,.06f),TheatreMaterial("ScenicIron"));
            Part(basePoint,"Brass grip",PrimitiveType.Sphere,Vector3.zero,new Vector3(.16f,.22f,.14f),brass);
            basePoint.gameObject.AddComponent<BoxCollider>().size = new Vector3(.24f,.3f,.24f);
            var control = basePoint.gameObject.AddComponent<OperaChandelierControl>();
            control.Configure(platform,stop);
            return control;
        }

        static void PoolOfLight(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var lamp = Mount(parent,name,position).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f,.82f,.62f);
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
        }

        static void BuildDressingRoom(Transform room)
        {
            var nook = Mount(room,"DressingRoom",new Vector3(-1.94f,0,2.48f));
            var wood = TheatreMaterial("ScenicTimber");
            // The carved stiles live in the room shell. Leave the old screen boxes
            // in place for collision, with the finer fabric stretched between them.
            var fabric = new Material(TheatreMaterial("BoxSeatVelvet")) { name = "Dressing room velvet" };
            fabric.SetColor("_BaseColor",new Color(.64f,.46f,.44f));
            var velvet = OperaStageFinish.Asset("ScreenVelvet",fabric);
            var gilt = TheatreMaterial("Gold");
            var plaster = TheatreMaterial("Ivory");
            // A break in the east partition faces the right-wing passage.
            void Screen(string name, Vector3 pos, Vector3 size)
            {
                var wall = Block(nook,name,pos,size,velvet,true);
                if (!OperaLevelStyle.IsCompiled(room)) return;
                wall.GetComponent<MeshRenderer>().enabled = false;
                var panel = size - new Vector3(.008f,0,.008f);
                panel.y = 1.92f;
                if (name == "East screen")
                {
                    panel.z = 1.445f;
                    pos.z -= .089f;
                }
                else panel.x = 1.744f;
                pos.y = 1.26f;
                Block(nook,name+" fabric",pos,panel,velvet);
            }
            Screen("South screen",new Vector3(0,1.15f,-1.6f),new Vector3(1.86f,2.3f,.10f));
            Screen("East screen",new Vector3(.90f,1.15f,1.11f),new Vector3(.10f,2.3f,1.74f));
            Block(nook,"Lintel",new Vector3(.90f,2.218f,-.68f),new Vector3(.12f,.156f,1.84f),wood);
            Screen("Mirror wall",new Vector3(0,1.15f,1.96f),new Vector3(1.86f,2.3f,.12f));
            Block(nook,"Carpet",new Vector3(0,.012f,.12f),new Vector3(1.77f,.016f,3.36f),TheatreMaterial("Curtain"));
            Block(nook,"Dressing table",new Vector3(0,.85f,1.55f),new Vector3(1.72f,.11f,.67f),wood,true);
            foreach (float x in new[]{-.73f,.73f})
                Block(nook,"Table leg",new Vector3(x,.41f,1.56f),new Vector3(.09f,.82f,.28f),wood);
            Block(nook,"Inlaid edge",new Vector3(0,.85f,1.21f),new Vector3(1.73f,.023f,.018f),gilt);
            var mirror = C7OperaDressing.SpawnProp("VanityMirror",nook).transform;
            mirror.localPosition = new Vector3(-.13f,.92f,1.82f);
            var renderers = mirror.GetComponentsInChildren<MeshRenderer>();
            var pane = renderers.Single(r => r.name == "Mirror");
            pane.sharedMaterial = TheatreMaterial("VanityMirrorPane");
            C7OperaReferenceBuilder.ConfigureVanityMirror(pane);
            var lamps = renderers.Where(r => r.name.StartsWith("Vanity_Bulb_")).OrderBy(r => r.name).ToArray();
            var dark = TheatreMaterial("StreetDarkGlass");
            foreach (var bulb in lamps) bulb.sharedMaterial = dark;
            // Downstage, a Colombina on the tray faces up. The head and its two eye openings face the doorway.
            var tray = Mount(nook,"MaskTray",new Vector3(-.47f,.95f,1.37f));
            Part(tray,"Velvet cushion",PrimitiveType.Sphere,new Vector3(0,-.025f,0),new Vector3(.49f,.055f,.28f),velvet);
            var mask = C7OperaDressing.SpawnProp("Item_Mask",nook).transform;
            mask.localPosition = tray.localPosition + Vector3.up * .036f;
            mask.localRotation = Quaternion.Euler(65f,0,-9f);
            mask.localScale = Vector3.one * 1.1f;
            float xBust = .54f;
            Part(nook,"Bust base",PrimitiveType.Cylinder,new Vector3(xBust,.94f,1.54f),new Vector3(.39f,.036f,.27f),wood);
            Part(nook,"Shoulders",PrimitiveType.Sphere,new Vector3(xBust,1.07f,1.54f),new Vector3(.38f,.20f,.19f),plaster);
            Part(nook,"Neck",PrimitiveType.Sphere,new Vector3(xBust,1.17f,1.53f),new Vector3(.115f,.20f,.12f),plaster);
            Part(nook,"Head",PrimitiveType.Sphere,new Vector3(xBust,1.32f,1.53f),new Vector3(.204f,.282f,.17f),plaster);
            var stand = Mount(nook,"MaskOnBust",new Vector3(xBust,1.303f,1.442f));
            tray.gameObject.AddComponent<BoxCollider>().size = new Vector3(.43f,.18f,.29f);
            int[] arch = { 3, 4, 10, 11, 12, 9, 8 };
            tray.gameObject.AddComponent<OperaDressingMask>().Configure(mask,stand,
                arch.Select(index => (Renderer)lamps[index]).ToArray(),TheatreMaterial("ChandelierFlame"));
            PoolOfLight(nook,"Dressing lamp",new Vector3(-.25f,2.1f,.7f),3.2f,2.15f);
        }
    }
}
