import 'package:sectorum/sectorum_game.dart';

/// Manages casino game state.
class CasinoManager {
  final SectorumGame game;

  CasinoManager(this.game);

  bool inCasino = false;
  String activeCasinoGame = '';
  bool casinoGameStarted = false;
  bool casinoGameFinished = false;
  int currentCasinoWager = 0;

  /// Clears casino game state.
  void clearCasinoGame() {
    activeCasinoGame = '';
    inCasino = false;
    casinoGameStarted = false;
    casinoGameFinished = false;
    currentCasinoWager = 0;
  }

  /// Leaves the casino and returns to port display.
  void leaveCasino() {
    inCasino = false;
    game.gameState.display = 'port';
    game.gameState.displaySubMode = '';
    casinoGameStarted = false;
    casinoGameFinished = false;
    currentCasinoWager = 0;
  }
}
