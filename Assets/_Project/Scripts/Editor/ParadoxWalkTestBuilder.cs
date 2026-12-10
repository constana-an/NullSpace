using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Player;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static class ParadoxWalkTestBuilder
    {
        const string Assets = "Assets/_Project/Art/ParadoxSanctuary/V10_3";
        internal const string ScenePath = "Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity";
        const string PlayerPath = "Assets/_Project/Prefabs/Player/PF_Player.prefab";
        const string SessionKey = "ParadoxWalkTest.Verify";

        [Serializable] sealed class Data
        {
            public Finish[] finishes;
            public Fixture[] lights;
            public Waypoint[] route;
            public Waypoint[] inspection;
            public Waypoint[] overlook;
        }

        [Serializable] sealed class Finish
        {
            public string name, color, texture, emissionColor, kind;
            public float opacity, metallic, smoothness, emission;
        }

        [Serializable] sealed class Fixture
        {
            public string name, kind;
            public float[] position, color, forward;
            public float power, size, spotSize;
        }

        [Serializable] sealed class Waypoint
        {
            public string name;
            public float[] point;
        }

        [Serializable] sealed class Route
        {
            public string[] names;
            public Vector3[] main;
            public Vector3[] inspection;
            public Vector3[] overlook;
        }

        [MenuItem("NULL SPACE/Levels/Build Paradox Sanctuary Walk Test")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Leave Play Mode before rebuilding the test scene.");

            var previous = SceneManager.GetActiveScene();
            var useSingleScene = Application.isBatchMode;
            if (!useSingleScene && string.IsNullOrEmpty(previous.path))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                useSingleScene = string.IsNullOrEmpty(previous.path);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                useSingleScene ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                CreateScene(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save " + ScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Paradox Walk] Saved " + ScenePath);
            }
            finally
            {
                if (!useSingleScene && previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        public static void BuildAndVerify()
        {
            Build();
            VerifyBatch();
        }

        [MenuItem("NULL SPACE/Levels/Open Paradox Sanctuary Walk Test")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!File.Exists(ScenePath))
                Build();
            if (File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        static void CreateScene(Scene scene)
        {
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(Assets + "/SceneData.json"));
            var useLookdev = File.Exists(ParadoxWalkLookdev.Folder + "/ParadoxV103_Lookdev.fbx");
            var styles = useLookdev ? ParadoxWalkLookdev.ReadStyles() : null;
            var materials = data.finishes.ToDictionary(f => f.name, f =>
            {
                if (useLookdev && ParadoxWalkLookdev.IsWater(f.name))
                    return ParadoxWalkLookdev.Water(f.name);
                if (useLookdev && styles.TryGetValue(f.name, out var style))
                    return ParadoxWalkLookdev.Stone(f.name, style, FromHex(f.color), f.smoothness);
                return MakeMaterial(f);
            });
            var root = new GameObject("Paradox Sanctuary V10.3");
            var art = Import("ParadoxV103", root.transform, true,
                useLookdev ? ParadoxWalkLookdev.Folder + "/ParadoxV103_Lookdev.fbx" : null);
            var basis = ReadBasis(art);
            Vector3 Convert(float[] p) => basis.MultiplyPoint3x4(new Vector3(p[0], p[1], p[2]));
            var renderers = art.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; ++i)
                {
                    var source = slots[i];
                    if (source == null || !materials.TryGetValue(source.name, out var assigned))
                        throw new InvalidDataException($"FBX material slot {r.name}/{i}: {source?.name ?? "(empty)"}");
                    slots[i] = assigned;
                }
                r.sharedMaterials = slots;
            }

            var collision = Import("ParadoxV103_Collision", root.transform, false);
            PrefabUtility.UnpackPrefabInstance(collision, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var filter in collision.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.TryGetComponent<MeshRenderer>(out var renderer))
                    Object.DestroyImmediate(renderer);
                var mesh = filter.sharedMesh;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                Object.DestroyImmediate(filter);
            }

            var route = new Route
            {
                names = data.route.Select(p => p.name).ToArray(),
                main = data.route.Select(p => Convert(p.point)).ToArray(),
                inspection = data.inspection.Select(p => Convert(p.point)).ToArray(),
                overlook = data.overlook.Select(p => Convert(p.point)).ToArray()
            };
            var low = route.main.Min(p => p.y);
            var high = route.main.Max(p => p.y);
            if (Mathf.Abs(high - low - 21f) > .03f)
                throw new InvalidDataException($"Unexpected scale: {low:F3} to {high:F3} m.");
            File.WriteAllText(Assets + "/UnityRoute.json", JsonUtility.ToJson(route, true));
            AssetDatabase.ImportAsset(Assets + "/UnityRoute.json");

            AddLighting(root.transform, data, basis, useLookdev);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PlayerPath), scene);
            var motor = player.GetComponent<PlayerMotor>();
            var respawn = player.GetComponent<PlayerRespawn>();
            motor.Tuning = TestTuning(motor.Tuning);
            motor.ApplyCapsuleDimensions();
            var start = route.main[0];
            var compass = Vector3.ProjectOnPlane(route.main[1] - start, Vector3.up);
            player.transform.SetPositionAndRotation(start + Vector3.up * (motor.Tuning.height * .5f + .025f),
                Quaternion.LookRotation(compass));
            var safeArea = new Bounds(start, Vector3.zero);
            foreach (var pt in route.main.Concat(route.inspection).Concat(route.overlook))
                safeArea.Encapsulate(pt);
            safeArea.Expand(new Vector3(16f, 8f, 16f));
            respawn.SetLevelArea(safeArea, 3f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            PrefabUtility.RecordPrefabInstancePropertyModifications(respawn);

            var cam = player.GetComponentInChildren<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.219f, .307f, .387f);
            cam.nearClipPlane = .045f;
            cam.farClipPlane = 280f;
            cam.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            if (useLookdev)
            {
                ParadoxWalkLookdev.Configure(root.transform, cam, basis, renderers);
                ParadoxWalkFinish.Apply(root.transform, basis);
            }

            var end = new GameObject("Tower exit").AddComponent<GoalZone>();
            end.transform.position = route.main[^1] - Vector3.up * .022f;
            end.GoalId = "ParadoxTestExit";
            end.Size = new Vector3(2.15f, 1.65f, 2.0f);
            root.AddComponent<ParadoxWalkTest>().Configure(motor, respawn, end);
            Physics.SyncTransforms();
            Debug.Log($"[Paradox Walk] {renderers.Length} renderers, {collision.GetComponentsInChildren<MeshCollider>().Length} colliders. Floor range {low:F2} to {high:F2} m.");
        }

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        static GameObject Import(string name, Transform parent, bool visual, string overridePath = null)
        {
            var path = overridePath ?? $"{Assets}/{name}.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
                throw new FileNotFoundException(path);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.preserveHierarchy = true;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.isReadable = !visual;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = visual ? ModelImporterTangents.CalculateMikk : ModelImporterTangents.None;
            importer.materialImportMode = visual ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var item = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);
            item.name = name;
            return item;
        }

        internal static Matrix4x4 ReadBasis(GameObject art)
        {
            Vector3 Anchor(string a) => art.GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "PS_Axis_" + a).position;
            var origin = Anchor("Origin");
            var x = Anchor("X") - origin;
            var y = Anchor("Y") - origin;
            var z = Anchor("Z") - origin;
            if (Mathf.Abs(x.magnitude - 1f) + Mathf.Abs(y.magnitude - 1f) + Mathf.Abs(z.magnitude - 1f) > .01f
                || Vector3.Dot(z, Vector3.up) < .999f)
                throw new InvalidDataException($"Imported FBX axes or scale invalid: {x}, {y}, {z}");
            Debug.Log($"[Paradox Walk] Blender axes in Unity: {x} {y} {z}.");
            return new Matrix4x4(x, y, z, new Vector4(origin.x, origin.y, origin.z, 1f));
        }

        static Color FromHex(string value) =>
            ColorUtility.TryParseHtmlString(value, out var color) ? color : Color.gray;

        static Material MakeMaterial(Finish f)
        {
            var path = Assets + "/Materials/" + f.name + ".mat";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("URP Lit shader missing.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader) { name = f.name };
                AssetDatabase.CreateAsset(m, path);
            }
            var albedo = string.IsNullOrEmpty(f.texture) ? null :
                AssetDatabase.LoadAssetAtPath<Texture2D>(Assets + "/Textures/" + f.texture + ".png");
            var c = albedo ? Color.white : FromHex(f.color);
            c.a = f.opacity;
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Metallic", f.metallic);
            m.SetFloat("_Smoothness", f.smoothness);
            if (f.opacity < 1f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", (int)CullMode.Off);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            if (f.emission > .01f)
            {
                m.SetColor("_EmissionColor", FromHex(f.emissionColor) * Mathf.Min(f.emission, 2.3f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static PlayerTuning TestTuning(PlayerTuning baseline)
        {
            var path = Assets + "/ParadoxWalkTuning.asset";
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(path);
            if (!tuning)
            {
                tuning = Object.Instantiate(baseline);
                tuning.name = "Paradox Walk Tuning";
                AssetDatabase.CreateAsset(tuning, path);
            }
            tuning.radius = .265f;
            EditorUtility.SetDirty(tuning);
            return tuning;
        }

        static void AddLighting(Transform root, Data data, Matrix4x4 basis, bool useLookdev)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.48f, .56f, .66f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .40f, .44f);
            RenderSettings.ambientGroundColor = new Color(.24f, .26f, .27f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.233f, .318f, .404f);
            RenderSettings.fogDensity = useLookdev ? .0082f : .0065f;
            if (useLookdev)
            {
                RenderSettings.ambientSkyColor = new Color(.54f,.62f,.73f);
                RenderSettings.ambientEquatorColor = new Color(.43f,.46f,.52f);
                RenderSettings.ambientGroundColor = new Color(.24f,.25f,.28f);
                RenderSettings.fogColor = new Color(.277f,.335f,.401f);
            }
            var group = new GameObject("Sanctuary lights").transform;
            group.SetParent(root, false);
            var key = new GameObject("Open sky").AddComponent<Light>();
            key.transform.SetParent(group, false);
            key.type = LightType.Directional;
            key.intensity = useLookdev ? 1.00f : .81f;
            key.color = new Color(.68f, .80f, 1f);
            key.transform.rotation = Quaternion.Euler(45f, -39f, 0f);
            key.shadows = LightShadows.Soft;
            // Keep physical lamps and the light entering from major openings.
            var openingLights = new HashSet<string> {
                "Cistern_Slit", "Nave_Slit_Rim", "Nave_Slit_Second", "Tower_Skylight",
                "Court_Soft_Fill", "Aqueduct_Rim", "V10_Court_Sky_Bounce",
                "V4_Gate_Inside_Warm", "V4_Court_Pool_Soft", "V2_Cistern_Water_Bounce",
                "V6_Cistern_Intake_Cool", "V2_Service_Slatted_Moon", "V6_Fall_Volume_Key",
                "V8_Court_Descent_Side_Light", "V9_A_Cool_Threshold", "V9_Return_Amber",
                "V9_Deck_Under_Aqueduct", "V10_1_Overflow_Coping_Skim",
                "V10_1_Fall_Through_Portal", "V10_1_Lower_Passage_Mouth",
                "V10_1_Inverted_Arch_Stone_Graze", "V10_1_Inverted_Treads_Cold",
                "V10_3_Overflow_Sill_Graze", "V10_Exit_Sky", "V10_Aqueduct_Threshold",
                "V3_Portal_Coping_Rim", "V10_Deck_Open_Sky", "V9_Deck_Overcast", "V7_Roof_Court_Rim"
            };
            foreach (var f in data.lights.Where(f => f.kind != "sun" &&
                (useLookdev ? f.kind == "point" || openingLights.Contains(f.name.Replace("LD_PS_", "")) : f.power >= 37f)))
            {
                var lamp = new GameObject(f.name.Replace("LD_PS_", "")).AddComponent<Light>();
                lamp.transform.SetParent(group, false);
                lamp.transform.position = basis.MultiplyPoint3x4(new Vector3(f.position[0], f.position[1], f.position[2]));
                lamp.color = new Color(f.color[0], f.color[1], f.color[2]).gamma;
                lamp.type = f.kind == "point" ? LightType.Point : LightType.Spot;
                lamp.range = Mathf.Clamp(2.8f + Mathf.Sqrt(f.power) * .42f, 4.4f, 25f);
                lamp.intensity = Mathf.Clamp(Mathf.Sqrt(f.power) * .28f, 2.2f, 15f);
                var v = basis.MultiplyVector(new Vector3(f.forward[0], f.forward[1], f.forward[2]));
                lamp.transform.rotation = Quaternion.LookRotation(v, Mathf.Abs(v.normalized.y) > .98f ? Vector3.forward : Vector3.up);
                if (lamp.type == LightType.Spot)
                {
                    lamp.spotAngle = f.kind == "area" ? 104f : Mathf.Clamp(f.spotSize * Mathf.Rad2Deg, 35f, 125f);
                    lamp.innerSpotAngle = lamp.spotAngle * .62f;
                }
                lamp.shadows = LightShadows.None;
                if (useLookdev)
                {
                    bool towerExit = f.name.Contains("Tower_Exit");
                    lamp.intensity *= towerExit ? .48f : f.kind == "point" ? 1.04f : .78f;
                    if (towerExit)
                        lamp.range *= .78f;
                }
            }
        }

        public static void VerifyBatch()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(SessionKey, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        static void ScheduleVerification()
        {
            if (!SessionState.GetBool(SessionKey, false))
                return;
            EditorApplication.delayCall += VerifyInPlayMode;
        }

        static void VerifyInPlayMode()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.delayCall += VerifyInPlayMode;
                return;
            }
            SessionState.EraseBool(SessionKey);
            try
            {
                var route = JsonUtility.FromJson<Route>(File.ReadAllText(Assets + "/UnityRoute.json"));
                var player = Object.FindFirstObjectByType<PlayerMotor>();
                var finish = Object.FindFirstObjectByType<ParadoxWalkTest>();
                var art = finish.transform.Find("ParadoxV103").gameObject;
                var meshNames = art.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled)
                    .Select(r => r.name).ToHashSet(StringComparer.Ordinal);
                foreach (var name in new[] {
                    "SM_PS_Court_Water_Slab_And_Spill",
                    "SM_PS_V6_Stone_Drainage_Conduit",
                    "SM_PS_V6_Drainage_Water_And_Cistern_Feed",
                    "SM_PS_V6_Continuous_Aqueduct_Water"
                })
                {
                    if (!meshNames.Contains(name))
                        throw new InvalidDataException("Water system mesh missing: " + name);
                }
                Debug.Log("[Paradox Walk] Aqueduct water, waterfall, buried culvert and cistern feed present.");
                var basis = ReadBasis(art);
                Vector3 Aim(float x, float y, float z) => basis.MultiplyPoint3x4(new Vector3(x, y, z));
                player.GetComponent<PlayerInputController>().enabled = false;
                player.GetComponent<PlayerRespawn>().enabled = false;
                player.enabled = false;
                var args = Environment.GetCommandLineArgs();
                if (args.Contains("-paradoxInteriorCameras"))
                    ParadoxInteriorLighting.CheckLightmaps(art.transform);
                var option = Array.IndexOf(args, "-paradoxCaptureDir");
                var captureDir = option >= 0 && option + 1 < args.Length ? args[option + 1] : null;
                var detours = args.Contains("-paradoxDetours");
                var camera = player.GetComponentInChildren<Camera>();
                int arrivalOption = Array.IndexOf(args, "-paradoxArrivalViews");
                string arrivalDir = null;
                Vector3 streetForward = Vector3.ProjectOnPlane(route.main[1]-route.main[0], Vector3.up).normalized;
                if (arrivalOption >= 0)
                {
                    if (arrivalOption + 1 >= args.Length || args[arrivalOption+1].StartsWith("-") ||
                        args.Contains("-paradoxInteriorCameras"))
                        throw new ArgumentException("Arrival views need their own unfiltered output directory.");
                    arrivalDir = args[arrivalOption+1];
                    float spawnError = Vector3.Distance(player.FeetPosition, route.main[0]);
                    float facingError = Vector3.Angle(camera.transform.forward, streetForward);
                    if (spawnError > .10f || facingError > 2f)
                        throw new InvalidDataException($"Night street arrival off route: {spawnError:F3} m, {facingError:F2} degrees.");
                    Debug.Log($"PARADOX_ARRIVAL spawn_error_m={spawnError:F4} heading_error_deg={facingError:F2}");
                    Capture(camera, arrivalDir, "01-arrival", camera.transform.position + camera.transform.forward);
                    Capture(camera, arrivalDir, "02-arrival-reverse", camera.transform.position - streetForward);
                }
                if (captureDir != null)
                    Capture(camera, captureDir, "01-opera-night-street", route.main[2] + Vector3.up * 2f);
                var film = ParadoxRouteFilm.FromArguments(args, camera, basis);
                var minY = player.FeetPosition.y;
                var maxY = minY;
                var walked = 0f;
                var before = player.FeetPosition;
                var points = detours ? WithDetours(route) : route.names.Zip(route.main, (name, point) => (name, point));
                Vector3 waterEye = default, rillEye = default;
                bool rillMotion = args.Contains("-paradoxRillMotion");
                bool cisternMotion = args.Contains("-paradoxCisternInterior") && args.Contains("-paradoxWaterMotion");
                Vector3? cisternEye = null;
                if (cisternMotion && (captureDir == null || args.Contains("-paradoxInteriorCameras")))
                    throw new ArgumentException("Cistern motion needs an unfiltered capture directory.");
                if (rillMotion && (!detours || captureDir == null || film != null ||
                    args.Contains("-paradoxWaterMotion") || args.Contains("-paradoxInteriorCameras")))
                    throw new ArgumentException("Rill motion needs a capture directory and the inspection detour in its own run.");
                void CheckSolid(string name, Vector3 origin, Vector3 target)
                {
                    var part = finish.transform.Find("Walk details/" + name);
                    var collider = part ? part.GetComponent<MeshCollider>() : null;
                    if (!collider || !collider.enabled || !collider.Raycast(
                        new Ray(origin, (target-origin).normalized), out _, Vector3.Distance(origin,target)))
                        throw new InvalidDataException("No solid contact at " + name);
                }
                if (args.Contains("-paradoxCisternInterior"))
                {
                    CheckSolid("Service stair well invert", Aim(57.6f,-8.95f,-4.35f), Aim(57.6f,-8.95f,-4.62f));
                    CheckSolid("Service stair trench grate", Aim(58.11f,-9.22f,-4.35f), Aim(58.11f,-9.22f,-4.62f));
                    CheckSolid("Service stair well invert", Aim(58.22f,-9.22f,-4.85f), Aim(58.22f,-9.22f,-4.95f));
                    Debug.Log("PARADOX_CISTERN_CONTACTS floor=pass grate=pass drain_bed=pass");
                }
                if (args.Contains("-paradoxNave"))
                {
                    CheckSolid("Nave stair handrail", Aim(80.10f,30f,9.77f), Aim(79.05f,30f,9.77f));
                    CheckSolid("Nave stair lower rail", Aim(80.10f,30f,9.21f), Aim(79.05f,30f,9.21f));
                    var solids = finish.transform.Find("ParadoxV103_Collision");
                    var vault = solids.Find("SM_PS_Sideways_Nave_Vault_Stone_Rings").GetComponent<MeshCollider>();
                    var stairs = solids.Find("SM_PS_Nave_Entry_Ledge_And_Side_Route").GetComponent<MeshCollider>();
                    for (int step = 0; step < 3; ++step)
                    {
                        float height = 7.5f + (step+1)/6f;
                        for (int i = 0; i < 40; ++i)
                        {
                            var ray = new Ray(Aim(79.30f+i*.10f,28.10f+step*.288f,height+.52f), Vector3.down);
                            if (!stairs.Raycast(ray, out var tread, .58f) ||
                                (vault.Raycast(ray, out var stone, .58f) && stone.distance < tread.distance-.007f))
                                throw new InvalidDataException($"Vault or missing tread at step {step+1}, sample {i}.");
                        }
                    }
                    Debug.Log("PARADOX_NAVE_CONTACTS handrail=pass lower_rail=pass tread_clearance=120/120");
                }
                if (rillMotion)
                {
                    CheckSolid("Gate footing mortar bed", Aim(5.6f,-10.8f,-1f), Aim(5.6f,-12.1f,-1f));
                    CheckSolid("Inspection cast feed bend", Aim(21.30f,1.38f,-4.18f), Aim(22.12f,1.38f,-4.18f));
                    Debug.Log("PARADOX_WATERCOURT_CONTACTS gate=pass feed=pass");
                }
                bool captureApproach = captureDir != null && args.Contains("-paradoxSignApproach");
                film?.Sample(route.names[0], camera.transform.position, player.transform.forward);
                int checkpoint = 0;
                foreach (var (name, target) in points.Skip(1))
                {
                    ++checkpoint;
                    var delta = Vector3.ProjectOnPlane(target - player.FeetPosition, Vector3.up);
                    var budget = Mathf.CeilToInt(delta.magnitude * 80f) + 230;
                    for (int step = 0; delta.magnitude > .19f && step < budget; ++step)
                    {
                        player.transform.rotation = Quaternion.LookRotation(delta);
                        player.MoveInput = new Vector2(0f, Mathf.Clamp(delta.magnitude * 1.65f, .18f, 1f));
                        player.Simulate(1f / 60f);
                        var here = player.FeetPosition;
                        film?.Sample(name, camera.transform.position, player.transform.forward);
                        if (cisternMotion && !cisternEye.HasValue && name == "Cistern exit" &&
                            basis.inverse.MultiplyPoint3x4(here).x >= 45.25f)
                            cisternEye = camera.transform.position;
                        if (captureApproach && name == "Aqueduct east" &&
                            Vector3.Distance(here, target) < 6.2f)
                        {
                            Capture(camera, captureDir, "08-aqueduct-turn-approach", Aim(76.9f,8.21f,9.0f));
                            captureApproach = false;
                        }
                        if (here.y < -7.3f || Vector3.ProjectOnPlane(here - before, Vector3.up).magnitude > .28f)
                            throw new InvalidOperationException($"Fell or snapped while approaching {name}: {here:F3}");
                        walked += Vector3.Distance(here, before);
                        minY = Mathf.Min(minY, here.y);
                        maxY = Mathf.Max(maxY, here.y);
                        before = here;
                        delta = Vector3.ProjectOnPlane(target - here, Vector3.up);
                    }
                    if (delta.magnitude > .23f || Mathf.Abs(player.FeetPosition.y - target.y) > .40f)
                        throw new InvalidOperationException($"Blocked at {checkpoint} / {name}: feet {player.FeetPosition:F3}, target {target:F3}.");
                    Debug.Log($"[Paradox Walk] {name} reached at {player.FeetPosition:F3}.");
                    if (arrivalDir != null && name == "Street steps")
                        Capture(camera, arrivalDir, "03-street-reverse", camera.transform.position - streetForward);
                    if (captureDir == null)
                        continue;
                    if (args.Contains("-paradoxLandmarks"))
                    {
                        switch (name)
                        {
                            case "Aqueduct east":
                                Capture(camera, captureDir, "bridge-level", camera.transform.position +
                                    Vector3.ProjectOnPlane(route.main[23] - target, Vector3.up));
                                break;
                            case "North east":
                                Capture(camera, captureDir, "tower-level", camera.transform.position +
                                    Vector3.ProjectOnPlane(route.main[30] - target, Vector3.up));
                                break;
                            case "Inspection 8":
                            case "Overlook 3":
                                Capture(camera, captureDir, name == "Inspection 8" ? "mouth-below" : "mouth-above",
                                    Aim(23.55f, 1.38f, -3.45f));
                                break;
                        }
                    }
                    switch (name)
                    {
                        case "Threshold":
                            waterEye = camera.transform.position;
                            Capture(camera, captureDir, "02-watercourt-threshold", route.main[3] + Vector3.up * 1.45f);
                            break;
                        case "Cistern entrance":
                        case "Cistern entrance from inspection":
                            Capture(camera, captureDir, "03-cistern", route.main[8] + Vector3.up * 1.45f);
                            break;
                        case "Inspection 7" when rillMotion:
                            rillEye = camera.transform.position;
                            break;
                        case "Inspection 8":
                            Capture(camera, captureDir, "06-drainage-inspection", Aim(23.55f, 3.05f, -1.20f));
                            break;
                        case "Overlook 3":
                            Capture(camera, captureDir, "07-bridge-overlook", Aim(25.48f, 8.35f, 2.08f));
                            break;
                        case "Aqueduct east":
                            Capture(camera, captureDir, "04-inverted-nave", Aim(73.26f, 18.80f, 11.99f));
                            break;
                        case "Exit approach":
                            Capture(camera, captureDir, "05-tower-exit", route.main[43] + Vector3.up * 1.45f);
                            break;
                    }
                }
                if (maxY - minY < 20.9f || !finish.CheckExit())
                    throw new InvalidOperationException($"Incomplete traversal, span {maxY - minY:F3}, goal {finish.Completed}.");
                Debug.Log($"PARADOX_WALK_PASS distance={walked:F2} min_y={minY:F3} max_y={maxY:F3} checkpoints={checkpoint + 1} detours={detours}");
                if (arrivalDir != null)
                {
                    // Approach from the inhabited street and let the real motor meet the closed doors.
                    var entryRotation = Quaternion.LookRotation(-streetForward);
                    player.Teleport(route.main[0] + Vector3.up * .02f, entryRotation);
                    player.MoveInput = Vector2.up;
                    for (int step = 0; step < 140; ++step) player.Simulate(1f/60f);
                    player.MoveInput = Vector2.zero;
                    var stop = basis.inverse.MultiplyPoint3x4(player.FeetPosition);
                    if (!player.IsGrounded || stop.y < -31.0f || stop.y > -30.25f || Mathf.Abs(stop.z-.025f) > .08f)
                        throw new InvalidDataException($"Opera door failed to stop the player on the sill: {stop:F3}.");
                    CheckSolid("Opera street foundation", Aim(-3.30f,-30.28f,.35f), Aim(-3.30f,-30.28f,-.04f));
                    CheckSolid("Opera foyer masonry", Aim(.70f,-28.8f,1.35f), Aim(.70f,-30.2f,1.35f));
                    CheckSolid("Opera StreetVestibuleClosedDoors_GalleryWalnut",
                        Aim(-3.30f,-30.1f,1.35f), Aim(-3.30f,-31.2f,1.35f));
                    Debug.Log($"PARADOX_ARRIVAL_DOOR grounded=true sill=pass masonry=pass door=pass stop={stop:F3}");
                }
                if (film != null)
                    film.Render();
                else if (rillMotion)
                    CaptureWaterMotion(camera, Path.Combine(captureDir, "OverflowMotion"), rillEye, Aim(24.23f,1.38f,-4.44f));
                else if (cisternMotion)
                    CaptureWaterMotion(camera, Path.Combine(captureDir,"CisternMotion"),
                        cisternEye ?? throw new InvalidOperationException("Cistern eye position was not reached."),
                        Aim(45f,-1.55f,-4.95f));
                else if (captureDir != null && args.Contains("-paradoxWaterMotion"))
                    CaptureWaterMotion(camera, Path.Combine(captureDir, "Motion"), waterEye, route.main[3] + Vector3.up * 1.45f);
                else
                    EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }
        static IEnumerable<(string name, Vector3 point)> WithDetours(Route route)
        {
            for (int i = 0; i < route.main.Length; ++i)
            {
                var name = route.names[i];
                if (name == "Lower gallery")
                {
                    for (int j = 0; j < route.inspection.Length; ++j)
                        yield return ($"Inspection {j + 1}", route.inspection[j]);
                    yield return ("Cistern entrance from inspection", route.main[7]);
                    ++i;
                    continue;
                }
                if (name == "Aqueduct turn")
                {
                    for (int j = 0; j < route.overlook.Length; ++j)
                        yield return ($"Overlook {j + 1}", route.overlook[j]);
                    yield return ("Overlook return west", route.overlook[1]);
                    yield return ("Overlook return to gallery", route.overlook[0]);
                }
                yield return (name, route.main[i]);
            }
        }

        // Keep the geometry, camera and warmed spray identical across two live shader times.
        static void CaptureWaterMotion(Camera camera, string directory, Vector3 eye, Vector3 aim)
        {
            camera.transform.position = eye;
            Capture(camera, directory, "water-a", aim);
            float firstTime = Time.time;
            double deadline = EditorApplication.timeSinceStartup + 30;
            EditorApplication.update += FinishPair;
            void FinishPair()
            {
                if (Time.time - firstTime < .65f && EditorApplication.timeSinceStartup < deadline)
                    return;
                EditorApplication.update -= FinishPair;
                try
                {
                    if (Time.time - firstTime < .65f)
                        throw new TimeoutException("The water capture did not advance in Play Mode.");
                    camera.transform.position = eye;
                    Capture(camera, directory, "water-b", aim);
                    Debug.Log($"PARADOX_WATER_PAIR seconds={Time.time-firstTime:F3}");
                    EditorApplication.Exit(0);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    EditorApplication.Exit(1);
                }
            }
        }

        static void Capture(Camera camera, string directory, string name, Vector3 aim)
        {
            if (Environment.GetCommandLineArgs().Contains("-paradoxInteriorCameras") &&
                name is not ("03-cistern" or "05-tower-exit"))
                return;
            Debug.Log($"[Paradox Walk] {name} eye {camera.transform.position:F4}, aim {aim:F4}.");
            Directory.CreateDirectory(directory);
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var rotation = camera.transform.rotation;
            var aspect = camera.aspect;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.rotation = Quaternion.LookRotation(aim - camera.transform.position);
                camera.aspect = (float)target.width / target.height;
                if (Object.FindFirstObjectByType<ParadoxLookdevPipeline>())
                    ParadoxWalkLookdev.WarmCapture(camera, target.width, target.height);
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.transform.rotation = rotation;
                camera.aspect = aspect;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
            }
        }
    }
}
