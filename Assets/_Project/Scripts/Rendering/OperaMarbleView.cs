using UnityEngine;

namespace NullSpace.Rendering
{
    // The stalls can see the foyer AABB through a closed partition. Only
    // render the marble from within the lobby, its landing, or a doorway.
    [DisallowMultipleComponent, RequireComponent(typeof(PlanarMirror))]
    public sealed class OperaMarbleView : MonoBehaviour
    {
        [SerializeField] float centreZ;
        PlanarMirror pane;

        public void Configure(float foyerZ) => centreZ = foyerZ;

        void OnEnable()
        {
            pane = GetComponent<PlanarMirror>();
            pane.Gate = CanSee;
        }

        void OnDisable()
        {
            if (pane && pane.Gate == CanSee) pane.Gate = null;
        }

        // SHD_C7_Compiled has already faded the reflection at 9.22 m.
        bool CanSee(Camera viewer) => Mathf.Abs(viewer.transform.position.z - centreZ) < 9.25f;
    }
}
