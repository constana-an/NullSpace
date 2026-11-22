using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §1.4 SCALE preview (greybox): the room's interior outline at the selected level (Signal Red; the current
    /// outline faint Ivory), every door's opening at that size, and in each door (as it is now) its target world size with the size of its
    /// partner — "1.1 m = 1.1" (Peach) when the connection will open, "1.1 m ≠ 2.2" (Signal Red) when it will be size
    /// locked. Lines use <c>SHD_PreviewLine</c> (drawn over everything); labels are the greybox world text, made by the
    /// generator (<see cref="Labels"/>, one per door of every scalable room) so the style's lettering material applies.
    /// </summary>
    public class RoomScalePreview : MonoBehaviour
    {
        const float SelectedWidth = 0.05f, OtherWidth = 0.025f, LabelInset = 0.25f;

        [SerializeField] Material lineMaterial;
        [SerializeField] List<TextMesh> labels = new List<TextMesh>();

        public Material LineMaterial { get => lineMaterial; set => lineMaterial = value; }
        public List<TextMesh> Labels => labels;
        public bool IsShowing => m_Used > 0;
        /// <summary>Label texts shown by the last <see cref="Show"/>, by socket id (tests).</summary>
        public IReadOnlyDictionary<string, string> LabelTexts => m_LabelTexts;

        readonly List<LineRenderer> m_Pool = new List<LineRenderer>();
        readonly Dictionary<string, string> m_LabelTexts = new Dictionary<string, string>();
        int m_Used, m_LabelsUsed;
        RoomGraphManager m_Graph;

        static Color Selected => NullSpacePalette.SignalRed;
        static Color Current => new Color(NullSpacePalette.Ivory.r, NullSpacePalette.Ivory.g, NullSpacePalette.Ivory.b, 0.45f);

        public void Show(RoomShell room, ScaleLevel target, IReadOnlyList<ScaleLevel> options, IReadOnlyDictionary<ScaleLevel, ScaleRejection> checks)
        {
            Hide();
            if (room == null) return;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            Vector3 root = room.transform.position;
            Quaternion rotation = room.transform.rotation;
            float now = room.ScaleFactor, to = RoomScaleMath.Factor(target), ratio = to / now;
            Vector3 size = room.AuthoredSize;

            DrawBox(root, rotation, size * now, Current, OtherWidth);
            DrawBox(root, rotation, size * to, Selected, SelectedWidth);
            foreach (DoorOpening door in room.Doors)
            {
                if (door.socket == null || (m_Graph != null && m_Graph.Graph.IsConcealed(door.socketId))) continue;
                Transform s = door.socket;
                Vector3 sill = RoomScaleMath.Carry(root, s.position, ratio);
                float w = door.width * ratio, h = door.height * ratio;
                Vector3 r = s.right * (w * 0.5f), u = s.up * h;
                DrawLoop(new[] { sill - r, sill + r, sill + r + u, sill - r + u }, Selected, SelectedWidth);
                // In the door as it is now (its wall; the nameplate sits above it): the target sill can land on the
                // player's own spot.
                Label(door.socketId, s.position + s.up * (door.height * 0.5f) - s.forward * (room.WallThickness * 0.5f + LabelInset),
                    Quaternion.LookRotation(s.forward, s.up), door.socketId, w, h);
            }
        }

        public void Hide()
        {
            for (int i = 0; i < m_Used; i++) m_Pool[i].enabled = false;
            m_Used = 0;
            foreach (TextMesh label in labels) if (label != null) label.gameObject.SetActive(false);
            m_LabelsUsed = 0;
            m_LabelTexts.Clear();
        }

        void Label(string socketId, Vector3 position, Quaternion rotation, string id, float width, float height)
        {
            string partner = m_Graph != null ? m_Graph.Graph.PartnerOf(id) : null;
            string text = $"{Metres(width)} m";
            Color colour = NullSpacePalette.Ivory;
            if (partner != null && m_Graph != null && !m_Graph.Graph.IsConcealed(partner))
            {
                Vector2 other = m_Graph.Graph.WorldOpeningSize(partner);
                bool match = RoomScaleMath.OpeningsMatch(new Vector2(width, height), other);
                text += (match ? " = " : " ≠ ") + Metres(other.x);
                colour = match ? NullSpacePalette.Peach : NullSpacePalette.SignalRed;
            }
            m_LabelTexts[socketId] = text;
            if (m_LabelsUsed >= labels.Count || labels[m_LabelsUsed] == null) return;
            TextMesh mesh = labels[m_LabelsUsed++];
            mesh.gameObject.SetActive(true);
            mesh.transform.SetPositionAndRotation(position, rotation);
            mesh.text = text;
            mesh.color = colour;
        }

        public static string Metres(float value) => value.ToString(Mathf.Abs(value - Mathf.Round(value)) < 0.01f ? "0" : "0.0#",
            System.Globalization.CultureInfo.InvariantCulture);

        void DrawBox(Vector3 root, Quaternion rotation, Vector3 size, Color colour, float width)
        {
            float x = size.x * 0.5f, y = size.y, z = size.z * 0.5f;
            Vector3 P(float a, float b, float c) => root + rotation * new Vector3(a, b, c);
            DrawLoop(new[] { P(-x, 0, -z), P(x, 0, -z), P(x, 0, z), P(-x, 0, z) }, colour, width);
            DrawLoop(new[] { P(-x, y, -z), P(x, y, -z), P(x, y, z), P(-x, y, z) }, colour, width);
            DrawLine(P(-x, 0, -z), P(-x, y, -z), colour, width);
            DrawLine(P(x, 0, -z), P(x, y, -z), colour, width);
            DrawLine(P(x, 0, z), P(x, y, z), colour, width);
            DrawLine(P(-x, 0, z), P(-x, y, z), colour, width);
        }

        void DrawLoop(Vector3[] points, Color colour, float width)
        {
            LineRenderer line = Next(colour, width);
            line.loop = true;
            line.positionCount = points.Length;
            line.SetPositions(points);
        }

        void DrawLine(Vector3 a, Vector3 b, Color colour, float width)
        {
            LineRenderer line = Next(colour, width);
            line.loop = false;
            line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
        }

        LineRenderer Next(Color colour, float width)
        {
            if (m_Used == m_Pool.Count)
            {
                var go = new GameObject("ScaleLine");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 2;
                if (lineMaterial != null) line.sharedMaterial = lineMaterial;
                m_Pool.Add(line);
            }
            LineRenderer result = m_Pool[m_Used++];
            result.enabled = true;
            result.startWidth = result.endWidth = width;
            result.startColor = result.endColor = colour;
            return result;
        }
    }
}
