using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>Stateless maths behind <see cref="PlayerViewMotion"/>, kept separate so it can be unit-tested.</summary>
    public static class ViewMotionMath
    {
        /// <summary>
        /// Eye offset for a point in the stride. <paramref name="stepPhase"/> runs 0→1 from one footfall to the next;
        /// the eye is lowest at the footfall (phase 0) and highest mid-step. The sway leans over the planted foot,
        /// alternating sides each step. Returns (lateral m, vertical m, roll degrees) before weighting.
        /// </summary>
        public static Vector3 Stride(float stepPhase, int stepIndex, float verticalAmplitude, float lateralAmplitude,
            float rollDegrees)
        {
            float side = (stepIndex & 1) == 0 ? 1f : -1f;
            float vertical = -verticalAmplitude * (0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * stepPhase));
            float sway = Mathf.Sin(Mathf.PI * stepPhase) * side;
            return new Vector3(lateralAmplitude * sway, vertical, rollDegrees * sway);
        }

        /// <summary>Semi-implicit Euler step of a damped spring pulling <paramref name="x"/> to 0.</summary>
        public static void SpringStep(ref float x, ref float velocity, float stiffness, float damping, float dt)
        {
            velocity += (-stiffness * x - damping * velocity) * dt;
            x += velocity * dt;
        }

        /// <summary>
        /// Initial velocity that makes a (near-)critically damped spring at rest overshoot to about
        /// <paramref name="depth"/> before returning: v0 = depth·ω·e with ω = √stiffness.
        /// </summary>
        public static float KickForDepth(float depth, float stiffness) => depth * Mathf.Sqrt(stiffness) * 2.71828f;
    }
}
