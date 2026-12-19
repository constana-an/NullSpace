using UnityEngine;
public sealed class ModelCityCenteredPaperReceiver : MonoBehaviour
{
    public MeshRenderer curl,score;
    public Light oldSource;
    public void Select(bool v){curl.enabled=score.enabled=v;}
}
