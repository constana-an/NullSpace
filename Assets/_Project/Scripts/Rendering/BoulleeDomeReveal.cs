using System;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
    /// C5M I1 (Playtest_Ch5_ExpertReview_v1 §2): the day look plays <see cref="BoulleeDomeTimeline.Day"/> (~18 s); its
    /// camera lock lasts through the closing until the star ceiling is mostly lit (<see cref="BoulleeDomeTimeline.LockEnd"/>,
    /// I1b), the view lowering to the hall over the last seconds and easing to rest exactly then (no jump at the hand-back). While the view is held, Jump / Interact / Confirm
    /// (<see cref="PlayerInputController.CinematicSkipPressed"/>) skips to the end state (<see cref="Skip"/>). The night
    /// look keeps its A12 timing.
    /// Ch5 review (night short, user 2026-11-29): a hall with both looks (a <see cref="BoulleeHallVariant"/>) remembers
    /// the day and the night moment separately (<see cref="SeenId"/> / <see cref="NightSeenId"/>). The first time its
    /// look turns to night with the night moment unseen, the dome opens again and the next walk into the hall plays
    /// <see cref="BoulleeDomeTimeline.NightShort"/> (~9.8 s, skippable, a star chime; reduced motion ~3.9 s). Halls with
    /// one look (base night, no variant) keep the full A12 night timing (~34 s) and the single seen flag.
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
        /// <summary>C5M #57: the day look's dark phase. The hall's look is the baked day light (the closed dome by day),
        /// so the reveal darkens it with a grade of its own (post exposure, EV) while the dome closes and the stars light,
        /// then lifts it over <see cref="DayReturnSeconds"/> back to the normal day look. The night look is dark already.</summary>
        public const float DayDarkExposure = -7f;
        /// <summary>#57: the day star holes' extra glow at full dark (x (1 + this)): they are small and must read
        /// through the grade, with bloom.</summary>
        public const float DayHoleBoost = 110f;
        static readonly int HoleBoostId = Shader.PropertyToID("_BoulleeHoleBoost");
        public const float DayReturnSeconds = 2.5f;
        /// <summary>C5M #58: while the dome is open, ring geometry farther than the dome radius + this (metres, at rest:
        /// beyond the coffers' backs, R + 0.6) is not drawn: the sun / moon coffer's throat would hang out of the folded
        /// ring and cut through the open-sky shell (R + 1.2). It is drawn again once the dome is closed.</summary>
        public const float ThroatClipMargin = 0.65f;
        static readonly int RingClipId = Shader.PropertyToID("_RingClip");
        static readonly int ThroatOId = Shader.PropertyToID("_RingThroatO");
        static readonly int ThroatAId = Shader.PropertyToID("_RingThroatA");
        static readonly int ThroatBId = Shader.PropertyToID("_RingThroatB");
        static readonly int ThroatUId = Shader.PropertyToID("_RingThroatU");

        /// <summary>
        /// #58: a ring's sun / moon coffer throat in the ring's object space (Editor/BoulleeLevelStyle measures it from the
        /// look's ring mesh): a square prism along the light (<see cref="u"/>), footprint centre <see cref="o"/>.xyz,
        /// in-plane axes scaled by 1 / half extent (<see cref="a"/>, <see cref="b"/>), o.w = the dome radius. While the
        /// dome is open, SHD_Boullee_Compiled drops the ring's faces inside it beyond the dome (the whole throat, its
        /// collar too). u = 0: the ring has no throat.
        /// </summary>
        [Serializable]
        public struct Throat
        {
            public Vector4 o, a, b, u;
            public bool Valid => u.sqrMagnitude > 0.5f;
        }

        static readonly int HoleId = Shader.PropertyToID("_BoulleeDomeHole");
        static readonly int MoonId = Shader.PropertyToID("_BoulleeDomeMoon");
        static readonly int MoonColourId = Shader.PropertyToID("_BoulleeDomeMoonColour");
        static readonly int SkyId = Shader.PropertyToID("_BoulleeDomeSky");
        static readonly int StarClockId = Shader.PropertyToID("_BoulleeStarClock");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int SamplesId = Shader.PropertyToID("_ShaftSamples");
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
        [SerializeField] Throat[] baseThroats = Array.Empty<Throat>();      // #58: per ring, the base asset's look
        [SerializeField] Throat[] variantThroats = Array.Empty<Throat>();   // per ring, the hall variant's other look

        /// <summary>Tests / recording: play even when this save has seen it.</summary>
        public static bool ForceReplay;
        /// <summary>Tests: scale the timeline (0.1 = ten times faster).</summary>
        public static float TimeScaleForTests = 1f;

        readonly BoulleeDomeTimeline m_Timeline = new BoulleeDomeTimeline();
        Vector3[] m_BaseScale = Array.Empty<Vector3>();
        float[] m_ClipOS = Array.Empty<float>();
        Renderer[] m_RingRenderers = Array.Empty<Renderer>();
        MaterialPropertyBlock m_RingBlock;
        bool m_ClipOn, m_ClipKnown, m_ClipNight;
        Volume m_DarkVolume;
        float m_Dark;
        float m_DarkTarget;   // #57: the dark phase's weight for a camera in the hall (0 for any other camera)
        PlayerMotor m_Player;
        PuzzleDirector m_Director;
        MaterialPropertyBlock m_Block;
        AudioSource m_Audio;
        float m_T;
        // A12: the look-up (full motion only)
        PlayerInputController m_Input;
        PlayerCamera m_Camera;
        bool m_Holding, m_CloseStarted, m_SkipArmed;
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
        /// <summary>Held at <see cref="Elapsed"/> by <see cref="PreviewAt"/> (c5-look3: the seam follows it).</summary>
        public bool Previewing => m_Preview;
        /// <summary>The hall's floor centre (world) and the trigger radius round it (tests).</summary>
        public Vector3 HallCentre => hallCentre;
        public float TriggerRadius => triggerRadius;
        public BoulleeDomeTimeline Timeline => m_Timeline;
        public string SeenId => $"dome:{levelId}";
        /// <summary>Ch5 review: the night moment's own seen flag (halls with both looks).</summary>
        public string NightSeenId => $"dome:{levelId}:night";
        /// <summary>The hall has a day and a night look (H1): each look's moment plays once.</summary>
        public bool HasBothLooks => variant != null;
        /// <summary>The seen flag of the moment the current look would play.</summary>
        public string ActiveSeenId => SeenIdFor(HasBothLooks, NightLook, levelId);
        /// <summary>The current look plays the short night moment (<see cref="BoulleeDomeTimeline.NightShort"/>).</summary>
        public bool ShortNight => HasBothLooks && NightLook;
        public int RingCount => rings.Length;
        public Transform RingAt(int i) => rings[i];
        public float DomeRadius => domeRadius;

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

        /// <summary>#58: each ring's throat for the base look and the variant's look (Editor).</summary>
        public void ConfigureThroats(Throat[] baseLook, Throat[] variantLook)
        {
            baseThroats = baseLook ?? Array.Empty<Throat>();
            variantThroats = variantLook ?? Array.Empty<Throat>();
        }

        /// <summary>#58: the rings that have a throat in the active look (tests).</summary>
        public int ThroatCount
        {
            get
            {
                Throat[] t = ActiveThroats;
                int n = 0;
                foreach (Throat x in t) if (x.Valid) n++;
                return n;
            }
        }

        Throat[] ActiveThroats => variant != null && NightLook != baseNight ? variantThroats : baseThroats;

        /// <summary>The active look: the variant's when the hall has one, else the base asset's.</summary>
        public bool NightLook => variant != null ? variant.Night : baseNight;
        public BoulleeHallVariant Variant => variant;
        Vector3 TowardLight => variant != null && variant.Night ? nightTowardMoon : towardMoon;

        /// <summary>Whether the open-sky renderers of the current look are on (tests).</summary>
        public bool SkyShown { get; private set; }

        /// <summary>Should the moment play on entering? (Pure: EditMode tested.)</summary>
        public static bool ShouldPlay(bool seen, bool replay) => replay || !seen;

        /// <summary>Ch5 review (pure, EditMode tested): the seen flag a look's moment uses. Only a hall with both looks
        /// keeps a separate night flag.</summary>
        public static string SeenIdFor(bool bothLooks, bool night, string level) =>
            bothLooks && night ? $"dome:{level}:night" : $"dome:{level}";

        /// <summary>Ch5 review (pure, EditMode tested): should the moment of the current look play, given which of the
        /// day / night moments this save has seen.</summary>
        public static bool ShouldPlayLook(bool bothLooks, bool night, bool daySeen, bool nightSeen, bool replay) =>
            ShouldPlay(bothLooks && night ? nightSeen : daySeen, replay);

        /// <summary>The timing a look plays (pure): the day look <see cref="BoulleeDomeTimeline.Day"/>, the night look of
        /// a hall with both looks <see cref="BoulleeDomeTimeline.NightShort"/>, any other hall the A12 defaults.</summary>
        public static BoulleeDomeTimeline TimingFor(bool bothLooks, bool night, int rings)
        {
            if (!night) return BoulleeDomeTimeline.Day(rings);
            return bothLooks ? BoulleeDomeTimeline.NightShort(rings) : new BoulleeDomeTimeline { Rings = Mathf.Max(1, rings) };
        }

        static bool ReplayRequested => ForceReplay || Array.IndexOf(Environment.GetCommandLineArgs(), ReplayArg) >= 0;

        void Awake()
        {
            m_BaseScale = new Vector3[rings.Length];
            for (int i = 0; i < rings.Length; i++) m_BaseScale[i] = rings[i] != null ? rings[i].localScale : Vector3.one;
            m_Timeline.Rings = Mathf.Max(1, rings.Length);
            // #58: the throat clip radius in each ring's object units (rings are built at rest: pivot on the dome centre)
            m_ClipOS = new float[rings.Length];
            m_RingRenderers = new Renderer[rings.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                if (rings[i] == null) continue;
                Vector3 ls = rings[i].lossyScale;
                float k = Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))));
                m_ClipOS[i] = (domeRadius + ThroatClipMargin) / k;
                m_RingRenderers[i] = rings[i].GetComponent<Renderer>();
            }
            CreateDarkVolume();
        }

        /// <summary>#57: the day look's dark phase, a global grade above the level / hall grades (weight 0 = off).</summary>
        void CreateDarkVolume()
        {
            var go = new GameObject("BoulleeDomeDark");
            go.transform.SetParent(transform, false);
            m_DarkVolume = go.AddComponent<Volume>();
            m_DarkVolume.isGlobal = true;
            m_DarkVolume.priority = 50f;
            m_DarkVolume.weight = 0f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "BoulleeDomeDark";
            profile.hideFlags = HideFlags.DontSave;
            ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(DayDarkExposure);
            m_DarkVolume.profile = profile;
        }

        /// <summary>#57: the dark phase's weight now (tests).</summary>
        public float DarkWeight => m_DarkVolume != null ? m_DarkVolume.weight : 0f;
        /// <summary>c5-look3: the dark grade's weight for a camera in the hall this frame (DarkWeight is whatever camera
        /// rendered last: a reflection or capture camera outside the hall leaves 0 there).</summary>
        public float DarkTarget => m_DarkTarget;

        /// <summary>#57: whether <paramref name="cam"/> stands in the hall (the dark grade is for it alone).</summary>
        public bool CameraInHall(Camera cam)
        {
            if (cam == null) return false;
            Vector3 p = cam.transform.position;
            return hall.size.sqrMagnitude > 1e-6f ? hall.Contains(p) : InTrigger(p);
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        /// <summary>#57: the grade is global (a Volume): set its weight for each camera as it renders, so a camera
        /// anywhere but the hall (the player after leaving it, a membrane / probe capture, a shot rig) never sees it.</summary>
        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            bool inHall = CameraInHall(cam);
            ApplyDark(inHall ? m_DarkTarget : 0f);
            // c5-look3 (Ch5_Study_v1 §0): the open dome's sky ambient and moon / sun light are globals that every compiled
            // room's shader adds; set per camera, only a camera in the hall (or filming it) gets them, so the rooms seen
            // from anywhere else (D3, E2, S1, their probes) are not lit by the hall's open sky while it is waiting
            bool lit = DomeLightsCamera(hall.size.sqrMagnitude > 1e-6f, hall.size.sqrMagnitude > 1e-6f && hall.Contains(cam.transform.position),
                m_Capturing && m_CaptureOwn);
            Shader.SetGlobalVector(SkyId, lit ? m_SkyValue : Vector4.zero);
            Shader.SetGlobalVector(MoonId, lit ? m_MoonValue : new Vector4(m_MoonValue.x, m_MoonValue.y, m_MoonValue.z, 0f));
        }

        /// <summary>c5-look3 (pure, EditMode tested): does a camera get the open dome's light globals? A hall without
        /// bounds (sandboxes) keeps them global; otherwise only a camera inside it, or a capture of this hall.</summary>
        public static bool DomeLightsCamera(bool hasBounds, bool inHall, bool capturingHall) => !hasBounds || inHall || capturingHall;

        Vector4 m_SkyValue, m_MoonValue;
        bool m_CaptureOwn;

        /// <summary>c5-look3: the open dome's sky ambient as the hall's cameras get it (tests).</summary>
        public Vector4 SkyValue => m_SkyValue;

        void ApplyDark(float w)
        {
            if (m_DarkVolume != null) m_DarkVolume.weight = w;
            Shader.SetGlobalFloat(HoleBoostId, w * DayHoleBoost);
        }

        /// <summary>#57: the dark phase off at once (finish, skip, reset, zone reset, disable).</summary>
        void ClearDark()
        {
            m_Dark = 0f;
            m_DarkTarget = 0f;
            ApplyDark(0f);
        }
        /// <summary>#58: whether the rings' throat clip is on (tests).</summary>
        public bool ThroatClipped => m_ClipOn;

        void SetRingClip(bool on)
        {
            bool wasKnown = m_ClipKnown;
            bool night = NightLook;
            if (wasKnown && on == m_ClipOn && (!on || night == m_ClipNight)) return;
            m_ClipKnown = true;
            m_ClipOn = on;
            m_ClipNight = night;
            Throat[] throats = ActiveThroats;
            if (!wasKnown && !on) return;     // never clipped: no property block (the rings stay SRP-batched)
            m_RingBlock ??= new MaterialPropertyBlock();
            for (int i = 0; i < m_RingRenderers.Length; i++)
            {
                Renderer r = m_RingRenderers[i];
                if (r == null) continue;
                if (!on) { r.SetPropertyBlock(null); continue; }   // nothing else writes the rings' blocks
                m_RingBlock.Clear();
                m_RingBlock.SetFloat(RingClipId, m_ClipOS[i]);
                Throat th = i < throats.Length ? throats[i] : default;
                m_RingBlock.SetVector(ThroatOId, th.o);
                m_RingBlock.SetVector(ThroatAId, th.a);
                m_RingBlock.SetVector(ThroatBId, th.b);
                m_RingBlock.SetVector(ThroatUId, th.u);
                r.SetPropertyBlock(m_RingBlock);
            }
        }

        void Start()
        {
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Director = FindAnyObjectByType<PuzzleDirector>();
            if (m_Director != null)
            {
                m_Director.PuzzleReset += OnPuzzleReset;
                m_Director.ZoneReset += OnZoneReset;
            }
            m_DecidedNight = NightLook;
            if (ShouldPlay(GameProgress.Current.HasSeen(ActiveSeenId), ReplayRequested)) Fold();
            else Finish(false);
        }

        // Ch5 review: the look the play-or-not decision was last made for (re-decided only when the look really changes,
        // not when a capture re-evaluates it)
        bool m_DecidedNight;

        void OnDestroy()
        {
            if (m_Director != null)
            {
                m_Director.PuzzleReset -= OnPuzzleReset;
                m_Director.ZoneReset -= OnZoneReset;
            }
            if (m_Audio != null)
            {
                AudioBus.Unregister(m_Audio);
                m_Audio.clip = null;
            }
            m_Cues.DisposeAll();
            ClosedGlobals();
            if (m_DarkVolume != null && m_DarkVolume.profile != null) Destroy(m_DarkVolume.profile);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (State == Phase.Playing) Finish(true);
            ClearDark();
        }

        /// <summary>Key frames / debugging: hold the full-motion timeline at <paramref name="t"/> seconds (t &lt; 0 =
        /// folded); the moment does not advance until <see cref="Replay"/>.</summary>
        public void PreviewAt(float t)
        {
            State = Phase.Done;
            m_Preview = true;
            m_T = t;
            m_Timeline.Reduced = false;
            ConfigureTimeline();
            Apply(t);
        }

        /// <summary>Recording / debugging: fold the dome again; it plays when the player is next in the trigger.</summary>
        public void Replay() => Fold();

        void OnPuzzleReset()
        {
            if (State == Phase.Playing) Finish(true);
            ClearDark();
        }

        // a zone reset (incl. a fall back to the zone's checkpoint) moves the player: the moment ends like a reset
        void OnZoneReset(string zone) => OnPuzzleReset();

        void Fold()
        {
            m_Preview = false;
            State = Phase.Waiting;
            m_PendingCue = null;
            if (Application.isPlaying) PrepareCue(ComfortSettings.Rotation == RotationComfort.ReducedMotion);
            m_T = 0f;
            m_Timeline.Reduced = false;
            Apply(-1f);
        }

        bool m_CaptureNight;
        bool m_Preview, m_Capturing, m_CaptureSky, m_CaptureOpen, m_LastNight, m_LookKnown;
        float m_Closed;

        void Update()
        {
            int samples = ShaftSamples(DisplaySettings.Detail);
            if (samples != m_ShaftSamples)
            {
                m_ShaftSamples = samples;
                SetShaft(m_ShaftStrength);
            }
            bool night = NightLook;
            if (!m_LookKnown || night != m_LastNight)
            {
                // the look changed (a night door, the level's time): the light through the opening follows it
                m_LookKnown = true;
                m_LastNight = night;
                // Ch5 review: a hall with both looks opens the dome again for the look whose moment is unseen (the
                // first night), and closes it for a look already seen (back to day) - never while playing or filming
                if (HasBothLooks && !m_Preview && !m_Capturing && State != Phase.Playing && night != m_DecidedNight)
                {
                    m_DecidedNight = night;
                    bool want = ShouldPlay(GameProgress.Current.HasSeen(ActiveSeenId), ReplayRequested);
                    if (want && State == Phase.Done) Fold();
                    else if (!want && State == Phase.Waiting) Finish(false);
                }
                if (State == Phase.Waiting) Apply(-1f);
                else if (m_Preview) Apply(m_T);
            }
            UpdateSky();
            m_Cues.PumpOne();
            if (State == Phase.Waiting)
            {
                if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
                if (m_Player != null && InTrigger(m_Player.FeetPosition)) Begin();
                return;
            }
            if (State != Phase.Playing) return;
            bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
            if (m_Audio != null)
            {
                if (paused && !m_AudioPaused && m_Audio.isPlaying) { m_Audio.Pause(); PauseChamberAccents(true); m_AudioPaused = true; }
                else if (!paused && m_AudioPaused) { m_Audio.UnPause(); PauseChamberAccents(false); m_AudioPaused = false; }
            }
            if (m_PendingCue.HasValue && !paused) TryPlayCue();
            m_T += Time.deltaTime * TimeScaleForTests;
            if (!m_Timeline.Reduced && !paused) UpdateChamberAccents();
            float hold = m_Timeline.HoldSeconds;
            if (!m_CloseStarted && m_T >= hold)
            {
                // A12: the gaze is over: the closing (or the reduced fade) starts; the night look gives the view back
                // now (LockEnd = the hold), the day look keeps it until the ceiling is lit (C5M I1b)
                m_CloseStarted = true;
                if (m_Timeline.Reduced)
                {
                    if (m_Director != null) m_Director.FadeThrough(m_Timeline.FadeOutSeconds, m_Timeline.FadeSeconds);   // the dome closes while black
                    RequestCue(true);
                }
                Debug.Log($"[Playtest] dome_close level={levelId} after={m_T:F1}");
            }
            // reduced motion: the dome may only change behind full black, whatever the clocks do
            if (m_Timeline.Reduced && m_CloseStarted && m_Director != null && m_Director.FadingOut)
                m_T = Mathf.Min(m_T, hold + m_Timeline.FadeOutSeconds - 1e-3f);
            // the view is the hall's only while the player is in it (a teleport / respawn elsewhere ends the hold)
            if (m_Holding && (m_Player == null || !InTrigger(m_Player.FeetPosition))) ReleaseView();
            if (m_Holding)
            {
                // C5M I1: skip (Jump / Interact / Confirm) while the view is held: a fresh press after the delay, with
                // every skip key up first (a key held from before the moment, or pressed early, never skips)
                if (m_Input != null && m_T >= BoulleeDomeTimeline.SkipDelaySeconds && !m_SkipArmed && !m_Input.CinematicSkipHeld)
                    m_SkipArmed = true;
                if (m_SkipArmed && m_Input != null && m_Input.CinematicSkipPressed)
                {
                    Skip();
                    return;
                }
                DriveView(Mathf.Min(m_T, m_Timeline.LockEnd));
                if (m_T >= m_Timeline.LockEnd)
                {
                    // at the pitch the camera holds now: the gaze pan has eased to rest (no snap back)
                    ReleaseView();
                    Debug.Log($"[Playtest] dome_release level={levelId} after={m_T:F1}");
                }
            }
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
            ConfigureTimeline();
            m_CloseStarted = false;
            m_SkipArmed = false;
            GameProgress.Current.MarkSeen(ActiveSeenId);
            if (!m_Timeline.Reduced)
            {
                TakeView();   // A12: reduced motion never turns the camera
                RequestCue(false);
            }
            m_ChamberCueMask = 0;
            Debug.Log($"[Playtest] dome_reveal level={levelId} look={(NightLook ? (ShortNight ? "night_short" : "night") : "day")} reduced={m_Timeline.Reduced.ToString().ToLowerInvariant()} rings={rings.Length}");
            Apply(0f);
            // A9: the films that show the hall were captured with the open dome; re-capture them (in the end state)
            RoomShell hall = GetComponentInParent<RoomShell>();
            MembraneThroughView view = FindAnyObjectByType<MembraneThroughView>();
            if (hall != null && view != null) view.MarkRoomStale(hall);
            Started?.Invoke(m_Timeline.Reduced);
        }

        /// <summary>C5M I1: the active look's timing: the night look keeps A12's (34 s with its stars), the day look
        /// plays <see cref="BoulleeDomeTimeline.Day"/> and lifts back to the day look after the stars (#57).</summary>
        void ConfigureTimeline()
        {
            bool night = NightLook;
            m_Timeline.CopyTiming(TimingFor(HasBothLooks, night, rings.Length));
            m_Timeline.Rings = Mathf.Max(1, rings.Length);
            m_Timeline.ReturnSeconds = night ? 0f : DayReturnSeconds;
        }

        /// <summary>C5M I1: skip the moment to its end state (closed dome, every star, no dark grade or star boost, the
        /// throat drawn, the normal look, the view and input given back). False when it is not playing.</summary>
        public bool Skip()
        {
            if (State != Phase.Playing) return false;
            Debug.Log($"[Playtest] dome_skip level={levelId} after={m_T:F1}");
            Finish(true);
            return true;
        }

        void Finish(bool notify)
        {
            m_PendingCue = null;
            bool wasPlaying = State == Phase.Playing;
            State = Phase.Done;
            m_Preview = false;
            ReleaseView();
            for (int i = 0; i < rings.Length; i++)
                if (rings[i] != null) rings[i].localScale = m_BaseScale[i];
            ClosedGlobals();
            SetShaft(1f);
            ClearDark();
            UpdateSky();
            if (m_Audio != null) { m_AudioPaused = false; m_Audio.Stop(); }
            StopChamberAccents();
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
            m_CaptureNight = NightLook;
            RoomShell own = GetComponentInParent<RoomShell>();
            m_CaptureSky = State == Phase.Waiting && captured != null && captured == own;
            m_CaptureOwn = captured != null && captured == own;
            m_CaptureOpen = State == Phase.Waiting;     // #58: a capture of the waiting (open) dome keeps the throat clip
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
            // The rig has already restored the player's hall. A waiting dome also wrote sky and
            // moon globals for the other side of the door. Undo those before the main camera renders.
            if (State == Phase.Playing || m_Preview) Apply(m_T);
            else if (State == Phase.Waiting && m_CaptureNight != NightLook) Apply(-1f);
            UpdateSky();
        }

        void UpdateSky()
        {
            bool show, inHall = false, darkCam = false;
            if (m_Capturing)
            {
                show = m_CaptureSky;
                SetRingClip(m_CaptureOpen);
            }
            else
            {
                // the open sky is there until the last ring lands (then the aperture's own sky / moon coffer show)
                bool open = (m_Preview || State != Phase.Done) && m_Closed < 0.999f;
                Camera cam = Camera.main;
                inHall = cam == null || hall.size.sqrMagnitude < 1e-6f || hall.Contains(cam.transform.position);
                darkCam = CameraInHall(cam);
                show = open && inHall;
                SetRingClip(open);   // #58: the throats only once the dome is closed (wherever the camera is)
            }
            // #57: the day's dark phase grades the view only from inside the hall (a capture never films it); the weight
            // is set again per camera as each renders (OnBeginCamera), this is the main camera's for the frame
            m_DarkTarget = !m_Capturing && !NightLook ? m_Dark : 0f;
            ApplyDark(darkCam ? m_DarkTarget : 0f);
            bool night = NightLook;
            SkyShown = show;
            foreach (Renderer r in nightSky) if (r != null) r.enabled = show && night;
            foreach (Renderer r in daySky) if (r != null) r.enabled = show && !night;
        }

        void ClosedGlobals()
        {
            m_MoonValue = Vector4.zero;
            m_SkyValue = Vector4.zero;
            Shader.SetGlobalVector(MoonId, Vector4.zero);
            Shader.SetGlobalVector(SkyId, Vector4.zero);
            Shader.SetGlobalFloat(StarClockId, BoulleeDomeTimeline.FinalStarClock);
            Shader.SetGlobalFloat(HoleClockId, HoleClock(BoulleeDomeTimeline.FinalStarClock));
            Shader.SetGlobalFloat(HoleBoostId, 0f);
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
            m_MoonValue = new Vector4(toward.x, toward.y, toward.z, moon);
            Shader.SetGlobalVector(MoonId, m_MoonValue);
            Shader.SetGlobalColor(MoonColourId, night ? MoonColour : DaySunColour);
            float open = (1f - closed) * Mathf.Clamp01(r * r / (domeRadius * domeRadius * FoldOut * FoldOut));
            m_SkyValue = (Vector4)((night ? SkyAmbient : DaySkyAmbient) * open);
            Shader.SetGlobalVector(SkyId, m_SkyValue);
            m_Dark = t < 0f ? 0f : m_Timeline.Dark(t);
            float clock = t < 0f ? -1f : m_Timeline.StarClock(t);
            Shader.SetGlobalFloat(StarClockId, clock);
            Shader.SetGlobalFloat(HoleClockId, HoleClock(m_Timeline.HoleStarClock(clock)));   // c5-look3: after the anchors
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

        /// <summary>The view direction the presentation holds at <paramref name="t"/> (tests: before the close; the day
        /// look's settle to the hall after <see cref="BoulleeDomeTimeline.SettleStart"/> is not included).</summary>
        public Vector3 GazeDirection(float t)
        {
            // C5M I1: the pan runs until the lock ends (night: the gaze; day: through the closing and the stars until the
            // view starts settling back to the hall, I1b)
            float g = Mathf.Clamp01((t - m_Timeline.LookSeconds) / Mathf.Max(1e-3f, m_Timeline.SettleStart - m_Timeline.LookSeconds));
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
            else if (t <= m_Timeline.SettleStart) ToYawPitch(GazeDirection(t), out yaw, out pitch);
            else
            {
                // C5M I1b: the last seconds of the lock lower the view from the lit ceiling to the hall (toward its
                // centre, pitched down), easing to rest at the hand-back: the pit rim and the bridges are in view. A quintic
                // ease (zero speed and zero acceleration at the hand-back): the ~95 degree drop must come to rest softly.
                ToYawPitch(GazeDirection(m_Timeline.SettleStart), out float gy, out float gp);
                float u = Mathf.Clamp01((t - m_Timeline.SettleStart) / Mathf.Max(1e-3f, m_Timeline.LockEnd - m_Timeline.SettleStart));
                u = u * u * u * (u * (u * 6f - 15f) + 10f);
                ToYawPitch(m_LookDir, out float ly, out _);
                yaw = gy + Mathf.DeltaAngle(gy, ly) * u;
                pitch = Mathf.Lerp(gp, m_Timeline.SettlePitch, u);
            }
            Transform body = m_Camera.Body;
            body.rotation = Quaternion.AngleAxis(yaw - body.eulerAngles.y, body.up) * body.rotation;
            m_Camera.SetPitch(pitch);
        }

        static void ToYawPitch(Vector3 d, out float yaw, out float pitch)
        {
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;   // PlayerCamera: negative = up
        }

        // Affect only the dome shaft's integration quality, never the mirror, light path or cue timing.
        public static int ShaftSamples(DisplaySettings.DetailMode detail) => detail switch
        {
            DisplaySettings.DetailMode.Performance => 10,
            DisplaySettings.DetailMode.High => 20,
            _ => 14
        };

        int m_ShaftSamples = 14;
        float m_ShaftStrength = 1f;

        void SetShaft(float k)
        {
            m_ShaftStrength = k;
            m_Block ??= new MaterialPropertyBlock();
            if (shaft != null)
            {
                shaft.GetPropertyBlock(m_Block);
                m_Block.SetFloat(SamplesId, m_ShaftSamples);
                m_Block.SetFloat(IntensityId, shaftIntensity * k);
                shaft.SetPropertyBlock(m_Block);
            }
            for (int i = 0; i < shafts.Length; i++)
            {
                if (shafts[i] == null) continue;
                shafts[i].GetPropertyBlock(m_Block);
                m_Block.SetFloat(SamplesId, m_ShaftSamples);
                m_Block.SetFloat(IntensityId, (i < shaftsFull.Length ? shaftsFull[i] : 1f) * k);
                shafts[i].SetPropertyBlock(m_Block);
            }
        }

        const int CueRate = 44100;
        enum DomeCue { Day, Night, Reduced }
        readonly AsyncClipPool<DomeCue> m_Cues = new AsyncClipPool<DomeCue>();
        DomeCue? m_PendingCue;
        float m_CueStart;
        bool m_AudioPaused;
        int m_ChamberCueMask;
        AudioSource[] m_ChamberAccents;
        // Static so the per-frame accent update never allocates (2026-11-30 audio review).
        static readonly float[] s_AccentNotesNight = { 261.63f, 329.63f, 392.00f, 493.88f, 587.33f, 659.25f };
        static readonly float[] s_AccentNotesDay = { 220.00f, 293.66f, 329.63f, 440.00f, 587.33f, 659.25f };

        void EnsureChamberAccents()
        {
            if (m_ChamberAccents != null) return;
            m_ChamberAccents = new AudioSource[4];
            for (int i = 0; i < m_ChamberAccents.Length; i++)
            {
                var go = new GameObject($"DomeChamberAccent_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                m_ChamberAccents[i] = src;
            }
        }

        void PauseChamberAccents(bool paused)
        {
            if (m_ChamberAccents == null) return;
            foreach (AudioSource src in m_ChamberAccents)
            {
                if (src == null) continue;
                if (paused && src.isPlaying) src.Pause();
                else if (!paused) src.UnPause();
            }
        }

        void StopChamberAccents()
        {
            if (m_ChamberAccents == null) return;
            foreach (AudioSource src in m_ChamberAccents) if (src != null && src.isPlaying) src.Stop();
        }

        void UpdateChamberAccents()
        {
            if (!SoundBank.HasClips(SoundId.MonumentHarpD4)) return;
            EnsureChamberAccents();
            float musicBus = AudioBus.Effective(AudioBusId.Music);
            if (musicBus <= 0.001f) return;

            // Bit 0: open-sky lookup shimmer
            if ((m_ChamberCueMask & 1) == 0 && m_T >= 0.05f)
            {
                m_ChamberCueMask |= 1;
                PlayChamberAccent(0, SoundId.MonumentBowedCymbal, NightLook ? 0.94f : 1.00f, 0.22f * musicBus, 0f);
            }
            // Bit 1: exact dome seal resonance
            if ((m_ChamberCueMask & 2) == 0 && m_T >= m_Timeline.CloseEnd)
            {
                m_ChamberCueMask |= 2;
                float bellHz = NightLook ? 220.00f : 293.66f;
                PlayChamberAccent(0, SoundId.MonumentCelloD2, NightLook ? 55.00f / 73.42f : 1f, 0.30f * musicBus, 0f);
                PlayChamberAccent(1, SoundId.MonumentOrganFs3, NightLook ? 164.81f / 185.00f : 1f, 0.16f * musicBus, 0f);
                PlayChamberAccent(2, SoundId.MonumentTubularBell, bellHz / 392.00f, 0.22f * musicBus, 0f);
            }
            // Bits 2..7: 6 staggered Concert Harp / Piano star reveals across StarPhaseStart..StarPhaseEnd
            float starStart = m_Timeline.StarPhaseStart;
            float starDur = Mathf.Max(1f, m_Timeline.StarPhaseEnd - starStart);
            float[] notes = NightLook ? s_AccentNotesNight : s_AccentNotesDay;
            for (int k = 0; k < notes.Length; k++)
            {
                int bit = 1 << (2 + k);
                if ((m_ChamberCueMask & bit) != 0) continue;
                float cueAt = starStart + k * (starDur / (notes.Length + 0.8f));
                if (m_T < cueAt) continue;
                m_ChamberCueMask |= bit;
                float hz = notes[k];
                bool useHarp = k % 2 == 0;
                SoundId id = useHarp
                    ? (hz < 365f ? SoundId.MonumentHarpD4 : SoundId.MonumentHarpA4)
                    : (hz < 315f ? SoundId.MonumentPianoA3 : SoundId.MonumentPianoA4);
                float refHz = id switch
                {
                    SoundId.MonumentHarpD4 => 291.50f,
                    SoundId.MonumentHarpA4 => 437.50f,
                    SoundId.MonumentPianoA3 => 220.00f,
                    _ => 440.00f,
                };
                float pan = Mathf.Lerp(-0.35f, 0.35f, k / (float)(notes.Length - 1));
                PlayChamberAccent(2 + (k % 2), id, hz / refHz, 0.22f * musicBus, pan);
            }
        }

        void PlayChamberAccent(int slot, SoundId id, float pitch, float volume, float pan)
        {
            if (m_ChamberAccents == null || slot < 0 || slot >= m_ChamberAccents.Length) return;
            AudioClip clip = SoundBank.Pick(id);
            if (clip == null) return;
            AudioSource src = m_ChamberAccents[slot];
            if (src == null) return;
            src.Stop();
            src.clip = clip;
            src.pitch = Mathf.Clamp(pitch, 0.55f, 1.85f);
            src.panStereo = pan;
            src.volume = volume;
            src.Play();
        }

        void EnsureAudioSource(float baseVolume)
        {
            if (m_Audio == null)
            {
                m_Audio = gameObject.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.spatialBlend = 0f;
            }
            m_AudioPaused = false;
            AudioBus.Register(m_Audio, AudioBusId.Sfx, baseVolume);
        }

        // Day PCM takes hundreds of milliseconds to synthesize on the first visit.
        // Give the worker its own timeline. Only PumpOne / TryGet upload a Unity clip.
        DomeCue PrepareCue(bool reduced)
        {
            DomeCue cue = reduced ? DomeCue.Reduced : NightLook ? DomeCue.Night : DomeCue.Day;
            if (m_Cues.HasReady(cue)) return cue;
            if (reduced)
                m_Cues.Enqueue(cue, "BoulleeDomeReduced", 1, CueRate, () => ReducedSamples(CueRate));
            else
            {
                var timing = TimingFor(HasBothLooks, NightLook, rings.Length);
                timing.ReturnSeconds = NightLook ? 0f : DayReturnSeconds;
                if (ShortNight)
                    m_Cues.Enqueue(cue, "BoulleeDomeNightChime", 1, CueRate, () => NightChimeSamples(timing, CueRate));
                else
                    m_Cues.Enqueue(cue, "BoulleeDomeGrind", 1, CueRate, () => GrindSamples(timing, CueRate));
            }
            return cue;
        }

        void RequestCue(bool reduced)
        {
            // A comfort change after arrival may require a different clip.
            m_PendingCue = PrepareCue(reduced);
            m_CueStart = m_T;
            TryPlayCue();
        }

        void TryPlayCue()
        {
            // A direct arrival in the trigger must not wait for the worker. Join
            // the audio at the current position so each knock still matches its ring.
            DomeCue cue = m_PendingCue.Value;
            if (!m_Cues.TryGetReadyOrCompleted(cue, out AudioClip clip, GameClock.FixedStep)) return;
            m_PendingCue = null;
            float offset = Mathf.Max(0, m_T - m_CueStart);
            if (offset >= clip.length) return;
            bool reduced = cue == DomeCue.Reduced;
            EnsureAudioSource(reduced ? .45f : ShortNight ? .50f : .58f);
            m_Audio.clip = clip;
            m_Audio.time = offset;
            m_Audio.Play();
            SoundPlayer.LogPlay(SoundId.MonumentStone, reduced ? "dome_reduced_synth" : "dome_reveal_synth", AudioBusId.Sfx);
        }

        static AudioClip ReducedCueClip(int rate) =>
            AsyncClipPool<DomeCue>.BuildClip("BoulleeDomeReduced", 1, rate, ReducedSamples(rate));

        static float[] ReducedSamples(int rate)
        {
            const float len = 2.4f;
            int n = Mathf.CeilToInt(len * rate);
            var data = new float[n];
            var rng = new System.Random(27);
            float brown = 0f, lp = 0f;
            float[] notes = { 220f, 329.63f, 440f, 659.25f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                brown = Mathf.Clamp(brown + ((float)rng.NextDouble() * 2f - 1f) * 0.015f, -1f, 1f) * 0.998f;
                lp += (brown - lp) * 0.04f;
                float s = lp * Mathf.Clamp01(t / 0.15f) * Mathf.Exp(-t / 0.55f);
                if (t >= 0.45f)
                {
                    float dt = t - 0.45f;
                    s += 0.38f * Mathf.Sin(2f * Mathf.PI * 42f * dt) * Mathf.Exp(-dt * 4.2f);
                }
                for (int k = 0; k < notes.Length; k++)
                {
                    float st = t - (0.7f + k * 0.22f);
                    if (st < 0f) continue;
                    float a = Mathf.Clamp01(st / 0.04f) * Mathf.Exp(-st * 2.1f);
                    s += 0.11f * a * (Mathf.Sin(2f * Mathf.PI * notes[k] * st) + 0.25f * Mathf.Sin(2f * Mathf.PI * notes[k] * 2.76f * st));
                }
                data[i] = Mathf.Clamp(s, -1f, 1f) * 0.78f;
            }
            return data;
        }

        /// <summary>Ch5 review: full timeline sound for the short night moment (sky breath -> stone slide -> seal -> anchor &amp; coffer star chimes).</summary>
        static AudioClip NightChimeClip(BoulleeDomeTimeline tl, int rate) =>
            AsyncClipPool<DomeCue>.BuildClip("BoulleeDomeNightChime", 1, rate, NightChimeSamples(tl, rate));

        static float[] NightChimeSamples(BoulleeDomeTimeline tl, int rate)
        {
            float hold = tl.HoldSeconds;
            float closeEnd = tl.CloseEnd;
            float starStart = tl.StarPhaseStart;
            float starDur = Mathf.Max(1f, tl.StarPhaseEnd - starStart);
            float len = tl.Duration + 1.4f;
            int n = Mathf.CeilToInt(len * rate);
            var data = new float[n];
            var rng = new System.Random(19);
            float brown = 0f, lp = 0f, air = 0f;
            float[] notes = { 261.63f, 329.63f, 392.00f, 493.88f, 587.33f, 659.25f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                // Open sky breath during Look + Gaze, fading into stone slide
                float skyEnv = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((hold + 0.9f - t) / 1.2f);
                air += (white - air) * 0.08f;
                float s = air * 0.16f * skyEnv + 0.03f * skyEnv * Mathf.Sin(2f * Mathf.PI * 196f * t);

                // Stone slide during close
                if (t >= hold - 0.3f && t <= closeEnd + 0.6f)
                {
                    float slideEnv = Mathf.Clamp01((t - (hold - 0.3f)) / 0.5f) * Mathf.Clamp01((closeEnd + 0.2f - t) / 0.5f);
                    brown = Mathf.Clamp(brown + white * 0.012f, -1f, 1f) * 0.9985f;
                    lp += (brown - lp) * 0.03f;
                    s += lp * 1.15f * slideEnv;
                }
                if (t >= closeEnd && t < closeEnd + 1.0f)
                {
                    float dt = t - closeEnd;
                    s += 0.30f * Mathf.Sin(2f * Mathf.PI * 44f * dt) * Mathf.Exp(-dt * 4.2f);
                }
                for (int k = 0; k < notes.Length; k++)
                {
                    float st = t - (starStart + k * (starDur / (notes.Length + 1f)));
                    if (st < 0f || st > 2.4f) continue;
                    float a = Mathf.Clamp01(st / 0.06f) * Mathf.Exp(-st * 1.55f);
                    s += 0.13f * a * (Mathf.Sin(2f * Mathf.PI * notes[k] * st)
                        + 0.28f * Mathf.Sin(2f * Mathf.PI * notes[k] * 2.76f * st) * Mathf.Exp(-st * 2.8f));
                }
                data[i] = Mathf.Clamp(s, -1f, 1f) * 0.8f;
            }
            return data;
        }

        /// <summary>Full-timeline day dome reveal sound: sky breath -> stone ring grind &amp; knocks -> dark oculus resonance -> starlight harmonics -> daylight release.</summary>
        static AudioClip GrindClip(BoulleeDomeTimeline tl, int rate) =>
            AsyncClipPool<DomeCue>.BuildClip("BoulleeDomeGrind", 1, rate, GrindSamples(tl, rate));

        static float[] GrindSamples(BoulleeDomeTimeline tl, int rate)
        {
            float hold = tl.HoldSeconds;
            float closeEnd = tl.CloseEnd;
            float starStart = tl.StarPhaseStart;
            float starDur = Mathf.Max(1f, tl.StarPhaseEnd - starStart);
            float len = tl.Duration + 1.0f;
            int n = Mathf.CeilToInt(len * rate);
            var data = new float[n];
            var rng = new System.Random(5);
            float brown = 0f, lp = 0f, air = 0f;
            float[] starNotes = { 220f, 293.66f, 329.63f, 440f, 587.33f, 659.25f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                // 1) Look-up + open sky breath
                float skyEnv = Mathf.Clamp01(t / 1.0f) * Mathf.Clamp01((hold + 1.0f - t) / 1.4f);
                air += (white - air) * 0.065f;
                float s = air * 0.18f * skyEnv + 0.035f * skyEnv * (Mathf.Sin(2f * Mathf.PI * 146.83f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 220f * t));

                // 2) Concentric rings closing: stone grind + low sub resonance
                if (t >= hold - 0.35f && t <= closeEnd + 0.8f)
                {
                    float env = Mathf.Clamp01((t - (hold - 0.35f)) / 0.7f) * Mathf.Clamp01((closeEnd + 0.4f - t) / 0.6f);
                    brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                    lp += (brown - lp) * 0.05f;
                    float grind = lp * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.6f * t)) * 2.1f
                                  + 0.18f * Mathf.Sin(2f * Mathf.PI * 34f * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.35f * t));
                    s += grind * env;
                }
                for (int k = 0; k < tl.Rings; k++)
                {
                    float dt = t - (tl.RingStart(k) + tl.RingSeconds);
                    if (dt < 0f || dt > 0.8f) continue;
                    bool last = k == tl.Rings - 1;
                    float f = last ? 38f : 62f;
                    s += (last ? 0.65f : 0.26f) * Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * (last ? 4f : 9f));
                }

                // 3) Dark oculus stillness (low 55 Hz architectural breath)
                if (t >= closeEnd - 0.2f && t <= tl.Duration)
                {
                    float darkEnv = Mathf.Clamp01((t - closeEnd) / 0.6f) * Mathf.Clamp01((tl.Duration - t) / 1.5f);
                    s += 0.045f * darkEnv * Mathf.Sin(2f * Mathf.PI * 55f * t);
                }

                // 4) Coffer stars awakening (warm crystalline harmonics, non-melodic sparse bloom)
                for (int k = 0; k < starNotes.Length; k++)
                {
                    float st = t - (starStart + k * (starDur / (starNotes.Length + 0.8f)));
                    if (st < 0f || st > 2.6f) continue;
                    float a = Mathf.Clamp01(st / 0.09f) * Mathf.Exp(-st * 1.4f);
                    s += 0.09f * a * (Mathf.Sin(2f * Mathf.PI * starNotes[k] * st)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * starNotes[k] * 2.76f * st) * Mathf.Exp(-st * 2.6f));
                }

                // 5) Return to day light release
                if (tl.ReturnSeconds > 0f && t >= tl.ReturnStart && t <= tl.Duration)
                {
                    float u = (t - tl.ReturnStart) / Mathf.Max(0.1f, tl.Duration - tl.ReturnStart);
                    float relEnv = Mathf.Sin(u * Mathf.PI);
                    s += air * 0.14f * relEnv;
                }

                data[i] = Mathf.Clamp(s, -1f, 1f) * 0.8f;
            }
            return data;
        }
    }
}
