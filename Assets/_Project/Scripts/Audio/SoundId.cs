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
        // Shared CC0 VSCO-2-CE chamber instruments across Chapters 1-6 (named Monument* when first introduced in Ch5;
        // kept unrenamed so serialized SO_SoundBank enum bindings remain compatible).
        MonumentPianoA3,
        MonumentPianoA4,
        MonumentHarpD4,
        MonumentHarpA4,
        MonumentCelloD2,
        MonumentCelloA2,
        MonumentOrganC3,
        MonumentOrganFs3,
        MonumentTubularBell,
        MonumentBowedCymbal,
        // 2026-12-02 audio line. Appended (SO_SoundBank stores the enum's integer value).
        // Footsteps by surface (FootstepSurfaces): stone / ice reuse the concrete clips with their own pitch / level.
        FootstepCarpet,
        FootstepWood,
        FootstepMetal,
        FootstepSnow,
        FootstepWater,
        FootstepGrass,
        FootstepStone,
        FootstepIce,
        // Ch6 steam / ice (SteamMeltAudio): CC0 clips, the old synthesis stays the fallback.
        SteamHiss,
        IceCreak,
        IceDrip,
        IceCrash,
        IceCrackle,
        // Ch1–3 chamber instruments (ChamberScore), VSCO-2-CE, named by their sounding pitch.
        ChamberGlockG5,
        ChamberGlockC6,
        ChamberMarimbaF4,
        ChamberMarimbaC5,
        ChamberFluteA4,
        ChamberFluteE5,
        ChamberClarinetD4,
        ChamberClarinetAs4,
        ChamberPizzD4,
        ChamberPizzC5,
        // Ch6 Snow Inn onsen / pond ambient water loop (SnowInnMusicDirector).
        OnsenWater
    }
}
