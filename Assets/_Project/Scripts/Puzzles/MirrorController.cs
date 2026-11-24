using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3 one mirror at runtime: its discrete step (§3.2 <c>yawSteps</c>, cyclic), the turn (§3.1.5: 0.45 s, the light
    /// dims mid-way, light / shadows / colliders change together on the commit frame), the on-bridge refusal checked at
    /// the start and again before the commit (§3.1.4) and the hold-to-preview of the next step (§3.1.6). Its shadow
    /// surfaces are the ones that name it (or the only mirror of their room). Cranks (<see cref="MirrorCrank"/>) call in.
    /// The visual parts (plate pivot, reflected shaft) are greybox placeholders the art line may replace by name.
    ///
    /// Continuous mirrors (<c>yawRange</c>, Ch5_Mirror_Continuous_Amendment §1): a crank grabs the mirror
    /// (<see cref="TryGrab"/>, refused on the bridge), <see cref="Crank"/> turns it at <see cref="TurnSpeed"/>°/s inside
    /// the range (stops at the ends), plate / shaft / sun and the surfaces' masks follow every frame
    /// (<see cref="ShadowSurface.ShowYaw"/>), and <see cref="ReleaseCrank"/> rebuilds the floors at the final yaw — that
    /// is the commit (events, count, log). <see cref="CommittedYaw"/> is the puzzle state (Undo, checkpoints, stuck map).
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class MirrorController : MonoBehaviour
    {
        public const float FlashSeconds = 0.6f;
        /// <summary>Amendment §1.2 MirrorTurnSpeed default, degrees per second.</summary>
        public const float DefaultTurnSpeed = 15f;
        /// <summary>One wheel notch while cranking, degrees.</summary>
        public const float WheelNotchDegrees = 1f;
        /// <summary>A release closer than this to the grab yaw is no turn (no event, no count, no log).</summary>
        const float SameYaw = 1e-3f;
        /// <summary>Reflected shaft length when the mirror lights no surface.</summary>
        const float DefaultShaftLength = 8f;

        [SerializeField] string mirrorId;
        [SerializeField] Transform platePivot;
        [SerializeField] Transform reflectedShaft;
        [SerializeField] float shaftWidth = 1.4f;
        [Tooltip("Continuous mirrors: degrees per second while a turn key is held (amendment §1.2).")]
        [SerializeField] float turnSpeed = DefaultTurnSpeed;

        public string Id => mirrorId;
        public string RoomId { get; private set; }
        public int Step { get; private set; }
        public int InitialStep { get; private set; }
        public int StepCount => m_Yaws.Count;
        /// <summary>Stepped mirrors: the 0.45 s turn is running (a held crank of a continuous mirror is <see cref="IsCranking"/>).</summary>
        public bool IsTurning => m_Turn != null;
        public bool IsContinuous { get; private set; }
        /// <summary>The plate's yaw now (continuous: moves while cranking; stepped: the step's yaw).</summary>
        public float Yaw { get; private set; }
        /// <summary>The yaw the floors are built at: the puzzle state (equals <see cref="Yaw"/> except while cranking).</summary>
        public float CommittedYaw { get; private set; }
        public float InitialYaw { get; private set; }
        public float YawMin { get; private set; }
        public float YawMax { get; private set; }
        public float TurnSpeed { get => turnSpeed; set => turnSpeed = Mathf.Max(0f, value); }
        /// <summary>A crank of this (continuous) mirror is held.</summary>
        public bool IsCranking { get; private set; }
        public string CrankId { get; private set; } = "";
        /// <summary>The last <see cref="Crank"/> pushed against an end of the range (the "stop" feedback).</summary>
        public bool AtLimit { get; private set; }
        /// <summary>Signed degrees turned since the crank was grabbed (audio, HUD).</summary>
        public float CrankDelta => IsCranking ? Yaw - CommittedYaw : 0f;
        /// <summary>Degrees per second the plate moved in the last <see cref="Crank"/> (audio).</summary>
        public float CrankRate { get; private set; }
        public bool IsPreviewing { get; private set; }
        /// <summary>The running turn's light factor (1 when idle), for the decorative sun.</summary>
        public float LightFactor => m_Turn != null ? m_Turn.LightFactor : 1f;
        /// <summary>Light direction (travel) of the current step, world.</summary>
        public Vector3 CurrentLight => IsContinuous ? LightAt(Yaw) : Light(Step);
        public IReadOnlyList<ShadowSurface> Surfaces => m_Surfaces;
        public IReadOnlyList<MirrorCrank> Cranks => m_Cranks;
        public int TurnCount { get; private set; }
        public int RefusedCount { get; private set; }
        public MirrorTurnResult LastResult { get; private set; } = MirrorTurnResult.Ok;
        /// <summary>"start" or "commit" for the last refusal.</summary>
        public string LastRefusedAt { get; private set; } = "";
        public float FlashUntil { get; private set; } = float.NegativeInfinity;

        /// <summary>Raised on the commit frame just before the new step applies (Undo records the old state here).</summary>
        public event Action<MirrorController> TurnCommitting;
        public event Action<MirrorController> TurnCommitted;
        public event Action<MirrorController, string> TurnRefused;
        /// <summary>Continuous: a crank was grabbed / let go (the input controller suspends movement in between).</summary>
        public event Action<MirrorController> CrankGrabbed;
        public event Action<MirrorController> CrankReleased;

        readonly List<float> m_Yaws = new List<float>();
        readonly List<ShadowSurface> m_Surfaces = new List<ShadowSurface>();
        readonly List<MirrorCrank> m_Cranks = new List<MirrorCrank>();
        float m_Tilt;
        Vector3 m_Sun = Vector3.down;
        MirrorTurn m_Turn;
        MirrorLayout m_Layout;
        LevelLayout m_Level;
        Quaternion m_From, m_To;
        PlayerMotor m_Player;
        string m_LevelId = "";

        public void Configure(string id, Transform pivot, Transform shaft)
        {
            mirrorId = id;
            platePivot = pivot;
            reflectedShaft = shaft;
        }

        public void Bind(LevelLayout level, MirrorLayout layout, IEnumerable<ShadowSurface> surfaces, IEnumerable<MirrorCrank> cranks,
            PlayerMotor player)
        {
            RoomId = layout.roomId;
            m_Tilt = layout.tilt;
            m_Layout = layout;
            m_Level = level;
            IsContinuous = layout.IsContinuous;
            m_Yaws.Clear();
            if (!IsContinuous) m_Yaws.AddRange(layout.yawSteps);
            m_Sun = level.sun != null && level.sun.direction.sqrMagnitude > 0f ? level.sun.direction.normalized : Vector3.down;
            InitialStep = IsContinuous ? 0 : layout.initial;
            InitialYaw = layout.StartYaw;
            YawMin = IsContinuous ? layout.YawMin : InitialYaw;
            YawMax = IsContinuous ? layout.YawMax : InitialYaw;
            m_Surfaces.Clear();
            m_Surfaces.AddRange(surfaces);
            m_Cranks.Clear();
            m_Cranks.AddRange(cranks);
            m_Player = player;
            m_LevelId = level.levelId;
            if (IsContinuous) SetYawImmediate(InitialYaw);
            else SetStepImmediate(InitialStep);
        }

        public Vector3 Light(int step) => ShadowBridgeMath.StepLight(m_Sun, m_Tilt, m_Yaws[step]);

        /// <summary>Light with the normal at <paramref name="yaw"/> (same sun / tilt).</summary>
        public Vector3 LightAt(float yaw) => ShadowBridgeMath.StepLight(m_Sun, m_Tilt, yaw);

        public Quaternion PlateRotation(int step) => PlateRotationAt(m_Yaws[step]);

        public Quaternion PlateRotationAt(float yaw) =>
            Quaternion.LookRotation(ShadowBridgeMath.MirrorNormal(m_Tilt, yaw), Vector3.up);

        /// <summary>The yaw of a step (stepped mirrors) — or, for a continuous mirror, the yaw itself is the state.</summary>
        public float YawOfStep(int step) => m_Yaws[step];

        /// <summary>The player's feet are on (or just above) one of this mirror's shadow surfaces (§3.1.4).</summary>
        public bool PlayerOnBridge()
        {
            if (m_Player == null) return false;
            Vector3 feet = m_Player.FeetPosition;
            foreach (ShadowSurface s in m_Surfaces)
                if (s != null && s.IsOnBridge(feet)) return true;
            return false;
        }

        /// <summary>§3.3: one step on (cyclic). Refused on the bridge; Busy while a turn runs.</summary>
        public MirrorTurnResult TryTurn(string crankId = null)
        {
            if (m_Turn != null) return LastResult = MirrorTurnResult.Busy;
            EndPreview();
            MirrorTurnResult result = MirrorTurn.Begin(Step, StepCount, PlayerOnBridge(), out MirrorTurn turn);
            if (result != MirrorTurnResult.Ok)
            {
                Refuse(MirrorTurn.Next(Step, StepCount), "start");
                return LastResult = result;
            }
            m_Turn = turn;
            m_From = PlateRotation(turn.From);
            m_To = PlateRotation(turn.To);
            return LastResult = MirrorTurnResult.Ok;
        }

        // ------------------------------------------------------------------ continuous (amendment §1)

        /// <summary>
        /// Amendment §1.1: grabs the mirror by a crank. Refused (flash, HUD, log) while the player is on a surface of this
        /// mirror; <see cref="MirrorTurnResult.Busy"/> when it is already held. A stepped mirror turns one step instead.
        /// </summary>
        public MirrorTurnResult TryGrab(string crankId = null)
        {
            if (!IsContinuous) return TryTurn(crankId);
            if (IsCranking) return LastResult = MirrorTurnResult.Busy;
            if (PlayerOnBridge())
            {
                RefuseYaw("start");
                return LastResult = MirrorTurnResult.OnBridge;
            }
            IsCranking = true;
            CrankId = crankId ?? "";
            AtLimit = false;
            CrankRate = 0f;
            CrankGrabbed?.Invoke(this);
            return LastResult = MirrorTurnResult.Ok;
        }

        /// <summary>
        /// Amendment §1.2–3: turns by <paramref name="input"/> (−1..1, A/D, stick) × <see cref="TurnSpeed"/> ×
        /// <paramref name="deltaTime"/>, clamped to the range. Call every frame while cranking (input 0 = hold still).
        /// </summary>
        public void Crank(float input, float deltaTime)
        {
            if (!IsCranking) return;
            TurnBy(Mathf.Clamp(input, -1f, 1f) * turnSpeed * Mathf.Max(0f, deltaTime), deltaTime);
        }

        /// <summary>Turns by <paramref name="degrees"/> (a wheel notch is <see cref="WheelNotchDegrees"/>), clamped.</summary>
        public void TurnBy(float degrees, float deltaTime = 0f)
        {
            if (!IsCranking) return;
            float wanted = Yaw + degrees;
            float yaw = Mathf.Clamp(wanted, YawMin, YawMax);
            AtLimit = Mathf.Abs(degrees) > 1e-6f && Mathf.Abs(wanted - yaw) > 1e-6f;
            CrankRate = deltaTime > 1e-6f ? (yaw - Yaw) / deltaTime : 0f;
            if (Mathf.Abs(yaw - Yaw) < 1e-6f) return;
            Yaw = yaw;
            ShowYaw(Yaw);
        }

        /// <summary>
        /// Amendment §1.4–5: lets go. The floors are rebuilt at the final yaw; when the yaw changed this is the turn
        /// (TurnCommitting → apply → count, log, TurnCommitted).
        /// </summary>
        public void ReleaseCrank()
        {
            if (!IsCranking) return;
            LogTurnFrames();
            IsCranking = false;
            AtLimit = false;
            CrankRate = 0f;
            float from = CommittedYaw;
            if (Mathf.Abs(Yaw - from) > SameYaw)
            {
                TurnCommitting?.Invoke(this);   // CommittedYaw is still the old yaw: Undo records it
                CommittedYaw = Yaw;
                foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetYaw(Yaw);
                Physics.SyncTransforms();
                TurnCount++;
                LastResult = MirrorTurnResult.Ok;
                PlaytestLog.Emit($"{PlaytestLog.Prefix} mirror level={m_LevelId} id={mirrorId} yaw={Deg(from)}→{Deg(Yaw)} ok");
                CrankReleased?.Invoke(this);
                TurnCommitted?.Invoke(this);
                return;
            }
            ShowYaw(Yaw, force: true);
            CrankReleased?.Invoke(this);
        }

        /// <summary>Reset / Undo / checkpoint for a continuous mirror: lets go of the crank without a turn, sets everything.</summary>
        public void SetYawImmediate(float yaw)
        {
            if (!IsContinuous)
            {
                SetStepImmediate(m_Layout != null ? m_Layout.NearestStep(yaw) : 0);
                return;
            }
            bool wasCranking = IsCranking;
            IsCranking = false;
            AtLimit = false;
            CrankRate = 0f;
            Yaw = CommittedYaw = Mathf.Clamp(yaw, YawMin, YawMax);
            if (platePivot != null) platePivot.rotation = PlateRotationAt(Yaw);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetYaw(Yaw);
            PlaceShaft();
            if (wasCranking) CrankReleased?.Invoke(this);
        }

        void ShowYaw(float yaw, bool force = false)
        {
            if (platePivot != null) platePivot.rotation = PlateRotationAt(yaw);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.ShowYaw(yaw, force);
            PlaceShaft();
        }

        void RefuseYaw(string at)
        {
            RefusedCount++;
            LastRefusedAt = at;
            FlashUntil = Time.time + FlashSeconds;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} mirror level={m_LevelId} id={mirrorId} yaw={Deg(Yaw)} rejected reason=on_bridge at={at}");
            TurnRefused?.Invoke(this, at);
        }

        static string Deg(float yaw) => yaw.ToString("0.0", CultureInfo.InvariantCulture);

        /// <summary>§3.1.6: the next step's shadow outline on the surfaces (no turn).</summary>
        public void BeginPreview()
        {
            if (IsContinuous || m_Turn != null || IsPreviewing) return;   // amendment §1.6: turning is the preview
            IsPreviewing = true;
            int next = MirrorTurn.Next(Step, StepCount);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetPreview(next);
        }

        public void EndPreview()
        {
            if (!IsPreviewing) return;
            IsPreviewing = false;
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetPreview(-1);
        }

        /// <summary>Reset / Undo / checkpoint: jump to a step, cancelling any turn or preview (no refusal check, no log).</summary>
        public void SetStepImmediate(int step)
        {
            if (step < 0 || step >= StepCount) throw new ArgumentOutOfRangeException(nameof(step), $"Mirror '{mirrorId}' has steps 0-{StepCount - 1}.");
            m_Turn = null;
            EndPreview();
            Step = step;
            Yaw = CommittedYaw = m_Yaws[step];
            if (platePivot != null) platePivot.rotation = PlateRotation(step);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetStep(step);
            PlaceShaft();
        }

        // Frame times while a held crank is actually turning (live mask redraw), logged on release for the
        // continuous-mirror amendment §5 measurement (Tools/measure_mirror_frametimes.sh): wall-clock seconds let
        // outside GPU samplers (ioreg, Metal HUD) be matched to the turn.
        readonly List<float> m_TurnFrames = new List<float>();
        double m_TurnWallBegin, m_TurnWallEnd;

        static double WallSeconds => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        void RecordTurnFrame()
        {
            if (!IsCranking || Mathf.Abs(CrankRate) < 0.01f) return;
            if (m_TurnFrames.Count == 0) m_TurnWallBegin = WallSeconds;
            m_TurnWallEnd = WallSeconds;
            m_TurnFrames.Add(Time.unscaledDeltaTime);
        }

        void LogTurnFrames()
        {
            if (m_TurnFrames.Count == 0) return;
            var sorted = new List<float>(m_TurnFrames);
            sorted.Sort((x, y) => y.CompareTo(x));
            float sum = 0f;
            foreach (float f in sorted) sum += f;
            float p95 = sorted[Mathf.Min(sorted.Count - 1, sorted.Count / 20)];
            var c = CultureInfo.InvariantCulture;
            Debug.Log($"[FrameTimes] mirror-turn level={m_LevelId} id={mirrorId} frames={sorted.Count} " +
                      $"avgMs={(sum / sorted.Count * 1000f).ToString("F2", c)} p95Ms={(p95 * 1000f).ToString("F2", c)} " +
                      $"maxMs={(sorted[0] * 1000f).ToString("F2", c)} wallBegin={m_TurnWallBegin.ToString("F3", c)} wallEnd={m_TurnWallEnd.ToString("F3", c)}");
            m_TurnFrames.Clear();
        }

        void Update()
        {
            RecordTurnFrame();
            if (m_Turn == null) return;
            bool done = m_Turn.Tick(Time.deltaTime);
            if (platePivot != null) platePivot.rotation = Quaternion.Slerp(m_From, m_To, m_Turn.Eased);
            if (done) Commit();
        }

        void Commit()
        {
            MirrorTurn turn = m_Turn;
            m_Turn = null;
            if (MirrorTurn.Commit(PlayerOnBridge()) != MirrorTurnResult.Ok)
            {
                // Walked onto the bridge during the turn: the mirror goes back, nothing else changed.
                if (platePivot != null) platePivot.rotation = PlateRotation(Step);
                LastResult = MirrorTurnResult.OnBridge;
                Refuse(turn.To, "commit");
                return;
            }
            TurnCommitting?.Invoke(this);
            Step = turn.To;
            Yaw = CommittedYaw = m_Yaws[Step];
            if (platePivot != null) platePivot.rotation = PlateRotation(Step);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetStep(Step);
            PlaceShaft();
            TurnCount++;
            LastResult = MirrorTurnResult.Ok;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} mirror level={m_LevelId} id={mirrorId} step={Step} ok");
            TurnCommitted?.Invoke(this);
        }

        void Refuse(int target, string at)
        {
            RefusedCount++;
            LastRefusedAt = at;
            FlashUntil = Time.time + FlashSeconds;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} mirror level={m_LevelId} id={mirrorId} step={target} rejected reason=on_bridge at={at}");
            TurnRefused?.Invoke(this, at);
        }

        /// <summary>The reflected sun shaft from the plate down along the current light to the first surface.</summary>
        void PlaceShaft()
        {
            if (reflectedShaft == null || platePivot == null) return;
            Vector3 light = CurrentLight;
            float length = DefaultShaftLength;
            foreach (ShadowSurface s in m_Surfaces)
                if (s != null && s.Model != null && platePivot.position.y > s.Model.Y)
                {
                    length = (platePivot.position.y - s.Model.Y) / Mathf.Max(0.05f, -light.y);
                    break;
                }
            reflectedShaft.SetPositionAndRotation(platePivot.position + light * (length * 0.5f), Quaternion.LookRotation(light));
            reflectedShaft.localScale = new Vector3(shaftWidth, shaftWidth * 0.65f, length);
        }

        /// <summary>For logs: "x,z" with one decimal.</summary>
        internal static string Xz(Vector3 p) =>
            p.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + p.z.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
