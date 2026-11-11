using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Step 2D: the powered-cable overlay (Art styles). Level_04_Gravity has one plate (Plate_R_01, in a tray on the
    /// rotatable room's north face) with a cable to the ceiling hatch it powers.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class CablePulsePlayTests
    {
        sealed class FakeSource : IPowerSource
        {
            public string Id => "Fake";
            public IReadOnlyList<string> Powers => Array.Empty<string>();
            public bool IsActive { get; private set; }
            public event Action<IPowerSource, bool> ActiveChanged;
            public void Set(bool active) { IsActive = active; ActiveChanged?.Invoke(this, active); }
        }

        string m_Save;

        [SetUp]
        public void SetUp()
        {
            m_Save = Path.Combine(Application.temporaryCachePath, "progress-cablepulse-" + Guid.NewGuid().ToString("N") + ".json");
            GameProgress.FilePathOverride = m_Save;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
            if (File.Exists(m_Save)) File.Delete(m_Save);
        }

        [UnityTest]
        public IEnumerator Cable_HasAnOverlay_OffAtStart_ThatFollowsItsPlate()
        {
            yield return SceneManager.LoadSceneAsync("Level_04_Gravity", LoadSceneMode.Single);
            yield return null;
            yield return null;

            CablePulse[] pulses = Object.FindObjectsByType<CablePulse>(FindObjectsSortMode.None);
            Assert.AreEqual(1, pulses.Length, "one cable in Level_04");
            CablePulse pulse = pulses[0];
            Assert.AreEqual("Plate_R_01", pulse.PlateId);
            Assert.AreEqual(CablePulse.Prefix + "Plate_R_01", pulse.name);
            Assert.AreEqual("PowerCable_Plate_R_01", pulse.transform.parent.name, "rides on the cable (turns with the shell)");
            Assert.IsNull(pulse.GetComponent<Collider>(), "decor only");
            PressurePlate plate = Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_R_01");
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(pulse.Lit, "no pulse while the plate is free");

            // uv.x runs from the plate end (about 0) to the length of the route
            Mesh mesh = pulse.GetComponent<MeshFilter>().sharedMesh;
            var uvs = new List<Vector2>();
            mesh.GetUVs(0, uvs);
            Assert.Less(uvs.Min(u => u.x), 0.1f);
            Assert.Greater(uvs.Max(u => u.x), 2f, "the cable is several metres long");

            var fake = new FakeSource();
            pulse.Bind(fake);
            Assert.IsFalse(pulse.Lit);
            fake.Set(true);
            Assert.IsTrue(pulse.Lit, "pulse while the source is active");
            fake.Set(false);
            Assert.IsFalse(pulse.Lit, "and off again when it is released");
        }
    }
}
