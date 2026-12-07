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
    /// Ch5 §3 one mirror at runtime (continuous, <c>yawRange</c>, Ch5_Mirror_Continuous_Amendment §1): a crank
    /// (<see cref="MirrorCrank"/>) grabs the mirror (<see cref="TryGrab"/>, refused on the bridge), <see cref="Crank"/>
    /// turns it at <see cref="TurnSpeed"/>°/s inside the range (stops at the ends), plate / shaft / sun and the
    /// surfaces' masks follow every frame (<see cref="ShadowSurface.ShowYaw"/>), and <see cref="ReleaseCrank"/> rebuilds
    /// the floors at the final yaw — that is the commit (events, count, log). <see cref="CommittedYaw"/> is the puzzle
    /// state (Undo, checkpoints, stuck map). Its shadow surfaces are the ones that name it (or the only mirror of their
    /// room). The visual parts (plate pivot, reflected shaft) are greybox placeholders the art line may replace by name.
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
        [Tooltip("Degrees per second while a turn key is held (amendment §1.2).")]
        [SerializeField] float turnSpeed = DefaultTurnSpeed;

        public string Id => mirrorId;
        public string RoomId { get; private set; }
        /// <summary>The plate's yaw now (moves while cranking).</summary>
        public float Yaw { get; private set; }
        /// <summary>The yaw the floors are built at: the puzzle state (equals <see cref="Yaw"/> except while cranking).</summary>
        public float CommittedYaw { get; private set; }
        public float InitialYaw { get; private set; }
        public float YawMin { get; private set; }
        public float YawMax { get; private set; }
        public float TurnSpeed { get => turnSpeed; set => turnSpeed = Mathf.Max(0f, value); }
        /// <summary>A crank of this mirror is held.</summary>
        public bool IsCranking { get; private set; }
        public string CrankId { get; private set; } = "";
        /// <summary>The last <see cref="Crank"/> pushed against an end of the range (the "stop" feedback).</summary>
        public bool AtLimit { get; private set; }
        /// <summary>Signed degrees turned since the crank was grabbed (audio, HUD).</summary>
        public float CrankDelta => IsCranking ? Yaw - CommittedYaw : 0f;
        /// <summary>Degrees per second the plate moved in the last <see cref="Crank"/> (audio).</summary>
        public float CrankRate { get; private set; }
        /// <summary>
        /// Light direction (travel) at the current yaw, world: the reflection of the current source (Ch5 night: the moon
        /// at night). Always a vector; at night it may be a reflection that does not count as light (<see cref="HasLight"/>).
        /// </summary>
        public Vector3 CurrentLight => LightAt(Yaw);
        /// <summary>The mirror plate's pivot (its centre), for looks that point at the mirror.</summary>
        public Transform PlatePivot => platePivot;
        /// <summary>Ch5 night §2.2: the plate catches light at the current yaw (always true by day and in day-only levels).</summary>
        public bool HasLight => HasLightAt(Yaw);
        /// <summary>The level time the mirror reflects (Day unless the night director set it).</summary>
        public TimeOfDay CurrentTime { get; private set; } = TimeOfDay.Day;
        /// <summary>
        /// The source travel direction now: the sun by day, the moon at night (a mirror a moon well feeds: the well's axis
        /// at night, Zone_D_Night_MoonRelay §3.3).
        /// </summary>
        public Vector3 Source => CurrentTime == TimeOfDay.Night && m_HasNight ? (m_Feed != null ? m_Feed.direction.normalized : m_Night) : m_Sun;
        /// <summary>A moon well feeds this mirror (its night light comes from the well, not the moon).</summary>
        public bool IsFed => m_Feed != null;
        /// <summary>The moon well feeding this mirror is lit (always false when <see cref="IsFed"/> is false).</summary>
        public bool WellLit => m_Feed != null && m_WellLit;
        public string FeedingWellId => m_Feed?.id;
        /// <summary>Raised when <see cref="WellLit"/> changes (art: the moon disc, the well's beam).</summary>
        public event Action<MirrorController> FeedChanged;
        public IReadOnlyList<ShadowSurface> Surfaces => m_Surfaces;
        public IReadOnlyList<MirrorCrank> Cranks => m_Cranks;
        public int TurnCount { get; private set; }
        public int RefusedCount { get; private set; }
        public MirrorTurnResult LastResult { get; private set; } = MirrorTurnResult.Ok;
        /// <summary>"start" or "commit" for the last refusal.</summary>
        public string LastRefusedAt { get; private set; } = "";
        public float FlashUntil { get; private set; } = float.NegativeInfinity;

        /// <summary>Raised on the commit frame just before the new yaw applies (Undo records the old state here).</summary>
        public event Action<MirrorController> TurnCommitting;
        public event Action<MirrorController> TurnCommitted;
        public event Action<MirrorController, string> TurnRefused;
        /// <summary>A crank was grabbed / let go (the input controller suspends movement in between).</summary>
        public event Action<MirrorController> CrankGrabbed;
        public event Action<MirrorController> CrankReleased;

        readonly List<ShadowSurface> m_Surfaces = new List<ShadowSurface>();
        readonly List<MirrorCrank> m_Cranks = new List<MirrorCrank>();
        float m_Tilt;
        Vector3 m_Sun = Vector3.down;
        Vector3 m_Night = Vector3.down;
        bool m_HasNight;
        PlayerMotor m_Player;
        string m_LevelId = "";
        MoonWellLayout m_Feed;
        bool m_WellLit;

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
            m_Sun = level.sun != null && level.sun.direction.sqrMagnitude > 0f ? level.sun.direction.normalized : Vector3.down;
            m_HasNight = level.HasNight;
            m_Night = m_HasNight ? level.LightDirection(TimeOfDay.Night) : Vector3.down;
            m_Feed = m_HasNight ? level.WellFeeding(layout.id) : null;
            m_WellLit = false;
            InitialYaw = layout.StartYaw;
            YawMin = layout.YawMin;
            YawMax = layout.YawMax;
            m_Surfaces.Clear();
            m_Surfaces.AddRange(surfaces);
            m_Cranks.Clear();
            m_Cranks.AddRange(cranks);
            m_Player = player;
            m_LevelId = level.levelId;
            SetYawImmediate(InitialYaw);
        }

        /// <summary>Light with the normal at <paramref name="yaw"/> (same source / tilt).</summary>
        public Vector3 LightAt(float yaw) => ShadowBridgeMath.StepLight(Source, m_Tilt, yaw);

        /// <summary>Ch5 night §2.2: the plate at <paramref name="yaw"/> catches light from the current source.</summary>
        public bool HasLightAt(float yaw) =>
            CurrentTime == TimeOfDay.Day || !m_HasNight
            || (m_Feed != null ? m_WellLit && ShadowBridgeMath.TryLight(m_Feed.direction, m_Tilt, yaw, night: true, out _)
                               : ShadowBridgeMath.TryLight(m_Night, m_Tilt, yaw, night: true, out _));

        /// <summary>
        /// Zone_D_Night_MoonRelay §3.3: the moon well feeding this mirror turned lit / dark (only the mirror system calls
        /// it). The surfaces are re-judged at once (a held crank keeps showing its yaw); the shaft follows.
        /// </summary>
        public void SetFeed(bool lit)
        {
            if (m_Feed == null || m_WellLit == lit) return;
            m_WellLit = lit;
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetWellLit(lit);
            if (IsCranking) foreach (ShadowSurface s in m_Surfaces) if (s != null) s.ShowYaw(Yaw, force: true);
            PlaceShaft();
            FeedChanged?.Invoke(this);
        }

        /// <summary>
        /// Ch5 night: reflects <paramref name="time"/>'s source from now on; the surfaces are re-judged at the committed yaw
        /// (a held crank keeps showing its yaw). Only the night director calls it.
        /// </summary>
        public void SetTime(TimeOfDay time)
        {
            if (!m_HasNight) time = TimeOfDay.Day;
            CurrentTime = time;
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetTime(time);
            if (IsCranking) foreach (ShadowSurface s in m_Surfaces) if (s != null) s.ShowYaw(Yaw, force: true);
            PlaceShaft();
        }

        public Quaternion PlateRotationAt(float yaw) =>
            Quaternion.LookRotation(ShadowBridgeMath.MirrorNormal(m_Tilt, yaw), Vector3.up);

        /// <summary>The player's feet are on (or just above) one of this mirror's shadow surfaces (§3.1.4).</summary>
        public bool PlayerOnBridge()
        {
            if (m_Player == null) return false;
            Vector3 feet = m_Player.FeetPosition;
            foreach (ShadowSurface s in m_Surfaces)
                if (s != null && s.IsOnBridge(feet)) return true;
            return false;
        }

        // ------------------------------------------------------------------ continuous (amendment §1)

        /// <summary>
        /// Amendment §1.1: grabs the mirror by a crank. Refused (flash, HUD, log) while the player is on a surface of this
        /// mirror; <see cref="MirrorTurnResult.Busy"/> when it is already held.
        /// </summary>
        public MirrorTurnResult TryGrab(string crankId = null)
        {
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

        /// <summary>Reset / Undo / checkpoint: lets go of the crank without a turn, sets everything.</summary>
        public void SetYawImmediate(float yaw)
        {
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

        void Update() => RecordTurnFrame();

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
            // Ch5 night §2.2: no light, no shaft (greybox; only ever touched in levels with a night).
            if (m_HasNight)
            {
                bool lit = HasLightAt(Yaw);
                foreach (Renderer r in reflectedShaft.GetComponentsInChildren<Renderer>(true)) r.enabled = lit;
            }
        }

        /// <summary>For logs: "x,z" with one decimal.</summary>
        internal static string Xz(Vector3 p) =>
            p.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + p.z.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
