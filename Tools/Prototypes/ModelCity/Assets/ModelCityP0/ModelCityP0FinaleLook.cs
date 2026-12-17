using System;
using UnityEngine;

public sealed class ModelCityP0FinaleLook : MonoBehaviour {
    [Serializable] public struct LightMix { public Light source; public float day, dusk; }
    [Serializable] public struct WindowMix { public Renderer panel; public Color day, dusk; }
    public LightMix[] lights;
    public WindowMix[] windows;
    public Camera view;
    public Transform pencil;
    public GameObject emptyMark;
    public Vector3 pencilSeated, pencilWaiting;
    public Color daySky,dayEquator,dayGround,dayClear;
    public Color duskSky,duskEquator,duskGround,duskClear;
    MaterialPropertyBlock windowBlock;
    float evening, seating, installedTarget, duskTarget;
    public float Blend=>evening;
    public float Seat=>seating;
    public void SetStage(int stage, bool snap) {
        duskTarget=stage>=9?1f:0f;
        installedTarget=stage>=10?1f:0f;
        if(snap){ evening=duskTarget;seating=installedTarget;Apply(); }
    }
    public void Advance(float dt) {
        if(evening==duskTarget&&seating==installedTarget)return;
        evening=Mathf.MoveTowards(evening,duskTarget,dt/1.5f);
        seating=Mathf.MoveTowards(seating,installedTarget,dt/.68f);
        Apply();
    }
    void Apply(){
        float t=Mathf.SmoothStep(0,1,evening);
        foreach(var e in lights) if(e.source) e.source.intensity=Mathf.Lerp(e.day,e.dusk,t);
        RenderSettings.ambientSkyColor=Color.Lerp(daySky,duskSky,t);
        RenderSettings.ambientEquatorColor=Color.Lerp(dayEquator,duskEquator,t);
        RenderSettings.ambientGroundColor=Color.Lerp(dayGround,duskGround,t);
        view.backgroundColor=Color.Lerp(dayClear,duskClear,t);
        if(windowBlock==null)windowBlock=new MaterialPropertyBlock();
        foreach(var w in windows){
            windowBlock.SetColor("_Color",Color.Lerp(w.day,w.dusk,t));
            w.panel.SetPropertyBlock(windowBlock);
        }
        var f=Mathf.SmoothStep(0,1,seating);
        pencil.position=Vector3.Lerp(pencilWaiting,pencilSeated,f)+Vector3.up*Mathf.Sin(f*Mathf.PI)*.037f;
        pencil.rotation=Quaternion.Euler(0,Mathf.Lerp(-17f,0,f),0);
        if(emptyMark)emptyMark.SetActive(f<.94f);
    }
}
