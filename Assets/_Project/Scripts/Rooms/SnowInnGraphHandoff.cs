using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace NullSpace.Rooms
{
    // Overlap the Inn's validated data with the committed chapter load. Only the JSON
    // string crosses to the worker. All scene binding stays in RoomGraphManager.Awake.
    internal sealed class SnowInnGraphHandoff
    {
        internal const string Target = "Level_C6_SnowInn";
        static Task<SnowInnGraphHandoff> s_Pending;

        readonly string m_Json;
        internal readonly LevelLayout Layout;
        internal readonly RoomGraph Graph;
        internal readonly Dictionary<string, string> Names;

        SnowInnGraphHandoff(string json)
        {
            m_Json = json;
            Layout = LevelLayout.FromJson(json);
            Graph = RoomGraph.FromLayout(Layout);
            Names = DoorLabels.DisplayNames(Layout);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => s_Pending = null;

        internal static void Begin(AsyncOperation loading, TextAsset source)
        {
            if (source == null || loading == null || loading.isDone ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-noinnprep") >= 0) return;
            string json = source.text;
            var job = Task.Run(() => new SnowInnGraphHandoff(json));
            s_Pending = job;
            loading.completed += _ =>
            {
                if (s_Pending == job) s_Pending = null;
                if (job.IsFaulted) Debug.LogWarning($"[InnGraph] using normal load: {job.Exception.GetBaseException().Message}");
            };
        }

        internal static SnowInnGraphHandoff Take(string json)
        {
            var job = s_Pending;
            if (job == null) return null;
            s_Pending = null;
            // Never wait on the loading thread. A direct start, late job or changed
            // asset uses the usual validation path, and a reset gets a fresh graph.
            var prepared = job.Status == TaskStatus.RanToCompletion ? job.Result : null;
            if (prepared != null && (prepared.Layout.levelId != Target || prepared.m_Json != json)) prepared = null;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-frametimes") >= 0)
                Debug.Log($"[InnGraph] ready={prepared != null} status={job.Status}");
            return prepared;
        }
    }
}
