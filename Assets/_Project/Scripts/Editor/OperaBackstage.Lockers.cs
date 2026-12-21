using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Cloakroom compartment doors (review 2026-12-21, user approved): the greybox doors were flat pale panels with a
    /// blue sans number. Each of the row's thirteen doors becomes a walnut door with a raised frame and a brass plate
    /// with its number in serif figures (the place-sign font), compartment 13's door the same without the plate.
    /// Render only: the static doors stay where <see cref="C7GreyboxDressing"/> put them, the two moving doors (07 and
    /// 13) keep their platform, collider, travel and slots; the new parts ride on the platform.
    /// </summary>
    public static partial class OperaBackstage
    {
        public const string LockerDoorPrefix = "C7_LockerDoor_";
        public const string LockerPlatePrefix = "C7_LockerPlate_";
        /// <summary>Plate on the door's upper half; its number stands this high.</summary>
        /// <summary>The colour of figures cut into brass: the cut's shadow, near black.</summary>
        public static readonly Color CutInk = new Color(.055f, .035f, .02f);

        /// <summary>
        /// The serif place font's strokes are hairlines at a few centimetres and read as a faint tint on the brass
        /// (playtest review 2026-12-21, first pass): two copies 0.4 stroke-widths either side give the cut some body.
        /// </summary>
        internal static void Thicken(TextMesh text)
        {
            // children of the line itself, so they are one label with it (DoorLabelOverlapTests)
            float d = text.characterSize * .045f;
            var copies = new[] { Object.Instantiate(text.gameObject), Object.Instantiate(text.gameObject) };
            for (int i = 0; i < copies.Length; i++)
            {
                copies[i].name = text.name + " cut";
                copies[i].transform.SetParent(text.transform, false);
                copies[i].transform.localPosition = new Vector3(i == 0 ? -d : d, 0f, 0f);
                copies[i].transform.localRotation = Quaternion.identity;
                copies[i].transform.localScale = Vector3.one;
            }
        }

        public static readonly Vector2 LockerPlateSize = new Vector2(.15f, .085f);
        public const float LockerNumberHeight = .056f;

        static void FinishLockerDoors(Transform cloak, Material walnut)
        {
            Transform geometry = cloak.Find(GreyboxRoomBuilder.GeometryName);
            Transform points = cloak.Find(GreyboxRoomBuilder.InteractionPointsName);
            var frameWood = new Material(walnut) { name = "LockerDoorFrame" };
            frameWood.SetColor("_BaseColor", walnut.GetColor("_BaseColor") * new Color(.72f, .68f, .66f, 1f));
            frameWood = OperaStageFinish.Asset("LockerDoorFrame", frameWood);
            Material brass = TheatreMaterial("Brass");
            Font font = SnowInnLevelStyle.PlaceFont();
            Material ink = SnowInnLevelStyle.PlaceTextMaterial(font);
            int doors = 0;
            foreach (Transform slot in points)
            {
                if (!slot.name.StartsWith("ItemSlot_Locker_", System.StringComparison.Ordinal)) continue;
                string code = slot.name.Substring("ItemSlot_Locker_".Length);
                Transform parent;
                Vector3 centre, size;
                Transform fixedDoor = geometry.Find(C7GreyboxDressing.CompartmentPrefix + "Door_" + code);
                if (fixedDoor != null)
                {
                    parent = geometry;
                    centre = fixedDoor.localPosition;
                    size = fixedDoor.localScale;
                    fixedDoor.GetComponent<MeshRenderer>().enabled = false;
                }
                else
                {
                    MovingPlatform leaf = cloak.GetComponentsInChildren<MovingPlatform>(true).SingleOrDefault(p => p.Id == $"Locker{code}_Door")
                        ?? throw new FileNotFoundException($"Locker{code}_Door");
                    parent = leaf.transform;
                    var parts = leaf.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<TextMesh>() == null).ToArray();
                    Bounds b = parts[0].bounds;
                    foreach (var r in parts) { b.Encapsulate(r.bounds); r.enabled = false; }
                    centre = parent.InverseTransformPoint(b.center);
                    size = b.size;
                }
                Transform door = Mount(parent, LockerDoorPrefix + code, centre);
                float w = size.x, h = size.y, d = size.z, front = -d * .5f;
                Part(door, "Leaf", PrimitiveType.Cube, Vector3.zero, size, walnut).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                // raised frame: stiles the full height, rails between them a touch less proud (no shared face planes)
                const float bar = .034f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Part(door, "Stile", PrimitiveType.Cube, new Vector3(side * (w * .5f - bar * .5f - .006f), 0f, front - .0035f),
                        new Vector3(bar, h - .012f, .008f), frameWood);
                    Part(door, "Rail", PrimitiveType.Cube, new Vector3(0f, side * (h * .5f - bar * .5f - .008f), front - .0025f),
                        new Vector3(w - 2f * bar - .016f, bar, .006f), frameWood);
                }
                Transform number = cloak.GetComponentsInChildren<TextMesh>(true)
                    .FirstOrDefault(t => t.name == C7GreyboxDressing.CompartmentPrefix + "Number_" + code)?.transform;
                if (C7GreyboxDressing.UnnumberedCodes.Contains(code))
                {
                    if (number != null) throw new InvalidDataException("compartment " + code + " carries a number");
                }
                else
                {
                    if (number == null) throw new FileNotFoundException("number " + code);
                    float y = h * .16f;
                    Transform plate = Part(door, LockerPlatePrefix + code, PrimitiveType.Cube, new Vector3(0f, y, front - .0035f),
                        new Vector3(LockerPlateSize.x, LockerPlateSize.y, .006f), brass);
                    plate.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                    number.SetParent(door, false);
                    number.localPosition = new Vector3(0f, y, front - .0075f);
                    number.localRotation = Quaternion.identity;
                    number.localScale = Vector3.one;
                    var text = number.GetComponent<TextMesh>();
                    text.font = font;
                    text.fontSize = 0;
                    text.fontStyle = FontStyle.Normal;
                    text.characterSize = LockerNumberHeight * 10f / 56f;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.color = CutInk; // cut into the brass
                    number.GetComponent<MeshRenderer>().sharedMaterial = ink;
                    Thicken(text);
                }
                doors++;
            }
            if (doors != 13) throw new InvalidDataException($"Room_CLOAK: {doors} compartment doors, expected 13");
        }
    }
}
