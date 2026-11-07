using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S14 chapter-3 style "Paper_v1" (folded paper; brief Documentation/ArtBible/Chapter3_Paper_Direction.md, ArtBible
    /// §16). High-key white / off-white folded planes with soft cool-blue shadows, no outline, one vivid orange accent.
    /// - Touchable slabs (walls, floors, ceilings) stay exactly on their collision planes: the folded-paper feel comes
    ///   from facets whose shading normals tilt up to ~15° (SHD_PaperFacet lights each facet by its own normal).
    /// - Deep folds (Blender kit SM_Paper_Fold_*, SM_Paper_WallFold) only above 3 m, only in rooms that never rotate.
    /// - Reconfigurable door = orange folded bars + corner flaps (SM_Paper_FoldBar / FoldFlap); Fixed = heavy charcoal
    ///   board (SM_Paper_SolidBar); membranes: connected = glowing vellum, sealed = flat grey slab, offline = dim grey
    ///   vellum with charcoal dot-dash ink (SHD_PaperVellum).
    /// - Exterior: floating white open cubes in a pale-blue sky with layers of tiny cubes, hazed with distance.
    /// Other parts (trays, plates, crates, power lamps / signs / cables, gatehouse, path) reuse the Art_v2 geometry with
    /// paper materials. Materials are MAT_Paper_* (generated, not committed); no collider is ever added.
    /// </summary>
    public sealed class PaperLevelStyle : ILevelStyle, IPowerIndicatorStyle
    {
        public const string StyleName = "Paper_v1";
        public const string FacetShader = "NullSpace/SHD_PaperFacet";
        public const string VellumShader = "NullSpace/SHD_PaperVellum";
        public const string MaterialPrefix = "MAT_Paper_";
        public const string VolumeProfilePath = "Assets/Settings/ArtVolume_Profile_Paper_v1.asset";
        public const string FoldsName = "PaperFolds";
        public const string VistaRootName = "PaperVista";
        /// <summary>Lowest height of deep (more than 3 cm) relief: nothing a player can touch.</summary>
        public const float DeepReliefFloor = 3.0f;

        // Palette (ArtBible §16): paper whites, cool shadow, charcoal, the one orange accent.
        public static readonly Color PaperWhite = Hex("F2F1EE"), PaperFloor = Hex("E3E5E8"), PaperCeiling = Hex("F7F7F5"),
            CoolShadow = Hex("9FB2CC"), Charcoal = Hex("383A3F"), Orange = Hex("F07A1E"), VellumGlow = Hex("DCEBFF"),
            SealedGrey = Hex("8E9298"), SkyZenith = Hex("86AADB"), SkyHorizon = Hex("D6E4F4"), Crate = Hex("8C9DB6"),
            Band = Hex("9AA9BE"), OrangeLight = Hex("F7A564"), ExitBlue = Hex("86ABDD"), VellumBlue = Hex("7FAEEB");

        readonly ArtKit m_Kit = new ArtKit();
        readonly ArtMaterials m_Mats;
        readonly PaperPartRenderer m_Renderer;
        readonly ArtPowerLook m_PowerLook;
        readonly Material m_VellumOpen, m_VellumOffline, m_Sealed, m_Fold, m_Sky, m_VistaCube, m_VistaInner, m_VistaFar, m_OrangeLight;

        public PaperLevelStyle()
        {
            m_Mats = new ArtMaterials
            {
                Wall = Facet("Wall", PaperWhite),
                Floor = Facet("Floor", PaperFloor, shade: 0.5f),
                Ceiling = Facet("Ceiling", PaperCeiling),
                Exterior = Facet("Exterior", PaperWhite),
                FrameRed = Facet("Orange", Orange, shade: 0.35f, lit: 0.2f, shadeColor: Hex("B4521A")),
                FrameNavy = Facet("Charcoal", Charcoal, shade: 0.4f, lit: 0.12f, shadeColor: Hex("1E2025")),
                Band = Facet("Band", Band, shade: 0.45f),
                BandLine = Facet("BandLine", Charcoal, shade: 0.3f, lit: 0.1f),
                AxisDisc = Facet("Rosette", Orange, shade: 0.35f, lit: 0.2f, shadeColor: Hex("B4521A")),
                LampHousing = Facet("LampHousing", Charcoal, shade: 0.3f, lit: 0.1f),
                LampGlow = Facet("LampGlow", VellumGlow, emission: 1f),
                ExitGlow = Facet("ExitGlow", ExitBlue, emission: 1f),
                SignPlate = Facet("SignPlate", Charcoal, emission: 1f),
                SignLetters = Facet("SignLetters", PaperWhite, emission: 1f),
                Crate = Facet("Crate", Crate, shade: 0.5f),
                PlatePad = Facet("Plate", Orange, shade: 0.25f, lit: 0.2f, emission: 0.35f),
                PowerLampOn = Facet("PowerLampOn", VellumGlow, emission: 1f, boost: 1.05f),
                PowerLampOff = Facet("PowerLampOff", Hex("55585E"), emission: 1f),
                PowerCable = Facet("Cable", Orange, shade: 0.3f, lit: 0.2f),
                PathGlow = Facet("PathGlow", VellumGlow, emission: 1f),
                FacadeWindow = Facet("FacadeWindow", Hex("C9D4E2")),
                Glass = GetOrCreateMaterial(MaterialPrefix + "Glass", GreyboxLevelStyle.GlassShader),
            };
            m_Mats.VistaNear = m_Mats.Exterior;
            m_Mats.VistaMid = m_Mats.Exterior;
            m_Mats.VistaMidBand = m_Mats.Exterior;
            m_Mats.VistaFar = m_Mats.Exterior;
            m_Mats.VistaGround = m_Mats.Exterior;
            m_Mats.Glass.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.04f));
            m_Mats.Glass.SetColor("_RimColor", new Color(0.86f, 0.92f, 1f, 0.25f));
            m_Mats.Glass.SetColor("_StreakColor", new Color(1f, 1f, 1f, 0.2f));
            EditorUtility.SetDirty(m_Mats.Glass);

            m_Sealed = Facet("MembraneSealed", SealedGrey, emission: 0.85f);
            m_VellumOpen = Vellum("MembraneOpen", VellumBlue, alpha: 0.78f, glow: 0.12f, dash: 0f);
            m_VellumOffline = Vellum("MembraneOffline", Hex("7D8189"), alpha: 0.82f, glow: 0.05f, dash: 1f);
            m_Mats.Membrane = m_Sealed;
            m_Mats.MembraneOpen = m_VellumOpen;
            m_Mats.MembraneOffline = m_VellumOffline;
            m_Fold = Facet("Fold", PaperCeiling, shade: 0.6f);
            m_VistaCube = Facet("VistaCube", PaperWhite, shade: 0.65f, haze: 0.35f);
            m_VistaInner = Facet("VistaInner", Hex("AEBED3"), shade: 0.6f, haze: 0.3f);
            m_OrangeLight = Facet("OrangeLight", OrangeLight, shade: 0.3f, lit: 0.25f, shadeColor: Hex("C66A2A"));
            m_VistaFar = Facet("VistaFar", Hex("E6ECF4"), shade: 0.35f, haze: 1f);

            m_Sky = GetOrCreateMaterial(MaterialPrefix + "Sky", ArtLevelStyle.SkyShader);
            m_Renderer = new PaperPartRenderer(m_Kit, m_Mats, new ArtPartRenderer(m_Kit, m_Mats), m_OrangeLight);
            m_PowerLook = new ArtPowerLook(m_Kit, m_Mats);
        }

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Renderer;
        public IPowerIndicatorLook PowerIndicatorLook => m_PowerLook;
        public ArtMaterials Materials => m_Mats;

        static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.magenta;

        // ------------------------------------------------------------------------------------------ materials

        static Material GetOrCreateMaterial(string name, string shaderName)
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{name}.mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{shaderName}' not found.");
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

        static Material Facet(string role, Color baseColor, float shade = 0.55f, float lit = 0.6f, float emission = 0f,
            Color? shadeColor = null, float haze = 0f, float boost = 1f)
        {
            Material m = GetOrCreateMaterial(MaterialPrefix + role, FacetShader);
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_ShadeColor", shadeColor ?? CoolShadow);
            m.SetFloat("_ShadeAmount", shade);
            m.SetColor("_LitColor", Color.white);
            m.SetFloat("_LitAmount", lit);
            m.SetFloat("_BandMid", 0.32f);
            m.SetFloat("_BandHigh", 0.92f);
            m.SetFloat("_BandSoftness", 0.09f);
            m.SetFloat("_AmbientUp", 0.42f);
            m.SetFloat("_AmbientSide", 0.3f);
            m.SetFloat("_AmbientDown", 0.16f);
            m.SetFloat("_LampCap", 0.8f);
            m.SetFloat("_Grain", emission > 0f ? 0f : 0.016f);
            m.SetColor("_HazeColor", SkyHorizon);
            m.SetFloat("_HazeStart", 60f);
            m.SetFloat("_HazeEnd", 520f);
            m.SetFloat("_HazeAmount", haze);
            m.SetFloat("_Emission", emission);
            m.SetFloat("_EmissionBoost", boost);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Vellum(string role, Color sheet, float alpha, float glow, float dash)
        {
            Material m = GetOrCreateMaterial(MaterialPrefix + role, VellumShader);
            m.SetColor("_BaseColor", sheet);
            m.SetFloat("_Alpha", alpha);
            m.SetColor("_GlowColor", VellumGlow);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_EdgeWidth", 0.14f);
            m.SetFloat("_Rim", dash > 0f ? 0.1f : 0.5f);
            m.SetColor("_DashColor", Charcoal);
            m.SetFloat("_Dash", dash);
            m.SetFloat("_DashSpacing", 0.3f);
            m.SetFloat("_DashWidth", 0.03f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------------------------------ decoration

        public void Decorate(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                Transform root = ctx.Rooms[room.roomId];
                if (!room.IsRotatable && !room.IsExterior && room.ceiling) AddFolds(root, room);
                if (room.ceiling) AddRoomLight(root, room);
                ArtObjects.DecorateTrays(root, room, m_Kit, m_Mats);
                PaintTrays(root, room);
                ArtObjects.FixRotatedDoorFrames(root, room, m_Kit);
                if (room.IsExterior) ArtObjects.BuildFacade(root, room, m_Mats);
                if (!room.IsExterior) AddDoorLabels(root, room);
            }
            foreach (var (goal, room, zone) in ctx.Goals)
                if (!goal.ending) DecorateGoal(goal, zone.transform);

            foreach (var (layout, go) in ctx.Objects)
            {
                go.GetComponent<MeshFilter>().sharedMesh = ArtObjects.Crate($"PaperCrate_{layout.id}");
                go.GetComponent<Renderer>().sharedMaterials = new[] { m_Mats.FrameNavy, m_Mats.Crate };
            }
            foreach (var (_, go) in ctx.Interactables)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Mats.Wall;
            }

            // Light: a soft, high, cool-white sun; cool flat ambient (the shader does the band work).
            var sunGo = new GameObject(ArtLevelStyle.SunName);
            Vector3 toSun = new Vector3(-0.45f, 0.82f, -0.36f).normalized;
            sunGo.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("FFFCF6");
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            var sunData = sun.GetUniversalAdditionalLightData();
            sunData.usePipelineSettings = false;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.1f;

            m_Sky.SetVector("_SunDirection", toSun);
            m_Sky.SetColor("_ZenithColor", SkyZenith);
            m_Sky.SetColor("_HorizonColor", SkyHorizon);
            m_Sky.SetColor("_GroundColor", Hex("B9CCE4"));
            m_Sky.SetColor("_SunColor", Color.white);
            m_Sky.SetColor("_CloudColorA", Color.white);
            m_Sky.SetColor("_CloudColorB", Hex("DCE6F2"));
            EditorUtility.SetDirty(m_Sky);
            RenderSettings.skybox = m_Sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Hex("B9C6D8");
            RenderSettings.fog = false;

            ctx.PlayerCamera.clearFlags = CameraClearFlags.Skybox;
            ctx.PlayerCamera.backgroundColor = SkyHorizon;
            ctx.PlayerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (ctx.RotationPreview != null)
                ctx.RotationPreview.LineMaterial = GetOrCreateMaterial("MAT_Preview_Line", GreyboxLevelStyle.PreviewLineShader);
            ctx.Graph.MembraneSealed = m_Mats.Membrane;
            ctx.Graph.MembraneOpen = m_Mats.MembraneOpen;
            ctx.Graph.MembraneOffline = m_Mats.MembraneOffline;
            ctx.Graph.MembraneRecursive = GreyboxLevelStyle.ConfigureRecursiveShaft(
                GetOrCreateMaterial(MaterialPrefix + "Membrane_Recursive", GreyboxLevelStyle.RecursiveShaftShader), true);

            PaperVista.Build(ctx.Level, m_VistaCube, m_VistaInner, m_VistaFar, m_Mats.FrameNavy, m_Sealed);

            var volumeGo = new GameObject(ArtLevelStyle.VolumeName);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = CreateVolumeProfile();
        }

        /// <summary>Tray bars are charcoal (value contrast against the white wall; the orange plate sits inside).</summary>
        void PaintTrays(Transform roomRoot, RoomLayout room)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            foreach (FixtureLayout f in room.fixtures.Where(x => x.IsTray))
            foreach (string end in new[] { "_Top", "_Bottom", "_Left", "_Right" })
            {
                Transform bar = geometry != null ? geometry.Find($"Fixture_{f.id}{end}") : null;
                var r = bar != null ? bar.GetComponent<MeshRenderer>() : null;
                if (r != null) r.sharedMaterials = r.sharedMaterials.Select(_ => m_Mats.FrameNavy).ToArray();
            }
        }

        /// <summary>A soft ceiling lamp in each closed room (fills the shadow band evenly; shell-fixed in rotating rooms).</summary>
        static void AddRoomLight(Transform roomRoot, RoomLayout room)
        {
            var go = new GameObject("RoomLight");
            go.transform.SetParent(roomRoot, false);
            go.transform.localPosition = Vector3.up * (room.size.y - 0.2f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Hex("F4F8FF");
            light.spotAngle = 120f;
            light.innerSpotAngle = 70f;
            light.range = room.size.y * 2.5f;
            light.intensity = room.IsRotatable ? 9f : 6f;
            light.shadows = LightShadows.None;
            // Floor bounce: a low point light so the ceiling folds read facet by facet (they get no sun).
            var bounce = new GameObject("RoomBounce");
            bounce.transform.SetParent(roomRoot, false);
            bounce.transform.localPosition = new Vector3(room.size.x * 0.15f, 0.6f, -room.size.z * 0.2f);
            var bl = bounce.AddComponent<Light>();
            bl.type = LightType.Point;
            bl.color = Hex("FFF8EE");
            bl.range = Mathf.Max(room.size.x, room.size.z) * 1.4f;
            bl.intensity = 2.2f;
            bl.shadows = LightShadows.None;
        }

        /// <summary>
        /// Deep folds only where nobody can touch them: folded tiles hanging from the ceiling (lowest point ≥ 3 m) and a
        /// folded band at the top of each wall (from 3.2 m up). One renderer per room ("PaperFolds"), no collider.
        /// </summary>
        void AddFolds(Transform roomRoot, RoomLayout room)
        {
            float H = room.size.y;
            var b = new PartMeshBuilder();
            string[] variants = { "SM_Paper_Fold_A", "SM_Paper_Fold_B", "SM_Paper_Fold_C" };
            float maxRelief = variants.Max(v => m_Kit.Get(v).Bounds.max.z);
            if (H - maxRelief >= DeepReliefFloor)
            {
                var hatches = room.doors.Where(d => d.Side == WallSide.Ceiling).ToList();
                int nx = Mathf.FloorToInt(room.size.x / 2f), nz = Mathf.FloorToInt(room.size.z / 2f);
                float x0 = -nx, z0 = -nz;
                for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float cx = x0 + 1f + i * 2f, cz = z0 + 1f + k * 2f;
                    if (hatches.Any(d => Mathf.Abs(cx - d.offset) < 2.2f && Mathf.Abs(cz - d.offsetZ) < 2.2f)) continue;
                    ArtKit.Module tile = m_Kit.Get(variants[Hash(room.roomId, i, k) % 3]);
                    // Module x -> +x, y -> +z, front (+z) -> down into the room.
                    bool flip = Hash(room.roomId, k, i) % 2 == 0;
                    b.Add(tile, new Vector3(cx, H, cz), AxisMap.Raw(flip ? Vector3.left : Vector3.right),
                        AxisMap.Raw(Vector3.forward), AxisMap.Raw(Vector3.down));
                }
            }
            ArtKit.Module band = m_Kit.Get("SM_Paper_WallFold");
            float bandBottom = Mathf.Max(DeepReliefFloor + 0.2f, H - band.Bounds.size.y);
            if (H - bandBottom >= band.Bounds.size.y - 0.01f)
            {
                foreach (var (side, along, inward, half) in new[]
                         {
                             (WallSide.North, Vector3.right, Vector3.back, room.size.z * 0.5f),
                             (WallSide.South, Vector3.left, Vector3.forward, room.size.z * 0.5f),
                             (WallSide.East, Vector3.back, Vector3.left, room.size.x * 0.5f),
                             (WallSide.West, Vector3.forward, Vector3.right, room.size.x * 0.5f),
                         })
                {
                    float span = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
                    int n = Mathf.FloorToInt(span / 2f);
                    for (int i = 0; i < n; i++)
                    {
                        float u = -span * 0.5f + 1f + i * 2f + (span - n * 2f) * 0.5f;
                        Vector3 origin = -inward * half + along * u + Vector3.up * bandBottom;
                        b.Add(band, origin, AxisMap.Raw(along), AxisMap.Raw(Vector3.up), AxisMap.Raw(inward));
                    }
                }
            }
            if (b.Triangles == 0) return;
            var go = new GameObject(FoldsName);
            go.transform.SetParent(roomRoot.Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"{FoldsName}_{room.roomId}");
            go.AddComponent<MeshRenderer>().sharedMaterial = m_Fold;
        }

        static int Hash(string s, int a, int b)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in s) h = h * 31 + ch;
                h = h * 31 + a * 7919;
                h = h * 31 + b * 104729;
                return Math.Abs(h ^ (h >> 13));
            }
        }

        /// <summary>Door label: a charcoal plate with white letters over each wall door, inside (value contrast on white).</summary>
        void AddDoorLabels(Transform roomRoot, RoomLayout room)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Transform sockets = roomRoot.Find(GreyboxRoomBuilder.DoorSocketsName);
            foreach (DoorLayout door in room.doors)
            {
                if (door.IsHatch) continue;
                Transform socket = sockets.Find(door.socketId);
                string[] parts = door.socketId.Split('_');
                string text = parts.Length >= 3 ? $"{parts[1]}-{parts[2]}" : door.socketId;
                var go = new GameObject($"RoomPlate_{door.socketId}");
                go.transform.SetParent(geometry, false);
                Vector3 inward = -(socket.localRotation * Vector3.forward);
                Vector3 pos = socket.localPosition + Vector3.up * (door.height + 0.75f) + inward * (room.wallThickness * 0.5f + 0.012f);
                if (room.size.y - (door.height + 0.75f) < 0.4f) pos.y = door.height * 0.5f;
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
                var b = new PartMeshBuilder();
                const float letter = 0.22f, margin = 0.14f;
                float w = GlyphText.Width(text, letter) + 2f * margin, h = letter + 2f * margin;
                ArtKit.Module plate = m_Kit.Get("SM_SignPlate");
                b.Add(plate, Vector3.zero, AxisMap.Fitted(Vector3.right, w, 0.01f), AxisMap.Fitted(Vector3.up, h, 0.01f), AxisMap.Raw(Vector3.back));
                GlyphText.Add(b, m_Kit, text, Vector3.back * (plate.Bounds.max.z + 0.002f), Vector3.right, Vector3.up, Vector3.back, letter, 1);
                go.AddComponent<MeshFilter>().sharedMesh = b.Bake(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { m_Mats.SignPlate, m_Mats.SignLetters };
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>EXIT: a charcoal plinth (value contrast on the white floor) with a glowing vellum top and charcoal letters.</summary>
        void DecorateGoal(GoalLayout goal, Transform zone)
        {
            var pad = new GameObject("ExitPad");
            pad.transform.SetParent(zone, false);
            var b = new PartMeshBuilder();
            b.Add(m_Kit.Get("SM_ExitPlinth"), Vector3.zero, AxisMap.Fitted(Vector3.right, goal.size.x, 0.2f),
                AxisMap.Raw(Vector3.up), AxisMap.Fitted(Vector3.forward, goal.size.z, 0.2f));
            pad.AddComponent<MeshFilter>().sharedMesh = b.Bake("PaperExitPad");
            var r = pad.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { m_Mats.FrameNavy, m_Mats.ExitGlow };
            r.shadowCastingMode = ShadowCastingMode.Off;

            var label = new GameObject("ExitLabel");
            label.transform.SetParent(zone, false);
            var lb = new PartMeshBuilder();
            float top = m_Kit.Get("SM_ExitPlinth").Bounds.max.y + 0.002f;
            GlyphText.Add(lb, m_Kit, "EXIT", Vector3.up * top, Vector3.forward, Vector3.left, Vector3.up, Mathf.Min(0.42f, goal.size.x * 0.22f));
            label.AddComponent<MeshFilter>().sharedMesh = lb.Bake("PaperExitLabel");
            var lr = label.AddComponent<MeshRenderer>();
            lr.sharedMaterial = m_Mats.SignPlate;
            lr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.None);
            var vignette = Override<Vignette>(profile);
            vignette.intensity.Override(0.12f);
            vignette.color.Override(Hex("6F86A6"));
            vignette.smoothness.Override(0.5f);
            Override<Bloom>(profile).intensity.Override(0f);
            // No outline in this style: facets and value structure do the drawing.
            var outline = Override<NullSpaceOutline>(profile);
            outline.enabled.Override(false);
            outline.width.Override(0f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }

    /// <summary>
    /// Paper_v1 part renderer. Same contract as every <see cref="IRoomPartRenderer"/>: one GameObject named after the part,
    /// posed at the box, renderer on itself, no collider. Parts without a paper look are delegated to the Art_v2 renderer
    /// with paper materials (trays, plates, blocks, gatehouse, path, lamp).
    /// </summary>
    public sealed class PaperPartRenderer : IRoomPartRenderer
    {
        /// <summary>Visual width of the door frame band on the wall (wider than the 15 cm collision bar, lies flat on the wall).</summary>
        public const float FoldFrameWidth = 0.34f, SolidFrameWidth = 0.44f;
        /// <summary>Visible faces stand this far beyond the collision faces (S14 rule: ≤ 3 cm incl. fold ridges).</summary>
        public const float FrameProud = 0.0f;
        const float MaxTiltDegrees = 15f, FloorTiltDegrees = 9f;

        readonly ArtKit m_Kit;
        readonly ArtMaterials m_Mats;
        readonly ArtPartRenderer m_Fallback;
        readonly Material m_OrangeLight;

        public PaperPartRenderer(ArtKit kit, ArtMaterials mats, ArtPartRenderer fallback, Material orangeLight)
        {
            m_Kit = kit;
            m_Mats = mats;
            m_Fallback = fallback;
            m_OrangeLight = orangeLight;
        }

        public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
        {
            switch (box.Part)
            {
                case GreyboxPart.Wall:
                case GreyboxPart.Floor:
                case GreyboxPart.Ceiling:
                    return Slab(box, parent);
                case GreyboxPart.DoorFrame:
                case GreyboxPart.DoorFrameFixed:
                    if (IsHatchBar(box.Name)) break;
                    return DoorBar(box, parent, box.Part == GreyboxPart.DoorFrame);
                case GreyboxPart.WindowFrame:
                    return Simple(box, parent, m_Mats.Exterior, shadows: true);
                case GreyboxPart.Membrane:
                    return Membrane(box, parent, openMembrane);
                case GreyboxPart.SafetyBand:
                    return Simple(box, parent, m_Mats.Band, shadows: false);
                case GreyboxPart.BandLine:
                    return Simple(box, parent, m_Mats.BandLine, shadows: false);
                case GreyboxPart.AxisDisc:
                    return Rosette(box, parent);
            }
            if (box.Part == GreyboxPart.DoorFrame || box.Part == GreyboxPart.DoorFrameFixed)
                return Simple(box, parent, box.Part == GreyboxPart.DoorFrame ? m_Mats.FrameRed : m_Mats.FrameNavy, shadows: true);
            return m_Fallback.RenderPart(box, parent, openMembrane);
        }

        static bool IsHatchBar(string name) =>
            name.EndsWith("_South") || name.EndsWith("_North") || name.EndsWith("_West") || name.EndsWith("_East");

        static GameObject Make(BoxSpec box, Transform parent)
        {
            var go = new GameObject(box.Name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = box.Center;
            go.transform.localRotation = box.Rotation;
            return go;
        }

        static GameObject Finish(GameObject go, Mesh mesh, Material[] mats, bool shadows)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        GameObject Simple(BoxSpec box, Transform parent, Material mat, bool shadows)
        {
            var b = new PartMeshBuilder();
            b.Box(Vector3.zero, box.Size);
            return Finish(Make(box, parent), b.Bake(box.Name), new[] { mat }, shadows);
        }

        static int ThinAxis(Vector3 s) => s.y <= s.x && s.y <= s.z ? 1 : s.x <= s.z ? 0 : 2;

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>
        /// A wall / floor / ceiling slab, exactly its box. Both large faces are split into jittered triangles whose
        /// shading normals tilt by up to 15° (9° on floors): flat geometry, folded-paper light.
        /// </summary>
        GameObject Slab(BoxSpec box, Transform parent)
        {
            Vector3 s = box.Size, h = s * 0.5f;
            int k = ThinAxis(s), u = (k + 1) % 3, v = (k + 2) % 3;
            var b = new PartMeshBuilder();
            // Thin edge faces: plain.
            foreach (int axis in new[] { u, v })
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 n = Axis(axis) * sign;
                Vector3 c = n * h[axis];
                int o1 = axis == u ? v : u;
                Vector3 a1 = Axis(o1) * h[o1], a2 = Axis(k) * h[k];
                b.Quad(c - a1 - a2, c + a1 - a2, c + a1 + a2, c - a1 + a2, n);
            }
            float tilt = box.Part == GreyboxPart.Floor ? FloorTiltDegrees : MaxTiltDegrees;
            float cell = box.Part == GreyboxPart.Floor ? 1.4f : 1.15f;
            int seed = StableHash(box.Name);
            foreach (float sign in new[] { -1f, 1f })
                FacetFace(b, Axis(k) * sign, sign * h[k], k, u, v, h[u], h[v], cell, tilt, seed + (sign > 0 ? 1 : 2), box.Center);
            Material mat = box.Part == GreyboxPart.Floor ? m_Mats.Floor : box.Part == GreyboxPart.Ceiling ? m_Mats.Ceiling : m_Mats.Wall;
            return Finish(Make(box, parent), b.Bake(box.Name), new[] { mat }, shadows: true);
        }

        /// <summary>One large face: a jittered grid (in world-aligned cells, so neighbouring slabs line up) of triangles.</summary>
        static void FacetFace(PartMeshBuilder b, Vector3 normal, float plane, int k, int u, int v, float hu, float hv,
            float cell, float tilt, int seed, Vector3 worldOffset)
        {
            // Grid lines snapped to the room grid (box centre offset), clipped to the face.
            List<float> Lines(float half, float offset)
            {
                var list = new List<float> { -half, half };
                float start = Mathf.Ceil((offset - half) / cell) * cell;
                for (float g = start; g < offset + half - 0.05f; g += cell)
                {
                    float l = g - offset;
                    if (l > -half + 0.05f && l < half - 0.05f) list.Add(l);
                }
                list.Sort();
                return list;
            }
            List<float> us = Lines(hu, worldOffset[u]), vs = Lines(hv, worldOffset[v]);
            Vector3 P(float a, float c)
            {
                Vector3 p = Vector3.zero;
                p[k] = plane;
                p[u] = a;
                p[v] = c;
                return p;
            }
            // Jittered interior grid points (edges stay on the face border).
            var pts = new Vector3[us.Count, vs.Count];
            for (int i = 0; i < us.Count; i++)
            for (int j = 0; j < vs.Count; j++)
            {
                float a = us[i], c = vs[j];
                bool interiorU = i > 0 && i < us.Count - 1, interiorV = j > 0 && j < vs.Count - 1;
                float ja = interiorU ? (Rand(seed, i, j, 1) - 0.5f) * cell * 0.5f : 0f;
                float jc = interiorV ? (Rand(seed, i, j, 2) - 0.5f) * cell * 0.5f : 0f;
                pts[i, j] = P(Mathf.Clamp(a + ja, -hu, hu), Mathf.Clamp(c + jc, -hv, hv));
            }
            for (int i = 0; i + 1 < us.Count; i++)
            for (int j = 0; j + 1 < vs.Count; j++)
            {
                Vector3 p00 = pts[i, j], p10 = pts[i + 1, j], p01 = pts[i, j + 1], p11 = pts[i + 1, j + 1];
                bool diag = Rand(seed, i, j, 3) > 0.5f;
                (Vector3, Vector3, Vector3) t1 = diag ? (p00, p10, p11) : (p00, p10, p01);
                (Vector3, Vector3, Vector3) t2 = diag ? (p00, p11, p01) : (p10, p11, p01);
                int t = 0;
                foreach (var (a, c, d) in new[] { t1, t2 })
                {
                    Vector3 axis = (Axis(u) * (Rand(seed, i, j, 10 + t) - 0.5f) + Axis(v) * (Rand(seed, i, j, 20 + t) - 0.5f)).normalized;
                    float angle = Mathf.Lerp(tilt * 0.25f, tilt, Rand(seed, i, j, 30 + t));
                    Vector3 shading = Quaternion.AngleAxis(angle, axis) * normal;
                    b.Tri(a, c, d, normal, shading);
                    t++;
                }
            }
        }

        static float Rand(int seed, int i, int j, int salt)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(i * 19349663) ^ (uint)(j * 83492791) ^ (uint)(salt * 2654435761);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char ch in s) h = h * 31 + ch;
                return h;
            }
        }

        /// <summary>
        /// A door frame bar. Reconfigurable: orange folded strip (fold ridges ≤ 3 cm) + folded corner flaps on the head;
        /// Fixed: heavy charcoal board. The visual band is wider than the 15 cm collision bar, lying on the wall face
        /// away from the opening; through the wall it is exactly the collision depth (ridges add ≤ 3 cm).
        /// </summary>
        GameObject DoorBar(BoxSpec box, Transform parent, bool reconfigurable)
        {
            Vector3 s = box.Size;
            string name = box.Name;
            bool vertical = name.EndsWith("_JambL") || name.EndsWith("_JambR");
            var b = new PartMeshBuilder();
            ArtKit.Module bar = m_Kit.Get(reconfigurable ? "SM_Paper_FoldBar" : "SM_Paper_SolidBar");
            float width = reconfigurable ? FoldFrameWidth : SolidFrameWidth;
            if (vertical)
            {
                int t = s.x < s.z ? 0 : 2, n = 2 - t;
                bool left = name.EndsWith("L");
                Vector3 open = Axis(t) * (left ? 1f : -1f);
                float extraUp = width - s[t];                       // jamb reaches the top of the wider head band
                Vector3 origin = -open * ((width - s[t]) * 0.5f) + Vector3.up * (extraUp * 0.5f);
                b.Add(bar, origin, AxisMap.Fitted(open, width, 0.0f), AxisMap.Fitted(Vector3.up, s.y + extraUp, 0.0f),
                    AxisMap.Fitted(Axis(n), s[n] + FrameProud * 2f, 0.0f));
            }
            else
            {
                int t = s.x > s.z ? 0 : 2, n = 2 - t;
                Vector3 open = Vector3.down;
                Vector3 origin = Vector3.up * ((width - s.y) * 0.5f);
                b.Add(bar, origin, AxisMap.Fitted(open, width, 0.0f), AxisMap.Fitted(Axis(t), s[t], 0.0f),
                    AxisMap.Fitted(Axis(n), s[n] + FrameProud * 2f, 0.0f));
                if (reconfigurable && name.EndsWith("_Head"))
                {
                    ArtKit.Module flap = m_Kit.Get("SM_Paper_FoldFlap");
                    float topY = -s.y * 0.5f + width;               // top of the band (box centre is the bar centre)
                    foreach (float end in new[] { -1f, 1f })
                    foreach (float face in new[] { -1f, 1f })
                    {
                        Vector3 outward = Axis(t) * end;
                        Vector3 o = outward * (s[t] * 0.5f + width) + Vector3.up * (topY - 0.02f) + Axis(n) * face * (s[n] * 0.5f + 0.004f);
                        b.Add(flap, o, AxisMap.Raw(-outward), AxisMap.Raw(Vector3.down), AxisMap.Raw(Axis(n) * face));
                    }
                }
            }
            // Folded strip: kit sub-mesh 0 / 1 = the two facet families (orange / light orange), so the folds read.
            return Finish(Make(box, parent), b.Bake(name),
                reconfigurable ? new[] { m_Mats.FrameRed, m_OrangeLight } : new[] { m_Mats.FrameNavy }, shadows: true);
        }

        /// <summary>A membrane sheet with its in-plane coordinates in uv0 and half size in uv1 (SHD_PaperVellum).</summary>
        GameObject Membrane(BoxSpec box, Transform parent, bool open)
        {
            Vector3 s = box.Size, h = s * 0.5f;
            int k = ThinAxis(s), u = (k + 1) % 3, v = (k + 2) % 3;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            var half = new Vector2(h[u], h[v]);
            void Face(Vector3 n, Vector3 c, Vector3 a1, Vector3 a2)
            {
                int i = verts.Count;
                Vector3[] q = { c - a1 - a2, c + a1 - a2, c + a1 + a2, c - a1 + a2 };
                foreach (Vector3 p in q)
                {
                    verts.Add(p);
                    norms.Add(n);
                    uv0.Add(new Vector2(p[u], p[v]));
                    uv1.Add(half);
                }
                bool flip = Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), n) < 0f;
                tris.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            for (int axis = 0; axis < 3; axis++)
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 n = Axis(axis) * sign;
                int a = (axis + 1) % 3, c = (axis + 2) % 3;
                Face(n, n * h[axis], Axis(a) * h[a], Axis(c) * h[c]);
            }
            var mesh = new Mesh { name = box.Name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            GameObject go = Finish(Make(box, parent), mesh, new[] { open ? m_Mats.MembraneOpen : m_Mats.Membrane }, shadows: false);
            go.GetComponent<MeshRenderer>().renderingLayerMask |= OutlineRendererFeature.ExcludeRenderingLayer;
            return go;
        }

        /// <summary>Axis disc: an orange pleated rosette (≤ 2 cm relief) on the axis wall, facing into the room.</summary>
        GameObject Rosette(BoxSpec box, Transform parent)
        {
            // AxisDisc boxes are cylinder scales: object y = the disc axis, diameter = size.x, half thickness = size.y.
            Vector3 s = box.Size;
            Vector3 axisRoom = box.Rotation * Vector3.up;
            float sign = Vector3.Dot(box.Center, axisRoom) > 0f ? -1f : 1f;   // towards the room centre
            Vector3 inward = Vector3.up * sign;
            var b = new PartMeshBuilder();
            ArtKit.Module ros = m_Kit.Get("SM_Paper_Rosette");
            b.Add(ros, inward * s.y, AxisMap.Fitted(Vector3.right, s.x, 0f), AxisMap.Fitted(Vector3.forward * sign, s.z, 0f),
                AxisMap.Raw(inward));
            return Finish(Make(box, parent), b.Bake(box.Name), new[] { m_Mats.AxisDisc }, shadows: false);
        }
    }

    /// <summary>
    /// Paper_v1 exterior: open white cubes ("rooms") floating in the pale sky, some showing a charcoal Fixed-door shape or
    /// a grey sealed slab, and three layers of tiny cubes further out, all fading into the sky haze. Deterministic per
    /// level id; nothing within <see cref="ArtVista.Clearance"/> of a room; no shadows, no colliders.
    /// </summary>
    public static class PaperVista
    {
        public const string RootName = PaperLevelStyle.VistaRootName;

        public static GameObject Build(LevelLayout level, Material cube, Material inner, Material far, Material door, Material sealedMat)
        {
            Bounds bounds = ArtVista.LevelBounds(level);
            Vector3 c = bounds.center;
            float r = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
            var rng = new System.Random(StableHash(level.levelId + "/paper"));
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var root = new GameObject(RootName);
            var outer = new PartMeshBuilder();
            var placed = new List<Bounds>();

            Bounds keep = bounds;
            keep.Expand(1.2f * ArtVista.Clearance);
            // The first rooms are aimed out of the windows (±25°), so every window frames a few floating rooms.
            var windowDirs = new List<float>();
            foreach (RoomLayout room in level.rooms)
            foreach (WindowLayout w in room.windows)
            {
                Vector3 o = w.Side == WallSide.East ? Vector3.right : w.Side == WallSide.West ? Vector3.left
                    : w.Side == WallSide.North ? Vector3.forward : Vector3.back;
                windowDirs.Add(Mathf.Atan2(o.z, o.x));
            }
            int count = 0;
            for (int attempt = 0; count < 34 && attempt < 2000; attempt++)
            {
                bool aimed = count < windowDirs.Count * 5;
                float az = aimed ? windowDirs[count % windowDirs.Count] + F(-0.45f, 0.45f) : F(0f, Mathf.PI * 2f);
                float dist = aimed ? r + F(18f, 70f) : r + ArtVista.Clearance * 0.6f + F(0f, 110f);
                float size = F(8f, 18f);
                Vector3 p = c + new Vector3(Mathf.Cos(az) * dist, F(-25f, 35f), Mathf.Sin(az) * dist);
                if (aimed) p.y = c.y + F(-4f, 14f);
                var bb = new Bounds(p, Vector3.one * size * 1.8f);
                if (bb.Intersects(keep) || placed.Any(o => o.Intersects(bb))) continue;
                placed.Add(bb);
                Quaternion rot = Quaternion.Euler(F(-28f, 28f), F(0f, 360f), F(-28f, 28f));
                OpenCube(outer, p, size, rot, rng, count % 3 == 0 ? 1 : count % 3 == 1 ? 2 : 0);
                count++;
            }
            Emit(root, "PaperVista_Rooms", outer, new[] { cube, inner, door, sealedMat });

            var tiny = new PartMeshBuilder();
            for (int layer = 0; layer < 3; layer++)
            {
                float d0 = r + 170f + layer * 90f;
                for (int i = 0; i < 260; i++)
                {
                    float az = F(0f, Mathf.PI * 2f), dist = d0 + F(0f, 80f);
                    float size = F(1.5f, 6f) * (1f + layer * 0.6f);
                    Vector3 p = c + new Vector3(Mathf.Cos(az) * dist, F(-90f, 140f), Mathf.Sin(az) * dist);
                    Quaternion rot = Quaternion.Euler(F(0f, 40f), F(0f, 360f), F(0f, 40f));
                    RotatedBox(tiny, p, Vector3.one * size, rot, 0);
                }
            }
            Emit(root, "PaperVista_Far", tiny, new[] { far });
            return root;
        }

        /// <summary>An open cube room: five walls with paper-thin thickness, the open side towards a random face, and on one
        /// inner wall a dark Fixed-door shape (doorKind 1), a grey sealed slab (2) or nothing (0).</summary>
        static void OpenCube(PartMeshBuilder b, Vector3 p, float s, Quaternion rot, System.Random rng, int doorKind)
        {
            float h = s * 0.5f, t = Mathf.Max(0.12f, s * 0.02f);
            // Floor, ceiling, back, left, right (open towards +z in cube space).
            RotatedBox(b, p + rot * new Vector3(0, -h + t / 2, 0), new Vector3(s, t, s), rot, 0);
            RotatedBox(b, p + rot * new Vector3(0, h - t / 2, 0), new Vector3(s, t, s), rot, 0);
            RotatedBox(b, p + rot * new Vector3(0, 0, -h + t / 2), new Vector3(s, s, t), rot, 1);
            RotatedBox(b, p + rot * new Vector3(-h + t / 2, 0, 0), new Vector3(t, s, s), rot, 0);
            RotatedBox(b, p + rot * new Vector3(h - t / 2, 0, 0), new Vector3(t, s, s), rot, 0);
            if (doorKind > 0)
            {
                float dw = s * 0.28f, dh = s * 0.42f;
                Vector3 back = new Vector3(0, -h + t + dh * 0.5f, -h + t + 0.02f);
                if (doorKind == 1)
                {
                    float f = dw * 0.18f;
                    RotatedBox(b, p + rot * (back + new Vector3(-dw / 2, 0, 0)), new Vector3(f, dh, 0.04f), rot, 2);
                    RotatedBox(b, p + rot * (back + new Vector3(dw / 2, 0, 0)), new Vector3(f, dh, 0.04f), rot, 2);
                    RotatedBox(b, p + rot * (back + new Vector3(0, dh / 2, 0)), new Vector3(dw + f, f, 0.04f), rot, 2);
                }
                else
                {
                    RotatedBox(b, p + rot * back, new Vector3(dw, dh, 0.04f), rot, 3);
                }
            }
        }

        static void RotatedBox(PartMeshBuilder b, Vector3 center, Vector3 size, Quaternion rot, int sub)
        {
            Vector3 h = size * 0.5f;
            foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(n, u);
                Vector3 fc = Vector3.Scale(n, h);
                Vector3 hu = Vector3.Scale(u, h), hw = Vector3.Scale(w, h);
                hu = new Vector3(Mathf.Abs(hu.x), Mathf.Abs(hu.y), Mathf.Abs(hu.z));
                hw = new Vector3(Mathf.Abs(hw.x), Mathf.Abs(hw.y), Mathf.Abs(hw.z));
                Vector3 a = center + rot * (fc - hu - hw), bq = center + rot * (fc + hu - hw), cq = center + rot * (fc + hu + hw), d = center + rot * (fc - hu + hw);
                b.Quad(a, bq, cq, d, rot * n, sub);
            }
        }

        static void Emit(GameObject root, string name, PartMeshBuilder b, Material[] mats)
        {
            if (b.Triangles == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char ch in s ?? "") h = h * 31 + ch;
                return h;
            }
        }
    }
}
