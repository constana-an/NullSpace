using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 6 playtest 2026-12-07 (POND): "the wheel raised the float and I was at the door, but I could not tell the
    /// valve step had worked, so I went back to turn the wheel again". A pool float (<see cref="WaterSystem"/> adds this to
    /// every one) that comes to rest on its highest stop flashes a warm rim around its top edge, then keeps a soft glow
    /// while it stays up; the rim goes dark as soon as it moves off. Renderers only (no colliders), children of the float
    /// so they ride with it. A float that starts the level (or a snapshot restore) already up glows without the flash.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloatArrivalCue : MonoBehaviour
    {
        public const string RimName = "FloatArrivalRim";
        public const float FlashSeconds = 1.2f;
        /// <summary>Rim strip thickness / height (world metres).</summary>
        public const float StripWidth = 0.05f, StripHeight = 0.03f;

        static readonly Color Flash = new Color(2.2f, 1.55f, 0.85f);
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        MovingPlatform m_Platform;
        Transform m_Rim;
        Renderer[] m_Strips;
        Material m_Material;
        int m_TopStop = -1;
        bool m_WasUp, m_Primed;
        float m_FlashLeft;

        /// <summary>True while the float rests on its top stop (the rim is lit).</summary>
        public bool IsLit { get; private set; }
        /// <summary>True during the arrival flash.</summary>
        public bool IsFlashing => m_FlashLeft > 0f;
        /// <summary>Number of arrival flashes so far (tests).</summary>
        public int FlashCount { get; private set; }
        public Transform Rim => m_Rim;

        void Start()
        {
            m_Platform = GetComponent<MovingPlatform>();
            if (m_Platform == null || m_Platform.StopCount < 2) { enabled = false; return; }
            float best = float.NegativeInfinity;
            for (int i = 0; i < m_Platform.StopCount; i++)
            {
                float o = m_Platform.Motion.StopOffset(i);
                if (o > best) { best = o; m_TopStop = i; }
            }
            BuildRim();
        }

        void OnDestroy()
        {
            if (m_Material != null) Destroy(m_Material);
        }

        void BuildRim()
        {
            BoxCollider box = m_Platform.Box;
            if (box == null) return;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;
            m_Material = new Material(unlit) { name = "FloatArrivalRim (runtime)" };
            m_Material.SetColor(ColorId, NullSpacePalette.Peach);

            m_Rim = new GameObject(RimName).transform;
            m_Rim.SetParent(transform, false);
            Vector3 s = transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(s.x)), sy = Mathf.Max(1e-4f, Mathf.Abs(s.y)), sz = Mathf.Max(1e-4f, Mathf.Abs(s.z));
            Vector3 c = box.center, h = box.size * 0.5f;
            float w = StripWidth, ht = StripHeight;
            // Local units; the strips sit just outside the top edge so the deck's own mesh never hides them.
            float top = c.y + h.y + ht * 0.5f / sy - 0.01f / sy;
            float ox = h.x + w * 0.5f / sx, oz = h.z + w * 0.5f / sz;
            m_Strips = new[]
            {
                Strip("N", new Vector3(c.x, top, c.z + oz), new Vector3(box.size.x + 2f * w / sx, ht / sy, w / sz)),
                Strip("S", new Vector3(c.x, top, c.z - oz), new Vector3(box.size.x + 2f * w / sx, ht / sy, w / sz)),
                Strip("E", new Vector3(c.x + ox, top, c.z), new Vector3(w / sx, ht / sy, box.size.z)),
                Strip("W", new Vector3(c.x - ox, top, c.z), new Vector3(w / sx, ht / sy, box.size.z)),
            };
            SetVisible(false);
        }

        Renderer Strip(string side, Vector3 localPosition, Vector3 localScale)
        {
            var go = new GameObject(RimName + "_" + side);
            go.transform.SetParent(m_Rim, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m_Material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        void SetVisible(bool on)
        {
            if (m_Strips == null) return;
            foreach (Renderer r in m_Strips)
                if (r != null) r.enabled = on;
        }

        void Update()
        {
            if (m_Platform == null || m_TopStop < 0) return;
            bool up = !m_Platform.IsMoving && m_Platform.Motion.Target == m_TopStop;
            if (!m_Primed)
            {
                // The first frame's state is the level's (or a checkpoint's): no flash for a float that starts up.
                m_Primed = true;
                m_WasUp = up;
            }
            else if (up && !m_WasUp)
            {
                m_FlashLeft = FlashSeconds;
                FlashCount++;
            }
            else if (!up) m_FlashLeft = 0f;
            m_WasUp = up;
            IsLit = up;
            SetVisible(up);
            if (!up || m_Material == null) return;

            m_FlashLeft = Mathf.Max(0f, m_FlashLeft - Time.deltaTime);
            float u = m_FlashLeft / FlashSeconds;       // 1 → 0 over the flash
            float pulse = ComfortSettings.Rotation == RotationComfort.ReducedMotion ? u : u * (0.6f + 0.4f * Mathf.Cos(u * Mathf.PI * 4f));
            m_Material.SetColor(ColorId, Color.Lerp(NullSpacePalette.Peach, Flash, Mathf.Clamp01(pulse)));
        }
    }
}
