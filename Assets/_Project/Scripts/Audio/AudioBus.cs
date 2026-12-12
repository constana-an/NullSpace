using System;
using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Audio
{
    public enum AudioBusId
    {
        /// <summary>Room-tone wind and the like (governed by the Music setting, per the S8C contract).</summary>
        Ambient,
        /// <summary>The ambient drone layer (governed by the Music setting).</summary>
        Music,
        /// <summary>World and player feedback sounds (governed by the Effects setting).</summary>
        Sfx,
        /// <summary>Menu, slider and scanner sounds (governed by the Effects setting).</summary>
        Ui
    }

    /// <summary>
    /// S8C runtime replacement for an AudioMixer asset (SYS-06, contract §0: Unity has no API to author .mixer assets
    /// and this project does not hand-edit assets). Four buses; the audible volume of a registered source is
    /// baseVolume × master × group × duck, where the group is the linked or independent Ambience / Music settings and the Effects
    /// setting for Sfx/Ui. <see cref="Register"/> takes ownership of the source's volume: nobody else may write it;
    /// owners with per-frame dynamic levels (loops, wind) stay unregistered and multiply
    /// <see cref="Effective(AudioBusId)"/> into their own volume instead.
    ///
    /// The registry holds weak references and is purged on register / settings change / scene load, so scene
    /// switches never leak. Setting changes are applied to every registered source immediately.
    /// </summary>
    public static class AudioBus
    {
        sealed class Entry
        {
            public WeakReference<AudioSource> Source;
            public AudioBusId Bus;
            public float BaseVolume;
        }

        static readonly List<Entry> s_Entries = new List<Entry>();
        static readonly float[] s_Duck = { 1f, 1f, 1f, 1f };
        static bool s_Subscribed;

        /// <summary>master × group(bus) × duck(bus), each 0..1.</summary>
        public static float Effective(AudioBusId bus)
        {
            float group = bus == AudioBusId.Sfx || bus == AudioBusId.Ui
                ? GameSettings.EffectsVolume
                : bus == AudioBusId.Ambient ? GameSettings.AmbientVolume : GameSettings.MusicVolume;
            return GameSettings.MasterVolume * group * s_Duck[(int)bus];
        }

        /// <summary>Multiplies the bus down (0..1); the ending fade uses it. Temporary, cleared by <see cref="ResetDucks"/>.</summary>
        public static void SetDuck(AudioBusId bus, float factor01)
        {
            s_Duck[(int)bus] = Mathf.Clamp01(factor01);
            Apply(bus);
        }

        public static void ResetDucks()
        {
            for (int i = 0; i < s_Duck.Length; i++) s_Duck[i] = 1f;
            ApplyAll();
        }

        /// <summary>
        /// AudioBus now owns <paramref name="source"/>.volume: it is set to baseVolume × <see cref="Effective"/>
        /// immediately and re-written whenever the matching settings or duck change. Registering again moves the
        /// source to a different bus / base volume (loop gains use this every frame).
        /// </summary>
        public static void Register(AudioSource source, AudioBusId bus, float baseVolume)
        {
            if (source == null) return;
            EnsureSubscribed();
            Entry entry = Find(source);
            if (entry == null)
            {
                PurgeDead();
                entry = new Entry { Source = new WeakReference<AudioSource>(source) };
                s_Entries.Add(entry);
            }
            entry.Bus = bus;
            entry.BaseVolume = baseVolume;
            source.volume = baseVolume * Effective(bus);
        }

        public static void Unregister(AudioSource source)
        {
            for (int i = s_Entries.Count - 1; i >= 0; i--)
            {
                if (s_Entries[i].Source.TryGetTarget(out AudioSource target) && ReferenceEquals(target, source))
                    s_Entries.RemoveAt(i);
            }
        }

        /// <summary>The base volume a source was registered with (tests).</summary>
        public static float BaseVolume(AudioSource source)
        {
            Entry entry = Find(source);
            return entry?.BaseVolume ?? 1f;
        }

        static Entry Find(AudioSource source)
        {
            foreach (Entry entry in s_Entries)
                if (entry.Source.TryGetTarget(out AudioSource target) && ReferenceEquals(target, source))
                    return entry;
            return null;
        }

        static void PurgeDead()
        {
            for (int i = s_Entries.Count - 1; i >= 0; i--)
                if (!s_Entries[i].Source.TryGetTarget(out _))
                    s_Entries.RemoveAt(i);
        }

        static void Apply(AudioBusId bus)
        {
            foreach (Entry entry in s_Entries)
                if (entry.Bus == bus && entry.Source.TryGetTarget(out AudioSource source) && source != null)
                    source.volume = entry.BaseVolume * Effective(bus);
        }

        static void ApplyAll()
        {
            PurgeDead();
            foreach (Entry entry in s_Entries)
                if (entry.Source.TryGetTarget(out AudioSource source) && source != null)
                    source.volume = entry.BaseVolume * Effective(entry.Bus);
        }

        static void EnsureSubscribed()
        {
            if (s_Subscribed) return;
            s_Subscribed = true;
            // Named static handlers, unsubscribe-then-subscribe: never doubled, even without a domain reload.
            GameSettings.Changed -= ApplyAll;
            GameSettings.Changed += ApplyAll;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => PurgeDead();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Entries.Clear();
            for (int i = 0; i < s_Duck.Length; i++) s_Duck[i] = 1f;
            // Without a domain reload the static events keep their delegates: drop ours (GameSettings resets its own
            // event state separately; removing an absent handler is a no-op). Re-subscribed on the next Register.
            GameSettings.Changed -= ApplyAll;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            s_Subscribed = false;
        }
    }
}
