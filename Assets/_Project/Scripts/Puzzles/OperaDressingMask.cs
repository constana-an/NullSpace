using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public sealed class OperaDressingMask : MonoBehaviour, IInteractable
    {
        const string PlacedKey = "c7.opera.dressing.mask";
        const float PlaceTime = .72f;
        const float LampDelay = .1f;
        [SerializeField] Transform mask, stand;
        [SerializeField] Renderer[] lamps;
        [SerializeField] Material lit;
        Vector3 trayPosition;
        Quaternion trayRotation;
        bool placed;
        float elapsed;
        int lampsLit;

        public string Verb => UiText.Get("verb.returnMask");
        public bool CanInteract => !placed;

        public void Configure(Transform prop, Transform end, Renderer[] arc, Material glow)
        {
            mask = prop;
            stand = end;
            lamps = arc;
            lit = glow;
        }

        void Start()
        {
            trayPosition = mask.localPosition;
            trayRotation = mask.localRotation;
            if (!GameProgress.Current.HasSeen(PlacedKey)) return;
            placed = true;
            elapsed = PlaceTime + LampDelay * lamps.Length;
            Pose();
        }

        public void Interact()
        {
            if (!CanInteract) return;
            placed = true;
            GameProgress.Current.MarkSeen(PlacedKey);
        }

        void Update()
        {
            if (!placed || lampsLit == lamps.Length) return;
            elapsed += Time.deltaTime;
            Pose();
        }

        void Pose()
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / PlaceTime));
            mask.localPosition = Vector3.Lerp(trayPosition, stand.localPosition, t)
                + Vector3.up * (.17f * Mathf.Sin(Mathf.PI * t));
            mask.localRotation = Quaternion.Slerp(trayRotation, stand.localRotation, t);
            while (lampsLit < lamps.Length && elapsed >= PlaceTime + LampDelay * lampsLit)
                lamps[lampsLit++].sharedMaterial = lit;
        }
    }
}
