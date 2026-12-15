using System.Collections;
using System.IO;
using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine.UIElements;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Playtests
{
    // Autoplay shares the QA route. Only QA builds can record frames or read capture settings.
    public sealed partial class C8Trial
    {
        Keyboard keyboard;
        bool recording, returned, profiling, profileMenu;
        int routeError;
        internal bool AutoplayPassed => !recording && routeError==0 && yard.Reached && !SaveFailed && trackProgress &&
            GameProgress.Current.IsChapterCompleted("ch8") && CompletionCount==previousCompletions+1;

        internal IEnumerator AutoplayGarden()
        {
            if (!campaign || !trackProgress) yield break;
            recording = true;
            var fps = Time.captureFramerate;
            keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Time.captureFramerate = 60;
#if C8_TRIAL_CAPTURE
                output = System.Environment.GetEnvironmentVariable("C8_RECORD_DIR");
                Directory.CreateDirectory(output);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Application.runInBackground = true;
                Debug.Log($"[C8 QA] {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName} {SavePath}");
                profiling = System.Environment.GetEnvironmentVariable("C8_P4_PROFILE")=="1";
                if (System.Environment.GetEnvironmentVariable("C8_QA_ZH")=="1")
                    UiText.UseInMemoryLanguage(UiLanguage.Chinese);
                Debug.Log($"[C8 QA] language={UiText.Language}");
                tour = !profiling && GardenRoute=="tour";
                if (!profiling) StartCoroutine(Record());
                yield return Route(GardenRoute=="wrong");
                yield return null;
#else
                yield return Route(false);
#endif
            }
            finally
            {
                Time.captureFramerate = fps;
                if (keyboard.added) InputSystem.RemoveDevice(keyboard);
            }
        }

        void FailRoute(int code)
        {
            routeError = code;
#if C8_TRIAL_CAPTURE
            Application.Quit(code);
#endif
        }

#if C8_TRIAL_CAPTURE
        string output;
        int frames;
        string GardenRoute => System.Environment.GetEnvironmentVariable("C8_GARDEN_ROUTE");

        internal void StartSpan(C8Courtyard span)
        {
            yard = span;
            ownsLanguage = !NullSpace.Core.UiText.LanguageInMemory;
            if (ownsLanguage) NullSpace.Core.UiText.UseInMemoryLanguage(NullSpace.Core.UiLanguage.Chinese);
            input = yard.window.input;
            StartCapture();
        }

        void StartCapture()
        {
            output = System.Environment.GetEnvironmentVariable("C8_RECORD_DIR");
            if (string.IsNullOrEmpty(output)) { Application.Quit(2); return; }
            Directory.CreateDirectory(output);
            SavePath = Path.Combine(output,"trial.json");
            keyboard = InputSystem.AddDevice<Keyboard>();
            Time.captureFramerate = 30;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;
            string mode = System.Environment.GetEnvironmentVariable("C8_P4_PROFILE");
            profileMenu = yard.firstPlay && mode=="menu";
            if (yard.firstPlay && (mode=="1" || profileMenu))
            {
                Time.captureFramerate = 60;
                Application.targetFrameRate = -1;
                recording = profiling = true;
                Debug.Log($"[P4 profile] {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}");
            }
            else StartCoroutine(Record());
            StartCoroutine(Route(System.Environment.GetEnvironmentVariable("C8_WRONG") == "1"));
        }

        // These samples arrive several frames late. Keep the hardware timestamp
        // separate from the frame we received it on. Write only after the route.
        readonly FrameTiming[] frameSample = new FrameTiming[1];
        readonly List<(int frame, FrameTiming sample, Vector3 feet, int collections)> devices = new(16000);
        // macOS reports CPU consumed by this thread only. A frame can be
        // long in wall time even if the main thread did little CPU work.
#if UNITY_STANDALONE_OSX
        [System.Runtime.InteropServices.DllImport("libSystem.B.dylib")]
        static extern ulong clock_gettime_nsec_np(int clockId);
        const int ThreadCpuClock = 16; // Darwin CLOCK_THREAD_CPUTIME_ID
        ulong lastCpu;
        readonly List<(int frame,double ms)> cpu = new(16000);
#endif
        double lastTime;
        readonly List<(int frame,double ms)> timings = new(16000);
        readonly List<(int frame,string action)> marks = new(128);

        partial void Measure(string action)
        {
            if (profiling) marks.Add((Time.frameCount,action));
            else if (tour) Debug.Log($"[C8 tour] {frames} {action}");
        }

        // Early Update to early Update, wall clock, with no ReadPixels, JPEG or trace writes en route.
        void Update()
        {
            if (!profiling) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (lastTime>0) timings.Add((Time.frameCount-1,(now-lastTime)*1000));
            lastTime = now;
#if UNITY_STANDALONE_OSX
            ulong ticks = clock_gettime_nsec_np(ThreadCpuClock);
            if (lastCpu!=0) cpu.Add((Time.frameCount-1,(ticks-lastCpu)*.000001));
            lastCpu=ticks;
#endif
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1,frameSample)>0)
                devices.Add((Time.frameCount,frameSample[0],input.Motor.FeetPosition,System.GC.CollectionCount(0)));
            if (recording) return;
            profiling = false;
            using (var trace = new StreamWriter(Path.Combine(output,"devices.tsv")))
            {
                trace.WriteLine("receivedFrame\tstart\tmainMs\trenderMs\tgpuMs\twaitMs\tx\ty\tz\tgc");
                foreach (var (frame,s,feet,gc) in devices)
                    trace.WriteLine(System.FormattableString.Invariant($"{frame}\t{s.frameStartTimestamp}\t{s.cpuMainThreadFrameTime:F4}\t{s.cpuRenderThreadFrameTime:F4}\t{s.gpuFrameTime:F4}\t{s.cpuMainThreadPresentWaitTime:F4}\t{feet.x:F3}\t{feet.y:F3}\t{feet.z:F3}\t{gc}"));
            }
