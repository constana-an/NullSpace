using UnityEngine;
public sealed class ModelCityFinaleMatchedWorkshop : MonoBehaviour
{
    public MeshRenderer[] replacedPrevious, predecessorSide;
    public MeshRenderer roof, small, rule, drawing, fold, cut, pane;
    public void Use(int mode){
       foreach(var r in replacedPrevious)r.enabled=mode==0;
       roof.enabled=small.enabled=rule.enabled=drawing.enabled=mode!=0;
       fold.enabled=mode==1;
       foreach(var r in predecessorSide)r.enabled=mode!=1;
       cut.enabled=pane.enabled=mode==1;
    }
}
