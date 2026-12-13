using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Playtests
{
    // Only compiled into the isolated study player. No scene/lightmap edits.
    internal sealed class SanctuaryStudy : MonoBehaviour
    {
        static string earlyPath;
        static SanctuaryStudy pending;
        Mesh mesh;
        Material sky, stone;
        Texture2D field;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-v20Landscape");
            if (index < 0 || index+1 >= args.Length || Application.isEditor) return;
            string path = args[index+1];
            earlyPath = Array.IndexOf(args, "-v20Early") >= 0 ? path : null;
            SceneManager.sceneLoaded += (scene, _) =>
            {
                var study = pending;
                pending = null;
                if (scene.name != "Level_ParadoxSanctuary")
                {
                    if (study) Destroy(study.gameObject);
                    return;
                }
                bool staged = study != null;
                if (!staged)
                {
                    study = new GameObject("V20 Canyon study").AddComponent<SanctuaryStudy>();
                    study.Load(path);
                }
                SceneManager.MoveGameObjectToScene(study.gameObject, scene);
                RenderSettings.skybox = study.sky;
                study.gameObject.SetActive(true);
                Debug.Log($"[TerraceArrival] staged={staged} frame={Time.frameCount}");
            };
        }

        // Study player only. The handoff keeps its original activation schedule.
        // A direct start or an earlier scene change takes the synchronous path.
        internal static void PreparePassage(MonoBehaviour owner)
        {
            if (earlyPath != null && !pending) owner.StartCoroutine(PrepareDuringFade());
        }

        static System.Collections.IEnumerator PrepareDuringFade()
        {
            for (int i=0; i<6; ++i) yield return null;
            if (pending || SceneManager.GetActiveScene().name != "Level_C7_Opera") yield break;
            var root = new GameObject("V20 Canyon study");
            DontDestroyOnLoad(root);
            var study = root.AddComponent<SanctuaryStudy>();
            root.SetActive(false);
            try
            {
                study.Load(earlyPath);
                pending = study;
                Debug.Log($"[TerracePrepared] frame={Time.frameCount} active={root.activeInHierarchy}");
            }
            catch
            {
                Destroy(root);
                throw;
            }
        }

        void Load(string path)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var stream = File.OpenRead(path);
            using var src = new BinaryReader(stream);
            int version = src.ReadInt32();
            if (version != 202012 && version != 202013) throw new InvalidDataException();
            int count = src.ReadInt32();
            if (count < 4 || count > 2000000 || count%4 != 0) throw new InvalidDataException();
            var sun = new Vector4(src.ReadSingle(),src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
            var mist = new Vector4(src.ReadSingle(),src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
            if (version == 202013)
            {
                float returnLight = src.ReadSingle();
                if (!(returnLight >= 0 && returnLight <= 60)) throw new InvalidDataException();
                if (returnLight > 0)
                {
                    // Grazing light on the existing risers, clear of the street and upper terrace.
                    StairLight("Gallery reflection", new Vector3(-13.8f,-1.27f,9.29f),
                        new Vector3(-10.65f,-3.14f,8.25f), 6.85f, returnLight);
                    StairLight("Landing reflection", new Vector3(-8.4f,1.29f,9.29f),
                        new Vector3(-5.21f,-.2f,8.25f), 6.8f, returnLight*(mist.w > .95f ? .96f : .68f));
                }
                Debug.Log($"[Terrace] returnLight={returnLight:F2}");
            }
            field = new Texture2D(512,512,TextureFormat.R8,true,true) {wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
            field.SetPixelData(src.ReadBytes(512*512),0);
            field.Apply(true,true);
            sky = new Material(Resources.Load<Shader>("StudySky"));
            stone = new Material(Resources.Load<Shader>("StudyStone"));
            foreach (Material m in new[]{sky,stone})
            {
                m.SetTexture("_Field",field);
                m.SetVector("_Sun",sun);
                m.SetVector("_Mist",mist);
            }
            if (mist.w > .95f)
            {
                // Third study uses the second sky unchanged.
                mist.w = .81f;
                sky.SetVector("_Mist",mist);
            }
            byte[] bytes = src.ReadBytes(24*count);
            if (bytes.Length != 24*count || stream.Position != stream.Length) throw new InvalidDataException();
            mesh = new Mesh {name="Terraces and aqueduct",indexFormat=IndexFormat.UInt32};
            mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
            mesh.SetVertexBufferData(bytes,0,0,bytes.Length);
            int[] indices = new int[count/4*6];
            for (int i=0,j=0;i<count;i+=4)
            {
                indices[j++]=i; indices[j++]=i+1; indices[j++]=i+2;
                indices[j++]=i; indices[j++]=i+2; indices[j++]=i+3;
            }
            mesh.SetIndices(indices,MeshTopology.Triangles,0,true);
            // SetVertexBufferData/SetIndices leave the overall bounds at the
            // origin on some backends. Looking away from spawn must not cull the valley.
            var originalBounds = mesh.bounds;
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            if (bounds.size.x < 250 || bounds.size.z < 250)
                throw new InvalidDataException($"Unexpected district bounds {bounds}");
            mesh.UploadMeshData(true);
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.localBounds=bounds;
            renderer.allowOcclusionWhenDynamic=false;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.sharedMaterial=stone;
            Debug.Log($"[District] raw={originalBounds} corrected={renderer.bounds}");
            Debug.Log($"[V20] vertices={count} triangles={indices.Length/3} setupMs={timer.Elapsed.TotalMilliseconds:F2} colliders={GetComponentsInChildren<Collider>().Length}");
        }

        void StairLight(string label, Vector3 from, Vector3 to, float range, float strength)
        {
            var lamp = new GameObject(label);
            lamp.transform.SetParent(transform, false);
            lamp.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to-from));
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.color = new Color(1f,.78f,.53f);
            light.intensity = strength;
            light.range = range;
            light.spotAngle = 76f;
            light.innerSpotAngle = 39f;
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(stone);
            Destroy(sky);
            Destroy(field);
        }
    }
}