#if UNITY_STANDALONE_OSX
            using (var trace = new StreamWriter(Path.Combine(output,"thread.tsv")))
                foreach (var t in cpu) trace.WriteLine(System.FormattableString.Invariant($"{t.frame}\t{t.ms:F4}"));
#endif
            using (var trace = new StreamWriter(Path.Combine(output,"frames.tsv")))
                foreach (var t in timings) trace.WriteLine(System.FormattableString.Invariant($"{t.frame}\t{t.ms:F4}"));
            using (var trace = new StreamWriter(Path.Combine(output,"events.tsv")))
                foreach (var e in marks) trace.WriteLine($"{e.frame}\t{e.action}");
            Debug.Log($"[P4 profile] {timings.Count} frames, {marks.Count} events, exit={yard.Reached}");
            if (!campaign) Application.Quit(yard.Reached ? 0 : 1);
        }

        bool tour;
        IEnumerator Record()
        {
            yield return null;
            var image = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var end = new WaitForEndOfFrame();
            recording = true;
            while (recording)
            {
                yield return end;
                if (campaign && Time.frameCount % (tour ? 2 : 4) != 0) continue;
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
                File.WriteAllBytes(Path.Combine(output,$"{frames++:D5}.jpg"),image.EncodeToJPG(93));
            }
            Debug.Log($"[C8 capture] complete frames={frames} exit={yard.Reached}");
            if (!campaign) Application.Quit((yard.Reached || returned) && frames > 0 ? 0 : 1);
        }

#else
        string GardenRoute => null;
