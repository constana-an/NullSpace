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
            BuildCueSlotMarks(level, slotViews, cube);
            BuildCueDoorHints(level, ctx, cube);

            var system = new GameObject(CueSystem.ObjectName).AddComponent<CueSystem>();
            system.Graph = ctx.Graph;
        }

        /// <summary>Greybox wood of a page clip (batch 1: reads unlike a cue slot; not red).</summary>
        public static readonly Color PageClipWood = new Color(0.52f, 0.38f, 0.24f);

        /// <summary>
        /// Batch 1 (slice playtest 2026-12-08: "the cue slots are hard to see"): each cue slot gets its number lying on the
        /// plate (<c>ItemSlot_&lt;id&gt;_Number</c>, covered by a page once one is in) and the outline of a page
        /// (<c>ItemSlot_&lt;id&gt;_Outline_*</c>, thin Unlit strips around where the page lies). Every other slot that takes
        /// cue pages is a page clip: a standing board with a brass clip behind the place point (<c>ItemSlot_&lt;id&gt;_Clip*</c>).
        /// Renderers only, no colliders (the slot's interaction box is unchanged).
        /// </summary>
        static void BuildCueSlotMarks(LevelLayout level, Dictionary<string, Transform> slotViews, Mesh cube)
        {
            Material ink = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch7_CueSlotInk", NullSpacePalette.Ivory);
            Font font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(ItemMarkFontPath) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Vector3 page = s_ItemLook["score"];
            float w = page.x + 0.04f, d = page.z + 0.04f;
            const float strip = 0.012f, lift = SlotPlateRise + 0.0015f; // on the slot plate
            for (int i = 0; i < level.cueDesk.slots.Count; i++)
            {
                string id = level.cueDesk.slots[i];
                if (!slotViews.TryGetValue(id, out Transform slot)) continue;
                LanternPart(slot, $"ItemSlot_{id}_Outline_N", new Vector3(0f, lift, d * 0.5f), new Vector3(w + strip, 0.002f, strip), cube, ink, false);
                LanternPart(slot, $"ItemSlot_{id}_Outline_S", new Vector3(0f, lift, -d * 0.5f), new Vector3(w + strip, 0.002f, strip), cube, ink, false);
                LanternPart(slot, $"ItemSlot_{id}_Outline_E", new Vector3(w * 0.5f, lift, 0f), new Vector3(strip, 0.002f, d), cube, ink, false);
                LanternPart(slot, $"ItemSlot_{id}_Outline_W", new Vector3(-w * 0.5f, lift, 0f), new Vector3(strip, 0.002f, d), cube, ink, false);
                var label = new GameObject($"ItemSlot_{id}_Number");
                label.transform.SetParent(slot, false);
                label.transform.localPosition = new Vector3(0f, SlotPlateRise + 0.002f, 0f);
                label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lying on the plate, reading from -Z (like the item codes)
                var text = label.AddComponent<TextMesh>();
                text.text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                text.font = font;
                text.fontSize = 64;
                text.characterSize = 0.16f / 6.4f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = NullSpacePalette.Ivory;
                var renderer = label.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = font.material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Material wood = FootprintLit("MAT_Greybox_Ch7_PageClipWood", PageClipWood);
            Material brass = FootprintLit("MAT_Greybox_Ch7_StageFrame", StageFrameColor);
            var cueSlots = new HashSet<string>(level.cueDesk.slots);
            foreach (RoomLayout room in level.rooms)
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>())
                {
                    if (cueSlots.Contains(s.id) || s.accepts?.kind != "score" || !string.IsNullOrEmpty(s.accepts?.code)) continue;
                    if (!slotViews.TryGetValue(s.id, out Transform slot)) continue;
                    float back = s.Size.z * 0.5f - 0.02f;
                    LanternPart(slot, $"ItemSlot_{s.id}_Clip", new Vector3(0f, 0.17f, back), new Vector3(page.x + 0.08f, 0.34f, 0.025f), cube, wood, true);
                    LanternPart(slot, $"ItemSlot_{s.id}_ClipBar", new Vector3(0f, 0.31f, back - 0.022f), new Vector3(0.12f, 0.035f, 0.02f), cube, brass, true);
                }
        }

        /// <summary>
        /// Batch 1 ("nothing on the north wall says a door could be there"): per concealed door that a cue reveals, its
        /// outline on the room side of the wall (<c>CueDoorHint_&lt;socket&gt;_Outline_*</c>: dark Unlit strips a few mm proud
        /// of the wall, under the socket so they turn with the shell) and a wire (<c>_Wire</c>) from each sensor on that
        /// wall that powers it to the outline's top. <see cref="CueDoorHint"/> lights them with power and hides the outline
        /// once the door is revealed. Renderers only, no colliders.
        /// </summary>
        static void BuildCueDoorHints(LevelLayout level, LevelBuildContext ctx, Mesh cube)
        {
            Material line = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_Ch7_DoorHint", CueDoorHint.Dark);
            const float strip = 0.04f, depth = 0.006f;
            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                foreach (DoorLayout door in room.doors)
                {
                    if (door == null || !door.concealed || !level.CueReveals(door.socketId) || door.IsHatch) continue;
                    Transform socket = roomRoot.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}");
                    if (socket == null) continue;
                    var hint = new GameObject($"CueDoorHint_{door.socketId}").transform;
                    hint.SetParent(socket, false);
                    float z = -(room.wallThickness * 0.5f + depth * 0.5f + 0.002f), half = door.width * 0.5f + strip * 0.5f, top = door.height + strip * 0.5f;
                    var outline = new List<Renderer>
                    {
                        LanternPart(hint, $"CueDoorHint_{door.socketId}_Outline_L", new Vector3(-half, door.height * 0.5f, z), new Vector3(strip, door.height, depth), cube, line, false),
                        LanternPart(hint, $"CueDoorHint_{door.socketId}_Outline_R", new Vector3(half, door.height * 0.5f, z), new Vector3(strip, door.height, depth), cube, line, false),
                        LanternPart(hint, $"CueDoorHint_{door.socketId}_Outline_T", new Vector3(0f, top, z), new Vector3(door.width + strip * 2f, strip, depth), cube, line, false),
                    };
                    var wire = new List<Renderer>();
                    foreach (FixtureLayout fx in room.fixtures ?? new List<FixtureLayout>())
                    {
                        if (fx == null || !fx.IsSensor || fx.powers == null || !fx.powers.Contains(door.socketId)) continue;
                        Transform sensor = roomRoot.Find($"{GreyboxRoomBuilder.GeometryName}/Sensor_{fx.id}");
                        if (sensor == null || !sensor.TryGetComponent(out Renderer sensorRenderer)) continue;
                        Vector3 from = socket.InverseTransformPoint(sensorRenderer.bounds.center);
                        if (Mathf.Abs(from.z - z) > 0.4f) continue; // not on this wall: no wire across the room
                        var a = new Vector2(from.x, from.y);
                        var b = new Vector2(0f, top + strip * 0.5f);
                        Vector2 dir = b - a;
                        if (dir.magnitude < 0.1f) continue;
                        Renderer r = LanternPart(hint, $"CueDoorHint_{door.socketId}_Wire_{fx.id}", new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, z),
                            new Vector3(dir.magnitude, 0.025f, depth), cube, line, false);
                        r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                        wire.Add(r);
                    }
                    hint.gameObject.AddComponent<CueDoorHint>().Configure(door.socketId, outline.ToArray(), wire.ToArray());
                }
            }
        }
    }
}
