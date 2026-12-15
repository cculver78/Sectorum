import 'dart:math';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class DriftRacer {
  String name;
  Color color;
  int odds;
  int weight;
  double progress;

  DriftRacer({required this.name, required this.color, required this.odds, required this.weight, this.progress = 0.0});
}

class DriftRacerWidget extends StatefulWidget {
  @override
  _DriftRacerWidgetState createState() => _DriftRacerWidgetState();
}

class _DriftRacerWidgetState extends State<DriftRacerWidget> with SingleTickerProviderStateMixin {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Player player = SectorumApp.instance.game.player;
  final Random _rng = Random();
  final NumberFormat _formatter = NumberFormat('#,##0', 'en_US');

  // Racer pool — 12 entries, 6 randomly selected per race
  static final List<Map<String, dynamic>> _racerPool = [
    {'name': 'Krix Voidburner', 'color': Colors.red},
    {'name': 'Nebula Phantom', 'color': Colors.purple},
    {'name': 'Solar Stalker', 'color': Colors.orange},
    {'name': 'Void Serpent', 'color': Colors.green},
    {'name': 'Cosmic Corsair', 'color': Colors.blue},
    {'name': 'The Star Saber', 'color': Colors.amber},
    {'name': 'Meteor Menace', 'color': Color(0xFFDC143C)},
    {'name': 'Quantum Quester', 'color': Colors.cyan},
    {'name': 'Eclipse Enforcer', 'color': Color(0xFF1A237E)},
    {'name': 'Nova Nomad', 'color': Colors.pink},
    {'name': 'Dark Matter', 'color': Colors.grey},
    {'name': 'Galactic Grappler', 'color': Colors.teal},
  ];

  // Odds assignments — shuffled and assigned each race
  static final List<Map<String, int>> _oddsTable = [
    {'odds': 2, 'weight': 30},
    {'odds': 3, 'weight': 25},
    {'odds': 4, 'weight': 18},
    {'odds': 6, 'weight': 13},
    {'odds': 8, 'weight': 9},
    {'odds': 12, 'weight': 5},
  ];

  List<DriftRacer> racers = [];
  List<int> finishOrder = []; // predetermined finish positions (indices into racers)
  int selectedRacerIndex = -1;
  String selectedBetType = 'WIN';
  int playerBet = 0;
  bool isBetPlaced = false;
  bool raceInProgress = false;
  bool raceFinished = false;
  String resultText = '';
  Color resultColor = Colors.white;
  String commentaryText = '';

  late AnimationController _raceController;
  List<double> _targetSpeeds = []; // target final progress for each racer
  List<double> _currentSpeeds = []; // randomized per-tick speed modifiers
  int _lastCommentaryLeader = -1;

  double btnw = 0;
  double btnh = 0;

  @override
  void initState() {
    super.initState();
    _raceController = AnimationController(
      vsync: this,
      duration: Duration(seconds: 5),
    );
    _raceController.addListener(_onRaceTick);
    _raceController.addStatusListener((status) {
      if (status == AnimationStatus.completed) {
        _onRaceComplete();
      }
    });
    setupRace();
  }

  @override
  void dispose() {
    _raceController.removeListener(_onRaceTick);
    _raceController.dispose();
    super.dispose();
  }

  void setupRace() {
    // Shuffle pool and pick 6
    List<Map<String, dynamic>> pool = List.from(_racerPool);
    pool.shuffle(_rng);
    List<Map<String, dynamic>> selected = pool.sublist(0, 6);

    // Shuffle odds assignments
    List<Map<String, int>> odds = List.from(_oddsTable);
    odds.shuffle(_rng);

    racers = [];
    for (int i = 0; i < 6; i++) {
      racers.add(DriftRacer(
        name: selected[i]['name'],
        color: selected[i]['color'],
        odds: odds[i]['odds']!,
        weight: odds[i]['weight']!,
      ));
    }

    // Sort racers by odds (favorites first) for display
    racers.sort((a, b) => a.odds.compareTo(b.odds));

    finishOrder = [];
    selectedRacerIndex = -1;
    selectedBetType = 'WIN';
    playerBet = 0;
    isBetPlaced = false;
    raceInProgress = false;
    raceFinished = false;
    resultText = '';
    commentaryText = '';
    _lastCommentaryLeader = -1;
  }

