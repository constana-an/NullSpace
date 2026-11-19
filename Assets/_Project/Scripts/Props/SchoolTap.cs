using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// A wash-basin tap in the fifth-floor wash room (T5). Interact turns the handle a quarter turn: water runs (a thin
    /// stream with moving streaks and a ripple ring in the basin, <c>SHD_School_Water</c>) with its sound; again turns it
    /// off. Reset turns it off.
    /// </summary>
    public sealed class SchoolTap : SchoolProp
    {
        [SerializeField] Transform handle;
        [SerializeField] Renderer[] water;
        [SerializeField] float handleAngle = 90f;

        AudioSource m_Turn, m_Water;
        float m_Flow;            // 0..1, eases in / out
        float m_Handle;

        public void Configure(Transform turnHandle, Renderer[] waterParts) { handle = turnHandle; water = waterParts; }

        public bool IsRunning { get; private set; }
        public float Flow => m_Flow;
        public AudioSource WaterSound => m_Water;
        public bool StreamVisible => water != null && water.Length > 0 && water[0] != null && water[0].enabled;

        public override string Verb => UiText.Get(IsRunning ? "prop.tap.off" : "prop.tap.on");

        void Awake()
        {
            m_Turn = PropAudio.Source(gameObject, 0.5f, 8f);
            var w = new GameObject("WaterSound");
            w.transform.SetParent(transform, false);
            m_Water = PropAudio.Source(w, 0.7f, 12f, loop: true);
            Apply();
        }

        public override void Interact()
        {
            IsRunning = !IsRunning;
            PropAudio.OneShot(m_Turn, PropAudio.TapTurn, 0.7f, IsRunning ? 1f : 0.92f);
            Debug.Log($"[Props] tap {(IsRunning ? "on" : "off")} room={roomId}");
        }

        void Update()
        {
            float goal = IsRunning ? 1f : 0f;
            m_Handle = Mathf.MoveTowards(m_Handle, goal, Time.deltaTime / 0.25f);
            m_Flow = Mathf.MoveTowards(m_Flow, goal, Time.deltaTime / (IsRunning ? 0.35f : 0.2f));
            Apply();
            PropAudio.LoopGain(m_Water, PropAudio.Water, 0.5f * m_Flow);
        }

        void Apply()
        {
            if (handle != null) handle.localRotation = Quaternion.AngleAxis(handleAngle * m_Handle, Vector3.up);
            if (water == null) return;
            foreach (Renderer r in water)
            {
                if (r == null) continue;
                r.enabled = m_Flow > 0.02f;
                if (r.name != "Stream") continue;
                Vector3 s = r.transform.localScale;
                float w = StreamWidth * Mathf.Lerp(0.4f, 1f, m_Flow);
                r.transform.localScale = new Vector3(w, s.y, w);
            }
        }

        const float StreamWidth = 0.011f;

        public override void ResetProp()
        {
            IsRunning = false;
            m_Flow = m_Handle = 0f;
            if (m_Water != null) m_Water.Stop();
            Apply();
        }
    }
}
