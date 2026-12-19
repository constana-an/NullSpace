using UnityEngine;

// Prepared scene is already final in ordinary play. Historical switches are opt-in recording only.
public sealed class ModelCityOpeningWorkingTable:MonoBehaviour
{
    public MeshRenderer oldPage,oldTracing,newPage,diffuser;
    public Material[] pale;
    public void ForReview(bool on){
        oldPage.enabled=oldTracing.enabled=!on;
        newPage.enabled=diffuser.enabled=on;
        diffuser.sharedMaterials=pale;
    }
}
