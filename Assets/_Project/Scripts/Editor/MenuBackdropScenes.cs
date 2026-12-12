using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Global front (2026-11-18): the main menu shows the chapter the save is in. Chapters 1–2 share the Art_v2 hall
    /// (<see cref="ArtMenuBackdrop"/>); every chapter with its own look gets a <c>MenuBackdrop_ch&lt;n&gt;</c> scene here,
    /// generated from one of its levels exactly as the level is (same gameplay builder and style, so compiled and baked
    /// art is the level's) and then stripped to renderers, lights, the volume and the scene's lighting settings, plus a
    /// <see cref="MenuBackdropAnchor"/> with the camera pose and the level camera's settings.
    /// <see cref="MenuBackdropSelector"/> loads it at runtime. Runtime-only visuals (beam shafts, door views) are not
    /// part of a backdrop.
    /// </summary>
    public static class MenuBackdropScenes
    {
        public sealed class Variant
        {
            public int Chapter;
            public string LevelId;
            public Vector3 Eye;
            public float Yaw, Pitch;
            public Vector3 Dolly;
            public float Scrim;
            public float Veil = 0.16f;
            /// <summary>Shown instead of the chapter's day scene once the save has its night ending.</summary>
            public bool Night;
            public string FeaturedRoom;
        }

        /// <summary>Chapter 3: the first level's second room (Room_P: a window into the next room, two fold panels; no wall numeral). Chapter 4: the school seen
        /// from its playground.</summary>
        public static readonly Variant[] Variants =
        {
            new Variant { Chapter = 3, LevelId = "Level_C3_T1_FirstCrease", Eye = new Vector3(9f, 1.6f, -3f),
                Yaw = 40f, Pitch = 4f, Dolly = new Vector3(0.25f, 0f, 0.25f), Scrim = 0.42f },
            new Variant { Chapter = 4, LevelId = "Level_C4_School", Eye = new Vector3(36f, 1.7f, -33f),
                Yaw = -10f, Pitch = 7f, Dolly = new Vector3(-1.5f, 0f, 0.6f), Scrim = 0.45f, Veil = 0f },
            new Variant { Chapter = 5, LevelId = "Level_C5_Monument", Eye = new Vector3(9.5f, 2.0f, -12.5f),
                Yaw = -34f, Pitch = -6f, Dolly = new Vector3(-0.8f, 0f, 0.5f), Scrim = 0.44f, Veil = 0f },
            // user 2026-11-29: the same camera at night, once the save has "The Midnight Sun"
            new Variant { Chapter = 5, LevelId = "Level_C5_Monument", Eye = new Vector3(9.5f, 2.0f, -12.5f),
                Yaw = -34f, Pitch = -6f, Dolly = new Vector3(-0.8f, 0f, 0.5f), Scrim = 0.44f, Veil = 0f, Night = true },
            new Variant { Chapter = 6, LevelId = "Level_C6_SnowInn", FeaturedRoom = "Room_GATE",
                Eye = new Vector3(-2.3f, 1.48f, -43.25f), Yaw = 23f, Pitch = 5f,
                Dolly = new Vector3(.40f, 0, .33f), Scrim = .49f, Veil = .035f },
            new Variant { Chapter = 7, LevelId = "Level_C7_Opera", FeaturedRoom = "Room_STAGE",
                Eye = new Vector3(-6.8f, 2.55f, 51.55f), Yaw = 108f, Pitch = 5f,
                Dolly = new Vector3(.35f, .03f, -.18f), Scrim = .43f, Veil = .012f },
        };

        public static string ScenePath(Variant v) =>
            $"{LevelSceneGenerator.ScenesFolder}/{MenuBackdropSelector.SceneName(v.Chapter, v.Night)}.unity";

        public static IEnumerable<string> ScenePaths() => Variants.Select(ScenePath);

        /// <summary>Root objects of a level scene that are gameplay only, whatever they hold.</summary>
        static readonly HashSet<string> GameplayRoots = new HashSet<string> { "LevelInfo", "PlayerSpawn", "PF_Player", "HUD" };

        /// <summary>Presentation behaviours a backdrop keeps (they only build meshes from their own data).</summary>
        static readonly HashSet<Type> Kept = new HashSet<Type> { typeof(ComicGlyphText) };

        public static List<string> GenerateAll(LevelGameplayBuilder.SharedAssets shared, Func<string, ILevelStyle> styleFor)
        {
            var paths = new List<string>();
            foreach (Variant v in Variants)
                paths.Add(Generate(v, shared, styleFor));
            return paths;
        }

        static string Generate(Variant v, LevelGameplayBuilder.SharedAssets shared, Func<string, ILevelStyle> styleFor)
        {
            string jsonPath = $"{LevelSceneGenerator.LevelsFolder}/{v.LevelId}.json";
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(jsonPath));
            ILevelStyle style = styleFor(level.levelId);
            string scenePath = ScenePath(v);

            Scene previous = SceneManager.GetActiveScene();
            bool additive = previous.IsValid() && !string.IsNullOrEmpty(previous.path);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            try
            {
                LevelBuildContext ctx = LevelGameplayBuilder.Build(level, AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath), shared, style.PartRenderer);
                LevelPresentationBuilder.Decorate(style, ctx);
                if (v.FeaturedRoom != null)
                {
                    // Keep the inn exterior (separate root) and stage lighting, omit all other room shells.
                    Transform set = ctx.Rooms[v.FeaturedRoom];
                    foreach (Transform room in ctx.Rooms.Values)
                        if (room != set) UnityEngine.Object.DestroyImmediate(room.gameObject);
                    if (v.LevelId == "Level_C7_Opera") StageWing(set, v);
                    if (v.LevelId == "Level_C6_SnowInn")
                    {
                        GateScreen(set);
                        foreach (var root in scene.GetRootGameObjects())
                            if (root.name.StartsWith(SnowInnLevelStyle.SteamPrefix, StringComparison.Ordinal))
                                UnityEngine.Object.DestroyImmediate(root);
                    }
                }
                if (v.Night) MenuBackdropNightLook.Apply(scene, v.Eye); // before Strip: the components know the look
                MenuBackdropAnchor anchor = Strip(scene);
                anchor.night = v.Night;
                anchor.eyePosition = v.Eye;
                anchor.yaw = v.Yaw;
                anchor.pitch = v.Pitch;
                anchor.dolly = v.Dolly;
                anchor.scrim = v.Scrim;
                anchor.veil = v.Veil;
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new IOException($"Failed to save scene '{scenePath}'.");
            }
            finally
            {
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, removeScene: true);
                }
            }
            return scenePath;
        }

        // The through-door view is a runtime renderer. In the quiet menu the shoji is closed.
        static void GateScreen(Transform room)
        {
            var s = new PaintedSheet();
            s.Face(new Vector3(0, 0, 5.94f), Vector3.right, Vector3.up);
            Color cedar = new Color32(62, 41, 47, 255);
            s.Quad(s.P(-1.1f, 0), s.P(1.1f, 0), s.P(1.1f, 2.2f), s.P(-1.1f, 2.2f),
                new Color32(183, 107, 54, 255), new Color32(255, 212, 128, 255));
            for (int j = -3; j <= 3; j++)
                s.Panel(j*.275f, 1.1f, j == 0 ? .076f : .028f, 2.2f, .016f, cedar);
            for (int j = 1; j <= 6; j++)
                s.Panel(0, .18f + .31f*j, 2.2f, .034f, .018f, cedar);
            s.Panel(0, .105f, 2.2f, .21f, .02f, cedar);
            s.Save(room, "Gate", group: "Inlay");
        }

        // A gathered velvet leg in front of the stage. Only the menu camera sees this side of the curtain.
        static void StageWing(Transform stage, Variant v)
        {
            var s = new PaintedSheet();
            var yaw = Quaternion.Euler(0, v.Yaw, 0);
            s.Face(stage.InverseTransformPoint(v.Eye + yaw * Vector3.forward * 2.45f),
                stage.InverseTransformDirection(yaw * Vector3.right), Vector3.up);
            var hem = new Color32(212, 151, 74, 255);
            var velvet = new Color32[] { new(62, 16, 32, 255), new(130, 28, 41, 255),
                new(163, 44, 50, 255), new(89, 21, 40, 255) };
            for (int i = 0; i < 28; i++)
            {
                float u = (i + .5f) / 28f;
                Vector3 Pleat(int k, float y)
                {
                    float gather = Mathf.Clamp01(Mathf.Abs(y + .78f) / 3.6f);
                    float edge = -1.92f + gather * gather * (y > -.78f ? 2.64f : .98f);
                    return s.P(Mathf.Lerp(-3.85f, edge, k / 28f), y,
                        Mathf.Sin(k * Mathf.PI * .5f) * (.055f + .063f * gather));
                }
                for (int j = 0; j < 22; j++)
                {
                    float y = -1.78f + j * .25f;
                    var c = (Color)velvet[i % 4];
                    var a = Pleat(i, y);
                    var b = Pleat(i+1, y);
                    var d = Pleat(i, y+.25f);
                    var e = Pleat(i+1, y+.25f);
                    s.Quad(a, b, e, d, c * (.72f + .23f*u), c * (.72f + .23f*u));
                    if (i == 27 || i == 25)
                        s.Quad(Vector3.Lerp(b,a,.15f), b, e, Vector3.Lerp(e,d,.15f), hem, hem);
                }
            }
            for (int k = 0; k < 3; k++)
                s.Line(-3.85f, -.46f+.034f*k, -1.89f, -.83f+.034f*k, .027f, .145f, hem);
            // A single ghost light and its pool on the boards, only on the empty menu stage.
            var mark = stage.InverseTransformPoint(v.Eye + yaw * new Vector3(-.53f, 0, 5.6f));
            mark.y = .025f;
            Vector3 along = stage.InverseTransformDirection(yaw * Vector3.right);
            Vector3 depth = stage.InverseTransformDirection(yaw * Vector3.forward);
            Color iron = new Color32(37, 25, 38, 255), bulb = new Color32(255, 244, 191, 255);
            var spill = new PaintedSheet();
            spill.Face(mark, along, depth);
            for (int i = 0; i < 5; i++)
                spill.Arc(0, 0, 1.55f - i*.29f, 0, 0, 360, i*.001f, new Color32(255, 185, 73, 38));
            s.Face(mark, along, depth);
            s.Arc(0, 0, .27f, 0, 0, 360, .013f, iron);
            s.Arc(0, 0, .24f, .214f, 0, 360, .019f, hem);
            s.Face(mark, along, Vector3.up);
            s.Rail(0, .79f, .047f, 1.56f, .022f, .044f, iron);
            s.Panel(.013f, .78f, .008f, 1.49f, .029f, hem);
            s.Panel(0, 1.52f, .145f, .2f, .031f, iron);
            s.Arc(0, 1.74f, .145f, 0, 0, 360, .038f, bulb);
            s.Arc(0, 1.74f, .195f, .181f, -68, 248, .046f, hem);
            s.Save(stage, "OperaWing", group: "Inlay");
            spill.Face(mark, along, Vector3.up);
            for (int i = 1; i < 7; i++)
                spill.Arc(0, 1.74f, .13f + i*.079f, 0, 0, 360, .05f, new Color32(255, 177, 59, (byte)(29 - 4*i)));
            spill.Save(stage, "OperaWing", true, group: "Inlay");
        }

        /// <summary>
        /// Reads the level camera's settings into a new anchor, then removes the player, HUD and every gameplay root,
        /// all colliders, rigidbodies, audio sources and NullSpace behaviours (except <see cref="Kept"/>), and the rooms'
        /// Collision / DoorSockets children. What remains renders the level as it stands at its start.
        /// </summary>
        public static MenuBackdropAnchor Strip(Scene scene)
        {
            var anchorGo = new GameObject(MenuBackdropAnchor.ObjectName);
            SceneManager.MoveGameObjectToScene(anchorGo, scene);
            MenuBackdropAnchor anchor = anchorGo.AddComponent<MenuBackdropAnchor>();
            anchor.CaptureLighting(); // the level scene is the active scene while it is built
            Camera player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true))
                .FirstOrDefault(c => c.name == "PlayerCamera");
            if (player != null)
            {
                anchor.clearFlags = player.clearFlags;
                anchor.background = player.backgroundColor;
                anchor.farClip = player.farClipPlane;
                UniversalAdditionalCameraData data = player.GetUniversalAdditionalCameraData();
                anchor.rendererIndex = new SerializedObject(data).FindProperty("m_RendererIndex").intValue;
                anchor.antialiasing = (int)data.antialiasing;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == anchorGo) continue;
                bool presentation = root.GetComponentInChildren<Renderer>(true) != null
                                    || root.GetComponentInChildren<Light>(true) != null
                                    || root.GetComponentInChildren<UnityEngine.Rendering.Volume>(true) != null;
                if (GameplayRoots.Contains(root.name) || !presentation) UnityEngine.Object.DestroyImmediate(root);
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == anchorGo) continue;
                // renderers only a behaviour draws on its own condition go with it (the behaviour is stripped below):
                // chapter 5's far silhouette (player camera with the player in S1)
                foreach (BoulleeFarSilhouette far in root.GetComponentsInChildren<BoulleeFarSilhouette>(true).ToList())
                    if (far != null) UnityEngine.Object.DestroyImmediate(far.gameObject);
                DestroyBehaviours(root); // first: some require their collider / audio source
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (AudioSource a in root.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(a);
                foreach (Rigidbody r in root.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(r);
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null
                             && (t.name == GreyboxRoomBuilder.CollisionName || t.name == GreyboxRoomBuilder.DoorSocketsName)).ToList())
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            return anchor;
        }

        /// <summary>NullSpace behaviours, dependents first ([RequireComponent] blocks removing what is required).</summary>
        static void DestroyBehaviours(GameObject root)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                List<MonoBehaviour> left = root.GetComponentsInChildren<MonoBehaviour>(true)
                    .Where(b => b != null && !Kept.Contains(b.GetType())
                                && b.GetType().Namespace?.StartsWith("NullSpace", StringComparison.Ordinal) == true).ToList();
                if (left.Count == 0) return;
                foreach (MonoBehaviour b in left)
                {
                    bool required = b.GetComponents<MonoBehaviour>().Any(o => o != null && o != b && Requires(o.GetType(), b.GetType()));
                    if (!required) UnityEngine.Object.DestroyImmediate(b);
                }
            }
        }

        static bool Requires(Type by, Type type) =>
            by.GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>()
                .Any(r => (r.m_Type0 != null && r.m_Type0.IsAssignableFrom(type))
                          || (r.m_Type1 != null && r.m_Type1.IsAssignableFrom(type))
                          || (r.m_Type2 != null && r.m_Type2.IsAssignableFrom(type)));
    }
}
