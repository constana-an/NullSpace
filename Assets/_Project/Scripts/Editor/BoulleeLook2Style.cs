using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29): the run-time half of the second Boullée look pass (the baked half is
    /// Tools/Blender/ch5/boullee/blook2.py, driven by each room's BoulleeRooms.json entry). Called once from
    /// <see cref="BoulleeLevelStyle.Decorate"/>; adds renderers only (no collider, nothing gameplay reads):
    /// <list type="bullet">
    /// <item>light washes (<see cref="BoulleeLightWash"/> + SHD_Boullee_LightWash) over the rectangles the compiler
    /// reports in its manifest (<c>report.look2</c>): N1-N3's carved lintels light when the wing that opens that lock
    /// latches (books = the library's Sensor_W4, squares = the pavilions' Plate_E5, slit = the crypt's D3_Sensor); W4's
    /// dial lights one arc and then the side door when the sensor latches;</item>
    /// <item>D1's shaft walls brighten behind the rising return lift (band washes over the four walls);</item>
    /// <item>the tomb stone's chisel grooves and bronze stud (Blender prop SM_Ch5_TombMarks_140) on Box_D;</item>
    /// <item>the trial mineral inlay (<see cref="BoulleeInlayLook"/>) on one W2 bridge figure (<see cref="InlayFigures"/>).</item>
    /// </list>
    /// </summary>
    public static class BoulleeLook2Style
    {
        public const string WashShader = "NullSpace/SHD_Boullee_LightWash";
        public const string InlayShader = "NullSpace/SHD_Boullee_AnamorphInlay";
        public const string TombMarksModel = "Assets/_Project/Art/Models/Ch5/Look2/SM_Ch5_TombMarks_140.fbx";
        public const string TombStoneId = "Box_D";
        public const string LiftRoom = "Room_D1";
        public const string WashPrefix = "Look2Wash_";
        public const float WashLift = 0.012f;   // metres in front of the stone
        public const float FrameLift = 0.18f;   // a door wash clears the architrave (0.13 m) and attic cornice (0.17 m)

        /// <summary>user item 5: the trial figure (W2's first bridge); the rest keep their chalk until the user decides.</summary>
        public static readonly string[] InlayFigures = { "F_W1" };

        /// <summary>wash id (manifest report.look2) -> latch it follows, delay after the latch (s), light colour, gain.</summary>
        public static readonly Dictionary<string, (string source, float delay, Color colour, float gain)> LatchWashes =
            new Dictionary<string, (string, float, Color, float)>
            {
                // the three locks: a warm light from above on the one carving (N rooms are lamp-lit night rooms)
                ["Lintel_Socket_N1_N"] = ("Sensor_W4", 0f, new Color(1.0f, 0.80f, 0.56f), 2.6f),
                ["Lintel_Socket_N2_N"] = ("Plate_E5", 0f, new Color(1.0f, 0.80f, 0.56f), 2.6f),
                ["Lintel_Socket_N3_N"] = ("D3_Sensor", 0f, new Color(1.0f, 0.80f, 0.56f), 2.6f),
                // W4: the light lands on one arc of the dial, then the side door to the cloister comes up
                ["W4_Dial"] = ("Sensor_W4", 0f, new Color(1.0f, 0.90f, 0.70f), 11.0f),
                ["W4_DoorE"] = ("Sensor_W4", 0.7f, new Color(1.0f, 0.80f, 0.55f), 3.4f),
            };

        [Serializable] sealed class Manifest { public Report report; }
        [Serializable] sealed class Report { public Wash[] look2; }

        [Serializable]
        sealed class Wash
        {
            public string id, kind, motif;
            public float[] c, n, u;
            public float w, h, r, rw, a0, a1, iw, ih;
        }

        public static void Decorate(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            int washes = 0;
            foreach (KeyValuePair<string, BoulleeCompiledRoom> kv in compiled)
            {
                if (!ctx.Rooms.TryGetValue(kv.Key, out Transform root)) continue;
                string path = $"{BoulleeCompiledRoom.FolderOf(ctx.Level.levelId, kv.Key)}/manifest.json";
                if (!File.Exists(path)) continue;
                Manifest m = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
                if (m?.report?.look2 == null) continue;
                foreach (Wash w in m.report.look2)
                    if (AddLatchWash(root, w)) washes++;
            }
            int lift = LiftWashes(ctx, compiled);
            bool marks = TombMarks(ctx);
            int inlays = Inlays(ctx);
            int timed = TimedBridges(ctx);
            bool plate = SensorPlate(ctx);
            int dust = SunDust(ctx);
            int far = FarSilhouette(ctx);
            bool moon = S1Moon(ctx);
            bool forming = DoorForming(ctx);
            BoulleeBridgeStateStyle.Decorate(ctx);                 // round 3: every bridge's three states
            Debug.Log($"[BoulleeLook2Style] {ctx.Level.levelId}: {washes} latch wash(es), {lift} lift wall wash(es), " +
                      $"tomb marks {(marks ? "on" : "off")}, {inlays} inlay figure(s), {timed} timed bridge inlay set(s), " +
                      $"sensor plate {(plate ? "mid-tone" : "default")}, {dust} dust mote(s), {far} far mass(es) over S1, S1 moon {(moon ? "maria" : "off")}, " +
                      $"first door forming {(forming ? "on" : "off")}");
        }

        static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

        static bool AddLatchWash(Transform root, Wash w)
        {
            if (!LatchWashes.TryGetValue(w.id, out var spec))
            {
                Debug.LogWarning($"[BoulleeLook2Style] {root.name}: wash {w.id} has no latch; skipped");
                return false;
            }
            int mode = w.kind == "arc" ? 1 : w.kind == "frame" ? 2 : 0;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2Wash_{w.id}", WashShader);
            mat.SetColor("_Colour", spec.colour);
            mat.SetFloat("_Gain", spec.gain);
            mat.SetFloat("_Mode", mode);
            mat.SetVector("_Size", new Vector4(w.w, w.h, 0f, 0f));
            mat.SetFloat("_Soft", mode == 1 ? 0.012f : 0.06f);
            mat.SetVector("_Arc", new Vector4(w.r, w.rw, w.a0, w.a1));
            mat.SetVector("_Hole", new Vector4(w.iw, w.ih, 0f, 0f));
            EditorUtility.SetDirty(mat);
            Vector3 n = V(w.n).normalized;
            Vector3 c = V(w.c) + n * (mode == 2 ? FrameLift : WashLift);
            MeshRenderer r = Quad(root, WashPrefix + w.id, c, n, w.w, w.h, mat);
            BoulleeLightWash wash = r.gameObject.AddComponent<BoulleeLightWash>();
            wash.Configure(BoulleeLightWash.Trigger.Latch, spec.source, new Renderer[] { r }, delaySeconds: spec.delay);
            return true;
        }

        /// <summary>A quad centred at room-local <paramref name="c"/>, facing <paramref name="n"/> (into the room), w wide
        /// along the wall, h tall (v = up), uv 0..1; parented under the room's Geometry (no collider).</summary>
        static MeshRenderer Quad(Transform root, string name, Vector3 c, Vector3 n, float w, float h, Material mat)
        {
            Vector3 up = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(up, n).normalized;
            Vector3 v = Vector3.Cross(n, u).normalized;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                c - u * (w / 2) - v * (h / 2), c + u * (w / 2) - v * (h / 2),
                c + u * (w / 2) + v * (h / 2), c - u * (w / 2) + v * (h / 2),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            int[] tris = { 0, 1, 2, 0, 2, 3 };
            Vector3 face = Vector3.Cross(mesh.vertices[1] - mesh.vertices[0], mesh.vertices[2] - mesh.vertices[0]);
            // Unity: a triangle is front-facing when clockwise seen from the viewer (left-handed), i.e. its
            // (b - a) x (c - a) points towards the viewer
            if (Vector3.Dot(face, n) < 0f) tris = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            Transform parent = root.Find(GreyboxRoomBuilder.GeometryName) ?? root;
            go.transform.SetParent(parent, false);
            // room-local -> the parent's space (Geometry is the room's own frame)
            Matrix4x4 toParent = parent.worldToLocalMatrix * root.localToWorldMatrix;
            Vector3[] vs = mesh.vertices;
            for (int i = 0; i < vs.Length; i++) vs[i] = toParent.MultiplyPoint3x4(vs[i]);
            mesh.vertices = vs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        /// <summary>D1 (user item 4): the four walls of the well brighten behind the rising return lift.</summary>
        static int LiftWashes(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (!compiled.ContainsKey(LiftRoom) || !ctx.Rooms.TryGetValue(LiftRoom, out Transform root)) return 0;
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == LiftRoom);
            D1ReturnLift lift = root.GetComponentInChildren<D1ReturnLift>(true);
            if (room == null || lift == null) return 0;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2Wash_D1Lift", WashShader);
            mat.SetColor("_Colour", new Color(1.0f, 0.86f, 0.66f));
            mat.SetFloat("_Gain", 1.8f);
            mat.SetFloat("_Mode", 3f);
            mat.SetFloat("_Soft", 0.05f);
            mat.SetVector("_Band", new Vector4(1.6f, 9f, 0f, 0f));
            float hx = room.size.x / 2f, hz = room.size.z / 2f, H = room.size.y;
            var renderers = new List<Renderer>();
            foreach ((Vector3 c, Vector3 n, float w) in new[]
                     {
                         (new Vector3(0, H / 2, hz - WashLift), Vector3.back, room.size.x),
                         (new Vector3(0, H / 2, -hz + WashLift), Vector3.forward, room.size.x),
                         (new Vector3(hx - WashLift, H / 2, 0), Vector3.left, room.size.z),
                         (new Vector3(-hx + WashLift, H / 2, 0), Vector3.right, room.size.z),
                     })
            {
                MeshRenderer r = Quad(root, $"{WashPrefix}D1Lift_{renderers.Count}", c, n, w, H, mat);
                mat.SetVector("_Size", new Vector4(w, H, 0f, 0f));
                renderers.Add(r);
            }
            EditorUtility.SetDirty(mat);
            var go = new GameObject($"{WashPrefix}D1Lift");
            go.transform.SetParent(root.Find(GreyboxRoomBuilder.GeometryName) ?? root, false);
            go.AddComponent<BoulleeLightWash>().Configure(BoulleeLightWash.Trigger.Lift, null, renderers.ToArray(), d1Lift: lift);
            return renderers.Count;
        }

        /// <summary>user item 6: the tomb stone's grooves and stud, parented to the movable box (moves with it).</summary>
        static bool TombMarks(LevelBuildContext ctx)
        {
            var entry = ctx.Objects.FirstOrDefault(o => o.layout != null && o.layout.id == TombStoneId);
            if (entry.go == null) return false;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TombMarksModel);
            if (model == null)
            {
                Debug.LogWarning($"[BoulleeLook2Style] {TombMarksModel} missing; tomb stone left plain");
                return false;
            }
            Renderer box = entry.go.GetComponentInChildren<Renderer>();
            if (box == null) return false;
            Bounds b = box.bounds;
            var marks = (GameObject)UnityEngine.Object.Instantiate(model);
            marks.name = "TombMarks";
            foreach (Collider col in marks.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
            marks.transform.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), entry.go.transform.rotation);
            float scale = b.size.y / entry.layout.size;    // = 1 unless the box is drawn larger than its cube
            marks.transform.localScale = Vector3.one * scale;
            marks.transform.SetParent(entry.go.transform, true);
            Material prop = BoulleeShadowHallStyle.PropMaterial();
            foreach (Renderer r in marks.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = prop;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return true;
        }

        /// <summary>user batch 2 item 1: copper inlay pairs down each timed bridge (BoulleeTimedBridgeLook).</summary>
        public const int TimedInlayPairs = 6;

        public const string FormingFigure = "F_S1", FormingSocket = "Socket_S1_1", FormShader = "NullSpace/SHD_Boullee_FormLine";

        /// <summary>user batch 2 item 3 (study D02_FS1_real): S1's first door forms when it becomes real (a light line
        /// along the outline, then stone-joint shadows on the lintel and jambs). Only this one door.</summary>
        static bool DoorForming(LevelBuildContext ctx)
        {
            if (!ctx.Rooms.TryGetValue(FarRoom, out Transform s1) || Shader.Find(FormShader) == null) return false;
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            AnamorphFigure fig = UnityEngine.Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(f => f.gameObject.scene == scene && f.Id == FormingFigure);
            Transform socket = s1.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == FormingSocket);
            if (fig == null || socket == null) return false;
            Material line = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2FormLine", FormShader);
            line.SetColor("_Colour", new Color(2.4f, 2.0f, 1.5f));
            line.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.One);
            line.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.One);
            line.SetFloat("_Mode", 0f);
            EditorUtility.SetDirty(line);
            Material shadow = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2FormShadow", FormShader);
            shadow.SetColor("_Colour", new Color(0.20f, 0.19f, 0.185f));
            shadow.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.DstColor);
            shadow.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.Zero);
            shadow.SetFloat("_Mode", 1f);
            EditorUtility.SetDirty(shadow);
            var go = new GameObject("Look2_S1DoorForming");
            go.transform.SetParent(s1.Find("Geometry") ?? s1, false);
            go.AddComponent<BoulleeDoorForming>().Configure(fig, socket, line, shadow);
            return true;
        }

        /// <summary>user batch 2 item 1: every timed bridge figure counts its linger down in copper inlays (no blink).</summary>
        static int TimedBridges(LevelBuildContext ctx)
        {
            if (ctx.Level.figures == null) return 0;
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            var figures = UnityEngine.Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.gameObject.scene == scene).ToDictionary(f => f.Id);
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2CopperInlay", "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", BoulleeTimedBridgeLook.Spent);
            EditorUtility.SetDirty(mat);
            int n = 0;
            foreach (FigureLayout f in ctx.Level.figures)
            {
                if (!f.IsBridge || !f.timed || !figures.TryGetValue(f.id, out AnamorphFigure fig) || fig.Bridge == null) continue;
                Transform plank = fig.Bridge.transform;
                Renderer visual = plank.GetComponentsInChildren<Renderer>(true).FirstOrDefault();
                Vector3 along = f.to - f.from;
                float seg = along.magnitude / TimedInlayPairs;
                var a = new Renderer[TimedInlayPairs];
                var b = new Renderer[TimedInlayPairs];
                float len = along.magnitude;
                for (int i = 0; i < TimedInlayPairs; i++)
                {
                    // plank-local (its forward runs from -> to, origin at the slab's centre): on the top face, 4 mm proud
                    float z = -len / 2f + (i + 0.5f) * seg;
                    float y = AnamorphGameplayBuilder.PlankThickness / 2f + AnamorphGameplayBuilder.PlankVisualLift + 0.002f;
                    for (int s = 0; s < 2; s++)
                    {
                        float sg = s == 0 ? -1f : 1f;
                        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                        go.name = $"Look2Copper_{f.id}_{(s == 0 ? "L" : "R")}{i}";
                        go.transform.SetParent(plank, false);
                        go.transform.localPosition = new Vector3(sg * (f.width * 0.5f - 0.09f), y, z);
                        go.transform.localRotation = Quaternion.identity;
                        go.transform.localScale = new Vector3(0.035f, 0.008f, seg - 0.14f);
                        var r = go.GetComponent<MeshRenderer>();
                        r.sharedMaterial = mat;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        r.receiveShadows = false;
                        (s == 0 ? a : b)[i] = r;
                    }
                }
                BoulleeTimedBridgeLook look = fig.GetComponent<BoulleeTimedBridgeLook>();
                if (look == null) look = fig.gameObject.AddComponent<BoulleeTimedBridgeLook>();
                look.Configure(fig, visual, a, b);
                n++;
            }
            return n;
        }

        public const string DustShader = "NullSpace/SHD_Boullee_SunDust";
        public const string DustRoom = "Room_W2";
        /// <summary>user batch 2 item 5: the W2 skylight over the highest terrace (W2_TerraceN4), room-local x range, z
        /// half width, crown height (= the compiled room's report.skylights / vault crown), the beam's dusty y range.</summary>
        public static readonly Vector2 DustSkylightX = new Vector2(-31.39f, -24.61f);
        public const float DustSkylightHalfZ = 1.208f, DustCrown = 30.82f, DustLowY = 12.3f, DustHighY = 22f;
        public const int DustMotes = 700;

        /// <summary>user batch 2 item 5: a faint dust in the sunbeam of the skylight over W2's highest terrace.</summary>
        static int SunDust(LevelBuildContext ctx)
        {
            if (!ctx.Rooms.TryGetValue(DustRoom, out Transform root) || Shader.Find(DustShader) == null || ctx.Level.sun == null) return 0;
            Vector3 sun = ctx.Level.sun.direction.normalized;
            if (sun.y > -0.2f) return 0;
            var rng = new System.Random(5291);
            float R() => (float)rng.NextDouble();
            var verts = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < DustMotes; i++)
            {
                var top = new Vector3(Mathf.Lerp(DustSkylightX.x, DustSkylightX.y, R()), DustCrown, (R() * 2f - 1f) * DustSkylightHalfZ);
                float y = Mathf.Lerp(DustLowY, DustHighY, Mathf.Pow(R(), 0.7f));
                Vector3 c = top + sun * ((DustCrown - y) / -sun.y);
                int b = verts.Count;
                var data = new Vector2(R(), Mathf.Lerp(0.003f, 0.007f, R()));
                foreach (Vector2 k in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) })
                {
                    verts.Add(c); uv.Add(k); uv2.Add(data);
                }
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = "Look2_SunDust_W2" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv2); mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(new Vector3((DustSkylightX.x + DustSkylightX.y) / 2f, (DustLowY + DustCrown) / 2f, 2f), new Vector3(10f, 22f, 10f));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2SunDust", DustShader);
            EditorUtility.SetDirty(mat);
            var go = new GameObject("Look2_SunDust");
            go.transform.SetParent(root.Find(GreyboxRoomBuilder.GeometryName) ?? root, false);
            go.transform.SetPositionAndRotation(root.position, root.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.AddComponent<BoulleeSunDust>().Configure(r);
            return DustMotes;
        }

        public const string FarShader = "NullSpace/SHD_Boullee_FarMass";
        public const string FarRoom = "Room_S1";
        /// <summary>Ch5_Study_v1 §3 option A (user decision 2026-11-29): world centre / size of the long plinth and the
        /// thick wall (= the apse behind the deep eaves), and the sphere's centre / radius. Stand-in values (nearer and
        /// larger than N5 so it is recognised from S1), all inside S1's 160 m sky.</summary>
        public static readonly Vector3 FarPlinthCentre = new Vector3(0f, 7f, -57f), FarPlinthSize = new Vector3(220f, 28f, 10f);
        public static readonly Vector3 FarWallCentre = new Vector3(0f, 14f, -41f), FarWallSize = new Vector3(84f, 42f, 22f);
        public static readonly Vector3 FarSphereCentre = new Vector3(0f, 66f, 4f);
        public const float FarSphereRadius = 45f;

        /// <summary>Ch5_Study_v1 §3 option A: the plinth, the thick wall and the sphere seen over S1's facade
        /// (BoulleeFarSilhouette draws them only for the player camera with the player in S1).</summary>
        static int FarSilhouette(LevelBuildContext ctx)
        {
            if (!ctx.Rooms.TryGetValue(FarRoom, out Transform s1) || Shader.Find(FarShader) == null) return 0;
            NullSpace.Rooms.RoomLayout layout = ctx.Level.rooms.FirstOrDefault(r => r.roomId == FarRoom);
            if (layout == null) return 0;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2FarMass", FarShader);
            EditorUtility.SetDirty(mat);
            var root = new GameObject("Look2_FarSilhouette");
            root.transform.SetParent(s1.Find(GreyboxRoomBuilder.GeometryName) ?? s1, false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            Renderer Mass(string name, Mesh mesh, Vector3 centre, Vector3 scale)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(centre, Quaternion.identity);
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                // saved off: drawn only while BoulleeFarSilhouette turns it on (player camera, player in S1); a scene
                // that loses the component (the menu backdrops strip it) must never show the masses
                r.enabled = false;
                return r;
            }
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(cube);
            var parts = new[]
            {
                // linear, HDR where needed: measured through the level's exposure / tonemapping in engine shots so
                // the plinth sits ~0.15 below the day sky, the wall a step darker, the ball light with a soft terminator;
                // at night the moon (east, in front) lights the ball's right side and the masses sit just above the sky
                new BoulleeFarSilhouette.Part { renderer = Mass("Far_Plinth", cubeMesh, FarPlinthCentre, FarPlinthSize),
                    day = new Color(0.74f, 0.735f, 0.71f), night = new Color(0.075f, 0.082f, 0.11f), shadeDay = 0.9f, shadeNight = 0.6f, rimNight = 1.5f },
                new BoulleeFarSilhouette.Part { renderer = Mass("Far_Wall", cubeMesh, FarWallCentre, FarWallSize),
                    day = new Color(0.60f, 0.585f, 0.56f), night = new Color(0.13f, 0.14f, 0.19f), shadeDay = 0.72f, shadeNight = 0.45f, rimNight = 1.5f, rimSides = true },
                new BoulleeFarSilhouette.Part { renderer = Mass("Far_Sphere", SphereMesh(), FarSphereCentre, Vector3.one * FarSphereRadius),
                    day = new Color(1.05f, 1.03f, 0.98f), night = new Color(1.0f, 1.1f, 1.45f), shadeDay = 0.42f, shadeNight = 0.07f },
            };
            Vector3 c = layout.position + Vector3.up * (layout.size.y / 2f);
            var bounds = new Bounds(c, layout.size + Vector3.one * 0.6f);
            root.AddComponent<BoulleeFarSilhouette>().Configure(parts, bounds);
            return parts.Length;
        }

        public const string S1MoonName = "Look2_S1Moon";
        /// <summary>S1's moon: angular radius (deg; the compiled disc was 1.6) and the c5-look3 maria / aureole values
        /// (_Mare, _Aureole exist once c5-look3's SHD_Boullee_Moon is merged; until then the shader ignores them and
        /// draws its faint mottle). Disc kept below the tonemapper's shoulder so the seas are not burnt out.</summary>
        public const float S1MoonDiscDeg = 2.0f, S1MoonGlowDeg = 9f, S1MoonMare = 1f, S1MoonAureole = 0.4f;
        public static readonly Color S1MoonDisc = new Color(0.60f, 0.64f, 0.72f), S1MoonGlow = new Color(0.05f, 0.065f, 0.10f);

        /// <summary>user (2026-11-29): S1's night moon with H1's moon face (SHD_Boullee_Moon), see BoulleeS1Moon.</summary>
        static bool S1Moon(LevelBuildContext ctx)
        {
            if (!ctx.Level.sun.HasNight || !ctx.Rooms.TryGetValue(FarRoom, out Transform s1) || Shader.Find(BoulleeLevelStyle.MoonShader) == null) return false;
            NullSpace.Rooms.RoomLayout layout = ctx.Level.rooms.FirstOrDefault(r => r.roomId == FarRoom);
            if (layout == null) return false;
            var go = new GameObject(S1MoonName);
            go.transform.SetParent(s1.Find(GreyboxRoomBuilder.GeometryName) ?? s1, false);
            go.transform.localScale = Vector3.one * 600f;           // vertices ignored by the shader; never culled
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = go.AddComponent<MeshRenderer>();
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2S1Moon", BoulleeLevelStyle.MoonShader);
            mat.SetColor("_Disc", S1MoonDisc);
            mat.SetColor("_Glow", S1MoonGlow);
            mat.SetFloat("_DiscDeg", S1MoonDiscDeg);
            mat.SetFloat("_GlowDeg", S1MoonGlowDeg);
            mat.SetFloat("_Mare", S1MoonMare);
            mat.SetFloat("_Aureole", S1MoonAureole);
            mat.SetFloat("_MoonPeak", BoulleeDomeReveal.MoonPeak);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            Vector3 c = layout.position + Vector3.up * (layout.size.y / 2f);
            go.AddComponent<BoulleeS1Moon>().Configure(r, -ctx.Level.sun.night.direction.normalized, BoulleeDomeReveal.MoonPeak,
                new Bounds(c, layout.size + Vector3.one * 0.6f));
            return true;
        }

        /// <summary>A unit UV sphere fine enough for a 45 m ball seen from 100 m (the built-in sphere's facets show).</summary>
        static Mesh SphereMesh(int lon = 128, int lat = 64)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float th = Mathf.PI * j / lat;
                for (int i = 0; i <= lon; i++)
                {
                    float ph = 2f * Mathf.PI * i / lon;
                    var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    v.Add(p); n.Add(p);
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + lon + 1;
                    tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            var m = new Mesh { name = "Look2_FarSphere" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        public const string PlateSensorId = "D3_Sensor";
        /// <summary>Ch5_Study_v1 §4 (D3): the lit plate in a middle tone (the beam's own spot stays the brightest thing on it).</summary>
        public static readonly Color PlateLitColour = new Color(0.56f, 0.52f, 0.46f);

        /// <summary>Ch5_Study_v1 §4: D3's sensor plate gets its own lit material in a middle tone (the shared greybox lit
        /// material is not changed; the sensor's size, centre and judgement are untouched).</summary>
        static bool SensorPlate(LevelBuildContext ctx)
        {
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            LightSensor sensor = UnityEngine.Object.FindObjectsByType<LightSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s.gameObject.scene == scene && s.Id == PlateSensorId);
            if (sensor == null) return false;
            Material lit = GreyboxLevelStyle.GetOrCreateUnlitMaterial($"{BoulleeLevelStyle.MaterialPrefix}Look2SensorLit_{PlateSensorId}", PlateLitColour);
            var so = new SerializedObject(sensor);
            so.FindProperty("lit").objectReferenceValue = lit;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>user item 5 (trial): the figures in <see cref="InlayFigures"/> drawn as a mineral inlay.</summary>
        static int Inlays(LevelBuildContext ctx)
        {
            if (ctx.Level.figures == null || Shader.Find(InlayShader) == null) return 0;
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            var figures = UnityEngine.Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.gameObject.scene == scene).ToDictionary(f => f.Id);
            int n = 0;
            foreach (FigureLayout f in ctx.Level.figures)
            {
                if (!InlayFigures.Contains(f.id) || !f.IsBridge || !figures.TryGetValue(f.id, out AnamorphFigure fig)) continue;
                Vector3 along = f.to - f.from;
                Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
                float planks = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / AnamorphGameplayBuilder.PlankStep));
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}AnamorphInlay_{f.id}", InlayShader);
                mat.SetVector("_Eye", f.eye);
                mat.SetVector("_From", f.from);
                mat.SetVector("_Along", along);
                mat.SetVector("_Side", side);
                mat.SetVector("_Bridge", new Vector4(f.width, AnamorphGameplayBuilder.BridgeBar, planks, 0f));
                EditorUtility.SetDirty(mat);
                BoulleePaintLook paint = fig.GetComponent<BoulleePaintLook>();
                if (paint != null) UnityEngine.Object.DestroyImmediate(paint);
                BoulleeInlayLook look = fig.GetComponent<BoulleeInlayLook>();
                if (look == null) look = fig.gameObject.AddComponent<BoulleeInlayLook>();   // not ??: Unity's fake null
                look.Configure(mat);
                n++;
            }
            return n;
        }
    }
}
