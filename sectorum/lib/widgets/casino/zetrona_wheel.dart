import 'dart:math';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ZetronaWheelWidget extends StatefulWidget {
  @override
  _ZetronaWheelState createState() => _ZetronaWheelState();
}

class FastOutSlowInCurve extends Curve {
  @override
  double transformInternal(double t) {
    if (t < 0.5) {
      return 4 * t * t * t;
    } else {
      double f = t - 1;
      return 1 + 4 * f * f * f;
    }
  }
}

class WeightedRandom {
  final _random = Random();

  int getWeightedRandom() {
    List<int> numbers = [1, 2, 5, 10, 20, 401, 402];
    List<int> weights = [50, 25, 20, 10, 5, 2, 2]; // How often each number should appear

    int totalWeight = weights.reduce((a, b) => a + b);
    int randomPick = _random.nextInt(totalWeight);

    for (int i = 0; i < numbers.length; i++) {
      if (randomPick < weights[i]) {
        return numbers[i];
      }
      randomPick -= weights[i];
    }
    return numbers.last; // This should never happen, but here we are and I must have gone wrong somewhere in my life
  }
}

class _ZetronaWheelState extends State<ZetronaWheelWidget> with SingleTickerProviderStateMixin {
  late AnimationController _spinController;
  late Animation<double> _rotationAnimation;
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Player player = SectorumApp.instance.game.player;
  final List<int> wheelOptions = [1, 2, 5, 10, 20, 401, 402]; // Two 40s with different symbols
  final _weightedRandom = WeightedRandom();
  Map<int, int> cardNumbers = {1: 0, 2: 1, 5: 2, 10: 3, 20: 4, 401: 5, 402: 6};
  Map<int, int> playerBets = {};
  int totalWinnings = 0;
  int totalLosses = 0;
  int wheelOutcome = 0;
  bool isSpinning = false; // Flag to indicate if the wheel is spinning
  String result = '';
  bool isBetPlaced = false;
  double btnw = 0;
  double btnh = 0;
  double cardw = 0;
  double cardh = 0;

  @override
  void initState() {
    super.initState();
    _spinController = AnimationController(
      vsync: this,
      duration: Duration(seconds: 10),
    );
    _rotationAnimation = Tween(begin: 0.0, end: 25 * pi).animate(
      CurvedAnimation(parent: _spinController, curve: FastOutSlowInCurve()),
    );
  }

  @override
  void dispose() {
    _spinController.dispose();
    super.dispose();
  }

  void spinWheel() {
    setState(() {
      totalLosses = 0;

      // Calculate the total of all bets
      int totalBets = playerBets.values.fold(0, (sum, bet) => sum + bet);
      totalLosses += totalBets; // Add the total bets to totalLosses
      game.player.currentShip.credits -= totalBets;

      isSpinning = true; // Indicate that spinning has started
      wheelOutcome = 0; // Reset the wheel outcome for the new spin
      saveResult(totalLosses * -1); // Save the total losses
    });

    _spinController.forward(from: 0.0).whenComplete(() {
      setState(() {
        wheelOutcome = _weightedRandom.getWeightedRandom();
        isSpinning = false; // Spinning has finished
        // Process the outcome
        applyResult(wheelOutcome);
      });
    });
  }

  void resetGame() {
    setState(() {
      if (wheelOutcome == 0) {
        // Check if the wheel has not been spun
        int totalBet = playerBets.values.fold(0, (sum, bet) => sum + bet);
        player.currentShip.credits += totalBet; // Refund the total bet amount
      }

      playerBets.clear(); // Clear all bets
      totalWinnings = 0;
      totalLosses = 0;
      wheelOutcome = 0;
      result = '';
    });
  }

