using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Step 1 main-menu backdrop (ArtMenuBackdrop + MenuCameraDrift + MenuBackdropLayout).</summary>
    public class MenuBackdropTests
    {
        GameObject m_Camera, m_Root;

        [TearDown]
        public void TearDown()
        {
            if (m_Root != null) Object.DestroyImmediate(m_Root);
            if (m_Camera != null) Object.DestroyImmediate(m_Camera);
        }

        [Test]
        public void Layout_IsAValidLevelLayout_WithAHallAndARotatableCube()
        {
            LevelLayout level = LevelLayout.FromJson(ArtMenuBackdrop.Layout);
            RoomLayout hall = level.rooms.Single(r => r.roomId == ArtMenuBackdrop.HallId);
            RoomLayout cube = level.rooms.Single(r => r.roomId == ArtMenuBackdrop.CubeId);
            Assert.IsFalse(hall.IsRotatable);
            Assert.IsTrue(cube.IsRotatable);
            Assert.IsTrue(hall.doors.Any(d => d.socketId == ArtMenuBackdrop.OpenSocket));
        }

        [Test]
        public void Build_LeavesRenderersLightsAndVolumeOnly_OneShadowedSun_SmaaCamera()
        {
            m_Camera = new GameObject("MenuCamera", typeof(Camera));
            m_Root = ArtMenuBackdrop.Build(m_Camera.GetComponent<Camera>());

            Assert.IsEmpty(m_Root.GetComponentsInChildren<Collider>(true), "backdrop must have no colliders");
            var gameplay = m_Root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(b => b.GetType().Namespace?.StartsWith("NullSpace") == true).Select(b => b.GetType().Name).ToList();
            Assert.IsEmpty(gameplay, "gameplay / room components left in the backdrop: " + string.Join(", ", gameplay));
            Light[] lights = m_Root.GetComponentsInChildren<Light>(true);
            Assert.AreEqual(1, lights.Count(l => l.type == LightType.Directional), "exactly one sun");
            Assert.AreEqual(1, lights.Count(l => l.shadows != LightShadows.None), "one shadowed light keeps the menu cheap");
            Assert.IsTrue(m_Root.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "Volume"),
                "Art volume (outline, no tonemapping)");

            // URP camera data via reflection (the test assembly does not reference URP).
            Component data = m_Camera.GetComponent("UniversalAdditionalCameraData");
            Assert.IsNotNull(data);
            Assert.AreEqual("SubpixelMorphologicalAntiAliasing", data.GetType().GetProperty("antialiasing").GetValue(data).ToString());
            Assert.AreEqual(true, data.GetType().GetProperty("renderPostProcessing").GetValue(data));
            Assert.IsNotNull(m_Camera.GetComponent<MenuCameraDrift>());
            Assert.IsNotNull(m_Camera.GetComponent<MenuBackdropLayout>());
        }

        [Test]
        public void Drift_NoMotion_HoldsBasePose_AndStaysWithinItsBounds()
        {
            m_Camera = new GameObject("MenuCamera");
            var drift = m_Camera.AddComponent<MenuCameraDrift>();
            drift.basePosition = new Vector3(1f, 1.6f, -2f);
            drift.baseYaw = -30f;
            drift.basePitch = 2f;

            drift.Evaluate(17.3f, 0f, out Vector3 p0, out Quaternion r0);
            Assert.That(Vector3.Distance(p0, drift.basePosition), Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(r0, Quaternion.Euler(-2f, -30f, 0f)), Is.LessThan(1e-3f));

            float reach = drift.dolly.magnitude + drift.swayPosition * 1.2f;
            for (float t = 0f; t < 240f; t += 0.5f)
            {
                drift.Evaluate(t, 1f, out Vector3 p, out Quaternion r);
                Assert.That(Vector3.Distance(p, drift.basePosition), Is.LessThanOrEqualTo(reach + 1e-4f), $"t={t}");
                Assert.That(Quaternion.Angle(r, Quaternion.Euler(-2f, -30f, 0f)),
                    Is.LessThanOrEqualTo(drift.swayYaw + drift.swayPitch + 1e-3f), $"t={t}");
            }
        }
    }
}
