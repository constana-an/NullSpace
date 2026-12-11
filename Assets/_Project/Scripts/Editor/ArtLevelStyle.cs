using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Art style v1 (Sprint 6A, ArtBible_v0.2): Blender kit modules on SHD_Stylized_Flat, a Peach sun through the
    /// windows, Navy-violet flat shadows, shell-fixed shadowed lamp in rotatable rooms, SHD_Sky, Navy screen-space
    /// outline (volume-driven), mesh glyph signs (single-sided) and a raised EXIT plinth.
    /// Parameters: <see cref="LevelStyleSettings"/> asset <see cref="SettingsPath"/>; colours: <see cref="NullSpacePalette"/>.
    /// Generated materials (MAT_Art_*) and the volume profile are build products (not committed).
    /// </summary>
    public sealed class ArtLevelStyle : ILevelStyle, IPowerIndicatorStyle
    {
        public const string StyleName = "Art_v1";
        public const string StyleNameV2 = "Art_v2";
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/SO_LevelStyle_Art_v1.asset";
        public const string SettingsPathV2 = "Assets/_Project/ScriptableObjects/SO_LevelStyle_Art_v2.asset";
        public const string VolumeProfilePath = "Assets/Settings/ArtVolume_Profile.asset";
        public const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        public const string FlatShader = "NullSpace/SHD_Stylized_Flat";
        public const string SkyShader = "NullSpace/SHD_Sky";
        public const string MembraneOfflineShader = "NullSpace/SHD_MembraneOffline";
        /// <summary>Step 1: connected film with the partner room's through-view (MembraneThroughView, PartnerDoor mode).</summary>
        public const string MembraneViewShader = "NullSpace/SHD_MembraneView";
        public const string CablePulseShader = "NullSpace/SHD_CablePulse";
        /// <summary>Step 1: through-view cubemap edge; fills the screen at a seamless crossing, so close to screen density.</summary>
        public const int ThroughViewCubeSize = 1024;
        public const string MaterialPrefix = "MAT_Art_";
        public const string VolumeName = "ArtVolume";
        public const string SunName = "Sun";

        readonly ArtKit m_Kit = new ArtKit();
        readonly ArtMaterials m_Mats;
        readonly ArtPartRenderer m_Renderer;
        readonly LevelStyleSettings m_Settings;
        readonly string m_Name;
        readonly ArtArchitecture m_Architecture;
        readonly ArtPowerLook m_PowerLook;
        readonly LevelMood m_Mood;
        /// <summary>S11: suffix on every generated MAT_Art_* name (and the volume profile) of a level with its own mood.</summary>
        readonly string m_Suffix;
        /// <summary>Suffix used by <see cref="GetOrCreateMaterial"/>; set by the style instance that is generating.</summary>
        static string s_Suffix = "";

        /// <summary>
        /// Art_v1 (S6A, approved) or Art_v2 (S6D): the same pipeline; v2 switches on the architecture, the vista, the
        /// large skylights and the value rebalance through its own settings asset. Both write the same MAT_Art_* materials
        /// and volume profile, so one generation run uses one of them (<see cref="LevelPresentationBuilder"/> checks).
        /// </summary>
        /// <remarks>
        /// S11 W1: with a <paramref name="mood"/> (Data/Styles/LevelMoods.json) this instance styles one level with the
        /// mood's overrides on a copy of the settings; overrides that reach shader inputs (sun direction → fill / sky,
        /// warmth, ambient, outline) get their own <c>MAT_Art_*_&lt;levelId&gt;</c> materials and volume profile, so levels
        /// never share a changed material. Without a mood (or an empty one) it is exactly the shared Art style.
        /// </remarks>
        public ArtLevelStyle(bool v2 = false, LevelMood mood = null)
        {
            m_Name = v2 ? StyleNameV2 : StyleName;
            LevelStyleSettings baseline = LoadOrCreateSettings(v2 ? SettingsPathV2 : SettingsPath);
            m_Mood = mood != null && !mood.IsEmpty ? mood : null;
            m_Settings = m_Mood != null ? m_Mood.Apply(baseline) : baseline;
            m_Suffix = m_Mood != null && m_Mood.ChangesSharedAssets ? "_" + m_Mood.LevelId : "";
            s_Suffix = m_Suffix;
            m_Kit.Validate();
            m_Mats = CreateMaterials(m_Settings, m_Mood?.FilmSeeOrDefault(FilmSeeDefault) ?? FilmSeeDefault);
            m_Renderer = new ArtPartRenderer(m_Kit, m_Mats);
            m_Architecture = m_Settings.architecture ? new ArtArchitecture(m_Kit, m_Mats) : null;
            m_PowerLook = new ArtPowerLook(m_Kit, m_Mats);
            EnsureOutlineFeature();
        }

        public LevelStyleSettings Settings => m_Settings;

        public string Name => m_Name;
        public IRoomPartRenderer PartRenderer => m_Renderer;
        /// <summary>S7A: SYS-35 lamps, signs and the Signal Red power cable (see <see cref="ArtPowerLook"/>).</summary>
        public IPowerIndicatorLook PowerIndicatorLook => m_PowerLook;

        public static Vector3 TowardSun(LevelStyleSettings s) => TowardSun(s, s.sunElevation);

        public static Vector3 TowardSun(LevelStyleSettings s, float elevation)
        {
            float el = elevation * Mathf.Deg2Rad, az = s.sunAzimuthFromEast * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), -Mathf.Cos(el) * Mathf.Sin(az)).normalized;
        }

        /// <summary>The level mood this instance applies (null = shared baseline).</summary>
        public LevelMood Mood => m_Mood;

        /// <summary>
        /// Levels whose movable boxes are the crate inverted: a Navy body in a half-flat Peach edge frame (stays Peach in
        /// shade). Decision 2026-12-11 (ch1 playtest v2 §4 #2): in 1-06 the box is first seen through H's south window,
        /// lying on S's glass with its underside towards H; the usual light crate in a Navy frame read as one more lit
        /// window. A dark body with a bright outline reads as a solid object against S's light interior. Presentation
        /// only (the box is not a bake input).
        /// </summary>
        public static readonly HashSet<string> InvertedCrateLevels = new HashSet<string>(StringComparer.Ordinal) { "Level_C1M_05_Parcel" };

        public void Decorate(LevelBuildContext ctx)
        {
            s_Suffix = m_Suffix;
            LevelStyleSettings s = m_Settings;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                Transform root = ctx.Rooms[room.roomId];
                // Rooms the sun reaches through a skylight get no lamp: the sun shafts are their key light (C-6 / C-14).
                GoalLayout roomGoal = ctx.Goals.FirstOrDefault(g => g.room == room).goal;
                Rect hole = default;
                bool skylit = !room.IsRotatable && SkylightRect(room, roomGoal, out hole);
                if (room.ceiling && !skylit) AddRoomLight(root, room, s, SunEntersThroughWindows(room, s) ? s.sunRoomLampFactor : 1f);
                if (s.windowShafts) AddWindowShafts(root, room, s);
                // S10B SYS-30: an exterior cell has no walls or ceiling, so no wall relief, baseboards or room plates.
                if (!room.IsRotatable && !room.IsExterior)
                {
                    AddSkylight(root, room, roomGoal);
                    AddBaseboards(root, room);
                }
                if (!room.IsExterior)
                {
                    m_Architecture?.Build(root, room, ctx.Level.signs, skylit ? hole : (Rect?)null);
                    AddRoomPlates(root, room, ctx.Level.levelId);
                }
                // S7A: tray bars need the tray's orientation, so they are re-meshed here; an exterior cell's slab is a facade.
                ArtObjects.DecorateTrays(root, room, m_Kit, m_Mats);
                ArtObjects.FixRotatedDoorFrames(root, room, m_Kit);
                if (room.IsExterior)
                {
                    ArtObjects.BuildFacade(root, room, m_Mats);
                    ArtExteriorBuilding.TrimGatehouses(root, room, m_Mats);
                }
                Debug.Log($"[ArtLevelStyle] {ctx.Level.levelId}/{room.roomId}: {CountTriangles(root)} triangles");
            }
            // An ending goal (SYS-33) on a facade is a trigger at its edge: no EXIT pad or skylight. One on level ground
            // (ch1 finale's roof yard) gets the usual pad.
            foreach (var (goal, room, zone) in ctx.Goals)
                if (!goal.ending || GreyboxLevelStyle.GoalStandsOnFloor(ctx.Level, goal)) DecorateGoal(goal, room, zone.transform, s);

            if (ctx.Level.signs.Count > 0)
            {
                var signsRoot = new GameObject(GreyboxLevelStyle.SignsRootName).transform;
                foreach (SignLayout sign in ctx.Level.signs) BuildSign(sign, signsRoot, ctx.Level.levelId);
            }

            foreach (var (_, go) in ctx.Interactables)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Mats.Wall;
            }

            // SYS-10 / S7A: movable objects are Peach crates in a Navy edge frame (gameplay builds collider + renderer;
            // look is presentation). MovableBodyVisuals tints every sub-mesh through _BaseColor for flash / phase.
            bool inverted = InvertedCrateLevels.Contains(ctx.Level.levelId);
            Material[] crate = inverted
                ? new[]
                {
                    Flat("Crate_InvertedEdge_Peach", NullSpacePalette.Peach, s, highlight: 0.3f, emission: 0.5f, warm: false),
                    Flat("Crate_InvertedBody_Navy", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.12f), s, highlight: 0.12f, warm: false),
                }
                : new[] { m_Mats.FrameNavy, m_Mats.Crate };
            foreach (var (layout, go) in ctx.Objects)
            {
                go.GetComponent<MeshFilter>().sharedMesh = ArtObjects.Crate($"Crate_{layout.id}", band: !inverted);
                go.GetComponent<Renderer>().sharedMaterials = crate;
            }

            BuildSunAndSky(ctx.PlayerCamera);
            if (ctx.RotationPreview != null)
                ctx.RotationPreview.LineMaterial = GetOrCreateMaterial("MAT_Preview_Line", GreyboxLevelStyle.PreviewLineShader);
            ctx.Graph.MembraneSealed = m_Mats.Membrane;
            ctx.Graph.MembraneOpen = m_Mats.MembraneOpen;
            ctx.Graph.MembraneOffline = m_Mats.MembraneOffline;
            // Step 1: open films show the partner room (cubemap captured at the partner door), so a seamless crossing
            // reads as walking through a doorway rather than a cut.
            var throughView = new GameObject(MembraneThroughView.ObjectName).AddComponent<MembraneThroughView>();
            throughView.Graph = ctx.Graph;
            throughView.Mode = MembraneThroughView.CaptureMode.PartnerDoor;
            throughView.CubeSize = ThroughViewCubeSize;
            // Impossible spaces in chapter 1 (Penrose stairs): a corridor joined to itself shows itself, a few layers deep.
            if (ArtSameRoomFilms.TryGet(ctx.Level.levelId, out int sameRoomDepth))
            {
                throughView.AllowSameRoom = true;
                throughView.SameRoomDepth = sameRoomDepth;
            }
            // SYS-22: self-loop film (endless shaft). Same shader as greybox, Art palette variant.
            ctx.Graph.MembraneRecursive = GreyboxLevelStyle.ConfigureRecursiveShaft(
                GetOrCreateMaterial(MaterialPrefix + "Membrane_Recursive", GreyboxLevelStyle.RecursiveShaftShader), s.architecture);

            if (s.vista)
            {
                GameObject vista = BuildVista(ctx.Level, s);
                Debug.Log($"[ArtLevelStyle] {ctx.Level.levelId}/Vista: {CountTriangles(vista.transform)} triangles");
            }

            // S10A SYS-32: the building, floating cubes and cloud slabs round an exterior cell (contract S10A §1).
            if (ArtExteriorBuilding.HasExterior(ctx.Level))
            {
                Color ivory = NullSpacePalette.Ivory;
                Material cloudTop = Flat("Cloud_Ivory", ivory, s, emission: 1f);
                Material cloudShade = Flat("Cloud_Salmon", Color.Lerp(NullSpacePalette.Salmon, ivory, 0.45f), s, emission: 1f);
                GameObject exterior = ArtExteriorBuilding.Build(ctx.Level, m_Mats, cloudTop, cloudShade);
                if (exterior != null)
                    Debug.Log($"[ArtLevelStyle] {ctx.Level.levelId}/{ArtExteriorBuilding.RootName}: {CountTriangles(exterior.transform)} triangles (both LODs)");
            }

            // Step 2D: the level's number, wall-size, where Data/Styles/LevelNumerals.json puts it.
            ArtLevelNumeral.Build(ctx, Flat("Numeral_Dusk", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Salmon, 0.3f), s, highlight: 0.15f));

            // Polish 2026-11-19: the way on / the way back by light (Data/Styles/WayLights.json); real lights, so before the bake.
            ArtWayLights.Build(ctx, m_Mats.FrameNavy);

            // Labels a picture board replaces are hidden before the bake, so they leave no baked shadow.
            ArtDoorDiagram.HideReplaced(ctx);

            // Step 2A trial: baked indirect light for the rooms named in NULLSPACE_ART_BAKE_ROOMS (off by default).
            var solarReceivers = new List<MeshRenderer>();
            if (ArtParts.Apply(this, ctx, beforeBake: true, solarReceivers: solarReceivers) is string earlyParts)
                Debug.Log(earlyParts);
            ArtParts.ApplyLights(ctx);
            ArtBake.Apply(ctx, s, m_Mats, solarReceivers);

            // Polish 2026-11-19: picture boards that replace a door's labels (Data/Styles/DoorDiagrams.json); not a bake input.
            ArtDoorDiagram.Build(ctx, m_Kit, m_Mats);

            BuildVolume();
        }

        /// <summary>
        /// The vista. Step 2C: round an exterior building (the ending level) the blocks get distance haze towards the
        /// sky's horizon colour and <see cref="ArtEndingCity"/> adds the city floor, skyline and ground shadows; every
        /// other level's vista is unchanged (its materials are not touched).
        /// </summary>
        GameObject BuildVista(LevelLayout level, LevelStyleSettings s)
        {
            float density = m_Mood?.VistaDensityOrDefault ?? 1f;
            if (!ArtExteriorBuilding.TryPlan(level, out _)) return ArtVista.Build(level, m_Mats, density);

            Color salmon = NullSpacePalette.Salmon, violet = NullSpacePalette.NavyViolet, ivory = NullSpacePalette.Ivory;
            Material Hazed(Material mat)
            {
                mat.EnableKeyword("_DISTANCE_HAZE");
                mat.SetColor("_HazeColor", salmon);   // SHD_Sky _HorizonColor
                mat.SetVector("_HazeParams", new Vector4(ArtEndingCity.HazeStart, ArtEndingCity.HazeEnd, 1f, 0f));
                EditorUtility.SetDirty(mat);
                return mat;
            }
            Color ground = Color.Lerp(salmon, violet, 0.62f);
            var city = new ArtEndingCity.Materials
            {
                Low = Hazed(Flat("City_Low", Color.Lerp(salmon, violet, 0.18f), s, shade: 0.6f, highlight: 0.3f)),
                Plaza = Hazed(Flat("City_Plaza", Color.Lerp(salmon, violet, 0.3f), s, emission: 1f)),
                Tower = Hazed(Flat("City_Tower", salmon, s, shade: 0.5f, highlight: 0.6f)),
                TowerBand = Hazed(Flat("City_TowerBand", Color.Lerp(salmon, violet, 0.6f), s, emission: 1f)),
                Line = Hazed(Flat("City_Line", ivory, s, emission: 1f)),
                Shadow = Hazed(Flat("City_Shadow", Color.Lerp(ground, violet, 0.5f), s, emission: 1f)),
                Ground = Hazed(Flat("City_Ground", ground, s, emission: 1f)),
            };
            // Hazed copies of the vista materials for this level only (the shared ones serve every other level).
            ArtMaterials m = m_Mats;
            (Material near, Material mid, Material midBand, Material far, Material groundMat) kept = (m.VistaNear, m.VistaMid, m.VistaMidBand, m.VistaFar, m.VistaGround);
            m.VistaNear = Hazed(Flat("City_VistaNear", salmon, s, shade: 0.62f, highlight: 0.65f));
            m.VistaMid = Hazed(Flat("City_VistaMid", salmon, s, shade: 0.36f, highlight: 0.45f));
            m.VistaMidBand = Hazed(Flat("City_VistaMidBand", Color.Lerp(salmon, violet, 0.55f), s, emission: 1f));
            m.VistaFar = Hazed(Flat("City_VistaFar", Color.Lerp(salmon, violet, 0.32f), s, emission: 1f));
            m.VistaGround = city.Ground;
            try
            {
                var placed = new List<(Rect rect, float top)>();
                GameObject vista = ArtVista.Build(level, m, density, placed);
                ArtEndingCity.Build(level, vista.transform, city, TowardSun(s), placed);
                return vista;
            }
            finally
            {
                (m.VistaNear, m.VistaMid, m.VistaMidBand, m.VistaFar, m.VistaGround) = kept;
            }
        }

        /// <summary>
        /// Step 1 anti-aliasing for the Art styles: SMAA (High) as camera post AA. It smooths geometry edges and the
        /// screen-space outline alike (the outline is a per-pixel full-screen pass, so MSAA would leave it jagged and
        /// would need multisampled outline targets); no history, so no ghosting on room rotations or door fades.
        /// </summary>
        public static void ConfigureAntialiasing(UniversalAdditionalCameraData cameraData)
        {
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
        }

        /// <summary>The sun, sky, flat ambient and the camera's clear / post / AA setup (levels and the menu backdrop).</summary>
        Light BuildSunAndSky(Camera camera)
        {
            LevelStyleSettings s = m_Settings;
            // Sun: Peach, from the south-east, low: long shafts through A's east window (C-6 / C-13).
            var sunGo = new GameObject(SunName);
            sunGo.transform.rotation = Quaternion.LookRotation(-TowardSun(s), Vector3.up);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.5f);
            sun.intensity = s.sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            var sunData = sun.GetUniversalAdditionalLightData();
            sunData.usePipelineSettings = false;
            // Small biases: walls are 25 cm thick and meet at butt joints, large normal bias leaks light along corners.
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.05f;

            Material sky = GetOrCreateMaterial(MaterialPrefix + "Sky", SkyShader);
            sky.SetVector("_SunDirection", TowardSun(s));
            sky.SetColor("_ZenithColor", NullSpacePalette.Peach);
            sky.SetColor("_HorizonColor", NullSpacePalette.Salmon);
            sky.SetColor("_GroundColor", NullSpacePalette.Navy);
            sky.SetColor("_SunColor", NullSpacePalette.Ivory);
            sky.SetColor("_CloudColorA", NullSpacePalette.Ivory);
            sky.SetColor("_CloudColorB", Color.Lerp(NullSpacePalette.Salmon, NullSpacePalette.Navy, 0.18f));
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ShadowTarget(s);
            RenderSettings.fog = false;

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = NullSpacePalette.Peach;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            ConfigureAntialiasing(cameraData);
            return sun;
        }

        /// <summary>The global Art volume (tonemapping off, vignette, outline).</summary>
        GameObject BuildVolume()
        {
            LevelStyleSettings s = m_Settings;
            var volumeGo = new GameObject(VolumeName);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = CreateVolumeProfile(s, m_Suffix);
            return volumeGo;
        }

        /// <summary>
        /// Step 1 menu backdrop: a dusk-mauve painted feature wall (Navy pulled 30 % towards Salmon) behind the menu column,
        /// dark enough for Ivory text without a scrim; banded like every other Art surface.
        /// </summary>
        public Material FeatureWall() =>
            Flat("Wall_Feature_Dusk", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Salmon, 0.3f), m_Settings, highlight: 0.15f);

        /// <summary>Step 2 leftovers: the feature wall's inlaid panels (two close dusk tones) and its thin Peach light line.</summary>
        public Material FeaturePanel(bool light) =>
            Flat(light ? "Wall_Feature_PanelLight" : "Wall_Feature_PanelDark",
                Color.Lerp(NullSpacePalette.NavyViolet, NullSpacePalette.Salmon, light ? 0.3f : 0.17f), m_Settings, emission: 1f);

        public Material FeatureGlow() => Flat("Wall_Feature_Glow", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.2f), m_Settings, emission: 1f);

        /// <summary>
        /// Step 1 main-menu backdrop (<see cref="ArtMenuBackdrop"/>): the per-room dressing of <see cref="Decorate"/> that
        /// needs no gameplay context (skylight, baseboards, architecture, plates, rotated frames), then sun, sky, camera
        /// and volume, and optionally the exterior vista. No lamps or window shafts: the menu must stay cheap.
        /// </summary>
        /// <param name="parent">Receives the sun, the vista and the volume (the menu scene's backdrop root).</param>
        public void DecorateBackdrop(LevelLayout level, Func<string, Transform> roomRoot, Camera camera, bool vista, Transform parent)
        {
            s_Suffix = m_Suffix;
            foreach (RoomLayout room in level.rooms)
            {
                Transform root = roomRoot(room.roomId);
                Rect hole = default;
                bool skylit = !room.IsRotatable && SkylightRect(room, null, out hole);
                if (!room.IsRotatable)
                {
                    AddSkylight(root, room, null);
                    AddBaseboards(root, room);
                }
                m_Architecture?.Build(root, room, level.signs, skylit ? hole : (Rect?)null);
                AddRoomPlates(root, room, level.levelId);
                ArtObjects.FixRotatedDoorFrames(root, room, m_Kit);
            }
            BuildSunAndSky(camera).transform.SetParent(parent, true);
            if (vista && m_Settings.vista) BuildVista(level, m_Settings).transform.SetParent(parent, true);
            BuildVolume().transform.SetParent(parent, true);
        }

        // ------------------------------------------------------------------------------------------ lights

        static Vector3 Outward(WallSide side) =>
            side == WallSide.East ? Vector3.right : side == WallSide.West ? Vector3.left
            : side == WallSide.North ? Vector3.forward : Vector3.back;

        /// <summary>
        /// The sun's way into a room: a shadowed Peach spot just outside every sun-facing window, aimed in through it,
        /// so the frame and glazing bars throw long stripes across the floor and the far wall (C-6). A real directional
        /// shaft cannot do it here: rooms sit a couple of metres apart and the deep frames cut a low sun to a sliver.
        /// </summary>
        static void AddWindowShafts(Transform roomRoot, RoomLayout room, LevelStyleSettings s)
        {
            Vector3 toSun = TowardSun(s);
            foreach (WindowLayout w in room.windows)
            {
                Vector3 outward = Outward(w.Side);
                if (Vector3.Dot(outward, toSun) <= 0.1f) continue;
                Vector3 tangent = Mathf.Abs(outward.x) > 0.5f ? Vector3.forward : Vector3.right;
                Vector3 centre = outward * ((Mathf.Abs(outward.x) > 0.5f ? room.size.x : room.size.z) * 0.5f + room.wallThickness * 0.5f)
                                 + tangent * w.offset + Vector3.up * (w.elevation + w.height * 0.5f);
                // Towards the "sun" as seen from the window: up by shaftElevation, swung towards the real sun's side.
                Vector3 side = Vector3.Dot(toSun, tangent) >= 0f ? tangent : -tangent;
                float el = s.shaftElevation * Mathf.Deg2Rad, az = s.shaftAzimuth * Mathf.Deg2Rad;
                Vector3 dir = (outward * Mathf.Cos(az) + side * Mathf.Sin(az)) * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el);
                var go = new GameObject($"WindowShaft_{w.Side}_{w.offset:0.##}");
                go.transform.SetParent(roomRoot, false);
                go.transform.localPosition = centre + dir.normalized * s.shaftDistance;
                go.transform.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.color = Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.35f);
                light.intensity = s.shaftIntensity;
                light.range = Mathf.Max(room.size.x, room.size.z) * 1.6f;
                light.spotAngle = 110f;
                light.innerSpotAngle = 95f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 1f;
                var data = light.GetUniversalAdditionalLightData();
                data.usePipelineSettings = false;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.05f;
                light.shadowNearPlane = 0.2f;
            }
        }

        static bool SunEntersThroughWindows(RoomLayout room, LevelStyleSettings s)
        {
            Vector3 toSun = TowardSun(s);
            foreach (WindowLayout w in room.windows)
            {
                Vector3 outward = w.Side == WallSide.East ? Vector3.right : w.Side == WallSide.West ? Vector3.left
                    : w.Side == WallSide.North ? Vector3.forward : Vector3.back;
                if (Vector3.Dot(outward, toSun) > 0.1f) return true;
            }
            return false;
        }

        /// <summary>
        /// A wide spot just under the ceiling pointing at the floor (the room's "lamp"): floor and lower walls catch the
        /// mid band, ceilings and upper walls stay in the Navy shadow band. In rotatable rooms it hangs under the shell's
        /// lamp and casts shadows, so after a turn the light (and every shadow) comes from the side — itself a cue to
        /// where the room went (v1.1 §4.3). Real-time only: shells move (§1.7).
        /// </summary>
        static void AddRoomLight(Transform roomRoot, RoomLayout room, LevelStyleSettings s, float factor)
        {
            var go = new GameObject("RoomLight");
            go.transform.SetParent(roomRoot, false);
            go.transform.localPosition = Vector3.up * (room.size.y - (room.IsRotatable ? 0.12f : 0.05f));
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.6f);
            light.spotAngle = s.lampSpotAngle;
            light.innerSpotAngle = s.lampSpotAngle - 30f;
            light.range = room.size.y * 2.2f;
            light.intensity = (room.IsRotatable ? s.rotatingLampIntensity : s.roomLampIntensity) * factor;
            if (room.IsRotatable)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 1f;
                var data = light.GetUniversalAdditionalLightData();
                data.usePipelineSettings = false;
                light.shadowBias = 0.04f;
                light.shadowNormalBias = 0.3f;
                light.shadowNearPlane = 0.1f;
            }
            else
            {
                light.shadows = LightShadows.None;
            }
        }

        // ------------------------------------------------------------------------------------------ architecture

        const float BeamWidth = 0.12f;
        const float SkylightEdgeMargin = 2f;

        /// <summary>
        /// Visual skylight (C-6 / C-7 glass roof): an opening in the ceiling's mesh with Navy beams every metre and a
        /// glass pane, so the real sun throws beam-striped shafts onto the floor and walls. Over the goal in the exit
        /// room (the "天窗" of v1.1 §4.3), otherwise a 2 m strip along the long axis of rooms at least 8 m long.
        /// The ceiling collider is untouched (nobody can reach a 4 m ceiling; gaze rays use colliders, not meshes).
        /// </summary>
        bool SkylightRect(RoomLayout room, GoalLayout goal, out Rect hole)
        {
            hole = default;
            if (!room.ceiling || room.IsRotatable || room.doors.Any(d => d.Side == WallSide.Ceiling)) return false;
            if (m_Settings.largeSkylights)
            {
                // Art_v2: a coffered glass roof over most of the ceiling (C-6), edges on the 0.5 m grid.
                float Margin(float span) => m_Settings.skylightMargin + (span > 6.01f ? 0.5f : 0f);
                float hx = room.size.x * 0.5f - Margin(room.size.x), hz = room.size.z * 0.5f - Margin(room.size.z);
                if (hx < 0.75f || hz < 0.75f) return false;
                // S11 skylightScale: area × scale (each side × √scale), on the 0.5 m grid, ≥ 0.5 m from the walls.
                float k = Mathf.Sqrt(m_Mood?.SkylightScaleOrDefault ?? 1f);
                if (!Mathf.Approximately(k, 1f))
                {
                    float Snap(float h, float span) => Mathf.Clamp(Mathf.Round(h * k * 2f) * 0.5f, 0.75f, span * 0.5f - 0.5f);
                    hx = Snap(hx, room.size.x);
                    hz = Snap(hz, room.size.z);
                }
                hole = Rect.MinMaxRect(-hx, -hz, hx, hz);
                return true;
            }
            if (goal != null)
                hole = new Rect(goal.center.x - goal.size.x * 0.5f, goal.center.z - goal.size.z * 0.5f, goal.size.x, goal.size.z);
            else if (room.size.z >= 8f && room.size.z >= room.size.x)
                hole = Rect.MinMaxRect(-1f, -(room.size.z * 0.5f - SkylightEdgeMargin), 1f, room.size.z * 0.5f - SkylightEdgeMargin);
            else if (room.size.x >= 8f)
                hole = Rect.MinMaxRect(-(room.size.x * 0.5f - SkylightEdgeMargin), -1f, room.size.x * 0.5f - SkylightEdgeMargin, 1f);
            else return false;
            return true;
        }

        void AddSkylight(Transform roomRoot, RoomLayout room, GoalLayout goal)
        {
            if (!SkylightRect(room, goal, out Rect hole)) return;

            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Transform ceiling = geometry.Find("Ceiling");
            if (ceiling == null) return;
            BoxSpec box = GreyboxRoomSolver.SolveBoxes(room).First(b => b.Name == "Ceiling");
            ceiling.GetComponent<MeshFilter>().sharedMesh = m_Renderer.BuildSlabWithHoles(box, new[] { hole });

            float t = room.wallThickness, y0 = room.size.y, y1 = room.size.y + t;
            var b = new PartMeshBuilder();
            if (m_Settings.largeSkylights)
            {
                // Coffers: main beams on the 2 m grid, glazing bars on the odd metres, both ways (C-6 / C-7).
                // Shallow bars at the top of the slab: they draw the grid without eating the sun patches.
                const float barDepth = 0.12f;
                float yc = y1 - barDepth * 0.5f;
                float Bar(float at) => Mathf.Approximately(Mathf.Repeat(at, 2f), 0f) ? 0.16f : 0.06f;
                for (float x = Mathf.Ceil(hole.xMin + 0.25f); x < hole.xMax - 0.24f; x += 1f)
                    b.Box(new Vector3(x, yc, hole.center.y), new Vector3(Bar(x), barDepth, hole.height));
                for (float z = Mathf.Ceil(hole.yMin + 0.25f); z < hole.yMax - 0.24f; z += 1f)
                    b.Box(new Vector3(hole.center.x, yc - 0.002f, z), new Vector3(hole.width, barDepth - 0.004f, Bar(z)));
            }
            bool alongZ = hole.height >= hole.width;
            float length = alongZ ? hole.height : hole.width, span = alongZ ? hole.width : hole.height;
            // Cross beams every metre, one spine along the length, a reveal lining the opening.
            if (!m_Settings.largeSkylights)
            {
                for (float d = Mathf.Ceil((alongZ ? hole.yMin : hole.xMin) + 0.5f); d < (alongZ ? hole.yMax : hole.xMax) - 0.01f; d += 1f)
                {
                    Vector3 c = alongZ ? new Vector3(hole.center.x, (y0 + y1) * 0.5f, d) : new Vector3(d, (y0 + y1) * 0.5f, hole.center.y);
                    b.Box(c, alongZ ? new Vector3(span, t, BeamWidth) : new Vector3(BeamWidth, t, span));
                }
                b.Box(new Vector3(hole.center.x, (y0 + y1) * 0.5f, hole.center.y),
                    alongZ ? new Vector3(BeamWidth * 0.6f, t, length) : new Vector3(length, t, BeamWidth * 0.6f));
            }
            float r = 0.06f;
            b.Box(new Vector3(hole.xMin + r * 0.5f, (y0 + y1) * 0.5f, hole.center.y), new Vector3(r, t, hole.height));
            b.Box(new Vector3(hole.xMax - r * 0.5f, (y0 + y1) * 0.5f, hole.center.y), new Vector3(r, t, hole.height));
            b.Box(new Vector3(hole.center.x, (y0 + y1) * 0.5f, hole.yMin + r * 0.5f), new Vector3(hole.width, t, r));
            b.Box(new Vector3(hole.center.x, (y0 + y1) * 0.5f, hole.yMax - r * 0.5f), new Vector3(hole.width, t, r));
            b.Box(new Vector3(hole.center.x, y1 - 0.02f, hole.center.y), new Vector3(hole.width, 0.02f, hole.height), 1);

            var go = new GameObject("Skylight");
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"Skylight_{room.roomId}");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { m_Mats.FrameNavy, m_Mats.Glass };
        }

        /// <summary>Navy skirting (踢脚, plan §4.2) along the foot of every wall segment that reaches the floor.</summary>
        void AddBaseboards(Transform roomRoot, RoomLayout room)
        {
            const float height = 0.12f, proud = 0.02f;
            var b = new PartMeshBuilder();
            float hx = room.size.x * 0.5f, hz = room.size.z * 0.5f;
            foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room))
            {
                if (box.Part != GreyboxPart.Wall || Mathf.Abs(box.Center.y - box.Size.y * 0.5f) > 1e-3f) continue;
                bool normalX = box.Size.x < box.Size.z;
                Vector3 c = box.Center;
                if (normalX)
                {
                    float x = c.x > 0f ? hx - proud * 0.5f : -hx + proud * 0.5f;
                    float z0 = Mathf.Max(c.z - box.Size.z * 0.5f, -hz), z1 = Mathf.Min(c.z + box.Size.z * 0.5f, hz);
                    if (z1 - z0 > 0.01f) b.Box(new Vector3(x, height * 0.5f, (z0 + z1) * 0.5f), new Vector3(proud, height, z1 - z0));
                }
                else
                {
                    float z = c.z > 0f ? hz - proud * 0.5f : -hz + proud * 0.5f;
                    float x0 = Mathf.Max(c.x - box.Size.x * 0.5f, -hx), x1 = Mathf.Min(c.x + box.Size.x * 0.5f, hx);
                    if (x1 - x0 > 0.01f) b.Box(new Vector3((x0 + x1) * 0.5f, height * 0.5f, z), new Vector3(x1 - x0, height, proud));
                }
            }
            var go = new GameObject("Baseboards");
            go.transform.SetParent(roomRoot.Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"Baseboards_{room.roomId}");
            go.AddComponent<MeshRenderer>().sharedMaterial = m_Mats.FrameNavy;
        }

        /// <summary>v1.1 §4.3: the EXIT plinth (raised Navy base, glowing Peach top, Navy glyphs) and the skylight.</summary>
        void DecorateGoal(GoalLayout goal, RoomLayout room, Transform zone, LevelStyleSettings s)
        {
            var pad = new GameObject("ExitPad"); // a plinth for the eye; no collider (the goal is a trigger volume)
            pad.transform.SetParent(zone, false);
            var b = new PartMeshBuilder();
            b.Add(m_Kit.Get("SM_ExitPlinth"), Vector3.zero, AxisMap.Fitted(Vector3.right, goal.size.x, 0.2f),
                AxisMap.Raw(Vector3.up), AxisMap.Fitted(Vector3.forward, goal.size.z, 0.2f));
            pad.AddComponent<MeshFilter>().sharedMesh = b.Bake("ExitPad");
            var padRenderer = pad.AddComponent<MeshRenderer>();
            padRenderer.sharedMaterials = new[] { m_Mats.FrameNavy, m_Mats.ExitGlow };
            padRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Lying on the plinth, upright for someone entering C through C_01 on its east wall, facing west.
            var label = new GameObject("ExitLabel");
            label.transform.SetParent(zone, false);
            var lb = new PartMeshBuilder();
            float top = m_Kit.Get("SM_ExitPlinth").Bounds.max.y + 0.002f;
            GlyphText.Add(lb, m_Kit, "EXIT", Vector3.up * top, Vector3.forward, Vector3.left, Vector3.up, 0.42f);
            label.AddComponent<MeshFilter>().sharedMesh = lb.Bake("ExitLabel");
            var labelRenderer = label.AddComponent<MeshRenderer>();
            labelRenderer.sharedMaterial = m_Mats.SignPlate;
            labelRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var skylight = new GameObject("Skylight");
            skylight.transform.SetParent(zone, false);
            skylight.transform.localPosition = Vector3.up * (room.size.y - 0.05f);
            skylight.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = skylight.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = NullSpacePalette.Peach;
            light.intensity = s.skylightIntensity;
            light.range = room.size.y * 2.5f;
            light.spotAngle = 62f;
            light.innerSpotAngle = 50f;
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------------------------------ signs

        /// <summary>Mesh-glyph sign: Navy plate, Ivory letters, readable by a viewer looking along the sign's +Z.</summary>
        void BuildSign(SignLayout sign, Transform parent, string levelId)
        {
            if (!GlyphText.Supports(m_Kit, sign.text))
            {
                // The glyph kit is A-Z, 0-9 and - < > / [ ] . (line breaks stack lines). Anything else (CJK) keeps the
                // greybox TextMesh sign instead of failing the whole generation.
                Debug.LogWarning($"[ArtLevelStyle] sign '{sign.text.Replace("\n", " ")}' has characters the glyph kit lacks; greybox lettering used.");
                GreyboxLevelStyle.BuildSign(sign, parent);
                return;
            }
            var go = new GameObject(SignObjectName(sign.text));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(sign.position, Quaternion.Euler(0f, sign.yawDegrees, 0f));
            if (levelId != "Level_C1M_A2_BoxOnly" || !TryBuildChapterPlate(go, sign.text, sign.letterHeight, levelId))
                BuildPlate(go, sign.text, sign.letterHeight);
        }

        /// <summary>
        /// Name of a mesh-glyph sign: spaces, slashes and line breaks become underscores so Transform.Find paths stay
        /// valid. LevelC2APlayTests mirrors this rule.
        /// </summary>
        public static string SignObjectName(string text) =>
            "Sign_" + text.Replace(' ', '_').Replace('/', '_').Replace('\n', '_');

        void BuildPlate(GameObject go, string text, float letterHeight)
        {
            var b = new PartMeshBuilder();
            float margin = letterHeight * 0.7f;
            float w = GlyphText.Width(text, letterHeight) + 2f * margin, h = GlyphText.Height(text, letterHeight) + 2f * margin;
            ArtKit.Module plate = m_Kit.Get("SM_SignPlate");
            // Plate front (+Z of the module) faces the viewer at local -Z; plate back stays at local z >= 0.
            b.Add(plate, Vector3.back * -0.0f, AxisMap.Fitted(Vector3.right, w, 0.01f), AxisMap.Fitted(Vector3.up, h, 0.01f),
                AxisMap.Raw(Vector3.back));
            GlyphText.Add(b, m_Kit, text, Vector3.back * (plate.Bounds.max.z + 0.002f), Vector3.right, Vector3.up,
                Vector3.back, letterHeight, 1);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(go.name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { m_Mats.SignPlate, m_Mats.SignLetters };
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Room-ID plate ("A-01") above every wall door, inside, readable from the room (Issue #5).</summary>
        void AddRoomPlates(Transform roomRoot, RoomLayout room, string levelId)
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
                // Socket: origin = sill centre on the wall's centre plane, forward = out of the room.
                Vector3 inward = -(socket.localRotation * Vector3.forward);
                float standOff = m_Architecture != null && !room.IsRotatable ? ArtArchitecture.PlateStandOff : 0f;
                Vector3 pos = socket.localPosition + Vector3.up * (door.height + door.frameThickness + 0.45f)
                              + inward * (room.wallThickness * 0.5f + 0.012f + standOff);
                float spaceAbove = room.size.y - (door.height + door.frameThickness);
                if (spaceAbove < 0.75f) pos.y = door.height * 0.5f; // no room above: beside the door instead
                // The nameplate keeps only its "→ partner" line: on the plate's row just right of it (upright doors), or
                // above it (or below it when the plate is beside) for doors turned on their side.
                const float letters = 0.22f;
                float plateHalf = GlyphText.Width(text, letters) * 0.5f + letters * 0.7f;
                if (door.LocalUp == Vector3.up)
                    NameplateDecor.ShowLinkBeside(socket, plateHalf + 0.08f, pos.y - socket.localPosition.y, standOff);
                else
                    NameplateDecor.ShowLinkOnly(socket, spaceAbove < 0.75f ? door.height * 0.5f - 0.45f
                        : door.height + door.frameThickness + 0.45f + 0.5f, standOff);
                // The greybox gate lettering stands off with the plates, or the raised door surround hides it.
                Transform gate = socket.Find(GreyboxRoomBuilder.GateSignName);
                if (gate != null) gate.localPosition += Vector3.back * standOff;
                // Plate +Z = away from the viewer (into the wall): viewer looks along +Z, i.e. outwards.
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
                if (!TryBuildChapterPlate(go, text, letters, levelId)) BuildPlate(go, text, letters);
            }
        }

        // Keep the existing glyph mesh, letter size and plate envelope. Only replace the sign face.
        bool TryBuildChapterPlate(GameObject go, string text, float letters, string levelId)
        {
            if (Name != StyleNameV2 || Environment.GetEnvironmentVariable("NULLSPACE_CHAPTER_PLATES_OFF") == "1")
                return false;
            bool logistics = levelId == "Level_C1M_05_Parcel"; // was Level_C2_T1_Parcel (replaced by 1-05 in the chapter table)
            bool stairs = levelId == "Level_C1M_A2_BoxOnly" && text.Length == 2 && text[1] == 'F' && text[0] >= '1' && text[0] <= '4';
            if (!logistics && !stairs && levelId != "Level_01_Entry") return false;
            string modelName = logistics ? "SM_NSW_C2_PressedUtilityPlate" : "SM_NSW_C1_ArchitecturalPlate";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(stairs ? "ImpossibleTrailerKit/SM_TR_PenroseFloorPlaque" : "WayfindingAndArtV2/" + modelName));
            var source = asset != null ? asset.GetComponentInChildren<MeshFilter>(true) : null;
            var renderer = source != null ? source.GetComponent<MeshRenderer>() : null;
            if (source == null || source.sharedMesh == null || renderer == null) return false;
            Bounds m = source.sharedMesh.bounds;
            var old = m_Kit.Get("SM_SignPlate");
            float d = old.Bounds.max.z;
            if (m.size.x <= .01f || m.size.y <= .01f || m.size.z <= .001f || d <= .001f) return false;
            float margin = letters * .7f;
            var size = new Vector3(GlyphText.Width(text, letters) + 2f*margin,
                                   GlyphText.Height(text, letters) + 2f*margin, d);
            Vector3 scale = new Vector3(size.x/m.size.x, size.y/m.size.y, size.z/m.size.z);
            var face = new GameObject("ChapterPlateFace");
            face.transform.SetParent(go.transform,false);
            face.transform.localScale = scale;
            face.transform.localPosition = new Vector3(-m.center.x*scale.x,-m.center.y*scale.y,-d-m.min.z*scale.z);
            face.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var fr=face.AddComponent<MeshRenderer>();
            fr.shadowCastingMode=ShadowCastingMode.Off;
            fr.sharedMaterials=renderer.sharedMaterials.Select(m0=>{
                string n=m0!=null?m0.name:"";
                string hex = (n.Contains("Ivory") || n.Contains("Enamel")) ? "#E5D8C6" :
                             n.Contains("Bronze") ? "#8C6344" :
                             n.Contains("Iron") ? "#505263" :
                             n.Contains("WarmConcrete") ? "#AD9A94" : "#242B42";
                ColorUtility.TryParseHtmlString(hex,out Color tint);
                return PartMaterial("ChapterPlate_"+n,tint,true);
            }).ToArray();
            var b=new PartMeshBuilder();
            GlyphText.Add(b,m_Kit,text,Vector3.back*(d+.002f),Vector3.right,Vector3.up,Vector3.back,letters,0);
            go.AddComponent<MeshFilter>().sharedMesh=b.Bake(go.name);
            var r=go.AddComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.sharedMaterial=logistics ? m_Mats.SignLetters : PartMaterial("C1PlaqueInk", NullSpacePalette.Navy, true);
            return true;
        }

        /// <summary>翼 A 的通行字牌沿用原规则和原视线，只换为本章的网格字牌。</summary>
        internal void DressC1F1Access(Transform root)
        {
            var sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
            if (sockets == null) return;
            foreach (Transform socket in sockets)
            {
                Transform gate = socket.Find(GreyboxRoomBuilder.GateSignName);
                TextMesh marker = gate != null ? gate.GetComponent<TextMesh>() : null;
                if (marker == null || !GlyphText.Supports(m_Kit, marker.text)) continue;
                var label = new GameObject("C1F1AccessPlate");
                label.transform.SetParent(gate, false);
                BuildPlate(label, marker.text, .19f);
                marker.GetComponent<Renderer>().enabled = false;
            }
        }

        static int CountTriangles(Transform root) =>
            root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Sum(f => (int)Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i)) / 3);

        // ------------------------------------------------------------------------------------------ materials

        public static Vector3 FillDirection(LevelStyleSettings s)
        {
            Vector3 h = TowardSun(s);
            h.y = 0f;
            return (h.normalized + Vector3.up * s.fillUp).normalized;
        }

        public static Color ShadowTarget(LevelStyleSettings s) =>
            Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.NavyViolet, s.shadowViolet);

        static float Or(float v, float fallback) => v >= 0f ? v : fallback;

        static ArtMaterials CreateMaterials(LevelStyleSettings s, float filmSee)
        {
            Color ivory = NullSpacePalette.Ivory, navy = NullSpacePalette.Navy;
            Color glow = Color.Lerp(NullSpacePalette.Peach, ivory, 0.55f);
            var m = new ArtMaterials
            {
                Floor = Flat("Floor_Salmon", Color.Lerp(NullSpacePalette.Salmon, ivory, s.floorIvory), s, shade: s.floorShadowAmount,
                    highlight: Or(s.floorHighlightAmount, -1f), ambientUp: Or(s.floorAmbient, -1f), warmHigh: Or(s.floorWarmHigh, -1f),
                    warmShade: s.floorWarmShade),
                Wall = Flat("Wall_Ivory", ivory, s, shade: Or(s.wallShadowAmount, -1f), warmMid: Or(s.wallWarmMid, -1f), warmShade: s.wallWarmShade),
                Ceiling = Flat("Ceiling_Ivory", Color.Lerp(ivory, navy, s.ceilingDarken), s, shade: Or(s.ceilingShadowAmount, -1f), warmShade: s.ceilingWarmShade),
                Exterior = Flat("Exterior_Peach", Color.Lerp(NullSpacePalette.Peach, ivory, 0.6f), s, ambient: s.exteriorAmbient),
                FrameRed = Flat("Frame_SignalRed", NullSpacePalette.SignalRed, s, highlight: 0.2f, shade: s.interactiveShadowAmount, warm: false),
                FrameNavy = Flat("Frame_Navy", navy, s, highlight: 0.12f, warm: false),
                Membrane = Flat("Membrane_Sealed", NullSpacePalette.Membrane, s),
                MembraneOpen = MembraneView(Color.Lerp(NullSpacePalette.Peach, ivory, 0.4f), filmSee),
                MembraneOffline = GetOrCreateMaterial(MaterialPrefix + "Membrane_Offline", MembraneOfflineShader),
                Band = Flat("Band_Ivory", ivory, s),
                BandLine = Flat("BandLine_Navy", navy, s, highlight: 0.12f, warm: false),
                AxisDisc = Flat("AxisDisc_SignalRed", NullSpacePalette.SignalRed, s, highlight: 0.2f, shade: s.interactiveShadowAmount, warm: false),
                LampHousing = Flat("Lamp_Navy", navy, s, highlight: 0.12f, warm: false),
                LampGlow = Flat("Lamp_Glow", ivory, s, emission: 1f),
                ExitGlow = Flat("Exit_Glow", glow, s, emission: 1f),
                SignPlate = Flat("Sign_Navy", navy, s, emission: 1f),
                SignLetters = Flat("Sign_Letters", ivory, s, emission: 1f),
                Glass = GetOrCreateMaterial(MaterialPrefix + "Glass", GreyboxLevelStyle.GlassShader),
                // S7A parts (ArtBible §11).
                Crate = Flat("Crate_Peach", Color.Lerp(NullSpacePalette.Peach, ivory, 0.25f), s),
                PlatePad = Flat("Plate_Peach", NullSpacePalette.Peach, s, highlight: 0.3f, emission: 0.5f), // half flat: stays Peach in shade
                PowerLampOn = Flat("PowerLamp_On", NullSpacePalette.Peach, s, emission: 1f),
                PowerLampOff = Flat("PowerLamp_Off", Color.Lerp(navy, ivory, 0.35f), s, emission: 1f),
                PowerCable = Flat("PowerCable_SignalRed", NullSpacePalette.SignalRed, s, highlight: 0.2f, shade: s.interactiveShadowAmount, warm: false),
                PathGlow = Flat("Path_Glow", NullSpacePalette.Peach, s, emission: 1f),
                FacadeWindow = Flat("Facade_Window", Color.Lerp(navy, NullSpacePalette.Peach, 0.45f), s, highlight: 0.35f, warm: false),
            };
            // Step 2D: powered-cable overlay, Peach towards Ivory (additive on the Signal Red cable).
            m.PowerCablePulse = GetOrCreateMaterial(MaterialPrefix + "PowerCable_Pulse", CablePulseShader);
            m.PowerCablePulse.SetColor("_BaseColor", Color.Lerp(NullSpacePalette.Peach, ivory, 0.35f));
            m.PowerCablePulse.SetFloat("_Spacing", 1.6f);
            m.PowerCablePulse.SetFloat("_Length", 0.22f);
            m.PowerCablePulse.SetFloat("_Speed", 1.2f);
            m.PowerCablePulse.SetFloat("_Strength", 0.9f);
            m.PowerCablePulse.SetFloat("_Rest", 0.12f);
            EditorUtility.SetDirty(m.PowerCablePulse);
            // S7A offline film: dark Navy, Navy→Ivory hatching, a rim in the sealed-film grey (all palette ramps).
            m.MembraneOffline.SetColor("_BaseColor", navy);
            m.MembraneOffline.SetColor("_StripeColor", Color.Lerp(navy, ivory, 0.16f));
            m.MembraneOffline.SetColor("_RimColor", NullSpacePalette.Membrane);
            EditorUtility.SetDirty(m.MembraneOffline);
            if (s.vista)
            {
                Color salmon = NullSpacePalette.Salmon, violet = NullSpacePalette.NavyViolet;
                // Pure Salmon bases keep every derived band on a palette ramp (S3 audit); the mid ring's softer shadow is the
                // aerial perspective.
                m.VistaNear = Flat("Vista_Near", salmon, s, shade: 0.62f, highlight: 0.65f);
                m.VistaMid = Flat("Vista_Mid", salmon, s, shade: 0.36f, highlight: 0.45f);
                m.VistaMidBand = Flat("Vista_MidBand", Color.Lerp(salmon, violet, 0.55f), s, emission: 1f);
                m.VistaFar = Flat("Vista_Far", Color.Lerp(salmon, violet, 0.32f), s, emission: 1f);
                m.VistaGround = Flat("Vista_Ground", Color.Lerp(salmon, violet, 0.62f), s, emission: 1f);
            }
            m.Glass.SetColor("_BaseColor", new Color(ivory.r, ivory.g, ivory.b, 0.06f));
            m.Glass.SetColor("_RimColor", new Color(ivory.r, ivory.g, ivory.b, 0.35f));
            m.Glass.SetColor("_StreakColor", new Color(ivory.r, ivory.g, ivory.b, 0.38f));
            m.Glass.SetVector("_StreakParams", new Vector4(0.9f, 0.09f, 0.14f, -0.35f));
            if (s.architecture)
            {
                // Art_v2: warm glass (Peach tint, Peach→Ivory rim), so a view through two panes stays warm, not grey.
                Color peach = NullSpacePalette.Peach, rim = Color.Lerp(peach, ivory, 0.5f);
                m.Glass.SetColor("_BaseColor", new Color(peach.r, peach.g, peach.b, 0.05f));
                m.Glass.SetColor("_RimColor", new Color(rim.r, rim.g, rim.b, 0.28f));
                m.Glass.SetColor("_StreakColor", new Color(ivory.r, ivory.g, ivory.b, 0.32f));
            }
            EditorUtility.SetDirty(m.Glass);
            return m;
        }

        /// <summary>
        /// Step 1: the connected film (SHD_MembraneView). Without a through-view (cube not captured yet) it is the old
        /// glowing open film in <paramref name="film"/>; with one, the partner room under a Peach tint and a glowing Peach
        /// edge at a distance, clear within 1.6 m so a seamless crossing matches the room behind it.
        /// </summary>
        /// <summary>The open film's see-through at a distance unless the level's mood says otherwise (LevelMoods filmSee).</summary>
        public const float FilmSeeDefault = 0.72f;

        static Material MembraneView(Color film, float see)
        {
            Material mat = GetOrCreateMaterial(MaterialPrefix + "Membrane_Open", MembraneViewShader);
            mat.SetColor("_BaseColor", film);
            mat.SetColor("_EdgeColor", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.25f));
            mat.SetFloat("_See", see);
            mat.SetFloat("_Tint", 0.3f);
            mat.SetFloat("_ClearNear", 1.6f);
            mat.SetFloat("_ClearFar", 4.5f);
            mat.SetFloat("_EdgeGlow", 1.6f);
            mat.SetFloat("_EdgeWidth", 0.06f);
            mat.SetFloat("_Sheen", 0.25f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Palette ramp step: mixes in sRGB (display colours), like the shader.</summary>
        public static Color MixPerceptual(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>A SHD_Stylized_Flat material; shadow = palette colour pulled towards the shadow target.</summary>
        /// <summary>A hand-made part's slot (ArtParts.cs) in this style's flat look: the authored colour, the level's
        /// shading settings; emissive slots stay flat (lenses, lamps).</summary>
        internal Material PartMaterial(string slot, Color color, bool emissive, Texture2D detail = null, float shade = -1f)
        {
            // Detail is opt-in; all existing Art_v2 materials retain the original shader variant.
            string suffix = detail != null ? "_" + detail.name : "";
            if (shade >= 0f) suffix += "_Sh" + Mathf.RoundToInt(shade * 1000f);
            Material mat = Flat($"Part_{slot}_{ColorUtility.ToHtmlStringRGB(color)}{suffix}", color, m_Settings,
                emission: emissive ? 1f : 0f, shade: shade);
            if (detail != null)
            {
                mat.SetTexture("_PartDetailTex", detail);
                mat.EnableKeyword("_PART_DETAIL");
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        internal Material ClearPartGlass()
        {
            var mat = GetOrCreateMaterial(MaterialPrefix + "Glass_ClearArtPart", m_Mats.Glass.shader.name);
            mat.CopyPropertiesFromMaterial(m_Mats.Glass);
            Color tint = mat.GetColor("_BaseColor"), rim = mat.GetColor("_RimColor"), streak = mat.GetColor("_StreakColor");
            tint.a = 0.015f; rim.a = 0.08f; streak.a = 0f;
            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_RimColor", rim);
            mat.SetColor("_StreakColor", streak);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Flat(string role, Color baseColor, LevelStyleSettings s, float highlight = -1f, float emission = 0f,
            float shade = -1f, float ambient = -1f, bool warm = true, float ambientUp = -1f, float warmMid = -1f, float warmHigh = -1f, float warmShade = 0f)
        {
            float shadeAmount = shade >= 0f ? shade : s.shadowAmount;
            Material mat = GetOrCreateMaterial(MaterialPrefix + role, FlatShader);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_HighlightColor", NullSpacePalette.Ivory);
            mat.SetFloat("_HighlightAmount", highlight >= 0f ? highlight : s.highlightAmount);
            mat.SetFloat("_ShadeFromBase", 1f);
            mat.SetColor("_ShadeTarget", ShadowTarget(s));
            mat.SetFloat("_ShadeAmount", shadeAmount);
            mat.SetColor("_ShadeColor", MixPerceptual(baseColor, ShadowTarget(s), shadeAmount));
            mat.SetFloat("_FacetDarken", emission > 0f ? 0f : s.facetDarken);
            mat.SetFloat("_LampCap", s.lampCap);
            mat.SetColor("_WarmColor", NullSpacePalette.Peach);
            mat.SetFloat("_WarmMid", warm ? Or(warmMid, s.warmMid) : 0f);
            mat.SetFloat("_WarmHigh", warm ? Or(warmHigh, s.warmHigh) : 0f);
            mat.SetFloat("_WarmShade", warm ? warmShade : 0f);
            mat.SetVector("_FillDirection", FillDirection(s));
            mat.SetFloat("_FillStrength", s.fillStrength);
            mat.SetFloat("_BandMid", s.bandMid);
            mat.SetFloat("_BandHigh", s.bandHigh);
            mat.SetFloat("_BandSoftness", s.bandSoftness);
            mat.SetFloat("_AmbientUp", ambient >= 0f ? ambient : Or(ambientUp, s.ambientUp));
            mat.SetFloat("_AmbientSide", ambient >= 0f ? ambient : s.ambientSide);
            mat.SetFloat("_AmbientDown", ambient >= 0f ? ambient : s.ambientDown);
            mat.SetFloat("_TintStrength", emission > 0f ? 0f : s.tintStrength);
            mat.SetFloat("_EmissionStrength", emission);
            // Step 2A: baked-light overlay, switched on per material by ArtBake (0 = the shader's old output).
            mat.SetFloat("_BakeShade", 0f);
            mat.SetFloat("_BakeLift", 0f);
            mat.SetFloat("_BakeWarm", 0f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateMaterial(string name, string shaderName)
        {
            if (s_Suffix.Length > 0 && name.StartsWith(MaterialPrefix)) name += s_Suffix;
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

        // ------------------------------------------------------------------------------------------ settings, volume, renderer

        static LevelStyleSettings LoadOrCreateSettings(string path)
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelStyleSettings>(path);
            if (settings != null) return settings;
            settings = ScriptableObject.CreateInstance<LevelStyleSettings>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            return settings;
        }

        /// <summary>The volume profile path for a material suffix ("" = the shared <see cref="VolumeProfilePath"/>).</summary>
        public static string VolumeProfilePathFor(string suffix) =>
            string.IsNullOrEmpty(suffix) ? VolumeProfilePath : VolumeProfilePath.Replace(".asset", suffix + ".asset");

        static VolumeProfile CreateVolumeProfile(LevelStyleSettings s, string suffix)
        {
            string path = VolumeProfilePathFor(suffix);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            // Tonemapping off: the palette is authored in display colours and must arrive unshifted (S3).
            var tonemapping = Override<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.None);
            var vignette = Override<Vignette>(profile);
            vignette.intensity.Override(s.vignette);
            vignette.color.Override(NullSpacePalette.Navy);
            vignette.smoothness.Override(0.45f);
            var bloom = Override<Bloom>(profile);
            bloom.intensity.Override(0f);
            ApplyOutline(Override<NullSpaceOutline>(profile), s);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        public static void ApplyOutline(NullSpaceOutline o, LevelStyleSettings s)
        {
            o.enabled.Override(true);
            o.width.Override(s.outlineWidth);
            o.color.Override(NullSpacePalette.Navy);
            o.depthThreshold.Override(s.outlineDepthThreshold);
            o.normalThreshold.Override(s.outlineNormalThreshold);
            o.fadeStart.Override(s.outlineFadeStart);
            o.fadeEnd.Override(s.outlineFadeEnd);
            o.farStrength.Override(s.outlineFarStrength);
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        /// <summary>Adds the outline feature to the PC renderer once (it is inert unless a volume enables it).</summary>
        static void EnsureOutlineFeature()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null) throw new InvalidOperationException($"{RendererPath} not found.");
            if (data.rendererFeatures.Any(f => f is OutlineRendererFeature)) return;

            var feature = ScriptableObject.CreateInstance<OutlineRendererFeature>();
            feature.name = "NullSpaceOutline";
            var so = new SerializedObject(feature);
            so.FindProperty("shader").objectReferenceValue = Shader.Find(OutlineRendererFeature.ShaderName);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var dataSo = new SerializedObject(data);
            SerializedProperty features = dataSo.FindProperty("m_RendererFeatures");
            SerializedProperty map = dataSo.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            dataSo.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[ArtLevelStyle] Added OutlineRendererFeature to " + RendererPath);
        }
    }
}
