class ProcyonTurnGuard {
  int _generation = 0;
  bool _completionClaimed = false;

  int get token => _generation;
  bool get completionClaimed => _completionClaimed;

  int reset() {
    _generation++;
    _completionClaimed = false;
    return _generation;
  }

  bool isCurrent(int token) => token == _generation;

  bool claimCompletion(int token) {
    if (!isCurrent(token) || _completionClaimed) {
      return false;
    }

    _completionClaimed = true;
    return true;
  }

  bool advance(int token) {
    if (!isCurrent(token) || !_completionClaimed) {
      return false;
    }

    reset();
    return true;
  }
}

bool canAcceptProcyonPlayerDrop({
  required bool isPlayerTurn,
  required bool cardBeingDragged,
  required bool cardPlayedForTurn,
  required bool waitingForStackPick,
  required bool gameEndTriggered,
  required bool gameOver,
  required bool aiTurnInProgress,
  required bool animationInProgress,
  required bool turnCompletionClaimed,
  required bool playerHandContainsCard,
  required int payloadCard,
  required int draggedCard,
  required int stackType,
  required int draggedCardType,
}) {
  return isPlayerTurn &&
      cardBeingDragged &&
      !cardPlayedForTurn &&
      !waitingForStackPick &&
      !gameEndTriggered &&
      !gameOver &&
      !aiTurnInProgress &&
      !animationInProgress &&
      !turnCompletionClaimed &&
      playerHandContainsCard &&
      payloadCard == draggedCard &&
      stackType == draggedCardType;
}

int? reserveProcyonCard(List<int> deck) {
  if (deck.isEmpty) {
    return null;
  }

  return deck.removeAt(0);
}
