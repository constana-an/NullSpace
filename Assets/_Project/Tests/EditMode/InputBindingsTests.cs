using NullSpace.EditorTools;
using NullSpace.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Step 5 key rebinding: the binding store, the swap rule and the reserved keys.</summary>
    public class InputBindingsTests
    {
        InputActionAsset m_Asset;

        static InputActionAsset Copy() =>
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(LevelSceneGenerator.InputActionsPath));

        static InputBindings.Slot Slot(string id)
        {
            Assert.IsTrue(InputBindings.TryGetSlot(id, out InputBindings.Slot slot), id);
            return slot;
        }

        string Path(string id) => InputBindings.PathOf(m_Asset, Slot(id));

        [SetUp]
        public void SetUp()
        {
            InputBindings.ResetToDefaults();
            m_Asset = Copy();
        }

        [TearDown]
        public void TearDown()
        {
            InputBindings.ResetToDefaults();
            Object.DestroyImmediate(m_Asset);
        }

        [Test]
        public void EverySlot_HasAKeyboardBinding_AndNoTwoShareAKeyByDefault()
        {
            var seen = new System.Collections.Generic.Dictionary<string, string>();
            foreach (InputBindings.Slot slot in InputBindings.Slots)
            {
                string path = InputBindings.PathOf(m_Asset, slot);
                StringAssert.StartsWith("<Keyboard>/", path, slot.Id);
                Assert.IsFalse(seen.ContainsKey(path), $"{slot.Id} and {(seen.TryGetValue(path, out string o) ? o : "")} share {path}");
                seen[path] = slot.Id;
                Assert.IsFalse(InputBindings.IsReserved(m_Asset, path), $"{slot.Id}'s own key is not reserved");
                Assert.IsNotEmpty(InputBindings.Display(m_Asset, slot), slot.Id);
            }
            Assert.AreEqual("<Keyboard>/w", Path("MoveForward"));
            Assert.AreEqual("<Keyboard>/space", Path("Jump"));
        }

        [Test]
        public void AFreeKey_IsBound_AndATakenKey_SwapsTheTwoActions()
        {
            Assert.AreEqual(InputBindings.Result.Bound, InputBindings.TryRebind(m_Asset, "Jump", "<Keyboard>/j", out string swapped));
            Assert.IsNull(swapped);
            Assert.AreEqual("<Keyboard>/j", Path("Jump"));

            // E is Interact's: Jump takes E, Interact gets Jump's old key (J)
            Assert.AreEqual(InputBindings.Result.Swapped, InputBindings.TryRebind(m_Asset, "Jump", "<Keyboard>/e", out swapped));
            Assert.AreEqual("Interact", swapped);
            Assert.AreEqual("<Keyboard>/e", Path("Jump"));
            Assert.AreEqual("<Keyboard>/j", Path("Interact"));

            // composite parts swap too: forward takes A, strafe-left gets W
            Assert.AreEqual(InputBindings.Result.Swapped, InputBindings.TryRebind(m_Asset, "MoveForward", "<Keyboard>/a", out swapped));
            Assert.AreEqual("MoveLeft", swapped);
            Assert.AreEqual("<Keyboard>/a", Path("MoveForward"));
            Assert.AreEqual("<Keyboard>/w", Path("MoveLeft"));

            Assert.AreEqual(InputBindings.Result.Unchanged, InputBindings.TryRebind(m_Asset, "Jump", "<Keyboard>/E", out _));
        }

        [Test]
        public void ReservedAndUnsupportedKeys_AreRefused_AndNothingChanges()
        {
            foreach (string path in new[] { "<Keyboard>/escape", "<Mouse>/leftButton", "<Mouse>/rightButton", "<Mouse>/scroll/y", "<Mouse>/delta" })
            {
                Assert.AreEqual(InputBindings.Result.Reserved, InputBindings.TryRebind(m_Asset, "Jump", path, out _), path);
                Assert.AreEqual("<Keyboard>/space", Path("Jump"));
            }
            Assert.AreEqual(InputBindings.Result.Unsupported, InputBindings.TryRebind(m_Asset, "Jump", "<Gamepad>/buttonNorth", out _));
            Assert.AreEqual(InputBindings.Result.Unsupported, InputBindings.TryRebind(m_Asset, "Jump", "", out _));
            Assert.AreEqual(InputBindings.Result.NotFound, InputBindings.TryRebind(m_Asset, "Nope", "<Keyboard>/j", out _));
            Assert.AreEqual(InputBindings.Result.Bound, InputBindings.TryRebind(m_Asset, "Jump", "<Mouse>/middleButton", out _), "other mouse buttons are fine");
        }

        [Test]
        public void SavedBindings_LoadIntoAFreshCopy_RaiseChanged_AndResetRestoresDefaults()
        {
            int changed = 0;
            System.Action on = () => changed++;
            InputBindings.Changed += on;
            InputActionAsset other = Copy();
            try
            {
                InputBindings.TryRebind(m_Asset, "Jump", "<Keyboard>/e", out _);
                InputBindings.Save(m_Asset);
                Assert.AreEqual(1, changed);
                Assert.IsTrue(InputBindings.HasOverrides);

                InputBindings.Load(other);
                Assert.AreEqual("<Keyboard>/e", InputBindings.PathOf(other, Slot("Jump")));
                Assert.AreEqual("<Keyboard>/space", InputBindings.PathOf(other, Slot("Interact")));
                // gamepad bindings are untouched
                Assert.AreEqual("<Gamepad>/buttonSouth", other.FindActionMap("Player").FindAction("Jump").bindings[1].effectivePath);

                // binding back to the defaults leaves nothing stored
                InputBindings.TryRebind(m_Asset, "Jump", "<Keyboard>/space", out string swapped);
                Assert.AreEqual("Interact", swapped);
                InputBindings.Save(m_Asset);
                Assert.IsFalse(InputBindings.HasOverrides, "defaults = an empty store");

                InputBindings.TryRebind(m_Asset, "Scan", "<Keyboard>/x", out _);
                InputBindings.Save(m_Asset);
                InputBindings.ResetToDefaults();
                Assert.IsFalse(InputBindings.HasOverrides);
                InputBindings.Load(other);
                Assert.AreEqual("<Keyboard>/tab", InputBindings.PathOf(other, Slot("Scan")));
            }
            finally
            {
                InputBindings.Changed -= on;
                Object.DestroyImmediate(other);
            }
        }
    }
}
