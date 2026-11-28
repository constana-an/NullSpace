using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §2.3 scene object (<c>Anamorph</c>, generated only in levels with figures): holds every
    /// <see cref="AnamorphFigure"/> and is the one place Reset, zone reset, Undo, checkpoints, the HUD and the stuck hint
    /// talk to. It keeps the graph in step with the figures — a Door figure is real exactly when its socket is not
    /// concealed (<see cref="SyncGraph"/>: <see cref="RoomGraph.Reveal"/> / <see cref="RoomGraph.Conceal"/>).
    ///
    /// Persistence: <see cref="RevealedIds"/> (the real figures) go into <c>WorldSnapshot.figures</c>; timed figures are
    /// transient and never saved (a checkpoint loads them gone). Reset and zone reset make figures unreal again
    /// (§2.1.3 "until Reset / zone reset"). Revealing is not an undoable step: an Undo restores the graph of an earlier
    /// moment, then <see cref="SyncGraph"/> re-reveals what is real, so a figure stays real across Undo.
    /// </summary>
    [DefaultExecutionOrder(-40)] // after RoomGraphManager (-80) Awake; before PuzzleDirector (60) takes its initial snapshot
    public class AnamorphSystem : MonoBehaviour
    {
        public const string ObjectName = "Anamorph";

        [SerializeField] TextAsset levelJson;
        [SerializeField] PlayerMotor player;

        /// <summary>The system of the loaded level (null in levels without figures).</summary>
        public static AnamorphSystem Active { get; private set; }

        public LevelLayout Layout { get; private set; }
        public IReadOnlyList<AnamorphFigure> Figures => m_Figures;
        /// <summary>Hold progress (0..1) of the figure being aligned right now, 0 when none (the HUD's read-out bar).</summary>
        public float HoldProgress
        {
            get
            {
                float best = 0f;
                foreach (AnamorphFigure f in m_Figures)
                    if (f != null && !f.IsReal && f.IsAligned) best = Mathf.Max(best, f.HoldProgress);
                return best;
            }
        }
        /// <summary>Ids of the figures that are real right now (doors and bridges, timed ones included), sorted.</summary>
        public List<string> RevealedIds
        {
            get
            {
                var ids = new List<string>();
                foreach (AnamorphFigure f in m_Figures) if (f != null && f.IsReal) ids.Add(f.Id);
                ids.Sort(StringComparer.Ordinal);
                return ids;
            }
        }

        public event Action<AnamorphFigure> FigureReal;
        public event Action<AnamorphFigure> FigureGone;

        readonly List<AnamorphFigure> m_Figures = new List<AnamorphFigure>();
        RoomGraphManager m_Graph;

        public void Configure(TextAsset json, PlayerMotor motor)
        {
            levelJson = json;
            player = motor;
        }

        public static AnamorphSystem Find() => Active != null ? Active : FindAnyObjectByType<AnamorphSystem>();

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Awake()
        {
            Active = this;
            if (levelJson == null) { enabled = false; return; }
            Layout = LevelLayout.FromJson(levelJson.text);
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Figures.AddRange(FindObjectsByType<AnamorphFigure>(FindObjectsSortMode.None));
            m_Figures.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (AnamorphFigure figure in m_Figures)
            {
                if (Layout.figures.Find(f => f.id == figure.Id) == null)
                    throw new FormatException($"Level '{Layout.levelId}': no figure '{figure.Id}'.");
                figure.Bind(m_Graph, player, Layout.levelId);
                figure.RealChanged += OnRealChanged;
            }
            // Ch5 night §4.1: only levels with a night gate figures; everything else is exactly as before.
            if (Layout.HasNight)
            {
                foreach (AnamorphFigure figure in m_Figures)
                    figure.ConfigureTime(Layout.figures.Find(f => f.id == figure.Id).IsNightFigure);
                SetTime(TimeOfDay.Day, null);
            }
        }

        /// <summary>
        /// Ch5 night §4.1: each figure's presence at <paramref name="time"/> and its <c>requires</c> against
        /// <paramref name="litStars"/>, then the graph (a revealed night door is concealed again by day, as
        /// ch5_model.concealed). Called by the night director on every time change, star and load.
        /// </summary>
        public void SetTime(TimeOfDay time, NightStarSet litStars)
        {
            if (Layout == null || !Layout.HasNight) return;
            foreach (AnamorphFigure figure in m_Figures)
            {
                if (figure == null) continue;
                FigureLayout f = Layout.figures.Find(x => x.id == figure.Id);
                List<string> need = f.HasRequires ? f.requires.nightStars : null;
                bool met = need == null || (litStars != null && litStars.ContainsAll(need));
                string missing = null;
                if (!met)
                {
                    var lacking = new List<string>();
                    foreach (string id in need) if (litStars == null || !litStars.Contains(id)) lacking.Add(id);
                    missing = string.Join(",", lacking);
                }
                figure.SetNightState(f.PresentAt(time), met, missing);
            }
            SyncGraph();
            Physics.SyncTransforms();
        }

        void OnDestroy()
        {
            foreach (AnamorphFigure figure in m_Figures) if (figure != null) figure.RealChanged -= OnRealChanged;
        }

        void OnRealChanged(AnamorphFigure figure, bool real)
        {
            SyncGraph();
            if (real) FigureReal?.Invoke(figure);
            else FigureGone?.Invoke(figure);
        }

        public AnamorphFigure Figure(string id) => m_Figures.Find(f => f != null && f.Id == id);

        /// <summary>
        /// The graph follows the figures: every Door figure's socket is revealed when the figure is real and concealed
        /// when it is not. Called after each change and after anything that restores the graph (Undo, checkpoint).
        /// </summary>
        public void SyncGraph()
        {
            if (m_Graph == null || m_Graph.Graph == null) return;
            RoomGraph g = m_Graph.Graph;
            foreach (AnamorphFigure f in m_Figures)
            {
                if (f == null || !f.IsDoor) continue;
                if (f.IsSolid) g.Reveal(f.SocketId);
                else g.Conceal(f.SocketId);
            }
        }

        /// <summary>Permanent real figures (checkpoint save): timed ones are transient and load gone.</summary>
        public List<string> CaptureRealFigures()
        {
            var ids = new List<string>();
            foreach (AnamorphFigure f in m_Figures) if (f != null && f.IsReal && !f.Timed) ids.Add(f.Id);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>
        /// Puts the figures in the saved state: those in <paramref name="realIds"/> real, the others not (no hold, sound
        /// or log), then syncs the graph and physics. With <paramref name="onlyRoom"/> only figures whose room passes are
        /// touched (zone reset).
        /// </summary>
        public void ApplyRealFigures(IEnumerable<string> realIds, Func<string, bool> onlyRoom = null)
        {
            var real = realIds != null ? new HashSet<string>(realIds, StringComparer.Ordinal) : new HashSet<string>();
            foreach (AnamorphFigure f in m_Figures)
            {
                if (f == null || (onlyRoom != null && !onlyRoom(f.RoomId))) continue;
                f.SetRealImmediate(real.Contains(f.Id));
            }
            SyncGraph();
            Physics.SyncTransforms();
        }

        /// <summary>Reset Puzzle: every figure back to not real (and every concealed socket concealed).</summary>
        public void ResetAll() => ApplyRealFigures(null);

        /// <summary>Zone reset: the zone's figures back to not real.</summary>
        public void ResetZone(string zone)
        {
            if (m_Graph == null) return;
            ApplyRealFigures(null, roomId => m_Graph.ZoneOfRoom(roomId) == zone);
        }

        /// <summary>
        /// §5 FigureSpotted: some of a figure's paint is in view — within <paramref name="range"/> and
        /// <paramref name="angle"/> of the view and not hidden by anything solid (paint lies on a surface, so a hit within
        /// 0.4 m of it counts). (Was the stand marker until 2026-11-27, when the markers were removed.)
        /// </summary>
        public bool AnyFigureInView(Camera camera, float range, float angle)
        {
            if (camera == null) return false;
            Vector3 eye = camera.transform.position, forward = camera.transform.forward;
            foreach (AnamorphFigure f in m_Figures)
            {
                if (f == null || f.IsReal) continue;
                foreach (Renderer r in f.Paint)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    Vector3 to = r.bounds.center - eye;
                    float distance = to.magnitude;
                    if (distance > range || distance < 1e-3f || Vector3.Angle(forward, to) > angle) continue;
                    if (Physics.Raycast(eye, to / distance, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                        && hit.distance < distance - 0.4f && hit.collider.GetComponentInParent<PlayerMotor>() == null) continue;
                    return true;
                }
            }
            return false;
        }
    }
}
