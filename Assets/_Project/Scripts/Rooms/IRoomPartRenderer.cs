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
            visual.transform.localPosition = box.Center;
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
