using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Marks painted on one face of a rotatable room that show only while that face is the floor and the room is at
    /// rest (playtest 2026-12-07, chapter 3 A-1: the safe landing frame beside T_02 after the fold back from P). Reads
    /// the shell's pose only; renderers, no colliders. Runs before <see cref="MembraneThroughView"/> (order 200), so a
    /// film captured the frame a pose settles already shows the marks.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class FaceDownMarks : MonoBehaviour
    {
        /// <summary>cos of the largest angle between the face's inward normal and the room's down that counts as floor.</summary>
        public const float FloorDot = 0.99f;

        [SerializeField] RoomShell room;
        [SerializeField] Vector3 localFace;   // the face's outward normal in the room frame (East = +X)
        [SerializeField] Renderer[] marks;

        public bool Shown { get; private set; }
        public IReadOnlyList<Renderer> Marks => marks;

        public void Configure(RoomShell shell, Vector3 face, Renderer[] renderers)
        {
            room = shell;
            localFace = face.normalized;
            marks = renderers;
            Refresh();
        }

        /// <summary>The face lies on the floor: the room's local down points out through it.</summary>
        public bool FaceIsFloor => room != null && Vector3.Dot(room.LocalDown, localFace) > FloorDot;

        public void Refresh()
        {
            bool show = room != null && !room.IsBusy && FaceIsFloor;
            Shown = show;
            if (marks == null) return;
            foreach (Renderer r in marks) if (r != null && r.enabled != show) r.enabled = show;
        }

        /// <summary>Editor captures place poses without play: refresh every instance in the open scenes.</summary>
        public static void RefreshAll()
        {
            foreach (FaceDownMarks m in FindObjectsByType<FaceDownMarks>(FindObjectsInactive.Include, FindObjectsSortMode.None)) m.Refresh();
        }

        void OnEnable() => Refresh();
        void LateUpdate() => Refresh();
    }
}
