using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Final art of the box-13 side quests (2026-12-20; source Tools/Blender/ch7/opera/side13). Every piece is placed from
    /// the greybox part it replaces (its bounds), so moving the fixture or the door in the level JSON moves the art with
    /// it. Render only: the greybox renderers are switched off, their colliders, slots and platforms stay as built.
    /// </summary>
    public static partial class OperaBackstage
    {
        public const string Side13Folder = Chapter + "OperaKit/side13/";
        /// <summary>Mesh name prefix; <see cref="OperaPropCollision"/> adds no collision for these (the fixtures have theirs).</summary>
        public const string Side13Mesh = "SM_C7_Side13_";
        /// <summary>The auditorium plan with its thirteen boxes; T_Opera_DomeFresco (the dome itself) is untouched.</summary>
        public const string Fresco13Texture = Side13Folder + "T_Opera_DomeFresco13.png";

        static Material Side13Material()
        {
            var m = new Material(TheatreMaterial("Gold")) { name = "Side13" };
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", Load<Texture2D>(Side13Folder + "T_Opera_Side13.png"));
            m.SetTexture("_BumpMap", Load<Texture2D>(Side13Folder + "T_Opera_Side13_N.png"));
            m.SetFloat("_BumpScale", 1f);
            var mask = Load<Texture2D>(Side13Folder + "T_Opera_Side13_Mask.png");
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask); // G
            m.SetFloat("_OcclusionStrength", .5f);
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            return OperaStageFinish.Asset("Side13", m);
        }

        static Material Fresco13Material()
        {
            var m = new Material(TheatreMaterial("DomeFresco")) { name = "DomeFresco13" };
            var painting = Load<Texture2D>(Fresco13Texture);
            foreach (string map in new[] { "_BaseMap", "_MainTex", "_EmissionMap" }) m.SetTexture(map, painting);
            return OperaStageFinish.Asset("DomeFresco13", m);
        }

        /// <summary>One piece under <paramref name="parent"/>: its front (Blender -Y) faces the parent's -Z.</summary>
        static Transform Side13(Transform parent, string piece, Vector3 position, Material material, float yaw = 0f)
        {
            string path = Side13Folder + Side13Mesh + piece + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ?? throw new FileNotFoundException(path);
            if (!importer.bakeAxisConversion || importer.importAnimation || importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.importTangents != ModelImporterTangents.CalculateMikk)
            {
                importer.bakeAxisConversion = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.SaveAndReimport();
            }
            Mesh mesh = Load<GameObject>(path).GetComponentsInChildren<MeshFilter>(true).Single().sharedMesh;
            Transform t = Mount(parent, piece, position);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return t;
        }

        /// <summary>Turns off the greybox renderers of these fixtures and returns their bounds in room space.</summary>
        static Bounds TakeFixtures(Transform room, string prefix)
        {
            Bounds all = default;
            int n = 0;
            foreach (var part in room.Find(GreyboxRoomBuilder.GeometryName).GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!part.name.StartsWith("Fixture_" + prefix, System.StringComparison.Ordinal)) continue;
                var b = new Bounds(room.InverseTransformPoint(part.bounds.center), part.bounds.size);
                if (n++ == 0) all = b; else all.Encapsulate(b);
                part.enabled = false;
            }
            return n > 0 ? all : throw new FileNotFoundException(prefix);
        }

        /// <summary>The plate under a slot's place point: these pieces bring their own cloth or shelf.</summary>
        static void HideSlotPlate(Transform room, string slot)
        {
            Transform plate = room.Find($"{GreyboxRoomBuilder.InteractionPointsName}/ItemSlot_{slot}/ItemSlot_{slot}_Base")
                ?? throw new FileNotFoundException(slot);
            plate.GetComponent<MeshRenderer>().enabled = false;
        }

        /// <summary>A sliding door leaf in place of the platform's greybox deck; it rides on the platform.</summary>
        static void DressLeaf(Transform room, string platform, string piece, Material material, float yaw)
        {
            MovingPlatform leaf = room.GetComponentsInChildren<MovingPlatform>(true).Single(p => p.Id == platform);
            var parts = leaf.GetComponentsInChildren<MeshRenderer>(true);
            Bounds b = parts[0].bounds;
            foreach (var part in parts) { b.Encapsulate(part.bounds); part.enabled = false; }
            Side13(leaf.transform, piece, leaf.transform.InverseTransformPoint(b.center), material, yaw);
        }

        /// <summary>Side quest N1: box 13's wall case and its door, the cloakroom panel's door (the panel itself is in the
        /// compiled room). No number on either.</summary>
        static void FinishCases13(LevelBuildContext ctx, Material finish)
        {
            Transform box = ctx.Rooms["Room_LOGE13"];
            Bounds at = TakeFixtures(box, "Case13_");
            Side13(box, "BoxCase", new Vector3(at.center.x, at.min.y, at.center.z), finish);
            HideSlotPlate(box, "Case_13");
            DressLeaf(box, "Case13_Door", "BoxCaseDoor", finish, 0f);
            DressLeaf(ctx.Rooms["Room_CLOAK"], "Locker13_Door", "PanelDoor", finish, -90f);
            Divide13(ctx.Rooms["Room_CLOAK"]);
        }

        /// <summary>The cloakroom's blank compartment is one cell of the north row (user 2026-12-20: no taller than it): the
        /// row's own divider (C7GreyboxDressing compartments), copied to each side of the door, clear of its travel. Render
        /// only, in Geometry, like the row's.</summary>
        static void Divide13(Transform cloak)
        {
            Transform geometry = cloak.Find(GreyboxRoomBuilder.GeometryName);
            Transform row = geometry.GetComponentsInChildren<Transform>(true)
                .First(t => t.name.StartsWith(C7GreyboxDressing.CompartmentPrefix + "Divider_", System.StringComparison.Ordinal));
            MovingPlatform leaf = cloak.GetComponentsInChildren<MovingPlatform>(true).Single(p => p.Id == "Locker13_Door");
            Bounds door = default;
            int n = 0;
            foreach (var r in leaf.GetComponentsInChildren<MeshRenderer>(false))
                if (r.enabled) { if (n++ == 0) door = r.bounds; else door.Encapsulate(r.bounds); }
            Transform above = geometry.Find("Fixture_Locker13_Above");
            Vector3 size = row.localScale;                       // x thin, y ledge -> row top, z depth
            float face = above.localPosition.x + above.localScale.x * .5f;   // the compartment faces +x (east)
            float front = row.localPosition.z;                   // row: centre this far in front of its face (-z)
            float rowFace = 0f;
            foreach (var t in geometry.GetComponentsInChildren<Transform>(true))
                if (t.name == "Fixture_Lockers_W") rowFace = t.localPosition.z - t.localScale.z * .5f;
            float proud = rowFace - front;
            Vector3 lo = cloak.InverseTransformPoint(door.min), hi = cloak.InverseTransformPoint(door.max);
            foreach (float z in new[] { Mathf.Min(lo.z, hi.z) - size.x * .5f - .006f, Mathf.Max(lo.z, hi.z) + size.x * .5f + .006f })
            {
                var d = Object.Instantiate(row.gameObject, geometry).transform;
                d.name = "N1 divider";
                // same front as the row's; the back stops 2 mm short of the face (the row's run into a flat block, this
                // face has bevelled edges that the divider would cut through)
                float outer = face + proud + size.z * .5f, inner = face + .002f;
                d.localPosition = new Vector3((outer + inner) * .5f, row.localPosition.y, z);
                d.localRotation = Quaternion.Euler(0f, 90f, 0f);
                d.localScale = new Vector3(size.x, size.y, outer - inner);
            }
        }
    }
}
