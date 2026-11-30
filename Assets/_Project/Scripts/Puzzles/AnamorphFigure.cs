using System;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public enum AnamorphShape { Door, Bridge }

    /// <summary>
    /// Ch5 §2 one anamorph figure (generated as <c>AnamorphFigure_&lt;id&gt;</c> under the <see cref="AnamorphSystem"/>).
    /// Paint fragments baked at generation onto the render meshes of walls, blocks, pit floors and rotatable shells line up
    /// into a door frame or a bridge when seen from the figure's eye point. Each frame the player camera's position and
    /// view direction are compared with the authored ones (<see cref="AnamorphMath"/>); held inside both tolerances for the
    /// figure's hold time (and in the bound room pose, if any) the figure becomes real (<see cref="AnamorphFigureState"/>):
    /// a Door figure reveals its concealed socket through the <see cref="AnamorphSystem"/> (→ <see cref="RoomGraph.Reveal"/>),
    /// a Bridge figure enables its plank (<c>AnamorphBridge_&lt;id&gt;</c>: BoxCollider on the root, renderer on the
    /// <c>_Visual</c> child, so the art line can swap the look without touching the collider).
    ///
    /// Presentation (greybox, §2.4): the paint warms from a dull chalk teal to bright cyan as the view approaches
    /// (3 m / 40°), is capped at 25 % while a bound room is in the wrong pose, flashes faster and faster while the hold
    /// fills (the HUD shows the same progress as a bar), flashes white once when it becomes real and then settles to
    /// Navy. A timed figure blinks during the last 1.2 s of its linger. Logs
    /// <c>[Playtest] anamorph level= id= real|gone dist= angle=</c>.
    /// </summary>
    [DefaultExecutionOrder(100)] // after the motor and the camera have moved this frame
    public class AnamorphFigure : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        /// <summary>Greybox paint: a chalky teal, outside the palette so it never reads as a door / power cue.</summary>
        public static readonly Color Chalk = new Color(0.16f, 0.45f, 0.5f), ChalkLit = new Color(0.45f, 0.92f, 1f);
        public const float FlashSeconds = 0.6f;
        /// <summary>A timed door stays open while the player's body is this close to its opening (m, beyond the opening).</summary>
        public const float DoorClearance = 0.8f;

        [SerializeField] string figureId;
        [SerializeField] AnamorphShape shape;
        [SerializeField] string socketId;
        [SerializeField] string roomId;
        [SerializeField] Vector3 eye;
        [SerializeField] Vector3 viewForward = Vector3.forward;
        [SerializeField] float posTolerance = AnamorphMath.DefaultPosTolerance;
        [SerializeField] float angleTolerance = AnamorphMath.DefaultAngleTolerance;
        [SerializeField] float holdSeconds = AnamorphMath.DefaultHold;
        [SerializeField] bool timed;
        [SerializeField] RoomShell poseRoom;
        [SerializeField] int poseIndex = -1;
        [SerializeField] Renderer[] paint = new Renderer[0];
        /// <summary>Door figures: paint that landed on the door's own wall infill (hidden while real: the infill is gone).</summary>
        [SerializeField] Renderer[] infillPaint = new Renderer[0];
        [SerializeField] Renderer[] marker = new Renderer[0];
        [SerializeField] GameObject bridge;
        [SerializeField] Renderer bridgeVisual;

        public string Id => figureId;
        public AnamorphShape Shape => shape;
        public bool IsDoor => shape == AnamorphShape.Door;
        public bool IsBridge => shape == AnamorphShape.Bridge;
        /// <summary>Door figures: the concealed socket it reveals.</summary>
        public string SocketId => socketId;
        /// <summary>The figure's room for zones (door: the socket's room; bridge: the room containing its eye point).</summary>
        public string RoomId => roomId;
        public Vector3 Eye => eye;
        public Vector3 ViewForward => viewForward;
        /// <summary>A point straight ahead of the eye, 4 m out (tests and tours aim here).</summary>
        public Vector3 LookPoint => eye + viewForward * 4f;
        public float PosTolerance => posTolerance;
        public float AngleTolerance => angleTolerance;
        /// <summary>O3 material. Settable for tests (the protections of a timed door are exercised on a sandbox door).</summary>
        public bool Timed
        {
            get => timed;
            set { timed = value; Rebuild(); }
        }
        public RoomShell PoseRoom => poseRoom;
        public int PoseIndex => poseIndex;
        public GameObject Bridge => bridge;
        public Renderer[] Paint => paint;
        public Renderer[] Marker => marker;
        public Renderer[] InfillPaint => infillPaint;

        public bool IsReal => m_State != null && m_State.IsReal;
        /// <summary>
        /// Ch5 night §4.1: the figure exists at the current level time (a night figure only at night). An absent figure
        /// is not shown or judged, and a real one is not solid (bridge gone, door concealed). Always true for day figures.
        /// </summary>
        public bool PresentNow { get; private set; } = true;
        /// <summary>Ch5 night §4.1: every night star the figure <c>requires</c> is lit (true without requirements).</summary>
        public bool RequiresMet { get; private set; } = true;
        /// <summary>A night-gated figure (<c>time: night</c>): its paint, marker and solidity follow the level time.</summary>
        public bool TimeGated { get; private set; }
        /// <summary>The figure is judged now: present and its required stars lit.</summary>
        public bool Judged => PresentNow && RequiresMet;
        /// <summary>Real and present: the bridge plank stands / the door is open (Ch5 night: only at night for night figures).</summary>
        public bool IsSolid => IsReal && PresentNow;
        public bool IsAligned => m_State != null && m_State.IsAligned;
        /// <summary>The bound room is in the figure's pose (always true without a binding).</summary>
        public bool PoseMatches { get; private set; } = true;
        /// <summary>0..1 warmth of the paint (§2.1.2), already capped at 25 % in the wrong pose (§2.1.5).</summary>
        public float Brightness { get; private set; }
        public float HoldProgress => m_State != null ? m_State.HoldProgress : 0f;
        public bool Blinking => m_State != null && m_State.Blinking;
        public float LingerLeft => m_State != null ? m_State.LingerLeft : 0f;
        public float LastDistance { get; private set; }
        public float LastAngle { get; private set; }
        public int RealCount { get; private set; }
        public int GoneCount { get; private set; }
        /// <summary>A timed door that wanted to close was kept open by a protection at least once.</summary>
        public int ProtectedCount { get; private set; }
        /// <summary>Seconds the view must be held. Tours and tests may raise it to photograph the aligned, not-yet-real state.</summary>
        public float HoldSeconds
        {
            get => holdSeconds;
            set { holdSeconds = Mathf.Max(0f, value); Rebuild(); }
        }

        void Rebuild()
        {
            bool real = IsReal;
            m_State = new AnamorphFigureState(holdSeconds, timed);
            m_State.Set(real);
        }

        /// <summary>Real or gone (the system keeps the graph in step; Undo / checkpoints use it).</summary>
        public event Action<AnamorphFigure, bool> RealChanged;

        AnamorphFigureState m_State;
        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        Camera m_Camera;
        PuzzleDirector m_Puzzle;
        DoorTraversalController m_Traversal;
        string m_LevelId = "";
        float m_Flash;
        MaterialPropertyBlock m_Block;
        AudioSource m_Audio, m_AlignAudio;
        AudioClip m_RealClip, m_GoneClip;
        bool m_WasHeld;
        static AudioClip s_AlignClip;

        public void Configure(string id, AnamorphShape figureShape, string socket, string room, Vector3 eyePoint, Vector3 forward,
            float pos, float angle, float hold, bool isTimed, RoomShell boundRoom, int boundPose, GameObject plank, Renderer plankVisual)
        {
            figureId = id;
            shape = figureShape;
            socketId = socket;
            roomId = room;
            eye = eyePoint;
            viewForward = forward.normalized;
            posTolerance = pos;
            angleTolerance = angle;
            holdSeconds = hold;
            timed = isTimed;
            poseRoom = boundRoom;
            poseIndex = boundRoom != null ? boundPose : -1;
            bridge = plank;
            bridgeVisual = plankVisual;
        }

        /// <summary>Generation: the baked paint, the paint on the door's own infill, and the stand marker.</summary>
        public void SetPaint(Renderer[] paintRenderers, Renderer[] infillRenderers, Renderer[] markerRenderers)
        {
            paint = paintRenderers ?? new Renderer[0];
            infillPaint = infillRenderers ?? new Renderer[0];
            marker = markerRenderers ?? new Renderer[0];
        }

        /// <summary>Called by <see cref="AnamorphSystem"/> in its Awake.</summary>
        internal void Bind(RoomGraphManager graph, PlayerMotor player, string levelId)
        {
            m_Graph = graph;
            m_Player = player;
            m_LevelId = levelId ?? "";
            m_State ??= new AnamorphFigureState(holdSeconds, timed);
        }

        void Awake() => m_State ??= new AnamorphFigureState(holdSeconds, timed);

        void Start()
        {
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            PlayerCamera cam = m_Player != null ? m_Player.GetComponentInChildren<PlayerCamera>() : null;
            m_Camera = cam != null && cam.ViewCamera != null ? cam.ViewCamera : m_Player != null ? m_Player.GetComponentInChildren<Camera>() : Camera.main;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0f;
            AudioBus.Register(m_Audio, AudioBusId.Sfx, 1f);
            m_AlignAudio = gameObject.AddComponent<AudioSource>();
            m_AlignAudio.playOnAwake = false;
            m_AlignAudio.loop = true;
            m_AlignAudio.spatialBlend = 0f;
            m_RealClip = WarmSweep("anamorph_real", 293.66f, 440f, 0.52f);
            m_GoneClip = WarmSweep("anamorph_gone", 440f, 220f, 0.36f);
            ApplyLook(m_State.IsReal);
            Recolour(0f);
        }

        void OnDestroy()
        {
            if (m_Audio != null) AudioBus.Unregister(m_Audio);
            if (m_RealClip != null) Destroy(m_RealClip);
            if (m_GoneClip != null) Destroy(m_GoneClip);
        }

        void OnDisable()
        {
            if (m_AlignAudio != null && m_AlignAudio.isPlaying) m_AlignAudio.Stop();
        }

        void Update()
        {
            if (m_Camera == null || m_State == null) return;
            float dt = Time.deltaTime;
            Transform view = m_Camera.transform;
            AnamorphMath.ViewError(view.position, view.forward, eye, viewForward, out float distance, out float angle);
            LastDistance = distance;
            LastAngle = angle;
            PoseMatches = poseRoom == null || (poseRoom.Pose.Index == poseIndex
                                               && (poseRoom.ActiveTransaction == null || !poseRoom.ActiveTransaction.IsOpen));
            bool playing = (m_Puzzle == null || m_Puzzle.State == PuzzleState.Playing)
                           && (m_Traversal == null || !m_Traversal.IsTransitioning)
                           && (m_Player == null || !m_Player.InStasis);
            bool aligned = playing && Judged && PoseMatches && AnamorphMath.IsAligned(distance, angle, posTolerance, angleTolerance);
            Brightness = AnamorphMath.Brightness(AnamorphMath.Closeness(distance, angle, posTolerance, angleTolerance), PoseMatches);

            bool mayVanish = MayVanish();
            if (m_State.HeldByProtection && !mayVanish && !m_WasHeld) ProtectedCount++;
            m_WasHeld = m_State.HeldByProtection && !mayVanish;
            switch (m_State.Step(dt, aligned, mayVanish))
            {
                case AnamorphFigureState.Change.BecameReal: Changed(true); break;
                case AnamorphFigureState.Change.Vanished: Changed(false); break;
            }
            UpdateAlignHum();
            Recolour(dt);
        }

        void UpdateAlignHum()
        {
            if (m_AlignAudio == null) return;
            bool active = !IsReal && IsAligned && Judged && PoseMatches
                          && !GamePause.IsPaused && Time.timeScale > 0f;
            if (active && HoldProgress > 0.01f)
            {
                if (s_AlignClip == null) s_AlignClip = BuildAlignHum();
                if (m_AlignAudio.clip != s_AlignClip) m_AlignAudio.clip = s_AlignClip;
                if (!m_AlignAudio.isPlaying) m_AlignAudio.Play();
                m_AlignAudio.volume = Mathf.Lerp(0.03f, 0.16f, HoldProgress) * AudioBus.Effective(AudioBusId.Sfx);
                m_AlignAudio.pitch = Mathf.Lerp(0.94f, 1.18f, HoldProgress);
            }
            else if (m_AlignAudio.isPlaying)
            {
                m_AlignAudio.Stop();
            }
        }

        /// <summary>
        /// §2.1.3 protections of a timed door: it never closes while the player's body is in or right next to its opening,
        /// while the player is in the room behind it (its partner's room), or during a door transition. A timed bridge
        /// always may (it collapses after its linger; the pit puts the player back).
        /// </summary>
        public bool MayVanish()
        {
            if (!IsDoor || m_Graph == null || m_Player == null) return true;
            if (m_Traversal != null && m_Traversal.IsTransitioning) return false;
            Vector3 body = m_Player.transform.position;
            string partner = m_Graph.Graph.PartnerOf(socketId);
            if (NearOpening(socketId, body) || (partner != null && NearOpening(partner, body))) return false;
            // Room behind: tested on the body itself, not RoomGraphManager.PlayerRoom — on the frame of a seamless
            // crossing that is still the room just left (it updates earlier in the frame than the traversal).
            RoomShell behind = partner != null ? m_Graph.RoomOf(partner) : null;
            return behind == null || (m_Graph.PlayerRoom != behind && !behind.Contains(body, 0.6f));
        }

        bool NearOpening(string socket, Vector3 body)
        {
            RoomShell room = m_Graph.RoomOf(socket);
            if (room == null || !room.TryGetDoor(socket, out _)) return false;
            DoorFrame frame = room.GetDoorFrame(socket);
            Vector3 rel = body - frame.Center;
            return Mathf.Abs(Vector3.Dot(rel, frame.Right)) <= frame.Width * 0.5f + DoorClearance
                   && Mathf.Abs(Vector3.Dot(rel, frame.Up)) <= frame.Height * 0.5f + DoorClearance
                   && Mathf.Abs(Vector3.Dot(rel, frame.Normal)) <= DoorClearance + 0.5f * frame.Thickness;
        }

        void Changed(bool real)
        {
            if (real) RealCount++; else GoneCount++;
            ApplyLook(real);
            m_Flash = FlashSeconds;
            if (m_AlignAudio != null && m_AlignAudio.isPlaying) m_AlignAudio.Stop();
            if (real)
                SoundPlayer.Play2D(IsDoor ? SoundId.MonumentStone : SoundId.MonumentStar,
                    IsDoor ? 0.34f : 0.30f, IsDoor ? 0.85f : 0.92f, AudioBusId.Sfx);
            if (m_Audio != null) m_Audio.PlayOneShot(real ? m_RealClip : m_GoneClip, real ? 0.45f : 0.38f);
            PlaytestLog.Emit($"{PlaytestLog.Prefix} anamorph level={m_LevelId} id={figureId} {(real ? "real" : "gone")} " +
                             $"dist={LastDistance.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
                             $"angle={LastAngle.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}" +
                             (timed ? " timed=true" : ""));
            RealChanged?.Invoke(this, real);
        }

        /// <summary>
        /// Puts the figure in a state without hold, sound, flash or log (Reset, zone reset, checkpoint load). The caller
        /// (<see cref="AnamorphSystem"/>) brings the graph in step afterwards.
        /// </summary>
        public void SetRealImmediate(bool real)
        {
            m_State ??= new AnamorphFigureState(holdSeconds, timed);
            m_State.Set(real);
            m_Flash = 0f;
            ApplyLook(real);
            Recolour(0f);
        }

        void ApplyLook(bool real)
        {
            bool solid = real && PresentNow;
            if (bridge != null && bridge.activeSelf != solid) bridge.SetActive(solid);
            foreach (Renderer r in infillPaint) if (r != null) r.enabled = !solid && (!TimeGated || PaintShown);
            if (TimeGated)
            {
                foreach (Renderer r in paint) if (r != null) r.enabled = PaintShown;
                foreach (Renderer r in marker) if (r != null) r.enabled = PaintShown && !real;
            }
            if (IsBridge) Physics.SyncTransforms();
        }

        /// <summary>
        /// §4.1 greybox: the paint shows while the figure is present and either its required stars are lit or it is real
        /// already. (The contract's "only the pieces of lit stars" is simplified to "none until all are lit".)
        /// </summary>
        bool PaintShown => PresentNow && (RequiresMet || IsReal);

        /// <summary>Ch5 night: marks the figure as time-gated (AnamorphSystem, levels with a night only).</summary>
        internal void ConfigureTime(bool nightOnly) => TimeGated = nightOnly;

        /// <summary>
        /// Ch5 night: presence at the level time and whether the required stars are lit. A figure that stops being judged
        /// loses its hold progress (no reveal can complete across a time switch). No sound, flash or log beyond one
        /// <c>[Playtest] anamorph … waiting requires=</c> line when a present figure still lacks stars.
        /// </summary>
        public void SetNightState(bool present, bool requiresMet, string missing = null)
        {
            bool changed = present != PresentNow || requiresMet != RequiresMet;
            PresentNow = present;
            RequiresMet = requiresMet;
            if (!changed) return;
            if (!Judged && m_State != null && !m_State.IsReal) m_State.Set(false);
            if (present && !requiresMet && !IsReal)
                PlaytestLog.Emit($"{PlaytestLog.Prefix} anamorph level={m_LevelId} id={figureId} waiting requires={missing}");
            ApplyLook(IsReal);
            Recolour(0f);
        }

        void Recolour(float dt)
        {
            m_Flash = Mathf.Max(0f, m_Flash - dt);
            m_Block ??= new MaterialPropertyBlock();
            float t = Time.time;
            Color c;
            if (IsReal)
                c = Blinking && Mathf.Repeat(t * 6f, 1f) < 0.5f ? Chalk : NullSpacePalette.Navy;
            else if (IsAligned)
            {
                float speed = Mathf.Lerp(10f, 30f, HoldProgress); // the read-out: faster as the hold fills
                c = Color.Lerp(ChalkLit, Color.white, 0.5f + 0.5f * Mathf.Sin(t * speed));
            }
            else
                c = Color.Lerp(Chalk, Color.Lerp(Chalk, ChalkLit, 0.85f), Brightness);
            if (m_Flash > 0f) c = Color.Lerp(c, Color.white, m_Flash / FlashSeconds);
            m_Block.SetColor(BaseColor, c);
            foreach (Renderer r in paint) if (r != null) r.SetPropertyBlock(m_Block);
            foreach (Renderer r in infillPaint) if (r != null) r.SetPropertyBlock(m_Block);

            m_Block.SetColor(BaseColor, Color.Lerp(Chalk, ChalkLit, IsAligned || IsReal ? 1f : 0.35f + 0.65f * Brightness));
            foreach (Renderer r in marker) if (r != null) r.SetPropertyBlock(m_Block);

            if (bridgeVisual != null && bridge != null && bridge.activeSelf)
            {
                Color plank = Blinking && Mathf.Repeat(t * 6f, 1f) < 0.5f ? Color.Lerp(NullSpacePalette.Navy, ChalkLit, 0.6f) : NullSpacePalette.Navy;
                if (m_Flash > 0f) plank = Color.Lerp(plank, Color.white, m_Flash / FlashSeconds);
                m_Block.SetColor(BaseColor, plank);
                bridgeVisual.SetPropertyBlock(m_Block);
            }
        }

        static AudioClip WarmSweep(string name, float f0, float f1, float seconds)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            double phase = 0, fifth = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float s = u * u * (3f - 2f * u);
                float f = Mathf.Lerp(f0, f1, s);
                phase += 2 * Math.PI * f / rate;
                fifth += 2 * Math.PI * (f * 1.5f) / rate;
                float env = Mathf.Min(1f, u * 16f) * Mathf.Exp(-u * 2.2f) * (1f - u);
                data[i] = (float)(Math.Sin(phase) + 0.35 * Math.Sin(fifth) + 0.15 * Math.Sin(phase * 2)) * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip BuildAlignHum()
        {
            const int rate = 44100;
            const float loopSeconds = 2f;
            const int crossfade = rate / 4;
            int count = Mathf.CeilToInt(loopSeconds * rate) + crossfade;
            var raw = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float breathe = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                raw[i] = breathe * (0.55f * Mathf.Sin(2f * Mathf.PI * 220f * t)
                                    + 0.30f * Mathf.Sin(2f * Mathf.PI * 330f * t + 0.5f)
                                    + 0.15f * Mathf.Sin(2f * Mathf.PI * 440f * t + 1.1f));
            }
            float[] data = SynthLoop.Trim(raw, crossfade);
            AudioClip clip = AudioClip.Create("AnamorphAlign_Synth", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_AlignClip = null;
    }
}
