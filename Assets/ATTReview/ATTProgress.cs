using System;
using UnityEngine;

namespace ATT {
public partial class ATTWalk {
    int bridgePass, bends;
    string notice;
    float noticeUntil;

    bool Deny(string message) {
        notice=message;
        noticeUntil=Time.unscaledTime+2;
        return false;
    }

    bool ToggleBridge() {
        var f=motor.FeetPosition;
        if(solved && ((f.x>111.4f && f.x<132.6f && Mathf.Abs(f.z-116)<2.7f && Mathf.Abs(f.y-6.12f)<2)
            || (f.x>-198.6f && f.x<-197 && Mathf.Abs(f.z-4)<1.65f && Mathf.Abs(f.y-3.3f)<2)))
            return Deny("先离开桥面或门槛，再切换布局");
        Solve(!solved);
        if(!solved && bridgePass<3)bridgePass=0;
        return true;
    }

    void ObserveCrossing() {
        if(!motor.IsGrounded)return;
        if(leg==4 && solved && bridgePass<3) {
            var f=motor.FeetPosition;
            if(Mathf.Abs(f.z-116)>2.05f || Mathf.Abs(f.y-6.12f)>.52f) {bridgePass=0;return;}
            if(f.x<=112.25f)bridgePass=1;
            if(bridgePass==1 && Mathf.Abs(f.x-122)<1f)bridgePass=2;
            if(bridgePass==2 && f.x>=132) {
                bridgePass=3;
                Water(1);
                Debug.Log("ATT_MIRROR crossed T1");
            }
        }
        if(leg==5 && bends<3 && Near(legs[5].path[bends+1],2.6f))bends++;
    }

    void CheckDetours() {
        void AssertRoute(bool ok,string label) {
            if(!ok)throw new Exception("ATT_ROUTE failed "+label);
            Debug.Log("ATT_ROUTE ok "+label);
        }
        Water(0);Enter(4);
        Place(legs[4].B,legs[4].A);
        AssertRoute(!Portal()&&tide==0,"skipping bridge blocked");
        Place(P(122,6.12f,116),P(132,6,116));
        AssertRoute(!ToggleBridge()&&bridge.gameObject.activeSelf,"occupied bridge retained");
        Place(P(110,6.12f,116),P(132,6,116));
        ToggleBridge();
        AssertRoute(!Physics.Raycast(P(122,7,116),Vector3.down,2f)&&!solved,"gap is real");
        ToggleBridge();
        // Walk out to the midpoint, turn back, then cross again. Use the manual motor.
        for(int i=0;i<184;i++)Manual(Vector2.up,1f/60);
        for(int i=0;i<187;i++)Manual(Vector2.down,1f/60);
        AssertRoute(tide==0 && bridgePass==1,"turn-back at midpoint stays T0");
        for(int i=0;i<370;i++)Manual(Vector2.up,1f/60);
        AssertRoute(tide==1 && bridgePass==3,"full crossing changes tide");
        Enter(5);Place(legs[5].B,legs[5].A);
        AssertRoute(!Portal(),"fourth bend shortcut blocked");
        Enter(6);Place(legs[6].B,A(20,7));
        AssertRoute(!Portal()&&barrier.gameObject.activeSelf,"sea gate stays shut");
        Enter(7);Place(legs[7].B,A(390,-30));
        AssertRoute(!Portal(),"submerged return blocked");
        // Step off an unguarded boat lane and check recovery without using a camera skip.
        Enter(1);Place(P(-80,3.44f,48),P(-80,3.44f,20));
        int start=rescues;
        for(int i=0;i<40;i++)Manual(Vector2.zero,1f/60);
        for(int i=0;i<100&&rescues==start;i++)Manual(Vector2.up,1f/60);
        for(int i=0;i<60;i++)Manual(Vector2.zero,1f/60);
        AssertRoute(rescues==start+1 && motor.IsGrounded && Mathf.Abs(motor.FeetPosition.y-3.44f)<.12f,"fall recovery");
        Enter(0);Place(P(-199,3.3f,4),P(-198,3.3f,4));Solve(false);
        for(int i=0;i<60;i++)Manual(Vector2.up,1f/60);
        AssertRoute(motor.FeetPosition.x<-198 && !Portal(),"vertical ocean blocks travel");
        Solve(true);Water(0);Enter(0);
    }
}
}
