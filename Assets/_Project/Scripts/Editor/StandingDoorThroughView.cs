using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch6 §3.4 (W3): in Greybox levels with standing doors, every connected membrane shows its partner room
    /// (<see cref="MembraneThroughView"/>, PartnerDoor), so each face of a standing door shows its own destination.
    /// Nothing for any other level (existing scenes stay byte-identical). Only calls the public
    /// <see cref="ThroughViewSetup"/> API; <c>MembraneThroughView</c> itself is unchanged.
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

        public static void Apply(LevelBuildContext ctx)
        {
            if (ctx?.Level == null || !ctx.Level.HasStandingDoors || ctx.Graph == null) return;
            MembraneThroughView view = ThroughViewSetup.Install(ctx, ThroughViewSetup.Material(MaterialName, GreyboxLook), -1);
            view.CubeSize = CubeSize;
        }
    }
}
