using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Scene generation for chapter 5's flow marks (<see cref="MonumentGlyphs"/>, lead review 2026-11-29): the compiled
    /// Boullée walls are lit by their bake, not by URP's lights, so the stone inside a groove needs the wall's own light.
    /// For every mark's place (<see cref="NightLockMarkers.Spots"/>, <see cref="EclipseGlyphs.Spots"/>) this renders that
    /// patch of the room's compiled shell with its own shader (an orthographic 16 × 16 view straight at the wall, only the
    /// shell's renderers), in the day look and, in a hall with a night shell (<see cref="BoulleeHallVariant"/>), in the
    /// night look, with the directional lights off (the wall's real-time sun term is the shader's, at run time); light per
    /// unit albedo = colour / (wall key tint × exposure). The values and the compiled rooms'
    /// manifest hashes go into the scene (<see cref="GlyphFillTable"/>), so the game, the membranes' through-views and
    /// the menu backdrops need no camera. The measured values are also kept in a checked-in file
    /// (<see cref="GlyphFillStore"/>) and reused while their key is current, so a generation without a graphics device (a
    /// Release build) gives the same table; a mark whose record is missing or out of date fails that generation. With a
    /// graphics device it is measured for this scene only, with a warning: the file is written only by
    /// <see cref="GlyphFillStore.RemeasureCommand"/>, where any mark that cannot be measured is an error. Otherwise a room
    /// with no compiled shell (or a failed measure) is warned about and falls back to
    /// <see cref="MonumentGlyphs.FallbackDay"/> / Night. A build takes only stored values (BuildScript).
    /// </summary>
    public static class GlyphFillBake
    {
        const int Size = 16;
        const int CaptureLayer = 31;

        public static void Bake(LevelBuildContext ctx)
        {
            if (ctx?.Level == null) return;
            List<RoomShell> rooms = ctx.Rooms.Values.Where(t => t != null).Select(t => t.GetComponent<RoomShell>()).Where(r => r != null).ToList();
            List<MonumentGlyphs.Spot> spots = Spots(ctx.Level, rooms);
            if (spots.Count == 0) return;

            var entries = new List<GlyphFillTable.Entry>();
            List<GlyphFillStore.Record> stored = GlyphFillStore.Load();
            var measured = new List<GlyphFillStore.Record>();
            var problems = new List<string>();
            var files = new Dictionary<string, string>();
            BoulleeHallVariant[] halls = Object.FindObjectsByType<BoulleeHallVariant>(FindObjectsSortMode.None);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // a placeholder shader would measure cyan
            // rendering makes URP add its per-light data to the scene's lights; the measure must leave the scene as it was
            var bare = new HashSet<Light>(Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.GetComponent<UniversalAdditionalLightData>() == null));
            try
            {
                foreach (MonumentGlyphs.Spot spot in spots)
                    entries.Add(Resolve(ctx.Level.levelId, spot, rooms.First(r => r.RoomId == spot.RoomId),
                        halls.FirstOrDefault(h => h.RoomId == spot.RoomId), stored, measured, problems, files));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                foreach (Light l in bare)
                    if (l != null && l.TryGetComponent(out UniversalAdditionalLightData added)) Object.DestroyImmediate(added);
            }

            if (RemeasureAsked) // the file must hold every mark: a fallback is not a measure
                problems.AddRange(entries.Where(e => e.fallback && !string.IsNullOrEmpty(e.glyph))
                    .Select(e => $"{ctx.Level.levelId} {e.glyph}: could not be measured (see the warning above)"));
            bool written = GlyphFillStore.Finish(RemeasureAsked, stored, ctx.Level.levelId, spots.Select(s => s.Glyph).ToList(), measured, problems);
            if (written)
                Debug.Log($"[GlyphFill] {ctx.Level.levelId}: {measured.Count} mark(s) measured; {GlyphFillStore.DataPath} changed: commit it.");
            else if (measured.Count > 0 && !RemeasureAsked)
                Debug.LogWarning($"[GlyphFill] {ctx.Level.levelId}: {GlyphFillStore.DataPath} has no current wall light for "
                    + $"{string.Join(", ", measured.Select(m => m.glyph))}. Measured for this scene only (a build refuses it); "
                    + $"to update the file, run {GlyphFillStore.RemeasureCommand} and commit it.");

            var go = new GameObject(GlyphFillTable.ObjectName);
            go.AddComponent<GlyphFillTable>().Set(entries);
            foreach (GlyphFillTable.Entry e in entries)
                Debug.Log($"[GlyphFill] {ctx.Level.levelId} {e.glyph} ({e.roomId}) day={Fmt(e.day)} night={Fmt(e.night)}"
                    + (e.fallback ? " FALLBACK" : $" {e.source.ToString().ToLowerInvariant()} hash={e.hash} key={e.key}"));
        }

        /// <summary>
        /// Every mark of <paramref name="level"/> whose wall light is measured: the one list for generation and for the
        /// build's check. Reads only serialized data (the level JSON; the shells' transforms, doors and sockets, scale
        /// factor): no Awake needed, so a saved scene opened in the Editor gives the same list as generation.
        /// </summary>
        public static List<MonumentGlyphs.Spot> Spots(LevelLayout level, IEnumerable<RoomShell> rooms)
        {
            var spots = new List<MonumentGlyphs.Spot>();
            if (level == null || rooms == null) return spots;
            List<RoomShell> list = rooms.Where(r => r != null).ToList();
            spots.AddRange(NightLockMarkers.Spots(level, list));
            spots.AddRange(EclipseGlyphs.Spots(level.levelId, list));
            spots.AddRange(NightStarMap.Spots(level, list));
            spots.AddRange(TimeDoorGlyphs.Spots(level, list));
            return spots;
        }

        static string Fmt(Color c) => $"({c.r:F3}, {c.g:F3}, {c.b:F3})";

        /// <summary>The compiled room's manifest hash, or null without a compiled room.</summary>
        public static string ManifestHash(string levelId, string compiledRoomId)
        {
            string path = $"{BoulleeLevelStyle.CompiledFolder}/{levelId}/{compiledRoomId}/manifest.json";
            if (!File.Exists(path)) return null;
            const string key = "\"hash\":";
            string text = File.ReadAllText(path);
            int i = text.IndexOf(key, System.StringComparison.Ordinal);
            if (i < 0) return null;
            int a = text.IndexOf('"', i + key.Length), b = a >= 0 ? text.IndexOf('"', a + 1) : -1;
            return a >= 0 && b > a ? text.Substring(a + 1, b - a - 1) : null;
        }

        static GlyphFillTable.Entry Fallback(string levelId, MonumentGlyphs.Spot spot, string why)
        {
            Debug.LogWarning($"[GlyphFill] {levelId} {spot.Glyph} ({spot.RoomId}): {why}; the groove uses the fallback wall light.");
            return new GlyphFillTable.Entry
            {
                glyph = spot.Glyph, roomId = spot.RoomId, hash = "", key = "", source = GlyphFillTable.Source.Fallback,
                day = MonumentGlyphs.FallbackDay, night = MonumentGlyphs.FallbackNight,
            };
        }

        static GlyphFillTable.Entry FromRecord(GlyphFillStore.Record r, GlyphFillTable.Source source) => new GlyphFillTable.Entry
        {
            glyph = r.glyph, roomId = r.room, hash = r.hash, key = r.key, source = source,
            day = GlyphFillStore.ParseColor(r, night: false), night = GlyphFillStore.ParseColor(r, night: true),
        };

        /// <summary>One mark: its stored light while the key is current, else measured now (added to
        /// <paramref name="measured"/>); without a graphics device that is a problem, not a fallback.</summary>
        static GlyphFillTable.Entry Resolve(string levelId, MonumentGlyphs.Spot spot, RoomShell room, BoulleeHallVariant hall,
            List<GlyphFillStore.Record> stored, List<GlyphFillStore.Record> measured, List<string> problems, Dictionary<string, string> files)
        {
            string dayHash = ManifestHash(levelId, spot.RoomId);
            string nightHash = hall != null ? ManifestHash(levelId, spot.RoomId + "@Night") : null;
            if (dayHash == null) return Fallback(levelId, spot, "no compiled room");
            if (hall != null && nightHash == null) return Fallback(levelId, spot, "no compiled night shell");
            // the same with or without a graphics device: the room is not drawn with its compiled shell (another style, or stale)
            string dayLook = LookInputs(room, hall, night: false, files);
            string nightLook = hall != null ? LookInputs(room, hall, night: true, files) : "";
            if (dayLook == null || nightLook == null) return Fallback(levelId, spot, "the room has no compiled shell in the scene");

            string hash = hall != null ? $"{dayHash}|{nightHash}" : dayHash;
            string key = Key(spot, hash, dayLook, nightLook);
            GlyphFillStore.Record record = GlyphFillStore.Find(stored, levelId, spot.Glyph);
            switch (GlyphFillStore.Decide(record, levelId, spot.Glyph, hash, key, HasGraphics, RemeasureAsked, out string problem))
            {
                case GlyphFillStore.Action.Read:
                    return FromRecord(record, GlyphFillTable.Source.Stored);
                case GlyphFillStore.Action.Fail:
                    problems.Add(problem);
                    return default;
            }
            Color? day = Capture(spot, room, hall, night: false);
            Color? night = hall == null ? day : Capture(spot, room, hall, night: true);
            if (day == null || night == null) return Fallback(levelId, spot, "the wall could not be measured");
            var now = new GlyphFillStore.Record
            {
                level = levelId, glyph = spot.Glyph, room = spot.RoomId, hash = hash, key = key,
                day = GlyphFillStore.Format(day.Value), night = GlyphFillStore.Format(night.Value),
            };
            measured.Add(now);
            return FromRecord(now, GlyphFillTable.Source.Measured); // through the text: the same values a later read gives
        }

        /// <summary>False in an Editor started with <c>-nographics</c> (a Release build): nothing can be rendered.</summary>
        static bool HasGraphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary><see cref="GlyphFillStore.RemeasureCommand"/>: ignore the stored values and measure every mark.</summary>
        static bool RemeasureAsked => System.Environment.GetEnvironmentVariable("NULLSPACE_GLYPH_FILLS") == "remeasure";

        // ---- the key ------------------------------------------------------------------------------------------------

        /// <summary>Bump when <see cref="Capture"/> changes in a way the numbers below do not show.</summary>
        const int MeasureVersion = 1;
        const float ViewHalfSize = 0.08f, ViewDistance = 0.3f, NearClip = 0.01f, FarClip = 1f;

        /// <summary>Hash of everything a mark's measure depends on: the compiled rooms, what their shells are drawn with,
        /// the mark's place, the stone it divides by and the view.</summary>
        static string Key(MonumentGlyphs.Spot spot, string hash, string dayLook, string nightLook)
        {
            MonumentGlyphs.StoneBacking backing = spot.Backing;
            return Hash(string.Join("\n", $"v{MeasureVersion} {Size} {N(ViewHalfSize)} {N(ViewDistance)} {N(NearClip)} {N(FarClip)}",
                Application.unityVersion, GlyphFillStore.PackageVersions(File.ReadAllText(GlyphFillStore.PackagesLock)), spot.RoomId, hash, N(spot.Position), N(spot.Normal),
                $"stone {(backing != null ? backing.Key : "wall")} {N(MonumentGlyphs.StoneTintOf(backing))} {N(MonumentGlyphs.LiftOf(backing))}",
                $"ambient {RenderSettings.ambientMode} {N(RenderSettings.ambientSkyColor)} {N(RenderSettings.ambientEquatorColor)} "
                + $"{N(RenderSettings.ambientGroundColor)} {N(RenderSettings.ambientIntensity)} {N(RenderSettings.reflectionIntensity)}",
                dayLook, nightLook));
        }

        /// <summary>The shell's meshes and materials in one look (mesh files, shader source, properties, texture files, each
        /// file with its import settings), or null without a compiled shell. A recompile can change a mesh or a light map
        /// and keep the manifest hash, so the files count, not just that hash.</summary>
        static string LookInputs(RoomShell room, BoulleeHallVariant hall, bool night, Dictionary<string, string> files)
        {
            var restore = new List<System.Action>();
            try
            {
                if (hall != null) Look(hall, night, restore);
                Renderer[] shell = Shell(room);
                if (shell.Length == 0) return null;
                IEnumerable<string> meshes = shell.Select(r => r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null).Where(m => m != null)
                    .Select(m => $"mesh {m.name} {FileHash(AssetDatabase.GetAssetPath(m), files)}");
                IEnumerable<string> materials = shell.Select(r => r.sharedMaterial).Distinct().Select(m => MaterialInputs(m, files));
                return string.Join("\n", meshes.Concat(materials).Distinct().OrderBy(t => t, System.StringComparer.Ordinal));
            }
            finally
            {
                for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
            }
        }

        static string MaterialInputs(Material m, Dictionary<string, string> files)
        {
            Shader shader = m.shader;
            var text = new System.Text.StringBuilder($"{shader.name} {FileHash(AssetDatabase.GetAssetPath(shader), files)}");
            foreach (string word in m.shaderKeywords.OrderBy(w => w, System.StringComparer.Ordinal)) text.Append(' ').Append(word);
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string name = shader.GetPropertyName(i);
                text.Append(' ').Append(name).Append('=');
                switch (shader.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Color: text.Append(N(m.GetColor(name))); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector: text.Append(N(m.GetVector(name))); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Int: text.Append(m.GetInteger(name)); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        Texture t = m.GetTexture(name);
                        text.Append(t == null ? "none" : FileHash(AssetDatabase.GetAssetPath(t), files));
                        break;
                    default: text.Append(N(m.GetFloat(name))); break;
                }
            }
            return text.ToString();
        }

        /// <summary>Content hash of an asset and its import settings (the same in every checkout, unlike Unity's own).</summary>
        static string FileHash(string path, Dictionary<string, string> files)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "built-in";
            if (files.TryGetValue(path, out string hash)) return hash;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                hash = Hex(sha.ComputeHash(File.ReadAllBytes(path)));
                if (File.Exists(path + ".meta")) hash += Hex(sha.ComputeHash(File.ReadAllBytes(path + ".meta")));
            }
            files[path] = hash;
            return hash;
        }

        static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)));
        }

        static string Hex(byte[] bytes) => System.BitConverter.ToString(bytes, 0, 12).Replace("-", "").ToLowerInvariant();

        static string N(float v) => (Mathf.Abs(v) < 1e-6f ? 0f : v).ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
        static string N(Vector3 v) => $"({N(v.x)},{N(v.y)},{N(v.z)})";
        static string N(Vector4 v) => $"({N(v.x)},{N(v.y)},{N(v.z)},{N(v.w)})";
        static string N(Color c) => $"({N(c.r)},{N(c.g)},{N(c.b)},{N(c.a)})";

        /// <summary>The compiled stone drawn in the room now.</summary>
        static Renderer[] Shell(RoomShell room) => room.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial != null
                && r.sharedMaterial.shader.name == MonumentGlyphs.StoneShader)
            .ToArray();

        /// <summary>Light per unit albedo on the wall at the spot, or null (no compiled stone there / not finite / black).</summary>
        static Color? Capture(MonumentGlyphs.Spot spot, RoomShell room, BoulleeHallVariant hall, bool night)
        {
            var restore = new List<System.Action>();
            if (hall != null) Look(hall, night, restore);
            Renderer[] shell = Shell(room);
            var layers = shell.Select(r => r.gameObject.layer).ToArray();
            // the bake alone: the wall's real-time main light term is added by the groove's shader at run time
            Light[] suns = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional && l.enabled).ToArray();
            foreach (Light l in suns) l.enabled = false;
            var camGo = new GameObject("GlyphFillCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            try
            {
                if (shell.Length == 0) return null;
                foreach (Renderer r in shell) r.gameObject.layer = CaptureLayer;
                var cam = camGo.AddComponent<Camera>();
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                cam.orthographic = true;
                cam.orthographicSize = ViewHalfSize;
                cam.aspect = 1f;
                cam.nearClipPlane = NearClip;
                cam.farClipPlane = FarClip;
                cam.cullingMask = 1 << CaptureLayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.transform.SetPositionAndRotation(spot.Position + spot.Normal * ViewDistance, Quaternion.LookRotation(-spot.Normal, Vector3.up));
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var img = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true);
                img.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                img.Apply();
                RenderTexture.active = previous;
                Color sum = Color.black;
                int count = 0;
                foreach (Color c in img.GetPixels())
                {
                    if (c.a <= 0.5f || !(float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b))) continue;
                    sum += c;
                    count++;
                }
                Object.DestroyImmediate(img);
                if (count < Size * Size / 2) return null; // the wall is not there
                Color mean = sum / count;
                Material wall = shell.OrderBy(r => r.bounds.SqrDistance(spot.Position)).First().sharedMaterial;
                float exposure = wall.HasProperty("_Exposure") ? wall.GetFloat("_Exposure") : 1f;
                Color tint = MonumentGlyphs.StoneTintOf(spot.Backing).linear;
                var fill = new Color(mean.r / (tint.r * exposure), mean.g / (tint.g * exposure), mean.b / (tint.b * exposure), 1f);
                if (fill.maxColorComponent < 1e-4f) return null;
                return fill;
            }
            finally
            {
                for (int i = 0; i < shell.Length; i++) if (shell[i] != null) shell[i].gameObject.layer = layers[i];
                foreach (Light l in suns) if (l != null) l.enabled = true;
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
            }
        }

        /// <summary>Puts the hall in its day / night shell (through its serialized fields, undone by <paramref name="restore"/>).</summary>
        static void Look(BoulleeHallVariant hall, bool night, List<System.Action> restore)
        {
            var so = new SerializedObject(hall);
            foreach ((string field, bool on) in new[] { ("dayParts", !night), ("nightParts", night) })
            {
                SerializedProperty list = so.FindProperty(field);
                for (int i = 0; list != null && i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r)
                    {
                        bool was = r.enabled;
                        r.enabled = on;
                        restore.Add(() => r.enabled = was);
                    }
            }
            SerializedProperty filters = so.FindProperty("swapFilters");
            SerializedProperty meshes = so.FindProperty(night ? "swapNightMesh" : "swapDayMesh");
            SerializedProperty materials = so.FindProperty(night ? "swapNightMaterial" : "swapDayMaterial");
            for (int i = 0; filters != null && i < filters.arraySize; i++)
            {
                if (!(filters.GetArrayElementAtIndex(i).objectReferenceValue is MeshFilter f)) continue;
                Mesh mesh0 = f.sharedMesh;
                var r = f.GetComponent<Renderer>();
                Material mat0 = r != null ? r.sharedMaterial : null;
                if (meshes != null && i < meshes.arraySize && meshes.GetArrayElementAtIndex(i).objectReferenceValue is Mesh m) f.sharedMesh = m;
                if (r != null && materials != null && i < materials.arraySize && materials.GetArrayElementAtIndex(i).objectReferenceValue is Material mt)
                    r.sharedMaterial = mt;
                restore.Add(() => { f.sharedMesh = mesh0; if (r != null) r.sharedMaterial = mat0; });
            }
        }
    }
}
