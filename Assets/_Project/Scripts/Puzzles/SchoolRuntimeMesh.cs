using NullSpace.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Shared lightweight runtime mesh / material / chime helpers for chapter 4's environmental gameplay cues and
    /// campus star boards. Renderers carry no colliders and clean up their own materials on destroy.
    /// </summary>
    internal static class SchoolRuntimeMesh
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static Mesh s_Cube;

        static Mesh Cube => s_Cube != null ? s_Cube : (s_Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"));

        public static Material CreateUnlitMaterial(Color initial)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.SetColor(BaseColorId, initial);
            return mat;
        }

        public static MeshRenderer AddBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat,
            Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return mr;
        }

        /// <summary>Builds a 4-strip glowing frame lying in a plane spanned by <paramref name="right"/> and <paramref name="up"/>.</summary>
        public static MeshRenderer[] AddFrame(Transform parent, string prefix, Vector3 center, Vector3 right, Vector3 up,
            Vector3 normal, float width, float height, float thickness, float depth, Material mat)
        {
            Quaternion rot = Quaternion.LookRotation(normal, up);
            float hw = width * 0.5f, hh = height * 0.5f, halfT = thickness * 0.5f;
            var specs = new[]
            {
                (center + up * (hh - halfT), new Vector3(width, thickness, depth)),
                (center - up * (hh - halfT), new Vector3(width, thickness, depth)),
                (center - right * (hw - halfT), new Vector3(thickness, height, depth)),
                (center + right * (hw - halfT), new Vector3(thickness, height, depth)),
            };
            var renderers = new MeshRenderer[specs.Length];
            for (int i = 0; i < specs.Length; i++)
                renderers[i] = AddBox(parent, $"{prefix}_{i}", specs[i].Item1, specs[i].Item2, mat, rot);
            return renderers;
        }

        public static void SetColor(MeshRenderer renderer, Color color, ref MaterialPropertyBlock block)
        {
            if (renderer == null) return;
            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
        }

        public static void SetColor(MeshRenderer[] renderers, Color color, ref MaterialPropertyBlock block)
        {
            if (renderers == null) return;
            foreach (MeshRenderer r in renderers) SetColor(r, color, ref block);
        }

        public static AudioSource AddChimeSource(Transform parent, float volume, float minDist = 3f, float maxDist = 28f)
        {
            var src = parent.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            AudioBus.Register(src, AudioBusId.Sfx, volume);
            return src;
        }

        public static AudioClip SynthBellTone(float freqHz, float harmonicHz, float seconds = 1.15f)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t / 0.014f) * Mathf.Exp(-3.4f * t);
                data[i] = env * (0.65f * Mathf.Sin(2f * Mathf.PI * freqHz * t)
                                 + 0.35f * Mathf.Sin(2f * Mathf.PI * harmonicHz * t));
            }
            var clip = AudioClip.Create($"SchoolCue_{freqHz:F0}", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
