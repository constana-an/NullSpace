namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 round 3 (c5-look2-r3; Art/Shaders/BoulleeBridgeState.hlsl): the three states every chapter-5 bridge
    /// shows, as a pure clock. Not in force = <see cref="Phase.Preview"/> (broken lines only); in force =
    /// <see cref="Phase.Active"/> (the continuous tread); <see cref="JoinDelay"/> later the light where the tread meets the
    /// bank rises over <see cref="JoinRise"/> to a flare of 1 and settles at <see cref="JoinRest"/> (<see cref="Phase.Joined"/>).
    /// Leaving force drops everything at once (a bridge never pretends to be there).
    /// </summary>
    public sealed class BridgeStateClock
    {
        public enum Phase { Preview, Active, Joined }

        public const float JoinDelay = 0.35f, JoinRise = 0.45f, JoinSettle = 0.9f, JoinRest = 0.6f;

        float m_Since = -1f;

        public Phase State { get; private set; } = Phase.Preview;
        /// <summary>The shader's _BridgeJoin: 0 until joined, a flare of 1, then <see cref="JoinRest"/>.</summary>
        public float Join { get; private set; }
        /// <summary>Seconds in force (-1 = not in force).</summary>
        public float Since => m_Since;

        /// <summary>Advance by <paramref name="dt"/> with the bridge in force or not.</summary>
        public void Tick(bool inForce, float dt)
        {
            if (!inForce)
            {
                m_Since = -1f;
                State = Phase.Preview;
                Join = 0f;
                return;
            }
            m_Since = m_Since < 0f ? 0f : m_Since + System.Math.Max(dt, 0f);
            float t = m_Since - JoinDelay;
            if (t < 0f)
            {
                State = Phase.Active;
                Join = 0f;
                return;
            }
            State = Phase.Joined;
            if (t < JoinRise) Join = Smooth(t / JoinRise);
            else Join = JoinRest + (1f - JoinRest) * (1f - Smooth(System.Math.Min((t - JoinRise) / JoinSettle, 1f)));
        }

        /// <summary>Start already joined (a bridge in force when the level loads: no flare).</summary>
        public void SettleJoined()
        {
            m_Since = JoinDelay + JoinRise + JoinSettle;
            State = Phase.Joined;
            Join = JoinRest;
        }

        static float Smooth(float x)
        {
            x = x < 0f ? 0f : x > 1f ? 1f : x;
            return x * x * (3f - 2f * x);
        }
    }
}
