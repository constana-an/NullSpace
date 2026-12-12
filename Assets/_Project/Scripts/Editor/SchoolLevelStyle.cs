using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 school look (ArtBible/Chapter4_School_Direction.md, School_v1): the Greybox style decorates the level
    /// unchanged (it is the only real-time style that draws every mechanic of Level_C4_School: fold panels and frames,
    /// cut panels with their dashed lines and scissors, aperture frames, sensors, plates, rotation bands and the axis
    /// disc, progress lamps, zone and checkpoint objects — Art_v2 falls back to plain wall boxes for fold / cut / aperture /
    /// sensor parts, and Comic_v1 brings the chapter 3 ink outlines and toon materials this chapter must not have); then
    /// every room with a fresh compiled asset (Art/CompiledSchool/&lt;levelId&gt;/&lt;roomId&gt;, manifest hash = level JSON +
    /// room + style version + the compiler scripts) shows the Blender-compiled shell (terrazzo, plaster + floor-coloured
    /// dado, steel windows, blackboard, battens, baked sun / sky / lamp / bounce light, SHD_School_Compiled) instead of
    /// Greybox's walls, floor, ceiling and window frames. Open gallery bays lose their glass renderer (the collider stays);
    /// frosted corridor windows are drawn by the shell. A room without a fresh asset keeps the Greybox look and warns.
    /// The compiled exterior (courtyard, north wing, playground, sky) hangs under one root outside every room, so it is
    /// never culled. Gameplay renderers stay real-time. Presentation only: never a collider.
    /// </summary>
    public sealed class SchoolLevelStyle : ILevelStyle
    {
        public const string StyleName = "School_v1";
        public const string StyleVersion = "school-compiled-1";          // = compile_school_room.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/CompiledSchool";
        public const string TexturesFolder = "Assets/_Project/Art/Textures/School";
        public const string ScriptsRoot = "Tools/Blender";
        /// <summary>= Tools/Blender/school/shash.py ROOM_SCRIPTS (their text is part of the room hash).</summary>
        public static readonly string[] RoomScripts =
        {
            "school/compile_school_room.py", "school/sfurniture.py", "school/sgeom.py", "school/shash.py", "school/slayout.py", "school/smodels.py", "school/spalette.py",
        };
        /// <summary>= shash.py FURNITURE_MANIFEST: facings, board walls and slogans the compiled rooms read (hashed).</summary>
        public const string FurnitureManifest = "Documentation/GDD/c4/Furniture_v0.1.json";
        /// <summary>= shash.py EXTERIOR_SCRIPTS.</summary>
        public static readonly string[] ExteriorScripts = new[] { "school/compile_school_exterior.py" }.Concat(RoomScripts).ToArray();
        /// <summary>= spalette.TEXTURES order (shader _Tex0.._Tex6).</summary>
        public static readonly string[] TextureNames = { "Terrazzo", "Plaster", "DadoPaint", "FacadeTile", "Ceiling", "DeskWood", "Blackboard" };
        public const string ShellShader = "NullSpace/SHD_School_Compiled";
        public const string ShellName = "SchoolShell";
        public const string ExteriorRootName = "SchoolExterior";
        public const string MarkerPrefix = "Opening_";
        public const string MaterialPrefix = "MAT_Art_School_";   // generated (MAT_Art_* is git-ignored)
        /// <summary>Exposure before the filmic curve (SHD_School_Compiled), set on every generated material.</summary>
        public const float Exposure = 1.8f;
        public const float ExteriorExposure = 0.6f;
        /// <summary>Open galleries are lit by the sky: at the classroom exposure their plaster is one flat white.</summary>
        public const float GalleryExposure = 1.15f;
        /// <summary>Daytime: the battens are off in the bake; their tube faces glow only a little.</summary>
        public const float TubeGlow = 1.6f;
        /// <summary>Toward the sun (world), set from the level at the start of <see cref="Decorate"/> (shader haze / sky glow).</summary>
        internal static Vector3 SunToward = new Vector3(-0.5f, 1f, -0.5f).normalized;
        /// <summary>Daytime fill for the real-time gameplay objects (boxes, panels): Greybox's room point lights are dimmed
        /// to this, so they read as lit by the same soft daylight as the baked rooms instead of a hot lamp.</summary>
        public const float RoomLightIntensity = 0.35f;
        /// <summary>Sun colour / intensity for the real-time objects (boxes, plates): the bake uses the level sun.</summary>
        static readonly Color SunColour = new Color(1f, 0.93f, 0.84f);

        readonly ILevelStyle m_Inner;

        public SchoolLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        /// <summary>Base-style renderers a compiled room replaces (gameplay renderers are never in this list).</summary>
        public static bool Replaced(string n)
        {
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            if (n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)) return true;
            if (n.StartsWith("Window_", StringComparison.Ordinal) && n.Contains("_Frame")) return true;
            if (n.StartsWith("Aperture_", StringComparison.Ordinal)
                && (n.Contains("_Wall_") || n.Contains("_Floor") || n.Contains("_Ceiling"))) return true;
            return false;
        }

        public void Decorate(LevelBuildContext ctx)
        {
            Vector3 sun = ctx.Level.sun != null && ctx.Level.sun.direction.sqrMagnitude > 1e-6f ? ctx.Level.sun.direction.normalized
                : new Vector3(0.5f, -1f, 0.5f).normalized;
            SunToward = -sun;
            m_Inner.Decorate(ctx);
            var compiled = new List<string>();
            SchoolBoards.Set boards = SchoolBoards.Load(ctx.Level.levelId);
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.ContainsKey(room.roomId)) continue;
                if (!SchoolCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out SchoolCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[SchoolLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; base room kept.");
                    continue;
                }
                if (Apply(ctx.Rooms[room.roomId], room, asset, boards)) compiled.Add(room.roomId);
            }
            bool exterior = ApplyExterior(ctx.Level.levelId);
            if (exterior) HideExteriorCellGreybox(ctx);
            Relight(ctx);
            Debug.Log($"[SchoolLevelStyle] {ctx.Level.levelId}: {SchoolObjects.Apply(ctx)}");
            Debug.Log($"[SchoolLevelStyle] {ctx.Level.levelId}: {SchoolDressing.Apply(ctx)}");
            Debug.Log($"[SchoolLevelStyle] {ctx.Level.levelId}: {SchoolExterior.Dress(ctx, exterior)}");
            Debug.Log($"[SchoolLevelStyle] {ctx.Level.levelId}: {SchoolSets.Apply(ctx)}");
            if (ctx.Level.levelId == "Level_C4_School") SchoolStudy.Dress(ctx, compiled);
            Debug.Log($"[SchoolLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}] ({compiled.Count}/{ctx.Level.rooms.Count}), exterior {exterior}");
        }

        /// <summary>Real-time light for the gameplay objects only: the base style's directional light follows the level
        /// sun without shadows (rooms are baked, contract §3); ambient and the camera clear colour match the sky.</summary>
        static void Relight(LevelBuildContext ctx)
        {
            Vector3 sun = ctx.Level.sun != null && ctx.Level.sun.direction.sqrMagnitude > 1e-6f ? ctx.Level.sun.direction.normalized
                : new Vector3(0.5f, -1f, 0.5f).normalized;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional || l.transform.parent != null) continue;
                l.transform.rotation = Quaternion.LookRotation(sun, Vector3.up);
                l.shadows = LightShadows.None;
                l.color = SunColour;
                l.intensity = 0.9f;
            }
            // Greybox hangs one point light per room ("RoomLight"); daytime: dim it so boxes and panels are not lamp-lit
            foreach (Transform room in ctx.Rooms.Values)
            {
                Transform rl = room.Find("RoomLight");
                if (rl != null && rl.TryGetComponent(out Light pl)) pl.intensity = RoomLightIntensity;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.70f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.58f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.36f);
            ctx.PlayerCamera.clearFlags = CameraClearFlags.SolidColor;
            ctx.PlayerCamera.backgroundColor = new Color(0.72f, 0.80f, 0.88f);
            InstallVolume();
        }

        static void InstallVolume()
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            profile.components.RemoveAll(component => component == null);
            var bloom = Override<Bloom>(profile);
            bloom.intensity.Override(0.36f);
            bloom.threshold.Override(0.92f);
            bloom.scatter.Override(0.65f);
            bloom.highQualityFiltering.Override(true);
            var color = Override<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(6f);
            color.colorFilter.Override(new Color(1.015f, 0.995f, 0.965f, 1f));
            var vignette = Override<Vignette>(profile);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.35f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("SchoolVolume");
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 5f;
            v.sharedProfile = profile;
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
            return component;
        }

        static bool Apply(Transform root, RoomLayout room, SchoolCompiledRoom asset, SchoolBoards.Set boards)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
            MeshFilter[] parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter shell = parts.FirstOrDefault(p => p.name == "Shell");
            List<MeshFilter> markers = parts.Where(p => p.name.StartsWith(MarkerPrefix, StringComparison.Ordinal)).ToList();
            if (geometry == null || shell == null || (markers.Count == 0 && room.doors.Count > 0))   // sealed rooms (LT1, LT2) have no openings: the axis markers alone place them
            {
                Debug.LogWarning($"[SchoolLevelStyle] {room.roomId}: Room.fbx has no Shell / opening markers; base room kept.");
                return false;
            }
            var references = new List<(MeshFilter marker, Vector3 reference)>();
            foreach (MeshFilter m in markers)
            {
                string id = m.name.Substring(MarkerPrefix.Length);
                Transform s = sockets != null ? sockets.Find(id) : null;
                DoorLayout door = room.doors.Find(d => d.socketId == id);
                if (s == null || door == null) continue;
                Vector3 world = s.position + s.up * (door.height * 0.5f) - s.forward * (room.wallThickness * 0.5f + 0.01f);
                references.Add((m, geometry.InverseTransformPoint(world)));
            }
            int openings = references.Count;
            Matrix4x4 best = AxisFix(parts, references, out float err);
            if ((openings == 0 && room.doors.Count > 0) || err > 0.05f)
            {
                Debug.LogWarning($"[SchoolLevelStyle] {room.roomId}: openings do not match the sockets (worst {err:F3} m over {openings}); base room kept.");
                return false;
            }

            int hidden = 0;
            var glassOff = new HashSet<string>(asset.Windows.Where(w => w.look == "open" || w.look == "frosted").Select(w => w.name + "_Glass"));
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (Replaced(r.name) || glassOff.Contains(r.name)) { r.enabled = false; hidden++; }
            int furniture = 0;
            foreach (string id in asset.Furniture ?? Array.Empty<string>())
            {
                Transform block = geometry.Find($"Fixture_{id}");
                if (block != null && block.TryGetComponent(out Renderer br)) { br.enabled = false; furniture++; }
            }

            var go = new GameObject(ShellName);
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, best * LocalOf(shell));
            go.AddComponent<MeshFilter>().sharedMesh = shell.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = asset.CreateMaterial();
            float exposure = asset.Windows.Any(w => w.look == "open") ? GalleryExposure : Exposure;
            renderer.sharedMaterial.SetFloat("_Exposure", exposure);
            renderer.sharedMaterial.SetFloat("_FacadeLight", ExteriorExposure / exposure);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            string chalk = SchoolBoards.Apply(boards, room.roomId, go, shell.sharedMesh, asset.Blackboard, asset.BackBoard);
            if (chalk != null) Debug.Log($"[SchoolBoards] {chalk}");
            Debug.Log($"[SchoolLevelStyle] {room.roomId}: compiled shell ({shell.sharedMesh.triangles.Length / 3} tris), worst opening error {err:F3} m over {openings}, {hidden} base renderers hidden, {furniture} furniture blocks drawn by the shell");
            return true;
        }

        /// <summary>
        /// The playground (an exterior cell, Level_C4_School) is drawn by the compiled backdrop: its ground, the
        /// perimeter wall, the front hedge, tree trunks, goal posts and hoop poles (the cell's Yard_* blocks). Hide the
        /// base style's slab and those blocks so they do not z-fight with or stand in front of the drawing. Door frames,
        /// films and every other gameplay part stay.
        /// </summary>
        static void HideExteriorCellGreybox(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                if (geometry == null) continue;
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Floor" || r.name.StartsWith("Fixture_Yard_", StringComparison.Ordinal)) r.enabled = false;
            }
        }

        static bool ApplyExterior(string levelId)
        {
            string folder = $"{CompiledFolder}/{levelId}/Exterior";
            if (!File.Exists($"{folder}/manifest.json")) return false;
            var manifest = JsonUtility.FromJson<SchoolCompiledRoom.ManifestData>(File.ReadAllText($"{folder}/manifest.json"));
            if (manifest.hash != SchoolCompiledRoom.ExteriorHashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"))
            {
                Debug.LogWarning($"[SchoolLevelStyle] {levelId}: stale exterior (re-run Tools/Blender/school/compile_level.sh); none shown.");
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Exterior.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) return false;
            MeshFilter[] parts = model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter body = parts.FirstOrDefault(p => p.name == "Exterior");
            if (body == null) return false;
            Matrix4x4 fix = AxisFix(parts, new List<(MeshFilter, Vector3)>(), out float err);
            if (err > 0.05f) { Debug.LogWarning($"[SchoolLevelStyle] {levelId}: exterior axis markers off by {err:F3} m; none shown."); return false; }
            var go = new GameObject(ExteriorRootName);
            SetLocal(go.transform, fix * LocalOf(body));
            go.AddComponent<MeshFilter>().sharedMesh = body.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = SchoolCompiledRoom.Material($"{MaterialPrefix}Compiled_{levelId}_Exterior", light);
            // sun-lit white tile outdoors saturates at the interior exposure; the exterior sits a stop lower
            r.sharedMaterial.SetFloat("_Exposure", ExteriorExposure);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }

        /// <summary>FBX axis fix-up (as ComicCompiledStyle): the rotation (+ mirror) that puts every reference marker
        /// where it belongs, including Axis_X at (1, 0.5, 0) and Axis_Z at (0, 0.5, 1). err = worst miss (m).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, List<(MeshFilter marker, Vector3 reference)> references, out float bestErr)
        {
            foreach (var (axisName, expected) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter axis = parts.FirstOrDefault(p => p.name == axisName);
                if (axis != null) references.Add((axis, expected));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f), new Vector3(mirror, 1f, 1f));
                float e = 0f;
                foreach (var (marker, reference) in references)
                    e = Mathf.Max(e, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (e < bestErr - 1e-4f) { bestErr = e; best = m; }
            }
            if (references.Count == 0) bestErr = float.MaxValue;
            return best;
        }

        static Matrix4x4 LocalOf(MeshFilter f)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = f.transform; t != null && t.parent != null; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }

        static void SetLocal(Transform t, Matrix4x4 m)
        {
            t.localPosition = m.GetColumn(3);
            if (m.determinant < 0f)
            {
                Matrix4x4 u = m * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
                t.localRotation = u.rotation;
                Vector3 sc = u.lossyScale;
                t.localScale = new Vector3(-sc.x, sc.y, sc.z);
            }
            else
            {
                t.localRotation = m.rotation;
                t.localScale = m.lossyScale;
            }
        }
    }

    /// <summary>One compiled school room on disk: manifest + model + light map, validated against the current inputs.</summary>
    public sealed class SchoolCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public string Hash;
        public string[] Furniture;
        public WindowData[] Windows;
        /// <summary>Manifest wall keys (W / E / N / S) of the front blackboard and the back board (黑板报), or null.</summary>
        public string Blackboard, BackBoard;

        public static string FolderOf(string levelId, string roomId) => $"{SchoolLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when the room simply has no compiled asset.</summary>
        public static bool TryLoad(string levelId, string roomId, out SchoolCompiledRoom room, out string why) =>
            TryLoad(FolderOf(levelId, roomId), $"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", roomId, out room, out why);

        /// <summary>Explicit paths (tests): the compiled room folder and the level JSON its hash must match.</summary>
        public static bool TryLoad(string folder, string levelJsonPath, string roomId, out SchoolCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string levelId = Path.GetFileNameWithoutExtension(levelJsonPath);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            var manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath));
            string expected = HashOf(levelJsonPath, roomId);
            if (manifest.hash != expected)
            {
                why = $"stale compiled room (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run Tools/Blender/school/compile_level.sh {levelId} {roomId}";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new SchoolCompiledRoom
            {
                Folder = folder, Model = model, Light = light, Hash = manifest.hash, Furniture = manifest.furniture,
                Windows = manifest.windows ?? Array.Empty<WindowData>(),
                Blackboard = manifest.blackboard, BackBoard = manifest.backBoard,
            };
            return true;
        }

        public Material CreateMaterial()
        {
            string level = Path.GetFileName(Path.GetDirectoryName(Folder));
            return Material($"{SchoolLevelStyle.MaterialPrefix}Compiled_{level}_{Path.GetFileName(Folder)}", Light);
        }

        public static Material Material(string name, Texture2D light)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, SchoolLevelStyle.ShellShader);
            mat.SetTexture("_Light", light);
            mat.SetFloat("_Exposure", SchoolLevelStyle.Exposure);
            mat.SetFloat("_FacadeLight", 1f);
            // no haze inside the school grounds (the perimeter wall is about 80 m out): only the town beyond pales
            mat.SetFloat("_HazeStart", 110f);
            mat.SetFloat("_HazeDistance", 320f);
            mat.SetFloat("_Emissive", SchoolLevelStyle.TubeGlow);
            mat.SetFloat("_Saturation", 0.85f);   // the filmic curve deepens saturation in the shade (dado read emerald)
            mat.SetVector("_SunDir", SchoolLevelStyle.SunToward);
            for (int i = 0; i < SchoolLevelStyle.TextureNames.Length; i++)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SchoolLevelStyle.TexturesFolder}/TEX_School_{SchoolLevelStyle.TextureNames[i]}.png");
                if (tex == null) Debug.LogWarning($"[SchoolLevelStyle] texture TEX_School_{SchoolLevelStyle.TextureNames[i]} missing: flat tint");
                mat.SetTexture($"_Tex{i}", tex != null ? tex : Texture2D.whiteTexture);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        /// <summary>File bytes with CRLF folded to LF (= compile_school_room.py _lf).</summary>
        static byte[] Lf(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            var o = new List<byte>(b.Length);
            for (int i = 0; i < b.Length; i++)
                if (!(b[i] == (byte)'\r' && i + 1 < b.Length && b[i + 1] == (byte)'\n')) o.Add(b[i]);
            return o.ToArray();
        }

        /// <summary>= compile_school_room.py room_hash: sha256(level JSON (LF) \n roomId \n style \n script version).</summary>
        public static string HashOf(string levelJsonPath, string roomId) => HashOf(levelJsonPath, roomId, SchoolLevelStyle.RoomScripts);

        /// <summary>= compile_school_exterior.py ext_hash.</summary>
        public static string ExteriorHashOf(string levelJsonPath) => HashOf(levelJsonPath, "Exterior", SchoolLevelStyle.ExteriorScripts);

        static string HashOf(string levelJsonPath, string roomId, string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>(Lf(levelJsonPath));
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{SchoolLevelStyle.StyleVersion}\n{ScriptVersion(scripts)}\n{DataVersion()}"));
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        /// <summary>= shash.py data_version: sha256 of the furniture manifest (LF), or of nothing when absent.</summary>
        public static string DataVersion()
        {
            using var sha = SHA256.Create();
            string path = SchoolLevelStyle.FurnitureManifest;
            return Hex(sha.ComputeHash(File.Exists(path) ? Lf(path) : Array.Empty<byte>()));
        }

        public static string ScriptVersion(string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in scripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(Path.GetFileName(rel) + "\n"));
                data.AddRange(Lf($"{SchoolLevelStyle.ScriptsRoot}/{rel}"));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        [Serializable]
        public sealed class WindowData
        {
            public string name;
            public string look;
        }

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string[] furniture;
            public WindowData[] windows;
            public string blackboard;
            public string backBoard;
        }
    }

    /// <summary>Import settings for compiled school rooms (no materials / colliders, file normals, every UV channel:
    /// UV1 / UV3 carry the per-vertex light of the fine parts, linear HDR BC6H light
    /// maps) and the school textures (sRGB, repeat, trilinear + anisotropic).</summary>
    public sealed class SchoolCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(SchoolLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);
        bool Texture => assetPath.StartsWith(SchoolLevelStyle.TexturesFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = true;      // lossless (identical attributes only): the fine models share corners
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
        }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (Compiled)
            {
                ti.sRGBTexture = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
                ps.overridden = true;
                ps.maxTextureSize = 4096;
                ps.format = TextureImporterFormat.BC6H;
                ps.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(ps);
            }
            else if (Texture)
            {
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
