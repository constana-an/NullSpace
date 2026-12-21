using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch7 slice fixes (user verdict 2026-12-08, concept v0.2 §0 items 1–2), greybox look only, renderers and lights only
    /// (no colliders; <see cref="LevelPresentationBuilder.Decorate"/> checks):
    /// <list type="bullet">
    /// <item>every light sensor that wants the moon-blue gel is drawn as a large crescent (<see cref="SensorEmblem"/>:
    /// dark with a moon-blue outline until lit, pulsing when the wrong gel is on it, glowing when lit); the sensor's own
    /// square is hidden behind it (it stays the gameplay target);</item>
    /// <item>a ch7 greybox level's foyer (<see cref="FoyerRoomId"/>) gets the things that make it the foyer when seen
    /// through the painted door from a few steps away: a marble checker floor, a red runner from the stage door, a low
    /// brass chandelier with warm bulbs and its own light, two wall sconces.</item>
    /// </list>
    /// Only levels with cues, follow spots or carry (ch7): every other scene is unchanged.
    /// </summary>
    public static class C7GreyboxDressing
    {
        public const string FoyerRoomId = "Room_FOYER";
        public const string FoyerRootName = "C7_FoyerDressing";
        public const string ChandelierName = "C7_Foyer_Chandelier";
        public const string CompartmentPrefix = "C7_Compartment_";

        /// <summary>Foyer chandelier (P2b act 0 review, user 2026-12-09): room-local x / z of its rod and the bottom of its
        /// drop (≈4 m). Off the spawn → ticket-gate sightline (to the right of it, near the north wall) and still in
        /// front of the main door (101), so through the painted door (P8, act 2) it shows a few steps back.</summary>
        public static readonly Vector3 ChandelierLocal = new Vector3(2.0f, 4.0f, 3.7f);
        public const string EmblemPrefix = "SensorEmblem_";

        /// <summary>Moon emblem: outer radius, bite offset / radius (m); the sensor centre sits mid-way across the thick part.</summary>
        public const float MoonRadius = 1.0f, MoonBite = 0.75f, MoonBiteRadius = 1.0f, MoonLine = 0.07f;

        public static void Apply(LevelBuildContext ctx)
        {
            // P2b (2026-12-08): the big level's overture has carry but no cues / spots yet; its foyer is the same foyer
            if (ctx?.Level == null || (!ctx.Level.HasCues && !ctx.Level.HasFollowSpots && !ctx.Level.HasCarry)) return;
            BuildEmblems(ctx);
            if (ctx.Rooms.TryGetValue(FoyerRoomId, out Transform foyer))
                foreach (RoomLayout room in ctx.Level.rooms)
                    if (room.roomId == FoyerRoomId) BuildFoyer(foyer, room);
            PaintFlats(ctx);
            BuildCompartments(ctx);
            SymbolSigns();
        }

        /// <summary>
        /// Level signs made of item marks (P2b intermission, 2026-12-09: the green salon painting's rows ★◐★ / ◐★★ / ★★◐,
        /// the page clip's ◐ ≡ ∩ ♫, the fly-stair door's ≡ ∩) need the UI font: the greybox sign font (LegacyRuntime)
        /// has no ◐ or ★. Signs without those symbols keep their font.
        /// </summary>
        static void SymbolSigns()
        {
            GameObject signs = GameObject.Find(GreyboxLevelStyle.SignsRootName);
            if (signs == null) return;
            Font font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(LevelGameplayBuilder.ItemMarkFontPath);
            if (font == null) return;
            foreach (TextMesh mesh in signs.GetComponentsInChildren<TextMesh>(true))
            {
                bool symbol = false;
                foreach (string mark in ItemMarks.Symbols) symbol |= mesh.text != null && mesh.text.Contains(mark);
                if (!symbol) continue;
                mesh.font = font;
                mesh.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        // ------------------------------------------------------------------------------------------ compartments

        /// <summary>Codes whose compartment carries no number: side quest N1's 13, the last cell of the cloakroom row (user
        /// 2026-12-20: in the row, like the others, the blank plate only noticed on a closer look).</summary>
        public static readonly HashSet<string> UnnumberedCodes = new HashSet<string> { "13" };

        /// <summary>
        /// Cloakroom lockers (P2b act 0 review, user 2026-12-09): a platform driven by a coded item slot (locker 07's
        /// door, <c>drivenBy: Locker_07</c>) is one compartment of a row; every other slot of that room taking the same
        /// kind with a code gets a matching render-only door at the same offset from its slot, with its code on it, and
        /// thin dividers separate the columns from the slot height up to the tallest Block behind them. A moving door
        /// carries its own number (a child of the platform), so opening it never hides the number. A row may hold more
        /// than one moving door (N1's 13): the row is dressed once, from the first, and a slot that drives a door of its
        /// own gets no static one. <see cref="UnnumberedCodes"/> get the door without the number.
        /// </summary>
        static void BuildCompartments(LevelBuildContext ctx)
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material divider = Lit("MAT_Greybox_C7_LockerDivider", new Color(0.2f, 0.17f, 0.15f), 0.3f);
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.platforms == null || room.itemSlots == null || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                var dressed = new HashSet<string>();
                foreach (PlatformLayout p in room.platforms)
                {
                    ItemSlotLayout driver = room.itemSlots.Find(s => s.id == p.drivenBy);
                    if (driver?.accepts == null || string.IsNullOrEmpty(driver.accepts.code) || dressed.Contains(driver.id)) continue;
                    // a row = the slots beside the driver, facing the same way at the same depth and height. A tray on the
                    // counter is no part of it.
                    bool InRow(ItemSlotLayout s) => s != driver && s.accepts != null && s.accepts.kind == driver.accepts.kind
                        && !string.IsNullOrEmpty(s.accepts.code) && Mathf.Approximately(s.yaw, driver.yaw)
                        && Mathf.Abs(s.position.z - driver.position.z) < 0.01f && Mathf.Abs(s.position.y - driver.position.y) < 0.01f;
                    if (!room.itemSlots.Exists(InRow)) continue;
                    MovingPlatform Moving(string id)
                    {
                        foreach (MovingPlatform m in root.GetComponentsInChildren<MovingPlatform>(true)) if (m.Id == id) return m;
                        return null;
                    }
                    MovingPlatform moving = Moving(p.id);
                    if (moving == null) continue;
                    Renderer deck = moving.transform.Find($"Platform_{p.id}_Deck")?.GetComponent<Renderer>();
                    Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName) ?? root;
                    Vector3 offset = p.center + Vector3.up * (p.size.y * 0.5f) - driver.position; // door centre from its slot
                    float front = -p.size.z * 0.5f - 0.004f;
                    float letter = Mathf.Min(p.size.x, p.size.y) * 0.42f;
                    void Numbered(Transform parent, Vector3 at, string code)
                    {
                        if (!UnnumberedCodes.Contains(code)) Number(parent, $"{CompartmentPrefix}Number_{code}", at, code, letter);
                    }
                    Numbered(moving.transform, new Vector3(0f, 0f, front), driver.accepts.code);
                    dressed.Add(driver.id);
                    var columns = new List<float> { driver.position.x };
                    foreach (ItemSlotLayout s in room.itemSlots)
                    {
                        if (!InRow(s)) continue;
                        columns.Add(s.position.x);
                        PlatformLayout own = room.platforms.Find(o => o.drivenBy == s.id);
                        if (own != null)
                        {
                            // its own moving door (the row's look comes from the platform deck, as 07's)
                            dressed.Add(s.id);
                            MovingPlatform m = Moving(own.id);
                            if (m != null) Numbered(m.transform, new Vector3(0f, 0f, -own.size.z * 0.5f - 0.004f), s.accepts.code);
                            continue;
                        }
                        Vector3 c = s.position + offset;
                        Renderer panel = Box(geometry, $"{CompartmentPrefix}Door_{s.accepts.code}", c, p.size - new Vector3(0.002f, 0.002f, 0.002f), cube,
                            deck != null ? deck.sharedMaterial : divider, false);
                        Numbered(panel.transform.parent, c + new Vector3(0f, 0f, front), s.accepts.code);
                    }
                    columns.Sort();
                    float half = columns.Count > 1 ? (columns[1] - columns[0]) * 0.5f : p.size.x * 0.5f;
                    float faceZ = p.center.z + p.size.z * 0.5f;      // the lockers' face (the door stands in front of it)
                    float bottom = driver.position.y - 0.002f; // 2 mm into the ledge, not in its top plane
                    var edges = new List<float>();
                    for (int i = 0; i < columns.Count; i++) edges.Add(columns[i] - half);
                    edges.Add(columns[columns.Count - 1] + half);
                    foreach (float x in edges)
                    {
                        float top = bottom + p.size.y;
                        foreach (FixtureLayout f in room.fixtures)
                        {
                            if (!f.IsBlock) continue;
                            Vector3 lo = f.center - f.size * 0.5f, hi = f.center + f.size * 0.5f;
                            if (lo.z >= faceZ - 0.01f && lo.x <= x + 0.01f && hi.x >= x - 0.01f) top = Mathf.Max(top, hi.y);
                        }
                        // back 1 cm into the lockers (not in the plane of their face and the moving door's back), so the top
                        // stays 2 mm under theirs
                        top -= 0.002f;
                        Box(geometry, $"{CompartmentPrefix}Divider_{x:0.00}", new Vector3(x, (bottom + top) * 0.5f, faceZ - p.size.z * 0.6f + 0.005f),
                            new Vector3(0.025f, top - bottom, p.size.z * 1.2f + 0.01f), cube, divider, false);
                    }
                }
            }
        }

        static void Number(Transform parent, string name, Vector3 localPosition, string text, float letterHeight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = letterHeight / 6.4f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = NullSpacePalette.Navy;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mesh.font.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------------------------------ scenery flats

        /// <summary>
        /// Every platform a cue moves that is a flat (one thin horizontal side) gets a night sky painted on its face
        /// toward the room's centre: navy with a lighter range of hills and a few stars, children of the platform, so a
        /// flat flying in reads as the moonscape coming down (through the wing door too).
        /// </summary>
        static void PaintFlats(LevelBuildContext ctx)
        {
            HashSet<string> cued = ctx.Level.CuePlatformIds();
            if (cued.Count == 0) return;
            Material sky = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_FlatSky", new Color(0.12f, 0.15f, 0.3f));
            Material hills = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_FlatHills", new Color(0.32f, 0.38f, 0.58f));
            Material star = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_FlatStar", new Color(0.95f, 0.95f, 0.85f));
            var temp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Mesh quad = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            foreach (MovingPlatform p in Object.FindObjectsByType<MovingPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!cued.Contains(p.Id) || !p.TryGetComponent(out BoxCollider box)) continue;
                Vector3 s = box.size;
                if (s.z > 0.4f || s.x < 1f || s.y < 1f) continue; // only thin flats (thin along the room's Z)
                RoomShell shell = p.GetComponentInParent<RoomShell>();
                Vector3 toCentre = shell != null ? shell.transform.InverseTransformPoint(shell.PivotWorld) - p.transform.localPosition : Vector3.back;
                float side = toCentre.z >= 0f ? 1f : -1f;
                float face = side * (s.z * 0.5f + 0.004f);
                Quaternion look = Quaternion.LookRotation(new Vector3(0f, 0f, -side), Vector3.up); // quad's front faces the room
                Renderer Quad(string name, Vector3 at, Vector2 size, Material m, float lift)
                {
                    var go = new GameObject($"Platform_{p.Id}_{name}");
                    go.transform.SetParent(p.transform, false);
                    go.transform.localPosition = new Vector3(at.x, at.y, face + side * lift);
                    go.transform.localRotation = look;
                    go.transform.localScale = new Vector3(size.x, size.y, 1f);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = m;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    return r;
                }
                Quad("Sky", Vector3.zero, new Vector2(s.x - 0.02f, s.y - 0.02f), sky, 0f);
                // rolling hills along the bottom third (overlapping quads, a little proud of the sky)
                var rng = new System.Random(p.Id.GetHashCode());
                for (int i = 0; i < 4; i++)
                {
                    float w = s.x * 0.45f, h = s.y * (0.18f + 0.08f * (float)rng.NextDouble());
                    float x = -s.x * 0.5f + w * 0.5f + i * (s.x - w) / 3f;
                    Quad($"Hill_{i}", new Vector3(x, -s.y * 0.5f + h * 0.5f + 0.01f, 0f), new Vector2(w, h), hills, 0.002f);
                }
                for (int i = 0; i < 9; i++)
                {
                    float x = ((float)rng.NextDouble() - 0.5f) * (s.x - 0.4f), y = (0.05f + 0.4f * (float)rng.NextDouble()) * s.y;
                    float d = 0.06f + 0.06f * (float)rng.NextDouble();
                    Quad($"Star_{i}", new Vector3(x, y, 0f), new Vector2(d, d), star, 0.004f);
                }
            }
        }

        // ------------------------------------------------------------------------------------------ moon target

        static void BuildEmblems(LevelBuildContext ctx)
        {
            Color wanted = LightBeamSystem.BeamColour("moonblue");
            wanted.a = 1f;
            foreach (LightSensor sensor in Object.FindObjectsByType<LightSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sensor.RequiredColor != "moonblue" || sensor.Room == null) continue;
                Transform geometry = sensor.Room.transform.Find(GreyboxRoomBuilder.GeometryName) ?? sensor.Room.transform;
                Vector3 n = sensor.WorldNormal.normalized;
                Vector3 up = Mathf.Abs(Vector3.Dot(n, sensor.Room.transform.up)) > 0.9f ? sensor.Room.transform.forward : sensor.Room.transform.up;
                var root = new GameObject(EmblemPrefix + sensor.Id).transform;
                root.SetParent(geometry, true);
                root.rotation = Quaternion.LookRotation(-n, up); // local +X = the viewer's right, +Y = up
                // the sensor centre mid-way across the crescent's thick part (bite opens to the right)
                float thickMid = (MoonBite - MoonRadius * 2f) * 0.5f;
                root.position = sensor.WorldCenter - root.right * thickMid;

                Material line = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_EmblemLine", wanted);
                Material face = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_EmblemFace", new Color(0.1f, 0.13f, 0.22f));
                Renderer outline = Part(root, $"{EmblemPrefix}{sensor.Id}_Outline",
                    SensorEmblem.Crescent("SensorEmblem_Outline", MoonRadius, MoonBite, MoonBiteRadius), line, 0.004f);
                Renderer fill = Part(root, $"{EmblemPrefix}{sensor.Id}_Face",
                    SensorEmblem.Crescent("SensorEmblem_Face", MoonRadius - MoonLine, MoonBite, MoonBiteRadius + MoonLine), face, 0.008f);
                root.gameObject.AddComponent<SensorEmblem>().Configure(sensor, outline, fill, wanted);
                // the square stays the beam's target; the crescent is its look
                if (sensor.TryGetComponent(out Renderer square)) square.enabled = false;
            }
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material material, float lift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -lift); // toward the room
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ------------------------------------------------------------------------------------------ foyer

        static void BuildFoyer(Transform roomRoot, RoomLayout room)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName) ?? roomRoot;
            var root = new GameObject(FoyerRootName).transform;
            root.SetParent(geometry, false);
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            var sphereTemp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = sphereTemp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sphereTemp);

            Material marbleLight = Lit("MAT_Greybox_C7_FoyerMarbleLight", new Color(0.93f, 0.9f, 0.83f), 0.6f);
            Material marbleDark = Lit("MAT_Greybox_C7_FoyerMarbleDark", new Color(0.16f, 0.18f, 0.3f), 0.6f);
            Material runner = Lit("MAT_Greybox_C7_FoyerRunner", new Color(0.62f, 0.12f, 0.14f), 0.1f);
            Material brass = Lit("MAT_Greybox_C7_FoyerBrass", new Color(0.78f, 0.6f, 0.33f), 0.7f, metallic: 0.6f);
            Material bulb = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_C7_FoyerBulb", new Color(1f, 0.82f, 0.5f) * 2.2f);

            // marble checker: 1.25 m tiles over the whole floor, a hair above it
            float w = room.size.x, d = room.size.z, tile = 1.25f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / tile)), nz = Mathf.Max(1, Mathf.RoundToInt(d / tile));
            Floor(root, "C7_Foyer_TilesLight", Checker(w, d, nx, nz, 0), marbleLight, 0.002f);
            Floor(root, "C7_Foyer_TilesDark", Checker(w, d, nx, nz, 1), marbleDark, 0.002f);

            // a red runner from the south (stage) door to the north wall
            Box(root, "C7_Foyer_Runner", new Vector3(0f, 0.006f, 0f), new Vector3(1.8f, 0.008f, d), cube, runner, false);

            // the chandelier (user 2026-12-09): its drop's bottom at ~4 m (it hung at head height in the spawn's view of
            // the ticket gate), right of the main door's axis near the north wall: from a few steps back through the
            // painted door it still sits inside the doorway's view, above the runner
            float h = room.size.y;
            var chandelier = new GameObject(ChandelierName).transform;
            chandelier.SetParent(root, false);
            chandelier.localPosition = new Vector3(ChandelierLocal.x, 0f, ChandelierLocal.z);
            float ringY = ChandelierLocal.y + 0.5f;
            const float ringR = 1.0f;
            Box(chandelier, "C7_Foyer_ChandelierRod", new Vector3(0f, (h + ringY) * 0.5f, 0f), new Vector3(0.05f, h - ringY, 0.05f), cube, brass, false);
            Box(chandelier, "C7_Foyer_ChandelierHub", new Vector3(0f, ringY, 0f), new Vector3(0.28f, 0.34f, 0.28f), sphere, brass, false);
            Box(chandelier, "C7_Foyer_ChandelierDrop", new Vector3(0f, ringY - 0.35f, 0f), new Vector3(0.2f, 0.3f, 0.2f), sphere, bulb, false);
            const int arms = 8;
            for (int i = 0; i < arms; i++)
            {
                float a = i * Mathf.PI * 2f / arms;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Renderer arm = Box(chandelier, $"C7_Foyer_ChandelierArm_{i}", new Vector3(0f, ringY, 0f) + dir * ringR * 0.5f,
                    new Vector3(0.04f, 0.04f, ringR), cube, brass, false);
                arm.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                Box(chandelier, $"C7_Foyer_ChandelierCup_{i}", new Vector3(0f, ringY + 0.02f, 0f) + dir * ringR, new Vector3(0.12f, 0.06f, 0.12f), cube, brass, false);
                Box(chandelier, $"C7_Foyer_ChandelierBulb_{i}", new Vector3(0f, ringY + 0.13f, 0f) + dir * ringR, new Vector3(0.13f, 0.18f, 0.13f), sphere, bulb, false);
            }
            var lamp = new GameObject("C7_Foyer_ChandelierLight").AddComponent<Light>();
            lamp.transform.SetParent(chandelier, false);
            lamp.transform.localPosition = new Vector3(0f, ringY - 0.1f, 0f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.8f, 0.55f);
            lamp.range = 9f;
            lamp.intensity = 3.5f;
            lamp.shadows = LightShadows.None;

            // two wall sconces on the north wall, either side of the runner
            float north = d * 0.5f;
            foreach (float x in new[] { -2.6f, 2.6f })
            {
                string side = x < 0 ? "W" : "E";
                Box(root, $"C7_Foyer_SconcePlate_{side}", new Vector3(x, 2.2f, north - 0.03f), new Vector3(0.22f, 0.4f, 0.06f), cube, brass, false);
                Box(root, $"C7_Foyer_SconceBulb_{side}", new Vector3(x, 2.35f, north - 0.15f), new Vector3(0.16f, 0.22f, 0.16f), sphere, bulb, false);
            }
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        static Renderer Box(Transform parent, string name, Vector3 position, Vector3 scale, Mesh mesh, Material material, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        static void Floor(Transform parent, string name, Mesh mesh, Material material, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Upward quads of one checker colour (<paramref name="parity"/> 0 / 1) over a <paramref name="w"/> × <paramref name="d"/> floor.</summary>
        static Mesh Checker(float w, float d, int nx, int nz, int parity)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            float sx = w / nx, sz = d / nz;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if ((i + j) % 2 != parity) continue;
                float x0 = -w * 0.5f + i * sx, z0 = -d * 0.5f + j * sz;
                int k = v.Count;
                v.Add(new Vector3(x0, 0f, z0));
                v.Add(new Vector3(x0, 0f, z0 + sz));
                v.Add(new Vector3(x0 + sx, 0f, z0 + sz));
                v.Add(new Vector3(x0 + sx, 0f, z0));
                t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = parity == 0 ? "C7_FoyerTilesLight" : "C7_FoyerTilesDark" };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
