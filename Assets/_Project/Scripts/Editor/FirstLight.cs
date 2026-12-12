using System.Collections.Generic;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // All measurements are room-local. Only the air moves. The opaque trim shares one material.
    static class FirstLight
    {
        static readonly Color Ink = C(0x28273e), Deep = C(0x35384f), Verdigris = C(0x527978), Mint = C(0x94b0a0);
        static readonly Color Brass = C(0xde955c), Honey = C(0xffcc78), Sun = C(0xffefd0), Rose = C(0xbb6754);
        static readonly Color Glass = C(0x83a7aa), Cloud = C(0xffdeb3), Leaf = C(0x61816c);

        static Color C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // A sheet of painted shapes, lit in two or three flat tones like the room kit.
        sealed class Sheet
        {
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
                int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / 7.5f));
                for (int i = 0; i < steps; ++i)
                {
                    float a = Mathf.Lerp(from, to, (float)i / steps) * Mathf.Deg2Rad;
                    float b = Mathf.Lerp(from, to, (float)(i + 1) / steps) * Mathf.Deg2Rad;
                    Quad(At(a, inner), At(a, r), At(b, r), At(b, inner), c, c);
                }
            }

            public void Save(Transform parent, string id, bool air = false)
            {
                if (vertices.Count == 0) return;
                string path = GreyboxLevelStyle.MaterialsFolder + "/MAT_Art_Opening_";
                string surface = air ? "Air" : "Enamel";
                string matPath = path + surface + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!material)
                {
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/SHD_FirstLight"+(air?"Air":"")+".shader");
                    material = new Material(shader) { name = "Opening "+surface };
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
                    box.Expand(.4f);
                    mesh.bounds = box;
                }
                EditorUtility.SetDirty(mesh);
                var go = new GameObject("Opening " + surface);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (air) go.AddComponent<FirstLightAir>();
            }
        }

        // A seven-pane sunrise transom. The small panes, the hub and the stepped
        // brass sill repeat at different scales on the shed, the clerestory and the turntable.
        static void Fan(Sheet s, float x, float y, float r, float z)
        {
            s.Arc(x, y, r, 0, 0, 180, z, Ink);
            s.Arc(x, y, r * .95f, r * .91f, 0, 180, z + .004f, Brass);
            for (int i = 0; i < 7; ++i)
            {
                float a = i * (180f / 7);
                Color glass = i == 3 ? Sun : i == 1 || i == 5 ? Glass : Honey;
                s.Arc(x, y, r * .86f, r * .33f, a + 2, a + 180f / 7 - 2, z + .009f, glass);
                s.Arc(x, y, r * .86f, r * .78f, a + 2, a + 180f / 7 - 2, z + .013f, Color.Lerp(glass, Rose, .5f));
            }
            s.Arc(x, y, r * .265f, 0, 0, 180, z + .012f, Sun);
            s.Rail(x, y, 2.15f * r, .09f * r, z + .035f, .06f, Ink);
            s.Panel(x, y, 1.95f * r, .028f * r, z + .039f, Brass);
        }

        // The vine always grows from one end of the sash, never across its centre.
        static void Sprig(Sheet s, float x, float y, float side, float length, float z, int count)
        {
            float X(float t) => x + side * (.18f * t + .07f * Mathf.Sin(t * 7));
            for (int i = 0; i < count; ++i)
            {
                float a = (float)i / count, b = (i + 1f) / count;
                float h = y - length * a, p = X(a), dir = (i%2 == 0 ? 1 : -1) * side;
                s.Line(p, h, X(b), y - length * b, .021f, z, Deep);
                float w = dir * (.12f + .07f * Mathf.Cos(i * 4.1f)) * (1 - .32f * a);
                float d = .13f + .055f * Mathf.Sin(i * 3.7f);
                Color tint = i%5 == 2 ? Brass : i%3 == 1 ? Mint : Leaf;
                float k = z + .005f + i * .001f;
                s.Quad(s.P(p, h, k), s.P(p + .75f * w, h - .11f * d, k + .01f), s.P(p + w, h - d, k + .04f),
                       s.P(p + .28f * w, h - .83f * d, k + .02f), tint, Color.Lerp(tint, Deep, .34f));
                s.Line(p, h, p + .68f * w, h - .57f * d, .009f, k + .032f, Deep);
            }
        }

        static void Dust(Sheet air, Vector3 center, Vector3 size, int count, float radius = .014f)
        {
            var random = new System.Random(113 + count);
            float U() => (float)random.NextDouble();
            for (int i = 0; i < count; ++i)
            {
                var p = center + Vector3.Scale(size, new Vector3(U() - .5f, U() - .5f, U() - .5f));
                var c = Fade(Sun, .32f + U() * .54f);
                air.Quad(p, p, p, p, c, c, new Vector2(radius * (.36f + U()), U()));
            }
        }

        static void Corridor(LevelBuildContext ctx)
        {
            // The trailing vines mark the same pair of windows when viewed
            // from A at spawn and again on the left in B after the crossing.
            foreach (bool east in new[] { true, false })
            {
                Transform room = ctx.Rooms[east ? "Room_A" : "Room_B"];
                var s = new Sheet();
                var air = new Sheet();
                float sign = east ? 1 : -1;
                foreach (float at in new[] { -8f, -3f, 2f, 7f })
                {
                    s.Face(new Vector3(1.94f * sign, 0, at), Vector3.back * sign, Vector3.up);
                    s.Rail(0, .785f, 3.20f, .084f, .105f, .16f, Deep);
                    s.Panel(0, .8f, 3.10f, .024f, .107f, Brass);
                    // Top lights leave a clear view at both standing and crouched eye heights.
                    s.Rail(0, 2.48f, 2.99f, .054f, .048f, .055f, Ink);
                    for (int i = -1; i <= 1; ++i)
                    {
                        float u = i * .972f;
                        s.Panel(u, 2.635f, .93f, .258f, .005f, i == 0 ? Honey : Glass);
                        s.Panel(u, 2.66f, .90f, .155f, .012f, i == 0 ? Sun : Mint);
                        s.Line(u - .31f, 2.51f, u - .14f, 2.76f, .024f, .022f, Ink);
                        s.Line(u + .31f, 2.51f, u + .14f, 2.76f, .024f, .022f, Ink);
                    }
                    if (at == -8 || at == 2)
                    {
                        float side = at == -8 ? 1 : -1;
                        Sprig(s, side * sign * 1.25f, 2.89f, -side * sign, at == -8 ? 1.34f : .72f, .13f, at == -8 ? 12 : 7);
                    }
                }

                s.Face(new Vector3(0, 0, east ? 9.96f : -9.96f), Vector3.right * sign, Vector3.up);
                // Side panels mark the two ends of the same passage without
                // overlaying the door film, the link readout or the floor.
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 1.59f;
                    s.Rail(x, 1.48f, .18f, 2.78f, .082f, .13f, Deep);
                    s.Panel(x, 1.55f, .112f, 2.53f, .087f, Verdigris);
                    s.Panel(x, 1.63f, .02f, 2.12f, .093f, Honey);
                    s.Rail(x, 2.55f, .25f, .064f, .116f, .08f, Brass);
                    Fan(s, x, 2.9f, .21f, .105f);
                }

                // The lattice of the existing skylight already casts real shadows.
                // Add only soft glints and leaf silhouettes within the lit strip.
                float lane = -.68f;
                for (int i = 0; i < 3; i++)
                {
                    float z = -6.45f + 6f * i;
                    Dust(air, new Vector3(lane, 1.84f, z), new Vector3(1.54f, 3.27f, 3.6f), 35 + i);
                    for (int j = 0; j < 13; ++j)
                    {
                        float a = j * .56f + i * 2;
                        Vector3 start = new Vector3(lane + .57f * Mathf.Sin(a), .013f, z + .43f * Mathf.Cos(a * 2) + .57f * j / 13);
                        var d = new Vector3(-.21f + .041f * Mathf.Sin(a), 0, .15f * Mathf.Cos(2 * a));
                        Vector3 e = new Vector3(d.z, 0, -d.x) * .23f;
                        air.Quad(start, start + d * .4f + e, start + d, start + d * .65f - e, Fade(Deep, .24f), Fade(Deep, .08f), new Vector2(-1, a));
                    }
                }
                string key = east?"GalleryA":"GalleryB";
                s.Save(room, key);
                air.Save(room, key, true);
            }
        }

        static void Sash(Sheet s, float x, float y, float k, float z)
        {
            s.Rail(x, y, 2.13f * k, 1.37f * k, z, .095f, Ink);
            s.Panel(x, y, 1.99f * k, 1.25f * k, z + .007f, Brass);
            s.Panel(x, y, 1.94f * k, 1.20f * k, z + .012f, Deep);
            for (int i = -1; i <= 1; ++i)
            {
                float p = x + i * .62f * k;
                s.Panel(p, y - .135f * k, .573f * k, .81f * k, z + .019f, i == 0 ? Cloud : Glass);
                s.Panel(p, y + .43f * k, .573f * k, .22f * k, z + .02f, i == 0 ? Sun : Honey);
                s.Panel(p, y + .165f * k, .57f * k, .15f * k, z + .024f, i == 0 ? Honey : Verdigris);
                s.Line(p - .27f * k, y - .27f * k, p + .15f * k, y + .145f * k, .042f * k, z + .032f, Sun);
                s.Line(p - .15f * k, y - .265f * k, p + .25f * k, y + .13f * k, .016f * k, z + .033f, Sun);
            }
            s.Rail(x, y - .68f * k, 2.36f * k, .09f * k, z + .085f, .20f, Deep);
            s.Panel(x, y - .67f * k, 2.28f * k, .025f * k, z + .09f, Honey);
            Fan(s, x, y + .63f * k, .63f * k, z + .056f);
        }

        static void Yard(LevelBuildContext ctx)
        {
            var s = new Sheet();
            Transform room = ctx.Rooms["Room_Y"];
            foreach (int sign in new[] { -1, 1 })
            {
                // Keep the small house's scale obvious even when the front
                // opening fills the view. The side glass is opaque back-painted enamel.
                s.Face(new Vector3(sign * 1.87f, 0, 0), Vector3.forward * sign, Vector3.up);
                Sash(s, 0, 1.54f, .92f, .065f);
                s.Rail(0, 2.94f, 3.84f, .11f, .095f, .18f, Ink);
                s.Rail(0, 2.89f, 3.72f, .036f, .10f, .11f, Brass);
                s.Rail(0, .20f, 3.66f, .19f, .045f, .13f, Verdigris);
                foreach (int j in new[] { -1, 1 })
                {
                    s.Rail(j * 1.62f, 1.54f, .12f, 2.72f, .064f, .12f, Deep);
                    s.Panel(j * 1.62f, 1.54f, .038f, 2.51f, .069f, Brass);
                    for (int k = 0; k < 3; k++)
                        s.Rail(j * 1.43f, 2.83f - k * .079f, .32f - k * .068f, .085f, .19f - k * .047f, .15f, Verdigris);
                }
                Sprig(s, -1.41f, 2.87f, 1, 1.21f, .20f, 11);
                Sprig(s, -1.17f, 2.91f, 1, .65f, .205f, 7);

                s.Face(new Vector3(0, 0, sign * 1.89f), Vector3.left * sign, Vector3.up);
                s.Rail(0, 2.985f, 3.88f, .083f, .12f, .23f, Ink);
                s.Panel(0, 2.982f, 3.74f, .024f, .127f, Honey);
                foreach (int j in new[] { -1, 1 })
                {
                    s.Rail(j * 1.67f, 1.54f, .128f, 2.72f, .038f, .14f, Deep);
                    s.Panel(j * 1.67f, 1.54f, .032f, 2.51f, .047f, Brass);
                    s.Rail(j * 1.67f, .20f, .22f, .27f, .08f, .17f, Verdigris);
                    s.Rail(j * 1.67f, 2.84f, .28f, .17f, .10f, .18f, Verdigris);
                    s.Panel(j * .94f, 2.68f, .83f, .055f, .063f, Brass);
                }
                Fan(s, 0, 3.025f, .57f, .16f);
                Sprig(s, -1.64f, 2.93f, 1, .69f, .145f, 7);
            }
            s.Save(room,"Gatehouse");
        }

        static void Hall(LevelBuildContext ctx)
        {
            var s = new Sheet();
            var air = new Sheet();
            var room = ctx.Rooms["Room_HALL"];
            // Repeat the shed's three panes at hall scale high above the gallery.
            foreach (int sign in new[] { -1, 1 })
            {
                s.Face(new Vector3(0, 0, 15.78f * sign), Vector3.right * sign, Vector3.up);
                Sash(s, 0, 6.38f, 2.01f, .13f);
                for (int i = 1; i <= 3; ++i)
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * (2.92f + i * .58f);
                    s.Rail(x, 6.44f, .22f, 4.12f - i * .62f, .075f, .16f, Deep);
                    s.Panel(x, 6.44f, .091f, 3.95f - i * .62f, .082f, i == 2 ? Glass : Honey);
                }
                // Keep the cap on the dividing wall continuous.
                s.Face(new Vector3(0, 0, 4 + sign * .39f), Vector3.left * sign, Vector3.up);
                s.Rail(0, 3.35f, 23.85f, .19f, .041f, .11f, Deep);
                s.Panel(0, 3.37f, 23.76f, .037f, .05f, Brass);
                for (int j = -5; j <= 5; ++j)
                {
                    float x = j * 2f;
                    s.Rail(x, 2.98f, .22f, .68f, .09f, .18f, Verdigris);
                    s.Panel(x, 3.04f, .048f, .41f, .098f, Honey);
                }
            }
            // Diffuse pools from the upper row. No real-time lights or additional shadow maps.
            foreach (float z in new[] { -10f, -2f, 10f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 8f;
                    s.Face(new Vector3(x - side * .66f, 0, z), Vector3.back * side, Vector3.up);
                    s.Rail(0, 5.79f, .66f, 1.87f, .06f, .19f, Ink);
                    s.Panel(0, 5.84f, .5f, 1.43f, .08f, Cloud);
                    s.Panel(0, 5.84f, .045f, 1.44f, .09f, Deep);
                    s.Panel(0, 6.26f, .52f, .052f, .10f, Deep);
                    s.Rail(0, 5f, .83f, .14f, .23f, .26f, Brass);
                }
                for (int i = -1; i <= 1; ++i)
                {
                    Vector3 offset = new Vector3(i * .91f, .018f, z);
                    var a = offset + new Vector3(-.37f, 0, -.65f);
                    var b = offset + new Vector3(.36f, 0, -.65f);
                    var skew = new Vector3(-.53f, 0, 2.48f);
                    air.Quad(a, b, b + skew, a + skew, Fade(Honey, .035f), Fade(Cloud, .245f));
                }
                Dust(air, new Vector3(0, 2.85f, z), new Vector3(4, 5.2f, 4.1f), 63, .021f);
            }
            s.Face(new Vector3(5.61f, 0, 13), Vector3.back, Vector3.up);
            Fan(s, 0, 3.81f, 1.2f, .04f);
            for (int j = -1; j <= 1; j += 2)
            {
                s.Rail(1.41f * j, 1.97f, .084f, 3.68f, .001f, .31f, Verdigris);
                s.Panel(1.41f * j, 2.13f, .028f, 2.67f, .008f, Honey);
            }
            s.Save(room,"Hall");
            air.Save(room,"Hall", true);
        }

        static void Plate(Transform room, string socket, Vector3 position, float size)
        {
            var plate = room.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{socket}/{GreyboxRoomBuilder.NameplateName}");
            if (!plate) return;
            plate.localPosition = position;
            plate.localScale = Vector3.one * size;
            if (socket == "Socket_HALL_03")
            {
                var label = plate.Find(GreyboxRoomBuilder.NameplateNameLine);
                if (label) label.localScale *= .82f;
            }
        }

        // Print the upper quadrant on the turning shell itself. The north panel
        // becomes the floor so this must be flush, with no projecting sill.
        static void Rotation(Transform room)
        {
            var s = new Sheet();
            s.Face(new Vector3(0, 0, 3.987f), Vector3.right, Vector3.up);
            s.Arc(0, 2.65f, 2.72f, 2.49f, 0, 180, 0, Ink);
            s.Arc(0, 2.65f, 2.665f, 2.54f, 0, 180, .004f, Verdigris);
            s.Arc(0, 2.65f, 2.455f, 2.42f, 0, 180, .003f, Brass);
            for (int i = 0; i <= 24; i++)
            {
                float angle = i * Mathf.PI / 24f;
                float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                bool hour = i % 3 == 0;
                float end = hour ? 2.13f : 2.29f;
                s.Line(x * end, 2.65f + y * end, x * 2.41f, 2.65f + y * 2.41f,
                    hour ? .078f : .034f, .006f, hour ? Deep : Brass);
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 2.605f;
                s.Panel(x, 1.5f, .23f, 2.3f, 0, Ink);
                s.Panel(x, 1.5f, .125f, 2.3f, .004f, Verdigris);
                s.Panel(x, 1.5f, .026f, 2.2f, .008f, Honey);
                s.Arc(x, 2.65f, .226f, 0, 0, 360, .012f, Ink);
                s.Arc(x, 2.65f, .149f, 0, 0, 360, .016f, Honey);
                s.Arc(x, 2.65f, .083f, 0, 0, 360, .019f, Rose);
            }
            Fan(s, 0, 5.32f, .65f, .013f);
            s.Face(new Vector3(0, 7.98f, 4), Vector3.right, Vector3.back);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Rail(side * 1.36f, 1.34f, .13f, 2.6f, .043f, .07f, Deep);
                s.Panel(side * 1.36f, 1.4f, .038f, 2.4f, .047f, Honey);
                Fan(s, side * 1.36f, 2.55f, .225f, .055f);
            }
            // The ceiling light used to obscure the live code after the turn.
            Plate(room, "Socket_R_02", new Vector3(2.12f, 2.71f, -.18f), .87f);
            s.Save(room, "Dial");
        }

        static void Window(Sheet s, Vector3 wall, Vector3 right, Color trim, int bars)
        {
            s.Face(wall, right, Vector3.up);
            // All panes remain clear. Vary the number of notches as well as hue
            // so the two sightlines stay distinct in monochrome.
            s.Rail(0, .94f, 3.45f, .11f, .14f, .22f, Deep);
            s.Panel(0, .957f, 3.34f, .032f, .147f, Honey);
            s.Rail(0, 2.716f, 3.48f, .162f, .13f, .18f, Ink);
            s.Panel(0, 2.72f, 3.31f, .09f, .134f, trim);
            foreach (int side in new[] { -1, 1 })
            {
                s.Rail(1.585f * side, 1.81f, .105f, 1.65f, .07f, .12f, Deep);
                s.Panel(1.585f * side, 1.81f, .04f, 1.58f, .076f, trim);
            }
            for (int i = 0; i < bars; i++)
            {
                float x = (i - (bars - 1) * .5f) * .4f;
                s.Rail(x, 2.76f, .24f, .4f, .15f, .18f, Ink);
                s.Panel(x, 2.77f, .155f, .28f, .155f, Honey);
            }
        }

        static void Connection(LevelBuildContext ctx)
        {
            var start = new Sheet();
            Window(start, Vector3.right * 3.96f, Vector3.back, Mint, 1);
            Window(start, Vector3.left * 3.96f, Vector3.forward, Brass, 2);
            start.Save(ctx.Rooms["Room_H"], "Hub");
            var link = new Sheet();
            Window(link, Vector3.left * 2.96f, Vector3.forward, Mint, 1);
            Window(link, Vector3.forward * 2.96f, Vector3.right, Glass, 3);
            link.Save(ctx.Rooms["Room_L"], "Link");
            var other = new Sheet();
            Window(other, Vector3.right * 2.96f, Vector3.back, Brass, 2);
            other.Save(ctx.Rooms["Room_D"], "Return");
            var exit = new Sheet();
            Window(exit, Vector3.back * 3.96f, Vector3.left, Glass, 3);
            exit.Save(ctx.Rooms["Room_X"], "Exit");
        }

        public static void Dress(LevelBuildContext ctx)
        {
            switch (ctx.Level.levelId)
            {
                case "Level_01_Entry":
                    Corridor(ctx);
                    break;
                case "Level_C1M_02_ShedHall":
                    Yard(ctx);
                    Hall(ctx);
                    // Mount the plates on the two fascia boards and clear the pillar.
                    foreach (string id in new[] { "Socket_Y_01", "Socket_Y_03" })
                        Plate(ctx.Rooms["Room_Y"], id, new Vector3(0, 2.43f, -.29f), .62f);
                    Plate(ctx.Rooms["Room_HALL"], "Socket_HALL_03", new Vector3(0, 2.61f, -.48f), 1f);
                    break;
                case "Level_02_Rotation":
                    Rotation(ctx.Rooms["Room_R"]);
                    break;
                case "Level_03_Connection":
                    Connection(ctx);
                    break;
            }
        }
    }
}
