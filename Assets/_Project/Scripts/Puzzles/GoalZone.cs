using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// The level's completion trigger (v1.1 §4.3 Goal_C, the EXIT pad). A box in the parent's space whose origin is the
    /// bottom centre. Checked by <see cref="PuzzleDirector"/> against the player's feet every frame — no physics
    /// trigger, so it does not depend on the kinematic body's contact callbacks.
    /// </summary>
    public class GoalZone : MonoBehaviour
    {
        [SerializeField] string goalId = "Goal";
        [SerializeField] Vector3 size = new Vector3(2f, 2f, 2f);
        [Tooltip("goal.ending (S10B): reaching it plays the EndingDirector sequence instead of the completion screen.")]
        [SerializeField] bool isEnding;

        public string GoalId { get => goalId; set => goalId = value; }
        public Vector3 Size { get => size; set => size = value; }
        /// <summary>The level's ending trigger (<c>GoalLayout.ending</c>): completion hands over to the EndingDirector.</summary>
        public bool IsEnding { get => isEnding; set => isEnding = value; }

        /// <summary>World centre of the box.</summary>
        public Vector3 Center => transform.TransformPoint(Vector3.up * (size.y * 0.5f));

        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.z) <= size.z * 0.5f
                   && local.y >= -0.05f && local.y <= size.y;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.75f, 0.6f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * (size.y * 0.5f), size);
        }
    }
}
