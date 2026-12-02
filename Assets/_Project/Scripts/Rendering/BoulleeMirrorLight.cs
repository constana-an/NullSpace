using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée shadow hall: while the camera is inside the hall, the scene's main (directional) light becomes
    /// the mirror's reflected sun: direction = <see cref="MirrorController.CurrentLight"/>, dimmed by the running turn's
    /// <see cref="MirrorController.LightFactor"/>, soft real-time shadows on. The casters (Blender piers), the pit-edge
    /// kit and the compiled shell (<c>_RealtimeSun</c>) take that light, so the real shadows on stone continue exactly
    /// where the shadow surface's CPU mask draws the bridge (same parallel light, same plane): one lighting. Outside the
    /// hall the light goes back to the style's shadowless sun. Presentation only (the surface never reads a shadow map).
    /// </summary>
    [DefaultExecutionOrder(70)]
    public sealed class BoulleeMirrorLight : MonoBehaviour
    {
        [SerializeField] Light mainLight;
        [SerializeField] MirrorController mirror;
        [SerializeField] Bounds hall;
        [SerializeField] Color colour = new Color(1f, 0.86f, 0.68f);
        [SerializeField] float intensity = 2.4f;
        [SerializeField] float shadowStrength = 1f;
        /// <summary>Ch5 night: a reflection that is not light (<see cref="MirrorController.HasLight"/> false: the moon
        /// outside the mirror's night window) keeps only this fraction, so it never reads as a working beam.</summary>
        [SerializeField] float unlitFactor = 0.15f;

        Quaternion m_Rotation;
        float m_Intensity;
        Color m_Colour;
        LightShadows m_Shadows;
        float m_ShadowStrength;
        bool m_Saved, m_Active;

        /// <summary>#64: the mirror light currently holding each main light (the level has one per mirror hall, all on
        /// the one main light). Walking or capturing straight from one hall into another hands the saved outside light
        /// over instead of saving the first hall's mirror sun as "outside", whatever order the lights run in.</summary>
        static readonly System.Collections.Generic.Dictionary<Light, BoulleeMirrorLight> s_Holder =
            new System.Collections.Generic.Dictionary<Light, BoulleeMirrorLight>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Holder.Clear();

        public bool Active => m_Active;
        public Light MainLight => mainLight;
        public Bounds Hall => hall;

        public void Configure(Light light, MirrorController controller, Bounds hallBounds, Color lightColour, float lightIntensity)
        {
            mainLight = light;
            mirror = controller;
            hall = hallBounds;
            colour = lightColour;
            intensity = lightIntensity;
        }

        /// <summary>C5M: the reflected light's look (the dome hall's night variant reflects the moon).</summary>
        public Color Colour => colour;
        public float Intensity => intensity;

        public void SetLook(Color lightColour, float lightIntensity)
        {
            colour = lightColour;
            intensity = lightIntensity;
        }

        void Save()
        {
            m_Rotation = mainLight.transform.rotation;
            m_Intensity = mainLight.intensity;
            m_Colour = mainLight.color;
            m_Shadows = mainLight.shadows;
            m_ShadowStrength = mainLight.shadowStrength;
            m_Saved = true;
        }

        void Restore()
        {
            if (!m_Saved || mainLight == null) return;
            mainLight.transform.rotation = m_Rotation;
            mainLight.intensity = m_Intensity;
            mainLight.color = m_Colour;
            mainLight.shadows = m_Shadows;
            mainLight.shadowStrength = m_ShadowStrength;
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null) EvaluateFor(cam.transform.position);
            else if (m_Active) Release();
        }

        /// <summary>
        /// The mirror sun on (eye inside the hall) or the saved light back (outside). Every frame for the camera; A9:
        /// also around a through-view capture (<see cref="BoulleeThroughViewRig"/>), after the night rig going in and
        /// before it coming back.
        /// </summary>
        public void EvaluateFor(Vector3 eye)
        {
            if (mainLight == null || mirror == null) return;
            bool inside = hall.Contains(eye);
            if (inside && !m_Active)
            {
                if (s_Holder.TryGetValue(mainLight, out BoulleeMirrorLight other) && other != null && other != this && other.m_Active)
                    TakeOver(other);
                else Save();
                s_Holder[mainLight] = this;
                m_Active = true;
            }
            else if (!inside && m_Active) Release();
            if (!m_Active) return;
            Vector3 light = mirror.CurrentLight;
            mainLight.transform.rotation = Quaternion.LookRotation(light, Mathf.Abs(light.y) > 0.99f ? Vector3.forward : Vector3.up);
            mainLight.intensity = mirror.HasLight ? intensity : intensity * unlitFactor;
            mainLight.color = colour;
            mainLight.shadows = LightShadows.Soft;
            mainLight.shadowStrength = shadowStrength;
        }

        /// <summary>The outside light another hall's mirror light saved, now this one's to restore.</summary>
        void TakeOver(BoulleeMirrorLight other)
        {
            m_Rotation = other.m_Rotation;
            m_Intensity = other.m_Intensity;
            m_Colour = other.m_Colour;
            m_Shadows = other.m_Shadows;
            m_ShadowStrength = other.m_ShadowStrength;
            m_Saved = other.m_Saved;
            other.m_Active = false;
        }

        void Release()
        {
            Restore();
            m_Active = false;
            if (mainLight != null && s_Holder.TryGetValue(mainLight, out BoulleeMirrorLight h) && h == this) s_Holder.Remove(mainLight);
        }

        void OnDisable()
        {
            if (m_Active) Release();
            m_Active = false;
        }
    }
}
