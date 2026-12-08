using System;
using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 stage machinery §3 a follow spot (<c>InteractionPoints/FollowSpot_&lt;id&gt;</c>: BoxCollider on this object,
    /// renderers <c>_Base</c>, pivot <c>_Head</c> with <c>_Lamp</c>). Interact turns it to its next aim (only turns: it
    /// cannot be taken). The beam leaves the head along the aim; the gel in its port (an item slot) gives the colour.
    /// Reset / Undo / checkpoints go through the static <see cref="CaptureAll"/> / <see cref="RestoreAll"/>.
    /// </summary>
    public class FollowSpot : MonoBehaviour, IInteractable, IBeamSource
    {
        [SerializeField] string spotId, gelSlot;
        [SerializeField] List<Vector3> aims = new List<Vector3>(); // room-local directions
        [SerializeField] int initialAim;
        [SerializeField] Transform head;

        static readonly List<FollowSpot> s_All = new List<FollowSpot>();
        public static IReadOnlyList<FollowSpot> All => s_All;

        public string Id => spotId;
        public int Aim { get; private set; }
        public int AimCount => aims.Count;
        public int InitialAim => initialAim;
        int m_AuthoredAim = -1;

        /// <summary>
        /// Ch7 stage machinery §5 (act start): the initial aim = <paramref name="aim"/>, or the generated one when null.
        /// Only the initial aim changes: callers then <see cref="RestoreAll"/>.
        /// </summary>
        public void SetActInitialAim(int? aim)
        {
            if (m_AuthoredAim < 0) m_AuthoredAim = initialAim;
            initialAim = aim.HasValue ? Mathf.Clamp(aim.Value, 0, Mathf.Max(0, aims.Count - 1)) : m_AuthoredAim;
        }
        public int Turns { get; private set; }

        public void Configure(string id, IList<Vector3> localDirections, int initial, string gelSlotId, Transform headTransform)
        {
            spotId = id;
            aims = new List<Vector3>(localDirections);
            initialAim = initial;
            gelSlot = gelSlotId ?? "";
            head = headTransform;
        }

        void OnEnable()
        {
            if (!s_All.Contains(this)) s_All.Add(this);
            LightBeamSystem.Register(this);
        }

        void OnDisable()
        {
            s_All.Remove(this);
            LightBeamSystem.Unregister(this);
        }

        void Awake()
        {
            Aim = initialAim;
            Pose();
        }

        /// <summary>World direction of the current aim (turns with its room).</summary>
        public Vector3 Direction => transform.parent != null
            ? transform.parent.TransformDirection(aims[Aim]).normalized : aims[Aim].normalized;

        /// <summary>The gel code in the port ("" = none: white).</summary>
        public string Colour
        {
            get
            {
                CarrySystem carry = string.IsNullOrEmpty(gelSlot) ? null : CarrySystem.Find();
                string item = carry != null ? carry.ItemIn(gelSlot) : null;
                return item != null && carry.KindOf(item) == "gel" ? carry.CodeOf(item) ?? "" : "";
            }
        }

        public bool TryGetBeam(out Vector3 origin, out Vector3 direction, out string color)
        {
            direction = Direction;
            // start just outside the body's interaction box, so the trace never hits the spot itself
            origin = transform.position + direction * 0.45f;
            color = Colour;
            return isActiveAndEnabled && aims.Count > 0;
        }

        public string Verb => UiText.Get("verb.spotAim");

        public bool CanInteract => aims.Count > 1;

        public void Interact()
        {
            if (aims.Count < 2) return;
            FindAnyObjectByType<PuzzleDirector>()?.PushRestorePoint("spot");
            SetAim((Aim + 1) % aims.Count);
            Turns++;
            Debug.Log($"{PlaytestLog.Prefix} spot id={spotId} event=aim aim={Aim} colour={(Colour == "" ? "white" : Colour)}");
        }

        public void SetAim(int aim)
        {
            Aim = Mathf.Clamp(aim, 0, Mathf.Max(0, aims.Count - 1));
            Pose();
        }

        void Pose()
        {
            if (head == null || aims.Count == 0) return;
            head.localRotation = Quaternion.LookRotation(aims[Aim], Vector3.up);
        }

        public static Dictionary<string, int> CaptureAll()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (FollowSpot s in s_All) if (s != null) d[s.Id] = s.Aim;
            return d;
        }

        /// <summary>Undo / load: these aims; a spot not listed (or null) at its initial aim.</summary>
        public static void RestoreAll(IReadOnlyDictionary<string, int> aimsById, Func<FollowSpot, bool> only = null)
        {
            foreach (FollowSpot s in s_All)
            {
                if (s == null || (only != null && !only(s))) continue;
                s.SetAim(aimsById != null && aimsById.TryGetValue(s.Id, out int a) ? a : s.initialAim);
            }
        }
    }
}