  Future<void> selectBetAmount(int cardIndex) async {
    // List of possible bet amounts
    List<int> betAmounts = [10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000];
    // Filter bet amounts to only those the player can afford
    List<int> affordableBetAmounts = betAmounts.where((amount) => amount <= player.currentShip.credits).toList();

    return showDialog<void>(
      context: context,
      builder: (BuildContext context) {
        return AlertDialog(
          title: Text('Select Bet Amount'),
          content: SingleChildScrollView(
            child: ListBody(
              children: affordableBetAmounts.map((amount) {
                return MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      Navigator.of(context).pop();
                      placeBet(cardIndex, amount); // Place bet with selected amount
                    },
                    child: Padding(
                      padding: EdgeInsets.all(8.0),
                      child: Text('\$$amount'),
                    ),
                  ),
                );
              }).toList(),
            ),
          ),
        );
      },
    );
  }

  Future<void> selectBetCard() async {
    if (isSpinning) {
      app.showFlushbarMessage('WAIT FOR THE WHEEL TO STOP SPINNING BEFORE CHANGING BETS');
      return;
    }

    if (wheelOutcome != 0) {
      setState(() {
        wheelOutcome = 0;
      });
    }

    return showDialog<void>(
      context: context,
      builder: (BuildContext context) {
        return AlertDialog(
          title: Text('Select Bet Card'),
          content: SingleChildScrollView(
            child: ListBody(
              children: List.generate(wheelOptions.length, (index) {
                String label = wheelOptions[index] > 40 ? '40' : wheelOptions[index].toString();
                return MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      Navigator.of(context).pop();
                      selectBetAmount(index);
                    },
                    child: Padding(
                      padding: EdgeInsets.all(8.0),
                      child: Text(label),
                    ),
                  ),
                );
              }),
            ),
          ),
        );
      },
    );
  }

  void placeBet(int cardIndex, int bet) {
    // Refund the previous bet on the same card (if any) before placing the new bet
    if (playerBets.containsKey(cardIndex)) {
      player.currentShip.credits += playerBets[cardIndex]!;
      game.currentCasinoWager -= playerBets[cardIndex]!;
      setState(() {});
    }

    if (bet <= player.currentShip.credits) {
      setState(() {
        playerBets[cardIndex] = bet; // Update the bet amount for the card index
      });
    } else {
      app.showFlushbarMessage('INVALID BET.');
    }
  }

  String getWheelResults(int outcome, int index) {
    int bet = playerBets[index] ?? 0;
    int multiplier = (outcome == 401 || outcome == 402) ? 40 : outcome;

    if (wheelOptions[index] == outcome && playerBets.containsKey(index)) {
      int winnings = bet * multiplier;
      return 'WIN\n\$${NumberFormat("#,##0").format(winnings + bet)}';
    } else if (playerBets.containsKey(index)) {
      return 'LOSE';
    } else {
      return 'TIE';
    }
  }

  void applyResult(int outcome) {
    if (playerBets.containsKey(wheelOptions.indexOf(outcome))) {
      int bet = playerBets[wheelOptions.indexOf(outcome)]!;
      int multiplier = (outcome == 401 || outcome == 402) ? 40 : outcome;

      int winnings = bet * multiplier;
      player.currentShip.credits += bet + winnings;

      saveResult(bet + winnings);
    }
  }

  void saveResult(int amount) {
    // playerID_portID_casinogame_amountWon
    String validationString = game.activePlayerID.toString() + '_' + game.player.currentShip.currentPortID.toString() + '_zetronawheel_' + amount.toString();
    validationString = FunEncryption.doFunEncrypt(validationString, game.player.playerID.toString());

    app.galaxyManager.playerWinsOrLosesMoney(game.activeGalaxyID, game.player.currentShip.currentPortID, amount, validationString, (result) {});
  }

  @override
  Widget build(BuildContext context) {
    btnw = app.displayWidth * .2;
    btnh = app.displayWidth * .175 * .25;
    cardw = app.displayWidth * .085;
    cardh = app.displayWidth * .12;
    int totalBet = playerBets.values.fold(0, (sum, bet) => sum + bet);
    bool isGamePlayed = wheelOutcome != 0; // Check if the game has been played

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
      child: Stack(
        children: <Widget>[
          Column(
            children: <Widget>[
              Expanded(
                child: Stack(
                  alignment: Alignment.center,
                  children: <Widget>[
                    Positioned.fill(
                      child: Padding(
                        padding: EdgeInsets.symmetric(horizontal: btnw + app.standardPadding),
                        child: Stack(
                          alignment: Alignment.center,
                          children: [
                            AnimatedBuilder(
                              animation: _rotationAnimation,
                              child: Container(
                                decoration: BoxDecoration(
                                  image: DecorationImage(
                                    image: AssetImage('assets/images/casino/zetronawheel/ZetronaWheel.png'),
                                    fit: BoxFit.contain,
                                  ),
                                ),
                              ),
                              builder: (context, child) {
                                return Transform.rotate(
                                  angle: _rotationAnimation.value,
                                  child: child,
                                );
                              },
                            ),
                            wheelOutcome != 0
                                ? Container(
                                    color: Colors.black,
                                    child: Image.asset(
                                      'assets/images/casino/zetronawheel/$wheelOutcome.png',
                                    ),
                                  )
                                : SizedBox.shrink(),
                          ],
                        ),
                      ),
                    ),
                    Positioned(
                      left: app.standardPadding,
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          AppButtonWidget(
                            'RESET',
                            width: btnw,
                            height: btnh,
                            disabled: isSpinning,
                            clickFn: resetGame,
                          ),
                          SizedBox(height: app.standardPadding),
                          AppButtonWidget(
                            'PLACE BET',
                            width: btnw,
                            height: btnh,
                            disabled: isSpinning,
                            disabledClickMsg: 'WAIT FOR THE WHEEL TO STOP SPINNING BEFORE CHANGING BETS',
                            clickFn: selectBetCard,
                          ),
                        ],
                      ),
                    ),
                    Positioned(
                      right: app.standardPadding,
                      child: AppButtonWidget(
                        isGamePlayed ? 'SPIN AGAIN' : 'SPIN',
                        width: btnw,
                        height: btnh,
                        disabled: isSpinning || playerBets.isEmpty,
                        disabledClickMsg: isSpinning ? 'WAIT FOR THE WHEEL TO STOP SPINNING BEFORE PLAYING AGAIN' : 'PLACE YOUR BETS',
                        clickFn: spinWheel,
                      ),
                    ),
                  ],
                ),
              ),
              Container(
                height: cardh,
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: List.generate(7, (index) {
                    return GestureDetector(
                      onTap: () {
                        if (wheelOutcome == 0) {
                          selectBetAmount(index);
                        } else if (!isSpinning) {
                          wheelOutcome = 0;
                          selectBetAmount(index);
                        }
                      },
                      child: Container(
                        decoration: BoxDecoration(
                          color: Colors.black, // Background color of the container
                          border: Border.all(width: 1.0, color: Colors.black), // Border color and width
                          borderRadius: BorderRadius.circular(5), // Rounded corners
                        ),
                        child: Center(
                          child: Stack(
                            alignment: Alignment.center,
                            children: [
                              Image.asset('assets/images/casino/zetronawheel/${['1', '2', '5', '10', '20', '401', '402'][index]}.png'),
                              if (wheelOutcome == 0 && playerBets.containsKey(index))
                                Container(
                                  color: Colors.black,
                                  child: Text(
                                    '\$${playerBets[index]}', // Display the bet amount on the card
                                    style: TextStyles.MFD_TEXT_LARGE.copyWith(color: Colors.blue),
                                  ),
                                ),
                              if (wheelOutcome != 0 && playerBets.containsKey(index))
                                Container(
                                  color: Colors.black,
                                  child: Text(
                                    getWheelResults(wheelOutcome, index), // Display the result on each bet card
                                    style: TextStyles.MFD_TEXT_LARGE.copyWith(
                                      color: getWheelResults(wheelOutcome, index).startsWith('WIN') ? Colors.green : Colors.red,
                                    ),
                                  ),
                                ),
                            ],
                          ),
                        ),
                      ),
                    );
                  }),
                ),
              ),
            ],
          ),
          Positioned(
            top: 10,
            right: 10,
            child: Text(
              'Amount Bet: \$${NumberFormat("#,##0").format(totalBet)}',
              style: TextStyle(
                color: Colors.white,
                fontSize: 20,
              ),
            ),
          ),
          Positioned(
            top: 10,
            left: 10,
            child: Text(
              'Credits: \$${NumberFormat("#,##0").format(player.currentShip.credits)}',
              style: TextStyle(
                color: Colors.white,
                fontSize: 20,
              ),
            ),
          ),
        ],
      ),
    );
  }
}
