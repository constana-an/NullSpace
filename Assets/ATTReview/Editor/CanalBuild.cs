using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace ATT {
    public static class CanalBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Canal/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";
        [MenuItem("ATT/P12/Install aqueduct")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var slope=Object.FindFirstObjectByType<Saltwind>().transform;
            var canal=Object.FindFirstObjectByType<ATTP4>().space.rooms[3];
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Aqueduct.shader");
            var street=AssetDatabase.LoadAssetAtPath<Shader>(Root+"P12/Vespers/Vespers.shader");
            if(!shader||!street||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException(Dir);
            foreach(var piece in new[]{"Intake","Landing","Channel","Vault","Corner"}){
                string path=Dir+piece+".vespers";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var mask=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().Single();
                if(!mesh||!mask)throw new InvalidDataException(path);
                bool landing=piece=="Landing";
                string material=Dir+piece+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(material);
                if(!mat){mat=new Material(landing?street:shader);AssetDatabase.CreateAsset(mat,material);}
                if(landing)mat.SetFloat("_Street",1);
                mat.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
                mat.SetTexture("_Visibility",mask);
                EditorUtility.SetDirty(mat);
                void Place(Transform parent,int j,Vector3 p,Vector3 scale,Quaternion rot){
                    string id="Aqueduct | "+piece+" "+j;
                    var tr=parent.Find(id);
                    if(!tr){
                        tr=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                        tr.SetParent(parent,false);
                    }
                    tr.localPosition=p;tr.localScale=scale;tr.localRotation=rot;
                    tr.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var r=tr.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows=false;
                    if(tr.GetComponentInChildren<Collider>())throw new InvalidDataException(id);
                }
                if(piece=="Intake"){Place(canal,0,Vector3.zero,Vector3.one,Quaternion.identity);continue;}
                if(landing){Place(slope,0,slope.InverseTransformPoint(new Vector3(30,6.3f,131)),Vector3.one,Quaternion.identity);continue;}
                for(int i=0;i<4;i++){
                    if(piece=="Corner"){
                        if(i>0)Place(canal,i,ATTP3.Corner(i),Vector3.one,Quaternion.Euler(0,90*(i-1),0));
                        continue;
                    }
                    var t=canal.Find("Gradient "+i);
                    float dz=Vector3.Distance(ATTP3.Corner(i+1),ATTP3.Corner(i))/60;
                    for(int j=0;j<(piece=="Vault"?6:1);j++)
                        Place(t,j,new Vector3(0,0,10*j*dz),new Vector3(1,1,dz),Quaternion.identity);
                }
            }
            bool Retire(MeshRenderer item){
                var t=item.transform.parent;
                if(!t)return false;
                if(t==canal&&item.name=="Head stop")return true;
                if(t.name=="Split pier")return item.name=="Shaft"||item.name=="Notch"||item.name=="Cap";
                if(t.parent==canal&&t.name.StartsWith("Gradient "))
                    return item.name=="Aqueduct"||item.name=="Channel edge"||item.name=="Channel"||item.name=="Petals";
                if(t.name=="Passage"&&Vector3.Distance(t.position,new Vector3(164,24,84))<.02f)
                    return item.name=="Post"||item.name=="Stone"||item.name=="Base";
                if(t.name=="Walk"&&Vector3.Distance(t.position,new Vector3(148,24,84))<.02f)
                    return item.name=="Pier"||item.name=="Parapet"||item.name=="Glaze"||item.name=="Inlay";
                return false;
            }
            var original=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(Retire).ToArray();
            if(original.Count(x=>x.name=="Aqueduct")!=24||original.Count(x=>x.name=="Stone")!=16)
                throw new InvalidDataException("Unexpected aqueduct layout");
            foreach(var r in original){r.enabled=false;EditorUtility.SetDirty(r);}
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("Canal installed "+original.Length+" replaced renderers");
        }
    }
}
