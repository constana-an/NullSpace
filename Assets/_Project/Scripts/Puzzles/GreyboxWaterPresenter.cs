using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §9.7 greybox water: drives the parts the generator built under <c>Pool_&lt;id&gt;</c> (<c>_Deep</c> dark body,
    /// <c>_Surface</c> a tinted sheet that bobs and shows moving ripple strips, <c>_Mirror</c> a planar mirror shown only
    /// while calm; the <c>_Line</c> band on the walls is static), <c>PoolInlet_&lt;id&gt;</c> (<c>_Lever</c>, <c>_Stream</c>) and
    /// <c>PoolValve_&lt;id&gt;</c> (<c>_Wheel</c> turns with the water). Runtime only, no colliders, no gameplay state.
    /// </summary>
    public sealed class GreyboxWaterPresenter : MonoBehaviour, IWaterPresenter, IWaterLooks
    {
        sealed class PoolParts
        {
            public Transform Deep, Surface, Mirror, Ripples;
            public readonly List<Transform> Strips = new List<Transform>();
            public float Width, Length;
        }

        sealed class InletParts
        {
            public Transform Lever, Stream;
            public float SpoutY;
        }

        readonly Dictionary<string, PoolParts> m_Pools = new Dictionary<string, PoolParts>();
        readonly Dictionary<string, InletParts> m_Inlets = new Dictionary<string, InletParts>();
        readonly Dictionary<string, Transform> m_Wheels = new Dictionary<string, Transform>();

        /// <summary>Tests: the mirror is showing.</summary>
        public bool MirrorOn(string poolId) => Pool(poolId).Mirror is Transform m && m != null && m.gameObject.activeSelf;
        public bool RipplesOn(string poolId) => Pool(poolId).Ripples is Transform r && r != null && r.gameObject.activeSelf;
        /// <summary>Tests: height of the drawn surface above the pool bottom (−1 = dry).</summary>
        public float SurfaceHeight(string poolId) =>
            Pool(poolId).Surface is Transform s && s != null && s.gameObject.activeSelf ? s.localPosition.y : -1f;

        static Transform Named(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        PoolParts Pool(string id)
        {
            if (m_Pools.TryGetValue(id, out PoolParts parts)) return parts;
            parts = new PoolParts();
            string p = "Pool_" + id;
            Transform root = Named(p);
            if (root != null)
            {
                parts.Deep = root.Find(p + "_Deep");
                parts.Surface = root.Find(p + "_Surface");
                parts.Mirror = root.Find(p + "_Mirror");
                parts.Ripples = root.Find(p + "_Ripples");
                if (parts.Surface != null)
                {
                    parts.Width = parts.Surface.localScale.x;
                    parts.Length = parts.Surface.localScale.z;
                }
                if (parts.Ripples != null)
                    foreach (Transform strip in parts.Ripples) parts.Strips.Add(strip);
            }
            m_Pools[id] = parts;
            return parts;
        }

        public void SetPool(string poolId, float level, float fullLevel, bool rippling, bool calm)
        {
            PoolParts p = Pool(poolId);
            if (p.Surface == null) return;
            bool wet = level > 0.005f;
            Show(p.Surface, wet);
            Show(p.Deep, wet);
            Show(p.Ripples, wet && rippling);
            Show(p.Mirror, wet && calm);
            if (!wet) return;
            p.Surface.localPosition = new Vector3(0f, level, 0f);
            p.Deep.localScale = new Vector3(p.Deep.localScale.x, Mathf.Max(0.002f, level - 0.03f), p.Deep.localScale.z);
            p.Deep.localPosition = new Vector3(0f, p.Deep.localScale.y * 0.5f, 0f);
            if (p.Mirror != null) p.Mirror.localPosition = new Vector3(0f, level + 0.004f, 0f);
            if (p.Ripples == null || !rippling) return;
            p.Ripples.localPosition = new Vector3(0f, level + 0.008f, 0f);
            for (int i = 0; i < p.Strips.Count; i++)
            {
                float phase = Mathf.Repeat(Time.time * 0.12f + (float)i / p.Strips.Count, 1f);
                float width = Mathf.Sin(phase * Mathf.PI);
                p.Strips[i].localPosition = new Vector3(0.25f * Mathf.Sin(i * 2.1f + Time.time), 0f, (phase - 0.5f) * p.Length * 0.96f);
                p.Strips[i].localScale = new Vector3(p.Width * 0.85f * Mathf.Max(0.05f, width), 0.004f, 0.05f);
            }
        }

        public void SetInlet(string inletId, bool open, float level)
        {
            if (!m_Inlets.TryGetValue(inletId, out InletParts parts))
            {
                parts = new InletParts();
                string p = "PoolInlet_" + inletId;
                Transform root = Named(p);
                if (root != null) parts.Lever = root.Find(p + "_Lever");
                Transform spout = Named(p + "_Spout");
                if (spout != null)
                {
                    parts.Stream = spout.Find(p + "_Stream");
                    parts.SpoutY = spout.localPosition.y;
                }
                m_Inlets[inletId] = parts;
            }
            if (parts.Lever != null) parts.Lever.localRotation = Quaternion.Euler(0f, 0f, open ? 90f : 0f);
            if (parts.Stream == null) return;
            Show(parts.Stream, open);
            float bottom = PoolBottom(inletId) + level;
            float drop = Mathf.Max(0.05f, parts.SpoutY - bottom);
            Vector3 scale = parts.Stream.localScale;
            parts.Stream.localScale = new Vector3(scale.x, drop, scale.z);
            parts.Stream.localPosition = new Vector3(0f, -drop * 0.5f, 0f);
        }

        readonly Dictionary<string, float> m_Bottoms = new Dictionary<string, float>();

        /// <summary>Room-local height of the bottom of the pool this inlet feeds.</summary>
        float PoolBottom(string inletId)
        {
            if (m_Bottoms.TryGetValue(inletId, out float bottom)) return bottom;
            var graph = GetComponent<WaterSystem>() != null ? GetComponent<WaterSystem>().Graph : null;
            (Rooms.RoomLayout room, Rooms.PoolInletLayout inlet) = graph?.Layout != null ? graph.Layout.FindPoolInlet(inletId) : (null, null);
            bottom = inlet != null ? room.pools.Find(p => p.id == inlet.pool).center.y : 0f;
            m_Bottoms[inletId] = bottom;
            return bottom;
        }

        public void SetValve(string valveId, float progress)
        {
            if (!m_Wheels.TryGetValue(valveId, out Transform wheel))
            {
                Transform root = Named("PoolValve_" + valveId);
                wheel = root != null ? root.Find($"PoolValve_{valveId}_Wheel") : null;
                m_Wheels[valveId] = wheel;
            }
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, progress * 360f);
        }

        static void Show(Transform part, bool on)
        {
            if (part != null && part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }
    }
}
