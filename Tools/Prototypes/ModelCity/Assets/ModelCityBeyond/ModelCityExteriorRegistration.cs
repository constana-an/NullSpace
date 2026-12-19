using UnityEngine;
public sealed class ModelCityExteriorRegistration : MonoBehaviour
{
    public MeshRenderer underlay, wall, door, workbench, roof, lamp;
    public MeshRenderer[] glassLaminates;
    public MeshRenderer foldedStock;
    public MeshRenderer planReference, originalDesk, originalFront;
    public MeshRenderer[] Print=>new[]{underlay,wall,door,workbench,roof,lamp};
    public void PrintForQA(bool on){foreach(var r in Print)r.enabled=on;}
}
