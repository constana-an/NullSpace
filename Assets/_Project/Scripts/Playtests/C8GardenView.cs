using UnityEngine;

namespace NullSpace.Playtests
{
    // The window at the summit looks back into the live entrance, including the player's current bridge.
    public sealed class C8GardenView : MonoBehaviour
    {
        public Transform player;
        public Camera entrance;
        public Renderer screen;
        public C8Courtyard court;
        bool visible;
        (C8Window.Piece, C8Window.Piece, C8Window.Piece, C8Window.Piece) captured;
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
            if (!viewer.isActiveAndEnabled) return false;
            if (viewer.transform.position.z<=screen.transform.position.z) return false;
            GeometryUtility.CalculateFrustumPlanes(viewer,planes);
            return GeometryUtility.TestPlanesAABB(planes,screen.bounds);
        }

        void LateUpdate()
        {
            if (!InView())
            {
                visible=false;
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
            // The fixed 42 m view reaches the first four landings. The player
            // can turn or move on the summit without changing that projection.
            // Refresh on every reveal, including after a restore or RT loss.
            if (!court)
            {
                entrance.enabled=true;
                return;
            }
            var pieces=(court.window.Current, court.secondWindow.Current,
                court.tunnel.Current, court.leaf.Current);
            entrance.enabled=!visible || !texture.IsCreated() || captured!=pieces;
            visible=true;
            captured=pieces;
        }

        void OnDisable()
        {
            visible=false;
            if (entrance) entrance.enabled=false;
        }

        void OnDestroy()
        {
            if (entrance) entrance.targetTexture=null;
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
        }
    }
}
