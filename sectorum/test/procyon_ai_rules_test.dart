import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/widgets/casino/procyon_ai_rules.dart';

void main() {
  test('house edge uses the configured modest difficulty increase', () {
    expect(procyonHouseEdgeRollThreshold, 7);
    expect(procyonHouseEdgeScorePenalty, -6);
  });

  group('Procyon Supernova scoring', () {
    test('immediate player claim outweighs favorable house endgame', () {
      final double score = scoreSecondProcyonSupernova(
        holdingStackPoints: 20,
        collectedSupernovas: 1,
        houseIsWinning: true,
        houseWouldWinWithHoldingStack: true,
        playerHasSupernova: true,
      );

      expect(score, -2000);
    });

    test('safe favorable setup retains a strong endgame score', () {
      final double score = scoreSecondProcyonSupernova(
        holdingStackPoints: 20,
        collectedSupernovas: 1,
        houseIsWinning: true,
        houseWouldWinWithHoldingStack: true,
        playerHasSupernova: false,
      );

      expect(score, greaterThan(999));
    });

    test('safe losing setup is avoided late in the game', () {
      final double score = scoreSecondProcyonSupernova(
        holdingStackPoints: 2,
        collectedSupernovas: 2,
        houseIsWinning: false,
        houseWouldWinWithHoldingStack: false,
        playerHasSupernova: false,
      );

      expect(score, lessThan(0));
    });
  });
}
