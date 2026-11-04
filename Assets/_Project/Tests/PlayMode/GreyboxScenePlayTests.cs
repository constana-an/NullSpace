using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Loads the generated sandbox scene (must be in Build Settings — the generator puts it there)
    /// and checks the room behaves physically: things land on the floor, walls block, the doorway is open.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class GreyboxScenePlayTests
    {
        const string SceneName = "Sandbox_Greybox_01";
        const string RoomPath = "Level/Room_A";

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
        }

        [Test]
        public void Scene_HasRoomCameraAndSocket()
        {
            Assert.IsNotNull(GameObject.Find(RoomPath), "Room root missing");
            Assert.IsNotNull(GameObject.Find($"{RoomPath}/DoorSockets/Socket_A_01"), "Socket missing");
            Assert.IsNotNull(Camera.main, "Main camera missing");
        }

        [UnityTest]
        public IEnumerator DroppedBody_ComesToRestOnFloor()
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.transform.position = new Vector3(1f, 2f, 1f);
            ball.transform.localScale = Vector3.one * 0.5f;
            var body = ball.AddComponent<Rigidbody>();

            float timeout = Time.time + 3f;
            while (Time.time < timeout && (body.linearVelocity.sqrMagnitude > 1e-4f || ball.transform.position.y > 1.5f))
                yield return new WaitForFixedUpdate();

            // Radius 0.25 resting on floor top (y = 0).
            Assert.AreEqual(0.25f, ball.transform.position.y, 0.05f, "Ball should rest on the floor");
        }

        [Test]
        public void Raycasts_WallsBlockAndDoorwayIsOpen()
        {
            Vector3 eye = new Vector3(0f, 1.2f, 0f);

            Assert.IsTrue(Physics.Raycast(eye, Vector3.back, 20f), "South wall should block");
            Assert.IsTrue(Physics.Raycast(eye, Vector3.right, 20f), "East wall should block");
            Assert.IsTrue(Physics.Raycast(eye, Vector3.left, 20f), "West wall should block");
            Assert.IsTrue(Physics.Raycast(new Vector3(3f, 1.2f, 0f), Vector3.forward, 20f), "North wall beside door should block");
            // Through the doorway the ray only stops at Room_B's far wall (inner face z = 11.5).
            Assert.IsTrue(Physics.Raycast(eye, Vector3.forward, out RaycastHit hit, 20f));
            Assert.Greater(hit.distance, 11f, "Doorway should be open");
            Assert.IsTrue(hit.collider.transform.IsChildOf(GameObject.Find("Level/Room_B").transform));
        }
    }
}
