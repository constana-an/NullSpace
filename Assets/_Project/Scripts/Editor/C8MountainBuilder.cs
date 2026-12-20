using System.IO;
using NullSpace.Playtests;
using UnityEngine;
using static NullSpace.Core.NullSpacePalette;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        Material jade, moss;
        MountainLayout ScaleData => (MountainLayout)data;

        void BuildMountain(C8Courtyard court, Camera camera)
        {
            if (ScaleData.frameWidths == null || ScaleData.frameWidths.Length != 3 ||
                !(ScaleData.landingWidth > 0 && ScaleData.frameWidths[0] > ScaleData.frameWidths[1] &&
                  ScaleData.frameWidths[1] > ScaleData.frameWidths[2] && ScaleData.frameWidths[2] > 0))
                throw new InvalidDataException("Invalid mountain framing widths");
            jade = Tone("Jade",new Color(.23f,.47f,.39f),true);
            moss = Tone("Reed",new Color(.64f,.78f,.47f),true);
            var trial = court.trial;
            float h = data.rise;
            float end = data.secondLanding.x + data.run;
            const float first = 28, cliff = 38, last = 42, gate = 58.5f;
            BoxCollider Slab(string name,float lo,float hi) =>
                Box(yard,name,new((lo+hi)/2,h-.16f,0),new(hi-lo,.32f,6),floor);
            trial.platform = Slab("Bamboo",end,first);
            // Playtest 2026-12-19: the terrace was a 0.32 m slab over a hollow the art closes on every side. Leaving
            // B's stairs at an angle reached the lower court beside them and walked in under the slab, and the walk
            // drawn along the north court wall (3.44, to z 5.33) had no floor. Fill both without drawing anything.
            const float north = 5.33f, south = -3.2f, walk = 3.44f;
            Box(yard,"BambooBody",new((end+first)/2,(h-.32f)/2,(north+south)/2),new(first-end,h-.32f,north-south),null);
            Box(yard,"BambooNorthWalk",new((end+first)/2,(h-.32f+walk)/2,(north+3)/2),new(first-end,walk-h+.32f,north-3),null);
            trial.cliff = Slab("Cliff",cliff,last);
            court.gallery = Slab("Gate",gate,gate+5);
            Box(yard,"Quay",new(29.15f,.6f,1),new(.3f,5.2f,8),stone);
            Box(yard,"Pool",new(47,-1.1f,0),new(36,.1f,19),water,false);
            if (!Lake) Box(yard,"FarWall",new(gate+5,3.5f,0),new(.3f,7,6),stone);
            Landscape();
            foreach (float x in new[]{40f,61f})
            {
                Box(yard,"Buttress",new(x,.92f,0),new(3.74f,4.68f,5.76f),stone);
                Box(yard,"Cornice",new(x,3.05f,0),new(3.94f,.21f,5.98f),ink);
            }
            foreach (int sign in new[]{-1,1})
            {
                Box(yard,"Gatepost",new(gate+3.7f,h+1.7f,sign*1.24f),new(.46f,3.4f,.46f),accent);
                if (!Lake)
                {
                    Box(yard,"Door",new(gate+3.85f,h+1.6f,sign*.51f),new(.2f,3.2f,.98f),accent);
                    Box(yard,"DoorFrame",new(gate+3.73f,h+1.6f,sign*.94f),new(.06f,3.2f,.09f),ink,false);
                    Box(yard,"Knocker",new(gate+3.7f,h+1.48f,sign*.19f),new(.12f,.16f,.16f),wood,false);
                    for (int i=0;i<6;i++)
                        Box(yard,"Lattice",new(gate+3.71f,h+2+i*.16f,sign*.46f),new(.08f,.038f,.81f),wood,false);
                }
                Box(yard,"Wing",new(gate+3.7f,h+3.59f,sign*1.97f),new(1.2f,.16f,.64f),ink,false);
                Box(yard,"WingTip",new(gate+3.7f,h+3.75f,sign*2.33f),new(1.35f,.22f,.23f),ink,false);
            }
            Box(yard,"Lintel",new(gate+3.7f,h+3.45f,0),new(.9f,.25f,3.8f),ink);
            Box(yard,"RidgeCap",new(gate+3.7f,h+3.82f,0),new(.54f,.46f,3.35f),jade);
            foreach (float x in new[]{first,cliff,last,gate})
                Box(yard,"Lip",new(x,h+.004f,0),new(.12f,.008f,2.4f),wood,false);

            void Panel(string id,float x,C8Window window)
            {
                var mount = Group(id,yard);
                mount.position = new(x,h+1.3f,2.92f);
                ReturnPanel(mount,window,0);
            }
            Panel("BambooPanel",21,court.secondWindow);
            var c = court.tunnel = FlowerWindow("C",26.55f,-2.85f,new(first,h,0),court.window.input,camera);
            var d = court.leaf = FlowerWindow("D",39.5f,-2.85f,new(last,h,0),court.window.input,camera);
            Panel("CliffPanel",39.5f,c);
            Panel("GatePanel",gate+1.5f,d);
            var rock = Group("Source_Stone",yard);
            rock.SetPositionAndRotation(new(33,h+1.1f,-11),Quaternion.Euler(0,90,0));
            var hole = Group("Source_Passage",rock);
            var blade = Group("Source_Leaf",hole);
            blade.localPosition = new(-.04f,.015f,0);
            Carve(rock,hole,blade);
            Box(yard,"Pedestal",new(33,1.98f,-12.25f),new(4.8f,5,3),stone);
            foreach (float x in new[]{26.55f,39.5f})
            {
                Box(yard,"StoneSill",new(x,h+.37f,-2.88f),new(2.6f,.74f,.1f),stone,false);
                Box(yard,"Slip",new(x,h+.74f,-2.88f),new(2.6f,.06f,.16f),wood,false);
            }
            Frame(c,new[]{rock,hole},cliff-first);
            Frame(d,new[]{rock,hole,blade},gate-last);
            Bamboo();
        }

        void Landscape()
        {
            // Pitched silhouettes beyond the gorge stay outside both capture groups.
            Material haze = Tone("Haze",Color.Lerp(Membrane,Ivory,.62f),true);
            Material mist = Tone("Mist",Color.Lerp(Membrane,Ivory,.30f),true);
            for (int side=0;side<(Lake ? 2 : 3);side++)
            {
                var ridge = Group("Ridge",yard);
                ridge.SetPositionAndRotation(side == 2 ? new Vector3(82,0,0) : new Vector3(42,0,side==0 ? -32 : 32),
                    Quaternion.Euler(0,side==2 ? -90 : side*180,0));
                for (int i=0;i<17;i++)
                {
                    float height = 6+(i*13%11)*.85f;
                    Box(ridge,"DistantPeak",new((i-8)*6,-2,i%2*3),new(height,height,4),haze,false,45);
                    Box(ridge,"Spur",new((i-8)*5.5f,-3.5f,9+i%3),new(11,height*.9f,4),mist,false,52);
                    Box(ridge,"Cloud",new((i-8)*6,2+i%5*.7f,14),new(8,.07f,.2f),haze,false);
                }
            }
            for (int i=0;i<14;i++)
            {
                float x = 32+i*2.6f;
                Box(yard,"Ripple",new(x,-.98f,i%7-3),new(.85f+i%3,.018f,.065f),mist,false);
                foreach (int side in new[]{-1,1})
                {
                    if (side < 0 && x < 43) continue;
                    float y = i*11%7;
                    Box(yard,"Crag",new(x,-3,side*(9+i%4)),new(3,7+y,5),i%3==0 ? stone : water,false,7);
                }
            }
        }

        void Bamboo()
        {
            var grove = Group("Grove",yard);
            for (int i=0;i<39;i++)
            {
                float x = 19.9f+(i*37%83)*.1f;
                float y = 3.3f+(i*13%17)*.14f;
                float z = i%3==0 ? -4.5f-i%5*.4f : 3.4f+i%7*.35f;
                if (z<0 && x>24) continue;
                Box(grove,"Culm",new(x,y,z),new(.09f,y*2,.09f),i%3==0 ? jade : ink,false);
                for (int j=0;j<3;j++)
                {
                    float branch = y*2-j*.67f;
                    Box(grove,"Joint",new(x,branch,z),new(.13f,.05f,.13f),moss,false);
                    Box(grove,"Blade",new(x+.22f,branch+.14f,z),new(.58f,.073f,.12f),jade,false,32);
                    Box(grove,"Blade",new(x-.19f,branch+.07f,z),new(.44f,.064f,.1f),moss,false,-20);
                }
            }
        }

        void Carve(Transform rock,Transform hole,Transform blade)
        {
            // Three openings share one face. Only the central channel belongs to the second crop.
            Box(rock,"Plinth",new(1.25f,-.16f,0),new(2.5f,.12f,3.92f),ink);
            Box(rock,"Crest",new(1.25f,1.16f,0),new(2.48f,.5f,3.5f),stone);
            Box(rock,"Cap",new(1.17f,1.53f,-.35f),new(1.98f,.24f,2.15f),water);
            Box(hole,"Groove",new(1.25f,-.05f,0),new(2.5f,.1f,1),floor);
            Box(hole,"Vault",new(1.25f,.825f,0),new(2.5f,.17f,1),stone);
            foreach (int side in new[]{-1,1})
            {
                Box(rock,"Shoulder",new(1.25f,.405f,side*.67f),new(2.48f,1.01f,.34f),water);
                Box(rock,"Flank",new(1.22f,.41f,side*1.66f),new(2.32f,1.02f,.35f),stone);
                Box(rock,"Foot",new(1.25f,.04f,side*1.21f),new(2.45f,.28f,.75f),stone);
                Box(hole,"Cheek",new(1.25f,.37f,side*.4275f),new(2.5f,.74f,.145f),water);
                Box(hole,"Watermark",new(1.25f,.16f,side*.35f),new(2.5f,.034f,.012f),jade,false);
                Box(hole,"Rill",new(1.25f,.004f,side*.27f),new(2.5f,.008f,.045f),jade,false);
                Box(hole,"Drip",new(-.006f,.35f,side*.43f),new(.012f,.7f,.024f),moss,false);
            }
            // Cross sections retain the chipped edge and the centre vein at every scale.
            const float span = .825f;
            const int cuts = 32;
            for (int i=0;i<cuts;i++)
            {
                float w = .032f+.061f*Mathf.Sin(i*Mathf.PI/(cuts-1));
                float chip = i is 11 or 12 ? .039f : 0;
                float x = (i+.5f)*span/cuts;
                Box(blade,"Lamina",new(x,-.006f,-chip/2),new(span/cuts,.012f,2*w-chip),jade);
            }
            Box(blade,"Vein",new(span/2,.0006f,0),new(span,.0012f,.006f),moss,false);
            for (int i=0;i<8;i++)
            foreach (int side in new[]{-1,1})
            {
                if (i==2 && side<0) continue;
                float length = .05f+.053f*Mathf.Sin(i*Mathf.PI/7);
                var branch = Group("Branch",blade);
                branch.localPosition = new(.055f+i*.094f,.0006f,0);
                branch.localRotation = Quaternion.Euler(0,side*38,0);
                Box(branch,"Rib",new(length/2,0,0),new(length,.0008f,.0025f),moss,false);
            }
        }

        void Frame(C8Window w,Transform[] sources,float gap)
        {
            w.crops = new C8Window.Option[sources.Length];
            var view = w.overview;
            view.transform.rotation = Quaternion.Euler(38,0,0);
            view.transform.position = w.landing.position + Vector3.right*(gap*.24f) - view.transform.forward*42;
            var detail = w.detail = Group("Crop_"+w.Id,yard).gameObject.AddComponent<Camera>();
            detail.enabled = false;
            detail.orthographic = true;
            detail.clearFlags = CameraClearFlags.SolidColor;
            detail.backgroundColor = view.backgroundColor;
            detail.depth = view.depth + 1;
            detail.rect = new Rect(.025f,.24f,.30f,.52f);
            for (int i=0;i<sources.Length;i++)
            {
                var source = sources[i];
                float width = ScaleData.frameWidths[i];
                float scale = ScaleData.landingWidth/width;
                var solid = Object.Instantiate(source,w.landing,false);
                solid.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                solid.localScale = Vector3.one*scale;
                var preview = Object.Instantiate(solid,w.landing,false);
                foreach (var shape in preview.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(shape);
                foreach (var r in preview.GetComponentsInChildren<Renderer>())
                {
                    // Show the channel floor through a cutaway, with a lintel at either end.
                    if (i == 1 && (r.name == "Vault" || (r.name == "Cheek" && r.transform.localPosition.z < 0)))
                        r.enabled = false;
                    else if (r.sharedMaterial == floor || r.sharedMaterial == stone) r.sharedMaterial = ghost;
                }
                if (i==1)
                    foreach (float x in new[]{.03f,2.47f})
                        Box(preview,"Section",new(x,.79f,0),new(.06f,.1f,1),wood,false);
                var outline = Group("CropEdge",yard);
                var focus = source.position + Vector3.up*(i==0 ? .7f : i==1 ? .39f : .057f);
                outline.position = focus+Vector3.forward*.015f;
                foreach (int sign in new[]{-1,1})
                {
                    Box(outline,"Side",new(sign*width/2,0,0),new(width*.018f,width,width*.01f),accent,false);
                    Box(outline,"Edge",new(0,sign*width/2,0),new(width,width*.018f,width*.01f),accent,false);
                }
                w.crops[i] = new C8Window.Option { source=source.gameObject, solid=solid.gameObject,
                    preview=preview.gameObject, outline=outline.gameObject, width=width, focalPoint=focus };
                solid.gameObject.SetActive(false);
                preview.gameObject.SetActive(false);
                outline.gameObject.SetActive(false);
            }
        }
    }
}
