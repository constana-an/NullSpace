using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Playtests
{
    // The builder bakes a separate pair of solids and visual-only previews per landing.
    public sealed class C8Window : MonoBehaviour, IInteractable, IFrameSession
    {
        public enum Piece { None, Stairs, Bridge, Stone, Passage, Leaf }

        [System.Serializable]
        public class Option
        {
            public GameObject source, solid, preview, outline;
            public float width;
            public Vector3 focalPoint;
        }

        public string Id;
        public PlayerInputController input;
        public Camera overview;
        public Transform landing;
        public Option stairs, bridge;

        public Camera detail;
        public Option[] crops;
        public bool Zoom => crops != null && crops.Length > 0;
        public static string NameKey(Piece p) => p switch {
            Piece.Stairs => "c8.stairs", Piece.Bridge => "c8.bridge", Piece.Stone => "c8.stone",
            Piece.Passage => "c8.passage", Piece.Leaf => "c8.leaf", _ => "c8.return"
        };
        public Piece Current { get; private set; }
        public Piece LastBorrowed { get; private set; }
        public Piece Selection { get; private set; }
        public bool Framing { get; private set; }
        public string ErrorKey { get; private set; }
        public Vector3 Conflict { get; private set; }
        public string Verb => Id + "  " + UiText.Get("c8.frame");
        public float ErrorUntil { get; private set; }
        public bool CanInteract => isActiveAndEnabled && !Framing && !GamePause.IsPaused &&
            input.Motor.IsGrounded && !input.Motor.InStasis;
        public Option Of(Piece piece)
        {
            if (!Zoom) return piece == Piece.Stairs ? stairs : piece == Piece.Bridge ? bridge : null;
            int index = (int)piece - (int)Piece.Stone;
            return index >= 0 && index < crops.Length ? crops[index] : null;
        }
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
            if (Zoom) Select(Current == Piece.None ? Piece.Stone : Current);
            else Select(Current == Piece.Stairs ? Piece.Bridge : Piece.Stairs);
        }

        static void SetVisible(GameObject group, bool visible)
        {
            foreach (var r in group.GetComponentsInChildren<Renderer>()) r.enabled = visible;
        }

        void Select(Piece piece)
        {
            Selection = piece;
            ErrorKey = null;
            void Toggle(Option o, bool show)
            {
                o.preview.SetActive(show);
                o.outline.SetActive(show);
            }
            if (Zoom)
            {
                var focus = Of(piece);
                foreach (var crop in crops) Toggle(crop, crop == focus);
                detail.enabled = Framing;
                if (Framing)
                {
                    focus ??= Of(Current);
                    detail.orthographicSize = focus.width * .76f;
                    detail.transform.rotation = Quaternion.Euler(piece == Piece.Leaf ? 9 : 4,180,0);
                    detail.transform.position = focus.focalPoint - detail.transform.forward * 5;
                }
            }
            else
            {
                Toggle(stairs,piece == Piece.Stairs);
                Toggle(bridge,piece == Piece.Bridge);
            }
        }

        public void Cycle(int step)
        {
            if (!Framing || step == 0) return;
            if (Zoom)
            {
                int index = Selection == Piece.None ? -1 : (int)Selection - (int)Piece.Stone;
                index = Mathf.Clamp(index + System.Math.Sign(step), Current == Piece.None ? 0 : -1, crops.Length-1);
                Select(index < 0 ? Piece.None : Piece.Stone + index);
                return;
            }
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
            if (Framing && (Selection == Current || TryCommit(Selection))) Cancel();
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
            if (next != Piece.None && candidate == null) return false;
            if (candidate != null)
            {
                var capsule = motor.GetComponent<CapsuleCollider>();
                var obstacles = new System.Collections.Generic.List<BoxCollider>();
                foreach (var other in FindObjectsByType<C8Window>(FindObjectsSortMode.None))
                    if (other != this && other.Active)
                        obstacles.AddRange(other.Active.GetComponentsInChildren<BoxCollider>());
                // Query the baked boxes at their actual world size, including the crop scale.
                // Keep the candidate inactive until every shape passes the check.
                Physics.SyncTransforms();
                foreach (var shape in candidate.solid.GetComponentsInChildren<BoxCollider>(true))
                {
                    var t = shape.transform;
                    Vector3 p = t.TransformPoint(shape.center);
                    var half = Vector3.Scale(shape.size,t.lossyScale)*.5f - Vector3.one*.0001f;
                    foreach (var hit in Physics.OverlapBox(p,half,t.rotation,~0,QueryTriggerInteraction.Ignore))
                    {
                        if (hit == capsule) return Reject("c8.blocked",p);
                        if (hit is BoxCollider box && obstacles.Contains(box)) return Reject("c8.overlap",p);
                    }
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
            if (Zoom)
            {
                foreach (var crop in crops) crop.solid.SetActive(crop == Of(current));
            }
            else
            {
                stairs.solid.SetActive(current == Piece.Stairs);
                bridge.solid.SetActive(current == Piece.Bridge);
            }
            Current = current;
            LastBorrowed = last;
            ErrorKey = null;
            ErrorUntil = 0;
        }
    }
}
