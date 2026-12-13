using System.Collections.Generic;
using NullSpace.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // A sheet of painted shapes, lit in two or three flat tones like the room kit.
    internal sealed class PaintedSheet
    {
        static readonly Color Ink = new Color32(40,39,62,255), Sun = new Color32(255,239,208,255);
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        readonly List<Vector2> uv = new List<Vector2>(), seed = new List<Vector2>();
        Vector3 origin, across, up, outwards;

        public void Face(Vector3 at, Vector3 right, Vector3 vertical)
        {
            origin = at; across = right; up = vertical;
            outwards = Vector3.Cross(up, across).normalized;
        }

        public Vector3 P(float x, float y, float z = 0) => origin + across * x + up * y + outwards * z;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high, Vector2 data = default)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            Color32 l = low.linear, h = high.linear;
            colors.Add(l); colors.Add(l); colors.Add(h); colors.Add(h);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            for (int i = 0; i < 4; ++i) seed.Add(data);
            indices.Add(n); indices.Add(n + 2); indices.Add(n + 1);
            indices.Add(n); indices.Add(n + 3); indices.Add(n + 2);
        }

        public void Panel(float x, float y, float w, float h, float z, Color c)
        {
            float l = x - w * .5f, r = x + w * .5f, t = y + h * .5f, b = y - h * .5f;
            Quad(P(l, b, z), P(r, b, z), P(r, t, z), P(l, t, z), c, c);
        }

        // Extruded moulding. Only the front, edges and top are exposed.
        public void Rail(float x, float y, float w, float h, float z, float depth, Color c)
        {
            float l = x - w * .5f, r = x + w * .5f, t = y + h * .5f, b = y - h * .5f, k = z - depth;
            Panel(x, y, w, h, z, c);
            Color shade = Color.Lerp(c, Ink, .56f), light = Color.Lerp(c, Sun, .32f);
            Quad(P(l, b, k), P(r, b, k), P(r, b, z), P(l, b, z), shade, shade);
            Quad(P(l, t, k), P(r, t, k), P(r, t, z), P(l, t, z), light, light);
            foreach (float end in new[] { l, r })
                Quad(P(end, b, k), P(end, b, z), P(end, t, z), P(end, t, k), shade, shade);
        }

        public void Line(float x, float y, float u, float v, float width, float z, Color c)
        {
            Vector2 n = new Vector2(y - v, u - x).normalized * (.5f * width);
            Quad(P(x - n.x, y - n.y, z), P(x + n.x, y + n.y, z), P(u + n.x, v + n.y, z), P(u - n.x, v - n.y, z), c, c);
        }

        public void Arc(float x, float y, float r, float inner, float from, float to, float z, Color c)
        {
            Vector3 At(float a, float radius) => P(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius, z);
            float step = r > 3f ? 2f : 7.5f;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            for (int i = 0; i < steps; ++i)
            {
                float a = Mathf.Lerp(from, to, (float)i / steps) * Mathf.Deg2Rad;
                float b = Mathf.Lerp(from, to, (float)(i + 1) / steps) * Mathf.Deg2Rad;
                Quad(At(a, inner), At(a, r), At(b, r), At(b, inner), c, c);
            }
        }

        public MeshRenderer Save(Transform parent, string id, bool air = false, string group = "Opening", Material custom = null, float padding = .4f)
        {
            if (vertices.Count == 0) return null;
            string path = GreyboxLevelStyle.MaterialsFolder + "/MAT_Art_" + group + "_";
            string surface = air ? "Air" : "Enamel";
            string matPath = path + surface + ".mat";
            var material = custom ? custom : AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!material)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/SHD_FirstLight"+(air?"Air":"")+".shader");
                material = new Material(shader) { name = group + " " + surface };
                AssetDatabase.CreateAsset(material, matPath);
            }
            string asset = path + id + "_" + surface + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
            if (!mesh)
            {
                mesh = new Mesh { name = id + " " + surface };
                AssetDatabase.CreateAsset(mesh, asset);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            if (air) { mesh.SetUVs(0, uv); mesh.SetUVs(1, seed); }
            mesh.SetTriangles(indices, 0);
            if (!air) mesh.RecalculateNormals();
            if (air)
            {
                Bounds box = mesh.bounds;
                box.Expand(padding);
                mesh.bounds = box;
            }
            EditorUtility.SetDirty(mesh);
            var go = new GameObject(group + " " + surface);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (air) go.AddComponent<FirstLightAir>();
            return renderer;
        }
    }
}
