// Appended only in an isolated player build. All costs are nested CPU intervals.
// Keep the observed delta at Update N and the work on frame N separate in the file.
namespace NullSpace
{
    internal static class Newton23
    {
        internal enum Stage { Arrival, Clock, Hall, Preview, PreviewSubmit, Probe, Mirror, Link, Lookup }
        struct Row
        {
            internal int frame;
            internal string phase;
            internal float delta;
            internal bool focus;
        }
        const int Stages = 9, Max = 16000;
        static Row[] rows;
        static long[] ticks;
        static int[] calls;
        static int first, last;
        static bool Enabled;
        internal static bool Plate { get; private set; }
        internal static bool Study { get; private set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            Enabled = false;
            Plate = Study = false;
            first = last = -1;
            if (UnityEngine.Application.isEditor) return;
            var args = System.Environment.GetCommandLineArgs();
            int l = System.Array.IndexOf(args, "-level");
            if (l < 0 || l + 1 >= args.Length || args[l+1] != "Level_C5_Monument") return;
            Study = System.Array.IndexOf(args, "-v23Study") >= 0;
            Plate = System.Array.IndexOf(args, "-v23Plate") >= 0;
            Enabled = System.Array.IndexOf(args, "-v23Trace") >= 0;
            if (!Enabled) return;
            rows = new Row[Max];
            ticks = new long[Max * Stages];
            calls = new int[Max * Stages];
        }

        internal static long Start() => Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        internal static void Stop(Stage stage, long t)
        {
            if (!Enabled || first < 0) return;
            long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - t;
            int i = UnityEngine.Time.frameCount - first;
            if ((uint)i >= Max) return;
            int j = i * Stages + (int)stage;
            ticks[j] += elapsed;
            calls[j]++;
        }

        internal static void Sample(string phase)
        {
            if (!Enabled) return;
            int frame = UnityEngine.Time.frameCount;
            if (first < 0) first = frame;
            last = frame - first;
            if (last >= Max) return;
            rows[last] = new Row {
                frame = frame, phase = phase, delta = UnityEngine.Time.unscaledDeltaTime * 1000f,
                focus = UnityEngine.Application.isFocused
            };
        }

        internal static void Flush(string folder)
        {
            if (!Enabled) return;
            if (first < 0 || last >= Max) throw new System.InvalidOperationException("V23 frame buffer incomplete");
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            using (var f = new System.IO.StreamWriter(new System.IO.FileStream(System.IO.Path.Combine(folder, "v23.csv"),
                System.IO.FileMode.CreateNew, System.IO.FileAccess.Write)))
            {
                f.Write("frame,phase,deltaMs,focus,study");
                foreach (var s in System.Enum.GetNames(typeof(Stage))) f.Write("," + s + "N," + s + "Ms");
                f.WriteLine();
                for (int i = 0; i <= last; ++i)
                {
                    Row r = rows[i];
                    f.Write(r.frame + "," + r.phase + "," + r.delta.ToString("F5", culture) + "," + r.focus + "," + Study);
                    for (int j = i * Stages; j < (i+1) * Stages; ++j)
                        f.Write("," + calls[j] + "," + (ticks[j]*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("F5",culture));
                    f.WriteLine();
                }
            }
            Enabled = false;
        }
    }
}
