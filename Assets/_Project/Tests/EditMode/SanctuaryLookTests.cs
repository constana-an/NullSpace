using System.Linq;
using NUnit.Framework;
using NullSpace.Rendering;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Cinematic v2 colour script data (Resources/Sanctuary/Look.json).</summary>
    public sealed class SanctuaryLookTests
    {
        static SanctuaryLook.Data Load()
        {
            var asset = Resources.Load<TextAsset>("Sanctuary/Look");
            Assert.IsNotNull(asset, "Resources/Sanctuary/Look.json");
            return JsonUtility.FromJson<SanctuaryLook.Data>(asset.text);
        }

        [Test]
        public void LookData_ZonesAreWellFormed()
        {
            var data = Load();
            Assert.IsNotNull(data.look);
            Assert.That(data.zones, Is.Not.Empty);
            foreach (var z in data.zones)
            {
                Assert.AreEqual(3, z.min?.Length, z.name);
                Assert.AreEqual(3, z.max?.Length, z.name);
                for (int i = 0; i < 3; i++) Assert.Less(z.min[i], z.max[i], z.name);
                Assert.Greater(z.blend, 0f, z.name);
            }
            Assert.AreEqual(data.zones.Length, data.zones.Select(z => z.name).Distinct().Count(), "zone names");
        }

        [Test]
        public void DetailMap_IsLinearAndLoadable()
        {
            var map = Resources.Load<Texture2D>(SanctuaryLook.DetailMapPath);
            Assert.IsNotNull(map, SanctuaryLook.DetailMapPath);
            var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(map));
            Assert.IsFalse(importer.sRGBTexture, "packed detail data must be linear");
            StringAssert.StartsWith("Assets/ThirdParty/", UnityEditor.AssetDatabase.GetAssetPath(map));
        }

        // The night street is the chapter's reference picture: it keeps its original grade and gets no added haze.
        [Test]
        public void LookData_StreetKeepsReferenceGrade()
        {
            var street = Load().zones.Single(z => z.name == "street").look;
            Assert.AreEqual(.68f, street.exposure[0], 1e-4f);
            Assert.AreEqual(6f, street.contrast[0], 1e-4f);
            Assert.AreEqual(0f, street.atmoMax[0], 1e-4f);
        }

        // The setting sun drawn by the terraces sky must stay inside the summit door (original vector -.045,.083,-.995).
        [Test]
        public void LookData_SummitSunMatchesSkyDisc()
        {
            var data = Load();
            var summit = data.zones.Single(z => z.name == "summit").look;
            var dir = -(Quaternion.Euler(summit.sunPitch[0], data.look.sunYaw[0], 0) * Vector3.forward);
            Assert.Less(Vector3.Angle(dir, new Vector3(-.045f, .083f, -.995f)), .1f);
        }
    }
}
