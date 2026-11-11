using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Step 1: the main menu's live 3D backdrop in the chapter-1 Art_v2 language (ArtBible_v0.2 §"Step 1 quick wins").
    /// A sunlit hall with the coffered glass roof (skylight stripes on the floor and the west wall), a glowing open
    /// doorway, and through a west window a free-standing rotatable cube (Signal Red door frame, safety band) that turns
    /// slowly about its horizontal axis, the game's ROTATE verb as a motif. <see cref="MenuCameraDrift"/> moves the
    /// menu camera slowly through the hall and turns the cube; <see cref="MenuBackdropLayout"/> makes the menu's root panel
    /// translucent so the backdrop shows through.
    /// Rooms come from <see cref="Layout"/> (level JSON syntax, validated like a level) and are built by the same room
    /// builder and Art part renderer as the levels; then every collider and gameplay component is stripped, so the menu
    /// scene holds renderers and lights only. No lamps or shadowed window spots: one shadowed light (the sun) keeps the
    /// menu cheap at native resolution.
    /// </summary>
    public static class ArtMenuBackdrop
    {
        public const string RootName = "MenuBackdrop";
        public const string HallId = "Room_M";
        public const string CubeId = "Room_Q";
        public const string OpenSocket = "Socket_M_01";
        public const string FeatureWallName = "Wall_East_00";

        /// <summary>The backdrop rooms, in level-JSON syntax (never a level: not in Data/Levels, no gameplay).</summary>
        public const string Layout = @"{
  ""levelId"": ""MainMenu_Backdrop"",
  ""playerSpawn"": { ""position"": { ""x"": 0.0, ""y"": 0.0, ""z"": 0.0 }, ""yawDegrees"": 0.0 },
  ""rooms"": [
    {
      ""roomId"": ""Room_M"",
      ""position"": { ""x"": 0.0, ""y"": 0.0, ""z"": 0.0 },
      ""size"": { ""x"": 8.0, ""y"": 4.0, ""z"": 12.0 },
      ""wallThickness"": 0.25,
      ""ceiling"": true,
      ""doors"": [
        { ""socketId"": ""Socket_M_01"", ""wall"": ""North"", ""offset"": -1.0, ""kind"": ""Fixed"" }
      ],
      ""windows"": [
        { ""wall"": ""West"", ""offset"": 3.0, ""elevation"": 0.6, ""width"": 5.0, ""height"": 2.8 }
      ]
    },
    {
      ""roomId"": ""Room_Q"",
      ""position"": { ""x"": -13.0, ""y"": 0.4, ""z"": 13.1 },
      ""size"": { ""x"": 4.0, ""y"": 4.0, ""z"": 4.0 },
      ""wallThickness"": 0.25,
      ""ceiling"": true,
      ""rotation"": { ""allowedAxes"": [ ""Z"" ], ""initialQuarterTurns"": 0, ""safetyMargin"": 0.4 },
      ""doors"": [
        { ""socketId"": ""Socket_Q_01"", ""wall"": ""East"", ""offset"": 0.0, ""kind"": ""Reconfigurable"" }
      ]
    }
  ],
  ""connections"": [],
  ""signs"": [],
  ""interactables"": []
}";

        /// <summary>Camera base pose and drift (see <see cref="MenuCameraDrift"/>).</summary>
        public static readonly Vector3 EyePosition = new Vector3(3.3f, 1.7f, -5.2f);
        public const float EyeYaw = -8f, EyePitch = 1f;
        public static readonly Vector3 Dolly = new Vector3(-0.2f, 0.04f, 0.6f);

        /// <summary>Builds the backdrop into the active scene and configures <paramref name="camera"/> for it.</summary>
        public static GameObject Build(Camera camera)
        {
            LevelLayout level = LevelLayout.FromJson(Layout);
            var style = new ArtLevelStyle(v2: true);
            var root = new GameObject(RootName);
            var renderer = (ArtPartRenderer)style.PartRenderer;
            var rooms = new Dictionary<string, Transform>();
            foreach (RoomLayout room in level.rooms)
                rooms[room.roomId] = GreyboxRoomBuilder.BuildWith(room, renderer, root.transform,
                    connectedSockets: new[] { OpenSocket }).transform;

            style.DecorateBackdrop(level, id => rooms[id], camera, vista: false, root.transform);
            // The menu column (MenuBackdropLayout) sits over the hall's east wall: paint it as a dark feature wall.
            Material feature = style.FeatureWall();
            var eastWall = rooms[HallId].Find($"{GreyboxRoomBuilder.GeometryName}/{FeatureWallName}").GetComponent<Renderer>();
            eastWall.sharedMaterials = Enumerable.Repeat(feature, eastWall.sharedMaterials.Length).ToArray();
            BuildFeaturePanels(rooms[HallId], level.rooms.First(r => r.roomId == HallId), style);
            Strip(root);

            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            var drift = camera.gameObject.AddComponent<MenuCameraDrift>();
            drift.basePosition = EyePosition;
            drift.baseYaw = EyeYaw;
            drift.basePitch = EyePitch;
            drift.dolly = Dolly;
            RoomLayout cube = level.rooms.First(r => r.roomId == CubeId);
            drift.turning = rooms[CubeId];
            drift.turningPivot = cube.position + cube.LocalPivot;
            drift.turningAxis = Vector3.forward;
            drift.ApplyPose(0f);
            camera.gameObject.AddComponent<MenuBackdropLayout>();
            return root;
        }

        public const string FeaturePanelsName = "FeaturePanels";

        /// <summary>
        /// The feature wall under the menu column was one flat dusk plane. Inlaid panels in two close dusk tones (three
        /// courses, staggered joints) and one thin Peach light line at dado height that runs towards the doorway give
        /// it a surface without adding contrast behind the menu text. Renderers only.
        /// </summary>
        static void BuildFeaturePanels(Transform hall, RoomLayout room, ArtLevelStyle style)
        {
            var b = new PartMeshBuilder();
            float x = room.size.x * 0.5f - 0.07f, half = room.size.z * 0.5f - 0.35f;
            (float y0, float y1, float width, float shift)[] courses =
            {
                (0.32f, 0.98f, 2.4f, 0f), (1.16f, 2.52f, 1.6f, 0.8f), (2.62f, 3.62f, 2.4f, 1.2f),
            };
            const float gap = 0.07f;
            for (int c = 0; c < courses.Length; c++)
            {
                var (y0, y1, width, shift) = courses[c];
                int k = 0;
                for (float z = -half - shift; z < half; z += width, k++)
                {
                    float z0 = Mathf.Max(z, -half) + gap * 0.5f, z1 = Mathf.Min(z + width, half) - gap * 0.5f;
                    if (z1 - z0 < 0.3f) continue;
                    int tone = (k + c) % 2;
                    b.Quad(new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), Vector3.left, tone);
                }
            }
            float lx = x - 0.12f;   // proud of the pilasters, so the line runs unbroken to the doorway wall
            b.Quad(new Vector3(lx, 1.05f, -half), new Vector3(lx, 1.05f, half), new Vector3(lx, 1.09f, half), new Vector3(lx, 1.09f, -half), Vector3.left, 2);
            var go = new GameObject(FeaturePanelsName);
            go.transform.SetParent(hall.Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(FeaturePanelsName);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { style.FeaturePanel(false), style.FeaturePanel(true), style.FeatureGlow() };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Removes colliders and every gameplay / room component: the backdrop is renderers, lights and the volume.</summary>
        static void Strip(GameObject root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            // Gameplay / room components only (RoomShell, WindowGlass, ...): URP light data and the Volume stay.
            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true)
                         .Where(b => b.GetType().Namespace?.StartsWith("NullSpace", System.StringComparison.Ordinal) == true).ToList())
                Object.DestroyImmediate(b);
            foreach (TextMesh t in root.GetComponentsInChildren<TextMesh>(true)) Object.DestroyImmediate(t.gameObject);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null
                         && (t.name == GreyboxRoomBuilder.CollisionName || t.name == GreyboxRoomBuilder.DoorSocketsName)).ToList())
                Object.DestroyImmediate(t.gameObject);
        }
    }
}
