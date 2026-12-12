using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// V12 (00–02): reads a Profiler capture written by a Development player
    /// (<c>-profiler-enable -profiler-log-file x.raw</c>) and writes the call tree of every long frame as text, per thread,
    /// so a first-render stall can be split into scene activation, scripts, culling, shader / PSO creation and waits.
    /// Batch: <c>-executeMethod NullSpace.EditorTools.V12ProfileDump.DumpBatch -profileIn a.raw -profileOut a.txt [-minMs 40]</c>.
    /// </summary>
    public static class V12ProfileDump
    {
        public static void DumpBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name, string fallback = null)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            string input = Arg("-profileIn");
            string output = Arg("-profileOut", Path.ChangeExtension(input, ".txt"));
            float minMs = float.Parse(Arg("-minMs", "40"), System.Globalization.CultureInfo.InvariantCulture);
            int code = 0;
            try { File.WriteAllText(output, Dump(input, minMs)); Debug.Log($"[V12ProfileDump] wrote {output}"); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            UnityEditor.EditorApplication.Exit(code);
        }

        public static string Dump(string path, float minMs)
        {
            if (!ProfilerDriver.LoadProfile(path, false)) throw new IOException("cannot load " + path);
            var sb = new StringBuilder();
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            sb.AppendLine($"# {path} frames {first}..{last} minMs={minMs}");
            var frameTimes = new List<(int frame, float ms)>();
            for (int f = first; f <= last; f++)
            {
                using var main = ProfilerDriver.GetHierarchyFrameDataView(f, 0,
                    HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                if (main == null || !main.valid) continue;
                frameTimes.Add((f, main.frameTimeMs));
            }
            sb.AppendLine("# frame times > minMs: " + string.Join(" ", frameTimes.Where(t => t.ms >= minMs).Select(t => $"{t.frame}:{t.ms:F1}")));
            foreach (var (f, ms) in frameTimes.Where(t => t.ms >= minMs))
            {
                sb.AppendLine();
                sb.AppendLine($"## frame {f} {ms:F1} ms");
                for (int thread = 0; thread < 64; thread++)
                {
                    using var raw = ProfilerDriver.GetRawFrameDataView(f, thread);
                    if (raw == null || !raw.valid) break;
                    string name = raw.threadName;
                    bool interesting = thread == 0 || name.Contains("Render") || name.Contains("Gfx") || name.Contains("Loading")
                                       || name.Contains("Job") || name.Contains("Worker") || name.Contains("Metal");
                    if (!interesting) continue;
                    using var view = ProfilerDriver.GetHierarchyFrameDataView(f, thread,
                        HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                    if (view == null || !view.valid) continue;
                    var lines = new StringBuilder();
                    Walk(view, view.GetRootItemID(), 0, lines, thread == 0 ? 1.5f : 3f);
                    if (lines.Length == 0) continue;
                    sb.AppendLine($"### thread {thread} {name} ({raw.threadGroupName})");
                    sb.Append(lines);
                }
            }
            return sb.ToString();
        }

        static void Walk(HierarchyFrameDataView view, int id, int depth, StringBuilder sb, float minItemMs)
        {
            var children = new List<int>();
            view.GetItemChildren(id, children);
            foreach (int child in children)
            {
                float total = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnTotalTime);
                if (total < minItemMs) continue;
                float self = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnSelfTime);
                int calls = (int)view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnCalls);
                sb.AppendLine($"{new string(' ', depth * 2)}{view.GetItemName(child)}  total={total:F1} self={self:F1} calls={calls}");
                if (depth < 14) Walk(view, child, depth + 1, sb, minItemMs);
            }
        }
    }
}
