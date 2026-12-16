using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ATT {
    public static class NoonBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Canal/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";

        static void Mount(string name,Transform parent,bool leaf=false){
            string path=Dir+name+".vespers";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+(leaf?"Aqueduct":"Mezzogiorno")+".shader");
            if(!mesh||!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException(name);
            string label="Noon | "+name;
            var t=parent.Find(label);
            if(!t){
                t=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                t.SetParent(parent,false);
            }
            t.localScale=Vector3.one;
            if(leaf){
                t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;
            }else t.SetPositionAndRotation(new Vector3(-198,3.3f,4),Quaternion.Euler(0,90,0));
            t.gameObject.layer=leaf?18:0;
            t.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.GetComponent<MeshRenderer>();
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Dir+name+".mat");
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Dir+name+".mat");}
            mat.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
            mat.SetTexture("_Visibility",AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().Single());
            EditorUtility.SetDirty(mat);
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(t.GetComponentInChildren<Collider>())throw new InvalidDataException(label);
        }

        [MenuItem("ATT/P12/Install noon return")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var stage=Object.FindFirstObjectByType<Harbour>().stage;
            var room=stage.coast.west.chapter.cafe.frame;
            foreach(string piece in new[]{"Doppio","Bougainvillea"})
                room.Find(piece).GetComponent<Renderer>().enabled=false;
            Mount("Salon",room);
            Mount("Demitasse",room);
            Mount("Scoglio",room);
            var lintel=stage.noon.parent;
            foreach(Transform child in lintel){
                if(child.name=="Bougainvillea"&&Vector3.Distance(child.position,stage.noon.position)<5)
                    child.GetComponent<Renderer>().enabled=false;
            }
            Mount("Soglia",lintel,true);
            lintel.Find("Noon | Soglia").SetPositionAndRotation(ATT.Route4.Coast(385.51f,-30),Quaternion.LookRotation(ATT.Route4.Axis));
            foreach(var leaf in new[]{stage.left,stage.right}){
                // Leave the original transforms and story references in place.
                leaf.GetComponent<Renderer>().enabled=false;
                leaf.Find("Panels").GetComponent<Renderer>().enabled=false;
                Mount("Cerniera",leaf,true);
            }
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("NOON installed 6 renderers");
        }
    }
}
