using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.0.7 greybox look of moving platforms: a low procedural hum (3D, on the platform) while it moves, and the
    /// deck renderers pulsing Signal Red while it waits for something in its way. The renderers are the generator's
    /// (<c>Platform_&lt;id&gt;_Deck</c> etc.); colour goes through a property block, the shared material is untouched.
    /// </summary>
    public sealed class GreyboxPlatformPresenter : MonoBehaviour, IPlatformPresenter
    {
        const int SampleRate = 22050;
        static AudioClip s_Hum;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        sealed class Look
        {
            public MovingPlatform Platform;
            public Renderer[] Renderers;
            public Color[] Colors;
            public AudioSource Hum;
            public bool Blocked;
        }

        readonly Dictionary<string, Look> m_Looks = new Dictionary<string, Look>();
        MaterialPropertyBlock m_Block;

        /// <summary>Platforms waiting right now (tests).</summary>
        public int BlockedCount { get { int n = 0; foreach (Look l in m_Looks.Values) if (l.Blocked) n++; return n; } }
        public bool IsHumming(string id) => m_Looks.TryGetValue(id ?? "", out Look l) && l.Hum != null && l.Hum.isPlaying;

        public void Attach(MovingPlatform platform)
        {
            if (platform == null || m_Looks.ContainsKey(platform.Id)) return;
            Renderer[] renderers = platform.GetComponentsInChildren<Renderer>();
            var colors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                colors[i] = renderers[i].sharedMaterial != null && renderers[i].sharedMaterial.HasProperty(BaseColor)
                    ? renderers[i].sharedMaterial.GetColor(BaseColor) : Color.white;
            var hum = platform.gameObject.AddComponent<AudioSource>();
            hum.clip = HumClip();
            hum.loop = true;
            hum.playOnAwake = false;
            hum.spatialBlend = 1f;
            hum.minDistance = 2f;
            hum.maxDistance = 18f;
            hum.priority = ChamberEngine.DecorLoopPriority;
            AudioBus.Register(hum, AudioBusId.Sfx, 0.22f);
            m_Looks[platform.Id] = new Look { Platform = platform, Renderers = renderers, Colors = colors, Hum = hum };
        }

        void OnDestroy()
        {
            foreach (Look look in m_Looks.Values)
            {
                if (look.Hum != null) AudioBus.Unregister(look.Hum);
            }
            m_Looks.Clear();
        }

        public void SetMoving(string platformId, bool moving)
        {
            if (!m_Looks.TryGetValue(platformId ?? "", out Look look) || look.Hum == null) return;
            if (moving && !look.Hum.isPlaying) look.Hum.Play();
            else if (!moving && look.Hum.isPlaying) look.Hum.Stop();
        }

        public void SetBlocked(string platformId, bool blocked)
        {
            if (!m_Looks.TryGetValue(platformId ?? "", out Look look)) return;
            look.Blocked = blocked;
            if (look.Hum != null) look.Hum.pitch = blocked ? 0.7f : 1f;
            if (!blocked) Tint(look, 0f);
        }

        void Update()
        {
            foreach (Look look in m_Looks.Values)
            {
                if (look.Platform == null) continue;
                if (look.Blocked) Tint(look, 0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
                // A snap (Reset / Undo) never raises Arrived: stop the hum once it stands.
                if (look.Hum != null && look.Hum.isPlaying && !look.Platform.IsMoving) look.Hum.Stop();
            }
        }

        void Tint(Look look, float amount)
        {
            m_Block ??= new MaterialPropertyBlock();
            for (int i = 0; i < look.Renderers.Length; i++)
            {
                Renderer r = look.Renderers[i];
                if (r == null) continue;
                if (amount <= 0f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(BaseColor, Color.Lerp(look.Colors[i], NullSpacePalette.SignalRed, amount));
                r.SetPropertyBlock(m_Block);
            }
        }

        static AudioClip HumClip()
        {
            if (s_Hum != null) return s_Hum;
            int n = SampleRate; // 1 s loop: 55 Hz + 110 Hz with a slow beat, a little grit
            var data = new float[n];
            var rng = new System.Random(8);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 110f * t + 0.3f)
                          + 0.05f * (float)(rng.NextDouble() * 2 - 1);
                data[i] *= 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 2f * t);
            }
            s_Hum = AudioClip.Create("PlatformHum", n, 1, SampleRate, false);
            s_Hum.SetData(data, 0);
            return s_Hum;
        }
    }
}
