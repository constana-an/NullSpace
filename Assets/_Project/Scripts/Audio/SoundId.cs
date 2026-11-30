namespace NullSpace.Audio
{
    /// <summary>
    /// Every game sound (S8C contract §1). Ids marked "素材" resolve to Kenney CC0 clips through
    /// <see cref="SoundBank"/>; the rest are procedurally synthesised by their owner as the fallback when a clip is
    /// missing (the contract's "CC0 first, synth fallback" rule — behaviour with no clips is the old synth sound).
    /// </summary>
    public enum SoundId
    {
        FootstepConcrete,
        LandSoft,
        RotateStart,
        RotateSettle,
        RotateLoop,
        ConnectSelect,
        ConnectCommit,
        ConnectSeal,
        Reject,
        TraverseStart,
        TraversePass,
        TraverseArrive,
        BoxContact,
        BoxScrape,
        BoxLand,
        PlatePress,
        PlateRelease,
        UiHover,
        UiConfirm,
        UiTick,
        FallWind,
        AmbientDrone,
        AmbientWind,
        MonumentBell,
        MonumentStone,
        MonumentStar,
        MonumentBrass,
        MonumentLatch,
        MonumentCreak,
        MonumentPianoA3,
        MonumentPianoA4,
        MonumentHarpD4,
        MonumentHarpA4,
        MonumentCelloD2,
        MonumentCelloA2,
        MonumentOrganC3,
        MonumentOrganFs3,
        MonumentTubularBell,
        MonumentBowedCymbal
    }
}
