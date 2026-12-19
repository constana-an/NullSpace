using UnityEngine;

// Existing and re-hung geometry are compared only on the explicit native QA route.
public sealed class ModelCityReturnFoldVisual:MonoBehaviour
{
    public MeshFilter fold;
    public Mesh before,after;
    public void ForReview(bool current)
        =>fold.sharedMesh=current?after:before;
}
