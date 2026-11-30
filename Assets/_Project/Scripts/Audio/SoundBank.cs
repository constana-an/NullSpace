using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>
    /// S8C runtime view of <see cref="SO_SoundBank"/> (contract §1): material ids resolve to Kenney CC0 clips with
    /// variant rotation that never repeats the same clip twice in a row. Read straight from the live ScriptableObject
    /// every call, so a missing asset (or a test clearing the bank) degrades to the synthesised fallback without
    /// throwing. <see cref="Pick"/> returns null for ids without clips — callers then use their own synthesis.
    /// </summary>
    public static class SoundBank
    {
        const string ResourcePath = "SO_SoundBank";

        static SO_SoundBank s_Bank;   // null = not loaded yet OR missing; re-attempted so a late-built asset is found
        static bool s_Loaded;
        static readonly int s_IdCount = System.Enum.GetValues(typeof(SoundId)).Length;
        static readonly int[] s_LastVariant = new int[s_IdCount];
        static readonly string[] s_LastPickedName = new string[s_IdCount];

        /// <summary>
        /// True when the id has at least one usable (non-null) clip; false = the caller's synthesised fallback plays
        /// (contract: behaviour is then the old synth sound).
        /// </summary>
        public static bool HasClips(SoundId id) => UsableCount(Entry(id)) > 0;

        /// <summary>
        /// A random usable variant of the id's clip set (null / missing references are skipped), never the same one
        /// twice in a row. Null when the bank has no usable clip — the caller's fallback then plays.
        /// </summary>
        public static AudioClip Pick(SoundId id)
        {
            SoundBankEntry entry = Entry(id);
            int usable = UsableCount(entry);
            if (usable == 0)
            {
                s_LastPickedName[(int)id] = null;
                return null;
            }
            int last = s_LastVariant[(int)id];
            bool lastUsable = last >= 0 && last < entry.clips.Count && entry.clips[last] != null;
            // Choose the n-th usable clip, skipping the last one when another usable clip exists.
            int choices = usable > 1 && lastUsable ? usable - 1 : usable;
            int n = Random.Range(0, choices);
            int index = -1;
            for (int i = 0; i < entry.clips.Count; i++)
            {
                if (entry.clips[i] == null || (choices < usable && i == last)) continue;
                if (n-- == 0) { index = i; break; }
            }
            s_LastVariant[(int)id] = index;
            AudioClip clip = entry.clips[index];
            s_LastPickedName[(int)id] = clip.name;
            return clip;
        }

        static int UsableCount(SoundBankEntry entry)
        {
            if (entry == null || entry.clips == null) return 0;
            int count = 0;
            foreach (AudioClip clip in entry.clips)
                if (clip != null) count++;
            return count;
        }

        /// <summary>The name of the variant <see cref="Pick"/> last chose for this id (tests); null before any pick.</summary>
        public static string LastPickedName(SoundId id) => s_LastPickedName[(int)id];

        static SoundBankEntry Entry(SoundId id)
        {
            EnsureLoaded();
            return s_Bank != null ? s_Bank.Find(id) : null;
        }

        /// <summary>
        /// Eagerly loads the bank and every clip once at startup, so the first <see cref="Pick"/> of an id never pays
        /// a synchronous clip load mid-frame. A no-op on later calls; harmless when the bank is missing.
        /// </summary>
        public static void Prewarm()
        {
            EnsureLoaded();
            if (s_Bank == null) return;
            foreach (SoundBankEntry entry in s_Bank.entries)
            {
                if (entry == null || entry.clips == null) continue;
                foreach (AudioClip clip in entry.clips)
                    if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
                        clip.LoadAudioData();
            }
        }

        static void EnsureLoaded()
        {
            if (s_Loaded) return;
            s_Bank = Resources.Load<SO_SoundBank>(ResourcePath);
            s_Loaded = true;
            if (s_Bank == null)
                Debug.LogWarning("[SoundBank] Resources/SO_SoundBank.asset not found; every sound uses its synth fallback.");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Bank = null;
            s_Loaded = false;
            for (int i = 0; i < s_LastVariant.Length; i++)
            {
                s_LastVariant[i] = -1;
                s_LastPickedName[i] = null;
            }
        }
    }
}
