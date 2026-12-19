using UnityEngine;

public sealed class ModelCityOpeningUnfinishedMiniature : MonoBehaviour
{
    public MeshRenderer oldRoof;
    public MeshRenderer[] oldShoulders;
    public MeshRenderer openedShell, actualDoorPly;
    public void Select(bool composed){
        oldRoof.enabled=!composed;
        foreach(var r in oldShoulders)r.enabled=!composed;
        openedShell.enabled=actualDoorPly.enabled=composed;
    }
}
