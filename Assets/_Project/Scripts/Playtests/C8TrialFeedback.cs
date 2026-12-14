using System;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Playtests
{
    public sealed partial class C8Trial
    {
        double wallStart;
        Button help;
        Label controls, question, scan;
        C8Window[] windows;
        C8Window previousSupport, shown, shownSupport;
        Piece shownPiece;
        bool scanning, asking, grounded;
        partial void Measure(string action);

        void SetupFeedback()
        {
            windows = new[] { yard.window, yard.secondWindow, yard.tunnel, yard.leaf,
                yard.crossing, yard.moon, yard.pavilion, yard.model };
            foreach (var window in windows) window.Feedback = Changed;
            input.ScanToggled += ToggleScan;
            scan = new Label { name = "C8Scan", pickingMode = PickingMode.Ignore };
            var style = scan.style;
            style.position = Position.Absolute;
            style.left = Length.Percent(3);
            style.top = Length.Percent(18);
            style.width = 410;
            style.paddingTop = style.paddingBottom = 16;
            style.paddingLeft = style.paddingRight = 20;
            style.borderLeftWidth = 6;
            style.borderLeftColor = NullSpacePalette.Salmon;
            style.fontSize = 23;
            style.whiteSpace = WhiteSpace.Normal;
            style.backgroundColor = NullSpacePalette.Navy;
            style.color = NullSpacePalette.Ivory;
            style.display = DisplayStyle.None;
            yard.hud.rootVisualElement.Add(scan);
        }

        void Changed(C8Window window, string action)
        {
            string change = $"{action} {window.Id} {(window.Turning ? window.Selection : window.Current)}";
            Measure(change);
            LogEvent("action " + change);
            SoundPlayer.Play2D(action switch {
                "borrow" => SoundId.MonumentHarpA4,
                "replace" => SoundId.ChamberMarimbaF4,
                "return" => SoundId.MonumentHarpD4,
                "turn" => SoundId.ChamberGlockG5,
                _ => SoundId.Reject
            },.65f);
            shown = null;
        }

        void Summit()
        {
            LogEvent("summit");
            SoundPlayer.Play2D(SoundId.ChamberGlockC6,.8f);
        }

        internal void Fell()
        {
            ClearHelp();
            LogEvent("fall");
        }

        void FrameChanged(C8Window frame)
        {
            if (scanning) ToggleScan();
            if (frame == yard.moon) Measure("moon-preview " + frame.Selection);
        }

        void ResetFeedback()
        {
            previousSupport = null;
            shown = null;
        }

        void ClearHelp()
        {
            if (scanning) ToggleScan();
            if (asking) ToggleHelp();
        }

        void ToggleScan()
        {
            if (!scanning && (welcome || GamePause.IsPaused || yard.Frame || !input.HasFocus)) return;
            scanning = !scanning;
            shown = null;
            scan.style.display = scanning ? DisplayStyle.Flex : DisplayStyle.None;
            LogEvent(scanning ? "scan-on" : "scan-off");
        }

        C8Window LocalWindow() => SafeZone switch {
            Zone.Outside or Zone.Near => yard.window,
            Zone.Far => yard.secondWindow,
            Zone.Platform => yard.tunnel,
            Zone.Cliff => yard.leaf,
            Zone.Exit or Zone.LakeBank => yard.crossing,
            Zone.Island or Zone.NightCourt => yard.moon,
            Zone.Terrace or Zone.Upper or Zone.Hall => yard.pavilion,
            _ => yard.model
        };

        void ObserveFeedback()
        {
            var motor = input.Motor;
            C8Window support = null;
            if (motor.IsGrounded && motor.GroundCollider)
                foreach (var window in windows)
                    if (window.Active && motor.GroundCollider.transform.IsChildOf(window.Active.transform))
                    {
                        support = window;
                        break;
                    }
            if (support != previousSupport)
            {
                previousSupport = support;
                if (support)
                {
                    string step = $"step {support.Id} {support.Current}";
                    Measure(step);
                    LogEvent(step);
                }
            }
            if (!scanning) return;
            var focus = input.Interaction.CurrentTarget switch {
                C8Window w => w,
                C8ReturnPanel panel => panel.window,
                C8GardenAxis axis => axis.window,
                _ => support ? support : LocalWindow()
            };
            if (shown == focus && focus.Current == shownPiece && support == shownSupport &&
                grounded == motor.IsGrounded) return;
            shown = focus;
            shownPiece = focus.Current;
            shownSupport = support;
            grounded = motor.IsGrounded;
            string ground = support ? UiText.Get("c8.onLoan",support.Id,Name(support.Current)) :
                UiText.Get(grounded ? "c8.fixed" : "c8.air");
            string loan = shownPiece == Piece.None ? UiText.Get("c8.empty") : Name(shownPiece);
            scan.text = UiText.Get("c8.readout",focus.Id,loan,Sources(focus),ground);
            LogEvent($"scan {focus.Id} {(support ? support.Id : grounded ? "fixed" : "air")}");
        }

        static string Name(Piece piece) => UiText.Get(C8Window.NameKey(piece));

        // Different orientations of one source share one entry. Never rank candidates.
        static string Sources(C8Window window)
        {
            if (!window.HasOptions) return Name(Piece.Stairs) + " · " + Name(Piece.Bridge);
            string names = "";
            for (int i=0; i<window.crops.Length; i++)
            {
                Piece piece = window.first + i;
                if (i>0 && C8Window.NameKey(piece)==C8Window.NameKey(piece-1)) continue;
                names += (i==0 ? "" : " · ") + Name(piece);
            }
            return names;
        }

        void AddHelp(Func<Action,Button> item)
        {
            Label TextLine(string id)
            {
                var line = new Label { name=id };
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                line.style.color = NullSpacePalette.Ivory;
                line.style.fontSize = 22;
                line.style.marginLeft = line.style.marginRight = 24;
                line.style.marginBottom = 12;
                return line;
            }
            controls = TextLine("C8Controls");
            menu.Insert(1,controls);
            help = item(ToggleHelp);
            help.name = "Hint";
            question = TextLine("C8Question");
            question.style.color = NullSpacePalette.Salmon;
            menu.Add(question);
        }

        void ToggleHelp()
        {
            if (!asking && (welcome || !GamePause.IsPaused)) return;
            asking = !asking;
            LogEvent(asking ? "hint-open" : "hint-close");
        }

        void DrawHelp()
        {
            if (SaveFailed) caption.text = UiText.Get("save.progressError");
            controls.text = UiText.Get("c8.keys", input.BindingLabel("Scan"), input.BindingLabel("ResetPuzzle"),
                input.BindingLabel("Pause"));
            help.style.display = welcome || SafeZone==Zone.Tower ? DisplayStyle.None : DisplayStyle.Flex;
            help.text = UiText.Get(asking ? "c8.hide" : "c8.hint");
            question.style.display = asking ? DisplayStyle.Flex : DisplayStyle.None;
            question.text = asking ? UiText.Get(SafeZone switch {
                Zone.Outside => "c8.rainHint",
                Zone.Upper => "c8.upperHint",
                Zone.Rear => "c8.rearHint",
                Zone.Study => "c8.studyHint",
                Zone.High or Zone.Passage or Zone.Hall => "c8.walkHint",
                Zone.NightCourt => "c8.nightHint",
                Zone.Near => "c8.hintA",
                Zone.Far => "c8.hintB",
                Zone.Platform => "c8.hintC",
                Zone.Cliff => "c8.hintD",
                Zone.Exit or Zone.LakeBank => "c8.hintE",
                Zone.Island => "c8.hintF",
                _ => "c8.hintG"
            }) : "";
        }
    }
}
