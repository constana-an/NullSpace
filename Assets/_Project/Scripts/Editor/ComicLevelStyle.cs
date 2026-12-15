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
    /// Chapter 3 "ligne claire" comic look, TRIAL (ArtBible/Chapter3_Comic_Direction.md, concept G_1 / G_2).
    /// Flat fills with one shade step and thresholded hard shadows (<c>SHD_Comic_Toon</c>), one ink contour of constant
    /// screen width from the outline feature in comic mode (silhouettes, every crease, every colour boundary through the
    /// normals-alpha id, the light shaft's ink mask), a flat outlined pale-yellow skylight shaft with a flat floor patch,
    /// and a flat Moebius desert skybox seen through windows (<c>SHD_Comic_Sky</c>).
    /// Wall colours are per room face (the North / South walls cream, East / West sky blue, a teal dado on all of them),
    /// so after a turn each face keeps its colour; the shade step follows the world key light.
    /// Not in LevelStyles.json: selected per level with the environment variable
    /// <c>NULLSPACE_STYLE_OVERRIDE=Level_C3_T1_FirstCrease=Comic_v1</c> (see <see cref="LevelPresentationBuilder"/>).
    /// Presentation only: renderers, lights, materials; never a collider.
    /// </summary>
    public sealed class ComicLevelStyle : ILevelStyle
    {
        public const string StyleName = "Comic_v1";
        public const string ToonShader = "NullSpace/SHD_Comic_Toon";
        public const string ShaftShader = "NullSpace/SHD_Comic_Shaft";
        /// <summary>Decorative skylight shafts in rooms without the gameplay beam (off since 2026-11-17).</summary>
        public static readonly bool DecorativeShafts = false;
        public const string SkyShader = "NullSpace/SHD_Comic_Sky";
        public const string MaterialPrefix = "MAT_Art_Comic_"; // generated (MAT_Art_* is git-ignored)
        public const string VolumeProfilePath = "Assets/Settings/ArtVolume_Profile_Comic_v1.asset"; // generated, git-ignored
        public const string SunName = "ComicKeyLight";
        public const float DadoHeight = 0.8f, TileSize = 4f / 3f, OutlineWidth = 2.5f;
        /// <summary>Towards the key light: floors and +X / -Z facing walls lit, ceilings and -X / +Z facing walls shaded.</summary>
        public static readonly Vector3 TowardKey = new Vector3(0.45f, 0.85f, -0.25f).normalized;
        /// <summary>Direction the shaft's light travels (steep, as in the concept).</summary>
        public static readonly Vector3 ShaftTravel = new Vector3(-0.18f, -1f, 0.22f).normalized;

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        public static readonly Color Ink = Hex("#1D1B20");
        public static readonly Color WallCream = Hex("#F3E6C4"), WallSky = Hex("#AED8EA"), Dado = Hex("#3E9E9A");
        public static readonly Color FloorA = Hex("#E3A94B"), FloorB = Hex("#F1DCAA"), Ceiling = Hex("#F6EED6");
        public static readonly Color Red = Hex("#D0352C"), Navy = Hex("#27406F"), Plate = Hex("#FBF5E4"), Letter = Hex("#1E2846");
        public static readonly Color ExitTeal = Hex("#2F8F83"), ExitLetter = Hex("#FBF5E4"), Seal = Hex("#E9C98C"), Cut = Hex("#E8D3A2");
        public static readonly Color SensorRing = Hex("#F2C53D"), SensorEye = Hex("#FFF3B8"), ShaftTint = Hex("#FFF09A");
        public static readonly Color Crate = Hex("#D99A4E"), Bench = Hex("#B8743C"), MembraneRim = Hex("#BFEDEB"), MembraneCore = Hex("#FFFFF4");
        public static readonly Color MembraneRing = Hex("#8FD6D6"), Patch = Hex("#FFD24A"), SkylightSky = Hex("#BFE6EE");
        public static readonly Color DoorWood = Hex("#E2AE6A"), DoorPanel = Hex("#C98A42"), DoorLeafPanel = Hex("#F0C788"), DoorBrass = Hex("#EDBA3E"), Paper = Hex("#FBF5E4"), PaperFold = Hex("#E7D7B4");

        readonly Dictionary<string, Material> m_Mats = new Dictionary<string, Material>();
        int m_NextId;

        public ComicLevelStyle()
        {
            // Ids are spaced 1/32 apart (the normals alpha is 8-bit SNorm: 1/127 steps), one per colour region.
            Toon("WallCream", WallCream, alt: Dado);
            Toon("WallSky", WallSky, alt: Dado);
            Toon("Floor", FloorA, alt: FloorB, mode: 1, sameAltId: true).SetColor("_RingColor", Color.Lerp(FloorA, Hex("#7A5426"), 0.6f));
            // lit cream, never the shade tone; no ceiling beams (user 2026-11-13, ceiling variant A)
            Toon("Ceiling", Ceiling, unlit: true);
            Toon("FrameRed", Red);
            Toon("FrameNavy", Navy);
            Toon("Seal", Seal);
            // Sealed fold panel: a Signal-red rim (it is a thing the player acts on) around the seal-tan core, inked between.
            Material fold = Toon("FoldPanel", Red, alt: Seal, mode: 2, sameAltId: true);
            fold.SetColor("_RingColor", Ink);
            fold.SetFloat("_TileSize", 0.09f);
            Toon("Ink", Ink, unlit: true);
            Toon("Plate", Plate, unlit: true);
            Toon("ExitPad", ExitTeal);
            Toon("Patch", Patch, unlit: true);
            Toon("SkylightCut", Cut);
            Toon("SkylightSky", SkylightSky, unlit: true);
            Toon("Fixture", Bench);
            Toon("SensorRing", SensorRing);
            Toon("SensorEye", SensorEye, unlit: true);
            Toon("Crate", Crate);
            Toon("Lamp", Dado);
            Toon("Band", Plate);
            Material open = Toon("MembraneOpen", MembraneRim, alt: MembraneCore, mode: 2, unlit: true, sameAltId: true);
            open.SetColor("_RingColor", MembraneRing);
            open.SetFloat("_TileSize", 0.32f); // rim width (m)
            Toon("MembraneOffline", Navy, unlit: true);
            // Comic_v3 doors (ComicDoorDecor): wooden leaves (raised panels in the alt tone), fold sheets of paper (the
            // folded half in the alt tone), casings in Navy / Signal Red with a wooden lining (alt) facing the opening.
            float wood = NextId(), panel = NextId(), paper = NextId(), paperFold = NextId();
            // 2026-12-15: leaf panels a lit shade lighter than the stiles (the brown panels read as holes), brass hardware
            ToonIds("DoorWood", DoorWood, DoorLeafPanel, wood, panel);
            ToonIds("Paper", Paper, PaperFold, paper, paperFold);
            ToonIds("CasingNavy", Navy, DoorPanel, m_Mats["FrameNavy"].GetFloat("_ComicId"), panel);
            ToonIds("CasingRed", Red, DoorPanel, m_Mats["FrameRed"].GetFloat("_ComicId"), panel);
            // Comic_v4 polish: the swing vestibule (ComicDoorDecor.Vestibule) is navy like MembraneOffline (its back face)
            // but its sides (base) and floor / ceiling (alt) carry their own ids, so its inner corners are inked.
            ToonIds("Vestibule", Navy, Navy, NextId(), NextId()).SetFloat("_Unlit", 1f);
            // 2026-12-15 brass door hardware: last, so every earlier id stays where it was
            Toon("DoorBrass", DoorBrass);

            Material glass = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Glass", ShaftShader);
            glass.SetColor("_Color", new Color(1f, 1f, 1f, 0.06f));
            glass.SetShaderPassEnabled("NullSpaceInkMask", false); // the frame already draws the window's contour
            m_Mats["Glass"] = glass;
            Material shaft = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Shaft", ShaftShader);
            shaft.SetColor("_Color", new Color(ShaftTint.r, ShaftTint.g, ShaftTint.b, 0.42f));
            shaft.SetShaderPassEnabled("NullSpaceInkMask", true);
            m_Mats["Shaft"] = shaft;
            Material sky = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Sky", SkyShader);
            sky.SetFloat("_LineWidth", OutlineWidth);
            m_Mats["Sky"] = sky;

            PartRenderer = new ComicPartRenderer(this);
        }

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer { get; }

        public Material Mat(string key) => m_Mats[key];

        Material Toon(string key, Color color, Color? alt = null, int mode = 0, bool unlit = false, bool sameAltId = false)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + key, ToonShader);
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_AltColor", alt ?? color);
            mat.SetFloat("_Mode", mode);
            mat.SetFloat("_TileSize", TileSize);
            mat.SetFloat("_Unlit", unlit ? 1f : 0f);
            mat.SetFloat("_ShadeThreshold", 0.1f);
            float id = NextId();
            mat.SetFloat("_ComicId", id);
            mat.SetFloat("_AltId", alt.HasValue && !sameAltId ? NextId() : id);
            m_Mats[key] = mat;
            return mat;
        }

        Material ToonIds(string key, Color color, Color alt, float id, float altId)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + key, ToonShader);
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_AltColor", alt);
            mat.SetFloat("_Mode", 0f);
            mat.SetFloat("_TileSize", TileSize);
            mat.SetFloat("_Unlit", 0f);
            mat.SetFloat("_ShadeThreshold", 0.1f);
            mat.SetFloat("_ComicId", id);
            mat.SetFloat("_AltId", altId);
            m_Mats[key] = mat;
            return mat;
        }

        float NextId()
        {
            m_NextId++;
            if (m_NextId > 31) throw new InvalidOperationException("Comic_v1: more than 31 outline ids.");
            return m_NextId / 32f;
        }

        // ------------------------------------------------------------------------------------------ decorate

        public void Decorate(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                Transform root = ctx.Rooms[room.roomId];
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                if (room.ceiling && !room.IsRotatable && !room.doors.Any(d => d.Side == WallSide.Ceiling))
                {
                    Vector3 patch = PatchCenter(ctx, room);
                    // Comic_v4: in a light-beam level the gameplay beam is the only shaft (ComicBeamDecor)
                    if (!ComicBeamDecor.HasBeams(ctx.Level)) AddSkylightShaft(geometry, room, patch);
                }
            }

            foreach (var (goal, room, zone) in ctx.Goals)
                if (!goal.ending) DecorateGoal(goal, zone.transform);

            if (ctx.Level.signs.Count > 0)
            {
                var signsRoot = new GameObject(GreyboxLevelStyle.SignsRootName).transform;
                foreach (SignLayout sign in ctx.Level.signs)
                {
                    GreyboxLevelStyle.BuildSign(sign, signsRoot);
                }
                foreach (TextMesh t in signsRoot.GetComponentsInChildren<TextMesh>(true)) t.color = Letter;
            }

            foreach (var (_, go) in ctx.Interactables)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Mats["Lamp"];
            }
            foreach (var (_, go) in ctx.Objects)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Mats["Crate"];
            }

            AddNameplateBoards();

            if (ctx.RotationPreview != null)
                ctx.RotationPreview.LineMaterial = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Preview_Line", GreyboxLevelStyle.PreviewLineShader);
            ctx.Graph.MembraneSealed = m_Mats["Seal"];
            ctx.Graph.MembraneOpen = m_Mats["MembraneOpen"];
            ctx.Graph.MembraneOffline = m_Mats["MembraneOffline"];
            ctx.Graph.MembraneRecursive = GreyboxLevelStyle.ConfigureRecursiveShaft(
                GreyboxLevelStyle.GetOrCreateShaderMaterial(GreyboxLevelStyle.RecursiveMembraneMaterial, GreyboxLevelStyle.RecursiveShaftShader),
                architecture: false);

            BuildKeyLightAndSky(ctx.PlayerCamera);
            BuildVolume();
        }

        /// <summary>Where the shaft lands: a little west and north of the centre, moved west clear of the goal.</summary>
        static Vector3 PatchCenter(LevelBuildContext ctx, RoomLayout room)
        {
            var p = new Vector3(-room.size.x * 0.12f, 0f, room.size.z * 0.12f);
            foreach (var (goal, goalRoom, _) in ctx.Goals)
            {
                if (goalRoom != room) continue;
                var g = new Rect(goal.center.x - goal.size.x * 0.5f - 0.6f, goal.center.z - goal.size.z * 0.5f - 0.6f,
                    goal.size.x + 1.2f, goal.size.z + 1.2f);
                if (g.Contains(new Vector2(p.x, p.z))) p.x = g.xMin - 0.1f;
            }
            return p;
        }

        void AddSkylightShaft(Transform geometry, RoomLayout room, Vector3 patch)
        {
            const float half = 0.5f;
            float drop = room.size.y / -ShaftTravel.y;
            Vector3 sky = patch - ShaftTravel * drop; // room-local, on the ceiling
            sky.y = room.size.y;

            Box(geometry, "Comic_SkylightCut", new Vector3(sky.x, room.size.y - 0.004f, sky.z), new Vector3(1.24f, 0.008f, 1.24f), m_Mats["SkylightCut"]);
            Box(geometry, "Comic_SkylightSky", new Vector3(sky.x, room.size.y - 0.009f, sky.z), new Vector3(2f * half, 0.006f, 2f * half), m_Mats["SkylightSky"]);
            // 2026-11-17 (chapter 3 review item 6): the decorative shaft looked exactly like the gameplay beam, so wing-B
            // players read it as a light-route clue. The skylight stays (sky through the ceiling); shaft and patch go.
            if (!DecorativeShafts) return;
            Box(geometry, "Comic_ShaftPatch", new Vector3(patch.x, 0.002f, patch.z), new Vector3(2f * half, 0.004f, 2f * half), m_Mats["Patch"]);

            // A prism of four side faces from the skylight to the floor (no caps: one blend per covered pixel).
            Vector3 top = new Vector3(sky.x, room.size.y - 0.012f, sky.z), bottom = new Vector3(patch.x, 0.005f, patch.z);
            Vector3[] corners = { new Vector3(-half, 0, -half), new Vector3(half, 0, -half), new Vector3(half, 0, half), new Vector3(-half, 0, half) };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 axisMid = (top + bottom) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = top + corners[i], b = top + corners[(i + 1) % 4], c = bottom + corners[(i + 1) % 4], d = bottom + corners[i];
                Vector3 outward = (a + b + c + d) * 0.25f - axisMid;
                int s = verts.Count;
                verts.AddRange(new[] { a, b, c, d });
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
                tris.AddRange(front ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            var mesh = new Mesh { name = "Comic_Shaft" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Comic_Shaft");
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m_Mats["Shaft"];
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// Rebuilds the real-time skylight shaft so its skylight is at <paramref name="sky"/> (room-local x, z): the
        /// compiled room placed its skylight hole there (compile_comic_room.py choose_patch). No-op without a shaft.
        /// </summary>
        public void MoveSkylightShaft(Transform geometry, RoomLayout room, Vector2 sky)
        {
            if (geometry == null || geometry.Find("Comic_SkylightCut") == null) return;
            RemoveSkylightShaft(geometry);
            float drop = room.size.y / -ShaftTravel.y;
            var patch = new Vector3(sky.x + ShaftTravel.x * drop, 0f, sky.y + ShaftTravel.z * drop);
            AddSkylightShaft(geometry, room, patch);
            // the compiled shell models the skylight itself (as ComicCompiledStyle hides these when it applies)
            foreach (string n in new[] { "Comic_SkylightCut", "Comic_SkylightSky" })
                if (geometry.Find(n) is Transform t && t.TryGetComponent(out Renderer r)) r.enabled = false;
        }

        /// <summary>Removes the real-time decorative shaft, its patch and skylight caps (presentation only).</summary>
        public static void RemoveSkylightShaft(Transform geometry)
        {
            if (geometry == null) return;
            foreach (string n in new[] { "Comic_Shaft", "Comic_ShaftPatch", "Comic_SkylightCut", "Comic_SkylightSky" })
                for (Transform t = geometry.Find(n); t != null; t = geometry.Find(n)) UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        void DecorateGoal(GoalLayout goal, Transform zone)
        {
            Box(zone, "ExitPad", Vector3.up * 0.004f, new Vector3(goal.size.x, 0.006f, goal.size.z), m_Mats["ExitPad"]);
            var label = new GameObject("ExitLabel");
            label.transform.SetParent(zone, false);
            label.transform.localPosition = Vector3.up * 0.012f;
            label.transform.localRotation = Quaternion.Euler(90f, -90f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = "EXIT";
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = 0.5f / 6.4f; // as GreyboxLevelStyle.AddText: 0.5 m letters
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = ExitLetter;
            label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            label.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Cream style plates with dark lettering (the concept's H-1 / H-2 plates); uses StylePlateName so NameplateDecor skips them and DoorLabelsTests sees non-greybox plate lettering.</summary>
        void AddNameplateBoards()
        {
            foreach (DoorNameplate plate in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform name = plate.transform.Find(GreyboxRoomBuilder.NameplateNameLine);
                Transform link = plate.transform.Find(GreyboxRoomBuilder.NameplateLinkLine);
                if (name == null || link == null || !name.gameObject.activeSelf
                    || plate.transform.Find(NameplateDecor.BoardName) != null
                    || plate.transform.Find(NameplateDecor.StylePlateName) != null) continue;
                name.GetComponent<TextMesh>().color = NullSpacePalette.Navy;
                link.GetComponent<TextMesh>().color = NullSpacePalette.Navy;
                float centre = (name.localPosition.y + link.localPosition.y) * 0.5f + 0.02f;
                var board = Box(plate.transform, NameplateDecor.StylePlateName, new Vector3(0f, centre, 0.012f),
                    new Vector3(GreyboxRoomBuilder.NameplateWidth, GreyboxRoomBuilder.NameplateHeight, 0.01f), m_Mats["Plate"]);
                board.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        void BuildKeyLightAndSky(Camera camera)
        {
            var go = new GameObject(SunName);
            go.transform.rotation = Quaternion.LookRotation(-TowardKey, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 1f;
            // Soft (PCF) on purpose: the toon shader cuts the filtered attenuation at 0.5, which gives a straight hard
            // edge; unfiltered hard shadows show the shadow-map texels as stair steps.
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            var data = light.GetUniversalAdditionalLightData();
            data.usePipelineSettings = false;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.05f;

            RenderSettings.skybox = m_Mats["Sky"];
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = WallSky;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            ArtLevelStyle.ConfigureAntialiasing(cameraData);
            cameraData.SetRenderer(EnsureComicRenderer());
        }

        public const string ComicRendererPath = "Assets/Settings/PC_Renderer_Comic.asset";

        /// <summary>
        /// PC_Renderer without URP's SSAO (the toon shader never samples AO, and at 2880 × 1864 the pass cost ~8 ms in
        /// the Editor timing), keeping the outline feature; appended to the pipeline's renderer list (index 0 stays the
        /// default, so no other level changes), as PaperLevelStyle does for its renderer. Returns its index.
        /// </summary>
        internal static int EnsureComicRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ComicRendererPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset(ArtLevelStyle.RendererPath, ComicRendererPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ComicRendererPath);
                var so = new SerializedObject(data);
                SerializedProperty features = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                for (int i = features.arraySize - 1; i >= 0; i--)
                {
                    if (!(features.GetArrayElementAtIndex(i).objectReferenceValue is ScreenSpaceAmbientOcclusion ssao)) continue;
                    features.DeleteArrayElementAtIndex(i);
                    if (features.arraySize > i && features.GetArrayElementAtIndex(i).objectReferenceValue == null)
                        features.DeleteArrayElementAtIndex(i);
                    map.DeleteArrayElementAtIndex(i);
                    UnityEngine.Object.DestroyImmediate(ssao, true);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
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

        static void BuildVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.None);
            Override<Vignette>(profile).intensity.Override(0f);
            Override<Bloom>(profile).intensity.Override(0f);
            NullSpaceOutline o = Override<NullSpaceOutline>(profile);
            o.enabled.Override(true);
            o.comicEdges.Override(true);
            o.width.Override(OutlineWidth);
            o.color.Override(Ink);
            o.depthThreshold.Override(0.05f);
            o.normalThreshold.Override(40f);
            o.fadeStart.Override(30f);
            o.fadeEnd.Override(80f);
            o.farStrength.Override(0.7f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volumeGo = new GameObject("ComicVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ------------------------------------------------------------------------------------------ parts

        /// <summary>One renderer per solved part (contract: same name, same pose, no collider).</summary>
        internal sealed class ComicPartRenderer : IRoomPartRenderer
        {
            readonly ComicLevelStyle m_Style;
            static readonly Dictionary<int, Mesh> s_SplitMeshes = new Dictionary<int, Mesh>();
            static Mesh s_Cylinder;

            public ComicPartRenderer(ComicLevelStyle style) => m_Style = style;

            public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
            {
                var visual = new GameObject(box.Name);
                visual.transform.SetParent(parent, false);
                visual.transform.localPosition = box.Part == GreyboxPart.PlateSurface ? GreyboxPartRenderer.ProudPlateCenter(box) : box.Center;
                visual.transform.localRotation = box.Rotation;
                visual.transform.localScale = box.Size;
                Mesh mesh = box.Part == GreyboxPart.AxisDisc ? Cylinder() : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                if (box.Part == GreyboxPart.Wall) mesh = WallMesh(box) ?? mesh;
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = m_Style.Mat(MaterialKey(box, openMembrane));
                renderer.shadowCastingMode = CastsShadow(box.Part) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return visual;
            }

            static string MaterialKey(BoxSpec box, bool openMembrane)
            {
                switch (box.Part)
                {
                    case GreyboxPart.Floor: return "Floor";
                    case GreyboxPart.Ceiling: return "Ceiling";
                    case GreyboxPart.Wall:
                        return box.Name.StartsWith("Wall_North", StringComparison.Ordinal) || box.Name.StartsWith("Wall_South", StringComparison.Ordinal)
                            ? "WallCream" : "WallSky";
                    case GreyboxPart.DoorFrame: return "FrameRed";
                    case GreyboxPart.FoldFrame: return "FrameRed";
                    case GreyboxPart.DoorFrameFixed: return "FrameNavy";
                    case GreyboxPart.WindowFrame: return "FrameNavy";
                    case GreyboxPart.ApertureFrame: return "FrameNavy";
                    case GreyboxPart.Glass: return "Glass";
                    case GreyboxPart.Membrane: return openMembrane ? "MembraneOpen" : "Seal";
                    case GreyboxPart.FoldPanel: return box.Name.Contains("_Crease_") ? "Ink" : "FoldPanel";
                    case GreyboxPart.CutPanel: return "Seal";
                    case GreyboxPart.Fixture: return "Fixture";
                    case GreyboxPart.PlateSurface: return "SensorRing";
                    case GreyboxPart.SensorSurface: return "SensorEye";
                    case GreyboxPart.SafetyBand: return "Band";
                    case GreyboxPart.BandLine: return "FrameNavy";
                    case GreyboxPart.AxisDisc: return "FrameRed";
                    case GreyboxPart.Lamp: return "Lamp";
                    case GreyboxPart.PathTile: return "Patch";
                    case GreyboxPart.Gatehouse: return "WallSky";
                    default: return "WallCream";
                }
            }

            // Only free-standing things cast. The shell (walls, slabs) must not, or the key light could not reach
            // inside the closed rooms; and frames alone would then throw frame-shaped shadows "through" their wall.
            static bool CastsShadow(GreyboxPart part) => part == GreyboxPart.Fixture;

            /// <summary>A unit cube whose part below the dado (room-local y) carries the alt vertex colour, or null if
            /// the wall piece lies wholly above it.</summary>
            internal static Mesh WallMesh(BoxSpec box)
            {
                if (box.Rotation != Quaternion.identity) return null;
                float bottom = box.Center.y - box.Size.y * 0.5f, top = box.Center.y + box.Size.y * 0.5f;
                if (bottom >= DadoHeight - 1e-3f) return null;
                float k = Mathf.Clamp((DadoHeight - box.Center.y) / box.Size.y, -0.5f, 0.5f);
                int key = Mathf.RoundToInt(k * 10000f);
                if (s_SplitMeshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;
                Mesh mesh = SplitCube(key / 10000f);
                s_SplitMeshes[key] = mesh;
                return mesh;
            }

            static Mesh SplitCube(float k)
            {
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                var alt = new Color(1f, 0f, 0f, 1f);
                var baseC = new Color(0f, 0f, 0f, 1f);
                void Quad(Vector3 normal, Vector3 up, float v0, float v1, Color col)
                {
                    if (v1 - v0 < 1e-5f) return;
                    Vector3 right = Vector3.Cross(normal, up);
                    Vector3 centre = normal * 0.5f;
                    int s = v.Count;
                    v.Add(centre - right * 0.5f + up * v0);
                    v.Add(centre - right * 0.5f + up * v1);
                    v.Add(centre + right * 0.5f + up * v1);
                    v.Add(centre + right * 0.5f + up * v0);
                    for (int i = 0; i < 4; i++) { n.Add(normal); c.Add(col); }
                    t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                }
                foreach (Vector3 side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Quad(side, Vector3.up, -0.5f, k, alt);
                    Quad(side, Vector3.up, k, 0.5f, baseC);
                }
                Quad(Vector3.up, Vector3.forward, -0.5f, 0.5f, k >= 0.5f - 1e-5f ? alt : baseC);
                Quad(Vector3.down, Vector3.forward, -0.5f, 0.5f, alt);
                var mesh = new Mesh { name = $"Comic_WallSplit_{k:0.0000}" };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetColors(c);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            static Mesh Cylinder()
            {
                if (s_Cylinder != null) return s_Cylinder;
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                s_Cylinder = temp.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(temp);
                return s_Cylinder;
            }
        }
    }
}
