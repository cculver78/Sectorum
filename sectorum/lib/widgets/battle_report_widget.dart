import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class BattleReportWidget extends StatefulWidget {
  String title = '';
  double width = 0;
  double height = 0;
  String img = '';
  String reportData = '';
  bool sectorEntryReport = false;
  bool battleReport = false;
  Function(String)? viewReportCompleteFn;
  List<String> buttons = [];
  String outcomeTitle = '';
  Color outcomeColor = Colors.transparent;

  BattleReportWidget({
    this.title = '',
    this.width = 0,
    this.height = 0,
    this.reportData = '',
    this.sectorEntryReport = false,
    this.battleReport = false,
    this.viewReportCompleteFn,
    this.img = '',
    this.buttons = const ['DONE'],
    this.outcomeTitle = '',
    this.outcomeColor = Colors.transparent,
  });

  @override
  State<BattleReportWidget> createState() => _BattleReportWidgetState();
}

class _BattleReportWidgetState extends State<BattleReportWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  ScrollController reportScrollController = new ScrollController();

  CombatParsedData? _parseCombatData() {
    try {
      List<String> lines = widget.reportData.replaceAll('\\n', '\n').split('\n');
      
      CombatParsedData data = CombatParsedData();
      
      // Find if this is fighter combat
      bool isFighterCombat = false;
      int enemyFightersCount = 0;
      String fighterType = 'ENEMY FIGHTERS';
      for (var line in lines) {
        if (line.contains('ENEMY FIGHTERS ATTACK YOUR SHIP!')) {
          isFighterCombat = true;
          var reg = RegExp(r'(\d+)\s+ENEMY\s+FIGHTERS\s+ATTACK\s+YOUR\s+SHIP!');
          var match = reg.firstMatch(line);
          if (match != null) {
            enemyFightersCount = int.tryParse(match.group(1) ?? '') ?? 0;
          }
          if (line.contains('5B') || line.contains('4B') || widget.reportData.toUpperCase().contains('DEFENSIVE')) {
            fighterType = 'DEFENSIVE FIGHTERS';
          } else          if (line.contains('5C') || line.contains('4C') || widget.reportData.toUpperCase().contains('TOLL')) {
            fighterType = 'TOLL FIGHTERS';
          }
          break;
        }
      }

      if (isFighterCombat) {
        data.attackerName = fighterType;
        data.defenderName = game.player.currentShip.shipName.isNotEmpty ? game.player.currentShip.shipName.toUpperCase() : 'YOUR SHIP';
        data.attackerFighters = enemyFightersCount;
        data.attackerShields = 0;
        data.isRaided = false;
        data.attackerStatus = 'DESTROYED'; // Default for fighter wave if ship survives

        for (var line in lines) {
          String cleanLine = line.replaceAll('---', '').trim();

          if (cleanLine.contains('SHIP COMBAT STRENGTH')) {
            var reg = RegExp(r'SHIP COMBAT STRENGTH\s*\({1,2}(\d+)\s*\+\s*(\d+)\)?');
            var match = reg.firstMatch(cleanLine);
            if (match != null) {
              data.defenderFighters = int.tryParse(match.group(1) ?? '') ?? 0;
              data.defenderShields = int.tryParse(match.group(2) ?? '') ?? 0;
            }
          }

          if (cleanLine.contains('SHIP WINS!')) {
            data.attackerStatus = 'DESTROYED';
            data.attackerFightersLost = data.attackerFighters;
            data.attackerShieldsLost = 0;
            data.defenderStatus = 'SAFE';

            var regLoss = RegExp(r'SHIP LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS');
            var matchLoss = regLoss.firstMatch(cleanLine);
            if (matchLoss != null) {
              data.defenderFightersLost = int.tryParse(matchLoss.group(1) ?? '') ?? 0;
              data.defenderShieldsLost = int.tryParse(matchLoss.group(2) ?? '') ?? 0;
            }
          } else if (cleanLine.contains('SHIP LOSES!')) {
            data.attackerStatus = 'SAFE';
            data.defenderStatus = 'SAFE'; // Can be overwritten below

            var regLoss = RegExp(r'(\d+)\s+ENEMY\s+FIGHTERS\s+DESTROYED');
            var matchLoss = regLoss.firstMatch(cleanLine);
            if (matchLoss != null) {
              data.attackerFightersLost = int.tryParse(matchLoss.group(1) ?? '') ?? 0;
            }
            data.attackerShieldsLost = 0;

            // Since ship lost, default to full losses
            data.defenderFightersLost = data.defenderFighters;
            data.defenderShieldsLost = data.defenderShields;
          }

          // Check if the player's ship is destroyed/disabled/podded/killed from any subsequent lines.
          // Fighter-wave win lines mention enemy fighters destroyed; that must not mark the ship destroyed.
          if (cleanLine.contains('SHIP IS DESTROYED') || cleanLine.contains('SHIP DESTROYED')) {
            data.defenderStatus = 'DESTROYED';
          } else if (cleanLine.contains('DISABLED')) {
            data.defenderStatus = 'DISABLED';
          } else if (cleanLine.contains('ESCAPE POD') || cleanLine.contains('PODDED')) {
            data.defenderStatus = 'PODDED';
          } else if (cleanLine.contains('KILLED')) {
            data.defenderStatus = 'KILLED';
          }
        }

        data.isValid = true;
        return data;
      }
      
      // Find attacker and defender names
      for (var line in lines) {
        if (line.contains(' ATTACKS ')) {
          var parts = line.split(' ATTACKS ');
          data.attackerName = parts[0].trim();
          data.defenderName = parts[1].trim();
          data.isRaided = false;
          break;
        } else if (line.contains(' RAIDS ')) {
          var parts = line.split(' RAIDS ');
          data.attackerName = parts[0].trim();
          data.defenderName = parts[1].replaceAll('!', '').trim();
          data.isRaided = true;
          break;
        }
      }
      
      if (data.attackerName.isEmpty || data.defenderName.isEmpty) {
        return null;
      }
      
      int phase = 0; // 0 = start, 1 = attacker losses read, 2 = defender losses read
      
      for (var line in lines) {
        String cleanLine = line.replaceAll('---', '').trim();
        
        if (cleanLine.contains('FIGHTERS:') && cleanLine.contains(' VS ')) {
          var reg = RegExp(r'\((.*?)\)');
          var matches = reg.allMatches(cleanLine).toList();
          if (matches.length >= 2) {
            data.attackerFighters = int.tryParse(matches[0].group(1) ?? '') ?? 0;
            data.defenderFighters = int.tryParse(matches[1].group(1) ?? '') ?? 0;
          }
        }
        
        if (cleanLine.contains('SHIELDS:') && cleanLine.contains(' VS ')) {
          var reg = RegExp(r'\((.*?)\)');
          var matches = reg.allMatches(cleanLine).toList();
          if (matches.length >= 2) {
            data.attackerShields = int.tryParse(matches[0].group(1) ?? '') ?? 0;
            data.defenderShields = int.tryParse(matches[1].group(1) ?? '') ?? 0;
          }
        }
        
        if (cleanLine.contains('${data.attackerName} LOSES ')) {
          phase = 1;
          var reg = RegExp(r'LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS');
          var match = reg.firstMatch(cleanLine);
          if (match != null) {
            data.attackerFightersLost = int.tryParse(match.group(1) ?? '') ?? 0;
            data.attackerShieldsLost = int.tryParse(match.group(2) ?? '') ?? 0;
          }
        } else if (cleanLine.contains('${data.defenderName} LOSES ')) {
          phase = 2;
          var reg = RegExp(r'LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS');
          var match = reg.firstMatch(cleanLine);
          if (match != null) {
            data.defenderFightersLost = int.tryParse(match.group(1) ?? '') ?? 0;
            data.defenderShieldsLost = int.tryParse(match.group(2) ?? '') ?? 0;
          }
        } else {
          // Parse status lines based on phase
          if (phase == 1) {
            if (cleanLine.contains('DESTROYED')) {
              data.attackerStatus = 'DESTROYED';
            } else if (cleanLine.contains('DISABLED')) {
              data.attackerStatus = 'DISABLED';
            } else if (cleanLine.contains('ESCAPE POD')) {
              data.attackerStatus = 'PODDED';
            } else if (cleanLine.contains('KILLED')) {
              data.attackerStatus = 'KILLED';
            }
          } else if (phase == 2) {
            if (cleanLine.contains('DESTROYED')) {
              data.defenderStatus = 'DESTROYED';
            } else if (cleanLine.contains('DISABLED')) {
              data.defenderStatus = 'DISABLED';
            } else if (cleanLine.contains('ESCAPE POD')) {
              data.defenderStatus = 'PODDED';
            } else if (cleanLine.contains('KILLED')) {
              data.defenderStatus = 'KILLED';
            }
          }
        }
      }
      
      if (data.attackerFighters == 0 && data.defenderFighters == 0) {
        return null;
      }
      
      data.isValid = true;
      return data;
    } catch (e) {
      return null;
    }
  }

  bool _isFighterWaveAttacker(CombatParsedData data) {
    String attackerName = data.attackerName.toUpperCase();
    return attackerName.contains('TOLL FIGHTERS') || attackerName.contains('DEFENSIVE FIGHTERS') || attackerName.contains('ENEMY FIGHTERS');
  }

  bool _hasDoneButton() {
    return widget.buttons.any((btn) => btn.replaceAll('DISABLED', '') == 'DONE');
  }

  void _submitReportButton(String btn) {
    game.customWidgetOverlay = null;
    game.showingCustomWidgetOverlay = false;

    if (widget.viewReportCompleteFn != null) {
      widget.viewReportCompleteFn!(btn);
    } else {
      app.notifier.rebuildGameScreen();
    }
  }

  String _getStatusLabel(CombatParsedData data, bool isAttacker, bool isPlayer) {
    String status = isAttacker ? data.attackerStatus : data.defenderStatus;
    int fightersLost = isAttacker ? data.attackerFightersLost : data.defenderFightersLost;
    int shieldsLost = isAttacker ? data.attackerShieldsLost : data.defenderShieldsLost;

    if (isAttacker && _isFighterWaveAttacker(data) && status == 'DESTROYED') {
      return 'DEFEATED';
    }

    if (status == 'SAFE') {
      if (isPlayer && (fightersLost > 0 || shieldsLost > 0)) {
        return 'DAMAGED';
      }

      return 'SURVIVED';
    }

    return status;
  }

  Widget _buildShipPanel(BuildContext context, CombatParsedData data, bool isAttacker, bool isPlayer) {
    String name = isAttacker ? data.attackerName : data.defenderName;
    int initialFighters = isAttacker ? data.attackerFighters : data.defenderFighters;
    int fightersLost = isAttacker ? data.attackerFightersLost : data.defenderFightersLost;
    int initialShields = isAttacker ? data.attackerShields : data.defenderShields;
    int shieldsLost = isAttacker ? data.attackerShieldsLost : data.defenderShieldsLost;
    String status = isAttacker ? data.attackerStatus : data.defenderStatus;
    String statusLabel = _getStatusLabel(data, isAttacker, isPlayer);
    bool hideShields = isAttacker && _isFighterWaveAttacker(data);

    Color themeColor = isPlayer ? Colors.green : Colors.red;
    if (status == 'DESTROYED' || status == 'KILLED') {
      themeColor = Colors.red;
    } else if (status == 'DISABLED') {
      themeColor = Colors.amber;
    } else if (status == 'PODDED') {
      themeColor = Colors.orange;
    } else if (status == 'SAFE' && !isPlayer) {
      themeColor = Colors.grey;
    }

    return Container(
      width: widget.width * .25,
      padding: EdgeInsets.all(app.standardPadding),
      decoration: BoxDecoration(
        color: isPlayer ? Colors.green.withOpacity(.08) : Colors.red.withOpacity(.08),
        border: Border.all(
          color: isPlayer ? Colors.green.withOpacity(.5) : Colors.red.withOpacity(.4),
          width: 1.5,
        ),
        borderRadius: BorderRadius.circular(6),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Expanded(
                child: Text(
                  name,
                  style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(
                    fontWeight: FontWeight.bold,
                    color: isPlayer ? Colors.greenAccent : Colors.orangeAccent,
                  ),
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              if (isPlayer)
                Container(
                  padding: EdgeInsets.symmetric(horizontal: 4, vertical: 1),
                  decoration: BoxDecoration(
                    color: Colors.green,
                    borderRadius: BorderRadius.circular(2),
                  ),
                  child: Text(
                    'YOU',
                    style: TextStyle(
                      fontSize: TextStyles.XS_FONT_SIZE,
                      color: Colors.white,
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                ),
            ],
          ),
          Divider(color: Colors.white24, height: app.standardPadding * 2),
          // Fighters
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Row(
                children: [
                  Icon(Icons.rocket, color: Colors.blueAccent, size: TextStyles.SMALL_FONT_SIZE * 1.3),
                  SizedBox(width: 4),
                  Text('FIGHTERS:', style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.white70)),
                ],
              ),
              Text(
                TextStyles.NUMBER_FORMATTER.format(initialFighters),
                style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontWeight: FontWeight.bold),
              ),
            ],
          ),
          if (fightersLost > 0)
            Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                Text(
                  '-${TextStyles.NUMBER_FORMATTER.format(fightersLost)}',
                  style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.redAccent, fontWeight: FontWeight.bold),
                ),
              ],
            ),
          SizedBox(height: 2),
          if (!hideShields) ...[
            // Shields
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Row(
                  children: [
                    Icon(Icons.shield, color: Colors.cyanAccent, size: TextStyles.SMALL_FONT_SIZE * 1.3),
                    SizedBox(width: 4),
                    Text('SHIELDS:', style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.white70)),
                  ],
                ),
                Text(
                  TextStyles.NUMBER_FORMATTER.format(initialShields),
                  style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontWeight: FontWeight.bold),
                ),
              ],
            ),
            if (shieldsLost > 0)
              Row(
                mainAxisAlignment: MainAxisAlignment.end,
                children: [
                  Text(
                    '-${TextStyles.NUMBER_FORMATTER.format(shieldsLost)}',
                    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.redAccent, fontWeight: FontWeight.bold),
                  ),
                ],
              ),
          ],
          Divider(color: Colors.white10, height: app.standardPadding * 2),
          // Status Badge
          Center(
            child: Container(
              padding: EdgeInsets.symmetric(horizontal: 10, vertical: 4),
              decoration: BoxDecoration(
                color: themeColor.withOpacity(.2),
                border: Border.all(color: themeColor, width: 1.5),
                borderRadius: BorderRadius.circular(4),
              ),
              child: Text(
                statusLabel,
                style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(
                  color: themeColor,
                  fontWeight: FontWeight.bold,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildVSIndicator(BuildContext context, CombatParsedData data) {
    return Column(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        Text(
          'VS',
          style: TextStyle(
            fontSize: TextStyles.LARGE_FONT_SIZE,
            color: Colors.white70,
            fontWeight: FontWeight.bold,
          ),
        ),
        if (data.isRaided)
          Container(
            margin: EdgeInsets.only(top: 4),
            padding: EdgeInsets.symmetric(horizontal: 6, vertical: 2),
            decoration: BoxDecoration(
              color: Colors.orange.withOpacity(0.2),
              borderRadius: BorderRadius.circular(4),
              border: Border.all(color: Colors.orange, width: 1),
            ),
            child: Text(
              'RAID',
              style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(
                color: Colors.orange,
                fontWeight: FontWeight.bold,
              ),
            ),
          ),
      ],
    );
  }

  List<Widget> getSectorEntryReportWidgets() {
    List<String> lines = widget.reportData.split('\\n');

    List<Widget> widgets = [];

    for (String str in lines) {
      double fontSize = TextStyles.SMALL_FONT_SIZE;
      Color color = Colors.white;
      TextDecoration textDecoration = TextDecoration.none;

      if (str.contains('---') || str.startsWith('x')) {
        if (str.startsWith('x')) {
          str = str.substring(1);
        }

        color = Colors.orange;
      }

      if (str.contains('DESTROYED')) {
        color = Colors.red;
      }

      if (str.contains('ENTERING SECTOR') || str.contains('LANDING ON PLANET')) {
        textDecoration = TextDecoration.underline;
      }

      widgets.add(
        Container(
          margin: EdgeInsets.only(left: str.contains('---') ? app.standardPadding * 3 : 0),
          child: Text(
            str.replaceAll('---', ''),
            style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(
              color: color,
              fontSize: fontSize,
              decoration: textDecoration,
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  List<Widget> getPostBattleButtons({bool excludeDone = false}) {
    List<Widget> widgets = [];

    for (String btn in widget.buttons) {
      bool btnDisabled = btn.contains('DISABLED');

      if (btnDisabled) {
        btn = btn.replaceAll('DISABLED', '');
      }

      if (excludeDone && btn == 'DONE') {
        continue;
      }

      widgets.add(SizedBox(width: app.standardPadding));
      widgets.add(
        AppButtonWidget(
          btn,
          width: widget.width * .2,
          height: app.screenWidth * .1 * .25,
          disabled: btnDisabled,
          clickFn: () {
            _submitReportButton(btn);
          },
        ),
      );
      widgets.add(SizedBox(width: app.standardPadding));
    }

    return widgets;
  }

  @override
  Widget build(BuildContext context) {
    double padding = widget.width * .05;
    CombatParsedData? parsedCombat = _parseCombatData();
    bool showDoneInHeader = _hasDoneButton();
    List<Widget> bottomButtons = getPostBattleButtons(excludeDone: showDoneInHeader);

    bool showOutcome = widget.outcomeTitle.isNotEmpty;
    String outcomeTitle = widget.outcomeTitle;
    Color outcomeColor = widget.outcomeColor;

    if (parsedCombat != null && outcomeTitle.isEmpty) {
      if (parsedCombat.attackerStatus == 'DESTROYED') {
        outcomeTitle = 'VICTORY: ${parsedCombat.attackerName} DEFEATED';
        outcomeColor = Colors.green;
        showOutcome = true;
      } else if (parsedCombat.defenderStatus == 'DESTROYED' || parsedCombat.defenderStatus == 'KILLED' || parsedCombat.defenderStatus == 'PODDED' || parsedCombat.defenderStatus == 'DISABLED') {
        outcomeTitle = 'DEFEAT: YOUR SHIP WAS DEFEATED';
        outcomeColor = Colors.red;
        showOutcome = true;
      } else {
        outcomeTitle = 'STALEMATE: BOTH SIDES SURVIVED';
        outcomeColor = Colors.orange;
        showOutcome = true;
      }
    }

    if (showOutcome && parsedCombat == null) {
      if (outcomeTitle == 'BOTH SIDES SURVIVED') {
        showOutcome = false;
      }
    }

    return Container(
      width: widget.width,
      height: widget.height - 10,
      padding: EdgeInsets.all(padding),
      decoration: BoxDecoration(
        image: DecorationImage(image: AssetImage('assets/images/infoframelarge.png'), fit: BoxFit.fill),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: widget.img.isNotEmpty ? MainAxisAlignment.spaceBetween : MainAxisAlignment.center,
            children: [
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.screenHeight * .075,
                  height: app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
              Expanded(
                child: Text(widget.title, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE),
              ),
              if (showDoneInHeader)
                AppButtonWidget(
                  'DONE',
                  width: app.screenHeight * .14,
                  height: app.screenHeight * .045,
                  clickFn: () {
                    _submitReportButton('DONE');
                  },
                )
              else if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.screenHeight * .075,
                  height: app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          if (showOutcome) ...[
            Container(
              width: widget.width * .6,
              padding: EdgeInsets.symmetric(vertical: app.standardPadding * .5, horizontal: app.standardPadding),
              decoration: BoxDecoration(
                color: outcomeColor.withOpacity(.18),
                border: Border.all(color: outcomeColor, width: 2),
                borderRadius: BorderRadius.circular(6),
              ),
              alignment: Alignment.center,
              child: Text(
                outcomeTitle,
                textAlign: TextAlign.center,
                style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: outcomeColor, fontWeight: FontWeight.bold),
              ),
            ),
            SizedBox(height: app.standardPadding),
          ],
          if (parsedCombat != null) ...[
            Container(
              width: widget.width * .6,
              margin: EdgeInsets.only(bottom: app.standardPadding),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                children: [
                  _buildShipPanel(context, parsedCombat, true, parsedCombat.attackerName == game.player.currentShip.shipName.toUpperCase() || parsedCombat.attackerName == game.player.playerName.toUpperCase()),
                  _buildVSIndicator(context, parsedCombat),
                  _buildShipPanel(context, parsedCombat, false, parsedCombat.defenderName == game.player.currentShip.shipName.toUpperCase() || parsedCombat.defenderName == game.player.playerName.toUpperCase()),
                ],
              ),
            ),
          ],
          Expanded(
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Container(
                  width: widget.width * .1,
                  color: Colors.transparent,
                ),
                Container(
                  width: widget.width * .6,
                  child: Scrollbar(
                    controller: reportScrollController,
                    thumbVisibility: true,
                    child: SingleChildScrollView(
                      controller: reportScrollController,
                      child: Container(
                        width: widget.width * .6,
                        padding: EdgeInsets.all(app.standardPadding),
                        decoration: BoxDecoration(
                          color: Colors.white.withOpacity(.05),
                          borderRadius: BorderRadius.circular(4),
                        ),
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: getSectorEntryReportWidgets(),
                        ),
                      ),
                    ),
                  ),
                ),
                Container(
                  width: widget.width * .1,
                  color: Colors.transparent,
                  alignment: Alignment.center,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            double newOffset = reportScrollController.offset - (parsedCombat != null ? widget.height * .3 : widget.height * .5);
                            if (newOffset < 0) {
                              newOffset = 0;
                            }

                            reportScrollController.jumpTo(newOffset);
                          },
                          child: Icon(Icons.arrow_drop_up_sharp, color: Colors.green, size: TextStyles.LARGE_FONT_SIZE * 4),
                        ),
                      ),
                      SizedBox(height: app.standardPadding),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            double maxScroll = reportScrollController.position.maxScrollExtent;
                            double newOffset = reportScrollController.offset + (parsedCombat != null ? widget.height * .3 : widget.height * .5);
                            if (newOffset > maxScroll) {
                              newOffset = maxScroll;
                            }

                            reportScrollController.jumpTo(newOffset);
                          },
                          child: Icon(Icons.arrow_drop_down_sharp, color: Colors.green, size: TextStyles.LARGE_FONT_SIZE * 4),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          Expanded(child: SizedBox()),
          if (bottomButtons.isNotEmpty)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: bottomButtons,
            ),
        ],
      ),
    );
  }
}

class CombatParsedData {
  String attackerName = '';
  String defenderName = '';
  int attackerFighters = 0;
  int defenderFighters = 0;
  int attackerShields = 0;
  int defenderShields = 0;
  int attackerFightersLost = 0;
  int attackerShieldsLost = 0;
  int defenderFightersLost = 0;
  int defenderShieldsLost = 0;
  String attackerStatus = 'SAFE'; // 'SAFE', 'DESTROYED', 'DISABLED', 'PODDED', 'KILLED'
  String defenderStatus = 'SAFE'; // 'SAFE', 'DESTROYED', 'DISABLED', 'PODDED', 'KILLED'
  bool isRaided = false;
  bool isValid = false;
}
