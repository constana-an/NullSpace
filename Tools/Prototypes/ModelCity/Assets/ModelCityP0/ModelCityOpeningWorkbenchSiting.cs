using System;
using UnityEngine;

public sealed class ModelCityOpeningWorkbenchSiting : MonoBehaviour
{
    public Transform[] witnessRoots;
    public Vector3[] earlierPositions;
    public Quaternion[] earlierRotations;
    public Vector3 pivot;
    public Vector3 offset;
    public float angle;
    public void Place(Vector3 delta,float yaw) {
        if(witnessRoots.Length!=earlierPositions.Length||witnessRoots.Length!=earlierRotations.Length)
            throw new InvalidOperationException("four actual original desk components");
        var turn=Quaternion.Euler(0,yaw,0);
        for(int i=0;i<witnessRoots.Length;i++)
            witnessRoots[i].SetPositionAndRotation(pivot+turn*(earlierPositions[i]-pivot)+delta,turn*earlierRotations[i]);
        Physics.SyncTransforms();
    }
    public void Select(int v) {if(v==0)Place(Vector3.zero,0);else if(v==1)Place(offset,angle);else if(v==2)Place(new Vector3(-.38f,0,.16f),-72f);else Place(new Vector3(-.80f,0,-.035f),0);}
}
