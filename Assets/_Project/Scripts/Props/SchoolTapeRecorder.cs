using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// The old cassette recorder in the 504 storeroom. Interact presses PLAY (the key goes down, the reels turn, the
    /// tape runs: hiss, a broadcast chime, listening-test beeps; <see cref="PropAudio.TapeProgram"/>, no speech or music)
    /// and again presses STOP. Reset stops it.
    /// </summary>
    public sealed class SchoolTapeRecorder : SchoolProp
    {
        [SerializeField] Transform playKey;
        [SerializeField] Transform[] reels;
        [SerializeField] Renderer lamp;
        [SerializeField] float keyTravel = 0.006f;

        AudioSource m_Key, m_Tape;
        Vector3 m_KeyRest;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock m_Block;

        public void Configure(Transform key, Transform[] reelParts, Renderer indicator) { playKey = key; reels = reelParts; lamp = indicator; }

        public bool IsPlaying { get; private set; }
        public AudioSource Tape => m_Tape;
        public float ReelAngle { get; private set; }

        public override string Verb => UiText.Get(IsPlaying ? "prop.recorder.stop" : "prop.recorder.play");

        void Awake()
        {
            m_Key = PropAudio.Source(gameObject, 0.5f, 8f);
            var tapeGo = new GameObject("Speaker");
            tapeGo.transform.SetParent(transform, false);
            m_Tape = PropAudio.Source(tapeGo, 0.8f, 14f, loop: true);
            if (playKey != null) m_KeyRest = playKey.localPosition;
            m_Block = new MaterialPropertyBlock();
            ApplyLook();
        }

        public override void Interact()
        {
            IsPlaying = !IsPlaying;
            PropAudio.OneShot(m_Key, PropAudio.TapeKey, 0.8f, IsPlaying ? 1f : 1.12f);
            if (IsPlaying) m_Tape.time = 0f;
            ApplyLook();
            Debug.Log($"[Props] recorder {(IsPlaying ? "play" : "stop")} room={roomId}");
        }

        void Update()
        {
            PropAudio.LoopGain(m_Tape, PropAudio.TapeProgram, IsPlaying ? 0.55f : 0f);
            if (!IsPlaying || reels == null) return;
            ReelAngle = (ReelAngle + Time.deltaTime * 140f) % 360f;
            foreach (Transform r in reels) if (r != null) r.localRotation = Quaternion.AngleAxis(ReelAngle, Vector3.up);
        }

        void ApplyLook()
        {
            if (playKey != null) playKey.localPosition = m_KeyRest - Vector3.up * (IsPlaying ? keyTravel : 0f);
            if (lamp != null)
            {
                lamp.GetPropertyBlock(m_Block);
                m_Block.SetColor(BaseColor, IsPlaying ? new Color(1f, 0.25f, 0.18f) : new Color(0.25f, 0.08f, 0.07f));
                lamp.SetPropertyBlock(m_Block);
            }
        }

        public override void ResetProp()
        {
            IsPlaying = false;
            if (m_Tape != null) m_Tape.Stop();
            ApplyLook();
        }
    }
}