#endif

        void KeyDown(params Key[] keys) => InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));

        IEnumerator Tap(Key key)
        {
            KeyDown(key);
            yield return null;
            KeyDown();
            yield return new WaitForSeconds(.28f);
        }

        IEnumerator Look(float yaw,float pitch=0)
        {
            var cam = input.PlayerCamera;
            float angle = Mathf.DeltaAngle(input.Motor.transform.eulerAngles.y,yaw);
            float initial = cam.Pitch;
            int n = Mathf.Max(10,Mathf.CeilToInt(Mathf.Abs(angle)/4));
#if C8_TRIAL_CAPTURE
            if (tour) n=Mathf.Max(27,Mathf.CeilToInt(Mathf.Abs(angle)*.86f));
#endif
            float prev = 0;
            for (int i=1;i<=n;i++)
            {
                float t = Mathf.SmoothStep(0,1,(float)i/n);
                cam.AddLookDegrees(new Vector2((t-prev)*angle,0));
                cam.SetPitch(Mathf.Lerp(initial,pitch,t));
                prev = t;
                yield return null;
            }
        }

        IEnumerator Walk(float goal,bool z=false)
        {
            float Axis() => z ? input.Motor.FeetPosition.z : input.Motor.FeetPosition.x;
            float sign = Mathf.Sign(goal-Axis());
            yield return Look(z ? (sign > 0 ? 0 : 180) : 90*sign);
            KeyDown(Key.W);
            float end = Time.time+(Garden ? 26 : 7);
            while ((goal-Axis())*sign > .19f && Time.time < end) yield return null;
            KeyDown();
            yield return new WaitForSeconds(.32f);
            Debug.Log($"[C8 capture] walk to {goal} feet={input.Motor.FeetPosition:F3}");
            if (Mathf.Abs(goal-Axis()) > .22f) FailRoute(3);
        }

        IEnumerator FrameMountain(bool leaf)
        {
            yield return Walk(-1.64f,true);
            yield return Look(leaf ? 214 : 146);
            yield return new WaitForSeconds(.8f);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.1f);
            yield return Tap(Key.D);
            yield return new WaitForSeconds(1.2f);
            if (leaf)
            {
                yield return Tap(Key.D);
                yield return new WaitForSeconds(1.5f);
            }
            yield return Tap(Key.R);
            yield return Walk(0,true);
            yield return Look(90,14);
            yield return new WaitForSeconds(.8f);
        }

        IEnumerator LakeWalk()
        {
            yield return Look(42,20);
            yield return new WaitForSeconds(1.2f);
            yield return Walk(-1.6f,true);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(.6f);
            yield return Tap(Key.D);
            yield return new WaitForSeconds(.8f);
            yield return Tap(Key.R);
            yield return Walk(0,true);
#if C8_TRIAL_CAPTURE
            if (campaign && !profiling)
            {
                var mid = Path.Combine(output,"mid");
                Directory.CreateDirectory(mid);
                foreach (var file in new[]{SavePath, GameProgress.FilePath})
                    File.Copy(file,Path.Combine(mid,Path.GetFileName(file)),true);
            }
#endif
            yield return Walk(82);
            yield return Look(-90,24);
            yield return new WaitForSeconds(.7f);
            yield return Walk(2,true);
            yield return Walk(85.75f);
            yield return Look(0,14);
            yield return Tap(Key.E);
            if (yard.crossing.Current!=Piece.None) { FailRoute(5); yield break; }
            yield return Walk(82);
            yield return Walk(0,true);
            yield return Look(-90,24);
            yield return new WaitForSeconds(1.5f);
            yield return Walk(2,true);
            yield return Walk(86);
            yield return Walk(-1.6f,true);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(.8f);
            yield return Tap(Key.D);
            yield return new WaitForSeconds(1.5f);
            yield return Tap(Key.W);
            yield return new WaitForSeconds(1.3f);
            yield return Tap(Key.R);
            yield return Walk(0,true);
            yield return Walk(97.5f);
            yield return Look(90,-21);
            yield return new WaitForSeconds(1.4f);
            yield return Walk(-1.6f,true);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.3f);
            yield return Tap(Key.R);
            yield return Walk(0,true);
            yield return Look(90,-21);
            yield return new WaitForSeconds(.85f);
            yield return Walk(105);
            yield return new WaitForSeconds(1);
            yield return Look(0,13);
            yield return new WaitForSeconds(.9f);
            yield return Tap(Key.E);
            yield return Look(90);
            yield return Walk(111);
            if (Garden) yield break;
            yield return new WaitForSeconds(1.8f);
            recording=false;
        }

        IEnumerator SpanWalk()
        {
            foreach (var piece in new[] { Piece.Single, Piece.GardenSide, Piece.Garden })
            {
                yield return Tap(Key.E);
                if (piece!=Piece.Single) yield return Tap(Key.D);
                yield return new WaitForSeconds(2);
                yield return Tap(Key.R);
                if (yard.window.Current!=piece) { FailRoute(4); yield break; }
                Debug.Log($"[C8 capture] placed {piece}");
                yield return Look(0,18);
                yield return new WaitForSeconds(1);
                if (piece!=Piece.Garden) yield return Look(-90);
            }
            yield return Look(0,12);
            yield return Walk(32.4f,true);
            yield return Walk(29.4f);
            yield return Walk(51.6f,true);
            yield return Walk(23.4f);
            yield return Walk(63,true);
            yield return Look(180,12);
            yield return Walk(51.6f,true);
            yield return Walk(29.4f);
            yield return Walk(32.4f,true);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            yield return new WaitForSeconds(1);
            recording = false;
        }

        IEnumerator EarlyVisit()
        {
            // The octagonal study post occupies the centre line of the high
            // walk. Use the opening between it and the last rain post both ways.
            float approach=campaign ? 18.86f : 18.25f;
            yield return Walk(-5.6f);
            yield return Walk(approach,true);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            yield return Look(0,-6);
            yield return new WaitForSeconds(1);
            yield return Look(-90,17);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1);
            yield return Tap(Key.D);
            yield return new WaitForSeconds(2);
            yield return Tap(Key.R);
            if (yard.model.Current!=Piece.GardenSide) { FailRoute(6); yield break; }
            yield return Look(22,16);
            yield return new WaitForSeconds(1);
            yield return Look(113,0);
            yield return new WaitForSeconds(1);
            yield return Walk(approach,true);
            yield return Walk(-5.6f);
            yield return Walk(0,true);
