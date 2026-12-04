using System;
using System.IO;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Art_v2 levels whose self-joined films show their own room (Impossible_Spaces_v0.1 §3 #2, §6 Q4: the Penrose
    /// stairs are read through the film, layers deep enough not to see the end). Data: <see cref="Path"/>; levels not
    /// listed keep the default (self-joined links show the SYS-22 recursive shaft, e.g. 1-06 RECURSION).
    /// </summary>
    public static class ArtSameRoomFilms
    {
        public const string Path = "Assets/_Project/Data/Styles/ArtSameRoomFilms.json";

        [Serializable] class Entry { public string levelId; public int depth = 6; }
        [Serializable] class Table { public Entry[] levels = new Entry[0]; }

        public static bool TryGet(string levelId, out int depth)
        {
            depth = 0;
            if (string.IsNullOrEmpty(levelId) || !File.Exists(Path)) return false;
            Table table = JsonUtility.FromJson<Table>(File.ReadAllText(Path));
            foreach (Entry e in table?.levels ?? new Entry[0])
            {
                if (e == null || e.levelId != levelId) continue;
                if (e.depth < 1 || e.depth > 12) throw new InvalidDataException($"{Path}: level '{levelId}' depth {e.depth} is outside 1..12");
                depth = e.depth;
                return true;
            }
            return false;
        }
    }
}
