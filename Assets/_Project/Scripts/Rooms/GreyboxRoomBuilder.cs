using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Materials used per greybox part. Any entry may be null (renderer keeps the default material).</summary>
    public struct GreyboxMaterials
    {
        public Material Floor;
        public Material Wall;
        public Material DoorFrame;

        public Material For(GreyboxPart part)
        {
            switch (part)
            {
                case GreyboxPart.Floor: return Floor;
                case GreyboxPart.Ceiling: return Wall;
                case GreyboxPart.DoorFrame: return DoorFrame;
                default: return Wall;
            }
        }
    }

    /// <summary>
    /// Instantiates a greybox room hierarchy (GDD 7.5) from a <see cref="RoomLayout"/>:
    /// RoomRoot / Geometry, Collision, DoorSockets, GravityFrame, RotationPivot, InteractionPoints.
    /// Geometry holds renderers only; Collision holds simplified BoxColliders only (GDD 8.2).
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

        static Mesh s_CubeMesh;

        public static GameObject Build(RoomLayout room, GreyboxMaterials materials, Transform parent = null)
        {
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            var sockets = GreyboxRoomSolver.SolveSockets(room);

            var root = new GameObject(room.roomId);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = room.position;

            Transform geometry = CreateChild(root.transform, GeometryName);
            Transform collision = CreateChild(root.transform, CollisionName);
            Transform socketRoot = CreateChild(root.transform, DoorSocketsName);
            CreateChild(root.transform, GravityFrameName);
            CreateChild(root.transform, RotationPivotName);
            CreateChild(root.transform, InteractionPointsName);

            Mesh cube = GetCubeMesh();
            foreach (var box in boxes)
            {
                var visual = new GameObject(box.Name);
                visual.transform.SetParent(geometry, false);
                visual.transform.localPosition = box.Center;
                visual.transform.localScale = box.Size;
                visual.AddComponent<MeshFilter>().sharedMesh = cube;
                var renderer = visual.AddComponent<MeshRenderer>();
                Material mat = materials.For(box.Part);
                if (mat != null) renderer.sharedMaterial = mat;

                var col = new GameObject(box.Name);
                col.transform.SetParent(collision, false);
                col.transform.localPosition = box.Center;
                col.AddComponent<BoxCollider>().size = box.Size;
            }

            foreach (var socket in sockets)
            {
                Transform s = CreateChild(socketRoot, socket.SocketId);
                s.localPosition = socket.Position;
                s.localRotation = socket.Rotation;
            }

            return root;
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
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
