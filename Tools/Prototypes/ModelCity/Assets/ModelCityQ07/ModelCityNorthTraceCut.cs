using UnityEngine;

// Baked ordinary architecture. Historical switching exists only in the opt-in review.
public sealed class ModelCityNorthTraceCut:MonoBehaviour
{
    public MeshRenderer backing, head, shapedBack, shapedHead, shutter;
    public MeshFilter shadeFilter;
    public Mesh halfShade;
    public void ForReview(bool on){
        backing.enabled=head.enabled=!on;
        shapedBack.enabled=shapedHead.enabled=shutter.enabled=on;
        shadeFilter.sharedMesh=halfShade;
    }
}
