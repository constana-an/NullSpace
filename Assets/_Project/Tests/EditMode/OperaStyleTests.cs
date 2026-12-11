using System.Collections.Generic;
using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 7 Opera_v1 (Architecture/C7_Opera_Compiled_Contract.md): registration and the quiet Greybox
    /// fallback. The compiled rooms themselves are checked by the generated scene (collision fingerprint, verify).</summary>
    public class OperaStyleTests
    {
        [Test]
        public void ChapterSevenUsesOperaStyle()
        {
            Assert.That(LevelStyleResolver.StyleNames, Does.Contain(OperaLevelStyle.StyleName));
            Assert.That(LevelStyleResolver.StyleNameFor("Level_C7_Opera"), Is.EqualTo(OperaLevelStyle.StyleName));
        }

        [Test]
        public void NeverCompiledRoomIsQuietGreybox()
        {
            bool ok = OperaCompiledRoom.TryLoad("Level_C7_Opera", "Room_DOES_NOT_EXIST", new Dictionary<string, string>(), null,
                out OperaCompiledRoom room, out string why);
            Assert.That(ok, Is.False);
            Assert.That(room, Is.Null);
            Assert.That(why, Is.Null, "a room that was never compiled stays Greybox without a warning");
        }

        [Test]
        public void ReplacesShellButNotGameplayRenderers()
        {
            var root = new GameObject("RoomRoot");
            try
            {
                Renderer Make(string name, Transform parent)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.name = name;
                    go.transform.SetParent(parent, false);
                    return go.GetComponent<Renderer>();
                }
                var geometry = new GameObject("Geometry").transform;
                geometry.SetParent(root.transform, false);
                Assert.That(OperaLevelStyle.Replaced(Make("Wall_North", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Floor", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Ceiling", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Lamp", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Window_East_0_Frame", geometry)), Is.False, "window frames are restyled, not hidden");
                Assert.That(OperaLevelStyle.Replaced(Make("Window_East_0_Glass", geometry)), Is.False);
                Assert.That(OperaLevelStyle.Replaced(Make("Membrane_Socket_A_01", geometry)), Is.False);
                Assert.That(OperaLevelStyle.Replaced(Make("SensorEmblem_X", geometry)), Is.False);
                var indicator = new GameObject("Power").transform;
                indicator.SetParent(root.transform, false);
                Assert.That(OperaLevelStyle.Replaced(Make("Lamp", indicator)), Is.False, "a gameplay power lamp is not the room lamp");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
