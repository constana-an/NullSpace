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
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class MirrorController : MonoBehaviour
    {
        public const float FlashSeconds = 0.6f;
        /// <summary>Reflected shaft length when the mirror lights no surface.</summary>
        const float DefaultShaftLength = 8f;

        [SerializeField] string mirrorId;
        [SerializeField] Transform platePivot;
        [SerializeField] Transform reflectedShaft;
        [SerializeField] float shaftWidth = 1.4f;

        public string Id => mirrorId;
        public string RoomId { get; private set; }
        public int Step { get; private set; }
        public int InitialStep { get; private set; }
        public int StepCount => m_Yaws.Count;
        public bool IsTurning => m_Turn != null;
        public bool IsPreviewing { get; private set; }
        /// <summary>The running turn's light factor (1 when idle), for the decorative sun.</summary>
        public float LightFactor => m_Turn != null ? m_Turn.LightFactor : 1f;
        /// <summary>Light direction (travel) of the current step, world.</summary>
        public Vector3 CurrentLight => Light(Step);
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

        readonly List<float> m_Yaws = new List<float>();
        readonly List<ShadowSurface> m_Surfaces = new List<ShadowSurface>();
        readonly List<MirrorCrank> m_Cranks = new List<MirrorCrank>();
        float m_Tilt;
        Vector3 m_Sun = Vector3.down;
        MirrorTurn m_Turn;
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
            m_Yaws.Clear();
            m_Yaws.AddRange(layout.yawSteps);
            m_Sun = level.sun != null && level.sun.direction.sqrMagnitude > 0f ? level.sun.direction.normalized : Vector3.down;
            InitialStep = layout.initial;
            m_Surfaces.Clear();
            m_Surfaces.AddRange(surfaces);
            m_Cranks.Clear();
            m_Cranks.AddRange(cranks);
            m_Player = player;
            m_LevelId = level.levelId;
            SetStepImmediate(InitialStep);
        }

        public Vector3 Light(int step) => ShadowBridgeMath.StepLight(m_Sun, m_Tilt, m_Yaws[step]);

        public Quaternion PlateRotation(int step) =>
            Quaternion.LookRotation(ShadowBridgeMath.MirrorNormal(m_Tilt, m_Yaws[step]), Vector3.up);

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

        /// <summary>§3.1.6: the next step's shadow outline on the surfaces (no turn).</summary>
        public void BeginPreview()
        {
            if (m_Turn != null || IsPreviewing) return;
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
            if (platePivot != null) platePivot.rotation = PlateRotation(step);
            foreach (ShadowSurface s in m_Surfaces) if (s != null) s.SetStep(step);
            PlaceShaft();
        }

        void Update()
        {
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
            Vector3 light = Light(Step);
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
