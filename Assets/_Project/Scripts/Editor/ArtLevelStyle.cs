using System;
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
    public sealed class ArtLevelStyle : ILevelStyle
    {
        public const string StyleName = "Art_v1";
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/SO_LevelStyle_Art_v1.asset";
        public const string VolumeProfilePath = "Assets/Settings/ArtVolume_Profile.asset";
        public const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        public const string FlatShader = "NullSpace/SHD_Stylized_Flat";
        public const string SkyShader = "NullSpace/SHD_Sky";
        public const string MaterialPrefix = "MAT_Art_";
        public const string VolumeName = "ArtVolume";
        public const string SunName = "Sun";

        readonly ArtKit m_Kit = new ArtKit();
        readonly ArtMaterials m_Mats;
        readonly ArtPartRenderer m_Renderer;
        readonly LevelStyleSettings m_Settings;

        public ArtLevelStyle()
        {
            m_Settings = LoadOrCreateSettings();
            m_Kit.Validate();
            m_Mats = CreateMaterials(m_Settings);
            m_Renderer = new ArtPartRenderer(m_Kit, m_Mats);
            EnsureOutlineFeature();
        }

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Renderer;

        public static Vector3 TowardSun(LevelStyleSettings s)
        {
            float el = s.sunElevation * Mathf.Deg2Rad, az = s.sunAzimuthFromEast * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), -Mathf.Cos(el) * Mathf.Sin(az)).normalized;
        }

        public void Decorate(LevelBuildContext ctx)
        {
            LevelStyleSettings s = m_Settings;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                Transform root = ctx.Rooms[room.roomId];
                // Rooms the sun reaches through a skylight get no lamp: the sun shafts are their key light (C-6 / C-14).
                bool skylit = !room.IsRotatable && HasSkylight(room, ctx);
                if (room.ceiling && !skylit) AddRoomLight(root, room, s, SunEntersThroughWindows(room, s) ? s.sunRoomLampFactor : 1f);
                if (s.windowShafts) AddWindowShafts(root, room, s);
                if (!room.IsRotatable)
                {
                    AddSkylight(root, room, ctx.Goals.FirstOrDefault(g => g.room == room).goal);
                    AddBaseboards(root, room);
                }
                AddRoomPlates(root, room);
                Debug.Log($"[ArtLevelStyle] {ctx.Level.levelId}/{room.roomId}: {CountTriangles(root)} triangles");
            }
            foreach (var (goal, room, zone) in ctx.Goals) DecorateGoal(goal, room, zone.transform, s);

            if (ctx.Level.signs.Count > 0)
            {
                var signsRoot = new GameObject(GreyboxLevelStyle.SignsRootName).transform;
                foreach (SignLayout sign in ctx.Level.signs) BuildSign(sign, signsRoot);
            }

            foreach (var (_, go) in ctx.Interactables)
            {
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                go.GetComponent<Renderer>().sharedMaterial = m_Mats.Wall;
            }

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

            ctx.PlayerCamera.clearFlags = CameraClearFlags.Skybox;
            ctx.PlayerCamera.backgroundColor = NullSpacePalette.Peach;
            ctx.PlayerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (ctx.RotationPreview != null)
                ctx.RotationPreview.LineMaterial = GetOrCreateMaterial("MAT_Preview_Line", GreyboxLevelStyle.PreviewLineShader);
            ctx.Graph.MembraneSealed = m_Mats.Membrane;
            ctx.Graph.MembraneOpen = m_Mats.MembraneOpen;

            var volumeGo = new GameObject(VolumeName);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = CreateVolumeProfile(s);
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
        static bool HasSkylight(RoomLayout room, LevelBuildContext ctx) =>
            SkylightRect(room, ctx.Goals.FirstOrDefault(g => g.room == room).goal, out _);

        static bool SkylightRect(RoomLayout room, GoalLayout goal, out Rect hole)
        {
            hole = default;
            if (!room.ceiling || room.IsRotatable || room.doors.Any(d => d.Side == WallSide.Ceiling)) return false;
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
            bool alongZ = hole.height >= hole.width;
            float length = alongZ ? hole.height : hole.width, span = alongZ ? hole.width : hole.height;
            // Cross beams every metre, one spine along the length, a reveal lining the opening.
            for (float d = Mathf.Ceil((alongZ ? hole.yMin : hole.xMin) + 0.5f); d < (alongZ ? hole.yMax : hole.xMax) - 0.01f; d += 1f)
            {
                Vector3 c = alongZ ? new Vector3(hole.center.x, (y0 + y1) * 0.5f, d) : new Vector3(d, (y0 + y1) * 0.5f, hole.center.y);
                b.Box(c, alongZ ? new Vector3(span, t, BeamWidth) : new Vector3(BeamWidth, t, span));
            }
            b.Box(new Vector3(hole.center.x, (y0 + y1) * 0.5f, hole.center.y),
                alongZ ? new Vector3(BeamWidth * 0.6f, t, length) : new Vector3(length, t, BeamWidth * 0.6f));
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
        void BuildSign(SignLayout sign, Transform parent)
        {
            var go = new GameObject($"Sign_{sign.text.Replace(' ', '_')}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(sign.position, Quaternion.Euler(0f, sign.yawDegrees, 0f));
            BuildPlate(go, sign.text, sign.letterHeight);
        }

        void BuildPlate(GameObject go, string text, float letterHeight)
        {
            var b = new PartMeshBuilder();
            float margin = letterHeight * 0.7f;
            float w = GlyphText.Width(text, letterHeight) + 2f * margin, h = letterHeight + 2f * margin;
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
        void AddRoomPlates(Transform roomRoot, RoomLayout room)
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
                // Socket: origin = sill centre on the wall's centre plane, forward = out of the room.
                Vector3 inward = -(socket.localRotation * Vector3.forward);
                Vector3 pos = socket.localPosition + Vector3.up * (door.height + door.frameThickness + 0.45f)
                              + inward * (room.wallThickness * 0.5f + 0.012f);
                float spaceAbove = room.size.y - (door.height + door.frameThickness);
                if (spaceAbove < 0.75f) pos.y = door.height * 0.5f; // no room above: beside the door instead
                // Plate +Z = away from the viewer (into the wall): viewer looks along +Z, i.e. outwards.
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
                BuildPlate(go, text, 0.22f);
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

        static ArtMaterials CreateMaterials(LevelStyleSettings s)
        {
            Color ivory = NullSpacePalette.Ivory, navy = NullSpacePalette.Navy;
            Color glow = Color.Lerp(NullSpacePalette.Peach, ivory, 0.55f);
            var m = new ArtMaterials
            {
                Floor = Flat("Floor_Salmon", NullSpacePalette.Salmon, s, shade: s.floorShadowAmount),
                Wall = Flat("Wall_Ivory", ivory, s),
                Ceiling = Flat("Ceiling_Ivory", Color.Lerp(ivory, navy, s.ceilingDarken), s),
                Exterior = Flat("Exterior_Peach", Color.Lerp(NullSpacePalette.Peach, ivory, 0.6f), s, ambient: s.exteriorAmbient),
                FrameRed = Flat("Frame_SignalRed", NullSpacePalette.SignalRed, s, highlight: 0.2f, shade: s.interactiveShadowAmount, warm: false),
                FrameNavy = Flat("Frame_Navy", navy, s, highlight: 0.12f, warm: false),
                Membrane = Flat("Membrane_Sealed", NullSpacePalette.Membrane, s),
                MembraneOpen = Flat("Membrane_Open", Color.Lerp(NullSpacePalette.Peach, ivory, 0.4f), s, emission: 1f),
                Band = Flat("Band_Ivory", ivory, s),
                BandLine = Flat("BandLine_Navy", navy, s, highlight: 0.12f, warm: false),
                AxisDisc = Flat("AxisDisc_SignalRed", NullSpacePalette.SignalRed, s, highlight: 0.2f, shade: s.interactiveShadowAmount, warm: false),
                LampHousing = Flat("Lamp_Navy", navy, s, highlight: 0.12f, warm: false),
                LampGlow = Flat("Lamp_Glow", ivory, s, emission: 1f),
                ExitGlow = Flat("Exit_Glow", glow, s, emission: 1f),
                SignPlate = Flat("Sign_Navy", navy, s, emission: 1f),
                SignLetters = Flat("Sign_Letters", ivory, s, emission: 1f),
                Glass = GetOrCreateMaterial(MaterialPrefix + "Glass", GreyboxLevelStyle.GlassShader),
            };
            m.Glass.SetColor("_BaseColor", new Color(ivory.r, ivory.g, ivory.b, 0.06f));
            m.Glass.SetColor("_RimColor", new Color(ivory.r, ivory.g, ivory.b, 0.35f));
            m.Glass.SetColor("_StreakColor", new Color(ivory.r, ivory.g, ivory.b, 0.38f));
            m.Glass.SetVector("_StreakParams", new Vector4(0.9f, 0.09f, 0.14f, -0.35f));
            EditorUtility.SetDirty(m.Glass);
            return m;
        }

        /// <summary>Palette ramp step: mixes in sRGB (display colours), like the shader.</summary>
        public static Color MixPerceptual(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>A SHD_Stylized_Flat material; shadow = palette colour pulled towards the shadow target.</summary>
        static Material Flat(string role, Color baseColor, LevelStyleSettings s, float highlight = -1f, float emission = 0f,
            float shade = -1f, float ambient = -1f, bool warm = true)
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
            mat.SetFloat("_WarmMid", warm ? s.warmMid : 0f);
            mat.SetFloat("_WarmHigh", warm ? s.warmHigh : 0f);
            mat.SetVector("_FillDirection", FillDirection(s));
            mat.SetFloat("_FillStrength", s.fillStrength);
            mat.SetFloat("_BandMid", s.bandMid);
            mat.SetFloat("_BandHigh", s.bandHigh);
            mat.SetFloat("_BandSoftness", s.bandSoftness);
            mat.SetFloat("_AmbientUp", ambient >= 0f ? ambient : s.ambientUp);
            mat.SetFloat("_AmbientSide", ambient >= 0f ? ambient : s.ambientSide);
            mat.SetFloat("_AmbientDown", ambient >= 0f ? ambient : s.ambientDown);
            mat.SetFloat("_TintStrength", emission > 0f ? 0f : s.tintStrength);
            mat.SetFloat("_EmissionStrength", emission);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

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

        // ------------------------------------------------------------------------------------------ settings, volume, renderer

        static LevelStyleSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelStyleSettings>(SettingsPath);
            if (settings != null) return settings;
            settings = ScriptableObject.CreateInstance<LevelStyleSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        static VolumeProfile CreateVolumeProfile(LevelStyleSettings s)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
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
