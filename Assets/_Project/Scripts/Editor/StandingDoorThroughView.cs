using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch6 §3.4 (W3): in Greybox levels with standing doors, every connected membrane shows its partner room
    /// (<see cref="MembraneThroughView"/>, PartnerDoor), so each face of a standing door shows its own destination.
    /// Also every Greybox level listed in <c>Data/Styles/GreyboxThroughView.json</c> (impossible-space sandboxes: their
    /// moments are read through the films), which also show same-room pairs (<see cref="MembraneThroughView.AllowSameRoom"/>).
    /// Nothing for any other level. Only calls the public <see cref="ThroughViewSetup"/> API.
    /// </summary>
    public static class StandingDoorThroughView
    {
        /// <summary>Cube edge (pixels) for the greybox films (§3.4, 待确认).</summary>
        public const int CubeSize = 512;

        public const string MaterialName = "MAT_Greybox_MembraneView";

        /// <summary>Greybox film: Peach veil far away with an Ivory glow edge, clear up close (the chapter 4 numbers).</summary>
        public static ThroughViewSetup.Look GreyboxLook => new ThroughViewSetup.Look
        {
            Film = NullSpacePalette.Peach, Edge = NullSpacePalette.Ivory, Ring = NullSpacePalette.Ivory,
            See = 0.6f, Tint = 0.3f, ClearNear = 1.6f, ClearFar = 5f, EdgeGlow = 1.2f, EdgeWidth = 0.08f, Sheen = 0.2f,
            Exposure = 1f, EdgeMode = 0,
        };

        /// <summary>Greybox levels that get see-through films although they have no standing doors.</summary>
        public const string OptInPath = "Assets/_Project/Data/Styles/GreyboxThroughView.json";

        [System.Serializable]
        class OptIn { public string[] levels = new string[0]; }

        /// <summary>True when <paramref name="levelId"/> is listed in <see cref="OptInPath"/>.</summary>
        public static bool IsOptedIn(string levelId)
        {
            if (string.IsNullOrEmpty(levelId) || !System.IO.File.Exists(OptInPath)) return false;
            OptIn list = JsonUtility.FromJson<OptIn>(System.IO.File.ReadAllText(OptInPath));
            return list?.levels != null && System.Array.IndexOf(list.levels, levelId) >= 0;
        }

        public static void Apply(LevelBuildContext ctx)
        {
            if (ctx?.Level == null || ctx.Graph == null) return;
            if (!ctx.Level.HasStandingDoors && !IsOptedIn(ctx.Level.levelId)) return;
            MembraneThroughView view = ThroughViewSetup.Install(ctx, ThroughViewSetup.Material(MaterialName, GreyboxLook), -1);
            view.CubeSize = CubeSize;
            // impossible-space sandboxes: a corridor joined to itself shows itself (endless corridor / Penrose stairs)
            if (IsOptedIn(ctx.Level.levelId)) view.AllowSameRoom = true;
        }
    }
}
