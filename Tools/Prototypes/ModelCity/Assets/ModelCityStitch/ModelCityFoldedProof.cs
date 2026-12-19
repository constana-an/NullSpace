using UnityEngine;
public sealed class ModelCityFoldedProof:MonoBehaviour
{
    public Renderer[] replaced;
    public Renderer[] made;
    public Renderer exactBlank;
    public Renderer actualReceiver;
    public Renderer northThreshold;
    public void ForReview(bool adopted){
        foreach(var a in replaced) if(a)a.enabled=!adopted;
        foreach(var a in made) if(a)a.enabled=adopted;
    }
    // Nobody's view, pose, collision, valve, or checkpoint is driven by presentation.
}
