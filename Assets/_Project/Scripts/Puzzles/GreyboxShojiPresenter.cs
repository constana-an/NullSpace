using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §7.4.2 greybox shoji look: the paper renderer (<c>Shoji_&lt;id&gt;_Paper</c>) swaps between a dark and a
    /// warm unlit material, a warm point light sits just in front of a lit panel, and each outline is drawn 1 mm in
    /// front of the paper: four dark bars for a door frame, one dark quad for a box. A discovered door's outline
    /// flashes Signal Red for a moment. Runtime only (no scene data).
    /// </summary>
    public sealed class GreyboxShojiPresenter : MonoBehaviour, IShojiPresenter, IShojiPresenterStats
    {
        const float InkLift = 0.045f; // in front of the wall face: the paper is ShojiProud (0.04) proud, ink just over it
        const float FlashSeconds = 0.8f;

        ShojiSystem m_System;
        Material m_Lit, m_Dark, m_InkMat, m_Flash;
        Mesh m_Quad;
        readonly Dictionary<string, List<GameObject>> m_Ink = new Dictionary<string, List<GameObject>>();
        readonly Dictionary<string, Light> m_Lights = new Dictionary<string, Light>();
        readonly Dictionary<string, float> m_FlashUntil = new Dictionary<string, float>();

        public int LitCount { get; private set; }
        public int OutlineUpdates { get; private set; }
        public int DiscoverFlashes { get; private set; }
        /// <summary>Ink objects currently drawn on a panel (tests).</summary>
        public int InkCount(string shojiId) => m_Ink.TryGetValue(shojiId, out List<GameObject> list) ? list.Count : 0;

        public void Init(ShojiSystem system, Material lit, Material dark, Material ink)
        {
            m_System = system;
            m_Lit = lit != null ? lit : Unlit(new Color(1f, 0.82f, 0.56f));
            m_Dark = dark != null ? dark : Unlit(Color.Lerp(NullSpacePalette.Ivory, NullSpacePalette.Navy, 0.35f));
            m_InkMat = ink != null ? ink : Unlit(new Color(0.16f, 0.12f, 0.2f));
            m_Flash = Unlit(NullSpacePalette.SignalRed);
            var temp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            m_Quad = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
        }

        static Material Unlit(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }

        Renderer Paper(string shojiId)
        {
            Transform panel = m_System != null ? m_System.PanelTransform(shojiId) : null;
            Transform paper = panel != null ? panel.Find($"Shoji_{shojiId}_Paper") : null;
            return paper != null ? paper.GetComponent<Renderer>() : null;
        }

        public void SetLit(string shojiId, bool lit)
        {
            Renderer paper = Paper(shojiId);
            if (paper != null) paper.sharedMaterial = lit ? m_Lit : m_Dark;
            if (lit) LitCount++;
            Transform panel = m_System != null ? m_System.PanelTransform(shojiId) : null;
            if (panel == null) return;
            if (!m_Lights.TryGetValue(shojiId, out Light light) || light == null)
            {
                var go = new GameObject($"Shoji_{shojiId}_Glow");
                go.transform.SetParent(panel, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.6f);
                light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.78f, 0.5f);
                light.range = 3.5f;
                light.intensity = 1.6f;
                light.shadows = LightShadows.None;
                m_Lights[shojiId] = light;
            }
            light.enabled = lit;
        }

        public void SetOutlines(string shojiId, IReadOnlyList<ShojiOutline> outlines)
        {
            OutlineUpdates++;
            if (!m_Ink.TryGetValue(shojiId, out List<GameObject> list)) m_Ink[shojiId] = list = new List<GameObject>();
            foreach (GameObject go in list) if (go != null) Destroy(go);
            list.Clear();
            Transform panel = m_System != null ? m_System.PanelTransform(shojiId) : null;
            if (panel == null || outlines == null) return;
            foreach (ShojiOutline o in outlines)
            {
                Material mat = m_FlashUntil.TryGetValue(o.TargetId ?? "", out float until) && Time.time < until ? m_Flash : m_InkMat;
                Rect r = o.Rect;
                if (o.Kind == ShojiOutlineKind.Box)
                {
                    list.Add(InkQuad(panel, $"Shoji_{shojiId}_Box_{o.TargetId}", r.center, r.size, mat));
                    continue;
                }
                float w = ShojiOutlineMath.MinThickness;
                if (r.width <= w * 2.01f || r.height <= w * 2.01f)
                {
                    list.Add(InkQuad(panel, $"Shoji_{shojiId}_Door_{o.TargetId}", r.center, r.size, mat));
                    continue;
                }
                list.Add(InkQuad(panel, $"Shoji_{shojiId}_Door_{o.TargetId}_L", new Vector2(r.xMin + w * 0.5f, r.center.y), new Vector2(w, r.height), mat));
                list.Add(InkQuad(panel, $"Shoji_{shojiId}_Door_{o.TargetId}_R", new Vector2(r.xMax - w * 0.5f, r.center.y), new Vector2(w, r.height), mat));
                list.Add(InkQuad(panel, $"Shoji_{shojiId}_Door_{o.TargetId}_T", new Vector2(r.center.x, r.yMax - w * 0.5f), new Vector2(r.width, w), mat));
                list.Add(InkQuad(panel, $"Shoji_{shojiId}_Door_{o.TargetId}_B", new Vector2(r.center.x, r.yMin + w * 0.5f), new Vector2(r.width, w), mat));
            }
        }

        GameObject InkQuad(Transform panel, string name, Vector2 center, Vector2 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(panel, false);
            go.transform.localPosition = new Vector3(center.x, center.y, -InkLift);
            // a Quad faces -Z: from inside the room (panel forward = into the wall) the viewer looks along +Z: face them
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = m_Quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        public void Discovered(string shojiId, string socketId)
        {
            DiscoverFlashes++;
            m_FlashUntil[socketId] = Time.time + FlashSeconds;
            if (m_System != null) SetOutlines(shojiId, m_System.Outlines(shojiId));
            StartCoroutine(Unflash(shojiId));
        }

        System.Collections.IEnumerator Unflash(string shojiId)
        {
            yield return new WaitForSeconds(FlashSeconds + 0.05f);
            if (m_System != null && m_System.IsLit(shojiId)) SetOutlines(shojiId, m_System.Outlines(shojiId));
        }

        void OnDestroy()
        {
            foreach (Material m in new[] { m_Flash }) if (m != null) Destroy(m);
        }
    }
}
