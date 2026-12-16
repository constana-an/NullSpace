using System.Collections;
using System.Linq;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class C8MechanismPlayTests : LevelRobotFixture
    {
        protected override string SceneName => C8Trial.LevelId;

        [UnityTest]
        public IEnumerator EveryReturnStationMatchesItsWindowAndBothBanksFollowTheLoan()
        {
            yield return LoadAndSettle();
            var yard = Object.FindAnyObjectByType<C8Courtyard>();
            var panels = yard.GetComponentsInChildren<C8ReturnPanel>();
            Assert.AreEqual(8, panels.Length);
            foreach (var panel in panels)
            {
                string id = panel.window.Id;
                var root = panel.transform.parent.parent;
                Assert.IsTrue(panel.loanLights, panel.Station);
                Assert.IsTrue(panel.loanLights.transform.IsChildOf(root));
                Assert.IsNull(panel.loanLights.GetComponent<Collider>());
                Assert.IsFalse(panel.loanLights.enabled, panel.Station);
                int count = id[0] - 'A' + 1;
                var marks = root.Find("Geometry").Cast<Transform>().Where(t => t.name == "Notch").ToArray();
                Assert.AreEqual(count, marks.Length, panel.Station);
                Assert.IsTrue(marks.All(t => Mathf.Abs(t.localPosition.y) +
                    t.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y < .67f), panel.Station);
                var frame = yard.transform.Find("Lattice_" + id + "/Geometry");
                Assert.AreEqual(2 * count, frame.Cast<Transform>().Count(t => t.name == "Notch"), id);
            }

            var banks = panels.Where(p => p.window == yard.crossing).ToArray();
            Assert.AreEqual(2, banks.Length);
            Assert.IsTrue(yard.crossing.TryCommit(Piece.Bridge));
            yield return null;
            Assert.IsTrue(panels.All(p => p.loanLights.enabled == (p.window == yard.crossing)));
            banks[0].Interact();
            yield return null;
            Assert.AreEqual(Piece.None, yard.crossing.Current);
            Assert.IsTrue(banks.All(p => !p.loanLights.enabled));
            banks[1].Interact();
            yield return null;
            Assert.AreEqual(Piece.Bridge, yard.crossing.Current);
            Assert.IsTrue(banks.All(p => p.loanLights.enabled));
        }

        [UnityTest]
        public IEnumerator PavilionSealTravelsWithTheDoorAndStaysOutOfThePreview()
        {
            yield return LoadAndSettle();
            var yard = Object.FindAnyObjectByType<C8Courtyard>();
            var option = yard.pavilion.Of(Piece.Pavilion);
            Mesh Seal(GameObject group) =>
                group.transform.Find("Geometry/Seal").GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(Seal(option.source), Seal(option.solid));
            Assert.AreNotSame(Seal(option.source), option.preview.transform.Find("Seal").GetComponent<MeshFilter>().sharedMesh);
            Assert.IsTrue(yard.pavilion.TryCommit(Piece.Pavilion));
            Assert.IsTrue(option.solid.activeInHierarchy);
            Assert.IsTrue(option.source.activeInHierarchy);
            Assert.IsTrue(yard.pavilion.TryCommit(Piece.None));
            Assert.IsFalse(option.solid.activeInHierarchy);
            Assert.IsTrue(option.source.activeInHierarchy);
        }
    }
}
