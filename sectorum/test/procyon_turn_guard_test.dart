import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/widgets/casino/procyon_turn_guard.dart';

bool canAcceptDrop({
  bool isPlayerTurn = true,
  bool cardBeingDragged = true,
  bool cardPlayedForTurn = false,
  bool waitingForStackPick = false,
  bool gameEndTriggered = false,
  bool gameOver = false,
  bool aiTurnInProgress = false,
  bool animationInProgress = false,
  bool turnCompletionClaimed = false,
  bool playerHandContainsCard = true,
  int payloadCard = 211,
  int draggedCard = 211,
  int stackType = 1,
  int draggedCardType = 1,
}) {
  return canAcceptProcyonPlayerDrop(
    isPlayerTurn: isPlayerTurn,
    cardBeingDragged: cardBeingDragged,
    cardPlayedForTurn: cardPlayedForTurn,
    waitingForStackPick: waitingForStackPick,
    gameEndTriggered: gameEndTriggered,
    gameOver: gameOver,
    aiTurnInProgress: aiTurnInProgress,
    animationInProgress: animationInProgress,
    turnCompletionClaimed: turnCompletionClaimed,
    playerHandContainsCard: playerHandContainsCard,
    payloadCard: payloadCard,
    draggedCard: draggedCard,
    stackType: stackType,
    draggedCardType: draggedCardType,
  );
}

void main() {
  group('ProcyonTurnGuard', () {
    test('allows only one completion claim per turn', () {
      ProcyonTurnGuard guard = ProcyonTurnGuard();
      int token = guard.reset();

      expect(guard.claimCompletion(token), isTrue);
      expect(guard.claimCompletion(token), isFalse);
    });

    test('advancing invalidates callbacks from the previous turn', () {
      ProcyonTurnGuard guard = ProcyonTurnGuard();
      int oldToken = guard.reset();

      expect(guard.advance(oldToken), isFalse);
      expect(guard.claimCompletion(oldToken), isTrue);
      expect(guard.advance(oldToken), isTrue);
      expect(guard.isCurrent(oldToken), isFalse);
      expect(guard.advance(oldToken), isFalse);
      expect(guard.claimCompletion(oldToken), isFalse);
    });

    test('resetting for a new game or disposal invalidates the prior token', () {
      ProcyonTurnGuard guard = ProcyonTurnGuard();
      int oldGameToken = guard.reset();
      int newGameToken = guard.reset();

      expect(guard.isCurrent(oldGameToken), isFalse);
      expect(guard.isCurrent(newGameToken), isTrue);
      expect(guard.completionClaimed, isFalse);
    });

    test('reset prevents a delayed callback from mutating disposed state', () async {
      ProcyonTurnGuard guard = ProcyonTurnGuard();
      int disposedToken = guard.reset();
      bool stateMutated = false;

      Future<void> delayedCallback = Future<void>.delayed(Duration.zero, () {
        if (guard.isCurrent(disposedToken)) {
          stateMutated = true;
        }
      });

      guard.reset();
      await delayedCallback;

      expect(stateMutated, isFalse);
    });

    test('one-shot completion schedules one normal replacement draw', () {
      ProcyonTurnGuard guard = ProcyonTurnGuard();
      int token = guard.reset();
      int normalDraws = 0;

      for (int i = 0; i < 3; i++) {
        if (guard.claimCompletion(token)) {
          normalDraws++;
        }
      }

      expect(normalDraws, 1);
    });
  });

  group('Procyon player drop validation', () {
    test('accepts a current valid player drag', () {
      expect(canAcceptDrop(), isTrue);
    });

    test('rejects stale and conflicting drag states', () {
      expect(canAcceptDrop(isPlayerTurn: false), isFalse);
      expect(canAcceptDrop(aiTurnInProgress: true), isFalse);
      expect(canAcceptDrop(cardPlayedForTurn: true), isFalse);
      expect(canAcceptDrop(waitingForStackPick: true), isFalse);
      expect(canAcceptDrop(animationInProgress: true), isFalse);
      expect(canAcceptDrop(turnCompletionClaimed: true), isFalse);
      expect(canAcceptDrop(playerHandContainsCard: false), isFalse);
      expect(canAcceptDrop(payloadCard: 212), isFalse);
      expect(canAcceptDrop(stackType: 2), isFalse);
      expect(canAcceptDrop(gameEndTriggered: true), isFalse);
      expect(canAcceptDrop(gameOver: true), isFalse);
    });

    test('releasing a stale drag leaves game collections unchanged', () {
      List<int> hand = [211, 221];
      List<int> board = [];
      List<int> deck = [231, 241];

      if (canAcceptDrop(isPlayerTurn: false)) {
        board.add(211);
        hand.remove(211);
        reserveProcyonCard(deck);
      }

      expect(hand, [211, 221]);
      expect(board, isEmpty);
      expect(deck, [231, 241]);
    });
  });

  group('Procyon draw reservation', () {
    test('reserves each card at most once', () {
      List<int> deck = [211, 221];

      expect(reserveProcyonCard(deck), 211);
      expect(reserveProcyonCard(deck), 221);
      expect(reserveProcyonCard(deck), isNull);
      expect(deck, isEmpty);
    });

    test('commander bonus and normal draw reserve two distinct cards', () {
      List<int> deck = [211, 221, 231];
      int? commanderBonus = reserveProcyonCard(deck);
      int? normalReplacement = reserveProcyonCard(deck);

      expect([commanderBonus, normalReplacement], [211, 221]);
      expect(deck, [231]);
    });
  });
}
