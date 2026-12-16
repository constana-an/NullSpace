using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ATT {
    public static class VespersBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Vespers/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";
        const string Name="Vespers | Church lane";
        static bool Close(float a,float b)=>Mathf.Abs(a-b)<.02f;
        static bool Replace(Transform tr){
            var pos=tr.position;
            var parent=tr.parent;
            if(!parent)return false;
            var p=parent.position;
            if(parent.name=="Passage"&&Close(p.x,30)&&Close(p.y,6.3f)&&(Close(p.z,131)||Close(p.z,123)||Close(p.z,115)))
                return tr.name=="Post"||tr.name=="Stone"||tr.name=="Base";
            if(tr.name=="LanternArch"&&((Close(pos.x,30)&&pos.z>93&&pos.z<128)||(Close(pos.z,84)&&(Close(pos.x,47)||Close(pos.x,68)||Close(pos.x,88)))))return true;
            if((tr.name=="Portico"||tr.name=="Rione1")&&Close(pos.x,26.29f)&&pos.z>=97&&pos.z<132)return true;
            if(tr.name=="Drying"&&Close(pos.x,28.24f)&&pos.z>96&&pos.z<130)return true;
            if(tr.name=="Garden"&&Close(pos.x,33.41f)&&(Close(pos.z,115)||Close(pos.z,96)))return true;
            if(tr.name=="OrangeTree"&&Close(pos.x,31.75f)&&(Close(pos.z,115.76f)||Close(pos.z,96.76f)))return true;
            if(parent.name=="White street"&&Close(p.x,37)&&p.z>91&&p.z<133)
                return pos.y>6.3f&&(tr.name=="Sill"||tr.name=="Shutters");
            if(parent.name=="Coastal joinery"&&pos.x>33&&pos.x<34&&(pos.y>6.3f||(pos.y>5.9f&&Close(pos.z,120.5f)))&&
                pos.z>90&&pos.z<134)return true;
            if(parent.name=="Walk"){
                if(Close(p.x,30)&&Close(p.z,164))return tr.name=="Pier"&&pos.z<=137;
                if(!Close(p.z,84))return false;
                if(Close(p.x,148))return tr.name=="Pier"&&pos.x<153;
                if(Close(p.x,30)||Close(p.x,95))
                    return tr.name=="Pier"||tr.name=="Tread"||tr.name=="Inlay"||tr.name=="Parapet"||tr.name=="Glaze";
            }
            return false;
        }
        [MenuItem("ATT/P12/Install church lane")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var kit=Object.FindFirstObjectByType<Saltwind>().transform;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Vespers.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Vespers shader");
            foreach(var piece in new[]{"Arcade","Third","Turn","Terrace","Orchard","Rise"}){
                string path=Dir+piece+".vespers";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var mask=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().Single();
                if(!mesh||!mask)throw new InvalidDataException(path);
                bool original=piece=="Arcade";
                string material=Dir+(original?"Vespers":piece)+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(material);
                if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,material);}
                if(!original)mat.SetFloat("_Street",1);
                mat.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
                mat.SetTexture("_Visibility",mask);
                EditorUtility.SetDirty(mat);
                string name=original?Name:Name+" | "+piece;
                var group=kit.Find(name);
                if(!group){
                    group=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    group.SetParent(kit,false);
                }
                group.position=new Vector3(30,6.3f,131);
                group.GetComponent<MeshFilter>().sharedMesh=mesh;
                group.GetComponent<MeshRenderer>().sharedMaterial=mat;
                if(group.GetComponentInChildren<Collider>())throw new InvalidDataException(name);
            }
            var originals=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(r=>Replace(r.transform)).ToArray();
            if(originals.Count(r=>r.name=="Stone")!=48)
                throw new InvalidDataException("Church lane no longer matches");
            foreach(var r in originals){r.enabled=false;EditorUtility.SetDirty(r);}
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("Vespers installed: "+originals.Length+" replacements");
        }
    }
}
