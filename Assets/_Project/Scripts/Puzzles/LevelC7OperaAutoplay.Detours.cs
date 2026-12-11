using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public partial class LevelC7OperaAutoplay
    {
        static bool VisitDetours => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-operaDetours") >= 0;

        IEnumerator VisitDome()
        {
            var gallery = GameObject.Find("ChandelierGallery").transform;
            var lift = gallery.GetComponentInChildren<MovingPlatform>();
            var rider = lift.transform.Find("RiderPull");
            var call = gallery.Find("StallsCall");
            var stand = gallery.TransformPoint(new Vector3(-2.05f, 0f, -.25f));
            yield return Use(stand, call.position, () => lift.Motion.Target == 0, "called the chandelier");
            yield return Until(() => !lift.IsMoving, 8f);
            yield return WalkTo(lift.transform.position, .13f, 8f);
            yield return Use(m_Motor.FeetPosition, rider.position, () => lift.Motion.Target == 1, "rode the chandelier up");
            yield return Until(() => !lift.IsMoving, 8f);
            yield return WalkTo(gallery.TransformPoint(new Vector3(0f, 7.25f, 2.9f)), .18f, 8f);
            var fresco = gallery.Find("CeilingRose/DomeFresco");
            yield return Aim(fresco.position);
            if (!Check(Vector3.Distance(m_Camera.ViewCamera.transform.position, fresco.position) < 3.2f, "saw the dome fresco from the gallery")) yield break;
            yield return Wait(.8f);
            yield return WalkTo(lift.transform.position, .13f, 8f);
            yield return Use(m_Motor.FeetPosition, rider.position, () => lift.Motion.Target == 0, "rode back to the stalls");
            yield return Until(() => !lift.IsMoving, 8f);
            yield return WalkTo(gallery.TransformPoint(new Vector3(-2.8f, 0f, -.65f)), .2f, 8f);
        }

        IEnumerator VisitMask()
        {
            var nook = GameObject.Find("DressingRoom").transform;
            var tray = nook.GetComponentInChildren<OperaDressingMask>();
            var entry = nook.TransformPoint(new Vector3(1.94f, 0, -.68f));
            var aisle = nook.TransformPoint(new Vector3(.06f, 0, -.67f));
            yield return WalkTo(entry, .16f, 8f);
            yield return WalkTo(aisle, .15f, 8f);
            yield return Use(nook.TransformPoint(new Vector3(0, 0, .21f)), tray.transform.position,
                () => !tray.CanInteract, "returned the dressing-room mask");
            yield return Wait(1.8f);
            if (!Check(nook.GetComponentsInChildren<MeshRenderer>().Count(r => r.name.StartsWith("Vanity_Bulb_")
                    && r.sharedMaterial.name == "M_C7R_ChandelierFlame") == 7, "seven mirror bulbs lit")) yield break;
            yield return WalkTo(aisle, .16f, 8f);
            yield return WalkTo(entry, .16f, 8f);
        }

        IEnumerator VisitPrints()
        {
            var room = GameObject.Find(Cube).GetComponent<RoomShell>();
            var prints = room.GetComponentsInChildren<TextMesh>().Where(t => t.transform.parent.name.StartsWith("Playbill_")).ToArray();
            var seen = new HashSet<string>();
            yield return WalkTo(room.PivotWorld + Vector3.down * 4f + Vector3.right * 1.8f, .18f, 8f);
            for (int turn = 0; turn < 4; turn++)
            {
                var poster = prints.Single(t => Vector3.Dot(t.transform.up, Vector3.up) > .99f);
                yield return Aim(poster.transform.parent.Find("Print").position);
                seen.Add(poster.text);
                yield return Rotate(1);
                if (Passed == false) yield break;
            }
            Check(seen.Count == 4 && m_Graph.IsTraversable("Socket_CUBE_S"), "four different prints, cube returned to its entrance");
        }

        IEnumerator VisitFlyLines()
        {
            var rig = GameObject.Find("SceneryLines").transform;
            var stand = rig.TransformPoint(new Vector3(-.65f, .02f, -1.85f));
            foreach (var handle in rig.GetComponentsInChildren<OperaFlyLine>())
            {
                while (handle.CanInteract && Passed == null)
                {
                    yield return Use(stand, handle.transform.position, () => !handle.CanInteract, "pulled the scenery line");
                    yield return Wait(.65f);
                }
            }
            Check(CarrySystem.Find().ItemIn("WinchShelf") == "Page_Curtain", "changed the cloth without taking the curtain page");
        }
    }
}
