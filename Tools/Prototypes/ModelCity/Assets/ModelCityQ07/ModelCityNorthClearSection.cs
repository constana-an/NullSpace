using UnityEngine;

// Four surveyed art surfaces and two genuine new fittings. Comparison is opt-in QA only.
public sealed class ModelCityNorthClearSection:MonoBehaviour
{
    public MeshRenderer oldRail,oldAsh,oldGrid,oldCap,oldApproach,rail,roof;
    public MeshFilter roofMesh;
    public Mesh fitted;
    public MeshRenderer[] Old()=>new[]{oldRail,oldAsh,oldGrid,oldCap,oldApproach};
    public void ForReview(bool useNew){
        foreach(var o in Old())o.enabled=!useNew;
        roofMesh.sharedMesh=fitted;
        rail.enabled=useNew;
        roof.enabled=useNew;
    }
}
