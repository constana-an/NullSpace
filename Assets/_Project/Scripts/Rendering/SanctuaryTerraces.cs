using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// V26: the canyon, terraces and aqueduct around the sanctuary water court (V20 study7, adopted).
    /// Data: Resources/Sanctuary/Terraces.bytes, made by <c>Tools/Visual20/canyon.py --terraces 5 --ridge --escarpment --district</c>
    /// with a continuous rim over the west cut. Spatially culled prelit meshes, no colliders, no shadows;
    /// two stair lights and the sky material. Installed by <see cref="NullSpace.Playtests.ParadoxStreetArrival"/>
    /// in the campaign scene only, synchronously, as measured in V20 (the early-preparation experiment was
    /// not adopted).
    /// </summary>
    public sealed class SanctuaryTerraces : MonoBehaviour
    {
        public const string CampaignScene = "Level_ParadoxSanctuary";
        const string DataPath = "Sanctuary/Terraces";
        const int Version = 202014;

        Mesh[] m_Meshes;
        Material m_Sky, m_Stone;
        Texture2D m_Field, m_Bank;

        public int VertexCount { get; private set; }
        public int ColliderCount => GetComponentsInChildren<Collider>(true).Length;
        public Material Sky => m_Sky;
        public Material Stone => m_Stone;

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
            // The imported design also supplies collision. Replace only its old
            // faceted backdrop, after the complete exterior is ready.
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Paradox Sanctuary V10.3") continue;
                var art = root.transform.Find("ParadoxV103");
                if (!art) continue;
                HideBackdrop(art, "SM_PS_Layered_Canyon_Cliffs");
                HideBackdrop(art, "SM_PS_V3_Cistern_Bedrock_Bench");
                var pool = art.Find("SM_PS_Cistern_Water");
                terraces.CollectDistantStone(root);
                if (pool && pool.TryGetComponent<PlanarMirror>(out var mirror) && mirror.Gate == null)
                {
                    mirror.Gate = CisternVisible;
                    terraces.m_Pool = mirror;
                }
            }
            RenderSettings.skybox = terraces.m_Sky;
            return terraces;
        }

        // The pool lies east of the switchback. Its west wall runs from the
        // south end to z=6.54. The low entrance beyond it has a view of water.
        static bool CisternVisible(Camera viewer)
        {
            Vector3 eye = viewer.transform.position;
            if (eye.x > -53f || eye.x < -59.7f || eye.z < .5f || eye.z > 11.45f)
                return true;
            // Keep reflections through the doorway even at the edge of the view.
            return eye.z > 6.4f;
        }

        // Below the first landing, the switchback's masonry hides the
        // north bridge and tower. Exclude only whole static building meshes
        // beyond the bridge approach. The windows still see the canyon.
        readonly List<MeshRenderer> m_Distant = new();
        readonly List<MeshRenderer> m_Hidden = new();
        PlanarMirror m_Pool;
        bool m_InLowerFlight;

        void CollectDistantStone(GameObject root)
        {
            foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = part.bounds;
                if (b.max.z <= -24f && b.min.x >= -87f && b.max.y <= 24f)
                    m_Distant.Add(part);
            }
        }

        /// <summary>Update before the water cameras render. Restore on leaving, including teleports.</summary>
        public void UpdateServiceVisibility(Camera viewer)
        {
            if (!isActiveAndEnabled || !viewer || !viewer.isActiveAndEnabled)
            {
                SetInLowerFlight(false);
                return;
            }
            Vector3 p = viewer.transform.position;
            SetInLowerFlight(p.x >= -55f && p.x <= -53f && p.z >= 1f && p.z <= 10.85f
                      && p.y >= -3.5f && p.y <= 1.6f);
        }

        void SetInLowerFlight(bool inside)
        {
            if (m_InLowerFlight == inside) return;
            m_InLowerFlight = inside;
            if (inside)
            {
                foreach (var part in m_Distant)
                {
                    if (!part || part.forceRenderingOff) continue;
                    part.forceRenderingOff = true;
                    m_Hidden.Add(part);
                }
            }
            else
            {
                foreach (var part in m_Hidden)
                    if (part) part.forceRenderingOff = false;
                m_Hidden.Clear();
            }
        }

        void OnDisable() => SetInLowerFlight(false);

        static void HideBackdrop(Transform art, string name)
        {
            var item = art.Find(name);
            if (item && item.TryGetComponent<MeshRenderer>(out var renderer)) renderer.enabled = false;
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
            // The directory follows the raw vertex stream. Only indices for the largest
            // cell need allocating. Upload from the TextAsset copy without slicing it.
            int offset = checked((int)stream.Position);
            stream.Position += 24L * count;
            int cells = src.ReadInt32();
            if (cells < 1 || cells > 64 || stream.Position + 4L * cells + 768 * 768 != stream.Length)
                throw new InvalidDataException("Terraces cell directory");
            int[] sizes = new int[cells];
            int remaining = count, largest = 0;
            for (int k = 0; k < cells; k++)
            {
                int n = src.ReadInt32();
                if (n < 4 || n > remaining || n % 4 != 0)
                    throw new InvalidDataException("Terraces cell length");
                remaining -= n;
                sizes[k] = n;
                largest = Mathf.Max(n, largest);
            }
            if (remaining != 0) throw new InvalidDataException("Terraces length");
            m_Bank = new Texture2D(768, 768, TextureFormat.R8, true, true)
                { name = "Distance to shore", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            m_Bank.SetPixelData(raw, 0, (int)stream.Position);
            m_Bank.Apply(true, true);
            m_Stone.SetTexture("_Bank", m_Bank);
            int[] indices = new int[largest / 4 * 6];
            for (int i = 0, j = 0; i < largest; i += 4)
            {
                indices[j++] = i; indices[j++] = i + 1; indices[j++] = i + 2;
                indices[j++] = i; indices[j++] = i + 2; indices[j++] = i + 3;
            }
            // Opaque walls establish depth before any background surfaces.
            m_Stone.renderQueue = (int)RenderQueue.GeometryLast;
            m_Meshes = new Mesh[cells];
            Bounds bounds = default;
            for (int k = 0; k < cells; k++)
            {
                var target = k == 0 ? gameObject : new GameObject($"Terrace cell {k}");
                if (k != 0) target.transform.SetParent(transform, false);
                var mesh = m_Meshes[k] = new Mesh { name = target.name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertexBufferParams(sizes[k],
                    new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
                mesh.SetVertexBufferData(raw, offset, 0, 24 * sizes[k]);
                offset += 24 * sizes[k];
                mesh.SetIndices(indices, 0, sizes[k] / 4 * 6, MeshTopology.Triangles, 0, true);
                mesh.RecalculateBounds();
                bounds.Encapsulate(mesh.bounds);
                mesh.UploadMeshData(true);
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = target.AddComponent<MeshRenderer>();
                renderer.localBounds = mesh.bounds;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.sharedMaterial = m_Stone;
            }
            if (bounds.size.x < 250 || bounds.size.z < 250) throw new InvalidDataException($"Terraces bounds {bounds}");
            VertexCount = count;
            Debug.Log($"[Terraces] vertices={count} triangles={count / 2} cells={cells} returnLight={returnLight:F2} setupMs={timer.Elapsed.TotalMilliseconds:F2}");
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
            if (m_Pool && m_Pool.Gate == CisternVisible) m_Pool.Gate = null;
            if (m_Meshes != null)
                foreach (var mesh in m_Meshes) Release(mesh);
            Release(m_Stone);
            Release(m_Sky);
            Release(m_Field);
            Release(m_Bank);
        }

        static void Release(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
