using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Presentation of one solved room part (<see cref="BoxSpec"/>). <see cref="GreyboxRoomBuilder"/> owns structure and
    /// collision; a part renderer only decides what the part looks like.
    /// Contract (gameplay finds these by name):
    /// - create exactly one GameObject named <c>box.Name</c> under <paramref name="parent"/>, posed at the box
    ///   (centre, rotation) and carrying a <see cref="Renderer"/> on itself (membranes, door frames and the safety
    ///   band are recoloured at runtime through that renderer); children below it are free;
    /// - never add colliders: <see cref="GreyboxRoomBuilder"/> throws if the part count of colliders changes.
    /// </summary>
    public interface IRoomPartRenderer
    {
        /// <param name="openMembrane">The part is a membrane whose socket starts connected (open film).</param>
        GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane);
    }

    /// <summary>The greybox look: a unit cube (cylinder for axis discs) scaled to the box, one material per part.</summary>
    public sealed class GreyboxPartRenderer : IRoomPartRenderer
    {
        static Mesh s_CubeMesh;
        static Mesh s_CylinderMesh;

        readonly GreyboxMaterials m_Materials;

        public GreyboxPartRenderer(GreyboxMaterials materials) => m_Materials = materials;

        public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
        {
            var visual = new GameObject(box.Name);
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = box.Part == GreyboxPart.PlateSurface ? ProudPlateCenter(box) : box.Center;
            visual.transform.localRotation = box.Rotation;
            visual.transform.localScale = box.Size;
            visual.AddComponent<MeshFilter>().sharedMesh = box.Part == GreyboxPart.AxisDisc ? GetCylinderMesh() : GetCubeMesh();
            var renderer = visual.AddComponent<MeshRenderer>();
            Material mat = box.Part == GreyboxPart.FoldPanel && box.Name.Contains("_Crease_")
                ? m_Materials.FoldCrease : openMembrane ? m_Materials.MembraneOpen : m_Materials.For(box.Part);
            if (mat != null) renderer.sharedMaterial = mat;
            if (box.Part == GreyboxPart.Glass) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return visual;
        }

        /// <summary>Visual lift of a plate surface above the face it lies in (render only; the solver box stays flush).</summary>
        public const float PlateLift = 0.002f;

        /// <summary>
        /// The solver's plate box is flush with the face (its room-side face coplanar with the floor / wall surface),
        /// which z-fights in the greybox look. Move it along its thin axis towards the room so that face sits
        /// <see cref="PlateLift"/> proud. The plate lies inside the face slab, so "towards the room" is towards the
        /// room-local origin along that axis (floor: +y; ceiling: −y; walls: towards x / z = 0).
        /// </summary>
        public static Vector3 ProudPlateCenter(BoxSpec box)
        {
            Vector3 s = box.Size, c = box.Center; // the solver box spans [-thickness, 0] into the slab
            int axis = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
            c[axis] += c[axis] < 0f ? PlateLift : -PlateLift;
            return c;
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
