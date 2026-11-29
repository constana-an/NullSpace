using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 I-Dial: interactive sundial / moondial pedestal on H1_Island. Dormant until Night has fallen
    /// at least once (or at least one Night Star is lit), then lets the player toggle Day &lt;-&gt; Night directly
    /// without climbing back out to the crypt door.
    /// </summary>
    public sealed class NightDialInteractable : MonoBehaviour, IInteractable
    {
        public static readonly Vector3 DefaultLocalPosition = new Vector3(-3.2f, 9.0f, -3.6f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        static readonly Color DormantPlinth = new Color(0.13f, 0.125f, 0.12f, 1f);
        static readonly Color DormantDial = new Color(0.18f, 0.18f, 0.19f, 1f);
        static readonly Color DayToNightDial = new Color(0.92f, 0.72f, 0.32f, 1f);
        static readonly Color DayToNightEmission = new Color(0.65f, 0.45f, 0.12f, 1f);
        static readonly Color NightToDayDial = new Color(0.55f, 0.74f, 1.0f, 1f);
        static readonly Color NightToDayEmission = new Color(0.28f, 0.48f, 0.85f, 1f);

        NightDirector m_Night;
        Renderer m_DialRenderer;
        Material m_PlinthMat;
        Material m_DialMat;
        MaterialPropertyBlock m_Block;
        bool m_LastUnlocked;
        TimeOfDay m_LastTime = (TimeOfDay)(-1);

        public static NightDialInteractable CreateOnRoom(Transform roomRoot, NightDirector night)
        {
            if (roomRoot == null || night == null) return null;
            Transform existing = roomRoot.Find("NightDial_H1");
            if (existing != null) return existing.GetComponent<NightDialInteractable>();

            var root = new GameObject("NightDial_H1");
            root.transform.SetParent(roomRoot, false);
            root.transform.localPosition = DefaultLocalPosition;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(0.85f, 1.24f, 0.85f);

            var dial = root.AddComponent<NightDialInteractable>();
            dial.m_Night = night;
            dial.BuildGeometry();
            dial.RefreshVisual(force: true);
            return dial;
        }

        public bool IsUnlocked => m_Night != null && m_Night.IsDialUnlocked;

        public bool CanInteract => IsUnlocked;

        public string Verb
        {
            get
            {
                bool isNight = m_Night != null && m_Night.Clock != null && m_Night.Clock.Current == TimeOfDay.Night;
                return UiText.Get(isNight ? "verb.dialToDay" : "verb.dialToNight");
            }
        }

        public void Interact()
        {
            if (m_Night == null || !m_Night.ToggleFromDial()) return;
            RefreshVisual(force: true);
        }

        void Update()
        {
            RefreshVisual(force: false);
        }

        void OnDestroy()
        {
            if (m_PlinthMat != null) Destroy(m_PlinthMat);
            if (m_DialMat != null) Destroy(m_DialMat);
        }

        void BuildGeometry()
        {
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plinth.GetComponent<Collider>());
            plinth.name = "NightDial_Plinth";
            plinth.transform.SetParent(transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            plinth.transform.localScale = new Vector3(0.62f, 0.96f, 0.62f);
            var pr = plinth.GetComponent<Renderer>();
            if (pr != null && pr.sharedMaterial != null)
            {
                m_PlinthMat = new Material(pr.sharedMaterial);
                m_PlinthMat.SetColor(BaseColorId, DormantPlinth);
                if (m_PlinthMat.HasProperty("_Smoothness")) m_PlinthMat.SetFloat("_Smoothness", 0.14f);
                pr.sharedMaterial = m_PlinthMat;
            }

            var collar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(collar.GetComponent<Collider>());
            collar.name = "NightDial_Collar";
            collar.transform.SetParent(transform, false);
            collar.transform.localPosition = new Vector3(0f, 0.99f, 0f);
            collar.transform.localScale = new Vector3(0.70f, 0.06f, 0.70f);
            if (collar.TryGetComponent(out Renderer cr) && m_PlinthMat != null)
                cr.sharedMaterial = m_PlinthMat;

            var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(face.GetComponent<Collider>());
            face.name = "NightDial_Face";
            face.transform.SetParent(transform, false);
            face.transform.localPosition = new Vector3(0f, 1.07f, 0f);
            face.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            face.transform.localScale = new Vector3(0.56f, 0.03f, 0.56f);
            m_DialRenderer = face.GetComponent<Renderer>();
            if (m_DialRenderer != null && m_DialRenderer.sharedMaterial != null)
            {
                m_DialMat = new Material(m_DialRenderer.sharedMaterial);
                m_DialMat.EnableKeyword("_EMISSION");
                m_DialRenderer.sharedMaterial = m_DialMat;
            }
        }

        void RefreshVisual(bool force)
        {
            if (m_DialRenderer == null) return;
            bool unlocked = IsUnlocked;
            TimeOfDay time = m_Night != null && m_Night.Clock != null ? m_Night.Clock.Current : TimeOfDay.Day;
            if (!force && unlocked == m_LastUnlocked && time == m_LastTime) return;
            m_LastUnlocked = unlocked;
            m_LastTime = time;

            m_Block ??= new MaterialPropertyBlock();
            Color baseCol = !unlocked
                ? DormantDial
                : time == TimeOfDay.Night ? NightToDayDial : DayToNightDial;
            Color emissive = !unlocked
                ? Color.black
                : time == TimeOfDay.Night ? NightToDayEmission : DayToNightEmission;

            m_Block.SetColor(BaseColorId, baseCol);
            m_Block.SetColor(EmissionColorId, emissive);
            m_DialRenderer.SetPropertyBlock(m_Block);
        }
    }
}
