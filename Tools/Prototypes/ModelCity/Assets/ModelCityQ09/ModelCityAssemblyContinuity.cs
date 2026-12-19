using UnityEngine;
public sealed class ModelCityAssemblyContinuity : MonoBehaviour
{
  public MeshRenderer smallSection, fullSection, carriage, backing, newInnerGuide, previousClearRoof;
  public Transform[] originalGuidePlate;
  public Vector3[] guideBefore;
  public MeshRenderer[] sourceSplints, fittedSplints;
  public void ScaleView(bool on){
     smallSection.enabled=fullSection.enabled=carriage.enabled=newInnerGuide.enabled=on;
     previousClearRoof.enabled=!on;
     for(int i=0;i<originalGuidePlate.Length;i++)originalGuidePlate[i].position=guideBefore[i]+Vector3.up*(on?.314f:0);
  }
  public void AssemblyView(bool on){backing.enabled=on;foreach(var r in fittedSplints)r.enabled=on;foreach(var r in sourceSplints)r.enabled=on;}
}
