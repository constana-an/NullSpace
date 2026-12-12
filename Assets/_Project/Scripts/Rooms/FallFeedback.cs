using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Rooms
{
    /// <summary>
    /// SYS-26 fall feedback (Levels_v0.2 §5.9), one scene object in every level. Reads the player's speed along the
    /// gravity direction and drives:
    ///  - a procedural wind loop (S8C: the synthesised FallWind — no bank clip; its audible level is the signal below
    ///    multiplied by AudioBus.Effective(Sfx), so the Effects setting applies; the source is not registered because
    ///    its level changes every frame): volume 0 below 4 m/s, rising linearly to 1 at the 20 m/s terminal speed,
    ///    with the playback pitch rising alongside;
    ///  - the HUD speed lines (<see cref="SpeedLinesView"/>): 0 below 8 m/s, linear to 1 at 20 m/s, and pinned to 0
    ///    while the comfort setting is "reduced motion" (the fade-based rotation comfort, reused as the motion
    ///    comfort switch per the S9B contract).
    /// Both fade out while a door traversal has the body in Stasis, while the puzzle is completing/resetting and
    /// while the pause menu holds the game (Time.timeScale = 0, so the easing uses unscaled time).
    /// </summary>
    public class FallFeedback : MonoBehaviour
    {
        const float WindStartSpeed = 4f;
        const float SpeedLineStartSpeed = 8f;
        const float FullSpeed = 20f;
        const int SampleRate = 44100;
        const float LoopSeconds = 4f;
        const float MasterVolume = 0.55f;
        const float AudioEasePerSecond = 6f;
        const float MinPitch = 0.85f;
        const float MaxPitch = 1.5f;

        [SerializeField] PlayerMotor player;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] PuzzleDirector puzzle;

        public PlayerMotor Player { get => player; set => player = value; }
        public DoorTraversalController Traversal { get => traversal; set => traversal = value; }

        /// <summary>Wind loudness 0..1 (0 up to 4 m/s of fall speed, linear to 1 at 20 m/s).</summary>
        public float WindVolume { get; private set; }
        /// <summary>Wind playback pitch, rises with the fall speed.</summary>
        public float WindPitch { get; private set; }
        /// <summary>Speed-line intensity 0..1 (0 up to 8 m/s, linear to 1 at 20 m/s; 0 on "reduced motion").</summary>
        public float SpeedLineIntensity { get; private set; }

        PlayerGravity m_Gravity;
        AudioSource m_Source;
        SpeedLinesView m_SpeedLines;
        float m_AudioLevel;

        void Awake()
        {
            m_Source = gameObject.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.loop = true;
            m_Source.spatialBlend = 0f;
            m_Source.clip = SynthesizeWindLoop();
        }

        void OnDestroy()
        {
            if (m_Source != null && m_Source.clip != null) Destroy(m_Source.clip); // synthesised here, owned here
        }

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (player != null) m_Gravity = player.GetComponent<PlayerGravity>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            var document = FindAnyObjectByType<UIDocument>();
            if (document != null)
                m_SpeedLines = document.gameObject.GetComponent<SpeedLinesView>()
                               ?? document.gameObject.AddComponent<SpeedLinesView>();
        }

        void Update()
        {
            float fallSpeed = 0f;
            if (player != null && m_Gravity != null)
                fallSpeed = Mathf.Max(0f, Vector3.Dot(player.Velocity, m_Gravity.Down));

            bool hidden = GamePause.IsPaused
                          || (traversal != null && traversal.IsTransitioning)
                          || (puzzle != null && puzzle.BlocksInput);
            float speedFraction = Mathf.InverseLerp(0f, FullSpeed, fallSpeed);

            WindVolume = hidden ? 0f : Mathf.InverseLerp(WindStartSpeed, FullSpeed, fallSpeed);
            WindPitch = Mathf.Lerp(MinPitch, MaxPitch, speedFraction);
            bool reducedMotion = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            SpeedLineIntensity = hidden || reducedMotion ? 0f : Mathf.InverseLerp(SpeedLineStartSpeed, FullSpeed, fallSpeed);

            m_AudioLevel = Mathf.MoveTowards(m_AudioLevel, WindVolume * MasterVolume,
                AudioEasePerSecond * NullSpace.Core.GameClock.UnscaledDeltaTime);
            if (m_Source != null)
            {
                // Unregistered (per-frame level): the bus factor still applies, the source stays the single writer.
                m_Source.volume = m_AudioLevel * AudioBus.Effective(AudioBusId.Sfx);
                m_Source.pitch = WindPitch;
                if (m_AudioLevel > 0.004f && !m_Source.isPlaying)
                {
                    m_Source.Play();
                    SoundPlayer.LogPlay(SoundId.FallWind, "synth", AudioBusId.Sfx); // contract §9, Development only
                }
                else if (m_AudioLevel <= 0.004f && m_Source.isPlaying) m_Source.Stop();
            }
            if (m_SpeedLines != null) m_SpeedLines.Intensity = SpeedLineIntensity;
        }

        static readonly HandoffPcm<float[]> s_Wind = new HandoffPcm<float[]>();

        internal static void PrepareWind(AsyncOperation loading) => s_Wind.Begin(loading, WindSamples);

        static AudioClip SynthesizeWindLoop() =>
            AsyncClipPool<int>.BuildClip("WindLoop", 1, SampleRate, s_Wind.Take("fall-wind", WindSamples));

        /// <summary>
        /// Seamless-looping wind: loop-periodic LFO gusts and filter wander over crossfaded noise, so the placeholder
        /// never clicks (same synthesis approach as <see cref="RoomRotationAudio"/>).
        /// </summary>
        static float[] WindSamples()
        {
            const int crossfade = SampleRate / 2;
            int count = (int)System.Math.Ceiling(LoopSeconds * SampleRate) + crossfade; // trimmed back to LoopSeconds below
            var data = new float[count];
            var random = new System.Random(9182);
            float brown = 0f, low = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // Gusts: exact loop multiples (0.25 Hz and 0.5 Hz over 4 s), plus a slow mid-frequency wander.
                float gust = 0.62f + 0.24f * (float)System.Math.Sin(2f * Mathf.PI * 0.25f * t)
                           + 0.14f * (float)System.Math.Sin(2f * Mathf.PI * 0.5f * t + 1.7f);
                float cutoff = 520f + 260f * (float)System.Math.Sin(2f * Mathf.PI * 0.25f * t + 0.6f);
                float alpha = 1f - (float)System.Math.Exp(-2f * Mathf.PI * cutoff / SampleRate);

                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                brown += 0.02f * (white - brown);           // soften the noise before the filter
                low += alpha * (brown - low);               // one-pole lowpass = the "whoosh" body
                data[i] = gust * low * 6f;
            }

            // Crossfade the overflow tail into the head and drop it, so the loop point is inaudible.
            data = NullSpace.Audio.SynthLoop.Trim(data, crossfade);
            count = data.Length;

            float peak = 0f;
            for (int i = 0; i < count; i++) peak = System.Math.Max(peak, System.Math.Abs(data[i]));
            float normalize = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= normalize;

            return data;
        }
    }
}
