using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static partial class OperaBackstage
    {
        /// <summary>Side quest N3's two views, room-local: seat 13's eye in the stalls, and the audience's side of the stage
        /// (just inside its south wall; the wall's back is never in frame).</summary>
        public static readonly Vector3 SeatEyeLocal = new Vector3(-1.5f, 1.22f, .62f), StageEyeLocal = new Vector3(0f, 1.62f, -4.6f);

        /// <summary>
        /// Side quest N3: seat 13 = the aisle seat of west row 05. The post and the tray are level JSON fixtures (their
        /// colliders and slots are the solver's); this dresses them, numbers them, and adds the seat's interaction box
        /// (1–2 cm proud of the row's block, so nobody can stand anywhere new) with the <see cref="AudienceSeat"/> view.
        /// </summary>
        static void BuildAudienceSeat(LevelBuildContext ctx)
        {
            Transform stalls = ctx.Rooms["Room_STALLS"], stage = ctx.Rooms["Room_STAGE"];
            Transform geometry = stalls.Find(GreyboxRoomBuilder.GeometryName);
            Material wood = TheatreMaterial("TicketCabinetWalnut"), brass = TheatreMaterial("Gold");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var ink = GreyboxLevelStyle.GetOrCreateShaderMaterial(LevelPresentationBuilder.WorldTextMaterialName,
                NullSpace.Rendering.WorldTextFont.ShaderName);
            if (ink.mainTexture != font.material.mainTexture) ink.mainTexture = font.material.mainTexture;

            foreach (string id in new[] { "Seat13_Post", "Tray13_Stand" })
            {
                Transform body = geometry.Find("Fixture_" + id) ?? throw new FileNotFoundException(id);
                body.GetComponent<MeshRenderer>().sharedMaterial = wood;
                Bounds b = body.GetComponent<MeshRenderer>().bounds;
                Vector3 at = stalls.InverseTransformPoint(b.center), size = b.size;
                bool post = id == "Seat13_Post";
                // the number faces whoever comes down the aisle from the foyer (the post) or through its door (the tray)
                var rig = Mount(stalls, "N3 " + id, at);
                rig.localRotation = Quaternion.Euler(0f, post ? 0f : 180f, 0f);
                float face = -size.z * .5f, high = size.y * .5f - (post ? .13f : .16f), wide = post ? .15f : .22f;
                Block(rig, "Number frame", new Vector3(0, high, face - .004f), new Vector3(wide, wide * .78f, .014f), brass);
                Block(rig, "Number plate", new Vector3(0, high, face - .008f), new Vector3(wide * .88f, wide * .66f, .014f), TheatreMaterial("ScenicIron"));
                var text = Mount(rig, "Number", new Vector3(0, high, face - .017f)).gameObject.AddComponent<TextMesh>();
                text.font = font;
                text.GetComponent<MeshRenderer>().sharedMaterial = ink;
                text.fontSize = 64;
                text.characterSize = wide * .115f;
                text.anchor = TextAnchor.MiddleCenter;
                text.color = new Color(.97f, .92f, .8f);
                text.text = "13";
                Block(rig, "Foot", new Vector3(0, -size.y * .5f + .03f, 0), new Vector3(size.x + .03f, .058f, size.z + .03f), brass);
            }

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
