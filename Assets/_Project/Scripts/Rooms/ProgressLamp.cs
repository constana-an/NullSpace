using System.Text;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch4 §5.1 progress lamps: a row of small lamps on a wall, one per zone in JSON order, lit while
    /// <see cref="ZoneProgress.LightReached"/> holds for that zone. Generated from the level's <c>progressLamps</c>
    /// under the room's Geometry (renderers only: no collider, so it never blocks the player, beams, aim or gaze).
    /// </summary>
    [DefaultExecutionOrder(47)] // after ZoneProgress (46) computed the level-start state
    public class ProgressLamp : MonoBehaviour
    {
        [SerializeField] string[] zones = new string[0];
        [SerializeField] Renderer[] lamps = new Renderer[0];
        [SerializeField] Material offMaterial;
        [SerializeField] Material litMaterial;

        ZoneProgress m_Progress;

        public void Configure(string[] zoneIds, Renderer[] lampRenderers, Material off, Material lit)
        {
            zones = zoneIds;
            lamps = lampRenderers;
            offMaterial = off;
            litMaterial = lit;
        }

        public int Count => lamps.Length;
        public bool IsLit(int index) => lamps[index] != null && lamps[index].sharedMaterial == litMaterial && litMaterial != null;

        /// <summary>"Z1:off Z2:off Z3:on" (tests).</summary>
        public string StateText
        {
            get
            {
                var sb = new StringBuilder();
                for (int i = 0; i < lamps.Length; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(zones[i]).Append(IsLit(i) ? ":on" : ":off");
                }
                return sb.ToString();
            }
        }

        void Start()
        {
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            if (m_Progress != null) m_Progress.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (m_Progress != null) m_Progress.Changed -= Refresh;
        }

        void Refresh()
        {
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null) continue;
                bool lit = m_Progress != null && m_Progress.LightReached(zones[i]);
                lamps[i].sharedMaterial = lit ? litMaterial : offMaterial;
            }
        }
    }
}
