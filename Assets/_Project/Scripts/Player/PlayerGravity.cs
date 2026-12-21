using System;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Current gravity direction and the player's Up reference (GDD 3.5 / 7.8).
    /// Does not move anything itself; PlayerMotor reads it every step.
    /// Prototype rule: direction is always snapped to one of the six world axes.
    /// </summary>
    public class PlayerGravity : MonoBehaviour
    {
        [SerializeField] PlayerTuning tuning;
        [SerializeField] Vector3 down = Vector3.down;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }

        public Vector3 Down => down;
        public Vector3 Up => -down;
        public Vector3 GravityVector => down * tuning.gravity;

        /// <summary>Raised with the new down direction after it changes.</summary>
        public event Action<Vector3> GravityChanged;

        public void SetDown(Vector3 direction)
        {
            Vector3 snapped = GravityAxis.Snap(direction);
            if (snapped == down) return;
            down = snapped;
            GravityChanged?.Invoke(down);
        }

        /// <summary>
        /// Surface gravity (ch7 sanctuary vault, the one exception to the six-axis rule): the direction as given, for a
        /// caller that follows a curved surface. Everything else uses <see cref="SetDown"/>.
        /// </summary>
        public void SetSurfaceDown(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return;
            direction.Normalize();
            if (direction == down) return;
            down = direction;
            GravityChanged?.Invoke(down);
        }
    }
}
