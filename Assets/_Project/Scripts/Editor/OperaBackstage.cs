using System.IO;
using NullSpace.Puzzles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class OperaBackstage
    {
        const string Chapter = "Assets/_Project/Art/Chapter7/";
        static readonly string[] Titles = { "AEROSTATO", "IL TRAGHETTO", "NOTTURNO", "L'ACQUEDOTTO" };

        public static void Build(LevelBuildContext ctx)
        {
            // Rebuilding the four-player baseline must keep its original route and scenery.
            if (OperaChapterReviewBuild.IsFirstPlayBuild) return;
            ctx.Graph.gameObject.AddComponent<NullSpace.Audio.OperaChangeoverAudio>();
            var lever = ctx.Rooms["Room_WINGR"].GetComponentInChildren<CueGo>().transform;
            var handlePivot = lever.Find("CueGo_Go_Desk_Pivot");
            var grip = Part(handlePivot,"Cue handle crossbar",PrimitiveType.Cylinder,new Vector3(0,.25f,.08f),
                new Vector3(.075f,.14f,.075f),TheatreMaterial("ScenicTimber"));
            grip.localRotation = Quaternion.Euler(0,0,90);
            for (int side = -1; side <= 1; side += 2)
                Part(handlePivot,"Brass grip cap",PrimitiveType.Sphere,new Vector3(side*.14f,.25f,.08f),
                    new Vector3(.055f,.082f,.082f),TheatreMaterial("Gold"));
            BuildChandelier(ctx);
            BuildAudienceSeat(ctx);
            BuildDressingRoom(ctx.Rooms["Room_WINGR"]);
            var atlas = Load<Texture2D>(Chapter + "OperaPlaybills.jpg");
            var paper = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_OperaBillPaper", new Color(.85f, .78f, .63f));
            var iron = TheatreMaterial("ScenicIron");
            var trim = TheatreMaterial("Gold");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var ink = GreyboxLevelStyle.GetOrCreateShaderMaterial(LevelPresentationBuilder.WorldTextMaterialName,
                NullSpace.Rendering.WorldTextFont.ShaderName);
            if (ink.mainTexture != font.material.mainTexture) ink.mainTexture = font.material.mainTexture;
            var cube = ctx.Rooms["Room_CUBE"];
            Vector3 pivot = Vector3.up * 4f;
            for (int i = 0; i < Titles.Length; i++)
            {
                // In each successive room pose a different print reads upright at eye level.
                bool east = i % 2 == 0;
                Quaternion undoTurn = Quaternion.AngleAxis(-90f * i, Vector3.right);
                Vector3 upright = new Vector3(east ? 3.96f : -3.96f, 1.62f, 0f);
                Transform poster = Mount(cube, "Playbill_" + Titles[i], pivot + undoTurn * (upright - pivot));
                poster.localRotation = undoTurn * Quaternion.Euler(0f, east ? 90f : -90f, 0f);
                Part(poster, "Paper", PrimitiveType.Cube, Vector3.zero, new Vector3(1.24f, 1.58f, .02f), paper);
                Picture(poster, "Print", new Vector3(0,.095f,-.018f), 1.12f, 1.12f, Plate(atlas, i));
                var type = Mount(poster, "Title", new Vector3(0f,-.605f,-.02f)).gameObject.AddComponent<TextMesh>();
                type.font = font;
                type.GetComponent<MeshRenderer>().sharedMaterial = ink;
                type.fontSize = 64;
                type.characterSize = .027f;
                type.anchor = TextAnchor.MiddleCenter;
                type.color = new Color(.14f,.12f,.1f);
                type.text = Titles[i];
            }

            HangPage13(cube, paper, iron, trim, font, ink);
            FinishCases13(ctx);

            // West wall, south of door 406. Both pulls and their cloth stay in view from one standing spot.
            var compiled = OperaLevelStyle.IsCompiled(ctx.Rooms["Room_WINGL"]);
            var frame = Mount(ctx.Rooms["Room_WINGL"], "SceneryLines", new Vector3(-2.93f,0f,-3.05f));
            frame.localRotation = Quaternion.Euler(0,-90,0);
            const float cx = .53f, width = 1.66f, height = 1.48f, cy = 1.66f;
            var timber = TheatreMaterial("ScenicTimber");
            var velvet = TheatreMaterial("Curtain");
            Part(frame, "Frame", PrimitiveType.Cube, new Vector3(cx,cy,0), new Vector3(width+.13f,height+.13f,.06f), timber);
            Picture(frame, "Aqueduct", new Vector3(cx,cy,-.04f), width, height, Plate(atlas,3));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                string id = i == 0 ? "Left" : "Right";
                var cloth = Picture(frame, "NightCloth_" + id, new Vector3(cx + side*width/4,cy,-.06f),
                    width/2, height, Plate(atlas,2,i));
                float x = i == 0 ? -1.17f : -.65f;
                int mark = i == 0 ? 2 : 1;
                // The baked rope wraps over the pulley above 2.24 m.
                Part(frame, "Line_" + id, PrimitiveType.Cylinder, new Vector3(x,compiled ? 1.4f : 1.62f,-.1f),
                    new Vector3(.026f,compiled ? .85f : 1.075f,.026f), TheatreMaterial("RigRope"));
                Part(frame, "Mark_" + id, PrimitiveType.Cube, new Vector3(x,OperaFlyLine.MarkHeight(mark),-.05f),
                    new Vector3(.37f,.044f,.06f), trim);
                var weight = Part(frame, "Weight_" + id, PrimitiveType.Cube, new Vector3(x,OperaFlyLine.MarkHeight(0),-.15f),
                    new Vector3(.18f,.23f,.15f), iron);
                Part(weight, "Index", PrimitiveType.Cube, new Vector3(0,0,-.51f), new Vector3(.97f,.14f,.07f), trim);
                // The index remains on the moving carriage. The stop projects past
                // the guide on both sides, so it stays readable even at alignment.
                foreach (int sign in new[] { -1,1 })
                {
                    Part(frame,"Stop tab",PrimitiveType.Cube,
                        new Vector3(x+sign*.15f,OperaFlyLine.MarkHeight(mark),-.131f),
                        new Vector3(.084f,.035f,.129f),trim);
                    Part(weight,"Weight band",PrimitiveType.Cube,new Vector3(0,sign*.35f,-.49f),
                        new Vector3(.92f,.113f,.096f),TheatreMaterial("RigSteel"));
                    Part(weight,"Guide stud",PrimitiveType.Sphere,new Vector3(sign*.315f,.195f,-.506f),
                        new Vector3(.106f,.084f,.11f),trim);
                }
                // The collider shares the moving weight; the player's ordinary interaction ray reaches it.
                weight.gameObject.AddComponent<BoxCollider>();
                weight.gameObject.AddComponent<OperaFlyLine>().Configure(id,mark,weight,cloth);
            }
            Part(frame, "Fly loft", PrimitiveType.Cube, new Vector3(cx,cy+height+.02f,-.12f),
                new Vector3(width+.13f,height+.04f,.06f), velvet);
            // 4 mm below the loft's bottom (not in its plane: z-fighting)
            Part(frame, "Valance edge", PrimitiveType.Cube, new Vector3(cx,cy+height/2+.023f,-.16f),
                new Vector3(width+.17f,.054f,.07f), trim);
        }

        /// <summary>
        /// Side quest N2: the 「13」 page lies face down against the cube's ceiling, beside the same number printed large on
        /// its mount: that one reads from the floor (upright for a player who turns back toward door 404 and looks up).
        /// Both lie face up underfoot once the cube is upside down. Items sit on a slot's seat with their face toward the
        /// room's up, so this slot's seat is turned over and raised to the top of its box. Render and seat only: the
        /// slot's own box, its rules and the page's pick box follow the level JSON.
        /// </summary>
        static void HangPage13(Transform cube, Material paper, Material iron, Material trim, Font font, Material ink)
        {
            const string id = "ItemSlot_Ceil_13";
            Transform slot = cube.Find(NullSpace.Rooms.GreyboxRoomBuilder.InteractionPointsName + "/" + id)
                ?? throw new FileNotFoundException(id);
            float top = slot.GetComponent<BoxCollider>().size.y;
            Transform seat = slot.Find(id + "_Seat");
            seat.localPosition = Vector3.up * (top - .035f);
            seat.localRotation = Quaternion.Euler(0f, 0f, 180f);
            foreach (var part in slot.GetComponentsInChildren<MeshRenderer>(true))
                if (part.transform.parent == slot) part.enabled = false; // the plate and any page-clip board stand the other way up
            // a mount big enough to read from the floor, 7 m below; each layer proud of the last (no shared planes)
            Part(slot, "Page mount", PrimitiveType.Cube, new Vector3(.28f,top-.008f,0), new Vector3(1.18f,.016f,.74f), iron);
            Part(slot, "Page mat", PrimitiveType.Cube, new Vector3(.28f,top-.02f,0), new Vector3(1.1f,.014f,.66f), paper);
            var number = Mount(slot, "Page number", new Vector3(.47f,top-.032f,0)).gameObject.AddComponent<TextMesh>();
            number.transform.localRotation = Quaternion.Euler(0f,0f,180f) * Quaternion.Euler(90f,0f,0f);
            number.font = font;
            number.GetComponent<MeshRenderer>().sharedMaterial = ink;
            number.fontSize = 64;
            number.characterSize = .082f;
            number.anchor = TextAnchor.MiddleCenter;
            number.color = new Color(.14f,.12f,.1f);
            number.text = "13";
            foreach (int side in new[] { -1, 1 })
                Part(slot, "Page clip", PrimitiveType.Cube, new Vector3(0,top-.045f,side*.165f), new Vector3(.11f,.02f,.03f), trim);
        }

        /// <summary>Side quest N1: box 13's wall case and the cloakroom's unnumbered panel wear the rooms' own timber; a
        /// small knob on each moving door. Render only (the blocks, the doors and their colliders come from the JSON).</summary>
        static void FinishCases13(LevelBuildContext ctx)
        {
            var timber = TheatreMaterial("ScenicTimber");
            var gold = TheatreMaterial("Gold");
            void Finish(string room, string fixtures, string door, Vector3 knob)
            {
                Transform root = ctx.Rooms[room];
                foreach (var part in root.Find(NullSpace.Rooms.GreyboxRoomBuilder.GeometryName).GetComponentsInChildren<MeshRenderer>(true))
                    if (fixtures != null && part.name.StartsWith("Fixture_" + fixtures, System.StringComparison.Ordinal))
                    {
                        part.sharedMaterial = timber;
                        part.shadowCastingMode = ShadowCastingMode.Off; // the room's lamps throw a stepped shadow off these small blocks
                    }
                MovingPlatform leaf = null;
                foreach (var p in root.GetComponentsInChildren<MovingPlatform>(true)) if (p.Id == door) leaf = p;
                if (leaf == null) throw new FileNotFoundException(door);
                foreach (var part in leaf.GetComponentsInChildren<MeshRenderer>(true)) part.sharedMaterial = timber;
                Part(leaf.transform, "Knob", PrimitiveType.Sphere, knob, Vector3.one * .035f, gold);
            }
            Finish("Room_LOGE13", "Case13_", "Case13_Door", new Vector3(.14f, 0, -.06f));
            Finish("Room_CLOAK", null, // the compiled room draws its blocks (fixtureFinishes)
                 "Locker13_Door", new Vector3(.06f, 0, -.15f));
        }

        static Material Plate(Texture2D atlas, int index, int half = -1)
        {
            // Inset half a texel so filtering at the borders stays inside the selected lithograph.
            float inset = .5f / atlas.width, cell = .5f - 2f * inset;
            var scale = new Vector2(half < 0 ? cell : cell/2, cell);
            var offset = new Vector2((index%2)*.5f + inset + (half == 1 ? cell/2 : 0f), (index < 2 ? .5f : 0f) + inset);
            string name = $"MAT_Greybox_OperaBill_{index}" + (half < 0 ? "" : "_" + half);
            var material = GreyboxLevelStyle.GetOrCreateUnlitMaterial(name, Color.white);
            material.SetTexture("_BaseMap", atlas);
            material.SetTextureScale("_BaseMap",scale);
            material.SetTextureOffset("_BaseMap",offset);
            EditorUtility.SetDirty(material);
            return material;
        }

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
        static Material TheatreMaterial(string name) => Load<Material>(Chapter + "OperaReference/Materials/M_C7R_" + name + ".mat");

        static Transform Mount(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Transform Picture(Transform parent, string name, Vector3 pos, float width, float height, Material material) =>
            Part(parent,name,PrimitiveType.Quad,pos,new Vector3(width,height,1),material);

        static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 pos, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.name = name;
            var t = obj.transform;
            t.SetParent(parent,false);
            t.localPosition = pos;
            t.localScale = size;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }
    }
}
