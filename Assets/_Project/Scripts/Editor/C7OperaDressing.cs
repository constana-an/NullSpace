using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Places dot's ch7 Blender deliverables (C7-02 props, C7-03 modules) into the opera reference scene and hides
    /// the opera FBX renderers they replace. Data: Data/Styles/C7OperaDressing.json, written by
    /// Tools/Blender/ch7/sync_dressing.py from dot's placements (opera Blender world: metres, Z up, yaw about Z).
    /// Runs on top of C7OperaReferenceBuilder's saved scene (built first if missing) and keeps out of its code: the
    /// opera map is another line's work. The props are added after the opera's lightmap bake, so they are lit in
    /// real time (SHD_C7_Prop reads dot's vertex-colour contact AO).
    /// </summary>
    public static class C7OperaDressing
    {
        const string ScenePath = "Assets/_Project/Scenes/Level_C7_OperaReference.unity";
        const string Folder = "Assets/_Project/Art/Chapter7/Dressing";
        const string TablePath = "Assets/_Project/Data/Styles/C7OperaDressing.json";
        const string OperaTextures = "Assets/_Project/Art/Chapter7/OperaReference/Textures";
        const string OperaMaterials = "Assets/_Project/Art/Chapter7/OperaReference/Materials";
        const string RootName = "C7 Dressing";
        const string CabinetGlassSlot = "M_C7P2_ScenicGlass";
        const string CabinetHotLensSlot = "M_C7P2_CabinetHotLens";

        [Serializable] sealed class Table { public MaterialSpec[] materials; public Instance[] instances; public string[] hide; public string[] skipped; public Shot[] shots; }

        /// <summary>A slot's textures (dot's Materials.json); model set = override for that model only.</summary>
        [Serializable] sealed class MaterialSpec { public string pack, model, slot, baseMap, roughMap; }

        [Serializable] sealed class Shot { public string name; public float[] eye, at; public float lens; }

        [Serializable]
        sealed class Instance
        {
            public string model;
            public bool lods;
            public float[] position;
            public float yaw, tilt;
            public float[] scale;
            public string tintSlot, tint;
        }

        [MenuItem("NULL SPACE/Levels/Dress C7 Opera Reference (dot props)")]
        public static void DressMenu() => Dress(rebuild: false);

        /// <summary>Batch: -executeMethod NullSpace.EditorTools.C7OperaDressing.DressBatch [-rebuildOpera]</summary>
        public static void DressBatch()
        {
            var args = Environment.GetCommandLineArgs();
            Dress(args.Contains("-rebuildOpera"));
            if (args.Contains("-shotsOut"))
                ShotsBatch();
        }

        public static void Dress(bool rebuild)
        {
            if (rebuild || !File.Exists(ScenePath))
                C7OperaReferenceBuilder.Build();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var table = JsonUtility.FromJson<Table>(File.ReadAllText(TablePath));

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName))
                UnityEngine.Object.DestroyImmediate(old);
            var building = scene.GetRootGameObjects().Single(g => g.name == "C7 Opera Reference");
            var visual = building.transform.Find("C7_OperaReference")
                ?? throw new InvalidOperationException("Opera visual model missing");
            var operaRenderers = visual.GetComponentsInChildren<MeshRenderer>(true);
            bool studioStairs = operaRenderers.Any(r => r.name.Contains("_StudioStairHandrail_"));
            float s = Mathf.Sign(operaRenderers.Single(r => r.name.Contains("_SalonEnd_")).bounds.center.x);

            // Hide what the props replace. Re-enable first so a shorter list un-hides.
            foreach (var r in operaRenderers)
                r.gameObject.SetActive(true);
            var unmatched = new List<string>();
            int hidden = 0;
            foreach (var fragment in table.hide)
            {
                if (studioStairs && IsGrandStairNewel(fragment))
                    continue;
                // The landings FBX names its parts SM_02_Landing{East,West}_<part>_<finish>.
                var hits = operaRenderers.Where(r => LandingFree(r.name).Contains(fragment)).ToArray();
                if (hits.Length == 0)
                    unmatched.Add(fragment);
                foreach (var r in hits)
                {
                    r.gameObject.SetActive(false);
                    hidden++;
                }
            }

            var root = new GameObject(RootName);
            var materials = new Dictionary<string, Material>();
            specs = table.materials ?? Array.Empty<MaterialSpec>();
            var counts = new Dictionary<string, int>();
            foreach (var inst in table.instances)
            {
                if (studioStairs && inst.model.StartsWith("Modules/SM_C7_BalustradeRun_01_",
                                                          StringComparison.Ordinal))
                    continue;
                string label = Path.GetFileName(inst.model);
                var obj = new GameObject(label + "_" + (counts[label] = counts.GetValueOrDefault(label) + 1));
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = new Vector3(s * inst.position[0], inst.position[2], inst.position[1]);
                // The opera FBX maps Blender (x, y, z) to Unity (s x, z, y): yaw about Blender Z becomes -s yaw about
                // Unity Y, a tilt about Blender Y becomes -s tilt about Unity Z.
                obj.transform.localRotation = Quaternion.Euler(0, -s * inst.yaw * Mathf.Rad2Deg, 0)
                    * Quaternion.Euler(0, 0, -s * inst.tilt * Mathf.Rad2Deg);
                obj.transform.localScale = new Vector3(inst.scale[0], inst.scale[2], inst.scale[1]);
                if (inst.lods)
                {
                    var lod0 = Spawn(inst.model + "_LOD0", obj.transform, materials);
                    var lod1 = Spawn(inst.model + "_LOD1", obj.transform, materials);
                    var group = obj.AddComponent<LODGroup>();
                    group.SetLODs(new[]
                    {
                        new LOD(.10f, lod0.GetComponentsInChildren<Renderer>()),
                        new LOD(.004f, lod1.GetComponentsInChildren<Renderer>()),
                    });
                    group.RecalculateBounds();
                }
                else
                {
                    var model = Spawn(inst.model, obj.transform, materials);
                    if (inst.model == "Props2/SM_C7_MainCurtain")
                        ApplyMainCurtainOpen(model);
                }
                if (!string.IsNullOrEmpty(inst.tint))
                    Tint(obj, inst.tintSlot, inst.tint);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            if (unmatched.Count > 0)
                Debug.LogWarning("C7_DRESSING unmatched hide fragments (" + unmatched.Count + "): " + string.Join(", ", unmatched));
            foreach (var skip in table.skipped ?? Array.Empty<string>())
                Debug.Log("C7_DRESSING skipped " + skip);
            Debug.Log($"C7_DRESSING placed {table.instances.Length} instances, hid {hidden} opera renderers, "
                + $"{materials.Count} materials, lateral sign {s}");
        }

        /// <summary>
        /// Batch: -executeMethod NullSpace.EditorTools.C7OperaDressing.ShotsBatch [-shotsOut Screenshots/c7dress]
        /// Renders dot's review cameras (eye 1.6 m) from the dressed scene: &lt;name&gt;_before (opera FBX only) and
        /// &lt;name&gt;_after, through the player camera's URP settings and the opera volume.
        /// </summary>
        public static void ShotsBatch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shotsOut");
            string folder = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Screenshots/c7dress";
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var table = JsonUtility.FromJson<Table>(File.ReadAllText(TablePath));
            var dressing = scene.GetRootGameObjects().Single(g => g.name == RootName);
            var visual = scene.GetRootGameObjects().Single(g => g.name == "C7 Opera Reference").transform.Find("C7_OperaReference");
            var hidden = visual.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.gameObject.activeSelf)
                .Select(r => r.gameObject).ToArray();
            float s = Mathf.Sign(visual.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name.Contains("_SalonEnd_")).bounds.center.x);
            var mirrors = visual.GetComponentsInChildren<PlanarMirror>(true);
            var cam = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<Camera>()).First(c => c);
            cam.transform.parent.root.GetComponentsInChildren<MonoBehaviour>().ToList().ForEach(b => b.enabled = false);
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            Vector3 U(float[] p) => new Vector3(s * p[0], p[2], p[1]);
            foreach (var shot in table.shots)
            {
                cam.transform.SetPositionAndRotation(U(shot.eye), Quaternion.LookRotation(U(shot.at) - U(shot.eye), Vector3.up));
                float hfov = 2 * Mathf.Atan(18f / shot.lens) * Mathf.Rad2Deg;
                cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(hfov, cam.aspect);
                foreach (var after in new[] { false, true })
                {
                    dressing.SetActive(after);
                    foreach (var g in hidden)
                        g.SetActive(!after);
                    // These editor snapshots do not run the mirrors' LateUpdate.
                    foreach (var mirror in mirrors)
                        if (mirror.ShouldRender(cam))
                            mirror.RenderFor(cam, Mathf.RoundToInt(w * mirror.ResolutionScale),
                                Mathf.RoundToInt(h * mirror.ResolutionScale));
                    cam.Render();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes($"{folder}/{shot.name}_{(after ? "after" : "before")}.png", tex.EncodeToPNG());
                }
            }
            Debug.Log($"C7_DRESSING_SHOTS {table.shots.Length * 2} images -> {folder}");
        }

        static readonly System.Text.RegularExpressions.Regex Landing =
            new System.Text.RegularExpressions.Regex(@"^(SM_\d\d_)Landing(?:East|West)_");

        internal static bool IsGrandStairNewel(string name) =>
            name.StartsWith("SM_01_GrandStair", StringComparison.Ordinal) &&
            name.Contains("Newel", StringComparison.Ordinal);

        static string LandingFree(string name) => Landing.Replace(name, "$1");

        internal static GameObject SpawnProp(string name, Transform parent)
        {
            if (specs.Length == 0)
                specs = JsonUtility.FromJson<Table>(File.ReadAllText(TablePath)).materials;
            var prop = Spawn("Props2/SM_C7_" + name, parent, new Dictionary<string, Material>());
            PrefabUtility.UnpackPrefabInstance(prop, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return prop;
        }

        static GameObject Spawn(string model, Transform parent, Dictionary<string, Material> materials)
        {
            string path = Folder + "/" + model + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter
                ?? throw new FileNotFoundException("Missing dressing model " + path, path);
            if (!importer.bakeAxisConversion || importer.importAnimation || importer.generateSecondaryUV
                || importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                importer.bakeAxisConversion = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.generateSecondaryUV = false;
                importer.SaveAndReimport();
            }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            string pack = model.Split('/')[0], file = Path.GetFileName(model);
            foreach (var r in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                r.sharedMaterials = slots.Select(m => Material(pack, file, m ? m.name : "M_Unknown", materials)).ToArray();
                r.shadowCastingMode = slots.Any(m => m && m.name == CabinetGlassSlot)
                    ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
            return obj;
        }

        internal static void ApplyMainCurtainOpen(GameObject model)
        {
            var parts = model.GetComponentsInChildren<Transform>(true);
            var cloth = Load<Material>(OperaMaterials + "/M_C7R_RightCurtainVelvet.mat");
            var braid = Load<Material>(OperaMaterials + "/M_C7R_RightCurtainBraid.mat");

            void SetVisibility(Transform part, bool visible)
            {
                if (part.gameObject.activeSelf == visible)
                    return;
                part.gameObject.SetActive(visible);
                PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
            }

            foreach (var side in new[] { "Left", "Right" })
            {
                var closed = parts.Single(part => part.name == $"Closed_{side}_Move");
                var opened = parts.Single(part => part.name == $"Open_{side}_State");
                SetVisibility(closed, false);
                SetVisibility(opened, true);

                var panel = opened.Find($"Curtain_Open_{side}");
                SetVisibility(panel, true);
                panel.GetComponent<MeshRenderer>().sharedMaterial = cloth;
                PrefabUtility.RecordPrefabInstancePropertyModifications(panel.GetComponent<MeshRenderer>());
                var closedPanel = closed.Find($"Curtain_Closed_{side}").GetComponent<MeshRenderer>();
                SetVisibility(closedPanel.transform, true);
                closedPanel.sharedMaterial = cloth;
                PrefabUtility.RecordPrefabInstancePropertyModifications(closedPanel);
                var binding = opened.Find($"Curtain_Binding_{side}").GetComponent<MeshRenderer>();
                SetVisibility(binding.transform, true);
                binding.sharedMaterial = braid;
                PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
            }

            var track = parts.Single(part => part.name == "CurtainTrack").GetComponent<MeshRenderer>();
            var returns = parts.Single(part => part.name == "CurtainTrackReturns").GetComponent<MeshRenderer>();
            returns.sharedMaterial = track.sharedMaterial;
            PrefabUtility.RecordPrefabInstancePropertyModifications(returns);
        }

        static MaterialSpec[] specs = Array.Empty<MaterialSpec>();

        /// <summary>
        /// Per-instance colour of one slot (the coats' Fabric): base colour = texture x tint. One material asset per
        /// colour (a MaterialPropertyBlock would not be saved with the scene).
        /// </summary>
        static void Tint(GameObject obj, string slot, string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var color))
                throw new InvalidDataException("Bad tint " + hex);
            int hits = 0;
            foreach (var r in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i].name.EndsWith("_" + slot))
                        continue;
                    string path = $"{Folder}/Materials/{mats[i].name}_{hex.TrimStart('#')}.mat";
                    var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!tinted)
                    {
                        tinted = new Material(mats[i]);
                        AssetDatabase.CreateAsset(tinted, path);
                    }
                    tinted.CopyPropertiesFromMaterial(mats[i]);
                    tinted.SetColor("_BaseColor", color);
                    EditorUtility.SetDirty(tinted);
                    mats[i] = tinted;
                    hits++;
                }
                r.sharedMaterials = mats;
            }
            if (hits == 0)
                throw new InvalidDataException($"{obj.name} has no {slot} slot to tint");
        }

        static Material Material(string pack, string model, string slot, Dictionary<string, Material> cache)
        {
            if (slot is "M_C7R_RightCurtainVelvet" or "M_C7R_RightCurtainBraid"
                or "M_C7R_SalonVelvet" or "M_C7R_SalonSeat" or "M_C7R_SalonWelt")
                return Load<Material>(OperaMaterials + "/" + slot + ".mat");
            // dot names a slot after the opera's own material (C7-03d balustrade runs: M_C7R_Ivory, _LandingGilt, ...)
            // when the piece must match the opera finish exactly.
            if (slot.StartsWith("M_C7R_", StringComparison.Ordinal) && File.Exists(OperaMaterials + "/" + slot + ".mat"))
                return Load<Material>(OperaMaterials + "/" + slot + ".mat");

            // dot's Materials.json: a per-model override, else the slot's own textures, else the pack's trim atlas.
            var spec = specs.FirstOrDefault(m => m.pack == pack && m.model == model && m.slot == slot)
                ?? specs.FirstOrDefault(m => m.pack == pack && string.IsNullOrEmpty(m.model) && m.slot == slot);
            string variant = spec != null && !string.IsNullOrEmpty(spec.model) ? "_" + spec.baseMap : "";
            string key = pack + "/" + slot + variant;
            if (cache.TryGetValue(key, out var cached))
                return cached;
            Directory.CreateDirectory(Folder + "/Materials");
            string path = $"{Folder}/Materials/{pack}_{slot.Replace('.', '_')}{variant}.mat";
            string atlas = pack == "Modules" ? "T_C7Modules" : "T_C7Puzzle";
            var trim = Load<Texture2D>($"{Folder}/{pack}/{spec?.baseMap ?? atlas + "_Trim"}.png");
            var rough = Load<Texture2D>($"{Folder}/{pack}/{spec?.roughMap ?? atlas + "_Roughness"}.png", linear: true);
            string n = slot.ToLowerInvariant();
            bool cabinetGlass = slot == CabinetGlassSlot;
            bool cabinetDiffuser = slot == "M_C7P2_CabinetDiffuser";
            bool cabinetHotLens = slot == CabinetHotLensSlot;

            Shader shader;
            if (n.Contains("_emit"))
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            else if (cabinetGlass || cabinetDiffuser || cabinetHotLens || n.Contains("glass") && !n.Contains("scenic") || n == "gel")
                shader = Shader.Find("Universal Render Pipeline/Lit");
            else
                shader = Shader.Find("NullSpace/SHD_C7_Prop");
            if (!shader)
                throw new InvalidOperationException("Shader missing for " + slot);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (n.Contains("_emit"))
            {
                // Lamps, candles, cue lights: unlit and above bloom threshold (1.16 in the opera volume).
                mat.SetTexture("_BaseMap", trim);
                mat.SetColor("_BaseColor", new Color(1.9f, 1.65f, 1.3f));
            }
            else if (cabinetHotLens)
            {
                mat.SetColor("_BaseColor", new Color(.69f, .52f, .32f));
                mat.SetFloat("_Metallic", 0);
                mat.SetFloat("_Smoothness", .43f);
                mat.SetTexture("_EmissionMap", Load<Texture2D>(
                    $"{Folder}/{pack}/T_C7P2_CabinetLens_Emission.png", linear: true));
                mat.SetColor("_EmissionColor", new Color(8.4f, 5.80f, 3.19f));
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (cabinetDiffuser)
            {
                mat.SetColor("_BaseColor", new Color(.54f, .33f, .17f));
                mat.SetFloat("_Metallic", 0);
                mat.SetFloat("_Smoothness", .48f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(.65f, .37f, .16f));
            }
            else if (shader.name.EndsWith("/Lit"))
            {
                // The cabinet has two tinted panes with real thickness and an illuminated interior.
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_Blend", 0);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetTexture("_BaseMap", n == "gel" ? trim : null);
                var tint = n == "gel" ? new Color(.95f, .55f, .30f, .55f) : new Color(.80f, .86f, .88f, .22f);
                if (cabinetGlass)
                {
                    tint = new Color(.53f, .55f, .40f, .34f);
                    string normalPath = $"{Folder}/{pack}/T_C7P2_CabinetPane_N.png";
                    if (AssetImporter.GetAtPath(normalPath) is TextureImporter paneImporter
                        && paneImporter.textureType != TextureImporterType.NormalMap)
                    {
                        paneImporter.textureType = TextureImporterType.NormalMap;
                        paneImporter.SaveAndReimport();
                    }
                    mat.SetTexture("_BumpMap", Load<Texture2D>(normalPath));
                    mat.SetFloat("_BumpScale", .26f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_AlphaToMask", 0);
                    mat.SetFloat("_ZWriteControl", 2);
                    mat.SetShaderPassEnabled("ShadowCaster", false);
                }
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Smoothness", cabinetGlass ? .66f : .92f);
                mat.SetFloat("_Metallic", 0);
            }
            else
            {
                bool scenic = n.Contains("scenic");
                mat.SetTexture("_BaseMap", scenic ? Load<Texture2D>(OperaTextures + "/T_Opera_ScenicGlass.png") : trim);
                mat.SetTexture("_RoughMap", rough);
                mat.SetColor("_BaseColor", Color.white);
                bool metal = n.Contains("brass") || n.Contains("gilt") || n.Contains("iron") || n.Contains("steel") || n == "mirror";
                mat.SetFloat("_Metallic", metal ? 1 : 0);
                // Cloth carries almost no environment reflection. At full scale the atlas's smooth tiles (rough .24)
                // gave the coat linings a pale blue Fresnel fringe from the night skybox (the cloakroom has no probe).
                bool cloth = n == "fabric" || n.Contains("wool") || n.Contains("velvet") || n.Contains("canvas")
                    || n.Contains("seat") || n.Contains("welt");
                mat.SetFloat("_Smoothness", cloth ? .3f : n.Contains("silk") ? .6f : 1);
                mat.SetFloat("_OcclusionStrength", 1);
                mat.SetFloat("_Cull", (float)CullMode.Back);
            }
            EditorUtility.SetDirty(mat);
            return cache[key] = mat;
        }

        static T Load<T>(string path, bool linear = false) where T : UnityEngine.Object
        {
            if (linear && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.sRGBTexture)
            {
                ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing asset", path);
        }
    }
}
