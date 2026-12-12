using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Ch4 §4.1 measurement: with <c>-cullprobe</c> on the command line (builds) or <see cref="Run"/> (Editor), stand
    /// the player at fixed viewpoints of the loaded level and, at each one, sample frames with room culling on and off
    /// (<see cref="RoomVisibility.Enabled"/>; levels without a table are measured "off" only). Logs one line per
    /// viewpoint and mode: frame time (avg / p95 / max), FrameTimingManager CPU main / GPU, render counters
    /// (batches, draw calls, SetPass, triangles — 0 when the player has no render stats), renderers Unity reports as
    /// visible to some camera, and enabled non-directional lights. Then times one reload of the scene and quits (build).
    /// Viewpoints: <c>-cullprobeRooms Room_A,Room_B</c>, else up to <see cref="DefaultViewpoints"/> rooms spread over
    /// the level. Read-only towards gameplay apart from teleporting the player (stasis) and the culling switch.
    /// </summary>
    public sealed class RoomCullProbe : MonoBehaviour
    {
        public const string Argument = "-cullprobe";
        public const int DefaultViewpoints = 8;
        public float settleSeconds = 0.6f;
        public int framesPerSample = 180;

        /// <summary>Lines logged so far (tests / Editor runs).</summary>
        public readonly List<string> Lines = new List<string>();
        public bool Done { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0) return;
            var go = new GameObject(nameof(RoomCullProbe));
            DontDestroyOnLoad(go);
            go.AddComponent<RoomCullProbe>().StartCoroutine(go.GetComponent<RoomCullProbe>().Run(quit: true));
        }

        /// <summary>Start a probe on a fresh object (Editor Play mode).</summary>
        public static RoomCullProbe Begin(int frames = 180)
        {
            var go = new GameObject(nameof(RoomCullProbe));
            DontDestroyOnLoad(go);
            var probe = go.AddComponent<RoomCullProbe>();
            probe.framesPerSample = frames;
            probe.StartCoroutine(probe.Run(quit: false));
            return probe;
        }

        void Log(string line)
        {
            Lines.Add(line);
            Debug.Log("[CullProbe] " + line);
        }

        public IEnumerator Run(bool quit)
        {
            yield return WaitRealtime(2.5f); // level load, LevelCommandLine switch, fade-in
            string level = SceneManager.GetActiveScene().name;
            var input = FindAnyObjectByType<PlayerInputController>();
            var graph = FindAnyObjectByType<RoomGraphManager>();
            var cull = FindAnyObjectByType<RoomVisibility>();
            if (input == null || graph == null)
            {
                Log($"level={level} no player / room graph");
                Done = true;
                if (quit) Application.Quit(1);
                yield break;
            }
            PlayerMotor motor = input.GetComponent<PlayerMotor>();
            PlayerCamera playerCamera = input.GetComponentInChildren<PlayerCamera>();
            Log($"start level={level} screen={Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount} " +
                $"target={Application.targetFrameRate} editor={Application.isEditor} dev={Debug.isDebugBuild} " +
                $"rooms={graph.Rooms.Count} renderers={FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length} " +
                $"lights={FindObjectsByType<Light>(FindObjectsSortMode.None).Length} table={(cull != null)}");

            var views = Viewpoints(graph).ToList();
            if (views.Count == 0)
            {
                Log("no matching viewpoints");
                Done = true;
                if (quit) Application.Quit(1);
                yield break;
            }
            var timings = new FrameTiming[1];
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

            motor.EnterStasis();
            foreach ((RoomShell room, Vector3 feet, float yaw, float pitch) in views)
            {
                motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));
                if (playerCamera != null) playerCamera.SetPitch(pitch);
                foreach (bool on in cull != null ? new[] { true, false } : new[] { false })
                {
                    if (cull != null) { cull.Enabled = on; cull.Refresh(); }
                    yield return WaitRealtime(settleSeconds);
                    var dt = new List<float>();
                    double cpu = 0, gpu = 0;
                    int timed = 0, gpuSamples = 0;
                    long sumBatches = 0, sumDraws = 0, sumSetPass = 0, sumTris = 0;
                    int counted = 0;
                    for (int i = 0; i < framesPerSample; i++)
                    {
                        yield return null;
                        dt.Add(Time.unscaledDeltaTime * 1000f);
                        FrameTimingManager.CaptureFrameTimings();
                        if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].cpuMainThreadFrameTime > 0)
                        {
                            cpu += timings[0].cpuMainThreadFrameTime;
                            if (timings[0].gpuFrameTime > 0) { gpu += timings[0].gpuFrameTime; gpuSamples++; }
                            timed++;
                        }
                        if (batches.Valid) { sumBatches += batches.LastValue; sumDraws += draws.LastValue; sumSetPass += setPass.LastValue; sumTris += tris.LastValue; counted++; }
                    }
                    // Scanning the entire scene allocates. Do it outside the timed window.
                    int visible = 0, lights = 0;
                    foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        if (r.isVisible && !r.forceRenderingOff && r.enabled) visible++;
                    foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.isActiveAndEnabled && l.type != LightType.Directional) lights++;
                    dt.Sort();
                    string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
                    Log($"vp={room.RoomId} cull={(on ? "on" : "off")} visibleRooms={(cull != null && on ? cull.VisibleIds.Count : graph.Rooms.Count)} " +
                        $"avgMs={F(dt.Average())} p95Ms={F(dt[(int)(dt.Count * 0.95f)])} maxMs={F(dt[dt.Count - 1])} " +
                        $"cpuMainMs={(timed > 0 ? F(cpu / timed) : "-")} gpuMs={(gpuSamples > 0 ? F(gpu / gpuSamples) : "-")} " +
                        $"batches={(counted > 0 ? sumBatches / counted : -1)} draws={(counted > 0 ? sumDraws / counted : -1)} " +
                        $"setpass={(counted > 0 ? sumSetPass / counted : -1)} tris={(counted > 0 ? sumTris / counted : -1)} " +
                        $"visibleRenderers={visible} lights={lights} frames={dt.Count} " +
                        $"p99Ms={F(dt[(int)(dt.Count * 0.99f)])} over33={dt.Count(ms => ms > 1000f / 30f)}");
                }
            }
            if (cull != null) cull.Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), RoomVisibility.DisableArgument) < 0;
            motor.ExitStasis();

            // scene reload time (load call → sceneLoaded → first rendered frame)
            float t0 = Time.realtimeSinceStartup, loaded = -1f;
            void OnLoaded(Scene s, LoadSceneMode m) => loaded = Time.realtimeSinceStartup;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(level);
            while (loaded < 0f) yield return null;
            yield return null;
            float firstFrame = Time.realtimeSinceStartup;
            SceneManager.sceneLoaded -= OnLoaded;
            Log($"reload level={level} loadMs={(loaded - t0) * 1000f:0} firstFrameMs={(firstFrame - t0) * 1000f:0}");
            Log("done");
            Done = true;
            if (quit) Application.Quit(0);
        }

        static IEnumerator WaitRealtime(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>
        /// One viewpoint per chosen room: feet at the floor centre (offset towards the south half, where the classroom
        /// windows of the scale sandbox are), looking at the room's longest horizontal axis, slightly down.
        /// </summary>
        static IEnumerable<(RoomShell room, Vector3 feet, float yaw, float pitch)> Viewpoints(RoomGraphManager graph)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-cullprobeRooms");
            List<RoomShell> chosen;
            if (index >= 0 && index + 1 < args.Length)
            {
                var ids = new HashSet<string>(args[index + 1].Split(','));
                chosen = graph.Rooms.Where(r => r != null && ids.Contains(r.RoomId))
                    .OrderBy(r => r.RoomId, StringComparer.Ordinal).ToList();
            }
            else
            {
                var rooms = graph.Rooms.Where(r => r != null && !r.IsExterior)
                    .OrderBy(r => r.RoomId, StringComparer.Ordinal).ToList();
                chosen = new List<RoomShell>();
                int step = Mathf.Max(1, rooms.Count / DefaultViewpoints);
                for (int i = 0; i < rooms.Count && chosen.Count < DefaultViewpoints; i += step) chosen.Add(rooms[i]);
            }
            foreach (RoomShell room in chosen)
            {
                Vector3 floor = room.PivotWorld - Vector3.up * (room.Size.y * 0.5f);
                bool alongX = room.Size.x >= room.Size.z;
                Vector3 feet = floor + Vector3.up * 0.05f + (alongX ? Vector3.back * 0f : Vector3.back * room.Size.z * 0.2f);
                yield return (room, feet, alongX ? 90f : 180f, 5f);
            }
        }
    }
}
