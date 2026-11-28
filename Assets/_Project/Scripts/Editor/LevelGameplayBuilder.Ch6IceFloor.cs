using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        const string IceFloorMaterialName = "MAT_Greybox_Ch6_IceFloor";
        /// <summary>Thickness of the ice-floor decal box and how far its top sits above the face (render only).</summary>
        const float IceFloorThickness = 0.004f, IceFloorLift = 0.002f;

        /// <summary>
        /// Ch6 §2.4 (P0): for every <c>iceFloors</c> entry, an <see cref="IceSurface"/> on the shell
        /// (<c>InteractionPoints/IceSurface_&lt;id&gt;</c>, local up = the face's inward normal, so it turns with ROTATE)
        /// and a visual-only <c>Geometry/IceFloor_&lt;id&gt;</c> renderer (no collider: the face's collision is unchanged,
        /// per the presentation contract), plus one more of each per door sill the ice runs onto (W2). Boxes get the
        /// level's slideSpeed. Nothing for levels without ice floors.
        /// </summary>
        static void BuildCh6IceFloors(LevelLayout level, LevelBuildContext ctx)
        {
            bool any = false;
            foreach (RoomLayout room in level.rooms)
                if (room.iceFloors != null && room.iceFloors.Count > 0 && ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot))
                {
                    BuildIceFloors(room, roomRoot);
                    any = true;
                }
            // W2: boxes slide at the level's slideSpeed (§2.3); levels without ice floors keep the component default.
            if (!any) return;
            foreach (var (_, go) in ctx.Objects)
                if (go != null && go.TryGetComponent(out MovableBody body))
                    body.ConfigureSlideSpeed(level.slideSpeed);
        }

        /// <summary>The ice floors of one built room (public for the EditMode presentation-contract test).</summary>
        public static void BuildIceFloors(RoomLayout room, Transform roomRoot)
        {
            if (room.iceFloors == null || room.iceFloors.Count == 0) return;
            Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Material material = GreyboxLevelStyle.GetOrCreateShaderMaterial(IceFloorMaterialName, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", Color.Lerp(NullSpacePalette.Ivory, new Color(0.62f, 0.82f, 0.95f), 0.7f));
            material.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(material);
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);

            foreach (IceFloorLayout floor in room.iceFloors)
            {
                IceRect rect = IceRect.LocalFor(room, floor);
                BuildIceFloor(floor.id, rect, points, geometry, roomRoot, material, cube);
                // W2 / W2p 实施记录: the ice continues over the sills of the wall doors it touches (the whole wall thickness).
                foreach (var (socketId, center, size) in floor.Thresholds(room))
                    BuildIceFloor(floor.id + "_" + socketId,
                        new IceRect(center, Quaternion.identity, new Vector2(size.x, size.z) * 0.5f),
                        points, geometry, roomRoot, material, cube);
            }
        }

        static void BuildIceFloor(string id, IceRect rect, Transform points, Transform geometry, Transform roomRoot,
            Material material, Mesh cube)
        {
            var surfaceGo = new GameObject(IceSurface.ObjectPrefix + id);
            surfaceGo.transform.SetParent(points != null ? points : roomRoot, false);
            surfaceGo.transform.localPosition = rect.Center;
            surfaceGo.transform.localRotation = rect.Rotation;
            surfaceGo.AddComponent<IceSurface>().Configure(id, rect.HalfSize * 2f);

            var visual = new GameObject(IceSurface.RendererPrefix + id);
            visual.transform.SetParent(geometry != null ? geometry : roomRoot, false);
            visual.transform.localPosition = rect.Center + rect.Normal * (IceFloorLift + IceFloorThickness * 0.5f);
            visual.transform.localRotation = rect.Rotation;
            visual.transform.localScale = new Vector3(rect.HalfSize.x * 2f, IceFloorThickness, rect.HalfSize.y * 2f);
            visual.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
