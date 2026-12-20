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
        Label controls, question, scan, locator;
        bool triedZoom, gardenCue;
        C8Window[] windows;
        C8Window previousSupport, shown, shownSupport;
        Piece shownPiece;
        bool scanning, asking, grounded;
        partial void Measure(string action);

        AudioSource breeze, stream, falls;
        AudioClip airBed, waterBed;
        float musicDelay;
        int phrase;
        string receipt;
        string receiptWindow;
        Piece receiptPiece;
        float receiptUntil;

        // Generate two mono beds once on entry. Crossfade the extra tail
        // into the start so the filter is already warm on the first sample.
        static AudioClip GardenBed(bool water)
        {
            const int rate=22050, count=rate*6, fade=rate/2;
            var samples=new float[count];
            var noise=new System.Random(water ? 3107 : 2749);
            float lo=0, hi=0, spray=0;
            for (int i=0;i<count+fade;i++)
            {
                float n=(float)noise.NextDouble()*2-1;
                lo+=.014f*(n-lo);
                hi+=(water ? .29f : .057f)*(n-hi);
                spray+=.74f*(n-spray);
                float v=water ? .84f*(hi-lo)+.13f*(spray-hi) : 2.1f*(hi-lo);
                v=Mathf.Clamp(v,-1,1);
                if (i<count) samples[i]=v;
                else samples[i-count]=Mathf.Lerp(v,samples[i-count],(i-count)/(float)fade);
            }
            var clip=AudioClip.Create(water ? "Stream" : "Pine wind",count,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        AudioSource Bed(AudioClip clip,Vector3 point,float pitch,float spatial)
        {
            var node=new GameObject(clip.name);
            node.transform.SetParent(transform,false);
            node.transform.position=point;
            var source=node.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.clip=clip;
            source.volume=0;
            source.dopplerLevel=0;
            source.spatialBlend=spatial;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=6;
            source.maxDistance=32;
            source.pitch=pitch;
            source.loop=true;
            source.Play();
            return source;
        }

        void GardenSound()
        {
            // The common footstep driver already follows the player's gait.
            // Override only known treads, leaving collision and timing intact.
            foreach (var c in yard.GetComponentsInChildren<Collider>(true))
            {
                bool wood=c==hall;
                if (!wood && c.name!="Deck" && c.name!="Groove" && c!=yard.study && c!=yard.tower && c!=longWalk &&
                    c!=rear && c.name!="Walk") continue;
                if (!c.TryGetComponent<NullSpace.Player.FootstepSurfaceTag>(out _))
                    c.gameObject.AddComponent<NullSpace.Player.FootstepSurfaceTag>().surface=
                        wood ? NullSpace.Player.FootstepSurface.Wood : NullSpace.Player.FootstepSurface.Stone;
            }
            if (Application.isBatchMode) return;
            airBed=GardenBed(false);
            waterBed=GardenBed(true);
            breeze=Bed(airBed,Vector3.zero,.92f,0);
            stream=Bed(waterBed,new Vector3(7,0,2),.71f,.78f);
            falls=Bed(waterBed,new Vector3(54.84f,2.46f,9.51f),1.12f,.89f);
            musicDelay=2.25f;
        }

        void MixGarden(Vector3 feet)
        {
            if (!breeze) return;
            bool quiet=GamePause.IsPaused || !input.HasFocus || welcome;
            float t=Time.timeSinceLevelLoad;
            float gain=quiet ? 0 : AudioBus.Effective(AudioBusId.Ambient)*(yard.Frame ? .44f : 1f);
            float ramp=1-Mathf.Exp(-Time.unscaledDeltaTime*3);
            float exposure=Mathf.InverseLerp(1,9,feet.y)*Mathf.InverseLerp(19,31,feet.z);
            float shelter=SafeZone is Zone.Hall or Zone.Study or Zone.Rear ? .44f : 1;
            float wind=(.071f+.093f*exposure+.027f*Mathf.Sin(t*.54f)+.014f*Mathf.Sin(t*1.27f))*shelter;
            void Level(AudioSource source,float target) =>
                source.volume=quiet ? 0 : Mathf.Lerp(source.volume,target*gain,ramp);
            Level(breeze,wind);
            Level(stream,.176f+.02f*Mathf.Sin(t*1.75f));
            Level(falls,.32f+.04f*Mathf.Sin(t*.83f));
            if (quiet || yard.Frame || (musicDelay-=Time.deltaTime)>0) return;
            // Leave space between two short phrases. Never play over framing.
            var note=phrase switch {
                1 or 4 => SoundId.MonumentHarpA4,
                2 => SoundId.ChamberFluteE5,
                _ => SoundId.MonumentHarpD4
            };
            SoundPlayer.Play2D(note,phrase==2 ? .105f : .21f,1,AudioBusId.Music);
            musicDelay=phrase switch { 2 => 32f, 5 => 47f, 1 or 3 => 1.56f, _ => .84f };
            phrase=(phrase+1)%6;
        }

        void ReleaseGardenSound()
        {
            if (breeze) breeze.Stop();
            if (stream) stream.Stop();
            if (falls) falls.Stop();
            if (airBed) Destroy(airBed);
            if (waterBed) Destroy(waterBed);
        }

        // Teach once (user, 2026-12-18): the walking locator, the interact prompt and the
        // framing key line show until the first borrow; the return prompt until the first
        // return. Derived from the windows' saved state, so a resumed save is not taught again.
        // Feedback (receipts, errors, save and reset lines) and Scan / pause hints stay.
        public bool HasBorrowed
        {
            get { if (windows == null) return false; foreach (var w in windows) if (w && w.LastBorrowed != Piece.None) return true; return false; }
        }
        public bool HasReturned
        {
            get { if (windows == null) return false; foreach (var w in windows) if (w && w.LastBorrowed != Piece.None && w.Current == Piece.None) return true; return false; }
        }

        void SetupFeedback()
        {
            if (Garden) GardenSound();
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
            locator = new Label { name="C8Locator", pickingMode=PickingMode.Ignore };
            gardenCue = yard.GetComponent<C8ContactShade>();
            var cue = locator.style;
            cue.position = Position.Absolute;
            cue.fontSize = 23;
            cue.unityTextAlign = TextAnchor.MiddleCenter;
            cue.color = NullSpacePalette.Navy;
            cue.backgroundColor = NullSpacePalette.Salmon;
            cue.paddingTop = cue.paddingBottom = 6;
            cue.width = 360;
            cue.marginLeft = -180;
            cue.display = DisplayStyle.None;
            yard.hud.rootVisualElement.Add(locator);
        }

        void Changed(C8Window window, string action)
        {
            string change = $"{action} {window.Id} {(window.Turning ? window.Selection : window.Current)}";
            if (campaign && !yard.Reached && !action.StartsWith("reject",StringComparison.Ordinal)) moves++;
            Measure(change);
            LogEvent("action " + change);
            receipt = action switch {
                "borrow" => "c8.placed", "return" => "c8.returned",
                "replace" => "c8.changed", "turn" => "c8.rotated", _ => null
            };
            receiptWindow=window.Id;
            receiptPiece=action=="return" ? window.LastBorrowed : window.Current;
            receiptUntil=GameClock.UnscaledTime+1.55f;
            musicDelay=Mathf.Max(musicDelay,2.1f);
            SoundPlayer.Play2D(action switch {
                "borrow" => SoundId.MonumentHarpA4,
                "replace" => SoundId.ChamberMarimbaF4,
                "return" => SoundId.MonumentHarpD4,
                "turn" => SoundId.ChamberGlockG5,
                _ => SoundId.Reject
            },.65f,action=="return" ? .94f : 1f);
            shown = null;
        }

        void Summit()
        {
            LogEvent("summit");
            phrase=4;
            musicDelay=.93f;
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
            receipt=null;
            triedZoom = yard.tunnel.LastBorrowed != Piece.None;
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

        // Playtest 2026-12-19: with the pavilion on loan the next step is its return on the ledge, yet Scan still said
        // "find window G" and the pause hint could be F's (SafeZone stays where the player last stood on fixed ground,
        // so it can lag behind on borrowed pieces). G has a single choice, so a loan there is always the right one.
        // A loan elsewhere may be the wrong piece, so other windows keep following the zone.
        bool LedgeStep => yard.pavilion && yard.pavilion.Current != Piece.None &&
                          SafeZone is Zone.LakeBank or Zone.Island or Zone.NightCourt or Zone.Terrace or Zone.Upper;
        bool PavilionReturned => yard.pavilion && yard.pavilion.Current == Piece.None &&
                                 yard.pavilion.LastBorrowed != Piece.None && SafeZone is Zone.Upper or Zone.Hall;

        C8Window ScanGoal()
        {
            if (LedgeStep) return yard.pavilion;
            if (PavilionReturned) return yard.model;   // through the moon gate: no window to find nearby
            return LocalWindow();
        }

        C8ReturnPanel ledgeReturn;
        C8ReturnPanel LedgeReturn()
        {
            if (!ledgeReturn && yard.pavilion)
                foreach (var panel in yard.GetComponentsInChildren<C8ReturnPanel>(true))
                    if (panel.window == yard.pavilion && panel.Station == C8ReturnPanel.LedgeStation) ledgeReturn = panel;
            return ledgeReturn;
        }

        // Point to the physical frame. Never steer the camera or suggest a selection.
        bool PositionLocator(C8Window focus)
        {
            if (GamePause.IsPaused || !input.HasFocus) return false;
            if (yard.Frame)
            {
                if (!string.IsNullOrEmpty(yard.Frame.ErrorKey)) return false;
                if (yard.Frame != yard.tunnel || triedZoom) return false;
                if (yard.Frame.Selection != Piece.Stone)
                {
                    triedZoom = true;
                    return false;
                }
                string control = input.ActiveScheme == NullSpace.Player.PlayerInputController.GamepadScheme
                    ? input.BindingLabel("RotateCycle") : input.StrafeLabel;
                SetLocatorText("c8.cropGuide",control);
                locator.style.width = 650;
                locator.style.marginLeft = -325;
                locator.style.left = Length.Percent(50);
                locator.style.top = Length.Percent(80);
                return true;
            }
            if (input.Interaction.CurrentTarget is C8ReturnPanel or C8GardenAxis) return false;
            if (!scanning && HasBorrowed) return false;   // taught: Scan still points the way
            var ledge = focus == yard.pavilion && focus.Current != Piece.None && !ReferenceEquals(input.Interaction.CurrentTarget,focus)
                ? LedgeReturn() : null;
            var camera = input.PlayerCamera.ViewCamera;
            var point = ledge ? ledge.transform.position : focus.transform.position;
            var offset = point - camera.transform.position;
            float distance = offset.magnitude;
            if (!scanning && (distance > 4.5f || focus.Current != Piece.None)) return false;
            if (ReferenceEquals(input.Interaction.CurrentTarget,focus)) return false;
            var pos = camera.WorldToViewportPoint(point);
            bool visible = pos.z > 0 && pos.x > .08f && pos.x < .92f && pos.y > .10f && pos.y < .9f;
            if (scanning && distance > 14f) return false;
            // Behind is its own word: "turn right" for a window over the shoulder sent players round in circles.
            var flat = Vector3.ProjectOnPlane(offset,input.Motor.Up);
            var ahead = Vector3.ProjectOnPlane(camera.transform.forward,input.Motor.Up);
            bool behind = !visible && Vector3.Angle(flat,ahead) > 135;
            string key = visible ? (distance > 3 ? "c8.ahead" : "c8.locate") : behind ? "c8.behind" :
                Vector3.Dot(offset,camera.transform.right) >= 0 ? "c8.right" : "c8.left";
            if (ledge) key = key switch { "c8.ahead" or "c8.locate" => "c8.ledgeAhead", "c8.behind" => "c8.ledgeBehind",
                "c8.right" => "c8.ledgeRight", _ => "c8.ledgeLeft" };
            SetLocatorText(key,focus.Id);
            locator.style.width = 360;
            locator.style.marginLeft = -180;
            float x = visible ? Mathf.Clamp(pos.x*100,16,84) : 50;
            float y = visible ? Mathf.Clamp((1-pos.y)*100-13,16,72) : 72;
            // Leave the landscape inside the aperture clear. Follow the sill.
            if (gardenCue && visible) y = Mathf.Clamp((1-pos.y)*100+24,58,79);
            if (scanning && x<43 && y<58) y=66;
            locator.style.left = Length.Percent(x);
            locator.style.top = Length.Percent(y);
            return true;
        }

        // A moving cue needs a fresh position, not a new formatted
        // string and two display transitions per frame.
        (string key,string argument,UiLanguage language) lastCue;
        void SetLocatorText(string key,string argument)
        {
            var cue=(key,argument,UiText.Language);
            if (cue==lastCue) return;
            lastCue=cue;
            locator.text=UiText.Get(key,argument);
        }

        void ObserveFeedback()
        {
            var motor = input.Motor;
            if (Garden) MixGarden(motor.FeetPosition);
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
            var focus = input.Interaction.CurrentTarget switch {
                C8Window w => w,
                C8ReturnPanel panel => panel.window,
                C8GardenAxis axis => axis.window,
                _ => support ? support : LocalWindow()
            };
            var goal = input.Interaction.CurrentTarget is C8Window or C8ReturnPanel or C8GardenAxis ? focus : ScanGoal();
            var display=goal && PositionLocator(goal) ? DisplayStyle.Flex : DisplayStyle.None;
#if C8_TRIAL_CAPTURE
            if (C8Courtyard.CleanFrames) display=DisplayStyle.None;   // showcase recording
#endif
            if (display==DisplayStyle.Flex && gardenCue)
            {
                var cue = locator.style;
                cue.backgroundColor = yard.Frame ? Color.clear : new Color(.06f,.116f,.124f,.91f);
                cue.color = new Color(1,.91f,.73f);
                cue.borderTopWidth = cue.borderBottomWidth = yard.Frame ? 0 : 1;
                cue.borderLeftWidth = cue.borderRightWidth = yard.Frame ? 0 : 5;
                cue.borderTopColor = cue.borderBottomColor = new Color(.83f,.64f,.38f);
                cue.borderLeftColor = cue.borderRightColor = new Color(.78f,.225f,.115f);
            }
            if (locator.style.display.value!=display) locator.style.display=display;
            if (!scanning) return;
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
            if (welcome)
                controls.text += "\n" + UiText.Get(input.ActiveScheme == NullSpace.Player.PlayerInputController.GamepadScheme
                    ? "c8.padGuide" : "c8.aimGuide", input.InteractLabel);
            help.style.display = welcome || SafeZone==Zone.Tower ? DisplayStyle.None : DisplayStyle.Flex;
            help.text = UiText.Get(asking ? "c8.hide" : "c8.hint");
            question.style.display = asking ? DisplayStyle.Flex : DisplayStyle.None;
            question.text = asking ? UiText.Get(HintKey()) : "";
        }

        string HintKey()
        {
            if (LedgeStep) return "c8.upperHint";
            if (PavilionReturned) return "c8.walkHint";
            return SafeZone switch {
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
            };
        }
    }
}
