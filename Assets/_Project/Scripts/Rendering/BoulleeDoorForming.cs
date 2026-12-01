using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user batch 2 item 3, study D02_FS1_real): S1's first door forming.
    /// When the figure becomes real, a light line runs along the freshly aligned outline (up the left jamb and across
    /// the lintel), then a thin line of real stone-joint shadow settles on the lintel and both jambs and stays while the
    /// door is real. Built at Start on the wall's room-side face from the socket pose; quads only (no colliders, no shadows). Reads <see cref="AnamorphFigure.IsReal"/> only. Only on
    /// this one door. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class BoulleeDoorForming : MonoBehaviour
    {
        static readonly int AmountId = Shader.PropertyToID("_Amount");
        public const float RunSeconds = 0.9f, LineFade = 0.6f, ShadowStart = 0.6f, ShadowFade = 0.7f;
        const int Segments = 24;

        [SerializeField] AnamorphFigure figure;
        [SerializeField] Transform socket;
        [SerializeField] Material line, shadow;
        [SerializeField] float width = 2.2f, height = 2.2f, wallThickness = 0.25f;
        /// <summary>The line runs just outside the door frame; the joint shadows sit a little further out.</summary>
        public const float LineOut = 0.12f, JointOut = 0.2f;

        readonly List<Renderer> m_Line = new List<Renderer>();
        readonly List<Renderer> m_Shadow = new List<Renderer>();
        MaterialPropertyBlock m_Block;
        bool m_WasReal, m_ShadowSoundPlayed;
        float m_Since = -1f;

        /// <summary>0..1 shadow amount now (tests and shots).</summary>
        public float ShadowAmount { get; private set; }
        public bool Built => m_Line.Count > 0;

        public void Configure(AnamorphFigure fig, Transform doorSocket, Material lineMat, Material shadowMat)
        {
            figure = fig;
            socket = doorSocket;
            line = lineMat;
            shadow = shadowMat;
        }

        void Start()
        {
            if (figure == null || socket == null || line == null || shadow == null) return;
            Vector3 o = socket.position, up = socket.up, fw = socket.forward, rt = socket.right;
            // the room-side face of the wall (the socket sits on the wall's centre plane, forward out of the room)
            float d = -wallThickness / 2f;
            Vector3 face = o + fw * (d - 0.03f);
            float hw = width / 2f;
            // light line path: up the left jamb, across the lintel (just outside the opening's edge)
            float lo = LineOut;
            var path = new[] { face - rt * (hw + lo), face - rt * (hw + lo) + up * (height + lo), face + rt * (hw + lo) + up * (height + lo) };
            float total = (height + lo) + width + 2f * lo;
            for (int s = 0; s < Segments; s++)
            {
                float a = total * s / Segments, b = total * (s + 1) / Segments;
                m_Line.Add(Strip($"FormLine_{s}", At(path, a, height + lo), At(path, b, height + lo), fw, 0.07f, line));
            }
            // stone-joint shadows on the lintel and both jambs (inside the opening's edge)
            Vector3 f2 = o + fw * (d - 0.025f);
            float jo = JointOut;
            m_Shadow.Add(Strip("FormShadow_Lintel", f2 - rt * (hw + jo) + up * (height + jo), f2 + rt * (hw + jo) + up * (height + jo), fw, 0.09f, shadow));
            m_Shadow.Add(Strip("FormShadow_JambL", f2 - rt * (hw + jo), f2 - rt * (hw + jo) + up * (height + jo), fw, 0.09f, shadow));
            m_Shadow.Add(Strip("FormShadow_JambR", f2 + rt * (hw + jo), f2 + rt * (hw + jo) + up * (height + jo), fw, 0.09f, shadow));
            m_WasReal = figure.IsReal;
            Set(0f, m_WasReal ? 1f : 0f, -1f);
        }


        static Vector3 At(Vector3[] p, float t, float firstLen)
        {
            if (t <= firstLen) return Vector3.Lerp(p[0], p[1], t / firstLen);
            float rest = Vector3.Distance(p[1], p[2]);
            return Vector3.Lerp(p[1], p[2], Mathf.Clamp01((t - firstLen) / rest));
        }

        Renderer Strip(string name, Vector3 a, Vector3 b, Vector3 normal, float w, Material mat)
        {
            Vector3 along = b - a;
            Vector3 side = Vector3.Cross(normal, along.normalized) * (w / 2f);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new List<Vector3> { a - side, b - side, b + side, a + side });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            go.transform.SetParent(transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        void Update()
        {
            if (!Built) return;
            bool real = figure.IsReal;
            if (real && !m_WasReal) { m_Since = 0f; m_ShadowSoundPlayed = false; }
            if (!real) { m_Since = -1f; m_ShadowSoundPlayed = false; }
            m_WasReal = real;
            if (m_Since >= 0f) m_Since += Time.deltaTime;
            if (real && !m_ShadowSoundPlayed && m_Since >= ShadowStart && socket != null)
            {
                m_ShadowSoundPlayed = true;
                SoundPlayer.PlayAt(SoundId.MonumentStone, socket.position, 0.45f, 0.78f, AudioBusId.Sfx);
            }
            float head = m_Since < 0f ? -1f : m_Since / RunSeconds;
            float lineAll = m_Since < 0f ? 0f : 1f - Mathf.Clamp01((m_Since - RunSeconds) / LineFade);
            float sh = !real ? 0f : m_Since < 0f ? 1f : Mathf.Clamp01((m_Since - ShadowStart) / ShadowFade);
            Set(lineAll, sh, head);
        }

        void Set(float lineAll, float sh, float head)
        {
            m_Block ??= new MaterialPropertyBlock();
            for (int s = 0; s < m_Line.Count; s++)
            {
                float pos = (s + 0.5f) / m_Line.Count;
                float k = head < 0f || pos > head ? 0f : Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(1f - (head - pos) * 3f));
                float amount = k * lineAll;
                m_Block.SetFloat(AmountId, amount);
                m_Line[s].SetPropertyBlock(m_Block);
                m_Line[s].enabled = amount > 0.001f;
            }
            ShadowAmount = sh;
            m_Block.SetFloat(AmountId, sh);
            foreach (Renderer r in m_Shadow)
            {
                r.SetPropertyBlock(m_Block);
                r.enabled = sh > 0.001f;
            }
        }
    }
}
