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
