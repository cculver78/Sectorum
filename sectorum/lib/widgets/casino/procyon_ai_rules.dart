const int procyonMaximumWager = 1000000;
const int procyonHouseEdgeRollThreshold = 7;
const double procyonHouseEdgeScorePenalty = -6;

double scoreSecondProcyonSupernova({
  required int holdingStackPoints,
  required int collectedSupernovas,
  required bool houseIsWinning,
  required bool houseWouldWinWithHoldingStack,
  required bool playerHasSupernova,
}) {
  // Playing the second card gives an opponent holding a Supernova an immediate
  // claim. This must outweigh the endgame incentive used for safe setups.
  if (playerHasSupernova) {
    return -2000;
  }

  final double setupValue = (holdingStackPoints * .5) + 5;
  if (collectedSupernovas == 0) {
    return setupValue;
  }

  final bool favorableEndgame = houseIsWinning ||
      houseWouldWinWithHoldingStack ||
      (holdingStackPoints > 5 && collectedSupernovas < 2);
  return setupValue + (favorableEndgame ? 999 : -999);
}
