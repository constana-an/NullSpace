using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// The star studs round the hall's dome cornice in the generated <c>Level_C5_Monument</c>: each in the azimuth of its
    /// zone's door out of the hall. None due north: a stud over the north door reads as that door's target.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class BoulleeStarCrownTests
    {
        const float Tolerance = 10f;

        [Test]
        public void Studs_AreInTheirDoorsAzimuth_NoneDueNorth()
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/Level_C5_Monument.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                BoulleeNightStarCrown crown = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<BoulleeNightStarCrown>(true)).Single();
                RoomShell hall = crown.GetComponentInParent<RoomShell>(true);
                Assert.AreEqual("Room_H1", hall.RoomId);
                Transform Stud(string id) => crown.transform.Find("StarStud_" + id);
                float Azimuth(Transform t)
                {
                    Vector3 p = hall.transform.InverseTransformPoint(t.position);
                    return Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
                }

                foreach (string zone in new[] { "D", "S", "W", "E" })
                {
                    Transform door = hall.Doors.Single(d => d.socketId == "Socket_H1_" + zone).socket;
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(Azimuth(door), Azimuth(Stud("Star_" + zone)))), Tolerance, zone);
                }
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(-45f, Azimuth(Stud("Star_H")))), 1f, "the hall's own star: north-west");

                Transform[] studs = crown.transform.Cast<Transform>().ToArray();
                Assert.AreEqual(5, studs.Length);
                foreach (Transform s in studs)
                {
                    Assert.Greater(Mathf.Abs(Azimuth(s)), Tolerance, $"{s.name} due north");
                    Assert.IsEmpty(s.GetComponentsInChildren<Collider>(true), s.name);
                    foreach (Transform other in studs)
                        if (other != s) Assert.Greater(Vector3.Distance(s.position, other.position), 4f, $"{s.name} / {other.name}");
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
