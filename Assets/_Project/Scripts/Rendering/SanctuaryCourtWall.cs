using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Cinematic v2 court mouldings (approved: Documentation/GDD/c7/Review_V2_CourtWall_Graybox.md and
    /// Review_V2_CourtArcade_Graybox.md; source: Tools/Blender/ch7/SanctuaryV2Court). Render-only, added with the v2 look so -sanctuaryLook off
    /// still shows the original. Uses the scene's runtime CourtMasonry copy of the coping stone.
    /// </summary>
    public static class SanctuaryCourtWall
    {
        public const string StoneMaterial = "M_PS_CopingStone";
        public const string BronzeMaterial = "M_PS_Bronze";
        /// <summary>Imported slot names (Blender) and the scene material each is swapped for.</summary>
        public const string StoneSlot = "M_PS_V2Court_Trim", BronzeSlot = "M_PS_V2Nave_Bronze";

        /// <summary>Approved pieces and the world bounds each must land on (from their build_*.py info).</summary>
        public static readonly (string path, Bounds expected)[] Pieces =
        {
            ("Sanctuary/CourtWall/SM_PS_V2Court_StreetWall",
                Bounds(new Vector3(-8.74f, -.08f, 10.76f), new Vector3(14.83f, 7.74f, 11.43f))),
            ("Sanctuary/CourtWall/SM_PS_V2Court_ArcadeTerraces",
                Bounds(new Vector3(-18.9f, .02f, -13f), new Vector3(17.75f, 1.455f, 9.6f))),
            ("Sanctuary/CourtWall/SM_PS_V2Nave_OldFloor",
                Bounds(new Vector3(-76.08f, 7.1f, -38f), new Vector3(-69.54f, 21.35f, -19.6f))),
            ("Sanctuary/CourtWall/SM_PS_V2North_Balustrade",
                Bounds(new Vector3(-68.64f, 10.478f, -35.59f), new Vector3(-13.16f, 11.23f, -31.76f))),
            ("Sanctuary/CourtWall/SM_PS_V2Tower_Facade",
                Bounds(new Vector3(-13.97f, 5.64f, -46.88f), new Vector3(-12.96f, 16.48f, -27.9f))),
            ("Sanctuary/CourtWall/SM_PS_V2Tower_Interior",
                Bounds(new Vector3(-11.1f, 10.475f, -47.13f), new Vector3(7.9f, 15.72f, -27.94f))),
        };

        static Bounds Bounds(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }

        /// <summary>Scupper centres (x west, x east), spout soffit y and wall plane z, as built by
        /// Tools/Blender/ch7/SanctuaryV2Court/build_court_wall.py (build_info.json). Drives the rain streaks.</summary>
        public static readonly Vector4 Scuppers = new Vector4(-5.013f, 11.273f, 7.28f, 11.38f);

        public static void Install(Scene scene)
        {
            foreach (var (path, expected) in Pieces) if (InstallOne(scene, path, expected) != null) Installed = true;
        }

        /// <summary>True once the mouldings are in the scene; SanctuaryLook then feeds <see cref="Scuppers"/> to the
        /// masonry shader every frame (a one-off global would be cleared by any SanctuaryLook teardown).</summary>
        public static bool Installed { get; private set; }

        static GameObject InstallOne(Scene scene, string path, Bounds expected)
        {
            var model = Resources.Load<GameObject>(path);
            if (!model) { Debug.LogError("[SanctuaryCourtWall] missing " + path); return null; }
            Material stone = null, bronze = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (!stone && m && m.name == StoneMaterial && m.shader.name == SanctuaryLook.MasonryShader) stone = m;
                if (!bronze && m && m.name == BronzeMaterial) bronze = m;
            }
            var go = UnityEngine.Object.Instantiate(model);
            go.name = "Cinematic v2 " + model.name;
            SceneManager.MoveGameObjectToScene(go, scene);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = slots[i] ? slots[i].name : "";
                    if (slot.StartsWith(BronzeSlot, StringComparison.Ordinal)) { if (bronze) slots[i] = bronze; }
                    else if (stone) slots[i] = stone;
                }
                r.sharedMaterials = slots;
                bounds.Encapsulate(r.bounds);
            }
            bool placed = Vector3.Distance(bounds.min, expected.min) < .03f && Vector3.Distance(bounds.max, expected.max) < .03f;
            if (!placed) Debug.LogError($"[SanctuaryCourtWall] {model.name} misplaced: {bounds.min:F3}..{bounds.max:F3}, expected {expected.min:F3}..{expected.max:F3}");
            Debug.Log($"[SanctuaryCourtWall] installed {model.name} renderers={renderers.Length} stone={(stone ? stone.name : "imported")} bronze={(bronze ? bronze.name : "imported")} placed={placed}");
            return go;
        }
    }
}
