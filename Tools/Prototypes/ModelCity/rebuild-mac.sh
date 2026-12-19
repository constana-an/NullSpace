#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
root="$PWD"
unity="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity}"
[ -x "$unity" ] || { printf 'Unity 6000.3.28f1 not found at %s\n' "$unity" >&2; exit 64; }
for f in Assets/ModelCityP0/Map/{01_L0_Studio,02_L1_ModelCity}.fbx; do
  [ "$(wc -c < "$f")" -gt 200 ] || { printf 'Missing Git LFS input: %s\n' "$f" >&2; exit 64; }
done
mkdir -p Logs qa
if gitroot=$(git rev-parse --show-toplevel 2>/dev/null) && [ "$gitroot" != "$root" ]; then
  lock="$gitroot/Logs/.verify.lock"
  mkdir -p "$gitroot/Logs"
  mkdir "$lock" 2>/dev/null || { printf 'Unity batch lock already in use: %s\n' "$lock" >&2; exit 3; }
  trap 'rm -f "$lock/owner"; rmdir "$lock"' EXIT
  printf '%s %s model-city-rebuild\n' "$$" "$(date +%H:%M:%S)" > "$lock/owner"
fi
run() {
  given="$1"; shift
  printf '%s\n' "$given"
  "$unity" -batchmode -nographics -job-worker-count 2 -projectPath "$root" -executeMethod "$given" -logFile "$root/Logs/$given.log" "$@"
}
run ModelCityP0Build.Run -hero-look -continuity-look -street-axis-look
run ModelCityP0RebuildFinish.Apply
run ModelCityQ05Build.Run
run ModelCityQ06Build.Prepare
run ModelCityQ056Build.Prepare -hero-sequence
run ModelCityNorthBuild.Prepare
run ModelCityDeskBuild.Prepare
run ModelCityCargoBuild.Prepare
run ModelCityExhibitBuild.Prepare
run ModelCityBeyondBuild.Prepare
run ModelCityWorkbenchBuild.Prepare
run ModelCityWorkbenchDepth.Prepare
run ModelCityNorthCinematic.Prepare
run ModelCityCanyonSection.Prepare
run ModelCityCutawayReveal.Prepare
run ModelCitySunCourt.Prepare
run ModelCityNorthLightwell.Prepare
run ModelCityFoldRoomArt.Prepare
run ModelCityR09GalleryArt.Prepare
run ModelCityP2IAppearanceSeal.Apply
run ModelCityR09ThumbCut.Prepare
run ModelCityR09LightTurn.Prepare
run ModelCityNorthTableReveal.Prepare
run ModelCityNorthSilveredCut.Prepare
run ModelCityNorthPaperReveal.Prepare
run ModelCityLineFromTheDoor.Prepare
run ModelCityCanyonDrawnBank.Prepare
run ModelCityCanyonWorkshopHorizon.Prepare
run ModelCityModelMount.Prepare
run ModelCitySideCourtFinish.Prepare
run ModelCityCanyonDaylightLayers.Prepare
run ModelCityTrueEastWindow.Prepare
run ModelCityThresholdFoldingSquare.Prepare
run ModelCityCutPaperThreshold.Prepare
run ModelCityPaperToWood.Prepare
run ModelCityHingedHouse.Prepare
run ModelCityLightThroughSheet.Prepare
run ModelCityWorkOfMaking.Prepare
run ModelCityRegistrationBench.Prepare
run ModelCityPaperDryingCourt.Prepare
run ModelCitySoundBuild.Prepare
run ModelCitySouthCasement.Prepare
run ModelCityUnfinishedPlan.Prepare
run ModelCityHeightOfLight.Prepare
run ModelCitySameDesk.Prepare
run ModelCityWorkingRoom.Prepare
run ModelCityTheSameLight.Prepare
run ModelCityNorthLightCourt.Prepare
run ModelCityNorthWorkingSection.Prepare
run ModelCityTheCutPaperWindow.Prepare
run ModelCityCarriedProofSheet.Prepare
run ModelCityThreePhysicalReveals.Prepare
run ModelCityWorkingEvidence.Prepare
run ModelCityWindowHeldOpen.Prepare
run ModelCityWorkingLight.Prepare -p4e-p4c-studio-light
run ModelCityRememberedLatch.Prepare
run ModelCityPaperFrontFold.Prepare
run ModelCityDeskInTheCut.Prepare
run ModelCityPaperHandoffBuild.Prepare
run ModelCityReturnFoldBuild.Prepare
run ModelCityNorthClearSectionBuild.Prepare
run ModelCityNorthTraceCutBuild.Prepare
run ModelCityNorthFoldedOpticsBuild.Prepare
run ModelCityOpeningWorkingTableBuild.Prepare
run ModelCityOpeningWorkbenchSitingBuild.Prepare
run ModelCityCombinedLightBuild.Prepare
run ModelCityPaperAndReceiverBuild.Prepare
run ModelCityWorkingSectionBuild.Prepare
run ModelCityCenteredPaperReceiverBuild.Prepare
run ModelCityFinaleMatchedWorkshopBuild.Prepare
run ModelCityExteriorRegistrationBuild.Prepare
run ModelCityAssemblyContinuityBuild.Prepare
run ModelCityPacingBuild.Prepare
run ModelCityLatePacingBuild.Prepare
run ModelCityFoldedProofBuild.Prepare

run ModelCityChapterStitchBuild.Mac
