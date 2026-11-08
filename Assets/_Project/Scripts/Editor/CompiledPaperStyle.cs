using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Paper_v1 plus compiled rooms (Blender room compiler, Tools/Blender/hero/compile_room.py; art direction
    /// 2026-11-07). Paper_v1 decorates the level unchanged; then every non-rotating room that has a valid compiled
    /// bake (Art/Compiled/&lt;levelId&gt;/&lt;roomId&gt;, manifest hash matching the level JSON + style + compiler
    /// version) shows the baked shell instead of Paper_v1's shell. A room without a bake, or with a stale one, keeps
    /// Paper_v1. A level without any compiled room is generated exactly as before.
    /// Collision is never touched (LevelPresentationBuilder checks); gameplay renderers keep their names: the baked
    /// frames are DoorFrame_&lt;socket&gt;_Baked under Geometry (picked up by the frame flash), membranes / box / tray /
    /// EXIT / lamps / labels stay Paper_v1's real-time objects.
    /// </summary>
    public sealed class CompiledPaperStyle : ILevelStyle, IPowerIndicatorStyle
    {
        public const string StyleVersion = "paper-compiled-1";        // = compile_room.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/Compiled";
        public const string ScriptsFolder = "Tools/Blender/hero";
        public const string ShellShader = "NullSpace/SHD_PaperCompiled";
        public const string MembraneShader = "NullSpace/SHD_PaperMembraneView";
        public const string FibrePath = "Assets/_Project/Art/Textures/TEX_PaperFibre.png";
        /// <summary>Blender's AgX "Medium High Contrast" as a 32^3 LUT (tools/agx_lut.py): the compiled display transform.</summary>
        public const string LutPath = "Assets/_Project/Art/Textures/TEX_PaperAgX_LUT.png";
        public const float LutExposure = 0.25f;   // = the Blender hero view exposure

        public static void SetLut(Material m)
        {
            m.SetTexture("_PaperLut", AssetDatabase.LoadAssetAtPath<Texture2D>(LutPath));
            m.SetFloat("_LutEV", LutExposure);
        }
        public const string VolumePath = "Assets/Settings/ArtVolume_Profile_PaperCompiled.asset";
        public const string ShellName = "CompiledShell";
        public const string BakedFrameSuffix = "_Baked";
        /// <summary>Blender hero sun (travel direction), in Unity axes: the real-time shadows match the bake.</summary>
        static readonly Vector3 SunTravel = new Vector3(-0.55f, -1.75f, 0.62f).normalized;

        static readonly string[] HiddenPrefixes =
        {
            "Wall_", "Floor", "Ceiling", "Window_", PaperLevelStyle.VaultName, PaperLevelStyle.WallFoldsName,
            PaperLevelStyle.FoldsName, "DoorFrame_",
        };

        readonly PaperLevelStyle m_Inner;

        public CompiledPaperStyle(PaperLevelStyle inner) => m_Inner = inner;

        public string Name => m_Inner.Name;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;
        public IPowerIndicatorLook PowerIndicatorLook => m_Inner.PowerIndicatorLook;

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            var compiled = new List<RoomLayout>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsRotatable || room.IsExterior) continue;
                if (!CompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out CompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[CompiledPaperStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Paper_v1 shell kept.");
                    continue;
                }
                if (Apply(ctx.Rooms[room.roomId], room, asset)) compiled.Add(room);
            }
            bool vista = ApplyVista(ctx.Level.levelId);
            if (compiled.Count == 0) return;

            // level-wide: membrane through-view, light matched to the bake, post for the paper camera, player shadow
            var view = new Material(Shader.Find(MembraneShader) ?? throw new InvalidOperationException(MembraneShader))
            { name = "MAT_Paper_Compiled_MembraneView" };
            Material open = ctx.Graph.MembraneOpen;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.name.StartsWith(GreyboxRoomBuilder.MembranePrefix) && r.sharedMaterial == open) r.sharedMaterial = view;
            ctx.Graph.MembraneOpen = view;
            var tv = new GameObject(MembraneThroughView.ObjectName).AddComponent<MembraneThroughView>();
            tv.Graph = ctx.Graph;

            if (RenderSettings.sun != null)
            {
                RenderSettings.sun.transform.rotation = Quaternion.LookRotation(SunTravel, Vector3.up);
                RenderSettings.sun.shadows = LightShadows.Soft;
            }
            AddPlayerShadow();
            Restyle(ctx, compiled);
            var volume = new GameObject("CompiledPaperVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20f;
            volume.sharedProfile = VolumeProfileAsset();
            Debug.Log($"[CompiledPaperStyle] {ctx.Level.levelId}: compiled rooms {string.Join(", ", compiled.Select(r => r.roomId))}, vista {vista}, axis fix {s_AxisFix}");
        }

        /// <summary>
        /// Hero look for Paper_v1's real-time objects in compiled levels (H3 diff: navy slabs, dark crate and big label
        /// plates dominated the frame): grey sealed slab, light folded-paper crate, smaller label plates. Materials
        /// are copies (MAT_Paper_Compiled_*), Paper_v1's own materials are not changed.
        /// </summary>
        static void Restyle(LevelBuildContext ctx, List<RoomLayout> compiled)
        {
            Material sealedOld = ctx.Graph.MembraneSealed;
            Material sealedNew = CopyAsset(sealedOld, "MAT_Paper_Compiled_Sealed");
            sealedNew.SetColor("_BaseColor", new Color(0.54f, 0.553f, 0.573f));   // #8A8D92
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.sharedMaterial == sealedOld) r.sharedMaterial = sealedNew;
            ctx.Graph.MembraneSealed = sealedNew;
            foreach (var (_, go) in ctx.Objects)
            {
                var r = go.GetComponent<Renderer>();
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = CopyAsset(mats[i], $"MAT_Paper_Compiled_Crate{i}");
                    mats[i].SetColor("_BaseColor", i == 0 ? new Color(0.25f, 0.26f, 0.29f) : new Color(0.58f, 0.64f, 0.73f));
                }
                r.sharedMaterials = mats;
            }
            foreach (RoomLayout room in compiled)
                foreach (Transform t in ctx.Rooms[room.roomId].GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("RoomPlate_", StringComparison.Ordinal)) t.localScale *= 0.6f;
        }

        static Material CopyAsset(Material src, string name)
        {
            string path = $"Assets/_Project/Art/Materials/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(src) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>FBX axis fix-up found on the last compiled room (the vista is exported the same way).</summary>
        static Matrix4x4 s_AxisFix = Matrix4x4.identity;

        public const string VistaRootName = "CompiledVista";
        public const string VistaShader = "NullSpace/SHD_PaperVista";
        /// <summary>Skybox/Panoramic rotation that puts the Cycles panorama's +X (Blender) on Unity +X.</summary>
        public const float PanoRotation = 90f;

        /// <summary>
        /// The compiled exterior (vista_compile.py): far layers as an HDR panorama skybox, near / mid open cube rooms
        /// as real geometry with SHD_PaperVista. Replaces Paper_v1's PaperVista. False when the level has no (valid)
        /// vista bake: Paper_v1's vista stays.
        /// </summary>
        static bool ApplyVista(string levelId)
        {
            string folder = $"{CompiledFolder}/{levelId}/Vista";
            if (!File.Exists($"{folder}/manifest.json")) return false;
            var manifest = JsonUtility.FromJson<CompiledRoom.ManifestData>(File.ReadAllText($"{folder}/manifest.json"));
            string expected = CompiledRoom.HashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", "Vista");
            if (manifest.hash != expected)
            {
                Debug.LogWarning($"[CompiledPaperStyle] {levelId}: stale vista bake; Paper_v1 vista kept (re-run vista_compile.py).");
                return false;
            }
            var pano = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Pano.exr");
            var near = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Near.fbx");
            if (pano == null || near == null) return false;

            GameObject old = GameObject.Find(PaperLevelStyle.VistaRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var sky = MaterialAsset("MAT_Paper_Compiled_Sky", "NullSpace/SHD_PaperSky");
            sky.SetTexture("_MainTex", pano);
            sky.SetFloat("_Rotation", PanoRotation);
            SetLut(sky);
            RenderSettings.skybox = sky;

            Material mat = MaterialAsset("MAT_Paper_Compiled_Vista", VistaShader);
            mat.SetColor("_SunColor", new Color(1f, 0.93f, 0.87f));
            mat.SetColor("_SkyAmbient", new Color(0.68f, 0.74f, 0.84f));
            mat.SetColor("_GroundAmbient", new Color(0.56f, 0.6f, 0.66f));
            mat.SetFloat("_SunRadiance", 2.86f);
            SetLut(mat);
            var root = new GameObject(VistaRootName).transform;
            foreach (MeshFilter f in near.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = new GameObject(f.name);
                go.transform.SetParent(root, false);
                Matrix4x4 m = s_AxisFix * LocalOf(f);
                SetLocal(go.transform, m);
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = Enumerable.Repeat(mat, Math.Max(1, f.sharedMesh.subMeshCount)).ToArray();   // one per Blender material slot
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return true;
        }

        static Material MaterialAsset(string name, string shaderName)
        {
            string path = $"Assets/_Project/Art/Materials/{name}.mat";
            Shader shader = Shader.Find(shaderName) ?? throw new InvalidOperationException(shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static bool Apply(Transform root, RoomLayout room, CompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            var parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            // FBX axis fix-up: pick the Y rotation (+ optional mirror) that puts every baked frame on its socket
            var frames = parts.Where(p => p.name.EndsWith(BakedFrameSuffix)).ToList();
            Matrix4x4 best = Matrix4x4.identity;
            float bestErr = float.MaxValue;
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            foreach (float mirror in new[] { 1f, -1f })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f),
                    new Vector3(mirror, 1f, 1f));
                float err = 0f;
                foreach (MeshFilter f in frames)
                {
                    string socket = f.name.Substring("DoorFrame_".Length, f.name.Length - "DoorFrame_".Length - BakedFrameSuffix.Length);
                    Transform head = geometry.Find($"DoorFrame_{socket}_Head");
                    if (head == null) { err += 100f; continue; }
                    Vector3 c = m.MultiplyPoint3x4(LocalOf(f).MultiplyPoint3x4(f.sharedMesh.bounds.center));
                    err += (c - head.localPosition).magnitude;   // 3D: a frame's centre sits ~1 m below its head bar
                }
                if (err < bestErr) { bestErr = err; best = m; }
            }
            Debug.Log($"[CompiledPaperStyle] {room.roomId}: axis fix {best.rotation.eulerAngles} scale {best.lossyScale}, mean error {bestErr / Math.Max(1, frames.Count):F2} m");
            s_AxisFix = best;
            float mean = frames.Count > 0 ? bestErr / frames.Count : 0f;
            if (frames.Count == 0 || mean > 1.6f)
            {
                Debug.LogWarning($"[CompiledPaperStyle] {room.roomId}: baked frames do not match the sockets (mean {mean:F2} m); Paper_v1 shell kept.");
                return false;
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (HiddenPrefixes.Any(p => r.name.StartsWith(p, StringComparison.Ordinal)) && !r.name.EndsWith("_Glass"))
                    r.enabled = false;

            // Paper_v1's glass draws dark mullion lines that the compiled look does not have: a clean pane with a soft rim
            Material glass = MaterialAsset("MAT_Paper_Compiled_Glass", MembraneShader);
            glass.SetColor("_Vellum", new Color(0.92f, 0.96f, 1f));
            glass.SetFloat("_See", 0f);
            glass.SetFloat("_Alpha", 0.07f);
            glass.SetFloat("_EdgeGlow", 0.7f);
            glass.SetFloat("_EdgeWidth", 0.02f);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.EndsWith("_Glass") && r.TryGetComponent(out MeshFilter gf) && gf.sharedMesh != null)
                {
                    r.sharedMaterials = Enumerable.Repeat(glass, Math.Max(1, gf.sharedMesh.subMeshCount)).ToArray();
                    var block = new MaterialPropertyBlock();
                    block.SetVector("_HalfExtents", gf.sharedMesh.bounds.extents);
                    r.SetPropertyBlock(block);
                }
            Material mat = asset.CreateMaterial();
            foreach (MeshFilter f in parts)
            {
                bool frame = f.name.EndsWith(BakedFrameSuffix);
                var go = new GameObject(frame ? f.name : ShellName);
                go.transform.SetParent(geometry, false);
                Matrix4x4 m = best * LocalOf(f);
                SetLocal(go.transform, m);
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = Enumerable.Repeat(mat, Math.Max(1, f.sharedMesh.subMeshCount)).ToArray();   // one per Blender material slot
                r.shadowCastingMode = ShadowCastingMode.Off;   // the bake holds the room's own shadows
                r.receiveShadows = true;
            }
            return true;
        }

        /// <summary>TRS from a matrix that may be mirrored (negative determinant: the mirror goes into scale.x).</summary>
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

        static Matrix4x4 LocalOf(MeshFilter f)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = f.transform; t != null; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }

        static void AddPlayerShadow()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            if (player == null || !player.TryGetComponent(out CapsuleCollider capsule)) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(temp);
            var go = new GameObject("ShadowProxy");
            go.transform.SetParent(player.transform, false);
            go.transform.localPosition = capsule.center;
            go.transform.localScale = new Vector3(capsule.radius * 2f, capsule.height * 0.5f, capsule.radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        }

        static VolumeProfile VolumeProfileAsset()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            foreach (VolumeComponent c in profile.components.ToList())
            {
                profile.Remove(c.GetType());
                UnityEngine.Object.DestroyImmediate(c, true);
            }
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.None;      // AgX is applied in the compiled shaders (PaperAgX.hlsl)
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.85f;                // display-referred values after AgX
            bloom.intensity.value = 0.35f;
            bloom.scatter.value = 0.7f;
            bloom.tint.value = new Color(1f, 0.98f, 0.95f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.12f;
            vignette.smoothness.value = 0.5f;
            foreach (VolumeComponent c in profile.components)
                if (!AssetDatabase.IsSubAsset(c)) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }

    /// <summary>One compiled room on disk: manifest + model + lightmap, validated against the current inputs.</summary>
    public sealed class CompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public string Hash;

        public static string FolderOf(string levelId, string roomId) => $"{CompiledPaperStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when the room simply has no bake.</summary>
        public static bool TryLoad(string levelId, string roomId, out CompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            var manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath));
            string expected = HashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", roomId);
            if (manifest.hash != expected) { why = $"stale bake (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run compile_room.py"; return false; }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new CompiledRoom { Folder = folder, Model = model, Light = light, Hash = manifest.hash };
            return true;
        }

        public Material CreateMaterial()
        {
            string path = $"Assets/_Project/Art/Materials/MAT_Paper_Compiled_{Path.GetFileName(Folder)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(CompiledPaperStyle.ShellShader) ?? throw new InvalidOperationException(CompiledPaperStyle.ShellShader);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_LightMap", Light);
            mat.SetTexture("_FibreMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CompiledPaperStyle.FibrePath));
            mat.SetFloat("_FibreScale", 0.55f);
            mat.SetFloat("_FibreAmount", 0.045f);
            mat.SetFloat("_Exposure", 1f);
            mat.SetFloat("_ShadowStrength", 0.45f);
            CompiledPaperStyle.SetLut(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        static byte[] Lf(string path) => Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n", "\n"));

        /// <summary>= compile_room.py room_hash: sha256(level JSON (LF) \n roomId \n style \n script version).</summary>
        public static string HashOf(string levelJsonPath, string roomId)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>(Lf(levelJsonPath));
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{CompiledPaperStyle.StyleVersion}\n{ScriptVersion()}"));
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        public static string ScriptVersion()
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string path in Directory.GetFiles(CompiledPaperStyle.ScriptsFolder, "*.py")
                         .OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                data.AddRange(Encoding.UTF8.GetBytes(Path.GetFileName(path) + "\n"));
                data.AddRange(Lf(path));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
        }
    }

    /// <summary>Import settings for compiled rooms and the shared fibre texture.</summary>
    public sealed class CompiledRoomImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(CompiledPaperStyle.CompiledFolder + "/", StringComparison.Ordinal);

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
            mi.weldVertices = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.generateSecondaryUV = false;
        }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (Compiled)
            {
                bool pano = assetPath.EndsWith("/Pano.exr", StringComparison.Ordinal);
                ti.sRGBTexture = false;
                ti.mipmapEnabled = !pano;
                ti.wrapMode = TextureWrapMode.Clamp;
                if (pano) ti.wrapModeU = TextureWrapMode.Repeat;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;   // BC6H for the HDR lightmap
            }
            else if (assetPath == CompiledPaperStyle.LutPath)
            {
                ti.sRGBTexture = true;            // display-encoded LUT: sampling returns linear for the sRGB target
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath == CompiledPaperStyle.FibrePath)
            {
                ti.sRGBTexture = false;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.textureCompression = TextureImporterCompression.Compressed;
            }
        }
    }
}
