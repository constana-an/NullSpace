using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S10A §7 / ArtBible §12: generated exterior art, budgets and isolation from other levels.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ExteriorArtTests
    {
        const string Outside = "Level_06_Outside";

        // EditMode cannot reference the PlayMode assembly's setup. Keep the same generator entry point;
        // GenerateAll preserves the Test Runner's saved bootstrap scene by generating additively.
        public sealed class GeneratedScenesSetup : IPrebuildSetup
        {
            public void Setup() => LevelSceneGenerator.GenerateAll();
        }

        static void InScene(string levelId, Action<Scene> check)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{levelId}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        static GameObject ExteriorRoot(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects().Where(r => r.name == ArtExteriorBuilding.RootName).ToArray();
            Assert.AreEqual(1, roots.Length, "Level 06 must have exactly one top-level ExteriorVista");
            return roots[0];
        }

        [Test]
        public void Building_HasExactlyTwoLods_WithRatifiedThresholdsAndTriangleBudgets()
        {
            InScene(Outside, scene =>
            {
                GameObject root = ExteriorRoot(scene);
                Transform building = root.transform.Find(ArtExteriorBuilding.BuildingName);
                Assert.IsNotNull(building);
                LODGroup group = building.GetComponent<LODGroup>();
                Assert.IsNotNull(group);
                Assert.AreEqual(1, root.GetComponentsInChildren<LODGroup>(true).Length);
                Assert.AreEqual(2, group.lodCount);
                Assert.AreEqual(LODFadeMode.None, group.fadeMode);
                // The old §7 table says 0.20; the lead's ruling and ArtBible §12 fix it at 0.40 (PC lodBias = 2).
                Assert.AreEqual(0.40f, ArtExteriorBuilding.Lod0Transition, 1e-6f);
                Assert.AreEqual(0.01f, ArtExteriorBuilding.Lod1Cull, 1e-6f);
                LOD[] lods = group.GetLODs();
                Assert.AreEqual(0.40f, lods[0].screenRelativeTransitionHeight, 1e-6f);
                Assert.AreEqual(0.01f, lods[1].screenRelativeTransitionHeight, 1e-6f);

                string[] names = { ArtExteriorBuilding.Lod0Name, ArtExteriorBuilding.Lod1Name };
                int[] budgets = { 20000, 2000 };
                for (int i = 0; i < lods.Length; i++)
                {
                    Transform lodRoot = building.Find(names[i]);
                    Assert.IsNotNull(lodRoot, names[i]);
                    Renderer[] renderers = lodRoot.GetComponentsInChildren<Renderer>(true);
                    Assert.IsNotEmpty(renderers, names[i]);
                    CollectionAssert.AreEquivalent(renderers, lods[i].renderers, names[i] + " renderer assignment");
                    foreach (Renderer renderer in renderers)
                        Assert.Greater(ArtExteriorBuilding.Triangles(renderer), 0, renderer.name + " must have a mesh");
                    int triangles = renderers.Sum(ArtExteriorBuilding.Triangles);
                    Assert.LessOrEqual(triangles, budgets[i], $"LOD{i}: {triangles} triangles");
                }
            });
        }

        [Test]
        public void ExteriorVista_HasNoColliders_IncludingInactiveChildren()
        {
            InScene(Outside, scene =>
                Assert.IsEmpty(ExteriorRoot(scene).GetComponentsInChildren<Collider>(true),
                    "Exterior art must not add collision; the rest of Level 06 is outside this assertion"));
        }

        [Test]
        public void ArtScenes_HaveZeroGreyboxFallbacks_IncludingLevel06()
        {
            CollectionAssert.Contains(ArtMaterialAudit.ArtLevels(), Outside, "The audit must include exterior art");
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                List<string> problems = ArtMaterialAudit.AuditScenes(out List<string> report);
                Assert.IsTrue(report.Any(line => line.StartsWith(Outside + ":", StringComparison.Ordinal)),
                    "Level 06 must actually be scanned");
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
        }

        [Test]
        public void ShedStreet_OnePaintedBatchOutsideThePlayableRooms()
        {
            const string levelId = "Level_C1M_02_ShedHall";
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));
            Bounds bounds = ArtVista.LevelBounds(level);
            bounds.Expand(2f * ArtVista.Clearance);
            InScene(levelId, scene =>
            {
                Transform vista = scene.GetRootGameObjects().Single(o => o.name == ArtVista.RootName).transform;
                Transform street = vista.Find("Vista_Near");
                Assert.IsNotNull(street);
                var renderer = street.GetComponent<MeshRenderer>();
                var mesh = street.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(1, renderer.sharedMaterials.Length);
                Assert.AreEqual(1, mesh.subMeshCount);
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode);
                Assert.IsNull(street.GetComponentInChildren<Collider>(true));
                Assert.AreEqual(mesh.vertexCount, mesh.colors32.Length);
                Assert.Less(mesh.vertexCount, 8192);
                foreach (Vector3 local in mesh.vertices)
                {
                    Vector3 p = street.TransformPoint(local);
                    if (p.x > bounds.min.x && p.x < bounds.max.x && p.z > bounds.min.z && p.z < bounds.max.z)
                        Assert.Fail($"Street intrudes on the yard at {p}");
                }
            });
        }

        // V12-05: the shed street's landmark (the highest point of the near ring) stands due west of the yard, where
        // the yard's west view and the garden-gate return look, and well outside the spawn's view of the transom sun.
        [Test]
        public void ShedStreet_LandmarkStandsWest_AwayFromTheTransomSun()
        {
            if (ArtVista.ShedSkylineScheme == ArtVista.ShedSkyline.Bridge)
                Assert.Ignore("The Bridge scheme marks the landmark with a mid-height gallery, not the highest roof.");
            string levelId = ArtVista.ShedLevelId;
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));
            RoomLayout yard = level.rooms.Single(r => r.roomId == "Room_Y");
            Vector3 sun = yard.position + ArtVista.ShedTransomSun;
            Vector3 eye = level.playerSpawn.position;
            float Bearing(Vector3 from, Vector3 to) => Mathf.Atan2(to.z - from.z, to.x - from.x) * Mathf.Rad2Deg;
            InScene(levelId, scene =>
            {
                Transform street = scene.GetRootGameObjects().Single(o => o.name == ArtVista.RootName).transform.Find("Vista_Near");
                Assert.IsNotNull(street);
                Vector3 top = street.GetComponent<MeshFilter>().sharedMesh.vertices
                    .Select(v => street.TransformPoint(v)).OrderByDescending(p => p.y).First();
                float west = Mathf.Abs(Mathf.DeltaAngle(Bearing(yard.position, top), ArtVista.ShedLandmarkBearing));
                Assert.Less(west, 20f, $"Landmark top {top} is {west:F1} degrees off due west of the yard");
                float apart = Mathf.Abs(Mathf.DeltaAngle(Bearing(eye, top), Bearing(eye, sun)));
                Assert.Greater(apart, 60f, $"From the spawn the landmark is only {apart:F1} degrees from the transom sun");
            });
        }

        static IEnumerable<string> OtherLevels() => Directory.GetFiles(LevelSceneGenerator.LevelsFolder, "*.json")
            .Select(Path.GetFileNameWithoutExtension).Where(id => id != Outside).OrderBy(id => id);

        [TestCaseSource(nameof(OtherLevels))]
        public void OtherLevels_HaveNoExteriorVista_AndKeepTheirVistaCounts(string levelId)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));
            Assert.IsFalse(ArtExteriorBuilding.TryPlan(level, out _), levelId);
            Assert.IsNull(ArtVista.EndingAvenue(level), levelId + " must not gain an ending avenue");
            Assert.AreEqual(-14f, ArtVista.GroundHeight(level), 1e-6f, levelId + " ground height");
            // Chapter style wins over LevelStyles.json (LevelStyleResolver), e.g. ch2 levels are Art_v2 via Chapters.json.
            string style = LevelStyleResolver.StyleNameFor(levelId);
            bool art = style == ArtLevelStyle.StyleName || style == ArtLevelStyle.StyleNameV2;
            InScene(levelId, scene =>
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.IsFalse(roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Any(t => t.name == ArtExteriorBuilding.RootName), levelId + " must not gain ExteriorVista");
                GameObject[] vistas = roots.Where(r => r.name == ArtVista.RootName).ToArray();
                Assert.AreEqual(art ? 1 : 0, vistas.Length, levelId + " Vista root count");
                if (!art) return;
                Renderer[] renderers = vistas[0].GetComponentsInChildren<Renderer>(true);
                Assert.AreEqual(4, renderers.Length, levelId + " original Vista renderer count");
                CollectionAssert.AreEquivalent(new[] { "Vista_Near", "Vista_Mid", "Vista_Far", "Vista_Ground" },
                    renderers.Select(r => r.name), levelId);
            });
        }
    }
}
