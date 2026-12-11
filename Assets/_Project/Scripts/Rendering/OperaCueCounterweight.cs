using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    // The prompt-side counterweight follows the real batten, including stalls, resets and checkpoint loads.
    public sealed class OperaCueCounterweight : MonoBehaviour
    {
        [SerializeField] MovingPlatform batten;
        [SerializeField] float low, high;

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
        }
    }
}
