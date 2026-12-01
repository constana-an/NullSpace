using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §7 a paper panel (<c>Shoji_&lt;id&gt;</c>): its transform is the paper frame (position = centre on the
    /// wall's interior face, forward = out of the room into the wall, right = the viewer's right from inside, up = up);
    /// its BoxCollider is the paper (just proud of the wall), which the shoji gaze ray hits.
    /// </summary>
    public class ShojiPanel : MonoBehaviour
    {
        [SerializeField] string shojiId;
        [SerializeField] float width, height, depth;

        public string Id => shojiId;
        public float Width => width;
        public float Height => height;
        public float Depth => depth;

        public void Configure(string id, float w, float h, float d)
        {
            shojiId = id;
            width = w;
            height = h;
            depth = d;
        }

        public ShojiPanelFrame Frame => new ShojiPanelFrame(transform.position, transform.forward, transform.right, transform.up,
            width, height, depth);
    }
}
