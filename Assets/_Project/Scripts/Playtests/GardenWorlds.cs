using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        public Material nightSky;
        Material normalSky;
        bool probeOnly;
        Camera lake;
        Material pool;
        RenderTexture reflection;
        GameObject vista;
        Color equator,ground;
        const int NightLayer=30;
        readonly Plane[] lakePlanes=new Plane[6];
        static readonly Bounds WaterPatch=new Bounds(new Vector3(6.4f,-.45f,-7.2f),new Vector3(14.8f,.19f,10.9f));
        void PreparePool()
        {
            probeOnly=Environment.GetCommandLineArgs().Contains("-gardenProbe");
            normalSky=RenderSettings.skybox;
            equator=RenderSettings.ambientEquatorColor;ground=RenderSettings.ambientGroundColor;
            // Only the facade and moon enter this view. Positive scales, no recursive water.
            vista=new GameObject("C8 Night / reflected only");
            foreach(string key in new[]{"Glow","Moon"}){
                var clone=Instantiate(parts[key],vista.transform,false);
                foreach(var renderer in clone.GetComponentsInChildren<MeshRenderer>(true)){
                    renderer.gameObject.layer=NightLayer;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                }
                clone.SetActive(true);
            }
            cam.cullingMask&=~(1<<NightLayer);
            lake=new GameObject("C8 Water / off axis lookup").AddComponent<Camera>();
            lake.transform.SetParent(vista.transform,false);
            lake.enabled=false;lake.cullingMask=1<<NightLayer;
            lake.clearFlags=CameraClearFlags.SolidColor;lake.backgroundColor=new Color(.043f,.084f,.17f);
            lake.nearClipPlane=.1f;lake.farClipPlane=90;lake.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(2);
            lake.aspect=1;lake.allowMSAA=false;
            reflection=new RenderTexture(1536,1536,24,RenderTextureFormat.ARGB32);
            reflection.wrapMode=TextureWrapMode.Clamp;lake.targetTexture=reflection;
            pool=parts["Garden"].GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("_D05_")).material;
            pool.SetTexture("_Night",reflection);
            if(Polished)PrepareShore();
            foreach(float x in new[]{-2.48f,2.48f}){
                foreach(float z in new[]{-5.96f,-1.04f,4.1f}){
                    var lamp=new GameObject("E03 / landing light").AddComponent<Light>();
                    lamp.transform.SetParent(parts["Night"].transform);
                    lamp.transform.position=new Vector3(x,1.25f,z);
                    lamp.type=LightType.Point;lamp.color=new Color(1,.49f,.15f);lamp.range=4.7f;lamp.intensity=4.4f;
                }
            }
        }
        void LightWorld()
        {
            bool night=zone==5,valley=zone==4;
            vista.SetActive(zone<=3);
            if(Integrated)poolValid=shoreValid=false;
            RenderSettings.skybox=night?nightSky:Polished?morning:normalSky;
            cam.clearFlags=(Polished || night)?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            sun.intensity=night?.46f:valley?1.59f:1.32f;
            RenderSettings.ambientEquatorColor=night?new Color(.13f,.2f,.34f):equator;
            RenderSettings.ambientGroundColor=night?new Color(.08f,.12f,.26f):ground;
            RenderSettings.fogDensity=night?.011f:valley?.015f:.008f;
            if(valley){
                sun.color=new Color(1,.868f,.623f);
                RenderSettings.ambientSkyColor=new Color(.95f,.98f,1);
                RenderSettings.fogColor=cam.backgroundColor=new Color(.934f,.953f,.887f);
            }
        }
        void DrawPool(Vector3 eye,Vector3 forward)
        {
            if(Refined)DrawBorrow(eye,forward);
            if(Polished && zone<=3)ReflectBank(eye,forward);
            if(Integrated && !showFacade)return;
            if(zone>3 || eye.z < -11.92f || forward.z>.88f)return;
            GeometryUtility.CalculateFrustumPlanes(cam,lakePlanes);
            if(!GeometryUtility.TestPlanesAABB(lakePlanes,WaterPatch))return;
            // Reflection across the -0.45 m water line. Rotate to the south bank's local frame.
            lake.transform.position=new Vector3(6.4f-eye.x,-eye.y-.45f,-11.9f-eye.z);
            if(Integrated && poolValid && reflection.IsCreated() && (poolEye-eye).sqrMagnitude<.000001f)return;
            lake.Render();
            poolEye=eye;poolValid=true;captures++;
        }
        void LateUpdate()
        {
            if(Finale && !probeOnly && parts!=null)FrameTower(cam.transform.position);
            if(lake!=null && !probeOnly)
                DrawPool(cam.transform.position,cam.transform.forward);
        }
        void OnDestroy()
        {
            if(Integrated && previousMaps!=null)LightmapSettings.lightmaps=previousMaps;
            if(canopy){canopy.targetTexture=null;dayView.Release();Destroy(dayView);Destroy(canopy.gameObject);}
            if(Refined)DisposeBorrow();
            if(!lake)return;
            lake.targetTexture=null;reflection.Release();Destroy(reflection);Destroy(pool);Destroy(vista);
        }
        string WorldLink(Vector3 eye,Vector3 look,bool press)
        {
            if(zone==5 || zone==4){
                bool isNight=zone==5;
                Vector3 anchor=isNight?new Vector3(0,1.65f,-5.6f):new Vector3(-10.67f,1.65f,0);
                if(Vector3.Distance(eye,anchor)<2.52f){
                    if(press)Go((isNight?9:13)+(Finale?10:0));
                    return isNight?"E    Return to the lake":"E    Return to the courtyard";
                }
                return isNight?"Night    /    Return to the end of the lantern path":"Valley    /    Return to the west lookout";
            }
            if(zone>3)return null;
            if(Vector3.Distance(eye,new Vector3(6.4f,1.65f,-1.88f))<2.37f){
                if(look.z>-.54f || look.y>-.12f)return "Look down at the pavilion in the water";
                if(press)Go(Finale?20:10);
                return "E    Enter the reflection";
            }
            Vector3 toLeaf=new Vector3(-24.19f,.72f,-17.15f)-eye;
            if(toLeaf.magnitude<=2.5f){
                if(Vector3.Dot(toLeaf.normalized,look)<.91f)return "Look at the leaf in the rock";
                if(press)Go(Finale?24:14);
                return "E    Follow the leaf";
            }
            return null;
        }
    }
}
