using UnityEngine;
using NullSpace.Player;
using NullSpace.Puzzles;

namespace ATT {
// These controllers are disabled in B07. The chapter advances one shared motor and camera.
public partial class ATTCafe {
    internal bool Raised=>phase==1&&!turning;
    internal bool Moving=>turning;
    internal bool AtWheel=>Focus;
    internal void Attach(PlayerMotor actor,Camera view){
        recording=true;motor=actor;eye=view;idle=seal.sharedMaterial;props=new MaterialPropertyBlock();
    }
    internal void Rebuild(bool open){
        turning=false;arrived=returned=false;SetPose(open?1:0);seal.sharedMaterial=idle;
    }
    internal bool Operate()=>TryTurn();
    internal void Run(Vector2 input,float dt,float y,float p,bool reduced){
        quiet=reduced;yaw=y;pitch=p;Step(input,dt);
    }
}
public partial class ATTLock {
    internal bool IsPilot=>s.helm;
    internal bool BerthHigh=>s.helm&&s.upper&&s.z==LockState.End&&s.speed==0;
    internal bool InWarehouse=>Nearby()==Use.Lever;
    internal bool Stable=>s.Idle&&!s.Traffic&&s.speed==0&&climb<=0;
    internal bool InGarden=>s.bolt&&Feet.z>14.4f&&Feet.z<18.6f&&Feet.y<.15f;
    internal string Prompt4=>noticeFor>0?notice:Hint();
    internal int Recoveries=>rescues;
    internal bool Operate(bool alt)=>Act(alt);
    internal LockSave Capture4()=>Snapshot();
    internal float Look4=>yaw;
    internal float Tilt4=>pitch;
    internal void Draw4()=>Window();
    internal void Attach(PlayerMotor actor,Camera view){
        motor=actor;eye=view;recording=true;
        MovingSurfaces.Register(hull);MovingSurfaces.Register(raft);
        Preview();
    }
    internal void Rebuild(LockSave data,bool alley,bool landed){
        SetRoute(alley);Restore(data);if(landed)Stand();
        film.enabled=false;
    }
    internal void SetRoute(bool alley){high.position=alley?Route4.Wrong:Route4.Balcony;}
    internal void Stand(){
        motor.ExitStasis();motor.ApplyCapsuleDimensions();
        motor.Teleport(boat.position+Vector3.up*.025f,Quaternion.identity);
        film.enabled=false;
    }
    internal void Board(){Seat(true);}
    internal void Run(Vector2 input,float dt,float y,float p){yaw=y;pitch=p;Step(input,dt);}
    internal void Release4(){MovingSurfaces.Unregister(hull);MovingSurfaces.Unregister(raft);}
}
public partial class ATTP3 {
    internal PlayerMotor Bind4(){recording=true;Init();return motor;}
    internal bool Stable=>!Busy&&!jam&&still<=0;
    internal int Recoveries=>rescues;
    internal float TideTime=>ebb;
    internal float WaterY=>SeaY;
    internal float Roll4=>Mathf.DeltaAngle(0,eye.transform.eulerAngles.z);
    internal string Prompt4=>noticeTime>0?notice:Status();
    internal void Clear4(){
        task=0;fold=still=motion=elapsed=clock=noticeTime=0;jam=detail=paused=false;ebb=-1;
        Active(blocker,false);if(Application.isPlaying)horn.Stop();
    }
    internal void Link(P3State state){
        s=state;room=rooms[s.level-3];
    }
    internal void Sync4(){Refresh(0);SetLight();}
    internal void Lighting4(){SetLight();}
    internal void Draw4(){if(Level==5)Mirror();}
    internal void Run(Vector2 input,float dt,float y,float p,bool reduced,bool cheap){
        quiet=reduced;lowCost=cheap;yaw=y;pitch=p;Step(input,dt);
    }
    internal bool Use4(int k){
        if(Level==3&&Feet.z>15||Level==4&&Feet.x>5.4f||Level==5&&Feet.z>22)return false;
        if(Level==6&&k==0&&s.towerRoute)return false;
        if(Level==7&&(k==2||s.dry))return false;
        return Act((Key)k);
    }
    internal void Dispose4(){Release();if(reflection)reflection.Release();}
}
}
