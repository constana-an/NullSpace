using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §6.4 greybox footprints: one flat print per footprint (<c>Footprints/Trail_&lt;id&gt;/Print_&lt;n&gt;</c>, a
    /// procedural foot-shaped alpha texture, left feet mirrored) in Navy-violet — shallow (faint) while recorded, dark
    /// and pressed in when the replay sinks it (0.15 s). Synthesised sounds: a snow crunch at each sinking print (3D), a
    /// clear bell (replay) or a dull clank (nothing to replay) at the lantern. Runtime only; the art line replaces it
    /// through <see cref="FootprintSystem.Presenter"/>.
    /// </summary>
    public sealed class GreyboxFootprintPresenter : MonoBehaviour, IFootprintPresenter, IFootprintPresenterStats
    {
        public const string TrailPrefix = "Trail_", PrintPrefix = "Print_";
        public const float ShallowAlpha = 0.32f, SunkAlpha = 0.88f, SinkSeconds = 0.15f;
        const float Length = 0.30f, Width = 0.13f, Lift = 0.004f;
        const int SampleRate = 44100;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color PrintColor = new Color(0.173f, 0.145f, 0.275f); // Navy-violet #2C2546 (ArtBible ch6 §2)

        sealed class Print
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Sink = -1f; // seconds into the sink animation; −1 = idle
            public bool Sunk;
        }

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

        /// <summary>Prints sunk / bells rung so far (tests).</summary>
        public int SinkCount { get; private set; }
        public int BellCount { get; private set; }
        public int ClankCount { get; private set; }

        public void Init(Material material)
        {
            m_Foot = BuildFootTexture();
            if (material != null)
            {
                m_Material = new Material(material) { name = material.name + " (prints)" };
                if (m_Material.HasProperty("_BaseMap")) m_Material.SetTexture("_BaseMap", m_Foot);
                m_Material.mainTexture = m_Foot;
            }
            m_Quad = BuildQuad();
            m_Block = new MaterialPropertyBlock();

            m_CrunchClips = new[] { SynthCrunch(new System.Random(6601)), SynthCrunch(new System.Random(6602)), SynthCrunch(new System.Random(6603)) };
            m_BellClip = SynthBell(clear: true);
            m_ClankClip = SynthBell(clear: false);
            m_Crunch = new AudioSource[3];
            for (int i = 0; i < m_Crunch.Length; i++) m_Crunch[i] = NewSource($"Crunch_{i}", 2f, 18f);
            m_Bell = NewSource("Bell", 4f, 40f);
        }

        AudioSource NewSource(string name, float min, float max)
        {
            var go = new GameObject(name);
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

        /// <summary>The drawn prints of a trail (tests): count, and how many are sunk.</summary>
        public int PrintCount(string trailId) => m_Prints.TryGetValue(trailId, out List<Print> list) ? list.Count : 0;
        public int SunkPrints(string trailId)
        {
            int n = 0;
            if (m_Prints.TryGetValue(trailId, out List<Print> list)) foreach (Print p in list) if (p.Sunk) n++;
            return n;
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
            while (list.Count > index) // a moved / replaced last print: redraw from there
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
                Apply(p, Mathf.Lerp(ShallowAlpha, SunkAlpha, t), Mathf.Lerp(1.18f, 1f, t));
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
            go.AddComponent<MeshFilter>().sharedMesh = m_Quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var print = new Print { Transform = go.transform, Renderer = renderer, Sunk = mark.Sunk };
            go.transform.localScale = new Vector3(mark.Left ? -1f : 1f, 1f, 1f); // left foot = mirrored right
            Apply(print, mark.Sunk ? SunkAlpha : ShallowAlpha, 1f);
            return print;
        }

        void Apply(Print p, float alpha, float scale)
        {
            Color c = PrintColor;
            c.a = alpha;
            m_Block.SetColor(BaseColorId, c);
            p.Renderer.SetPropertyBlock(m_Block);
            float sx = Mathf.Sign(p.Transform.localScale.x);
            p.Transform.localScale = new Vector3(sx * scale, 1f, scale);
        }

        /// <summary>A flat quad (XZ, facing +Y) of one print, heel at −Z, toes at +Z.</summary>
        static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "FootprintQuad" };
            float w = Width * 0.5f, l = Length * 0.5f;
            mesh.vertices = new[] { new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0f, l) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A right foot (white, shape in alpha): heel, sole (ball offset outward) and five toes.</summary>
        static Texture2D BuildFootTexture()
        {
            const int w = 32, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "FootprintMask", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float a = Mathf.Max(Blob(u, v, 0.48f, 0.15f, 0.30f, 0.13f),       // heel
                          Mathf.Max(Blob(u, v, 0.52f, 0.40f, 0.30f, 0.20f),       // arch / sole
                          Blob(u, v, 0.56f, 0.62f, 0.40f, 0.14f)));               // ball
                float[] toeX = { 0.36f, 0.50f, 0.62f, 0.73f, 0.82f };
                float[] toeY = { 0.84f, 0.87f, 0.85f, 0.81f, 0.76f };
                float[] toeR = { 0.11f, 0.08f, 0.07f, 0.06f, 0.055f };
                for (int t = 0; t < 5; t++) a = Mathf.Max(a, Blob(u, v, toeX[t], toeY[t], toeR[t], toeR[t] * w / h * 1.1f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Soft-edged ellipse at (cx, cy) with half axes (rx, ry) in uv.</summary>
        static float Blob(float u, float v, float cx, float cy, float rx, float ry)
        {
            float dx = (u - cx) / rx, dy = (v - cy) / ry;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((1f - d) * 6f);
        }

        // ---------------------------------------------------------------- synthesis (placeholders)

        /// <summary>Snow crunch: 0.16 s of crackling noise (sparse grains over a soft hiss), quick decay.</summary>
        static AudioClip SynthCrunch(System.Random rng)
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
                lp += (noise - lp) * 0.35f; // soften the hiss
                data[i] = (lp * 0.45f + grain * 0.5f) * env * 0.6f;
            }
            AudioClip clip = AudioClip.Create("FootprintCrunch", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Clear: a small temple bell (inharmonic partials, 2.4 s ring). Dull: a short low clank (0.35 s).</summary>
        static AudioClip SynthBell(bool clear)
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
                float attack = Mathf.Clamp01(t / 0.003f);
                float s = 0f;
                for (int k = 0; k < ratios.Length; k++)
                    s += gains[k] * Mathf.Exp(-decays[k] * t) * Mathf.Sin(2f * Mathf.PI * f0 * ratios[k] * t);
                data[i] = s * attack * 0.7f;
            }
            AudioClip clip = AudioClip.Create(clear ? "FootprintBell" : "FootprintClank", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
