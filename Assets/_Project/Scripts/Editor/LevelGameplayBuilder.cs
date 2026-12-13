using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// What the presentation layer gets to decorate: everything the gameplay layer built for one level.
    /// </summary>
    public sealed class LevelBuildContext
    {
        public LevelLayout Level;
        public readonly Dictionary<string, Transform> Rooms = new Dictionary<string, Transform>();
        /// <summary>Goal trigger objects (under the room's InteractionPoints), with their layout and room.</summary>
        public readonly List<(GoalLayout goal, RoomLayout room, GameObject zone)> Goals = new List<(GoalLayout, RoomLayout, GameObject)>();
        public readonly List<(InteractableLayout layout, GameObject go)> Interactables = new List<(InteractableLayout, GameObject)>();
        /// <summary>SYS-10 movable objects (root-level Objects/&lt;id&gt;), for the style to give a mesh and material.</summary>
        public readonly List<(ObjectLayout layout, GameObject go)> Objects = new List<(ObjectLayout, GameObject)>();
        public Camera PlayerCamera;
        public RoomGraphManager Graph;
        /// <summary>Null when the level has no rotatable room.</summary>
        public RoomRotationPreview RotationPreview;
    }

    /// <summary>
    /// Gameplay layer of scene generation (owned by the level track, see the plan's file ownership table): room shells,
    /// collision, sockets, goals, interactables, the player and every runtime controller. Looks come from the
    /// <see cref="IRoomPartRenderer"/> of the level's style and from <see cref="ILevelStyle.Decorate"/> afterwards.
    /// </summary>
    public static partial class LevelGameplayBuilder
    {
        public const string LevelRootName = "Level";
        public const string InteractablesRootName = "Interactables";
        public const string PlayerSpawnName = "PlayerSpawn";
        public const string RotationControllerName = "RoomRotation";
        public const string PuzzleDirectorName = "PuzzleDirector";
        public const string LevelInfoName = "LevelInfo";
        public const string LevelFlowName = "LevelFlow";
        public const string PlaytestLogName = "PlaytestLog";
        public const string EndingDirectorName = "EndingDirector";
        /// <summary>SYS-33 title layer, added to the HUD document by <see cref="EndingView"/>.</summary>
        public const string EndingUxmlPath = "Assets/_Project/UI/Ending.uxml";

        public struct SharedAssets
        {
            public GameObject PlayerPrefab;
            public PanelSettings HudPanelSettings;
            public VisualTreeAsset HudUxml;
        }

        public static LevelBuildContext Build(LevelLayout level, TextAsset levelJson, SharedAssets shared, IRoomPartRenderer partRenderer)
        {
            var ctx = new LevelBuildContext { Level = level };
            // SYS-02: id, verb abilities and first-time hints, read by input, HUD and the level flow at runtime.
            var info = new GameObject(LevelInfoName).AddComponent<LevelInfo>();
            info.LevelId = level.levelId;
            info.Abilities = new LevelAbilities { scan = level.abilities.scan, rotate = level.abilities.rotate, connect = level.abilities.connect, fold = level.abilities.fold, cut = level.abilities.cut, scale = level.abilities.scale };
            info.Hints = level.hints.Select(h => new LevelHint { on = h.on, show = h.show }).ToList();
            var levelRoot = new GameObject(LevelRootName).transform;
            float eyeHeight = shared.PlayerPrefab.GetComponent<PlayerMotor>().Tuning.eyeHeight;
            var connected = new HashSet<string>(level.connections.SelectMany(c => new[] { c.a, c.b }));
            foreach (var room in level.rooms)
            {
                GameObject roomGo = GreyboxRoomBuilder.BuildWith(room, partRenderer, levelRoot, eyeHeight, connected);
                ctx.Rooms[room.roomId] = roomGo.transform;
                // S10B: no walls outside — walking off the volume puts the player back at the last arrival.
                if (room.IsExterior) roomGo.AddComponent<ExteriorBounds>();
                if (level.HasGoal && level.goal.roomId == room.roomId)
                    ctx.Goals.Add((level.goal, room, BuildGoal(level.goal, room, roomGo.transform)));
            }
            DoorNameplate.SeedLinks(levelRoot, level); // 2026-11-10: door names + initial link (kept live at runtime)

            var interactablesRoot = new GameObject(InteractablesRootName).transform;
            foreach (var item in level.interactables)
                ctx.Interactables.Add((item, BuildInteractable(item, interactablesRoot)));

            Quaternion spawnRotation = Quaternion.Euler(0f, level.playerSpawn.yawDegrees, 0f);
            var spawn = new GameObject(PlayerSpawnName);
            spawn.transform.SetPositionAndRotation(level.playerSpawn.position, spawnRotation);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(shared.PlayerPrefab);
            var motor = player.GetComponent<PlayerMotor>();
            player.transform.SetPositionAndRotation(
                level.playerSpawn.position + Vector3.up * (motor.Tuning.height * 0.5f), spawnRotation);
            ctx.PlayerCamera = player.GetComponentInChildren<Camera>();

            if (level.rooms.Any(r => r.IsRotatable))
                ctx.RotationPreview = BuildRotationController(motor);
            ScaleGameplayBuilder.Build(level, motor); // Ch5 §1 (nothing for levels without a scalable room)

            ctx.Graph = BuildGraphRuntime(levelJson, motor, level.rooms.Any(r => r.doors.Any(d => d.IsFold)));

            if (level.rooms.Any(r => r.doors.Any(d => d.IsCut && !d.IsOpenDoorway))) // X1: open doorways need no cutting
            {
                var cut = player.AddComponent<CutInteraction>();
                cut.Graph = ctx.Graph;
            }
            BuildObjects(level, ctx);
            BuildPlates(level, ctx, motor);
            BuildBeams(level, ctx);
            // Ch5 §3: mirrors, shadow surfaces, casters, pits (nothing at all for levels without them).
            ShadowBridgeGameplayBuilder.Build(level, levelJson, ctx, motor);
            // Ch5 §2: anamorph figures and bridge planks (paint is baked after Decorate; nothing for levels without figures).
            AnamorphGameplayBuilder.Build(level, levelJson, ctx, motor);
            BuildD1ReturnLift(level, ctx);
            BuildLightOnlyHatches(level, ctx);
            // Ch6 (Ch6_Mechanics_Contract §5 P0): one partial file per work package; each builds nothing for levels
            // without its data, so existing scenes stay byte-identical.
            BuildCh6Ice(level, ctx);
            BuildCh6IceFloors(level, ctx);
            BuildCh6StandingDoors(level, ctx);
            BuildCh6Footprints(level, ctx); // Ch6 P2 §6 (LevelGameplayBuilder.Ch6Footprints.cs)
            BuildCh6Shoji(level, ctx); // Ch6 P2 §7 (LevelGameplayBuilder.Ch6Shoji.cs)
            BuildCh6Platforms(level, ctx); // Ch6 P2 §8.0 (LevelGameplayBuilder.Ch6Platforms.cs)
            BuildCh7Carry(level, ctx); // Ch7 carry §4 (LevelGameplayBuilder.Ch7Carry.cs)
            BuildCh7Cue(level, ctx); // Ch7 stage machinery §1 / §2 (LevelGameplayBuilder.Ch7Cue.cs), after the slots
            BuildCh7Spots(level, ctx); // Ch7 stage machinery §3 (LevelGameplayBuilder.Ch7Spot.cs), after the sensors
            BuildCh6Snow(level, ctx); // Ch6 P2 §8 (LevelGameplayBuilder.Ch6Snow.cs)
            BuildCh6Water(level, ctx); // Ch6 P2 §9 (LevelGameplayBuilder.Ch6Water.cs)
            // Ch4 §1: checkpoints and zone tracking, only in levels with zones (other scenes stay byte-identical).
            if (level.HasZones) new GameObject(CheckpointDirector.ObjectName).AddComponent<CheckpointDirector>();
            // Ch4 §5: wayfinding (light progress per zone, visited rooms for the floor plan, progress lamps), zoned only.
            if (level.HasZones)
            {
                new GameObject(ZoneProgress.ObjectName).AddComponent<ZoneProgress>();
                new GameObject(RoomVisitLog.ObjectName).AddComponent<RoomVisitLog>();
                BuildProgressLamps(level, ctx);
            }

            var hud = new GameObject("HUD");
            var document = hud.AddComponent<UIDocument>();
            document.panelSettings = shared.HudPanelSettings;
            document.visualTreeAsset = shared.HudUxml;
            hud.AddComponent<HUDController>();
            hud.AddComponent<ScannerView>();
            var menu = hud.AddComponent<GameMenuView>();
            if (level.levelId == "Level_C5_Monument")
                menu.SnowInnLayout = AssetDatabase.LoadAssetAtPath<TextAsset>(
                    $"{LevelSceneGenerator.LevelsFolder}/Level_C6_SnowInn.json");
            hud.AddComponent<DebugOverlayView>();
            hud.AddComponent<VerbRowView>();
            var endingView = hud.AddComponent<EndingView>();
            endingView.Layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(EndingUxmlPath);
            if (endingView.Layout == null) Debug.LogWarning($"[LevelGameplayBuilder] {EndingUxmlPath} not found; the ending uses its fallback layout.");
            return ctx;
        }

        /// <summary>
        /// CONNECT and door traversal: the runtime graph reads the same level JSON the scene was generated from.
        /// </summary>
        static RoomGraphManager BuildGraphRuntime(TextAsset levelJson, PlayerMotor player, bool hasFold)
        {
            var graph = new GameObject("RoomGraph").AddComponent<RoomGraphManager>();
            graph.LevelJson = levelJson;
            graph.Player = player;

            var feedback = new GameObject("SpatialFeedback").AddComponent<SpatialFeedbackAudio>();

            var traversal = new GameObject("DoorTraversal").AddComponent<DoorTraversalController>();
            traversal.Graph = graph;
            traversal.FeedbackAudio = feedback;

            var connect = new GameObject("Connect").AddComponent<ConnectController>();
            connect.Graph = graph;
            connect.FeedbackAudio = feedback;

            if (hasFold)
            {
                var fold = new GameObject("Fold").AddComponent<FoldController>();
                fold.Graph = graph;
                fold.Player = player;
                fold.PlayerCamera = player.GetComponentInChildren<PlayerCamera>();
                fold.FeedbackAudio = feedback;
            }

            // SYS-26: wind + speed lines, every level.
            var fallFeedback = new GameObject("FallFeedback").AddComponent<FallFeedback>();
            fallFeedback.Player = player;
            fallFeedback.Traversal = traversal;

            new GameObject("GazeDiscovery").AddComponent<SocketGazeDiscovery>().Graph = graph;

            // Every level gets Reset Puzzle; completion only when the level has a goal.
            var puzzle = new GameObject(PuzzleDirectorName).AddComponent<PuzzleDirector>();
            puzzle.Graph = graph;
            puzzle.Player = player;
            puzzle.FeedbackAudio = feedback;

            // SYS-33: every level has the ending director; only a goal with "ending": true starts it.
            var ending = new GameObject(EndingDirectorName).AddComponent<EndingDirector>();
            ending.Puzzle = puzzle;
            ending.Player = player;
            puzzle.Ending = ending;

            // SYS-01 level-to-level flow and progress; SYS-03 playtest log.
            new GameObject(LevelFlowName).AddComponent<LevelFlowDirector>().Puzzle = puzzle;
            new GameObject(PlaytestLogName).AddComponent<PlaytestLog>().Puzzle = puzzle;
            return graph;
        }

        /// <summary>
        /// v1.1 §4.3 Goal_C trigger. Lives under the room's InteractionPoints, so it belongs to the shell like any
        /// fixture; the pad, label and skylight are presentation.
        /// </summary>
        static GameObject BuildGoal(GoalLayout goal, RoomLayout room, Transform roomRoot)
        {
            Transform parent = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
            var go = new GameObject($"{goal.id}_{room.roomId.Replace("Room_", "")}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = goal.center;
            var zone = go.AddComponent<GoalZone>();
            zone.GoalId = go.name;
            zone.Size = goal.size;
            zone.IsEnding = goal.ending;
            return go;
        }

        /// <summary>ROTATE verb for this scene: controller, preview lines and the placeholder rumble.</summary>
        static RoomRotationPreview BuildRotationController(PlayerMotor player)
        {
            var go = new GameObject(RotationControllerName);
            var preview = new GameObject("Preview").AddComponent<RoomRotationPreview>();
            preview.transform.SetParent(go.transform, false);
            var controller = go.AddComponent<RoomRotationController>();
            controller.Player = player;
            controller.Preview = preview;
            controller.RotationAudio = go.AddComponent<RoomRotationAudio>();
            return preview;
        }

        /// <summary>
        /// SYS-10 movable objects at the scene root: Objects/&lt;id&gt;. World pose = room position + local bottom
        /// centre + half size along up. Solid kinematic box (BoxCollider on a scaled unit cube, like devices); the
        /// mesh and material are presentation, filled in by the level style's Decorate.
        /// </summary>
        static void BuildObjects(LevelLayout level, LevelBuildContext ctx)
        {
            if (level.objects.Count == 0) return;
            var root = new GameObject("Objects").transform;
            foreach (ObjectLayout obj in level.objects)
            {
                var go = new GameObject(obj.id);
                go.transform.SetParent(root, false);
                go.transform.position = ctx.Rooms[obj.roomId].position
                                         + obj.position + Vector3.up * (obj.size * 0.5f);
                go.transform.localScale = Vector3.one * obj.size;
                var collider = go.AddComponent<BoxCollider>();
                collider.size = Vector3.one;
                var rigidbody = go.AddComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                var body = go.AddComponent<MovableBody>();
                body.Configure(obj.id, obj.size, ctx.Graph);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                ctx.Objects.Add((obj, go));
            }
        }

        /// <summary>
        /// SYS-14: a PressurePlate on each tray plate anchor (built by GreyboxRoomBuilder under the room's
        /// InteractionPoints), wired to the sockets it powers.
        /// </summary>
        static void BuildPlates(LevelLayout level, LevelBuildContext ctx, PlayerMotor player)
        {
            foreach (RoomLayout room in level.rooms)
            {
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (!fixture.HasPlate) continue;
                    Transform anchor = ctx.Rooms[room.roomId]
                        .Find($"{GreyboxRoomBuilder.InteractionPointsName}/{fixture.plate.id}");
                    if (anchor == null)
                        throw new InvalidOperationException(
                            $"Level '{level.levelId}': plate anchor '{fixture.plate.id}' is missing in room '{room.roomId}'.");
                    var plate = anchor.gameObject.AddComponent<PressurePlate>();
                    plate.Configure(fixture.plate.id, fixture.plate.powers, fixture.inner, player, fixture.plate.objectOnly);
                }
            }
        }

        static void BuildBeams(LevelLayout level, LevelBuildContext ctx)
        {
            foreach (Transform root in ctx.Rooms.Values)
            {
                RoomShell shell = root.GetComponent<RoomShell>();
                foreach (RoomSensor sensor in shell.Sensors)
                {
                    Transform surface = root.Find($"{GreyboxRoomBuilder.GeometryName}/Sensor_{sensor.Id}");
                    surface.gameObject.AddComponent<LightSensor>().Configure(shell, sensor,
                        GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_SensorOff", NullSpacePalette.Ivory),
                        GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_SensorLit", NullSpacePalette.Peach * 3f));
                }
            }
            if (!level.rooms.Any(r => r.apertures.Count > 0)) return;
            BuildApertureGrates(level, ctx);
            Material material = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Greybox_LightBeam", "NullSpace/SHD_LightBeam");
            material.SetColor("_BaseColor", new Color(NullSpacePalette.Peach.r, NullSpacePalette.Peach.g, NullSpacePalette.Peach.b, 0.22f));
            new GameObject("LightBeams").AddComponent<LightBeamSystem>().Configure(ctx.Graph, level.sun.direction, material);
        }

        /// <summary>
        /// Issue #46: a collider-only plate (<see cref="ApertureGrate"/>) in every aperture narrower than the player
        /// capsule, the slab's full thickness, under the room's Collision node so it turns with the shell.
        /// </summary>
        static void BuildApertureGrates(LevelLayout level, LevelBuildContext ctx)
        {
            foreach (RoomLayout room in level.rooms)
            foreach (ApertureLayout aperture in room.apertures)
            {
                if (aperture.size >= ApertureGrate.MaxSize) continue;
                Transform collision = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.CollisionName);
                Vector3 an = aperture.Side == WallSide.East || aperture.Side == WallSide.West ? Vector3.right
                    : aperture.Side == WallSide.North || aperture.Side == WallSide.South ? Vector3.forward : Vector3.up;
                var plate = new GameObject(ApertureGrate.NamePrefix + aperture.id);
                plate.transform.SetParent(collision, false);
                plate.transform.localPosition = GreyboxRoomSolver.ApertureCenter(room, aperture);
                plate.AddComponent<BoxCollider>().size = (Vector3.one - an) * aperture.size + an * room.wallThickness;
                plate.AddComponent<ApertureGrate>();
            }
        }

        /// <summary>
        /// Floor hatches nobody can drop through (<see cref="LightOnlyHatch.Find"/>): a collider-only plate filling the
        /// opening, the slab's full thickness, under the room's Collision node; the style adds the glass. Levels without
        /// such a hatch get nothing (their scenes stay byte-identical).
        /// </summary>
        static void BuildLightOnlyHatches(LevelLayout level, LevelBuildContext ctx)
        {
            foreach (var (room, door) in LightOnlyHatch.Find(level))
            {
                Transform collision = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.CollisionName);
                Vector3 half = LightOnlyHatch.HalfExtents(door);
                var plate = new GameObject(LightOnlyHatch.NamePrefix + door.socketId);
                plate.transform.SetParent(collision, false);
                plate.transform.localPosition = new Vector3(door.offset, -room.wallThickness * 0.5f, door.offsetZ);
                plate.AddComponent<BoxCollider>().size = new Vector3(half.x * 2f, room.wallThickness, half.z * 2f);
                plate.AddComponent<LightOnlyHatch>().Configure(door.socketId);
                Debug.Log($"[LevelGameplayBuilder] {level.levelId}: light-only hatch {door.socketId} (a shell is right under it)");
            }
        }

        /// <summary>
        /// Ch4 §5.1: each <c>progressLamps</c> entry becomes <c>ProgressLamp_&lt;i&gt;</c> under the room's Geometry: a
        /// Navy back plate and one Unlit lamp per zone (JSON order; only the row's <c>zones</c> when given) along the wall, against the wall's inner surface
        /// (the lamp's coordinate along the wall normal is ignored). Renderers only, never a collider.
        /// </summary>
        static void BuildProgressLamps(LevelLayout level, LevelBuildContext ctx)
        {
            if (level.progressLamps.Count == 0) return;
            const float Pitch = 0.45f, Lamp = 0.3f, Depth = 0.06f, Proud = 0.04f;
            Material off = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_ProgressLampOff", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.3f));
            Material lit = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_ProgressLampLit", NullSpacePalette.Peach * 2.5f);
            Material plate = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_ProgressLampPlate", NullSpacePalette.Navy);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            string[] allZones = level.zones.Select(z => z.id).ToArray();
            for (int i = 0; i < level.progressLamps.Count; i++)
            {
                ProgressLampLayout layout = level.progressLamps[i];
                // Optional per-row zone list (validated): shown in the level's zone order; absent = every zone.
                string[] zones = layout.zones != null && layout.zones.Count > 0
                    ? allZones.Where(z => layout.zones.Contains(z)).ToArray() : allZones;
                RoomLayout room = level.Room(layout.roomId);
                Transform geometry = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.GeometryName);
                Vector3 inward, local = layout.center;
                switch (layout.Side)
                {
                    case WallSide.North: inward = Vector3.back; local.z = room.size.z * 0.5f; break;
                    case WallSide.South: inward = Vector3.forward; local.z = -room.size.z * 0.5f; break;
                    case WallSide.East: inward = Vector3.left; local.x = room.size.x * 0.5f; break;
                    default: inward = Vector3.right; local.x = -room.size.x * 0.5f; break;
                }
                var row = new GameObject($"ProgressLamp_{i}");
                row.transform.SetParent(geometry, false);
                row.transform.localPosition = local;
                row.transform.localRotation = Quaternion.LookRotation(inward, Vector3.up);
                float width = zones.Length * Pitch + 0.15f;
                Part(row.transform, $"ProgressLamp_{i}_Plate", new Vector3(0f, 0f, Proud * 0.5f), new Vector3(width, Lamp + 0.2f, Proud), cube, plate);
                var renderers = new Renderer[zones.Length];
                for (int k = 0; k < zones.Length; k++)
                {
                    float x = (k - (zones.Length - 1) * 0.5f) * Pitch;
                    renderers[k] = Part(row.transform, $"ProgressLamp_{i}_{zones[k]}", new Vector3(x, 0f, Proud + Depth * 0.5f),
                        new Vector3(Lamp, Lamp, Depth), cube, off);
                }
                row.AddComponent<ProgressLamp>().Configure(zones, renderers, off, lit);
            }
        }

        static Renderer Part(Transform parent, string name, Vector3 position, Vector3 scale, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>
        /// Devices are solid: a unit BoxCollider scaled to the size. The toggle recolours its own renderer, so the
        /// renderer exists here (empty); mesh and material are presentation.
        /// </summary>
        static void BuildD1ReturnLift(LevelLayout level, LevelBuildContext ctx)
        {
            if (level.levelId != "Level_C5_Monument" || !ctx.Rooms.TryGetValue("Room_D1", out Transform roomRoot)) return;
            RoomShell shell = roomRoot.GetComponent<RoomShell>();
            if (shell == null) return;
            var lift = new GameObject("D1_ReturnLift");
            lift.transform.SetParent(roomRoot, false);
            lift.transform.localPosition = new Vector3(0f, D1ReturnLift.BottomTopY - D1ReturnLift.HalfThickness, 0.3f);
            var col = lift.AddComponent<BoxCollider>();
            col.size = new Vector3(2.4f, D1ReturnLift.HalfThickness * 2f, 2.6f);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.name = "D1_ReturnLift_Visual";
            visual.transform.SetParent(lift.transform, false);
            visual.transform.localScale = new Vector3(2.4f, D1ReturnLift.HalfThickness * 2f, 2.6f);

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.name = "D1_ReturnLift_Beacon";
            beacon.transform.SetParent(lift.transform, false);
            beacon.transform.localPosition = new Vector3(0f, D1ReturnLift.HalfThickness + 0.008f, 0f);
            beacon.transform.localScale = new Vector3(0.9f, 0.014f, 0.9f);
            var br = beacon.GetComponent<Renderer>();
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            lift.AddComponent<D1ReturnLift>().Configure(shell, br);
        }

        static GameObject BuildInteractable(InteractableLayout item, Transform parent)
        {
            var go = new GameObject(item.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = item.position + Vector3.up * (item.size.y * 0.5f);
            go.transform.localScale = item.size;
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            go.AddComponent<BoxCollider>();
            go.AddComponent<DebugToggleInteractable>();
            return go;
        }
    }
}