  void placeBet() {
    if (selectedRacerIndex < 0) {
      app.showFlushbarMessage('SELECT A SHIP FIRST.');
      return;
    }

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
              game.currentCasinoWager = betValue;
              game.casinoGameStarted = true;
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

  void startRace() {
    if (!isBetPlaced || raceInProgress) return;

    // Deduct wager
    player.currentShip.credits -= playerBet;
    saveResult(playerBet * -1);

    // Determine full finish order using weighted random
    List<int> remaining = List.generate(6, (i) => i);
    finishOrder = [];

    while (remaining.length > 1) {
      int totalWeight = 0;
      for (int idx in remaining) {
        totalWeight += racers[idx].weight;
      }

      int pick = _rng.nextInt(totalWeight);
      int cumulative = 0;
      for (int idx in remaining) {
        cumulative += racers[idx].weight;
        if (pick < cumulative) {
          finishOrder.add(idx);
          remaining.remove(idx);
          break;
        }
      }
    }
    finishOrder.add(remaining.first);

    // Calculate target speeds so ships finish in the predetermined order
    // Winner gets progress 1.0, others get progressively less
    _targetSpeeds = List.filled(6, 0.0);
    for (int pos = 0; pos < finishOrder.length; pos++) {
      int racerIdx = finishOrder[pos];
      // Winner = 1.0, 2nd = 0.92-0.97, 3rd = 0.85-0.92, etc.
      double base = 1.0 - (pos * 0.08);
      double jitter = _rng.nextDouble() * 0.03;
      _targetSpeeds[racerIdx] = pos == 0 ? 1.0 : (base - jitter).clamp(0.4, 0.99);
    }

    _currentSpeeds = List.generate(6, (_) => 0.5 + _rng.nextDouble() * 0.5);

    for (var r in racers) {
      r.progress = 0.0;
    }

    setState(() {
      raceInProgress = true;
      raceFinished = false;
      resultText = '';
      commentaryText = 'AND THEY\'RE OFF!';
      _lastCommentaryLeader = -1;
    });

    _raceController.forward(from: 0.0);
  }

  void _onRaceTick() {
    double t = _raceController.value; // 0.0 to 1.0

    setState(() {
      for (int i = 0; i < 6; i++) {
        // Base progress towards target
        double target = _targetSpeeds[i];

        // Add randomized wobble for visual interest
        double wobble = sin(t * 20 + i * 1.5) * 0.02 * (1.0 - t); // wobble decreases near end

        // Ease-in-out progression
        double eased = t < 0.5 ? 2 * t * t : 1 - pow(-2 * t + 2, 2) / 2;

        racers[i].progress = (eased * target + wobble).clamp(0.0, target);
      }

      _updateCommentary(t);
    });
  }

  void _updateCommentary(double t) {
    if (t < 0.05) return;

    // Find current leader
    int leader = 0;
    double maxProgress = 0;
    for (int i = 0; i < 6; i++) {
      if (racers[i].progress > maxProgress) {
        maxProgress = racers[i].progress;
        leader = i;
      }
    }

    // Only update commentary on lead changes or at key moments
    if (leader != _lastCommentaryLeader) {
      _lastCommentaryLeader = leader;

      List<String> leadPhrases = [
        '${racers[leader].name.toUpperCase()} TAKES THE LEAD!',
        '${racers[leader].name.toUpperCase()} SURGES AHEAD!',
        '${racers[leader].name.toUpperCase()} PULLS INTO FIRST!',
        '${racers[leader].name.toUpperCase()} BLASTS TO THE FRONT!',
      ];
      commentaryText = leadPhrases[_rng.nextInt(leadPhrases.length)];
    } else if (t > 0.5 && t < 0.55) {
      commentaryText = 'HALFWAY THROUGH! ${racers[leader].name.toUpperCase()} STILL LEADING!';
    } else if (t > 0.85 && t < 0.88) {
      // Check if the race is close
      List<double> sorted = racers.map((r) => r.progress).toList()..sort();
      double gap = sorted.last - sorted[sorted.length - 2];
      if (gap < 0.05) {
        commentaryText = 'IT\'S NECK AND NECK DOWN THE FINAL STRETCH!';
      } else {
        commentaryText = 'APPROACHING THE FINISH LINE!';
      }
    }
  }

  void _onRaceComplete() {
    // Snap to final positions
    for (int i = 0; i < 6; i++) {
      racers[i].progress = _targetSpeeds[i];
    }

    // Resolve the bet
    int playerFinishPos = finishOrder.indexOf(selectedRacerIndex);
    int payout = 0;
    bool won = false;

    if (selectedBetType == 'WIN') {
      won = playerFinishPos == 0;
      if (won) payout = playerBet * racers[selectedRacerIndex].odds + playerBet;
    } else if (selectedBetType == 'PLACE') {
      won = playerFinishPos <= 1;
      if (won) {
        int placeMultiplier = max(1, racers[selectedRacerIndex].odds ~/ 2);
        payout = playerBet * placeMultiplier + playerBet;
      }
    } else if (selectedBetType == 'SHOW') {
      won = playerFinishPos <= 2;
      if (won) {
        int showMultiplier = max(1, racers[selectedRacerIndex].odds ~/ 3);
        payout = playerBet * showMultiplier + playerBet;
      }
    }

    if (won) {
      player.currentShip.credits += payout;
      saveResult(payout);
      commentaryText = '${racers[finishOrder[0]].name.toUpperCase()} WINS THE RACE!';
      resultText = '${selectedBetType} BET PAYS! WON \$${_formatter.format(payout)}!';
      resultColor = Colors.greenAccent;
    } else {
      commentaryText = '${racers[finishOrder[0]].name.toUpperCase()} WINS THE RACE!';
      resultText = '${racers[selectedRacerIndex].name.toUpperCase()} FINISHED ${_getOrdinal(playerFinishPos + 1)}. LOST \$${_formatter.format(playerBet)}.';
      resultColor = Colors.redAccent;
    }

    setState(() {
      raceInProgress = false;
      raceFinished = true;
    });

    app.notifier.rebuildAll();
  }

  String _getOrdinal(int n) {
    if (n == 1) return '1ST';
    if (n == 2) return '2ND';
    if (n == 3) return '3RD';
    return '${n}TH';
  }

  void saveResult(int amount) {
    String validationString = game.activePlayerID.toString() +
        '_' +
        game.player.currentShip.currentPortID.toString() +
        '_driftracer_' +
        amount.toString();
    validationString = FunEncryption.doFunEncrypt(validationString, game.player.playerID.toString());

    app.galaxyManager.playerWinsOrLosesMoney(
        game.activeGalaxyID, game.player.currentShip.currentPortID, amount, validationString, (result) {});
  }

  void resetRace() {
    _raceController.reset();
    setState(() {
      setupRace();
    });
  }

  void showHowToPlay() {
    String helpText =
        'DRIFT RACER - HOW TO PLAY\n\n'
        '6 alien racing pods compete in each race. Select a ship, choose your bet type, place your wager, and watch the race!\n\n'
        'BET TYPES:\n\n'
        'WIN - Your ship must finish 1st. Pays full odds.\n'
        'PLACE - Your ship must finish 1st or 2nd. Pays half odds (minimum 1:1).\n'
        'SHOW - Your ship must finish in top 3. Pays one-third odds (minimum 1:1).\n\n'
        'ODDS & PAYOUTS:\n\n'
        'Each ship has odds displayed (e.g., 2:1, 8:1). Lower odds = higher chance to win but lower payout. Higher odds = riskier but pays big!\n\n'
        'Example: \$100 WIN bet on a 6:1 ship pays \$700 (\$600 profit + \$100 wager back).';

    app.showSimpleDialog('HOW TO PLAY', helpText, ['GOT IT'], (_) {}, type: 'mediumLandscapeDialog');
  }

  int _calculatePotentialPayout() {
    if (selectedRacerIndex < 0 || playerBet <= 0) return 0;
    int odds = racers[selectedRacerIndex].odds;
    if (selectedBetType == 'WIN') return playerBet * odds + playerBet;
    if (selectedBetType == 'PLACE') {
      int placeMultiplier = max(1, odds ~/ 2);
      return playerBet * placeMultiplier + playerBet;
    }
    int showMultiplier = max(1, odds ~/ 3);
    return playerBet * showMultiplier + playerBet;
  }

  Widget _buildRaceLane(int index) {
    DriftRacer racer = racers[index];
    bool isSelected = index == selectedRacerIndex;
    bool isWinner = raceFinished && finishOrder.isNotEmpty && finishOrder[0] == index;
    double laneHeight = app.displayHeight * 0.105;
    double trackHeight = laneHeight - 8;

    // Finish position label
    String posLabel = '';
    if (raceFinished && finishOrder.isNotEmpty) {
      int pos = finishOrder.indexOf(index);
      posLabel = _getOrdinal(pos + 1);
    }

    return GestureDetector(
      onTap: () {
        if (!raceInProgress && !raceFinished) {
          setState(() {
            selectedRacerIndex = index;
          });
        }
      },
      child: MouseRegion(
        cursor: (!raceInProgress && !raceFinished) ? SystemMouseCursors.click : SystemMouseCursors.basic,
        child: Container(
          height: laneHeight,
          margin: EdgeInsets.symmetric(vertical: 2),
          decoration: BoxDecoration(
            border: Border.all(
              color: isSelected ? Colors.amber : (isWinner ? Colors.greenAccent : Colors.white24),
              width: isSelected ? 2.5 : 1.0,
            ),
            borderRadius: BorderRadius.circular(app.standardPadding * 0.5),
            color: isSelected ? Colors.amber.withOpacity(0.1) : Colors.black26,
          ),
          child: Row(
            children: [
              // Ship name
              Container(
                width: app.displayWidth * 0.2,
                padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 0.5),
                child: Text(
                  racer.name.toUpperCase(),
                  style: TextStyle(
                    fontSize: 11,
                    fontWeight: isSelected ? FontWeight.bold : FontWeight.normal,
                    color: isSelected ? Colors.amber : Colors.white,
                  ),
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              // Progress bar
              Expanded(
                child: Container(
                  margin: EdgeInsets.symmetric(horizontal: app.standardPadding * 0.5, vertical: 2),
                  child: LayoutBuilder(
                    builder: (context, constraints) {
                      double barWidth = constraints.maxWidth;
                      return Stack(
                        children: [
                          // Track background
                          Container(
                            height: trackHeight,
                            decoration: BoxDecoration(
                              color: Colors.white10,
                              borderRadius: BorderRadius.circular(4),
                            ),
                          ),
                          // Progress fill
                          Container(
                            width: barWidth * racer.progress.clamp(0.0, 1.0),
                            height: trackHeight,
                            decoration: BoxDecoration(
                              gradient: LinearGradient(
                                colors: [racer.color.withOpacity(0.4), racer.color],
                              ),
                              borderRadius: BorderRadius.circular(4),
                              boxShadow: raceInProgress
                                  ? [BoxShadow(color: racer.color.withOpacity(0.5), blurRadius: 8)]
                                  : [],
                            ),
                          ),
                          // Ship indicator dot at the leading edge
                          if (racer.progress > 0.01)
                            Positioned(
                              left: (barWidth * racer.progress.clamp(0.0, 1.0)) - 6,
                              top: trackHeight / 2 - 5,
                              child: Container(
                                width: 10,
                                height: 10,
                                decoration: BoxDecoration(
                                  color: Colors.white,
                                  shape: BoxShape.circle,
                                  boxShadow: [BoxShadow(color: racer.color, blurRadius: 6)],
                                ),
                              ),
                            ),
                        ],
                      );
                    },
                  ),
                ),
              ),
              // Odds and position
              Container(
                width: app.displayWidth * 0.1,
                padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 0.5),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: [
                    Text(
                      '${racer.odds}:1',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.bold,
                        color: Colors.white70,
                      ),
                    ),
                    if (posLabel.isNotEmpty)
                      Text(
                        posLabel,
                        style: TextStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.bold,
                          color: isWinner ? Colors.greenAccent : Colors.white38,
                        ),
                      ),
                  ],
                ),
              ),
              // Selection arrow
              Container(
                width: 20,
                child: isSelected
                    ? Icon(Icons.arrow_left, color: Colors.amber, size: 20)
                    : SizedBox.shrink(),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildBetTypeButton(String type) {
    bool isActive = selectedBetType == type;
    return GestureDetector(
      onTap: () {
        if (!raceInProgress && !raceFinished) {
          setState(() {
            selectedBetType = type;
          });
        }
      },
      child: MouseRegion(
        cursor: (!raceInProgress && !raceFinished) ? SystemMouseCursors.click : SystemMouseCursors.basic,
        child: Container(
          padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 1.5, vertical: app.standardPadding * 0.4),
          decoration: BoxDecoration(
            color: isActive ? Colors.amber : Colors.transparent,
            border: Border.all(color: isActive ? Colors.amber : Colors.white38, width: 1.5),
            borderRadius: BorderRadius.circular(app.standardPadding * 0.5),
          ),
          child: Text(
            type,
            style: TextStyle(
              fontSize: 13,
              fontWeight: FontWeight.bold,
              color: isActive ? Colors.black : Colors.white70,
              letterSpacing: 1,
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    btnw = app.displayWidth * 0.17;
    btnh = app.displayWidth * 0.175 * 0.25;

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
          // Header row
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text('DRIFT RACER', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.amber)),
              if (isBetPlaced)
                Text(
                  '$selectedBetType on ${racers[selectedRacerIndex].name.toUpperCase()} | \$${_formatter.format(playerBet)}',
                  style: TextStyle(fontSize: 13, color: Colors.white70),
                ),
              if (isBetPlaced && !raceInProgress && !raceFinished)
                Text(
                  'POTENTIAL: \$${_formatter.format(_calculatePotentialPayout())}',
                  style: TextStyle(fontSize: 13, color: Colors.greenAccent, fontWeight: FontWeight.bold),
                ),
            ],
          ),

          SizedBox(height: app.standardPadding * 0.5),

          // Race lanes
          Expanded(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                for (int i = 0; i < racers.length; i++) _buildRaceLane(i),
              ],
            ),
          ),

          // Commentary
          if (commentaryText.isNotEmpty)
            Padding(
              padding: EdgeInsets.symmetric(vertical: app.standardPadding * 0.3),
              child: Text(
                commentaryText,
                textAlign: TextAlign.center,
                style: TextStyle(
                  fontSize: 15,
                  fontWeight: FontWeight.bold,
                  color: Colors.yellow,
                  fontStyle: FontStyle.italic,
                ),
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

          // Bet type selection row
          if (!raceInProgress)
            Padding(
              padding: EdgeInsets.only(bottom: app.standardPadding * 0.5),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  _buildBetTypeButton('WIN'),
                  SizedBox(width: app.standardPadding),
                  _buildBetTypeButton('PLACE'),
                  SizedBox(width: app.standardPadding),
                  _buildBetTypeButton('SHOW'),
                ],
              ),
            ),

          // Action buttons
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (!raceInProgress && !raceFinished) ...[
                AppButtonWidget(
                  isBetPlaced ? 'CHANGE WAGER' : 'PLACE WAGER',
                  width: btnw,
                  height: btnh,
                  clickFn: placeBet,
                ),
                SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'START RACE',
                  width: btnw,
                  height: btnh,
                  disabled: !isBetPlaced,
                  disabledClickMsg: 'SELECT A SHIP AND PLACE A WAGER FIRST',
                  clickFn: startRace,
                ),
              ],
              if (raceFinished) ...[
                AppButtonWidget(
                  'RACE AGAIN',
                  width: btnw,
                  height: btnh,
                  clickFn: resetRace,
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
