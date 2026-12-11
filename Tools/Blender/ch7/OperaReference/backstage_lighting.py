"""Local work lights for the fly system and backstage crossover."""

# Reduce the wide washes before adding light to surfaces players need to read.
# These are realtime fixtures; the baked auditorium and the stage cues are separate.
ADJUSTMENTS = {
    "WingFill": dict(intensity=.76, range=4.65, color=[1,.76,.56]),
    "WingDamaskWash": dict(intensity=.74, range=3.25, angle=61),
    "FlyGalleryWorkGlow": dict(intensity=.39, range=2.85),
    "WingWorkingLight": dict(intensity=1.32, range=4.65, angle=67),
    "LeftWingWorkBeam": dict(intensity=1.62, range=4.55, angle=66),
    "LeftFlyHeadRake": dict(intensity=2.68, range=4.2, angle=65, color=[.85,.91,1]),
    "RightFlyHeadRake": dict(intensity=2.53, range=4.2, angle=65, color=[.87,.92,1]),
    "ServicePractical": dict(intensity=.65, range=4.65),
    "BackstageCrossoverLamp": dict(intensity=1.45, range=6.2, angle=71,
                                  target=[6.15,54.18,1.23]),
    "LeftCrossoverWash": dict(intensity=1.89, range=4.8, angle=78,
                              target=[-8.82,53.76,1.26]),
    "LeftPortalWarmRake": dict(intensity=1.84, range=3.6, angle=68,
                               target=[-9.32,51.92,2.03]),
    "WingJambFace": dict(position=[8.63,53.62,3.88],target=[9.17,51.99,2.96],
                         intensity=1.69, range=3.83, angle=52),
    "ChapterCrossoverSillWash": dict(intensity=.91, range=3.8, angle=72),
    "RightCrossoverGuide": dict(intensity=1.11, range=4.53, angle=66,
                                 target=[9.12,52.02,1.41]),
    "TransitionDressingHall": dict(intensity=1.06, angle=63, target=[5.30,55.69,2.34]),
    "TransitionCallHall": dict(intensity=1.22, angle=61, target=[9.18,55.74,2.30]),
}


def spot(name, position, target, color, intensity, reach, angle):
    return dict(name=name,position=list(position),color=list(color),intensity=intensity,
                range=reach,kind="spot",target=list(target),angle=angle,shadows=False,bake="")


def work_lights():
    for side, label in ((-1,"Left"),(1,"Right")):
        # Graze along the castings instead of lighting the full damask wall.
        yield spot(label+"FlyWeightKeyNear",(side*10.69,46.30,3.23),
                   (side*11.86,47.23,4.21),(.84,.91,1),3.18,3.48,38)
        yield spot(label+"FlyWeightKeyFar",(side*10.73,49.71,3.52),
                   (side*11.86,49.05,4.73),(.89,.94,1),2.81,3.44,42)
        yield spot(label+"FlyBattenEdge",(side*8.06,47.55,6.19),
                   (side*6.41,48.97,7.13),(.87,.92,1),4.40,4.08,52)
    yield spot("BackstageStoreDoorKey",(-8.38,54.18,3.80),(-9.30,55.70,2.93),
               (1,.86,.71),1.78,3.7,60)
    yield spot("BackstageDressingDoorKey",(4.70,54.13,3.52),(5.32,55.54,2.76),
               (1,.85,.68),2.83,3.56,57)
