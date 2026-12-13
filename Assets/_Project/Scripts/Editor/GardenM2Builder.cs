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
    public static class GardenM2Builder
    {
        const string Dir="Assets/_Project/Art/GardenM2/";
        static string PathFor(string version)=> $"Assets/_Project/Scenes/Sandbox_C8_BorrowedScenery_{version}.unity";

        static Texture2D Map(string name, bool normal=false, bool linear=false)
        {
            var path=Dir+name+".png";
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            if(!imp)throw new InvalidDataException(path);
            if(imp.textureType!=type || (!normal && imp.sRGBTexture==linear) || imp.anisoLevel!=8){
                imp.textureType=type;imp.sRGBTexture=!linear&&!normal;imp.anisoLevel=8;
                imp.mipmapEnabled=true;imp.wrapMode=TextureWrapMode.Repeat;imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Tone(string key)
        {
            if(key is "cloud" or "inkstone" or "silk" or "lacquer" or "lakelet"){
                const string folder="Assets/_Project/Art/GardenM5/";
                var file=folder+key+".mat";
                var surface=AssetDatabase.LoadAssetAtPath<Material>(file);
                bool mist=key is "cloud" or "inkstone";
                var shader=mist?AssetDatabase.LoadAssetAtPath<Shader>(folder+"CloudSea.shader"):Shader.Find("Universal Render Pipeline/Lit");
                if(!surface){surface=new Material(shader);AssetDatabase.CreateAsset(surface,file);}
                if(mist)surface.SetFloat("_Mode",key=="cloud"?0:1);
                else{
                    var col=key=="lacquer"?new Color(.627f,.196f,.118f):key=="silk"?new Color(.945f,.777f,.498f):new Color(.172f,.546f,.56f);
                    surface.SetColor("_BaseColor",col);
                    surface.SetFloat("_Smoothness",key=="silk"?.26f:.71f);
                    if(key=="silk"){
                        surface.EnableKeyword("_EMISSION");surface.SetColor("_EmissionColor",col.linear*.39f);
                        surface.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                }
                EditorUtility.SetDirty(surface);return surface;
            }
            if(key=="jade" || key=="water" || key=="clay")
                return AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/GardenM1/"+key+".mat");
            if(key is "mountain" or "cascade" or "haze" or "sky"){
                const string folder="Assets/_Project/Art/GardenM4/";
                string file=folder+"C8_"+key+".mat";
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+(key=="sky"?"NightSky":"Valley")+".shader");
                var surface=AssetDatabase.LoadAssetAtPath<Material>(file);
                if(!surface){surface=new Material(shader);AssetDatabase.CreateAsset(surface,file);}
                if(key!="sky"){
                    surface.SetTexture("_Rock",Map("stone_BC"));
                    surface.SetFloat("_Mode",key=="mountain"?0:key=="cascade"?1:2);
                }
                EditorUtility.SetDirty(surface);return surface;
            }
            if(key is "mirror" or "paper" or "amber" or "luna" or "karst" or "jadeleaf" or "rib" or "blue"){
                var folder="Assets/_Project/Art/GardenM4/";
                var file=folder+key+".mat";
                var surface=AssetDatabase.LoadAssetAtPath<Material>(file);
                var shader=key=="mirror"?AssetDatabase.LoadAssetAtPath<Shader>(folder+"MoonPool.shader"):Shader.Find("Universal Render Pipeline/Lit");
                if(!surface){surface=new Material(shader);AssetDatabase.CreateAsset(surface,file);}
                if(key=="mirror")return surface;
                Color color=key switch {
                    "paper"=>new Color(1,.69f,.37f),"amber"=>new Color(1,.33f,.096f),
                    "luna"=>new Color(1,.96f,.8f),"haze"=>new Color(.81f,.92f,.92f),
                    "cascade"=>new Color(.56f,.86f,.89f),"karst"=>new Color(.45f,.67f,.62f),
                    "jadeleaf"=>new Color(.551f,.795f,.58f),"rib"=>new Color(.751f,.71f,.405f),
                    _=>new Color(.06f,.17f,.3f)};
                surface.SetColor("_BaseColor",color);
                surface.SetFloat("_Smoothness",key=="blue"?.89f:.29f);
                if(key is "karst" or "jadeleaf"){
                    string map=key=="karst"?"stone":"leaf";
                    surface.SetTexture("_BaseMap",Map(map+"_BC"));
                    surface.SetTexture("_BumpMap",Map(map+"_N",true));
                    surface.SetFloat("_BumpScale",.76f);surface.EnableKeyword("_NORMALMAP");
                    surface.SetTextureScale("_BaseMap",Vector2.one*(key=="karst"?.28f:.17f));
                }else{
                    surface.SetColor("_EmissionColor",color.linear*(key=="luna"?1.48f:key is "amber" or "paper"?.98f:key=="blue"?.27f:.14f));
                    surface.EnableKeyword("_EMISSION");
                    surface.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                EditorUtility.SetDirty(surface);return surface;
            }
            var path=Dir+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            string t=key switch {"clay"=>"stone","jade"=>"moss","water"=>"pool",_=>key};
            mat.SetFloat("_Cull",0);
            mat.SetColor("_BaseColor",Color.white);
            mat.SetFloat("_Smoothness",.9f);
            if(t=="signal"){
                mat.SetColor("_BaseColor",new Color(.97f,.22f,.066f));
                mat.SetFloat("_Smoothness",.41f);
            }else{
                mat.SetTexture("_BumpMap",Map(t=="scholar"?"Scholar_NORMAL":t+"_N",true));
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale",t=="pool"?.42f:t=="scholar"?.77f:.82f);
                if(t=="scholar"){
                    mat.SetColor("_BaseColor",new Color(.385f,.441f,.438f));
                    mat.SetTexture("_OcclusionMap",Map("Scholar_AO",false,true));
                    mat.EnableKeyword("_OCCLUSIONMAP");mat.SetFloat("_OcclusionStrength",.87f);
                    mat.SetFloat("_Smoothness",.46f);
                }else{
                    mat.SetTexture("_BaseMap",Map(t+"_BC"));
                    mat.SetTexture("_MetallicGlossMap",Map(t+"_MS",false,true));
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if(t=="leaf")mat.SetColor("_BaseColor",new Color(.94f,.99f,.73f));
                    if(t=="moss")mat.SetColor("_BaseColor",new Color(.72f,.9f,.84f));
                }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
        static Vector3 V(float[] a)=>new(a[0],a[1],a[2]);

        [MenuItem("NULL SPACE/Levels/C8 Garden M2/Generate")]
        public static void Generate()=>GenerateVersion("M2");

        [MenuItem("NULL SPACE/Levels/C8 Garden M3/Generate")]
        public static void GenerateM3()=>GenerateVersion("M3");

        [MenuItem("NULL SPACE/Levels/C8 Garden M4/Generate")]
        public static void GenerateM4()=>GenerateVersion("M4");
        public static void BuildM4()=>BuildVersion("M4");

        [MenuItem("NULL SPACE/Levels/C8 Garden M5/Generate")]
        public static void GenerateM5()=>GenerateVersion("M5");
        public static void BuildM5()=>BuildVersion("M5");

        [MenuItem("NULL SPACE/Levels/C8 Garden M6/Generate")]
        public static void GenerateM6()=>GenerateVersion("M6");
        public static void BuildM6()=>BuildVersion("M6");

        [MenuItem("NULL SPACE/Levels/C8 Garden M7/Generate")]
        public static void GenerateM7()=>GenerateVersion("M7");
        public static void BuildM7()=>BuildVersion("M7");

        [MenuItem("NULL SPACE/Levels/C8 Garden M8/Generate")]
        public static void GenerateM8()=>GenerateVersion("M8");
        public static void BuildM8()=>BuildVersion("M8");

        [MenuItem("NULL SPACE/Levels/C8 Garden M9/Generate")]
        public static void GenerateM9()=>GenerateVersion("M9");
        public static void BuildM9()=>BuildVersion("M9");

        static Material Limewash(string folder)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+"Limewash.shader");
            if(!shader || ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Limewash");
            var path=folder+"Limewash.mat";
            var lime=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!lime){lime=new Material(shader);AssetDatabase.CreateAsset(lime,path);}
            lime.shader=shader;
            lime.SetTexture("_BaseMap",Map("wall_BC"));
            lime.SetTexture("_BumpMap",Map("wall_N",true));
            EditorUtility.SetDirty(lime);
            return lime;
        }

        static Material M7Surface(string key,bool refined)
        {
            string folder=refined?"Assets/_Project/Art/GardenM8/":"Assets/_Project/Art/GardenM7/";
            string shader=key switch {
                "needle"=>"Needles","sillMist"=>"SillMist","morning"=>"Morning","paint"=>"Paint","mirror"=>"MoonPool",
                "mountain" or "cascade" or "haze"=>"Valley","cloud" or "inkstone"=>"CloudSea",_=>null};
            if(shader==null)return Tone(key);
            string path=folder+key+".mat";
            var surface=AssetDatabase.LoadAssetAtPath<Material>(path);
            var program=AssetDatabase.LoadAssetAtPath<Shader>(folder+shader+".shader");
            if(!program || ShaderUtil.ShaderHasError(program))throw new InvalidDataException(shader);
            if(!surface){surface=new Material(program);AssetDatabase.CreateAsset(surface,path);}
            surface.shader=program;
            if(shader=="Paint")surface.SetTexture("_Stone",Map("stone_BC"));
            if(shader=="Valley")surface.SetTexture("_Rock",Map("stone_BC"));
            if(surface.HasProperty("_Mode"))surface.SetFloat("_Mode",key switch{"cascade" or "inkstone"=>1,"haze"=>2,_=>0});
            EditorUtility.SetDirty(surface);
            return surface;
        }

        [Serializable] class Dependency { public string name,hash; }
        [Serializable] class Index { public Dependency[] files; }
        static void VerifyGarden(string folder)
        {
            var dependencies=JsonUtility.FromJson<Index>(File.ReadAllText(folder+"Hashes.json"));
            using var sha=System.Security.Cryptography.SHA256.Create();
            foreach(var entry in dependencies.files){
                using var stream=File.OpenRead(folder+entry.name);
                if(!BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").Equals(entry.hash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Stale M6 bake or layout: "+entry.name);
            }
        }
        static Texture2D[] LoadLighting(string folder, string[] names)
        {
            VerifyGarden(folder);
            return names.Select(name=>{
                string path=folder+"Irradiance_"+name+".exr";
                var imp=(TextureImporter)AssetImporter.GetAtPath(path);
                if(!imp)throw new InvalidDataException(path);
                if(imp.sRGBTexture || imp.wrapMode!=TextureWrapMode.Clamp || imp.textureCompression!=TextureImporterCompression.CompressedHQ || !imp.mipmapEnabled){
                    imp.textureType=TextureImporterType.Default;imp.sRGBTexture=false;imp.wrapMode=TextureWrapMode.Clamp;
                    imp.mipmapEnabled=true;imp.textureCompression=TextureImporterCompression.CompressedHQ;imp.maxTextureSize=2048;
                    imp.SaveAndReimport();
                }
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if(!tex || tex.width!=2048 || tex.height!=2048 || tex.isDataSRGB)throw new InvalidDataException(path);
                Debug.Log($"C8_PAGE {name} {tex.format} {tex.mipmapCount}");
                return tex;
            }).ToArray();
        }

        static void GenerateVersion(string version)
        {
            string directory=$"Assets/_Project/Art/Garden{version}/";
            string scenePath=PathFor(version);
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("C8 • Borrowed Scenery "+version);
            var g=root.AddComponent<GardenM1>();g.reviewVersion=version;
            g.layout=AssetDatabase.LoadAssetAtPath<TextAsset>(directory+"Garden"+version+".json");
            var data=JsonUtility.FromJson<GardenM1.Data>(g.layout.text);
            bool detail=version=="M9",refined=detail || version=="M8",polish=refined || version=="M7",integrated=polish || version=="M6";
            bool finale=integrated || version=="M5",hidden=finale || version=="M4";
            var plaster=detail?Limewash(directory):null;
            if(detail)VerifyGarden("Assets/_Project/Art/GardenM8/");
            if(polish){VerifyGarden(directory);g.morning=M7Surface("morning",refined);}
            var tones=data.geometry.Select(e=>e.tone).Distinct().ToDictionary(x=>x,x=>polish?M7Surface(x,refined):Tone(x));
            var parents=new Dictionary<string,Transform>();
            if(hidden){
                g.nightSky=Tone("sky");tones["mountain"]=polish?M7Surface("mountain",refined):Tone("mountain");
            }
            var pages=data.geometry.Select(e=>e.atlas).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x).ToArray();
            var bound=new List<MeshRenderer>();var indices=new List<int>();
            if(integrated){
                if(pages.Length!=9)throw new InvalidDataException("Missing page");
                g.irradiance=LoadLighting(polish?"Assets/_Project/Art/GardenM6/":directory,pages);
                g.InstallLightmaps();
            }
            int count=0;
            foreach(var batch in data.geometry.GroupBy(e=>e.group))
            {
                var path=directory+batch.Key+".fbx";
                if(detail && !File.Exists(path))path="Assets/_Project/Art/GardenM8/"+batch.Key+".fbx";
                if(refined && !File.Exists(path))path="Assets/_Project/Art/GardenM7/"+batch.Key+".fbx";
                if(polish && !File.Exists(path))path="Assets/_Project/Art/GardenM6/"+batch.Key+".fbx";
                if(finale && !polish && !File.Exists(path))path="Assets/_Project/Art/GardenM4/"+batch.Key+".fbx";
                if((hidden) && !File.Exists(path))path="Assets/_Project/Art/GardenM3/"+batch.Key+".fbx";
                if(!File.Exists(path))path=Dir+batch.Key+".fbx";
                if(!File.Exists(path))path=path.Replace("GardenM2","GardenM1");
                if(integrated && !(path.StartsWith(directory) || (detail && path.StartsWith("Assets/_Project/Art/GardenM8/")) || (refined && path.StartsWith("Assets/_Project/Art/GardenM7/")) || (polish && path.StartsWith("Assets/_Project/Art/GardenM6/"))))throw new InvalidDataException(path);
                var imp=AssetImporter.GetAtPath(path) as ModelImporter;
                if(!imp)throw new FileNotFoundException(path);
                if(((version is "M6" or "M7" or "M8" or "M9") && imp.generateSecondaryUV) || !imp.bakeAxisConversion || imp.materialImportMode!=ModelImporterMaterialImportMode.None || !imp.preserveHierarchy)
                {
                    imp.generateSecondaryUV=version!="M6" && version!="M7" && version!="M8" && version!="M9" && path.StartsWith(directory);imp.globalScale=1;imp.useFileScale=true;imp.bakeAxisConversion=true;imp.preserveHierarchy=true;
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
                    var r=items.Single(k=>k.name==e.name);r.sharedMaterial=tones[(hidden) && e.group=="Stone" && e.tone=="karst"?"mountain":e.tone];
                    if(polish && (e.name.Contains("SouthRange") || (e.group=="Stone" && e.tone=="jade"))){
                        r.sharedMaterial=tones["mountain"];
                        r.shadowCastingMode=ShadowCastingMode.Off;
                    }
                    if(detail && e.tone=="wall" && (e.group is "Outer" or "Garden" or "Bamboo" or "Shore"))
                        r.sharedMaterial=plaster;
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    if(polish && e.tone=="paint" && !mesh.HasVertexAttribute(VertexAttribute.Color))
                        throw new InvalidDataException("Missing wash colors "+r.name);
                    if((polish || path.StartsWith(directory)) && ((!mesh.HasVertexAttribute(VertexAttribute.TexCoord1) && e.tone!="paint") || !mesh.HasVertexAttribute(VertexAttribute.Tangent)))
                        throw new InvalidDataException("Missing lightmap UV or tangents "+r.name);
                    if(e.tone=="pool" || e.tone=="water" || e.tone=="mirror" || e.group=="Far")r.shadowCastingMode=ShadowCastingMode.Off;
                    if(e.group=="Far")r.receiveShadows=false;
                    if(e.group=="Mist")r.shadowCastingMode=ShadowCastingMode.Off;
                    if(integrated){
                        if(polish && e.tone=="paint" && (e.group is "Blossom" or "Brook" or "Crags" or "Lanterns"))
                            r.shadowCastingMode=ShadowCastingMode.Off;
                        if(!r.sharedMaterial || !r.sharedMaterial.shader || mesh.subMeshCount!=1 || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                            throw new InvalidDataException(r.name);
                        if(!string.IsNullOrEmpty(e.atlas)){
                            bound.Add(r);indices.Add(Array.IndexOf(pages,e.atlas));
                        }
                    }
                    count++;
                }
            }
            if(integrated){
                g.baked=bound.ToArray();g.pageIndex=indices.ToArray();g.InstallLightmaps();
                Debug.Log($"C8_MAPPED {bound.Count} renderers, {pages.Length} pages");
            }
            foreach(var b in data.boxes)
            {
                var hit=new GameObject(b.name).AddComponent<BoxCollider>();
                hit.transform.SetParent(parents[b.group],false);
                hit.center=V(b.center);hit.size=V(b.size);
            }
            foreach(string name in new[]{"Joined","Summit","Stone","Night","Outer"})parents[name].gameObject.SetActive(false);
            if(hidden){
                parents["Glow"].gameObject.SetActive(false);parents["Moon"].gameObject.SetActive(false);
            }
            if(finale)parents["Peak"].gameObject.SetActive(false);
            if(detail)parents["Foregate"].gameObject.SetActive(false);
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
            g.sun.type=LightType.Directional;g.sun.intensity=1.32f;g.sun.color=new Color(1,.945f,.84f);
            g.sun.shadows=LightShadows.Soft;g.sun.shadowBias=.24f;g.sun.shadowNormalBias=.27f;
            g.sun.transform.rotation=Quaternion.Euler(38f,-42,0);
            RenderSettings.sun=g.sun;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.79f,.85f,.92f);RenderSettings.ambientEquatorColor=new Color(.66f,.71f,.73f);
            RenderSettings.ambientGroundColor=new Color(.55f,.52f,.47f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogColor=g.cam.backgroundColor;
            RenderSettings.fogDensity=.008f;
            if(finale){
                var light=new GameObject("H03 · desk light").AddComponent<Light>();
                light.transform.SetParent(parents["Study"],false);light.transform.position=new Vector3(21.34f,9.3f,21.22f);
                light.type=LightType.Point;light.color=new Color(1,.594f,.217f);light.range=4.35f;light.intensity=2.21f;
            }
            if(polish){
                var veil=new GameObject("H02 / sill cloud");
                veil.transform.SetParent(parents["Study"],false);
                veil.transform.position=new Vector3(23.4f,8.65f,22.495f);
                veil.transform.localScale=refined?new Vector3(16,12,1):new Vector3(6,4,1);
                veil.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var mist=veil.AddComponent<MeshRenderer>();
                mist.sharedMaterial=M7Surface("sillMist",refined);
                mist.shadowCastingMode=ShadowCastingMode.Off;
                mist.receiveShadows=false;
                g.sun.color=new Color(1,.915f,.76f);
                g.cam.backgroundColor=new Color(.93f,.901f,.814f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(g.cam);
                foreach(float x in new[]{-22.52f,-19.48f}){
                    var lamp=new GameObject("A01 / lamp").AddComponent<Light>();
                    lamp.transform.SetParent(parents["Rain"],false);
                    lamp.transform.position=new Vector3(x,2.42f,-16.9f);
                    lamp.type=LightType.Point;lamp.color=new Color(1,.567f,.241f);
                    lamp.intensity=.947f;lamp.range=3.12f;
                }
            }
            g.hud=new GameObject(version+" • review").AddComponent<UIDocument>();
            g.hud.panelSettings=AssetDatabase.LoadAssetAtPath<PanelSettings>(LevelSceneGenerator.HudPanelSettingsPath);
            g.frames=AssetDatabase.LoadAssetAtPath<TextAsset>(directory+"Views.json");
            Directory.CreateDirectory(Path.GetDirectoryName(scenePath));
            if(!g.frames || !g.hud.panelSettings || !EditorSceneManager.SaveScene(scene,scenePath))
                throw new InvalidDataException(scenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"C8_IMPORTED {count} measured meshes, {data.boxes.Length} boxes, {tones.Count} tones");
        }

        public static void Build()=>BuildVersion("M2");
        public static void BuildM3()=>BuildVersion("M3");

        static void BuildVersion(string version)
        {
            GenerateVersion(version);
            string scenePath=PathFor(version);
            Directory.CreateDirectory("Builds/C8"+version);
            bool timing=PlayerSettings.enableFrameTimingStats;
            try{
                if((version is "M6" or "M7" or "M8" or "M9"))PlayerSettings.enableFrameTimingStats=true;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{scenePath},target=BuildTarget.StandaloneOSX,
                    locationPathName=$"Builds/C8{version}/Garden {version}.app",options=BuildOptions.CompressWithLz4 | ((version is "M6" or "M7" or "M8" or "M9")?BuildOptions.Development:BuildOptions.None)
                });
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException(report.summary.result.ToString());
                Debug.Log("C8_BUILT "+report.summary.totalSize);
            }finally{if((version is "M6" or "M7" or "M8" or "M9"))PlayerSettings.enableFrameTimingStats=timing;}
        }
    }
}

