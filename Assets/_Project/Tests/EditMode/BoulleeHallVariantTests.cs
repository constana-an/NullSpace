using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>C5M (user decision 2026-11-25): the dome hall's day / night looks are chosen by the entry door; a
    /// capture through a door shows the look that door leads into; a capture from inside keeps the current look.</summary>
    public class BoulleeHallVariantTests
    {
        GameObject m_Root;
        BoulleeHallVariant m_Variant;
        RoomShell m_Room;
        Renderer m_Day, m_Night;
        GameObject m_DayGrade, m_NightGrade;

        static readonly Vector3 DayDoor = new Vector3(0f, 10f, -16f);
        static readonly Vector3 NightDoor = new Vector3(11f, 10f, -16f);

        [SetUp]
        public void SetUp()
        {
            m_Root = new GameObject("Hall");
            m_Room = m_Root.AddComponent<RoomShell>();
            m_Day = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            m_Night = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            m_DayGrade = new GameObject("DayGrade");
            m_NightGrade = new GameObject("NightGrade");
            m_Variant = new GameObject(BoulleeHallVariant.ObjectName).AddComponent<BoulleeHallVariant>();
            m_Variant.Configure(m_Room, new Bounds(Vector3.zero, new Vector3(32f, 26f, 32f)), new[] { m_Day }, new[] { m_Night },
                m_DayGrade, m_NightGrade, new Vector4(0.9f, 0.86f, 1.1f, 0.3f), new[] { DayDoor, NightDoor }, new[] { false, true });
            m_Variant.SetNight(false);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in new Object[] { m_Root, m_Day.gameObject, m_Night.gameObject, m_DayGrade, m_NightGrade, m_Variant.gameObject })
                Object.DestroyImmediate(o);
        }

        void AssertLook(bool night, string why)
        {
            Assert.AreEqual(night, m_Variant.Night, why);
            Assert.AreEqual(!night, m_Day.enabled, $"{why}: day shell");
            Assert.AreEqual(night, m_Night.enabled, $"{why}: night shell");
            Assert.AreEqual(!night, m_DayGrade.activeSelf, $"{why}: day grade");
            Assert.AreEqual(night, m_NightGrade.activeSelf, $"{why}: night grade");
        }

        [Test]
        public void TheNearestDoorWithinReach_DecidesTheLook()
        {
            Assert.AreEqual(true, m_Variant.NightDoorNear(NightDoor + new Vector3(0f, -0.5f, 0.3f)), "at the crypt door");
            Assert.AreEqual(false, m_Variant.NightDoorNear(DayDoor + new Vector3(0.4f, 0f, 0.2f)), "at a day door");
            Assert.IsNull(m_Variant.NightDoorNear(Vector3.zero), "in the middle of the hall: no door");
            Assert.IsNull(m_Variant.NightDoorNear(NightDoor + Vector3.right * (BoulleeHallVariant.DoorReach + 0.1f)), "just out of reach");
        }

        [Test]
        public void SetNight_SwapsShellsAndGrades()
        {
            AssertLook(false, "start");
            m_Variant.SetNight(true);
            AssertLook(true, "night");
            m_Variant.SetNight(false);
            AssertLook(false, "day again");
        }

        [Test]
        public void ACaptureThroughADoor_ShowsThatDoorsLook_ThenRestores()
        {
            m_Variant.BeginCapturePose(m_Room, NightDoor);
            AssertLook(true, "film behind the crypt door");
            m_Variant.EndCapturePose();
            AssertLook(false, "camera's look back");

            m_Variant.SetNight(true);
            m_Variant.BeginCapturePose(m_Room, DayDoor);
            AssertLook(false, "film behind a day door, while the camera's hall is at night");
            m_Variant.EndCapturePose();
            AssertLook(true, "night back");
        }

        [Test]
        public void ACaptureFromInside_OrOfAnotherRoom_KeepsTheLook()
        {
            m_Variant.SetNight(true);
            m_Variant.BeginCapturePose(m_Room, new Vector3(0f, 12f, -3f));
            AssertLook(true, "probe in the hall");
            m_Variant.EndCapturePose();
            var other = new GameObject("Other").AddComponent<RoomShell>();
            try
            {
                m_Variant.BeginCapturePose(other, DayDoor);
                AssertLook(true, "another room's capture");
                m_Variant.EndCapturePose();
                AssertLook(true, "unchanged");
            }
            finally { Object.DestroyImmediate(other.gameObject); }
        }
    }
}
