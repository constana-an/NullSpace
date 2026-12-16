using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace ATT {
    public static class GlasshouseBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Canal/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";
        [MenuItem("ATT/P12/Install twin lights")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var slope=Object.FindFirstObjectByType<Saltwind>().transform;
            var c=Object.FindFirstObjectByType<ATTP4>();
            var space=c.space;
            var deck=space.rooms[4].Find("Cliff deck");
            var walk=c.nine.passage;
            var north=Quaternion.LookRotation(Route4.Axis);
            var south=Quaternion.LookRotation(-Route4.Axis);
            var sea=new Vector3(-95,-3,-132);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Aqueduct.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException(Dir);

            void Add(string piece,Transform parent,Vector3 p,Quaternion rotation,string key=""){
                string path=Dir+piece+".vespers";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var mask=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().Single();
                if(!mesh||!mask)throw new InvalidDataException(path);
                string material=Dir+piece+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(material);
                if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,material);}
                mat.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
                mat.SetTexture("_Visibility",mask);
                EditorUtility.SetDirty(mat);
                var id="Glasshouse | "+piece+key;
                var tr=parent.Find(id);
                if(!tr){
                    tr=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    tr.SetParent(parent,false);
                }
                tr.localScale=Vector3.one;tr.localPosition=p;tr.localRotation=rotation;
                tr.GetComponent<MeshFilter>().sharedMesh=mesh;
                var r=tr.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
                if(tr.GetComponentInChildren<Collider>())throw new InvalidDataException(id);
            }
            void Fixed(string piece,Vector3 p,Quaternion rot,string key=""){
                Add(piece,slope,slope.InverseTransformPoint(p),Quaternion.Inverse(slope.rotation)*rot,key);
            }
            Fixed("Curl",new Vector3(240,36,70),north);
            Fixed("Curl",sea,south," sea");
            Fixed("Pharos",sea,Quaternion.identity);
            Add("FloodWalk",walk.Find("Flood"),Vector3.zero,Quaternion.identity);
            Add("EbbWalk",walk.Find("Ebb"),Vector3.zero,Quaternion.identity);
            Add("Prism",c.nine.lens,Vector3.zero,Quaternion.identity);
            Add("LanternRoom",deck,new Vector3(2.54f,2.28f,1.22f),Quaternion.Euler(0,180,0));
            Add("Conjunction",space.halo,Vector3.zero,Quaternion.identity);
            Add("Windlass",c.lastLight.quay,Vector3.zero,Quaternion.identity);
            // Each lantern sits on an existing roof. Do not change the height of the houses.
            foreach(Transform roof in c.lastLight.quay.parent){
                if(!roof.name.StartsWith("Quay")||!roof.gameObject.activeSelf)continue;
                var p=Quaternion.Inverse(north)*(roof.position-Route4.Coast(0,0));
                int j=Mathf.RoundToInt((p.z-96.7f)/10.42f);
                if(p.z<137||Mathf.Abs(p.x)>27||j%5!=(p.x<0?2:4))continue;
                var bounds=roof.GetComponent<Renderer>().bounds;
                var top=bounds.center;top.y=bounds.max.y-1.25f;
                Add(j%2==0?"Loggia":"Belvedere",roof,roof.InverseTransformPoint(top),Quaternion.identity);
            }
            for(int i=0;i<3;i++)Add(i==1?"MarkerMid":"MarkerWest",space.floats[i],Vector3.zero,Quaternion.identity);
            bool Retire(MeshRenderer r){
                var t=r.transform.parent;
                if(!t||r.name.StartsWith("Glasshouse | "))return false;
                if(t==deck&&r.name=="Fresnel"||t==space.halo&&r.name=="Rim")return true;
                if(t==c.lastLight.quay.parent&&r.name=="LampHouse")return true;
                if(t.name=="B09 | North shore")return r.name=="Spiral"||r.name=="Faros"&&r.transform.position.x<0;
                if(t.name=="Fixed stairs")return r.name=="Rail"||r.name=="Post";
                if(t==c.salt.flight)return r.name=="TwinArch"||r.name=="SunDoor";
                if(t.name=="Passage"&&(Vector3.Distance(t.position,Route4.Coast(9.5f,23))<.01f||
                    Vector3.Distance(t.position,Route4.Coast(384.62f,-3))<.01f))return true;
                if(t.name=="Sea deck"&&r.name=="Baluster")return true;
                if(r.transform==c.returnDoor)return true;
                if(space.floats.Contains(t))return r.name=="Mast"||r.name=="Float"||r.name=="Beacon";
                if(!r.transform.IsChildOf(walk))return false;
                switch(r.name){
                    case "Tread":case "Nosing":case "Landing":case "Rail":case "Parapet":
                    case "Stanchion":case "Board":case "Handle":case "End":case "Marker support":
                    case "Plinth":case "Heart":return true;
                    case "Rib":return r.transform.IsChildOf(c.nine.lens);
                    default:return false;
                }
            }
            var old=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(Retire).ToArray();
            if(old.Count(x=>x.name=="Spiral")!=2||old.Count(x=>x.name=="Tread")!=32||
                old.Count(x=>x.name=="Mast")!=3||old.Count(x=>x.name=="TwinArch")!=4)
                throw new InvalidDataException("Unexpected twin light assembly");
            foreach(var r in old){r.enabled=false;EditorUtility.SetDirty(r);}
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("Glasshouse installed "+old.Length+" replaced renderers");
        }
    }
}
