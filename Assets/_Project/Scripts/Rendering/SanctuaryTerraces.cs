using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// V26: the canyon, terraces and aqueduct around the sanctuary water court (V20 study7, adopted).
    /// Data: Resources/Sanctuary/Terraces.bytes, made by <c>Tools/Visual20/canyon.py --terraces 5 --ridge</c>
    /// (byte-identical to the study7 ridge.bin). One prelit opaque mesh, no colliders, no shadows;
    /// two stair lights and the sky material. Installed by <see cref="NullSpace.Playtests.ParadoxStreetArrival"/>
    /// in the campaign scene only, synchronously, as measured in V20 (the early-preparation experiment was
    /// not adopted).
    /// </summary>
    public sealed class SanctuaryTerraces : MonoBehaviour
    {
        public const string CampaignScene = "Level_ParadoxSanctuary";
        const string DataPath = "Sanctuary/Terraces";
        const int Version = 202013;

        Mesh m_Mesh;
        Material m_Sky, m_Stone;
        Texture2D m_Field;

        public int VertexCount { get; private set; }
        public int ColliderCount => GetComponentsInChildren<Collider>(true).Length;
        public Material Sky => m_Sky;

        /// <summary>World-space mesh at the scene root of <paramref name="scene"/>.</summary>
        public static SanctuaryTerraces Install(Scene scene)
        {
            var go = new GameObject("Sanctuary terraces");
            SceneManager.MoveGameObjectToScene(go, scene);
            var terraces = go.AddComponent<SanctuaryTerraces>();
            var data = Resources.Load<TextAsset>(DataPath);
            if (data == null) throw new FileNotFoundException("Resources/" + DataPath + ".bytes");
            terraces.Load(data.bytes);
            Resources.UnloadAsset(data);
            RenderSettings.skybox = terraces.m_Sky;
            return terraces;
        }

        void Load(byte[] raw)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var stream = new MemoryStream(raw, false);
            using var src = new BinaryReader(stream);
            if (src.ReadInt32() != Version) throw new InvalidDataException("Terraces version");
            int count = src.ReadInt32();
            if (count < 4 || count > 2000000 || count % 4 != 0) throw new InvalidDataException("Terraces count");
            var sun = new Vector4(src.ReadSingle(), src.ReadSingle(), src.ReadSingle(), src.ReadSingle());
            var mist = new Vector4(src.ReadSingle(), src.ReadSingle(), src.ReadSingle(), src.ReadSingle());
            float returnLight = src.ReadSingle();
            if (!(returnLight >= 0 && returnLight <= 60)) throw new InvalidDataException("Terraces return light");
            if (returnLight > 0)
            {
                // Grazing light on the existing risers, clear of the street and upper terrace.
                StairLight("Gallery reflection", new Vector3(-13.8f, -1.27f, 9.29f),
                    new Vector3(-10.65f, -3.14f, 8.25f), 6.85f, returnLight);
                StairLight("Landing reflection", new Vector3(-8.4f, 1.29f, 9.29f),
                    new Vector3(-5.21f, -.2f, 8.25f), 6.8f, returnLight * (mist.w > .95f ? .96f : .68f));
            }
            m_Field = new Texture2D(512, 512, TextureFormat.R8, true, true)
                { name = "Terraces field", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            m_Field.SetPixelData(src.ReadBytes(512 * 512), 0);
            m_Field.Apply(true, true);
            m_Sky = new Material(Resources.Load<Shader>("Sanctuary/TerraceSky")) { name = "Terraces sky" };
            m_Stone = new Material(Resources.Load<Shader>("Sanctuary/TerraceStone")) { name = "Terraces stone" };
            foreach (var m in new[] { m_Sky, m_Stone })
            {
                m.SetTexture("_Field", m_Field);
                m.SetVector("_Sun", sun);
                m.SetVector("_Mist", mist);
            }
            if (mist.w > .95f)
            {
                // The third study keeps the second study's sky haze.
                mist.w = .81f;
                m_Sky.SetVector("_Mist", mist);
            }
            byte[] bytes = src.ReadBytes(24 * count);
            if (bytes.Length != 24 * count || stream.Position != stream.Length) throw new InvalidDataException("Terraces length");
            m_Mesh = new Mesh { name = "Terraces and aqueduct", indexFormat = IndexFormat.UInt32 };
            m_Mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            m_Mesh.SetVertexBufferData(bytes, 0, 0, bytes.Length);
            int[] indices = new int[count / 4 * 6];
            for (int i = 0, j = 0; i < count; i += 4)
            {
                indices[j++] = i; indices[j++] = i + 1; indices[j++] = i + 2;
                indices[j++] = i; indices[j++] = i + 2; indices[j++] = i + 3;
            }
            m_Mesh.SetIndices(indices, MeshTopology.Triangles, 0, true);
            // SetVertexBufferData/SetIndices can leave the bounds at the origin; looking away
            // from the spawn must not cull the valley.
            m_Mesh.RecalculateBounds();
            var bounds = m_Mesh.bounds;
            if (bounds.size.x < 250 || bounds.size.z < 250) throw new InvalidDataException($"Terraces bounds {bounds}");
            m_Mesh.UploadMeshData(true);
            VertexCount = count;
            gameObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.localBounds = bounds;
            renderer.allowOcclusionWhenDynamic = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.sharedMaterial = m_Stone;
            Debug.Log($"[Terraces] vertices={count} triangles={indices.Length / 3} returnLight={returnLight:F2} setupMs={timer.Elapsed.TotalMilliseconds:F2}");
        }

        void StairLight(string label, Vector3 from, Vector3 to, float range, float strength)
        {
            var lamp = new GameObject(label);
            lamp.transform.SetParent(transform, false);
            lamp.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.color = new Color(1f, .78f, .53f);
            light.intensity = strength;
            light.range = range;
            light.spotAngle = 76f;
            light.innerSpotAngle = 39f;
        }

        void OnDestroy()
        {
            foreach (Object o in new Object[] { m_Mesh, m_Stone, m_Sky, m_Field })
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            }
        }
    }
}
