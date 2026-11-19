using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// N302's specimen-cabinet cell: a glazed door on a vertical hinge. Interact pulls it open (the catch lets go with a
    /// click) or pushes it shut. The door itself has no collider (it never shoves the player); the interaction ray hits
    /// a thin static plate over the cell front, which stays put whether the door is open or not.
    /// </summary>
    public sealed class SchoolCabinetDoor : SchoolProp
    {
        [SerializeField] Transform hinge;
        /// <summary>Signed swing about the hinge's local up (degrees) when fully open.</summary>
        [SerializeField] float openAngle = -100f;
        [SerializeField] float seconds = 0.55f;

        AudioSource m_Audio;
        float m_Open;            // 0 closed .. 1 open
        bool m_Target;
        bool m_ClosePlayed = true;

        public void Configure(Transform door, float angle) { hinge = door; openAngle = angle; }

        public bool IsOpen => m_Target;
        public float Openness => m_Open;
        public Transform Hinge => hinge;

        public override string Verb => UiText.Get(m_Target ? "prop.cabinet.close" : "prop.cabinet.open");

        void Awake() => m_Audio = PropAudio.Source(gameObject, 0.6f, 9f);

        public override void Interact()
        {
            m_Target = !m_Target;
            if (m_Target)
            {
                PropAudio.OneShot(m_Audio, PropAudio.CabinetOpen, 0.75f, Random.Range(0.96f, 1.04f));
                m_ClosePlayed = false;
            }
            Debug.Log($"[Props] cabinet {(m_Target ? "open" : "close")} room={roomId}");
        }

        void Update()
        {
            float goal = m_Target ? 1f : 0f;
            if (Mathf.Approximately(m_Open, goal)) return;
            m_Open = Mathf.MoveTowards(m_Open, goal, Time.deltaTime / Mathf.Max(0.05f, seconds));
            Apply();
            if (!m_Target && m_Open <= 0f && !m_ClosePlayed)
            {
                m_ClosePlayed = true;
                PropAudio.OneShot(m_Audio, PropAudio.CabinetClose, 0.8f, Random.Range(0.96f, 1.04f));
            }
        }

        void Apply()
        {
            if (hinge == null) return;
            float t = m_Open * m_Open * (3f - 2f * m_Open);
            hinge.localRotation = Quaternion.AngleAxis(openAngle * t, Vector3.up);
        }

        public override void ResetProp()
        {
            m_Target = false;
            m_Open = 0f;
            m_ClosePlayed = true;
            Apply();
        }
    }
}
