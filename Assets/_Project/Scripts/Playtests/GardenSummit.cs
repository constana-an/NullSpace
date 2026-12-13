using System.IO;
using UnityEngine;
using NullSpace.Player;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        const float Expansion=2.65f;
        static readonly Vector3 Datum=new(23.4f,9.65f,20.85f);
        string savePath=>Path.Combine(Application.persistentDataPath,"C8-M5-study.json");
        float noticeUntil;
        string notice;
        [System.Serializable] sealed class SillSave
        {
            public int revision,checkpoint;
            public bool joined,near;
            public Vector3 feet;
            public float yaw,pitch,ring,slider;
        }
        void Notify(string text){notice=text;noticeUntil=Time.unscaledTime+2;}
        bool SaveSill(string file)
        {
            var p=motor.FeetPosition;
            if(!motor.IsGrounded || zone>3 || p.z<17.28f || Mathf.Abs(p.y-8)>.085f || p.x<14 || (p.z<22 && p.x<20)){
                Notify("Save while standing in the study or on the summit");
                return false;
            }
            var data=new SillSave{revision=5,checkpoint=checkpoint,joined=joined,near=summit,feet=p,
                yaw=motor.transform.eulerAngles.y,pitch=motor.GetComponentInChildren<PlayerCamera>().Pitch,ring=angleGoal,slider=slideGoal};
            File.WriteAllText(file,JsonUtility.ToJson(data));
            Notify("Study checkpoint saved");
            return true;
        }
        bool LoadSill(string file)
        {
            if(!File.Exists(file)){Notify("K    Save a study checkpoint first");return false;}
            SillSave d;
            try{d=JsonUtility.FromJson<SillSave>(File.ReadAllText(file));}
            catch(System.ArgumentException){Notify("Invalid study checkpoint");return false;}
            if(d==null || d.revision!=5 || d.checkpoint<0 || d.checkpoint>=stops.Length ||
               d.feet.z<17.28f || d.feet.z>78 || d.feet.x<14 || d.feet.x>33 || Mathf.Abs(d.feet.y-8)>.085f ||
               (!d.near && d.feet.z>22.41f))return false;
            checkpoint=d.checkpoint;zone=d.near?3:1;joined=d.joined;summit=d.near;
            angle=angleGoal=d.ring;slide=slideGoal=d.slider;
            Refresh();
            motor.Teleport(d.feet,Quaternion.Euler(0,d.yaw,0));
            motor.GetComponentInChildren<PlayerCamera>().SetPitch(d.pitch);
            lastFeet=d.feet;
            FrameTower(d.feet+1.65f*Vector3.up);
            Notify("Study checkpoint restored");
            return true;
        }
        void FrameTower(Vector3 eye)
        {
            if(zone>3 || summit)return;
            Transform far=parts["Far"].transform;
            float k=Mathf.Clamp01((eye.z-17.4f)/3.16f)*Mathf.Clamp01((4.1f-Mathf.Abs(eye.x-23.4f))/1.81f)
                *Mathf.Clamp01((eye.y-7.35f)/1.72f);
            k=Mathf.SmoothStep(0,1,k);
            // Move the low-detail facade along the same sightline as the near tower.
            float depth=Mathf.Lerp(Expansion,1,k);
            float scale=depth/Expansion;
            far.localScale=Vector3.one*scale;
            far.position=(depth-scale)*Datum+(1-depth)*Vector3.Lerp(Datum,eye,k);
        }
        void UpdateVista(Vector3 eye,bool press)
        {
            if(zone>3)return;
            bool enable=summit;
            if(summit && eye.z<20.51f)enable=false;
            if(!summit && eye.z>=20.72f && eye.z<22.44f && Mathf.Abs(eye.x-23.4f)<1.04f &&
               eye.y>=9.1f && (press || eye.z>=20.85f))enable=true;
            if(summit!=enable){
                summit=enable;
                zone=enable?3:1;
                Refresh();
            }
            FrameTower(eye);
        }
    }
}
