using System;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Playtests
{
    // Each immutable selection identifies one source, frame width and orientation.
    // The layout fingerprint pins their geometry and transform to this version.
    public sealed partial class C8Trial : MonoBehaviour
    {
        public string layout;
        public Collider platform, cliff;
        public Collider lakeBank, island, terrace, upper, hall, nightPath, nightCourt;
        public Collider outside, high, longWalk, rear;
        bool Garden => yard.Garden;
        bool Lake => yard.Lake;
        bool Mountain => yard.tunnel;
        string Goal => Garden ? "c8.tower" : Lake ? "c8.lake" : Mountain ? "c8.mountain" : "c8.goal";
        public enum Zone { Near = 1, Far, Platform, Exit, Cliff, LakeBank, Island, Terrace, Upper, Hall, NightCourt, Outside, High, Study, Passage, Rear, Tower }

        [Serializable]
        struct Snapshot
        {
            public string layout, run;
            public Zone zone;
            public Piece a, lastA, b, lastB, c, lastC, d, lastD, e, lastE, f, lastF, g, lastG, h, lastH;
            public bool open, aligned, english;
            public bool reached;

            static bool ValidWindow(Piece current, Piece last) =>
                (last is Piece.None or Piece.Bridge or Piece.Stairs) && (current == Piece.None || current == last);

            static bool Crop(Piece current, Piece last, bool leaf) =>
                (last is Piece.None or Piece.Stone or Piece.Passage || (leaf && last == Piece.Leaf)) &&
                (current == Piece.None || current == last);

            static bool Water(Piece current, Piece last, Piece lo, Piece hi) =>
                (current == Piece.None || current == last) &&
                (last == Piece.None || (last >= lo && last <= hi));

            public bool Valid(string version, bool mountain, bool lake, bool garden) =>
                (string.IsNullOrEmpty(run) || Guid.TryParseExact(run,"N",out _)) &&
                layout == version && !string.IsNullOrEmpty(version) &&
                (zone is Zone.Near or Zone.Far or Zone.Platform or Zone.Exit || (mountain && zone == Zone.Cliff) ||
                    (lake && zone >= Zone.LakeBank && zone <= Zone.NightCourt) ||
                    (garden && zone >= Zone.Outside && zone <= Zone.Tower)) &&
                (garden ? Water(h,lastH,Piece.Single,Piece.Garden) && (!aligned || open) &&
                    (lastH!=Piece.Garden || open) && (zone!=Zone.Tower || reached) :
                    h==Piece.None && lastH==Piece.None && !open && !aligned) &&
                (lake ? ValidWindow(e,lastE) && Water(f,lastF,Piece.DayBack,Piece.Night) &&
                    Water(g,lastG,Piece.Pavilion,Piece.Pavilion) &&
                    (zone != Zone.Hall || g == Piece.None) :
                    e == Piece.None && lastE == Piece.None && f == Piece.None && lastF == Piece.None &&
                    g == Piece.None && lastG == Piece.None) &&
                ValidWindow(a,lastA) && ValidWindow(b,lastB) &&
                (mountain ? Crop(c,lastC,false) && Crop(d,lastD,true) :
                    (zone != Zone.Exit || (reached && a == Piece.None)) &&
                    c == Piece.None && lastC == Piece.None && d == Piece.None && lastD == Piece.None);

            public bool Same(Snapshot other) => zone == other.zone && reached == other.reached &&
                a == other.a && lastA == other.lastA && b == other.b && lastB == other.lastB &&
                c == other.c && lastC == other.lastC && d == other.d && lastD == other.lastD &&
                e == other.e && lastE == other.lastE && f == other.f && lastF == other.lastF &&
                g == other.g && lastG == other.lastG &&
                h==other.h && lastH==other.lastH && open==other.open && aligned==other.aligned && english==other.english;
        }

#if UNITY_EDITOR
        public static string TestPath;
        public static bool TestMenu;
#endif
        public string SavePath { get; private set; }
        public Zone SafeZone { get; private set; }
        public bool SaveFailed { get; private set; }
        C8Courtyard yard;
        PlayerInputController input;
        Snapshot saved;
        bool ready, summitLogged;
        float noticeUntil, retryAfter;
        string notice, journal;
        public string RunId { get; private set; }
        Snapshot? pending;
        bool welcome, confirming, record;
        float started;
        bool ownsLanguage;
        C8Window framing;
        Piece selection;
        C8ReturnPanel aimed;

        public void Initialize(C8Courtyard court)
        {
            yard = court;
            campaign = court.window.input.Level.LevelId == LevelId;
            profiles = court.window.input.Level.LevelId == ArtTrialId;
            ownsLanguage = !campaign && !UiText.LanguageInMemory;
            if (ownsLanguage) UiText.UseInMemoryLanguage(UiLanguage.Chinese);
            input = yard.window.input;
            if (yard.firstPlay) SetupFeedback();
            SetupPause();
            input.LocalResetRequested += Restart;
            if (campaign)
            {
                OpenCampaign();
                return;
            }
            if (profiles)
            {
                OpenProfiles();
                return;
            }
            SavePath = Path.Combine(Application.persistentDataPath, yard.firstPlay ? "C8-P4.json" : Garden ? "C8-P3.json" : Lake ? "C8-P2.json" : Mountain ? "C8-P1.json" : "C8-P0c.json");
#if UNITY_EDITOR
            SavePath = TestPath ?? Path.Combine(Application.persistentDataPath, yard.firstPlay ? "C8-P4-editor.json" : Garden ? "C8-P3-editor.json" : Lake ? "C8-P2-editor.json" : Mountain ? "C8-P1-editor.json" : "C8-P0c-editor.json");
#endif
#if C8_TRIAL_CAPTURE
            StartCapture();
#endif
            if (Lake) Apply(LakeStart());
            else SafeZone = Zone.Near;
            saved = Current();
            ready = true;
            Debug.Log($"[C8 trial] path={SavePath}");
            record = !Application.isEditor;
            bool showMenu = true;
#if UNITY_EDITOR
            showMenu = TestPath == null || TestMenu;
            record = TestMenu;
#elif C8_TRIAL_CAPTURE
            showMenu = profileMenu;
#endif
            try
            {
                var path = SafeFile.ReadablePath(SavePath);
                if (path != null)
                {
                    var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
                    if (!snapshot.Valid(layout,Mountain,Lake,Garden)) throw new InvalidDataException("Layout or window state mismatch");
                    pending = snapshot;
                    if (yard.firstPlay) UiText.Language=snapshot.english ? UiLanguage.English : UiLanguage.Chinese;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[C8 trial] Load failed: " + e.Message);
                Notify("c8.invalid",4);
            }
            GamePause.Changed += PauseChanged;
            if (showMenu)
            {
                welcome = true;
                GamePause.BackHandler = Back;
                GamePause.SubScreenOpen = InWelcome;
                GamePause.Pause();
            }
            else if (pending.HasValue) Continue();
            else BeginLog("start");
        }

        bool InWelcome() => welcome;
        bool Back()
        {
            if (!welcome && !confirming) return false;
            confirming = false;
            return true;
        }

        void PauseChanged(bool paused)
        {
            if (paused && breeze) breeze.volume=stream.volume=falls.volume=0;
            if (yard.firstPlay) ClearHelp();
            if (!welcome) LogEvent(paused ? "pause" : "play");
            confirming = false;
            if (!paused) shade.style.display = DisplayStyle.None;
        }

        void BeginLog(string action)
        {
            if (string.IsNullOrEmpty(RunId)) RunId = Guid.NewGuid().ToString("N");
            started = Time.timeSinceLevelLoad;
            wallStart=Time.realtimeSinceStartupAsDouble;
            if (yard.firstPlay)
            {
                summitLogged = yard.Reached;
                ResetFeedback();
            }
            if (!record) return;
            journal = Path.Combine(Path.GetDirectoryName(SavePath),
                $"trial-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{RunId}.tsv");
            LogEvent(action);
        }

        void Continue()
        {
            if (welcome || pending.HasValue)
            {
                if (!pending.HasValue) return;
                saved = pending.Value;
                RunId = saved.run;
                if (profiles) UiText.Language = saved.english ? UiLanguage.English : UiLanguage.Chinese;
                Apply(saved);
                BeginLog("resume");
                if (string.IsNullOrEmpty(saved.run)) Flush(true);
                pending = null;
                Notify("c8.restored",2);
                Debug.Log($"[C8 trial] restored {JsonUtility.ToJson(saved)}");
            }
            GamePause.Resume();
            welcome = false;
        }

        void NewTrial()
        {
            if (profiles && !welcome)
            {
                SwitchPlayer();
                return;
            }
            if (!profiles && !confirming && (pending.HasValue || !welcome))
            {
                confirming = true;
                return;
            }
            if (yard.firstPlay && !welcome)
            {
                ClearHelp();
                LogEvent("abandon");
            }
            pending = null;
            RunId = null;
            if (profiles)
            {
                RunId = Guid.NewGuid().ToString("N");
                SavePath = Path.Combine(profileFolder, RunId + ".json");
            }
            if (campaign) ResetRun();
            Apply(Lake ? LakeStart() : new Snapshot { layout = layout, zone = Zone.Near });
            BeginLog("start");
            Notify(Goal,5);
            Flush(true);
            GamePause.Resume();
            welcome = false;
        }

        Snapshot LakeStart() => Garden ? new Snapshot { layout=layout, zone=Zone.Outside } : new Snapshot {
            layout = layout, zone = Zone.LakeBank,
            a = Piece.Bridge, lastA = Piece.Bridge, b = Piece.Stairs, lastB = Piece.Stairs,
            c = Piece.Passage, lastC = Piece.Passage, d = Piece.Leaf, lastD = Piece.Leaf
        };

        Snapshot Current() => new Snapshot {
            layout = layout, run = RunId, zone = SafeZone, reached = yard.Reached,
            a = yard.window.Current, lastA = yard.window.LastBorrowed,
            b = yard.secondWindow.Current, lastB = yard.secondWindow.LastBorrowed,
            c = Mountain ? yard.tunnel.Current : Piece.None, lastC = Mountain ? yard.tunnel.LastBorrowed : Piece.None,
            d = Mountain ? yard.leaf.Current : Piece.None, lastD = Mountain ? yard.leaf.LastBorrowed : Piece.None,
            e = Lake ? yard.crossing.Current : Piece.None, lastE = Lake ? yard.crossing.LastBorrowed : Piece.None,
            f = Lake ? yard.moon.Current : Piece.None, lastF = Lake ? yard.moon.LastBorrowed : Piece.None,
            g = Lake ? yard.pavilion.Current : Piece.None, lastG = Lake ? yard.pavilion.LastBorrowed : Piece.None,
            h = Garden ? yard.model.Current : Piece.None, lastH = Garden ? yard.model.LastBorrowed : Piece.None,
            open = Garden && yard.model.axis.Open, aligned = Garden && yard.model.axis.Aligned,
            english = yard.firstPlay && UiText.Language==UiLanguage.English
        };

        void Apply(Snapshot state)
        {
            yard.window.RestoreSnapshot(state.a,state.lastA);
            yard.secondWindow.RestoreSnapshot(state.b,state.lastB);
            if (Mountain)
            {
                yard.tunnel.RestoreSnapshot(state.c,state.lastC);
                yard.leaf.RestoreSnapshot(state.d,state.lastD);
            }
            if (Lake)
            {
                yard.crossing.RestoreSnapshot(state.e,state.lastE);
                yard.moon.RestoreSnapshot(state.f,state.lastF);
                yard.pavilion.RestoreSnapshot(state.g,state.lastG);
            }
            if (Garden)
            {
                yard.model.axis.Set(state.open,state.aligned);
                yard.model.RestoreSnapshot(state.h,state.lastH);
            }
            yard.RestoreArrival(state.reached);
            SafeZone = state.zone;
            input.Motor.ClearInput();
            Place(SafeZone);
            input.Respawn.Respawn();
            input.PlayerCamera.SetPitch(0);
            input.Interaction.RefreshTarget();
        }

        void Place(Zone zone)
        {
            // Only fixed points, clear of both possible solids. Never resume on borrowed support.
            Vector3 feet = zone switch {
                Zone.Outside => new Vector3(-11,.02f,0),
                Zone.High => new Vector3(6,8.02f,18.25f),
                Zone.Study => new Vector3(23.4f,8.02f,20.9f),
                Zone.Rear => new Vector3(28.4f,8.02f,19.55f),
                Zone.Passage => new Vector3(64,8.02f,8),
                Zone.Tower => new Vector3(23.4f,8.02f,64),
                Zone.LakeBank => new Vector3(66.5f,3.62f,0),
                Zone.NightCourt => new Vector3(69,3.62f,13),
                Zone.Island => new Vector3(85.75f,3.62f,1.95f),
                Zone.Terrace => new Vector3(95,7.22f,0),
                Zone.Upper => new Vector3(105,10.82f,0),
                Zone.Hall => new Vector3(109.3f,10.82f,0),
                Zone.Far => new Vector3(14,.02f,0),
                Zone.Platform when Mountain => new Vector3(24,3.62f,0),
                Zone.Cliff => new Vector3(40,3.62f,0),
                Zone.Exit when Mountain => new Vector3(yard.Reached ? 61.3f : 60,3.62f,0),
                Zone.Platform => new Vector3(20.7f,3.62f,1.1f),
                Zone.Exit => new Vector3(11.2f,3.62f,2.4f),
                _ => new Vector3(-1.38f,.02f,0)
            };
            float yaw = zone==Zone.Study || zone==Zone.Passage ? -90 : zone==Zone.Tower ? 180 :
                zone==Zone.Rear ? 0 : zone == Zone.LakeBank ? 65 : zone == Zone.Near ? 180 : Mountain || zone == Zone.Far ? 90 : -90;
            input.Respawn.SetSpawn(feet,Quaternion.Euler(0,yaw,0));
        }

        void Restart()
        {
            if (yard.firstPlay) ClearHelp();
            var state = Current();
            if (!Garden) state.reached = false;
            if (Garden && SafeZone>=Zone.Outside)
            {
                if (SafeZone==Zone.Study || SafeZone==Zone.Rear)
                    state.h=state.lastH=Piece.None;
            }
            else if (Lake && SafeZone >= Zone.Terrace && SafeZone <= Zone.Hall)
            {
                state.zone = Zone.Terrace;
                state.g = state.lastG = Piece.None;
            }
            else if (Lake && (SafeZone == Zone.LakeBank || SafeZone == Zone.Island || SafeZone == Zone.NightCourt))
            {
                state.zone = Zone.LakeBank;
                state.e = state.lastE = state.f = state.lastF = Piece.None;
            }
            else if (Mountain && (SafeZone == Zone.Platform || SafeZone == Zone.Cliff || SafeZone == Zone.Exit))
            {
                state.zone = Zone.Platform;
                state.c = state.lastC = state.d = state.lastD = Piece.None;
            }
            else
            {
                state.zone = Zone.Near;
                state.a = state.lastA = state.b = state.lastB = Piece.None;
            }
            Apply(state);
            LogEvent("reset");
            Notify(yard.firstPlay ? "c8.retryHere" : Mountain && SafeZone == Zone.Platform ? "c8.bamboo" : "c8.restart",2);
            Flush(true);
        }

        // The observer can match local timings to notes without collecting names or device data.
        internal void LogEvent(string action)
        {
            if (journal == null) return;
            try
            {
                var row = FormattableString.Invariant($"{Time.timeSinceLevelLoad-started:F2}\t{action}\t{SafeZone}\t{yard.window.Current}\t{yard.secondWindow.Current}\t{yard.Reached}\n");
                if (Mountain) row = row.TrimEnd('\n') + $"\t{yard.tunnel.Current}\t{yard.leaf.Current}\n";
                if (Lake) row = row.TrimEnd('\n') + $"\t{yard.crossing.Current}\t{yard.moon.Current}\t{yard.pavilion.Current}\n";
                if (Garden) row = row.TrimEnd('\n') + $"\t{yard.model.Current}\t{yard.model.axis.Open}\t{yard.model.axis.Aligned}\n";
                if (yard.firstPlay)
                {
                    var pos=input.Motor.FeetPosition;
                    row = row.TrimEnd('\n') + FormattableString.Invariant($"\t{Time.realtimeSinceStartupAsDouble-wallStart:F3}\t{pos.x:F2}\t{pos.y:F2}\t{pos.z:F2}\t{UiText.Language}\n");
                }
                File.AppendAllText(journal,row);
            }
            catch (Exception e)
            {
                journal = null;
                Debug.LogWarning("[C8 trial] Could not write trial log: " + e.Message);
            }
        }

        internal void Observe()
        {
            if (welcome) return;
            var frame = yard.Frame;
            var target = !frame && !GamePause.IsPaused ? input.Interaction.CurrentTarget as C8ReturnPanel : null;
            if (target && aimed != target) LogEvent($"aim {target.window.Id} {target.Station}");
            aimed = target;
            if (frame && (frame != framing || selection != frame.Selection))
            {
                selection = frame.Selection;
                if (yard.firstPlay) FrameChanged(frame);
                LogEvent($"preview {(frame.Turning ? "Axis" : frame.Id)} {selection}");
            }
            framing = frame;
            var motor = input.Motor;
            var feet = motor.FeetPosition;
            if (motor.IsGrounded)
            {
                var before = SafeZone;
                var ground = motor.GroundCollider;
                float radius = motor.Tuning.radius;
                if (Garden && ground==outside) SafeZone=Zone.Outside;
                else if (Garden && ground==high) SafeZone=Zone.High;
                else if (Garden && ground==yard.study) SafeZone=Zone.Study;
                else if (Garden && ground==rear) SafeZone=Zone.Rear;
                else if (Garden && ground==longWalk) SafeZone=Zone.Passage;
                else if (Garden && ground==yard.tower && SafeZone!=Zone.Tower && yard.Reached && yard.Connected()) SafeZone=Zone.Tower;
                else if (ground == yard.nearBank && feet.x <= -radius) SafeZone = Zone.Near;
                else if (ground == yard.farBank && feet.x >= ground.bounds.min.x + radius) SafeZone = Zone.Far;
                else if (Lake && ground == lakeBank) SafeZone = Zone.LakeBank;
                else if (Lake && ground == island) SafeZone = Zone.Island;
                else if (Lake && ground == terrace) SafeZone = Zone.Terrace;
                else if (Lake && ground == upper) SafeZone = Zone.Upper;
                else if (Lake && ground == hall) SafeZone = Zone.Hall;
                else if (Lake && ground == nightCourt) SafeZone = Zone.NightCourt;
                else if (Lake && ground == nightPath) SafeZone = Zone.LakeBank;
                else if (ground == platform) SafeZone = Zone.Platform;
                else if (Mountain && ground == cliff) SafeZone = Zone.Cliff;
                else if (Mountain && ground == yard.gallery) SafeZone = Zone.Exit;
                else if (ground == yard.gallery)
                    SafeZone = yard.Reached && feet.x <= ground.bounds.min.x + .8f ? Zone.Exit : Zone.Platform;
                if (Mountain && before != SafeZone && SafeZone >= Zone.Platform)
                    Place(SafeZone);
            }
            if (yard.firstPlay)
            {
                if (yard.Reached && SafeZone==Zone.Tower && !summitLogged)
                {
                    summitLogged = true;
                    Summit();
                }
                ObserveFeedback();
            }
            if (!SaveFailed || GameClock.UnscaledTime >= retryAfter) Flush();
        }

        void Flush(bool force = false)
        {
            if (!ready || (profiles && welcome && RunId == null)) return;
            var state = Current();
            if (!force && !SaveFailed && saved.Same(state)) return;
            try
            {
                if (campaign) SaveCampaign(state);
                else SafeFile.WriteAtomic(SavePath,JsonUtility.ToJson(state));
                if (!force) LogEvent("commit");
                saved = state;
                SaveFailed = false;
                if (!campaign) Debug.Log($"[C8 trial] t={Time.time:F2} saved {JsonUtility.ToJson(state)}");
            }
            catch (Exception e)
            {
                if (!SaveFailed) Debug.LogWarning("[C8 trial] Save failed: " + e.Message);
                SaveFailed = true;
                retryAfter = GameClock.UnscaledTime + 3;
            }
        }

        void Notify(string key, float duration)
        {
            receipt=null;
            notice = key;
            noticeUntil = GameClock.UnscaledTime + duration;
        }

        VisualElement shade, menu;
        Label caption;
        Button resume, fresh, language, quit;

        void SetupPause()
        {
            shade = new VisualElement { name = "C8Menu" };
            shade.style.position = Position.Absolute;
            shade.style.top = shade.style.bottom = shade.style.left = shade.style.right = 0;
            shade.style.alignItems = Align.Center;
            shade.style.justifyContent = Justify.Center;
            shade.style.display = DisplayStyle.None;
            yard.hud.rootVisualElement.Add(shade);
            menu = new VisualElement();
            menu.style.width = 560;
            menu.style.backgroundColor = NullSpacePalette.Navy;
            menu.style.paddingBottom = menu.style.paddingTop = 18;
            shade.Add(menu);
            caption = new Label();
            caption.style.fontSize = 28;
            caption.style.color = NullSpacePalette.Ivory;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            caption.style.height = 66;
            menu.Add(caption);
            Button Item(Action onClick)
            {
                var button = new Button(onClick);
                button.style.fontSize = 26;
                button.style.height = 60;
                button.style.marginLeft = button.style.marginRight = 18;
                button.style.marginTop = button.style.marginBottom = 6;
                button.style.color = NullSpacePalette.Navy;
                button.style.backgroundColor = NullSpacePalette.Ivory;
                button.style.borderLeftWidth = 8;
                button.style.borderLeftColor = NullSpacePalette.Ivory;
                button.RegisterCallback<FocusInEvent>(_ => button.style.borderLeftColor = NullSpacePalette.SignalRed);
                button.RegisterCallback<FocusOutEvent>(_ => button.style.borderLeftColor = NullSpacePalette.Ivory);
                menu.Add(button);
                return button;
            }
            if (profiles)
            {
                fresh = Item(NewTrial);
                SetupProfiles(Item);
            }
            if (campaign)
            {
                nextTide = Item(() => {
                    if (!yard.Reached || !trackProgress) return;
                    Flush(true);
                    if (!SaveFailed) TideCampaign.Enter();
                });
                nextTide.name = "NextTide";
                nextTide.style.display = DisplayStyle.None;
            }
            resume = Item(Continue);
            resume.name = "Continue";
            if (yard.firstPlay) AddHelp(Item);
            if (!profiles) fresh = Item(NewTrial);
            fresh.name = "NewTrial";
            language = Item(() => {
                UiText.Language = UiText.Language == UiLanguage.Chinese ? UiLanguage.English : UiLanguage.Chinese;
                if (yard.firstPlay && !welcome) LogEvent("language");
            });
            language.name = "Language";
            quit = Item(() => {
                if (yard.firstPlay && !welcome)
                {
                    ClearHelp();
                    Flush(campaign);
                    if (SaveFailed) return;
                    if (campaign)
                    {
                        LevelFlow.LoadMainMenu();
                        return;
                    }
                    LogEvent("quit");
                }
                Application.Quit();
            });
            quit.name = "SaveExit";
            if (profiles) menu.Add(localNote);
            if (Application.isEditor && !campaign) quit.style.display = DisplayStyle.None;
        }

        Button nextTide;

        internal void Hints(ref string heading, ref string prompt)
        {
            bool entering = GamePause.IsPaused && shade.style.display.value == DisplayStyle.None;
            shade.style.display = GamePause.IsPaused ? DisplayStyle.Flex : DisplayStyle.None;
            if (GamePause.IsPaused)
            {
                shade.style.backgroundColor = welcome ? NullSpacePalette.Navy : new Color(0,0,0,.68f);
                caption.text = welcome ? UiText.Get("c8.title") : UiText.Get("c8.paused",input.BindingLabel("Pause"));
                resume.style.display = welcome && !pending.HasValue ? DisplayStyle.None : DisplayStyle.Flex;
                if (entering) (welcome && (profiles || !pending.HasValue) ? fresh : resume).Focus();
                resume.text = UiText.Get(welcome ? "c8.continue" : "c8.resume");
                fresh.text = UiText.Get(confirming ? "c8.replaceSave" : "c8.new");
                fresh.style.backgroundColor = confirming ? NullSpacePalette.Salmon : NullSpacePalette.Ivory;
                language.text = UiText.Get("c8.language");
                quit.text = UiText.Get(yard.firstPlay && !welcome ? "c8.saveQuit" : "menu.quit");
                if (campaign)
                {
                    nextTide.text = UiText.Get("c9.next");
                    nextTide.style.display = yard.Reached && trackProgress && GameProgress.Current.IsLevelUnlocked(TideCampaign.LevelId)
                        && Application.CanStreamedLevelBeLoaded(TideCampaign.LevelId) ? DisplayStyle.Flex : DisplayStyle.None;
                    if (yard.Reached) caption.text = UiText.Get("c8.finished");
                    fresh.text = UiText.Get(confirming ? "c8.confirmChapter" : "c8.restartChapter");
                    quit.text = UiText.Get(trackProgress ? "c8.menu" : "pause.mainMenu");
                }
                if (yard.firstPlay) DrawHelp();
                if (profiles) DrawProfiles();
                heading = prompt = "";
                if (welcome && notice == "c8.invalid") caption.text = UiText.Get(notice);
                return;
            }
            if (SaveFailed) heading = UiText.Get("save.progressError");
            else if (input.ResetHoldProgress > 0)
                heading = UiText.Get("hud.reset.hold",input.BindingLabel("ResetPuzzle")) +
                          $"   {input.ResetHoldProgress:P0}";
            else if (Garden && SafeZone==Zone.Tower) heading=UiText.Get("c8.summit");
            else if (!Garden && yard.Reached) heading = UiText.Get("c8.exit");
            else if (string.IsNullOrEmpty(heading) && receipt!=null && GameClock.UnscaledTime<receiptUntil)
                heading=UiText.Get(receipt,receiptWindow,Name(receiptPiece));
            else if (string.IsNullOrEmpty(heading) && GameClock.UnscaledTime < noticeUntil) heading = UiText.Get(notice);
        }

        void OnApplicationQuit()
        {
            if (welcome) return;
            if (yard.firstPlay)
            {
                ClearHelp();
                LogEvent("end");
            }
            Flush(campaign);
        }
        void OnDestroy()
        {
            ReleaseGardenSound();
            if (input) input.ScanToggled -= ToggleScan;
            GamePause.Changed -= PauseChanged;
            if (GamePause.BackHandler == Back) GamePause.BackHandler = null;
            if (GamePause.SubScreenOpen == InWelcome) GamePause.SubScreenOpen = null;
            if (input) input.LocalResetRequested -= Restart;
            if (ownsLanguage) UiText.ReleaseInMemoryLanguage();
        }
    }
}
