using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 carry (scene object <c>Carry</c>, only in levels with items / item slots; <c>Architecture/Ch7_Carry_Contract.md</c>).
    /// Owns every item's place (hand / slot), carries the held item in front of the camera, decides the interaction target
    /// while something is held (<see cref="IInteractionOverride"/>: item slots only, "one hand"), keeps each slot's power
    /// state, and shows the held item up close while Inspect is held. While an item is held
    /// <see cref="MovableBody.PlayerPushBlocked"/> is set and <see cref="PlayerHands"/> records the hold. Reset / zone
    /// reset / Undo / checkpoint go through <see cref="ResetAll"/>, <see cref="ResetZone"/>, <see cref="RestoreState"/>,
    /// <see cref="ApplySaved"/>. Log: <c>[Playtest] item level= …</c>.
    /// </summary>
    [DefaultExecutionOrder(61)] // after the input (-100), the motor (0), boxes (10) and the shoji system (60)
    public sealed class CarrySystem : MonoBehaviour, IInteractionOverride
    {
        public const string ObjectName = "Carry";
        /// <summary>Held item in the camera's frame (right, down, ahead) and while inspected (centre, closer, larger).</summary>
        public static readonly Vector3 HeldOffset = new Vector3(0.28f, -0.3f, 0.55f);
        public static readonly Vector3 InspectOffset = new Vector3(0f, -0.04f, 0.38f);
        public const float HeldScale = 1f, InspectScale = 1.6f;
        /// <summary>Held / inspected tilt of a bulky item (gel frame, baton, prop): lying in the hand.</summary>
        public static readonly Quaternion HeldTilt = Quaternion.Euler(-20f, 160f, 0f);
        public static readonly Quaternion InspectTilt = Quaternion.Euler(-70f, 180f, 0f);
        /// <summary>Flat items that carry their code on the top face (tag, ticket, page, programme; the generator's label
        /// lies on the top face, upright seen from above with the item's +Z up). Review 2026-12-21: held, they showed only
        /// their edge and the page read upside down. Held / inspected, that face turns square to the eye, the code upright.</summary>
        public static readonly HashSet<string> FaceKinds = new HashSet<string> { "tag", "ticket", "score", "programme" };
        public static readonly Quaternion HeldFace = FaceTo(HeldOffset), InspectFace = FaceTo(InspectOffset);

        /// <summary>Item +Y (its labelled face) toward the eye from <paramref name="offset"/>, item +Z (the label's up) as
        /// near the camera's up as that allows.</summary>
        static Quaternion FaceTo(Vector3 offset)
        {
            Vector3 eye = -offset.normalized;
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, eye).normalized, eye);
        }

        public RoomGraphManager Graph;

        /// <summary>A UiText key (with its format arguments) to show as a HUD toast.</summary>
        public static event Action<string, object[]> Notice;
        /// <summary>An item moved (taken / placed / restored).</summary>
        public event Action<string> Changed;

        sealed class Item
        {
            public string Id, Kind, Code;
            /// <summary>Initial = the start of the current act (Ch7 stage machinery §5); Authored = the level JSON's slot.</summary>
            public ItemLocation Initial, Current, Authored;
            public string HomeRoom, AuthoredHomeRoom;
            /// <summary>Side-quest item (<c>ItemLayout.keep</c>): an act start leaves it in place, else it goes to <see cref="Spare"/>.</summary>
            public bool Keep;
            public string Spare;
            public CarryItem View;
            public Collider Collider;
            public Renderer[] Renderers;
        }

        sealed class Slot
        {
            public string Id, RoomId;
            public ItemSlot View;
            public string AcceptKind, AcceptCode;
            public bool Locks;
            /// <summary>A locking slot has taken its item: it stays (Reset / zone reset / Undo / load recompute it).</summary>
            public bool Locked;
        }

        readonly Dictionary<string, Item> m_Items = new Dictionary<string, Item>(StringComparer.Ordinal);
        readonly Dictionary<string, Slot> m_Slots = new Dictionary<string, Slot>(StringComparer.Ordinal);

        PlayerMotor m_Player;
        PlayerCamera m_Camera;
        InteractionController m_Interaction;
        PlayerInputController m_Input;
        PuzzleDirector m_Puzzle;
        string m_LevelId;
        bool m_Ready, m_PushHintShown, m_Inspecting;
        static CarrySystem s_Active;

        public static CarrySystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<CarrySystem>();

        /// <summary>The item in hand, or null.</summary>
        public string Held { get { EnsureReady(); return m_Items.Values.FirstOrDefault(i => i.Current.Place == ItemPlace.Hand)?.Id; } }
        public bool Holding => Held != null;
        public bool Inspecting => m_Inspecting && Holding;
        public IEnumerable<string> ItemIds { get { EnsureReady(); return m_Items.Keys; } }
        public IEnumerable<string> SlotIds { get { EnsureReady(); return m_Slots.Keys; } }
        public ItemLocation Location(string itemId) { EnsureReady(); return m_Items.TryGetValue(itemId ?? "", out Item i) ? i.Current : default; }
        public string ItemIn(string slotId) { EnsureReady(); return m_Items.Values.FirstOrDefault(i => i.Current.Place == ItemPlace.Slot && i.Current.SlotId == slotId)?.Id; }
        public bool IsLocked(string slotId) { EnsureReady(); return m_Slots.TryGetValue(slotId ?? "", out Slot s) && s.Locked; }
        public bool IsSlotActive(string slotId) { EnsureReady(); return m_Slots.TryGetValue(slotId ?? "", out Slot s) && s.View != null && s.View.IsActive; }
        public ItemSlot SlotView(string slotId) { EnsureReady(); return m_Slots.TryGetValue(slotId ?? "", out Slot s) ? s.View : null; }
        public CarryItem ItemView(string itemId) { EnsureReady(); return m_Items.TryGetValue(itemId ?? "", out Item i) ? i.View : null; }
        public string KindOf(string itemId) { EnsureReady(); return m_Items.TryGetValue(itemId ?? "", out Item i) ? i.Kind : null; }
        public string CodeOf(string itemId) { EnsureReady(); return m_Items.TryGetValue(itemId ?? "", out Item i) ? i.Code : null; }
        public int Takes { get; private set; }
        public int Places { get; private set; }
        public int Rejections { get; private set; }
        public int PushRefusals { get; private set; }
        public int Swaps { get; private set; }
        public ItemPlaceRejection LastRejection { get; private set; }

        HandsFullTarget m_HandsFull;

        void Awake() => s_Active = this;

        void OnDisable()
        {
            SetInspecting(false);
            PlayerHands.Set(this, false);
            MovableBody.PlayerPushBlocked = !PlayerHands.Free;
            if (m_Interaction != null && ReferenceEquals(m_Interaction.Override, this)) m_Interaction.Override = null;
        }

        void OnEnable()
        {
            if (m_Ready) ApplyAll();
        }

        void OnDestroy()
        {
            MovableBody.PlayerPushRefused -= OnPushRefused;
            PlayerHands.Set(this, false);
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null) return;
            LevelLayout layout = Graph.Layout ?? (Graph.LevelJson != null ? LevelLayout.FromJson(Graph.LevelJson.text) : null);
            if (layout == null) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            m_LevelId = layout.levelId;
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Camera = m_Player != null ? m_Player.GetComponentInChildren<PlayerCamera>() : null;
            m_Interaction = m_Player != null ? m_Player.GetComponent<InteractionController>() : null;
            m_Input = m_Player != null ? m_Player.GetComponent<PlayerInputController>() : null;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();

            CarryItem[] items = FindObjectsByType<CarryItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            ItemSlot[] slots = FindObjectsByType<ItemSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (RoomLayout room in layout.rooms)
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>())
                {
                    ItemSlot view = slots.FirstOrDefault(v => v != null && v.Id == s.id);
                    if (view == null) Debug.LogWarning($"[Carry] item slot '{s.id}' not in the scene.");
                    m_Slots[s.id] = new Slot
                    {
                        Id = s.id, RoomId = room.roomId, View = view,
                        AcceptKind = s.accepts?.kind ?? "", AcceptCode = s.accepts?.code ?? "", Locks = s.@lock,
                    };
                }
            foreach (RoomLayout room in layout.rooms)
                foreach (ItemLayout l in room.items ?? new List<ItemLayout>())
                {
                    CarryItem view = items.FirstOrDefault(v => v != null && v.Id == l.id);
                    if (view == null) Debug.LogWarning($"[Carry] item '{l.id}' not in the scene.");
                    ItemLocation initial = ItemLocation.InSlot(l.slot);
                    string homeRoom = m_Slots.TryGetValue(l.slot ?? "", out Slot home) ? home.RoomId : room.roomId;
                    m_Items[l.id] = new Item
                    {
                        Id = l.id, Kind = l.kind, Code = l.code ?? "", Initial = initial, Current = initial, Authored = initial,
                        HomeRoom = homeRoom, AuthoredHomeRoom = homeRoom, Keep = l.keep, Spare = l.SpareSlot,
                        View = view, Collider = view != null ? view.GetComponent<Collider>() : null,
                        Renderers = view != null ? view.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>(),
                    };
                }
            MovableBody.PlayerPushRefused -= OnPushRefused;
            MovableBody.PlayerPushRefused += OnPushRefused;
            RecomputeLocks();
            ApplyAll();
        }

        bool Paused => m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            // An unclaimed interact with an item in hand: nothing here takes it (§2.3: no floor drop in chapter 7).
            if (m_Input != null && m_Input.InteractUnclaimed && Holding && !Paused)
            {
                m_Interaction.RefreshTarget();
                if (m_Interaction.CurrentTarget == null) Notice?.Invoke("toast.itemNoPlace", Array.Empty<object>());
            }
            bool inspect = Holding && !Paused && m_Input != null && m_Input.InspectHeld;
            if (inspect != m_Inspecting) SetInspecting(inspect);
        }

        // ---------------------------------------------------------------- take / place

        public bool CanTake(string itemId)
        {
            EnsureReady();
            if (Paused || Holding || !PlayerHands.FreeFor(this) || m_Player == null) return false;
            if (!m_Items.TryGetValue(itemId ?? "", out Item item) || item.Current.Place != ItemPlace.Slot) return false;
            return !(m_Slots.TryGetValue(item.Current.SlotId ?? "", out Slot slot) && slot.Locked);
        }

        /// <summary>Why the held item cannot go into <paramref name="slotId"/> (None = it can).</summary>
        public ItemPlaceRejection Rejection(string slotId)
        {
            EnsureReady();
            string held = Held;
            if (held == null) return ItemPlaceRejection.NothingHeld;
            if (!m_Slots.TryGetValue(slotId ?? "", out Slot slot)) return ItemPlaceRejection.WrongKind;
            Item item = m_Items[held];
            return CarryRules.CanPlace(slot.AcceptKind, slot.AcceptCode, item.Kind, item.Code, ItemIn(slotId), slot.Locked);
        }

        /// <summary>With an item in hand the crosshair offers any slot (placing, or the "does not fit" reason).</summary>
        public bool CanAim(string slotId)
        {
            EnsureReady();
            return !Paused && Holding && m_Slots.ContainsKey(slotId ?? "");
        }

        /// <summary>Batch 1: the held item can be swapped with the one in <paramref name="slotId"/> (see <see cref="CarryRules.CanSwap"/>).</summary>
        public bool CanSwap(string slotId)
        {
            EnsureReady();
            string held = Held;
            if (Paused || held == null || !m_Slots.TryGetValue(slotId ?? "", out Slot slot)) return false;
            Item item = m_Items[held];
            string occupant = ItemIn(slotId);
            return CarryRules.CanSwap(slot.AcceptKind, slot.AcceptCode, item.Kind, item.Code, occupant, slot.Locked)
                   && occupant != null && CanTakeOut(occupant);
        }

        /// <summary>Batch 1: empty-handed on an empty slot, the crosshair offers it (its name + "empty"; interact says what it takes).</summary>
        public bool CanBrowse(string slotId)
        {
            EnsureReady();
            return !Paused && !Holding && m_Slots.ContainsKey(slotId ?? "") && ItemIn(slotId) == null;
        }

        /// <summary>Batch 1: toast "this one takes: …" for an empty slot (empty-handed interact).</summary>
        public void DescribeSlot(string slotId)
        {
            EnsureReady();
            if (!CanBrowse(slotId)) return;
            Log($"slot={slotId} event=look");
            Notice?.Invoke("toast.itemSlotWants", new object[] { WantsText(m_Slots[slotId], true) });
        }

        /// <summary>HUD name of an item's kind ("cue page"), or empty.</summary>
        public string KindName(string itemId)
        {
            string kind = KindOf(itemId);
            return string.IsNullOrEmpty(kind) ? "" : UiText.Get("item.kind." + kind);
        }

        /// <summary>What a slot takes: its kind (and code), "any item" for a slot that takes anything.</summary>
        static string WantsText(Slot slot, bool withCode)
        {
            if (string.IsNullOrEmpty(slot.AcceptKind)) return UiText.Get("item.kind.any");
            string wants = UiText.Get("item.kind." + slot.AcceptKind);
            if (withCode && !string.IsNullOrEmpty(slot.AcceptCode)) wants += " " + slot.AcceptCode;
            return wants;
        }

        /// <summary>An item in a slot that could come out (the slot is not locked).</summary>
        bool CanTakeOut(string itemId) =>
            m_Items.TryGetValue(itemId ?? "", out Item item) && item.Current.Place == ItemPlace.Slot
            && !(m_Slots.TryGetValue(item.Current.SlotId ?? "", out Slot slot) && slot.Locked);

        public bool Take(string itemId)
        {
            if (!CanTake(itemId)) return false;
            Item item = m_Items[itemId];
            ItemLocation from = item.Current;
            m_Puzzle?.PushRestorePoint("item");
            Move(item, ItemLocation.Hand);
            Takes++;
            m_PushHintShown = false;
            Log($"item={itemId} event=take from={from}");
            return true;
        }

        /// <summary>Places the held item into <paramref name="slotId"/>, or refuses with a toast naming why.</summary>
        public bool Place(string slotId)
        {
            EnsureReady();
            if (Paused || !Holding || !m_Slots.TryGetValue(slotId ?? "", out Slot slot)) return false;
            Item item = m_Items[Held];
            ItemPlaceRejection why = Rejection(slotId);
            if (why == ItemPlaceRejection.Occupied && CanSwap(slotId)) return Swap(slotId);
            if (why != ItemPlaceRejection.None)
            {
                LastRejection = why;
                Rejections++;
                Log($"item={item.Id} event=place_rejected slot={slotId} reason={why}");
                string wants = WantsText(slot, why == ItemPlaceRejection.WrongCode);
                Notice?.Invoke(why == ItemPlaceRejection.Occupied || why == ItemPlaceRejection.Locked ? "toast.itemSlotFull" : "toast.itemNoFit",
                    new object[] { wants });
                return false;
            }
            m_Puzzle?.PushRestorePoint("item");
            Move(item, ItemLocation.InSlot(slotId));
            Places++;
            Log($"item={item.Id} event=place to=slot:{slotId}");
            return true;
        }

        /// <summary>
        /// Batch 1: the held item goes into <paramref name="slotId"/> and the item there comes to hand, as one move (one
        /// Undo point). Callers check <see cref="CanSwap"/>.
        /// </summary>
        bool Swap(string slotId)
        {
            Item held = m_Items[Held];
            Item other = m_Items[ItemIn(slotId)];
            m_Puzzle?.PushRestorePoint("item");
            other.Current = ItemLocation.Hand;
            held.Current = ItemLocation.InSlot(slotId);
            if (m_Slots.TryGetValue(slotId, out Slot slot) && slot.Locks) slot.Locked = true;
            m_Inspecting = false;
            Place(held);
            Place(other);
            ApplyHands();
            RefreshPower();
            Swaps++;
            Log($"item={held.Id} event=swap slot={slotId} took={other.Id}");
            Changed?.Invoke(held.Id);
            Changed?.Invoke(other.Id);
            return true;
        }

        /// <summary>
        /// Interaction target while an item is held (§2.5, one hand): an item slot under the crosshair (an item sitting in
        /// a slot stands for its slot, so a full slot offers the swap). Any other interactable gets a "hands full" stand-in
        /// (batch 1: the prompt says why nothing else works; interact = a toast), not a blank crosshair.
        /// </summary>
        IInteractable IInteractionOverride.Resolve(IInteractable probed, bool hasHit, in RaycastHit hit)
        {
            if (!Holding || Paused) return null;
            if (probed is CarryItem carried && m_Items.TryGetValue(carried.Id ?? "", out Item item)
                && item.Current.Place == ItemPlace.Slot && m_Slots.TryGetValue(item.Current.SlotId ?? "", out Slot home) && home.View != null)
                probed = home.View;
            if (probed is ItemSlot slot) return slot.CanInteract ? slot : null;
            if (probed == null) return null;
            m_HandsFull ??= new HandsFullTarget(this);
            return m_HandsFull;
        }

        /// <summary>Batch 1: what the crosshair offers on a lever, a spot, … while something is held.</summary>
        sealed class HandsFullTarget : IInteractable
        {
            readonly CarrySystem m_System;
            public HandsFullTarget(CarrySystem system) => m_System = system;
            public string Verb => UiText.Get("verb.itemHandsFull");
            public bool CanInteract => m_System.Holding;
            public void Interact()
            {
                m_System.Log($"item={m_System.Held} event=hands_full");
                Notice?.Invoke("toast.itemHandsFull", Array.Empty<object>());
            }
        }

        void OnPushRefused(MovableBody body)
        {
            if (!Holding) return;
            PushRefusals++;
            if (m_PushHintShown) return;
            m_PushHintShown = true;
            Log($"item={Held} event=push_refused box={body.Id}");
            Notice?.Invoke("toast.itemNoPush", Array.Empty<object>());
        }

        // ---------------------------------------------------------------- inspect (§2.4)

        /// <summary>Shows the held item up close (true) or back in the hand. Tests / autoplay may call it directly.</summary>
        public void SetInspecting(bool on)
        {
            on &= Holding;
            if (on == m_Inspecting) return;
            m_Inspecting = on;
            string held = Held;
            if (held != null && m_Items.TryGetValue(held, out Item item)) Place(item);
            if (on) Log($"item={held} event=inspect");
        }

        // ---------------------------------------------------------------- placing the objects

        void Move(Item item, ItemLocation to)
        {
            item.Current = to;
            if (to.Place == ItemPlace.Slot && m_Slots.TryGetValue(to.SlotId, out Slot slot) && slot.Locks) slot.Locked = true;
            if (to.Place != ItemPlace.Hand) m_Inspecting = false;
            Place(item);
            ApplyHands();
            RefreshPower();
            Changed?.Invoke(item.Id);
        }

        void ApplyAll()
        {
            foreach (Item item in m_Items.Values) Place(item);
            ApplyHands();
            RefreshPower();
        }

        void ApplyHands()
        {
            bool holding = Holding;
            PlayerHands.Set(this, holding);
            MovableBody.PlayerPushBlocked = !PlayerHands.Free;
            if (m_Interaction != null)
            {
                if (holding) m_Interaction.Override = this;
                else if (ReferenceEquals(m_Interaction.Override, this)) m_Interaction.Override = null;
            }
            if (!holding) m_Inspecting = false;
        }

        void Place(Item item)
        {
            if (item.View == null) return;
            Transform t = item.View.transform;
            bool held = item.Current.Place == ItemPlace.Hand;
            if (held)
            {
                Transform eye = m_Camera != null ? m_Camera.transform : null;
                if (eye != null)
                {
                    t.SetParent(eye, false);
                    t.localPosition = m_Inspecting ? InspectOffset : HeldOffset;
                    bool face = FaceKinds.Contains(item.Kind ?? "");
                    t.localRotation = m_Inspecting ? (face ? InspectFace : InspectTilt) : (face ? HeldFace : HeldTilt);
                    t.localScale = Vector3.one * (m_Inspecting ? InspectScale : HeldScale);
                }
            }
            else if (m_Slots.TryGetValue(item.Current.SlotId ?? "", out Slot slot) && slot.View != null)
            {
                t.SetParent(slot.View.Seat, false);
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;
            }
            if (item.Collider != null) item.Collider.enabled = !held;
            foreach (Renderer r in item.Renderers)
                if (r != null) r.shadowCastingMode = held ? ShadowCastingMode.Off : ShadowCastingMode.On;
            Physics.SyncTransforms();
        }

        void RefreshPower()
        {
            foreach (Slot slot in m_Slots.Values)
            {
                bool active = ItemIn(slot.Id) != null;
                if (slot.View == null || slot.View.IsActive == active) continue;
                slot.View.SetActive(active);
                Log($"slot={slot.Id} event={(active ? "active" : "inactive")}");
            }
        }

        /// <summary>A locking slot is locked exactly while it holds an item (restores never leave a locked slot empty).</summary>
        void RecomputeLocks()
        {
            foreach (Slot slot in m_Slots.Values) slot.Locked = slot.Locks && ItemIn(slot.Id) != null;
        }

        // ---------------------------------------------------------------- reset / undo / checkpoints

        /// <summary>
        /// Ch7 stage machinery §5 (act start): each item's initial slot = the act's <c>items</c> entry, or the level JSON's
        /// slot (null act = the level itself); its home room (zone reset) follows. Only the initial places change: callers
        /// then <see cref="ResetAll"/>, which also puts an item in hand into its (new) initial slot.
        /// </summary>
        public void ApplyAct(ActLayout act)
        {
            EnsureReady();
            var claimed = new HashSet<string>(StringComparer.Ordinal); // slots other items start in this act
            foreach (Item item in m_Items.Values)
                if (!item.Keep) claimed.Add(act?.Item(item.Id)?.slot ?? item.Authored.SlotId ?? "");
            foreach (Item item in m_Items.Values)
            {
                if (item.Keep)
                {
                    // C7_SideQuests_Plan Q0: a side-quest item stays where the player left it (a slot nobody else starts
                    // in); in hand or displaced it goes to its spare. Reset / zone reset then return it here.
                    bool stays = item.Current.Place == ItemPlace.Slot && m_Slots.ContainsKey(item.Current.SlotId ?? "")
                                 && !claimed.Contains(item.Current.SlotId);
                    SetInitial(item, stays ? item.Current.SlotId : item.Spare);
                    continue;
                }
                ActItemLayout over = act?.Item(item.Id);
                if (over != null && m_Slots.TryGetValue(over.slot ?? "", out Slot slot))
                {
                    item.Initial = ItemLocation.InSlot(over.slot);
                    item.HomeRoom = slot.RoomId;
                }
                else
                {
                    item.Initial = item.Authored;
                    item.HomeRoom = item.AuthoredHomeRoom;
                }
            }
        }

        void SetInitial(Item item, string slotId)
        {
            item.Initial = ItemLocation.InSlot(slotId);
            item.HomeRoom = m_Slots.TryGetValue(slotId ?? "", out Slot slot) ? slot.RoomId : item.AuthoredHomeRoom;
        }

        /// <summary>The initial place of <paramref name="itemId"/> (the current act's start; tests).</summary>
        public ItemLocation InitialLocation(string itemId) { EnsureReady(); return m_Items.TryGetValue(itemId ?? "", out Item i) ? i.Initial : default; }

        /// <summary>Reset Puzzle: every item back to its initial slot (the current act's start), every lock released.</summary>
        public void ResetAll()
        {
            EnsureReady();
            foreach (Item item in m_Items.Values) item.Current = item.Initial;
            Restored();
        }

        /// <summary>Ch4 zone reset: items whose level-start slot is in the zone go home, wherever they are now.</summary>
        public void ResetZone(Func<string, bool> roomInZone)
        {
            EnsureReady();
            foreach (Item item in m_Items.Values)
                if (roomInZone == null || roomInZone(item.HomeRoom)) item.Current = item.Initial;
            Restored();
        }

        public Dictionary<string, ItemLocation> CaptureState()
        {
            EnsureReady();
            return m_Items.ToDictionary(p => p.Key, p => p.Value.Current, StringComparer.Ordinal);
        }

        /// <summary>Undo: the places of the restore point (an item missing from it, or null, goes to its level-start slot).</summary>
        public void RestoreState(Dictionary<string, ItemLocation> state)
        {
            EnsureReady();
            foreach (KeyValuePair<string, Item> pair in m_Items)
                pair.Value.Current = state != null && state.TryGetValue(pair.Key, out ItemLocation at) ? at : pair.Value.Initial;
            Restored();
        }

        public List<WorldSnapshot.ItemData> CaptureSaved()
        {
            EnsureReady();
            var list = new List<WorldSnapshot.ItemData>();
            foreach (KeyValuePair<string, Item> pair in m_Items.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                ItemLocation at = pair.Value.Current;
                list.Add(new WorldSnapshot.ItemData
                {
                    id = pair.Key,
                    at = CarryRules.AtText(at.Place),
                    slot = at.Place == ItemPlace.Slot ? at.SlotId : "",
                    roomId = at.Place == ItemPlace.Slot && m_Slots.TryGetValue(at.SlotId ?? "", out Slot s) ? s.RoomId : "",
                });
            }
            return list;
        }

        /// <summary>Checkpoint load: exactly these places; an item not listed (older files) at its level-start slot.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.ItemData> saved)
        {
            EnsureReady();
            var byId = new Dictionary<string, WorldSnapshot.ItemData>(StringComparer.Ordinal);
            if (saved != null) foreach (WorldSnapshot.ItemData d in saved) if (d?.id != null) byId[d.id] = d;
            foreach (KeyValuePair<string, Item> pair in m_Items)
            {
                if (!byId.TryGetValue(pair.Key, out WorldSnapshot.ItemData d)) { pair.Value.Current = pair.Value.Initial; continue; }
                pair.Value.Current = d.at == "hand" ? ItemLocation.Hand
                    : d.at == "slot" && m_Slots.ContainsKey(d.slot ?? "") ? ItemLocation.InSlot(d.slot)
                    : pair.Value.Initial;
                // a kept item's saved slot is its act-start place (the act table never places it)
                if (pair.Value.Keep && pair.Value.Current.Place == ItemPlace.Slot) SetInitial(pair.Value, pair.Value.Current.SlotId);
            }
            Restored();
        }

        void Restored()
        {
            // keep the data consistent whatever the source: one item in hand, one item per slot (later ones go home)
            bool hand = false;
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (Item item in m_Items.Values.OrderBy(i => i.Id, StringComparer.Ordinal))
            {
                if (item.Current.Place == ItemPlace.Hand) { if (hand) item.Current = item.Initial; else hand = true; }
                else if (!taken.Add(item.Current.SlotId ?? "")) item.Current = item.Initial;
            }
            if (hand && !PlayerHands.FreeFor(this)) // the lantern is held: the item goes home (cannot happen in play)
                foreach (Item item in m_Items.Values) if (item.Current.Place == ItemPlace.Hand) item.Current = item.Initial;
            RecomputeLocks();
            m_PushHintShown = false;
            m_Inspecting = false;
            ApplyAll();
            foreach (Item item in m_Items.Values) Changed?.Invoke(item.Id);
        }

        void Log(string what) => Debug.Log($"{PlaytestLog.Prefix} item level={m_LevelId} {what}");
    }
}
