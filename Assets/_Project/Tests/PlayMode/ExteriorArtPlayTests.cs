// ArtCapture is editor-only; these are Editor PlayMode tests, with no reference from this assembly to NullSpace.Editor.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>S10A §7: camera-distance LOD selection and the actual ending pose's frustum.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ExteriorArtPlayTests : LevelRobotFixture
    {
        static readonly Vector3 EndingFeet = new Vector3(2.01f, 19.95f, 18.03f);
        static readonly float[] FieldsOfView = { 60f, 75f, 100f };
        UnityEngine.Camera m_Probe;
        int m_PreviousQuality;
        float m_PreviousLodBias;

        protected override string SceneName => "Level_06_Outside";

        public override void Setup()
        {
            base.Setup();
            m_PreviousQuality = QualitySettings.GetQualityLevel();
            m_PreviousLodBias = QualitySettings.lodBias;
            int pc = Array.IndexOf(QualitySettings.names, "PC");
            Assert.GreaterOrEqual(pc, 0, "S10A targets the PC quality preset");
            QualitySettings.SetQualityLevel(pc, applyExpensiveChanges: false);
            Assert.AreEqual(2f, QualitySettings.lodBias, 1e-6f, "PC lodBias is part of the 0.40 threshold decision");
        }

        public override void TearDown()
        {
            if (m_Probe != null) Object.Destroy(m_Probe.gameObject);
            QualitySettings.SetQualityLevel(m_PreviousQuality, applyExpensiveChanges: false);
            QualitySettings.lodBias = m_PreviousLodBias;
            base.TearDown();
        }

        [UnitySetUp]
        public IEnumerator LoadExterior()
        {
            yield return LoadAndSettle();
            m_Probe = new GameObject("ExteriorArtTestCamera").AddComponent<UnityEngine.Camera>();
            m_Probe.enabled = false;
            m_Probe.orthographic = false;
            m_Probe.aspect = 1920f / 1080f;
            m_Probe.nearClipPlane = 0.1f;
            m_Probe.farClipPlane = 2000f; // same far plane as ArtCapture's ending frames
        }

        static Transform ExteriorRoot()
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects()
                .Where(r => r.name == "ExteriorVista").ToArray();
            Assert.AreEqual(1, roots.Length);
            return roots[0].transform;
        }

        static LODGroup Building(Transform root)
        {
            Transform building = root.Find("ExteriorBuilding");
            Assert.IsNotNull(building);
            LODGroup group = building.GetComponent<LODGroup>();
            Assert.IsNotNull(group);
            Assert.AreEqual(2, group.lodCount);
            return group;
        }

        static Pose EndingPose(float x)
        {
            // Same assembly boundary as GeneratedScenesSetup: call the public pure helper by name.
            Type capture = Type.GetType("NullSpace.EditorTools.ArtCapture, NullSpace.Editor", throwOnError: true);
            var method = capture.GetMethod("EndingPose", new[] { typeof(Vector3), typeof(Vector3), typeof(Vector3), typeof(float) });
            Assert.IsNotNull(method, "ArtCapture.EndingPose must remain callable by the ending-frustum test");
            return (Pose)method.Invoke(null, new object[] { EndingFeet, Vector3.right, Vector3.up, x });
        }

        static float EndingFieldOfView(float x)
        {
            Type capture = Type.GetType("NullSpace.EditorTools.ArtCapture, NullSpace.Editor", throwOnError: true);
            var method = capture.GetMethod("EndingFieldOfView", new[] { typeof(float), typeof(float) });
            Assert.IsNotNull(method, "ArtCapture.EndingFieldOfView must remain callable by the ending-LOD test");
            return (float)method.Invoke(null, new object[] { x, 75f });
        }

        int SelectedLod(LODGroup group, out float biasedHeight)
        {
            Vector3 scale = group.transform.lossyScale;
            float worldSize = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float distance = Vector3.Distance(m_Probe.transform.position,
                group.transform.TransformPoint(group.localReferencePoint));
            Assert.Greater(distance, 0f);
            float relativeHeight = worldSize / (2f * distance * Mathf.Tan(m_Probe.fieldOfView * 0.5f * Mathf.Deg2Rad));
            biasedHeight = relativeHeight * QualitySettings.lodBias;
            LOD[] lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
                if (biasedHeight >= lods[i].screenRelativeTransitionHeight) return i;
            return -1; // culled
        }

        [UnityTest]
        public IEnumerator K1FacadeAndVNorthWindow_SelectLod0_AtSupportedFovs_K3SelectsLod1AtWideFovsAndLod0AtEndingFov()
        {
            LODGroup group = Building(ExteriorRoot());
            Pose k1 = EndingPose(0f), k3 = EndingPose(1f);
            Assert.Less(Vector3.Distance(EndingFeet + Vector3.right * 1.65f, k1.position), 1e-3f);
            Assert.AreEqual(EndingDirector.PullBackDistance, Vector3.Dot(k3.position - k1.position, Vector3.right), 1e-3f);
            Assert.AreEqual(EndingDirector.CraneRise, k3.position.y - k1.position.y, 1e-3f);
            Assert.AreEqual(-EndingDirector.CraneSide, k3.position.z - k1.position.z, 1e-3f);
            Assert.Greater(Vector3.Distance(k3.position, EndingFeet), 285f);
            Assert.AreEqual(300f, EndingDirector.PullBackDistance, 1e-3f);
            foreach (float fov in FieldsOfView)
            {
                m_Probe.fieldOfView = fov;
                // The gatehouse K1 screenshot, the autoplay facade endpoint, and ArtCapture's V north window.
                foreach (Vector3 eye in new[] { new Vector3(3.66f, 0.6f, 28.5f), k1.position, new Vector3(9.6f, 1.65f, -1.6f) })
                {
                    m_Probe.transform.position = eye;
                    int selected = SelectedLod(group, out float height);
                    Assert.AreEqual(0, selected, $"near view {eye}, FOV {fov}, biased height {height}");
                }
                m_Probe.transform.SetPositionAndRotation(k3.position, k3.rotation);
                int far = SelectedLod(group, out float farHeight);
                Assert.AreEqual(1, far, $"K3, FOV {fov}, biased height {farHeight}; must neither select LOD0 nor cull");
            }
            m_Probe.transform.SetPositionAndRotation(k3.position, k3.rotation);
            m_Probe.fieldOfView = EndingFieldOfView(1f);
            Assert.AreEqual(EndingDirector.CraneFinalFieldOfView, m_Probe.fieldOfView, 1e-3f);
            Assert.AreEqual(0, SelectedLod(group, out float endingHeight),
                $"K3, ending FOV {m_Probe.fieldOfView}, biased height {endingHeight}");
            yield break;
        }

        static Renderer[] Decorations(Transform root, string groupName, string prefix, int minimum)
        {
            Transform group = root.Find(groupName);
            Assert.IsNotNull(group, groupName);
            Transform[] objects = group.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            Assert.GreaterOrEqual(objects.Length, minimum, groupName + " object count");
            foreach (Transform item in objects) Assert.IsNotNull(item.GetComponent<Renderer>(), item.name);
            return objects.Select(t => t.GetComponent<Renderer>()).ToArray();
        }

        static int InFrustum(Renderer[] renderers, Plane[] planes) => renderers.Count(r =>
            r.enabled && r.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, r.bounds));

        [UnityTest]
        public IEnumerator K3EndingPose_ContainsBuildingAndSeveralFloatingCubesAndCloudSlabs()
        {
            Transform root = ExteriorRoot();
            Renderer[] cubes = Decorations(root, "FloatingCubes", "FloatingCube_", 24);
            Renderer[] clouds = Decorations(root, "CloudSlabs", "CloudSlab_", 8);
            LODGroup building = Building(root);
            Pose pose = EndingPose(1f);
            m_Probe.transform.SetPositionAndRotation(pose.position, pose.rotation);
            foreach (float fov in FieldsOfView)
            {
                m_Probe.fieldOfView = fov;
                Assert.AreEqual(1, SelectedLod(building, out _), "frustum must check the selected LOD1");
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(m_Probe);
                Assert.GreaterOrEqual(InFrustum(building.GetLODs()[1].renderers, planes), 1, $"building at FOV {fov}");
                Assert.GreaterOrEqual(InFrustum(cubes, planes), 3, $"floating cubes at FOV {fov}");
                Assert.GreaterOrEqual(InFrustum(clouds, planes), 2, $"cloud slabs at FOV {fov}");
            }
            m_Probe.fieldOfView = EndingDirector.CraneFinalFieldOfView;
            Assert.AreEqual(0, SelectedLod(building, out _), "ending frustum must check the selected LOD0");
            Plane[] endingPlanes = GeometryUtility.CalculateFrustumPlanes(m_Probe);
            Assert.GreaterOrEqual(InFrustum(building.GetLODs()[0].renderers, endingPlanes), 1, "building at ending FOV");
            Assert.GreaterOrEqual(InFrustum(cubes, endingPlanes), 3, "floating cubes at ending FOV");
            Assert.GreaterOrEqual(InFrustum(clouds, endingPlanes), 2, "cloud slabs at ending FOV");
            yield break;
        }
    }
}
#endif
