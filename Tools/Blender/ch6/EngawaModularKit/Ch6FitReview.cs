using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Player;
using Newtonsoft.Json.Linq;
using System.Reflection;
using Object = UnityEngine.Object;

public static class Ch6FitReview
{
    static string Field(float n) => n.ToString("F5", CultureInfo.InvariantCulture);
    static string V(Vector3 v) => $"{Field(v.x)},{Field(v.y)},{Field(v.z)}";
    static string Rel(Transform t, Transform root) => t == root ? root.name : Rel(t.parent,root)+"/"+t.name;
    static void Save(Camera cam, string f, string roomId)
    {
        var room=GameObject.Find(roomId).transform;
        var hidden=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(x=>!x.transform.IsChildOf(room)&&!x.forceRenderingOff).ToArray();
        foreach(var r in hidden)r.forceRenderingOff=true;
        const int w=1600,h=960;
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var old=RenderTexture.active;
        cam.targetTexture=rt;
        cam.Render(); cam.Render();
        RenderTexture.active=rt;
        var img=new Texture2D(w,h,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();
        RenderTexture.active=old;cam.targetTexture=null;
        File.WriteAllBytes(f,img.EncodeToPNG());
        Object.DestroyImmediate(img);rt.Release();Object.DestroyImmediate(rt);
        foreach(var r in hidden)r.forceRenderingOff=false;
    }
    public static void Run()
    {
        string outDir=Environment.GetEnvironmentVariable("CH6_FIT_OUT");
        try
        {
            Directory.CreateDirectory(outDir);
            string scene=LevelSceneGenerator.GenerateOne("Level_C6_SnowInn");
            var sc=EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var col=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var lines=col.Where(c=>c.gameObject.scene==sc).Select(c=>{
                var s=c.transform;
                string box=c is BoxCollider b ? $"{V(b.center)} {V(b.size)}" : "";
                return $"{Rel(s,s.root)}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{V(s.position)}|{V(s.lossyScale)}|{V(s.rotation.eulerAngles)}|{box}";
            }).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            File.WriteAllLines(Path.Combine(outDir,"Colliders.txt"),lines);
            var progress=JObject.Parse(File.ReadAllText(Environment.GetEnvironmentVariable("CH6_FIT_AUDIT")));
            var propChecks=new List<string>();
            foreach(var prop in progress["placementAudit"].Where(p=>(string)p["decision"]=="placed"))
            {
                var root=GameObject.Find((string)prop["room"]).transform;
                var placed=root.Find("Geometry/ArtPart_C6Fit_"+(string)prop["asset"]);
                if(!placed)throw new Exception("Missing reviewed prop "+prop["asset"]);
                var rs=placed.GetComponentsInChildren<Renderer>();
                Bounds bounds=rs[0].bounds;
                foreach(var r in rs.Skip(1))bounds.Encapsulate(r.bounds);
                float expectHeight=(float)prop["expectedHeightMetres"];
                float floor=root.position.y+(float)prop["groundY"];
                if(Mathf.Abs(bounds.size.y-expectHeight)>.016f || Mathf.Abs(bounds.min.y-floor)>.014f)
                    throw new Exception($"Wrong axis or clearance for {prop["asset"]}: actualY={V(bounds.min)} to {V(bounds.max)}; expected height {expectHeight}, floor {floor}");
                propChecks.Add($"{prop["asset"]} y={Field(bounds.min.y)} height={Field(bounds.size.y)}");
            }
            File.WriteAllLines(Path.Combine(outDir,"PropsQA.txt"),propChecks);
            var results=new List<string>();
            var shots=new[] {
                (room:"Room_SIDE",fixture:"Veranda_SIDE",pos:new Vector3(-5.65f,1.85f,1.15f),target:new Vector3(2.2f,1.60f,4.97f)),
                (room:"Room_BYARD",fixture:"Veranda_BYARD",pos:new Vector3(6.85f,1.85f,1.0f),target:new Vector3(-2.45f,1.53f,4.95f)),
                (room:"Room_POND",fixture:"Gallery",pos:new Vector3(1.8f,4.75f,1.20f),target:new Vector3(5.15f,3.35f,5.55f)) };
            var camGo=new GameObject("Ch6ReviewCamera");var cam=camGo.AddComponent<Camera>();
            cam.enabled=false;cam.clearFlags=CameraClearFlags.Skybox;cam.fieldOfView=59f;cam.farClipPlane=115f;cam.nearClipPlane=.025f;
            var data=cam.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;
            foreach(var s in shots)
            {
                var root=GameObject.Find(s.room).transform;
                var box=root.GetComponentsInChildren<BoxCollider>(true).SingleOrDefault(x=>x.name=="Fixture_"+s.fixture);
                if(!box) throw new Exception("No fixture collider "+s.fixture+" candidates: "+string.Join(",",root.GetComponentsInChildren<BoxCollider>(true).Select(c=>c.name)));
                Bounds b=box.bounds;int checks=0;
                for(int i=0;i<18;i++)for(int j=0;j<5;j++)
                {
                    Vector3 start=new Vector3(Mathf.Lerp(b.min.x+.04f,b.max.x-.04f,i/17f),b.max.y+1f,Mathf.Lerp(b.min.z+.04f,b.max.z-.04f,j/4f));
                    if(!box.Raycast(new Ray(start,Vector3.down),out RaycastHit hit,2f)||Mathf.Abs(hit.point.y-b.max.y)>.0005f) throw new Exception("Deck collider mismatch "+s.fixture);
                    checks++;
                }
                var match=root.GetComponentsInChildren<Renderer>(true).Where(p=>p.name=="ENG_WalkSurface" && p.transform.parent != null).ToArray();
                if(match.Length>0)
                {
                    var walk=match[0].bounds;
                    if(Mathf.Abs(walk.max.y-b.max.y)>.002f || Mathf.Abs(walk.min.x-b.min.x)>.003f || Mathf.Abs(walk.max.x-b.max.x)>.003f ||
                       Mathf.Abs(walk.min.z-b.min.z)>.003f || Mathf.Abs(walk.max.z-b.max.z)>.003f) throw new Exception($"Deck visual mismatch {s.fixture} {walk} {b}");
                    if(!match[0].enabled)throw new Exception("disabled deck surface "+s.fixture);
                }
                if(match.Length!=1)throw new Exception("Missing imported walk mesh in "+s.room+" : "+string.Join(",",root.GetComponentsInChildren<Renderer>(true).Select(r=>r.name).Where(n=>n.Contains("ENG")||n.Contains("C6Fit"))));
                results.Add($"{s.room} {s.fixture} worldBounds {V(b.min)} {V(b.max)} rays {checks} matchedVisual {match.Length}");
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true).Where(x=>x.name.StartsWith("DoorFrame_",StringComparison.Ordinal)))
                    results.Add($"DOOR {s.room} {r.name} visible={r.enabled} {(r.sharedMaterial?r.sharedMaterial.name:"none")}");
                var p0=root.TransformPoint(s.pos);cam.transform.SetPositionAndRotation(p0,Quaternion.LookRotation(root.TransformPoint(s.target)-p0,Vector3.up));
                Save(cam,Path.Combine(outDir,s.room.Replace("Room_","C6_")+".png"),s.room);
            }
            foreach (var desc in new[] {
                (id:"Room_GUESTC", pos:new Vector3(-3.15f,1.72f,-2.9f), focus:new Vector3(.65f,1f,1.85f)),
                (id:"Room_BATH",pos:new Vector3(-4.2f,1.77f,-2.6f),focus:new Vector3(2.5f,.85f,3.65f)),
                (id:"Room_DESCENT",pos:new Vector3(-2.45f,3.75f,8.3f),focus:new Vector3(.45f,1.8f,1.05f)) })
            {
                var root=GameObject.Find(desc.id).transform;
                var p0=root.TransformPoint(desc.pos);cam.transform.SetPositionAndRotation(p0,Quaternion.LookRotation(root.TransformPoint(desc.focus)-p0,Vector3.up));
                Save(cam,Path.Combine(outDir,desc.id.Replace("Room_","C6_")+".png"),desc.id);
            }
            // Exercise the real PlayerMotor against the level's generated fixtures in the review copy.
            var current=Object.FindAnyObjectByType<PlayerMotor>();
            var test=new GameObject("C6_TemporaryMotorProbe");
            var motor=test.AddComponent<PlayerMotor>();
            motor.Tuning=current.Tuning;
            typeof(PlayerMotor).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(motor,null);
            foreach(var s in shots)
            {
                var root=GameObject.Find(s.room).transform;
                var box=root.GetComponentsInChildren<BoxCollider>(true).Single(x=>x.name=="Fixture_"+s.fixture);
                Bounds b=box.bounds;
                float walk=Mathf.Min(b.size.x-.9f,5);
                var start=new Vector3(b.center.x-walk/2,b.max.y+.013f,b.center.z-.070f);
                motor.Teleport(start,Quaternion.Euler(0,90,0));
                motor.MoveInput=new Vector2(0,.75f);
                int stepped=0;
                for(int i=0;i<240;i++)
                {
                    motor.Simulate(1f/60f);Physics.SyncTransforms();stepped++;
                    if(motor.FeetPosition.x>=start.x+walk)break;
                    if(i>10 && Mathf.Abs(motor.FeetPosition.y-b.max.y)>.035f)
                        throw new Exception("Motor feet drift on "+s.fixture+": "+motor.FeetPosition);
                }
                var end=motor.FeetPosition;
                if(end.x<start.x+walk-.075f || Mathf.Abs(end.y-b.max.y)>.035f ||
                   motor.GroundCollider!=box)
                    throw new Exception($"Motor traversal failed {s.fixture} {V(start)} to {V(end)} ground={motor.GroundCollider?.name}");
                results.Add($"MOTOR {s.room} ran {Field(end.x-start.x)} m in {stepped} simulation ticks, feet y {Field(end.y)}, ground {motor.GroundCollider.name}");
            }
            Object.DestroyImmediate(test);
            File.WriteAllLines(Path.Combine(outDir,"FitQA.txt"),results);
            Debug.Log($"[Ch6FitReview] passed {lines.Length} colliders; screenshots in {outDir}");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
