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
        public static readonly Color PaperWhite = Hex("F7F6F3"), PaperFloor = Hex("F4F3F0"), PaperCeiling = Hex("F7F7F5"),
            CoolShadow = Hex("8A9BB6"), Charcoal = Hex("383A3F"), Orange = Hex("F07A1E"), VellumGlow = Hex("DCEBFF"),
            SealedGrey = Hex("3A3E45"), SkyZenith = Hex("86AADB"), SkyHorizon = Hex("D6E4F4"), Crate = Hex("667A99"),
            Band = Hex("5872A2"), WarmLight = Hex("FFF6EA"), OrangeLight = Hex("F7A564"), ExitBlue = Hex("5B8FE6"), VellumBlue = Hex("3478F0");

        readonly ArtKit m_Kit = new ArtKit();
        readonly ArtMaterials m_Mats;
        readonly PaperPartRenderer m_Renderer;
        readonly ArtPowerLook m_PowerLook;
        readonly Material m_VellumOpen, m_VellumOffline, m_Sealed, m_Fold, m_Sky, m_VistaCube, m_VistaInner, m_VistaFar, m_OrangeLight,
            m_OrangeDark, m_CharcoalLight, m_CharcoalDark;

        public PaperLevelStyle()
        {
            m_Mats = new ArtMaterials
            {
                Wall = Facet("Wall", PaperWhite, shade: 0.92f),
                Floor = Facet("Floor", PaperFloor, shade: 0.4f),
                Ceiling = Facet("Ceiling", PaperCeiling, shade: 0.72f),
                Exterior = Facet("Exterior", PaperWhite),
                FrameRed = Facet("Orange", Orange, shade: 0.35f, lit: 0.2f, shadeColor: Hex("B4521A")),
                FrameNavy = Facet("Charcoal", Charcoal, shade: 0.4f, lit: 0.12f, shadeColor: Hex("1E2025")),
                Band = Facet("Band", Band, shade: 0.45f),
                BandLine = Facet("BandLine", Hex("EEF0F3"), shade: 0.3f, lit: 0.1f),   // M2b: light line on the darker band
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
                PowerCable = Facet("Cable", Charcoal, shade: 0.3f, lit: 0.2f),   // M2: on the orange troughs too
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
            m_VellumOpen = Vellum("MembraneOpen", VellumBlue, alpha: 0.94f, glow: 0.15f, dash: 0f);
            m_VellumOffline = Vellum("MembraneOffline", Hex("63676F"), alpha: 0.82f, glow: 0.05f, dash: 1f);
            m_Mats.Membrane = m_Sealed;
            m_Mats.MembraneOpen = m_VellumOpen;
            m_Mats.MembraneOffline = m_VellumOffline;
            m_Fold = Facet("Fold", PaperCeiling, shade: 0.6f);
            m_VistaCube = Facet("VistaCube", PaperWhite, shade: 0.65f, haze: 0.35f);
            m_VistaInner = Facet("VistaInner", Hex("AEBED3"), shade: 0.6f, haze: 0.3f);
            m_OrangeLight = Facet("OrangeLight", OrangeLight, shade: 0.3f, lit: 0.25f, shadeColor: Hex("C66A2A"));
            m_OrangeDark = Facet("OrangeDark", Hex("C8581A"), shade: 0.35f, lit: 0.2f, shadeColor: Hex("8E3E14"));
            m_CharcoalLight = Facet("CharcoalLight", Hex("50535B"), shade: 0.3f, lit: 0.2f);
            m_CharcoalDark = Facet("CharcoalDark", Hex("26282C"), shade: 0.2f, lit: 0.15f);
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

        static Material Facet(string role, Color baseColor, float shade = 0.7f, float lit = 0.6f, float emission = 0f,
            Color? shadeColor = null, float haze = 0f, float boost = 1f)
        {
            Material m = GetOrCreateMaterial(MaterialPrefix + role, FacetShader);
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_ShadeColor", shadeColor ?? CoolShadow);
            m.SetFloat("_ShadeAmount", shade);
            m.SetFloat("_LitAmount", lit);
            m.SetFloat("_AmbientUp", 0.34f);
            m.SetFloat("_AmbientSide", 0.24f);
            m.SetFloat("_AmbientDown", 0.12f);
            m.SetVector("_FillDir", new Vector4(-0.6f, 0.18f, -0.78f, 0f));
            m.SetFloat("_FillStrength", emission > 0f ? 0f : 0.95f);
            m.SetFloat("_BakeScale", 1f);
            m.SetFloat("_Bleed", 0.5f);
            m.SetFloat("_LampCap", 0.8f);
            m.SetFloat("_Grain", emission > 0f ? 0f : 0.01f);
            m.SetColor("_HazeColor", SkyHorizon);
            m.SetFloat("_HazeStart", 60f);
            m.SetFloat("_HazeEnd", 520f);
            m.SetFloat("_HazeAmount", haze);
            m.SetFloat("_Emission", emission);
            m.SetFloat("_EmissionBoost", boost);
            m.SetColor("_LitColor", WarmLight);
            m.SetFloat("_Wrap", 0.45f);
            m.SetFloat("_AOStrength", 0.6f);
            m.SetFloat("_AORadius", 0.95f);
            m.SetFloat("_CreaseWidth", 1.0f);
            m.SetFloat("_CreaseStrength", 0.28f);
            m.SetFloat("_Fiber", emission > 0f ? 0f : 0.012f);
            // M2b value structure: typical indoor light (≈ 0.3) sits a third of the way from the cool shadow to the
            // paper white (walls L* ≈ 72–80), sunlit planes reach white, occluded pockets fall to the shadow colour.
            m.SetFloat("_BandMid", 0.45f);
            m.SetFloat("_BandHigh", 1.2f);
            m.SetFloat("_BandSoftness", 0.2f);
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
            m_Level = ctx.Level;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                Transform root = ctx.Rooms[room.roomId];
                bool still = !room.IsRotatable && !room.IsExterior;
                if (still && room.ceiling && CanVault(room)) AddVault(root, room);
                else
                {
                    if (still && room.ceiling && SkylightRect(room, out _)) AddSkylight(root, room);
                    if (still && room.ceiling) AddFolds(root, room);
                }
                if (still) AddWallRelief(root, room);
                if (room.ceiling) AddRoomLight(root, room);
                ArtObjects.DecorateTrays(root, room, m_Kit, m_Mats);
                PaintTrays(root, room);
                ArtObjects.FixRotatedDoorFrames(root, room, m_Kit);
                if (room.IsExterior) ArtObjects.BuildFacade(root, room, m_Mats);
                if (!room.IsExterior) AddDoorLabels(root, room);
                BakeRoomSpace(root, room);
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
            sun.color = Hex("FFE7CC");   // warm key; the shader's ambient is cool
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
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
            var camData = ctx.PlayerCamera.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.SetRenderer(EnsurePaperRenderer());   // SSAO, no outline; only this style's cameras use it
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

            foreach (RoomLayout room in ctx.Level.rooms)
            {
                long tris = 0;
                foreach (MeshFilter f in ctx.Rooms[room.roomId].GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
                Debug.Log($"[PaperLevelStyle] {room.roomId}: {tris} triangles in the room hierarchy");
            }

            // M2: baked one-bounce light in the rooms that never rotate (the fake RoomBounce lamp goes; the bake is it).
            if (BakeIndirect)
            {
                var still = ctx.Level.rooms.Where(r => !r.IsRotatable && !r.IsExterior)
                    .Select(r => (ctx.Rooms[r.roomId], r)).ToList();
                foreach (var (root, _) in still)
                {
                    Transform bounce = root.Find("RoomBounce");
                    if (bounce != null) UnityEngine.Object.DestroyImmediate(bounce.gameObject);
                }
                PaperBake.BakeLevel(still, Array.Empty<Renderer>(), new PaperBake.Sky
                {
                    Zenith = SkyZenith, Horizon = SkyHorizon, Ground = Hex("B9CCE4"), Radiance = 1f,
                    ToSun = toSun, SunColor = sun.color, SunIntensity = sun.intensity,
                });
            }
        }

        /// <summary>M2 A/B switch: NULLSPACE_PAPER_NOBAKE=1 generates without the baked bounce (analytic ambient only).</summary>
        public static bool BakeIndirect => Environment.GetEnvironmentVariable("NULLSPACE_PAPER_NOBAKE") != "1";

        /// <summary>Skylight (reference D2_paper_1): a square hole in the ceiling's middle, visual only.</summary>
        static bool SkylightRect(RoomLayout room, out Rect hole)
        {
            hole = new Rect(-1.2f, -1.2f, 2.4f, 2.4f);
            if (room.doors.Any(d => d.Side == WallSide.Ceiling)) return false;
            return room.size.x >= 6f && room.size.z >= 6f;
        }

        /// <summary>Re-meshes the ceiling with the skylight hole (+ reveal faces); its collider is untouched.</summary>
        void AddSkylight(Transform roomRoot, RoomLayout room)
        {
            Transform ceiling = roomRoot.Find(GreyboxRoomBuilder.GeometryName)?.Find("Ceiling");
            if (ceiling == null || !SkylightRect(room, out Rect hole)) return;
            BoxSpec box = GreyboxRoomSolver.SolveBoxes(room).First(b => b.Name == "Ceiling");
            ceiling.GetComponent<MeshFilter>().sharedMesh = PaperPartRenderer.BuildSlab(box, new[] { hole });
        }

        // ---------------------------------------------------------------- M2 / M2b relief

        /// <summary>Recess of the wall facets into the wall (m). The inner face stays ≥ 3.5 cm in front of the wall's mid plane.</summary>
        public const float WallRelief = 0.09f;
        /// <summary>The frame bar's collision face stands 5 cm proud of the wall (depth = wall + 0.1); the lip sits on it.</summary>
        const float FrameColliderProud = 0.05f;
        public const string VaultName = "PaperVault";
        public const string WallFoldsName = "PaperWallFolds";
        /// <summary>M2b: lowest point of the vault (on the walls) and its target rise above the collision ceiling.</summary>
        public const float VaultSpring = 3.05f, VaultRise = 2.6f;
        /// <summary>M2b wall folds: slit opening (narrower than the 0.7 m capsule), slit depth range, corner pocket width.</summary>
        public const float SlitWidth = 0.42f, SlitDepthMin = 0.3f, SlitDepthMax = 1.0f, CornerWidth = 0.55f;
        /// <summary>Rooms closer than this to a neighbour on a side get no recess beyond their own wall thickness.</summary>
        public const float DeepReliefClearance = 1.0f;

        LevelLayout m_Level;

        /// <summary>Free space beyond a wall side (m, from the wall's outer face) to the nearest other room; +inf if none.</summary>
        float Clearance(RoomLayout room, WallSide side)
        {
            if (m_Level == null) return float.PositiveInfinity;
            float t = room.wallThickness;
            Bounds Box(RoomLayout r) => new Bounds(r.position + Vector3.up * (r.size.y * 0.5f),
                r.size + Vector3.one * (r.wallThickness * 2f));
            Bounds me = Box(room);
            float best = float.PositiveInfinity;
            foreach (RoomLayout o in m_Level.rooms)
            {
                if (o == room) continue;
                Bounds b = Box(o);
                // Rotatable rooms sweep a sphere: grow their box to the circumscribed cube.
                if (o.IsRotatable) b.Expand(o.size.magnitude - o.size.x);
                bool ovX = b.max.x > me.min.x && b.min.x < me.max.x, ovY = b.max.y > me.min.y && b.min.y < me.max.y,
                     ovZ = b.max.z > me.min.z && b.min.z < me.max.z;
                float gap = side switch
                {
                    WallSide.North when ovX && ovY => b.min.z - me.max.z,
                    WallSide.South when ovX && ovY => me.min.z - b.max.z,
                    WallSide.East when ovZ && ovY => b.min.x - me.max.x,
                    WallSide.West when ovZ && ovY => me.min.x - b.max.x,
                    WallSide.Ceiling when ovX && ovZ => b.min.y - me.max.y,
                    _ => float.PositiveInfinity,
                };
                if (gap > -0.01f) best = Mathf.Min(best, Mathf.Max(0f, gap));
            }
            return best;
        }

        /// <summary>How deep (from the wall's room face) relief may go on a side: deep beyond the wall only with room to spare.</summary>
        float DepthLimit(RoomLayout room, WallSide side)
        {
            float c = Clearance(room, side), t = room.wallThickness;
            if (c < DeepReliefClearance) return t - 0.03f;
            return Mathf.Min(SlitDepthMax, t + c - 0.4f);
        }

        static float VaultDrop(RoomLayout room) => room.size.y - VaultSpring;

        /// <summary>
        /// The ceiling vault: only in still rooms with a ceiling, no hatch, ≥ 3.6 m high (lowest point 3.05 m), and nothing
        /// on the walls (door + band, window) reaching into the vault band.
        /// </summary>
        static bool CanVault(RoomLayout room)
        {
            if (room.doors.Any(d => d.Side == WallSide.Ceiling || d.Side == WallSide.Floor)) return false;
            if (room.size.x < 4f || room.size.z < 4f || room.size.y < 3.6f) return false;
            float low = VaultSpring;
            if (room.doors.Any(d => d.WallOpeningBox(room).maxVert + 0.6f > low)) return false;
            if (room.windows.Any(w => w.Top > low - 0.05f)) return false;
            return true;
        }

        /// <summary>
        /// M2b vault (visual only, double-sided, casts shadows): springs from the walls at 3.05 m and folds up 2–3 m ABOVE
        /// the collision ceiling to a skylight shaft (apex in small rooms). Rings: R0 on the walls; R1 staggered half a
        /// facet with alternating high / low points; R2 with the opposite phase; R3 the skylight rim; a 0.7 m shaft.
        /// The ceiling slab keeps its collider; its renderer keeps only the roof and edges (no underside).
        /// </summary>
        void AddVault(Transform roomRoot, RoomLayout room)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Transform ceiling = geometry?.Find("Ceiling");
            if (ceiling == null) return;
            float H = room.size.y, hx = room.size.x * 0.5f, hz = room.size.z * 0.5f;
            float rise = Mathf.Clamp(Clearance(room, WallSide.Ceiling) - 0.6f, 0.8f, VaultRise);
            bool sky = SkylightRect(room, out Rect skyRect);
            Vector2 r0 = new Vector2(hx, hz);
            Vector2 r3 = sky ? new Vector2(skyRect.width * 0.5f, skyRect.height * 0.5f) : new Vector2(0.15f, 0.15f);
            Vector2 r1 = Vector2.Lerp(r0, r3, 0.3f), r2 = Vector2.Lerp(r0, r3, 0.66f);
            float y0 = VaultSpring, y1 = H + rise * 0.18f, y2 = H + rise * 0.6f, y3 = H + rise;
            int perSide = Mathf.Max(2, Mathf.RoundToInt(Mathf.Max(room.size.x, room.size.z) / 3f));
            int n = perSide * 4;
            int seed = Hash(room.roomId, 7, 3);

            Vector3 Ring(Vector2 r, float sIdx, float y)
            {
                float f = (sIdx % n + n) % n;
                int side = Mathf.Min(3, Mathf.FloorToInt(f / perSide));
                float t = f / perSide - side;
                Vector2 p = side switch
                {
                    0 => new Vector2(Mathf.Lerp(-r.x, r.x, t), -r.y),
                    1 => new Vector2(r.x, Mathf.Lerp(-r.y, r.y, t)),
                    2 => new Vector2(Mathf.Lerp(r.x, -r.x, t), r.y),
                    _ => new Vector2(-r.x, Mathf.Lerp(r.y, -r.y, t)),
                };
                return new Vector3(p.x, y, p.y);
            }

            var R0 = new Vector3[n];
            var R1 = new Vector3[n];
            var R2 = new Vector3[n];
            var R3 = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float j = (PaperPartRenderer.Rand01(seed, i, 0, 1) - 0.5f) * 0.3f;
                R0[i] = Ring(r0, i, y0);
                R1[i] = Ring(r1, i + 0.5f + j, y1 + (i % 2 == 0 ? 0.45f : -0.3f) * Mathf.Lerp(0.7f, 1.2f, PaperPartRenderer.Rand01(seed, i, 0, 2)));
                R2[i] = Ring(r2, i + j * 0.5f, y2 + (i % 2 == 0 ? -0.35f : 0.35f) * Mathf.Lerp(0.7f, 1.2f, PaperPartRenderer.Rand01(seed, i, 0, 4)));
                R3[i] = Ring(r3, i, y3);
            }
            var m = new PaperPartRenderer.SlabMesh();
            Vector3 down = Vector3.down;
            // a[i] on the outer ring, b[i] on the inner ring offset by +half (stagger): triangles a_i a_{i+1} b_i and a_{i+1} b_{i+1} b_i.
            void Band(Vector3[] a, Vector3[] b, int salt)
            {
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    float crease = PaperPartRenderer.Rand01(seed, i, salt, 4) > 0.4f ? 1f : -1f;
                    m.Flat(a[i], a[k], b[i], down, crease);
                    m.Flat(a[k], b[k], b[i], down, -crease);
                }
            }
            Band(R0, R1, 1);
            // R1 is staggered +half relative to R2: pair R1[i] with R2[i+1].
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                m.Flat(R1[i], R2[k], R2[i], down, 1f);
                m.Flat(R1[i], R1[k], R2[k], down, -1f);
            }
            Band(R2, R3, 3);
            {
                var R4 = new Vector3[n];
                for (int i = 0; i < n; i++) R4[i] = R3[i] + Vector3.up * (sky ? 0.7f : 0f);
                if (sky)
                    for (int i = 0; i < n; i++)
                    {
                        int k = (i + 1) % n;
                        Vector3 inward = -new Vector3(R3[i].x + R3[k].x, 0f, R3[i].z + R3[k].z);
                        m.FlatQuad(R3[i], R3[k], R4[k], R4[i], inward, 0f);
                    }
                else
                    for (int i = 0; i < n; i++) m.Flat(R3[i], R3[(i + 1) % n], new Vector3(0f, y3 + 0.2f, 0f), down, 1f);
            }
            Mesh front = m.Bake($"{VaultName}_{room.roomId}");
            var tris = front.triangles;
            var verts = front.vertices;
            var norms = front.normals;
            var bary = new List<Vector4>();
            front.GetUVs(1, bary);
            int vc = verts.Length;
            var mesh = new Mesh { name = front.name };
            mesh.SetVertices(verts.Concat(verts).ToArray());
            mesh.SetNormals(norms.Concat(norms.Select(x => -x)).ToArray());
            mesh.SetUVs(1, bary.Concat(bary).ToList());
            var t2 = new List<int>(tris);
            for (int i = 0; i < tris.Length; i += 3) t2.AddRange(new[] { tris[i] + vc, tris[i + 2] + vc, tris[i + 1] + vc });
            mesh.SetTriangles(t2, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(VaultName);
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m_Mats.Ceiling;

            // Ceiling slab renderer: roof + edges only (its underside would cut through the vault). Collider untouched.
            BoxSpec box = GreyboxRoomSolver.SolveBoxes(room).First(b => b.Name == "Ceiling");
            var whole = new Bounds(box.Center, box.Size + Vector3.one * 0.5f);
            ceiling.GetComponent<MeshFilter>().sharedMesh = PaperPartRenderer.BuildSlab(box, null, new[] { whole }, 0f);
        }

        static void WallFrame(RoomLayout room, WallSide side, out Vector3 tangent, out Vector3 outward, out float half)
        {
            switch (side)
            {
                case WallSide.North: tangent = Vector3.right; outward = Vector3.forward; half = room.size.z * 0.5f; break;
                case WallSide.South: tangent = Vector3.right; outward = Vector3.back; half = room.size.z * 0.5f; break;
                case WallSide.East: tangent = Vector3.forward; outward = Vector3.right; half = room.size.x * 0.5f; break;
                default: tangent = Vector3.forward; outward = Vector3.left; half = room.size.x * 0.5f; break;
            }
        }

        static float WallLengthHalf(RoomLayout room, WallSide side) =>
            side == WallSide.North || side == WallSide.South ? room.size.x * 0.5f : room.size.z * 0.5f;

        static WallSide? SideOfWall(BoxSpec box)
        {
            Vector3 s = box.Size;
            if (s.z <= s.x && s.z <= s.y) return box.Center.z > 0f ? WallSide.North : WallSide.South;
            if (s.x <= s.y && s.x <= s.z) return box.Center.x > 0f ? WallSide.East : WallSide.West;
            return null;
        }

        static readonly WallSide[] Walls = { WallSide.North, WallSide.East, WallSide.South, WallSide.West };

        /// <summary>Door band widths (left / right / top, beyond the frame bar) and depths, asymmetric per door.</summary>
        struct BandShape { public float L, R, T, DL0, DL1, DR0, DR1, Dout; }

        /// <summary>Along-wall intervals taken by openings / fixtures on a side (room-local, along the wall's tangent).</summary>
        List<(float min, float max)> Occupied(RoomLayout room, WallSide side, Dictionary<DoorLayout, BandShape> bands)
        {
            var list = new List<(float, float)>();
            foreach (DoorLayout d in room.doors)
            {
                if (d.Side != side) continue;
                var (min, max, _, _) = d.WallOpeningBox(room);
                if (bands.TryGetValue(d, out BandShape b)) { min -= b.L; max += b.R; }
                list.Add((min, max));
            }
            foreach (WindowLayout w in room.windows)
                if (w.Side == side) list.Add((w.Min, w.Max));
            WallFrame(room, side, out Vector3 T, out Vector3 N, out float half);
            foreach (FixtureLayout f in room.fixtures)
            {
                Bounds b = f.GetBounds(room);
                float nearFace = Vector3.Dot(N, b.center) + Vector3.Dot(Abs(N), b.extents);
                if (nearFace < half - 0.15f) continue;     // not on this wall
                float c = Vector3.Dot(T, b.center), e = Vector3.Dot(Abs(T), b.extents);
                list.Add((c - e, c + e));
            }
            return list;
        }

        /// <summary>
        /// M2b walls: per-vertex folds recessed into every wall piece (as M2), plus deep folds that read at a distance:
        /// narrow vertical V-slits (opening 0.42 m &lt; the 0.7 m capsule, 0.3–1.0 m into the wall), folded corner pockets
        /// and, round each upright wall door, a wide asymmetric orange (charcoal) band leaning into the wall. Depth beyond
        /// the wall thickness only where the neighbour clearance allows. Colliders untouched.
        /// </summary>
        void AddWallRelief(Transform roomRoot, RoomLayout room)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return;
            List<BoxSpec> boxes = GreyboxRoomSolver.SolveBoxes(room);
            var cuts = new Dictionary<WallSide, List<Bounds>>();
            void Cut(WallSide side, float a0, float a1, float y0, float y1)
            {
                WallFrame(room, side, out Vector3 T, out Vector3 N, out float half);
                Vector3 c = T * ((a0 + a1) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f) + N * half;
                if (!cuts.TryGetValue(side, out var l)) cuts[side] = l = new List<Bounds>();
                l.Add(new Bounds(c, Abs(T) * (a1 - a0) + Vector3.up * (y1 - y0) + Abs(N) * 0.02f));
            }
            float H = room.size.y;

            // 1. Door bands.
            var bands = new Dictionary<DoorLayout, BandShape>();
            foreach (DoorLayout door in room.doors)
            {
                if (!door.IsUprightFloorDoor) continue;
                BandShape b = BandFor(room, door);
                if (b.L <= 0f) continue;
                bands[door] = b;
                float F = door.width * 0.5f + door.frameThickness;
                Cut(door.Side, door.offset - F - b.L, door.offset + F + b.R, 0f, door.height + door.frameThickness + b.T);
                BuildDoorBand(geometry, boxes, room, door, b);
            }

            // 2. Slits and corner pockets (one renderer per room).
            var fm = new PaperPartRenderer.SlabMesh();
            int seed = Hash(room.roomId, 11, 5);
            foreach (WallSide side in Walls)
            {
                float limit = DepthLimit(room, side);
                WallFrame(room, side, out Vector3 T, out Vector3 N, out float half);
                float len = WallLengthHalf(room, side);
                var occ = Occupied(room, side, bands);
                Vector3 W(float a, float y, float d) => T * a + Vector3.up * y + N * (half - d);
                int si = 0;
                for (float a = -len + CornerWidth + 0.9f; a <= len - CornerWidth - 0.9f; a += 1.7f, si++)
                {
                    float at = a + (PaperPartRenderer.Rand01(seed, (int)side, si, 1) - 0.5f) * 0.5f;
                    float a0 = at - SlitWidth * 0.5f, a1 = at + SlitWidth * 0.5f;
                    if (occ.Any(o => a1 > o.min - 0.35f && a0 < o.max + 0.35f)) continue;
                    float depth = Mathf.Lerp(SlitDepthMin, SlitDepthMax, PaperPartRenderer.Rand01(seed, (int)side, si, 2));
                    depth = Mathf.Min(depth, limit);
                    if (depth < 0.12f) continue;
                    float skew = (PaperPartRenderer.Rand01(seed, (int)side, si, 3) - 0.5f) * SlitWidth * 0.6f;
                    Vector3 front = -N;
                    // V: two planes from the opening edges to the deep line; floor cap; top cap at H (hidden by the vault).
                    fm.FlatQuad(W(a0, 0, 0), W(a0, H, 0), W(at + skew, H, -depth), W(at + skew, 0, -depth), T + front * 0.2f);
                    fm.FlatQuad(W(at + skew, 0, -depth), W(at + skew, H, -depth), W(a1, H, 0), W(a1, 0, 0), -T + front * 0.2f);
                    fm.Flat(W(a0, 0, 0), W(at + skew, 0, -depth), W(a1, 0, 0), Vector3.up, 0f);
                    fm.Flat(W(a0, H, 0), W(at + skew, H, -depth), W(a1, H, 0), Vector3.down, 0f);
                    Cut(side, a0, a1, 0f, H);
                }
            }
            // Corner pockets: each vertical corner folds back diagonally into both walls.
            foreach (var (s1, s2) in new[] { (WallSide.North, WallSide.East), (WallSide.East, WallSide.South), (WallSide.South, WallSide.West), (WallSide.West, WallSide.North) })
            {
                float limit = Mathf.Min(DepthLimit(room, s1), DepthLimit(room, s2));
                WallFrame(room, s1, out Vector3 T1, out Vector3 N1, out float h1);
                WallFrame(room, s2, out Vector3 T2, out Vector3 N2, out float h2);
                Vector3 corner = N1 * h1 + N2 * h2;
                float c = CornerWidth;
                // The corner's along-wall coordinate on each wall and the direction towards the room along it.
                float a1c = Vector3.Dot(T1, corner), a2c = Vector3.Dot(T2, corner);
                if (Occupied(room, s1, bands).Any(o => Mathf.Abs(o.min - a1c) < c + 0.3f || Mathf.Abs(o.max - a1c) < c + 0.3f)) continue;
                if (Occupied(room, s2, bands).Any(o => Mathf.Abs(o.min - a2c) < c + 0.3f || Mathf.Abs(o.max - a2c) < c + 0.3f)) continue;
                float depth = Mathf.Min(limit * 0.8f, 0.85f);
                if (depth < 0.12f) continue;
                Vector3 A = corner - N2 * c, B = corner - N1 * c;     // on wall 1 / wall 2, c from the corner
                Vector3 P = corner + (N1 + N2).normalized * depth;
                Vector3 Kp = Vector3.Lerp(A, P, 0.5f) + N1 * depth * 0.25f;  // a fold line on the first plane
                Vector3 inward = -(N1 + N2);
                {
                    Vector3 up = Vector3.up * H;
                    fm.FlatQuad(A, A + up, Kp + up, Kp, inward + N2);
                    fm.FlatQuad(Kp, Kp + up, P + up, P, inward + N2 * 0.5f);
                    fm.FlatQuad(P, P + up, B + up, B, inward + N1);
                    fm.Flat(A, Kp, P, Vector3.up, 0f);
                    fm.Flat(A, P, B, Vector3.up, 0f);
                    fm.Flat(A + up, Kp + up, P + up, Vector3.down, 0f);
                    fm.Flat(A + up, P + up, B + up, Vector3.down, 0f);
                }
                // Cut the wall faces from the corner to c along each wall (a bit beyond the corner for the thickness).
                float d1 = Vector3.Dot(T1, -N2);   // +1 if moving into the room along T1 goes away from the corner
                Cut(s1, Mathf.Min(a1c, a1c + d1 * c) - (d1 < 0 ? 0f : 0.3f), Mathf.Max(a1c, a1c + d1 * c) + (d1 < 0 ? 0.3f : 0f), 0f, H);
                float d2 = Vector3.Dot(T2, -N1);
                Cut(s2, Mathf.Min(a2c, a2c + d2 * c) - (d2 < 0 ? 0f : 0.3f), Mathf.Max(a2c, a2c + d2 * c) + (d2 < 0 ? 0.3f : 0f), 0f, H);
            }
            Debug.Log($"[PaperLevelStyle] {room.roomId}: wall folds {fm.Triangles} tris, door bands {bands.Count}");
            if (fm.Triangles > 0)
            {
                var go = new GameObject(WallFoldsName);
                go.transform.SetParent(geometry, false);
                go.AddComponent<MeshFilter>().sharedMesh = fm.Bake($"{WallFoldsName}_{room.roomId}");
                go.AddComponent<MeshRenderer>().sharedMaterial = m_Mats.Wall;
            }

            // 3. Wall pieces: per-vertex folds + every cut above.
            foreach (BoxSpec box in boxes)
            {
                if (box.Part != GreyboxPart.Wall) continue;
                WallSide? side = SideOfWall(box);
                Transform t = geometry.Find(box.Name);
                if (side == null || t == null) continue;
                cuts.TryGetValue(side.Value, out var list);
                t.GetComponent<MeshFilter>().sharedMesh = PaperPartRenderer.BuildSlab(box, null, list, WallRelief);
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>
        /// Band shape for a door: wide on one side (0.6 m), narrow on the other (0.32 m), 0.5 m on top, mirrored per door;
        /// depth into the wall 0.15–0.42 m (deeper where the band is wide and at the top), limited by the free wall to the
        /// next opening / corner and by the neighbour clearance.
        /// </summary>
        BandShape BandFor(RoomLayout room, DoorLayout door)
        {
            float wallHalf = WallLengthHalf(room, door.Side);
            float F = door.width * 0.5f + door.frameThickness;
            // Up to 12 cm from the corner (the corner pocket gives way to a band, see AddWallRelief).
            float spaceL = door.offset - F + wallHalf - 0.12f, spaceR = wallHalf - (door.offset + F) - 0.12f;
            foreach (DoorLayout o in room.doors)
            {
                if (o == door || o.Side != door.Side) continue;
                var (min, max, _, _) = o.WallOpeningBox(room);
                if (max <= door.offset - F) spaceL = Mathf.Min(spaceL, ((door.offset - F) - max) * 0.5f - 0.05f);
                if (min >= door.offset + F) spaceR = Mathf.Min(spaceR, (min - (door.offset + F)) * 0.5f - 0.05f);
            }
            foreach (WindowLayout w in room.windows)
            {
                if (w.Side != door.Side) continue;
                if (w.Max <= door.offset - F) spaceL = Mathf.Min(spaceL, (door.offset - F) - w.Max - 0.1f);
                if (w.Min >= door.offset + F) spaceR = Mathf.Min(spaceR, w.Min - (door.offset + F) - 0.1f);
            }
            bool mirror = Hash(door.socketId, 3, 1) % 2 == 0;
            float wide = 0.6f, narrow = 0.32f;
            var b = new BandShape
            {
                L = Mathf.Min(mirror ? narrow : wide, spaceL),
                R = Mathf.Min(mirror ? wide : narrow, spaceR),
                T = Mathf.Min(0.5f, VaultSpring - (door.height + door.frameThickness) - 0.1f),
            };
            if (b.L < 0.1f || b.R < 0.1f || b.T < 0.1f) return default;
            float dmax = Mathf.Clamp(DepthLimit(room, door.Side) * 0.9f, 0.12f, 0.42f);
            float deepL = mirror ? 0.55f : 1f, deepR = mirror ? 1f : 0.55f;
            b.DL0 = -dmax * 0.55f * deepL;
            b.DL1 = -dmax * deepL;
            b.DR0 = -dmax * 0.55f * deepR;
            b.DR1 = -dmax * deepR;
            b.Dout = -0.06f;
            return b;
        }

        /// <summary>
        /// Rebuilds the door's three frame bars as one thick folded paper band. Wall coords: a along the wall from the door
        /// centre, y up, d towards the room from the wall's room face. Per bar: the opening's reveal face (no white seam),
        /// the lip on the bar's collision face (d = +5 cm, exact), the bar's outer step down into the wall, a wide band
        /// in two folded planes leaning back up to 6 cm under the wall face, and a dark paper-thickness edge there.
        /// Sub-meshes: 0 band outer plane + lip, 1 reveal + band inner plane, 2 steps / edges (dark).
        /// </summary>
        void BuildDoorBand(Transform geometry, List<BoxSpec> boxes, RoomLayout room, DoorLayout door, BandShape s)
        {
            WallFrame(room, door.Side, out Vector3 T, out Vector3 N, out float half);
            float t = room.wallThickness, P = FrameColliderProud;
            float e = door.width * 0.5f, F = e + door.frameThickness;
            float Hd = door.height, Hf = Hd + door.frameThickness, Hm = Hf + s.T;
            float ML = F + s.L, MR = F + s.R;
            Vector3 toRoom = -N;
            Vector3 W(float a, float y, float d) => T * (door.offset + a) + Vector3.up * y + N * (half - d);
            bool fixedDoor = !door.IsReconfigurable;
            string prefix = $"DoorFrame_{door.socketId}";
            const float crease = 0.42f;

            void Emit(string suffix, Action<PaperPartRenderer.SlabMesh> build)
            {
                BoxSpec box = boxes.FirstOrDefault(b => b.Name == prefix + suffix);
                Transform tr = geometry.Find(prefix + suffix);
                if (tr == null || box.Name == null || box.Rotation != Quaternion.identity) return;
                var sm = new PaperPartRenderer.SlabMesh();
                build(sm);
                Mesh mesh = sm.Bake(prefix + suffix);
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++) verts[i] -= box.Center;
                mesh.vertices = verts;
                mesh.RecalculateBounds();
                tr.GetComponent<MeshFilter>().sharedMesh = mesh;
                tr.GetComponent<MeshRenderer>().sharedMaterials = fixedDoor
                    ? new[] { m_Mats.FrameNavy, m_CharcoalLight, m_CharcoalDark }
                    : new[] { m_Mats.FrameRed, m_OrangeLight, m_OrangeDark };
            }

            // Corner points shared by a jamb and the head (mitre): inner I, crease K, outer O.
            Vector3 I(float sgn) => W(sgn * F, Hf, sgn < 0 ? s.DL1 : s.DR1);
            Vector3 O(float sgn) => W(sgn * (sgn < 0 ? ML : MR), Hm, s.Dout);
            Vector3 K(float sgn)
            {
                Vector3 k = Vector3.Lerp(I(sgn), O(sgn), crease);
                return k - toRoom * 0.05f;                                   // the crease folds 5 cm deeper
            }

            foreach (float sg in new[] { -1f, 1f })
            {
                Emit(sg < 0f ? "_JambL" : "_JambR", b =>
                {
                    float A(float x) => sg * x;
                    float M = sg < 0 ? ML : MR, D0 = sg < 0 ? s.DL0 : s.DR0;
                    Vector3 away = T * sg;
                    Vector3 i0 = W(A(F), 0, D0), o0 = W(A(M), 0, s.Dout);
                    Vector3 k0 = Vector3.Lerp(i0, o0, crease) - toRoom * 0.05f;
                    b.Sub(1);
                    b.FlatQuad(W(A(e), 0, P), W(A(e), Hd, P), W(A(e), Hd, -t - P), W(A(e), 0, -t - P), -away);   // reveal
                    b.FlatQuad(i0, I(sg), K(sg), k0, away + toRoom);                                              // band, inner plane
                    b.Sub(0);
                    b.FlatQuad(W(A(e), 0, P), W(A(F), 0, P), W(A(F), Hf, P), W(A(e), Hf, P), toRoom);             // lip
                    b.FlatQuad(W(A(e), 0, -t - P), W(A(F), 0, -t - P), W(A(F), Hf, -t - P), W(A(e), Hf, -t - P), -toRoom);
                    b.FlatQuad(k0, K(sg), O(sg), o0, away * 0.3f + toRoom);                                        // band, outer plane
                    b.Sub(2);
                    b.FlatQuad(W(A(F), 0, P), W(A(F), Hf, P), I(sg), i0, away);                                   // step into the wall
                    b.FlatQuad(W(A(F), 0, -t), W(A(F), Hf, -t), W(A(F), Hf, -t - P), W(A(F), 0, -t - P), away);
                    b.FlatQuad(o0, O(sg), W(A(M), Hm, 0), W(A(M), 0, 0), -away);                                   // paper edge
                    // floor cap (the band's cross-section at y = 0, up to the wall face)
                    Vector3 f0 = W(A(F), 0, 0), fm = W(A(M), 0, 0);
                    b.Flat(f0, W(A(F), 0, P), i0, Vector3.up, 0f);
                    b.Flat(f0, i0, k0, Vector3.up, 0f);
                    b.Flat(f0, k0, o0, Vector3.up, 0f);
                    b.Flat(f0, o0, fm, Vector3.up, 0f);
                });
            }
            Emit("_Head", b =>
            {
                Vector3 up = Vector3.up;
                b.Sub(1);
                b.FlatQuad(W(-e, Hd, P), W(e, Hd, P), W(e, Hd, -t - P), W(-e, Hd, -t - P), -up);                // reveal
                b.FlatQuad(I(-1), I(1), K(1), K(-1), up + toRoom);                                             // band, inner plane
                b.Sub(0);
                b.FlatQuad(W(-e, Hd, P), W(e, Hd, P), W(e, Hf, P), W(-e, Hf, P), toRoom);                      // lip
                b.FlatQuad(W(-e, Hd, -t - P), W(e, Hd, -t - P), W(e, Hf, -t - P), W(-e, Hf, -t - P), -toRoom);
                b.FlatQuad(K(-1), K(1), O(1), O(-1), up * 0.3f + toRoom);                                       // band, outer plane
                b.Sub(2);
                b.FlatQuad(W(-F, Hf, P), W(F, Hf, P), I(1), I(-1), up);                                        // step (top)
                b.FlatQuad(W(-F, Hf, -t), W(F, Hf, -t), W(F, Hf, -t - P), W(-F, Hf, -t - P), up);
                b.FlatQuad(O(-1), O(1), W(MR, Hm, 0), W(-ML, Hm, 0), -up);                                    // paper edge
            });
        }

        /// <summary>
        /// Writes room space into every paper mesh of the room (uv3 = room-local position from the interior centre,
        /// uv2 = interior half size): SHD_PaperFacet's analytic room AO. Rotating shells carry it with them.
        /// </summary>
        void BakeRoomSpace(Transform roomRoot, RoomLayout room)
        {
            Vector3 half = room.size * 0.5f, centre = Vector3.up * half.y;
            var done = new HashSet<Mesh>();
            foreach (MeshFilter f in roomRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                Mesh mesh = f.sharedMesh;
                if (r == null || mesh == null || done.Contains(mesh) || !mesh.isReadable) continue;
                if (r.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name != FacetShader)) continue;
                done.Add(mesh);
                Vector3[] v = mesh.vertices;
                var pos = new List<Vector3>(v.Length);
                var hs = new List<Vector3>(v.Length);
                foreach (Vector3 p in v)
                {
                    Vector3 q = roomRoot.InverseTransformPoint(f.transform.TransformPoint(p)) - centre;
                    // Relief behind the walls / the vault above the slab: AO as on the nearest room face.
                    pos.Add(Vector3.Max(-half, Vector3.Min(half, q)));
                    hs.Add(half);
                }
                mesh.SetUVs(2, hs);
                mesh.SetUVs(3, pos);
            }
        }

        public const string PaperRendererPath = "Assets/Settings/PC_Renderer_Paper.asset";

        /// <summary>
        /// The paper renderer: a copy of PC_Renderer without the outline feature and with URP's SSAO, appended to the
        /// pipeline asset's renderer list (index 0 stays the default, so no other level changes). Returns its index.
        /// </summary>
        static int EnsurePaperRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PaperRendererPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset(ArtLevelStyle.RendererPath, PaperRendererPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PaperRendererPath);
                var so = new SerializedObject(data);
                SerializedProperty features = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                for (int i = features.arraySize - 1; i >= 0; i--)
                {
                    if (!(features.GetArrayElementAtIndex(i).objectReferenceValue is OutlineRendererFeature outline)) continue;
                    features.DeleteArrayElementAtIndex(i);
                    if (features.arraySize > i && features.GetArrayElementAtIndex(i).objectReferenceValue == null)
                        features.DeleteArrayElementAtIndex(i);
                    map.DeleteArrayElementAtIndex(i);
                    UnityEngine.Object.DestroyImmediate(outline, true);
                }
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "PaperSSAO";
                AssetDatabase.AddObjectToAsset(ssao, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                var sso = new SerializedObject(ssao);
                void Set(string name, float value)
                {
                    SerializedProperty p = sso.FindProperty("m_Settings." + name);
                    if (p == null) return;
                    if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
                    else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value > 0f;
                    else if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = (int)value;
                }
                Set("Intensity", 1.4f);
                Set("Radius", 0.45f);
                Set("DirectLightingStrength", 0.2f);
                Set("Falloff", 40f);
                Set("AfterOpaque", 0f);
                Set("Source", 1f);          // depth + normals
                Set("Samples", 1f);         // medium
                sso.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var pso = new SerializedObject(pipeline);
            SerializedProperty list = pso.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) return i;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data;
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            return list.arraySize - 1;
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
            light.color = Hex("EEF4FF");
            light.spotAngle = 130f;
            light.innerSpotAngle = 60f;
            light.range = room.size.y * 2.5f;
            light.intensity = room.IsRotatable ? 7f : 4f;
            light.shadows = LightShadows.None;
            // Floor bounce: a low point light so the ceiling folds read facet by facet (they get no sun).
            var bounce = new GameObject("RoomBounce");
            bounce.transform.SetParent(roomRoot, false);
            bounce.transform.localPosition = new Vector3(room.size.x * 0.15f, 0.6f, -room.size.z * 0.2f);
            var bl = bounce.AddComponent<Light>();
            bl.type = LightType.Point;
            bl.color = Hex("FFEBD6");     // warm bounce off the sunlit floor
            bl.range = Mathf.Max(room.size.x, room.size.z) * 1.4f;
            bl.intensity = 2.6f;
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
                    if (SkylightRect(room, out Rect sky) && sky.Overlaps(new Rect(cx - 1f, cz - 1f, 2f, 2f))) continue;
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
                string text = NameplateDecor.DisplayName(room, door.socketId); // same name as the scanner (no id hints)
                var go = new GameObject($"RoomPlate_{door.socketId}");
                go.transform.SetParent(geometry, false);
                Vector3 inward = -(socket.localRotation * Vector3.forward);
                Vector3 pos = socket.localPosition + Vector3.up * (door.height + 0.75f) + inward * (room.wallThickness * 0.5f + 0.012f);
                bool besideDoor = room.size.y - (door.height + 0.75f) < 0.4f;
                if (besideDoor) pos.y = door.height * 0.5f;
                NameplateDecor.ShowLinkOnly(socket, besideDoor ? door.height * 0.5f - 0.45f : door.height + 0.75f + 0.5f);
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
            var bloom = Override<Bloom>(profile);
            bloom.intensity.Override(0.08f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.5f);
            var adjust = Override<ColorAdjustments>(profile);
            adjust.contrast.Override(14f);
            adjust.saturation.Override(4f);
            var smh = Override<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.92f, 0.96f, 1.08f, 0f));      // cool shadows
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.97f, 0f));   // warm highlights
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
        const float MaxTiltDegrees = 15f, FloorTiltDegrees = 12f;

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
        /// shading normals tilt (up to 15° on walls, 12° on floors with much bigger facets, like the reference); every
        /// triangle carries barycentrics + a ridge / valley sign (uv1) for SHD_PaperFacet's crisp fold creases.
        /// </summary>
        GameObject Slab(BoxSpec box, Transform parent)
        {
            Material mat = box.Part == GreyboxPart.Floor ? m_Mats.Floor : box.Part == GreyboxPart.Ceiling ? m_Mats.Ceiling : m_Mats.Wall;
            return Finish(Make(box, parent), BuildSlab(box, null), new[] { mat }, shadows: true);
        }

        /// <summary>Slab mesh (see <see cref="Slab"/>) with optional rectangular holes in the large faces (x / z of the slab).</summary>
        public static Mesh BuildSlab(BoxSpec box, IList<Rect> holes) => BuildSlab(box, holes, null, 0f);

        /// <summary>
        /// M2: slab whose room-side face (the one facing the room centre) is cut by <paramref name="innerCuts"/>
        /// (room-local boxes, projected on the face; no reveal faces: a door trough fills them) and recessed INTO the
        /// slab by up to <paramref name="relief"/> m per vertex (real folded geometry behind the collision plane, so
        /// nothing ever stands proud of what the player touches). Slab borders and cut lines stay on the plane.
        /// </summary>
        public static Mesh BuildSlab(BoxSpec box, IList<Rect> holes, IList<Bounds> innerCuts, float relief)
        {
            Vector3 s = box.Size, h = s * 0.5f;
            int k = ThinAxis(s), u = (k + 1) % 3, v = (k + 2) % 3;
            var m = new SlabMesh();
            foreach (int axis in new[] { u, v })
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 n = Axis(axis) * sign;
                Vector3 c = n * h[axis];
                int o1 = axis == u ? v : u;
                Vector3 a1 = Axis(o1) * h[o1], a2 = Axis(k) * h[k];
                m.Quad(c - a1 - a2, c + a1 - a2, c + a1 + a2, c - a1 + a2, n);
            }
            bool floor = box.Part == GreyboxPart.Floor;
            float tilt = floor ? FloorTiltDegrees : MaxTiltDegrees;
            float cell = floor ? 2.4f : 1.3f;
            int seed = StableHash(box.Name);
            // Holes in slab-local (u, v) coordinates: the room-local x / z rect minus the box centre.
            var local = new List<Rect>();
            if (holes != null)
                foreach (Rect r in holes)
                    // Input rects are room-local (x, z); a horizontal slab's in-plane axes are u = z, v = x (thin y).
                    local.Add(u == 0
                        ? new Rect(r.x - box.Center.x, r.y - box.Center.z, r.width, r.height)
                        : new Rect(r.y - box.Center.z, r.x - box.Center.x, r.height, r.width));
            float innerSign = box.Center[k] > 1e-3f ? -1f : box.Center[k] < -1e-3f ? 1f : 0f;
            var inner = new List<Rect>(local);
            if (innerCuts != null)
                foreach (Bounds c in innerCuts)
                    inner.Add(new Rect(c.min[u] - box.Center[u], c.min[v] - box.Center[v], c.size[u], c.size[v]));
            foreach (float sign in new[] { -1f, 1f })
            {
                bool isInner = sign == innerSign;
                FacetFace(m, Axis(k) * sign, sign * h[k], k, u, v, h[u], h[v], cell, tilt, seed + (sign > 0 ? 1 : 2), box.Center,
                    isInner ? inner : local, isInner ? relief : 0f);
            }
            foreach (Rect r in local)
            {
                // Reveal faces round the hole (paper-thin edge of the cut).
                Vector3 P(float a, float c, float t) { var p = Vector3.zero; p[u] = a; p[v] = c; p[k] = t; return p; }
                float t0 = -h[k], t1 = h[k];
                m.Quad(P(r.xMin, r.yMin, t0), P(r.xMin, r.yMax, t0), P(r.xMin, r.yMax, t1), P(r.xMin, r.yMin, t1), Axis(u));
                m.Quad(P(r.xMax, r.yMin, t0), P(r.xMax, r.yMax, t0), P(r.xMax, r.yMax, t1), P(r.xMax, r.yMin, t1), -Axis(u));
                m.Quad(P(r.xMin, r.yMin, t0), P(r.xMax, r.yMin, t0), P(r.xMax, r.yMin, t1), P(r.xMin, r.yMin, t1), Axis(v));
                m.Quad(P(r.xMin, r.yMax, t0), P(r.xMax, r.yMax, t0), P(r.xMax, r.yMax, t1), P(r.xMin, r.yMax, t1), -Axis(v));
            }
            return m.Bake(box.Name);
        }

        /// <summary>Minimal mesh builder with the uv1 crease channel.</summary>
        internal sealed class SlabMesh
        {
            readonly List<Vector3> m_V = new List<Vector3>(), m_N = new List<Vector3>();
            readonly List<Vector4> m_B = new List<Vector4>();
            readonly List<List<int>> m_Subs = new List<List<int>> { new List<int>() };
            List<int> m_T;

            public SlabMesh() { m_T = m_Subs[0]; }

            public int Triangles => m_Subs.Sum(t => t.Count) / 3;

            /// <summary>Selects the sub-mesh the next triangles go to.</summary>
            public void Sub(int index)
            {
                while (m_Subs.Count <= index) m_Subs.Add(new List<int>());
                m_T = m_Subs[index];
            }

            /// <summary>A flat triangle lit by its true normal (oriented to <paramref name="front"/>), crease channel on.</summary>
            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 front, float crease = 1f)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                n.Normalize();
                if (Vector3.Dot(n, front) < 0f) n = -n;
                Tri(a, b, c, n, n, crease);
            }

            /// <summary>Two <see cref="Flat"/> triangles (a, b, c) + (a, c, d).</summary>
            public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 front, float crease = 1f)
            {
                Flat(a, b, c, front, crease);
                Flat(a, c, d, front, crease);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 front, Vector3 normal, float crease)
            {
                int i = m_V.Count;
                m_V.AddRange(new[] { a, b, c });
                m_N.AddRange(new[] { normal, normal, normal });
                m_B.Add(new Vector4(1, 0, 0, crease));
                m_B.Add(new Vector4(0, 1, 0, crease));
                m_B.Add(new Vector4(0, 0, 1, crease));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), front) < 0f;
                m_T.AddRange(flip ? new[] { i, i + 2, i + 1 } : new[] { i, i + 1, i + 2 });
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int i = m_V.Count;
                m_V.AddRange(new[] { a, b, c, d });
                m_N.AddRange(new[] { n, n, n, n });
                for (int j = 0; j < 4; j++) m_B.Add(Vector4.zero);
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
                m_T.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name };
                if (m_V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(m_V);
                mesh.SetNormals(m_N);
                mesh.SetUVs(1, m_B);
                mesh.subMeshCount = m_Subs.Count;
                for (int i = 0; i < m_Subs.Count; i++) mesh.SetTriangles(m_Subs[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>One large face: a jittered grid (in room-aligned cells, so neighbouring slabs line up) of triangles.</summary>
        static void FacetFace(SlabMesh b, Vector3 normal, float plane, int k, int u, int v, float hu, float hv,
            float cell, float tilt, int seed, Vector3 worldOffset, List<Rect> holes, float relief = 0f)
        {
            List<float> Lines(float half, float offset, IEnumerable<float> extra)
            {
                var list = new List<float> { -half, half };
                float start = Mathf.Ceil((offset - half) / cell) * cell;
                for (float g = start; g < offset + half - 0.05f; g += cell)
                {
                    float l = g - offset;
                    if (l > -half + 0.05f && l < half - 0.05f) list.Add(l);
                }
                var keep = new HashSet<float> { -half, half };
                foreach (float e in extra)
                    if (e > -half && e < half) { list.Add(e); keep.Add(e); }
                list.Sort();
                // Merge lines closer than 12 cm, never dropping a slab border or a hole / cut line.
                for (int i = list.Count - 1; i > 0; i--)
                {
                    if (list[i] - list[i - 1] >= 0.12f) continue;
                    if (!keep.Contains(list[i])) list.RemoveAt(i);
                    else if (!keep.Contains(list[i - 1])) list.RemoveAt(i - 1);
                }
                return list;
            }
            List<float> us = Lines(hu, worldOffset[u], holes.SelectMany(r => new[] { r.xMin, r.xMax }));
            List<float> vs = Lines(hv, worldOffset[v], holes.SelectMany(r => new[] { r.yMin, r.yMax }));
            Vector3 P(float a, float c)
            {
                Vector3 p = Vector3.zero;
                p[k] = plane;
                p[u] = a;
                p[v] = c;
                return p;
            }
            bool OnHoleLine(float x, IEnumerable<float> lines) => lines.Any(l => Mathf.Abs(l - x) < 1e-3f);
            var holeU = holes.SelectMany(r => new[] { r.xMin, r.xMax }).ToList();
            var holeV = holes.SelectMany(r => new[] { r.yMin, r.yMax }).ToList();
            var pts = new Vector3[us.Count, vs.Count];
            for (int i = 0; i < us.Count; i++)
            for (int j = 0; j < vs.Count; j++)
            {
                float a = us[i], c = vs[j];
                bool fixU = i == 0 || i == us.Count - 1 || OnHoleLine(a, holeU), fixV = j == 0 || j == vs.Count - 1 || OnHoleLine(c, holeV);
                float ja = fixU ? 0f : (Rand(seed, i, j, 1) - 0.5f) * cell * 0.5f;
                float jc = fixV ? 0f : (Rand(seed, i, j, 2) - 0.5f) * cell * 0.5f;
                pts[i, j] = P(Mathf.Clamp(a + ja, -hu, hu), Mathf.Clamp(c + jc, -hv, hv));
                if (relief > 0f && !fixU && !fixV)
                    pts[i, j] -= normal * (relief * Mathf.Lerp(0.25f, 1f, Rand(seed, i, j, 5)));   // into the slab
            }
            for (int i = 0; i + 1 < us.Count; i++)
            for (int j = 0; j + 1 < vs.Count; j++)
            {
                float cu = (us[i] + us[i + 1]) * 0.5f, cv = (vs[j] + vs[j + 1]) * 0.5f;
                if (holes.Any(r => r.Contains(new Vector2(cu, cv)))) continue;
                Vector3 p00 = pts[i, j], p10 = pts[i + 1, j], p01 = pts[i, j + 1], p11 = pts[i + 1, j + 1];
                bool diag = Rand(seed, i, j, 3) > 0.5f;
                (Vector3, Vector3, Vector3) t1 = diag ? (p00, p10, p11) : (p00, p10, p01);
                (Vector3, Vector3, Vector3) t2 = diag ? (p00, p11, p01) : (p10, p11, p01);
                int t = 0;
                foreach (var (a, c, d) in new[] { t1, t2 })
                {
                    Vector3 axis = (Axis(u) * (Rand(seed, i, j, 10 + t) - 0.5f) + Axis(v) * (Rand(seed, i, j, 20 + t) - 0.5f)).normalized;
                    float angle = Mathf.Lerp(tilt * 0.3f, tilt, Rand(seed, i, j, 30 + t));
                    Vector3 baseN = normal;
                    if (relief > 0f)
                    {
                        // Real folds: light by the facet's true normal (plus a little paper wobble).
                        baseN = Vector3.Cross(c - a, d - a).normalized;
                        if (Vector3.Dot(baseN, normal) < 0f) baseN = -baseN;
                        angle *= 0.25f;
                    }
                    Vector3 shading = Quaternion.AngleAxis(angle, axis) * baseN;
                    b.Tri(a, c, d, normal, shading, Rand(seed, i, j, 40 + t) > 0.45f ? 1f : -1f);
                    t++;
                }
            }
        }

        internal static float Rand01(int seed, int i, int j, int salt) => Rand(seed, i, j, salt);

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
