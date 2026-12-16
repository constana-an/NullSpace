using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static ATT.Route4;

namespace ATT {
public static partial class ATTP10Build {
    const string ShoreDir=Root+"P12/";
    const string ShoreRoot="Coastal joinery";
    // The residential shutters and the usable shutter have the same paint.
    // Select only fixed facade panels, never the material alone.
    static void Casement(string id,int paint,int edge,bool planter) {
        var f=new Form();
        // Local +Z points out. The backing sits just behind the tilted blades.
        f.Box(0,0,.009f,1.047f,1.486f,.032f,ink);
        foreach(int s in Both) {
            f.Box(s*.563f,.002f,-.022f,.106f,1.586f,.159f,stone);
            f.Box(s*.514f,0,.045f,.032f,1.484f,.045f,sand);
            float mid=s*.255f;
            foreach(int end in Both) {
                f.Box(mid+end*.218f,0,.077f,.054f,1.452f,.094f,paint);
                f.Box(mid,end*.69f,.079f,.401f,.083f,.092f,paint);
            }
            for(int j=-5;j<=5;j++) {
                f.B(P(mid,j*.116f,.071f),P(.389f,.137f,.029f),paint,0,Quaternion.Euler(-25,0,0));
                f.Box(mid,j*.116f-.054f,.11f,.39f,.013f,.014f,edge);
            }
            f.Box(mid,0,.116f,.401f,.062f,.038f,paint);
            foreach(float h in new[]{-.54f,.54f}) {
                f.Box(s*.451f,h,.136f,.152f,.041f,.038f,ink);
                f.Box(s*.522f,h,.132f,.031f,.114f,.046f,copper,1);
                f.Bead(P(s*.41f,h,.167f),.014f,brass);
            }
            f.Box(s*.408f,-.905f,.017f,.094f,.183f,.179f,sand);
            f.Box(s*.408f,-.865f,.06f,.108f,.078f,.206f,stone);
        }
        f.Box(0,.796f,-.011f,1.303f,.116f,.19f,lime);
        f.Box(0,.733f,.059f,1.103f,.034f,.109f,sand);
        f.Box(0,.87f,.011f,1.374f,.046f,.263f,stone);
        f.Box(0,-.785f,.049f,1.325f,.094f,.293f,stone);
        f.Box(0,-.736f,.055f,1.337f,.029f,.307f,lime);
        f.Bead(P(.039f,.012f,.15f),.031f,brass);
        if(planter) {
            foreach(int s in Both) {
                f.Box(s*.405f,-.66f,.211f,.034f,.259f,.313f,ink);
                f.Box(s*.405f,-.592f,.368f,.035f,.218f,.042f,copper);
            }
            f.Box(0,-.61f,.258f,.945f,.184f,.181f,tile);
            f.Box(0,-.518f,.258f,.982f,.052f,.211f,0xeeac73);
            for(int j=-2;j<=2;j++)Plant(f,P(.18f*j,-.487f,.279f),773+j,12,.168f,j%2==0);
        }
        f.Store(id,ShoreDir);
    }
    // A wall and its shutters share a local coordinate frame in the west backdrop.
    // Match the outside face to its supporting wall before attaching any trim.
    struct WallPlane {
        public Vector3 normal,point,low,high;
        public bool Supports(Vector3 p,Vector3 facing) {
            if(Vector3.Dot(normal,facing)<.999f)return false;
            float d=Vector3.Dot(normal,p-point);
            return d>.06f&&d<.114f&&p.y>low.y&&p.y<high.y&&
                p.x>=low.x-.12f&&p.x<=high.x+.12f&&p.z>=low.z-.12f&&p.z<=high.z+.12f;
        }
    }
    static int WestWindows(Transform parent) {
        var block=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"P4/BackdropHouses.asset");
        MeshFilter owner=null;
        foreach(var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(mf.sharedMesh==block) {owner=mf;break;}
        if(!owner)throw new InvalidOperationException("West backdrop missing");
        var p=block.vertices;
        var normals=block.normals;
        var walls=new List<WallPlane>();
        var used=new HashSet<Vector3Int>();
        foreach(int sub in new[]{1,7,4,5,6}) {
            var t=block.GetTriangles(sub);
            for(int k=0;k<t.Length;k+=3) {
                Vector3 a=p[t[k]],b=p[t[k+1]],d=p[t[k+2]],outward=normals[t[k]];
                if(Mathf.Abs(outward.y)>.001f)continue;
                var lo=Vector3.Min(a,Vector3.Min(b,d));
                var hi=Vector3.Max(a,Vector3.Max(b,d));
                var mid=(hi+lo)*.5f;
                if(sub==1||sub==7) {
                    if(hi.y-lo.y>3)walls.Add(new WallPlane{normal=outward,point=a,low=lo,high=hi});
                    continue;
                }
                if(Mathf.Abs(hi.y-lo.y-1.48f)>.002f||Mathf.Abs(Vector3.ProjectOnPlane(hi-lo,U).magnitude-1.04f)>.002f)continue;
                var world=owner.transform.TransformPoint(mid);
                if(world.x< -234||world.x> -189||world.z<42||world.z>89||world.y>16)continue;
                if(!walls.Exists(m=>m.Supports(mid,outward))||!used.Add(Vector3Int.RoundToInt(mid*100)))continue;
                bool bloom=world.y>6&&Mathf.Abs(Mathf.RoundToInt(mid.x+mid.z*2))%4==1;
                Put(bloom?"Geranium":sub==6?"Indigo":"Lagoon",parent,world,
                    Quaternion.LookRotation(owner.transform.TransformDirection(outward),U));
            }
        }
        return used.Count;
    }
    // The promenade turns four metres east between z=41 and z=37.
    // Use absolute stations, so refreshing twice cannot move the walls twice.
    static void Bend(Transform kit,Transform root) {
        foreach(Transform t in kit) {
            var p=t.position;
            if(p.x> -200||p.z>37||p.z<12||Mathf.Abs(p.y-3.31f)>.01f)continue;
            if(t.name=="HomeShade") {
                t.position=P(-208,3.31f,p.z>30?34.05f:p.z);
                if(p.z>30)t.localScale=P(1,1,.602f);
            }
            if(t.name=="Garden") {
                bool right=p.z>20&&p.z<30;
                t.position=P(-208+(right?2.84f:-2.84f),3.31f,p.z>30?33.14f:p.z);
            }
        }
        foreach(var id in new[]{"Portico","OrangeTree"})
            library[id]=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+id+".asset");
        Put("Portico",root,P(-211.57f,3.31f,23.16f),Y(-90));
        Put("OrangeTree",root,P(-210.1f,3.31f,21.17f),Y(-90));
        Put("Portico",root,P(-204.52f,3.31f,15.79f),Y(90));
        Put("OrangeTree",root,P(-205.93f,3.31f,17.3f),Y(90));
    }
    static bool LockCasement(Transform t,Transform root) {
        var size=t.localScale;
        float x=t.localPosition.x;
        bool quay=t.name=="Shutter"&&t.parent.name=="ATT_P2_Lock"&&
            (size-P(.1f,1.55f,.83f)).sqrMagnitude<.0001f;
        bool water=t.name=="Shutters"&&t.parent.name=="J03 | living room"&&
            (size-P(.07f,1.5f,1)).sqrMagnitude<.0001f;
        if(!quay&&!water)return false;
        Vector3 normal=-Mathf.Sign(x)*X;
        var frame=Put(quay?"Lagoon":"Indigo",root,t.TransformPoint(normal*.5f),
            t.rotation*Quaternion.LookRotation(normal,U));
        frame.localScale=P(size.z/1.04f,size.y/1.48f,water?.52f:1);
        return true;
    }
    [MenuItem("ATT/P12/Refresh residential shutters")]
    public static void RefreshShutters() {
        string file=ShoreDir+"Level_C9_AfterTheTide.unity";
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene(file);
        var kit=UnityEngine.Object.FindFirstObjectByType<Saltwind>();
        if(!kit)throw new InvalidOperationException("Missing Saltwind");
        var old=kit.transform.Find(ShoreRoot);
        if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
        var root=Group(kit.transform,ShoreRoot,O);
        surface=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Littoral.mat");
        library.Clear();
        Casement("Lagoon",0x126563,0x51958a,false);
        Casement("Indigo",0x234863,0x537f98,false);
        Casement("Geranium",0x126563,0x51958a,true);
        Bend(kit.transform,root);
        int west=WestWindows(root),east=0,canal=0,back=0;
        foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID)) {
            var t=r.transform;
            if(!r.enabled||!t.parent)continue;
            if(LockCasement(t,root)){canal++;continue;}
            if(t.name!="Shutters"||t.parent.name!="White street")continue;
            if((t.localScale-P(1.14f,1.59f,.1f)).sqrMagnitude>.0001f)continue;
            var pos=t.TransformPoint(-Z*.5f);
            bool bloom=t.localPosition.y>5&&t.localPosition.x<0&&Mathf.RoundToInt(pos.z)%3==0;
            var shutter=Put(bloom?"Geranium":t.localPosition.x>0?"Lagoon":"Indigo",root,pos,t.rotation*Y(180));
            shutter.localScale=P(1.14f/1.04f,1.59f/1.48f,1);
            east++;
            // This row also faces the approach to the two rings on its west side.
            if(Mathf.Abs(t.parent.position.x-22)<.01f&&t.parent.position.z>=104&&t.parent.position.z<=134) {
                var rear=t.localPosition;
                rear.z=3.14f;
                var bay=Put(bloom?"Geranium":"Indigo",root,t.parent.TransformPoint(rear),t.rotation);
                bay.localScale=shutter.localScale;
                back++;
            }
        }
        if(west==0||east==0||root.GetComponentsInChildren<Collider>().Length>0)
            throw new InvalidOperationException($"Residential fit failed: west={west} east={east}");
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,file))throw new InvalidOperationException("Save failed");
        Debug.Log($"[Shore] west={west} east={east} lock={canal} bay={back} static details, no colliders");
    }
}
}
