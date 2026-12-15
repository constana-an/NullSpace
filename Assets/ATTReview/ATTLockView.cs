using UnityEngine;
using NullSpace.Spatial;

namespace ATT {
public partial class ATTLock {
    public Renderer film;
    public Transform skin;
    public const int Interior=11,Balcony=12,Portal=13;
    Camera beyond;
    RenderTexture across;
    MaterialPropertyBlock filmProps;

    // Physical coordinates and colliders never move for rendering. Only the single hull's visual
    // shell is projected into the target view for the duration of the offscreen draw.
    void LateUpdate(){ if(!recording && !testing && motor && !paused)Window(); }
    void Window() {
        var from=s.upper?high:low;var to=s.upper?low:high;
        eye.cullingMask=~(1<<(s.upper?Interior:Balcony));
        float distance=Mathf.Abs(eye.transform.position.z-from.position.z);
        film.enabled=s.helm && distance<13.5f;
        if(!film.enabled)return;
        film.transform.position=from.position+Vector3.up*.5f;
        Vector3 toward=from.position+Vector3.up*.65f-eye.transform.position;
        if(Vector3.Dot(eye.transform.forward,toward)<-1.7f)return;
        if(!beyond) {
            beyond=new GameObject("J03 | opposite view").AddComponent<Camera>();
            beyond.transform.SetParent(transform);beyond.enabled=false;
            across=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32);
            across.Create();
            filmProps=new MaterialPropertyBlock();filmProps.SetTexture("_Across",across);
            film.SetPropertyBlock(filmProps);
        }
        var a=Frame(from,s.upper);var b=Frame(to,!s.upper);
        beyond.CopyFrom(eye);beyond.enabled=false;
        beyond.targetTexture=across;beyond.aspect=eye.aspect;
        beyond.cullingMask=~((1<<(s.upper?Balcony:Interior))|(1<<Portal));
        beyond.transform.SetPositionAndRotation(DoorTraversalSolver.RigidPoint(a,b,eye.transform.position),
            DoorTraversalSolver.RigidRotation(a,b)*eye.transform.rotation);
        beyond.projectionMatrix=eye.projectionMatrix;
        Vector3 n=s.upper?Vector3.back:Vector3.forward;
        var m=beyond.worldToCameraMatrix;
        Vector3 normal=m.MultiplyVector(n),origin=m.MultiplyPoint(to.position+.003f*n);
        if(distance>.045f && Vector3.Dot(n,eye.transform.forward)>.1f)
            beyond.projectionMatrix=beyond.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(origin,normal)));
        var pos=skin.localPosition;
        try {
            skin.position+=to.position-from.position;
            beyond.Render();
        } finally {skin.localPosition=pos;}
    }
    void OnDestroy(){if(across){across.Release();Destroy(across);}}
}
}
