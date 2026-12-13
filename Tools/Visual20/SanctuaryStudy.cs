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
            SceneManager.sceneLoaded += (scene, _) =>
            {
                if (scene.name != "Level_ParadoxSanctuary") return;
                var root = new GameObject("V20 Canyon study");
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<SanctuaryStudy>().Load(path);
            };
        }

        void Load(string path)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var stream = File.OpenRead(path);
            using var src = new BinaryReader(stream);
            if (src.ReadInt32() != 202012) throw new InvalidDataException();
            int count = src.ReadInt32();
            if (count < 4 || count > 2000000 || count%4 != 0) throw new InvalidDataException();
            var sun = new Vector4(src.ReadSingle(),src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
            var mist = new Vector4(src.ReadSingle(),src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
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
            RenderSettings.skybox = sky;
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

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(stone);
            Destroy(sky);
            Destroy(field);
        }
    }
}
