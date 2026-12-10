using System;
using System.Collections.Generic;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Remote glimpse (ch6 review v1 §2-2, 2026-12-07): when a box goes through a door into a room the player is not in,
    /// a small inset shows it from a fixed camera in that room until the box comes to rest (and the plate under it
    /// goes down), then fades. The two "aha" deliveries of 雪宿 — the box sliding out of the hall, through the standing
    /// door's back onto the lane's plate (act 1), and the box pushed through BATHG_01 behind the snow wall (act 2) —
    /// used to happen out of sight. Level opt-in: <c>"remoteGlimpse": true</c> (<see cref="LevelLayout.remoteGlimpse"/>);
    /// added at runtime by <see cref="PuzzleDirector"/>, drawn by <c>UI.RemoteGlimpseView</c>.
    ///
    /// Presentation only: nothing here touches the player, input, the room graph or the box. The camera follows the
    /// box from room to room (a new fixed spot per room) and ends when the player enters the box's room, the box comes
    /// back into the player's room, a reset / undo / act switch happens, or <see cref="MaxSeconds"/> pass.
    /// </summary>
    [DefaultExecutionOrder(210)] // after the movers and the player camera; renders the inset before the frame's cameras
    public sealed class RemoteGlimpse : MonoBehaviour
    {
        public const int Width = 512, Height = 288;
        public const float FieldOfView = 62f;
        /// <summary>Seconds the box must be still (not sliding, not pushed, grounded) before it counts as arrived.</summary>
        public const float SettleSeconds = 0.4f;
        /// <summary>Seconds the inset stays after the box arrived.</summary>
        public const float HoldSeconds = 2.2f;
        public const float FadeSeconds = 0.3f;
        public const float MaxSeconds = 12f;

        public enum Phase { Hidden, Following, Arrived, Fading }

        /// <summary>One shown glimpse, for tests and the playtest log.</summary>
        public struct Record
        {
            public string BodyId, RoomId, PlateId;
        }

        /// <summary>Every glimpse of this scene, in order (tests).</summary>
        public static readonly List<Record> History = new List<Record>();

        /// <summary>Raised when the inset appears, moves to another room, or the plate under the box goes down.</summary>
        public event Action Changed;

        public Phase State { get; private set; } = Phase.Hidden;
        /// <summary>0..1 inset opacity.</summary>
        public float Opacity { get; private set; }
        public RenderTexture Texture => m_Texture;
        public MovableBody Body { get; private set; }
        /// <summary>The room the camera is in (the box's room).</summary>
        public RoomShell Room { get; private set; }
        /// <summary>The plate the box came to rest on, once it is down; null otherwise.</summary>
        public PressurePlate Plate { get; private set; }
        public string BlockedEntrance { get; private set; }
        string m_TargetSocket;
        public Vector3 CameraPosition => m_Camera != null ? m_Camera.transform.position : Vector3.zero;

        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;
        RoomVisibility m_Visibility;
        Camera m_Camera;
        RenderTexture m_Texture;
        float m_Age, m_Still, m_Held, m_Fade;
        Vector3 m_Look;
        int m_RendererIndex = -1;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = GetComponent<PuzzleDirector>();
            m_Visibility = FindAnyObjectByType<RoomVisibility>();
            var through = FindAnyObjectByType<MembraneThroughView>();
            if (through != null) m_RendererIndex = through.RendererIndex;
            History.Clear();
            ObjectTraversal.Traversed += OnBoxTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += Stop;
                m_Puzzle.ZoneReset += OnZoneReset;
                m_Puzzle.Undone += Stop;
            }
            ActDirector.Changed += OnActChanged;
            foreach (PressurePlate plate in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                plate.Changed += OnPlateChanged;
        }

        void OnDestroy()
        {
            ObjectTraversal.Traversed -= OnBoxTraversed;
            ActDirector.Changed -= OnActChanged;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= Stop;
                m_Puzzle.ZoneReset -= OnZoneReset;
                m_Puzzle.Undone -= Stop;
            }
            foreach (PressurePlate plate in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                plate.Changed -= OnPlateChanged;
            if (m_Camera != null) Destroy(m_Camera.gameObject);
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
        }

        void OnZoneReset(string zone) => Stop();
        void OnActChanged(string from, string to, bool veiled) => Stop();

        void OnBoxTraversed(MovableBody body, string fromSocket, string toSocket)
        {
            if (m_Graph == null || body == null || toSocket == null) return;
            if (m_Puzzle != null && m_Puzzle.State != PuzzleState.Playing) return;
            RoomShell target = m_Graph.RoomOf(toSocket);
            if (target == null) return;
            if (target == m_Graph.PlayerRoom)
            {
                if (body == Body) Stop(); // it came back to where the player can see it
                return;
            }
            if (State != Phase.Hidden && Body != null && body != Body) return; // one box at a time
            bool fresh = State == Phase.Hidden;
            Body = body;
            Room = target;
            Plate = null;
            BlockedEntrance = null;
            m_TargetSocket = toSocket;
            State = Phase.Following;
            m_Age = fresh ? 0f : m_Age;
            m_Still = m_Held = m_Fade = 0f;
            if (fresh) Opacity = 0f;
            Vector3 into = -(m_Graph.FrameOf(toSocket).Rotation * Vector3.forward); // socket forward points out of the room
            Place(target, body.transform.position, into);
            History.Add(new Record { BodyId = body.name, RoomId = target.RoomId });
            Debug.Log($"[Playtest] glimpse level={m_Graph.Layout?.levelId} box={body.name} room={target.RoomId} from={fromSocket} to={toSocket}");
            Changed?.Invoke();
        }

        void OnPlateChanged(PressurePlate plate, bool pressed)
        {
            if (!pressed || State == Phase.Hidden || Body == null || Room == null) return;
            if (plate.GetComponentInParent<RoomShell>() != Room) return;
            if (!IsOnPlate(Body, plate)) return;
            Plate = plate;
            if (History.Count > 0)
            {
                Record last = History[History.Count - 1];
                last.PlateId = plate.Id;
                History[History.Count - 1] = last;
            }
            Debug.Log($"[Playtest] glimpse level={m_Graph.Layout?.levelId} box={Body.name} plate={plate.Id}");
            Changed?.Invoke();
        }

        static bool IsOnPlate(MovableBody body, PressurePlate plate)
        {
            Vector3 local = plate.transform.InverseTransformPoint(body.transform.position);
            float half = plate.InnerSize * 0.5f + 0.5f;
            return Mathf.Abs(local.x) <= half && Mathf.Abs(local.y) <= half && local.z > -0.2f && local.z < 1.5f;
        }

        /// <summary>Ends the glimpse at once (reset, undo, act switch).</summary>
        public void Stop()
        {
            State = Phase.Hidden;
            Opacity = 0f;
            Body = null;
            Room = null;
            Plate = null;
            if (m_Camera != null) m_Camera.enabled = false;
            Changed?.Invoke();
        }

        void LateUpdate()
        {
            if (State == Phase.Hidden) return;
            float dt = Time.deltaTime;
            m_Age += dt;
            if (Body == null || !Body.isActiveAndEnabled || m_Graph == null
                || (m_Puzzle != null && m_Puzzle.State != PuzzleState.Playing))
            {
                Stop();
                return;
            }
            if (m_Graph.PlayerRoom == Room && State != Phase.Fading) State = Phase.Fading; // the player is there now
            if (m_Age > MaxSeconds && State != Phase.Fading) State = Phase.Fading;

            switch (State)
            {
                case Phase.Following:
                    Opacity = Mathf.Min(1f, Opacity + dt / FadeSeconds);
                    bool still = !Body.IsSliding && !Body.IsBeingPushed && Body.IsGrounded;
                    m_Still = still ? m_Still + dt : 0f;
                    if (m_Still >= SettleSeconds)
                    {
                        State = Phase.Arrived;
                        if (m_TargetSocket == "Socket_YARD_W" && m_Graph.Layout?.levelId == "Level_C6_SnowInn")
                        {
                            var entry = m_Graph.FrameOf(m_TargetSocket);
                            if (Vector3.Dot(Body.transform.position - entry.InnerCenter, -entry.Normal) <= Body.Size + .45f)
                            {
                                BlockedEntrance = m_TargetSocket;
                                Changed?.Invoke();
                            }
                        }
                    }
                    break;
                case Phase.Arrived:
                    Opacity = Mathf.Min(1f, Opacity + dt / FadeSeconds);
                    if (Body.IsSliding || Body.IsBeingPushed)
                    {
                        State = Phase.Following;
                        m_Held = m_Still = 0f;
                        if (BlockedEntrance != null) { BlockedEntrance = null; Changed?.Invoke(); }
                        break;
                    }
                    m_Held += dt;
                    // The plate is debounced: wait for it a little longer before calling it a plain stop.
                    if (m_Held >= HoldSeconds) State = Phase.Fading;
                    break;
                case Phase.Fading:
                    m_Fade += dt;
                    Opacity = Mathf.Max(0f, Opacity - dt / FadeSeconds);
                    if (Opacity <= 0f)
                    {
                        Stop();
                        return;
                    }
                    break;
            }
            Aim(dt);
            RenderInset();
        }

        // ---- camera ----

        void EnsureCamera()
        {
            if (m_Camera != null) return;
            var go = new GameObject("RemoteGlimpseCamera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            m_Camera = go.AddComponent<Camera>();
            m_Camera.enabled = false;
            m_Camera.nearClipPlane = 0.05f;
            m_Camera.farClipPlane = 400f;
            m_Camera.fieldOfView = FieldOfView;
            m_Camera.allowHDR = true;
            UniversalAdditionalCameraData data = m_Camera.GetUniversalAdditionalCameraData();
            if (m_RendererIndex >= 0) data.SetRenderer(m_RendererIndex);
            data.renderPostProcessing = true;
            m_Texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "RemoteGlimpse", antiAliasing = 2 };
            m_Texture.Create();
            m_Camera.targetTexture = m_Texture;
        }

        void Place(RoomShell room, Vector3 entry, Vector3 into)
        {
            EnsureCamera();
            Camera main = Camera.main;
            if (main != null)
            {
                m_Camera.cullingMask = main.cullingMask;
                m_Camera.clearFlags = main.clearFlags;
                m_Camera.backgroundColor = main.backgroundColor;
            }
            Vector3 spot = ChooseSpot(room, entry, into, Body, out Vector3 look);
            Vector3 up = room.CellGravity.sqrMagnitude > 0f ? -room.CellGravity.normalized : Vector3.up;
            m_Camera.transform.position = spot;
            m_Look = look;
            m_Camera.transform.rotation = Quaternion.LookRotation(m_Look - spot, up);
        }

        /// <summary>
        /// Picks a fixed spot in <paramref name="room"/> for a box that came in at <paramref name="entry"/> moving
        /// <paramref name="into"/> the room: it should see where the box came in and, above all, where it ends up (the
        /// room's nearest plate, else a few metres on). Candidates on rings around that point at eye-over-head height,
        /// inside the room box, out of every collider; scored on distance to the end point, both ends inside the
        /// horizontal view, a clear line to both, and looking across the path rather than down it. Public for probes.
        /// </summary>
        public static Vector3 ChooseSpot(RoomShell room, Vector3 entry, Vector3 into, MovableBody ignore, out Vector3 look)
        {
            Vector3 up = room.CellGravity.sqrMagnitude > 0f ? -room.CellGravity.normalized : Vector3.up;
            into = Vector3.ProjectOnPlane(into, up);
            if (into.sqrMagnitude < 1e-4f) into = Vector3.ProjectOnPlane(room.PivotWorld - entry, up);
            into = into.sqrMagnitude > 1e-4f ? into.normalized : Vector3.forward;

            Vector3 goal = entry + into * 3f;
            float best = float.MaxValue;
            foreach (PressurePlate plate in room.GetComponentsInChildren<PressurePlate>())
            {
                float d = Vector3.Distance(plate.transform.position, entry);
                if (d < best) { best = d; goal = plate.transform.position; }
            }
            Vector3 mid = Vector3.Lerp(entry, goal, 0.6f);
            look = mid;
            float halfWide = Mathf.Atan(Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) * Width / Height) * Mathf.Rad2Deg;
            const float GoalDistance = 3.6f;

            Quaternion rot = room.transform.rotation;
            Vector3 size = room.Size;
            Vector3 origin = room.transform.position; // floor-top centre (room pivot)
            float roomUp = Mathf.Abs(Vector3.Dot(rot * Vector3.up, up)) > 0.5f ? size.y : Mathf.Min(size.x, size.z);
            float height = Mathf.Min(2.4f, Mathf.Max(1.2f, roomUp - 0.5f));

            Vector3 chosen = Vector3.zero;
            float score = float.MaxValue;
            for (int a = 0; a < 24; a++)
            {
                Vector3 dir = Quaternion.AngleAxis(a * 15f, up) * into;
                for (int k = 0; k < 5; k++)
                {
                    Vector3 p = goal + dir * (2f + 1.1f * k);
                    p = p - up * Vector3.Dot(p - origin, up) + up * height;
                    p = ClampInto(p, origin, rot, size, 0.6f);
                    if (Physics.CheckSphere(p, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 view = mid - p;
                    float s = Mathf.Abs(Vector3.Distance(p, goal) - GoalDistance);
                    if (!Clear(p, goal, ignore)) s += 20f;
                    if (!Clear(p, entry + into * 0.8f, ignore)) s += 4f;
                    // Both ends inside the horizontal view when looking at mid.
                    float flat(Vector3 v) => Vector3.Angle(Vector3.ProjectOnPlane(view, up), Vector3.ProjectOnPlane(v, up));
                    s += Mathf.Max(0f, flat(goal - p) - halfWide * 0.85f) * 0.3f;
                    s += Mathf.Max(0f, flat(entry - p) - halfWide * 0.85f) * 0.1f;
                    // Across the path rather than down it.
                    s += Mathf.Abs(Vector3.Dot(Vector3.ProjectOnPlane(view, up).normalized, into)) * 1.2f;
                    if (s < score) { score = s; chosen = p; }
                }
            }
            if (score == float.MaxValue) chosen = ClampInto(goal + up * height - into * 2f, origin, rot, size, 0.6f);
            return chosen;
        }

        static Vector3 ClampInto(Vector3 p, Vector3 origin, Quaternion rot, Vector3 size, float margin)
        {
            Vector3 local = Quaternion.Inverse(rot) * (p - origin);
            local.x = Mathf.Clamp(local.x, -size.x * 0.5f + margin, size.x * 0.5f - margin);
            local.y = Mathf.Clamp(local.y, margin, size.y - margin);
            local.z = Mathf.Clamp(local.z, -size.z * 0.5f + margin, size.z * 0.5f - margin);
            return origin + rot * local;
        }

        static bool Clear(Vector3 from, Vector3 to, MovableBody ignore)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.3f) return true;
            var hits = Physics.RaycastAll(from, d / len, len - 0.3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                if (ignore != null && h.collider.GetComponentInParent<MovableBody>() == ignore) continue;
                if (h.collider.name.StartsWith("Membrane_")) continue;
                return false;
            }
            return true;
        }

        void Aim(float dt)
        {
            if (m_Camera == null || Body == null || Room == null) return;
            Vector3 up = Room.CellGravity.sqrMagnitude > 0f ? -Room.CellGravity.normalized : Vector3.up;
            Vector3 target = Body.transform.position;
            m_Look = Vector3.Lerp(m_Look, target, 1f - Mathf.Exp(-dt * 4f));
            Vector3 fwd = m_Look - m_Camera.transform.position;
            if (fwd.sqrMagnitude < 1e-4f) return;
            m_Camera.transform.rotation = Quaternion.LookRotation(fwd, up);
        }

        void RenderInset()
        {
            if (m_Camera == null || Room == null) return;
            bool shown = m_Visibility != null && m_Visibility.ShowForCapture(Room.RoomId);
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = m_Texture };
                if (RenderPipeline.SupportsRenderRequest(m_Camera, request))
                    RenderPipeline.SubmitRenderRequest(m_Camera, request);
                else
                    m_Camera.Render();
            }
            finally
            {
                if (shown) m_Visibility.EndCapture();
            }
        }
    }
}
