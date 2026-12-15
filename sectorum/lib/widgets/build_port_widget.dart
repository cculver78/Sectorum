import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class BuildPortWidget extends StatefulWidget {
  int sectorNumber = 0;

  BuildPortWidget(this.sectorNumber);

  @override
  State<BuildPortWidget> createState() => _BuildPortWidgetState();
}

class _BuildPortWidgetState extends State<BuildPortWidget> {
  static const int maxPortNameLength = 24;

  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  int startClassification = 1;
  int startingFuel = 250;
  int startingOrganics = 175;
  int startingEquipment = 175;

  int startProductivity = 1;
  int startCredits = 50;
  int startCreditsSliderValue = 1;

  Widget getPortClassificationRow(int portClassification) {
    String classStr = Constants.PORT_CLASSIFICATION_MAP[portClassification]!;

    String quantityString = ' (';
    quantityString += (classStr[0] == 'B' ? 175 : 250).toString();
    quantityString += '/';
    quantityString += (classStr[1] == 'B' ? 175 : 250).toString();
    quantityString += '/';
    quantityString += (classStr[2] == 'B' ? 175 : 250).toString();
    quantityString += ')';

    if (app.portraitDisplay) {
      quantityString += '\n MAX: ';
    }

    quantityString += ' (';
    quantityString += (classStr[0] == 'B' ? 1750 : 2500).toString();
    quantityString += '/';
    quantityString += (classStr[1] == 'B' ? 1750 : 2500).toString();
    quantityString += '/';
    quantityString += (classStr[2] == 'B' ? 1750 : 2500).toString();
    quantityString += ')';

    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          startClassification = portClassification;

          startingFuel = (classStr[0] == 'B' ? 175 : 250);
          startingOrganics = (classStr[1] == 'B' ? 175 : 250);
          startingEquipment = (classStr[2] == 'B' ? 175 : 250);

          setState(() {});
        },
        child: Container(
          margin: EdgeInsets.only(bottom: 5),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              SizedBox(
                width: app.stageContentWidth * .04,
                height: (app.stageContentWidth * .04) * (212 / 238),
                child: Image.asset(portClassification == startClassification ? 'assets/images/fancycheckboxon.png' : 'assets/images/fancycheckboxoff.png', fit: BoxFit.fill),
              ),
              Text(classStr + quantityString, textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM),
            ],
          ),
        ),
      ),
    );
  }

  Widget getProductivitySlider() {
    return Container(
      child: Row(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Expanded(
            child: Container(
              child: Slider(
                min: 1,
                max: 15,
                activeColor: Colors.purple,
                inactiveColor: Colors.purple.shade100,
                thumbColor: Colors.pink,
                divisions: 15,
                value: startProductivity * 1.0,
                onChanged: (value) {
                  setState(() {
                    startProductivity = value.floor();
                  });
                },
              ),
            ),
          ),
          Text(startProductivity.toString() + '%', style: TextStyles.DISPLAY_TEXT_MEDIUM),
        ],
      ),
    );
  }

  Widget getStartingCreditsSlider() {
    return Container(
      child: Row(
        children: [
          Expanded(
            child: Container(
              child: Slider(
                min: 1,
                max: 100,
                activeColor: Colors.purple,
                inactiveColor: Colors.purple.shade100,
                thumbColor: Colors.pink,
                divisions: 100,
                value: startCreditsSliderValue * 1.0,
                onChanged: (value) {
                  setState(() {
                    startCreditsSliderValue = value.floor();
                    startCredits = (startCreditsSliderValue * 50).floor();
                  });
                },
              ),
            ),
          ),
          Text('\$' + startCredits.toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
        ],
      ),
    );
  }

  int getTotalBuildCost() {
    int fuelBasePrice = game.galaxy.getIntProperty('fuelBasePrice');
    int organicsBasePrice = game.galaxy.getIntProperty('organicsBasePrice');
    int equipmentBasePrice = game.galaxy.getIntProperty('equipmentBasePrice');

    int totalBuildCost = 10000;
    totalBuildCost += startingFuel * fuelBasePrice;
    totalBuildCost += startingOrganics * organicsBasePrice;
    totalBuildCost += startingEquipment * equipmentBasePrice;
    totalBuildCost += startProductivity * 35000;
    totalBuildCost += startCredits;

    return totalBuildCost;
  }

  int getBuildDays() {
    List<int> buildArray = [6, 7, 8, 5, 4, 3, 2, 10];
    if (startClassification >= 1 && startClassification <= 8) {
      return buildArray[startClassification - 1];
    }
    return 0;
  }

  Widget getTotalCostWidget() {
    int fuelBasePrice = game.galaxy.getIntProperty('fuelBasePrice');
    int organicsBasePrice = game.galaxy.getIntProperty('organicsBasePrice');
    int equipmentBasePrice = game.galaxy.getIntProperty('equipmentBasePrice');
    int turnsToBuild = game.galaxy.getIntProperty('turnsToBuildPort');

    int totalBuildCost = getTotalBuildCost();

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'BASE: ' : 'BASE COST:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$10000', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'FUEL: ' : 'STARTING FUEL:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$' + (startingFuel * fuelBasePrice).floor().toString() + ' (' + startingFuel.toString() + ' @ \$' + fuelBasePrice.toString() + 'ea)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'ORG: ' : 'STARTING ORGANICS:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$' + (startingOrganics * organicsBasePrice).floor().toString() + ' (' + startingOrganics.toString() + ' @ \$' + organicsBasePrice.toString() + 'ea)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'EQUIP: ' : 'STARTING EQUIPMENT:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$' + (startingEquipment * equipmentBasePrice).floor().toString() + ' (' + startingEquipment.toString() + ' @ \$' + equipmentBasePrice.toString() + 'ea)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'PROD: ' : 'PRODUCTIVITY COST:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$' + (startProductivity * 35000).floor().toString() + ' (' + startProductivity.toString() + ' @ \$' + 35000.toString() + 'ea)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'CREDITS: ' : 'START CREDITS:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('\$' + startCredits.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'TIME: ' : 'BUILD TIME:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('${getBuildDays()} DAYS', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'TURNS: ' : 'TURN COST:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            Text('$turnsToBuild TURNS', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
        Text(app.portraitDisplay ? '-------------------' : '----------------------------------------------------', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(
              width: app.stageContentWidth * .15,
              child: Text(app.portraitDisplay ? 'TOTAL: ' : 'TOTAL BUILD COST:',
                  style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE, fontWeight: FontWeight.bold, color: totalBuildCost <= game.player.currentShip.credits ? Colors.white : Colors.red)),
            ),
            Text('\$' + totalBuildCost.toString(),
                style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE, fontWeight: FontWeight.bold, color: totalBuildCost <= game.player.currentShip.credits ? Colors.white : Colors.red)),
          ],
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    double padding = app.standardPadding * 2.5;

    return Container(
      width: app.portraitDisplay ? app.stageContentWidth * 1 : app.stageContentWidth * .8,
      height: app.stageContentHeight * .8,
      padding: EdgeInsets.fromLTRB(padding, padding, padding, 0),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            width: (app.stageContentWidth * .8) - (padding * 2),
            height: app.stageContentHeight * .05,
            //color: Colors.red,
            child: Text('BUILD PORT - SECTOR #' + widget.sectorNumber.toString(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TITLE),
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: Container(
              width: app.portraitDisplay ? (app.stageContentWidth * .95) : (app.stageContentWidth * .8) - (padding * 2),
              //color: Colors.green,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                children: [
                  Container(
                    width: (((app.stageContentWidth * .8) - (padding * 2)) / 2) - 5,
                    //color: Colors.green,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('PORT CLASS (FUEL/ORG/EQUIP):', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        for (int pc = 1; pc <= 8; pc++) getPortClassificationRow(pc),
                      ],
                    ),
                  ),
                  Container(
                    width: (((app.stageContentWidth * .8) - (padding * 2)) / 2) - 5,
                    //color: Colors.blue,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('PRODUCTIVITY PCT:', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        getProductivitySlider(),
                        SizedBox(height: app.standardPadding * 2),
                        Text('STARTING CREDITS:', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        getStartingCreditsSlider(),
                        SizedBox(height: app.standardPadding * 2),
                        Text('TOTAL COST:', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        SizedBox(height: app.standardPadding),
                        getTotalCostWidget(),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
          Container(
            width: (app.stageContentWidth * .8) - (padding * 2),
            height: app.stageContentHeight * .1,
            //color: Colors.blue,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                AppButtonWidget(
                  'BUILD',
                  width: app.standardButtonWidth,
                  height: app.standardButtonHeight,
                  disabled: getTotalBuildCost() > game.player.currentShip.credits || game.player.turnsLeft < game.galaxy.getIntProperty('turnsToBuildPort'),
                  disabledClickMsg: getTotalBuildCost() > game.player.currentShip.credits
                      ? 'NOT ENOUGH CREDITS.'
                      : 'NOT ENOUGH TURNS REMAINING.',
                  clickFn: () {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.buildPort(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, startClassification, startProductivity, startCredits, (result) async {
                        game.actionInProgress = false;

                         if (result.startsWith('SUCCESS')) {
                          game.player.currentShip.credits -= getTotalBuildCost();
                          game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToBuildPort');
                          game.player.alignment += int.parse(result.split('|')[1]);
                          game.player.experience += int.parse(result.split('|')[2]);

                          game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);
                          app.closeDialog();

                          if (game.currentSector.hasPort && game.currentSector.port != null) {
                            Port port = game.currentSector.port!;
                            Future.delayed(Duration(milliseconds: 250), () {
                              app.showTextEntryDialog('RENAME PORT:', port.portName, true, (btn, val) {
                                if (btn == 'DONE') {
                                  val = val.trim();

                                  if (val.isEmpty) {
                                    app.showFlushbarMessage('PORT NAME CANNOT BE BLANK.');
                                    return;
                                  }

                                  if (val.length > maxPortNameLength) {
                                    app.showFlushbarMessage('PORT NAME MUST BE ' + maxPortNameLength.toString() + ' CHARACTERS OR LESS.');
                                    return;
                                  }

                                  if (!RegExp(r'^[a-zA-Z0-9 \-#_]+$').hasMatch(val)) {
                                    app.showFlushbarMessage('INVALID CHARACTERS IN PORT NAME.');
                                    return;
                                  }

                                  if (val == port.portName) {
                                    return;
                                  }

                                  game.actionInProgress = true;

                                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                    app.galaxyManager.renamePort(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, port.portID, val, (result) async {
                                      game.actionInProgress = false;

                                      if (result == 'NAMEALREADYEXISTS') {
                                        app.showFlushbarMessage('PORT NAME ALREADY EXISTS. CHOOSE ANOTHER NAME.');
                                      } else if (result == ProtocolCodes.SUCCESS) {
                                        game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);

                                        if (game.currentSector.hasPort && game.currentSector.port != null && game.currentSector.port!.portID == port.portID) {
                                          game.currentSector.port!.portName = val;
                                        }

                                        app.notifier.rebuildAll();
                                      } else {
                                        app.showFlushbarMessage('PORT NAME WAS NOT SAVED.');
                                      }

                                      app.clearBanner();
                                    });
                                  });

                                  app.showBanner('RENAMING PORT...');
                                }
                              }, maxLength: maxPortNameLength);
                            });
                          }
                        }

                        app.clearBanner();
                      });
                    });

                    app.showBanner('CONSTRUCTING PORT...');
                    //app.closeDialog();
                  },
                ),
                SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'CANCEL',
                  width: app.standardButtonWidth,
                  height: app.standardButtonHeight,
                  clickFn: () {
                    app.closeDialog();
                  },
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
