using UnityEngine;

// Original lower optic remains in its old gallery. The fixed upper facet is a real second plane.
public sealed class ModelCityNorthFoldedOptics:MonoBehaviour
{
    public MeshFilter lower;
    public Mesh original,cut;
    public NorthInspectionGlass upper,legacy;
    public MeshRenderer foldedFrame;
    // Used only by opt-in proof; ordinary gameplay starts in the baked folded configuration.
    public void ForReview(bool current){
        lower.sharedMesh=current?cut:original;
        upper.gameObject.SetActive(current);
        foldedFrame.enabled=current;
    }
}
