using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// c5-look3 (user 2026-11-29): at night a pool of moonlight, from the moon's coffer, picks out the hall's north-west
    /// landing (the outline the day shows as pale stone). The compiled shell takes no additional lights, so the pool is an
    /// analytic spot in SHD_Boullee_Compiled (globals); <see cref="propLight"/> is the same light for the Blender props.
    /// On only at night with the camera in the hall; off, the globals are zero. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class BoulleeHallAccents : MonoBehaviour
    {
        static readonly int PosId = Shader.PropertyToID("_BoulleePoolPos");
        static readonly int DirId = Shader.PropertyToID("_BoulleePoolDir");
        static readonly int ColourId = Shader.PropertyToID("_BoulleePoolColour");

        [SerializeField] Bounds hall;
        [SerializeField] Vector3 position;
        [SerializeField] Vector3 target;
        [SerializeField] float radius = 5f;          // of the pool, at the target
        [SerializeField] Color colour = Color.white; // HDR, as received
        [SerializeField] Light propLight;

        public bool On { get; private set; }

        public void Configure(Bounds hallBounds, Vector3 from, Vector3 to, float poolRadius, Color received, Light light)
        {
            hall = hallBounds;
            position = from;
            target = to;
            radius = poolRadius;
            colour = received;
            propLight = light;
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            On = cam != null && hall.Contains(cam.transform.position) && LevelTime.LevelCurrent == TimeOfDay.Night;
            if (propLight != null) propLight.enabled = On;
            if (!On) { Clear(); return; }
            Vector3 d = target - position;
            float cos = Mathf.Cos(Mathf.Atan2(radius, d.magnitude));
            d.Normalize();
            Shader.SetGlobalVector(PosId, position);
            Shader.SetGlobalVector(DirId, new Vector4(d.x, d.y, d.z, cos));
            Shader.SetGlobalVector(ColourId, new Vector4(colour.r, colour.g, colour.b, 1f));
        }

        void OnDisable()
        {
            On = false;
            Clear();
        }

        static void Clear() => Shader.SetGlobalVector(ColourId, Vector4.zero);
    }
}
