using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    // The rear station shares the H preview but changes only the source.
    public sealed class C8GardenAxis : MonoBehaviour, IInteractable
    {
        public C8Window window;
        public Collider rear;
        public GameObject shutter;
        public Transform pointer, turntable;
        public bool Open => !shutter.activeSelf;
        public bool Aligned { get; private set; }
        public bool CanInteract => window.CanInteract && window.input.Motor.GroundCollider == rear;
        public string Verb => UiText.Get("c8.axis");
        public void Interact()
        {
            if (CanInteract) window.FrameAxis();
        }

        internal void Set(bool open,bool aligned)
        {
            Aligned = aligned;
            shutter.SetActive(!open);
            Show(aligned);
            Physics.SyncTransforms();
        }

        internal void Show(bool aligned)
        {
            pointer.localRotation = Quaternion.Euler(0,0,aligned ? 0 : -90);
            turntable.localRotation = Quaternion.Euler(0,aligned ? 0 : 90,0);
        }
    }
}
