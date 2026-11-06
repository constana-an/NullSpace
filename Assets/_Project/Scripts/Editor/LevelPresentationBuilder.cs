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
    /// Picks the style for each level from <see cref="StylesPath"/> (levelId → style name, falling back to the
    /// file's default and then to Greybox). Styles are registered in <see cref="Create"/>.
    /// </summary>
    public static class LevelPresentationBuilder
    {
        public const string StylesPath = "Assets/_Project/Data/Styles/LevelStyles.json";
        public const string GreyboxStyleName = "Greybox";

        [Serializable]
        class StyleTable
        {
            public string defaultStyle = GreyboxStyleName;
            public List<Entry> levels = new List<Entry>();

            [Serializable]
            public class Entry
            {
                public string levelId;
                public string style;
            }
        }

        /// <summary>Style name per levelId, read once per generation run.</summary>
        public static Func<string, ILevelStyle> LoadStyles()
        {
            StyleTable table = File.Exists(StylesPath)
                ? JsonUtility.FromJson<StyleTable>(File.ReadAllText(StylesPath))
                : new StyleTable();
            var cache = new Dictionary<string, ILevelStyle>();
            return levelId =>
            {
                string name = table.levels.FirstOrDefault(e => e.levelId == levelId)?.style ?? table.defaultStyle;
                if (!cache.TryGetValue(name, out ILevelStyle style))
                {
                    // Art_v1 and Art_v2 write the same generated materials / volume profile: one per run.
                    bool art = name == ArtLevelStyle.StyleName || name == ArtLevelStyle.StyleNameV2;
                    if (art && cache.Keys.Any(k => k != name && (k == ArtLevelStyle.StyleName || k == ArtLevelStyle.StyleNameV2)))
                        throw new InvalidOperationException($"{StylesPath}: Art_v1 and Art_v2 cannot be mixed in one generation run.");
                    cache[name] = style = Create(name);
                }
                return style;
            };
        }

        static ILevelStyle Create(string name)
        {
            switch (name)
            {
                case GreyboxStyleName: return new GreyboxLevelStyle();
                case ArtLevelStyle.StyleName: return new ArtLevelStyle();
                case ArtLevelStyle.StyleNameV2: return new ArtLevelStyle(v2: true);
                default: throw new ArgumentException($"Unknown level style '{name}' in {StylesPath}.");
            }
        }

        /// <summary>Runs the style's decoration and fails if it touched collision.</summary>
        public static void Decorate(ILevelStyle style, LevelBuildContext ctx)
        {
            string before = ColliderSignature();
            style.Decorate(ctx);
            PowerIndicatorDecor.Build(ctx); // S10B SYS-35: same lamps and signs in every style
            if (ColliderSignature() != before)
                throw new InvalidOperationException($"Level style '{style.Name}' changed colliders in '{ctx.Level.levelId}'.");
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

        public void Decorate(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
                if (room.ceiling) AddRoomLight(ctx.Rooms[room.roomId], room);
            // An ending goal (SYS-33) is a trigger at the edge of the facade: no EXIT pad or skylight.
            foreach (var (goal, room, zone) in ctx.Goals)
                if (!goal.ending) DecorateGoal(goal, room, zone.transform);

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

            ctx.PlayerCamera.clearFlags = CameraClearFlags.SolidColor;
            ctx.PlayerCamera.backgroundColor = NullSpacePalette.Peach;
            if (ctx.RotationPreview != null) ctx.RotationPreview.LineMaterial = m_PreviewLine;
            ctx.Graph.MembraneSealed = m_Materials.Membrane;
            ctx.Graph.MembraneOpen = m_Materials.MembraneOpen;
            ctx.Graph.MembraneOffline = GetOrCreateUnlitMaterial("MAT_Greybox_MembraneOffline", NullSpacePalette.Navy);
            // Referenced by RoomGraphManager in every scene, so the shader ships in builds without Always Included.
            ctx.Graph.MembraneRecursive = ConfigureRecursiveShaft(
                GetOrCreateShaderMaterial(RecursiveMembraneMaterial, RecursiveShaftShader), architecture: false);

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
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

        static void BuildSign(SignLayout sign, Transform parent)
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
    /// S10B SYS-35 display, built after the level style for every style: a <see cref="PowerIndicator"/> lamp
    /// <c>PowerLamp_&lt;socketId&gt;</c> on the inner face of the head of every plate-powered socket's frame (under the
    /// room's DoorSockets, so it turns with the shell), and a sign <c>PowerSign_&lt;plateId&gt;</c> (door glyph + lamp of
    /// the same look) on the tray's surface, 0.3 m outside the tray frame towards the face centre (under the room's
    /// InteractionPoints). Renderers only, Unlit materials, no colliders.
    /// </summary>
    public static class PowerIndicatorDecor
    {
        public const float LampWidth = 0.5f, LampHeight = 0.1f, LampDepth = 0.04f;
        public const float SignSize = 0.7f, SignGap = 0.3f, SignDepth = 0.02f;
        const float WallFrameExtraDepth = 0.1f; // GreyboxRoomSolver: wall door frames are wall thickness + 0.1 deep

        public static void Build(LevelBuildContext ctx)
        {
            LevelLayout level = ctx.Level;
            var powered = new List<string>();
            foreach (RoomLayout room in level.rooms)
                foreach (FixtureLayout fixture in room.fixtures)
                    if (fixture.HasPlate)
                        foreach (string id in fixture.plate.powers)
                            if (!powered.Contains(id)) powered.Add(id);
            if (powered.Count == 0) return;

            Material lit = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOn", PowerIndicator.LitColor);
            Material unlit = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOff", PowerIndicator.UnlitColor);
            Material board = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerSignBoard", NullSpacePalette.Ivory);
            Material glyph = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerSignGlyph", NullSpacePalette.SignalRed);

            foreach (string socketId in powered)
            {
                RoomLayout room = level.rooms.First(r => r.doors.Any(d => d.socketId == socketId));
                DoorLayout door = room.doors.First(d => d.socketId == socketId);
                Transform sockets = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.DoorSocketsName);
                Transform socket = sockets.Find(socketId);
                float frameDepth = room.wallThickness + (door.IsHatch ? 0f : WallFrameExtraDepth);
                // Socket space: x across, y = door up (sill -> lintel), z = out of the room.
                Vector3 local = new Vector3(0f, door.height + door.frameThickness * 0.5f, -(frameDepth + LampDepth) * 0.5f);
                GameObject lamp = Cube($"{PowerIndicator.LampPrefix}{socketId}", sockets,
                    socket.localPosition + socket.localRotation * local, socket.localRotation,
                    new Vector3(LampWidth, LampHeight, LampDepth), unlit);
                lamp.AddComponent<PowerIndicator>().Configure(socketId, new[] { lamp.GetComponent<Renderer>() }, lit, unlit, door.powered);
            }

            foreach (RoomLayout room in level.rooms)
            {
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (!fixture.HasPlate || fixture.plate.powers.Count == 0) continue;
                    var g = GreyboxRoomSolver.GetTrayGeometry(room, fixture);
                    float side = Vector3.Dot(g.InnerCenter, g.Tangent);
                    Vector3 toward = side > 0f ? -g.Tangent : g.Tangent; // towards the middle of the face
                    float reach = fixture.inner * 0.5f + fixture.rim + SignGap + SignSize * 0.5f;
                    Transform parent = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.InteractionPointsName);
                    var sign = new GameObject($"{PowerIndicator.SignPrefix}{fixture.plate.id}").transform;
                    sign.SetParent(parent, false);
                    sign.localPosition = g.InnerCenter + toward * reach + g.InwardNormal * (SignDepth * 0.5f);
                    // Sign space: x across, y = the tray's "up" in its face, +z into the surface.
                    sign.localRotation = Quaternion.LookRotation(-g.InwardNormal, g.Vertical);

                    float front = -(SignDepth * 0.5f + 0.01f);
                    Cube("Board", sign, Vector3.zero, Quaternion.identity, new Vector3(SignSize, SignSize, SignDepth), board);
                    Cube("Glyph_JambL", sign, new Vector3(-0.15f, -0.08f, front), Quaternion.identity, new Vector3(0.05f, 0.4f, 0.02f), glyph);
                    Cube("Glyph_JambR", sign, new Vector3(0.15f, -0.08f, front), Quaternion.identity, new Vector3(0.05f, 0.4f, 0.02f), glyph);
                    Cube("Glyph_Head", sign, new Vector3(0f, 0.145f, front), Quaternion.identity, new Vector3(0.35f, 0.05f, 0.02f), glyph);
                    GameObject signLamp = Cube("Lamp", sign, new Vector3(0f, 0.215f, front), Quaternion.identity,
                        new Vector3(0.22f, 0.045f, 0.03f), unlit);
                    string target = fixture.plate.powers[0];
                    bool initial = level.rooms.SelectMany(r => r.doors).First(d => d.socketId == target).powered;
                    sign.gameObject.AddComponent<PowerIndicator>().Configure(target, new[] { signLamp.GetComponent<Renderer>() },
                        lit, unlit, initial);
                }
            }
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
