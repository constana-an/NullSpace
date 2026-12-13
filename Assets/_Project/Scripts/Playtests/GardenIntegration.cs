using System;
using System.IO;
using System.Linq;
using UnityEngine;
using NullSpace.Player;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        public Texture2D[] irradiance;
        public MeshRenderer[] baked;
        public int[] pageIndex;
        LightmapData[] previousMaps;
        bool poolValid,showFacade=true;
        Vector3 poolEye;
        int captures;

        public void InstallLightmaps()
        {
            previousMaps??=LightmapSettings.lightmaps;
            LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
            LightmapSettings.lightmaps=irradiance.Select(t=>new LightmapData{lightmapColor=t}).ToArray();
            if(baked==null)return;
            for(int i=0;i<baked.Length;i++){
                baked[i].lightmapIndex=pageIndex[i];
                baked[i].lightmapScaleOffset=new Vector4(1,1,0,0);
            }
        }

        string gardenFile=>Path.Combine(Application.persistentDataPath,"C8-"+reviewVersion+"-garden.json");
        [Serializable] sealed class GardenSave
        {
            public int version,area,stop;
            public bool bridge,near;
            public Vector3 feet;
            public float yaw,pitch,ring,turnTo,slider,slideTo;
        }

        bool SaveGarden(string path)
        {
            if(!motor.IsGrounded){Notify("Stand on the ground to save");return false;}
            var save=new GardenSave{
                version=6,area=zone,stop=checkpoint,feet=motor.FeetPosition,bridge=joined,near=summit,
                yaw=motor.transform.eulerAngles.y,pitch=motor.GetComponentInChildren<PlayerCamera>().Pitch,
                ring=angle,turnTo=angleGoal,slider=slide,slideTo=slideGoal
            };
            try {
                string tmp=path+".tmp";
                File.WriteAllText(tmp,JsonUtility.ToJson(save));
                if(File.Exists(path))File.Replace(tmp,path,null);
                else File.Move(tmp,path);
            } catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){
                Notify("Could not write checkpoint");return false;
            }
            Notify("Garden saved    /    L   Restore");
            return true;
        }

        bool LoadGarden(string path)
        {
            GardenSave a;
            try{a=JsonUtility.FromJson<GardenSave>(File.ReadAllText(path));}
            catch(Exception e) when(e is IOException || e is ArgumentException || e is UnauthorizedAccessException){
                Notify("No readable garden checkpoint");return false;
            }
            if(a==null || a.version!=6 || a.area<1 || a.area>6 || a.stop<0 || a.stop>=stops.Length ||
               a.near!=(a.area==3) || !(a.feet.sqrMagnitude<20000) || !(Mathf.Abs(a.pitch)<=90) ||
               !(Mathf.Abs(a.yaw)<=360) || !(a.ring>=0 && a.turnTo>=a.ring && a.turnTo-a.ring<=90.01f) ||
               !(a.slider>=0 && a.slider<=1.6f && a.slideTo>=0 && a.slideTo<=1.6f)){
                Notify("Invalid garden checkpoint");return false;
            }
            checkpoint=a.stop;zone=a.area;joined=a.bridge;summit=a.near;
            slide=a.slider;slideGoal=a.slideTo;angle=a.ring;angleGoal=a.turnTo;
            Refresh();
            motor.Teleport(a.feet,Quaternion.Euler(0,a.yaw,0));
            motor.GetComponentInChildren<PlayerCamera>().SetPitch(a.pitch);
            lastFeet=a.feet;
            FrameTower(a.feet+1.65f*Vector3.up);
            Notify("Garden restored");
            return true;
        }

        void GardenTests(bool restart)
        {
            var names=new[]{"outer","C8_entry_sill","C8_slide","C8_bank","joined","C8_ring","glimpse","landing","ridge","study","terrace"};
            for(int i=0;i<names.Length;i++){
                string key=names[i],file=Path.Combine(folder,key+".garden.json");
                var v=shots.Single(a=>a.name==key);
                if(!restart){
                    State(v.scene);
                    joined=i>=4;
                    slide=slideGoal=i>=2?.81f:0;
                    angle=i>=5?139:0;angleGoal=i>=5?180:0;
                    Refresh();Place(v.eye-1.65f*Vector3.up);
                    motor.transform.rotation=Quaternion.Euler(0,v.yaw,0);
                    motor.GetComponentInChildren<PlayerCamera>().SetPitch(-v.pitch);
                    Check("write "+key,SaveGarden(file),$"zone={zone}");
                }
                State(v.scene==4?6:4);
                bool ok=LoadGarden(file);
                for(int k=0;k<12;k++)motor.Simulate(Dt);
                Check("garden restore "+key,ok && motor.IsGrounded && zone==v.scene && joined==(i>=4) &&
                    (v.eye-motor.FeetPosition-1.65f*Vector3.up).magnitude<.045f && summit==(zone==3) &&
                    parts["Joined"].activeSelf==(joined && zone<=3) && parts["Night"].activeSelf==(zone==5) &&
                    parts["Stone"].activeSelf==(zone==4) && parts["Outer"].activeSelf==(zone==6) &&
                    parts["Peak"].activeSelf==summit && Mathf.Abs(slide-(i>=2?.81f:0))<.001f && slide==slideGoal &&
                    angle==(i>=5?139:0) && angleGoal==(i>=5?180:0) && !poolValid &&
                    Mathf.Abs(Mathf.DeltaAngle(motor.transform.eulerAngles.y,v.yaw))<.01f &&
                    Mathf.Abs(motor.GetComponentInChildren<PlayerCamera>().Pitch+v.pitch)<.01f,
                    $"zone={zone} bridge={joined} ring={angle}/{angleGoal} slide={slide} feet={motor.FeetPosition:F3}");
            }
            if(restart)return;
            State(1);
            var temp=Path.Combine(folder,"invalid.tmp");
            File.WriteAllText(temp,"{");
            Check("reject corrupt save",!LoadGarden(temp) && zone==1 && !joined,"no mutation");
            File.Delete(temp);
            var lakeShot=shots.Single(x=>x.name=="glimpse");
            var rot=Quaternion.Euler(-lakeShot.pitch,lakeShot.yaw,0);
            int start=captures;int reflected=shoreCount;
            Snap("poolFresh",lakeShot.eye,rot);
            Snap("poolCached",lakeShot.eye,rot);
            Check("hold reflection",captures==start+1,"same eye");
            if(Polished){
                Check("cached shoreline",shoreCount==reflected+1,"one day capture");
                State(5);
                Check("lantern trees",parts["Lanterns"].activeSelf && !parts["Brook"].activeSelf,"night only");
                State(4);
                Check("gorge foliage",parts["Crags"].activeSelf && !parts["Blossom"].activeSelf,"valley only");
                State(3);
                Check("peak planting",parts["PineGarden"].activeSelf && !parts["Crags"].activeSelf,"after crossing");
            }
            State(5);State(1);
            Snap("poolReturn",lakeShot.eye,rot);
            Check("refresh reflection",captures==start+2,"day/night/day");
            Check("lighting",baked.Length>0 && irradiance.Length==9 && irradiance.All(t=>t!=null) &&
                baked.Select((r,i)=>r && r.lightmapIndex==pageIndex[i] &&
                LightmapSettings.lightmaps[r.lightmapIndex].lightmapColor==irradiance[pageIndex[i]]).All(x=>x),
                $"{baked.Length} renderers");
            var study=shots.Single(x=>x.name=="study");
            foreach(var r in baked)r.lightmapIndex=-1;
            Snap("unlitMap",study.eye,Quaternion.identity);
            InstallLightmaps();
            Snap("litMap",study.eye,Quaternion.identity);
            // Stress the shared silhouette with both meshes present for one frame only.
            parts["Peak"].SetActive(true);
            Snap("bothTowers",Datum,Quaternion.identity);
            State(1);
            if(Refined){
                Vector3 eye=Datum-.12f*Vector3.forward;
                Snap("switchFar",eye,Quaternion.identity);
                float weight=borrowMix;
                State(3);
                Snap("switchNear",eye,Quaternion.identity);
                Check("sill blend",Mathf.Abs(1-weight-borrowMix)<.0001f && weight>.2f && weight<.8f &&
                    !borrowRoot.activeSelf && borrowRoot.GetComponentsInChildren<Collider>(true).Length==0,
                    $"far {weight:F3}, near {borrowMix:F3}, no extra colliders");
                State(1);
            }
            if(Detailed){
                State(6);
                Check("gate dressing",parts["Foregate"].activeSelf && !parts["Fronds"].activeSelf && !parts["Kiln"].activeSelf,"outer only");
                State(1);
                Check("court dressing",!parts["Foregate"].activeSelf && parts["Fronds"].activeSelf && parts["Kiln"].activeSelf,"interior only");
                var walls=groups.SelectMany(x=>x.GetComponentsInChildren<MeshRenderer>(true))
                    .Where(x=>x.sharedMaterial.shader.name=="NullSpace/C8/M9/Limewash").ToArray();
                Check("weathered walls",walls.Length>=5 && walls.All(x=>x.sharedMaterial.shader.isSupported),$"{walls.Length} renderers");
                Snap("roundels",new Vector3(-21.44f,1.65f,-19.57f),Quaternion.Euler(-34,8,0));
                Snap("rainbed",new Vector3(-23.28f,1.5f,-19.56f),Quaternion.Euler(24,-26,0));
                State(6);
                Snap("lime",new Vector3(1.1f,1.65f,-43.46f),Quaternion.identity);
                State(1);
            }
            var survey=shots.Single(x=>x.name=="survey");
            Snap("overview",survey.eye,Quaternion.Euler(-survey.pitch,survey.yaw,0));
        }
    }
}
