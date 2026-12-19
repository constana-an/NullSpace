using UnityEngine;

public sealed class ModelCityOpeningHighGlass : MonoBehaviour
{
    public MeshRenderer highGlass, thinRetainers;
    public Material diffusion, lighterRide;
    public void Select(int i){
        highGlass.enabled=thinRetainers.enabled=i!=0;
        highGlass.sharedMaterial=i==2?lighterRide:diffusion;
    }
}