#if C8_TRIAL_CAPTURE
            if (campaign)
            {
                if (yard.Reached || yard.model.axis.Open || input.Motor.GroundCollider!=yard.nearBank)
                    FailRoute(11);
                yield break;
            }
#endif
            yield return Walk(-1.38f);
            yield return Look(180);
            yield return Tap(Key.E);
            yield return Tap(Key.D);
            yield return Tap(Key.R);
            yield return Walk(14);
            returned=!yard.Reached && !yard.model.axis.Open && input.Motor.GroundCollider==yard.farBank;
            recording=false;
        }

        IEnumerator Finale()
        {
#if C8_TRIAL_CAPTURE
            if (tour)
            {
                yield return Look(88,-12);
                yield return Look(10,9);
                yield return Walk(8,true);
                yield return Look(-50,20);
                yield return Look(-95,6);
                yield return Walk(100);
                yield return Look(81,-4);
                yield return Look(-90,4);
                yield return Walk(34);
            }
            else
#endif
                yield return Walk(8,true);
            yield return Walk(28.4f);
#if C8_TRIAL_CAPTURE
            if (tour)
            {
                yield return Walk(13,true);
                yield return Look(52,-9);
                yield return Look(-32,11);
            }
#endif
            yield return Walk(19.55f,true);
            yield return Look(0,8);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.8f);
            yield return Tap(Key.D);
            yield return new WaitForSeconds(1.6f);
            yield return Tap(Key.R);
            if (!yard.model.axis.Aligned) { FailRoute(7); yield break; }
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
#if C8_TRIAL_CAPTURE
            if (tour) yield return Look(92,0);
#endif
            yield return Look(-90,17);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.4f);
            // On the second visit the still-borrowed sideways garden preselects the whole garden.
            if (GardenRoute!="early") yield return Tap(Key.D);
            yield return new WaitForSeconds(1.8f);
            yield return Tap(Key.R);
            if (GardenRoute=="replace")
            {
                yield return Look(0,8);
                yield return new WaitForSeconds(1);
                yield return Look(-90,17);
                yield return Tap(Key.E);
                yield return Tap(Key.A);
                yield return new WaitForSeconds(1.3f);
                yield return Tap(Key.R);
                if (yard.model.Current!=Piece.Single) { FailRoute(8); yield break; }
                yield return Walk(40,true);
                yield return Look(0,20);
                yield return new WaitForSeconds(1.5f);
                yield return Walk(20.9f,true);
                yield return Look(-90,17);
                yield return Tap(Key.E);
                yield return Tap(Key.D);
                yield return new WaitForSeconds(1.2f);
                yield return Tap(Key.R);
            }
            if (yard.model.Current!=Piece.Garden) { FailRoute(9); yield break; }
            yield return Walk(32.4f,true);
            yield return Walk(29.4f);
#if C8_TRIAL_CAPTURE
            if (GardenRoute=="edge")
            {
                // Reach both sides using the motor, stop, look down, then
                // retrace the same stretch before rejoining the main route.
                yield return Walk(28.96f);
                yield return Walk(40.2f,true);
                yield return Look(-102,37);
                yield return new WaitForSeconds(1);
                yield return Walk(29.84f);
                yield return Walk(44,true);
                yield return Look(92,21);
                yield return Walk(36,true);
                yield return Look(-61,24);
                yield return Walk(29.4f);
            }
