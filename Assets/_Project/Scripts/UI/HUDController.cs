using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>Exploration HUD (GDD 5.3 / C-16): centre crosshair and a "[key] VERB" prompt for the current target;
    /// ROTATE mode hint, rejection toasts (icon + text) and the reduced-motion fade (GDD v1.1 §1.5); first-minutes hints
    /// (move, then scan once a door has been spotted through a window, v1.1 §4.7 steps 1–2) and the reset / completion
    /// fades. Key labels come from the active input binding (GDD v1.1 amendments B7: never hard-code keys in UI).
    /// All copy comes from <see cref="UiText"/> keys (S7C); the visible toast re-renders on LanguageChanged.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class HUDController : MonoBehaviour
    {
        const string VisibleClass = "prompt--visible";
        const string ToastVisibleClass = "toast--visible";
        const string ToastInfoClass = "toast--info";
        const string HintVisibleClass = "rotate-hint--visible";
        const float ToastSeconds = 2.2f;
        const string TutorialVisibleClass = "tutorial-hint--visible";
        const float MoveHintDistance = 1.5f;
        const float ScanHintSeconds = 12f;

        [SerializeField] InteractionController interaction;
        [SerializeField] PlayerInputController input;
        [SerializeField] RoomRotationController rotation;
        RoomScaleController m_Scale;
        [SerializeField] ConnectController connect;
        FoldController m_Fold;
        CutInteraction m_Cut;
        VisualElement m_CutRing;
        RoomGraphManager m_Graph;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] SocketGazeDiscovery discovery;
        [SerializeField] LevelInfo level;

        const string LockVisibleClass = "lock-icon--visible";
        const float LockSeconds = 1.2f;
        const float VerbHintSeconds = 15f;

        Label m_Prompt, m_Hint, m_ToastText, m_Tutorial, m_StuckText;
        VisualElement m_Toast, m_Fade, m_Lock, m_Stuck;
        const string StuckVisibleClass = "stuck-hint--visible";
        float m_ToastUntil;
        float m_LockUntil;
        bool m_MoveHintDone;
        Vector3 m_StartPosition;

        // SYS-02 first-time hints: each trigger fires once; the most recent one shows until used, superseded or timed out.
        readonly System.Collections.Generic.List<LevelHint> m_Hints = new System.Collections.Generic.List<LevelHint>();
        readonly System.Collections.Generic.HashSet<HintTrigger> m_Fired = new System.Collections.Generic.HashSet<HintTrigger>();
        HintVerb? m_ActiveHint;
        string m_ActiveKey;
        float m_ActiveUntil;
        bool m_ActiveClearsOnTraversal;
        bool m_TraversalPending;
        bool m_MoveHintEnabled;

        /// <summary>Current first-minutes hint, empty when hidden (for tests).</summary>
        public string TutorialText { get; private set; } = "";

        /// <summary>Lock icon for a disabled verb is showing (SYS-02; icon only, no text).</summary>
        public bool LockIconVisible => Time.time < m_LockUntil;
        public PlayerVerb? LastLockedVerb { get; private set; }

        /// <summary>"No way out · press [reset]" is showing (<see cref="StuckDetector.PromptVisible"/>; tests).</summary>
        public bool StuckPromptVisible { get; private set; }
        /// <summary>The stuck prompt's text, empty when hidden (tests).</summary>
        /// <summary>The centre prompt's text while it shows ("" when hidden; tests).</summary>
        public string PromptText => m_Prompt != null && m_Prompt.ClassListContains(VisibleClass) ? m_Prompt.text : "";
        public string StuckPromptText => StuckPromptVisible && m_StuckText != null ? m_StuckText.text : "";

        // Ch4 §5.2 zone banner.
        const float ZoneBannerSeconds = 2f;
        const float ZoneBannerFade = 0.4f;
        const string ZoneBannerVisibleClass = "zone-banner--visible";
        Label m_ZoneBanner, m_SaveNotice, m_PauseSave;
        WorldSnapshot m_DisplayedSave;
        float m_SaveUntil;
        bool m_ShowingSave;
        SaveFailureBanner m_Failure;
        CheckpointDirector m_Checkpoints;
        LevelNames m_ZoneNames;
        string m_BannerZone;
        float m_BannerStart = float.NegativeInfinity;

        /// <summary>The zone banner is up (2 s after entering a zone; tests).</summary>
        public bool ZoneBannerVisible => m_BannerZone != null && Time.time - m_BannerStart < ZoneBannerSeconds;
        /// <summary>The zone banner's text, empty when hidden (tests).</summary>
        public string ZoneBannerText => ZoneBannerVisible && m_ZoneNames != null ? m_ZoneNames.ZoneName(m_BannerZone) : "";
        /// <summary>Banner opacity (fades in / out; reduced motion: on / off only).</summary>
        public float ZoneBannerOpacity { get; private set; }
        /// <summary>Banners shown so far (one per zone entry; tests).</summary>
        public int ZoneBannerCount { get; private set; }

        /// <summary>Current toast text, empty when hidden (for tests).</summary>
        public string ToastText => Time.time < m_ToastUntil && m_ToastText != null ? m_ToastText.text : "";
        /// <summary>The ROTATE / CONNECT / FOLD mode line while it is shown (tests).</summary>
        public string ModeHintText => m_Hint != null && m_Hint.ClassListContains(HintVisibleClass) ? m_Hint.text : "";

        /// <summary>Applied to the HUD root while the puzzle is not being played (completion, chapter outro, completion
        /// screen, reset fade, ending): every gameplay panel (crosshair, prompts, toasts, banners, mode lines, scanner)
        /// is hidden so nothing sits over the outro or the completion band (2026-11-29, all chapters).</summary>
        public const string CinematicClass = "hud--cinematic";

        /// <summary>True while <see cref="CinematicClass"/> hides the gameplay panels (tests).</summary>
        public bool GameplayHidden { get; private set; }

        VisualElement m_Root;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Root = root;
            m_Failure = new SaveFailureBanner(root, RefreshSaveText, () => m_Checkpoints);
            root.EnableInClassList("record-clean", NullSpace.Puzzles.FrameRecorder.CleanView);
            m_Prompt = root.Q<Label>("prompt");
            m_Hint = root.Q<Label>("rotate-hint");
            m_Toast = root.Q("toast");
            m_ToastText = root.Q<Label>("toast-text");
            m_Fade = root.Q("fade");
            m_Tutorial = root.Q<Label>("tutorial-hint");
            m_Lock = root.Q("lock-icon");
            m_Stuck = root.Q("stuck-hint");
            m_StuckText = root.Q<Label>("stuck-hint-text");
            m_ZoneBanner = root.Q<Label>("zone-banner");
            m_SaveNotice = root.Q<Label>("save-notice");
            GlyphPrewarm.Warm(root); // Issues #23 / #27: rasterise the UI glyphs at level load, not on the first Q / C
            m_PauseSave = root.Q<Label>("pause-save");
            if (m_CutRing == null)
            {
                m_CutRing = new VisualElement { name = "cut-progress", pickingMode = PickingMode.Ignore };
                m_CutRing.AddToClassList("cut-progress");
                m_CutRing.generateVisualContent += DrawCutProgress;
            }
            root.Q("crosshair-layer")?.Add(m_CutRing);
            ComfortSettings.RotationComfortChanged += OnComfortChanged;
            UiText.LanguageChanged += OnLanguageChanged;
        }

        void OnDisable()
        {
            if (puzzle != null)
            {
                puzzle.Undone -= OnUndone;
                puzzle.UndoRejected -= OnUndoRejected;
                puzzle.PuzzleReset -= OnResetApplied;
                puzzle.ZoneReset -= OnZoneResetApplied;
            }
            ComfortSettings.RotationComfortChanged -= OnComfortChanged;
            UiText.LanguageChanged -= OnLanguageChanged;
            if (m_Cut != null) m_Cut.CutDone -= OnCut;
            if (rotation != null) rotation.Rejected -= OnRejected;
            if (m_Scale != null) m_Scale.Rejected -= OnScaleRejected;
            if (m_Fold != null)
            {
                m_Fold.Rejected -= OnFoldRejected;
                m_Fold.Folded -= OnFolded;
            }
            if (connect != null)
            {
                connect.Rejected -= OnConnectRejected;
                connect.ThroughGlassAimed -= OnThroughGlass;
                connect.Connected -= OnConnected;
            }
            if (traversal != null)
            {
                traversal.Blocked -= OnBlocked;
                traversal.PassRefused -= OnPassRefused;
                traversal.Traversed -= OnTraversed;
            }
            LightOnlyHatch.SteppedOn -= OnLightOnlyHatch;
            ShojiSystem.Notice -= OnShojiNotice;
            CarrySystem.Notice -= OnCarryNotice;
            AudienceSeat.Notice -= OnShojiNotice;
            CueSystem.Notice -= OnCarryNotice;
            ShojiSystem.DoorSpotted -= OnSpotted;
            WaterSystem.Notice -= OnShojiNotice;
            WaterSystem.DoorSpotted -= OnSpotted;
            SideQuestDirector.Found -= OnEggFound;
            ActDirector.ExitHint -= OnActExitHint;
            ActDirector.Changed -= OnActChanged;
            WaterSystem.Hint -= OnWaterHint;
            FootprintSystem.TrailBroken -= OnTrailBroken;
            NightDirector.NightFell -= OnNightFell;
            NightDirector.StarLit -= OnNightStar;
            NightDirector.NightRefused -= OnNightRefused;
            NightDirector.NightWaiting -= OnNightLocksAllLit;
            NightLockMarkers.Approached -= OnNightLocksApproached;
            NightLockMarkers.AllLit -= OnNightLocksAllLit;
            if (puzzle != null) puzzle.ReturnedToExplore -= OnReturnedToExplore;
            if (discovery != null) discovery.Discovered -= OnSpotted;
            if (m_Anamorph != null) m_Anamorph.FigureReal -= OnFigureReal;
            if (m_Mirrors != null)
            {
                m_Mirrors.TurnRefused -= OnMirrorRefused;
                m_Mirrors.CrankGrabbed -= OnMirrorTurned;
                m_Mirrors.TurnCommitted -= OnMirrorTurned;
                m_Mirrors.NoMoonHint -= OnNoMoonHint;
            }
            if (m_Checkpoints != null)
            {
                m_Checkpoints.ZoneEntered -= OnZoneEntered;
                m_Checkpoints.Saved -= OnSaved;
            }
            if (input != null)
            {
                input.ScanToggled -= OnScan;
                input.VerbLocked -= OnVerbLocked;
            }
        }

        void Start()
        {
            if (interaction == null) interaction = FindAnyObjectByType<InteractionController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            if (rotation != null) rotation.Rejected += OnRejected;
            m_Scale = FindAnyObjectByType<RoomScaleController>();
            if (m_Scale != null) m_Scale.Rejected += OnScaleRejected;
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Fold = FindAnyObjectByType<FoldController>();
            m_Cut = FindAnyObjectByType<CutInteraction>();
            if (m_Cut != null) m_Cut.CutDone += OnCut;
            if (m_Fold != null)
            {
                m_Fold.Rejected += OnFoldRejected;
                m_Fold.Folded += OnFolded;
                m_Fold.ModeChanged += OnFoldModeChanged;
            }
            if (connect != null)
            {
                connect.Rejected += OnConnectRejected;
                connect.ThroughGlassAimed += OnThroughGlass;
                connect.Connected += OnConnected;
            }
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null)
            {
                traversal.Blocked += OnBlocked;
                traversal.PassRefused += OnPassRefused;
                traversal.Traversed += OnTraversed;
            }
            LightOnlyHatch.SteppedOn += OnLightOnlyHatch;
            // Ch6 P2 §7: a door seen on a lit shoji reads like one seen through a window; the lantern's refusals.
            ShojiSystem.Notice += OnShojiNotice;
            CarrySystem.Notice += OnCarryNotice; // Ch7 carry §2: does not fit, hands full, nowhere to put it
            AudienceSeat.Notice += OnShojiNotice; // Ch7 side quest N3: how to leave the seat
            CueSystem.Notice += OnCarryNotice; // Ch7 stage machinery §1: GO refused (busy, a page blocked, nothing to change)
            ShojiSystem.DoorSpotted += OnSpotted;
            WaterSystem.Notice += OnShojiNotice; // Ch6 P2 §9: valve busy, water too deep; a door seen in the water
            WaterSystem.DoorSpotted += OnSpotted;
            // Ch6 phase 2 §3: an egg found; the once-per-act hint at the exit door (static: both are added at runtime).
            SideQuestDirector.Found += OnEggFound;
            ActDirector.ExitHint += OnActExitHint;
            ActDirector.Changed += OnActChanged; // review v2 §2-7: the exit hint does not follow the player into the next act
            WaterSystem.Hint += OnWaterHint;     // review v2 §2-3: water sent into a pool whose inlet is open
            FootprintSystem.TrailBroken += OnTrailBroken; // review v2 §2-10: a trail broke
            // Ch5 night §1 / §4.3 (static: the night director is added at runtime and may start after this).
            NightDirector.NightFell += OnNightFell;
            NightDirector.StarLit += OnNightStar;
            NightDirector.NightRefused += OnNightRefused;
            NightDirector.NightWaiting += OnNightLocksAllLit; // playtest 2026-12-02: back in the hall by day with night open
            NightLockMarkers.Approached += OnNightLocksApproached; // Ch5 rule C at the crypt door (user 2026-11-29)
            NightLockMarkers.AllLit += OnNightLocksAllLit;
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (puzzle != null)
            {
                puzzle.ReturnedToExplore += OnReturnedToExplore;
                puzzle.Undone += OnUndone;
                puzzle.UndoRejected += OnUndoRejected;
                puzzle.PuzzleReset += OnResetApplied;
                puzzle.ZoneReset += OnZoneResetApplied;
            }
            if (discovery == null) discovery = FindAnyObjectByType<SocketGazeDiscovery>();
            if (discovery != null) discovery.Discovered += OnSpotted;
            if (input != null)
            {
                input.ScanToggled += OnScan;
                input.VerbLocked += OnVerbLocked;
                m_StartPosition = input.transform.position;
            }
            m_Anamorph = AnamorphSystem.Find(); // Ch5 §2
            if (m_Anamorph != null) m_Anamorph.FigureReal += OnFigureReal;
            m_Mirrors = MirrorSystem.Find(); // Ch5 §3
            if (m_Mirrors != null)
            {
                m_Mirrors.TurnRefused += OnMirrorRefused;
                m_Mirrors.CrankGrabbed += OnMirrorTurned; // holding it is what the first-use hint asks for
                m_Mirrors.TurnCommitted += OnMirrorTurned;
                m_Mirrors.NoMoonHint += OnNoMoonHint; // Zone_D_Night_MoonRelay §1.4
            }
            if (level == null) level = LevelInfo.Find();
            m_Hints.AddRange(level != null ? level.Hints : LevelHint.Defaults());
            if (level != null && level.LevelId == "Level_C4_School")
            {
                if (level.Abilities.rotate && !m_Hints.Exists(h => h.Trigger == HintTrigger.EnterRotatableRoom))
                    m_Hints.Add(new LevelHint { on = nameof(HintTrigger.EnterRotatableRoom), show = nameof(HintVerb.Rotate) });
                if (level.Abilities.connect && !m_Hints.Exists(h => h.Trigger == HintTrigger.RedDoorSpotted))
                    m_Hints.Add(new LevelHint { on = nameof(HintTrigger.RedDoorSpotted), show = nameof(HintVerb.Connect) });
            }
            m_MoveHintEnabled = m_Hints.Exists(h => h.Trigger == HintTrigger.LevelStart && h.Verb == HintVerb.Move);
            if (rotation != null) rotation.ModeChanged += OnRotateModeChanged;
            if (m_Scale != null) m_Scale.ModeChanged += OnScaleModeChanged;
            if (connect != null) connect.ModeChanged += OnConnectModeChanged;
            // Ch4 §5.2: zone banner, only in levels with zones (they have a CheckpointDirector).
            m_Checkpoints = FindAnyObjectByType<CheckpointDirector>();
            if (m_Checkpoints != null && m_Graph != null && m_Graph.LevelJson != null)
            {
                m_ZoneNames = new LevelNames(m_Graph.Layout ?? LevelLayout.FromJson(m_Graph.LevelJson.text));
                m_Checkpoints.ZoneEntered += OnZoneEntered;
                m_Checkpoints.Saved += OnSaved;
            }
            else m_Checkpoints = null;
        }

        // Saved fires only after the write succeeds. A loaded file belongs on the pause screen only.
        void OnSaved(string checkpointId) => m_SaveUntil = GameClock.UnscaledTime + GameSettings.MessageDuration(2f);

        void RefreshSaveText()
        {
            m_DisplayedSave = m_Checkpoints != null ? m_Checkpoints.LastSaved : null;
            if (m_PauseSave == null || m_SaveNotice == null) return;
            m_PauseSave.style.display = m_DisplayedSave == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (m_DisplayedSave == null) { m_SaveUntil = 0f; return; }
            var layout = m_Checkpoints.Layout;
            var zone = layout.Zone(m_DisplayedSave.zoneId);
            var checkpoint = zone?.checkpoints.Find(c => c.id == m_DisplayedSave.checkpointId);
            string location = m_ZoneNames.ZoneName(m_DisplayedSave.zoneId);
            // In the opera some room codes give the puzzle away. Use the act from the file, not the live act.
            if (layout.levelId == OperaSanctuaryProgress.Opera)
            {
                var act = layout.acts.Find(a => a.id == m_DisplayedSave.act);
                if (!string.IsNullOrEmpty(act?.nameKey)) location += " · " + UiText.Get(act.nameKey);
            }
            else if (checkpoint != null) location += " · " + m_ZoneNames.RoomName(checkpoint.roomId);
            m_PauseSave.text = UiText.Get("pause.lastSaved", location);
            m_SaveNotice.text = UiText.Get("hud.saved");
        }

        void UpdateSaveNotice()
        {
            if (m_SaveNotice == null) return;
            bool failed = m_Failure.Refresh(GamePause.IsPaused || GameplayHidden);
            if (m_Checkpoints != null && m_DisplayedSave != m_Checkpoints.LastSaved) RefreshSaveText();
            bool show = !failed && (m_DisplayedSave != null && !GamePause.IsPaused && GameClock.UnscaledTime < m_SaveUntil);
            if (show == m_ShowingSave) return;
            m_ShowingSave = show;
            m_SaveNotice.EnableInClassList("save-notice--shown", show);
        }

        void OnZoneEntered(string zone)
        {
            m_BannerZone = zone;
            m_BannerStart = Time.time;
            ZoneBannerCount++;
        }

        void UpdateZoneBanner()
        {
            if (m_ZoneBanner == null) return;
            bool visible = ZoneBannerVisible;
            float t = Time.time - m_BannerStart;
            ZoneBannerOpacity = !visible ? 0f : ComfortSettings.Rotation == RotationComfort.ReducedMotion ? 1f
                : Mathf.Clamp01(Mathf.Min(t / ZoneBannerFade, (ZoneBannerSeconds - t) / ZoneBannerFade));
            m_ZoneBanner.EnableInClassList(ZoneBannerVisibleClass, visible);
            m_ZoneBanner.style.opacity = ZoneBannerOpacity;
            if (visible) m_ZoneBanner.text = ZoneBannerText; // follows a language switch
        }

        void OnDestroy()
        {
            if (rotation != null) rotation.ModeChanged -= OnRotateModeChanged;
            if (m_Scale != null) m_Scale.ModeChanged -= OnScaleModeChanged;
            if (connect != null) connect.ModeChanged -= OnConnectModeChanged;
            if (m_Fold != null) m_Fold.ModeChanged -= OnFoldModeChanged;
        }

        void Update()
        {
            bool cinematic = puzzle != null && puzzle.State is PuzzleState.Completing or PuzzleState.Complete or PuzzleState.Ending; // not the brief Reset fade
            if (cinematic != GameplayHidden)
            {
                GameplayHidden = cinematic;
                m_Root?.EnableInClassList(CinematicClass, cinematic);
            }
            RotateMode mode = rotation != null ? rotation.Mode : RotateMode.Idle;
            RoomScaleMode scaleMode = m_Scale != null ? m_Scale.Mode : RoomScaleMode.Idle;
            if (scaleMode != RoomScaleMode.Idle && mode == RotateMode.Idle) mode = RotateMode.Rotating; // modal like ROTATE
            bool mirrorCrank = m_Mirrors != null && m_Mirrors.IsCranking;     // continuous-mirror amendment §1.1

            bool showCutPrompt = false;
            if (m_Prompt != null)
            {
                bool connecting = connect != null && connect.Mode != ConnectMode.Idle;
                var target = interaction != null && mode == RotateMode.Idle && !connecting && (m_Fold == null || m_Fold.Mode == FoldMode.Idle) ? interaction.CurrentTarget : null;
                bool cutting = m_Cut != null && m_Cut.AimedCut != null && mode == RotateMode.Idle && !connecting
                    && (m_Fold == null || m_Fold.Mode == FoldMode.Idle) && !GamePause.IsPaused
                    && (puzzle == null || !puzzle.BlocksInput) && (traversal == null || !traversal.IsTransitioning);
                bool visible = (target != null || cutting) && !mirrorCrank; // the mode line says how to let go
                // Holding the reset key: the prompt says what the ring is filling towards (UI copy names the binding).
                ResetHoldVisible = input != null && input.ResetHoldProgress > 0f && !GamePause.IsPaused
                                   && (puzzle == null || !puzzle.BlocksInput);
                m_Prompt.EnableInClassList(VisibleClass, visible || ResetHoldVisible);
                if (ResetHoldVisible)
                    m_Prompt.text = UiText.Get(puzzle != null && puzzle.HasZones ? "hud.reset.holdZone" : "hud.reset.hold",
                        Key("ResetPuzzle"));
                else if (cutting) showCutPrompt = visible;
                else if (target != null) m_Prompt.text = UiText.Get("prompt.interact", Key("Interact"), target.Verb);
            }

            if (m_Hint != null)
            {
                bool previewing = mode == RotateMode.Preview && scaleMode == RoomScaleMode.Idle;
                bool scalePreview = scaleMode == RoomScaleMode.Preview;
                ConnectMode connectMode = connect != null ? connect.Mode : ConnectMode.Idle;
                FoldMode foldMode = m_Fold != null ? m_Fold.Mode : FoldMode.Idle;
                m_Hint.EnableInClassList(HintVisibleClass, previewing || scalePreview || connectMode != ConnectMode.Idle || foldMode != FoldMode.Idle
                                                           || mirrorCrank);
                if (mirrorCrank && !previewing && connectMode == ConnectMode.Idle && foldMode == FoldMode.Idle)
                {
                    // Only the left / right keys turn it (a stick has no separate ones: its whole binding).
                    string turn = input != null ? input.StrafeLabel : "";
                    m_Hint.text = UiText.Get("mirror.crank", turn.Length > 0 ? turn : Key("Move"), Key("Interact"));
                }
                if (connectMode == ConnectMode.SelectSource)
                {
                    string aimed = connect.AimedSocket != null ? RoomGraphManager.ShortName(connect.AimedSocket) : "--";
                    SocketKind? kind = connect.AimedKind;
                    m_Hint.text = (kind == SocketKind.Fold ? UiText.Get("connect.aimFold", aimed, Key("FoldMode"), Key("Cancel"))
                            : kind == SocketKind.Cut ? UiText.Get("connect.aimCut", aimed, Key("Interact"), Key("Cancel"))
                            : connect.AimedIsFixed
                            ? UiText.Get("connect.aimFixed", aimed, Key("Cancel"))
                            : UiText.Get("connect.aimSource", aimed, Key("RotateExecute"), Key("Cancel")))
                        + "\n" + UiText.Get("connect.roomRed", RedDoorList());
                }
                else if (connectMode == ConnectMode.SelectTarget)
                {
                    string hint = UiText.Get("connect.chooseTarget", RoomGraphManager.ShortName(connect.Source),
                        RoomGraphManager.ShortName(connect.Target), Key("RotateCycle"), Key("RotateExecute"), Key("Cancel"));
                    // Ch5 review I5: say up front when the chosen target's opening is a different size.
                    if (m_Graph != null && connect.Source != null && connect.Target != null)
                    {
                        Vector2 sa = m_Graph.Graph.WorldOpeningSize(connect.Source);
                        Vector2 sb = m_Graph.Graph.WorldOpeningSize(connect.Target);
                        if (Mathf.Abs(sa.x - sb.x) > 0.05f || Mathf.Abs(sa.y - sb.y) > 0.05f)
                            hint += "\n" + UiText.Get("scanner.sizeMismatch", RoomScalePreview.Metres(sa.x), RoomScalePreview.Metres(sb.x));
                    }
                    m_Hint.text = hint;
                }
                else if (foldMode == FoldMode.SelectSource)
                {
                    m_Hint.text = UiText.Get("fold.aimSource", RoomGraphManager.ShortName(m_Fold.AimedPanel) ?? "--",
                        Key("RotateExecute"), Key("Cancel"));
                }
                else if (foldMode == FoldMode.SelectTarget)
                {
                    m_Hint.text = UiText.Get("fold.chooseTarget", RoomGraphManager.ShortName(m_Fold.Source),
                        RoomGraphManager.ShortName(m_Fold.Target), Key("RotateCycle"), Key("RotateExecute"), Key("Cancel"));
                }
                else if (foldMode == FoldMode.Folding) m_Hint.text = UiText.Get("fold.folding");
                else if (scalePreview)
                {
                    string strafe = input != null ? input.StrafeLabel : "";
                    string cycle = Key("RotateCycle") + (strafe.Length > 0 ? $" / {strafe}" : "");
                    string levels = RoomScaleController.LevelLabel(m_Scale.Room.CurrentScale) + " → " + RoomScaleController.LevelLabel(m_Scale.Target);
                    m_Hint.text = UiText.Get("scale.hint", levels, cycle, Key("RotateExecute"), Key("Cancel"),
                        UiText.Get("settings.comfort." + ComfortSettings.Rotation), Key("CycleComfort"));
                }
                else if (previewing)
                {
                    string strafe = input != null ? input.StrafeLabel : "";
                    string cycle = Key("RotateCycle") + (strafe.Length > 0 ? $" / {strafe}" : "");
                    string direction = rotation.Direction > 0 ? "+90" : "-90";
                    string comfort = UiText.Get("settings.comfort." + ComfortSettings.Rotation);
                    string hintKey = level != null && level.LevelId == "Level_02_Rotation" ? "opening.preview" : "rotate.hint";
                    m_Hint.text = UiText.Get(hintKey, direction, cycle, Key("RotateExecute"), Key("Cancel"),
                        comfort, Key("CycleComfort"));
                    if (rotation.Room.Axes.Count > 1)
                        m_Hint.text = UiText.Get("rotate.axis", AxisLabel(rotation), Key("RotateAxis")) + "\n" + m_Hint.text;
                }
            }

            if (m_Toast != null) m_Toast.EnableInClassList(ToastVisibleClass, Time.time < m_ToastUntil);
            if (m_Lock != null) m_Lock.EnableInClassList(LockVisibleClass, LockIconVisible);
            UpdateStuck();
            UpdateZoneBanner();
            UpdateSaveNotice();
            if (m_Fade != null)
                m_Fade.style.opacity = Mathf.Max(Mathf.Max(rotation != null ? rotation.FadeAlpha : 0f, m_Scale != null ? m_Scale.FadeAlpha : 0f),
                    Mathf.Max(traversal != null ? traversal.FadeAlpha : 0f, puzzle != null ? puzzle.FadeAlpha : 0f));
            m_CutRing?.MarkDirtyRepaint();
            UpdateTutorial(mode);
            if (showCutPrompt)
            {
                // Decide after UpdateTutorial so the warning stays visible even on the frame the lesson expires.
                bool lesson = m_Tutorial != null && m_ActiveHint == HintVerb.Cut && TutorialText.Length > 0;
                if (lesson && !PaperLesson)
                    m_Prompt.EnableInClassList(VisibleClass, false);
                else
                    m_Prompt.text = UiText.Get(lesson ? "cut.paper" : "cut.hold", Key("Interact"));
            }
        }

        bool PaperLesson => m_ActiveHint == HintVerb.Cut && level != null &&
                            level.LevelId?.StartsWith("Level_C3_", StringComparison.Ordinal) == true;

        /// <summary>The selected axis's letter, in its preview colour when the level paints its axes apart (chapter 4).</summary>
        static string AxisLabel(RoomRotationController rotation)
        {
            string axis = rotation.SelectedAxis.ToString();
            return rotation.Preview != null && rotation.Preview.TryGetAxisColour(rotation.SelectedAxis, out Color c)
                ? $"<b><color=#{ColorUtility.ToHtmlStringRGB(c)}>{axis}</color></b>" : axis;
        }

        void UpdateStuck()
        {
            StuckDetector detector = StuckDetector.Active;
            bool visible = detector != null && detector.PromptVisible && (puzzle == null || !puzzle.BlocksInput)
                           && !GamePause.IsPaused;
            StuckPromptVisible = visible;
            if (visible && m_StuckText != null) m_StuckText.text = UiText.Get(
                puzzle != null && puzzle.HasZones ? "hud.stuckZone" : "hud.stuck", Key("ResetPuzzle")); // Ch4 §2.3
            if (m_Stuck != null) m_Stuck.EnableInClassList(StuckVisibleClass, visible);
        }

        void UpdateTutorial(RotateMode mode)
        {
            if (input == null) return;
            if (!m_MoveHintDone && (input.transform.position - m_StartPosition).sqrMagnitude > MoveHintDistance * MoveHintDistance)
                m_MoveHintDone = true;

            if (m_TraversalPending && (traversal == null || !traversal.IsTransitioning))
            {
                m_TraversalPending = false;
                Fire(HintTrigger.FirstTraversal);
            }
            if (rotation != null && !m_Fired.Contains(HintTrigger.EnterRotatableRoom) && rotation.FindPlayerRoom() != null)
                Fire(HintTrigger.EnterRotatableRoom);
            // Ch5 review: the ROTATE hint belongs to the rotatable room it was fired in.
            if (m_ActiveHint == HintVerb.Rotate && (rotation == null || rotation.FindPlayerRoom() == null))
                ClearHint(HintVerb.Rotate);
            if (m_Scale != null && !m_Fired.Contains(HintTrigger.EnterScalableRoom) && m_Scale.FindPlayerRoom() != null)
                Fire(HintTrigger.EnterScalableRoom);
            // Ch5 review I3: the SCALE hint belongs to the scalable rooms (PlayerRoom, so no gap inside a doorway).
            if (m_ActiveHint == HintVerb.Scale && m_Graph != null && m_Graph.PlayerRoom != null && !m_Graph.PlayerRoom.IsScalable)
                ClearHint(HintVerb.Scale);
            if (!m_Fired.Contains(HintTrigger.FoldPanelSpotted) && m_Graph != null && m_Graph.PlayerRoom != null
                && m_Graph.PlayerRoom.Doors.Any(d => m_Graph.Graph.Socket(d.socketId).Kind == SocketKind.Fold))
                Fire(HintTrigger.FoldPanelSpotted);
            if (!m_Fired.Contains(HintTrigger.CutLineSpotted) && CutLineInView()) Fire(HintTrigger.CutLineSpotted);
            if (!m_Fired.Contains(HintTrigger.MirrorSpotted) && m_Mirrors != null && MirrorInView()) Fire(HintTrigger.MirrorSpotted);
            if (!m_Fired.Contains(HintTrigger.FigureSpotted) && m_Anamorph != null && !CardsShowing && FigureInView()) Fire(HintTrigger.FigureSpotted);
            if (m_ActiveHint.HasValue && Time.time >= m_ActiveUntil) m_ActiveHint = null;

            bool busy = mode != RotateMode.Idle || (connect != null && connect.Mode != ConnectMode.Idle)
                        || (m_Fold != null && m_Fold.Mode != FoldMode.Idle) || (puzzle != null && puzzle.BlocksInput) || (m_Cut != null && m_Cut.IsHolding && !PaperLesson)
                        || (m_Mirrors != null && m_Mirrors.IsCranking);
            string text = "";
            // At the crank the prompt already says "[E] grip the mirror": one line, not two.
            busy |= m_ActiveHint == HintVerb.Mirror && interaction != null && interaction.CurrentTarget is MirrorCrank;
            if (!busy && m_ActiveHint.HasValue)
                text = HintText(m_ActiveHint.Value, m_ActiveKey);
            else if (!busy && ApproachingHallStep())
                text = UiText.Get("opening.step", Key("Jump"));
            else if (!busy && m_MoveHintEnabled && !m_MoveHintDone)
                text = HintText(HintVerb.Move, "hint.move");
            TutorialText = text;
            if (m_Tutorial == null) return;
            m_Tutorial.EnableInClassList(TutorialVisibleClass, text.Length > 0);
            if (text.Length > 0) m_Tutorial.text = text;
        }

        // The front door of the shed can be reached again by jumping onto
        // Dais_S. On arrival the player faces away, so keep the view clear.
        bool ApproachingHallStep()
        {
            if (level == null || level.LevelId != LevelC1M02Autoplay.Id || !m_Graph ||
                !m_Graph.PlayerRoom || m_Graph.PlayerRoom.RoomId != "Room_HALL") return false;
            PlayerMotor player = m_Graph.Player;
            if (!player || !player.IsGrounded) return false;
            Transform hall = m_Graph.PlayerRoom.transform;
            Vector3 feet = hall.InverseTransformPoint(player.FeetPosition);
            return feet.y < .2f && Mathf.Abs(feet.x) < 2.1f && feet.z < -11.8f &&
                   Vector3.Dot(player.transform.forward, hall.forward) < -.65f;
        }

        Camera m_HintCamera;

        /// <summary>
        /// An uncut cut panel of the player's room is actually in view: within <see cref="CutHintRange"/>, within
        /// <see cref="CutHintAngle"/> of the view direction, seen from its inner side and not hidden by anything solid.
        /// (Playtest 2026-11-19: the cut hint used to fire on entering any room with a cut socket, e.g. chapter 4's 403,
        /// whose panel is out of sight; the user wants it only when a cuttable panel is seen.)
        /// </summary>
        public bool CutLineInView() =>
            DoorInView(id => m_Graph.Graph.Socket(id).Kind == SocketKind.Cut && !m_Graph.Graph.IsCut(id));

        bool DoorInView(Predicate<string> wanted)
        {
            if (m_Graph == null || m_Graph.PlayerRoom == null || input == null) return false;
            if (m_HintCamera == null) m_HintCamera = input.GetComponentInChildren<Camera>();
            if (m_HintCamera == null) return false;
            Vector3 eye = m_HintCamera.transform.position, forward = m_HintCamera.transform.forward;
            foreach (DoorOpening door in m_Graph.PlayerRoom.Doors)
            {
                if (!wanted(door.socketId)) continue;
                DoorFrame frame = m_Graph.PlayerRoom.GetDoorFrame(door.socketId);
                Vector3 to = frame.Center - eye;
                float distance = to.magnitude;
                if (distance > CutHintRange || distance < 1e-3f) continue;
                Vector3 dir = to / distance;
                if (Vector3.Dot(dir, frame.Normal) <= 0.05f) continue;                 // seen from inside the room
                if (Vector3.Angle(forward, dir) > CutHintAngle) continue;
                float clear = Vector3.Dot(to, frame.Normal) > 0f
                    ? distance * (1f - (frame.Thickness + 0.05f) / Mathf.Max(Vector3.Dot(to, frame.Normal), 1e-3f)) : 0f;
                if (clear > 0f && PoolWater.Raycast(eye, dir, out RaycastHit hit, clear)
                    && hit.collider.GetComponentInParent<PlayerMotor>() == null) continue;
                return true;
            }
            return false;
        }

        ChapterView m_ChapterCard;
        LevelCardView m_LevelCard;

        /// <summary>The chapter card or the level card is up: first-time hints that would overlap them wait.</summary>
        bool CardsShowing
        {
            get
            {
                // GameMenuView adds both at runtime, in its own Start.
                if (m_ChapterCard == null) m_ChapterCard = FindAnyObjectByType<ChapterView>();
                if (m_LevelCard == null) m_LevelCard = FindAnyObjectByType<LevelCardView>();
                return (m_ChapterCard != null && m_ChapterCard.IsShowing) || (m_LevelCard != null && m_LevelCard.IsShowing);
            }
        }

        const float MirrorHintRange = 12f;
        const float MirrorHintAngle = 30f;

        /// <summary>Ch5 §5 MirrorSpotted: a mirror crank is in view (range, cone, not hidden).</summary>
        public bool MirrorInView()
        {
            if (m_Mirrors == null || input == null) return false;
            if (m_HintCamera == null) m_HintCamera = input.GetComponentInChildren<Camera>();
            return m_Mirrors.AnyCrankInView(m_HintCamera, MirrorHintRange, MirrorHintAngle);
        }

        const float CutHintRange = 9f;
        const float CutHintAngle = 30f;

        string HintText(HintVerb verb, string key)
        {
            switch (verb)
            {
                case HintVerb.Move:
                    string look = input.ActiveScheme == PlayerInputController.GamepadScheme ? Key("Look") : UiText.Get("hint.mouse");
                    return UiText.Get("hint.move", Key("Move"), look);
                case HintVerb.Scan:
                    return UiText.Get(level != null && level.LevelId == "Level_01_Entry" ? "opening.scan" : key, Key("Scan"));
                case HintVerb.Rotate:
                    return UiText.Get(level != null && level.LevelId == "Level_02_Rotation" ? "opening.rotate" : key, Key("RotateMode"));
                case HintVerb.Connect:
                    return UiText.Get(level != null && level.LevelId == "Level_03_Connection" ? "opening.connect" : key, Key("ConnectMode"));
                case HintVerb.Fold: return UiText.Get(key, Key("FoldMode"));
                case HintVerb.Cut: return PaperLesson ? UiText.Get("hint.paper") : UiText.Get(key, Key("Interact"));
                case HintVerb.Mirror: return UiText.Get(key, Key("Interact"));
                case HintVerb.Figure: return UiText.Get(key);
                case HintVerb.Night: return UiText.Get(key);
                case HintVerb.Scale: return UiText.Get(key, Key("ScaleMode"));
                default: return "";
            }
        }

        readonly Dictionary<string, int> m_HintShows = new Dictionary<string, int>();

        /// <summary>How often the hint with this string key has been shown in this level (tests: "first time only").</summary>
        public int HintShowCount(string key) => key != null && m_HintShows.TryGetValue(key, out int n) ? n : 0;

        /// <summary>Shows every hint listed for <paramref name="trigger"/> (once per level; disabled verbs never).</summary>
        void Fire(HintTrigger trigger)
        {
            if (!m_Fired.Add(trigger)) return;
            foreach (LevelHint hint in m_Hints)
            {
                if (hint.Trigger != trigger || hint.Verb == HintVerb.Move) continue;
                if (hint.Verb != HintVerb.Mirror && hint.Verb != HintVerb.Figure && hint.Verb != HintVerb.Night
                    && !LevelInfo.IsAllowed(level, VerbOf(hint.Verb))) continue;
                m_ActiveHint = hint.Verb;
                m_ActiveKey = hint.Verb == HintVerb.Scan && trigger == HintTrigger.DoorSpotted ? "hint.scanSpotted"
                    : hint.Verb == HintVerb.Scan ? "hint.scan"
                    : hint.Verb == HintVerb.Rotate ? "hint.rotate" : hint.Verb == HintVerb.Fold ? "hint.fold"
                    : hint.Verb == HintVerb.Cut ? "hint.cut" : hint.Verb == HintVerb.Mirror ? "hint.mirrorCrank"
                    : hint.Verb == HintVerb.Figure ? "hint.figure"
                    : hint.Verb == HintVerb.Night ? "hint.night"
                    : hint.Verb == HintVerb.Scale ? "hint.scale"
                    : "hint.connect";
                m_ActiveUntil = Time.time + GameSettings.MessageDuration(hint.Verb == HintVerb.Scan ? ScanHintSeconds : VerbHintSeconds);
                m_HintShows[m_ActiveKey] = HintShowCount(m_ActiveKey) + 1;
                // A "door spotted" hint belongs to the window it was spotted from.
                m_ActiveClearsOnTraversal = trigger == HintTrigger.DoorSpotted;
            }
        }

        static PlayerVerb VerbOf(HintVerb verb) =>
            verb == HintVerb.Rotate ? PlayerVerb.Rotate : verb == HintVerb.Connect ? PlayerVerb.Connect
                : verb == HintVerb.Fold ? PlayerVerb.Fold : verb == HintVerb.Cut ? PlayerVerb.Cut
                : verb == HintVerb.Scale ? PlayerVerb.Scale : PlayerVerb.Scan;

        void ClearHint(HintVerb verb)
        {
            if (m_ActiveHint == verb) m_ActiveHint = null;
        }

        void OnSpotted(string socketId)
        {
            ShowToast(info: true, () => UiText.Get("toast.discovered", RoomGraphManager.ShortName(socketId)));
            // Re-fires each time for the default scan hint (the prototype showed it on every sighting).
            m_Fired.Remove(HintTrigger.DoorSpotted);
            Fire(HintTrigger.DoorSpotted);
            RoomGraphManager graph = connect != null ? connect.Graph : FindAnyObjectByType<RoomGraphManager>();
            DoorSocketInfo info = graph != null ? graph.Graph.Socket(socketId) : null;
            if (info != null && info.IsReconfigurable) Fire(HintTrigger.RedDoorSpotted);
            if (info != null && info.Kind == SocketKind.Fold) Fire(HintTrigger.FoldPanelSpotted);
        }

        void OnScan() => ClearHint(HintVerb.Scan);

        void OnTraversed(string source, string target, TraversalResult result)
        {
            if (m_ActiveClearsOnTraversal && m_ActiveHint.HasValue) m_ActiveHint = null;
            if (!m_Fired.Contains(HintTrigger.FirstTraversal)) m_TraversalPending = true;
        }

        void OnRotateModeChanged(RotateMode mode)
        {
            if (mode != RotateMode.Idle) ClearHint(HintVerb.Rotate);
        }

        void OnScaleModeChanged(RoomScaleMode mode)
        {
            if (mode != RoomScaleMode.Idle) ClearHint(HintVerb.Scale);
        }

        void OnScaleRejected(ScaleRejection rejection)
        {
            string key = ScaleRejectionKey(rejection);
            if (key != null) ShowRejection(key, () => UiText.Get(key), () => UiText.Get(key + ".more"));
        }

        /// <summary>The UiStrings key of a SCALE rejection (null = none).</summary>
        public static string ScaleRejectionKey(ScaleRejection rejection)
        {
            switch (rejection)
            {
                case ScaleRejection.NotScalable:
                case ScaleRejection.LevelNotAllowed:
                case ScaleRejection.NotInRoom: return "scale.reject.notScalable";
                case ScaleRejection.Airborne: return "scale.reject.airborne";
                case ScaleRejection.InDoorway: return "scale.reject.doorway";
                case ScaleRejection.PlayerBlocked: return "scale.reject.playerBlocked";
                case ScaleRejection.BoxBlocked: return "scale.reject.boxBlocked";
                case ScaleRejection.BoxHitsPlayer: return "scale.reject.boxHitsPlayer";
                case ScaleRejection.Locked: return "scale.reject.locked";
                default: return null;
            }
        }

        void OnConnectModeChanged(ConnectMode mode)
        {
            if (mode == ConnectMode.Idle) return;
            ClearHint(HintVerb.Connect);
        }

        /// <summary>Ch5 §2.1.2: hold progress of the figure being aligned (0 when none); the HUD draws it as a bar.</summary>
        public float AnamorphHoldProgress => m_Anamorph != null ? m_Anamorph.HoldProgress : 0f;

        void DrawCutProgress(MeshGenerationContext context)
        {
            float hold = AnamorphHoldProgress;
            if (hold > 0f) DrawAnamorphBar(context, hold);
            if (ResetHoldVisible && input != null) DrawResetRing(context, input.ResetHoldProgress);
            if (m_Cut == null || !m_Cut.IsHolding) return;
            var painter = context.painter2D;
            Vector2 center = m_CutRing.contentRect.center;
            painter.lineWidth = 3f;
            painter.strokeColor = NullSpacePalette.Navy;
            painter.BeginPath();
            painter.Arc(center, 20f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Stroke();
            painter.strokeColor = NullSpacePalette.Ivory;
            painter.BeginPath();
            painter.Arc(center, 20f, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * m_Cut.HoldProgress));
            painter.Stroke();
        }

        /// <summary>Reset key held: a Signal Red ring (wider than the cut ring) fills clockwise towards the reset.</summary>
        void DrawResetRing(MeshGenerationContext context, float progress)
        {
            var painter = context.painter2D;
            Vector2 center = m_CutRing.contentRect.center;
            painter.lineWidth = 3f;
            painter.strokeColor = new Color(NullSpacePalette.Navy.r, NullSpacePalette.Navy.g, NullSpacePalette.Navy.b, 0.8f);
            painter.BeginPath();
            painter.Arc(center, 22f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Stroke();
            painter.strokeColor = NullSpacePalette.SignalRed;
            painter.BeginPath();
            painter.Arc(center, 22f, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * Mathf.Clamp01(progress)));
            painter.Stroke();
        }

        /// <summary>
        /// Ch5 §2.1.2 read-out: a short bar under the crosshair fills while an anamorph figure's view is held, blinking
        /// (the paint flashes at the same time).
        /// </summary>
        void DrawAnamorphBar(MeshGenerationContext context, float progress)
        {
            var painter = context.painter2D;
            Vector2 center = m_CutRing.contentRect.center;
            float y = center.y + 19f, half = 18f;
            float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.Lerp(10f, 26f, progress)));
            painter.lineWidth = 4f;
            painter.strokeColor = new Color(NullSpacePalette.Navy.r, NullSpacePalette.Navy.g, NullSpacePalette.Navy.b, 0.8f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(center.x - half, y));
            painter.LineTo(new Vector2(center.x + half, y));
            painter.Stroke();
            Color lit = AnamorphFigure.ChalkLit;
            painter.strokeColor = new Color(lit.r, lit.g, lit.b, blink);
            painter.BeginPath();
            painter.MoveTo(new Vector2(center.x - half, y));
            painter.LineTo(new Vector2(center.x - half + 2f * half * Mathf.Clamp01(progress), y));
            painter.Stroke();
        }

        AnamorphSystem m_Anamorph;
        const float FigureHintRange = 10f;
        const float FigureHintAngle = 35f;

        /// <summary>Ch5 §5 FigureSpotted: a figure's paint is in view (range, cone, not hidden).</summary>
        public bool FigureInView()
        {
            if (m_Anamorph == null || input == null) return false;
            if (m_HintCamera == null) m_HintCamera = input.GetComponentInChildren<Camera>();
            return m_Anamorph.AnyFigureInView(m_HintCamera, FigureHintRange, FigureHintAngle);
        }

        void OnFigureReal(AnamorphFigure figure) => ClearHint(HintVerb.Figure);

        void OnCut(string a, string b) => ClearHint(HintVerb.Cut);

        void OnFoldModeChanged(FoldMode mode)
        {
            if (mode != FoldMode.Idle) ClearHint(HintVerb.Fold);
        }

        void OnFoldRejected(FoldRejection reason) => ShowToast(info: false, () => UiText.Get(FoldController.RejectionKey(reason)));

        void OnFolded(FoldResult result) => ShowToast(info: true, () => UiText.Get("toast.folded",
            RoomGraphManager.ShortName(result.Added.SourceSocketId), RoomGraphManager.ShortName(result.Added.TargetSocketId)));

        void OnVerbLocked(PlayerVerb verb)
        {
            LastLockedVerb = verb;
            m_LockUntil = Time.time + LockSeconds;
        }

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";

        void OnRejected(RotationRejection rejection)
        {
            string key = RejectionKey(rejection);
            if (key != null) ShowRejection(key, () => UiText.Get(key), () => UiText.Get(key + ".more"));
        }

        void OnConnectRejected(string key)
        {
            if (key == "connect.reject.noTargets" && level != null && level.LevelId == "Level_03_Connection")
            {
                ShowRejection(key, () => UiText.Get("opening.noTargets", Key("ConnectMode")),
                    () => UiText.Get("opening.noTargets.more", Key("ConnectMode")));
                return;
            }
            Func<string> more = null;
            if (key == ConnectController.FoldPanelKey || key == ConnectController.CutPanelKey)
            {
                // paper, not a door: name the verb that works on it (its key from the bindings)
                string verbKey = key == ConnectController.FoldPanelKey ? Key("FoldMode") : Key("Interact");
                ShowRejection(key, () => UiText.Get(key, verbKey), () => UiText.Get(key + ".more", verbKey));
                return;
            }
            if (key == ConnectController.RejectionKey(ConnectRejection.NotReconfigurable)) more = () => UiText.Get(key + ".more", RedDoorList());
            else if (key == "connect.reject.aimDoor" || key == "connect.reject.noTargets") more = () => UiText.Get(key + ".more");
            ShowRejection(key, () => UiText.Get(key), more);
        }

        /// <summary>The current room's red doors with where they are ("404-3 (ceiling)"), or "none" in this room.</summary>
        string RedDoorList()
        {
            if (connect == null) return "";
            var names = new List<string>();
            foreach (string id in connect.RedDoorsInRoom())
            {
                DoorCategory place = connect.PlaceOf(id);
                string name = RoomGraphManager.ShortName(id);
                names.Add(place == DoorCategory.Wall ? name : UiText.Get(place == DoorCategory.Ceiling ? "connect.place.ceiling" : "connect.place.floor", name));
            }
            return names.Count > 0 ? string.Join(UiText.Get("connect.listSeparator"), names) : UiText.Get("connect.redNone");
        }

        // Playtest 2026-11-18 (chapter 4): rejections were short toasts the player hit again and again (a fixed door 12
        // times, a blocked exit pushed into for a second). The same rejection again within RepeatWindow, as a new try or
        // held for HoldEscalate, shows the longer explanation for twice as long.
        const float RepeatWindow = 6f, NewAttemptGap = 0.3f, HoldEscalate = 1f;
        string m_RejectKey;
        float m_RejectLast = float.NegativeInfinity, m_RejectBurstStart;
        int m_RejectAttempts;

        /// <summary>The last rejection toast showed its longer explanation (tests).</summary>
        public bool RejectionExplained { get; private set; }

        void ShowRejection(string key, Func<string> render, Func<string> more)
        {
            float now = Time.time;
            if (key != m_RejectKey || now - m_RejectLast > RepeatWindow)
            {
                m_RejectKey = key;
                m_RejectAttempts = 0;
                m_RejectLast = float.NegativeInfinity;
            }
            if (now - m_RejectLast > NewAttemptGap)
            {
                m_RejectAttempts++;
                m_RejectBurstStart = now;
            }
            m_RejectLast = now;
            RejectionExplained = more != null && (m_RejectAttempts >= 2 || now - m_RejectBurstStart >= HoldEscalate);
            ShowToast(info: false, RejectionExplained ? more : render, RejectionExplained ? ToastSeconds * 2f : ToastSeconds);
        }

        MirrorSystem m_Mirrors;

        /// <summary>§3.1.4: the crank flashes red; the HUD says why.</summary>
        /// <summary>Zone_D_Night_MoonRelay §1.4: the fed mirror has no light; shown once per level load.</summary>
        void OnNoMoonHint() => ShowToast(info: true, () => UiText.Get("hint.c5.mirror_no_moon"), ToastSeconds * 2.5f);

        void OnMirrorRefused(MirrorController mirror, string at) => ShowToast(info: false, () => UiText.Get("mirror.refused"));

        void OnMirrorTurned(MirrorController mirror) => ClearHint(HintVerb.Mirror);

        void OnUndone()
        {
            bool reset = puzzle != null && puzzle.LastUndoKind is "reset" or "resetZone";
            ShowToast(info: true, () => UiText.Get(reset ? "hud.undo.reset" : "hud.undo.done"));
        }

        /// <summary>The reset key's hold ring and "Hold [key] to reset" prompt are showing (tests).</summary>
        public bool ResetHoldVisible { get; private set; }

        // Reset is undoable: say so right after it (only when it went onto the history, i.e. not "play again").
        void OnResetApplied()
        {
            if (puzzle != null && puzzle.LastResetUndoable)
                ShowToast(info: true, () => UiText.Get("hud.reset.done", Key("Undo")), ToastSeconds * 1.5f);
        }

        void OnZoneResetApplied(string zone)
        {
            if (puzzle != null && puzzle.LastResetUndoable)
                ShowToast(info: true, () => UiText.Get("hud.reset.doneZone", Key("Undo")), ToastSeconds * 1.5f);
        }
        void OnUndoRejected() => ShowToast(info: false, () => UiText.Get("hud.undo.none"));

        void OnConnected(ConnectResult result)
        {
            string a = RoomGraphManager.ShortName(result.Added.SourceSocketId);
            string b = RoomGraphManager.ShortName(result.Added.TargetSocketId);
            // Ch5 review I5: linked, but the membrane stays solid until both openings have the same size.
            bool sizeLocked = m_Graph != null && m_Graph.Graph.IsSizeLocked(result.Added.SourceSocketId);
            ShowToast(info: true, () =>
            {
                string sealedNote = result.NewlySealed.Count > 0
                    ? "   " + UiText.Get("toast.sealed",
                        string.Join(", ", result.NewlySealed.Select(RoomGraphManager.ShortName)))
                    : "";
                return UiText.Get(sizeLocked ? "toast.linkedSize" : "toast.linked", a, b) + sealedNote;
            }, sizeLocked ? ToastSeconds * 2f : ToastSeconds);
        }

        void OnBlocked(string socketId)
        {
            string key = traversal != null && traversal.LastBlockedByBox ? "toast.exitBlockedBox" : "toast.exitBlocked";
            string name = RoomGraphManager.ShortName(socketId);
            ShowRejection(key, () => UiText.Get(key, name), () => UiText.Get(key + ".more", name));
        }

        // Chapter 2: the player was stopped by a box-only door (ObjectOnly).
        void OnPassRefused(string socketId, PassBlock why) =>
            ShowToast(info: false, () => UiText.Get("toast.boxOnly", RoomGraphManager.ShortName(socketId)));

        // A red door revealed through glass is a remote target, not a local CONNECT source.
        void OnThroughGlass(string socketId) =>
            ShowToast(info: true, () => UiText.Get("toast.throughGlass", RoomGraphManager.ShortName(socketId)));

        // A floor hatch with a room right under it: it links and lets light through, but nobody drops through it.
        void OnLightOnlyHatch(string socketId) =>
            ShowToast(info: true, () => UiText.Get("toast.lightOnly", RoomGraphManager.ShortName(socketId)));

        void OnShojiNotice(string key) => ShowToast(info: false, () => UiText.Get(key));

        void OnCarryNotice(string key, object[] args) => ShowToast(info: false, () => UiText.Get(key, args));

        void OnEggFound(string id, string nameKey) =>
            ShowToast(info: true, () => UiText.Get("hud.egg.found", UiText.Get(nameKey)), ToastSeconds * 1.5f);

        void OnActExitHint()
        {
            ShowToast(info: true, () => UiText.Get("hud.side.unfinished"), ToastSeconds * 2.5f);
            m_ExitHintToast = true;
        }

        // The exit hint belongs to the act it was raised in: a new act takes it down (a later toast is left alone).
        void OnActChanged(string actId, string nameKey, bool switched)
        {
            if (m_ExitHintToast) m_ToastUntil = 0f;
            m_ExitHintToast = false;
        }

        void OnWaterHint(string key) => ShowToast(info: true, () => UiText.Get(key), ToastSeconds * 3f);

        void OnTrailBroken(string trailId, FootprintBreak reason) =>
            ShowToast(info: false, () => UiText.Get(reason == FootprintBreak.TooLong ? "toast.trailTooLong" : "toast.trailBroken"),
                ToastSeconds * 1.5f);

        bool m_ExitHintToast;

        void OnComfortChanged(RotationComfort comfort) =>
            ShowToast(info: true, () => UiText.Get("toast.rotation", UiText.Get("settings.comfort." + comfort)));

        void OnLanguageChanged()
        {
            RefreshSaveText();
            // The toast outlives most copy: re-render the live one so a mid-toast language switch retranslates it.
            if (Time.time < m_ToastUntil && m_ToastRender != null && m_ToastText != null)
                m_ToastText.text = m_ToastRender();
        }

        Func<string> m_ToastRender;

        // Ch5 night: the first nightfall shows the NightFall hints; each lit star a toast with its zone and the zones
        // still dark (a star without a named zone: just "Night star n / total").
        void OnNightFell() => Fire(HintTrigger.NightFall);

        void OnNightStar(string id, int count, int total) =>
            ShowToast(info: true, () => StarText(id, count, total), ToastSeconds * 2f);

        string StarText(string id, int count, int total)
        {
            NightDirector night = NightDirector.Active;
            string zone = night != null ? night.Layout.NightStar(id)?.zone : null;
            if (m_ZoneNames == null || string.IsNullOrEmpty(zone)) return UiText.Get("night.star", count, total);
            string name = m_ZoneNames.ZoneName(zone);
            if (name == zone) return UiText.Get("night.star", count, total); // a zone without a name: no bare id
            string dark = string.Join(UiText.Get("scanner.separator"), night.Layout.nightStars
                .Where(s => !night.Stars.Contains(s.id)).Select(s => m_ZoneNames.ZoneName(s.zone)));
            return dark.Length > 0 ? UiText.Get("night.star.named", count, total, name, dark)
                : UiText.Get("night.star.last", count, total, name);
        }

        // Rule C kept the crypt door a day door: say how many wings it still waits for.
        void OnNightRefused(int missing, int total) =>
            ShowToast(info: true, () => UiText.Get("night.refused", missing, total));

        // Ch5 rule C at the night door (user 2026-11-29): near the crypt door by day, which wings are still unlit (or that
        // all are and the way into the night is down and back up); the moment the last lock latches, the same.
        void OnNightLocksApproached(IReadOnlyList<string> missing) =>
            ShowToast(info: true, () => NightLocksText(missing), ToastSeconds * 2f);

        void OnNightLocksAllLit() => ShowToast(info: true, () => UiText.Get("night.locks.ready"), ToastSeconds * 2f);

        string NightLocksText(IReadOnlyList<string> missing)
        {
            if (missing == null || missing.Count == 0) return UiText.Get("night.locks.ready");
            NightLockMarkers markers = NightLockMarkers.Active;
            var names = new List<string>();
            foreach (string id in missing)
            {
                string zone = markers != null ? markers.ZoneOfLock(id) : "";
                names.Add(m_ZoneNames != null && !string.IsNullOrEmpty(zone) ? m_ZoneNames.ZoneName(zone) : id);
            }
            return UiText.Get("night.locks.status", string.Join(UiText.Get("scanner.separator"), names));
        }

        void OnReturnedToExplore(string checkpointId) =>
            ShowToast(info: true, () => UiText.Get(m_Graph?.Layout?.levelId == "Level_C4_School"
                ? "toast.returnedToHall.school" : "toast.returnedToHall"), ToastSeconds * 2f);

        public void ShowInfoToast(Func<string> render, float seconds = ToastSeconds) => ShowToast(true, render, seconds);

        void ShowToast(bool info, Func<string> render, float seconds = ToastSeconds)
        {
            if (m_ToastText == null) return;
            m_ExitHintToast = false;
            m_ToastRender = render;
            m_ToastText.text = render();
            m_Toast.EnableInClassList(ToastInfoClass, info);
            m_ToastUntil = Time.time + GameSettings.MessageDuration(seconds);
        }

        public static string RejectionText(RotationRejection rejection)
        {
            string key = RejectionKey(rejection);
            return key != null ? UiText.Get(key) : null;
        }

        static string RejectionKey(RotationRejection rejection)
        {
            switch (rejection)
            {
                case RotationRejection.OutsideSafetyBand: return "rotate.reject.safetyBand";
                case RotationRejection.InDoorway: return "rotate.reject.doorway";
                case RotationRejection.TargetPoseBlocked: return "rotate.reject.blocked";
                case RotationRejection.ObjectBlocked: return "rotate.reject.objectBlocked";
                case RotationRejection.BodySliding: return "rotate.reject.sliding";
                case RotationRejection.PlayerSliding: return "rotate.reject.playerSliding";
                case RotationRejection.PlatformMoving: return "rotate.reject.platformMoving";
                case RotationRejection.NotRotatable:
                case RotationRejection.OccupantOutsideRoom: return "rotate.reject.notRotatable";
                default: return null;
            }
        }
    }
}
