using UnityEngine;

namespace NullSpace.Playtests
{
    // The window at the summit looks back into the live entrance, including the player's current bridge.
    public sealed class C8GardenView : MonoBehaviour
    {
        public Transform player;
        public Camera entrance;
        public Renderer screen;
        RenderTexture texture;
        Material material;

        Camera viewer;
        readonly Plane[] planes = new Plane[6];

        // The opaque backing covers the south face. Only the north face, seen
        // from the terrace, can show the entrance. Test before allocating the RT.
        bool InView()
        {
            if (!player || player.position.z<50) return false;
            if (!viewer) viewer=player.GetComponentInChildren<Camera>();
            if (!viewer) return true;
            if (viewer.transform.position.z<=screen.transform.position.z) return false;
            GeometryUtility.CalculateFrustumPlanes(viewer,planes);
            return GeometryUtility.TestPlanesAABB(planes,screen.bounds);
        }

        void LateUpdate()
        {
            if (!InView())
            {
                entrance.enabled=false;
                return;
            }
            if (!texture)
            {
                texture=new RenderTexture(768,640,24);
                entrance.targetTexture=texture;
                material=screen.material;
                material.mainTexture=texture;
            }
            entrance.enabled=true;
        }

        void OnDestroy()
        {
            if (entrance) entrance.targetTexture=null;
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
        }
    }
}
