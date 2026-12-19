using UnityEngine;

public sealed class ModelCityReceiverTracingFold : MonoBehaviour
{
    public MeshRenderer continuousSheet, scores, turnedSide;
    public Light originalLamp;
    public void Select(bool seen){continuousSheet.enabled=scores.enabled=turnedSide.enabled=seen;}
}
