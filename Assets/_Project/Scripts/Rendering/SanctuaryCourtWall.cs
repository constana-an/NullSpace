using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Cinematic v2 court street-wall mouldings (approved: Documentation/GDD/c7/Review_V2_CourtWall_Graybox.md;
    /// source: Tools/Blender/ch7/SanctuaryV2Court). Render-only, added with the v2 look so -sanctuaryLook off
    /// still shows the original. Uses the scene's runtime CourtMasonry copy of the coping stone.
    /// </summary>
    public static class SanctuaryCourtWall
    {
        public const string ModelPath = "Sanctuary/CourtWall/SM_PS_V2Court_StreetWall";
        public const string StoneMaterial = "M_PS_CopingStone";
        public static readonly Bounds Expected = Bounds(new Vector3(-8.74f, -.08f, 10.76f), new Vector3(14.83f, 7.74f, 11.43f));

        static Bounds Bounds(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }

        public static GameObject Install(Scene scene)
        {
            var model = Resources.Load<GameObject>(ModelPath);
            if (!model) { Debug.LogError("[SanctuaryCourtWall] missing " + ModelPath); return null; }
            Material stone = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials)
                if (!stone && m && m.name == StoneMaterial && m.shader.name == SanctuaryLook.MasonryShader) stone = m;
            var go = UnityEngine.Object.Instantiate(model);
            go.name = "Cinematic v2 court street-wall mouldings";
            SceneManager.MoveGameObjectToScene(go, scene);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
            {
                if (stone) r.sharedMaterial = stone;
                bounds.Encapsulate(r.bounds);
            }
            bool placed = Vector3.Distance(bounds.min, Expected.min) < .03f && Vector3.Distance(bounds.max, Expected.max) < .03f;
            if (!placed) Debug.LogError($"[SanctuaryCourtWall] misplaced: {bounds.min:F3}..{bounds.max:F3}, expected {Expected.min:F3}..{Expected.max:F3}");
            Debug.Log($"[SanctuaryCourtWall] installed renderers={renderers.Length} material={(stone ? stone.name : "imported")} placed={placed}");
            return go;
        }
    }
}
