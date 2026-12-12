using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// A look for generated levels (owned by the art track, see the plan's file ownership table). Rooms are drawn
    /// part by part through <see cref="PartRenderer"/>; <see cref="Decorate"/> then adds lights, signs and the
    /// look of goals, devices and membranes. Neither may add, remove or change a collider: the generator checks.
    /// </summary>
    public interface ILevelStyle
    {
        string Name { get; }
        IRoomPartRenderer PartRenderer { get; }
        void Decorate(LevelBuildContext ctx);
    }

    /// <summary>
    /// Picks the style for each level through <see cref="LevelStyleResolver"/> (chapter style first, then the
    /// LevelStyles.json per-level entry, its default, and Greybox). Styles are registered in <see cref="Create"/>.
    /// </summary>
    public static class LevelPresentationBuilder
    {
        /// <summary>
        /// The greybox sun: along the level's <c>sun.direction</c> when it has one (so lit floor patches agree with the
        /// light beams, Impossible_Spaces_v0.1.md §9.3), else the old fixed angle Euler(50, −30).
        /// </summary>
        public static Quaternion SunRotation(LevelLayout level)
        {
            Vector3 d = level != null && level.sun != null ? level.sun.direction : Vector3.zero;
            if (d.sqrMagnitude < 1e-6f) return Quaternion.Euler(50f, -30f, 0f);
            d.Normalize();
            return Quaternion.LookRotation(d, Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.999f ? Vector3.forward : Vector3.up);
        }

        public const string StylesPath = "Assets/_Project/Data/Styles/LevelStyles.json";
        public const string GreyboxStyleName = "Greybox";

        /// <summary>Style name per levelId, resolved per generation run.</summary>
        public static Func<string, ILevelStyle> LoadStyles()
        {
            var cache = new Dictionary<string, ILevelStyle>();
            // S11 W1: per-level visual moods (Data/Styles/LevelMoods.json, validated; a bad file fails the run).
            Dictionary<string, LevelMood> moods = LevelMoods.Load();
            return levelId =>
            {
                // Chapters_Design §5: the chapter's style wins; LevelStyleResolver falls back to LevelStyles.json.
                string name = StyleOverride(levelId) ?? LevelStyleResolver.StyleNameFor(levelId);
                bool art = name == ArtLevelStyle.StyleName || name == ArtLevelStyle.StyleNameV2;
                LevelMood mood = art && moods.TryGetValue(levelId, out LevelMood m) && !m.IsEmpty ? m : null;
                string key = mood != null ? name + "|" + levelId : name;
                if (!cache.TryGetValue(key, out ILevelStyle style))
                {
                    // Art_v1 and Art_v2 write the same generated materials / volume profile: one per run.
                    if (art && cache.Keys.Select(k => k.Split('|')[0])
                            .Any(k => k != name && (k == ArtLevelStyle.StyleName || k == ArtLevelStyle.StyleNameV2)))
                        throw new InvalidOperationException($"{StylesPath}: Art_v1 and Art_v2 cannot be mixed in one generation run.");
                    cache[key] = style = mood != null ? new ArtLevelStyle(name == ArtLevelStyle.StyleNameV2, mood) : Create(name);
                }
                return style;
            };
        }

        /// <summary>
        /// Trial looks without touching LevelStyles.json / Chapters.json: the environment variable
        /// <c>NULLSPACE_STYLE_OVERRIDE</c> = <c>levelId=Style[,levelId=Style…]</c> (e.g.
        /// <c>Level_C3_T1_FirstCrease=Comic_v1</c>) wins for the listed levels in this generation run only.
        /// </summary>
        public const string StyleOverrideVariable = "NULLSPACE_STYLE_OVERRIDE";

        public static string StyleOverride(string levelId)
        {
            string raw = Environment.GetEnvironmentVariable(StyleOverrideVariable);
            if (string.IsNullOrWhiteSpace(raw)) return null;
            foreach (string pair in raw.Split(','))
            {
                string[] kv = pair.Split('=');
                if (kv.Length == 2 && kv[0].Trim() == levelId && kv[1].Trim().Length > 0) return kv[1].Trim();
            }
            return null;
        }

        static ILevelStyle Create(string name)
        {
            switch (name)
            {
                case GreyboxStyleName: return new GreyboxLevelStyle();
                case ArtLevelStyle.StyleName: return new ArtLevelStyle();
                case ArtLevelStyle.StyleNameV2: return new ArtLevelStyle(v2: true);
                case PaperLevelStyle.StyleName: return new CompiledPaperStyle(new PaperLevelStyle());   // Paper_v1 + compiled rooms
                case ComicLevelStyle.StyleName: return new ComicLevelStyle();   // chapter 3 comic, real-time only
                case ComicCompiledStyle.StyleName: return new ComicCompiledStyle(new ComicLevelStyle());   // chapter 3 default: Comic_v1 + Blender-compiled rooms
                case SchoolLevelStyle.StyleName: return new SchoolLevelStyle(new GreyboxLevelStyle());   // chapter 4: Greybox + compiled school rooms
                case BoulleeLevelStyle.StyleName: return new BoulleeLevelStyle(new GreyboxLevelStyle());   // chapter 5: Greybox + Blender-compiled Boullée rooms
                case SnowInnLevelStyle.StyleName: return new SnowInnLevelStyle(new GreyboxLevelStyle());   // chapter 6: Greybox + Blender-compiled snow-inn rooms and exterior
                case OperaLevelStyle.StyleName: return new OperaLevelStyle(new GreyboxLevelStyle());   // chapter 7: Greybox + Blender-compiled opera rooms
                default: throw new ArgumentException($"Unknown level style '{name}' in {StylesPath}.");
            }
        }

        /// <summary>Runs the style's decoration and fails if it touched collision.</summary>
        public static void Decorate(ILevelStyle style, LevelBuildContext ctx)
        {
            string before = ColliderSignature();
            style.Decorate(ctx);
            TryDressSidewaysCrate(ctx);
            if (ArtParts.Apply(style, ctx) is string parts) Debug.Log(parts); // hand-made parts (Data/Styles/ArtParts.json)
            if (style is GreyboxLevelStyle || style is OperaLevelStyle) C7GreyboxDressing.Apply(ctx); // ch7 slice fixes 2026-12-08: moon target, foyer
            if (ctx.Level.levelId == "Level_C1M_A2_BoxOnly" && style is ArtLevelStyle art)
                foreach (Transform room in ctx.Rooms.Values) art.DressC1F1Access(room);
            // C1-F1: keep the two live standing-door labels above the new Penrose lintel.
            if (ctx.Level.levelId == "Level_C1M_09_Penrose" && ctx.Rooms.TryGetValue("Room_S", out Transform penrose))
                foreach (string id in new[] { "Socket_S_03", "Socket_S_04" })
                {
                    Transform plate = penrose.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{id}/{GreyboxRoomBuilder.NameplateName}");
                    if (plate != null)
                    {
                        Vector3 at = plate.localPosition;
                        at.y = Mathf.Max(at.y, 3.10f);
                        plate.localPosition = at;
                    }
                }
            NameplateDecor.Build();
            if (ctx.Level.levelId == "Level_C1M_02_ShedHall" && style is ArtLevelStyle &&
                ctx.Rooms.TryGetValue("Room_Y", out Transform shedYard))
            {
                // The generic standing-door plaque straddles the shed's layered eave. Mount it on the
                // fascia between the 2.2 m opening and 3 m eave, just in front of the facade trim.
                Transform plate = shedYard.Find($"{GreyboxRoomBuilder.DoorSocketsName}/Socket_Y_01/{GreyboxRoomBuilder.NameplateName}");
                if (plate != null)
                {
                    plate.localPosition = new Vector3(0f, 2.43f, -0.19f);
                    plate.localScale = Vector3.one * 0.62f;
                }
            }
            // S10B SYS-35: lamps and signs at the same places in every style; S7A: a style may give them its own look.
            PowerIndicatorDecor.Build(ctx, (style as IPowerIndicatorStyle)?.PowerIndicatorLook);
            DoorLabelLayout.Arrange(ctx); // last: sees every label the style and the level placed
            ApplyWorldTextMaterial();
            if (ColliderSignature() != before)
                throw new InvalidOperationException($"Level style '{style.Name}' changed colliders in '{ctx.Level.levelId}'.");
        }

        // Apply one mesh-and-material override only. Original Box_B components, transform,
        // collider and its motion-feedback renderer stay exactly where they already are.
        static void TryDressSidewaysCrate(LevelBuildContext ctx)
        {
            if (ctx.Level.levelId != "Sandbox_Impossible_03" ||
                Environment.GetEnvironmentVariable("NULLSPACE_SIDEWAYS_CRATE_OFF") == "1") return;
            const string path = "ImpossibleTrailerKit/SM_TR_SidewaysMoveCrate_100";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(path));
            var source = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
            var from = source != null ? source.GetComponent<MeshRenderer>() : null;
            if (source == null || source.sharedMesh == null || from == null) return;
            var b = source.sharedMesh.bounds;
            if (b.center.sqrMagnitude > .000001f || b.size.x < .99f || b.size.y < .99f || b.size.z < .99f ||
                b.size.x > 1f || b.size.y > 1f || b.size.z > 1f) return;

            foreach (var (layout, go) in ctx.Objects)
            {
                if (layout.id != "Box_B" || Mathf.Abs(layout.size - 1f) > .001f) continue;
                var mesh = go.GetComponent<MeshFilter>();
                var renderer = go.GetComponent<MeshRenderer>();
                if (mesh == null || renderer == null) return;
                mesh.sharedMesh = source.sharedMesh;
                renderer.sharedMaterials = from.sharedMaterials.Select(material =>
                {
                    string n = material != null ? material.name : "";
                    string h = n.Contains("IvoryMineral") ? "#D0B49B" :
                               n.Contains("Guard") ? "#667481" : n.Contains("Strap") ? "#514F59" :
                               n.Contains("Emboss") ? "#967957" : "#303A4C";
                    ColorUtility.TryParseHtmlString(h,out var c);
                    var m = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Part_SidewaysCrate_" + n, // MAT_Part_* is git-ignored (generated)
                                                 
                                                  "Universal Render Pipeline/Lit");
                    m.SetColor("_BaseColor",c);
                    m.SetFloat("_Metallic",n.Contains("Guard")?.22f:.08f);
                    m.SetFloat("_Smoothness",.30f);
                    EditorUtility.SetDirty(m);
                    return m;
                }).ToArray();
            }
        }

        public const string WorldTextMaterialName = "MAT_Greybox_WorldText";

        /// <summary>
        /// Every TextMesh in the level (EXIT label, signs, gate plates; gameplay and style alike) gets the depth-tested
        /// lettering material. The font's own material uses the GUI text shader, which ignores depth outside IMGUI, so
        /// lettering showed through walls. <see cref="NullSpace.Rendering.WorldTextFont"/> keeps the atlas live at runtime.
        /// </summary>
        static void ApplyWorldTextMaterial()
        {
            var texts = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (texts.Length == 0) return;
            // One material per font: the material carries the font's atlas, so two fonts sharing one material read each
            // other's atlas (ch7 slice 2026-12-08: door numbers on the builtin font drew glyph scraps from the CJK atlas
            // of the item marks). The builtin font keeps the original material, so other levels are unchanged.
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var byFont = new Dictionary<Font, Material>();
            foreach (TextMesh text in texts)
            {
                if (text.font == null) continue;
                var r = text.GetComponent<MeshRenderer>();
                // a style that set its own depth-tested lettering material keeps it (chapter 6's place plaques use their
                // own serif font and material)
                if (r.sharedMaterial != null && r.sharedMaterial.shader != null
                    && r.sharedMaterial.shader.name == NullSpace.Rendering.WorldTextFont.ShaderName
                    && !r.sharedMaterial.name.StartsWith(WorldTextMaterialName)) continue;
                if (!byFont.TryGetValue(text.font, out Material mat))
                {
                    string name = text.font == builtin ? WorldTextMaterialName : $"{WorldTextMaterialName}_{SafeName(text.font.name)}";
                    mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, NullSpace.Rendering.WorldTextFont.ShaderName);
                    if (mat.mainTexture != text.font.material.mainTexture) mat.mainTexture = text.font.material.mainTexture;
                    byFont[text.font] = mat;
                }
                r.sharedMaterial = mat;
            }
        }

        static string SafeName(string name)
        {
            var chars = (name ?? "Font").ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (!char.IsLetterOrDigit(chars[i])) chars[i] = '_';
            return new string(chars);
        }

        static string ColliderSignature()
        {
            var colliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return string.Join(";", colliders
                .Select(c => $"{c.gameObject.GetInstanceID()}:{c.GetType().Name}:{c.bounds.center}:{c.bounds.size}:{c.enabled}")
                .OrderBy(s => s, StringComparer.Ordinal));
        }
    }

    /// <summary>The prototype look: flat palette materials on primitives, a room point light, TextMesh lettering.</summary>
    public sealed class GreyboxLevelStyle : ILevelStyle
    {
        public const string MaterialsFolder = "Assets/_Project/Art/Materials";
        public const string PreviewLineShader = "NullSpace/SHD_PreviewLine";
        public const string GlassShader = "NullSpace/SHD_Glass";
        /// <summary>SYS-22: film of a self-loop link (endless shaft, fake depth).</summary>
        public const string RecursiveShaftShader = "NullSpace/SHD_RecursiveShaft";
        public const string RecursiveMembraneMaterial = "MAT_Greybox_MembraneRecursive";
        public const string SignsRootName = "Signs";

        readonly GreyboxMaterials m_Materials;
        readonly Material m_PreviewLine;

        public GreyboxLevelStyle()
        {
            m_Materials = CreateMaterials();
            m_PreviewLine = GetOrCreateShaderMaterial("MAT_Preview_Line", PreviewLineShader);
            PartRenderer = new GreyboxPartRenderer(m_Materials);
        }

        public string Name => LevelPresentationBuilder.GreyboxStyleName;
        public IRoomPartRenderer PartRenderer { get; }

        /// <summary>The goal's room has ordinary (down) gravity: the goal is a pad on a floor, not a facade-edge trigger.</summary>
        public static bool GoalStandsOnFloor(LevelLayout level, GoalLayout goal)
        {
            foreach (RoomLayout r in level.rooms)
                if (r.roomId == goal.roomId) return r.GravityAxisDirection.y < -0.5f;
            return false;
        }

        public void Decorate(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
                if (room.ceiling) AddRoomLight(ctx.Rooms[room.roomId], room);
            // An ending goal (SYS-33) on a facade is a trigger at its edge: no EXIT pad or skylight. One on level ground
            // (ch1 finale's roof yard) gets the usual pad.
            foreach (var (goal, room, zone) in ctx.Goals)
                if (string.IsNullOrEmpty(goal.nextScene) && (!goal.ending || GoalStandsOnFloor(ctx.Level, goal)))
                    DecorateGoal(goal, room, zone.transform);

            if (ctx.Level.signs.Count > 0)
            {
                var signsRoot = new GameObject(SignsRootName).transform;
                foreach (SignLayout sign in ctx.Level.signs) BuildSign(sign, signsRoot);
            }

            foreach (var (_, go) in ctx.Interactables)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Materials.Wall;
            }

            // SYS-10: movable objects are Navy boxes (gameplay builds collider + renderer; look is presentation).
            foreach (var (_, go) in ctx.Objects)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Materials.DoorFrameFixed;
            }

            // Light-only floor hatches: a glass pane over the gameplay plate, top 5 mm under the floor (no collider).
            // Window glass is nearly invisible from above, so the floor pane gets more tint and diagonal highlights.
            Material floorGlass = null;
            foreach (Transform roomRoot in ctx.Rooms.Values)
            foreach (LightOnlyHatch hatch in roomRoot.GetComponentsInChildren<LightOnlyHatch>(true))
            {
                var plate = hatch.GetComponent<BoxCollider>();
                var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
                glass.name = $"LightOnly_{hatch.SocketId}_Glass";
                glass.transform.SetParent(roomRoot.Find(GreyboxRoomBuilder.GeometryName), false);
                Vector3 p = hatch.transform.localPosition;
                glass.transform.localPosition = new Vector3(p.x, -0.03f, p.z);
                glass.transform.localScale = new Vector3(plate.size.x, 0.05f, plate.size.z);
                if (floorGlass == null)
                {
                    floorGlass = GetOrCreateShaderMaterial("MAT_Greybox_FloorGlass", GlassShader);
                    floorGlass.SetColor("_BaseColor", new Color(0.82f, 0.92f, 0.96f, 0.22f));
                    floorGlass.SetColor("_RimColor", new Color(0.96f, 0.98f, 1f, 0.55f));
                    floorGlass.SetColor("_StreakColor", new Color(1f, 1f, 1f, 0.35f));
                    floorGlass.SetVector("_StreakParams", new Vector4(0.8f, 0.07f, 0.16f, 0f));
                }
                glass.GetComponent<Renderer>().sharedMaterial = floorGlass;
            }

            ctx.PlayerCamera.clearFlags = CameraClearFlags.SolidColor;
            ctx.PlayerCamera.backgroundColor = NullSpacePalette.Peach;
            // Step 1: greybox levels get the same SMAA as the art styles (edges only; no volume, so no other post effect).
            var cameraData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(ctx.PlayerCamera);
            cameraData.renderPostProcessing = true;
            ArtLevelStyle.ConfigureAntialiasing(cameraData);
            if (ctx.RotationPreview != null) ctx.RotationPreview.LineMaterial = m_PreviewLine;
            ctx.Graph.MembraneSealed = m_Materials.Membrane;
            ctx.Graph.MembraneOpen = m_Materials.MembraneOpen;
            StandingDoorThroughView.Apply(ctx); // Ch6 §3.4 (W3): see-through films, only in levels with standing doors
            ctx.Graph.MembraneOffline = GetOrCreateUnlitMaterial("MAT_Greybox_MembraneOffline", NullSpacePalette.Navy);
            // Referenced by RoomGraphManager in every scene, so the shader ships in builds without Always Included.
            ctx.Graph.MembraneRecursive = ConfigureRecursiveShaft(
                GetOrCreateShaderMaterial(RecursiveMembraneMaterial, RecursiveShaftShader), architecture: false);

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = LevelPresentationBuilder.SunRotation(ctx.Level);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.93f, 0.86f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = NullSpacePalette.Peach;
            RenderSettings.ambientEquatorColor = NullSpacePalette.Salmon;
            RenderSettings.ambientGroundColor = NullSpacePalette.Navy;
        }

        /// <summary>v1.1 §4.3: the EXIT floor pad (Unlit, glowing) and the warm "skylight" above it.</summary>
        void DecorateGoal(GoalLayout goal, RoomLayout room, Transform zone)
        {
            var pad = new GameObject("ExitPad"); // paint on the floor, not a step: no collider
            pad.transform.SetParent(zone, false);
            pad.transform.localPosition = Vector3.up * 0.004f;
            pad.transform.localScale = new Vector3(goal.size.x, 0.006f, goal.size.z);
            pad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var padRenderer = pad.AddComponent<MeshRenderer>();
            padRenderer.sharedMaterial =
                GetOrCreateUnlitMaterial("MAT_Greybox_ExitPad", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.55f));
            padRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var label = new GameObject("ExitLabel");
            label.transform.SetParent(zone, false);
            label.transform.localPosition = Vector3.up * 0.012f;
            // Lying on the pad, upright for someone coming from the east looking west (you enter C through C_01 on its
            // east wall, facing west).
            label.transform.localRotation = Quaternion.Euler(90f, -90f, 0f);
            AddText(label, "EXIT", 0.5f, NullSpacePalette.Navy);

            var skylight = new GameObject("Skylight");
            skylight.transform.SetParent(zone, false);
            skylight.transform.localPosition = Vector3.up * (room.size.y - 0.05f);
            skylight.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = skylight.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = NullSpacePalette.Peach;
            light.intensity = 6f;
            light.range = room.size.y * 2.5f;
            light.spotAngle = 70f;
            light.innerSpotAngle = 35f;
            light.shadows = LightShadows.None;
        }

        internal static void BuildSign(SignLayout sign, Transform parent)
        {
            var go = new GameObject($"Sign_{sign.text.Replace(' ', '_')}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(sign.position, Quaternion.Euler(0f, sign.yawDegrees, 0f));
            AddText(go, sign.text, sign.letterHeight, NullSpacePalette.Navy);
        }

        /// <summary>
        /// Greybox lettering: a legacy TextMesh (3D, not uGUI) with the built-in font. Readable from local −Z, i.e. by
        /// a viewer looking along the object's +Z.
        /// </summary>
        static void AddText(GameObject go, string text, float letterHeight, Color color)
        {
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = letterHeight / 6.4f; // ~ 1 unit per 10 font-size points
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddRoomLight(Transform roomRoot, RoomLayout room)
        {
            var go = new GameObject("RoomLight");
            go.transform.SetParent(roomRoot, false);
            // Mid-height and soft: a light right under the ceiling blows out into a hotspot.
            // Rotatable rooms: hangs under the shell's lamp, so after a turn it lights from the side (GDD v1.1 §4.3, a
            // cue to which way the room went). Real-time only: shells move (§1.7).
            go.transform.localPosition = Vector3.up * (room.size.y * (room.IsRotatable ? 0.8f : 0.6f));
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.9f, 0.82f);
            light.range = Mathf.Max(room.size.x, room.size.z) * 1.5f;
            light.intensity = 1.5f;
            light.shadows = LightShadows.None;
        }

        static GreyboxMaterials CreateMaterials()
        {
            return new GreyboxMaterials
            {
                Floor = GetOrCreateMaterial("MAT_Greybox_Salmon", NullSpacePalette.Salmon),
                Wall = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                ApertureFrame = GetOrCreateMaterial("MAT_Greybox_Peach", NullSpacePalette.Peach),
                SensorSurface = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                DoorFrame = GetOrCreateMaterial("MAT_Greybox_SignalRed", NullSpacePalette.SignalRed),
                DoorFrameFixed = GetOrCreateMaterial("MAT_Greybox_Navy", NullSpacePalette.Navy),
                // Unlit so the linked film reads as light against the lit warm walls (a lit Peach blended into them).
                MembraneOpen = GetOrCreateUnlitMaterial("MAT_Greybox_MembraneOpen", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.4f)),
                Membrane = GetOrCreateMaterial("MAT_Greybox_Membrane", NullSpacePalette.Membrane),
                Band = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                BandLine = GetOrCreateMaterial("MAT_Greybox_Navy", NullSpacePalette.Navy),
                AxisDisc = GetOrCreateMaterial("MAT_Greybox_SignalRed", NullSpacePalette.SignalRed),
                Lamp = GetOrCreateUnlitMaterial("MAT_Greybox_Lamp", NullSpacePalette.Ivory),
                Glass = GetOrCreateShaderMaterial("MAT_Greybox_Glass", GlassShader),
                PathTile = GetOrCreateUnlitMaterial("MAT_Greybox_PathTile", NullSpacePalette.Peach),
                FoldPanel = GetOrCreateMaterial("MAT_Greybox_Ivory", NullSpacePalette.Ivory),
                FoldFrame = GetOrCreateMaterial("MAT_Greybox_FoldFrame", NullSpacePalette.Peach),
                FoldCrease = GetOrCreateMaterial("MAT_Greybox_FoldCrease", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Navy, 0.4f)),
            };
        }

        /// <summary>
        /// SYS-22 palette for SHD_RecursiveShaft: Ivory / Salmon walls, Navy door-frame rings and depth, Peach strips and
        /// vanishing-point light. Colours are always rewritten from <see cref="NullSpacePalette"/>; geometry values
        /// (spacing, fog) keep any tweak made on the asset.
        /// </summary>
        public static Material ConfigureRecursiveShaft(Material mat, bool architecture)
        {
            Color ivory = NullSpacePalette.Ivory, peach = NullSpacePalette.Peach, navy = NullSpacePalette.Navy;
            mat.SetColor("_WallColor", ivory);
            mat.SetColor("_WallShade", architecture ? Color.Lerp(NullSpacePalette.Salmon, peach, 0.35f) : NullSpacePalette.Salmon);
            mat.SetColor("_RingColor", navy);
            mat.SetColor("_StripColor", peach);
            mat.SetColor("_FogColor", architecture ? NullSpacePalette.NavyViolet : navy);
            mat.SetColor("_GlowColor", Color.Lerp(peach, ivory, 0.25f));
            Color film = Color.Lerp(peach, ivory, 0.4f);
            mat.SetColor("_FilmColor", new Color(film.r, film.g, film.b, 0.08f));
            mat.SetColor("_EdgeColor", Color.Lerp(peach, ivory, 0.4f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A material on one of our hand-written shaders, keeping any values tweaked on the asset.</summary>
        public static Material GetOrCreateShaderMaterial(string name, string shaderName)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{shaderName}' not found.");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Flat colour, unaffected by lighting: for things that should read as light sources.</summary>
        public static Material GetOrCreateUnlitMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                throw new InvalidOperationException("URP Unlit shader not found; is URP the active pipeline?");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.shaderKeywords = Array.Empty<string>();
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    throw new InvalidOperationException("URP Lit shader not found; is URP the active pipeline?");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }

    /// <summary>
    /// S7A: a level style that draws the SYS-35 power lamps and signs itself. Placement (names, parents, poses, the
    /// <see cref="PowerIndicator"/> wiring) stays in <see cref="PowerIndicatorDecor"/>; the look only adds renderers.
    /// </summary>
    public interface IPowerIndicatorStyle
    {
        IPowerIndicatorLook PowerIndicatorLook { get; }
    }

    public interface IPowerIndicatorLook
    {
        /// <summary>Material of a lit / unlit lamp (swapped onto the lamp renderers by <see cref="PowerIndicator"/>).</summary>
        Material Lit { get; }
        Material Unlit { get; }

        /// <summary>
        /// Gives the posed lamp object (socket space: x across, y = door up, z = out of the room; its back on the inner
        /// face of the frame head) its look. Returns the lens renderer, which must be on <paramref name="lamp"/> itself
        /// and carry a single material (it is swapped between <see cref="Lit"/> and <see cref="Unlit"/>).
        /// </summary>
        Renderer BuildLamp(GameObject lamp, DoorLayout door);

        /// <summary>
        /// Gives the posed sign (x across, y = the tray's up in its face, +z into the surface, origin
        /// <see cref="PowerIndicatorDecor.SignDepth"/>/2 off the surface) its look; returns the lamp renderer (a child
        /// named <c>Lamp</c>, single material).
        /// </summary>
        Renderer BuildSign(Transform sign, DoorLayout target);

        /// <summary>Called once after every lamp and sign of the level exists (e.g. to draw the power cables).</summary>
        void Finish(LevelBuildContext ctx);
    }

    /// <summary>
    /// S10B SYS-35 display, built after the level style for every style: a <see cref="PowerIndicator"/> lamp
    /// <c>PowerLamp_&lt;socketId&gt;</c> on the inner face of the head of every plate-powered socket's frame (under the
    /// room's DoorSockets, so it turns with the shell), and a sign <c>PowerSign_&lt;plateId&gt;</c> (door glyph + lamp of
    /// the same look) on the tray's surface, 0.3 m outside the tray frame towards the face centre (under the room's
    /// InteractionPoints). Renderers only, no colliders. Without a look (greybox): Unlit cubes.
    /// </summary>
    /// <summary>
    /// Door nameplates (2026-11-10 playtest: "every door shows its name and what it links to"). The gameplay builder makes
    /// the two text lines under every non-Cut socket; here every style gets the same legible look: a Navy board with Ivory
    /// lettering. A style that already has its own door plate (Art, Paper) calls <see cref="ShowLinkOnly"/> first: its plate
    /// carries the name, the nameplate keeps only the "→ partner" line (Navy, no board) just above it.
    /// </summary>
    public static class NameplateDecor
    {
        public const string BoardName = "Board";
        /// <summary>A style's own plate behind the two lines (School_v1: white enamel, Navy lettering): no greybox board.</summary>
        public const string StylePlateName = "StylePlate";

        public static void Build()
        {
            Material board = null;
            foreach (DoorNameplate plate in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform name = plate.transform.Find(GreyboxRoomBuilder.NameplateNameLine);
                Transform link = plate.transform.Find(GreyboxRoomBuilder.NameplateLinkLine);
                if (name == null || link == null || plate.transform.Find(BoardName) != null || plate.transform.Find(StylePlateName) != null) continue;
                if (!name.gameObject.activeSelf)
                {
                    link.GetComponent<TextMesh>().color = NullSpacePalette.Navy;
                    continue;
                }
                if (board == null) board = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_NameplateBoard", NullSpacePalette.Navy);
                name.GetComponent<TextMesh>().color = NullSpacePalette.Ivory;
                link.GetComponent<TextMesh>().color = NullSpacePalette.Ivory;
                // Board centre between the two lines, just behind the letters (+Z = into the wall).
                float centre = (name.localPosition.y + link.localPosition.y) * 0.5f + 0.02f;
                var go = new GameObject(BoardName);
                go.transform.SetParent(plate.transform, false);
                go.transform.localPosition = new Vector3(0f, centre, 0.012f);
                go.transform.localScale = new Vector3(GreyboxRoomBuilder.NameplateWidth, GreyboxRoomBuilder.NameplateHeight, 0.01f);
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = board;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// For a style with its own door plate: hide the nameplate's name line and put the link line at
        /// <paramref name="linkY"/> (socket space, along door-up) above the style's plate.
        /// </summary>
        /// <summary>
        /// Like <see cref="ShowLinkOnly(Transform, float, float)"/>, but the link line sits on the same row as the style's
        /// plate, left-aligned <paramref name="leftX"/> to the right of the door's centre line at height <paramref name="rowY"/>
        /// (one 0.5 m row instead of two: fits over a level sign in a 4 m room).
        /// </summary>
        public static void ShowLinkBeside(Transform socket, float leftX, float rowY, float standOff)
        {
            ShowLinkOnly(socket, rowY, standOff);
            Transform plate = socket.Find(GreyboxRoomBuilder.NameplateName);
            if (plate == null) return;
            Transform link = plate.Find(GreyboxRoomBuilder.NameplateLinkLine);
            link.localPosition = new Vector3(leftX, 0f, 0f);
            TextMesh text = link.GetComponent<TextMesh>();
            text.anchor = TextAnchor.MiddleLeft;
            text.alignment = TextAlignment.Left;
        }

        public static void ShowLinkOnly(Transform socket, float linkY, float standOff = 0f)
        {
            Transform plate = socket.Find(GreyboxRoomBuilder.NameplateName);
            if (plate == null) return;
            plate.Find(GreyboxRoomBuilder.NameplateNameLine).gameObject.SetActive(false);
            Transform link = plate.Find(GreyboxRoomBuilder.NameplateLinkLine);
            link.localPosition = Vector3.zero;
            plate.localPosition = new Vector3(0f, linkY, plate.localPosition.z - standOff);
        }

        /// <summary>The player-facing name of a door (same as the scanner): room-local "&lt;room&gt;-&lt;n&gt;".</summary>
        public static string DisplayName(RoomLayout room, string socketId) =>
            DoorLabels.DisplayNames(new LevelLayout { levelId = room.roomId, rooms = new System.Collections.Generic.List<RoomLayout> { room } })[socketId];
    }

    /// <summary>
    /// Playtest 2026-11-12: the lettering above a wall door came from four places that never looked at each other
    /// (the pass-rule gate sign, a style's room plate, the nameplate's link line, the level's own <c>signs</c>), so in
    /// 4 m rooms they were drawn on top of each other. Runs last in <see cref="LevelPresentationBuilder.Decorate"/>:
    /// for every wall door the generated labels form one block (gate sign at the bottom, name plate + link above) that
    /// goes straight above the lintel if it fits there, else above whatever already hangs there, else beside the door
    /// at eye height; failing that the gate sign stays above and the name block goes beside. The level's own signs,
    /// other doors, windows, power signs and numerals are obstacles and never move. Only moves within the wall plane
    /// (socket x / y), so depth, facing and colliders are untouched.
    /// </summary>
    public static class DoorLabelLayout
    {
        public const float Gap = 0.06f, EdgeMargin = 0.08f, EyeHeight = 1.7f;

        struct Rect2
        {
            public float xMin, xMax, yMin, yMax;
            public Rect2(float x0, float x1, float y0, float y1) { xMin = x0; xMax = x1; yMin = y0; yMax = y1; }
            public float W => xMax - xMin;
            public float H => yMax - yMin;
            public Rect2 Moved(float dx, float dy) => new Rect2(xMin + dx, xMax + dx, yMin + dy, yMax + dy);
            public bool Overlaps(Rect2 o, float pad) =>
                xMin < o.xMax + pad && o.xMin < xMax + pad && yMin < o.yMax + pad && o.yMin < yMax + pad;
            public bool Inside(Rect2 o, float margin) =>
                xMin >= o.xMin + margin && xMax <= o.xMax - margin && yMin >= o.yMin + margin && yMax <= o.yMax - margin;
            public static Rect2 Union(Rect2 a, Rect2 b) =>
                new Rect2(Mathf.Min(a.xMin, b.xMin), Mathf.Max(a.xMax, b.xMax), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.yMax, b.yMax));
        }

        /// <summary>A rigid set of transforms moved together, with its renderers' extent in socket space.</summary>
        sealed class Unit
        {
            public readonly List<Transform> Parts = new List<Transform>();
            public readonly List<Rect2> Pieces = new List<Rect2>();
            public Rect2 Rect;
            public bool Valid;
        }

        public static bool IsLabel(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (n == GreyboxRoomBuilder.NameplateName || n == GreyboxRoomBuilder.GateSignName || n == ArtLevelNumeral.ObjectName
                    || n.StartsWith(PowerIndicator.SignPrefix, StringComparison.Ordinal) || n.StartsWith("RoomPlate_", StringComparison.Ordinal)
                    || n.StartsWith("Sign_", StringComparison.Ordinal))
                    return true;
            }
            return t.TryGetComponent(out TextMesh _);
        }

        static bool InPlane(Transform socket, Bounds b, out Rect2 rect)
        {
            rect = default;
            Vector3 c = b.center, e = b.extents;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = socket.InverseTransformPoint(c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
            }
            rect = new Rect2(x0, x1, y0, y1);
            // On this wall: thin across the wall and within half a metre of its centre plane (room side or frame).
            return z1 - z0 < 0.3f && z1 > -0.6f && z0 < 0.3f;
        }

        static Rect2 PointsRect(Transform socket, IEnumerable<Vector3> world)
        {
            var r = new Rect2(float.MaxValue, float.MinValue, float.MaxValue, float.MinValue);
            foreach (Vector3 w in world)
            {
                Vector3 p = socket.InverseTransformPoint(w);
                r = new Rect2(Mathf.Min(r.xMin, p.x), Mathf.Max(r.xMax, p.x), Mathf.Min(r.yMin, p.y), Mathf.Max(r.yMax, p.y));
            }
            return r;
        }

        static void AddRenderers(Unit unit, Transform socket, Transform t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return;
            unit.Parts.Add(t);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || (r.TryGetComponent(out TextMesh tm) && string.IsNullOrWhiteSpace(tm.text))) continue;
                InPlane(socket, r.bounds, out Rect2 rect);
                unit.Pieces.Add(rect);
                unit.Rect = unit.Valid ? Rect2.Union(unit.Rect, rect) : rect;
                unit.Valid = true;
            }
        }

        static void Move(Unit unit, Transform socket, float dx, float dy)
        {
            if (!unit.Valid || (Mathf.Abs(dx) < 1e-5f && Mathf.Abs(dy) < 1e-5f)) return;
            Vector3 delta = socket.TransformVector(new Vector3(dx, dy, 0f));
            foreach (Transform t in unit.Parts) t.position += delta;
            unit.Rect = unit.Rect.Moved(dx, dy);
        }

        /// <summary>
        /// True when one of the level's signs hangs over this door (its column, up to 1.6 m above the lintel) and
        /// carries every line of the gate sign's text ("BOX ONLY" under a "P1 / BOX ONLY" sign).
        /// </summary>
        static bool RepeatedByLevelSign(Transform root, Transform socket, DoorLayout door, Transform gateSign)
        {
            if (!gateSign.TryGetComponent(out TextMesh gateText) || string.IsNullOrWhiteSpace(gateText.text)) return false;
            string[] lines = gateText.text.Split('\n').Select(l => l.Trim().Replace(' ', '_')).Where(l => l.Length > 0).ToArray();
            float half = door.width * 0.5f + door.frameThickness + ColumnSurround, lintel = door.height + door.frameThickness;
            foreach (Renderer r in root.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
            {
                Transform sign = r.transform;
                while (sign != null && !sign.name.StartsWith("Sign_", StringComparison.Ordinal)) sign = sign.parent;
                if (sign == null || !InPlane(socket, r.bounds, out Rect2 rect)) continue;
                if (rect.xMax < -half || rect.xMin > half || rect.yMin < lintel - 0.05f || rect.yMin > lintel + 1.6f) continue;
                string text = sign.name.Substring(5) + (sign.TryGetComponent(out TextMesh tm) ? "|" + tm.text.Replace(' ', '_') : "");
                if (lines.All(l => text.Contains(l))) return true;
            }
            return false;
        }

        /// <summary>Clear wall each side of a door frame above the lintel (the Art door surround; pilasters start beyond).</summary>
        public const float ColumnSurround = 0.30f;

        public static void Arrange(LevelBuildContext ctx)
        {
            if (Environment.GetEnvironmentVariable("NULLSPACE_DOORLABELS_OFF") == "1") return; // before/after captures only
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                if (sockets == null) continue;
                foreach (DoorLayout door in room.doors)
                {
                    if (door.IsHatch || door.IsCut) continue;
                    Transform socket = sockets.Find(door.socketId);
                    if (socket != null) ArrangeDoor(ctx, room, root, geometry, socket, door);
                }
            }
        }

        static void ArrangeDoor(LevelBuildContext ctx, RoomLayout room, Transform root, Transform geometry, Transform socket, DoorLayout door)
        {
            Transform gateSign = socket.Find(GreyboxRoomBuilder.GateSignName);
            if (gateSign != null && RepeatedByLevelSign(root, socket, door, gateSign))
                gateSign.gameObject.SetActive(false); // the level's own sign over this door already says it
            TextMesh link = socket.Find($"{GreyboxRoomBuilder.NameplateName}/{GreyboxRoomBuilder.NameplateLinkLine}")?.GetComponent<TextMesh>();
            if (link != null && !link.gameObject.activeInHierarchy) link = null;
            string widest = DoorNameplate.LinkText(DoorLabels.DisplayNames(ctx.Level).Values.OrderByDescending(n => n.Length).FirstOrDefault() ?? "");

            // Measure the units, the link line at its widest (any door of the level may become the partner at runtime).
            Unit gate = null, name = null;
            void Measure()
            {
                gate = new Unit();
                AddRenderers(gate, socket, gateSign);
                string kept = link != null ? link.text : null;
                if (link != null) link.text = widest;
                name = new Unit();
                AddRenderers(name, socket, socket.Find(GreyboxRoomBuilder.NameplateName));
                if (geometry != null) AddRenderers(name, socket, geometry.Find($"RoomPlate_{door.socketId}"));
                if (link != null) link.text = kept;
            }
            Measure();
            if (!gate.Valid && !name.Valid) return;
            var mine = new HashSet<Transform>(gate.Parts.Concat(name.Parts));

            // The wall face in socket space (the room's inner box projected on the door plane).
            Vector3 h = room.size * 0.5f;
            var corners = new List<Vector3>();
            for (int i = 0; i < 8; i++)
                corners.Add(root.TransformPoint(new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? 0f : room.size.y, (i & 4) == 0 ? -h.z : h.z)));
            Rect2 wall = PointsRect(socket, corners);

            var obstacles = new List<Rect2>();
            foreach (Renderer r in root.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
            {
                if (!r.enabled || mine.Any(m => r.transform.IsChildOf(m)) || !IsLabel(r.transform)) continue;
                if (r.TryGetComponent(out TextMesh tm) && string.IsNullOrWhiteSpace(tm.text)) continue;
                if (InPlane(socket, r.bounds, out Rect2 rect)) obstacles.Add(rect);
            }
            // Door openings with their frames (this one included), and windows, on this wall.
            foreach (Transform other in socket.parent)
            {
                DoorLayout d = room.doors.FirstOrDefault(x => x.socketId == other.name);
                if (d == null || d.IsHatch) continue;
                Vector3 local = socket.InverseTransformPoint(other.position);
                if (Mathf.Abs(local.z) > 0.3f || Vector3.Dot(other.forward, socket.forward) < 0.9f) continue;
                float hw = d.width * 0.5f + d.frameThickness;
                obstacles.Add(PointsRect(socket, new[]
                {
                    other.TransformPoint(new Vector3(-hw, 0f, 0f)), other.TransformPoint(new Vector3(hw, d.height + d.frameThickness, 0f)),
                }));
            }
            foreach (WindowLayout w in room.windows)
            {
                float a0 = w.Min, a1 = w.Max, y0 = w.elevation - w.frameThickness, y1 = w.elevation + w.height + w.frameThickness;
                Vector3 P(float along, float y) => root.TransformPoint(
                    w.Side == WallSide.North ? new Vector3(along, y, h.z) : w.Side == WallSide.South ? new Vector3(along, y, -h.z)
                    : w.Side == WallSide.East ? new Vector3(h.x, y, along) : new Vector3(-h.x, y, along));
                Vector3 c = socket.InverseTransformPoint(P((a0 + a1) * 0.5f, (y0 + y1) * 0.5f));
                if (Mathf.Abs(c.z) > 0.3f) continue;
                obstacles.Add(PointsRect(socket, new[] { P(a0, y0), P(a1, y1) }));
            }

            // Already clear of everything (most doors): leave the style's own placement alone.
            // (Piece by piece: a style may put a unit's parts apart, e.g. plate beside and link above a rotated door.)
            if (!gate.Pieces.Concat(name.Pieces).Any(p => obstacles.Any(o => o.Overlaps(p, 0f)))
                && !gate.Pieces.Any(g => name.Pieces.Any(n => n.Overlaps(g, 0f))))
                return;

            float lintel = door.height + door.frameThickness;
            float side = door.width * 0.5f + door.frameThickness + 2f * Gap + 0.01f;
            // Above the lintel the labels stay in the door's column (Art: pilasters stand just outside the surround).
            float column = door.width * 0.5f + door.frameThickness + ColumnSurround + 0.01f;
            bool Free(Rect2 r) => r.Inside(wall, EdgeMargin) && !obstacles.Any(o => o.Overlaps(r, Gap));
            bool InColumn(Rect2 r) => r.xMin >= -column && r.xMax <= column;
            void Place(Unit u, float cx, float bottom)
            {
                if (u.Valid) Move(u, socket, cx - (u.Rect.xMin + u.Rect.xMax) * 0.5f, bottom - u.Rect.yMin);
            }
            // Bottoms to try above the lintel: right on it, then just above each obstacle in the door's column.
            IEnumerable<float> Bottoms(float width, float cx) => new[] { lintel + Gap + 0.01f }.Concat(obstacles
                .Where(o => o.xMin < cx + width * 0.5f + Gap && o.xMax > cx - width * 0.5f - Gap && o.yMax > lintel)
                .Select(o => o.yMax + Gap + 0.01f).OrderBy(y => y));
            // Beside the frame: centred near eye height, clamped to stay above the floor.
            IEnumerable<float> SideCentres(float width) => new[] { side + width * 0.5f, -(side + width * 0.5f) };
            IEnumerable<float> SideBottoms(float height) =>
                new[] { EyeHeight - height * 0.5f, lintel - height, 0.6f, lintel + Gap }.Select(y => Mathf.Max(0.3f, y));

            // One block: gate sign at the bottom, name block above. phase 0 = above the lintel, 1 = beside, 2 = split.
            bool Solve(int phase)
            {
                float gateH = gate.Valid ? gate.Rect.H : 0f, nameH = name.Valid ? name.Rect.H : 0f;
                float blockH = gateH + nameH + (gate.Valid && name.Valid ? Gap : 0f);
                float blockW = Mathf.Max(gate.Valid ? gate.Rect.W : 0f, name.Valid ? name.Rect.W : 0f);
                Rect2 Block(float cx, float bottom) => new Rect2(cx - blockW * 0.5f, cx + blockW * 0.5f, bottom, bottom + blockH);
                bool PlaceBlock(float cx, float bottom)
                {
                    Place(gate, cx, bottom);
                    Place(name, cx, bottom + (gate.Valid ? gateH + Gap : 0f));
                    return true;
                }
                if (phase == 0)
                {
                    // Centred on the door, then slid beside whatever hangs above the door.
                    var centres = new List<float> { 0f };
                    foreach (Rect2 o in obstacles.Where(o => o.yMin > lintel - 0.01f && o.xMin < side && o.xMax > -side))
                    {
                        centres.Add(o.xMax + Gap + 0.01f + blockW * 0.5f);
                        centres.Add(o.xMin - Gap - 0.01f - blockW * 0.5f);
                    }
                    foreach (float cx in centres.OrderBy(Mathf.Abs))
                        foreach (float bottom in Bottoms(blockW, cx))
                            if (InColumn(Block(cx, bottom)) && Free(Block(cx, bottom))) return PlaceBlock(cx, bottom);
                    return false;
                }
                if (phase == 1)
                {
                    foreach (float cx in SideCentres(blockW))
                        foreach (float bottom in SideBottoms(blockH))
                            if (Free(Block(cx, bottom))) return PlaceBlock(cx, bottom);
                    return false;
                }
                // Split: the gate sign keeps the lintel, the name block goes beside.
                if (!gate.Valid || !name.Valid) return false;
                Rect2 Sized(Unit u, float cx, float bottom) => new Rect2(cx - u.Rect.W * 0.5f, cx + u.Rect.W * 0.5f, bottom, bottom + u.Rect.H);
                foreach (float gb in Bottoms(gate.Rect.W, 0f))
                {
                    if (!InColumn(Sized(gate, 0f, gb)) || !Free(Sized(gate, 0f, gb))) continue;
                    obstacles.Add(Sized(gate, 0f, gb));
                    foreach (float cx in SideCentres(name.Rect.W))
                        foreach (float nb in SideBottoms(name.Rect.H))
                            if (Free(Sized(name, cx, nb))) { Place(gate, 0f, gb); Place(name, cx, nb); return true; }
                    obstacles.RemoveAt(obstacles.Count - 1);
                }
                return false;
            }

            // A style may put the link on the plate's row (Art); stacking it above the plate is the narrower fallback.
            bool row = link != null && link.anchor == TextAnchor.MiddleLeft;
            Vector3 rowLink = link != null ? link.transform.localPosition : Vector3.zero;
            void Shape(bool asRow)
            {
                if (!row) return;
                link.anchor = asRow ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                link.alignment = asRow ? TextAlignment.Left : TextAlignment.Center;
                link.transform.localPosition = asRow ? rowLink : new Vector3(0f, 0.45f, 0f);
                Measure();
            }
            for (int phase = 0; phase < 3; phase++)
            {
                Shape(true);
                if (Solve(phase)) return;
                if (!row) continue;
                Shape(false);
                if (Solve(phase)) return;
            }
            Shape(true);
            Debug.LogWarning($"[DoorLabelLayout] {ctx.Level.levelId}/{door.socketId}: no free wall space for the door's labels; left in place.");
        }
    }

    public static class PowerIndicatorDecor
    {
        public const float LampWidth = 0.5f, LampHeight = 0.1f, LampDepth = 0.04f;
        public const float SignSize = 0.7f, SignGap = 0.3f, SignDepth = 0.02f;
        public const float WallFrameExtraDepth = 0.1f; // GreyboxRoomSolver: wall door frames are wall thickness + 0.1 deep

        /// <summary>Sockets powered by any plate of the level, in first-mention order.</summary>
        public static List<string> PoweredSockets(LevelLayout level)
        {
            var powered = new List<string>();
            foreach (RoomLayout room in level.rooms)
                foreach (FixtureLayout fixture in room.fixtures)
                    if (fixture.HasPlate)
                        foreach (string id in fixture.plate.powers)
                            if (!powered.Contains(id)) powered.Add(id);
            return powered;
        }

        /// <summary>Room-local pose of a sign (see <see cref="Build"/>): position, rotation.</summary>
        public static (Vector3 position, Quaternion rotation) SignPose(RoomLayout room, FixtureLayout fixture)
        {
            var g = GreyboxRoomSolver.GetTrayGeometry(room, fixture);
            float side = Vector3.Dot(g.InnerCenter, g.Tangent);
            Vector3 toward = side > 0f ? -g.Tangent : g.Tangent; // towards the middle of the face
            float reach = fixture.inner * 0.5f + fixture.rim + SignGap + SignSize * 0.5f;
            // Sign space: x across, y = the tray's "up" in its face, +z into the surface.
            return (g.InnerCenter + toward * reach + g.InwardNormal * (SignDepth * 0.5f),
                Quaternion.LookRotation(-g.InwardNormal, g.Vertical));
        }

        public static void Build(LevelBuildContext ctx, IPowerIndicatorLook look = null)
        {
            LevelLayout level = ctx.Level;
            List<string> powered = PoweredSockets(level);
            if (powered.Count == 0) return;

            Material lit, unlit, board = null, glyph = null;
            if (look != null)
            {
                lit = look.Lit;
                unlit = look.Unlit;
            }
            else
            {
                lit = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOn", PowerIndicator.LitColor);
                unlit = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOff", PowerIndicator.UnlitColor);
                board = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerSignBoard", NullSpacePalette.Ivory);
                glyph = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerSignGlyph", NullSpacePalette.SignalRed);
            }

            foreach (string socketId in powered)
            {
                RoomLayout room = level.rooms.First(r => r.doors.Any(d => d.socketId == socketId));
                DoorLayout door = room.doors.First(d => d.socketId == socketId);
                Transform sockets = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.DoorSocketsName);
                Transform socket = sockets.Find(socketId);
                float frameDepth = room.wallThickness + (door.IsHatch ? 0f : WallFrameExtraDepth);
                // Socket space: x across, y = door up (sill -> lintel), z = out of the room.
                Vector3 local = new Vector3(0f, door.height + door.frameThickness * 0.5f, -(frameDepth + LampDepth) * 0.5f);
                Vector3 position = socket.localPosition + socket.localRotation * local;
                Renderer lens;
                if (look == null)
                {
                    lens = Cube($"{PowerIndicator.LampPrefix}{socketId}", sockets, position, socket.localRotation,
                        new Vector3(LampWidth, LampHeight, LampDepth), unlit).GetComponent<Renderer>();
                }
                else
                {
                    var lampGo = new GameObject($"{PowerIndicator.LampPrefix}{socketId}");
                    lampGo.transform.SetParent(sockets, false);
                    lampGo.transform.localPosition = position;
                    lampGo.transform.localRotation = socket.localRotation;
                    lens = look.BuildLamp(lampGo, door);
                }
                lens.gameObject.AddComponent<PowerIndicator>().Configure(socketId, new[] { lens }, lit, unlit, door.powered);
            }

            foreach (RoomLayout room in level.rooms)
            {
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (!fixture.HasPlate || fixture.plate.powers.Count == 0) continue;
                    Transform parent = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.InteractionPointsName);
                    var sign = new GameObject($"{PowerIndicator.SignPrefix}{fixture.plate.id}").transform;
                    sign.SetParent(parent, false);
                    (sign.localPosition, sign.localRotation) = SignPose(room, fixture);

                    string target = fixture.plate.powers[0];
                    DoorLayout targetDoor = level.rooms.SelectMany(r => r.doors).First(d => d.socketId == target);
                    Renderer signLamp;
                    if (look == null)
                    {
                        float front = -(SignDepth * 0.5f + 0.01f);
                        Cube("Board", sign, Vector3.zero, Quaternion.identity, new Vector3(SignSize, SignSize, SignDepth), board);
                        Cube("Glyph_JambL", sign, new Vector3(-0.15f, -0.08f, front), Quaternion.identity, new Vector3(0.05f, 0.4f, 0.02f), glyph);
                        Cube("Glyph_JambR", sign, new Vector3(0.15f, -0.08f, front), Quaternion.identity, new Vector3(0.05f, 0.4f, 0.02f), glyph);
                        Cube("Glyph_Head", sign, new Vector3(0f, 0.145f, front), Quaternion.identity, new Vector3(0.35f, 0.05f, 0.02f), glyph);
                        signLamp = Cube("Lamp", sign, new Vector3(0f, 0.215f, front), Quaternion.identity,
                            new Vector3(0.22f, 0.045f, 0.03f), unlit).GetComponent<Renderer>();
                    }
                    else
                    {
                        signLamp = look.BuildSign(sign, targetDoor);
                    }
                    sign.gameObject.AddComponent<PowerIndicator>().Configure(target, new[] { signLamp }, lit, unlit,
                        targetDoor.powered);
                }
            }
            look?.Finish(ctx);
        }

        static GameObject Cube(string name, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 scale,
            Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
