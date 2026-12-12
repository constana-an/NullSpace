using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1 footprints (Ch6 P2 §6.4, replaces <see cref="GreyboxFootprintPresenter"/> through
    /// <see cref="IFootprintPresenter"/> only). Each print is a quad drawn with <c>SHD_SnowInn_Footprint</c>: the foot mask
    /// becomes a lit dent in the baked snow (hollow + pushed-up rim, lit by the main light and a fixed raking light), so it
    /// reads at any distance instead of fading out. Recorded = shallow; the replay presses it (0.18 s) deeper and darker.
    /// Sounds: the greybox placeholders (snow crunch at the sinking print, temple bell / dull clank at the lantern).
    /// Runtime only; added by the SnowInn style to the <c>Footprints</c> object and registered in Awake.
    /// </summary>
    public sealed class SnowInnFootprintPresenter : MonoBehaviour, IFootprintPresenter, IFootprintPresenterStats
    {
        public const string TrailPrefix = "Trail_", PrintPrefix = "Print_";
        public const float SinkSeconds = 0.18f, Grow = 1.4f;
        const float Length = 0.30f, Width = 0.13f, Lift = 0.003f;
        const int SampleRate = 44100;
        static readonly int SinkId = Shader.PropertyToID("_Sink");

        public Material PrintMaterial;

        sealed class Print
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Sink = -1f;
            public float Value;
            public bool Sunk;
        }

        FootprintSystem m_System;
        Material m_Material;
        Mesh m_Quad;
        Texture2D m_Foot;
        MaterialPropertyBlock m_Block;
        readonly Dictionary<string, Transform> m_Roots = new Dictionary<string, Transform>();
        readonly Dictionary<string, List<Print>> m_Prints = new Dictionary<string, List<Print>>();
        readonly List<Print> m_Animating = new List<Print>();
        AudioSource[] m_Crunch = new AudioSource[0];
        AudioSource m_Bell;
        AudioClip[] m_CrunchClips = new AudioClip[0];
        AudioClip m_BellClip, m_ClankClip;
        int m_NextCrunch;

        public int SinkCount { get; private set; }
        public int BellCount { get; private set; }
        public int ClankCount { get; private set; }
        public int PrintCount(string trailId) => m_Prints.TryGetValue(trailId, out List<Print> list) ? list.Count : 0;
        public int SunkPrints(string trailId)
        {
            int n = 0;
            if (m_Prints.TryGetValue(trailId, out List<Print> list)) foreach (Print p in list) if (p.Sunk) n++;
            return n;
        }

        void Awake()
        {
            m_System = GetComponent<FootprintSystem>();
            if (m_System != null && m_System.Presenter == null) m_System.Presenter = this;
            m_Foot = BuildFootTexture();
            Shader shader = PrintMaterial != null ? PrintMaterial.shader : Shader.Find("NullSpace/SHD_SnowInn_Footprint");
            m_Material = PrintMaterial != null ? new Material(PrintMaterial) : new Material(shader);
            m_Material.name = "SnowInnFootprint (prints)";
            m_Material.SetTexture("_MaskTex", m_Foot);
            m_Material.SetFloat("_Grow", Grow);
            m_Material.enableInstancing = true;
            m_Quad = BuildQuad();
            m_Block = new MaterialPropertyBlock();
            var sounds = s_Sounds.Take("snow-footprints", BuildSounds);
            m_CrunchClips = new AudioClip[sounds.crunch.Length];
            for (int i = 0; i < sounds.crunch.Length; i++)
                m_CrunchClips[i] = AsyncClipPool<int>.BuildClip("SnowInnFootprintCrunch", 1, SampleRate, sounds.crunch[i]);
            m_BellClip = AsyncClipPool<int>.BuildClip("SnowInnFootprintBell", 1, SampleRate, sounds.bell);
            m_ClankClip = AsyncClipPool<int>.BuildClip("SnowInnFootprintClank", 1, SampleRate, sounds.clank);
            m_Crunch = new AudioSource[3];
            for (int i = 0; i < m_Crunch.Length; i++) m_Crunch[i] = NewSource($"Crunch_{i}", 2f, 18f);
            m_Bell = NewSource("Bell", 4f, 40f);
        }

        AudioSource NewSource(string n, float min, float max)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = min;
            source.maxDistance = max;
            AudioBus.Register(source, AudioBusId.Sfx, 1f);
            return source;
        }

        void OnDestroy()
        {
            foreach (AudioSource s in m_Crunch) if (s != null) AudioBus.Unregister(s);
            if (m_Bell != null) AudioBus.Unregister(m_Bell);
            foreach (AudioClip c in m_CrunchClips) if (c != null) Destroy(c);
            if (m_BellClip != null) Destroy(m_BellClip);
            if (m_ClankClip != null) Destroy(m_ClankClip);
            if (m_Foot != null) Destroy(m_Foot);
            if (m_Quad != null) Destroy(m_Quad);
            if (m_Material != null) Destroy(m_Material);
        }

        public void Rebuild(string trailId, IReadOnlyList<FootprintMark> marks)
        {
            List<Print> list = PrintsOf(trailId);
            foreach (Print p in list) if (p.Transform != null) Destroy(p.Transform.gameObject);
            list.Clear();
            m_Animating.RemoveAll(p => p.Transform == null || !p.Transform);
            if (marks == null) return;
            for (int i = 0; i < marks.Count; i++) list.Add(Create(trailId, i, marks[i]));
        }

        public void Added(string trailId, int index, FootprintMark mark)
        {
            List<Print> list = PrintsOf(trailId);
            while (list.Count > index)
            {
                Print last = list[list.Count - 1];
                if (last.Transform != null) Destroy(last.Transform.gameObject);
                list.RemoveAt(list.Count - 1);
            }
            list.Add(Create(trailId, index, mark));
        }

        public void Sunk(string trailId, int index, FootprintMark mark)
        {
            List<Print> list = PrintsOf(trailId);
            if (index < 0 || index >= list.Count) return;
            Print p = list[index];
            p.Sunk = true;
            p.Sink = 0f;
            if (!m_Animating.Contains(p)) m_Animating.Add(p);
            SinkCount++;
            if (m_Crunch.Length == 0) return;
            AudioSource source = m_Crunch[m_NextCrunch];
            m_NextCrunch = (m_NextCrunch + 1) % m_Crunch.Length;
            source.transform.position = mark.Position;
            source.pitch = 0.92f + 0.16f * ((index * 37) % 11) / 10f;
            source.PlayOneShot(m_CrunchClips[index % m_CrunchClips.Length], 0.8f);
        }

        public void Rang(string trailId, Vector3 bellPosition, bool replays)
        {
            if (replays) BellCount++; else ClankCount++;
            if (m_Bell == null) return;
            m_Bell.transform.position = bellPosition + Vector3.up * 1.2f;
            m_Bell.PlayOneShot(replays ? m_BellClip : m_ClankClip, replays ? 0.9f : 0.7f);
        }

        void Update()
        {
            for (int i = m_Animating.Count - 1; i >= 0; i--)
            {
                Print p = m_Animating[i];
                if (p.Transform == null) { m_Animating.RemoveAt(i); continue; }
                p.Sink += Time.deltaTime;
                float t = Mathf.Clamp01(p.Sink / SinkSeconds);
                Apply(p, Mathf.SmoothStep(0f, 1f, t));
                if (t >= 1f) { p.Sink = -1f; m_Animating.RemoveAt(i); }
            }
        }

        List<Print> PrintsOf(string trailId)
        {
            if (!m_Prints.TryGetValue(trailId, out List<Print> list)) m_Prints[trailId] = list = new List<Print>();
            return list;
        }

        Transform RootOf(string trailId)
        {
            if (m_Roots.TryGetValue(trailId, out Transform root) && root != null) return root;
            root = new GameObject(TrailPrefix + trailId).transform;
            root.SetParent(transform, false);
            m_Roots[trailId] = root;
            return root;
        }

        Print Create(string trailId, int index, FootprintMark mark)
        {
            var go = new GameObject(PrintPrefix + index);
            go.transform.SetParent(RootOf(trailId), true);
            go.transform.SetPositionAndRotation(mark.Position + mark.Rotation * Vector3.up * Lift, mark.Rotation);
            go.transform.localScale = new Vector3(mark.Left ? -1f : 1f, 1f, 1f);   // left foot = mirrored right
            go.AddComponent<MeshFilter>().sharedMesh = m_Quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var print = new Print { Transform = go.transform, Renderer = renderer, Sunk = mark.Sunk };
            Apply(print, mark.Sunk ? 1f : 0f);
            return print;
        }

        void Apply(Print p, float sink)
        {
            p.Value = sink;
            m_Block.SetFloat(SinkId, sink);
            p.Renderer.SetPropertyBlock(m_Block);
        }

        /// <summary>A flat quad (XZ, facing +Y) <see cref="Grow"/> × one print, heel at −Z: the shader draws the rim round it.</summary>
        static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "SnowInnFootprintQuad" };
            float w = Width * 0.5f * Grow, l = Length * 0.5f * Grow;
            mesh.vertices = new[] { new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0f, l) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A right foot (shape in alpha, mipmapped): one connected boot-sole outline - rounded heel, a narrow waist
        /// on the inner side, a broad forefoot - with a crisp edge. Lead r2: the earlier four separate blobs read as a row of
        /// dots (a caterpillar) at mid distance; a single sole silhouette reads as a footprint.</summary>
        static Texture2D BuildFootTexture()
        {
            const int w = 32, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "SnowInnFootMask", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // metres: x across the foot (+ = outer side), y from the heel (0) to the toe (0.30)
                float px = ((x + 0.5f) / w - 0.5f) * Width, py = (y + 0.5f) / h * Length;
                float heel = Ellipse(px, py, -0.004f, 0.052f, 0.043f, 0.048f);
                float waist = Ellipse(px, py, 0.014f, 0.128f, 0.034f, 0.062f);
                float fore = Ellipse(px, py, 0.004f, 0.212f, 0.058f, 0.082f);
                float sd = SMin(SMin(heel, waist, 0.02f), fore, 0.02f);
                float a = Mathf.Clamp01(0.5f - sd / 0.006f);
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Approximate signed distance (m) to an ellipse.</summary>
        static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        // ---------------------------------------------------------------- synthesis (placeholders = the greybox sounds)

        static readonly HandoffPcm<(float[][] crunch, float[] bell, float[] clank)> s_Sounds = new();

        internal static void PrepareSounds(AsyncOperation loading) => s_Sounds.Begin(loading, BuildSounds);

        static (float[][] crunch, float[] bell, float[] clank) BuildSounds() =>
            (new[] { SynthCrunch(new System.Random(6601)), SynthCrunch(new System.Random(6602)), SynthCrunch(new System.Random(6603)) },
                SynthBell(true), SynthBell(false));

        static float[] SynthCrunch(System.Random rng)
        {
            int n = (int)(SampleRate * 0.16f);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Pow(1f - t, 2.2f) * Mathf.Clamp01(i / (SampleRate * 0.004f));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float grain = rng.NextDouble() < 0.06 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 2.2f : 0f;
                lp += (noise - lp) * 0.35f;
                data[i] = (lp * 0.45f + grain * 0.5f) * env * 0.6f;
            }
            return data;
        }

        static float[] SynthBell(bool clear)
        {
            float seconds = clear ? 2.4f : 0.35f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float f0 = clear ? 784f : 196f;
            float[] ratios = clear ? new[] { 1f, 2.01f, 2.76f, 4.07f, 5.43f } : new[] { 1f, 1.58f, 2.31f };
            float[] gains = clear ? new[] { 0.5f, 0.25f, 0.18f, 0.1f, 0.06f } : new[] { 0.6f, 0.3f, 0.15f };
            float[] decays = clear ? new[] { 1.6f, 2.2f, 3.2f, 5f, 7f } : new[] { 12f, 16f, 22f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < ratios.Length; k++)
                    s += gains[k] * Mathf.Exp(-decays[k] * t) * Mathf.Sin(2f * Mathf.PI * f0 * ratios[k] * t);
                data[i] = s * Mathf.Clamp01(t / 0.003f) * 0.7f;
            }
            return data;
        }
    }
}
