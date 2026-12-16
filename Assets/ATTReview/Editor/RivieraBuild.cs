using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace ATT {
    public static class RivieraBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Riviera/";
        const string Name="Riviera | Sunset coast";
        [MenuItem("ATT/P12/Install western shore")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Root+"P12/Level_C9_AfterTheTide.unity");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Headland.shader");
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"Horizon.headland");
            var map=AssetDatabase.LoadAllAssetsAtPath(Dir+"Horizon.headland").OfType<Texture2D>().Single();
            var water=AssetDatabase.LoadAssetAtPath<Material>(Root+"P6/OpenWater.mat");
            if(!mesh||!map||!shader||ShaderUtil.ShaderHasError(shader)||!water||!water.HasProperty("_Shelf"))
                throw new InvalidDataException("Riviera materials");
            var land=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Headland.mat");
            if(!land){
                land=new Material(shader);
                AssetDatabase.CreateAsset(land,Dir+"Headland.mat");
            }
            land.SetTexture("_Rock",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
            water.SetTexture("_Shelf",map);
            EditorUtility.SetDirty(land);
            EditorUtility.SetDirty(water);
            var kit=Object.FindFirstObjectByType<Saltwind>().transform;
            var tr=kit.Find(Name);
            if(!tr){
                tr=new GameObject(Name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                tr.SetParent(kit,true);
            }
            var view=tr.GetComponent<RivieraVista>();
            if(!view)view=tr.gameObject.AddComponent<RivieraVista>();
            view.eye=Object.FindFirstObjectByType<ATTP4>().space.eye;
            bool Legacy(Renderer item){
                var parent=item.transform.parent;
                if(!parent)return false;
                switch(parent.name){
                    case "7 | Towers":
                        return item.name=="Cliffs"||item.name=="Grove"||item.name=="Distance"||
                               item.name=="Bell"||item.name=="Houses";
                    case "Coastal joinery": return item.bounds.center.x<0;
                    case "B10 | Submerged avenue": return item.name.StartsWith("Quay")||item.name=="Bougainvillea"||item.name=="Campanile";
                    default: return false;
                }
            }
            view.substitutes=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(Legacy).OrderBy(o=>o.name).ThenBy(o=>o.transform.position.x)
                .ThenBy(o=>o.transform.position.y).ThenBy(o=>o.transform.position.z).Cast<Renderer>().ToArray();
            EditorUtility.SetDirty(view);
            var r=tr.GetComponent<MeshRenderer>();
            r.sharedMaterial=land;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            tr.GetComponent<MeshFilter>().sharedMesh=mesh;
            if(tr.GetComponentInChildren<Collider>())throw new InvalidDataException(Name);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Name);
            Debug.Log("Riviera installed "+mesh.vertexCount+" vertices");
        }
    }
}
