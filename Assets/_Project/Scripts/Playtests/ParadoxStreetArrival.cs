using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Playtests
{
    public sealed class ParadoxStreetArrival : MonoBehaviour
    {
        // A single sluice wheel can be seen from the court steps and the upper canal.
        public static readonly Vector3 HeadgateWheel = new Vector3(-8.6f,9.24f,-10.44f);
        [SerializeField] PlayerMotor player;
        [SerializeField] GoalZone summit;
        [SerializeField] UIDocument menu;
        [SerializeField] TextAsset routeAsset;
        public ParadoxWalkRoute Route => JsonUtility.FromJson<ParadoxWalkRoute>(routeAsset.text);
        OperaSanctuaryProgress progress;
        ParadoxWalkRoute route;
        int nextLanding;
        SanctuaryCurtain curtain;
        public bool CurtainOpen => curtain == null || curtain.IsOpen;
        public bool TryPullCurtain() => curtain?.TryPull() == true;

        VisualElement pauseLayer, summitLayer;
        Button explore, mainMenu, garden;
        float remainingFade;
        float revealAt;
        bool atEnding;
        AudioSource street, cistern;
        readonly System.Collections.Generic.List<Material> streetMaterials = new();

        public bool ReachedSummit { get; private set; }
        public bool ChoicesVisible => atEnding && summitLayer.ClassListContains("menu-layer--visible");

        public void Configure(PlayerMotor motor, GoalZone goal, UIDocument document, TextAsset walkRoute)
        {
            player = motor;
            summit = goal;
            menu = document;
            routeAsset = walkRoute;
        }

        // Transient direction on the far side of 113, in the street set's coordinates.
        // Do not put it in the checkpoint: Continue / Respawn use the authored heading.
        static Vector3? incoming;
        Vector3? fromStage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearView() { incoming = null; s_Timing = s_NoMasonry = null; }

        internal static void CarryView(PlayerMotor motor)
        {
            var camera = motor.GetComponentInChildren<PlayerCamera>();
            incoming = new Vector3(Mathf.Clamp(motor.FeetPosition.x,-.75f,.75f),
                Vector3.SignedAngle(Vector3.forward,motor.transform.forward,Vector3.up),camera.Pitch);
        }

        // V12 step 02: sectioned timings of the night-street arrival, only with -frametimes.
        // One [V12Opera] line per section; nothing per object or per frame.
        static bool? s_Timing, s_NoMasonry;
        static bool Timing => s_Timing ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-frametimes") >= 0;
        static bool NoMasonry => s_NoMasonry ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v12operaNoMasonry") >= 0;
        System.Diagnostics.Stopwatch timer;
        double startEnd;
        int startFrame;
        readonly System.Text.StringBuilder cameraLog = new();
        double cameraBegin;
        int cameraCount, framePhase; // 0 off, 1 waiting for the main camera, 2 main camera done, 3 reported
        double mainEnd, frameEnd;

        static double Now => System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        public NullSpace.Rendering.SanctuaryTerraces Terraces { get; private set; }

        void Awake()
        {
            var watch = Timing ? System.Diagnostics.Stopwatch.StartNew() : null;
            bool crossing = LevelFlow.TakePendingFadeIn();
            remainingFade = crossing ? LevelFlow.FadeInSeconds : 0f;
            if (crossing) fromStage = incoming;
            incoming = null;
            // V26: canyon, terraces and aqueduct around the water court (V20 study7, adopted).
            if (gameObject.scene.name == NullSpace.Rendering.SanctuaryTerraces.CampaignScene)
                Terraces = NullSpace.Rendering.SanctuaryTerraces.Install(gameObject.scene);
            if (watch != null)
                Debug.Log($"[V12Opera] awake frame={Time.frameCount} crossing={crossing} ms={watch.Elapsed.TotalMilliseconds:F2}");
        }

        internal void ReceiveCart(AudioSource loop)
        {
            street = loop;
            loop.transform.SetParent(transform, true);
            loop.transform.position = CartPosition;
            loop.maxDistance = 19f;
        }

        static readonly Vector3 CartPosition = new Vector3(3.3f,1.3f,27.6f);

        void Start()
        {
            timer = Timing ? System.Diagnostics.Stopwatch.StartNew() : null;
            double progressMs = 0, audioMs = 0, teleportMs = 0, lightMs = 0;
#if NULLSPACE_OPERA_REVIEW
            if (OperaReviewProgress.Tracking) gameObject.AddComponent<OperaReviewLandings>().Begin(player);
#else
            progress = OperaSanctuaryProgress.Load();
            // A standalone chapter rehearsal has its own profile. Raw scene previews stay read-only.
            if (progress == null && !Application.isEditor && GameProgress.FilePathOverride != null &&
                LevelCommandLine.Find(System.Environment.GetCommandLineArgs()) == OperaSanctuaryProgress.Street)
            {
                OperaSanctuaryProgress.StartSanctuary();
                progress = OperaSanctuaryProgress.Load();
            }
            if (progress != null)
            {
                progress.Resume();
                route = Route;
                int landing = System.Array.IndexOf(route.names, progress.landing);
                if (landing >= 0 && landing + 1 < route.main.Length)
                {
                    Vector3 feet = route.main[landing] + Vector3.up * .03f;
                    var heading = Quaternion.LookRotation(Vector3.ProjectOnPlane(route.main[landing+1] - feet, Vector3.up));
                    player.Teleport(feet, heading);
                    player.GetComponent<PlayerRespawn>().SetSpawn(feet, heading);
                    nextLanding = landing + 1;
                }
                else if (string.IsNullOrEmpty(progress.landing))
                {
                    var heading = Quaternion.Euler(0, 180, 0);
                    player.Teleport(SanctuaryCurtain.Entrance, heading);
                    player.GetComponent<PlayerRespawn>().SetSpawn(SanctuaryCurtain.Entrance, heading);
                }
                ReachedSummit = progress.Finished;
                if (ReachedSummit) progress.Complete();
            }
#endif
            if (timer != null) progressMs = timer.Elapsed.TotalMilliseconds;
#if !NULLSPACE_OPERA_REVIEW || NULLSPACE_OPERA_BACKSTAGE
            if (!street) street = OperaChangeoverAudio.NightStreet(transform, CartPosition, 19f);
            AudioBus.Register(street, AudioBusId.Ambient, .86f);
            if (!street.isPlaying) OperaChangeoverAudio.PlayStreet(street);
            cistern = OperaChangeoverAudio.Emitter(transform, "Cistern inlet", SoundBank.Pick(SoundId.OnsenWater),
                new Vector3(-30.1f,-4.4f,5.3f), 24f);
            AudioBus.Register(cistern, AudioBusId.Ambient, .70f);
            cistern.Play();
#endif
            if (timer != null) audioMs = timer.Elapsed.TotalMilliseconds - progressMs;
            if (fromStage is Vector3 view && (progress == null || string.IsNullOrEmpty(progress.landing)))
            {
                Vector3 feet = player.FeetPosition - Vector3.right * view.x;
                player.Teleport(feet, Quaternion.Euler(0,180f + view.y,0));
                player.GetComponentInChildren<PlayerCamera>().SetPitch(view.z);
            }
            if (timer != null) teleportMs = timer.Elapsed.TotalMilliseconds - progressMs - audioMs;
            var lightStats = timer != null ? new OperaStreetLight.Stats() : null;
            if (NoMasonry) Debug.LogWarning("[V12Opera] -v12operaNoMasonry: diagnostic run, stone keeps URP/Lit (picture differs)");
            // The scene's own lighting settings are applied after Awake when it loads as the active scene.
            if (Terraces) RenderSettings.skybox = Terraces.Sky;
            var pavement = OperaStreetLight.Apply(gameObject.scene, streetMaterials, lightStats, !NoMasonry);
            gameObject.AddComponent<V12AmbientFx>(); // V12 step 06: lamp dust + fall mist (-nov12fx / -nov12dust / -nov12mist)
            if (timer != null) lightMs = timer.Elapsed.TotalMilliseconds - progressMs - audioMs - teleportMs;
            eye = player.GetComponentInChildren<PlayerCamera>().ViewCamera;
            // Cinematic v2 colour script (lights, sky, fog, grade only). -sanctuaryLook off keeps the old look.
            if (gameObject.scene.name == NullSpace.Rendering.SanctuaryTerraces.CampaignScene)
            {
                if (NullSpace.Rendering.SanctuaryLook.Install(gameObject.scene, eye.transform, Terraces))
                    NullSpace.Rendering.SanctuaryCourtWall.Install(gameObject.scene);   // approved v2 mouldings
                NullSpace.Rendering.SanctuaryGraybox.Install(gameObject.scene);   // review proxies, off by default
#if !NULLSPACE_OPERA_REVIEW
                SanctuaryGuards.Install(gameObject.scene, player);
                SanctuarySides.Install(gameObject.scene, player, eye.transform, menu.rootVisualElement);   // C7_Sanctuary_Sides_Plan_v0.1
#endif
            }
            cameraData = eye.GetUniversalAdditionalCameraData();
            MatchOcclusionResolution();
            var root = menu.rootVisualElement;
            if (progress != null)
            {
                curtain = new SanctuaryCurtain(player, root, progress.opened);
                if (pavement && !progress.opened) curtain.LimitReflection(pavement);
            }
            pauseLayer = root.Q("pause-layer");
            summitLayer = root.Q("summit");
            explore = root.Q<Button>("summit-explore");
            mainMenu = root.Q<Button>("summit-menu");
            explore.clicked += GamePause.Resume;
            mainMenu.clicked += LevelFlow.LoadMainMenu;
            garden = root.Q<Button>("summit-garden");
            garden.clicked += EnterGarden;
            UiSounds.Attach(garden);
            UiSounds.Attach(explore);
            UiSounds.Attach(mainMenu);
            ApplyTexts();
            UiText.LanguageChanged += ApplyTexts;
            GamePause.Changed += OnPauseChanged;
            if (timer != null)
            {
                double total = timer.Elapsed.TotalMilliseconds;
                Debug.Log($"[V12Opera] start frame={Time.frameCount} ms={total:F2} progressMs={progressMs:F2} audioMs={audioMs:F2} " +
                          $"teleportMs={teleportMs:F2} applyMs={lightMs:F2} uiMs={total - progressMs - audioMs - teleportMs - lightMs:F2} " +
                          $"materials={streetMaterials.Count}");
                Debug.Log($"[V12Opera] apply frame={Time.frameCount} {lightStats}");
                startEnd = Now;
                startFrame = Time.frameCount;
                framePhase = 1;
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCamera;
                StartCoroutine(MarkFrameEnd());
            }
        }

        // Every camera that renders between the end of Start and the end of the first
        // frame of the player camera: planar-mirror captures, then the eye.
        void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext _, Camera camera)
        {
            if (framePhase != 1) return;
            cameraBegin = Now;
            if (cameraCount == 0)
                cameraLog.Append($" startToFirstCameraMs={cameraBegin - startEnd:F1} firstCameraFrame={Time.frameCount}");
        }

        void OnEndCamera(UnityEngine.Rendering.ScriptableRenderContext _, Camera camera)
        {
            if (framePhase != 1 || camera == null) return;
            double now = Now;
            bool main = camera.targetTexture == null && camera.cameraType == CameraType.Game && camera.CompareTag("MainCamera");
            if (cameraCount++ < 12)
                cameraLog.Append($" cam{cameraCount}={camera.name.Replace(' ', '_')}:{now - cameraBegin:F1}ms@f{Time.frameCount}");
            if (!main) return;
            mainEnd = now;
            framePhase = 2;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        System.Collections.IEnumerator MarkFrameEnd()
        {
            var end = new WaitForEndOfFrame();
            while (framePhase == 1) yield return end;
            // Resumed after all rendering of the frame in which the eye camera rendered.
            if (framePhase == 2) frameEnd = Now;
        }

        // Reported on the next Update, so the gap after rendering (present, GPU wait,
        // driver pipeline compilation) is part of the same line.
        void ReportFirstFrame()
        {
            framePhase = 3;
            double now = Now;
            string mirrors = "";
            foreach (var mirror in FindObjectsByType<NullSpace.Rendering.PlanarMirror>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mirror.gameObject.scene == gameObject.scene)
                    mirrors += $" mirror={mirror.name.Replace(' ', '_')}:n{mirror.RenderCount}:{mirror.LastRenderMs:F1}ms";
            Debug.Log($"[V12Opera] firstFrame startFrame={startFrame} frame={Time.frameCount} cameras={cameraCount}{cameraLog} " +
                      $"startToMainEndMs={mainEnd - startEnd:F1} mainEndToFrameEndMs={frameEnd - mainEnd:F1} " +
                      $"frameEndToNextUpdateMs={now - frameEnd:F1} unscaledDtMs={Time.unscaledDeltaTime * 1000f:F1}{mirrors}");
        }

        public void EnterGarden()
        {
            if (ChoicesVisible && progress != null && progress.Finished) LevelFlow.EnterGarden();
        }

        void ApplyTexts()
        {
            curtain?.Refresh();
            summitLayer.Q<Label>("summit-title").text = UiText.Get("sanctuary.summit");
            explore.text = UiText.Get("sanctuary.explore");
            garden.text = UiText.Get("c8.enter");
            mainMenu.text = UiText.Get("pause.mainMenu");
        }

        Camera eye;
        UniversalAdditionalCameraData cameraData;
        bool downsample;

        // Renderer 1 in SanctuaryPipeline changes only SSAO sampling. Keep native
        // color, text and silhouette resolution, including after a window resize.
        void MatchOcclusionResolution()
        {
            bool large = eye.pixelWidth * eye.pixelHeight > 2560 * 1440;
            if (large == downsample) return;
            downsample = large;
            cameraData.SetRenderer(large ? 1 : -1);
        }

        void Update()
        {
            if (framePhase == 2 && frameEnd > 0) ReportFirstFrame();
            MatchOcclusionResolution();
            // Scene activation can take longer than the entire fade. That time was
            // spent behind black, not displaying the street. Never skip its reveal.
            remainingFade = Mathf.Max(0f, remainingFade - Mathf.Min(GameClock.UnscaledDeltaTime, .05f));
            if (progress != null && !ReachedSummit && !GamePause.IsPaused)
            {
                progress.seconds += Time.deltaTime;
                if (CurtainOpen && player.IsGrounded) SaveLanding();
            }
            if (CurtainOpen && !ReachedSummit && !GamePause.IsPaused && summit.Contains(player.FeetPosition))
            {
                ReachedSummit = true;
                progress?.Complete();
                atEnding = true;
                revealAt = GameClock.UnscaledTime + 2f;
                pauseLayer.style.display = DisplayStyle.None;
                SoundPlayer.Play2D(SoundId.MonumentTubularBell, .55f, .78f);
                Debug.Log($"[Opera] summit bell frame={Time.frameCount}");
                GamePause.Pause();
            }
            if (atEnding && !ChoicesVisible && GameClock.UnscaledTime >= revealAt)
            {
                garden.style.display = progress != null && progress.Finished &&
                    GameProgress.Current.IsLevelUnlocked(C8Trial.LevelId) &&
                    Application.CanStreamedLevelBeLoaded(C8Trial.LevelId) ? DisplayStyle.Flex : DisplayStyle.None;
                summitLayer.AddToClassList("menu-layer--visible");
                explore.Focus();
            }
        }

        void LateUpdate()
        {
            if (Terraces) Terraces.UpdateServiceVisibility(eye);
            if (CurtainOpen) return;
            curtain.Tick();
            if (!CurtainOpen) return;
            progress.opened = true;
            progress.Save();
        }

        void SaveLanding()
        {
            for (int i = nextLanding; i < route.main.Length; i++)
            {
                if (!OperaReviewLandings.IsStop(route.names[i]) || (player.FeetPosition - route.main[i]).sqrMagnitude > 2.25f) continue;
                progress.landing = route.names[i];
                progress.Save();
                // Falling out comes back here, not to the street (playtest 2026-12-20).
                if (i + 1 < route.main.Length)
                    player.GetComponent<PlayerRespawn>().SetSpawn(route.main[i] + Vector3.up * .03f,
                        Quaternion.LookRotation(Vector3.ProjectOnPlane(route.main[i + 1] - route.main[i], Vector3.up)));
                nextLanding = i + 1;
                break;
            }
        }

        void OnPauseChanged(bool paused)
        {
            if (paused && !atEnding)
                pauseLayer.schedule.Execute(() => pauseLayer.Q<Button>("pause-resume").Focus());
            if (paused || !atEnding) return;
            atEnding = false;
            summitLayer.RemoveFromClassList("menu-layer--visible");
            pauseLayer.style.display = StyleKeyword.Null;
        }

        void OnDestroy()
        {
            if (framePhase == 1)
            {
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCamera;
            }
            curtain?.Dispose();
            foreach (Material material in streetMaterials)
                if (material) Destroy(material);
            streetMaterials.Clear();
            if (street) AudioBus.Unregister(street);
            if (cistern) AudioBus.Unregister(cistern);
            UiText.LanguageChanged -= ApplyTexts;
            GamePause.Changed -= OnPauseChanged;
            if (garden != null) garden.clicked -= EnterGarden;
            if (explore != null) explore.clicked -= GamePause.Resume;
            if (mainMenu != null) mainMenu.clicked -= LevelFlow.LoadMainMenu;
        }

        void OnGUI()
        {
            if (remainingFade <= 0f || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color tint = GUI.color;
            GUI.depth = -1000;
            GUI.color = new Color(0f, 0f, 0f, remainingFade / LevelFlow.FadeInSeconds);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.depth = depth;
        }
    }
}
