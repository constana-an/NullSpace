using UnityEngine;

public sealed class ModelCityOpeningWorkingSection : MonoBehaviour
{
    public MeshRenderer halfBuilt, temporaryLid;
    public ModelCityOpeningUnfinishedMiniature previous;
    public void Select(int choice){
        previous.Select(true);
        halfBuilt.enabled=choice!=0;
        temporaryLid.enabled=choice==2;
    }
}
