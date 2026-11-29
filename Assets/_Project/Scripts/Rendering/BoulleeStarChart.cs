using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass (N5): the five stars on the brass star map of the star disc. Touching the disc completes the
    /// level and the outro cuts away 0.7 s later, so the found stars light in turn while the player climbs the last
    /// bridge (from <see cref="Arm"/> on, all lit after <see cref="TotalSeconds"/>). Reads state only; no collider.
    /// </summary>
    public sealed class BoulleeStarChart : MonoBehaviour
    {
        public const float StepSeconds = 0.28f, FadeSeconds = 0.35f;
        static readonly int LevelId = Shader.PropertyToID("_Level");

        [SerializeField] string[] starIds = System.Array.Empty<string>();
        [SerializeField] Renderer[] stars = System.Array.Empty<Renderer>();
        [SerializeField] Vector3 disc;
        [SerializeField] float bridgeFootY;
        [SerializeField] float range = 7.5f;

        MaterialPropertyBlock m_Block;
        PlayerMotor m_Player;
        float m_Time = -1f;
        float m_Shown = -2f;

        /// <summary>Seconds from the first star's start until <paramref name="count"/> stars are fully lit.</summary>
        public static float TotalSeconds(int count) => count <= 0 ? 0f : (count - 1) * StepSeconds + FadeSeconds;

        /// <summary>How lit star <paramref name="order"/> (0 = first found star) is, <paramref name="t"/> s after the start.</summary>
        public static float LevelAt(int order, float t) =>
            t < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - order * StepSeconds) / FadeSeconds));

        /// <summary>Feet on the bridge (above its foot) and close to the disc.</summary>
        public static bool Arm(Vector3 feet, Vector3 disc, float footY, float range)
        {
            Vector2 d = new Vector2(feet.x - disc.x, feet.z - disc.z);
            return feet.y > footY + 0.08f && d.magnitude < range;
        }

        public int StarCount => stars.Length;
        public bool IsRunning => m_Time >= 0f;
        public float Elapsed => m_Time;

        public void Configure(string[] ids, Renderer[] renderers, Vector3 discCentre, float footY, float armRange)
        {
            starIds = ids;
            stars = renderers;
            disc = discCentre;
            bridgeFootY = footY;
            range = armRange;
        }

        void Update()
        {
            if (m_Player == null) m_Player = FindAnyObjectByType<PlayerMotor>();
            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            NightDirector director = NightDirector.Active;
            // once started it runs on (the completion freezes the player on the disc); leaving the platform resets it
            if (!night || director == null || m_Player == null || m_Player.FeetPosition.y < bridgeFootY - 1f) m_Time = -1f;
            else if (m_Time >= 0f) m_Time += Time.deltaTime;
            else if (Arm(m_Player.FeetPosition, disc, bridgeFootY, range)) m_Time = 0f;

            if (m_Time < 0f && m_Shown < 0f && m_Shown > -2f) return;
            m_Shown = m_Time;
            m_Block ??= new MaterialPropertyBlock();
            int order = 0;
            for (int i = 0; i < stars.Length && i < starIds.Length; i++)
            {
                if (stars[i] == null) continue;
                bool found = director != null && director.Stars.Contains(starIds[i]);
                m_Block.SetFloat(LevelId, found ? LevelAt(order++, m_Time) : 0f);
                stars[i].SetPropertyBlock(m_Block);
            }
        }
    }
}
