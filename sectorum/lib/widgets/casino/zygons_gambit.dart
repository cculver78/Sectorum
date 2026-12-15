import 'dart:math';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class GambitTile {
  bool isMine;
  double multiplier; // 0 for mines
  bool isRevealed;

  GambitTile({required this.isMine, required this.multiplier, this.isRevealed = false});
}

class ZygonsGambitWidget extends StatefulWidget {
  @override
  _ZygonsGambitWidgetState createState() => _ZygonsGambitWidgetState();
}

class _ZygonsGambitWidgetState extends State<ZygonsGambitWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Player player = SectorumApp.instance.game.player;
  final Random _rng = Random();
  final NumberFormat _formatter = NumberFormat('#,##0', 'en_US');

  List<GambitTile> grid = [];
  int playerBet = 0;
  double runningPot = 0;
  int revealedCount = 0;
  bool isBetPlaced = false;
  bool gameOver = false;
  bool hitMine = false;
  String resultText = '';
  Color resultColor = Colors.white;

  double btnw = 0;
  double btnh = 0;

  // Multiplier distribution: 20 safe tiles, avg = 1.23, ~1.6% house edge
  static final List<double> _multiplierPool = [
    1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, 1.05, // 12x 1.05
    1.15, 1.15, 1.15, 1.15, // 4x 1.15
    1.3, 1.3,               // 2x 1.3
    1.8,                     // 1x 1.8
    3.0,                     // 1x 3.0
  ];

  @override
  void initState() {
    super.initState();
    setupGrid();
  }

  void setupGrid() {
    // Create 25 tiles: 5 mines + 20 safe
    List<GambitTile> tiles = [];

    // Add mines
    for (int i = 0; i < 5; i++) {
      tiles.add(GambitTile(isMine: true, multiplier: 0));
    }

    // Shuffle multiplier pool and add safe tiles
    List<double> mults = List.from(_multiplierPool);
    mults.shuffle(_rng);
    for (int i = 0; i < 20; i++) {
      tiles.add(GambitTile(isMine: false, multiplier: mults[i]));
    }

    // Shuffle all tiles for random placement
    tiles.shuffle(_rng);

    grid = tiles;
    revealedCount = 0;
    gameOver = false;
    hitMine = false;
    resultText = '';
    resultColor = Colors.white;
  }

  void placeBet() {
    app.showCalculatorEntryDialog(
      'ENTER WAGER (MAX: \$${player.currentShip.credits.toInt()}):',
      game.currentCasinoWager > 0 ? game.currentCasinoWager.toString() : '100',
      true,
      player.currentShip.credits.toInt().toString().length,
      player.currentShip.credits.floor(),
      (btn, value) {
        if (btn.toLowerCase() == 'done') {
          int betValue = value.isNotEmpty ? int.parse(value) : 0;
          if (betValue > 0 && betValue <= player.currentShip.credits) {
            setState(() {
              playerBet = betValue;
              runningPot = betValue.toDouble();
              isBetPlaced = true;
              game.currentCasinoWager = betValue;
              game.casinoGameStarted = true;

              // Deduct wager immediately
              player.currentShip.credits -= betValue;
              saveResult(betValue * -1);

              // Reset grid for new game
              setupGrid();
            });
            app.notifier.rebuildAll();
          } else {
            if (betValue == 0) {
              app.showFlushbarMessage('MINIMUM WAGER IS \$100.');
            } else {
              app.showFlushbarMessage('MAX WAGER IS \$${player.currentShip.credits.toInt()}.');
            }
          }
        }
      },
    );
  }

  void revealTile(int index) {
    if (!isBetPlaced || gameOver || grid[index].isRevealed) return;

    bool shouldCashOut = false;

    setState(() {
      grid[index].isRevealed = true;

      if (grid[index].isMine) {
        // Hit a mine — game over, lose everything
        hitMine = true;
        gameOver = true;

        // Reveal all other mines
        for (int i = 0; i < grid.length; i++) {
          if (grid[i].isMine) {
            grid[i].isRevealed = true;
          }
        }

        resultText = 'PLASMA CHARGE! LOST \$${_formatter.format(playerBet)}.';
        resultColor = Colors.redAccent;
      } else {
        // Safe tile — multiply pot
        revealedCount++;
        runningPot *= grid[index].multiplier;

        if (revealedCount >= 20) {
          shouldCashOut = true;
        } else {
          resultText = '${grid[index].multiplier}x — POT: \$${_formatter.format(runningPot.round())}';
          resultColor = Colors.greenAccent;
        }
      }
    });

    if (shouldCashOut) {
      cashOut();
      return;
    }

    app.notifier.rebuildAll();
  }

  void cashOut() {
    if (revealedCount <= 0 || gameOver) return;

    int payout = runningPot.round();
    player.currentShip.credits += payout;
    saveResult(payout);

    setState(() {
      gameOver = true;
      resultText = 'CASHED OUT! WON \$${_formatter.format(payout)}.';
      resultColor = Colors.yellowAccent;
    });

    app.notifier.rebuildAll();
  }

  void resetGame() {
    setState(() {
      playerBet = 0;
      runningPot = 0;
      isBetPlaced = false;
      setupGrid();
    });
  }

  void saveResult(int amount) {
    String validationString = game.activePlayerID.toString() +
        '_' +
        game.player.currentShip.currentPortID.toString() +
        '_zygonsgambit_' +
        amount.toString();
    validationString = FunEncryption.doFunEncrypt(validationString, game.player.playerID.toString());

    app.galaxyManager.playerWinsOrLosesMoney(
        game.activeGalaxyID, game.player.currentShip.currentPortID, amount, validationString, (result) {});
  }

  void showHowToPlay() {
    String helpText =
        'ZYGON\'S GAMBIT - HOW TO PLAY\n\n'
        'A 5x5 grid of asteroid fragments hides 5 PLASMA CHARGES (mines) and 20 credit crystals.\n\n'
        'Click tiles one at a time. Each safe tile multiplies your running pot:\n\n'
        '  1.05x (common) — small gain\n'
        '  1.15x — moderate gain\n'
        '  1.3x — good find\n'
        '  1.8x — rare find\n'
        '  3.0x — JACKPOT crystal!\n\n'
        'Hit a PLASMA CHARGE and you lose your entire wager.\n\n'
        'CASH OUT at any time to keep your current pot.\n\n'
        'RISK: Each click has at least a 20% chance of hitting a mine, and the odds get worse as safe tiles are removed. The more you reveal, the bigger the payout — but the more likely you are to hit a charge.';

    app.showSimpleDialog('HOW TO PLAY', helpText, ['GOT IT'], (_) {}, type: 'mediumLandscapeDialog');
  }

  Color _getTileColor(GambitTile tile) {
    if (!tile.isRevealed) return Colors.blueGrey.shade800;
    if (tile.isMine) return Colors.red.shade900;
    if (tile.multiplier >= 3.0) return Color(0xFFFFD700); // Gold
    if (tile.multiplier >= 1.8) return Colors.orange;
    if (tile.multiplier >= 1.3) return Colors.green;
    if (tile.multiplier >= 1.15) return Colors.blue;
    return Colors.blueGrey.shade600; // 1.05x dim blue
  }

  Color _getTileTextColor(GambitTile tile) {
    if (tile.multiplier >= 3.0) return Colors.black;
    if (tile.multiplier >= 1.8) return Colors.black;
    return Colors.white;
  }

  Widget _buildTile(int index) {
    GambitTile tile = grid[index];
    double tileSize = app.displayHeight * 0.11;

    return GestureDetector(
      onTap: () => revealTile(index),
      child: MouseRegion(
        cursor: (!tile.isRevealed && !gameOver && isBetPlaced) ? SystemMouseCursors.click : SystemMouseCursors.basic,
        child: AnimatedContainer(
          duration: Duration(milliseconds: 200),
          width: tileSize,
          height: tileSize,
          margin: EdgeInsets.all(2),
          decoration: BoxDecoration(
            color: _getTileColor(tile),
            borderRadius: BorderRadius.circular(app.standardPadding * 0.5),
            border: Border.all(
              color: tile.isRevealed
                  ? (tile.isMine ? Colors.redAccent : Colors.greenAccent.withOpacity(0.5))
                  : Colors.white24,
              width: tile.isRevealed ? 2 : 1,
            ),
            boxShadow: tile.isRevealed && !tile.isMine && tile.multiplier >= 1.8
                ? [BoxShadow(color: _getTileColor(tile).withOpacity(0.5), blurRadius: 10, spreadRadius: 1)]
                : [],
          ),
          child: Center(
            child: tile.isRevealed
                ? (tile.isMine
                    ? Icon(Icons.warning_amber_rounded, color: Colors.redAccent, size: tileSize * 0.5)
                    : Text(
                        '${tile.multiplier}x',
                        style: TextStyle(
                          fontSize: tile.multiplier >= 1.8 ? 16 : 13,
                          fontWeight: FontWeight.bold,
                          color: _getTileTextColor(tile),
                        ),
                      ))
                : (isBetPlaced && !gameOver
                    ? Icon(Icons.help_outline, color: Colors.white30, size: tileSize * 0.35)
                    : SizedBox.shrink()),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    btnw = app.displayWidth * 0.17;
    btnh = app.displayWidth * 0.175 * 0.25;
    int minesRemaining = 5 - grid.where((t) => t.isMine && t.isRevealed).length;
    int safeRemaining = 20 - revealedCount;

    return Container(
      decoration: BoxDecoration(
        border: Border.all(color: Colors.white54, width: 4.0),
        borderRadius: BorderRadius.all(Radius.circular(app.standardPadding)),
        image: DecorationImage(
          image: AssetImage('assets/images/bluestarbackground.png'),
          fit: BoxFit.fill,
        ),
      ),
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.standardPadding * 0.5),
      child: Column(
        children: [
          // Header
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text("ZYGON'S GAMBIT", style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.amber)),
              if (isBetPlaced)
                Text(
                  'POT: \$${_formatter.format(runningPot.round())}',
                  style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.yellowAccent),
                ),
            ],
          ),

          SizedBox(height: app.standardPadding * 0.3),

          // Pre-bet prompt
          if (!isBetPlaced) ...[
            Expanded(
              child: Center(
                child: Text(
                  'PLACE YOUR WAGER TO BEGIN THE SCAN',
                  style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.amber),
                ),
              ),
            ),
          ],

          // 5x5 Grid
          if (isBetPlaced) ...[
            Expanded(
              child: Center(
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    for (int row = 0; row < 5; row++)
                      Row(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          for (int col = 0; col < 5; col++) _buildTile(row * 5 + col),
                        ],
                      ),
                  ],
                ),
              ),
            ),
          ],

          // Status bar
          if (isBetPlaced)
            Padding(
              padding: EdgeInsets.symmetric(vertical: app.standardPadding * 0.3),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Text(
                    'TILES CLEARED: $revealedCount/20',
                    style: TextStyle(fontSize: 13, color: Colors.white70),
                  ),
                  SizedBox(width: app.standardPadding * 3),
                  Text(
                    'CHARGES HIDDEN: $minesRemaining',
                    style: TextStyle(fontSize: 13, color: minesRemaining > 3 ? Colors.redAccent : Colors.white70),
                  ),
                ],
              ),
            ),

          // Result text
          if (resultText.isNotEmpty)
            Padding(
              padding: EdgeInsets.only(bottom: app.standardPadding * 0.3),
              child: Text(
                resultText,
                textAlign: TextAlign.center,
                style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold, color: resultColor),
              ),
            ),

          // Action buttons
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (!isBetPlaced || gameOver)
                AppButtonWidget(
                  gameOver ? 'PLAY AGAIN' : 'PLACE WAGER',
                  width: btnw,
                  height: btnh,
                  clickFn: () {
                    resetGame();
                    placeBet();
                  },
                ),
              if (isBetPlaced && revealedCount > 0 && !gameOver) ...[
                AppButtonWidget(
                  'CASH OUT (\$${_formatter.format(runningPot.round())})',
                  width: btnw * 1.3,
                  height: btnh,
                  clickFn: cashOut,
                ),
              ],
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'HOW TO PLAY',
                width: btnw,
                height: btnh,
                clickFn: showHowToPlay,
              ),
            ],
          ),
        ],
      ),
    );
  }
}
