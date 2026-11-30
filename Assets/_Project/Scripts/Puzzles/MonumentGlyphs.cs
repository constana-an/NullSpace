using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Small runtime-made marks for chapter 5's flow hints (user 2026-11-29): the crescent motif and short ticks, as flat
    /// unlit meshes laid on a wall face. Renderers only — never a collider, never in a compiled room, never in the level
    /// JSON — so collision, light paths and figure sight lines are untouched. Shared by <see cref="NightLockMarkers"/> and
    /// <see cref="EclipseGlyphs"/>.
    /// </summary>
    public static class MonumentGlyphs
    {
        /// <summary>Carved look on the pale stone: a dark, slightly cold groove.</summary>
        public static readonly Color Carved = new Color(0.20f, 0.22f, 0.28f, 1f);
        /// <summary>A lit lock: warm sunlight gold (barely HDR: brighter clips to yellow-green).</summary>
        public static readonly Color SunLit = new Color(1.15f, 0.8f, 0.26f, 1f);
        /// <summary>The moon motif lit: cold moon white (HDR, blooms).</summary>
        public static readonly Color MoonLit = new Color(1.5f, 1.85f, 2.6f, 1f);

        /// <summary>Unlit brass inlay (user 2026-11-29: inlaid metal, not painted tape): dark bronze, metallic, lit by the
        /// room (URP Lit).</summary>
        public static readonly Color BrassDark = new Color(0.13f, 0.095f, 0.06f, 1f);
        /// <summary>A lit brass inlay: the chapter's gilt bronze (<c>ChapterView.Accent(5)</c>, #C89B54), unlit so it glows.</summary>
        public static readonly Color BrassLit = new Color(0.784f, 0.608f, 0.329f, 1f) * 1.25f;
        /// <summary>The groove the inlay sits in: deeper than <see cref="Carved"/>.</summary>
        public static readonly Color Groove = new Color(0.10f, 0.10f, 0.12f, 1f);
        /// <summary>A carved motif's floor: stone in the groove's shade (only its upper lip shows the dark groove).</summary>
        public static readonly Color CarvedFloor = new Color(0.46f, 0.44f, 0.41f, 1f);

        /// <summary>Lift off the wall face, metres (no z-fighting, reads as inlaid).</summary>
        public const float Lift = 0.012f;

        /// <summary>
        /// A crescent of outer radius <paramref name="radius"/> in the local XY plane (normal ±Z), horns towards +X: the
        /// disc minus the same disc shifted by <paramref name="bite"/> × radius along +X.
        /// </summary>
        public static Mesh Crescent(float radius, float bite = 0.48f, int segments = 40)
        {
            float d = bite * radius;
            float yh = Mathf.Sqrt(Mathf.Max(0f, radius * radius - d * d * 0.25f));
            float outerFrom = Mathf.Atan2(yh, d * 0.5f), innerFrom = Mathf.Atan2(yh, -d * 0.5f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float s = i / (float)segments;
                float a = outerFrom + s * (2f * Mathf.PI - 2f * outerFrom);
                float b = innerFrom + s * (2f * Mathf.PI - 2f * innerFrom);
                vertices.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
                vertices.Add(new Vector3(d + Mathf.Cos(b) * radius, Mathf.Sin(b) * radius, 0f));
                if (i == 0) continue;
                int o = 2 * i;
                triangles.AddRange(new[] { o - 2, o, o - 1, o - 1, o, o + 1 });
            }
            var mesh = new Mesh { name = "Glyph_Crescent" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A rectangle <paramref name="width"/> × <paramref name="height"/> centred in the local XY plane.</summary>
        public static Mesh Bar(float width, float height)
        {
            float x = width * 0.5f, y = height * 0.5f;
            var mesh = new Mesh { name = "Glyph_Bar" };
            mesh.SetVertices(new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>An unlit, double-sided material of <paramref name="color"/> (null without URP's Unlit shader).</summary>
        public static Material Unlit(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            return m;
        }

        /// <summary>
        /// A renderer-only child of <paramref name="parent"/> at <paramref name="localPosition"/>, lying in the plane whose
        /// normal is <paramref name="localNormal"/> (towards the viewer), with <paramref name="localUp"/> as its up.
        /// </summary>
        public static MeshRenderer Place(Transform parent, string name, Mesh mesh, Material material,
            Vector3 localPosition, Vector3 localNormal, Vector3 localUp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.LookRotation(-localNormal, localUp);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>A metallic URP Lit material (dark brass), null without URP.</summary>
        public static Material Metal(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", 0.45f);
            return m;
        }

        /// <summary>
        /// A brass strip <paramref name="width"/> × <paramref name="height"/>, <paramref name="depth"/> proud of the wall, in
        /// a dark groove a little larger: renderer-only, children of <paramref name="parent"/>. Returns the strip.
        /// </summary>
        public static MeshRenderer Inlay(Transform parent, string name, float width, float height, float depth, Material brass,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp)
        {
            Place(parent, name + "_Groove", Bar(width + 0.03f, height + 0.03f), Unlit("MAT_" + name + "_Groove", Groove),
                localFace + localNormal * (Lift * 0.5f), localNormal, localUp);
            MeshRenderer strip = Place(parent, name, Resources.GetBuiltinResource<Mesh>("Cube.fbx"), brass,
                localFace + localNormal * (depth * 0.5f), localNormal, localUp);
            strip.transform.localScale = new Vector3(width, height, depth);
            strip.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            strip.receiveShadows = true;
            return strip;
        }

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer != null && renderer.sharedMaterial != null) renderer.sharedMaterial.SetColor("_BaseColor", color);
        }
    }
}
