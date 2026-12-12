using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Data/Styles/ArtParts.json: every hand-made part points at a real level, room and model, and the model
    /// brings no collider (presentation contract). Placement itself is checked in the generated scenes.</summary>
    public class ArtPartsTests
    {
        [Test]
        public void Manifest_EntriesResolve()
        {
            ArtParts.Manifest manifest = ArtParts.Load();
            Assert.That(manifest.parts, Is.Not.Empty);
            foreach (ArtParts.Entry e in manifest.parts)
            {
                string json = $"{LevelSceneGenerator.LevelsFolder}/{e.levelId}.json";
                Assert.That(File.Exists(json), $"{e.model}: no level {e.levelId}");
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(json));
                Assert.That(level.rooms.Any(r => r.roomId == e.roomId), $"{e.levelId}: no room {e.roomId} for {e.model}");
                if (!string.IsNullOrEmpty(e.objectId))
                    Assert.That(level.objects.Any(o => o.id == e.objectId && o.roomId == e.roomId),
                        $"{e.levelId}/{e.roomId}: no movable object {e.objectId} for {e.model}");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(e.model));
                Assert.That(model, Is.Not.Null, $"missing {ArtParts.ModelPath(e.model)}");
                Assert.That(model.GetComponentsInChildren<Collider>(true), Is.Empty, $"{e.model} has a collider");
                Assert.That(model.GetComponentsInChildren<MeshRenderer>(true), Is.Not.Empty, $"{e.model} has no mesh");
            }
        }

        [Test]
        public void HallFacing_PlanesAreAtTheFinishedSurfaceInWorldSpace()
        {
            var entries = ArtParts.Load().parts.Where(p => p.panelPlaneWS != Vector4.zero).ToArray();
            Assert.That(entries, Has.Length.EqualTo(3));
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/Level_C1M_02_ShedHall.json"));
            Vector3 floor = level.rooms.Single(r => r.roomId == "Room_HALL").position;
            void Check(string name, Vector3 inward, Vector3 point)
            {
                var entry = entries.Single(p => p.model.EndsWith(name, System.StringComparison.Ordinal));
                Assert.IsTrue(entry.artDetail && entry.beforeBake);
                Assert.AreEqual("Room_HALL", entry.roomId);
                Assert.AreEqual(inward, (Vector3)entry.panelPlaneWS);
                Assert.AreEqual(Vector3.Dot(inward, floor + point), entry.panelPlaneWS.w, .001f);
            }
            Check("HallPaving", Vector3.up, Vector3.zero);
            Check("HallRevealEast", Vector3.left, 11.904f * Vector3.right);
            Check("HallRevealWest", Vector3.right, 11.904f * Vector3.left);
        }

        [Test]
        public void ObjectSkin_PreservesRendererAndPhysics()
        {
            const string level = "ArtParts_ObjectSkin_Test", room = "Room_Test";
            var root = new GameObject(room);
            try
            {
                var target = new GameObject("ProbeCrate");
                target.transform.SetParent(root.transform, false);
                var filter = target.AddComponent<MeshFilter>();
                var renderer = target.AddComponent<MeshRenderer>();
                var collider = target.AddComponent<BoxCollider>();
                var body = target.AddComponent<Rigidbody>();
                target.transform.localPosition = new Vector3(3f, 2f, 1f);
                var at = target.transform.localPosition;
                var ctx = new LevelBuildContext { Level = new LevelLayout { levelId = level } };
                ctx.Rooms.Add(room, root.transform);
                ctx.Objects.Add((new ObjectLayout { id = target.name, roomId = room, size = 1f }, target));
                const string model = "ImpossibleTrailerKit/SM_TR_SidewaysMoveCrate_100";
                var manifest = new ArtParts.Manifest();
                manifest.parts.Add(new ArtParts.Entry { levelId = level, roomId = room, objectId = target.name, model = model });
                ArtParts.Apply(new GreyboxLevelStyle(), ctx, manifest: manifest);
                Assert.That(filter.sharedMesh, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(model))
                    .GetComponentInChildren<MeshFilter>(true).sharedMesh));
                Assert.That(target.GetComponent<MeshRenderer>(), Is.SameAs(renderer));
                Assert.That(target.GetComponent<BoxCollider>(), Is.SameAs(collider));
                Assert.That(target.GetComponent<Rigidbody>(), Is.SameAs(body));
                Assert.That(target.transform.localPosition, Is.EqualTo(at));
                Assert.That(collider.size, Is.EqualTo(Vector3.one));
                Assert.That(root.transform.childCount, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void ArchitecturalLight_BindsRoomAndHonoursLocalPose()
        {
            const string level = "ArtParts_ArchitecturalLight_Test", room = "Room_Test";
            var root = new GameObject(room);
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(4, 2, 9), Quaternion.Euler(0, 90, 0));
                var ctx = new LevelBuildContext { Level = new LevelLayout { levelId = level } };
                ctx.Rooms.Add(room, root.transform);
                var other = new ArtParts.Entry { levelId = "OtherTest", roomId = "not_in_this_level", model = "Unused", name = "Other" };
                var entry = new ArtParts.Entry { levelId = level, roomId = room, name = "ArtPart_Probe", model = "Probe" };
                var spec = new ArtParts.PartLight { position = new Vector3(1, 5, 2), euler = new Vector3(35, 40, 0),
                    hex = "#F0B5A4", intensity = 3f, range = 12f, angle = 44f };
                other.lights.Add(spec);
                entry.lights.Add(spec);
                var manifest = new ArtParts.Manifest();
                manifest.parts.Add(other);
                manifest.parts.Add(entry);
                ArtParts.ApplyLights(ctx, manifest);
                var lights = root.GetComponentsInChildren<Light>();
                Assert.That(lights.Length, Is.EqualTo(1));
                var lamp = lights[0];
                Assert.That(lamp.transform.parent, Is.SameAs(root.transform));
                Assert.That(lamp.transform.localPosition, Is.EqualTo(spec.position));
                Assert.That(Quaternion.Angle(lamp.transform.localRotation, Quaternion.Euler(spec.euler)), Is.LessThan(.01f));
                Assert.That(lamp.type, Is.EqualTo(LightType.Spot));
                Assert.That(lamp.range, Is.EqualTo(12f));
                Assert.That(lamp.spotAngle, Is.EqualTo(44f));
                Assert.That(lamp.intensity, Is.EqualTo(3f));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void Swaps_ModelsResolve()
        {
            foreach (ArtParts.Swap sw in ArtParts.Load().swaps)
            {
                Assert.That(sw.style, Is.Not.Empty);
                Assert.That(sw.replace, Is.Not.Empty, $"{sw.model}: swap needs a renderer prefix");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(sw.model));
                Assert.That(model, Is.Not.Null, $"missing {ArtParts.ModelPath(sw.model)}");
                Assert.That(model.GetComponentsInChildren<Collider>(true), Is.Empty, $"{sw.model} has a collider");
            }
        }

        [Test]
        public void TexturedPacks_EverySlotHasARecipe_AndItsBaseMap()
        {
            ArtParts.Manifest manifest = ArtParts.Load();
            foreach (ArtParts.Entry e in manifest.parts.Where(p => !string.IsNullOrEmpty(p.recipes)))
            {
                Assert.That(File.Exists(e.recipes), $"{e.model}: no recipes {e.recipes}");
                var maps = ArtParts.RecipeBaseMaps(e.recipes);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(e.model));
                foreach (Material m in model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                {
                    string slot = e.RecipeSlot(m.name);
                    Assert.That(maps.ContainsKey(slot), $"{e.model}: slot {m.name} → {slot} has no recipe in {e.recipes}");
                    if (maps[slot] != null)
                        Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(maps[slot]), Is.Not.Null, $"{e.model}: base map {maps[slot]} missing");
                }
            }
        }

        [Test]
        public void Attach_NamesASubMeshOfTheModel_AndAGeneratedNode()
        {
            foreach (ArtParts.Entry e in ArtParts.Load().parts)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(e.model));
                foreach (ArtParts.Attach a in e.attach)
                {
                    Assert.That(a.mesh, Is.Not.Empty, $"{e.model}: attach needs a mesh");
                    Assert.That(a.to, Is.Not.Empty, $"{e.model}: attach {a.mesh} needs a node");
                    Assert.That(model.GetComponentsInChildren<Transform>(true).Any(t => t.name == a.mesh), $"{e.model} has no sub-mesh {a.mesh}");
                }
            }
        }

        [Test]
        public void SnowInnMechanismParts_PivotsAsAuthored()
        {
            // the lever's pivot is 0.10 m in front of the inlet root (= the generated _Lever), the wheel's at the valve root;
            // both mounts reach a wall 0.40 m behind the root (-Z for the valve on a south wall, +Z for the inlet on a north wall)
            var inlet = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath("SM_SnowInn_BathInletHandle"));
            var valve = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath("SM_SnowInn_BathValveWheel"));
            Transform lever = inlet.GetComponentsInChildren<Transform>(true).First(t => t.name == "PoolInletLever");
            Assert.That(Vector3.Distance(lever.localPosition, new Vector3(0f, 0f, -0.1f)), Is.LessThan(0.002f), $"lever pivot {lever.localPosition}");
            Transform wheel = valve.GetComponentsInChildren<Transform>(true).First(t => t.name == "PoolValveWheel");
            Assert.That(wheel.localPosition.magnitude, Is.LessThan(0.002f), $"wheel pivot {wheel.localPosition}");
            Bounds valveMount = valve.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "PoolValveMount").sharedMesh.bounds;
            Assert.That(valveMount.min.z, Is.EqualTo(-0.4f).Within(0.02f), "valve mount reaches the wall behind (-Z)");
            Bounds inletMount = inlet.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "PoolInletMount").sharedMesh.bounds;
            Assert.That(inletMount.max.z, Is.EqualTo(0.4f).Within(0.02f), "inlet mount reaches the wall behind (+Z)");
        }

        [Test]
        public void Models_KeepNamedSubMeshes()
        {
            // runtime presentation finds these by name (plate light strip, shaft light bar, 304 cue rim)
            (string model, string child)[] expected =
            {
                ("SM_Cargo_SorterPressureTray_080", "PlateLightStrip"),
                ("SM_School_ShaftLightBox_3F", "LightBarDiffuser"),
                ("SM_School_304HighWindow_Frame", "HighWindowCueRim"),
                ("SM_SnowInn_WoodSnowBucket_080", "SnowBucketBody"),
                ("SM_SnowInn_WoodSnowBucket_080", "SnowBucketFullMark"),
                ("SM_SnowInn_BathValveWheel", "PoolValveWheel"),
                ("SM_SnowInn_BathValveWheel", "PoolValveMount"),
                ("SM_SnowInn_BathInletHandle", "PoolInletLever"),
                ("SM_SnowInn_BathInletHandle", "PoolInletMount"),
            };
            foreach (var (model, child) in expected)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(model));
                Assert.That(go, Is.Not.Null, model);
                Assert.That(go.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == child), $"{model} lost sub-mesh {child}");
            }
        }
    }
}
