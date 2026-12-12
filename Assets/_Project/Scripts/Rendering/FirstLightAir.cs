using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Rendering
{
    // One property per room, independent of the number of dust motes. A cut, an
    // undo or a focus change must not make the light jump to global shader time.
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class FirstLightAir : MonoBehaviour
    {
        static readonly int Breeze = Shader.PropertyToID("_Breeze");
        MaterialPropertyBlock properties;
        MeshRenderer air;
        public float Elapsed { get; private set; }

        void Awake()
        {
            air = GetComponent<MeshRenderer>();
            properties = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            if (GamePause.IsPaused || ComfortSettings.Rotation == RotationComfort.ReducedMotion || !air.isVisible) return;
            Elapsed += Time.deltaTime;
            properties.SetFloat(Breeze, Elapsed);
            air.SetPropertyBlock(properties);
        }
    }
}
