import 'dart:math';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class KorvasVaultWidget extends StatefulWidget {
  @override
  _KorvasVaultState createState() => _KorvasVaultState();
}

class _KorvasVaultState extends State<KorvasVaultWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Player player = SectorumApp.instance.game.player;
  final Random _rng = Random();
  final NumberFormat _formatter = NumberFormat('#,##0', 'en_US');

  int currentCard = 0;
  int previousCard = 0;
  int streakCount = 0;
  int playerBet = 0;
  int runningPot = 0;
  bool isBetPlaced = false;
  bool roundActive = false; // true once first card is shown and player can pick higher/lower
  bool gameOver = false;
  String resultText = '';
  Color resultColor = Colors.white;

  double btnw = 0;
  double btnh = 0;

  // Streak multiplier table
  double getMultiplier(int streak) {
    if (streak <= 0) return 1.0;
    if (streak == 1) return 1.5;
    if (streak == 2) return 2.0;
    if (streak == 3) return 3.0;
    if (streak == 4) return 4.0;
    if (streak == 5) return 6.0;
    if (streak == 6) return 8.0;
    return 10.0; // 7+
  }

  String getCardName(int value) {
    switch (value) {
      case 1:
        return 'VOID';
      case 11:
        return 'WARDEN';
      case 12:
        return 'SENTINEL';
      case 13:
        return 'COMMANDER';
      default:
        return value.toString();
    }
  }

  int drawCard() {
    return _rng.nextInt(13) + 1; // 1–13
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
              isBetPlaced = true;
              roundActive = false;
              gameOver = false;
              streakCount = 0;
              runningPot = 0;
              previousCard = 0;
              resultText = '';

              game.currentCasinoWager = betValue;
              game.casinoGameStarted = true;

              // Deduct wager and report loss to server immediately
              player.currentShip.credits -= betValue;
              saveResult(betValue * -1);

              // Draw the first card
              currentCard = drawCard();
              roundActive = true;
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

  void makeChoice(bool higher) {
    if (!roundActive || gameOver) return;

    int newCard = drawCard();
    previousCard = currentCard;

    bool correct;
    if (newCard == currentCard) {
      // Tie — player loses
      correct = false;
    } else if (higher) {
      correct = newCard > currentCard;
    } else {
      correct = newCard < currentCard;
    }

    currentCard = newCard;

    if (correct) {
      streakCount++;
      double multiplier = getMultiplier(streakCount);
      runningPot = (playerBet * multiplier).round();

      setState(() {
        resultText = 'CORRECT! STREAK: $streakCount — POT: \$${_formatter.format(runningPot)}';
        resultColor = Colors.greenAccent;
      });
    } else {
      // Player loses — wager was already deducted on bet placement
      setState(() {
        gameOver = true;
        roundActive = false;
        resultText = newCard == previousCard
            ? 'TIE! THE VAULT ALWAYS WINS TIES. LOST \$${_formatter.format(playerBet)}.'
            : 'WRONG! THE VAULT CLAIMS YOUR WAGER. LOST \$${_formatter.format(playerBet)}.';
        resultColor = Colors.redAccent;
      });
    }

    app.notifier.rebuildAll();
  }

  void cashOut() {
    if (streakCount <= 0 || gameOver) return;

    // Player gets their original bet back + winnings
    int totalReturn = runningPot;
    player.currentShip.credits += totalReturn;

    // Net amount won (total return minus what was already deducted as the wager)
    saveResult(totalReturn);

    // Big wins (5+ streak) post to galaxy news via a separate flushbar mention
    String bigWinNote = '';
    if (streakCount >= 5) {
      bigWinNote = '\n\nYOUR LEGENDARY STREAK WAS BROADCAST ACROSS THE GALAXY!';
    }

    setState(() {
      gameOver = true;
      roundActive = false;
      resultText = 'CASHED OUT! WON \$${_formatter.format(totalReturn)}.$bigWinNote';
      resultColor = Colors.yellowAccent;
    });

    app.notifier.rebuildAll();
  }

  void resetGame() {
    setState(() {
      currentCard = 0;
      previousCard = 0;
      streakCount = 0;
      playerBet = 0;
      runningPot = 0;
      isBetPlaced = false;
      roundActive = false;
      gameOver = false;
      resultText = '';
      resultColor = Colors.white;
    });
  }

  void saveResult(int amount) {
    // playerID_portID_casinogame_amountWon
    String validationString = game.activePlayerID.toString() +
        '_' +
        game.player.currentShip.currentPortID.toString() +
        '_korvasvault_' +
        amount.toString();
    validationString = FunEncryption.doFunEncrypt(validationString, game.player.playerID.toString());

    app.galaxyManager.playerWinsOrLosesMoney(
        game.activeGalaxyID, game.player.currentShip.currentPortID, amount, validationString, (result) {});
  }

  void showHowToPlay() {
    String helpText =
        'KORVA\'S VAULT - HOW TO PLAY\n\n'
        'Korva uses a 13-card vault deck. The card order is:\n\n'
        'VOID = 1, 2 through 10, WARDEN = 11, SENTINEL = 12, COMMANDER = 13.\n\n'
        'Place a wager, then guess whether the next card will be HIGHER or LOWER than the current card.\n\n'
        'Each correct guess increases your streak and raises the cash-out multiplier: 1.5x, 2x, 3x, 4x, 6x, 8x, then 10x.\n\n'
        'Ties lose. A wrong guess loses your wager. Cash out any time after a correct guess to keep the current pot.';

    app.showSimpleDialog('HOW TO PLAY', helpText, ['GOT IT'], (_) {}, type: 'largeLandscapeDialog');
  }

  Widget buildCardDisplay(int cardValue, {bool large = true, String label = ''}) {
    double size = large ? app.displayHeight * .22 : app.displayHeight * .14;
    String name = getCardName(cardValue);

    Color cardColor;
    if (cardValue <= 3) {
      cardColor = Colors.red.shade900;
    } else if (cardValue <= 6) {
      cardColor = Colors.deepPurple.shade900;
    } else if (cardValue <= 10) {
      cardColor = Colors.blue.shade900;
    } else {
      cardColor = Colors.amber.shade900;
    }

    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        if (label.isNotEmpty)
          Padding(
            padding: EdgeInsets.only(bottom: app.standardPadding * .5),
            child: Text(label, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.white70)),
          ),
        Container(
          width: size * .82,
          height: size,
          decoration: BoxDecoration(
            color: cardColor,
            borderRadius: BorderRadius.circular(app.standardPadding),
            border: Border.all(
              color: large ? Colors.amber : Colors.white38,
              width: large ? 3.0 : 1.5,
            ),
            boxShadow: large
                ? [
                    BoxShadow(
                      color: Colors.amber.withOpacity(0.3),
                      blurRadius: 20,
                      spreadRadius: 2,
                    ),
                  ]
                : [],
          ),
          child: Center(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Padding(
                  padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 0.5),
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(
                      name,
                      maxLines: 1,
                      style: TextStyle(
                        fontSize: large ? 24 : 16,
                        fontWeight: FontWeight.bold,
                        color: Colors.white,
                        letterSpacing: 1,
                      ),
                    ),
                  ),
                ),
                if (cardValue >= 11)
                  Text(
                    '(${cardValue})',
                    style: TextStyle(fontSize: large ? 14 : 10, color: Colors.white54),
                  ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget buildStreakIndicator() {
    return Row(
      mainAxisAlignment: MainAxisAlignment.center,
      children: List.generate(7, (i) {
        bool achieved = streakCount > i;
        bool current = streakCount == i + 1;
        double mult = getMultiplier(i + 1);

        return Padding(
          padding: EdgeInsets.symmetric(horizontal: app.standardPadding * .3),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                decoration: BoxDecoration(
                  color: achieved ? Colors.amber : Colors.white12,
                  borderRadius: BorderRadius.circular(app.standardPadding * .5),
                  border: Border.all(
                    color: current ? Colors.amber : Colors.white24,
                    width: current ? 2 : 1,
                  ),
                ),
                child: Center(
                  child: Text(
                    '${mult}x',
                    style: TextStyle(
                      fontSize: 10,
                      fontWeight: FontWeight.bold,
                      color: achieved ? Colors.black : Colors.white54,
                    ),
                  ),
                ),
              ),
            ],
          ),
        );
      }),
    );
  }

  @override
  Widget build(BuildContext context) {
    btnw = app.displayWidth * .2;
    btnh = app.displayWidth * .175 * .25;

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
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          // Streak multiplier indicator bar
          if (isBetPlaced) ...[
            buildStreakIndicator(),
            SizedBox(height: app.standardPadding),
          ],

          // Card display area
          if (!isBetPlaced) ...[
            SizedBox(height: app.standardPadding * 2),
            Text(
              'PLACE YOUR WAGER TO OPEN THE VAULT',
              style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.amber),
            ),
            SizedBox(height: app.standardPadding * 2),
          ],

          if (isBetPlaced && currentCard > 0) ...[
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                if (previousCard > 0) ...[
                  buildCardDisplay(previousCard, large: false, label: 'PREVIOUS'),
                  SizedBox(width: app.standardPadding * 4),
                ],
                buildCardDisplay(currentCard, large: true, label: roundActive ? 'CURRENT' : ''),
              ],
            ),
            SizedBox(height: app.standardPadding),
          ],

          // Result text
          if (resultText.isNotEmpty)
            Padding(
              padding: EdgeInsets.symmetric(vertical: app.standardPadding * .5),
              child: Text(
                resultText,
                textAlign: TextAlign.center,
                style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold, color: resultColor),
              ),
            ),

          // Running pot display
          if (isBetPlaced && streakCount > 0 && !gameOver)
            Text(
              'RUNNING POT: \$${_formatter.format(runningPot)}',
              style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.yellowAccent),
            ),

          SizedBox(height: app.standardPadding),

          // HIGHER / LOWER buttons
          if (roundActive && !gameOver)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                AppButtonWidget(
                  'HIGHER',
                  width: btnw,
                  height: btnh,
                  clickFn: () => makeChoice(true),
                ),
                SizedBox(width: app.standardPadding * 2),
                AppButtonWidget(
                  'LOWER',
                  width: btnw,
                  height: btnh,
                  clickFn: () => makeChoice(false),
                ),
              ],
            ),

          SizedBox(height: app.standardPadding),

          // Action buttons
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                'HOW TO PLAY',
                width: btnw * .8,
                height: btnh,
                clickFn: showHowToPlay,
              ),
              SizedBox(width: app.standardPadding),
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
              if (isBetPlaced && streakCount > 0 && !gameOver) ...[
                AppButtonWidget(
                  'CASH OUT (\$${_formatter.format(runningPot)})',
                  width: btnw * 1.2,
                  height: btnh,
                  clickFn: cashOut,
                ),
              ],
              if (isBetPlaced && !gameOver) ...[
                SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'FORFEIT',
                  width: btnw * .6,
                  height: btnh,
                  clickFn: () {
                    setState(() {
                      gameOver = true;
                      roundActive = false;
                      resultText = 'FORFEITED. LOST \$${_formatter.format(playerBet)}.';
                      resultColor = Colors.redAccent;
                    });
                  },
                ),
              ],
            ],
          ),
        ],
      ),
    );
  }
}
