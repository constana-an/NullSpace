using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Playtests
{
    public sealed class C8Courtyard : MonoBehaviour
    {
        public C8Window window;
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
            Debug.Assert(input.Level && !input.Level.InSequence);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Debug.Assert(!LevelInfo.IsAllowed(input.Level, verb), $"C8 P0a: {verb} enabled");
            var root = hud.rootVisualElement;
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
            hint.style.bottom = Length.Percent(5);
            marker = Caption(28);
            marker.style.backgroundColor = NullSpacePalette.SignalRed;
            marker.text = "!";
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

        void LateUpdate()
        {
            var motor = input.Motor;
            var feet = motor.FeetPosition;
            if (feet.y < -.5f)
            {
                window.Cancel();
                input.Respawn.Respawn();
                input.PlayerCamera.SetPitch(0);
            }
            else if (motor.IsGrounded && motor.GroundCollider == farBank &&
                     feet.x >= farBank.bounds.min.x + motor.Tuning.radius)
            {
                input.Respawn.SetSpawn(new Vector3(farBank.bounds.min.x + 1.5f, .02f, 0), Quaternion.Euler(0,-90,0));
                if (!Reached) arrivalUntil = Time.time + 2;
                Reached = true;
            }
            else if (motor.IsGrounded && motor.GroundCollider == nearBank && feet.x <= -motor.Tuning.radius)
                input.Respawn.SetSpawn(new Vector3(-1.38f,.02f,0), Quaternion.Euler(0,180,0));

            bool framing = window.Framing;
            dot.visible = !framing && !GamePause.IsPaused;
            marker.visible = framing && window.ErrorKey != null;
            string heading = "", prompt = "";
            if (GamePause.IsPaused) prompt = input.BindingLabel("Pause") + "  " + UiText.Get("c8.resume");
            else if (framing)
            {
                window.overview.orthographicSize = Mathf.Max(9.8f, 12f / window.overview.aspect);
                bool returning = window.Selection == C8Window.Piece.None;
                var subject = returning ? window.Current : window.Selection;
                string action = UiText.Get(returning ? "c8.return" :
                    window.Current == C8Window.Piece.None ? "c8.borrow" : "c8.replace");
                heading = action + "   /   " + UiText.Get(subject == C8Window.Piece.Stairs ? "c8.stairs" : "c8.bridge");
                if (marker.visible)
                {
                    heading = UiText.Get(window.ErrorKey);
                    var v = window.overview.WorldToViewportPoint(window.Conflict);
                    marker.style.left = Length.Percent(v.x * 100);
                    marker.style.top = Length.Percent((1 - v.y) * 100);
                }
                string cycle = input.ActiveScheme == PlayerInputController.GamepadScheme ?
                    input.BindingLabel("RotateCycle") : input.StrafeLabel;
                prompt = UiText.Get("c8.controls", cycle, input.BindingLabel("Confirm"), action, input.BindingLabel("Cancel"));
            }
            else if (ReferenceEquals(input.Interaction.CurrentTarget, window))
                prompt = input.InteractLabel + "  " + window.Verb;
            else if (Time.time < arrivalUntil) heading = UiText.Get("c8.arrived");

            title.visible = heading.Length > 0;
            title.text = heading;
            hint.visible = prompt.Length > 0;
            hint.text = prompt;
        }
    }
}
