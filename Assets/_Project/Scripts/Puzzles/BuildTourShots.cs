using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// <c>-tour shots -level X -tourShots &lt;file.json&gt;</c> (2026-11-19): runs a list of steps in a real build,
    /// so things only seen in offline captures (mirror cost, glass hatch, ROTATE preview, cut hold, fold flash) are checked
    /// in the shipped player. The file is <c>{ "steps": ["feet 32.2 16 6.6 180", "frames mirror 8", "shot name"] }</c>.
    /// Steps (positions are world space, yaw in degrees about +Y, pitch positive = look up):
    /// <list type="bullet">
    /// <item><c>feet x y z yaw [pitch]</c> teleport the feet there and look; <c>settle</c> waits until standing.</item>
    /// <item><c>face socketId distance</c> stand <c>distance</c> m in front of a door / panel (inside its room) and aim
    /// at its centre; <c>lookat x y z</c> aims the crosshair at a point; <c>look yaw pitch</c>.</item>
    /// <item><c>wait s</c>, <c>shot name</c>, <c>frames phase s</c> (frame times under that phase, reported at the end),
    /// <c>probe label</c> (logs ROTATE mode, HUD hint, cut hold, lit fold rims).</item>
    /// <item><c>tap K</c>, <c>press K</c>, <c>release K</c>: Input System keyboard state events (key names of
    /// <see cref="Key"/>); never the desktop.</item>
    /// <item>A5: <c>walkto x y z [timeout]</c>, <c>walkdoor x y z [timeout]</c> (held W, steered; walkdoor ends one door
    /// traversal later), <c>expect room R | complete | solid x y z | nofall</c> — a route tour PASSes only if it is played.</item>
    /// <item><c>connect a b</c> (discover both, <see cref="RoomGraphManager.TryConnect"/>), <c>fold a b</c>,
    /// <c>roompose roomId identity|X 1 Z -1 …</c> (a saved pose; the player is not moved).</item>
    /// </list>
    /// The real mouse is disabled for the whole run so a hand on the desk cannot turn the camera.
    /// For frame times without the display cap add <c>-frametimes -novsync</c> (FrameTimeProbe owns vSync; <c>-novsync</c>
    /// alone does nothing). Step files live in Tools/BuildTour/.
    /// </summary>
    public sealed partial class BuildTour
    {
        [Serializable]
        public sealed class ShotsFile
        {
            public string[] steps;
        }

        static readonly Dictionary<string, (int min, int max)> StepArity = new Dictionary<string, (int, int)>
        {
            ["operaAct"] = (1, 1), ["feet"] = (4, 5), ["settle"] = (0, 0), ["face"] = (2, 2), ["lookat"] = (3, 3), ["look"] = (2, 2),
            ["wait"] = (1, 1), ["shot"] = (1, 1), ["frames"] = (2, 2), ["probe"] = (1, 1),
            ["tap"] = (1, 1), ["press"] = (1, 1), ["release"] = (1, 1),
            ["monumentlocks"] = (0, 0), ["meter"] = (1, 1), ["endmeter"] = (0, 0),
            ["connect"] = (2, 2), ["fold"] = (2, 2), ["roompose"] = (2, 9),
            ["walkto"] = (3, 4), ["walkdoor"] = (3, 4), ["expect"] = (1, 4),
        };

        static readonly string[] NumericSteps = { "feet", "lookat", "look", "wait", "walkto", "walkdoor" };
        static readonly string[] Expectations = { "room", "complete", "solid", "nofall" };

        /// <summary>First problem in a step list (unknown step, wrong argument count, bad number / key / axis), or null.</summary>
        public static string ValidateSteps(IReadOnlyList<string> steps)
        {
            if (steps == null || steps.Count == 0) return "no steps";
            bool metering = false;
            for (int i = 0; i < steps.Count; i++)
            {
                string[] w = Split(steps[i]);
                string where = $"step {i + 1} '{steps[i]}'";
                if (w.Length == 0) return where + ": empty";
                if (!StepArity.TryGetValue(w[0], out var arity)) return where + ": unknown step";
                if (w[0] == "endmeter" && !metering) return where + ": no open meter";
                if (metering && (w[0] == "meter" || w[0] == "frames")) return where + ": nested meter";
                if (w[0] == "meter" || w[0] == "endmeter") metering = w[0] == "meter";
                int n = w.Length - 1;
                if (n < arity.min || n > arity.max) return where + $": takes {arity.min}–{arity.max} arguments";
                if (w[0]=="operaAct" && w[1]!=LevelC7OperaAutoplay.Act1 && w[1]!=LevelC7OperaAutoplay.Intermission)
                    return where + ": unsupported opera act";
                if (NumericSteps.Contains(w[0]) && w.Skip(1).Any(a => !TryNum(a, out _))) return where + ": not a number";
                if (w[0] == "face" && !TryNum(w[2], out _)) return where + ": distance is not a number";
                if (w[0] == "frames" && !TryNum(w[2], out _)) return where + ": seconds is not a number";
                if (w[0] == "expect" && !Expectations.Contains(w[1])) return where + ": expect room|complete|solid|nofall";
                if (w[0] == "expect" && w[1] == "solid" && (n != 4 || w.Skip(2).Any(a => !TryNum(a, out _)))) return where + ": expect solid x y z";
                if ((w[0] == "tap" || w[0] == "press" || w[0] == "release") && !Enum.TryParse(w[1], true, out Key _))
                    return where + ": unknown key";
                if (w[0] == "roompose" && w[2] != "identity")
                {
                    if (n % 2 != 1) return where + ": axis / turns pairs";
                    for (int k = 2; k < w.Length; k += 2)
                        if (!Enum.TryParse(w[k], out RotationAxis _) || !int.TryParse(w[k + 1], out _)) return where + ": bad axis / turns";
                }
            }
            return metering ? "unclosed meter" : null;
        }

        static string[] Split(string step) => (step ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        static bool TryNum(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        static float Num(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        readonly HashSet<Key> m_Held = new HashSet<Key>();
        PlayerMotor m_Motor;
        PlayerCamera m_Camera;
        PlayerInputController m_InputController;

        IEnumerator Shots()
        {
            if (string.IsNullOrEmpty(m_ShotsPath) || !File.Exists(m_ShotsPath)) { yield return Fail("-tourShots file missing: " + m_ShotsPath); yield break; }
            ShotsFile file = JsonUtility.FromJson<ShotsFile>(File.ReadAllText(m_ShotsPath));
            string problem = ValidateSteps(file?.steps);
            if (problem != null) { yield return Fail(Path.GetFileName(m_ShotsPath) + ": " + problem); yield break; }

            // Keyboard events must reach the game in a background window; the real mouse must not.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (Mouse.current != null) InputSystem.DisableDevice(Mouse.current);

            yield return WaitForLevel();
            m_Motor = FindAnyObjectByType<PlayerMotor>();
            m_Camera = FindAnyObjectByType<PlayerCamera>();
            m_InputController = m_Motor != null ? m_Motor.GetComponent<PlayerInputController>() : null;
            if (m_Motor == null || m_Camera == null) { yield return Fail("no player"); yield break; }
            // Isolate the rail frost from the adjacent ice. This diagnostic changes just
            // the in-memory renderer override for the shots process, never the shared asset.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tourDimRailFrost") >= 0)
            {
                var block = new MaterialPropertyBlock();
                foreach (var rail in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!rail.name.StartsWith("ArtPart_MechRail_", StringComparison.Ordinal)) continue;
                    var materials = rail.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var mat = materials[i];
                        if (!mat || !mat.name.EndsWith("_RailFrost", StringComparison.Ordinal)) continue;
                        rail.GetPropertyBlock(block, i);
                        block.SetColor("_BaseColor", new Color(.42f, .44f, .47f));
                        rail.SetPropertyBlock(block, i);
                        Debug.Log($"[Tour] dim rail frost {rail.name} slot={i}");
                    }
                }
            }
            yield return Wait(2f);   // level card / first hints

            foreach (string step in file.steps)
            {
                Debug.Log($"[Tour] step {step}");
                yield return Step(Split(step));
                if (m_Failed) yield break;
            }
            foreach (Key k in m_Held.ToArray()) { m_Held.Remove(k); }
            QueueKeys();
        }

        // A meter includes the initiating input, not just the stationary view afterwards.
        // Reflection CPU submission is distinct from the whole frame and GPU time.
        BoulleeMirrorReflection[] m_MeterMirrors;
        PlanarMirror[] m_PlanarMirrors;
        int[] m_PlanarStart;
        int[] m_LastRenders;
        int m_Renders, m_StartReuse;
        double m_MaxSubmit;

        void SampleMirrors()
        {
            for (int i = 0; i < m_MeterMirrors.Length; i++)
            {
                var mirror = m_MeterMirrors[i];
                if (!mirror || mirror.RenderCount == m_LastRenders[i]) continue;
                m_Renders += mirror.RenderCount - m_LastRenders[i];
                m_LastRenders[i] = mirror.RenderCount;
                m_MaxSubmit = Math.Max(m_MaxSubmit, mirror.LastRenderMs);
            }
        }

        void LateUpdate()
        {
            if (m_MeterMirrors != null) SampleMirrors();
            // A background tour window is never the focused app; the reader would suspend all input.
            if (m_InputController != null && !m_InputController.HasFocus) m_InputController.NotifyFocusChanged(true);
        }

        IEnumerator Step(string[] w)
        {
            switch (w[0])
            {
                case "operaAct":
                {
                    var puzzle = FindAnyObjectByType<PuzzleDirector>();
                    var acts = ActDirector.Active;
                    int index = acts == null ? -1 : acts.Layout.acts.FindIndex(a => a.id == w[1]);
                    if (!puzzle || index < 0 || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != LevelC7OperaAutoplay.Id ||
                        !puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia))
                    {
                        yield return Fail("Cannot switch to " + w[1]);
                        yield break;
                    }
                    float deadline = Time.realtimeSinceStartup + 15;
                    while (acts.CurrentId != w[1] || puzzle.State != PuzzleState.Playing || puzzle.FadeAlpha > 0)
                    {
                        if (Time.realtimeSinceStartup >= deadline)
                        {
                            yield return Fail("Opera act timed out: " + w[1]);
                            yield break;
                        }
                        yield return null;
                    }
                    break;
                }
                case "feet":
                    m_Motor.Teleport(new Vector3(Num(w[1]), Num(w[2]), Num(w[3])), Quaternion.Euler(0f, Num(w[4]), 0f));
                    m_Camera.SetPitch(w.Length > 5 ? -Num(w[5]) : 0f);
                    yield return null;
                    break;
                case "settle":
                {
                    float end = Time.realtimeSinceStartup + 2f;
                    while (!m_Motor.IsGrounded && Time.realtimeSinceStartup < end) yield return null;
                    yield return Wait(0.5f);
                    break;
                }
                case "face":
                {
                    var graph = FindAnyObjectByType<RoomGraphManager>();
                    if (graph == null || graph.Graph?.Socket(w[1]) == null) { yield return Fail("unknown socket " + w[1]); yield break; }
                    DoorFrame f = graph.FrameOf(w[1]);
                    Vector3 n = Vector3.ProjectOnPlane(f.Normal, Vector3.up).normalized;
                    m_Motor.Teleport(f.LowestPoint - n * Num(w[2]), Quaternion.LookRotation(n, Vector3.up));
                    yield return null;
                    yield return LookAt(f.Center);
                    break;
                }
                case "lookat":
                    yield return LookAt(new Vector3(Num(w[1]), Num(w[2]), Num(w[3])));
                    break;
                case "look":
                    m_Motor.transform.rotation = Quaternion.AngleAxis(Num(w[1]), m_Motor.Up) *
                                                 Quaternion.FromToRotation(Vector3.up, m_Motor.Up);
                    m_Camera.SetPitch(-Num(w[2]));
                    yield return null;
                    break;
                case "wait": yield return Wait(Num(w[1])); break;
                case "shot": yield return Shot(w[1]); break;
                case "monumentlocks":
                {
                    // Restore the same prerequisite as the night robot. The player must still enter via D1.
                    var graph = FindAnyObjectByType<RoomGraphManager>();
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != LevelC5MonumentAutoplay.Id ||
                        NightDirector.Active == null || graph == null || graph.Latch == null)
                    { yield return Fail("missing Monument night system"); yield break; }
                    graph.RestoreLatches(LevelC5NightAutoplay.Locks);
                    if (!LevelC5NightAutoplay.Locks.All(graph.Latch.IsLatched))
                    { yield return Fail("missing night lock"); yield break; }
                    yield return null;
                    break;
                }
                case "meter":
                    m_MeterMirrors = FindObjectsByType<BoulleeMirrorReflection>(FindObjectsSortMode.None);
                    m_LastRenders = m_MeterMirrors.Select(m => m.RenderCount).ToArray();
                    m_PlanarMirrors = FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None);
                    m_PlanarStart = m_PlanarMirrors.Select(m => m.RenderCount).ToArray();
                    m_StartReuse = m_MeterMirrors.Sum(m => m.ReuseCount);
                    m_Renders = 0;
                    m_MaxSubmit = 0;
                    m_Phase = w[1];
                    break;
                case "endmeter":
                    SampleMirrors();
                    int reused = m_MeterMirrors.Where(m => m != null).Sum(m => m.ReuseCount) - m_StartReuse;
                    Debug.Log($"[Tour] meter {m_Phase} renders={m_Renders} reused={reused} maxSubmitMs={m_MaxSubmit:F3}");
                    for (int i = 0; i < m_PlanarMirrors.Length; i++)
                    {
                        var mirror = m_PlanarMirrors[i];
                        if (mirror) Debug.Log($"[Tour] planar {m_Phase} pane={mirror.name} renders={mirror.RenderCount - m_PlanarStart[i]}");
                    }
                    m_PlanarMirrors = null;
                    m_PlanarStart = null;
                    m_MeterMirrors = null;
                    m_Phase = null;
                    break;
                case "frames":
                    m_Phase = w[1];
                    yield return Wait(Num(w[2]));
                    m_Phase = null;
                    break;
                case "probe": Probe(w[1]); break;
                case "tap":
                    m_Held.Add(ParseKey(w[1])); QueueKeys();
                    yield return null; yield return null;
                    m_Held.Remove(ParseKey(w[1])); QueueKeys();
                    yield return null;
                    break;
                case "press": m_Held.Add(ParseKey(w[1])); QueueKeys(); yield return null; break;
                case "release": m_Held.Remove(ParseKey(w[1])); QueueKeys(); yield return null; break;
                case "connect":
                {
                    var graph = FindAnyObjectByType<RoomGraphManager>();
                    graph.Graph.Discover(w[1]); graph.Graph.Discover(w[2]);
                    ConnectResult r = graph.TryConnect(w[1], w[2]);
                    Debug.Log($"[Tour] connect {w[1]} {w[2]} {(r.Succeeded ? "ok" : r.Rejection.ToString())}");
                    if (!r.Succeeded) yield return Fail("connect rejected");
                    yield return null;
                    break;
                }
                case "fold":
                {
                    var graph = FindAnyObjectByType<RoomGraphManager>();
                    graph.Graph.Discover(w[1]); graph.Graph.Discover(w[2]);
                    FoldResult r = graph.Graph.Fold(w[1], w[2], _ => false);
                    Debug.Log($"[Tour] fold {w[1]} {w[2]} {r.Rejection}");
                    if (!r.Succeeded) yield return Fail("fold rejected");
                    yield return null;
                    break;
                }
                case "walkto":
                case "walkdoor":
                    yield return Walk(new Vector3(Num(w[1]), Num(w[2]), Num(w[3])), w[0] == "walkdoor", w.Length > 4 ? Num(w[4]) : 10f);
                    break;
                case "expect":
                    yield return Expect(w);
                    break;
                case "roompose":
                {
                    RoomShell shell = FindObjectsByType<RoomShell>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .FirstOrDefault(s => s.RoomId == w[1]);
                    if (shell == null) { yield return Fail("unknown room " + w[1]); yield break; }
                    RoomPose pose = w[2] == "identity"
                        ? RoomPose.FromRotation(Quaternion.identity)
                        : RoomPose.FromTurns(Enumerable.Range(0, (w.Length - 2) / 2)
                            .Select(k => (Enum.Parse<RotationAxis>(w[2 + 2 * k]), int.Parse(w[3 + 2 * k]))).ToArray());
                    shell.PlaceSavedPose(pose.Index, 0);
                    Physics.SyncTransforms();
                    shell.GetComponent<SchoolAxisMarkings>()?.Refresh();
                    yield return null;
                    break;
                }
            }
        }

        /// <summary>A5: real walking (held W, steered toward the target each frame): <c>walkto</c> stops within 0.35 m of
        /// the target (horizontal), <c>walkdoor</c> walks at a door until the player has gone through it (one more door
        /// traversal), then 0.3 s on. Fails on timeout.</summary>
        IEnumerator Walk(Vector3 target, bool door, float timeout)
        {
            var traversal = FindAnyObjectByType<DoorTraversalController>();
            int before = traversal != null ? traversal.TraversalCount : 0;
            m_Camera.SetPitch(0f);
            m_Held.Add(Key.W); QueueKeys();
            float end = Time.realtimeSinceStartup + timeout;
            bool done = false;
            while (Time.realtimeSinceStartup < end)
            {
                if (door ? traversal != null && traversal.TraversalCount > before
                         : Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, Vector3.up).magnitude < 0.35f) { done = true; break; }
                if (traversal == null || !traversal.IsTransitioning)
                {
                    Vector3 d = Vector3.ProjectOnPlane(target - m_Motor.transform.position, m_Motor.Up);
                    if (d.sqrMagnitude > 1e-4f) m_Motor.transform.rotation = Quaternion.LookRotation(d, m_Motor.Up);
                }
                yield return null;
            }
            if (done && door) { float on = Time.realtimeSinceStartup + 0.3f; while (Time.realtimeSinceStartup < on) yield return null; }
            m_Held.Remove(Key.W); QueueKeys();
            yield return Wait(0.3f);
            Debug.Log($"[Tour] walk {(door ? "door" : "to")} {target} {(done ? "ok" : "TIMEOUT")} at {m_Motor.FeetPosition}");
            if (!done) yield return Fail($"walk {(door ? "door" : "to")} {target} timed out");
        }

        /// <summary>A5: <c>expect room R</c> (the player's room), <c>expect complete</c> (EXIT reached), <c>expect solid x y z</c>
        /// (a shadow surface is solid there), <c>expect nofall</c> (never fell into a pit).</summary>
        IEnumerator Expect(string[] w)
        {
            string problem = null;
            switch (w[1])
            {
                case "room":
                {
                    var graph = FindAnyObjectByType<RoomGraphManager>();
                    string room = graph != null && graph.PlayerRoom != null ? graph.PlayerRoom.RoomId : "(none)";
                    if (w.Length < 3 || room != w[2]) problem = $"in {room}, expected {(w.Length > 2 ? w[2] : "?")}";
                    break;
                }
                case "complete":
                {
                    var puzzle = FindAnyObjectByType<PuzzleDirector>();
                    float end = Time.realtimeSinceStartup + 3f;
                    while (puzzle != null && puzzle.State == PuzzleState.Playing && Time.realtimeSinceStartup < end) yield return null;
                    if (puzzle == null || puzzle.State == PuzzleState.Playing) problem = "level not complete";
                    break;
                }
                case "solid":
                {
                    var p = new Vector3(Num(w[2]), Num(w[3]), Num(w[4]));
                    var mirrors = MirrorSystem.Find();
                    if (mirrors == null || !mirrors.Surfaces.Any(s => s.IsSolidAt(p))) problem = $"no solid shadow at {p}";
                    break;
                }
                case "nofall":
                {
                    var mirrors = MirrorSystem.Find();
                    if (mirrors != null && mirrors.FallCount > 0) problem = $"fell {mirrors.FallCount} time(s)";
                    break;
                }
            }
            Debug.Log($"[Tour] expect {string.Join(" ", w.Skip(1))} {(problem == null ? "ok" : problem)}");
            if (problem != null) yield return Fail("expect " + problem);
        }

        IEnumerator LookAt(Vector3 point)
        {
            Vector3 eye = m_Camera.transform.position;
            Vector3 d = Vector3.ProjectOnPlane(point - eye, m_Motor.Up);
            if (d.sqrMagnitude > 1e-6f) m_Motor.transform.rotation = Quaternion.LookRotation(d, m_Motor.Up);
            yield return null;
            Vector3 full = point - m_Camera.transform.position;
            float horizontal = Vector3.ProjectOnPlane(full, m_Motor.Up).magnitude;
            m_Camera.SetPitch(-Mathf.Atan2(Vector3.Dot(full, m_Motor.Up), horizontal) * Mathf.Rad2Deg);
            yield return null;
        }

        static Key ParseKey(string name) => Enum.Parse<Key>(name, true);

        void QueueKeys()
        {
            if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(m_Held.ToArray()));
        }

        void Probe(string label)
        {
            if (label.StartsWith("ice_", StringComparison.Ordinal))
            {
                // Sample after a settled shot. Reading the bound weight distinguishes a stale RT
                // from a reflection that is actually contributing to this frame.
                var block = new MaterialPropertyBlock();
                foreach (var mirror in FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None))
                {
                    var pane = mirror.Pane;
                    if (pane == null || !pane.name.StartsWith("IceFloor_", StringComparison.Ordinal)) continue;
                    float distance = Mathf.Sqrt(pane.bounds.SqrDistance(m_Camera.transform.position));
                    if (distance > 16) continue;
                    pane.GetPropertyBlock(block);
                    var rt = mirror.Texture;
                    Debug.Log($"[Tour] ice {label} pane={pane.name} distance={distance:F3} renders={mirror.RenderCount} " +
                              $"weight={block.GetFloat("_ReflectionOn"):F3} size={(rt ? rt.width : 0)}x{(rt ? rt.height : 0)}");
                }
            }
            var rotation = FindAnyObjectByType<RoomRotationController>();
            var hud = FindAnyObjectByType<HUDController>();
            var cut = m_Motor.GetComponent<CutInteraction>();
            string lit = string.Join(",", FindObjectsByType<ComicFoldGlow>(FindObjectsSortMode.None)
                .Where(g => g.IsLit).Select(g => $"{g.socketId}(flash={g.FlashCount} alpha={g.RimAlpha:F2})"));
            Debug.Log($"[Tour] probe {label} room={m_Motor.transform.position:F2} grounded={m_Motor.IsGrounded} " +
                      $"rotate={(rotation != null ? rotation.Mode.ToString() : "-")} " +
                      $"scale={(RoomScaleController.Find() is RoomScaleController sc ? $"{sc.Mode}:{(sc.FindPlayerRoom() is RoomShell sr ? sr.CurrentScale.ToString() : "-")}:{sc.LastRejection}" : "-")} " +
                      $"cut={(cut != null ? $"{cut.HeldSocket}:{cut.HoldProgress:F2}" : "-")} lit=[{lit}] " +
                      $"hint='{hud?.ModeHintText}' toast='{hud?.ToastText}' block={m_InputController?.BlockReason}");
        }
    }
}
