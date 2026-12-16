using System.IO;
using NullSpace.Puzzles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    public static class OperaFinaleLook
    {
        const string Sanctuary = "Assets/_Project/Art/ParadoxSanctuary";
        public const string StreetScene = Sanctuary + "/Level_ParadoxSanctuary.unity";
        const string Cloth = "Assets/_Project/Art/Chapter7/OperaReference/Materials/M_C7R_";

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        public static void Build(LevelBuildContext ctx)
        {
            var stage = ctx.Rooms["Room_STAGE"];
            foreach (var platform in stage.GetComponentsInChildren<MovingPlatform>())
            {
                bool curtain = platform.Id == "GrandCurtain";
                if (!curtain && platform.Id != "Fly_MoonL" && platform.Id != "Fly_MoonR") continue;
                var cloth = Load<Material>(Cloth + (curtain ? "Curtain" : "ScenicPaint") + ".mat");
                var trim = Load<Material>(Cloth + "Gold.mat");
                foreach (var part in platform.GetComponentsInChildren<MeshRenderer>())
                    part.sharedMaterial = part.name.EndsWith("_Deck") ? cloth : trim;
            }
            OperaStageCueLook.Build(ctx);
            OperaFoyerFirstLook.Build(ctx);
            // Project the five release-player views in Tools/BuildTour/c7_opera_p5_street.json from one sill.
            var room = ctx.Rooms["Room_STREET"];
            const string path = Sanctuary + "/OperaStreetBacking.mat";
            var shader = Load<Shader>(Sanctuary + "/OperaStreetBacking.shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            var film = ctx.Graph.MembraneOpen;
            const string kit = "Assets/_Project/Art/Chapter7/OperaKit/m3stage/T_Street_";
            void Bind(string slot, string plate)
            {
                var texture = Load<Texture2D>(kit + plate + ".png");
                material.SetTexture(slot, texture);
                film.SetTexture("_Street" + slot.Substring(1), texture);
            }
            film.EnableKeyword("_OPERA_STREET");
            Bind("_BaseMap", "Front");
            Bind("_PavingMap", "Below");
            Bind("_LeftMap", "Left");
            Bind("_RightMap", "Right");
            Bind("_SkyMap", "Above");
            EditorUtility.SetDirty(film);
            material.SetVector("_Eye", room.TransformPoint(new Vector3(0, 1.65f, -3.125f)));
            EditorUtility.SetDirty(material);
            Panel(room, material, "Street", new Vector3(0, 2.5f, 2.95f), Vector3.zero, new Vector2(8, 5));
            Panel(room, material, "Paving", new Vector3(0, 0.008f, -0.09f), Vector3.right * 90, new Vector2(8, 6.12f));
            Panel(room, material, "Sky", new Vector3(0, 4.99f, 0), Vector3.right * 90, new Vector2(8, 6));
            Panel(room, material, "West return", new Vector3(-3.99f, 2.5f, 0), Vector3.up * 90, new Vector2(6, 5));
            Panel(room, material, "East return", new Vector3(3.99f, 2.5f, 0), Vector3.up * 90, new Vector2(6, 5));
        }

        static void Panel(Transform room, Material material, string name, Vector3 position, Vector3 rotation, Vector2 size)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.name = name;
            panel.transform.SetParent(room, false);
            panel.transform.localPosition = position;
            panel.transform.localRotation = Quaternion.Euler(rotation);
            panel.transform.localScale = new Vector3(size.x, size.y, 1);
            var renderer = panel.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
