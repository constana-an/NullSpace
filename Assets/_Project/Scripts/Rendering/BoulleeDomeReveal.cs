using System;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 A8 (ArtBible/Ch5_A8_Plan.md P0, user decision 2026-11-23): the first time the player walks a few metres
    /// into the dome hall, the open sky over the hall closes: the dome's concentric rings (Room.fbx "DomeRing_00".."NN",
    /// pivot on the dome centre) rise one after another from the cornice, where they lie folded flat, to the oculus,
    /// which stays open; then the closed stone dome is dark for a moment; then the coffer stars light one by one until it
    /// is the artificial night sky (the A7 end state). Pure presentation: no gameplay data, no colliders, the player is
    /// never held. Plays once per save (<see cref="GameProgress.HasSeen"/>; a new game clears it), afterwards the hall is
    /// closed from the start. <c>-domeReplay</c> (or <see cref="Replay"/>) plays it again. Reduced motion
    /// (<see cref="ComfortSettings.Rotation"/>): a cut to black onto the closed dome, then a faster star phase. Reset
    /// Puzzle while it plays jumps to the end state. Written by Editor/BoulleeLevelStyle; globals read by
    /// SHD_Boullee_Compiled (moon through the opening) and SHD_Boullee_Stars (star clock).
    /// C5M (Level_C5_Monument H1, 2026-11-27): a hall with a day and a night look (<see cref="BoulleeHallVariant"/>)
    /// plays it with whichever look is active. The variant swaps each ring's mesh and material (never its transform or
    /// renderer), the reveal scales the rings and owns the open-sky renderers (never in the variant's lists): the night
    /// look's real sky (sky stars, moon, Milky Way on the night open-sky shell) or the day look's open-sky shell
    /// (SHD_Boullee_OpenSky: it also hides the rest of the level from the opening), shown only while the dome is still
    /// open (until the last ring lands) and the camera (or a capture of this hall) is in the hall. The light through the opening is the moon at
    /// night, the sun by day. A ring whose upper edge is the zenith (H1's closed crown) is a cap: it closes from the axis
    /// outward. The look-up is only taken from a live input controller (autoplay robots drive the camera themselves).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class BoulleeDomeReveal : MonoBehaviour
    {
        public enum Phase { Waiting, Playing, Done }

        /// <summary>A folded ring lies outward of the dome (radius x this) so a rising ring never brushes it.</summary>
        public const float FoldOut = 1.03f;
        /// <summary>A folded ring's height above the springing, as a fraction of its final height.</summary>
        public const float FoldFlat = 0.06f;
        public const float MoonPeak = 0.10f;
        public static readonly Color MoonColour = new Color(0.70f, 0.80f, 1.0f);
        public static readonly Color SkyAmbient = new Color(0.05f, 0.06f, 0.09f);
        public const string ReplayArg = "-domeReplay";
        /// <summary>C5M: a ring whose upper edge is at least this high (degrees) is the dome's closed crown (a cap).</summary>
        public const float CapPhi = 89f;
        /// <summary>C5M day look: the sun through the open dome (colour, peak = SHD_Boullee_OpenSky's _SunPeak) and the
        /// open sky's ambient.</summary>
        public static readonly Color DaySunColour = new Color(1.0f, 0.93f, 0.80f);
        public const float DaySunPeak = 0.6f;
        public static readonly Color DaySkyAmbient = new Color(0.20f, 0.23f, 0.28f);

        static readonly int HoleId = Shader.PropertyToID("_BoulleeDomeHole");
        static readonly int MoonId = Shader.PropertyToID("_BoulleeDomeMoon");
        static readonly int MoonColourId = Shader.PropertyToID("_BoulleeDomeMoonColour");
        static readonly int SkyId = Shader.PropertyToID("_BoulleeDomeSky");
        static readonly int StarClockId = Shader.PropertyToID("_BoulleeStarClock");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int HoleClockId = Shader.PropertyToID("_BoulleeHoleClock");

        [SerializeField] string levelId = "";
        [SerializeField] Transform[] rings = Array.Empty<Transform>();
        [SerializeField] float[] phiHi = Array.Empty<float>();        // degrees: each ring's upper edge
        [SerializeField] Vector3 domeCentre;                          // world
        [SerializeField] float domeRadius = 19f;
        [SerializeField] Vector3 hallCentre;                          // world: floor centre
        [SerializeField] float triggerRadius = 8f;
        [SerializeField] float hallTop = 40f;
        [SerializeField] Vector3 towardMoon = Vector3.up;
        [SerializeField] Renderer shaft;
        [SerializeField] float shaftIntensity = 0.4f;
        [SerializeField] Vector3 milkyWayPole = new Vector3(0.62f, 0.26f, -0.74f);   // world (A11 SHD_Boullee_MilkyWay _Pole)
        [Header("C5M: looks (day / night) and the open sky")]
        [SerializeField] bool baseNight = true;                       // the look when there is no variant
        [SerializeField] BoulleeHallVariant variant;
        [SerializeField] Vector3 nightTowardMoon = Vector3.up;        // world: the night look's moon (variant halls)
        [SerializeField] Bounds hall;                                 // world; size 0 = no camera test
        [SerializeField] Renderer[] nightSky = Array.Empty<Renderer>();
        [SerializeField] Renderer[] daySky = Array.Empty<Renderer>();
        [SerializeField] Renderer[] shafts = Array.Empty<Renderer>();   // more light shafts that fade while the dome is open
        [SerializeField] float[] shaftsFull = Array.Empty<float>();

        /// <summary>Tests / recording: play even when this save has seen it.</summary>
        public static bool ForceReplay;
        /// <summary>Tests: scale the timeline (0.1 = ten times faster).</summary>
        public static float TimeScaleForTests = 1f;

        readonly BoulleeDomeTimeline m_Timeline = new BoulleeDomeTimeline();
        Vector3[] m_BaseScale = Array.Empty<Vector3>();
        PlayerMotor m_Player;
        PuzzleDirector m_Director;
        MaterialPropertyBlock m_Block;
        AudioSource m_Audio;
        float m_T;
        // A12: the look-up (full motion only)
        PlayerInputController m_Input;
        PlayerCamera m_Camera;
        bool m_Holding, m_CloseStarted;
        float m_StartYaw, m_StartPitch, m_LookYaw, m_LookPitch;
        Vector3 m_LookDir, m_SweepAxis;

        /// <summary>A12: the elevation the camera looks up to (degrees above the horizon).</summary>
        public const float LookElevation = 75f;
        /// <summary>A12: how far the gaze pans along the Milky Way (degrees, about the band's pole).</summary>
        public const float GazeSweep = 22f;
        public const string HoldReason = "dome";
        /// <summary>A12: the presentation holds the player's view (look up + gaze).</summary>
        public bool HoldsView => m_Holding;

        public Phase State { get; private set; } = Phase.Waiting;
        public float Elapsed => m_T;
        public BoulleeDomeTimeline Timeline => m_Timeline;
        public string SeenId => $"dome:{levelId}";
        public int RingCount => rings.Length;

        /// <summary>Every ring in its closed pose (tests).</summary>
        public bool RingsAtRest
        {
            get
            {
                for (int i = 0; i < rings.Length; i++)
                    if (rings[i] != null && (rings[i].localScale - m_BaseScale[i]).sqrMagnitude > 1e-8f) return false;
                return true;
            }
        }

        /// <summary>Ring <paramref name="i"/>'s current y scale relative to its closed pose (tests: 1 = in place).</summary>
        public float RingLift(int i) => rings[i].localScale.y / Mathf.Max(1e-6f, m_BaseScale[i].y);

        /// <summary>Raised when the moment starts (reduced = the fade-through-black variant).</summary>
        public event Action<bool> Started;
        public event Action Finished;

        public void Configure(string level, Transform[] ringTransforms, float[] ringPhiHi, Vector3 centre, float radius,
            Vector3 floorCentre, float trigger, float top, Vector3 moon, Renderer shaftRenderer, float shaftFull)
        {
            levelId = level;
            rings = ringTransforms;
            phiHi = ringPhiHi;
            domeCentre = centre;
            domeRadius = radius;
            hallCentre = floorCentre;
            triggerRadius = trigger;
            hallTop = top;
            towardMoon = moon.normalized;
            shaft = shaftRenderer;
            shaftIntensity = shaftFull;
        }

        /// <summary>A12: the Milky Way's pole (world), the axis the gaze pans about.</summary>
        public void ConfigureGaze(Vector3 pole) => milkyWayPole = pole.normalized;

        /// <summary>C5M: the hall's looks (<paramref name="night"/> = the base asset's look; a variant overrides it), the
        /// night look's moon direction, the hall's bounds (the open-sky renderers show only while the camera is in it),
        /// the open-sky renderers of each look and more shafts (their full <c>_Intensity</c>).</summary>
        public void ConfigureLooks(bool night, BoulleeHallVariant hallVariant, Vector3 nightMoon, Bounds hallBounds,
            Renderer[] nightSkyRenderers, Renderer[] daySkyRenderers, Renderer[] moreShafts, float[] moreShaftsFull)
        {
            baseNight = night;
            variant = hallVariant;
            nightTowardMoon = nightMoon.sqrMagnitude > 1e-6f ? nightMoon.normalized : towardMoon;
            hall = hallBounds;
            nightSky = nightSkyRenderers ?? Array.Empty<Renderer>();
            daySky = daySkyRenderers ?? Array.Empty<Renderer>();
            shafts = moreShafts ?? Array.Empty<Renderer>();
            shaftsFull = moreShaftsFull ?? Array.Empty<float>();
        }

        /// <summary>The active look: the variant's when the hall has one, else the base asset's.</summary>
        public bool NightLook => variant != null ? variant.Night : baseNight;
        public BoulleeHallVariant Variant => variant;
        Vector3 TowardLight => variant != null && variant.Night ? nightTowardMoon : towardMoon;

        /// <summary>Whether the open-sky renderers of the current look are on (tests).</summary>
        public bool SkyShown { get; private set; }

        /// <summary>Should the moment play on entering? (Pure: EditMode tested.)</summary>
        public static bool ShouldPlay(bool seen, bool replay) => replay || !seen;

        static bool ReplayRequested => ForceReplay || Array.IndexOf(Environment.GetCommandLineArgs(), ReplayArg) >= 0;

        void Awake()
        {
            m_BaseScale = new Vector3[rings.Length];
            for (int i = 0; i < rings.Length; i++) m_BaseScale[i] = rings[i] != null ? rings[i].localScale : Vector3.one;
            m_Timeline.Rings = Mathf.Max(1, rings.Length);
        }

        void Start()
        {
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Director = FindAnyObjectByType<PuzzleDirector>();
            if (m_Director != null) m_Director.PuzzleReset += OnPuzzleReset;
            if (ShouldPlay(GameProgress.Current.HasSeen(SeenId), ReplayRequested)) Fold();
            else Finish(false);
        }

        void OnDestroy()
        {
            if (m_Director != null) m_Director.PuzzleReset -= OnPuzzleReset;
            ClosedGlobals();
        }

        void OnDisable()
        {
            if (State == Phase.Playing) Finish(true);
        }

        /// <summary>Key frames / debugging: hold the full-motion timeline at <paramref name="t"/> seconds (t &lt; 0 =
        /// folded); the moment does not advance until <see cref="Replay"/>.</summary>
        public void PreviewAt(float t)
        {
            State = Phase.Done;
            m_Preview = true;
            m_T = t;
            m_Timeline.Reduced = false;
            Apply(t);
        }

        /// <summary>Recording / debugging: fold the dome again; it plays when the player is next in the trigger.</summary>
        public void Replay() => Fold();

        void OnPuzzleReset()
        {
            if (State == Phase.Playing) Finish(true);
        }

        void Fold()
        {
            m_Preview = false;
            State = Phase.Waiting;
            m_T = 0f;
            m_Timeline.Reduced = false;
            Apply(-1f);
        }

        bool m_Preview, m_Capturing, m_CaptureSky, m_LastNight, m_LookKnown;
        float m_Closed;

        void Update()
        {
            bool night = NightLook;
            if (!m_LookKnown || night != m_LastNight)
            {
                // the look changed (a night door, the level's time): the light through the opening follows it
                m_LookKnown = true;
                m_LastNight = night;
                if (State == Phase.Waiting) Apply(-1f);
                else if (m_Preview) Apply(m_T);
            }
            UpdateSky();
            if (State == Phase.Waiting)
            {
                if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
                if (m_Player != null && InTrigger(m_Player.FeetPosition)) Begin();
                return;
            }
            if (State != Phase.Playing) return;
            m_T += Time.deltaTime * TimeScaleForTests;
            float hold = m_Timeline.HoldSeconds;
            if (!m_CloseStarted && m_T >= hold)
            {
                // A12: the gaze is over: the closing (or the reduced fade) starts and the player has the view back,
                // at the pitch the camera holds now (no snap back)
                m_CloseStarted = true;
                ReleaseView();
                if (m_Timeline.Reduced)
                {
                    if (m_Director != null) m_Director.FadeThrough(m_Timeline.FadeOutSeconds, m_Timeline.FadeSeconds);   // the dome closes while black
                }
                else PlayGrind();
                Debug.Log($"[Playtest] dome_close level={levelId} after={m_T:F1}");
            }
            // reduced motion: the dome may only change behind full black, whatever the clocks do
            if (m_Timeline.Reduced && m_CloseStarted && m_Director != null && m_Director.FadingOut)
                m_T = Mathf.Min(m_T, hold + m_Timeline.FadeOutSeconds - 1e-3f);
            // the view is the hall's only while the player is in it (a teleport / respawn elsewhere ends the hold)
            if (m_Holding && (m_Player == null || !InTrigger(m_Player.FeetPosition))) ReleaseView();
            if (m_Holding) DriveView(m_T);
            if (m_Timeline.Finished(m_T)) Finish(true);
            else Apply(m_T);
        }

        public bool InTrigger(Vector3 feet)
        {
            Vector3 d = feet - hallCentre;
            return d.y > -1f && d.y < hallTop && new Vector2(d.x, d.z).magnitude < triggerRadius;
        }

        void Begin()
        {
            State = Phase.Playing;
            m_T = 0f;
            m_Timeline.Reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            m_CloseStarted = false;
            GameProgress.Current.MarkSeen(SeenId);
            if (!m_Timeline.Reduced) TakeView();   // A12: reduced motion never turns the camera
            Debug.Log($"[Playtest] dome_reveal level={levelId} reduced={m_Timeline.Reduced.ToString().ToLowerInvariant()} rings={rings.Length}");
            Apply(0f);
            // A9: the films that show the hall were captured with the open dome; re-capture them (in the end state)
            RoomShell hall = GetComponentInParent<RoomShell>();
            MembraneThroughView view = FindAnyObjectByType<MembraneThroughView>();
            if (hall != null && view != null) view.MarkRoomStale(hall);
            Started?.Invoke(m_Timeline.Reduced);
        }

        void Finish(bool notify)
        {
            bool wasPlaying = State == Phase.Playing;
            State = Phase.Done;
            m_Preview = false;
            ReleaseView();
            for (int i = 0; i < rings.Length; i++)
                if (rings[i] != null) rings[i].localScale = m_BaseScale[i];
            ClosedGlobals();
            SetShaft(1f);
            if (m_Audio != null) m_Audio.Stop();
            if (wasPlaying)
            {
                // C5M: the hall's reflection probes were captured with the dome open (waiting): capture the closed one
                RoomShell hallShell = GetComponentInParent<RoomShell>();
                BoulleeProbeCapture probes = FindAnyObjectByType<BoulleeProbeCapture>();
                if (hallShell != null && probes != null) probes.MarkRoom(hallShell);
            }
            if (notify && wasPlaying)
            {
                Debug.Log($"[Playtest] dome_reveal_done level={levelId} after={m_T:F1}");
                Finished?.Invoke();
            }
        }

        /// <summary>
        /// A9: a through-view capture of the hall never records the dome half closed. While the moment plays, the
        /// capture sees the end state (closed dome, every star); before it starts, the open dome as it is (the reveal
        /// has not happened yet). <see cref="EndCapturePose"/> puts the running pose back.
        /// </summary>
        public void BeginCapturePose() => BeginCapturePose(null, Vector3.zero);

        /// <summary>C5M: a capture of <paramref name="captured"/> (this hall or another room) from
        /// <paramref name="position"/>: the open-sky renderers are on only in a capture of this hall while the dome is
        /// still open (waiting); the closing itself is never filmed half done.</summary>
        public void BeginCapturePose(RoomShell captured, Vector3 position)
        {
            m_Capturing = true;
            RoomShell own = GetComponentInParent<RoomShell>();
            m_CaptureSky = State == Phase.Waiting && captured != null && captured == own;
            if (State == Phase.Waiting) Apply(-1f);     // the capture's look (a hall variant may switch it for the capture)
            UpdateSky();
            if (State != Phase.Playing) return;
            for (int i = 0; i < rings.Length; i++)
                if (rings[i] != null) rings[i].localScale = m_BaseScale[i];
            ClosedGlobals();
            SetShaft(1f);
        }

        public void EndCapturePose()
        {
            m_Capturing = false;
            m_LookKnown = false;      // re-evaluated next frame (the hall variant restores its look after this)
            if (State == Phase.Playing) Apply(m_T);
            UpdateSky();
        }

        void UpdateSky()
        {
            bool show;
            if (m_Capturing) show = m_CaptureSky;
            else
            {
                // the open sky is there until the last ring lands (then the aperture's own sky / moon coffer show)
                bool open = (m_Preview || State != Phase.Done) && m_Closed < 0.999f;
                Camera cam = Camera.main;
                show = open && (cam == null || hall.size.sqrMagnitude < 1e-6f || hall.Contains(cam.transform.position));
            }
            bool night = NightLook;
            SkyShown = show;
            foreach (Renderer r in nightSky) if (r != null) r.enabled = show && night;
            foreach (Renderer r in daySky) if (r != null) r.enabled = show && !night;
        }

        static void ClosedGlobals()
        {
            Shader.SetGlobalVector(MoonId, Vector4.zero);
            Shader.SetGlobalVector(SkyId, Vector4.zero);
            Shader.SetGlobalFloat(StarClockId, BoulleeDomeTimeline.FinalStarClock);
            Shader.SetGlobalFloat(HoleClockId, HoleClock(BoulleeDomeTimeline.FinalStarClock));
        }

        /// <summary>C5M: SHD_Boullee_Compiled's star-hole clock for a star clock (0 would mean "no reveal": never written).</summary>
        public static float HoleClock(float starClock) => Mathf.Max(starClock, -1f) + 2f;

        /// <summary>The ring's fold factor at progress u (0 folded .. 1 in place): xz scale, y scale. A cap (upper edge at
        /// the zenith, <see cref="CapPhi"/>) cannot lie folded outside the dome: it grows from the axis (xz = u).</summary>
        public static Vector2 RingScale(float phiHiDeg, float u)
        {
            if (phiHiDeg >= CapPhi) return new Vector2(Mathf.Max(1e-3f, u), 1f);
            float k = FoldOut / Mathf.Max(0.05f, Mathf.Cos(phiHiDeg * Mathf.Deg2Rad));
            return new Vector2(Mathf.Lerp(k, 1f, u), Mathf.Lerp(FoldFlat, 1f, u));
        }

        /// <summary>
        /// The opening the moon and sky shine through: the narrowest upper edge over all rings (a ring that has just
        /// started is still folded wide at the springing, so it must not widen the hole again; A8 review: taking the
        /// front-most ring made the light pump each time a ring launched). Radius and height above the dome centre.
        /// </summary>
        public static void Opening(float[] phiHiDeg, float[] progress, float radius, out float r, out float rise)
        {
            r = float.MaxValue;
            rise = 0f;
            float cap = 0f;
            for (int i = 0; i < phiHiDeg.Length && i < progress.Length; i++)
            {
                if (phiHiDeg[i] >= CapPhi) { cap = Mathf.Max(cap, Mathf.Clamp01(progress[i])); continue; }
                Vector2 sc = RingScale(phiHiDeg[i], progress[i]);
                float phi = phiHiDeg[i] * Mathf.Deg2Rad;
                float ri = radius * Mathf.Cos(phi) * sc.x;
                if (ri < r) { r = ri; rise = radius * Mathf.Sin(phi) * sc.y; }
            }
            if (r == float.MaxValue) r = radius * FoldOut;
            // a cap growing from the axis leaves an annulus open: the disc of the same area
            r *= Mathf.Sqrt(Mathf.Max(0f, 1f - cap * cap));
        }

        float[] m_U;

        /// <summary>t &lt; 0: folded (waiting).</summary>
        void Apply(float t)
        {
            if (m_U == null || m_U.Length != rings.Length) m_U = new float[rings.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                float u = t < 0f ? 0f : m_Timeline.RingProgress(i, t);
                m_U[i] = u;
                if (rings[i] == null) continue;
                Vector2 s = RingScale(phiHi[i], u);
                Vector3 b = m_BaseScale[i];
                rings[i].localScale = new Vector3(b.x * s.x, b.y * s.y, b.z * s.x);
            }
            float closed = t < 0f ? 0f : m_Timeline.Closed(t);
            m_Closed = closed;
            Opening(phiHi, m_U, domeRadius, out float r, out float rise);
            float y = domeCentre.y + rise;
            Shader.SetGlobalVector(HoleId, new Vector4(domeCentre.x, domeCentre.z, y, r));
            bool night = NightLook;
            Vector3 toward = TowardLight;
            float moon = (night ? MoonPeak : DaySunPeak) * (1f - closed);
            Shader.SetGlobalVector(MoonId, new Vector4(toward.x, toward.y, toward.z, moon));
            Shader.SetGlobalColor(MoonColourId, night ? MoonColour : DaySunColour);
            float open = (1f - closed) * Mathf.Clamp01(r * r / (domeRadius * domeRadius * FoldOut * FoldOut));
            Shader.SetGlobalVector(SkyId, (Vector4)((night ? SkyAmbient : DaySkyAmbient) * open));
            float clock = t < 0f ? -1f : m_Timeline.StarClock(t);
            Shader.SetGlobalFloat(StarClockId, clock);
            Shader.SetGlobalFloat(HoleClockId, HoleClock(clock));
            SetShaft(closed);
        }

        // ------------------------------------------------------------------ A12: look up at the real sky, then gaze

        void TakeView()
        {
            if (m_Player == null) return;
            m_Input = m_Player.GetComponent<PlayerInputController>();
            m_Camera = m_Player.GetComponentInChildren<PlayerCamera>();
            // C5M: only a player's live input is held (an autoplay robot disables the controller and steers itself)
            if (m_Input == null || !m_Input.isActiveAndEnabled || m_Camera == null || m_Camera.Body == null) return;
            m_Input.Hold(HoldReason);
            m_Holding = true;
            m_StartYaw = m_Camera.Body.eulerAngles.y;
            m_StartPitch = m_Camera.Pitch;
            // toward the opening: the bearing of the hall's centre from the eye (looking toward the nearest wall would fill
            // half the frame with the drum), raised to the look elevation; the moon stands near the zenith, high in the frame
            Vector3 flat = hallCentre - m_Camera.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1f) flat = new Vector3(TowardLight.x, 0f, TowardLight.z);
            if (flat.sqrMagnitude < 1e-4f) flat = m_Camera.Body.forward;
            flat.Normalize();
            float e = LookElevation * Mathf.Deg2Rad;
            m_LookDir = flat * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e);
            ToYawPitch(m_LookDir, out m_LookYaw, out m_LookPitch);
            // pan along the band (about its pole), the way that keeps the view nearest the look elevation (never into the
            // pitch limit, never down onto the drum)
            Vector3 pole = milkyWayPole.sqrMagnitude > 1e-6f ? milkyWayPole.normalized : Vector3.right;
            float target = Mathf.Sin(e);
            m_SweepAxis = Mathf.Abs((Quaternion.AngleAxis(GazeSweep, pole) * m_LookDir).y - target)
                          <= Mathf.Abs((Quaternion.AngleAxis(-GazeSweep, pole) * m_LookDir).y - target) ? pole : -pole;
            Debug.Log($"[Playtest] dome_lookup level={levelId} fromPitch={m_StartPitch:F1} toPitch={m_LookPitch:F1} yaw={m_LookYaw:F1}");
        }

        void ReleaseView()
        {
            if (!m_Holding) return;
            m_Holding = false;
            if (m_Input != null) m_Input.Release(HoldReason);
        }

        /// <summary>The view direction the presentation holds at <paramref name="t"/> (tests: before the close).</summary>
        public Vector3 GazeDirection(float t)
        {
            float g = Mathf.Clamp01((t - m_Timeline.LookSeconds) / Mathf.Max(1e-3f, m_Timeline.GazeSeconds));
            return Quaternion.AngleAxis(GazeSweep * g * g * (3f - 2f * g), m_SweepAxis) * m_LookDir;
        }

        void DriveView(float t)
        {
            if (m_Camera == null || m_Camera.Body == null) { ReleaseView(); return; }
            float yaw, pitch;
            if (t < m_Timeline.LookSeconds)
            {
                float u = Mathf.Clamp01(t / Mathf.Max(1e-3f, m_Timeline.LookSeconds));
                u = u * u * (3f - 2f * u);
                yaw = m_StartYaw + Mathf.DeltaAngle(m_StartYaw, m_LookYaw) * u;
                pitch = Mathf.Lerp(m_StartPitch, m_LookPitch, u);
            }
            else ToYawPitch(GazeDirection(t), out yaw, out pitch);
            Transform body = m_Camera.Body;
            body.rotation = Quaternion.AngleAxis(yaw - body.eulerAngles.y, body.up) * body.rotation;
            m_Camera.SetPitch(pitch);
        }

        static void ToYawPitch(Vector3 d, out float yaw, out float pitch)
        {
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;   // PlayerCamera: negative = up
        }

        void SetShaft(float k)
        {
            m_Block ??= new MaterialPropertyBlock();
            if (shaft != null)
            {
                shaft.GetPropertyBlock(m_Block);
                m_Block.SetFloat(IntensityId, shaftIntensity * k);
                shaft.SetPropertyBlock(m_Block);
            }
            for (int i = 0; i < shafts.Length; i++)
            {
                if (shafts[i] == null) continue;
                shafts[i].GetPropertyBlock(m_Block);
                m_Block.SetFloat(IntensityId, (i < shaftsFull.Length ? shaftsFull[i] : 1f) * k);
                shafts[i].SetPropertyBlock(m_Block);
            }
        }

        void PlayGrind()
        {
            if (m_Audio == null)
            {
                m_Audio = gameObject.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.spatialBlend = 0f;
                m_Audio.volume = 0.55f;
                m_Audio.clip = GrindClip(m_Timeline, 44100);
            }
            m_Audio.Play();
        }

        /// <summary>Placeholder sound (procedural): a low stone grind under the closing, a soft knock as each ring
        /// lands, a deeper one when the dome closes.</summary>
        static AudioClip GrindClip(BoulleeDomeTimeline tl, int rate)
        {
            float len = tl.CloseSeconds + 1.5f;
            int n = Mathf.CeilToInt(len * rate);
            var data = new float[n];
            var rng = new System.Random(5);
            float brown = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((tl.CloseSeconds - t) / 0.6f);
                brown = Mathf.Clamp(brown + ((float)rng.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f) * 0.998f;
                lp += (brown - lp) * 0.05f;
                float grind = lp * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.6f * t)) * 2.2f
                              + 0.18f * Mathf.Sin(2f * Mathf.PI * 34f * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.35f * t));
                float s = grind * env;
                for (int k = 0; k < tl.Rings; k++)
                {
                    float dt = t - (tl.RingStart(k) - tl.HoldSeconds + tl.RingSeconds);   // A12: the clip starts with the closing
                    if (dt < 0f || dt > 0.8f) continue;
                    bool last = k == tl.Rings - 1;
                    float f = last ? 38f : 62f;
                    s += (last ? 0.7f : 0.3f) * Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * (last ? 4f : 9f));
                }
                data[i] = Mathf.Clamp(s, -1f, 1f) * 0.8f;
            }
            AudioClip clip = AudioClip.Create("BoulleeDomeGrind", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
