using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Playtests
{
    public sealed class C8Courtyard : MonoBehaviour
    {
        public C8Window window, secondWindow, tunnel, leaf;
        public C8Window crossing, moon, pavilion;
        public bool spanProbe, firstPlay;
        public C8Window model;
        public Collider study,tower;
        float settled;
        public bool Garden => model;
        public bool Lake => crossing;
        public C8Window Frame => window.Framing ? window : secondWindow && secondWindow.Framing ? secondWindow :
            tunnel && tunnel.Framing ? tunnel : leaf && leaf.Framing ? leaf :
            crossing && crossing.Framing ? crossing : moon && moon.Framing ? moon :
            pavilion && pavilion.Framing ? pavilion : model && model.Framing ? model : null;
        public C8Trial trial;
        public Collider gallery;
        public Collider nearBank, farBank;
        public UIDocument hud;
        public bool Reached { get; private set; }
        PlayerInputController input;
        Label hint, title, marker;
        VisualElement dot;
        float arrivalUntil;

        void Start()
        {
            input = window.input;
            input.DisableDebugMovement = true;
            Debug.Assert(input.Level && input.Level.InSequence == (input.Level.LevelId == C8Trial.LevelId));
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Debug.Assert(LevelInfo.IsAllowed(input.Level,verb)==(firstPlay && verb==PlayerVerb.Scan), $"C8: unexpected {verb} setting");
            var root = hud.rootVisualElement;
            // The garden owns its HUD and bypasses HUDController.Start.
            if (firstPlay) NullSpace.UI.GlyphPrewarm.Warm(root);
            root.style.alignItems = Align.Center;
            dot = new VisualElement();
            dot.AddToClassList("crosshair");
            dot.style.position = Position.Absolute;
            dot.style.top = Length.Percent(50);
            dot.style.marginTop = -5;
            dot.style.width = dot.style.height = 10;
            root.Add(dot);
            title = Caption(30);
            title.style.top = Length.Percent(4);
            hint = Caption(24);
            hint.name = "C8Hint";
            hint.style.bottom = Length.Percent(5);
            marker = Caption(28);
            marker.style.backgroundColor = NullSpacePalette.SignalRed;
            marker.text = "!";
            if (trial) trial.Initialize(this);
            if (spanProbe)
            {
                input.Respawn.SetSpawn(new(23.4f,8.02f,20.9f),Quaternion.Euler(0,-90,0));
                input.Respawn.Respawn();
#if C8_TRIAL_CAPTURE
                gameObject.AddComponent<C8Trial>().StartSpan(this);
#endif
            }
        }

        internal void RestoreArrival(bool reached)
        {
            settled=0;
            Reached = reached;
            arrivalUntil = 0;
        }

        Label Caption(int size)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            var style = label.style;
            style.position = Position.Absolute;
            style.backgroundColor = NullSpacePalette.Navy;
            style.color = NullSpacePalette.Ivory;
            style.fontSize = size;
            style.paddingTop = style.paddingBottom = 9;
            style.paddingLeft = style.paddingRight = 20;
            hud.rootVisualElement.Add(label);
            return label;
        }

        void Arrive()
        {
            if (!Reached) arrivalUntil = Time.time + 2;
            Reached = true;
        }

        readonly System.Collections.Generic.List<BoxCollider> route = new();

        // Walk boxes are baked in centreline order. Require a capsule-wide seam all the way across.
        internal bool Connected()
        {
            if (!model.Active) return false;
            float width = 2*input.Motor.Tuning.radius;
            bool Joined(Bounds a,Bounds b)
            {
                float dx=Mathf.Min(a.max.x,b.max.x)-Mathf.Max(a.min.x,b.min.x);
                float dz=Mathf.Min(a.max.z,b.max.z)-Mathf.Max(a.min.z,b.min.z);
                return Mathf.Abs(a.max.y-b.max.y)<.002f && Mathf.Min(dx,dz)>=-.002f &&
                    Mathf.Max(dx,dz)>=width;
            }
            model.Active.GetComponentsInChildren(false,route);
            var previous=study.bounds;
            foreach (var c in route)
            {
                if (c.name!="Walk") continue;
                if (!c.enabled || !Joined(previous,c.bounds)) return false;
                previous=c.bounds;
            }
            return Joined(previous,tower.bounds);
        }

        C8Picture picture;
        bool inPicture;
        void OnDestroy() => picture?.Dispose();

        // Playtest 2026-12-19: once [E] is taught (hidden after the first borrow / return), players could not tell
        // whether a window was within reach. The crosshair opens into a gold ring over anything usable: no words.
        public bool CrosshairReady { get; private set; }
        void ShowReach(bool ready)
        {
            if (ready == CrosshairReady) return;
            CrosshairReady = ready;
            var s = dot.style;
            float size = ready ? 18 : 10;
            s.width = s.height = size;
            s.marginTop = -size / 2;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius =
                ready ? size / 2 : StyleKeyword.Null;
            s.backgroundColor = ready ? new Color(1, .86f, .59f, .18f) : StyleKeyword.Null;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor =
                ready ? new Color(1, .86f, .59f) : StyleKeyword.Null;
        }

        void LateUpdate()
        {
            var motor = input.Motor;
            var feet = motor.FeetPosition;
            if (Garden && !Reached)
            {
                if (motor.IsGrounded && motor.GroundCollider==tower && feet.z>=tower.bounds.min.z+motor.Tuning.radius && Connected())
                {
                    settled+=Time.deltaTime;
                    if (settled>=.2f) Arrive();
                }
                else settled=0;
            }
            if ((Garden && feet.z>22.4f && feet.y<6) || (spanProbe && feet.y < 6) || feet.y < -.5f || (Lake && feet.x > 62 && feet.y < 2.95f) ||
                // The slot between the bamboo terrace and the quay has the lower court's floor but no way out.
                (trial && trial.cliff && motor.IsGrounded && motor.GroundCollider == farBank && feet.x > trial.platform.bounds.max.x))
            {
                if (firstPlay) trial.Fell();
                if (Frame) Frame.Cancel();
                input.Respawn.Respawn();
                input.PlayerCamera.SetPitch(0);
            }
            else if (spanProbe)
            {
                if (motor.IsGrounded && motor.GroundCollider == farBank && feet.z > farBank.bounds.min.z+.35f)
                    Arrive();
            }
            else if (motor.IsGrounded && motor.GroundCollider == farBank &&
                     feet.x >= farBank.bounds.min.x + motor.Tuning.radius)
            {
                input.Respawn.SetSpawn(new Vector3(farBank.bounds.min.x + 1.5f, .02f, 0), Quaternion.Euler(0,-90,0));
                if (!gallery) Arrive();
            }
            else if (motor.IsGrounded && motor.GroundCollider == nearBank && feet.x <= -motor.Tuning.radius)
                input.Respawn.SetSpawn(new Vector3(-1.38f,.02f,0), Quaternion.Euler(0,180,0));

            else if (Lake && !Garden && motor.IsGrounded && motor.GroundCollider == trial.hall && feet.x >= 110)
                Arrive();
            else if (!Lake && gallery && motor.IsGrounded && motor.GroundCollider == gallery &&
                     (tunnel ? feet.x >= gallery.bounds.max.x - 2.5f : feet.x <= gallery.bounds.min.x + .8f))
                Arrive();

            if (moon) moon.ReadDial();
            if (trial) trial.Observe();
            var frame = Frame;
            bool framing = frame && frame.Framing;
            dot.visible = !framing && !GamePause.IsPaused;
            marker.visible = framing && frame.ErrorKey != null;
            string heading = "", prompt = "";
            if (GamePause.IsPaused) prompt = input.BindingLabel("Pause") + "  " + UiText.Get("c8.resume");
            else if (framing)
            {
                if (GetComponent<C8ContactShade>())
                {
                    picture ??= new C8Picture(this);
                    picture.Show(frame);
                }
                else if (!frame.HasOptions || frame.Zoom) frame.overview.orthographicSize = frame.Zoom
                    ? Mathf.Max(7.8f,(frame == tunnel ? 12f : 17f) / frame.overview.aspect)
                    : frame == secondWindow
                    ? Mathf.Max(12.5f, 19f / frame.overview.aspect)
                    : Mathf.Max(9.8f, 12f / frame.overview.aspect);
                bool returning = frame.Selection == C8Window.Piece.None;
                var subject = returning ? frame.Current : frame.Selection;
                string action = UiText.Get(returning ? "c8.return" :
                    frame.Current == C8Window.Piece.None ? "c8.borrow" : "c8.replace");
                heading = frame.Id + "   /   " + action + "   /   " + UiText.Get(C8Window.NameKey(subject));
                if (frame.Zoom && !returning)
                {
                    var crop = frame.Of(subject);
                    heading += "      " + UiText.Get("c8.width",crop.width,crop.solid.transform.localScale.x);
                }
                if (frame.Turning) heading = UiText.Get("c8.axis");
                if (frame==model && !returning)
                    heading += "   " + UiText.Get("c8.width",subject==C8Window.Piece.Single ? .025f : .1f,frame.Of(subject).solid.transform.localScale.x) +
                        "   " + UiText.Get("c8.clear") + (subject==C8Window.Piece.GardenSide ? "  →" : "  ↑");
                if (spanProbe && !returning) heading += subject == C8Window.Piece.Single ? "  ×400  ↑" :
                    subject == C8Window.Piece.GardenSide ? "  ×100  →" : "  ×100  ↑";
                if (frame.Dial && !returning) heading += C8Window.Reversed(subject) ? "    ←" : "    →";
                if (marker.visible)
                {
                    heading = frame.ErrorText;
                    var v = frame.overview.WorldToViewportPoint(frame.Conflict);
                    marker.style.left = Length.Percent(v.x * 100);
                    marker.style.top = Length.Percent((1 - v.y) * 100);
                }
                string cycle = input.ActiveScheme == PlayerInputController.GamepadScheme ?
                    input.BindingLabel("RotateCycle") : input.StrafeLabel;
                prompt = UiText.Get(frame.Dial ? "c8.turn" : frame.Zoom ? "c8.zoom" : "c8.controls", cycle, input.BindingLabel("Confirm"), action, input.BindingLabel("Cancel"));
                if (frame.Turning) prompt=UiText.Get("c8.axisControls",cycle,input.BindingLabel("Confirm"),input.BindingLabel("Cancel"));
                if (frame == pavilion && frame.Current == C8Window.Piece.None)
                    prompt = UiText.Get("c8.single",input.BindingLabel("Confirm"),action,input.BindingLabel("Cancel"));
                // The plain framing keys are taught once. Dial, zoom, axis and the pavilion's
                // single choice each belong to one window, so they keep their line.
                else if (trial && trial.HasBorrowed && !frame.Dial && !frame.Zoom && !frame.Turning)
                    prompt = "";
            }
            else if (input.Interaction.CurrentTarget is IInteractable target && target.CanInteract)
            {
                // Key in brackets, window letter after the verb: "E D 取景" read as a typo (playtest 2026-12-18).
                prompt = "[" + input.InteractLabel + "]  " + target.Verb;
                // The ledge return keeps its line like the pavilion's single choice: it is the step players missed.
                if (trial && (target is C8Window ? trial.HasBorrowed : target is C8ReturnPanel r && trial.HasReturned && !r.OnLedge))
                    prompt = "";   // taught once
                if (target is C8ReturnPanel panel && panel.window.ErrorKey != null &&
                    Time.time < panel.window.ErrorUntil)
                    heading = panel.window.ErrorText;
            }
            else if (Time.time < arrivalUntil) heading = UiText.Get(gallery ? "c8.exit" : "c8.arrived");
            ShowReach(!framing && !GamePause.IsPaused && input.Interaction.CurrentTarget is IInteractable near &&
                      near.CanInteract && near is C8Window or C8ReturnPanel or C8GardenAxis);

            if (!framing) picture?.Close();
            if (picture!=null && framing!=inPicture)
            {
                inPicture = framing;
                Color backing = framing ? Color.clear : NullSpacePalette.Navy;
                title.style.backgroundColor = hint.style.backgroundColor = backing;
                title.style.top = Length.Percent(framing ? 1.95f : 4);
                hint.style.bottom = Length.Percent(framing ? 2.2f : 5);
                title.style.fontSize = framing ? 33 : 30;
                hint.style.fontSize = framing ? 27 : 24;
                title.style.color = framing ? new Color(1,.86f,.59f) : NullSpacePalette.Ivory;
            }
            if (trial && !framing) trial.Hints(ref heading,ref prompt);
            title.visible = heading.Length > 0;
            title.text = heading;
            hint.visible = prompt.Length > 0;
            hint.text = prompt;
#if C8_TRIAL_CAPTURE
            // Showcase recording (QA capture builds only): no captions, prompts or crosshair over the frame.
            if (CleanFrames) title.visible = hint.visible = marker.visible = dot.visible = false;
#endif
        }
#if C8_TRIAL_CAPTURE
        internal static readonly bool CleanFrames = System.Environment.GetEnvironmentVariable("C8_CLEAN") == "1";
#endif
    }
}
