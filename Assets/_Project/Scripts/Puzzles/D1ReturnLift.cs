using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 I6: powered return plinth inside Room_D1's central open shaft (x in [-1.2, 1.2], z in [-1.0, 1.6]),
    /// completely clear of the 20 outer spiral steps. Dormant on first entry; unlocks once D3_Sensor latches
    /// Socket_N3_N so returning from the crypt (in Day or Night) takes ~2.4 s instead of climbing all 20 hops,
    /// while still routing the player through Socket_D1_N -> Socket_H1_D.
    /// c5-p0 P0-3 (2026-11-30): with "reduced motion" on (<see cref="ComfortSettings.Rotation"/>, read when the ride
    /// starts) there is no visible 20 m ride: the screen fades to black over <see cref="ReducedFadeSeconds"/>, the slab and
    /// the player are placed at the other end in the black (same spot, same stasis rules, same room state), and the
    /// screen fades back in (<see cref="PuzzleDirector.FadeThrough"/>); only the quiet latch click plays (no slide rumble,
    /// no arrival stone). Neither path touches the view's pitch.
    /// </summary>
    public sealed class D1ReturnLift : MonoBehaviour, IInteractable
    {
        public const float BottomTopY = 0.02f;
        public const float TopY = 20.0f;
        public const float HalfThickness = 0.12f;
        public const float TravelSeconds = 2.4f;
        /// <summary>Reduced motion: fade out, place in the black, fade in (each this long).</summary>
        public const float ReducedFadeSeconds = 0.25f;
        /// <summary>Slab footprint in Room_D1's frame (centre x 0, z 0.3; 2.4 x 2.6 m).</summary>
        public static readonly Rect Footprint = new Rect(-1.2f, -1.0f, 2.4f, 2.6f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color DormantColour = new Color(0.14f, 0.14f, 0.15f, 1f);
        static readonly Color ReadyColour = new Color(1.45f, 1.18f, 0.68f, 1f);

        [SerializeField] Renderer beaconRenderer;
        [SerializeField] RoomShell room;

        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        MaterialPropertyBlock m_Block;
        bool m_AtTop;
        bool m_Moving;
        float m_Elapsed;
        float m_StartY, m_TargetY;
        Vector3 m_RideOffsetXZ;
        bool? m_LastReady;
        AudioSource m_Audio;
        AudioClip m_RideClip;
        bool m_AudioPaused;
        bool m_Reduced;

        public bool IsUnlocked => m_Graph != null && ((m_Graph.Graph != null && m_Graph.Graph.IsPowered("Socket_N3_N"))
            || (m_Graph.Latch != null && m_Graph.Latch.IsLatched("D3_Sensor")));
        public bool IsMoving => m_Moving;
        public bool IsAtTop => m_AtTop;
        /// <summary>The current (or last) ride took the reduced-motion path.</summary>
        public bool LastRideReduced => m_Reduced;
        /// <summary>Rides started since the scene loaded (tests).</summary>
        public int RideCount { get; private set; }

        public string Verb => UiText.Get(m_AtTop ? "verb.d1Descend" : "verb.d1Ascend");
        public bool CanInteract => !m_Moving && IsUnlocked && m_Player != null && !m_Player.InStasis && PlayerOnSlab()
                                   && (m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending));

        /// <summary>The player stands on the slab (rides only from on top of it; never pulls a player in from the floor).</summary>
        bool PlayerOnSlab()
        {
            if (room == null || m_Player == null) return false;
            Vector3 lp = room.transform.InverseTransformPoint(m_Player.FeetPosition);
            const float margin = 0.15f;
            return lp.x >= Footprint.xMin - margin && lp.x <= Footprint.xMax + margin
                && lp.z >= Footprint.yMin - margin && lp.z <= Footprint.yMax + margin
                && Mathf.Abs(lp.y - CurrentTopY()) < 0.4f;
        }

        public void Configure(RoomShell d1Room, Renderer beacon)
        {
            room = d1Room;
            beaconRenderer = beacon;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += SnapToBottom;
                m_Puzzle.ZoneReset += OnZoneReset;
            }
            if (room == null) room = GetComponentInParent<RoomShell>();
            SetLocalTopY(BottomTopY);
            RefreshVisual(force: true);
        }

        void OnDestroy()
        {
            if (m_Audio != null) m_Audio.Stop();
            if (m_RideClip != null) Destroy(m_RideClip);
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset -= SnapToBottom;
            m_Puzzle.ZoneReset -= OnZoneReset;
        }

        void OnZoneReset(string _) => SnapToBottom();

        /// <summary>The world jumped (reset / zone reset): no ride, slab back at the well floor, dormant look follows the latch.</summary>
        void SnapToBottom()
        {
            m_Moving = false;
            m_AtTop = false;
            StopRideAudio();
            SetLocalTopY(BottomTopY);
            Physics.SyncTransforms();
            RefreshVisual(force: true);
        }

        public void Interact()
        {
            if (!CanInteract) return;
            m_StartY = CurrentTopY();
            m_TargetY = m_AtTop ? BottomTopY : TopY;
            m_Elapsed = 0f;
            m_Moving = true;

            // Keep player cleanly centered above the slab while rising so wall/step edges never snag.
            Vector3 lp = room.transform.InverseTransformPoint(m_Player.FeetPosition);
            float cx = Mathf.Clamp(lp.x, -0.8f, 0.8f);
            float cz = Mathf.Clamp(lp.z, -0.7f, 1.2f);
            m_RideOffsetXZ = new Vector3(cx, 0f, cz);
            m_Player.EnterStasis();
            RideCount++;
            m_Reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            if (m_Reduced)
            {
                SoundPlayer.PlayAt(SoundId.MonumentLatch, transform.position, 0.3f, 0.85f, AudioBusId.Sfx);
                if (m_Puzzle != null) m_Puzzle.FadeThrough(ReducedFadeSeconds, ReducedFadeSeconds);
            }
            else StartRideAudio();
        }

        void Update()
        {
            RefreshVisual();
            if (m_Moving && m_Puzzle != null && (m_Puzzle.ResetPending || m_Puzzle.State != PuzzleState.Playing))
            {
                // a reset (or the level ending) takes the player away: stop riding; the reset owns stasis and placement
                m_Moving = false;
                StopRideAudio();
                if (m_Puzzle.State != PuzzleState.Resetting) m_Player?.ExitStasis(); // a running reset keeps its own stasis
                return;
            }
            if (m_Moving)
            {
                if (m_Audio != null)
                {
                    bool paused = GamePause.IsPaused || Time.timeScale <= 0f;
                    if (paused && !m_AudioPaused && m_Audio.isPlaying) { m_Audio.Pause(); m_AudioPaused = true; }
                    else if (!paused && m_AudioPaused) { m_Audio.UnPause(); m_AudioPaused = false; }
                    float env = Mathf.Sin(Mathf.Clamp01(m_Elapsed / TravelSeconds) * Mathf.PI);
                    m_Audio.volume = 0.42f * Mathf.Lerp(0.65f, 1f, env) * AudioBus.Effective(AudioBusId.Sfx);
                }
                m_Elapsed += Time.deltaTime;
                // reduced motion: nothing moves until the screen is black, then everything is placed at once
                float u = m_Reduced ? (ReducedBlack() ? 1f : 0f) : Mathf.Clamp01(m_Elapsed / TravelSeconds);
                if (m_Reduced && u < 1f) return;
                float s = u * u * (3f - 2f * u);
                float topY = Mathf.Lerp(m_StartY, m_TargetY, s);
                SetLocalTopY(topY);
                Physics.SyncTransforms();

                if (m_Player != null)
                {
                    Vector3 feet = room.transform.TransformPoint(new Vector3(m_RideOffsetXZ.x, topY + 0.02f, m_RideOffsetXZ.z));
                    m_Player.Teleport(feet, m_Player.transform.rotation);
                }
                if (u >= 1f)
                {
                    m_Moving = false;
                    m_AtTop = m_TargetY > (BottomTopY + TopY) * 0.5f;
                    StopRideAudio();
                    if (!m_Reduced) SoundPlayer.PlayAt(SoundId.MonumentStone, transform.position, 0.52f, 0.78f, AudioBusId.Sfx);
                    m_Player?.ExitStasis();
                }
                return;
            }

            // Reset silently to well bottom once the player leaves Room_D1 so next descent finds it clear.
            if (m_AtTop && m_Graph != null && m_Graph.PlayerRoom != room) SnapToBottom();
        }

        /// <summary>Reduced motion: the fade-out has reached black (or, without a director, its time is up).</summary>
        bool ReducedBlack() => m_Elapsed >= ReducedFadeSeconds
                               && (m_Puzzle == null || !m_Puzzle.FadingOut || m_Elapsed >= ReducedFadeSeconds + 0.2f);

        void StartRideAudio()
        {
            SoundPlayer.PlayAt(SoundId.MonumentLatch, transform.position, 0.45f, 0.85f, AudioBusId.Sfx);
            if (m_Audio == null)
            {
                m_Audio = gameObject.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.loop = false;
                m_Audio.spatialBlend = 0f;
            }
            if (m_RideClip == null) m_RideClip = SynthesizeLiftSlide();
            m_AudioPaused = false;
            m_Audio.clip = m_RideClip;
            m_Audio.volume = 0.35f * AudioBus.Effective(AudioBusId.Sfx);
            m_Audio.Play();
            SoundPlayer.LogPlay(SoundId.MonumentStone, "d1_lift_synth", AudioBusId.Sfx);
        }

        void StopRideAudio()
        {
            m_AudioPaused = false;
            if (m_Audio != null && m_Audio.isPlaying) m_Audio.Stop();
        }

        static AudioClip SynthesizeLiftSlide()
        {
            const int rate = 44100;
            float len = TravelSeconds + 0.25f;
            int count = Mathf.CeilToInt(len * rate);
            var data = new float[count];
            var rng = new System.Random(5401);
            float brown = 0f, low = 0f, phase = 0f, peak = 0f;
            float brownAlpha = 1f - Mathf.Exp(-2f * Mathf.PI * 160f / rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float u = Mathf.Clamp01(t / TravelSeconds);
                float env = t < TravelSeconds ? Mathf.Sin(u * Mathf.PI) * 0.85f + 0.15f : Mathf.Exp(-(t - TravelSeconds) / 0.08f) * 0.15f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown += brownAlpha * (white - brown);
                low += (brown - low) * 0.05f;
                float freq = Mathf.Lerp(38f, 52f, u);
                phase += 2f * Mathf.PI * freq / rate;
                data[i] = env * (2.2f * low + 0.32f * Mathf.Sin(phase));
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float norm = peak > 0f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] *= norm;
            var clip = AudioClip.Create("D1ReturnLift_Synth", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        float CurrentTopY() => transform.localPosition.y + HalfThickness;

        void SetLocalTopY(float topY)
        {
            Vector3 p = transform.localPosition;
            p.y = topY - HalfThickness;
            transform.localPosition = p;
        }

        void RefreshVisual(bool force = false)
        {
            if (beaconRenderer == null) return;
            bool ready = IsUnlocked;
            if (!force && m_LastReady == ready) return;
            m_LastReady = ready;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(BaseColorId, ready ? ReadyColour : DormantColour);
            beaconRenderer.SetPropertyBlock(m_Block);
        }
    }
}
