using System;
using System.Collections.Generic;
using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// Procedural sounds of the chapter 4 props (no recorded material, no music): chalk friction, eraser rub, latch and
    /// window catch clicks, the courtyard air through an open window, a tape recorder's hiss / chime / listening-test
    /// beeps, a running tap. Clips are synthesised once per session and cached. One-shots go out at
    /// <see cref="AudioBus.Effective"/>(Sfx); loops with a moving gain write their own volume every frame
    /// (gain × bus, the AudioBus contract for dynamic owners).
    /// </summary>
    public static class PropAudio
    {
        public const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> s_Clips = new Dictionary<string, AudioClip>();

        /// <summary>A 3D source on <paramref name="go"/> (no doppler, linear fall-off to <paramref name="maxDistance"/>).</summary>
        public static AudioSource Source(GameObject go, float minDistance = 1f, float maxDistance = 14f, bool loop = false)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.priority = loop ? ChamberEngine.DecorLoopPriority : ChamberEngine.SfxPriority;
            s.volume = 0f;
            return s;
        }

        public static void OneShot(AudioSource s, AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (s == null || clip == null) return;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume * AudioBus.Effective(AudioBusId.Sfx));
        }

        /// <summary>Starts / keeps a loop and sets its gain (0 stops it).</summary>
        public static void LoopGain(AudioSource s, AudioClip clip, float gain, AudioBusId bus = AudioBusId.Sfx)
        {
            if (s == null) return;
            if (gain <= 1e-4f)
            {
                if (s.isPlaying) s.Stop();
                s.volume = 0f;
                return;
            }
            if (s.clip != clip) s.clip = clip;
            if (!s.isPlaying) s.Play();
            s.volume = gain * AudioBus.Effective(bus);
        }

        static AudioClip Get(string name, Func<float[]> make)
        {
            if (s_Clips.TryGetValue(name, out AudioClip c) && c != null) return c;
            float[] data = make();
            float peak = 0f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0f) for (int i = 0; i < data.Length; i++) data[i] *= 0.85f / peak;
            c = AudioClip.Create("Prop_" + name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            s_Clips[name] = c;
            return c;
        }

        static float Alpha(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);
        static float White(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        /// <summary>Loop helper: synthesise seconds + 0.25 s and crossfade the tail into the head.</summary>
        static float[] Loop(float seconds, Func<int, float> sample)
        {
            int cross = Rate / 4, n = Mathf.CeilToInt(seconds * Rate) + cross;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = sample(i);
            return SynthLoop.Trim(d, cross);
        }

        // ------------------------------------------------------------------------------------------ chalk / eraser

        /// <summary>Dry chalk on slate: bright band of noise with granular crackle (the stick catching on the grain).</summary>
        public static AudioClip ChalkScratch => Get("ChalkScratch", () =>
        {
            var r = new System.Random(4711);
            float hp = 0f, bp = 0f, grit = 0f;
            float aLow = Alpha(5200f), aHigh = Alpha(1400f);
            return Loop(2f, i =>
            {
                float w = White(r);
                hp += aHigh * (w - hp);
                float band = w - hp;               // high-passed
                bp += aLow * (band - bp);          // low-passed again: 1.4–5.2 kHz
                if (r.NextDouble() < 0.0016) grit = 1f;
                grit *= 0.9965f;
                float t = i / (float)Rate;
                float chatter = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 9f * t));
                return bp * (0.35f + 0.65f * grit) * chatter;
            });
        });

        /// <summary>Felt eraser rub: soft low noise.</summary>
        public static AudioClip EraserRub => Get("EraserRub", () =>
        {
            var r = new System.Random(812);
            float lp = 0f, lp2 = 0f, hp = 0f;
            float a = Alpha(900f), a2 = Alpha(1600f), h = Alpha(150f);
            return Loop(2f, i =>
            {
                float w = White(r);
                lp += a * (w - lp);
                lp2 += a2 * (lp - lp2);
                hp += h * (lp2 - hp);
                return lp2 - hp;
            });
        });

        /// <summary>Picking up / putting down a small object: short dull tap.</summary>
        public static AudioClip Tap => Get("Tap", () => Knock(0.08f, 1800f, 0.012f, 77));

        static float[] Knock(float seconds, float cutoff, float decay, int seed)
        {
            var r = new System.Random(seed);
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            float lp = 0f, a = Alpha(cutoff);
            for (int i = 0; i < n; i++)
            {
                lp += a * (White(r) - lp);
                d[i] = lp * Mathf.Exp(-(i / (float)Rate) / decay);
            }
            return d;
        }

        /// <summary>Metal click: a few inharmonic partials with a fast decay plus a noise transient.</summary>
        static void Click(float[] d, float at, float[] partials, float decay, float level, int seed)
        {
            var r = new System.Random(seed);
            int start = Mathf.RoundToInt(at * Rate);
            float hp = 0f, a = Alpha(3000f);
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                if (t > decay * 8f) break;
                float v = 0f;
                for (int k = 0; k < partials.Length; k++)
                    v += Mathf.Sin(2f * Mathf.PI * partials[k] * t) * Mathf.Exp(-t / (decay * (1f - 0.12f * k))) / (k + 1);
                float w = White(r);
                hp += a * (w - hp);
                v += (w - hp) * Mathf.Exp(-t / 0.002f) * 1.5f;
                d[i] += v * level;
            }
        }

        /// <summary>Cabinet door: the magnetic catch lets go (click) then the light glazed door knocks its stop.</summary>
        public static AudioClip CabinetOpen => Get("CabinetOpen", () =>
        {
            var d = new float[Mathf.CeilToInt(0.35f * Rate)];
            Click(d, 0.0f, new[] { 2650f, 4130f, 6900f }, 0.012f, 0.8f, 3);
            float[] k = Knock(0.12f, 700f, 0.03f, 4);
            for (int i = 0; i < k.Length; i++) d[i + Rate / 7] += k[i] * 0.35f;
            return d;
        });

        /// <summary>Cabinet door shut: wooden thump, glass rattle, catch click.</summary>
        public static AudioClip CabinetClose => Get("CabinetClose", () =>
        {
            var d = new float[Mathf.CeilToInt(0.3f * Rate)];
            float[] k = Knock(0.15f, 600f, 0.035f, 5);
            for (int i = 0; i < k.Length; i++) d[i] += k[i];
            Click(d, 0.018f, new[] { 3100f, 5200f, 7400f }, 0.008f, 0.5f, 6);
            Click(d, 0.03f, new[] { 2400f, 3800f }, 0.01f, 0.6f, 7);
            return d;
        });

        /// <summary>Steel window catch: a crisp bright snap, a short slide of the bolt, a second tick.</summary>
        public static AudioClip WindowLatch => Get("WindowLatch", () =>
        {
            var d = new float[Mathf.CeilToInt(0.32f * Rate)];
            Click(d, 0.0f, new[] { 3400f, 5900f, 8700f, 11200f }, 0.018f, 1f, 11);
            var r = new System.Random(12);
            float bp = 0f, hp = 0f, a = Alpha(6000f), h = Alpha(2200f);
            int s0 = Mathf.RoundToInt(0.03f * Rate), s1 = Mathf.RoundToInt(0.11f * Rate);
            for (int i = s0; i < s1; i++)
            {
                float w = White(r);
                hp += h * (w - hp);
                bp += a * ((w - hp) - bp);
                float env = Mathf.Sin(Mathf.PI * (i - s0) / (float)(s1 - s0));
                d[i] += bp * env * 0.35f;
            }
            Click(d, 0.115f, new[] { 4100f, 7300f }, 0.01f, 0.55f, 13);
            return d;
        });

        /// <summary>Courtyard air through a gap: wind with slow gusts, a far playground murmur, the odd ball bounce.</summary>
        public static AudioClip Courtyard => Get("Courtyard", () =>
        {
            var r = new System.Random(2027);
            float w1 = 0f, w2 = 0f, m1 = 0f, m2 = 0f;
            float aw = Alpha(420f), aw2 = Alpha(90f), am = Alpha(900f), am2 = Alpha(260f);
            const float seconds = 12f;
            var bounces = new List<(float t, float amp)>();
            for (float t = 1.3f; t < seconds; t += 2.6f + (float)r.NextDouble() * 2.5f) bounces.Add((t, 0.5f + (float)r.NextDouble() * 0.5f));
            return Loop(seconds, i =>
            {
                float t = i / (float)Rate;
                float n = White(r);
                w1 += aw * (n - w1);
                w2 += aw2 * (w1 - w2);
                float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / seconds) + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t / seconds + 1.1f);
                float wind = (w1 - w2) * gust * 1.6f;
                float n2 = White(r);
                m1 += am * (n2 - m1);
                m2 += am2 * (m1 - m2);
                float voices = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.75f * t) * Mathf.Sin(2f * Mathf.PI * 0.23f * t + 0.4f);
                float murmur = (m1 - m2) * (0.25f + 0.35f * voices * voices);
                float ball = 0f;
                foreach (var (bt, amp) in bounces)
                {
                    float dt = t - bt;
                    if (dt < 0f || dt > 0.08f) continue;
                    ball += Mathf.Sin(2f * Mathf.PI * 140f * dt) * Mathf.Exp(-dt / 0.02f) * amp * 0.25f;
                }
                return wind + murmur + ball;
            });
        });

        // ------------------------------------------------------------------------------------------ tape recorder

        /// <summary>Piano-key mechanism of a cassette deck (play / stop).</summary>
        public static AudioClip TapeKey => Get("TapeKey", () =>
        {
            var d = new float[Mathf.CeilToInt(0.22f * Rate)];
            float[] k = Knock(0.12f, 1300f, 0.02f, 21);
            for (int i = 0; i < k.Length; i++) d[i] += k[i];
            Click(d, 0.004f, new[] { 1900f, 3300f }, 0.01f, 0.45f, 22);
            Click(d, 0.06f, new[] { 1500f, 2700f }, 0.012f, 0.3f, 23);
            return d;
        });

        /// <summary>Length of one pass of the tape program (s).</summary>
        public const float TapeProgramSeconds = 18f;

        /// <summary>
        /// One pass of the "school broadcast / listening test" tape (loops while playing): hiss and motor hum throughout,
        /// a rising four-tone chime (the broadcast before an announcement), a listening-test start beep, two section
        /// beeps, a falling chime. Every tone wobbles a little (wow / flutter). No speech, no music.
        /// </summary>
        public static AudioClip TapeProgram => Get("TapeProgram", () =>
        {
            var r = new System.Random(1985);
            float hp = 0f, lp = 0f, ah = Alpha(2500f), al = Alpha(9000f);
            var tones = new List<(float at, float hz, float len, float bell)>();
            float[] up = { 523.25f, 659.25f, 783.99f, 1046.5f }, down = { 1046.5f, 783.99f, 659.25f, 523.25f };
            for (int k = 0; k < 4; k++) tones.Add((1.0f + k * 0.45f, up[k], 1.4f, 1f));
            tones.Add((5.0f, 1000f, 0.45f, 0f));                      // broadcast test tone
            // warm tape-warbled afternoon piano interlude (Fmaj7: F4, A4, C5, E5, C5)
            tones.Add((6.0f, 349.23f, 1.3f, 0.8f));
            tones.Add((6.6f, 440.00f, 1.3f, 0.8f));
            tones.Add((7.2f, 523.25f, 1.4f, 0.8f));
            tones.Add((7.8f, 659.25f, 1.6f, 0.8f));
            tones.Add((8.6f, 523.25f, 1.4f, 0.8f));
            tones.Add((10.4f, 1000f, 0.22f, 0f));                     // section beep
            tones.Add((10.8f, 1000f, 0.22f, 0f));
            for (int k = 0; k < 4; k++) tones.Add((13.6f + k * 0.45f, down[k], 1.6f, 1f));
            return Loop(TapeProgramSeconds, i =>
            {
                float t = i / (float)Rate;
                float w = White(r);
                hp += ah * (w - hp);
                lp += al * ((w - hp) - lp);
                float hiss = lp * 0.11f;
                float hum = (Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.3f) * 0.012f;
                float wow = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 0.6f * t) + 0.0015f * Mathf.Sin(2f * Mathf.PI * 7.3f * t);
                float v = hiss + hum;
                foreach (var (at, hz, len, bell) in tones)
                {
                    float dt = t - at;
                    if (dt < 0f || dt > len) continue;
                    float ph = 2f * Mathf.PI * hz * wow * dt;
                    float s;
                    if (bell > 0f)
                    {
                        // struck chime: fundamental, a soft octave and a slightly sharp 3rd partial
                        s = (Mathf.Sin(ph) + 0.35f * Mathf.Sin(2f * ph) + 0.12f * Mathf.Sin(3.01f * ph)) * Mathf.Exp(-dt / 0.55f)
                            * Mathf.Min(1f, dt / 0.004f) * 0.32f;
                    }
                    else
                    {
                        float edge = Mathf.Min(1f, Mathf.Min(dt, len - dt) / 0.008f);
                        s = Mathf.Sin(ph) * edge * 0.22f;
                    }
                    v += s * 0.8f;                        // the cheap speaker: a bit duller than the source
                }
                return v;
            });
        });

        // ------------------------------------------------------------------------------------------ tap

        /// <summary>Tap handle turned (a short rubbery squeak and a pipe knock).</summary>
        public static AudioClip TapTurn => Get("TapTurn", () =>
        {
            var d = new float[Mathf.CeilToInt(0.25f * Rate)];
            for (int i = 0; i < Mathf.RoundToInt(0.12f * Rate); i++)
            {
                float t = i / (float)Rate;
                float hz = 900f + 500f * t / 0.12f;
                d[i] += Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Sin(Mathf.PI * t / 0.12f) * 0.25f
                        * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 60f * t));
            }
            float[] k = Knock(0.1f, 500f, 0.03f, 31);
            for (int i = 0; i < k.Length; i++) d[i + Rate / 10] += k[i] * 0.6f;
            return d;
        });

        /// <summary>Running water into a basin: broadband splash plus random bubble chirps.</summary>
        public static AudioClip Water => Get("Water", () =>
        {
            var r = new System.Random(606);
            float lp = 0f, hp = 0f, a = Alpha(3800f), h = Alpha(300f);
            const float seconds = 4f;
            var bubbles = new List<(float t, float hz, float len)>();
            for (float t = 0f; t < seconds + 0.25f; t += 0.006f + (float)r.NextDouble() * 0.03f)
                bubbles.Add((t, 500f + (float)r.NextDouble() * 1800f, 0.01f + (float)r.NextDouble() * 0.03f));
            int b0 = 0;
            return Loop(seconds, i =>
            {
                float t = i / (float)Rate;
                float w = White(r);
                lp += a * (w - lp);
                hp += h * (lp - hp);
                float v = (lp - hp) * 0.7f;
                while (b0 < bubbles.Count && bubbles[b0].t + bubbles[b0].len < t) b0++;
                for (int k = b0; k < bubbles.Count && bubbles[k].t <= t; k++)
                {
                    float dt = t - bubbles[k].t;
                    if (dt > bubbles[k].len) continue;
                    float hz = bubbles[k].hz * (1f + 2.5f * dt / bubbles[k].len);
                    v += Mathf.Sin(2f * Mathf.PI * hz * dt) * Mathf.Exp(-dt / (bubbles[k].len * 0.4f)) * 0.22f;
                }
                return v;
            });
        });
    }
}
