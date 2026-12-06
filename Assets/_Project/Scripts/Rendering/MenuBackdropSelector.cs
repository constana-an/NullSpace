using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// The main menu shows the chapter the save is in (global front, 2026-11-18). Chapters 1–2 keep the built-in Art_v2
    /// hall (<see cref="hall"/>); a chapter with a generated <c>MenuBackdrop_ch&lt;n&gt;</c> scene in the build loads it
    /// additively, hides the hall, copies the backdrop's lighting settings (ambient, skybox, fog) onto the menu scene, which stays
    /// the active scene, and points the menu camera at it through the scene's <see cref="MenuBackdropAnchor"/>. No save, or no scene for the
    /// chapter: the hall, exactly as before. Sits on the menu camera next to <see cref="MenuCameraDrift"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MenuBackdropSelector : MonoBehaviour
    {
        public const string ScenePrefix = "MenuBackdrop_ch";
        public const string NightSuffix = "_night";

        [Tooltip("The built-in hall backdrop root (chapters 1–2 and the fallback).")]
        public GameObject hall;

        /// <summary>The backdrop scene in use, or null for the hall (tests).</summary>
        public string ActiveBackdrop { get; private set; }

        public static string SceneName(int chapterNumber, bool night = false) =>
            ScenePrefix + chapterNumber + (night ? NightSuffix : "");

        /// <summary>
        /// The backdrop scene for a saved level, or null for the hall. Chapter 5 shows its night scene once the save has
        /// the night ending (<paramref name="c5NightEnding"/>); the day scene if the build has no night one.
        /// </summary>
        public static string SceneFor(string levelId, bool c5NightEnding = false)
        {
            if (string.IsNullOrEmpty(levelId)) return null;
            ChapterInfo chapter = Chapters.Of(levelId);
            if (chapter == null) return null;
            int number = Chapters.LookNumberOf(chapter); // keyed by id, not position (ch1 + ch2 merge)
            if (c5NightEnding && number == 5 && Application.CanStreamedLevelBeLoaded(SceneName(number, night: true)))
                return SceneName(number, night: true);
            string scene = SceneName(number);
            return Application.CanStreamedLevelBeLoaded(scene) ? scene : null;
        }

        void Awake()
        {
            GameProgress progress = GameProgress.Current;
            string scene = SceneFor(progress.HasContinue ? progress.CurrentLevel : null, progress.C5NightEnding);
            if (scene == null) return;
            if (hall != null) hall.SetActive(false);
            ActiveBackdrop = scene;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(scene, LoadSceneMode.Additive);
        }

        bool m_Night;

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            if (m_Night) Shader.SetGlobalFloat(BoulleeNightLight.NightId, 0f);
        }

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != ActiveBackdrop) return;
            SceneManager.sceneLoaded -= OnLoaded;
            // The menu stays the active scene (autoplay, ambience and probes read the active scene's name): the
            // backdrop's lighting settings are copied over instead.
            MenuBackdropAnchor anchor = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out anchor)) break;
            if (anchor != null) Apply(anchor);
        }

        void Apply(MenuBackdropAnchor anchor)
        {
            anchor.ApplyLighting();
            m_Night = anchor.night;
            if (m_Night) Shader.SetGlobalFloat(BoulleeNightLight.NightId, 1f);
            var cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.clearFlags = anchor.clearFlags;
                cam.backgroundColor = anchor.background;
                cam.farClipPlane = anchor.farClip;
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                data.SetRenderer(anchor.rendererIndex);
                data.antialiasing = (AntialiasingMode)anchor.antialiasing;
            }
            if (TryGetComponent(out MenuCameraDrift drift))
            {
                drift.basePosition = anchor.eyePosition;
                drift.baseYaw = anchor.yaw;
                drift.basePitch = anchor.pitch;
                drift.dolly = anchor.dolly;
                drift.turning = null;
                drift.ApplyPose(0f);
            }
            if (TryGetComponent(out MenuBackdropLayout layout))
            {
                layout.scrim = anchor.scrim;
                layout.veil.a = anchor.veil;
            }
        }
    }
}
