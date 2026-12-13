using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Playtests
{
    // The two immutable source groups have unit scale and local +X along the run.
    // The builder bakes a separate pair of solids and visual-only previews per landing.
    public sealed class C8Window : MonoBehaviour, IInteractable, IFrameSession
    {
        public enum Piece { None, Stairs, Bridge }

        [System.Serializable]
        public class Option
        {
            public GameObject source, solid, preview, outline;
        }

        public string Id;
        public PlayerInputController input;
        public Camera overview;
        public Transform landing;
        public Option stairs, bridge;

        public Piece Current { get; private set; }
        // This landing owns the immutable unit-scale, +X snapshot. Returning just disables it.
        public Piece LastBorrowed { get; private set; }
        public Piece Selection { get; private set; }
        public bool Framing { get; private set; }
        public string ErrorKey { get; private set; }
        public Vector3 Conflict { get; private set; }
        public string Verb => Id + "  " + UiText.Get("c8.frame");
        public float ErrorUntil { get; private set; }
        public bool CanInteract => isActiveAndEnabled && !Framing && !GamePause.IsPaused &&
            input.Motor.IsGrounded && !input.Motor.InStasis;
        Option Of(Piece piece) => piece == Piece.Stairs ? stairs : piece == Piece.Bridge ? bridge : null;
        public GameObject Active => Of(Current)?.solid;

        void OnEnable() => GamePause.Changed += OnPause;
        void OnPause(bool paused) { if (paused) Cancel(); }

        void OnDisable()
        {
            GamePause.Changed -= OnPause;
            Cancel();
        }

        public void Interact()
        {
            if (!CanInteract) return;
            Framing = true;
            input.BeginFrame(this);
            input.Motor.EnterStasis();
            input.PlayerCamera.ViewCamera.enabled = false;
            overview.enabled = true;
            // Show the proposed result. The live support stays in the physics scene throughout.
            if (Active) SetVisible(Active, false);
            Select(Current == Piece.Stairs ? Piece.Bridge : Piece.Stairs);
        }

        static void SetVisible(GameObject group, bool visible)
        {
            foreach (var r in group.GetComponentsInChildren<Renderer>()) r.enabled = visible;
        }

        void Select(Piece piece)
        {
            Selection = piece;
            ErrorKey = null;
            stairs.preview.SetActive(piece == Piece.Stairs);
            stairs.outline.SetActive(piece == Piece.Stairs);
            bridge.preview.SetActive(piece == Piece.Bridge);
            bridge.outline.SetActive(piece == Piece.Bridge);
        }

        public void Cycle(int step)
        {
            if (!Framing || step == 0) return;
            if (Current == Piece.None) Select(Selection == Piece.Stairs ? Piece.Bridge : Piece.Stairs);
            else Select(Selection == Piece.None ? (Current == Piece.Stairs ? Piece.Bridge : Piece.Stairs) : Piece.None);
        }

        public void Cancel()
        {
            if (!Framing) return;
            Framing = false;
            Select(Piece.None);
            if (Active) SetVisible(Active, true);
            overview.enabled = false;
            if (!input) return;
            input.EndFrame(this);
            if (input.PlayerCamera) input.PlayerCamera.ViewCamera.enabled = true;
            if (input.Motor) input.Motor.ExitStasis();
        }

        public void Confirm()
        {
            if (Framing && TryCommit(Selection)) Cancel();
        }

        bool Reject(string key, Vector3 point)
        {
            ErrorKey = key;
            Conflict = point;
            ErrorUntil = Time.time + 2;
            return false;
        }

        // Windows and remote panels share the same transaction. Direct calls allow support tests away from the panel.
        public bool TryCommit(Piece next)
        {
            var motor = input.Motor;
            var old = Active;
            if (next == Current) return false;
            if (old && motor.GroundCollider && motor.GroundCollider.transform.IsChildOf(old.transform))
                return Reject("c8.support", motor.FeetPosition);

            var candidate = Of(next);
            if (candidate != null)
            {
                var capsule = motor.GetComponent<CapsuleCollider>();
                var obstacles = new System.Collections.Generic.List<BoxCollider>();
                foreach (var other in FindObjectsByType<C8Window>(FindObjectsSortMode.None))
                    if (other != this && other.Active)
                        obstacles.AddRange(other.Active.GetComponentsInChildren<BoxCollider>());
                // ComputePenetration needs live shapes. The source shapes are immutable
                // templates, shared by both landings. Each solid keeps its own baked state.
                Physics.SyncTransforms();
                var source = candidate.source.transform;
                foreach (var shape in source.GetComponentsInChildren<BoxCollider>())
                {
                    Vector3 p = landing.TransformPoint(source.InverseTransformPoint(shape.transform.position));
                    Quaternion q = landing.rotation * Quaternion.Inverse(source.rotation) * shape.transform.rotation;
                    if (Penetrates(shape, p, q, capsule)) return Reject("c8.blocked", p);
                    foreach (var c in obstacles)
                        if (Penetrates(shape, p, q, c)) return Reject("c8.overlap", p);
                }
            }

            if (old)
            {
                SetVisible(old, true);
                old.SetActive(false);
            }
            Current = next;
            if (candidate != null)
            {
                LastBorrowed = next;
                candidate.solid.SetActive(true);
            }
            ErrorKey = null;
            Physics.SyncTransforms();
            return true;
        }

        // Only used while resetting both windows, before placing the player on a fixed safe point.
        internal void RestoreSnapshot(Piece current, Piece last)
        {
            Cancel();
            stairs.solid.SetActive(current == Piece.Stairs);
            bridge.solid.SetActive(current == Piece.Bridge);
            Current = current;
            LastBorrowed = last;
            ErrorKey = null;
            ErrorUntil = 0;
        }

        static bool Penetrates(Collider a, Vector3 p, Quaternion q, Collider b) =>
            Physics.ComputePenetration(a, p, q, b, b.transform.position, b.transform.rotation,
                out _, out float depth) && depth > .0001f;
    }
}
