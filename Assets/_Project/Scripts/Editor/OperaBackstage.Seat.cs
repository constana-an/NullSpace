using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static partial class OperaBackstage
    {
        /// <summary>Height of the cut figures on the post's and the tray's small brass plates.</summary>
        public const float Seat13NumberHeight = .03f;
        /// <summary>Side quest N3's two views, room-local: seat 13's eye in the stalls, and the audience's side of the stage
        /// (just inside its south wall; the wall's back is never in frame).</summary>
        public static readonly Vector3 SeatEyeLocal = new Vector3(-1.5f, 1.22f, .62f), StageEyeLocal = new Vector3(0f, 1.62f, -4.6f);

        /// <summary>
        /// Side quest N3: seat 13 = the aisle seat of west row 05. The post and the tray are level JSON fixtures (their
        /// colliders and slots are the solver's); this dresses them, numbers them, and adds the seat's interaction box
        /// (1–2 cm proud of the row's block, so nobody can stand anywhere new) with the <see cref="AudienceSeat"/> view.
        /// </summary>
        static void BuildAudienceSeat(LevelBuildContext ctx, Material side13)
        {
            Transform stalls = ctx.Rooms["Room_STALLS"], stage = ctx.Rooms["Room_STAGE"];
            // review 2026-12-21: on the main line's way, so a small brass plate with the number cut in (serif place
            // font, dark), not a big white-on-black sign; the post itself still marks the seat
            Font font = SnowInnLevelStyle.PlaceFont();
            Material ink = SnowInnLevelStyle.PlaceTextMaterial(font);

            foreach (string id in new[] { "Seat13_Post", "Tray13_Stand" })
            {
                Bounds b = TakeFixtures(stalls, id);
                bool post = id == "Seat13_Post";
                // the number faces whoever comes down the aisle from the foyer (the post) or through its door (the tray)
                var rig = Mount(stalls, "N3 " + id, new Vector3(b.center.x, b.min.y, b.center.z));
                rig.localRotation = Quaternion.Euler(0f, post ? 0f : 180f, 0f);
                Side13(rig, post ? "SeatPost" : "TicketStand", Vector3.zero, side13);
                // on the modelled plate (build_side13.py, plaque): digits stay out of the mesh and its textures
                float high = post ? .770f : .832f, face = post ? -.1075f : -.2015f;
                var text = Mount(rig, "Number", new Vector3(0, high, face)).gameObject.AddComponent<TextMesh>();
                text.font = font;
                text.GetComponent<MeshRenderer>().sharedMaterial = ink;
                text.fontSize = 0;
                text.characterSize = Seat13NumberHeight * 10f / 56f;
                text.anchor = TextAnchor.MiddleCenter;
                text.color = CutInk;
                text.text = "13";
                Thicken(text);
            }
            HideSlotPlate(stalls, "Seat13_Clip");
            HideSlotPlate(stalls, "Tray_13");

            Transform seatEye = Eye(stalls, "Seat 13 eye", SeatEyeLocal, stalls.TransformPoint(new Vector3(0f, 3.9f, 13f)));
            Transform stageEye = Eye(stage, "Seat 13 stage view", StageEyeLocal, stage.TransformPoint(new Vector3(0f, 2.35f, 5f)));
            var seat = Mount(stalls, "Seat 13", new Vector3(-1.5f, 0f, .6f));
            var box = seat.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .235f, 0f);
            box.size = new Vector3(.62f, .47f, .62f);
            seat.gameObject.AddComponent<AudienceSeat>().Configure("Seat13_Clip", "Ticket_13", seatEye, stageEye);
        }

        static Transform Eye(Transform room, string name, Vector3 local, Vector3 lookAt)
        {
            Transform eye = Mount(room, name, local);
            eye.rotation = Quaternion.LookRotation(lookAt - eye.position, Vector3.up);
            return eye;
        }
    }
}