#endif
            yield return Walk(51.6f,true);
            yield return Walk(23.4f);
            yield return Walk(65,true);
            yield return Look(0,-32);
            yield return new WaitForSeconds(1.4f);
            yield return Look(-143,5);
            yield return new WaitForSeconds(2);
            yield return Look(180,7);
            yield return new WaitForSeconds(1.5f);
#if C8_TRIAL_CAPTURE
            if (campaign && GardenRoute=="replace")
            {
                yield return Walk(51.6f,true);
                yield return Walk(29.4f);
                yield return Walk(32.4f,true);
                yield return Walk(23.4f);
                yield return Walk(20.9f,true);
                if (!yard.Reached || input.Motor.GroundCollider!=yard.study) FailRoute(12);
            }
#endif
            recording=false;
        }

        void SubmitMenu(string id)
        {
            var button = yard.hud.rootVisualElement.Q<Button>(id);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        IEnumerator Route(bool wrong)
        {
            if (profileMenu)
            {
                for (int i=0; i<12; i++) yield return null;
                Measure("new-trial");
                SubmitMenu("NewTrial");
                yield return null;
                if (GamePause.IsPaused) { FailRoute(10); yield break; }
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Measure("playing");
            }
            yield return new WaitForSeconds(1.8f);
            if (profiling) Debug.Log($"[P4 profile] vSync={QualitySettings.vSyncCount} target={Application.targetFrameRate}");
            if (yard.spanProbe) { yield return SpanWalk(); yield break; }
            if (Garden)
            {
                if (GardenRoute=="early")
                {
                    yield return EarlyVisit();
                    if (!campaign) yield break;
                }
                yield return Walk(-1.38f);
            }
            if (Lake && !Garden)
            {
                yield return LakeWalk();
                yield break;
            }
            yield return Look(80,-14);
            yield return new WaitForSeconds(1);
            yield return Look(180);
            if (yard.firstPlay && !campaign && !profiling)
            {
                GamePause.Pause();
                yield return null;
                SubmitMenu("Hint");
                for (int i=0;i<60;i++) yield return null;
                GamePause.Resume();
                yield return null;
                yield return Tap(Key.Tab);
                yield return new WaitForSeconds(2);
            }
            Measure("enter A");
            yield return Tap(Key.E);
            yield return new WaitForSeconds(.9f);
            if (wrong)
            {
                yield return Tap(Key.R);
                yield return Walk(4.63f);
                yield return Look(75,18);
                yield return new WaitForSeconds(1.4f);
                yield return Walk(-1.38f);
                yield return Look(180);
                yield return Tap(Key.E);
            }
            else yield return Tap(Key.D);
            yield return new WaitForSeconds(1.15f);
            yield return Tap(Key.R);
            if (yard.window.Current != Piece.Bridge) { FailRoute(4); yield break; }
            if (yard.firstPlay && !campaign && !profiling)
            {
                yield return Walk(6);
                yield return Tap(Key.Tab);
                yield return new WaitForSeconds(2);
                yield return Tap(Key.Tab);
                if (System.Environment.GetEnvironmentVariable("C8_SHORT")=="1")
                {
                    returned=true;
                    recording=false;
                    yield break;
                }
            }
            yield return Walk(14);
            yield return Walk(-1.86f,true);
            yield return Look(212);
            yield return new WaitForSeconds(.85f);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.4f);
            yield return Tap(Key.R);
            if (yard.secondWindow.Current != Piece.Stairs) { FailRoute(5); yield break; }
            yield return Walk(0,true);
            if (Mountain)
            {
                yield return Walk(26.55f);
                yield return FrameMountain(false);
                yield return Walk(39.5f);
                yield return FrameMountain(true);
                if (Garden)
                {
                    yield return Walk(66.5f);
                    yield return LakeWalk();
                    yield return Finale();
                    yield break;
                }
                yield return Walk(61.3f);
                yield return new WaitForSeconds(2);
                recording = false;
                yield break;
            }
            yield return Walk(20.7f);
            yield return Walk(1.8f,true);
            yield return Look(-90);
            yield return new WaitForSeconds(1.2f);
            yield return Look(90,14);
            yield return new WaitForSeconds(.8f);
            yield return Tap(Key.E);
            yield return Walk(2.4f,true);
            yield return Walk(11.2f);
            yield return new WaitForSeconds(2);
            recording = false;
        }
    }
}
