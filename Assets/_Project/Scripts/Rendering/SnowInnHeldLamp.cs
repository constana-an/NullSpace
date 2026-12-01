using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1 (lead 2026-12-01): the hand lantern took a big block of the lower right of the screen. While
    /// <see cref="NullSpace.Puzzles.ShojiSystem"/> carries the lantern (its root parented to the camera at
    /// <c>ShojiSystem.HeldOffset</c>) this shrinks and shifts only the lantern's CHILDREN (renderers, light) toward the
    /// screen's lower-right edge; the root - what the gameplay and its tests read - is never moved. Restored on the stand
    /// or the floor. Runtime only; added by the SnowInn style to each <c>Lamp_&lt;id&gt;</c>.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class SnowInnHeldLamp : MonoBehaviour
    {
        /// <summary>Held look: children scaled by this, moved by <see cref="Shift"/> (camera frame, metres).</summary>
        public const float Shrink = 0.5f;
        public static readonly Vector3 Shift = new Vector3(0.17f, 0.03f, 0f);

        Transform[] m_Children;
        Vector3[] m_Pos, m_Scale;
        float[] m_Range;
        bool m_Held;

        void Awake()
        {
            int n = transform.childCount;
            m_Children = new Transform[n];
            m_Pos = new Vector3[n];
            m_Scale = new Vector3[n];
            m_Range = new float[n];
            for (int i = 0; i < n; i++)
            {
                m_Children[i] = transform.GetChild(i);
                m_Pos[i] = m_Children[i].localPosition;
                m_Scale[i] = m_Children[i].localScale;
                m_Range[i] = m_Children[i].TryGetComponent(out Light l) ? l.range : 0f;
            }
        }

        public bool Held => m_Held;

        void LateUpdate()
        {
            Transform parent = transform.parent;
            bool held = parent != null && parent.GetComponent<Camera>() != null;
            if (held == m_Held) return;
            m_Held = held;
            float rootScale = Mathf.Max(transform.localScale.x, 1e-3f);
            for (int i = 0; i < m_Children.Length; i++)
            {
                Transform c = m_Children[i];
                if (c == null) continue;
                c.localPosition = held ? m_Pos[i] * Shrink + Shift / rootScale : m_Pos[i];
                c.localScale = held ? m_Scale[i] * Shrink : m_Scale[i];
                if (c.TryGetComponent(out Light l)) l.range = held ? m_Range[i] * 0.75f : m_Range[i];
            }
        }
    }
}
