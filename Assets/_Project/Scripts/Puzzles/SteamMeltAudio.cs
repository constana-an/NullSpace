using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1 steam / ice sounds: the steam hiss loop at an exit door, and the ice's creak, drip, melt crash and refreeze
    /// crackle. 2026-12-02: each comes from <see cref="SoundBank"/> first (<see cref="SoundId.SteamHiss"/>,
    /// <see cref="SoundId.IceCreak"/>, <see cref="SoundId.IceDrip"/>, <see cref="SoundId.IceCrash"/>,
    /// <see cref="SoundId.IceCrackle"/>: CC0 clips, a fresh variant per call where the id has several); without a bank
    /// clip the original synthesis plays (built once and shared). Sources are 3D; loops are unregistered and multiply
    /// <see cref="AudioBus.Effective"/> themselves, one-shot sources are registered on the Sfx bus.
    /// </summary>
    public static class SteamMeltAudio
    {
        const int SampleRate = 44100;
        static AudioClip s_Hiss, s_Creak, s_Drip, s_Crash, s_Crackle;

        public static AudioClip Hiss => SoundBank.Pick(SoundId.SteamHiss) ?? SynthHissClip;
        public static AudioClip Creak => SoundBank.Pick(SoundId.IceCreak) ?? SynthCreakClip;
        public static AudioClip Drip => SoundBank.Pick(SoundId.IceDrip) ?? SynthDripClip;
        public static AudioClip Crash => SoundBank.Pick(SoundId.IceCrash) ?? SynthCrashClip;
        public static AudioClip Crackle => SoundBank.Pick(SoundId.IceCrackle) ?? SynthCrackleClip;

        // The synthesised fallbacks (also what plays with an empty bank).
        public static AudioClip SynthHissClip => s_Hiss != null ? s_Hiss : s_Hiss = SynthHiss();
        public static AudioClip SynthCreakClip => s_Creak != null ? s_Creak : s_Creak = SynthCreak();
        public static AudioClip SynthDripClip => s_Drip != null ? s_Drip : s_Drip = SynthDrip();
        public static AudioClip SynthCrashClip => s_Crash != null ? s_Crash : s_Crash = SynthCrash();
        public static AudioClip SynthCrackleClip => s_Crackle != null ? s_Crackle : s_Crackle = SynthCrackle();

        /// <summary>A 3D source on <paramref name="host"/> (linear-ish fall-off over a room or two).</summary>
        public static AudioSource Source3D(GameObject host, float minDistance, float maxDistance)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        /// <summary>2 s of breathy steam: band-passed noise (~2–7 kHz) with a slow flutter; the ends cross-fade so it loops.</summary>
        static AudioClip SynthHiss()
        {
            var r = new System.Random(6601);
            int count = 2 * SampleRate, fade = SampleRate / 5;
            var raw = new float[count + fade];
            float lowA = 1f - Mathf.Exp(-2f * Mathf.PI * 7000f / SampleRate);
            float highA = 1f - Mathf.Exp(-2f * Mathf.PI * 1800f / SampleRate);
            float low = 0f, slow = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float n = Noise(r);
                low += lowA * (n - low);           // low-pass at 7 kHz
                slow += highA * (low - slow);      // what is under 1.8 kHz
                float t = i / (float)SampleRate;
                float flutter = 0.75f + 0.15f * Mathf.Sin(2f * Mathf.PI * 1.5f * t) + 0.1f * Mathf.Sin(2f * Mathf.PI * 3.5f * t + 1.3f);
                raw[i] = (low - slow) * flutter + 0.15f * slow;
            }
            var data = new float[count];
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float s = raw[i];
                if (i < fade) s = Mathf.Lerp(raw[count + i], raw[i], i / (float)fade); // tail fades into the head
                data[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            return Finish("SteamHiss_Synth", data, peak, 0.8f);
        }

        /// <summary>A low, rubbing groan with a crackly onset (ice under stress).</summary>
        static AudioClip SynthCreak()
        {
            var r = new System.Random(6602);
            int count = (int)(0.55f * SampleRate);
            var data = new float[count];
            float peak = 0f, phase = 0f, noise = 0f;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * 900f / SampleRate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float f = 140f + 60f * Mathf.Sin(2f * Mathf.PI * 2.2f * t) + 30f * t;
                phase += 2f * Mathf.PI * f / SampleRate;
                noise += a * (Noise(r) - noise);
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t / 0.22f);
                // stick-slip: the tone is gated by a rough pulse train (~45 Hz), which makes it creak instead of hum
                float gate = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 45f * t + 0.3f * Mathf.Sin(9f * t))), 6f);
                float tick = r.NextDouble() < 0.0015 * Mathf.Exp(-t / 0.15f) ? Noise(r) * 3f : 0f;
                data[i] = env * (0.9f * Mathf.Sin(phase) * (0.35f + gate) + 0.5f * noise) + tick * env;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("IceCreak_Synth", data, peak, 0.7f);
        }

        /// <summary>A short water drop: a fast upward pitch "plip".</summary>
        static AudioClip SynthDrip()
        {
            int count = (int)(0.09f * SampleRate);
            var data = new float[count];
            float peak = 0f, phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float f = 900f + 1800f * (t / 0.09f);
                phase += 2f * Mathf.PI * f / SampleRate;
                data[i] = Mathf.Sin(phase) * Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t / 0.025f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("IceDrip_Synth", data, peak, 0.6f);
        }

        /// <summary>The block giving way: a broadband crack, glassy tinkles, then a soft whoosh of steam.</summary>
        static AudioClip SynthCrash()
        {
            var r = new System.Random(6604);
            int count = (int)(1.3f * SampleRate);
            var data = new float[count];
            float peak = 0f, low = 0f, mid = 0f;
            float la = 1f - Mathf.Exp(-2f * Mathf.PI * 300f / SampleRate);
            float ma = 1f - Mathf.Exp(-2f * Mathf.PI * 4000f / SampleRate);
            var tinkleF = new float[9]; var tinkleT = new float[9];
            for (int k = 0; k < tinkleF.Length; k++) { tinkleF[k] = 2200f + 3800f * (float)r.NextDouble(); tinkleT[k] = 0.03f + 0.45f * (float)r.NextDouble(); }
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate, n = Noise(r);
                low += la * (n - low);
                mid += ma * (n - mid);
                float crack = (n * 0.8f + low * 2.5f) * Mathf.Exp(-t / 0.06f);
                float tinkles = 0f;
                for (int k = 0; k < tinkleF.Length; k++)
                    if (t >= tinkleT[k]) { float u = t - tinkleT[k]; tinkles += Mathf.Sin(2f * Mathf.PI * tinkleF[k] * u) * Mathf.Exp(-u / 0.04f) * 0.35f; }
                float whoosh = (mid - low) * Mathf.Clamp01((t - 0.05f) / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.3f) / 0.35f) * 0.6f;
                data[i] = crack + tinkles + whoosh;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("IceCrash_Synth", data, peak, 0.9f);
        }

        /// <summary>Frost coming back: a sparse, bright crackle that thins out.</summary>
        static AudioClip SynthCrackle()
        {
            var r = new System.Random(6605);
            int count = (int)(0.6f * SampleRate);
            var data = new float[count];
            float peak = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float n = r.NextDouble() < 0.02 * Mathf.Exp(-t / 0.25f) ? Noise(r) : 0f;
                hp = 0.92f * (hp + n - prev); // crude high-pass: crisp ticks
                prev = n;
                data[i] = hp * 1.5f + 0.1f * Noise(r) * Mathf.Exp(-t / 0.08f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Finish("IceCrackle_Synth", data, peak, 0.5f);
        }

        static AudioClip Finish(string name, float[] data, float peak, float level)
        {
            float normalize = peak > 0f ? level / peak : 1f;
            for (int i = 0; i < data.Length; i++) data[i] *= normalize;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }
}
