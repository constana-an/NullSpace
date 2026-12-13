using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using NullSpace.Playtests;
using NullSpace.Player;

namespace NullSpace.EditorTools
{
    public static class GardenM1Builder
    {
        const string Dir="Assets/_Project/Art/GardenM1/";
        const string ScenePath="Assets/_Project/Scenes/Sandbox_C8_BorrowedScenery_M1.unity";

        static Material Tone(string key)
        {
            var path=Dir+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            string hex=key switch {
                "tile"=>"364957","clay"=>"A6AAA1","wall"=>"E3DCC9","timber"=>"875344",
                "water"=>"467577","jade"=>"507163","bronze"=>"CE9540","signal"=>"EF4821",
                _=>throw new InvalidDataException(key)
            };
            ColorUtility.TryParseHtmlString("#"+hex,out Color c);
            mat.SetColor("_BaseColor",c);mat.SetFloat("_Smoothness",key=="water"?.81f:.27f);
            mat.SetFloat("_Metallic",key=="bronze"?.21f:0f);
            mat.SetFloat("_Cull",0);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Vector3 V(float[] a)=>new(a[0],a[1],a[2]);

        [MenuItem("NULL SPACE/Levels/C8 Garden M1/Generate")]
        public static void Generate()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("C8 • Borrowed Scenery M1");
            var g=root.AddComponent<GardenM1>();
            g.layout=AssetDatabase.LoadAssetAtPath<TextAsset>(Dir+"GardenM1.json");
            var data=JsonUtility.FromJson<GardenM1.Data>(g.layout.text);
            var tones=data.geometry.Select(e=>e.tone).Distinct().ToDictionary(x=>x,Tone);
            var parents=new Dictionary<string,Transform>();
            int count=0;
            foreach(var batch in data.geometry.GroupBy(e=>e.group))
            {
                var path=Dir+batch.Key+".fbx";
                var imp=AssetImporter.GetAtPath(path) as ModelImporter;
                if(!imp)throw new FileNotFoundException(path);
                if(!imp.bakeAxisConversion || imp.materialImportMode!=ModelImporterMaterialImportMode.None || !imp.preserveHierarchy)
                {
                    imp.globalScale=1;imp.useFileScale=true;imp.bakeAxisConversion=true;imp.preserveHierarchy=true;
                    imp.addCollider=false;imp.importAnimation=false;imp.importCameras=false;imp.importLights=false;
                    imp.importNormals=ModelImporterNormals.Import;imp.materialImportMode=ModelImporterMaterialImportMode.None;
                    imp.SaveAndReimport();
                }
                var t=new GameObject(batch.Key).transform;t.SetParent(root.transform,false);parents[batch.Key]=t;
                var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),t);
                var items=model.GetComponentsInChildren<MeshRenderer>();
                if(items.Length!=batch.Count()) throw new InvalidDataException(path+" renderers="+items.Length);
                float Error()=>batch.Max(e=>Vector3.Distance(items.Single(r=>r.name==e.name).bounds.center,V(e.center)));
                if(Error()>.015f)model.transform.Rotate(0,180,0,Space.World);
                if(Error()>.015f)throw new InvalidDataException(path+" axis/scale error "+Error());
                foreach(var e in batch)
                {
                    var r=items.Single(k=>k.name==e.name);r.sharedMaterial=tones[e.tone];
                    if(e.tone=="water" || e.group=="Far")r.shadowCastingMode=ShadowCastingMode.Off;
                    if(e.group=="Far")r.receiveShadows=false;
                    count++;
                }
            }
            foreach(var b in data.boxes)
            {
                var hit=new GameObject(b.name).AddComponent<BoxCollider>();
                hit.transform.SetParent(parents[b.group],false);
                hit.center=V(b.center);hit.size=V(b.size);
            }
            foreach(string name in new[]{"Joined","Summit","Stone","Night","Outer"})parents[name].gameObject.SetActive(false);
            g.groups=parents.Values.Select(t=>t.gameObject).ToArray();
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Player/PF_Player.prefab"),scene);
            g.motor=obj.GetComponent<PlayerMotor>();
            g.motor.ApplyCapsuleDimensions();
            obj.transform.position=new Vector3(-21,.925f,-20.8f);
            obj.GetComponent<PlayerRespawn>().SetLevelArea(new Bounds(Vector3.zero,new Vector3(126,48,128)),2);
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.GetComponent<PlayerRespawn>());
            g.cam=obj.GetComponentInChildren<Camera>();
            g.cam.clearFlags=CameraClearFlags.SolidColor;g.cam.backgroundColor=new Color(.81f,.855f,.846f);
            g.cam.nearClipPlane=.04f;g.cam.farClipPlane=370;g.cam.fieldOfView=75f;
            g.cam.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            PrefabUtility.RecordPrefabInstancePropertyModifications(g.cam);
            g.sun=new GameObject("Early morning").AddComponent<Light>();
            g.sun.type=LightType.Directional;g.sun.intensity=1.09f;g.sun.color=new Color(1,.945f,.84f);
            g.sun.shadows=LightShadows.Soft;g.sun.shadowBias=.24f;g.sun.shadowNormalBias=.27f;
            g.sun.transform.rotation=Quaternion.Euler(42f,-36,0);
            RenderSettings.sun=g.sun;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.8f,.86f,.92f);RenderSettings.ambientEquatorColor=new Color(.66f,.71f,.73f);
            RenderSettings.ambientGroundColor=new Color(.55f,.52f,.47f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogColor=g.cam.backgroundColor;
            RenderSettings.fogDensity=.0066f;
            g.hud=new GameObject("M1 • review").AddComponent<UIDocument>();
            g.hud.panelSettings=AssetDatabase.LoadAssetAtPath<PanelSettings>(LevelSceneGenerator.HudPanelSettingsPath);
            g.frames=AssetDatabase.LoadAssetAtPath<TextAsset>(Dir+"Views.json");
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if(!g.frames || !g.hud.panelSettings || !EditorSceneManager.SaveScene(scene,ScenePath))
                throw new InvalidDataException(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"C8_IMPORTED {count} measured meshes, {data.boxes.Length} boxes, {tones.Count} tones");
        }

        public static void Build()
        {
            Generate();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{ScenePath},target=BuildTarget.StandaloneOSX,
                locationPathName="Builds/C8M1/Garden M1.app",options=BuildOptions.CompressWithLz4
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException(report.summary.result.ToString());
            Debug.Log("C8_BUILT "+report.summary.totalSize);
        }
    }
}

