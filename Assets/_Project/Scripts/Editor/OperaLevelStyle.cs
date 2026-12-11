using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 7 formal art (Opera_v1, Documentation/Architecture/C7_Opera_Compiled_Contract.md): Greybox first (so every
    /// ch7 gameplay look - C7GreyboxDressing's emblems and foyer, the stage-cue / finale / backstage passes run by the
    /// generator - is unchanged), then every room with a fresh compiled asset (Art/CompiledOpera/&lt;levelId&gt;/&lt;roomId&gt;:
    /// Room.fbx + Light.exr + manifest.json, made by Tools/Blender/ch7/opera/compile_level.sh) gets the Blender-compiled
    /// shell and the Greybox shell renderers it replaces are hidden. Freshness = the manifest hash equals what
    /// Tools/Blender/ch7/opera/ohash.py says now (the one implementation of the hash, contract §4). A room without a fresh
    /// asset keeps the Greybox look and warns. Renderers and lights only: no colliders (Decorate checks).
    /// </summary>
    public sealed class OperaLevelStyle : ILevelStyle
    {
        public const string StyleName = "Opera_v1";
        public const string CompiledFolder = "Assets/_Project/Art/CompiledOpera";
        public const string ScriptsFolder = "Tools/Blender/ch7/opera";
        public const string HashScript = ScriptsFolder + "/ohash.py";
        public const string ShellShader = "NullSpace/SHD_C7_Compiled";
        public const string MaterialPrefix = "MAT_Art_C7Opera_";   // generated (MAT_Art_* is git-ignored)
        public const string ShellName = "OperaShell";
        public static readonly string[] Parts = { "Shell", "Glass", "Emissive", "Vista" };

        readonly ILevelStyle m_Inner;

        public OperaLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            Dictionary<string, string> hashes = CurrentHashes(ctx.Level.levelId, out string hashError);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!OperaCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, hashes, hashError, out OperaCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[OperaLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Greybox room kept.");
                    continue;
                }
                if (Apply(root, room, asset)) compiled.Add(room.roomId);
            }
            Debug.Log($"[OperaLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}]");
        }

        // ------------------------------------------------------------------------------------------ hash (ohash.py)

        /// <summary>roomId → current input hash, from one <c>ohash.py --all</c> run; empty (with an error) when the level
        /// has no compiled folder yet (no python call then), python is missing or the script fails.</summary>
        public static Dictionary<string, string> CurrentHashes(string levelId, out string error)
        {
            var result = new Dictionary<string, string>();
            error = null;
            if (!Directory.Exists($"{CompiledFolder}/{levelId}")) return result;
            if (!File.Exists(HashScript)) { error = $"{HashScript} missing"; return result; }
            string json = $"Assets/_Project/Data/Levels/{levelId}.json";
            try
            {
                var psi = new ProcessStartInfo(PythonPath(), $"\"{HashScript}\" \"{json}\" --all")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using Process p = Process.Start(psi);
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(120000)) { error = "ohash.py timed out"; return result; }
                if (p.ExitCode != 0) { error = $"ohash.py failed ({p.ExitCode}): {stderr.Trim()}"; return result; }
                foreach (string line in stdout.Split('\n'))
                {
                    string[] f = line.Trim().Split(' ');
                    if (f.Length == 2) result[f[0]] = f[1];
                }
            }
            catch (Exception e)
            {
                error = $"cannot run ohash.py: {e.Message}";
            }
            return result;
        }

        static string PythonPath()
        {
            foreach (string p in new[] { "/usr/bin/python3", "/opt/homebrew/bin/python3", "/usr/local/bin/python3", "/opt/miniconda3/bin/python3" })
                if (File.Exists(p)) return p;
            return "python3";
        }

        // ------------------------------------------------------------------------------------------ apply

        /// <summary>Greybox shell renderers a compiled room replaces (gameplay renderers - door frames, membranes, glass,
        /// emblems, slots, machinery - are never in this list).</summary>
        public static bool Replaced(Renderer r)
        {
            string n = r.name;
            if (n == "Lamp") return r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName;
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            if (n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)) return true;
            return n.StartsWith("Window_", StringComparison.Ordinal) && n.Contains("_Frame");
        }

        static bool Apply(Transform root, RoomLayout room, OperaCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return false;
            MeshFilter[] meshes = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 fix = AxisFix(meshes, out float err);
            if (err > 0.05f)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: axis markers off by {err:F3} m; Greybox room kept.");
                return false;
            }
            MeshFilter shell = meshes.FirstOrDefault(m => m.name == "Shell");
            if (shell == null)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: {asset.Folder} has no 'Shell' mesh; Greybox room kept.");
                return false;
            }

            var holder = new GameObject(ShellName).transform;
            holder.SetParent(geometry, false);
            var placed = new HashSet<GameObject>();
            int tris = 0;
            foreach (string part in Parts)
            {
                MeshFilter src = meshes.FirstOrDefault(m => m.name == part);
                if (src == null) continue;
                var go = new GameObject(part);
                go.transform.SetParent(holder, false);
                SetLocal(go.transform, fix * LocalOf(src));
                go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                Material[] mats = asset.Materials(src, part);
                r.sharedMaterials = mats;
                r.shadowCastingMode = part == "Shell" ? ShadowCastingMode.On : ShadowCastingMode.Off;   // gameplay lights stay inside
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = part == "Vista" ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
                placed.Add(go);
                tris += src.sharedMesh.triangles.Length / 3;
            }

            int hidden = 0;
            var hide = new HashSet<string>(asset.Manifest.hide ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (placed.Contains(r.gameObject)) continue;
                if (Replaced(r) || hide.Contains(r.name)) { r.enabled = false; hidden++; }
            }

            int lights = 0;
            foreach (OperaCompiledRoom.LightSpec spec in asset.Manifest.lights ?? Array.Empty<OperaCompiledRoom.LightSpec>())
            {
                if (!spec.realtime) continue;
                var go = new GameObject($"OperaLight_{spec.name}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.position);
                var l = go.AddComponent<Light>();
                l.type = spec.kind == "spot" ? LightType.Spot : LightType.Point;
                if (l.type == LightType.Spot)
                {
                    Vector3 dir = V(spec.target) - V(spec.position);
                    if (dir.sqrMagnitude > 1e-6f) go.transform.localRotation = Quaternion.LookRotation(dir.normalized);
                    l.spotAngle = spec.angle > 0 ? spec.angle : 60f;
                }
                l.color = ColorUtility.TryParseHtmlString(spec.color, out Color c) ? c : Color.white;
                l.intensity = spec.intensity;
                l.range = spec.range > 0 ? spec.range : 5f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                lights++;
            }

            int probes = 0;
            foreach (OperaCompiledRoom.ProbeSpec spec in asset.Manifest.probes ?? Array.Empty<OperaCompiledRoom.ProbeSpec>())
            {
                var go = new GameObject($"OperaProbe_{probes}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.center);
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.boxProjection = true;
                probe.size = V(spec.size);
                probe.resolution = 128;
                probe.hdr = true;
                probe.shadowDistance = 0;
                probes++;
            }

            Debug.Log($"[OperaLevelStyle] {room.roomId}: compiled shell ({tris} tris), {hidden} Greybox renderers hidden, {lights} lights, {probes} probes");
            return true;
        }

        static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        /// <summary>FBX axis conversion fix found from the two markers (as SnowInnLevelStyle.AxisFix).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, out float bestErr)
        {
            var refs = new List<(MeshFilter, Vector3)>();
            foreach (var (n, p) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter m = parts.FirstOrDefault(x => x.name == n);
                if (m != null) refs.Add((m, p));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            if (refs.Count < 2) return best;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f), new Vector3(mirror, 1f, 1f));
                float e = 0f;
                foreach (var (marker, reference) in refs)
                    e = Mathf.Max(e, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (e < bestErr - 1e-4f) { bestErr = e; best = m; }
            }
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
            t.localRotation = m.rotation;
            t.localScale = m.lossyScale;
        }
    }

    /// <summary>One compiled opera room on disk: manifest + model + light atlas, checked against ohash.py.</summary>
    public sealed class OperaCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;

        public static string FolderOf(string levelId, string roomId) => $"{OperaLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with <paramref name="why"/> null = this room was never compiled (quietly Greybox).</summary>
        public static bool TryLoad(string levelId, string roomId, Dictionary<string, string> hashes, string hashError,
            out OperaCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            ManifestData manifest;
            try { manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath)); }
            catch (Exception e) { why = $"unreadable manifest: {e.Message}"; return false; }
            if (hashError != null) { why = hashError; return false; }
            if (!hashes.TryGetValue(roomId, out string expected)) { why = "ohash.py gave no hash for this room"; return false; }
            if (manifest.hash != expected)
            {
                why = $"stale compiled asset (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run {OperaLevelStyle.ScriptsFolder}/compile_level.sh {levelId} {roomId}";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new OperaCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        /// <summary>One material per sub-mesh, matched by the FBX material slot name to the manifest's entry (the
        /// importer keeps slot names on the sub-meshes through the source materials list).</summary>
        public Material[] Materials(MeshFilter src, string part)
        {
            Renderer renderer = src.GetComponent<Renderer>();
            Material[] slots = renderer != null ? renderer.sharedMaterials : Array.Empty<Material>();
            int count = src.sharedMesh.subMeshCount;
            var mats = new Material[count];
            string room = Path.GetFileName(Folder);
            for (int i = 0; i < count; i++)
            {
                string slot = i < slots.Length && slots[i] != null ? slots[i].name : $"slot{i}";
                MaterialSpec spec = (Manifest.materials ?? Array.Empty<MaterialSpec>()).FirstOrDefault(m => m.slot == slot);
                mats[i] = Create(room, part, slot, spec);
            }
            return mats;
        }

        Material Create(string room, string part, string slot, MaterialSpec spec)
        {
            Material mat = LevelPresentationBuilder.GetOrCreateShaderMaterial($"{OperaLevelStyle.MaterialPrefix}{room}_{part}_{Sanitise(slot)}", OperaLevelStyle.ShellShader);
            mat.SetTexture("_BaseMap", Tex(spec?.baseMap));
            mat.SetTexture("_NormalMap", Tex(spec?.normalMap));
            mat.SetTexture("_MaskMap", Tex(spec?.maskMap));
            mat.SetTexture("_Light", Light);
            mat.SetColor("_BaseColor", spec != null && ColorUtility.TryParseHtmlString(spec.tint, out Color c) ? c : Color.white);
            mat.SetFloat("_Metallic", spec?.metallic ?? 0f);
            mat.SetFloat("_Smoothness", spec?.smoothness ?? 0.3f);
            mat.SetFloat("_HasNormal", string.IsNullOrEmpty(spec?.normalMap) ? 0f : 1f);
            mat.SetFloat("_HasMask", string.IsNullOrEmpty(spec?.maskMap) ? 0f : 1f);
            mat.SetFloat("_Exposure", Manifest.exposure > 0 ? Manifest.exposure : 1f);
            mat.SetFloat("_Mode", part == "Emissive" ? 1f : part == "Vista" ? 2f : part == "Glass" ? 3f : 0f);
            if (part == "Glass")
            {
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
            }
            else
            {
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = -1;
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Tex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.StartsWith("Assets/", StringComparison.Ordinal) ? path : $"Assets/{path}";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t == null) Debug.LogWarning($"[OperaLevelStyle] texture not found: {p}");
            return t;
        }

        static string Sanitise(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string room;
            public int tris;
            public float texelsPerMetre;
            public float exposure;
            public MaterialSpec[] materials;
            public string[] hide;
            public LightSpec[] lights;
            public ProbeSpec[] probes;
        }

        [Serializable]
        public sealed class MaterialSpec
        {
            public string slot, baseMap, normalMap, maskMap, tint;
            public float smoothness, metallic;
        }

        [Serializable]
        public sealed class LightSpec
        {
            public string name, kind, color;
            public float[] position, target;
            public float intensity, range, angle;
            public bool realtime;
        }

        [Serializable]
        public sealed class ProbeSpec
        {
            public float[] center, size;
        }
    }

    /// <summary>Import settings for the compiled opera rooms: keep the Blender normals, tangents for the normal maps, the
    /// second UV as written (light atlas), no material import (OperaLevelStyle makes them); Light.exr linear BC6H.</summary>
    public sealed class OperaCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(OperaLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // slot names only; materials replaced
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
        }

        void OnPreprocessTexture()
        {
            if (!Compiled || !assetPath.EndsWith("/Light.exr", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 8192;
            ps.format = TextureImporterFormat.BC6H;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
