using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Build-only frame recorder for making playthrough videos (2026-11-27): <c>-record &lt;dir&gt;</c> saves every
    /// rendered frame (game view + UI) as <c>frame_000000.jpg</c> … and runs the game on a fixed step
    /// (<see cref="Time.captureFramerate"/> = <c>-recordFps</c>, default 30), so the frames make a smooth video at that rate
    /// however slow the capture is (<see cref="NullSpace.Core.GameClock"/> already follows a fixed step). Combine with
    /// <c>-autoplay</c> and a windowed run (frames need a window; not with <c>-nographics</c>), then encode, e.g.
    /// <c>ffmpeg -framerate 30 -i frame_%06d.jpg -c:v libx264 -pix_fmt yuv420p out.mp4</c>. Add <c>-recordAudio</c> for a WAV of the game mix at the same fixed step. <c>-recordQuality</c> = JPG quality (default 85).
    /// </summary>
    public sealed class FrameRecorder : MonoBehaviour
    {
        public const string Argument = "-record";

        string m_Dir;
        int m_Quality = 85;
        int m_Frame;
        FrameAudioCapture m_Audio;

        // Capture-only. Leave prompts, input, puzzle state and scene transitions running.
        internal static bool CleanView { get; private set; }

        /// <summary>True in a player started with <c>-record</c>: the game runs on a fixed step, slower than real time.</summary>
        internal static bool Recording { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCapture() { CleanView = false; Recording = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Argument);
            if (Application.isEditor || i < 0 || i + 1 >= args.Length) return;
            Recording = true;
            int fps = 30;
            int q = Array.IndexOf(args, "-recordFps");
            if (q >= 0 && q + 1 < args.Length) int.TryParse(args[q + 1], out fps);
            var go = new GameObject(nameof(FrameRecorder));
            DontDestroyOnLoad(go);
            var rec = go.AddComponent<FrameRecorder>();
            CleanView = Array.IndexOf(args, "-recordClean") >= 0;
            rec.m_Dir = args[i + 1];
            q = Array.IndexOf(args, "-recordQuality");
            if (q >= 0 && q + 1 < args.Length) int.TryParse(args[q + 1], out rec.m_Quality);
            Directory.CreateDirectory(rec.m_Dir);
            Time.captureFramerate = Mathf.Clamp(fps, 10, 120);
            if (Array.IndexOf(args, "-recordAudio") >= 0)
                rec.m_Audio = new FrameAudioCapture(Path.Combine(rec.m_Dir, "mix.wav"));
            Debug.Log($"[Record] frames to {rec.m_Dir} at {Time.captureFramerate} fps (fixed step), quality {rec.m_Quality}");
        }

        IEnumerator Start()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                m_Audio?.WriteFrame();
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    File.WriteAllBytes(Path.Combine(m_Dir, $"frame_{m_Frame:D6}.jpg"), tex.EncodeToJPG(m_Quality));
                    if (m_Frame == 0) Debug.Log($"[Record] frame size {tex.width}x{tex.height} firstEngineFrame={Time.frameCount}");
                    m_Frame++;
                }
                finally
                {
                    Destroy(tex);
                }
            }
        }

        void OnDestroy() => m_Audio?.Dispose();

        void OnApplicationQuit() => Debug.Log($"[Record] {m_Frame} frame(s) written");
    }
}
