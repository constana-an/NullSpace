using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        /// <summary>Greybox items: the look's size by kind (x width, y thickness, z length; paper lies flat).</summary>
        static readonly Dictionary<string, Vector3> s_ItemLook = new Dictionary<string, Vector3>
        {
            { "tag", new Vector3(0.08f, 0.012f, 0.12f) },
            { "programme", new Vector3(0.15f, 0.012f, 0.21f) },
            { "score", new Vector3(0.21f, 0.008f, 0.3f) },
            { "ticket", new Vector3(0.08f, 0.008f, 0.16f) },
            { "gel", new Vector3(0.25f, 0.025f, 0.25f) },
            { "baton", new Vector3(0.035f, 0.035f, 0.42f) },
            { "prop", new Vector3(0.2f, 0.2f, 0.2f) },
        };

        /// <summary>How far an item slot's plate stands above the slot height (= the top of what it rests on), and how far
        /// its sides stay inside the slot box: never in a plane with the counter, ledge or wall (CoplanarFaceCheck).</summary>
        internal const float SlotPlateRise = 0.002f, SlotPlateInset = 0.002f;

        /// <summary>The item's pick box is at least this big on every axis, so small paper is easy to aim at.</summary>
        const float MinItemPickSide = 0.18f;
        /// <summary>The bundled UI font (its subset keeps <see cref="ItemMarks.Symbols"/>).</summary>
        internal const string ItemMarkFontPath = "Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf";

        /// <summary>
        /// Ch7 carry §4: per item slot <c>InteractionPoints/ItemSlot_&lt;id&gt;</c> (BoxCollider = the interaction box +
        /// <see cref="ItemSlot"/>; renderer <c>ItemSlot_&lt;id&gt;_Base</c>; child <c>ItemSlot_&lt;id&gt;_Seat</c> = the place
        /// point), per item <c>Item_&lt;id&gt;</c> on its slot's seat (BoxCollider + <see cref="CarryItem"/>; renderer
        /// <c>Item_&lt;id&gt;_Body</c> and a runtime code label <c>Item_&lt;id&gt;_Code</c>), and the <c>Carry</c> scene
        /// object. Only in levels with items / item slots: other scenes stay byte-identical.
        /// </summary>
        static void BuildCh7Carry(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.HasCarry) return;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            Material slotBase = FootprintLit("MAT_Greybox_Ch7_SlotBase", Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.3f));

            var seats = new Dictionary<string, Transform>();
            foreach (RoomLayout room in level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);
                Transform parent = points != null ? points : roomRoot;
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>())
                    seats[s.id] = BuildItemSlot(room, s, parent, cube, slotBase);
            }
            foreach (RoomLayout room in level.rooms)
                foreach (ItemLayout item in room.items ?? new List<ItemLayout>())
                {
                    Transform t = BuildItem(item, cube);
                    if (seats.TryGetValue(item.slot ?? "", out Transform seat)) t.SetParent(seat, false);
                }

            var system = new GameObject(CarrySystem.ObjectName).AddComponent<CarrySystem>();
            system.Graph = ctx.Graph;
        }

        static Transform BuildItemSlot(RoomLayout room, ItemSlotLayout s, Transform parent, Mesh cube, Material baseMaterial)
        {
            Vector3 size = s.Size;
            var go = new GameObject("ItemSlot_" + s.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = s.position;
            go.transform.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
            var seat = new GameObject($"ItemSlot_{s.id}_Seat").transform;
            seat.SetParent(go.transform, false);
            go.AddComponent<ItemSlot>().Configure(s.id, room.roomId, s.accepts?.kind, s.accepts?.code, s.@lock, s.nameKey, s.powers, seat);
            // a thin plate under the place point (the art line swaps it through ArtParts; the slot keeps only its box).
            // Z-fighting (playtest 2026-12-11, ticket gate / locker 07): slots stand on a counter / ledge whose top is the
            // slot height, so the plate's top stands SlotPlateRise proud of it, and its sides stay SlotPlateInset inside
            // the slot box (off the wall a rack or holder stands against). Items still sit on the seat at the slot height.
            float top = SlotPlateRise, bottom = -0.012f;
            LanternPart(go.transform, $"ItemSlot_{s.id}_Base", new Vector3(0f, (top + bottom) * 0.5f, 0f),
                new Vector3(size.x - 2f * SlotPlateInset, top - bottom, size.z - 2f * SlotPlateInset), cube, baseMaterial, false);
            return seat;
        }

        static Transform BuildItem(ItemLayout item, Mesh cube)
        {
            Vector3 look = s_ItemLook.TryGetValue(item.kind ?? "", out Vector3 v) ? v : new Vector3(0.15f, 0.05f, 0.15f);
            var go = new GameObject("Item_" + item.id);
            var box = go.AddComponent<BoxCollider>();
            Vector3 pick = Vector3.Max(look, Vector3.one * MinItemPickSide);
            box.center = new Vector3(0f, pick.y * 0.5f, 0f);
            box.size = pick;
            go.AddComponent<CarryItem>().Configure(item.id, item.kind, item.code);
            Material body = FootprintLit($"MAT_Greybox_Ch7_Item_{item.kind}", ItemColor(item.kind, item.code));
            if (item.kind == "gel") body = FootprintLit($"MAT_Greybox_Ch7_Item_gel_{item.code}", ItemColor(item.kind, item.code));
            LanternPart(go.transform, $"Item_{item.id}_Body", new Vector3(0f, look.y * 0.5f, 0f), look, cube, body, true);
            if (!string.IsNullOrEmpty(item.code))
            {
                var label = new GameObject($"Item_{item.id}_Code");
                label.transform.SetParent(go.transform, false);
                label.transform.localPosition = new Vector3(0f, look.y + 0.002f, 0f);
                label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lying on the top face, reading from -Z
                var text = label.AddComponent<TextMesh>();
                text.text = ItemMarks.Mark(item.kind, item.code); // symbols, not English words (bilingual parity)
                text.font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(ItemMarkFontPath) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 64;
                // a row of marks (the programme's ◐★★) shrinks to stay on the sheet
                text.characterSize = Mathf.Min(look.x, look.z) * 0.6f / 6.4f * Mathf.Min(1f, 1.5f / Mathf.Max(1, text.text.Length));
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = NullSpacePalette.Navy;
                var renderer = label.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = text.font.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go.transform;
        }

        /// <summary>Greybox colour by kind (never red: red is the reconfigurable door's, Ch7 brief §4).</summary>
        static Color ItemColor(string kind, string code)
        {
            switch (kind)
            {
                case "tag": return new Color(0.78f, 0.62f, 0.3f); // brass
                case "ticket": return NullSpacePalette.Peach;
                case "programme":
                case "score": return NullSpacePalette.Ivory;
                case "baton": return new Color(0.93f, 0.93f, 0.9f);
                case "gel": return code == "moonblue" ? new Color(0.35f, 0.85f, 0.95f) : code == "amber" ? new Color(1f, 0.72f, 0.3f) : Color.white;
                default: return new Color(0.75f, 0.72f, 0.62f);
            }
        }
    }
}
