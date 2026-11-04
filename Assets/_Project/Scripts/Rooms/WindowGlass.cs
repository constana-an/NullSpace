using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Marks a window pane's collider (v1.1 Q7): it stops the player but not the eye, so sight checks (gaze discovery)
    /// look through it. Tagged by component rather than by Layer, like the rest of the collision queries.
    /// </summary>
    [DisallowMultipleComponent]
    public class WindowGlass : MonoBehaviour
    {
        public static bool Is(Collider collider) => collider != null && collider.GetComponent<WindowGlass>() != null;
    }
}
