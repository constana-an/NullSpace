using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static ATT.Route4;

namespace ATT {
    public static class SeabedBuild {
        const string Root="Assets/ATTReview/";
        const string Dir=Root+"P12/Canal/";
        const string Scene=Root+"P12/Level_C9_AfterTheTide.unity";

        [MenuItem("ATT/P12/Install exposed street")]
        public static void Install(){
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(Scene);
            var harbour=Object.FindFirstObjectByType<Harbour>();
            var city=harbour.city.transform;
            var slope=Object.FindFirstObjectByType<Saltwind>().transform;
            var face=Quaternion.LookRotation(Axis);
            var inverse=Quaternion.Inverse(face);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Aqueduct.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException(Dir);
            int added=0,retired=0;
            void Add(string piece,Transform parent,Vector3 pos,Quaternion rotation,string key="",bool mirror=true){
                var id="Seabed | "+piece+key;
                var path=Dir+piece+".vespers";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh)throw new InvalidDataException(path);
                string material=Dir+piece+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(material);
                if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,material);}
                mat.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
                mat.SetTexture("_Visibility",AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().Single());
                EditorUtility.SetDirty(mat);
                var t=parent.Find(id);
                if(!t){
                    t=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    t.SetParent(parent,false);
                }
                t.localScale=Vector3.one;
                t.SetPositionAndRotation(pos,rotation);
                if(piece=="LeafTrim"){t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;}
                t.gameObject.layer=mirror?18:0;
                t.GetComponent<MeshFilter>().sharedMesh=mesh;
                var r=t.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                if(t.GetComponentInChildren<Collider>())throw new InvalidDataException(id);
                added++;
            }
            // Mount the original story details against the new outer surface, leaving
            // their source transforms and the campaign's renderer lists intact.
            void Remount(Transform source,Transform front,Vector3 local,float scale){
                string id="Seabed | "+source.name;
                var copy=front.Find(id);
                if(!copy){
                    copy=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    copy.SetParent(front,false);
                }
                copy.localPosition=local;copy.localRotation=Quaternion.identity;copy.localScale=Vector3.one*scale;
                if(source.name=="Chipped"){
                    // The loose shutter stands on the raised sill and leans back against the lintel.
                    copy.localRotation=Quaternion.Euler(7.5f,0,0);
                    var bounds=source.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float bottom=float.MaxValue;
                    foreach(float z in new[]{bounds.min.z,bounds.max.z})
                        bottom=Mathf.Min(bottom,(copy.localRotation*new Vector3(0,bounds.min.y,z)).y*scale);
                    copy.localPosition+=Vector3.up*(.189f-bottom);
                }
                copy.gameObject.layer=18;
                copy.GetComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
                var r=copy.GetComponent<MeshRenderer>();
                r.sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                Retire(source.GetComponent<Renderer>());
                added++;
            }
            void Retire(Renderer r){
                if(!r||!r.enabled)return;
                r.enabled=false;retired++;
            }
            // The original ramps and both sides of the tide interlock keep all colliders.
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                var walk=r.transform.parent;
                if(!walk||walk.name!="Walk")continue;
                var local=inverse*(walk.position-Coast(0,0));
                if(Mathf.Abs(local.x)>.1f||local.z<6.7f||local.z>87.1f||local.y>10.1f)continue;
                Retire(r);
            }
            Add("Mole",slope,Coast(0,0),face,"",false);
            var spiral=slope.Find("Glasshouse | Curl sea");
            Retire(spiral.GetComponent<Renderer>());
            Add("Seaward",slope,spiral.position,spiral.rotation,"",false);
            var tower=slope.Find("Glasshouse | Pharos");
            Retire(tower.GetComponent<Renderer>());
            Add("SouthLight",slope,tower.position,Quaternion.Euler(0,180,0),"",false);
            Add("Riva",city,Coast(0,-29),face);
            Add("Wellhead",city,Coast(103,-29,-10.21f),face*Quaternion.Euler(0,-31,0));
            for(int s=-1;s<=1;s+=2)
                Add("Gable",city,Coast(132.93f,-29,10.536f*s),face," "+s);
            Add("Prow",city,Coast(385.51f,-30),face);
            foreach(var leaf in new[]{harbour.stage.left,harbour.stage.right})
                Add("LeafTrim",leaf,leaf.position,leaf.rotation);
            // Keep Chipped, the missing linen square and the three Saltwind addresses visible.
            string[] variants={"Pescheria","Cereria","Sottoportico","Fondaco"};
            int[] order={0,2,1,3,1,0,3,2,0,1,2,3,0,2,3,1,0,3,2,1,3,0,2,1,0,1};
            var original=city.Cast<Transform>().Where(o=>o.gameObject.activeSelf).ToArray();
            foreach(Transform part in original){
                var p=inverse*(part.position-Coast(0,0));
                if(part.name=="Tangle"||part.name=="Fluted"||part.name=="Limpets"){
                    Retire(part.GetComponent<Renderer>());continue;
                }
                if(!part.name.StartsWith("Quay")||Mathf.Abs(p.x)>10||p.z<136)continue;
                int j=Mathf.RoundToInt((p.z-96.7f)/10.42f);
                int side=p.x<0?-1:1;
                if(j<4||j>=26||(side<0&&j>=7&&j<=9))continue;
                int k=side<0?order[j]:order[25-j];
                if(side>0&&k==order[j])k=(k+1)%4;
                string key=" "+side+" "+j;
                Add(variants[k],city,Coast(p.z,-29,side*(Mathf.Abs(p.x)-1.33f)),face*Quaternion.Euler(0,90*side,0),key);
                var front=city.Find("Seabed | "+variants[k]+key);
                foreach(var detail in original){
                    if(detail.name!="Chipped"&&detail.name!="Limpets")continue;
                    var delta=part.InverseTransformPoint(detail.position);
                    if(Mathf.Abs(delta.x)>4||Mathf.Abs(delta.z)>1.4f)continue;
                    if(detail.name=="Chipped")Remount(detail,front,new Vector3(-3.618f,0,-.542f),.898f);
                    else Remount(detail,front,new Vector3(1.641f,.82f,-.282f),.366f);
                }
            }
            for(int j=0;j<27;j++)
                Add("Rubble",city,Coast(96.7f+10.42f*j,-29),face*Quaternion.Euler(0,180*(j%2),0)," "+j,false);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(Scene);
            Debug.Log("Seabed installed "+added+" renderers, retired "+retired);
        }
    }
}
