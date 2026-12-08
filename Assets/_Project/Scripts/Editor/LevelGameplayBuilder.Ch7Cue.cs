using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        /// <summary>Greybox brass for Stage door frames (Ch7 stage machinery §2: not red, not Navy).</summary>
        public static readonly Color StageFrameColor = new Color(0.72f, 0.56f, 0.26f);

        /// <summary>
        /// Ch7 stage machinery §1.3 / §2: per GO lever <c>InteractionPoints/CueGo_&lt;id&gt;</c> (BoxCollider + <see cref="CueGo"/>;
        /// renderers <c>_Post</c>, pivot <c>_Pivot</c> with <c>_Handle</c>), per cue slot a desk lamp <c>CueLamp_&lt;slot&gt;</c>
        /// (Unlit block above the slot, coloured at runtime), brass frames on Stage doors, and the <c>Cue</c> scene object.
        /// Only in levels with a prompt book or Stage doors: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh7Cue(LevelLayout level, LevelBuildContext ctx)
        {
            bool stageDoors = false;
            foreach (RoomLayout room in level.rooms)
                foreach (DoorLayout door in room.doors)
                    stageDoors |= door != null && door.IsStage;
            if (!level.HasCues && !stageDoors) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);

            if (stageDoors)
            {
                Material brass = FootprintLit("MAT_Greybox_Ch7_StageFrame", StageFrameColor);
                foreach (RoomLayout room in level.rooms)
                {
                    if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                    Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
                    if (geometry == null) continue;
                    foreach (DoorLayout door in room.doors)
                        if (door != null && door.IsStage)
                            foreach (Transform child in geometry)
                                if (child.name.StartsWith($"DoorFrame_{door.socketId}_", System.StringComparison.Ordinal)
                                    && child.TryGetComponent(out Renderer r))
                                    r.sharedMaterial = brass;
                }
            }
            if (!level.HasCues) return;

            Material post = FootprintLit("MAT_Greybox_Ch7_GoPost", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.2f));
            Material grip = FootprintLit("MAT_Greybox_Ch7_GoGrip", StageFrameColor);
            Material lampMat = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch7_CueLamp", NullSpacePalette.Ivory);
            foreach (CueGoLayout go in level.cueDesk.go)
            {
                if (!ctx.Rooms.TryGetValue(go.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                var lever = new GameObject("CueGo_" + go.id);
                lever.transform.SetParent(points != null ? points : roomRoot, false);
                lever.transform.localPosition = go.position;
                lever.transform.localRotation = Quaternion.Euler(0f, go.yaw, 0f);
                Vector3 size = LevelLayout.CueGoSize;
                var box = lever.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, size.y * 0.5f, 0f);
                box.size = size;
                LanternPart(lever.transform, $"CueGo_{go.id}_Post", new Vector3(0f, 0.45f, 0f), new Vector3(0.18f, 0.9f, 0.18f), cube, post, true);
                var pivot = new GameObject($"CueGo_{go.id}_Pivot").transform;
                pivot.SetParent(lever.transform, false);
                pivot.localPosition = new Vector3(0f, 0.9f, 0f);
                LanternPart(pivot, $"CueGo_{go.id}_Handle", new Vector3(0f, 0.12f, 0.08f), new Vector3(0.06f, 0.3f, 0.06f), cube, grip, true);
                lever.AddComponent<CueGo>().Configure(go.id, pivot);
            }
            // a desk lamp above each cue slot (its state colour: Active / Overridden / Blocked)
            var slotViews = new Dictionary<string, Transform>();
            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>())
                {
                    Transform slot = roomRoot.Find($"{GreyboxRoomBuilder.InteractionPointsName}/ItemSlot_{s.id}");
                    if (slot != null) slotViews[s.id] = slot;
                }
            }
            foreach (string id in level.cueDesk.slots)
            {
                if (!slotViews.TryGetValue(id, out Transform slot)) continue;
                ItemSlotLayout s = level.FindItemSlot(id).slot;
                var lamp = LanternPart(slot, $"CueLamp_{id}", new Vector3(0f, s.Size.y + 0.08f, 0f), new Vector3(0.12f, 0.06f, 0.12f), cube, lampMat, false);
                lamp.enabled = false;
            }

            var system = new GameObject(CueSystem.ObjectName).AddComponent<CueSystem>();
            system.Graph = ctx.Graph;
        }
    }
}
