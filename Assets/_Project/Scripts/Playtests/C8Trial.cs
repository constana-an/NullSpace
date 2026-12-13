using System;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Playtests
{
    // Only attached to the standalone trial. The two sources are immutable at 1x, +X.
    // The layout fingerprint pins their geometry and transform to this version.
    public sealed partial class C8Trial : MonoBehaviour
    {
        public string layout;
        public Collider platform;
        public enum Zone { Near = 1, Far, Platform, Exit }

        [Serializable]
        struct Snapshot
        {
            public string layout;
            public Zone zone;
            public Piece a, lastA, b, lastB;
            public bool reached;

            static bool ValidWindow(Piece current, Piece last) =>
                (last is Piece.None or Piece.Bridge or Piece.Stairs) && (current == Piece.None || current == last);

            public bool Valid(string version) =>
                layout == version && !string.IsNullOrEmpty(version) &&
                (zone is Zone.Near or Zone.Far or Zone.Platform or Zone.Exit) &&
                ValidWindow(a,lastA) && ValidWindow(b,lastB) &&
                (zone != Zone.Exit || (reached && a == Piece.None));

            public bool Same(Snapshot other) => zone == other.zone && reached == other.reached &&
                a == other.a && lastA == other.lastA && b == other.b && lastB == other.lastB;
        }

#if UNITY_EDITOR
        public static string TestPath;
#endif
        public string SavePath { get; private set; }
        public Zone SafeZone { get; private set; }
        public bool SaveFailed { get; private set; }
        C8Courtyard yard;
        PlayerInputController input;
        Snapshot saved;
        bool ready;
        float noticeUntil, retryAfter;
        string notice, journal;
        bool ownsLanguage;
        C8Window framing;
        Piece selection;

        public void Initialize(C8Courtyard court)
        {
            yard = court;
            ownsLanguage = !UiText.LanguageInMemory;
            if (ownsLanguage) UiText.UseInMemoryLanguage(UiLanguage.Chinese);
            SetupPause();
            input = yard.window.input;
            input.LocalResetRequested += Restart;
            SavePath = Path.Combine(Application.persistentDataPath, "C8-P0c.json");
#if UNITY_EDITOR
            SavePath = TestPath ?? Path.Combine(Application.persistentDataPath, "C8-P0c-editor.json");
#endif
#if C8_TRIAL_CAPTURE
            StartCapture();
#endif
            SafeZone = Zone.Near;
            saved = Current();
            ready = true;
            Debug.Log($"[C8 trial] path={SavePath}");
            if (!Application.isEditor)
            {
                journal = Path.Combine(Path.GetDirectoryName(SavePath), $"trial-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.tsv");
                LogEvent("start");
            }
            try
            {
                var path = SafeFile.ReadablePath(SavePath);
                if (path == null)
                {
                    Notify("c8.goal",5);
                    return;
                }
                var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
                if (!snapshot.Valid(layout)) throw new InvalidDataException("Layout or window state mismatch");
                Apply(snapshot);
                saved = snapshot;
                LogEvent("resume");
                Notify("c8.restored",2);
                Debug.Log($"[C8 trial] restored {JsonUtility.ToJson(saved)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[C8 trial] Load failed: " + e.Message);
                Notify("c8.invalid",4);
            }
        }

        Snapshot Current() => new Snapshot {
            layout = layout, zone = SafeZone, reached = yard.Reached,
            a = yard.window.Current, lastA = yard.window.LastBorrowed,
            b = yard.secondWindow.Current, lastB = yard.secondWindow.LastBorrowed
        };

        void Apply(Snapshot state)
        {
            yard.window.RestoreSnapshot(state.a,state.lastA);
            yard.secondWindow.RestoreSnapshot(state.b,state.lastB);
            yard.RestoreArrival(state.reached);
            SafeZone = state.zone;
            // Only fixed points, clear of both possible solids. Never resume on borrowed support.
            Vector3 feet = SafeZone switch {
                Zone.Far => new Vector3(14,.02f,0),
                Zone.Platform => new Vector3(20.7f,3.62f,1.1f),
                Zone.Exit => new Vector3(11.2f,3.62f,2.4f),
                _ => new Vector3(-1.38f,.02f,0)
            };
            float yaw = SafeZone == Zone.Near ? 180 : SafeZone == Zone.Far ? 0 : -90;
            input.Motor.ClearInput();
            input.Respawn.SetSpawn(feet,Quaternion.Euler(0,yaw,0));
            input.Respawn.Respawn();
            input.PlayerCamera.SetPitch(0);
            input.Interaction.RefreshTarget();
        }

        void Restart()
        {
            Apply(new Snapshot { layout = layout, zone = Zone.Near });
            LogEvent("reset");
            Notify("c8.restart",2);
            Flush(true);
        }

        // The observer can match local timings to notes without collecting names or device data.
        void LogEvent(string action)
        {
            if (journal == null) return;
            try
            {
                var row = FormattableString.Invariant($"{Time.timeSinceLevelLoad:F2}\t{action}\t{SafeZone}\t{yard.window.Current}\t{yard.secondWindow.Current}\t{yard.Reached}\n");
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
            var frame = yard.window.Framing ? yard.window : yard.secondWindow.Framing ? yard.secondWindow : null;
            if (frame && (frame != framing || selection != frame.Selection))
            {
                selection = frame.Selection;
                LogEvent($"preview {frame.Id} {selection}");
            }
            framing = frame;
            var motor = input.Motor;
            var feet = motor.FeetPosition;
            if (motor.IsGrounded)
            {
                var ground = motor.GroundCollider;
                float radius = motor.Tuning.radius;
                if (ground == yard.nearBank && feet.x <= -radius) SafeZone = Zone.Near;
                else if (ground == yard.farBank && feet.x >= ground.bounds.min.x + radius) SafeZone = Zone.Far;
                else if (ground == platform) SafeZone = Zone.Platform;
                else if (ground == yard.gallery)
                    SafeZone = yard.Reached && feet.x <= ground.bounds.min.x + .8f ? Zone.Exit : Zone.Platform;
            }
            if (!SaveFailed || GameClock.UnscaledTime >= retryAfter) Flush();
        }

        void Flush(bool force = false)
        {
            if (!ready) return;
            var state = Current();
            if (!force && !SaveFailed && saved.Same(state)) return;
            try
            {
                var json = JsonUtility.ToJson(state);
                SafeFile.WriteAtomic(SavePath,json);
                if (!force) LogEvent("commit");
                saved = state;
                SaveFailed = false;
                Debug.Log($"[C8 trial] t={Time.time:F2} saved {json}");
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
            notice = key;
            noticeUntil = GameClock.UnscaledTime + duration;
        }

        VisualElement menu;
        Button resume, language, quit;

        void SetupPause()
        {
            menu = new VisualElement();
            menu.style.position = Position.Absolute;
            menu.style.top = Length.Percent(37);
            menu.style.width = 360;
            menu.style.backgroundColor = NullSpacePalette.Navy;
            menu.style.paddingBottom = menu.style.paddingTop = 14;
            menu.style.display = DisplayStyle.None;
            yard.hud.rootVisualElement.Add(menu);
            Button Item(Action onClick)
            {
                var button = new Button(onClick);
                button.style.fontSize = 26;
                button.style.height = 60;
                button.style.marginLeft = button.style.marginRight = 18;
                button.style.marginTop = button.style.marginBottom = 6;
                button.style.color = NullSpacePalette.Navy;
                button.style.backgroundColor = NullSpacePalette.Ivory;
                menu.Add(button);
                return button;
            }
            resume = Item(GamePause.Resume);
            language = Item(() => UiText.Language = UiText.Language == UiLanguage.Chinese
                ? UiLanguage.English : UiLanguage.Chinese);
            quit = Item(() => Application.Quit());
            if (Application.isEditor) quit.style.display = DisplayStyle.None;
        }

        internal void Hints(ref string heading, ref string prompt)
        {
            menu.style.display = GamePause.IsPaused ? DisplayStyle.Flex : DisplayStyle.None;
            if (GamePause.IsPaused)
            {
                resume.text = UiText.Get("c8.resume");
                language.text = UiText.Get("c8.language");
                quit.text = UiText.Get("menu.quit");
                prompt = UiText.Get("pause.keys",input.BindingLabel("Pause"),input.BindingLabel("ResetPuzzle"));
            }
            if (SaveFailed) heading = UiText.Get("save.progressError");
            else if (input.ResetHoldProgress > 0)
                heading = UiText.Get("hud.reset.hold",input.BindingLabel("ResetPuzzle")) +
                          $"   {input.ResetHoldProgress:P0}";
            else if (yard.Reached) heading = UiText.Get("c8.exit");
            else if (GamePause.IsPaused) heading = UiText.Get("c8.goal");
            else if (GameClock.UnscaledTime < noticeUntil) heading = UiText.Get(notice);
        }

        void OnApplicationQuit() => Flush();
        void OnDestroy()
        {
            if (input) input.LocalResetRequested -= Restart;
            if (ownsLanguage) UiText.ReleaseInMemoryLanguage();
        }
    }
}
