using UnityEngine;

// This one seat exists on the actual G01 and G0E fixtures. The arm is art-only, not a separate switch.
public sealed class ModelCityGateRegister : MonoBehaviour
{
    public Transform arm, otherSide;
    public const float StrokeSeconds=.18f;
    public float Stroke {get;private set;}
    public void Pose(float amount){
        Stroke=Mathf.Clamp01(amount);
        float angle=4f+Mathf.SmoothStep(0,49f,Stroke);
        if(arm)arm.localRotation=Quaternion.Euler(0,0,angle);
        // Viewed from the other face the exact same through-shaft turns in the opposite screen direction.
        if(otherSide)otherSide.localRotation=Quaternion.Euler(0,0,-angle);
    }
    public void OnReturnDoor(float phase){
        float squeeze=phase<.17f?phase/.17f:Mathf.Clamp01((.42f-phase)/.25f);
        Pose(squeeze);
    }
}
