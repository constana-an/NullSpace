using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter outro (global front, 2026-11-18). When the last level of a chapter is solved (a chapter end without an
    /// ending goal: the chapter-complete screen follows), the camera leaves the player's eye instead of fading to black:
    /// it rises straight up looking down at the player, out through the ceiling, and swings out to a high three-quarter
    /// view of the whole level — every room floating in the void (the school from above in chapter 4) — then keeps
    /// circling slowly under the chapter-complete band. Letterbox bars (<c>ChapterOutroView</c>) frame the move.
    /// <see cref="PuzzleDirector"/> starts it from <c>BeginComplete</c> and enters Complete after
    /// <see cref="MoveSeconds"/> with no black fade. The level's 06-style ending goal (<see cref="EndingDirector"/>)
    /// and "reduced motion" keep the old behaviour (fade to black). Runtime only: added by the PuzzleDirector, no
    /// scene data.
    /// </summary>
    [DefaultExecutionOrder(200)] // after PlayerCamera / PlayerViewMotion: the pose written here is the final one each frame
    public sealed class ChapterOutroDirector : MonoBehaviour
    {
        /// <summary>The move from the eye to the overview; the chapter-complete screen appears when it ends.</summary>
        public const float MoveSeconds = 4.5f;
        /// <summary>The first part: straight up, looking down at the player.</summary>
        public const float RiseSeconds = 1.3f;
        public const float RiseHeight = 7f;
        /// <summary>The overview: elevation, lens, slow orbit and the extra yaw from the player's heading.</summary>
        public const float Elevation = 32f, FinalFieldOfView = 38f, OrbitDegreesPerSecond = 3.5f, YawOffset = 30f;
        /// <summary>Overview distance = bounds radius / sin(FOV/2) × this.</summary>
        public const float Framing = 0.82f;
        /// <summary>Ch5 Monument outro: stays inside the 40 m Cenotaph sphere (Room_N5, r ≈ 19.75 m) with culling ON.</summary>
        public const float MonumentInteriorRadius = 11.2f, MonumentElevation = 18f, MonumentFieldOfView = 56f;
        public const float MonumentCutAt = 0.7f, MonumentFadeSeconds = 0.35f;

        Camera m_Camera;
        Transform m_CameraParent;
        Vector3 m_LocalPosition;
        Quaternion m_LocalRotation;
        float m_FarClip, m_StartFieldOfView;
        Vector3 m_Start, m_Feet, m_Focus, m_Heading;
        Quaternion m_StartRotation;
        float m_Radius;
        RoomVisibility m_Culling;
        bool m_CullingWasEnabled;
        bool m_MonumentMode, m_MonumentCrossRoom;

        public bool IsPlaying { get; private set; }
        /// <summary>Seconds since <see cref="Begin"/>.</summary>
        public float Seconds { get; private set; }
        public bool MoveDone => IsPlaying && Seconds >= MoveSeconds;
        /// <summary>0..1 letterbox amount (the view draws it).</summary>
        public float Letterbox => IsPlaying ? Smooth(Mathf.Clamp01(Seconds / 0.7f)) : 0f;
        /// <summary>Optional brief fade (Ch5 day cross-room transition from N6 into N5 Cenotaph).</summary>
        public float FadeAlpha { get; private set; }
        /// <summary>The overview's look point and the radius it frames (tests).</summary>
        public Vector3 Focus => m_Focus;
        public float Radius => m_Radius;
        public Camera OutroCamera => m_Camera;

        /// <summary>
        /// True for the last level of a chapter in the sequence, outside the 06-style ending, unless the comfort
        /// setting is reduced motion.
        /// </summary>
        public static bool ShouldPlay(string levelId, bool endingGoal)
        {
            if (endingGoal || string.IsNullOrEmpty(levelId) || !LevelSequence.Contains(levelId)) return false;
            if (Chapters.Of(levelId) == null || Chapters.NextLevelInChapter(levelId) != null) return false;
            return ComfortSettings.Rotation != RotationComfort.ReducedMotion;
        }

        /// <summary>Takes the player camera. Returns false (nothing changed) without one.</summary>
        public bool Begin(PlayerMotor player)
        {
            if (IsPlaying || player == null) return false;
            var playerCamera = player.GetComponentInChildren<PlayerCamera>();
            Camera camera = playerCamera != null && playerCamera.ViewCamera != null
                ? playerCamera.ViewCamera : player.GetComponentInChildren<Camera>();
            if (camera == null) return false;
            m_Camera = camera;
            m_CameraParent = camera.transform.parent;
            m_LocalPosition = camera.transform.localPosition;
            m_LocalRotation = camera.transform.localRotation;
            m_FarClip = camera.farClipPlane;
            m_StartFieldOfView = camera.fieldOfView;
            m_Start = camera.transform.position;
            m_StartRotation = camera.transform.rotation;
            m_Feet = player.FeetPosition;
            m_Heading = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
            if (m_Heading.sqrMagnitude < 1e-4f) m_Heading = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (m_Heading.sqrMagnitude < 1e-4f) m_Heading = Vector3.forward;
            m_Heading.Normalize();
            ChapterInfo chapter = Chapters.Of(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            int chapterNumber = chapter != null ? Chapters.NumberOf(chapter) : 0;
            RoomShell monumentHall = chapterNumber == 5 ? FindMonumentHall() : null;
            m_MonumentMode = monumentHall != null;
            m_Culling = null;
            if (m_MonumentMode)
            {
                m_Focus = monumentHall.PivotWorld + Vector3.up * 0.2f;
                m_Radius = MonumentInteriorRadius;
                m_MonumentCrossRoom = !monumentHall.Contains(m_Feet, 0.5f);
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 120f);
            }
            else
            {
                LevelBounds(out m_Focus, out m_Radius);
                m_Radius *= ChapterFraming(chapterNumber);
                m_MonumentCrossRoom = false;
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, OverviewDistance(m_Radius) * 4f);
                m_Culling = FindAnyObjectByType<RoomVisibility>();
                if (m_Culling != null)
                {
                    m_CullingWasEnabled = m_Culling.Enabled;
                    m_Culling.Enabled = false; // the overview sees every room
                }
            }
            FadeAlpha = 0f;
            Seconds = 0f;
            IsPlaying = true;
            Debug.Log($"[ChapterOutro] Begin focus={m_Focus} radius={m_Radius:F1} monument={m_MonumentMode}");
            return true;
        }

        /// <summary>Gives the camera back to the player (Reset from the completion screen, scene teardown).</summary>
        public void Stop()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            FadeAlpha = 0f;
            if (m_Camera != null)
            {
                m_Camera.transform.SetParent(m_CameraParent, false);
                m_Camera.transform.localPosition = m_LocalPosition;
                m_Camera.transform.localRotation = m_LocalRotation;
                m_Camera.farClipPlane = m_FarClip;
                m_Camera.fieldOfView = m_StartFieldOfView;
            }
            if (m_Culling != null) m_Culling.Enabled = m_CullingWasEnabled;
        }

        void OnDisable() => Stop();

        void Update()
        {
            if (IsPlaying) Seconds += Time.deltaTime;
        }

        void LateUpdate()
        {
            if (!IsPlaying || m_Camera == null) return;
            Pose pose;
            float fovBlend;
            float endFov = m_MonumentMode ? MonumentFieldOfView : FinalFieldOfView;
            if (m_MonumentMode)
            {
                pose = MonumentPoseAt(m_Start, m_StartRotation, m_Focus, m_Radius, m_Heading, Seconds,
                    m_MonumentCrossRoom, out fovBlend, out float fadeAlpha);
                FadeAlpha = fadeAlpha;
            }
            else
            {
                pose = PoseAt(m_Start, m_StartRotation, m_Feet, m_Focus, m_Radius, m_Heading, Seconds, out fovBlend);
                FadeAlpha = 0f;
            }
            m_Camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            m_Camera.fieldOfView = Mathf.Lerp(m_StartFieldOfView, endFov, fovBlend);
        }

        static RoomShell FindMonumentHall()
        {
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
                if (shell != null && shell.RoomId == "Room_N5") return shell;
            return null;
        }

        /// <summary>The level's rooms (every <see cref="RoomShell"/>'s renderers): centre and bounding radius.</summary>
        void LevelBounds(out Vector3 center, out float radius)
        {
            bool any = false;
            Bounds bounds = default;
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) bounds = new Bounds(m_Feet, Vector3.one * 8f);
            center = bounds.center;
            radius = Mathf.Max(6f, bounds.extents.magnitude);
        }

        /// <summary>
        /// Per-chapter pull-in on the overview distance (user 2026-11-18: chapter 3 read too far away). Chapter 3's
        /// rooms float far apart in a tall volume (F3: 8 rooms over 59 × 24 × 36 m), so the bounding sphere is mostly
        /// empty air; 0.75 keeps the whole set in frame through the orbit.
        /// </summary>
        public static float ChapterFraming(int chapterNumber) => chapterNumber == 3 ? 0.75f : 1f;

        public static float OverviewDistance(float radius) =>
            radius / Mathf.Sin(FinalFieldOfView * 0.5f * Mathf.Deg2Rad) * Framing;

        /// <summary>
        /// The outro camera at <paramref name="t"/> seconds (pure; tests and probes). Position: a quadratic Bézier from
        /// the eye, over a point <see cref="RiseHeight"/> straight above it, to the overview (which keeps orbiting the
        /// focus). Aim: from the eye's rotation down at the feet over the rise, then over to the level's centre.
        /// <paramref name="fovBlend"/> 0..1 eases the lens to <see cref="FinalFieldOfView"/>.
        /// </summary>
        public static Pose PoseAt(Vector3 start, Quaternion startRotation, Vector3 feet, Vector3 focus, float radius,
            Vector3 heading, float t, out float fovBlend)
        {
            float x = Mathf.Clamp01(t / MoveSeconds);
            float s = Smoother(x);
            fovBlend = s;
            float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg + YawOffset + OrbitDegreesPerSecond * t;
            Vector3 end = focus - Quaternion.Euler(Elevation, yaw, 0f) * Vector3.forward * OverviewDistance(radius);
            Vector3 rise = start + Vector3.up * RiseHeight;
            Vector3 position = (1 - s) * (1 - s) * start + 2f * (1 - s) * s * rise + s * s * end;

            Vector3 target = Vector3.Lerp(feet, focus, Smooth(Mathf.Clamp01((t - RiseSeconds * 0.6f) / (MoveSeconds - RiseSeconds))));
            Vector3 look = target - position;
            if (look.sqrMagnitude < 1e-6f) look = Vector3.down;
            look.Normalize();
            // Screen-up: world up nudged towards the heading while the camera looks (nearly) straight down over the
            // player, so the frame never spins at the vertical; the nudge fades out before the overview (no roll).
            float headingWeight = 2f * (1f - Smooth(Mathf.Clamp01((t - RiseSeconds * 1.4f) / (MoveSeconds * 0.4f))));
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up + heading * headingWeight, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(heading, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, look);
            Quaternion aim = Quaternion.LookRotation(look, up.normalized);
            float turn = Smooth(Mathf.Clamp01(t / RiseSeconds));
            return new Pose(position, Quaternion.Slerp(startRotation, aim, turn));
        }

        /// <summary>
        /// Chapter 5 Monument interior outro (pure; tests): never leaves the Cenotaph sphere (r &lt; 19.75 m) or opens
        /// the culling void. Night (<paramref name="crossRoom"/> false) rises gently from the star disc and pulls into an
        /// interior orbit; Day (<paramref name="crossRoom"/> true) fades briefly from N6's shrine threshold into the sunlit
        /// N5 Cenotaph before sweeping into the same monumental framing.
        /// </summary>
        public static Pose MonumentPoseAt(Vector3 start, Quaternion startRotation, Vector3 focus, float interiorRadius,
            Vector3 heading, float t, bool crossRoom, out float fovBlend, out float fadeAlpha)
        {
            float baseYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg + YawOffset;
            float yaw = baseYaw + OrbitDegreesPerSecond * t;
            Vector3 target = focus + Vector3.down * 0.5f;
            if (crossRoom)
            {
                float dCut = Mathf.Abs(t - MonumentCutAt);
                fadeAlpha = Smooth(1f - Mathf.Clamp01(dCut / MonumentFadeSeconds));
                if (t < MonumentCutAt)
                {
                    float u = Smooth(Mathf.Clamp01(t / MonumentCutAt));
                    fovBlend = 0f;
                    Vector3 pos = start + (startRotation * Vector3.back * 0.5f + Vector3.up * 0.35f) * u;
                    return new Pose(pos, startRotation);
                }
                float post = Smooth(Mathf.Clamp01((t - MonumentCutAt) / (MoveSeconds - MonumentCutAt)));
                fovBlend = post;
                float r = Mathf.Lerp(interiorRadius * 0.65f, interiorRadius, post);
                float el = Mathf.Lerp(12f, MonumentElevation, post);
                Vector3 posInHall = focus - Quaternion.Euler(el, yaw, 0f) * Vector3.forward * r;
                Vector3 lookInHall = (target - posInHall).normalized;
                return new Pose(posInHall, Quaternion.LookRotation(lookInHall, Vector3.up));
            }

            fadeAlpha = 0f;
            float s = Smoother(Mathf.Clamp01(t / MoveSeconds));
            fovBlend = s;
            Vector3 end = focus - Quaternion.Euler(MonumentElevation, yaw, 0f) * Vector3.forward * interiorRadius;
            Vector3 rise = start + Vector3.up * 2.6f;
            Vector3 position = (1 - s) * (1 - s) * start + 2f * (1 - s) * s * rise + s * s * end;
            Vector3 look = (target - position);
            if (look.sqrMagnitude < 1e-6f) look = Vector3.forward;
            look.Normalize();
            float headingWeight = 1.5f * (1f - Smooth(Mathf.Clamp01((t - RiseSeconds * 1.2f) / (MoveSeconds * 0.4f))));
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up + heading * headingWeight, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.up, look);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, look);
            Quaternion aim = Quaternion.LookRotation(look, up.normalized);
            float turn = Smooth(Mathf.Clamp01(t / RiseSeconds));
            return new Pose(position, Quaternion.Slerp(startRotation, aim, turn));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
        static float Smoother(float x) => x * x * x * (x * (x * 6f - 15f) + 10f);
    }
}
