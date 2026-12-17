using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    // The prompt-side counterweight follows the real batten, including stalls, resets and checkpoint loads.
    public sealed class OperaCueCounterweight : MonoBehaviour
    {
        [SerializeField] MovingPlatform batten;
        [SerializeField] float low, high;

        [SerializeField] Transform fabric;
        float sinceStop = 10f;
        bool inTravel;

        public void SetFabric(Transform pivot) => fabric = pivot;

        public void Configure(MovingPlatform source, float lowMark, float highMark)
        {
            batten = source;
            low = lowMark;
            high = highMark;
            LateUpdate();
        }

        void LateUpdate()
        {
            var motion = batten.Motion;
            float lift = Mathf.InverseLerp(motion.StopOffset(0), motion.StopOffset(1), motion.Offset);
            var p = transform.localPosition;
            p.y = Mathf.Lerp(high, low, lift);
            transform.localPosition = p;
            if (fabric)
            {
                // The fly pocket takes up loose fabric only at the end of the
                // actual upward travel. The visible lower batten stays on the
                // same fabric pivot; the physical travel and stop state do not change.
                float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.73f, 1f, lift));
                fabric.localScale = new Vector3(1f, Mathf.Lerp(1f,.44f,gather),1f);
            }
            if (!Application.isPlaying || GamePause.IsPaused) return;
            bool quiet = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            bool moving = batten.IsMoving && !batten.IsBlocked;
            // The carriage stays in its guide. Only the suspension and textile settle;
            // the actual platform, travel stops and player colliders never move with them.
            if (quiet || batten.IsBlocked || moving) sinceStop = 10f;
            else if (inTravel) sinceStop = 0;
            inTravel = moving;
            float wave = sinceStop < 1.6f ? Mathf.Exp(-3.6f * sinceStop) * Mathf.Sin(14f * sinceStop) : 0f;
            sinceStop += Time.deltaTime;
            transform.localRotation = Quaternion.Euler(0, 0, wave * 2.6f);
            if (fabric)
            {
                float drift = !quiet && moving ? Mathf.Sin(Time.time * 4f) * .37f : 0f;
                fabric.localRotation = Quaternion.Euler(drift + wave * .82f, 0, 0);
            }
        }
    }
}
