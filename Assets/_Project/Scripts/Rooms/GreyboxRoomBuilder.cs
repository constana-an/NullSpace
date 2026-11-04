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

        public Material For(GreyboxPart part)
        {
            switch (part)
            {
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

        static Mesh s_CubeMesh;
        static Mesh s_CylinderMesh;

        public const string MembranePrefix = "Membrane_";

        /// <param name="bandEyeHeight">Eye height the painted safety band is sized for (player tuning).</param>
        /// <param name="connectedSockets">Sockets that start connected (open film); every other socket starts sealed.</param>
        public static GameObject Build(RoomLayout room, GreyboxMaterials materials, Transform parent = null,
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
            CreateChild(root.transform, InteractionPointsName);
            // Band paint and lines are grouped so the rotation feedback can flash them together.
            Transform band = room.IsRotatable ? CreateChild(geometry, SafetyBandName) : null;

            foreach (var box in boxes)
            {
                bool isBand = box.Part == GreyboxPart.SafetyBand || box.Part == GreyboxPart.BandLine;
                var visual = new GameObject(box.Name);
                visual.transform.SetParent(isBand && band != null ? band : geometry, false);
                visual.transform.localPosition = box.Center;
                visual.transform.localRotation = box.Rotation;
                visual.transform.localScale = box.Size;
                visual.AddComponent<MeshFilter>().sharedMesh = box.Part == GreyboxPart.AxisDisc ? GetCylinderMesh() : GetCubeMesh();
                var renderer = visual.AddComponent<MeshRenderer>();
                bool openMembrane = box.Part == GreyboxPart.Membrane && connectedSockets != null
                                    && connectedSockets.Contains(box.Name.Substring(MembranePrefix.Length));
                Material mat = openMembrane ? materials.MembraneOpen : materials.For(box.Part);
                if (mat != null) renderer.sharedMaterial = mat;
                if (box.Part == GreyboxPart.Glass) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (!box.HasCollider) continue;
                var col = new GameObject(box.Name);
                col.transform.SetParent(collision, false);
                col.transform.localPosition = box.Center;
                col.AddComponent<BoxCollider>().size = box.Size;
                if (box.Part == GreyboxPart.Glass) col.AddComponent<WindowGlass>();
                if (openMembrane) col.SetActive(false);
            }

            var openings = new List<DoorOpening>();
            foreach (var socket in sockets)
            {
                Transform s = CreateChild(socketRoot, socket.SocketId);
                s.localPosition = socket.Position;
                s.localRotation = socket.Rotation;
                DoorLayout door = room.doors.Find(d => d.socketId == socket.SocketId);
                openings.Add(new DoorOpening { socketId = socket.SocketId, socket = s, width = door.width, height = door.height });
            }

            // Last: Configure places the root around the cell centre (initial quarter turns), with all children built.
            Vector3 cellCenter = parent != null ? parent.TransformPoint(room.CellCenter) : room.CellCenter;
            root.AddComponent<RoomShell>().Configure(room, cellCenter, collision, openings);
            return root;
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Mesh GetCylinderMesh()
        {
            if (s_CylinderMesh != null) return s_CylinderMesh;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            s_CylinderMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return s_CylinderMesh;
        }

        static Mesh GetCubeMesh()
        {
            if (s_CubeMesh != null) return s_CubeMesh;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s_CubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return s_CubeMesh;
        }
    }
}
