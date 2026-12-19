using UnityEngine;

// Holds both physical drawings for the instrumented A/B. There is no Update or input listener.
public sealed class ModelCityPaperHandoffVisual : MonoBehaviour
{
    public MeshFilter page, elevation, fittedMarks;
    public Mesh originalPage,originalElevation,originalMarks,foldedPage,foldedElevation,foldedMarks;
    public MeshRenderer registration;
    public void ForReview(bool engaged){
        page.sharedMesh=engaged?foldedPage:originalPage;
        elevation.sharedMesh=engaged?foldedElevation:originalElevation;
        fittedMarks.sharedMesh=engaged?foldedMarks:originalMarks;
        registration.enabled=engaged;
    }
}
