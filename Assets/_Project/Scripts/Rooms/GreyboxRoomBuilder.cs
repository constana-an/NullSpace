using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Materials used per greybox part. Any entry may be null (renderer keeps the default material).</summary>
    public struct GreyboxMaterials
    {
        public Material Floor;
        public Material Wall;
        public Material DoorFrame;
        public Material DoorFrameFixed;
        /// <summary>Sealed socket film (grey, solid).</summary>
        public Material Membrane;
        /// <summary>Connected socket film (Peach, walk-through trigger).</summary>
        public Material MembraneOpen;
        /// <summary>Ivory safety band paint and the lamp.</summary>
        public Material Band;
        /// <summary>Navy band lines.</summary>
        public Material BandLine;
        /// <summary>Signal Red axis discs.</summary>
        public Material AxisDisc;
        public Material Lamp;
        /// <summary>Window panes (transparent).</summary>
        public Material Glass;
        /// <summary>S10B exterior path tiles (glowing Peach, Unlit). Null falls back to <see cref="Lamp"/>.</summary>
        public Material PathTile;
        public Material FoldPanel, FoldFrame, FoldCrease;
        public Material ApertureFrame, SensorSurface;

        public Material For(GreyboxPart part)
        {
            switch (part)
            {
                case GreyboxPart.ApertureFrame: return ApertureFrame != null ? ApertureFrame : FoldFrame;
                case GreyboxPart.SensorSurface: return SensorSurface != null ? SensorSurface : Wall;
                case GreyboxPart.FoldPanel: return FoldPanel != null ? FoldPanel : Wall;
                case GreyboxPart.FoldFrame: return FoldFrame != null ? FoldFrame : DoorFrame;
                case GreyboxPart.CutPanel: return Wall;
                case GreyboxPart.CutCover: return DoorFrameFixed; // a dark (Navy) board
                case GreyboxPart.Floor: return Floor;
                case GreyboxPart.Ceiling: return Wall;
                case GreyboxPart.DoorFrame: return DoorFrame;
                case GreyboxPart.DoorFrameFixed:
                case GreyboxPart.WindowFrame: return DoorFrameFixed;
                case GreyboxPart.Glass: return Glass;
                case GreyboxPart.Membrane: return Membrane;
                case GreyboxPart.SafetyBand: return Band;
                case GreyboxPart.Lamp: return Lamp;
                case GreyboxPart.BandLine: return BandLine;
                case GreyboxPart.AxisDisc: return AxisDisc;
                case GreyboxPart.Fixture:
                case GreyboxPart.PlateSurface: return Wall; // SYS-13/14: fixtures render like the wall by default
                case GreyboxPart.Gatehouse:
                case GreyboxPart.GatehouseFacade: return Wall;
                case GreyboxPart.PathTile: return PathTile != null ? PathTile : Lamp;
                default: return Wall;
            }
        }
    }

    /// <summary>
    /// Instantiates a greybox room hierarchy (GDD 7.5) from a <see cref="RoomLayout"/>:
    /// RoomRoot / Geometry, Collision, DoorSockets, GravityFrame, RotationPivot, InteractionPoints.
    /// Geometry holds renderers only; Collision holds simplified BoxColliders only (GDD 8.2) for structure parts
    /// (paint and lamps have none). The root carries a <see cref="RoomShell"/>; RotationPivot sits at the volume
    /// centre (GDD v1.1 §1.3.2).
    /// Works in edit mode (scene generation) and play mode (tests).
    /// What each part looks like is delegated to an <see cref="IRoomPartRenderer"/> (the presentation layer); this class
    /// owns the hierarchy, colliders, sockets and shell, so a different look can never change collision.
    /// </summary>
    public static class GreyboxRoomBuilder
    {
        public const string GeometryName = "Geometry";
        public const string CollisionName = "Collision";
        public const string DoorSocketsName = "DoorSockets";
        public const string GravityFrameName = "GravityFrame";
        public const string RotationPivotName = "RotationPivot";
        public const string InteractionPointsName = "InteractionPoints";

        public const string SafetyBandName = "SafetyBand";

        public const string MembranePrefix = "Membrane_";

        /// <param name="bandEyeHeight">Eye height the painted safety band is sized for (player tuning).</param>
        /// <param name="connectedSockets">Sockets that start connected (open film); every other socket starts sealed.</param>
        public static GameObject Build(RoomLayout room, GreyboxMaterials materials, Transform parent = null,
            float bandEyeHeight = GreyboxRoomSolver.DefaultBandEyeHeight, ICollection<string> connectedSockets = null)
            => BuildWith(room, new GreyboxPartRenderer(materials), parent, bandEyeHeight, connectedSockets);

        /// <param name="partRenderer">Presentation of each part; see the contract on <see cref="IRoomPartRenderer"/>.</param>
        public static GameObject BuildWith(RoomLayout room, IRoomPartRenderer partRenderer, Transform parent = null,
            float bandEyeHeight = GreyboxRoomSolver.DefaultBandEyeHeight, ICollection<string> connectedSockets = null)
        {
            var boxes = GreyboxRoomSolver.SolveBoxes(room, bandEyeHeight);
            var sockets = GreyboxRoomSolver.SolveSockets(room);

            var root = new GameObject(room.roomId);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = room.position;

            Transform geometry = CreateChild(root.transform, GeometryName);
            Transform collision = CreateChild(root.transform, CollisionName);
            Transform socketRoot = CreateChild(root.transform, DoorSocketsName);
            CreateChild(root.transform, GravityFrameName);
            CreateChild(root.transform, RotationPivotName).localPosition = room.LocalPivot;
            Transform interaction = CreateChild(root.transform, InteractionPointsName);
            // Band paint and lines are grouped so the rotation feedback can flash them together.
            Transform band = room.IsRotatable ? CreateChild(geometry, SafetyBandName) : null;

            foreach (var box in boxes)
            {
                bool isBand = box.Part == GreyboxPart.SafetyBand || box.Part == GreyboxPart.BandLine;
                bool openMembrane = box.Part == GreyboxPart.Membrane && connectedSockets != null
                                    && connectedSockets.Contains(box.Name.Substring(MembranePrefix.Length));
                RenderPart(partRenderer, box, isBand && band != null ? band : geometry, openMembrane);
                if (box.Part == GreyboxPart.FoldPanel || box.Part == GreyboxPart.FoldFrame)
                {
                    string prefix = box.Part == GreyboxPart.FoldPanel ? "FoldPanel_" : "FoldFrame_";
                    bool folded = room.doors.Exists(d => d.IsFold && connectedSockets != null
                        && connectedSockets.Contains(d.socketId) && (box.Name == prefix + d.socketId
                        || box.Name.StartsWith(prefix + d.socketId + "_", System.StringComparison.Ordinal)));
                    geometry.Find(box.Name).GetComponent<Renderer>().enabled = box.Part == GreyboxPart.FoldFrame ? folded : !folded;
                }
                if (box.Part == GreyboxPart.Membrane && room.doors.Exists(d => d.IsFold && box.Name == MembranePrefix + d.socketId))
                    geometry.Find(box.Name).GetComponent<Renderer>().enabled = openMembrane;

                if (box.Name.StartsWith("CutEdge_", System.StringComparison.Ordinal))
                    geometry.Find(box.Name).GetComponent<Renderer>().enabled = false;

                if (!box.HasCollider) continue;
                var col = new GameObject(box.Name);
                col.transform.SetParent(collision, false);
                col.transform.localPosition = box.Center;
                col.AddComponent<BoxCollider>().size = box.CollisionSize; // visual may be larger (door frames, #33)
                if (box.Part == GreyboxPart.Glass) col.AddComponent<WindowGlass>();
                if (openMembrane) col.SetActive(false);
            }

            var openings = new List<DoorOpening>();
            // Names are room-local ("<room>-<n>"), so the room alone fixes them; initial links need the whole level and
            // are seeded by LevelGameplayBuilder (DoorNameplate.SeedLinks), then kept live by DoorNameplate at runtime.
            var labelLevel = new LevelLayout { levelId = room.roomId, rooms = new List<RoomLayout> { room } };
            var displayNames = DoorLabels.DisplayNames(labelLevel);
            foreach (var socket in sockets)
            {
                Transform s = CreateChild(socketRoot, socket.SocketId);
                s.localPosition = socket.Position;
                s.localRotation = socket.Rotation;
                DoorLayout door = room.FindDoorOrFace(socket.SocketId); // Ch6 §3.3: standing-door faces too
                openings.Add(new DoorOpening { socketId = socket.SocketId, socket = s, width = door.width, height = door.height });
                AddGateSign(s, door, FaceDepth(room, door));
                AddNameplate(s, room, door, displayNames);
                if (door.concealed) ApplyConcealedLook(geometry, collision, s, door.socketId, true);
            }

            // SYS-13/14: a bare <plateId> anchor per tray plate under InteractionPoints (Phase 2 hangs PressurePlate
            // on it; Phase 1 creates only the object, posed at the inner frame centre, facing the room) and the
            // shell's fixture list for Phase 2's rotation × object checks.
            var fixtures = new List<RoomFixture>(room.fixtures.Count);
            foreach (var fixture in room.fixtures)
            {
                if (fixture.IsSensor) continue;
                if (fixture.HasPlate)
                {
                    var tray =GreyboxRoomSolver.GetTrayGeometry(room, fixture);
                    var plate = new GameObject(fixture.plate.id); // the id carries its own prefix (e.g. Plate_R_01)
                    plate.transform.SetParent(interaction, false);
                    plate.transform.localPosition = tray.InnerCenter;
                    plate.transform.localRotation = Quaternion.LookRotation(tray.InwardNormal, tray.Vertical);
                }
                string anchorName = fixture.IsTray ? $"Fixture_{fixture.id}_Top" : $"Fixture_{fixture.id}";
                fixtures.Add(new RoomFixture
                {
                    Id = fixture.id,
                    IsTray = fixture.IsTray,
                    Transform = collision.Find(anchorName),
                });
            }

            foreach (ApertureLayout aperture in room.apertures)
            {
                Transform anchor = CreateChild(interaction, "Aperture_" + aperture.id);
                anchor.localPosition = GreyboxRoomSolver.ApertureCenter(room, aperture);
                Vector3 normal = FaceGeometry.Normal(aperture.Side);
                anchor.localRotation = Quaternion.LookRotation(normal, Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up);
            }

            // Last: Configure places the root around the cell centre (initial quarter turns), with all children built.
            Vector3 cellCenter = parent != null ? parent.TransformPoint(room.CellCenter) : room.CellCenter;
            root.AddComponent<RoomShell>().Configure(room, cellCenter, collision, openings, fixtures);
            return root;
        }

        /// <summary>
        /// Ch5 §2.3: a concealed doorway reads as wall — the wall infill (<see cref="GreyboxRoomSolver.ConcealPanelPrefix"/>,
        /// renderer in Geometry and collider in Collision) is shown, the frame (<c>DoorFrame_&lt;id&gt;_*</c>), the membrane
        /// renderer and the socket's nameplate / gate sign are hidden; revealed is the exact opposite. Generation applies the
        /// concealed state; at runtime <see cref="RoomGraphManager"/> calls this whenever the socket state changes. The
        /// membrane collider is not touched here (it follows traversability as for every door).
        /// </summary>
        public static void ApplyConcealedLook(Transform geometry, Transform collision, Transform socket, string socketId, bool concealed)
        {
            string frame = $"DoorFrame_{socketId}_", membrane = MembranePrefix + socketId, panel = GreyboxRoomSolver.ConcealPanelPrefix + socketId;
            if (geometry != null)
                foreach (Transform child in geometry)
                {
                    if (child.name == panel) child.gameObject.SetActive(concealed);
                    else if ((child.name == membrane || child.name.StartsWith(frame, System.StringComparison.Ordinal))
                             && child.TryGetComponent(out Renderer renderer)) renderer.enabled = !concealed;
                }
            Transform collider = collision != null ? collision.Find(panel) : null;
            if (collider != null) collider.gameObject.SetActive(concealed);
            if (socket != null)
                foreach (Transform child in socket)
                    if (child.name == NameplateName || child.name == GateSignName) child.gameObject.SetActive(!concealed);
        }

        /// <summary>Name of the Ch2 greybox pass-rule marker under a socket (only for non-default doors).</summary>
        public const string GateSignName = "GateSign";

        public const string NameplateName = "Nameplate";
        public const string NameplateNameLine = "Name", NameplateLinkLine = "Link";
        /// <summary>Nameplate block (board) size and letter heights, metres (2026-11-10 playtest: readable across a room).</summary>
        public const float NameplateWidth = 1.3f, NameplateHeight = 0.9f, NameplateNameSize = 0.4f, NameplateLinkSize = 0.26f;

        static void AddNameplate(Transform socket, RoomLayout room, DoorLayout door,
            Dictionary<string, string> names)
        {
            if (door.IsCut) return;
            float y = door.height + door.frameThickness + 0.35f;
            string gate = GateSignText(door);
            if (gate != null)
            {
                int lines = gate.Split('\n').Length;
                y = Mathf.Max(y, door.height + door.frameThickness + 0.22f + lines * 0.1f + 0.15f);
            }

            // Distance from the sill to each face edge along door-up, including offset hatches and rotated doors.
            Vector3 up = door.LocalUp;
            float extent = Vector3.Dot(room.size * 0.5f, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
            float sill = Vector3.Dot(socket.localPosition - room.LocalPivot, up);
            float farEdge = extent - sill, below = extent + sill;
            float x = 0f;
            bool above = y + NameplateHeight <= farEdge - 0.1f;
            if (!above)
            {
                if (below >= NameplateHeight + 0.1f) y = -(NameplateHeight * 0.5f + 0.05f);
                else { x = door.width * 0.5f + door.frameThickness + NameplateWidth * 0.5f + 0.1f; y = door.height * 0.5f; }
            }

            Transform plate = CreateChild(socket, NameplateName);
            plate.localPosition = new Vector3(x, y, -(FaceDepth(room, door) * 0.5f + 0.02f));
            plate.localRotation = Quaternion.identity;
            // Above: block bottom at y. Below/beside: block centred on the position. The style layer adds the board.
            float centre = above ? NameplateHeight * 0.5f : 0f;
            AddNameplateText(plate, NameplateNameLine, names[door.socketId], NameplateNameSize, centre + 0.16f);
            TextMesh link = AddNameplateText(plate, NameplateLinkLine, DoorNameplate.Unlinked, NameplateLinkSize, centre - 0.2f);
            plate.gameObject.AddComponent<DoorNameplate>().Configure(door.socketId, link);
        }

        /// <summary>Depth of the wall a door's signs sit in front of: the wall, or a standing door's panel (Ch6 §3.3).</summary>
        static float FaceDepth(RoomLayout room, DoorLayout door) =>
            door.IsStandingFace ? StandingDoorLayout.PanelThickness : room.wallThickness;

        static TextMesh AddNameplateText(Transform plate, string name, string text, float height, float y)
        {
            Transform line = CreateChild(plate, name);
            line.localPosition = new Vector3(0f, y, 0f);
            var mesh = line.gameObject.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = height / 6.4f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = NullSpace.Core.NullSpacePalette.Navy;
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }

        /// <summary>
        /// Ch2 §5 greybox placeholder: a text plate above the lintel, on the room side, readable from inside the room
        /// ("BOX ONLY" / "PLAYER ONLY" / "MAX 0.5 m"). Child of the socket, so it turns with the shell. Plain doors get
        /// nothing (existing scenes are unchanged). Renderer only, no collider. The art line replaces the look.
        /// </summary>
        static void AddGateSign(Transform socket, DoorLayout door, float wallThickness)
        {
            string text = GateSignText(door);
            if (text == null) return;
            var go = new GameObject(GateSignName);
            go.transform.SetParent(socket, false);
            go.transform.localPosition = new Vector3(0f, door.height + door.frameThickness + 0.22f, -(wallThickness * 0.5f + 0.02f));
            go.transform.localRotation = Quaternion.identity; // read by someone looking out through the door (+Z)
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = 0.2f / 6.4f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = NullSpace.Core.NullSpacePalette.SignalRed;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The greybox marker text for a door's pass rule, or null for a plain door.</summary>
        public static string GateSignText(DoorLayout door)
        {
            string type = door.PassRule == DoorPasses.ObjectOnly ? "BOX ONLY"
                : door.PassRule == DoorPasses.PlayerOnly ? "PLAYER ONLY" : null;
            string size = door.maxObjectSize > 0f ? "MAX " + door.maxObjectSize.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + " m" : null;
            if (type != null && size != null) return type + "\n" + size;
            return type ?? size;
        }

        static void RenderPart(IRoomPartRenderer partRenderer, BoxSpec box, Transform parent, bool openMembrane)
        {
            GameObject visual = partRenderer.RenderPart(box, parent, openMembrane);
            if (visual == null || visual.name != box.Name || visual.transform.parent != parent || visual.GetComponent<Renderer>() == null)
                throw new System.InvalidOperationException(
                    $"{partRenderer.GetType().Name} broke the part contract for '{box.Name}': it must create one GameObject " +
                    "with that name under the given parent, with a Renderer on itself.");
            if (visual.GetComponentInChildren<Collider>(true) != null)
                throw new System.InvalidOperationException(
                    $"{partRenderer.GetType().Name} added a collider to '{box.Name}'; presentation must not touch collision.");
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
