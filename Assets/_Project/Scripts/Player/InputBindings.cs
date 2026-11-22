using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    /// <summary>
    /// Step 5 key rebinding (Settings screen, CONTROLS page). The keyboard-and-mouse bindings of the rebindable
    /// <see cref="Slots"/> can be changed; the overrides are stored in PlayerPrefs as the Input System's own override
    /// JSON (keyed by binding id) and loaded into every runtime copy of the actions asset
    /// (<see cref="PlayerInputController"/> on Awake and whenever <see cref="Changed"/> fires).
    ///
    /// Rule for a key that is already taken (user decision 2026-11-11): the two actions swap keys. Keys of bindings
    /// that cannot be rebound (pause, confirm / cancel on the mouse buttons, the scroll wheel, look) are reserved and
    /// refused. Gamepad bindings are not rebindable (v1.1 B7: the gamepad is not a release requirement).
    /// </summary>
    public static class InputBindings
    {
        public const string PrefsKey = "NullSpace.Settings.Bindings";
        public const string MapName = "Player";
        public const string Scheme = PlayerInputController.KeyboardMouseScheme;

        public readonly struct Slot
        {
            /// <summary>Stable id, also the UiText key suffix (<c>settings.bind.&lt;Id&gt;</c>).</summary>
            public readonly string Id;
            public readonly string Action;
            /// <summary>Composite part name ("up", "left", ...) or null for a plain binding.</summary>
            public readonly string Part;
            public Slot(string id, string action, string part = null) { Id = id; Action = action; Part = part; }
        }

        /// <summary>What the CONTROLS page lists, in order.</summary>
        public static readonly Slot[] Slots =
        {
            new Slot("MoveForward", "Move", "up"), new Slot("MoveBack", "Move", "down"),
            new Slot("MoveLeft", "Move", "left"), new Slot("MoveRight", "Move", "right"),
            new Slot("Jump", "Jump"), new Slot("Interact", "Interact"), new Slot("Scan", "Scan"),
            new Slot("RotateMode", "RotateMode"), new Slot("RotateExecute", "RotateExecute"), new Slot("RotateAxis", "RotateAxis"),
            new Slot("ConnectMode", "ConnectMode"), new Slot("FoldMode", "FoldMode"), new Slot("ScaleMode", "ScaleMode"),
            new Slot("Undo", "Undo"), new Slot("ResetPuzzle", "ResetPuzzle"), new Slot("CycleComfort", "CycleComfort"),
        };

        public enum Result { Unchanged, Bound, Swapped, Reserved, Unsupported, NotFound }

        /// <summary>Raised after the stored overrides changed (rebind or reset): runtime copies reload them.</summary>
        public static event Action Changed;

        public static string StoredJson => PlayerPrefs.GetString(PrefsKey, "");
        public static bool HasOverrides => !string.IsNullOrEmpty(StoredJson);

        public static bool TryGetSlot(string id, out Slot slot)
        {
            foreach (Slot s in Slots)
                if (s.Id == id) { slot = s; return true; }
            slot = default;
            return false;
        }

        /// <summary>Replaces the overrides of <paramref name="asset"/> with the stored ones (none stored = defaults).</summary>
        public static void Load(InputActionAsset asset)
        {
            if (asset == null) return;
            asset.RemoveAllBindingOverrides();
            string json = StoredJson;
            if (string.IsNullOrEmpty(json)) return;
            try { asset.LoadBindingOverridesFromJson(json); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Settings] stored key bindings are unreadable and were dropped: {e.Message}");
                asset.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(PrefsKey);
            }
        }

        /// <summary>The slot's keyboard-and-mouse binding: its action and index in that action's bindings (-1 = none).</summary>
        public static int Find(InputActionAsset asset, Slot slot, out InputAction action)
        {
            action = asset?.FindActionMap(MapName)?.FindAction(slot.Action);
            if (action == null) return -1;
            InputBinding mask = InputBinding.MaskByGroup(Scheme);
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || !mask.Matches(b)) continue;
                if (slot.Part == null ? !b.isPartOfComposite : b.isPartOfComposite && b.name == slot.Part) return i;
            }
            return -1;
        }

        /// <summary>The control path the slot is bound to now (overrides applied), e.g. <c>&lt;Keyboard&gt;/e</c>.</summary>
        public static string PathOf(InputActionAsset asset, Slot slot)
        {
            int i = Find(asset, slot, out InputAction action);
            return i < 0 ? "" : action.bindings[i].effectivePath ?? "";
        }

        /// <summary>The key's name as the player sees it ("E", "Space", "Left Shift").</summary>
        public static string Display(InputActionAsset asset, Slot slot)
        {
            int i = Find(asset, slot, out InputAction action);
            return i < 0 ? "" : action.GetBindingDisplayString(i);
        }

        /// <summary>The binding path for a pressed control, or null if it cannot be bound (not a key or mouse button).</summary>
        public static string PathFor(InputControl control)
        {
            if (control == null) return null;
            if (control.device is Keyboard) return "<Keyboard>/" + control.name;
            if (control.device is Mouse) return "<Mouse>/" + control.name;
            return null;
        }

        static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True if <paramref name="path"/> is used by a keyboard-and-mouse binding of the Player map that is not one of
        /// the <see cref="Slots"/> (Esc, the mouse buttons, ...), or is the scroll wheel / pointer itself.
        /// </summary>
        public static bool IsReserved(InputActionAsset asset, string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            if (path.StartsWith("<Mouse>/scroll", StringComparison.OrdinalIgnoreCase) || SamePath(path, "<Mouse>/delta")
                || SamePath(path, "<Mouse>/position")) return true;
            InputActionMap map = asset?.FindActionMap(MapName);
            if (map == null) return false;
            var slotBindings = new HashSet<Guid>();
            foreach (Slot s in Slots)
            {
                int i = Find(asset, s, out InputAction action);
                if (i >= 0) slotBindings.Add(action.bindings[i].id);
            }
            InputBinding mask = InputBinding.MaskByGroup(Scheme);
            foreach (InputBinding b in map.bindings)
                if (!b.isComposite && mask.Matches(b) && !slotBindings.Contains(b.id) && SamePath(b.effectivePath, path)) return true;
            return false;
        }

        /// <summary>
        /// Binds <paramref name="slotId"/> to <paramref name="path"/> on <paramref name="asset"/> (not stored yet: call
        /// <see cref="Save"/>). If another slot holds that key, that slot gets this slot's old key
        /// (<paramref name="swappedWith"/> names it).
        /// </summary>
        public static Result TryRebind(InputActionAsset asset, string slotId, string path, out string swappedWith)
        {
            swappedWith = null;
            if (!TryGetSlot(slotId, out Slot slot)) return Result.NotFound;
            int index = Find(asset, slot, out InputAction action);
            if (index < 0) return Result.NotFound;
            if (string.IsNullOrEmpty(path) || !(path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase)
                                               || path.StartsWith("<Mouse>/", StringComparison.OrdinalIgnoreCase)))
                return Result.Unsupported;
            if (IsReserved(asset, path)) return Result.Reserved;
            string old = action.bindings[index].effectivePath;
            if (SamePath(old, path)) return Result.Unchanged;

            foreach (Slot other in Slots)
            {
                if (other.Id == slot.Id) continue;
                int j = Find(asset, other, out InputAction otherAction);
                if (j < 0 || !SamePath(otherAction.bindings[j].effectivePath, path)) continue;
                otherAction.ApplyBindingOverride(j, old);
                swappedWith = other.Id;
                break;
            }
            action.ApplyBindingOverride(index, path);
            return swappedWith != null ? Result.Swapped : Result.Bound;
        }

        /// <summary>Stores the overrides of <paramref name="asset"/> and tells every runtime copy to reload.</summary>
        public static void Save(InputActionAsset asset)
        {
            if (asset == null) return;
            // An override equal to the default path is not an override: drop it so "defaults" stays an empty store.
            foreach (Slot s in Slots)
            {
                int i = Find(asset, s, out InputAction action);
                if (i >= 0 && SamePath(action.bindings[i].overridePath, action.bindings[i].path)) action.RemoveBindingOverride(i);
            }
            string json = asset.SaveBindingOverridesAsJson();
            bool any = false;
            foreach (InputBinding b in asset.FindActionMap(MapName).bindings) any |= !string.IsNullOrEmpty(b.overridePath);
            if (any) PlayerPrefs.SetString(PrefsKey, json);
            else PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Forgets every rebinding.</summary>
        public static void ResetToDefaults()
        {
            if (!HasOverrides) return;
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
