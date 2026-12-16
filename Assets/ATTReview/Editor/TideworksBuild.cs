using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace ATT {
    public static class TideworksBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Canal/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";
        [MenuItem("ATT/P12/Install outer canal and shore light")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var slope=Object.FindFirstObjectByType<Saltwind>().transform;
            var space=Object.FindFirstObjectByType<ATTP4>().space;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Aqueduct.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException(Dir);
            foreach(var piece in new[]{"Pharos","Sluice","Bob","Beacon","Garden","Chart"}){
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
                var parent=piece=="Bob"?space.weight:piece=="Beacon"?space.branch:slope;
                var id="Tideworks | "+piece;
                var tr=parent.Find(id);
                if(!tr){
                    tr=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    tr.SetParent(parent,false);
                }
                var scale=parent.lossyScale;
                tr.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
                tr.localPosition=Vector3.zero;tr.localRotation=Quaternion.identity;
                if(piece=="Pharos")tr.SetPositionAndRotation(new Vector3(240,36,70),Quaternion.identity);
                if(piece=="Garden")tr.SetPositionAndRotation(new Vector3(240,22,144),Quaternion.identity);
                if(piece=="Chart")tr.SetPositionAndRotation(new Vector3(240,36,70),Quaternion.identity);
                if(piece=="Sluice")tr.SetPositionAndRotation(new Vector3(183.9f,20,84),Quaternion.Euler(0,-90,0));
                tr.GetComponent<MeshFilter>().sharedMesh=mesh;
                var r=tr.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
                if(tr.GetComponentInChildren<Collider>())throw new InvalidDataException(id);
            }
            bool Retire(MeshRenderer item){
                var t=item.transform.parent;
                if(!t)return false;
                if(t.name=="Fourth turn")return item.name=="Red post"||item.name=="Red lintel"||item.name=="Lamp";
                if(t.name=="Return current")return item.name=="Ribbon"||item.name=="Foam";
                if(t.name=="B09 | North shore"&&item.name=="Faros")return item.transform.position.x>200;
                return item.transform==space.branch||item.transform==space.weight;
            }
            var original=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(Retire).ToArray();
            if(original.Length!=10)throw new InvalidDataException("Unexpected tideworks layout "+original.Length);
            foreach(var r in original){r.enabled=false;EditorUtility.SetDirty(r);}
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("Tideworks installed "+original.Length+" replaced renderers");
        }
    }
}
