using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Playtests
{
    // The builder bakes a separate pair of solids and visual-only previews per landing.
    public sealed class C8Window : MonoBehaviour, IInteractable, IFrameSession
    {
        public enum Piece { None, Stairs, Bridge, Stone, Passage, Leaf, DayBack, Day, NightBack, Night, Pavilion, Single, GardenSide, Garden }

        [System.Serializable]
        public class Option
        {
            public GameObject source, solid, preview, outline;
            public float width;
            public Vector3 focalPoint;
        }

        internal System.Action<C8Window,string> Feedback;
        public string Id;
        public PlayerInputController input;
        public Camera overview;
        public Transform landing;
        public Option stairs, bridge;

        public Camera detail;
        public Option[] crops;
        public Piece first = Piece.Stone;
        public bool HasOptions => crops != null && crops.Length > 0;
        public bool Zoom => HasOptions && first == Piece.Stone;
        public bool Dial => first == Piece.DayBack;
        public Transform ring;
        public C8GardenAxis axis;
        public bool Turning { get; private set; }
        Piece Orientation => axis.Aligned ? Piece.Garden : Piece.GardenSide;

        internal void FrameAxis()
        {
            if (!axis || !axis.CanInteract) return;
            Turning = true;
            Interact();
        }
        bool turnHeld;
        bool forward;
        public static bool Reversed(Piece p) => p is Piece.NightBack or Piece.DayBack;
        public void ReadDial()
        {
            if (!Dial || !Framing || !input.HasFocus) return;
            var move = input.RawMove;
            bool held = Mathf.Abs(move.y) > .55f;
            if (held && !turnHeld && Mathf.Abs(move.x)<.5f && Selection != Piece.None)
            {
                forward = !forward;
                Select(Selection + (forward ? 1 : -1));
            }
            turnHeld = held;
        }
        public static string NameKey(Piece p) => p switch {
            Piece.Stairs => "c8.stairs", Piece.Bridge => "c8.bridge", Piece.Stone => "c8.stone",
            Piece.DayBack or Piece.Day => "c8.day", Piece.NightBack or Piece.Night => "c8.night",
            Piece.Pavilion => "c8.pavilion", Piece.Single => "c8.basin", Piece.GardenSide or Piece.Garden => "c8.garden",
            Piece.Passage => "c8.passage", Piece.Leaf => "c8.leaf", _ => "c8.return"
        };
        public Piece Current { get; private set; }
        public Piece LastBorrowed { get; private set; }
        public Piece Selection { get; private set; }
        public bool Framing { get; private set; }
        public string ErrorKey { get; private set; }
        /// <summary>For c8.blocked: which way to step clear, relative to the player's facing (c8.awayBack etc.).</summary>
        public string ErrorAway { get; private set; }
        public string ErrorText => ErrorKey == null ? "" :
            UiText.Get(ErrorKey) + (ErrorAway != null ? "  ·  " + UiText.Get(ErrorAway) : "");
        public Vector3 Conflict { get; private set; }
        public string Verb => UiText.Get("c8.frame") + "  ·  " + UiText.Get("c8.window", Id);
        public float ErrorUntil { get; private set; }
        public bool CanInteract => isActiveAndEnabled && !Framing && !GamePause.IsPaused &&
            input.Motor.IsGrounded && !input.Motor.InStasis;
        public Option Of(Piece piece)
        {
            if (!HasOptions) return piece == Piece.Stairs ? stairs : piece == Piece.Bridge ? bridge : null;
            int index = (int)piece - (int)first;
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
            turnHeld = true;
            forward = Current != Piece.None && !Reversed(Current);
            if (Turning) Select(Orientation);
            else if (axis && (Current == Piece.Garden || Current == Piece.GardenSide)) Select(Orientation);
            else if (HasOptions) Select(Current == Piece.None ? first : Current);
            else Select(Current == Piece.Stairs ? Piece.Bridge : Piece.Stairs);
        }

        static void SetVisible(GameObject group, bool visible)
        {
            foreach (var r in group.GetComponentsInChildren<Renderer>()) r.enabled = visible;
        }

        void Select(Piece piece)
        {
            Selection = piece;
            if (axis) axis.Show(Turning ? piece==Piece.Garden : axis.Aligned);
            ErrorKey = null;
            void Toggle(Option o, bool show)
            {
                o.preview.SetActive(show);
                o.outline.SetActive(show);
            }
            if (HasOptions)
            {
                if (ring)
                {
                    Piece shown = Framing && piece != Piece.None ? piece : Current;
                    ring.localRotation = Quaternion.Euler(0,0,shown == Piece.None || Reversed(shown) ? 180 : 0);
                }
                var focus = Of(piece);
                foreach (var crop in crops) Toggle(crop, crop == focus);
                if (!detail) return;
                detail.enabled = Framing;
                if (Framing)
                {
                    focus ??= Of(Current);
                    if (!Zoom)
                    {
                        detail.orthographicSize = Mathf.Max(focus.width,focus.width/detail.aspect);
                        detail.transform.position = focus.focalPoint - detail.transform.forward*16;
                        return;
                    }
                    detail.orthographicSize = Mathf.Max(focus.width * .76f, focus.width*.57f/detail.aspect);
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
            if (HasOptions)
            {
                if (axis)
                {
                    if (Turning) Select(Selection==Piece.Garden ? Piece.GardenSide : Piece.Garden);
                    else
                    {
                        int countH = Current==Piece.None ? 2 : 3;
                        int i = Selection==Piece.Single ? 0 : Selection==Piece.None ? 2 : 1;
                        i=(i+countH+System.Math.Sign(step))%countH;
                        Select(i==0 ? Piece.Single : i==1 ? Orientation : Piece.None);
                    }
                    return;
                }
                int stride = Dial ? 2 : 1;
                int index = Selection == Piece.None ? -1 : ((int)Selection - (int)first)/stride;
                int count = crops.Length/stride;
                int min = Current == Piece.None ? 0 : -1;
                index += System.Math.Sign(step);
                if (Zoom) index = Mathf.Clamp(index,min,count-1);
                else if (index >= count) index = min;
                else if (index < min) index = count-1;
                Select(index < 0 ? Piece.None : first + index*stride + (Dial && forward ? 1 : 0));
                return;
            }
            if (Current == Piece.None) Select(Selection == Piece.Stairs ? Piece.Bridge : Piece.Stairs);
            else Select(Selection == Piece.None ? (Current == Piece.Stairs ? Piece.Bridge : Piece.Stairs) : Piece.None);
        }

        public void Cancel()
        {
            if (!Framing) return;
            Turning = false;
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
            if (Framing && Turning)
            {
                axis.Set(true,Selection==Piece.Garden);
                Feedback?.Invoke(this,"turn");
                Cancel();
                return;
            }
            if (Framing && (Selection == Current || TryCommit(Selection))) Cancel();
        }

        // Playtest 2026-12-19: "move out of the way" did not say which way. Take the shortest way off the ground
        // footprint of the piece that would land on the player, named relative to where the player faces.
        static string Away(PlayerMotor motor, Transform shape, Vector3 center, Vector3 half)
        {
            var r = Matrix4x4.Rotate(shape.rotation);
            float ex = Mathf.Abs(r.m00)*half.x + Mathf.Abs(r.m01)*half.y + Mathf.Abs(r.m02)*half.z;
            float ez = Mathf.Abs(r.m20)*half.x + Mathf.Abs(r.m21)*half.y + Mathf.Abs(r.m22)*half.z;
            var feet = motor.FeetPosition;
            float dx = feet.x - center.x, dz = feet.z - center.z;
            Vector3 away;
            if (Mathf.Abs(dx) > ex || Mathf.Abs(dz) > ez)
                away = new Vector3(dx - Mathf.Clamp(dx,-ex,ex), 0, dz - Mathf.Clamp(dz,-ez,ez));
            else
            {
                float px = ex - dx, nx = ex + dx, pz = ez - dz, nz = ez + dz;
                float least = Mathf.Min(Mathf.Min(px,nx),Mathf.Min(pz,nz));
                away = least == px ? Vector3.right : least == nx ? Vector3.left : least == pz ? Vector3.forward : Vector3.back;
            }
            var facing = Vector3.ProjectOnPlane(motor.transform.forward, Vector3.up);
            float angle = Vector3.SignedAngle(facing, away, Vector3.up);
            return Mathf.Abs(angle) <= 45 ? "c8.awayAhead" : Mathf.Abs(angle) >= 135 ? "c8.awayBack" :
                angle > 0 ? "c8.awayRight" : "c8.awayLeft";
        }

        bool Reject(string key, Vector3 point, string away = null)
        {
            Feedback?.Invoke(this,"reject " + key);
            ErrorKey = key;
            ErrorAway = away;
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
            if (axis && (next is Piece.Garden or Piece.GardenSide) && next != Orientation) return false;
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
                        if (hit == capsule) return Reject("c8.blocked",p,Away(motor,t,p,half));
                        if (hit is BoxCollider box && obstacles.Contains(box)) return Reject("c8.overlap",p);
                    }
                }
            }

            if (old)
            {
                SetVisible(old, true);
                old.SetActive(false);
            }
            string action = next==Piece.None ? "return" : old ? "replace" : "borrow";
            Current = next;
            if (ring) ring.localRotation = Quaternion.Euler(0,0,next == Piece.None || Reversed(next) ? 180 : 0);
            if (candidate != null)
            {
                LastBorrowed = next;
                candidate.solid.SetActive(true);
            }
            ErrorKey = null;
            Physics.SyncTransforms();
            Feedback?.Invoke(this,action);
            return true;
        }

        // Only used while resetting both windows, before placing the player on a fixed safe point.
        internal void RestoreSnapshot(Piece current, Piece last)
        {
            Cancel();
            if (HasOptions)
            {
                foreach (var crop in crops) crop.solid.SetActive(crop == Of(current));
            }
            else
            {
                stairs.solid.SetActive(current == Piece.Stairs);
                bridge.solid.SetActive(current == Piece.Bridge);
            }
            Current = current;
            if (ring) ring.localRotation = Quaternion.Euler(0,0,current == Piece.None || Reversed(current) ? 180 : 0);
            LastBorrowed = last;
            ErrorKey = null;
            ErrorUntil = 0;
        }
    }
}
