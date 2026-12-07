using System.Collections.Generic;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1 warm-lit shoji (Ch6 P2 §7.4.2, replaces <see cref="GreyboxShojiPresenter"/> through
    /// <see cref="IShojiPresenter"/> only). The panel's paper renderer (<c>Shoji_&lt;id&gt;_Paper</c>) gets an instance of
    /// <c>SHD_SnowInn_ShojiPaper</c>: lighting fades the paper to a glowing amber (0.45 s) with a hotspot toward the lantern
    /// on its stand; each <see cref="ShojiOutline"/> is drawn in the paper as a soft silhouette whose blur grows and
    /// darkness falls with <see cref="ShojiOutline.Distance"/>; a discovered door's outline flashes red. A warm point light
    /// in front of a lit panel spills on the room. Runtime only; added by the SnowInn style to the <c>Shoji</c> object.
    /// <para>C6-MECH (review 2-6, "you cannot tell which paper door can be lit"): while the player carries the lantern,
    /// every unlit panel's <c>ShojiCueRim</c> (the bead inside the C6-MECH frame, an unlit renderer) warms from dark wood
    /// to a faint breathing amber as the lantern comes within <see cref="CueFar"/> m of the paper (full at
    /// <see cref="CueNear"/> m). It reads the shoji state only (Carrying / IsLit / the carried lantern's position).</para>
    /// </summary>
    public sealed class SnowInnShojiPresenter : MonoBehaviour, IShojiPresenter, IShojiPresenterStats
    {
        public const float FadeSeconds = 0.45f, FlashSeconds = 0.8f, MaxOutlines = 8;
        static readonly int LitId = Shader.PropertyToID("_Lit"), HotId = Shader.PropertyToID("_Hot"),
            CountId = Shader.PropertyToID("_Count"), RectsId = Shader.PropertyToID("_Rects"), InfoId = Shader.PropertyToID("_Info");

        public Material PaperMaterial;

        /// <summary>Lantern-to-paper distance (m) where the cue rim starts to warm / is fully warm.</summary>
        public const float CueFar = 4.2f, CueNear = 1.6f, CueFadeSeconds = 0.35f;
        public const string CueRimName = "ShojiCueRim";
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color CueIdle = new Color(0.227f, 0.165f, 0.141f), CueWarm = new Color(1.25f, 0.78f, 0.42f);

        sealed class Panel
        {
            public Renderer Paper;
            public Transform Transform;
            public Light Glow;
            public float Lit, Target;
            public readonly List<ShojiOutline> Outlines = new List<ShojiOutline>();
            public readonly Vector4[] Rects = new Vector4[8], Info = new Vector4[8];
            public Renderer[] Cue;
            public float CueLevel;
            public float Width;
        }

        ShojiSystem m_System;
        MaterialPropertyBlock m_Block;
        readonly Dictionary<string, Panel> m_Panels = new Dictionary<string, Panel>();
        readonly Dictionary<string, float> m_FlashUntil = new Dictionary<string, float>();

        /// <summary>Outlines currently drawn on a panel (tests / probes).</summary>
        public int InkCount(string shojiId) => m_Panels.TryGetValue(shojiId, out Panel p) && p.Target > 0.5f ? p.Outlines.Count : 0;

        /// <summary>The cue rim's warmth 0..1 on a panel (tests / probes; 0 when the panel has no C6-MECH frame).</summary>
        public float CueLevel(string shojiId) => m_Panels.TryGetValue(shojiId, out Panel p) && p.Cue != null && p.Cue.Length > 0 ? p.CueLevel : 0f;

        void Awake()
        {
            m_System = GetComponent<ShojiSystem>();
            if (m_System != null && m_System.Presenter == null) m_System.Presenter = this;
            m_Block = new MaterialPropertyBlock();
        }

        Panel PanelOf(string shojiId)
        {
            if (m_Panels.TryGetValue(shojiId, out Panel p) && p.Transform != null) return p;
            Transform t = m_System != null ? m_System.PanelTransform(shojiId) : null;
            if (t == null) return null;
            p = new Panel { Transform = t };
            var cue = new List<Renderer>();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                if (r.name == CueRimName) cue.Add(r);
            p.Cue = cue.ToArray();
            ShojiPanel view = t.GetComponent<ShojiPanel>();
            p.Width = view != null ? view.Width : 3f;
            Transform paper = t.Find($"Shoji_{shojiId}_Paper");
            p.Paper = paper != null ? paper.GetComponent<Renderer>() : null;
            if (p.Paper != null && PaperMaterial != null) p.Paper.sharedMaterial = PaperMaterial;
            var go = new GameObject($"Shoji_{shojiId}_Glow");
            go.transform.SetParent(t, false);
            go.transform.localPosition = new Vector3(0f, -0.2f, -0.7f);
            p.Glow = go.AddComponent<Light>();
            p.Glow.type = LightType.Point;
            p.Glow.color = new Color(1f, 0.70f, 0.42f);
            p.Glow.range = 4.5f;
            p.Glow.intensity = 0f;
            p.Glow.shadows = LightShadows.None;
            p.Glow.enabled = false;
            m_Panels[shojiId] = p;
            return p;
        }

        public void SetLit(string shojiId, bool lit)
        {
            Panel p = PanelOf(shojiId);
            if (p == null) return;
            p.Target = lit ? 1f : 0f;
            if (!lit) p.Outlines.Clear();
            Push(shojiId, p);
        }

        public void SetOutlines(string shojiId, IReadOnlyList<ShojiOutline> outlines)
        {
            Panel p = PanelOf(shojiId);
            if (p == null) return;
            p.Outlines.Clear();
            if (outlines != null) p.Outlines.AddRange(outlines);
            Push(shojiId, p);
        }

        public int DiscoverFlashes { get; private set; }

        public void Discovered(string shojiId, string socketId)
        {
            DiscoverFlashes++;
            m_FlashUntil[socketId ?? ""] = Time.time + FlashSeconds;
        }

        void Update()
        {
            UpdateCue();
            foreach (KeyValuePair<string, Panel> kv in m_Panels)
            {
                Panel p = kv.Value;
                if (p.Transform == null) continue;
                bool flashing = false;
                foreach (ShojiOutline o in p.Outlines)
                    if (m_FlashUntil.TryGetValue(o.TargetId ?? "", out float until) && Time.time < until + 0.1f) flashing = true;
                if (Mathf.Approximately(p.Lit, p.Target) && !flashing) continue;
                p.Lit = Mathf.MoveTowards(p.Lit, p.Target, Time.deltaTime / FadeSeconds);
                Push(kv.Key, p);
            }
        }

        void Push(string shojiId, Panel p)
        {
            if (p.Paper == null) return;
            int n = Mathf.Min(p.Outlines.Count, 8);
            for (int i = 0; i < 8; i++)
            {
                if (i >= n) { p.Rects[i] = Vector4.zero; p.Info[i] = Vector4.zero; continue; }
                ShojiOutline o = p.Outlines[i];
                float d = Mathf.Max(0f, o.Distance);
                bool door = o.Kind == ShojiOutlineKind.Door;
                // lead r2: a door must read as a frame from 5 m even at the farthest - the blur stays well under the
                // 0.18 m ring and the darkness never drops below 0.8; distance still grades it (near = crisp and black)
                float t = Mathf.Clamp01(d / 4f);
                float blur = door ? Mathf.Lerp(0.005f, 0.035f, t) : Mathf.Lerp(0.008f, 0.06f, t);
                float dark = Mathf.Lerp(1f, door ? 0.82f : 0.78f, t);
                float flash = 0f;
                if (m_FlashUntil.TryGetValue(o.TargetId ?? "", out float until) && Time.time < until)
                    flash = Mathf.PingPong((until - Time.time) * 5f, 1f);
                p.Rects[i] = new Vector4(o.Rect.xMin, o.Rect.yMin, o.Rect.xMax, o.Rect.yMax);
                p.Info[i] = new Vector4(o.Kind == ShojiOutlineKind.Door ? 1f : 0f, blur, dark, flash);
            }
            p.Paper.GetPropertyBlock(m_Block);
            m_Block.SetFloat(LitId, p.Lit);
            m_Block.SetFloat(CountId, n);
            m_Block.SetVectorArray(RectsId, p.Rects);
            m_Block.SetVectorArray(InfoId, p.Info);
            m_Block.SetVector(HotId, Hotspot(p));
            p.Paper.SetPropertyBlock(m_Block);
            if (p.Glow != null)
            {
                p.Glow.enabled = p.Lit > 0.01f;
                p.Glow.intensity = 1.8f * p.Lit;
            }
        }

        MaterialPropertyBlock m_CueBlock;

        void UpdateCue()
        {
            if (m_System == null) return;
            string carried = m_System.Carried;
            Vector3 lamp = Vector3.zero;
            bool carrying = carried != null;
            if (carrying)
            {
                ShojiLamp view = m_System.LampView(carried);
                if (view != null) lamp = view.transform.position;
                else if (Camera.main != null) lamp = Camera.main.transform.position;
                else carrying = false;
            }
            foreach (string id in m_System.PanelIds)
            {
                Panel p = PanelOf(id);
                if (p == null || p.Cue == null || p.Cue.Length == 0) continue;
                float target = 0f;
                if (carrying && !m_System.IsLit(id))
                {
                    Vector3 local = p.Transform.InverseTransformPoint(lamp);
                    float dx = Mathf.Max(0f, Mathf.Abs(local.x) - p.Width * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + local.z * local.z);
                    target = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CueNear, CueFar, d));
                }
                if (p.CueLevel <= 0f && target <= 0f) continue;   // idle: the material colour is already dark wood
                p.CueLevel = Mathf.MoveTowards(p.CueLevel, target, Time.deltaTime / CueFadeSeconds);
                float breathe = 0.82f + 0.18f * Mathf.Sin(Time.time * 3.1f);
                Color c = Color.Lerp(CueIdle, CueWarm, p.CueLevel * (p.CueLevel > 0f ? breathe : 1f));
                m_CueBlock ??= new MaterialPropertyBlock();
                foreach (Renderer r in p.Cue)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(m_CueBlock);
                    m_CueBlock.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(m_CueBlock);
                }
            }
        }

        /// <summary>The paper's brightest point: toward the nearest occupied stand, projected onto the paper.</summary>
        Vector4 Hotspot(Panel p)
        {
            Vector3 best = p.Transform.position - p.Transform.up * 0.6f;
            float bestD = float.MaxValue;
            foreach (LampSocket s in FindObjectsByType<LampSocket>(FindObjectsSortMode.None))
            {
                if (s == null || m_System == null || m_System.LampOn(s.Id) == null) continue;
                float d = Vector3.Distance(s.transform.position, p.Transform.position);
                if (d < bestD && d < 5f) { bestD = d; best = s.transform.position + Vector3.up * 0.4f; }
            }
            Vector3 local = p.Transform.InverseTransformPoint(best);
            Vector3 s3 = p.Transform.lossyScale;
            return new Vector4(local.x * s3.x, local.y * s3.y, 2.4f, 0f);
        }
    }
}
