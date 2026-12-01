using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1, levels with steam (lead 2026-12-01: frame spikes on the first steam / melt). The melt sounds
    /// are synthesised the first time each one plays (<see cref="SteamMeltAudio"/>: lazy statics, ~47 ms for all five in
    /// a macOS development build), which landed in the frames where the ice starts to creak and gives way (measured
    /// 50 ms / 33 ms spikes). This builds them at level start, under the opening fade. Measured alongside: drawing every
    /// SnowInn material (and particle / line layouts) once at level start changed nothing, so the spikes are not shader
    /// compilation and there is no shader warm-up. <c>-nomeltprewarm</c> skips it (A/B).
    /// </summary>
    public sealed class SnowInnMeltPrewarm : MonoBehaviour
    {
        public const string ObjectName = "SnowInnMeltPrewarm";

        void Start()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a == "-nomeltprewarm") return;
            float t0 = Time.realtimeSinceStartup;
            AudioClip[] clips = { SteamMeltAudio.Hiss, SteamMeltAudio.Creak, SteamMeltAudio.Drip, SteamMeltAudio.Crash, SteamMeltAudio.Crackle };
            Debug.Log($"[SnowInnMeltPrewarm] synthesised {clips.Length} melt sounds ({(Time.realtimeSinceStartup - t0) * 1000f:F0} ms)");
        }
    }
}
