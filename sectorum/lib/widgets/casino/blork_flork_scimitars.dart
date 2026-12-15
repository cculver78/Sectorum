import 'dart:math';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class BlorkFlorkScimitarsWidget extends StatefulWidget {
  @override
  _BlorkFlorkScimitarsState createState() => _BlorkFlorkScimitarsState();
}

class _BlorkFlorkScimitarsState extends State<BlorkFlorkScimitarsWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Player player = SectorumApp.instance.game.player;
  final List<String> choices = ['Blork', 'Flork', 'Scimitars'];
  String playerChoice = '';
  String computerChoice = '';
  bool isBetPlaced = false;
  String result = '';
  double btnw = 0;
  double btnh = 0;

  late int playerBet;
  TextEditingController betController = TextEditingController();

  @override
  void initState() {
    super.initState();
    resetGame();
  }

  void resetGame() {
    setState(() {
      playerChoice = '';
      computerChoice = '';
      result = '';
      playerBet = 0;
    });
  }

  void placeBet() {
    app.showCalculatorEntryDialog(
      'ENTER AMOUNT (MAX: ${player.currentShip.credits.toInt()}):',
      game.currentCasinoWager > 0 ? game.currentCasinoWager.toString() : '100',
      true,
      player.currentShip.credits.toInt().toString().length,
      player.currentShip.credits.floor(),
      (btn, value) {
        if (btn.toLowerCase() == 'done') {
          int betValue = value.isNotEmpty ? int.parse(value) : 0;
          if (betValue > 0 && betValue <= player.currentShip.credits) {
            playerBet = betValue;
            isBetPlaced = true; // Set isBetPlaced to true
            game.currentCasinoWager = betValue;
            game.casinoGameStarted = true;
            app.notifier.rebuildAll();
          } else {
            // Handle invalid bet
            if (betValue == 0) {
              app.showFlushbarMessage('MINIMUM BET IS \$100.');
            } else {
              app.showFlushbarMessage('MAX BET IS \$' + player.currentShip.credits.toString() + '.');
            }
          }
        }
      },
    );
  }

  void playGame(String choice) {
    playerChoice = choice;
    computerChoice = choices[Random().nextInt(choices.length)];
    result = determineWinner(playerChoice, computerChoice);
    app.notifier.rebuildAll();
  }

  void saveResult(int amount) {
    // playerID_portID_casinogame_amountWon
    String validationString = game.activePlayerID.toString() + '_' + game.player.currentShip.currentPortID.toString() + '_blorkflorkscimitars_' + amount.toString();
    validationString = FunEncryption.doFunEncrypt(validationString, game.player.playerID.toString());

    app.galaxyManager.playerWinsOrLosesMoney(game.activeGalaxyID, game.player.currentShip.currentPortID, amount, validationString, (result) {});
  }

  String determineWinner(String playerChoice, String computerChoice) {
    if (playerChoice == computerChoice) {
      return 'Result: It\'s a tie!';
    } else if ((playerChoice == 'Blork' && computerChoice == 'Scimitars') || (playerChoice == 'Scimitars' && computerChoice == 'Flork') || (playerChoice == 'Flork' && computerChoice == 'Blork')) {
      int amount = (playerBet * 1.5).round();
      player.currentShip.credits += amount;
      final formatter = NumberFormat('#,##0', 'en_US');
      saveResult(amount);
      return 'Result: You win \$${formatter.format(amount)}';
    } else {
      // dealer wins
      player.currentShip.credits -= playerBet;
      saveResult(playerBet * -1);
      return 'Result: Dealer wins!';
    }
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
          Text(
            'Bet Amount: \$${playerBet}',
            style: TextStyle(fontSize: 20, color: Colors.white),
          ),
          SizedBox(height: app.standardPadding * 1),
          AppButtonWidget(
            isBetPlaced ? 'CHANGE BET' : 'PLACE BET',
            width: btnw,
            height: btnh,
            clickFn: placeBet,
          ),
          SizedBox(height: app.standardPadding * 1),
          Text(
            'Choose your move:',
            style: TextStyle(fontSize: 20, color: Colors.white),
          ),
          SizedBox(height: app.standardPadding * 1),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
            children: [
              AppButtonWidget(
                'Blork',
                width: btnw,
                height: btnh,
                disabled: !isBetPlaced,
                disabledClickMsg: 'PLACE A BET',
                clickFn: () {
                  if (isBetPlaced) {
                    playGame('Blork');
                  }
                },
              ),
              AppButtonWidget(
                'Flork',
                width: btnw,
                height: btnh,
                disabled: !isBetPlaced,
                disabledClickMsg: 'PLACE A BET',
                clickFn: () {
                  if (isBetPlaced) {
                    playGame('Flork');
                  }
                },
              ),
              AppButtonWidget(
                'Scimitars',
                width: btnw,
                height: btnh,
                disabled: !isBetPlaced,
                disabledClickMsg: 'PLACE A BET',
                clickFn: () {
                  if (isBetPlaced) {
                    playGame('Scimitars');
                  }
                },
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
            children: [
              if (playerChoice != '')
                Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Text(
                      'Player Choice: $playerChoice',
                      style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.white),
                    ),
                    Image.asset(
                      'assets/images/casino/bfs/$playerChoice.png',
                      width: 100,
                      height: 100,
                    ),
                  ],
                ),
              if (computerChoice != '')
                Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Text(
                      'Dealer\'s Choice: $computerChoice',
                      style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.white),
                    ),
                    Image.asset(
                      'assets/images/casino/bfs/$computerChoice.png',
                      width: 100,
                      height: 100,
                    ),
                  ],
                ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Text(
            result,
            style: TextStyle(fontSize: 20, color: Colors.white),
          ),
          SizedBox(height: app.standardPadding * 2),
          AppButtonWidget(
            'Reset Game',
            width: btnw,
            height: btnh,
            clickFn: resetGame,
          ),
        ],
      ),
    );
  }
}
