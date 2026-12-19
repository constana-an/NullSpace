using UnityEngine;

public sealed class ModelCityShadowPenumbra : MonoBehaviour
{
    public MeshRenderer near,far,walk;
    public Material nearPrevious,farPrevious,walkPrevious,lowerSpread,softSpan,clearSpan;
    public void Select(int i) {
        near.sharedMaterial=i==0?nearPrevious:lowerSpread;
        far.sharedMaterial=i==0?farPrevious:lowerSpread;
        walk.sharedMaterial=i==0?walkPrevious:i==2?clearSpan:softSpan;
    }
}
