using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// c5-look3 r3 (lead 2026-11-30): when the player takes hold of a mirror's crank, the view turns once, smoothly, to a
    /// frame with the mirror and one place its light can land (and, where the stand allows, the crank's wheel low in the
    /// frame), so the player can follow the light while turning. Only cranks with a row in
    /// <c>Resources/MirrorCrankGuides.json</c>; none with "reduced motion" on (no cut either). The turn itself is
    /// <see cref="PlayerCamera.BeginGuide"/>: any look input ends it for good, and letting go of the crank (Interact / Esc,
    /// pause, reset, focus loss: every interruption lets go) cancels it. Nothing turns the view back. Runtime only
    /// (attached by <see cref="PuzzleDirector"/>); no level JSON, no colliders, no change to interaction or A / D turning.
    /// c5-p0 P0-2 (2026-11-30): once per mirror per save. The first grab that starts a guide records
    /// <see cref="SeenId"/> in <see cref="GameProgress"/> (saved at once, like the dome moment); later grabs of that
    /// mirror, after Reset Puzzle, a zone reset, a restart of the level or a reload, leave the view alone and keep only the
    /// crank's text hint. A guide that was cut short (look input, letting go) still counts as shown. New Game clears it
    /// (<see cref="GameProgress.ClearSeen"/>).
    /// </summary>
    public sealed class MirrorCrankGuide : MonoBehaviour
    {
        [Serializable] public class Row
        {
            public string level, mirror, crank, note;
            public float[] landing;
            public bool wheelLow;
            public float wheelHeight = 1f;
        }
        [Serializable] class Table { public Row[] guides; }

        /// <summary>Points must sit within this much of the frame's edge (normalised device coordinates).</summary>
        public const float Inside = 0.85f;
        /// <summary>Where the wheel may sit (normalised device y): in the lower part of the frame.</summary>
        public const float WheelTop = -0.35f, WheelBottom = -0.95f;

        static Row[] s_Rows;
        public static IReadOnlyList<Row> Rows
        {
            get
            {
                if (s_Rows == null)
                {
                    var asset = Resources.Load<TextAsset>("MirrorCrankGuides");
                    s_Rows = asset != null ? JsonUtility.FromJson<Table>(asset.text)?.guides ?? new Row[0] : new Row[0];
                }
                return s_Rows;
            }
        }

        /// <summary>The <see cref="GameProgress"/> one-shot id of a mirror's guide.</summary>
        public static string SeenId(string level, string mirror) => $"crankguide:{level}:{mirror}";

        /// <summary>Tests and shot tools: let a mirror's guide play again in this save.</summary>
        public static void Forget(string level, string mirror) => GameProgress.Current.ForgetSeen(SeenId(level, mirror));

        public static Row Find(string level, string mirror, string crank)
        {
            foreach (Row r in Rows)
                if (r.level == level && r.mirror == mirror && r.crank == crank) return r;
            return null;
        }

        MirrorController m_Mirror;
        PlayerCamera m_Camera;
        string m_Level;
        bool m_Mine;

        /// <summary>The last guide this mirror started: (yaw turn, target pitch, wheel in frame), for tests and logs.</summary>
        public Vector3 LastGuide { get; private set; }
        public bool LastWheelInFrame { get; private set; }
        public int GuidesStarted { get; private set; }

        public static void AttachAll(string levelId)
        {
            foreach (MirrorController m in FindObjectsByType<MirrorController>(FindObjectsSortMode.None))
            {
                bool any = false;
                foreach (Row r in Rows) any |= r.level == levelId && r.mirror == m.Id;
                if (!any || m.GetComponent<MirrorCrankGuide>() != null) continue;
                MirrorCrankGuide g = m.gameObject.AddComponent<MirrorCrankGuide>();
                g.m_Mirror = m;
                g.m_Level = levelId;
            }
        }

        void OnEnable()
        {
            if (m_Mirror == null) m_Mirror = GetComponent<MirrorController>();
            if (m_Mirror == null) return;
            m_Mirror.CrankGrabbed += OnGrabbed;
            m_Mirror.CrankReleased += OnReleased;
        }

        void OnDisable()
        {
            if (m_Mirror == null) return;
            m_Mirror.CrankGrabbed -= OnGrabbed;
            m_Mirror.CrankReleased -= OnReleased;
            OnReleased(m_Mirror);
        }

        void OnReleased(MirrorController _)
        {
            if (m_Mine && m_Camera != null) m_Camera.CancelGuide();
            m_Mine = false;
        }

        void OnGrabbed(MirrorController m)
        {
            m_Mine = false;
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion) return;
            if (GameProgress.Current.HasSeen(SeenId(m_Level, m.Id))) return;
            Row row = Find(m_Level, m.Id, m.CrankId);
            if (row == null || row.landing == null || row.landing.Length != 3 || m.PlatePivot == null) return;
            if (m_Camera == null) m_Camera = FindAnyObjectByType<PlayerCamera>();
            if (m_Camera == null || m_Camera.Body == null || m_Camera.ViewCamera == null) return;
            MirrorCrank crank = null;
            foreach (MirrorCrank c in m.Cranks) if (c != null && c.Id == m.CrankId) crank = c;
            if (crank == null) return;
            Vector3 wheel = crank.transform.position + m_Camera.Body.up * row.wheelHeight;
            Vector3 landing = new Vector3(row.landing[0], row.landing[1], row.landing[2]);
            if (!Solve(m_Camera, m.PlatePivot.position, landing, wheel, row.wheelLow, out float yaw, out float pitch, out bool wheelIn))
            {
                PlaytestLog.Emit($"{PlaytestLog.Prefix} crank_guide level={m_Level} mirror={m.Id} crank={m.CrankId} none");
                return;
            }
            m_Camera.BeginGuide(yaw, pitch);
            GameProgress.Current.MarkSeen(SeenId(m_Level, m.Id));
            m_Mine = true;
            GuidesStarted++;
            LastGuide = new Vector3(yaw, pitch, wheelIn ? 1f : 0f);
            LastWheelInFrame = wheelIn;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} crank_guide level={m_Level} mirror={m.Id} crank={m.CrankId} yaw={yaw:0} pitch={pitch:0} wheel={(wheelIn ? "low" : "out")}");
        }

        /// <summary>
        /// The smallest turn (yaw about the body's up from its forward, absolute pitch, positive = down) that frames the
        /// mirror and the landing inside <see cref="Inside"/>, and with <paramref name="wantWheel"/> also the wheel in the
        /// lower frame (falls back to mirror + landing when that is impossible). Pure projection at the camera's FOV and
        /// aspect; nothing is moved.
        /// </summary>
        public static bool Solve(PlayerCamera cam, Vector3 mirror, Vector3 landing, Vector3 wheel, bool wantWheel,
                                 out float bestYaw, out float bestPitch, out bool wheelIn)
        {
            Camera c = cam.ViewCamera;
            Transform body = cam.Body;
            Vector3 eye = c.transform.position, up = body.up, fwd0 = Vector3.ProjectOnPlane(body.forward, up).normalized;
            float tv = Mathf.Tan(cam.FieldOfView * 0.5f * Mathf.Deg2Rad), th = tv * Mathf.Max(0.5f, c.aspect);
            float limit = cam.Tuning.pitchLimit;
            bestYaw = bestPitch = 0f;
            wheelIn = false;
            float best = float.MaxValue;
            for (int pass = wantWheel ? 0 : 1; pass < 2 && best == float.MaxValue; pass++)
            {
                for (int yaw = -180; yaw < 180; yaw += 2)
                for (int pitch = -60; pitch <= 60; pitch += 1)
                {
                    if (Mathf.Abs(pitch) > limit) continue;
                    Quaternion yq = Quaternion.AngleAxis(yaw, up);
                    Vector3 f = yq * fwd0, r = Vector3.Cross(up, f).normalized;
                    Quaternion q = Quaternion.AngleAxis(pitch, r) * yq;
                    f = q * fwd0;
                    Vector3 u = Vector3.Cross(f, r);
                    if (!Ndc(eye, mirror, f, r, u, tv, th, out Vector2 a) || !Ndc(eye, landing, f, r, u, tv, th, out Vector2 b)) continue;
                    float edge = Mathf.Max(Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(a.y)), Mathf.Max(Mathf.Abs(b.x), Mathf.Abs(b.y)));
                    if (edge > Inside) continue;
                    if (pass == 0 && (!Ndc(eye, wheel, f, r, u, tv, th, out Vector2 w) || Mathf.Abs(w.x) > Inside || w.y > WheelTop || w.y < WheelBottom)) continue;
                    float score = edge + 0.004f * (Mathf.Abs(yaw) + Mathf.Abs(pitch - cam.Pitch));
                    if (score < best) { best = score; bestYaw = yaw; bestPitch = pitch; wheelIn = pass == 0; }
                }
            }
            return best < float.MaxValue;
        }

        static bool Ndc(Vector3 eye, Vector3 p, Vector3 f, Vector3 r, Vector3 u, float tv, float th, out Vector2 ndc)
        {
            Vector3 d = p - eye;
            float z = Vector3.Dot(d, f);
            ndc = z > 0.05f ? new Vector2(Vector3.Dot(d, r) / z / th, Vector3.Dot(d, u) / z / tv) : default;
            return z > 0.05f;
        }
    }
}
