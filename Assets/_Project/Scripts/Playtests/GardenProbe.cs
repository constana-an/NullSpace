using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed partial class GardenM1
    {
        const float Dt=1f/60;
        string folder;
        readonly List<string> results=new();
        bool failed;
        void Check(string id,bool ok,string note)
        {
            string line=id+"\t"+(ok?"PASS":"FAIL")+"\t"+note;
            results.Add(line);Debug.Log("C8_TEST "+line);
            failed|=!ok;
        }

        void State(int n)
        {
            zone=n;joined=n==2||n==3;summit=n==3;
            angle=slide=angleGoal=slideGoal=0;Refresh();
        }

        void Place(Vector3 p)
        {
            motor.Teleport(p+Vector3.up*.02f,Quaternion.identity);
            motor.MoveInput=Vector2.zero;
            for(int i=0;i<12;i++)motor.Simulate(Dt);
        }

        void Walk(string name,Vector3[] pts)
        {
            Place(pts[0]);
            int i=1,ticks=0;
            for(;i<pts.Length;i++)
            {
                bool arrived=false;
                for(int j=0;j<2400;j++)
                {
                    var delta=pts[i]-motor.FeetPosition;
                    if(Math.Abs(delta.y)>2.3f)break;
                    var dir=new Vector2(delta.x,delta.z);
                    if(dir.magnitude<.105f){arrived=true;break;}
                    motor.MoveInput=dir.normalized; motor.Simulate(Dt);ticks++;
                }
                if(!arrived)break;
            }
            motor.MoveInput=Vector2.zero;
            for(int k=0;k<20;k++)motor.Simulate(Dt);
            Check(name,i==pts.Length && motor.IsGrounded && Mathf.Abs(motor.FeetPosition.y-pts[^1].y)<.08f,
                $"point={i}/{pts.Length} feet={motor.FeetPosition:F3} time={ticks*Dt:F2}s");
        }

        void Jumps()
        {
            State(1);
            foreach(int sign in new[]{1,-1})
            foreach(int rail in new[]{0,-1,1})
            {
                int jumps=0,bypassed=0;
                float lip=sign==1?-11:-4.6f;
                float h=(sign==1?0:.4f)+(rail==0?0:1.05f);
                float x=(sign==1?0:.8f)+rail*1.32f;
                foreach(float lead in new[]{-.32f,-.16f,0,.16f,.32f,.48f})
                foreach(float dx in new[]{-.33f,0,.33f})
                {
                    Place(new Vector3(x,h,lip-sign*(sign==1?3.4f:1.58f)));
                    bool fired=false;
                    for(int j=0;j<165;j++)
                    {
                        if(!fired && (lip-motor.FeetPosition.z)*sign<=lead){
                            motor.RequestJump();fired=true;
                        }
                        motor.MoveInput=new Vector2(fired?dx:0,sign).normalized;
                        motor.Simulate(Dt);
                        if(fired && motor.Velocity.y>1){jumps++;fired=false;break;}
                        if(motor.FeetPosition.y<-.8f)break;
                    }
                    for(int j=0;j<120;j++){
                        motor.Simulate(Dt);
                        if(motor.FeetPosition.y<-.8f)break;
                        if(motor.IsGrounded && (motor.FeetPosition.z-lip)*sign>5.8f){bypassed++;break;}
                    }
                }
                Check("jump "+sign+" rail "+rail,jumps>0 && bypassed==0,$"launched={jumps}/18 bypass={bypassed}");
            }
        }

        void Test()
        {
            var routes=JsonUtility.FromJson<Data>(layout.text).paths;
            foreach(var path in routes){
                State(path.scene);Walk(path.id,path.points);
                if(path.id=="portal")Walk("return",path.points.Reverse().ToArray());
            }
            State(1);
            Walk("rock approach",new[]{new Vector3(-21,0,-20.8f),new Vector3(-22.6f,0,-18.4f)});
            Walk("slide approach",new[]{new Vector3(-21,0,-7.8f),new Vector3(-21,0,-6.4f)});
            Walk("bank approach",new[]{new Vector3(-3.2f,0,-17),new Vector3(-3.2f,0,-13.4f),new Vector3(-1.77f,0,-14.6f)});
            Walk("gap approach",new[]{new Vector3(0,0,-17),new Vector3(0,0,-15)});
            Walk("arch approach",new[]{new Vector3(-6,0,2),new Vector3(-6,0,3.6f)});
            Walk("upper approach",new[]{new Vector3(-14,4,10),new Vector3(-10.8f,4,10)});
            Walk("study approach",new[]{new Vector3(23.4f,8,19.6f),new Vector3(23.4f,8,18.15f),new Vector3(23.85f,8,20.8f)});
            if(HasPerimeter){
                State(6);
                string[] exterior=Detailed?new[]{"Foregate","Outer"}:new[]{"Outer"};
                var visible=groups.Where(g=>g.activeSelf).Select(g=>g.name).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
                Check("garden hidden outside",visible.SequenceEqual(exterior),string.Join(", ",visible));
                State(1);
                Check("exterior hidden inside",!parts["Outer"].activeSelf && (!Detailed || !parts["Foregate"].activeSelf) && parts["Garden"].activeSelf,"Outer off, Garden on");
                foreach(float z in new[]{12.3f,13.88f})
                    Walk($"underpass lane {z:F2}",new[]{new Vector3(-6,0,z),new Vector3(-15.45f,0,z)});
                foreach(int sign in new[]{1,-1})
                {
                    State(sign==1?6:1);
                    Place(sign==1?new Vector3(0,0,-50):new Vector3(-21,0,-14));
                    lastFeet=motor.FeetPosition;
                    int crossings=0;
                    for(int j=0;j<64;j++){
                        motor.MoveInput=new Vector2(0,sign);
                        motor.Simulate(Dt);
                        if(CrossGate())crossings++;
                    }
                    Check("gate transfer "+sign,crossings==1 && motor.IsGrounded && zone==(sign==1?1:6),
                        $"switches={crossings} feet={motor.FeetPosition:F3}");
                }
            }
            if(HiddenGardens){
                foreach(var key in new[]{"glimpse","inset"}){
                    State(1);
                    var shot=shots.Single(x=>x.name==key);
                    var aim=Quaternion.Euler(-shot.pitch,shot.yaw,0)*Vector3.forward;
                    Place(shot.eye-1.65f*Vector3.up);
                    Act(shot.eye,-aim,true);
                    Check(key+" look away",zone==1 && !parts["Glow"].activeSelf,"day only");
                    Act(shot.eye,aim,true);
                    bool night=key=="glimpse";
                    for(int t=0;t<12;t++)motor.Simulate(Dt);
                    var pos=motor.FeetPosition+1.65f*Vector3.up;
                    Check(key+" step in",motor.IsGrounded && zone==(night?5:4) && parts["Glow"].activeSelf==night && !parts["Garden"].activeSelf,$"eye={pos:F3}");
                    Act(pos,Vector3.forward,true);
                    for(int t=0;t<12;t++)motor.Simulate(Dt);
                    Check(key+" step out",motor.IsGrounded && zone<=3 && Vector3.Distance(shot.eye,motor.FeetPosition+1.65f*Vector3.up)<.04f,$"feet={motor.FeetPosition:F3}");
                }
                State(1);
            }
            if(HiddenGardens){
                State(1);
                var station10=shots.Single(x=>x.name=="index");
                for(int j=0;j<4;j++){
                    Act(station10.eye,Vector3.forward,true);
                    for(int k=0;k<60;k++){
                        angle=Mathf.MoveTowards(angle,angleGoal,110*Dt);Pose();
                    }
                    Check("index detent "+j,Mathf.Abs(angle-90*(j+1))<.01f,$"angle={angle}");
                }
                State(1);
            }
            if(Finale)SillTests();
            Jumps();
            foreach(var shot in shots.Take(10).Concat(shots.Skip(18)))
            {
                State(shot.scene);var feet=shot.eye-(shot.name=="loftLow"?1.6f:1.65f)*Vector3.up;
                Place(feet);
                Check(shot.name,motor.IsGrounded && Vector3.Distance(motor.FeetPosition,feet)<.04f,
                    $"feet={motor.FeetPosition:F3} offset={Vector3.Distance(motor.FeetPosition,feet):F4}m");
            }
            State(1);
            foreach(float offset in new[]{-1f,-.12f,0,.12f,1f}){
                var e=station+Vector3.right*offset;
                var look=new Vector3(-1.32f,1.704f,-11)-e;
                Check("sight "+offset,Aligned(e,look)==(Math.Abs(offset)<.3f),"offset m");
            }
            Act(station,new Vector3(.125f,.015f,1),true);
            Check("bridge latch",joined && parts["Joined"].activeSelf && !parts["Broken"].activeSelf,"E");
            Act(shots[9].eye,Vector3.forward,true);
            Check("window",summit && !parts["Far"].activeSelf && parts["Summit"].activeSelf,"E");
            State(1);
            for(int i=0;i<8;i++){
                angle=45*i;Pose();
                Check("ring "+angle,Vector3.Distance(parts["Ring"].transform.TransformPoint(pivot),pivot)<.001f,"pivot");
            }
            Act(shots[2].eye,Vector3.forward,true);
            slide=.8f;Pose();
            Act(shots[2].eye+.8f*Vector3.right,Vector3.forward,true);
            Check("pause slide",slideGoal==slide,"midpoint");
            Act(shots[2].eye+.8f*Vector3.right,Vector3.forward,true);
            Check("resume slide",slideGoal==1.6f,"end stop");
            foreach(float x in new[]{0,.8f,1.6f}){
                slide=x;Pose();
                var grip=new Vector3(-19.91f+x,1.12f,-4.17f);
                float reach=Vector3.Distance(grip,shots[2].eye+(x+.28f)*Vector3.right);
                Check("slider "+x,reach<2.5f,$"reach={reach:F3}m");
            }
        }

        void SillTests()
        {
            foreach(float dx in new[]{-.62f,0,.62f}){
                State(1);
                var p=Datum+dx*Vector3.right;
                FrameTower(p);
                var tip=parts["Far"].transform.TransformPoint(Datum+Expansion*(new Vector3(23.4f,32,69.5f)-Datum));
                float drift=(tip-new Vector3(23.4f,32,69.5f)).magnitude;
                Check("finial "+dx,drift<.001f,$"3d offset={drift:F6}m");
                Place(new Vector3(p.x,8,19.6f));
                int edges=0;
                float err=0;
                bool stable=true;
                foreach(int sign in new[]{1,-1}){
                    for(int i=0;i<111;i++){
                        motor.MoveInput=new Vector2(0,.7f*sign);motor.Simulate(Dt);
                        bool was=summit;
                        var feet=motor.FeetPosition;
                        UpdateVista(feet+Vector3.up*1.65f,false);
                        if(was!=summit)edges++;
                        stable&=motor.IsGrounded && (parts["Far"].activeSelf!=parts["Peak"].activeSelf) &&
                            parts["Peak"].activeSelf==parts["Summit"].activeSelf;
                        err=Mathf.Max(err,Mathf.Abs(feet.y-8.01f));
                    }
                    Check($"sill {dx} dir {sign}",stable && err<.016f && summit==(sign>0) && edges==(sign>0?1:2),
                        $"edges={edges} maxStep={err:F6} feet={motor.FeetPosition:F3}");
                }
            }
            foreach(string key in new[]{"study","lock","terrace","base"}){
                var shot=shots.Single(x=>x.name==key);
                State(shot.scene);Place(shot.eye-1.65f*Vector3.up);
                motor.transform.rotation=Quaternion.Euler(0,shot.yaw+12,0);
                motor.GetComponentInChildren<NullSpace.Player.PlayerCamera>().SetPitch(-shot.pitch-5);
                var file=Path.Combine(folder,key+".save.json");
                bool wrote=SaveSill(file);
                State(1);Place(new Vector3(-21,0,-19));
                bool loaded=LoadSill(file);
                for(int i=0;i<12;i++)motor.Simulate(Dt);
                Check("reload "+key,wrote && loaded && motor.IsGrounded && summit==(shot.scene==3) &&
                    (motor.FeetPosition-shot.eye+1.65f*Vector3.up).magnitude<.04f,$"feet={motor.FeetPosition:F3}");
            }
            State(1);
        }

        void Snap(string name,Vector3 eye,Quaternion rotation,int width=1600)
        {
            cam.transform.SetPositionAndRotation(eye,rotation);
            cam.fieldOfView=75;cam.aspect=16f/9f;
            int h=width*9/16;
            var rt=RenderTexture.GetTemporary(width,h,24,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active;
            if(Finale)FrameTower(eye);
            if(HiddenGardens)DrawPool(eye,rotation*Vector3.forward);
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            var tex=new Texture2D(width,h,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,width,h),0,0);
            tex.Apply();
            if(width==1600)File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());
            else File.WriteAllBytes(Path.Combine(folder,name+".jpg"),tex.EncodeToJPG(93));
            cam.targetTexture=null;RenderTexture.active=prev;
            DestroyImmediate(tex);RenderTexture.ReleaseTemporary(rt);
        }

        void Capture()
        {
            State(1);
            var rs=groups.SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            foreach(var s in shots){
                State(s.scene);
                Snap(s.name,s.eye,Quaternion.Euler(-s.pitch,s.yaw,0));
            }
            State(1);
            for(int i=0;i<3;i++){
                slide=.8f*i;Pose();
                Snap("slide"+i,shots[2].eye,Quaternion.Euler(0,shots[2].yaw,0));
            }
            for(int i=0;i<4;i++){
                angle=90*i;Pose();
                Snap("gate"+i,shots[7].eye,Quaternion.identity);
                Walk("gate "+angle,new[]{new Vector3(21.2f,4,9.6f),new Vector3(21.2f,4,14)});
            }
            State(1);
            var mat=new Material(rs[0].sharedMaterial);
            mat.SetColor("_BaseColor",new Color(.78f,.78f,.78f));
            foreach(var r in rs)r.enabled=false;
            var grey=new GameObject("Collision");
            foreach(var b in groups.SelectMany(g=>g.GetComponentsInChildren<BoxCollider>())){
                var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(grey.transform);
                cube.transform.position=b.bounds.center;cube.transform.localScale=b.bounds.size;
                cube.GetComponent<Collider>().enabled=false;
                cube.GetComponent<Renderer>().sharedMaterial=mat;
            }
            foreach(var s in shots.Take(10))Snap(s.name+"_base",s.eye,Quaternion.Euler(-s.pitch,s.yaw,0));
            grey.SetActive(false);
            foreach(var r in rs)r.enabled=true;
        }

        IEnumerator Probe(string dir,bool clips)
        {
            folder=dir;Directory.CreateDirectory(dir);
            yield return null;
            try {
                if(Finale && Environment.GetCommandLineArgs().Contains("-reloadSill")){
                    foreach(string key in new[]{"study","lock","terrace","base"}){
                        bool loaded=LoadSill(Path.Combine(folder,key+".save.json"));
                        for(int i=0;i<12;i++)motor.Simulate(Dt);
                        var s=shots.Single(x=>x.name==key);
                        Check("restart "+key,loaded && motor.IsGrounded && summit==(s.scene==3) &&
                            Mathf.Abs(Mathf.DeltaAngle(motor.transform.eulerAngles.y,s.yaw+12))<.01f &&
                            Mathf.Abs(motor.GetComponentInChildren<NullSpace.Player.PlayerCamera>().Pitch+s.pitch+5)<.01f &&
                            (motor.FeetPosition-s.eye+1.65f*Vector3.up).magnitude<.04f,$"feet={motor.FeetPosition:F3}");
                    }
                    if(Integrated)GardenTests(true);
                    File.WriteAllLines(Path.Combine(folder,"restart.tsv"),results);
                }else{
                Test();
                if(Integrated)GardenTests(false);
                Capture();
                File.WriteAllLines(Path.Combine(folder,"test.tsv"),results);
                if(clips)Clips();
                }
            }catch(Exception e){Debug.LogException(e);failed=true;}
            Application.Quit(failed?1:0);
        }
        // Fixed-time playback. Each shot uses the player capsule and a level eye offset.
        void Clips()
        {
            Directory.CreateDirectory(Path.Combine(folder,"sequence"));
            int frame=0;
            string reel="";
            Quaternion facing=Quaternion.identity;
            void Cut(int id,Vector3 feet,float yaw,float pitch) {
                if(reel!=id.ToString()){reel=id.ToString();frame=0;}
                Place(feet);lastFeet=motor.FeetPosition;facing=Quaternion.Euler(pitch,yaw,0);
            }
            void Track(float seconds,float x,float z,float yaw,float pitch){
                Quaternion start=facing,end=Quaternion.Euler(pitch,yaw,0);
                int count=Mathf.RoundToInt(seconds*20);
                for(int i=0;i<count;i++){
                    for(int k=0;k<3;k++){
                        motor.MoveInput=new Vector2(x,z);
                        motor.Simulate(Dt);
                        if(Finale)UpdateVista(motor.FeetPosition+1.65f*Vector3.up,false);
                        // Place clears contact until the next ground probe.
                        if(HasPerimeter && CrossGate())motor.Simulate(.0001f);
                        if(angleGoal!=angle){angle=Mathf.MoveTowards(angle,angleGoal,110*Dt);Pose();}
                    }
                    facing=Quaternion.Slerp(start,end,Mathf.SmoothStep(0,1,(i+1f)/count));
                    if(!motor.IsGrounded || motor.FeetPosition.y<-.1f)
                        throw new InvalidDataException($"unsteady shot {reel} {frame} {motor.FeetPosition}");
                    Snap($"sequence/{reel}_{frame++:D4}",motor.FeetPosition+Vector3.up*1.65f,facing,1280);
                }
            }
            if(Finale){
                State(1);Cut(10,new Vector3(23.4f,8,18.45f),0,2);
                Track(1.55f,0,.23f,0,-1);
                Track(.85f,.18f,0,-4,1);
                Track(.85f,-.18f,0,0,1);
                Track(2.35f,0,.5f,0,3);
                Track(1.34f,0,.6f,0,-3);
                if(!summit)throw new InvalidDataException("Sill not crossed");
                Track(2.7f,0,0,179,6);
                Track(3.45f,0,-.58f,180,5);
                Track(2.42f,0,0,0,0);Track(.73f,0,0,0,0);
                if(summit)throw new InvalidDataException("Sill not released");
                if(!Integrated){
                    State(1);Cut(11,new Vector3(23.4f,8,19.23f),0,0);
                    Track(1.59f,0,0,-53,22);
                    Track(.78f,-.328f,.33f,-84,37);
                    Track(1.65f,0,0,-82,43);
                    Track(1.1f,.328f,0,-55,24);
                    Track(1.6f,0,0,71,4);
                    Track(1.83f,0,0,0,0);
                    State(3);Cut(12,new Vector3(23.4f,8,32.2f),0,-6);
                    Track(5.8f,0,1,0,-27);
                    Track(2.25f,0,.95f,0,-44);
                    Track(.95f,0,0,0,-7);
                    Track(1.9f,0,0,178,4);
                    Track(1.3f,0,-.46f,180,7);
                    Debug.Log("C8_CLIPS complete");
                    return;
                }
            }
            if(HiddenGardens){
                void Enter(int id,float yaw,float pitch){
                    Act(motor.FeetPosition+1.65f*Vector3.up,facing*Vector3.forward,true);
                    if(zone!=(id==7?5:4))throw new InvalidDataException("Entry failed "+id);
                    // Tracks use world-space input even after the arrival station has set a yaw.
                    motor.transform.rotation=Quaternion.identity;
                    facing=Quaternion.Euler(pitch,yaw,0);
                    for(int t=0;t<12;t++)motor.Simulate(Dt);
                }
                State(2);Cut(7,new Vector3(7.26f,0,-1.69f),180,3);
                Track(1.65f,0,0,180,29);
                Track(1.7f,-.25f,0,180,25);
                Track(.84f,.25f,0,180,24);
                Enter(7,0,-12);
                Track(1.07f,0,0,0,-14);
                Track(3.64f,0,.62f,0,-23);
                Track(1.7f,0,0,107,1);
                Track(1.29f,0,0,180,5);
                State(1);Cut(8,new Vector3(-23.31f,0,-18.25f),-35,11);
                Track(1.6f,0,0,-36,30);
                Enter(8,76,6);
                Track(1.25f,0,0,85,13);
                Track(2.08f,.55f,0,73,24);
                Track(2.83f,.55f,0,77,7);
                Track(1.28f,0,0,0,-13);
                Track(1.23f,0,0,32,6);
                Track(1.09f,0,0,90,9);
                Track(4.2f,.65f,0,95,11);
                Track(1.94f,0,0,-75,4);
                State(1);Cut(9,new Vector3(21.2f,4,8.86f),0,4);
                Track(.94f,0,0,0,4);
                Track(.66f,0,.53f,7,1);
                for(int j=0;j<4;j++){
                    Act(motor.FeetPosition+1.65f*Vector3.up,Vector3.forward,true);
                    Track(1.34f,0,0,7,1);
                }
                Track(1.86f,0,.72f,0,5);
                Debug.Log("C8_CLIPS complete");
                return;
            }
            State(1);
            Cut(1,new Vector3(-21,0,-21.6f),-13,4);
            Track(1,0,0,-20,6);
            Track(1.55f,-.29f,.54f,-41,15);
            Track(1,0,0,-47,26);
            Track(1,0,0,-34,16);
            Track(1.1f,0,0,20,4);
            Cut(2,new Vector3(-3.2f,0,-13.4f),28,9);
            Track(.8f,0,0,19,6);
            Track(1.3f,.275f,-.23f,7,0);
            Track(.8f,0,0,7,0);
            Act(motor.FeetPosition+1.65f*Vector3.up,facing*Vector3.forward,true);
            if(!joined)throw new InvalidDataException("bridge mark missed "+motor.FeetPosition);
            Track(.85f,0,0,7,15);
            Cut(2,new Vector3(0,0,-14.8f),0,13);
            Track(3.3f,0,1,0,2);
            Cut(2,new Vector3(-10.8f,4,10),90,16);
            Track(1.3f,1,0,130,22);
            Track(1,0,0,180,46);
            Track(.7f,0,0,180,46);
            State(1);
            Cut(3,new Vector3(21.2f,4,9.6f),0,7);
            Track(.75f,0,0,8,-4);
            Act(motor.FeetPosition+1.65f*Vector3.up,facing*Vector3.forward,true);
            Track(1.3f,0,0,8,0);
            Track(1.05f,0,.9f,0,6);
            Cut(3,new Vector3(23.4f,8,18.2f),0,0);
            Track(.9f,0,.62f,0,0);
            Track(.8f,0,0,0,0);
            Act(motor.FeetPosition+1.65f*Vector3.up,facing*Vector3.forward,true);
            Track(.85f,0,0,0,12);
            Track(1.8f,0,.9f,0,-9);
            Track(1.6f,0,0,177,7);
            Track(1.85f,0,-.9f,180,12);
            Track(.7f,0,0,180,8);
            if(HasPerimeter){
                State(6);Cut(4,new Vector3(0,0,-54),0,0);
                Track(1,0,0,0,0);
                Track(3.6f,0,.72f,0,3);
                Track(1,0,0,34,0);
                Track(1.6f,0,0,179,0);
                Track(3.2f,0,-.69f,180,4);
                State(1);Cut(5,new Vector3(-21.44f,0,-11.72f),1,0);
                Track(.8f,0,0,19,0);
                Track(1.3f,.57f,0,0,0);
                Track(.84f,0,.42f,0,0);
                Track(.7f,0,0,0,0);
                Track(.72f,0,-.36f,32,0);
                Track(1.47f,.47f,0,0,0);
                Cut(5,new Vector3(-6,0,12.97f),-90,0);
                Track(3.39f,-.71f,0,-90,0);
                Track(1.22f,0,0,-179,4);
                Track(2.08f,0,-.72f,-180,3);
                State(2);Cut(6,new Vector3(1.24f,0,-1),59,-3);
                Track(1.91f,.68f,0,0,-9);
                Track(1.52f,0,.66f,0,-2);
                Track(1.37f,0,0,89,3);
                Track(2.27f,.68f,0,91,6);
                Track(1.31f,0,0,179,5);
                Track(1.6f,0,-.61f,180,4);
            }
            Debug.Log("C8_CLIPS complete");
        }
    }
}
