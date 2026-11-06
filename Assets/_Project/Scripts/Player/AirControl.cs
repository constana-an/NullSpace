using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// SYS-20 (Levels_v0.2 §0.3 D5): airborne steering accelerates only — it never brakes. The velocity component
    /// along the wish direction grows toward <paramref name="walkSpeed"/> while it is below it and is left alone at
    /// or above it; the component perpendicular to the wish converges toward 0. No input = no change, so a launch
    /// speed earned by falling (Level 05) survives the whole flight. Pure function of the horizontal plane (⊥ up),
    /// so any gravity axis uses the same code path.
    /// </summary>
    public static class AirControl
    {
        public static Vector3 Step(Vector3 horizontal, Vector3 wishDir, float walkSpeed, float airAcceleration, float dt)
        {
            if (wishDir.sqrMagnitude < 1e-8f) return horizontal;

            float along = Vector3.Dot(horizontal, wishDir);
            float newAlong = along < walkSpeed ? Mathf.Min(along + airAcceleration * dt, walkSpeed) : along;

            Vector3 perpendicular = horizontal - wishDir * along;
            float perpMagnitude = perpendicular.magnitude;
            float newPerpMagnitude = Mathf.Max(0f, perpMagnitude - airAcceleration * dt);
            Vector3 newPerp = perpMagnitude > 1e-8f
                ? perpendicular * (newPerpMagnitude / perpMagnitude)
                : Vector3.zero;

            return wishDir * newAlong + newPerp;
        }
    }
}
