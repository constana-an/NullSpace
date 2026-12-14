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

        void LateUpdate()
        {
            if (!player || player.position.z<50)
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
