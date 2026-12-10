using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Puzzles
{
    public enum EndingState
    {
        /// <summary>Not started (every level has the object; only a <c>goal.ending</c> level uses it).</summary>
        Idle,
        /// <summary>The camera leaves the eye (first 0.5 s of the move). Reduced motion: the fade to black.</summary>
        Detaching,
        /// <summary>8 s crane shot: ~300 m back along the player's up, rolling to world-upright. Skipped on reduced motion.</summary>
        PullingBack,
        /// <summary>NULL SPACE + time / rotations / links; ~4 s or Confirm.</summary>
        Title,
        /// <summary>Finished: fading out, then the main menu loads.</summary>
        Done
    }

    /// <summary>
    /// SYS-33 ending sequence (Levels_v0.2 §6.8, S10B contract). <see cref="PuzzleDirector"/> calls <see cref="Begin"/>
    /// when an ending goal is reached. Then:
    ///  - input is locked (the puzzle is in <see cref="PuzzleState.Ending"/>, the body in Stasis);
    ///  - the player camera is detached from the head and flown by this component (no Cinemachine): one smooth
    ///    ease over <see cref="DetachSeconds"/> + <see cref="PullBackSeconds"/>, ~<see cref="PullBackDistance"/> m back
    ///    along the player's up at <see cref="Begin"/>, always looking at the player's point, rolling so world +Y ends
    ///    at the top of the screen (the building stands upright again);
    ///  - the wind keeps blowing (own loop, an independent unregistered source at <see cref="WindLevel"/>): S8C made
    ///    the ducking an <see cref="Audio.AudioBus"/> concern — the <see cref="Audio.AmbientDirector"/> presses the
    ///    Music and Ambient buses to 0 within 2 s of Detaching, and this wind is not on those buses, so it is never
    ///    ducked;
    ///  - the title (<c>EndingView</c>) shows NULL SPACE and the PuzzleDirector stats for ~<see cref="TitleSeconds"/>
    ///    or until Confirm; progress is saved by the level flow (the chapter counts as completed) and the scene
    ///    fades back to the main menu.
    /// Comfort "reduced motion": no camera move — fade to black, cut to the static far shot, title.
    /// Runs on scaled time (the pause menu cannot open while the puzzle blocks input).
    /// </summary>
    [DefaultExecutionOrder(200)] // after the view layer: the camera pose written here is the final one each frame
    public class EndingDirector : MonoBehaviour
    {
        public const float DetachSeconds = 0.5f;
        public const float PullBackSeconds = 8f;
        public const float PullBackDistance = 300f;
        public const float TitleSeconds = 4f;
        /// <summary>Confirm is ignored for this long after the title appears (no accidental skip).</summary>
        public const float TitleConfirmDelay = 1f;
        /// <summary>Reduced motion: fade to black, and the fade back in on the far shot.</summary>
        public const float ReducedFadeSeconds = 0.5f;
        /// <summary>Done: fade to black before the main menu loads.</summary>
        public const float ExitFadeSeconds = 0.6f;
        const float WindLevel = 0.35f;
        const float WindFadeSeconds = 1.5f;
        const float MinFarClip = 2000f;

        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] PlayerMotor player;
        [SerializeField] bool loadMainMenuWhenDone = true;

        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }
        public PlayerMotor Player { get => player; set => player = value; }
        /// <summary>Tests can keep the scene after <see cref="EndingState.Done"/>; the game always loads the menu.</summary>
        public bool LoadMainMenuWhenDone { get => loadMainMenuWhenDone; set => loadMainMenuWhenDone = value; }

        public EndingState State { get; private set; }
        public bool IsActive => State != EndingState.Idle;
        /// <summary>0..1 through the camera part (Detaching + PullingBack, or the reduced-motion fade); 1 from Title on.</summary>
        public float Progress { get; private set; }
        /// <summary>The comfort setting was "reduced motion" at <see cref="Begin"/>: fade + cut, no camera move.</summary>
        public bool UsedReducedMotionPath { get; private set; }
        /// <summary>0 = clear, 1 = black. Drawn by <c>EndingView</c>.</summary>
        public float FadeAlpha { get; private set; }
        /// <summary>Seconds spent in the current state.</summary>
        public float StateSeconds { get; private set; }
        /// <summary>The ending's own wind loop, 0..1. Independent of the AudioBus ducks, so it never fades with them.</summary>
        public float WindVolume { get; private set; }

        /// <summary>The detached camera (the player's view camera) while the ending runs.</summary>
        public Camera EndingCamera { get; private set; }
        /// <summary>The point the camera keeps looking at (the player's feet at <see cref="Begin"/>).</summary>
        public Vector3 FocusPoint { get; private set; }
        /// <summary>The pull-back direction: the player's up at <see cref="Begin"/> (+X on the outside).</summary>
        public Vector3 PullDirection { get; private set; }
        /// <summary>The camera's distance from its start along <see cref="PullDirection"/>.</summary>
        public float PullDistance { get; private set; }
        /// <summary>Stats captured at Begin from the PuzzleDirector.</summary>
        public float CompletionSeconds { get; private set; }
        public int Rotations { get; private set; }
        public int Connects { get; private set; }
        public string StatsText => UiText.Get("complete.stats", (int)(CompletionSeconds / 60f),
            (int)(CompletionSeconds % 60f), Rotations, Connects);

        /// <summary>
        /// The next published chapter after this level's chapter (chapter 2 after 06), or null. When there is one the
        /// title offers "continue to chapter N" and "main menu" and waits for the choice (no time-out): a new player
        /// must not read the title as the end of the whole game (2026-11-18). Without one, the title times out to the
        /// main menu as before.
        /// </summary>
        public ChapterInfo NextChapter { get; private set; }
        public bool OffersNextChapter => NextChapter != null && NextChapter.Levels.Count > 0;
        /// <summary>The choice made on the title: the next chapter's first level, or the main menu.</summary>
        public bool ChoseNextChapter { get; private set; }
        /// <summary>The title accepts a choice (Title, after <see cref="TitleConfirmDelay"/>).</summary>
        public bool AcceptsChoice => State == EndingState.Title && StateSeconds >= TitleConfirmDelay;

        public event Action<EndingState> StateChanged;
        /// <summary>Raised once on entering <see cref="EndingState.Done"/> (before the main menu loads).</summary>
        public event Action Finished;

        Vector3 m_CameraStart;
        Quaternion m_RotationStart;
        /// <summary>Rise-first lead-in (0 when the ending starts on a wall): seconds, and the pose it ends in.</summary>
        float m_RiseSeconds;
        float m_LingerSeconds;
        Vector3 m_RiseEnd;
        Quaternion m_RiseEndRotation;
        Vector3 m_StartHint;
        float m_StartFieldOfView;
        float m_CraneFieldOfView = -1f;
        bool m_Confirmed;
        bool m_MenuRequested;
        AudioSource m_Wind;
        InputActionAsset m_Actions;
        readonly List<InputAction> m_ConfirmActions = new List<InputAction>();
        PlayerInputController m_Input;

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
        }

        void OnDestroy()
        {
            m_ConfirmActions.Clear();
            if (m_Actions != null) Destroy(m_Actions);
            if (m_Wind != null && m_Wind.clip != null) Destroy(m_Wind.clip); // synthesised here, owned here
        }

        /// <summary>
        /// Starts the sequence (PuzzleDirector, on reaching an ending goal). Returns false if it already ran or there is
        /// no player camera.
        /// </summary>
        public bool Begin()
        {
            if (IsActive) return false;
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (player == null) return false;
            var playerCamera = player.GetComponentInChildren<PlayerCamera>();
            Camera camera = playerCamera != null && playerCamera.ViewCamera != null
                ? playerCamera.ViewCamera
                : player.GetComponentInChildren<Camera>();
            if (camera == null) return false;

            player.ClearInput();
            player.EnterStasis();
            if (puzzle != null)
            {
                CompletionSeconds = puzzle.CompletionSeconds;
                Rotations = puzzle.Rotations;
                Connects = puzzle.Connects;
            }

            EndingCamera = camera;
            m_CameraStart = camera.transform.position;
            m_RotationStart = camera.transform.rotation;
            PullDirection = player.Up;
            FocusPoint = player.FeetPosition;
            m_StartHint = player.transform.forward;
            PlanRiseFirst();
            m_StartFieldOfView = camera.fieldOfView;
            m_CraneFieldOfView = -1f;
            // The camera now belongs to the ending: no view bob, no pitch, no body yaw moves it any more.
            camera.transform.SetParent(null, worldPositionStays: true);
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, MinFarClip);

            UsedReducedMotionPath = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            LevelInfo info = LevelInfo.Find();
            NextChapter = info != null && info.InSequence ? Chapters.NextChapter(Chapters.Of(info.LevelId)) : null;
            ChoseNextChapter = false;
            StartWind();
            m_Input = player.GetComponent<PlayerInputController>();
            Debug.Log($"[EndingDirector] Begin reducedMotion={UsedReducedMotionPath} up={PullDirection} " +
                      $"focus={FocusPoint} {StatsText}");
            SetState(EndingState.Detaching);
            return true;
        }

        /// <summary>
        /// Title: Confirm / Jump / Interact (ignored for the first second). With a next chapter it means "continue to
        /// chapter N" (the primary choice); without one it skips to the main menu.
        /// </summary>
        public void Confirm()
        {
            if (!AcceptsChoice) return;
            if (OffersNextChapter) ChoseNextChapter = true;
            m_Confirmed = true;
        }

        /// <summary>Title button: the next chapter's first level (after the exit fade).</summary>
        public void ChooseNextChapter()
        {
            if (!AcceptsChoice || !OffersNextChapter) return;
            ChoseNextChapter = true;
            m_Confirmed = true;
        }

        /// <summary>Title button: the main menu.</summary>
        public void ChooseMainMenu()
        {
            if (!AcceptsChoice) return;
            ChoseNextChapter = false;
            m_Confirmed = true;
        }

        void Update()
        {
            if (!IsActive) return;
            float dt = Time.deltaTime;
            StateSeconds += dt;
            UpdateAudio(dt);
            switch (State)
            {
                case EndingState.Detaching:
                    if (UsedReducedMotionPath)
                    {
                        FadeAlpha = Mathf.Clamp01(StateSeconds / ReducedFadeSeconds);
                        Progress = FadeAlpha;
                        if (StateSeconds >= ReducedFadeSeconds)
                        {
                            CutToFarShot();
                            EnterTitle();
                        }
                    }
                    else
                    {
                        Progress = CameraTime / CameraSeconds;
                        if (StateSeconds >= m_RiseSeconds + DetachSeconds) SetState(EndingState.PullingBack);
                    }
                    break;
                case EndingState.PullingBack:
                    Progress = Mathf.Clamp01(CameraTime / CameraSeconds);
                    if (StateSeconds >= PullBackSeconds + m_LingerSeconds) EnterTitle();
                    break;
                case EndingState.Title:
                    if (UsedReducedMotionPath) FadeAlpha = 1f - Mathf.Clamp01(StateSeconds / ReducedFadeSeconds);
                    PollConfirm();
                    if (m_Confirmed || (!OffersNextChapter && StateSeconds >= TitleSeconds)) EnterDone();
                    break;
                case EndingState.Done:
                    FadeAlpha = Mathf.Max(FadeAlpha, Mathf.Clamp01(StateSeconds / ExitFadeSeconds));
                    if (StateSeconds >= ExitFadeSeconds && !m_MenuRequested && loadMainMenuWhenDone)
                    {
                        m_MenuRequested = true;
                        if (ChoseNextChapter && OffersNextChapter) LevelFlow.LoadLevel(NextChapter.Levels[0], fadeIn: true);
                        else LevelFlow.LoadMainMenu();
                    }
                    break;
            }
        }

        /// <summary>Seconds since the camera move started (Detaching, incl. any rise-first lead-in, + PullingBack).</summary>
        float CameraTime => State == EndingState.Detaching ? StateSeconds
                          : State == EndingState.PullingBack ? m_RiseSeconds + DetachSeconds + StateSeconds
                          : CameraSeconds;

        /// <summary>Length of the whole camera move: the rise-first lead-in (if any) + detach + pull-back.</summary>
        public float CameraSeconds => m_RiseSeconds + DetachSeconds + PullBackSeconds + m_LingerSeconds;
        /// <summary>Seconds the crane lingers on the way out (<see cref="RiseLingerSeconds"/> after a rise-first lead-in, else 0).</summary>
        public float LingerSeconds => m_LingerSeconds;

        /// <summary>
        /// Crane clock with a linger: <paramref name="t"/> seconds into a crane of DetachSeconds + PullBackSeconds +
        /// <paramref name="linger"/> map to the plain crane's time. Over the first 2 × linger seconds the clock runs at
        /// 1 − (1 − cos 2πu) / 2 (smooth, never backwards, at rest halfway), so it ends exactly linger seconds behind.
        /// </summary>
        public static float CraneWarp(float t, float linger)
        {
            if (linger <= 0f) return t;
            float w = 2f * linger, u = Mathf.Clamp01(t / w);
            return t - linger * (u - Mathf.Sin(2f * Mathf.PI * u) / (2f * Mathf.PI));
        }
        /// <summary>The ending started on level ground beside an exterior facade: the camera rises first (see <see cref="RiseFirstSeconds"/>).</summary>
        public bool RisesFirst => m_RiseSeconds > 0f;

        /// <summary>
        /// Ch1 finale (Ch1_Wing_Impossible_Beats_v0.1 §3): the ending can start on level ground (a yard on the roof) in a
        /// level whose exterior cell is a wall. Then the camera first pulls up and back over <see cref="RiseFirstSeconds"/>
        /// to a three-quarter view of the room the player stands in (<see cref="RiseFirstHeight"/> up,
        /// <see cref="RiseFirstBack"/> behind the player's heading, looking at the room's floor centre: the yard and its
        /// shed), and from there runs the usual crane along the facade's outward normal (the whole building). An ending
        /// on the wall itself is unchanged. Playtest v2 #4: a straight top-down rise read the yard as another roof.
        /// </summary>
        public const float RiseFirstSeconds = 3f, RiseFirstHeight = 22f, RiseFirstBack = 24f;
        /// <summary>
        /// Ch1 playtest v2 F-2 (2026-12-10): after a rise-first lead-in the crane slows to a stop where the building's
        /// windowed facade and the yard with its shed on the roof are both in the picture ("each inside the other"),
        /// then pulls on: <see cref="CraneWarp"/> adds this many seconds to the crane.
        /// </summary>
        public const float RiseLingerSeconds = 1.6f;
        /// <summary>The rise frames the room's centre from where the player stands, unless the player is this close to it.</summary>
        public const float RiseFrameMinDistance = 2f;

        void PlanRiseFirst()
        {
            m_RiseSeconds = 0f;
            m_LingerSeconds = 0f;
            if (Mathf.Abs(Vector3.Dot(PullDirection, Vector3.up)) < 0.5f) return;
            RoomShell facade = null, here = null;
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                Vector3 g = shell.CellGravity;
                if (shell.IsExterior && Mathf.Abs(Vector3.Dot(g, Vector3.up)) < 0.5f) facade = shell;
                if (shell.Contains(player.transform.position)) here = shell;
            }
            if (facade == null) return;
            PullDirection = -GravityAxis.Snap(facade.CellGravity);
            m_RiseSeconds = RiseFirstSeconds;
            m_LingerSeconds = RiseLingerSeconds;
            Vector3 centre = here != null ? here.transform.position : FocusPoint;
            // F-2: look at the room's centre (the shed) over the player's shoulder, so the shed's front and the EXIT pad
            // the player stands on are in the frame whichever way the player last walked.
            Vector3 heading = Vector3.ProjectOnPlane(centre - player.FeetPosition, Vector3.up);
            if (heading.sqrMagnitude < RiseFrameMinDistance * RiseFrameMinDistance)
                heading = Vector3.ProjectOnPlane(m_StartHint, Vector3.up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.forward;
            heading.Normalize();
            m_StartHint = heading; // the crane's first screen-up continues the rise's view
            m_RiseEnd = centre - heading * RiseFirstBack + Vector3.up * RiseFirstHeight;
            m_RiseEndRotation = Quaternion.LookRotation(centre - m_RiseEnd, Vector3.up);
        }

        void LateUpdate()
        {
            if (!IsActive || EndingCamera == null) return;
            if (!UsedReducedMotionPath && (State == EndingState.Detaching || State == EndingState.PullingBack))
                PoseCamera(CameraTime / CameraSeconds);
            // PlayerCamera re-applies the settings FOV every LateUpdate (it runs earlier); keep the crane's lens until
            // the scene unloads. Nothing is saved: the settings FOV is untouched.
            if (m_CraneFieldOfView > 0f) EndingCamera.fieldOfView = m_CraneFieldOfView;
        }

        /// <summary>
        /// The crane shot at normalised time <paramref name="x"/> (0..1): <see cref="CranePose"/> with this run's start.
        /// </summary>
        void PoseCamera(float x)
        {
            float t = Mathf.Clamp01(x) * CameraSeconds;
            if (t < m_RiseSeconds)
            {
                float r = Smooth(t / m_RiseSeconds);
                EndingCamera.transform.SetPositionAndRotation(Vector3.Lerp(m_CameraStart, m_RiseEnd, r),
                    Quaternion.Slerp(m_RotationStart, m_RiseEndRotation, Smooth(Mathf.Clamp01(t / (m_RiseSeconds * 0.6f)))));
                PullDistance = 0f;
                return;
            }
            float cx = CraneWarp(t - m_RiseSeconds, m_LingerSeconds) / (DetachSeconds + PullBackSeconds);
            Vector3 start = m_RiseSeconds > 0f ? m_RiseEnd : m_CameraStart;
            Quaternion startRotation = m_RiseSeconds > 0f ? m_RiseEndRotation : m_RotationStart;
            Pose pose = CranePose(start, startRotation, FocusPoint, PullDirection, m_StartHint, cx, out float pulled);
            PullDistance = pulled;
            m_CraneFieldOfView = CraneFieldOfView(m_StartFieldOfView, cx);
            EndingCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            EndingCamera.fieldOfView = m_CraneFieldOfView;
        }

        /// <summary>Reduced motion: the final frame of the crane shot (same pose and lens), at once.</summary>
        void CutToFarShot()
        {
            if (EndingCamera == null) return;
            PoseCamera(1f);
        }

        // ------------------------------------------------------------------ crane composition (S10A, option A)
        /// <summary>Final lens (vertical FOV, degrees): the 48 m building fills about a third of the frame at ~370 m.</summary>
        public const float CraneFinalFieldOfView = 27f;
        /// <summary>
        /// Final camera offset beyond the <see cref="PullBackDistance"/> pull along Up: <see cref="CraneRise"/> m up
        /// world +Y and <see cref="CraneSide"/> m to the side (Cross(world up, Up)), for a high three-quarter view
        /// looking down into the building's notch. Only when Up is horizontal (an exterior wall); otherwise straight out.
        /// </summary>
        public const float CraneRise = 125f, CraneSide = 130f;
        /// <summary>The look target sinks this far down world Y from the feet, to the middle of the building.</summary>
        public const float CraneAimDrop = 36f; // was 20: the building sits higher in the last frame, clear of the lower-third title (ch1 playtest v2 #4)

        /// <summary>
        /// The crane pose at normalised time <paramref name="x"/> (0..1). One smoothstep moves the camera along a straight
        /// line from <paramref name="cameraStart"/> to its final offset (PullBackDistance along
        /// <paramref name="pullDirection"/> + rise + side), so the 0.5 s detach is its gentle start and the move ends at
        /// rest; the aim turns from <paramref name="rotationStart"/> to the target over the first 3 s, and screen-up turns
        /// from <paramref name="startHint"/> to world +Y over 1.5–7.5 s (no roll at the end). Pure: also used by the
        /// art capture and tests. <paramref name="pullDistance"/> = distance travelled along the pull direction.
        /// </summary>
        public static Pose CranePose(Vector3 cameraStart, Quaternion rotationStart, Vector3 focus, Vector3 pullDirection,
            Vector3 startHint, float x, out float pullDistance)
        {
            x = Mathf.Clamp01(x);
            float t = x * (DetachSeconds + PullBackSeconds);
            float s = Smooth(x);
            Vector3 n = pullDirection.normalized;
            Vector3 side = Vector3.zero, rise = Vector3.zero;
            if (Mathf.Abs(Vector3.Dot(n, Vector3.up)) < 0.5f)
            {
                side = Vector3.Cross(Vector3.up, n).normalized * CraneSide;
                rise = Vector3.up * CraneRise;
            }
            pullDistance = PullBackDistance * s;
            Vector3 position = cameraStart + n * pullDistance + (side + rise) * s;
            Vector3 target = focus + (rise.sqrMagnitude > 0f ? Vector3.down * (CraneAimDrop * s) : Vector3.zero);
            float aim = Smooth(Mathf.Clamp01(t / 3f));
            float roll = Smooth(Mathf.Clamp01((t - 1.5f) / 6f));
            return new Pose(position, Quaternion.Slerp(rotationStart, LookAt(position, target, n, startHint, roll), aim));
        }

        /// <summary>The crane's vertical FOV at normalised time <paramref name="x"/>: eases with the move to <see cref="CraneFinalFieldOfView"/>.</summary>
        public static float CraneFieldOfView(float startFieldOfView, float x) =>
            Mathf.Lerp(startFieldOfView, CraneFinalFieldOfView, Smooth(Mathf.Clamp01(x)));

        /// <summary>Looks from <paramref name="position"/> at <paramref name="target"/>; screen-up turns from the heading to world +Y.</summary>
        static Quaternion LookAt(Vector3 position, Vector3 target, Vector3 pullDirection, Vector3 heading, float roll)
        {
            Vector3 look = target - position;
            if (look.sqrMagnitude < 1e-6f) look = -pullDirection;
            look.Normalize();
            Vector3 startHint = Vector3.ProjectOnPlane(heading, look);
            if (startHint.sqrMagnitude < 1e-6f) startHint = Vector3.ProjectOnPlane(Vector3.up, look);
            if (startHint.sqrMagnitude < 1e-6f) startHint = Vector3.ProjectOnPlane(Vector3.forward, look);
            Vector3 endHint = Vector3.ProjectOnPlane(Vector3.up, look);
            // Looking straight down world Y (an ending under normal gravity) has no "upright" roll: keep the heading.
            if (endHint.sqrMagnitude < 1e-4f) endHint = startHint;
            Vector3 hint = Vector3.Slerp(startHint.normalized, endHint.normalized, roll);
            return Quaternion.LookRotation(look, hint);
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        void EnterTitle()
        {
            Progress = 1f;
            if (!UsedReducedMotionPath)
            {
                FadeAlpha = 0f;
                if (EndingCamera != null) PoseCamera(1f); // the exact end of the crane shot, held under the title
            }
            else CutToFarShot();
            // Chapters_Design §3: the chapter (not the whole game) is marked complete when the show is over —
            // LevelFlowDirector listens for Finished and records it on the way to the main menu.
            EnableConfirmInput();
            SetState(EndingState.Title);
        }

        void EnterDone()
        {
            string target = ChoseNextChapter && OffersNextChapter ? NextChapter.Levels[0] : "main menu";
            Debug.Log($"[EndingDirector] Done ({(m_Confirmed ? "confirmed" : "timed out")}) -> {target}");
            SetState(EndingState.Done);
            Finished?.Invoke();
        }

        void SetState(EndingState state)
        {
            if (State == state) return;
            State = state;
            StateSeconds = 0f;
            Debug.Log($"[EndingDirector] {state}");
            StateChanged?.Invoke(state);
        }

        // --- Input (Title only) -----------------------------------------------------------------------------------

        /// <summary>A private copy of the player's actions: Confirm / Jump / Interact skip the title.</summary>
        void EnableConfirmInput()
        {
            if (m_Input == null || m_Input.Actions == null || m_Actions != null) return;
            m_Actions = Instantiate(m_Input.Actions);
            InputActionMap map = m_Actions.FindActionMap("Player");
            if (map == null) return;
            foreach (string name in new[] { "Confirm", "Jump", "Interact" })
            {
                InputAction action = map.FindAction(name);
                if (action == null) continue;
                action.Enable();
                m_ConfirmActions.Add(action);
            }
        }

        void PollConfirm()
        {
            foreach (InputAction action in m_ConfirmActions)
                if (action.WasPressedThisFrame()) Confirm();
        }

        /// <summary>The key shown under the title, from the active bindings (B7: never hard-coded).</summary>
        public string ContinueKeyLabel => m_Input != null ? m_Input.BindingLabel("Jump") : "";

        // --- Audio ------------------------------------------------------------------------------------------------

        void StartWind()
        {
            if (m_Wind != null) return;
            m_Wind = gameObject.AddComponent<AudioSource>();
            m_Wind.playOnAwake = false;
            m_Wind.loop = true;
            m_Wind.spatialBlend = 0f;
            m_Wind.priority = 16;
            m_Wind.volume = 0f;
            m_Wind.clip = SynthesizeWind();
            m_Wind.Play();
        }

        void UpdateAudio(float dt)
        {
            // S8C: everything else is ducked by the AmbientDirector through AudioBus.SetDuck (Music + Ambient buses
            // to 0 within 2 s of Detaching); this wind is deliberately off those buses and keeps its own fade.
            float windTarget = State == EndingState.Done ? 0f : WindLevel;
            float windRate = State == EndingState.Done ? WindLevel / ExitFadeSeconds : WindLevel / WindFadeSeconds;
            WindVolume = Mathf.MoveTowards(WindVolume, windTarget, windRate * dt);
            // Off the ducked Music/Ambient buses, but still under the player's volume settings: master × the Music
            // setting (which governs ambience). WindVolume stays the 0..WindLevel fade level.
            if (m_Wind != null) m_Wind.volume = WindVolume * GameSettings.MasterVolume * GameSettings.MusicVolume;
        }

        /// <summary>Placeholder wind: looped brown noise with slow gusts (same style as the other synth audio).</summary>
        static AudioClip SynthesizeWind()
        {
            const int rate = 22050;
            const float seconds = 4f;
            int count = (int)(rate * seconds);
            var data = new float[count];
            var random = new System.Random(6106);
            float brown = 0f, low = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float gust = 0.65f + 0.22f * Mathf.Sin(2f * Mathf.PI * 0.25f * t) + 0.13f * Mathf.Sin(2f * Mathf.PI * 0.75f * t + 1.1f);
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.04f, -1f, 1f) * 0.995f;
                low += (brown - low) * 0.12f;
                data[i] = low * gust * 1.6f;
            }
            // Crossfade the last 0.25 s into the start so the loop never clicks.
            int fade = rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = data[i] * w + data[count - fade + i] * (1f - w);
            }
            var trimmed = new float[count - fade];
            Array.Copy(data, trimmed, trimmed.Length);
            var clip = AudioClip.Create("EndingWind", trimmed.Length, 1, rate, false);
            clip.SetData(trimmed, 0);
            return clip;
        }
    }
}
