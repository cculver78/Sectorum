import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:path_provider/path_provider.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/planet_class.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'dart:math';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/corporation_logo_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';

class TradeAgreementProductionLabel extends StatelessWidget {
  final int production;

  const TradeAgreementProductionLabel({required this.production, super.key});

  @override
  Widget build(BuildContext context) {
    TextStyle style = TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: production == 0 ? Colors.red : null);

    return Container(
      width: double.infinity,
      margin: EdgeInsets.only(top: SectorumApp.instance.standardPadding * 1.5),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text('PRODUCTION:', maxLines: 1, textAlign: TextAlign.center, style: style),
          SizedBox(
            width: double.infinity,
            child: FittedBox(
              fit: BoxFit.scaleDown,
              child: Text(StringUtil.formatQuantity(production), maxLines: 1, textAlign: TextAlign.center, style: style),
            ),
          ),
        ],
      ),
    );
  }
}

class PlanetDisplayWidget extends StatefulWidget {
  @override
  State<PlanetDisplayWidget> createState() => _PlanetDisplayWidgetState();
}

class _PlanetDisplayWidgetState extends State<PlanetDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Planet planet = Planet();
  bool firstLoad = true;
  bool orbitting = true;

  Map<String, String> displaySubMenuNameMap = {};
  bool movingAllMode = true;
  bool dragInProgress = false;
  String dragOver = '';

  Sector planetSector = Sector();

  String invSelectItemHoveredOver = '';

  bool transferringInProgress = false;
  bool transferRightInProgress = true; // your ship to enemy ship

  String formatQuantity(num value) => StringUtil.formatQuantity(value);

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      displaySubMenuNameMap['surfaceships'] = 'Ships On Surface';
      planetSector = game.displayArgs['usesectoroverride'] != null ? game.displayArgs['sectoroverride']! : game.currentSector;

      Planet? p = planetSector.getPlanetByID(game.displayArgs['planetid']!);

      if (p != null) {
        planet = p;
      } else {
        app.game.display = 'sector';
        app.game.displayArgs.clear();

        Future.delayed(Duration(milliseconds: 150), () {
          // we can't trigger rebuilds during didchangedependencies, so we delay it
          app.notifier.rebuildGameScreenBottom();
        });
      }

      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });

      firstLoad = false;
    }

    if (game.player.currentShip.currentPlanetID == planet.planetID) {
      orbitting = false;
    }
  }

  Widget getLeftColumnLabel(String label, [bool header = false]) {
    return Container(
      width: app.portraitDisplay ? app.displayWidth * .3 : app.displayWidth * .225,
      child: Text(
        label,
        textAlign: TextAlign.left,
        style: app.portraitDisplay ? (header ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL) : (header ? TextStyles.DISPLAY_TEXT_XSMALL : TextStyles.DISPLAY_TEXT_XXSMALL),
      ),
    );
  }

  Widget getLeftBorderTableCell(String text, [bool header = false]) {
    Color borderColor = Colors.white54;

    BoxDecoration leftBorderDecoration = BoxDecoration(
      border: Border(left: BorderSide(width: 1.0, color: borderColor)),
    );

    return Container(
      decoration: leftBorderDecoration,
      width: app.displayWidth * .1,
      padding: EdgeInsets.all(2),
      child: Text(
        text,
        textAlign: TextAlign.right,
        style: app.portraitDisplay ? (header ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL) : (header ? TextStyles.DISPLAY_TEXT_XSMALL : TextStyles.DISPLAY_TEXT_XXSMALL),
      ),
    );
  }

  Widget getTerraStatsWidget() {
    Color borderColor = Colors.white54;

    BoxDecoration bottomBorderDecoration = BoxDecoration(
      border: Border(bottom: BorderSide(width: 1.0, color: borderColor)),
    );

    return Column(
      children: [
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('COLONISTS ON PLANET:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.totalColonists)),
            ],
          ),
        ),
      ],
    );
  }

  Widget getPlanetStatsTableWidget() {
    PlanetClass planetClass = planet.planetClass;

    Color borderColor = Colors.white54;

    BoxDecoration bottomBorderDecoration = BoxDecoration(
      border: Border(bottom: BorderSide(width: 1.0, color: borderColor)),
    );

    return Column(
      children: [
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('CLASS ' + planet.planetClassKey.toUpperCase() + ' (' + planet.planetClass.className.toUpperCase() + ')', true),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell('FUEL', true),
              getLeftBorderTableCell('ORGANICS', true),
              getLeftBorderTableCell('EQUIPMENT', true),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('COLONISTS NEEDED TO PRODUCE 1:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planetClass.colonistsNeededForFuel)),
              getLeftBorderTableCell(formatQuantity(planetClass.colonistsNeededForOrganics)),
              getLeftBorderTableCell(formatQuantity(planetClass.colonistsNeededForEquipment)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('MAX COLONISTS:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planetClass.maxColonistsForFuel)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxColonistsForOrganics)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxColonistsForEquipment)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('MAX CAPACITY:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planetClass.maxFuel)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxOrganics)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxEquipment)),
            ],
          ),
        ),
        Container(
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('MAX PRODUCTION:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planetClass.maxFuelProduction)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxOrganicsProduction)),
              getLeftBorderTableCell(formatQuantity(planetClass.maxEquipmentProduction)),
            ],
          ),
        ),
      ],
    );
  }

  Widget getCurrentProductionTableWidget() {
    Color borderColor = Colors.white54;

    BoxDecoration bottomBorderDecoration = BoxDecoration(
      border: Border(bottom: BorderSide(width: 1.0, color: borderColor)),
    );

    return Column(
      children: [
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel(planet.planetName.toUpperCase(), true),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell('FUEL', true),
              getLeftBorderTableCell('ORGANICS', true),
              getLeftBorderTableCell('EQUIPMENT', true),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('COLONISTS ON PRODUCTION:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.colonistsOnFuel)),
              getLeftBorderTableCell(formatQuantity(planet.colonistsOnOrganics)),
              getLeftBorderTableCell(formatQuantity(planet.colonistsOnEquipment)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('DAILY GOODS PRODUCTION:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.fuelProduction)),
              getLeftBorderTableCell(formatQuantity(planet.organicsProduction)),
              getLeftBorderTableCell(formatQuantity(planet.equipmentProduction)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('GOODS ON PLANET:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.fuel)),
              getLeftBorderTableCell(formatQuantity(planet.organics)),
              getLeftBorderTableCell(formatQuantity(planet.equipment)),
            ],
          ),
        ),
      ],
    );
  }

  Widget getFighterProductionTable() {
    PlanetClass planetClass = planet.planetClass;

    Color borderColor = Colors.white54;

    BoxDecoration bottomBorderDecoration = BoxDecoration(
      border: Border(bottom: BorderSide(width: 1.0, color: borderColor)),
    );

    return Column(
      children: [
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('', true),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell('#', true),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('FIG FACTOR:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.planetClass.fuelToMakeFighter)),
              getLeftBorderTableCell(formatQuantity(planet.planetClass.organicsToMakeFighter)),
              getLeftBorderTableCell(formatQuantity(planet.planetClass.equipmentToMakeFighter)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('FIGHTER CONTRIBUTION' + (planet.citadelLevel < 2 ? ' (REQ L2 CITADEL):' : ':')),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(planet.citadelLevel < 2 ? '0' : formatQuantity(planet.fighterProductionFromFuel)),
              getLeftBorderTableCell(planet.citadelLevel < 2 ? '0' : formatQuantity(planet.fighterProductionFromOrganics)),
              getLeftBorderTableCell(planet.citadelLevel < 2 ? '0' : formatQuantity(planet.fighterProductionFromEquipment)),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('TOTAL FIGHTER PRODUCTION' + (planet.citadelLevel < 2 ? ' (REQ L2 CITADEL):' : ':')),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(planet.citadelLevel < 2 ? '0' : (formatQuantity(planet.fighterProductionTotal) + '/' + formatQuantity(planetClass.maxFighterProduction))),
            ],
          ),
        ),
        Container(
          decoration: bottomBorderDecoration,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              getLeftColumnLabel('CURRENT FIGHTERS:'),
              Expanded(child: SizedBox()),
              getLeftBorderTableCell(formatQuantity(planet.fighters)),
            ],
          ),
        ),
      ],
    );
  }

  Future managePlanetClaim() async {
    app.showCustomWidgetDialog(ManageClaimWidget(planet), app.portraitDisplay ? app.stageContentWidth * .95 : app.stageContentWidth * .8, app.stageContentHeight * .8);
  }

  Widget getPlanetMainMenu() {
    double mainMenuTileRatioSize = .85;

    bool managingPlanet = game.displayArgs.containsKey('managingplanet');

    return Container(
      width: app.displayWidth,
      height: app.displayHeight * .75,
      alignment: Alignment.center,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: planet.sectorNumber == 1
            ? [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                  children: [
                    getPlanetMainMenuTile('Manage Colonists', 'colonists', false, mainMenuTileRatioSize),
                    getPlanetMainMenuTile('Planet Stats', 'planetstats', false, mainMenuTileRatioSize),
                    getPlanetMainMenuTile('Take Off', 'launchship', false, mainMenuTileRatioSize),
                  ],
                ),
              ]
            : ((planet.owningPlayerID > 0 && game.player.playerID == planet.owningPlayerID) || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID))
                ? [
                    // you or your corp owns the planet
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                      children: [
                        if (planet.owningPlayerID == game.player.playerID || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID)) getPlanetMainMenuTile('Manage Claim', 'claimplanet', false, mainMenuTileRatioSize, 1.0, '', '', managePlanetClaim),
                        getPlanetMainMenuTile('Manage Colonists', 'colonists', false, mainMenuTileRatioSize),
                        getPlanetMainMenuTile('Manage Goods', 'goods', false, mainMenuTileRatioSize),
                        getPlanetMainMenuTile('Manage Inventory' + (planet.citadelLevel >= 1 ? '' : '\n(NOT L1)'), 'manageplanetinventory', planet.citadelLevel < 1, mainMenuTileRatioSize),
                        getPlanetMainMenuTile('Manage Defenses' + (planet.citadelLevel >= 2 ? '' : '\n(NOT LV2)'), 'defenses', planet.citadelLevel < 2, mainMenuTileRatioSize),
                      ],
                    ),
                    SizedBox(height: app.standardPadding),
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                      children: [
                        getPlanetMainMenuTile(planet.citadelLevel > 0 ? 'Enter Citadel' : 'Build Citadel', 'citadel', false, mainMenuTileRatioSize, 1.0, '', '', () {
                          game.actionInProgress = true;

                          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                            app.galaxyManager.enterCitadel(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, (result) {
                              game.actionInProgress = false;

                              if (result == ProtocolCodes.SUCCESS) {
                                game.displaySubMode = 'citadel';
                                game.citadelsWithAccessGrantedThisSession.add(planet.planetID);
                                app.showFlushbarMessage('ACCESS GRANTED');
                              } else {
                                app.showFlushbarMessage('UNABLE TO ENTER CITADEL');
                              }

                              app.clearBanner();
                            });
                          });

                          app.showBanner('ENTERING CITADEL...');
                        }),
                        getPlanetMainMenuTile('Trade Agreement' + (planetSector.port != null ? '' : '\n(NO PORT)'), 'tradeagreement', planetSector.port == null, mainMenuTileRatioSize),
                        getPlanetMainMenuTile('Planet Stats', 'planetstats', false, mainMenuTileRatioSize),
                        if (!managingPlanet) getPlanetMainMenuTile('Take Off', 'launchship', false, mainMenuTileRatioSize),
                        getPlanetMainMenuTile('Planet Stats', 'planetstats', true, mainMenuTileRatioSize, 0),
                      ],
                    ),
                  ]
                    : [
                        SizedBox(height: app.standardPadding),
                        SizedBox(height: app.standardPadding),
                        SizedBox(height: app.standardPadding),
                        // you don't own the planet, and your corp doesn't own the planet
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                          children: [
                            if (!planetSector.isImperialSpace && !planetSector.safeZone && !planet.npc)
                              getPlanetMainMenuTile(
                                  'Claim Planet',
                                  'claimplanet',
                                  isPveProtectedPlanet(planet),
                                  1.0,
                                  1.0,
                                  '',
                                  '',
                                  managePlanetClaim,
                                  'This action is disabled in PvE.'),
                            getPlanetMainMenuTile('Planet Stats', 'planetstats', false),
                            if (!managingPlanet) getPlanetMainMenuTile('Take Off', 'launchship', false),
                          ],
                        ),
                      ],
      ),
    );
  }

  bool isPveProtectedPlanet(Planet planet) {
    if (game.galaxy.pvpEnabled || planet.owningPlayerID == 0 || planet.owningPlayerID == game.player.playerID) {
      return false;
    }

    if (planet.owningCorporationID > 0 && planet.owningCorporationID == game.player.corporationID) {
      return false;
    }

    return !planet.owningPlayerName.startsWith('Alien (');
  }

  Widget getPlanetMainMenuTile(String name, String key, bool disabled, [double tileSizeRatio = 1.0, double opacity = 1.0, String topRightLabel = '', String bottomRightLabel = '', Function? clickFn, String disabledClickMsg = '']) {
    displaySubMenuNameMap[key] = name;

    if (disabled && opacity != 0.0) {
      opacity = .5;
    }

    Color bottomRightLabelColor = Colors.white;

    // BREAKING RULES HERE
    if (key == 'tractorbeam') {
      if (planet.fuel >= 500) {
        bottomRightLabelColor = Colors.green;
      } else {
        bottomRightLabelColor = Colors.orange;
      }
    }

    return MouseRegion(
      cursor: disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          if (game.actionInProgress || disabled) {
            if (disabled && disabledClickMsg.isNotEmpty) {
              app.showFlushbarMessage(disabledClickMsg);
            }
            return;
          }

          if (clickFn != null) {
            clickFn();
          } else if (key == 'launchship') {
            game.attemptLaunch(true);
          } else {
            game.displaySubMode = key;
            app.notifier.rebuildGameScreen();
          }
        },
        child: Opacity(
          opacity: opacity,
          child: Container(
            width: (app.displayHeight * .4 * tileSizeRatio) * (app.portraitDisplay ? .55 : 1),
            height: app.displayHeight * .375 * tileSizeRatio * (app.portraitDisplay ? .6 : 1),
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                SizedBox(
                  width: app.displayHeight * .275 * tileSizeRatio * (app.portraitDisplay ? .6 : 1),
                  height: app.displayHeight * .275 * tileSizeRatio * (app.portraitDisplay ? .6 : 1),
                  child: Stack(
                    children: [
                      Image.asset('assets/images/' + key + '.png', fit: BoxFit.fill),
                      if (topRightLabel.isNotEmpty)
                        Positioned(
                          top: 0,
                          right: 2,
                          width: app.displayHeight * .275 * tileSizeRatio * .3 * (app.portraitDisplay ? .6 : 1),
                          height: app.displayHeight * .275 * tileSizeRatio * .3 * (app.portraitDisplay ? .6 : 1),
                          child: Container(
                            width: app.displayHeight * .275 * tileSizeRatio * .3 * (app.portraitDisplay ? .6 : 1),
                            height: app.displayHeight * .275 * tileSizeRatio * .3 * (app.portraitDisplay ? .6 : 1),
                            alignment: Alignment.topRight,
                            padding: EdgeInsets.all(2),
                            child: Text(topRightLabel, textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(backgroundColor: Colors.black54)),
                          ),
                        ),
                      if (bottomRightLabel.isNotEmpty)
                        Positioned(
                          bottom: 2,
                          right: 3,
                          width: app.displayHeight * .275 * tileSizeRatio * (app.portraitDisplay ? .6 : 1),
                          height: app.displayHeight * .275 * tileSizeRatio * .5 * (app.portraitDisplay ? .6 : 1),
                          child: Container(
                            width: app.displayHeight * .275 * tileSizeRatio * (app.portraitDisplay ? .6 : 1),
                            height: app.displayHeight * .275 * tileSizeRatio * .5 * (app.portraitDisplay ? .6 : 1),
                            alignment: Alignment.bottomRight,
                            padding: EdgeInsets.all(2),
                            child: Text(bottomRightLabel, textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(backgroundColor: Colors.black54, color: bottomRightLabelColor)),
                          ),
                        ),
                    ],
                  ),
                ),
                Text(
                  name,
                  textAlign: TextAlign.center,
                  style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontSize: TextStyles.MEDIUM_FONT_SIZE * tileSizeRatio) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontSize: TextStyles.SMALL_FONT_SIZE * tileSizeRatio),
                )
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget? getInventorySelectWidget(String key, String name, String img, int count, int otherShipCount, int otherShipMaxCount, bool shipSourceMode, Inventory? inv) {
    if (count == 0) {
      return null;
    }

    double shipContactWidth = app.stageContentWidth * .9;

    double imgSize = app.portraitDisplay ? shipContactWidth * .08 : shipContactWidth * .04;

    if (img == '') {
      if (inv != null) {
        img = inv.image;
      } else {
        img = 'assets/images/' + key.toLowerCase() + '.png';
      }
    }

    if (key.toLowerCase().contains('crew') && inv != null) {
      List<String> sarr = inv.itemDetails.split('|');
      if (sarr.length > 2 && sarr[2].isNotEmpty) {
        String race = sarr[2];
        String imagePath = "assets/images/aliens/" + race + "_portrait.png";
        img = imagePath;
      } else {
        img = 'assets/images/' + key.toLowerCase() + '.png';
      }
    }

    if (key.startsWith('tradegood')) {
      String alien = key.replaceAll('tradegood', '');
      AlienClass alienClass = game.alienClasses[alien]!;

      name = alienClass.artifactName + ' (' + alienClass.alienClassName + ')';
    }

    bool otherShipCanHaveItem = shipSourceMode ? true : game.player.currentShip.shipClass.isShipClassAllowedToHaveItem(key) && (otherShipMaxCount == 0 || otherShipCount < otherShipMaxCount);
    bool isNewAccount = game.player.experience < game.galaxy.getIntProperty('newAccountExperienceLevel') && !Settings.debugMode;

    int sourceOwningPlayerID = game.activePlayerID;
    int sourceID = shipSourceMode ? game.player.currentShip.shipID : planet.planetID;
    int otherShipID = shipSourceMode ? planet.planetID : game.player.currentShip.shipID;

    return Container(
      color: invSelectItemHoveredOver == (key + '_' + sourceID.toString()) && !isNewAccount ? Colors.black38 : Colors.transparent,
      child: MouseRegion(
        cursor: sourceOwningPlayerID == game.activePlayerID && otherShipCanHaveItem && !isNewAccount ? SystemMouseCursors.click : SystemMouseCursors.basic,
        onEnter: (event) {
          if (sourceOwningPlayerID == game.activePlayerID && otherShipCanHaveItem && invSelectItemHoveredOver != (key + '_' + sourceID.toString())) {
            invSelectItemHoveredOver = key + '_' + sourceID.toString();
            setState(() {});
          }
        },
        onExit: (event) {
          invSelectItemHoveredOver = '';
          setState(() {});
        },
        child: GestureDetector(
          onTapDown: (_) {
            if (!otherShipCanHaveItem) {
              app.showFlushbarMessage('SHIP IS NOT ALLOWED TO HAVE THIS ITEM');
            } else if (otherShipMaxCount > 0 && otherShipCount >= otherShipMaxCount) {
              app.showFlushbarMessage('SHIP CANNOT HAVE ANY MORE OF THIS ITEM');
            }
          },
          child: Draggable(
            maxSimultaneousDrags: sourceOwningPlayerID == game.activePlayerID && otherShipCanHaveItem && !isNewAccount ? 1 : 0,
            data: sourceID.toString() + '_' + key + '_' + name + '_' + count.toString() + '_' + (inv?.inventoryID ?? 0).toString(),
            onDragStarted: () {
              app.dismissActiveFlushbar();
              if (game.actionInProgress) {
                return;
              }

              dragInProgress = true;
              dragOver = '';
              setState(() {});
            },
            onDragEnd: (details) {
              if (game.actionInProgress) {
                return;
              }

              dragInProgress = false;
              dragOver = '';
              setState(() {});
            },
            feedback: Material(
              color: Colors.transparent,
              child: Container(
                width: imgSize,
                height: imgSize,
                decoration: BoxDecoration(
                  border: Border.all(width: 1.0, color: key.contains('tradegood') || key.contains('artifact') || key.toLowerCase().contains('crew') ? Colors.white : Colors.transparent),
                ),
                child: Image.asset(img, fit: BoxFit.fill),
              ),
            ),
            dragAnchorStrategy: pointerDragAnchorStrategy,
            childWhenDragging: Opacity(
              opacity: .5,
              child: Container(
                padding: EdgeInsets.symmetric(vertical: app.standardPadding * 0.5, horizontal: app.standardPadding),
                decoration: BoxDecoration(
                  border: Border(bottom: BorderSide(color: Colors.white12, width: 0.5)),
                ),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Container(
                      width: imgSize,
                      height: imgSize,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: key.contains('tradegood') || key.contains('artifact') || key.toLowerCase().contains('crew') ? Colors.white : Colors.transparent),
                      ),
                      child: Image.asset(img, fit: BoxFit.fill),
                    ),
                    SizedBox(width: app.standardPadding * 1.5),
                    Expanded(
                      child: Text(
                        name.toUpperCase(),
                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                    SizedBox(width: app.standardPadding),
                    Text(
                      'COUNT: ${formatQuantity(count)}',
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ],
                ),
              ),
            ),
            child: Container(
              padding: EdgeInsets.symmetric(vertical: app.standardPadding * 0.5, horizontal: app.standardPadding),
              decoration: BoxDecoration(
                border: Border(bottom: BorderSide(color: Colors.white12, width: 0.5)),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Container(
                    width: imgSize,
                    height: imgSize,
                    decoration: BoxDecoration(
                      border: Border.all(color: key.contains('tradegood') || key.contains('artifact') || key.toLowerCase().contains('crew') ? Colors.white : Colors.transparent, width: 1.0),
                    ),
                    child: Image.asset(img, fit: BoxFit.fill),
                  ),
                  SizedBox(width: app.standardPadding * 1.5),
                  Expanded(
                    child: Text(
                      name.toUpperCase(),
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  SizedBox(width: app.standardPadding),
                  Text(
                    'COUNT: ${formatQuantity(count)}',
                    style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget getShipToPlanetInventoryWidget(bool shipSourceMode) {
    double padding = app.standardPadding * 5;

    double colSize = app.displayWidth * .45;

    double mainContentHeight = app.displayHeight * .48;

    if (app.portraitDisplay) {
      mainContentHeight *= .9;
    }

    List<String> transferrableItems =
        'credit,fuel,organics,equipment,hold,fighter,shield,colonist,tradegood,artifact,crew,itemSubspaceProbeMini,itemSubspaceProbeCarbon,itemSubspaceProbeNitro,itemSubspaceProbeBlade,itemBloomMissile,itemSentryMine,itemMarkerBeacon,itemRedMatterDevice,itemPhotonMissile,itemCloakingDevice,itemMineDisruptor,itemBumperStickerSol'
            .split(',');

    List<Inventory> sourceInventory = List<Inventory>.from(shipSourceMode ? game.player.currentShip.inventory : planet.inventory);
    sourceInventory.sort((a, b) => a.formattedName.compareTo(b.formattedName));

    List<Widget?> invSelectWidgets = [
      for (Inventory inv in sourceInventory)
        if (transferrableItems.contains(inv.itemKey) || transferrableItems.where((ti) => inv.itemKey.toLowerCase().startsWith(ti.toLowerCase())).isNotEmpty)
          getInventorySelectWidget(
              inv.itemKey, inv.formattedName.toUpperCase(), '', inv.count, shipSourceMode ? planet.getInventoryCount(inv.itemKey) : game.player.currentShip.getInventoryCount(inv.itemKey), shipSourceMode ? 0 : game.player.currentShip.shipClass.getInventoryItemMax(inv.itemKey), shipSourceMode, inv),
    ];

    invSelectWidgets.removeWhere((isw) => isw == null);


    int sourceID = shipSourceMode ? game.player.currentShip.shipID : planet.planetID;

    return DragTarget(onWillAccept: (data) {
      if (game.actionInProgress || data.toString().startsWith(sourceID.toString())) {
        return false;
      }

      bool itemIsTransferrable = transferrableItems.contains(data.toString().split('_')[1]) || data.toString().split('_')[1].contains('tradegood') || data.toString().split('_')[1].toLowerCase().contains('crew') || data.toString().split('_')[1].startsWith('artifact');

      if (!itemIsTransferrable) {
        return false;
      }

      return true;
    }, onAccept: (data) {
      if (game.actionInProgress || data.toString().startsWith(sourceID.toString())) {
        return;
      }

      bool itemIsTransferrable = transferrableItems.contains(data.toString().split('_')[1]) || data.toString().split('_')[1].contains('tradegood') || data.toString().split('_')[1].toLowerCase().contains('crew') || data.toString().split('_')[1].startsWith('artifact');

      if (!itemIsTransferrable) {
        return;
      }

      if (movingAllMode || int.parse(data.toString().split('_')[3]) == 1) {
        transferInventory(data.toString().split('_')[1], data.toString().split('_')[2], int.parse(data.toString().split('_')[3]), !shipSourceMode, data.toString().split('_').length > 4 ? int.parse(data.toString().split('_')[4]) : 0);
      } else {
        app.showCalculatorEntryDialog('AMOUNT TO TRANSFER:', '', true, data.toString().split('_')[3].length, int.parse(data.toString().split('_')[3]), (btn, val) {
          if (btn == 'DONE') {
            if (int.parse(val) > 0) {
              transferInventory(data.toString().split('_')[1], data.toString().split('_')[2], int.parse(val), !shipSourceMode, data.toString().split('_').length > 4 ? int.parse(data.toString().split('_')[4]) : 0);
            }
          }
        }, true);
      }
    }, onMove: (details) {
      if (!details.data.toString().startsWith(sourceID.toString()) && dragOver != sourceID.toString()) {
        dragOver = sourceID.toString();
        setState(() {});
      }
    }, onLeave: (data) {
      if (!data.toString().startsWith(sourceID.toString())) {
        dragOver = '';
        setState(() {});
      }
    }, builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
      return Container(
        width: app.portraitDisplay ? colSize : colSize,
        height: mainContentHeight,
        decoration: BoxDecoration(
          color: dragOver == sourceID.toString() ? Colors.black87 : Colors.black54,
          border: Border.all(width: 1.0, color: Colors.white, strokeAlign: BorderSide.strokeAlignOutside),
        ),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: colSize,
              height: mainContentHeight * .9,
              child: SingleChildScrollView(
                child: Container(
                  width: colSize - (padding * 2),
                  padding: EdgeInsets.all(5),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      for (Widget? widget in invSelectWidgets)
                        if (widget != null) widget,
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      );
    });
  }

  Widget getManagePlanetInventoryMainWidget() {
    bool managingPlanet = game.displayArgs.containsKey('managingplanet') && game.player.currentShip.currentPlanetID != planet.planetID;

    double colSize = app.displayWidth * .45;
    double colSpacing = 5;

    return Row(
      mainAxisAlignment: MainAxisAlignment.center,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: (colSize * 2) + (colSpacing),
          alignment: Alignment.topCenter,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: managingPlanet ? MainAxisAlignment.center : MainAxisAlignment.start,
                children: [
                  if (!managingPlanet)
                    Container(
                      padding: EdgeInsets.all(0),
                      margin: EdgeInsets.all(0),
                      alignment: Alignment.topCenter,
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.start,
                        mainAxisSize: MainAxisSize.max,
                        children: [
                          Container(
                            color: Colors.blue.withOpacity(.5),
                            width: colSize,
                            child: Text('SHIP', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                          ),
                          SizedBox(height: app.standardPadding),
                          Container(
                            width: colSize,
                            child: Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                getShipToPlanetInventoryWidget(true),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  if (!managingPlanet) SizedBox(width: colSpacing),
                  Container(
                    padding: EdgeInsets.all(0),
                    margin: EdgeInsets.all(0),
                    alignment: Alignment.topCenter,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      mainAxisSize: MainAxisSize.max,
                      children: [
                        Container(
                          color: Colors.blue.withOpacity(.5),
                          width: colSize,
                          child: Text('PLANET', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                        ),
                        SizedBox(height: app.standardPadding),
                        Container(
                          width: colSize,
                          child: Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              getShipToPlanetInventoryWidget(false),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
              SizedBox(height: app.standardPadding),
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  AppButtonWidget(
                    movingAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    clickFn: () {
                      if (game.actionInProgress) {
                        return;
                      }

                      movingAllMode = !movingAllMode;
                      setState(() {});
                    },
                  ),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }

  Future transferInventory(String itemKey, String name, int amountToTransfer, bool shipSourceMode, int sourceInventoryID) async {
    if (!shipSourceMode) {
      // the planet can have anything; but ships have more limits
      if (!game.player.currentShip.shipClass.isShipClassAllowedToHaveItem(itemKey)) {
        app.showFlushbarMessage('SHIP CANNOT HAVE THIS ITEM');
        return;
      }

      int shipMax = game.player.currentShip.shipClass.getInventoryItemMax(itemKey);

      if (shipMax > 0 && (game.player.currentShip.getInventoryCount(itemKey) + amountToTransfer) > shipMax) {
        app.showFlushbarMessage('SHIP MAXIMUM CAPACITY FOR THIS ITEM REACHED OR EXCEEDED');
        return;
      }
    }

    game.actionInProgress = true;
    transferringInProgress = true;
    transferRightInProgress = shipSourceMode;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.transferInventoryBetweenShipAndPlanet(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, planet.planetID, itemKey, amountToTransfer, shipSourceMode, sourceInventoryID, (result) {
        game.actionInProgress = false;
        transferringInProgress = false;

        if (result != ProtocolCodes.FAILURE && int.tryParse(result) != null) {
          if (itemKey.startsWith("item") || itemKey.startsWith('tradegood') || itemKey.toLowerCase().startsWith('crew') || itemKey.startsWith('artifact')) {
            Inventory fromInv = sourceInventoryID > 0 ? (shipSourceMode ? game.player.currentShip.getInventoryItemByID(sourceInventoryID) : planet.getInventoryItemByID(sourceInventoryID)) : (shipSourceMode ? game.player.currentShip.getInventoryItem(itemKey) : planet.getInventoryItem(itemKey));
            String itemDetails = fromInv.itemDetails;
            fromInv.count -= amountToTransfer;
            if (fromInv.count == 0) {
              if (shipSourceMode) {
                game.player.currentShip.removeInventory(fromInv.inventoryID);
              } else {
                planet.removeInventory(fromInv.inventoryID);
              }
            }

            Inventory toInv = Inventory();
            if (!itemKey.toLowerCase().startsWith('crew')) {
              toInv = shipSourceMode ? planet.getInventoryItem(itemKey) : game.player.currentShip.getInventoryItem(itemKey, false);
            }
            if (toInv.isValid) {
              // we had one of these on the toship
              toInv.count += amountToTransfer;
            } else {
              toInv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, shipSourceMode ? 0 : game.player.currentShipID, shipSourceMode ? planet.planetID : 0, 0, game.activePlayerID);
              toInv.inventoryID = int.parse(result);
              toInv.count = amountToTransfer;
              toInv.itemDetails = itemDetails;

              if (shipSourceMode) {
                planet.inventory.add(toInv);
              } else {
                game.player.currentShip.inventory.add(toInv);
              }
            }
          }
        } else {
          app.showFlushbarMessage('UNABLE TO TRANSFER INVENTORY');
        }

        game.syncCurrentShipToSector();
        setState(() {});
        app.notifier.rebuildAll();
        app.clearBanner();
      });
    });

    app.showBanner('TRANSFERRING...');
  }

  Widget getMoveColonistsMainWidget() {
    bool managingPlanet = game.displayArgs.containsKey('managingplanet') && game.player.currentShip.currentPlanetID != planet.planetID;

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (!managingPlanet)
              Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Container(
                    color: Colors.blue.withOpacity(.5),
                    width: app.displayWidth * .25,
                    child: Text('SHIP', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                  ),
                  SizedBox(height: app.standardPadding),
                  getMoveColonistsLocationWidget('ship', 'assets/images/shiponplanet.png'),
                ],
              ),
            if (!managingPlanet)
              Container(
                width: 1,
                height: app.displayHeight * .6,
                color: Colors.blue.withOpacity(.5),
                margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
              ),
            Column(
              mainAxisAlignment: MainAxisAlignment.start,
              children: [
                Container(
                  color: Colors.blue.withOpacity(.5),
                  width: app.displayWidth * .6,
                  child: Text('PLANET', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                SizedBox(height: app.standardPadding),
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: planet.sectorNumber == 1
                      ? [
                          getMoveColonistsLocationWidget('unassigned', 'assets/images/unassignedonplanet.png'),
                        ]
                      : [
                          getMoveColonistsLocationWidget('fuel', 'assets/images/fuelonplanet.png'),
                          getMoveColonistsLocationWidget('organics', 'assets/images/organicsonplanet.png'),
                          getMoveColonistsLocationWidget('equipment', 'assets/images/equipmentonplanet.png'),
                          getMoveColonistsLocationWidget('unassigned', 'assets/images/unassignedonplanet.png'),
                        ],
                ),
              ],
            ),
          ],
        ),
        SizedBox(height: app.portraitDisplay ? app.standardPadding * 10 : app.standardPadding * 3),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            AppButtonWidget(
              movingAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
              width: app.standardButtonWidth,
              height: app.standardButtonHeight,
              clickFn: () {
                if (game.actionInProgress) {
                  return;
                }

                movingAllMode = !movingAllMode;
                setState(() {});
              },
            ),
          ],
        ),
      ],
    );
  }

  Widget getMoveColonistsLocationWidget(String location, String img) {
    double imgSize = app.portraitDisplay ? app.displayWidth * .10 : app.displayWidth * .05;

    int currentColonists = 0;
    int maxColonists = 0;
    int neededToProduce = 0;
    int production = 0;
    int maxProduction = 0;

    if (location == 'ship') {
      currentColonists = game.player.currentShip.colonistHolds;
      maxColonists = currentColonists + game.player.currentShip.emptyHolds;
    } else if (location == 'fuel') {
      currentColonists = planet.colonistsOnFuel;
      maxColonists = planet.planetClass.maxColonistsForFuel;
      neededToProduce = planet.planetClass.colonistsNeededForFuel;
      maxProduction = planet.planetClass.maxFuelProduction;
      production = planet.planetClass.colonistsNeededForFuel > 0 ? (planet.colonistsOnFuel / planet.planetClass.colonistsNeededForFuel).floor() : 0;
    } else if (location == 'organics') {
      currentColonists = planet.colonistsOnOrganics;
      maxColonists = planet.planetClass.maxColonistsForOrganics;
      neededToProduce = planet.planetClass.colonistsNeededForOrganics;
      maxProduction = planet.planetClass.maxOrganicsProduction;
      production = planet.planetClass.colonistsNeededForOrganics > 0 ? (planet.colonistsOnOrganics / planet.planetClass.colonistsNeededForOrganics).floor() : 0;
    } else if (location == 'equipment') {
      currentColonists = planet.colonistsOnEquipment;
      maxColonists = planet.planetClass.maxColonistsForEquipment;
      neededToProduce = planet.planetClass.colonistsNeededForEquipment;
      maxProduction = planet.planetClass.maxEquipmentProduction;
      production = planet.planetClass.colonistsNeededForEquipment > 0 ? (planet.colonistsOnEquipment / planet.planetClass.colonistsNeededForEquipment).floor() : 0;
    } else if (location == 'unassigned') {
      currentColonists = planet.unassignedColonists;
      maxColonists = max(0, planet.planetClass.maxColonists - planet.colonistsOnFuel - planet.colonistsOnOrganics - planet.colonistsOnEquipment);
    }

    return Container(
      width: app.displayWidth * .15,
      child: DragTarget(
        onWillAccept: (data) {
          if (game.actionInProgress) {
            return false;
          }

          if (location != data && currentColonists < maxColonists && !game.actionInProgress) {
            return true;
          } else {
            return false;
          }
        },
        onAccept: (data) {
          if (game.actionInProgress) {
            return;
          }

          if (location != data && currentColonists < maxColonists && !game.actionInProgress) {
            int numberAtSource = 0;

            if (data == 'ship') {
              numberAtSource = game.player.currentShip.colonistHolds;
            } else if (data == 'fuel') {
              numberAtSource = planet.colonistsOnFuel;
            } else if (data == 'organics') {
              numberAtSource = planet.colonistsOnOrganics;
            } else if (data == 'equipment') {
              numberAtSource = planet.colonistsOnEquipment;
            } else if (data == 'unassigned') {
              numberAtSource = planet.unassignedColonists;
            }

            if (movingAllMode) {
              moveColonistsConfirmed(data as String, location, numberAtSource);
            } else {
              moveColonists(data as String, location, numberAtSource);
            }
          }
        },
        onMove: (details) {
          if (dragOver != location && location != details.data) {
            if (currentColonists < maxColonists) {
              dragOver = location;
              setState(() {});
            }
          }
        },
        onLeave: (data) {
          dragOver = '';
          setState(() {});
        },
        builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
          return Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Text(
                location.toUpperCase(),
                textAlign: TextAlign.center,
                style: TextStyles.DISPLAY_TEXT_MEDIUM,
              ),
              SizedBox(height: app.standardPadding),
              Stack(
                clipBehavior: Clip.none,
                children: [
                  GestureDetector(
                    onTap: () {
                      game.showFlushbarMessage(context, 'MOVE ITEMS BY DRAGGING THEIR TILES.');
                    },
                    child: Draggable(
                      maxSimultaneousDrags: currentColonists > 0 && !game.actionInProgress ? 1 : 0,
                      data: location,
                      onDragStarted: () {
                        app.dismissActiveFlushbar();
                        if (game.actionInProgress) {
                          return;
                        }

                        dragInProgress = true;
                        dragOver = '';
                        setState(() {});
                      },
                      onDragEnd: (details) {
                        if (game.actionInProgress) {
                          return;
                        }

                        dragInProgress = false;
                        dragOver = '';
                        setState(() {});
                      },
                      feedback: Material(
                        color: Colors.transparent,
                        child: Container(
                          clipBehavior: Clip.none,
                          width: imgSize * .75,
                          height: imgSize * .75,
                          child: Stack(
                            clipBehavior: Clip.none,
                            children: [
                              Positioned(
                                left: -1 * imgSize * .75 * .5,
                                top: -1 * imgSize * .75 * .5,
                                child: SizedBox(
                                  width: imgSize * .75,
                                  height: imgSize * .75,
                                  child: Image.asset('assets/images/colonist.png', fit: BoxFit.fill),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                      child: MouseRegion(
                        cursor: currentColonists > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                        child: Container(
                          width: imgSize,
                          height: imgSize,
                          decoration: BoxDecoration(
                            border: Border.all(width: 2.0, color: dragInProgress && dragOver == location ? Colors.purple : Colors.transparent),
                          ),
                          child: Image.asset(img, fit: BoxFit.fill),
                        ),
                      ),
                      dragAnchorStrategy: pointerDragAnchorStrategy,
                      childWhenDragging: Opacity(
                        opacity: .5,
                        child: SizedBox(
                          width: imgSize,
                          height: imgSize,
                          child: Image.asset(img, fit: BoxFit.fill),
                        ),
                      ),
                    ),
                  ),
                ],
              ),
              SizedBox(height: app.standardPadding * 0.5),
              Text('CURRENT: ' + formatQuantity(currentColonists), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
              Text('MAX: ' + formatQuantity(maxColonists), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
              SizedBox(height: app.standardPadding * 0.5),
              if (location != 'ship' && location != 'unassigned') Text('NEEDED: ' + formatQuantity(neededToProduce), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
              if (location != 'ship' && location != 'unassigned') Text('PROD: ' + formatQuantity(production) + '/' + formatQuantity(maxProduction), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
            ],
          );
        },
      ),
    );
  }

  Future moveColonists(String from, String to, int numberAtSource) async {
    if (game.actionInProgress) {
      return;
    }

    app.showCalculatorEntryDialog('NUMBER OF COLONISTS:', '', true, numberAtSource.toString().length, numberAtSource, (btn, amt) {
      if (btn == 'DONE') {
        moveColonistsConfirmed(from, to, int.parse(amt));
      }
    });
  }

  Future moveColonistsConfirmed(String from, String to, int numberToMove) async {
    if (game.actionInProgress) {
      return;
    }

    if (numberToMove <= 0) {
      return;
    }

    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.moveColonistsOnPlanet(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, from, to, numberToMove, (result) {
        game.actionInProgress = false;

        if (result == 'NOROOM') {
          game.showFlushbarMessage(context, 'NOT ENOUGH ROOM TO MOVE COLONISTS.');
        } else if (result == 'NOSUPPLY') {
          game.showFlushbarMessage(context, 'NOT ENOUGH COLONISTS TO MOVE.');
        } else if (result == ProtocolCodes.INVALID_TRANSFER) {
          game.showFlushbarMessage(context, 'INVALID TRANSFER.');
        } else if (result != ProtocolCodes.FAILURE) {
          int numberMoved = int.parse(result); // note: this number may be different than originally requested if the player tried to transfer more than could be accepted (or more than they had in supply if using text entry mode)

          Ship ship = game.player.currentShip;

          if (from == 'ship') {
            ship.colonistHolds -= numberMoved;
          } else if (from == 'fuel') {
            planet.colonistsOnFuel -= numberMoved;
          } else if (from == 'organics') {
            planet.colonistsOnOrganics -= numberMoved;
          } else if (from == 'equipment') {
            planet.colonistsOnEquipment -= numberMoved;
          } else if (from == 'unassigned') {
            planet.unassignedColonists -= numberMoved;
          }

          if (to == 'ship') {
            ship.colonistHolds += numberMoved;
          } else if (to == 'fuel') {
            planet.colonistsOnFuel += numberMoved;
          } else if (to == 'organics') {
            planet.colonistsOnOrganics += numberMoved;
          } else if (to == 'equipment') {
            planet.colonistsOnEquipment += numberMoved;
          } else if (to == 'unassigned') {
            planet.unassignedColonists += numberMoved;
          }

          game.showFlushbarMessage(context, formatQuantity(numberMoved) + ' COLONISTS MOVED!');
        } else {
          game.showFlushbarMessage(context, 'INVALID TRANSFER.');
        }

        app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
      });
    });
    app.showBanner('MOVING COLONISTS...'); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  Widget getMoveGoodsMainWidget() {
    bool managingPlanet = game.displayArgs.containsKey('managingplanet') && game.player.currentShip.currentPlanetID != planet.planetID;

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (!managingPlanet)
              Column(
                mainAxisSize: MainAxisSize.max,
                children: [
                  Container(
                    color: Colors.blue.withOpacity(.5),
                    width: app.displayWidth * .475,
                    child: Text('SHIP', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                  ),
                  SizedBox(height: app.standardPadding),
                  Container(
                    width: app.displayWidth * .475,
                    child: Row(
                      children: [
                        getMoveGoodsLocationWidget('shipfuel', 'Fuel', 'assets/images/fuel.png'),
                        getMoveGoodsLocationWidget('shiporganics', 'Organics', 'assets/images/organics.png'),
                        getMoveGoodsLocationWidget('shipequipment', 'Equipment', 'assets/images/equipment.png'),
                      ],
                    ),
                  ),
                ],
              ),
            if (!managingPlanet)
              Container(
                width: 1,
                height: app.displayHeight * .6,
                color: Colors.blue.withOpacity(.5),
              ),
            Column(
              mainAxisSize: MainAxisSize.max,
              children: [
                Container(
                  color: Colors.blue.withOpacity(.5),
                  width: app.displayWidth * .475,
                  child: Text('PLANET', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                SizedBox(height: app.standardPadding),
                Container(
                  width: app.displayWidth * .475,
                  child: Row(
                    children: [
                      getMoveGoodsLocationWidget('planetfuel', 'Fuel', 'assets/images/fuelonplanet.png'),
                      getMoveGoodsLocationWidget('planetorganics', 'Organics', 'assets/images/organicsonplanet.png'),
                      getMoveGoodsLocationWidget('planetequipment', 'Equipment', 'assets/images/equipmentonplanet.png'),
                    ],
                  ),
                ),
              ],
            ),
          ],
        ),
        SizedBox(height: app.standardPadding * 3),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            AppButtonWidget(
              movingAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
              width: app.displayWidth * .2,
              height: app.displayWidth * .2 * .15,
              clickFn: () {
                if (game.actionInProgress) {
                  return;
                }

                movingAllMode = !movingAllMode;
                setState(() {});
              },
            ),
          ],
        ),
      ],
    );
  }

  Widget getMoveGoodsLocationWidget(String location, String label, String img, [String subText = '']) {
    double imgSize = app.portraitDisplay ? app.displayWidth * .10 : app.displayWidth * .05;

    int currentGoods = 0;
    int maxGoods = 0;

    String rscImg = '';

    if (location == 'shipfuel') {
      currentGoods = game.player.currentShip.fuelHolds;
      maxGoods = currentGoods + game.player.currentShip.emptyHolds;
      rscImg = 'assets/images/fuel.png';
    } else if (location == 'shiporganics') {
      currentGoods = game.player.currentShip.organicsHolds;
      maxGoods = currentGoods + game.player.currentShip.emptyHolds;
      rscImg = 'assets/images/organics.png';
    } else if (location == 'shipequipment') {
      currentGoods = game.player.currentShip.equipmentHolds;
      maxGoods = currentGoods + game.player.currentShip.emptyHolds;
      rscImg = 'assets/images/equipment.png';
    } else if (location == 'shipfighters') {
      currentGoods = game.player.currentShip.fighters;
      maxGoods = game.player.currentShip.shipClass.maxFighters;
      rscImg = 'assets/images/fighters.png';
    } else if (location == 'shipshields') {
      currentGoods = game.player.currentShip.shields;
      maxGoods = game.player.currentShip.shipClass.maxShields;
      rscImg = 'assets/images/shield.png';
    } else if (location == 'planetfuel') {
      currentGoods = planet.fuel;
      maxGoods = planet.planetClass.maxFuel;
      rscImg = 'assets/images/fuel.png';
    } else if (location == 'planetorganics') {
      rscImg = 'assets/images/organics.png';
      currentGoods = planet.organics;
      maxGoods = planet.planetClass.maxOrganics;
    } else if (location == 'planetequipment') {
      currentGoods = planet.equipment;
      maxGoods = planet.planetClass.maxEquipment;
      rscImg = 'assets/images/equipment.png';
    } else if (location == 'planetfighters') {
      currentGoods = planet.fighters;
      maxGoods = -1;
      rscImg = 'assets/images/fighters.png';
    } else if (location == 'planetshields') {
      currentGoods = planet.planetaryShields;
      maxGoods = -1;
      rscImg = 'assets/images/shield.png';
    }

    String locRscType = location.replaceAll('ship', '').replaceAll('planet', '');

    return Container(
      width: app.displayWidth * .15,
      height: app.displayHeight * .34,
      clipBehavior: Clip.none,
      child: DragTarget(
        onWillAccept: (data) {
          if (game.actionInProgress) {
            return false;
          }

          String dataRscType = (data as String).replaceAll('ship', '').replaceAll('planet', '');
          if (location != data && locRscType == dataRscType && (maxGoods == -1 || currentGoods < maxGoods) && !game.actionInProgress) {
            return true;
          } else {
            return false;
          }
        },
        onAccept: (data) {
          if (game.actionInProgress) {
            return;
          }

          String dataRscType = (data as String).replaceAll('ship', '').replaceAll('planet', '');

          if (location != data && locRscType == dataRscType && (maxGoods == -1 || currentGoods < maxGoods) && !game.actionInProgress) {
            int numberAtSource = 0;

            if (data == 'shipfuel') {
              numberAtSource = game.player.currentShip.fuelHolds;
            } else if (data == 'shiporganics') {
              numberAtSource = game.player.currentShip.organicsHolds;
            } else if (data == 'shipequipment') {
              numberAtSource = game.player.currentShip.equipmentHolds;
            } else if (data == 'shipfighters') {
              numberAtSource = game.player.currentShip.fighters;
            } else if (data == 'shipshields') {
              numberAtSource = game.player.currentShip.shields;
            } else if (data == 'planetfuel') {
              numberAtSource = planet.fuel;
            } else if (data == 'planetorganics') {
              numberAtSource = planet.organics;
            } else if (data == 'planetequipment') {
              numberAtSource = planet.equipment;
            } else if (data == 'planetfighters') {
              numberAtSource = planet.fighters;
            } else if (data == 'planetshields') {
              numberAtSource = planet.planetaryShields;
            }

            if (movingAllMode) {
              moveGoodsConfirmed(data as String, location, numberAtSource);
            } else {
              moveGoods(data as String, location, numberAtSource);
            }
          }
        },
        onMove: (details) {
          String dataRscType = (details.data as String).replaceAll('ship', '').replaceAll('planet', '');

          if (dragOver != location && locRscType == dataRscType && location != details.data) {
            if (maxGoods == -1 || currentGoods < maxGoods) {
              dragOver = location;
              setState(() {});
            }
          }
        },
        onLeave: (data) {
          dragOver = '';
          setState(() {});
        },
        builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
          Widget buildGoodsTile() {
            return Container(
              width: double.infinity,
              height: double.infinity,
              padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 0.5),
              decoration: BoxDecoration(
                border: Border.all(width: 2.0, color: dragInProgress && dragOver == location ? Colors.purple : Colors.transparent),
              ),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Text(
                    label.toUpperCase(),
                    textAlign: TextAlign.center,
                    style: TextStyles.DISPLAY_TEXT_MEDIUM,
                  ),
                  SizedBox(height: app.standardPadding),
                  SizedBox(
                    width: imgSize,
                    height: imgSize,
                    child: Image.asset(img, fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding * 0.5),
                  Text('CURRENT: ' + formatQuantity(currentGoods), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                  if (maxGoods >= 0) Text('MAX: ' + formatQuantity(maxGoods), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                  if (subText.isNotEmpty)
                    Container(
                      clipBehavior: Clip.none,
                      child: Stack(
                        clipBehavior: Clip.none,
                        children: [
                          Positioned(child: Text(subText, textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL)),
                        ],
                      ),
                    ),
                ],
              ),
            );
          }

          return Draggable(
            maxSimultaneousDrags: currentGoods > 0 && !game.actionInProgress ? 1 : 0,
            data: location,
            onDragStarted: () {
              app.dismissActiveFlushbar();
              if (game.actionInProgress) {
                return;
              }

              dragInProgress = true;
              dragOver = '';
              setState(() {});
            },
            onDragEnd: (details) {
              if (game.actionInProgress) {
                return;
              }

              dragInProgress = false;
              dragOver = '';
              setState(() {});
            },
            feedback: Material(
              color: Colors.transparent,
              child: Container(
                clipBehavior: Clip.none,
                width: imgSize * .75,
                height: imgSize * .75,
                child: Stack(
                  clipBehavior: Clip.none,
                  children: [
                    Positioned(
                      left: -1 * imgSize * .75 * .5,
                      top: -1 * imgSize * .75 * .5,
                      child: SizedBox(
                        width: imgSize * .75,
                        height: imgSize * .75,
                        child: Image.asset(rscImg, fit: BoxFit.fill),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            dragAnchorStrategy: pointerDragAnchorStrategy,
            childWhenDragging: Opacity(
              opacity: .5,
              child: buildGoodsTile(),
            ),
            child: GestureDetector(
              behavior: HitTestBehavior.opaque,
              onTap: () {
                game.showFlushbarMessage(context, 'MOVE ITEMS BY DRAGGING THEIR TILES.');
              },
              child: MouseRegion(
                cursor: currentGoods > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                child: buildGoodsTile(),
              ),
            ),
          );
        },
      ),
    );
  }

  Widget getTradeAgreementGoodsWidget(String good, bool sellingToPort, bool disabled, [String subtext = '']) {
    double imgSize = app.displayWidth * .065;

    Planet planet = planetSector.getPlanetByID(game.displayArgs['planetid']!)!;

    String label = '';
    String img = '';
    int pct = 0;
    int goodsProduction = 0;

    if (good == 'fuel') {
      label = 'FUEL';
      img = 'assets/images/fuel.png';
      pct = sellingToPort ? planet.fuelTradePct : planet.fuelBuyWeight;
      goodsProduction = planet.fuelProduction;
    } else if (good == 'organics') {
      label = 'ORGANICS';
      img = 'assets/images/organics.png';
      pct = sellingToPort ? planet.organicsTradePct : planet.organicsBuyWeight;
      goodsProduction = planet.organicsProduction;
    } else if (good == 'equipment') {
      label = 'EQUIPMENT';
      img = 'assets/images/equipment.png';
      pct = sellingToPort ? planet.equipmentTradePct : planet.equipmentBuyWeight;
      goodsProduction = planet.equipmentProduction;
    }

    return Container(
      width: app.displayWidth * .15,
      clipBehavior: Clip.none,
      child: Opacity(
        opacity: disabled ? .5 : 1.0,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            Text(
              label.toUpperCase(),
              textAlign: TextAlign.center,
              style: TextStyles.DISPLAY_TEXT_MEDIUM,
            ),
            SizedBox(height: app.standardPadding),
            Stack(
              clipBehavior: Clip.none,
              children: [
                GestureDetector(
                  onTap: () {
                    game.customWidgetOverlay = SetNumberWithSliderWidget(
                      title: label + (sellingToPort ? ' SELL %' : ' BUY WEIGHT'),
                      width: app.stageContentWidth * .65,
                      height: app.stageContentHeight * .5,
                      sliderMin: 0,
                      sliderMax: sellingToPort ? 100 : 1000,
                      startValue: pct,
                      sliderLabel: sellingToPort ? '% ' + label + ' TO SELL:' : label + ' PURCHASE WEIGHT:',
                      img: img,
                      callbackFn: (btn, cnt, cnt2, cnt3) {
                        if (good == 'fuel') {
                          if (sellingToPort) {
                            planet.fuelTradePct = cnt;
                          } else {
                            planet.fuelBuyWeight = cnt;
                          }
                        } else if (good == 'organics') {
                          if (sellingToPort) {
                            planet.organicsTradePct = cnt;
                          } else {
                            planet.organicsBuyWeight = cnt;
                          }
                        } else if (good == 'equipment') {
                          if (sellingToPort) {
                            planet.equipmentTradePct = cnt;
                          } else {
                            planet.equipmentBuyWeight = cnt;
                          }
                        }

                        game.actionInProgress = true;
                        app.galaxyManager.setTradeAgreementDetails(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, planet.fuelTradePct, planet.organicsTradePct, planet.equipmentTradePct, planet.tradeAgreementActive, (result) {
                          game.actionInProgress = false;

                          if (result == ProtocolCodes.SUCCESS) {
                            game.showFlushbarMessage(context, 'SAVED...');
                          } else {
                            game.showFlushbarMessage(context, 'UNABLE TO SAVE TRADE AGREEMENT');
                          }

                          app.notifier.rebuildStage();
                        }, planet.fuelBuyWeight, planet.organicsBuyWeight, planet.equipmentBuyWeight);
                      },
                    );
                    game.showingCustomWidgetOverlay = true;
                    app.notifier.rebuildGameScreen();
                  },
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: Container(
                      width: imgSize,
                      height: imgSize,
                      child: Image.asset(img, fit: BoxFit.fill),
                    ),
                  ),
                ),
                Positioned(
                  left: imgSize * .1,
                  bottom: imgSize * .1 * -1,
                  child: Container(
                    width: imgSize * .8,
                    height: imgSize * .25,
                    decoration: BoxDecoration(
                      color: Colors.black,
                      border: Border.all(width: 1.0, color: Colors.white),
                    ),
                    alignment: Alignment.center,
                    child: Text(pct.toString() + '%', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                ),
              ],
            ),
            if (sellingToPort) TradeAgreementProductionLabel(production: goodsProduction),
          ],
        ),
      ),
    );
  }

  Future moveGoods(String from, String to, int numberAtSource) async {
    if (game.actionInProgress) {
      return;
    }

    app.showCalculatorEntryDialog('NUMBER OF GOODS:', '', true, numberAtSource.toString().length, numberAtSource, (btn, amt) {
      if (btn == 'DONE') {
        moveGoodsConfirmed(from, to, int.parse(amt));
      }
    });
  }

  Future moveGoodsConfirmed(String from, String to, int numberToMove) async {
    if (game.actionInProgress) {
      return;
    }

    if (numberToMove <= 0) {
      return;
    }

    game.actionInProgress = true;
    app.showBanner('MOVING GOODS...'); // NOTE: showBanner schedules a rebuildAll in the queue

    app.galaxyManager.moveGoodsOnPlanet(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, from, to, numberToMove, (result) {
      game.actionInProgress = false;

      if (result == 'NOROOM') {
        game.showFlushbarMessage(context, 'NOT ENOUGH ROOM TO MOVE GOODS.');
      } else if (result == 'NOSUPPLY') {
        game.showFlushbarMessage(context, 'NOT ENOUGH GOODS TO MOVE.');
      } else if (result == ProtocolCodes.INVALID_TRANSFER) {
        game.showFlushbarMessage(context, 'INVALID TRANSFER.');
      } else if (result != ProtocolCodes.FAILURE) {
        int numberMoved = int.parse(result); // note: this number may be different than originally requested if the player tried to transfer more than could be accepted (or more than they had in supply if using text entry mode)

        Ship ship = game.player.currentShip;

        if (from == 'shipfuel') {
          ship.fuelHolds -= numberMoved;
        } else if (from == 'shiporganics') {
          ship.organicsHolds -= numberMoved;
        } else if (from == 'shipequipment') {
          ship.equipmentHolds -= numberMoved;
        } else if (from == 'shipfighters') {
          ship.fighters -= numberMoved;
        } else if (from == 'shipshields') {
          ship.shields -= numberMoved;
        } else if (from == 'planetfuel') {
          planet.fuel -= numberMoved;
        } else if (from == 'planetorganics') {
          planet.organics -= numberMoved;
        } else if (from == 'planetequipment') {
          planet.equipment -= numberMoved;
        } else if (from == 'planetfighters') {
          planet.fighters -= numberMoved;
        } else if (from == 'planetshields') {
          planet.planetaryShields -= numberMoved;
        }

        if (to == 'shipfuel') {
          ship.fuelHolds += numberMoved;
        } else if (to == 'shiporganics') {
          ship.organicsHolds += numberMoved;
        } else if (to == 'shipequipment') {
          ship.equipmentHolds += numberMoved;
        } else if (to == 'shipfighters') {
          ship.fighters += numberMoved;
        } else if (to == 'shipshields') {
          ship.shields += (numberMoved * 10);
        } else if (to == 'planetfuel') {
          planet.fuel += numberMoved;
        } else if (to == 'planetorganics') {
          planet.organics += numberMoved;
        } else if (to == 'planetequipment') {
          planet.equipment += numberMoved;
        } else if (to == 'planetfighters') {
          planet.fighters += numberMoved;
        } else if (to == 'planetshields') {
          planet.planetaryShields += (numberMoved / 10).floor();
        }

        game.showFlushbarMessage(context, formatQuantity(numberMoved) + ' GOODS MOVED!');
      } else {
        game.showFlushbarMessage(context, 'INVALID TRANSFER.');
      }

      game.syncCurrentShipToSector();
      app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
    });
  }

  Widget getTreasuryMainWidget() {
    bool managingPlanet = game.displayArgs.containsKey('managingplanet') && game.player.currentShip.currentPlanetID != planet.planetID;

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (!managingPlanet)
              Column(
                children: [
                  Container(
                    color: Colors.blue.withOpacity(.5),
                    width: app.displayWidth * .4,
                    child: Text('SHIP', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                  ),
                  SizedBox(height: app.standardPadding),
                  getTreasuryLocationWidget('shiptreasury', 'SHIP CREDITS', 'assets/images/treasury.png'),
                ],
              ),
            Column(
              children: [
                Container(
                  color: Colors.blue.withOpacity(.5),
                  width: app.displayWidth * .4,
                  child: Text('CITADEL', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                SizedBox(height: app.standardPadding),
                getTreasuryLocationWidget('planettreasury', 'CITADEL CREDITS', 'assets/images/treasury.png'),
              ],
            ),
          ],
        ),
        SizedBox(height: app.portraitDisplay ? app.standardPadding * 10 : app.standardPadding * 2),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            AppButtonWidget(
              movingAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
              width: app.standardButtonWidth,
              height: app.standardButtonHeight,
              clickFn: () {
                if (game.actionInProgress) {
                  return;
                }

                movingAllMode = !movingAllMode;
                setState(() {});
              },
            ),
          ],
        ),
      ],
    );
  }

  Widget getTreasuryLocationWidget(String location, String label, String img) {
    double imgSize = app.portraitDisplay ? app.displayWidth * .15 : app.displayWidth * .075;

    int currentCredits = 0;
    String rscImg = '';

    if (location == 'shiptreasury') {
      currentCredits = game.player.currentShip.credits;
      rscImg = 'assets/images/credit.png';
    } else if (location == 'planettreasury') {
      currentCredits = planet.treasury;
      rscImg = 'assets/images/credit.png';
    }

    String locRscType = location.replaceAll('ship', '').replaceAll('planet', '');

    return Container(
      width: app.portraitDisplay ? app.displayWidth * .35 : app.displayWidth * .25,
      height: app.displayHeight * .5,
      child: DragTarget(
        onWillAccept: (data) {
          if (game.actionInProgress) {
            return false;
          }

          String dataRscType = (data as String).replaceAll('ship', '').replaceAll('planet', '');
          if (location != data && locRscType == dataRscType && !game.actionInProgress) {
            return true;
          } else {
            return false;
          }
        },
        onAccept: (data) {
          if (game.actionInProgress) {
            return;
          }

          String dataRscType = (data as String).replaceAll('ship', '').replaceAll('planet', '');

          if (location != data && locRscType == dataRscType && !game.actionInProgress) {
            int numberAtSource = 0;

            if (data == 'shiptreasury') {
              numberAtSource = game.player.currentShip.credits;
            } else if (data == 'planettreasury') {
              numberAtSource = planet.treasury;
            }

            if (movingAllMode) {
              moveCreditsConfirmed(data as String, location, numberAtSource);
            } else {
              moveCredits(data as String, location, numberAtSource);
            }
          }
        },
        onMove: (details) {
          String dataRscType = (details.data as String).replaceAll('ship', '').replaceAll('planet', '');

          if (dragOver != location && locRscType == dataRscType && location != details.data) {
            dragOver = location;
            setState(() {});
          }
        },
        onLeave: (data) {
          dragOver = '';
          setState(() {});
        },
        builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
          return Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Text(
                label.toUpperCase(),
                textAlign: TextAlign.center,
                style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM,
              ),
              SizedBox(height: app.standardPadding),
              Stack(
                clipBehavior: Clip.none,
                children: [
                  GestureDetector(
                    onTap: () {
                      game.showFlushbarMessage(context, 'MOVE ITEMS BY DRAGGING THEIR TILES.');
                    },
                    child: Draggable(
                      maxSimultaneousDrags: currentCredits > 0 && !game.actionInProgress ? 1 : 0,
                      data: location,
                      onDragStarted: () {
                        app.dismissActiveFlushbar();
                        if (game.actionInProgress) {
                          return;
                        }

                        dragInProgress = true;
                        dragOver = '';
                        setState(() {});
                      },
                      onDragEnd: (details) {
                        if (game.actionInProgress) {
                          return;
                        }

                        dragInProgress = false;
                        dragOver = '';
                        setState(() {});
                      },
                      feedback: Material(
                        color: Colors.transparent,
                        child: Container(
                          clipBehavior: Clip.none,
                          width: imgSize * .75,
                          height: imgSize * .75,
                          child: Stack(
                            clipBehavior: Clip.none,
                            children: [
                              Positioned(
                                left: -1 * imgSize * .75 * .5,
                                top: -1 * imgSize * .75 * .5,
                                child: SizedBox(
                                  width: imgSize * .75,
                                  height: imgSize * .75,
                                  child: Image.asset(rscImg, fit: BoxFit.fill),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                      child: MouseRegion(
                        cursor: currentCredits > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                        child: Container(
                          width: imgSize,
                          height: imgSize,
                          decoration: BoxDecoration(
                            border: Border.all(width: 2.0, color: dragInProgress && dragOver == location ? Colors.purple : Colors.transparent),
                          ),
                          child: Image.asset(img, fit: BoxFit.fill),
                        ),
                      ),
                      dragAnchorStrategy: pointerDragAnchorStrategy,
                      childWhenDragging: Opacity(
                        opacity: .5,
                        child: SizedBox(
                          width: imgSize,
                          height: imgSize,
                          child: Image.asset(img, fit: BoxFit.fill),
                        ),
                      ),
                    ),
                  ),
                  Positioned(
                    left: imgSize * .1,
                    bottom: imgSize * .1 * -1,
                    child: Container(
                      width: imgSize * .8,
                      height: imgSize * .25,
                      decoration: BoxDecoration(
                        color: dragInProgress && dragOver == location ? Colors.purple : Colors.black,
                        border: Border.all(width: 1.0, color: Colors.white),
                      ),
                      alignment: Alignment.center,
                      child: Text(formatQuantity(currentCredits), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                    ),
                  ),
                ],
              ),
              SizedBox(height: app.standardPadding * 2),
              Text('CURRENT: ' + formatQuantity(currentCredits), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
            ],
          );
        },
      ),
    );
  }

  Future moveCredits(String from, String to, int numberAtSource) async {
    if (game.actionInProgress) {
      return;
    }

    app.showCalculatorEntryDialog('CREDITS TO TRANSFER:', '', true, numberAtSource.toString().length, numberAtSource, (btn, amt) {
      if (btn == 'DONE') {
        moveCreditsConfirmed(from, to, int.parse(amt));
      }
    });
  }

  Future moveCreditsConfirmed(String from, String to, int numberToMove) async {
    if (game.actionInProgress) {
      return;
    }

    if (numberToMove <= 0) {
      return;
    }
    game.actionInProgress = true;
    app.showBanner('TRANSFERRING CREDITS...'); // NOTE: showBanner schedules a rebuildAll in the queue

    app.galaxyManager.transferCredits(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, from, to, numberToMove, (result) {
      game.actionInProgress = false;

      if (result == 'NOSUPPLY') {
        game.showFlushbarMessage(context, 'NOT ENOUGH CREDITS.');
      } else if (result == ProtocolCodes.INVALID_TRANSFER) {
        game.showFlushbarMessage(context, 'INVALID TRANSFER.');
      } else if (result != ProtocolCodes.FAILURE) {
        int numberMoved = int.parse(result); // note: this number may be different than originally requested if the player tried to transfer more than could be accepted (or more than they had in supply if using text entry mode)

        Ship ship = game.player.currentShip;

        if (from == 'shiptreasury') {
          ship.credits -= numberMoved;
        } else if (from == 'planettreasury') {
          planet.treasury -= numberMoved;
        }

        if (to == 'shiptreasury') {
          ship.credits += numberMoved;
        } else if (to == 'planettreasury') {
          planet.treasury += numberMoved;
        }

        game.showFlushbarMessage(context, formatQuantity(numberMoved) + ' CREDITS TRANSFERRED!');
      } else {
        game.showFlushbarMessage(context, 'INVALID TRANSFER.');
      }

      game.syncCurrentShipToSector();
      app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
    });
  }

  Widget getCitadelMainMenuWidget() {
    PlanetClassLevel nextLevel = planet.planetClass.getPlanetClassLevel(planet.citadelLevel + 1);

    bool isPlanetOwner = planet.owningPlayerID == game.player.playerID || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID);
    bool canUpgrade =
        !game.actionInProgress && planet.citadelLevel < 6 && !planet.citadelUpgrading && planet.totalColonists >= nextLevel.colonists && planet.fuel >= nextLevel.fuel && planet.organics >= nextLevel.organics && planet.equipment >= nextLevel.equipment && isPlanetOwner;

    String disabledMsg = '';
    String sectorFuelCostWithArtifactMsg = '% FUEL SECTOR DEFENSE (3 FUEL/DMG)';
    String groundFuelCostWithArtifactMsg = '% FUEL GROUND DEFENSE (1 FUEL/DMG)';
    if (planet.hasInventory('artifactSolarMatrix', false)) {
      sectorFuelCostWithArtifactMsg += '\nCOST WILL BE 25% LESS (SOLAR MATRIX)';
      groundFuelCostWithArtifactMsg += '\nCOST WILL BE 25% LESS (SOLAR MATRIX)';
    }
    if (planet.totalColonists < nextLevel.colonists) {
      disabledMsg = 'YOU DO NOT HAVE ENOUGH COLONISTS';
    } else if (planet.fuel < nextLevel.fuel) {
      disabledMsg = 'YOU DO NOT HAVE ENOUGH FUEL';
    } else if (planet.organics < nextLevel.organics) {
      disabledMsg = 'YOU DO NOT HAVE ENOUGH ORGANICS';
    } else if (planet.equipment < nextLevel.equipment) {
      disabledMsg = 'YOU DO NOT HAVE ENOUGH EQUIPMENT';
    } else if (!isPlanetOwner) {
      disabledMsg = 'YOU ARE NOT THE OWNER';
    } else {
      disabledMsg = 'SORRY, YOU CANT DO THAT';
    }
    double colSize = app.displayWidth * .3; // * (app.portraitDisplay ? .65 : 1);
    double colSpacing = 5;

    double imgSize = app.stageContentWidth * .06; // * (app.portraitDisplay ? .65 : 1);

    return Row(
      mainAxisAlignment: MainAxisAlignment.center,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: colSize,
          alignment: Alignment.topCenter,
          child: Column(
            mainAxisSize: MainAxisSize.max,
            children: [
              Container(
                color: Colors.blue.withOpacity(.5),
                width: app.displayWidth * .3,
                child: Text('CITADEL', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ),
              SizedBox(height: app.standardPadding * .5),
              Stack(
                clipBehavior: Clip.none,
                children: [
                  SizedBox(
                    width: imgSize,
                    height: imgSize,
                    child: Image.asset(planet.planetClass.image, fit: BoxFit.fill),
                  ),
                  if (planet.planetID > 0 && ((planet.owningPlayerID > 0 && planet.owningPlayerID == game.player.playerID) || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID)))
                    Positioned(
                      left: (imgSize * .3),
                      top: (imgSize * .3),
                      width: (imgSize * .4),
                      height: (imgSize * .4),
                      child: Container(
                        width: (imgSize * .4),
                        height: (imgSize * .4),
                        child: Image.asset('assets/images/whitekey.png', fit: BoxFit.fill),
                      ),
                    ),
                  if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                    Positioned(
                      left: (imgSize * .5) - (imgSize * .2),
                      bottom: 0,
                      width: (imgSize * .4),
                      height: (imgSize * .4),
                      child: Container(
                        width: (imgSize * .4),
                        height: (imgSize * .4),
                        child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                      ),
                    ),
                  if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                    Positioned(
                      left: (imgSize * .4) - (imgSize * .1),
                      bottom: imgSize * .3,
                      width: (imgSize * .2),
                      height: (imgSize * .2),
                      child: Container(
                        width: (imgSize * .2),
                        height: (imgSize * .2),
                        child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                      ),
                    ),
                ],
              ),
              SizedBox(height: app.standardPadding * .5),
              Text('CITADEL LEVEL: ' + planet.citadelLevel.toString() + (planet.citadelUpgrading ? '+' : ''), textAlign: TextAlign.left, style: planet.citadelUpgrading ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.blue) : TextStyles.DISPLAY_TEXT_XSMALL),
              if (planet.citadelLevel > 0) Text('"' + Constants.CITADEL_LEVEL_NAME_MAP[planet.citadelLevel]!.toUpperCase() + '"', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL),
              SizedBox(height: app.standardPadding * .5),
              if (planet.citadelLevel < 6)
                Text('NEXT LEVEL (' + (planet.citadelLevel + 1).toString() + '):',
                    textAlign: TextAlign.left, style: planet.citadelUpgrading ? TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline, color: Colors.blue) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
              if (planet.citadelUpgrading) Text('UPGRADING!', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue)),
              if (planet.citadelLevel < 6 && !planet.citadelUpgrading) Text('COLONISTS: ' + formatQuantity(nextLevel.colonists), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL),
              if (planet.citadelLevel < 6 && !planet.citadelUpgrading) Text('FUEL/ORG/EQUIP: ' + formatQuantity(nextLevel.fuel) + '/' + formatQuantity(nextLevel.organics) + '/' + formatQuantity(nextLevel.equipment), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL),
              if (planet.citadelLevel < 6 && !planet.citadelUpgrading) Text('DAYS: ' + nextLevel.daysToConstruct.toString(), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL),
              if (planet.citadelUpgrading) Text('DAYS REMAINING: ' + planet.citadelUpgradeDaysRemaining.toString(), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue)),
              SizedBox(height: app.standardPadding * .5),
              AppButtonWidget(
                planet.citadelLevel == 0 ? 'BUILD' : 'UPGRADE',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                disabled: !canUpgrade,
                disabledClickMsg: disabledMsg,
                clickFn: () {
                  if (game.actionInProgress) {
                    return;
                  }

                  upgradeCitadel();
                },
              ),
              if (planet.citadelUpgrading) ..._buildRushButton(),
            ],
          ),
        ),
        SizedBox(width: colSpacing),
        Container(
          width: (colSize * 2) + (colSpacing),
          alignment: Alignment.topCenter,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.start,
                children: [
                  Container(
                    padding: EdgeInsets.all(0),
                    margin: EdgeInsets.all(0),
                    alignment: Alignment.topCenter,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      mainAxisSize: MainAxisSize.max,
                      children: [
                        Container(
                          color: Colors.blue.withOpacity(.5),
                          width: app.displayWidth * .6,
                          child: Text('CITADEL FEATURES', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        ),
                        SizedBox(height: app.standardPadding),
                        Container(
                          width: app.displayWidth * .6,
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.center,
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              if (planet.owningPlayerID == game.player.playerID)
                                getPlanetMainMenuTile('Citadel Security', 'securityvault', planet.citadelLevel < 1, .9, planet.citadelLevel >= 1 ? 1.0 : .7, planet.citadelPassword != '' ? '🔑' : '--', '', () {
                                  app.showTextEntryDialog('SET CITADEL PASSWORD:', '', false, (btn, val) {
                                    if (btn == 'DONE') {
                                      game.actionInProgress = true;

                                      val = val.trim();

                                      String password = '';

                                      if (val.isEmpty) {
                                        password = '___EMPTY___';
                                      } else {
                                        password = val;
                                      }

                                      password = FunEncryption.doFunEncrypt(password, planet.planetID.toString());

                                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                        app.galaxyManager.setCitadelPassword(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, password, (result) {
                                          game.actionInProgress = false;

                                          if (result == ProtocolCodes.SUCCESS) {
                                            planet.citadelPassword = val.isNotEmpty ? '*****' : '';

                                            if (val.isEmpty) {
                                              app.showFlushbarMessage('PASSWORD CLEARED!');
                                            } else {
                                              app.showFlushbarMessage('PASSWORD SET!');
                                            }
                                          }

                                          app.clearBanner();
                                        });
                                      });

                                      if (val.isEmpty) {
                                        app.showBanner('CLEARING PASSWORD...');
                                      } else {
                                        app.showBanner('SAVING PASSWORD...');
                                      }
                                    }
                                  }, maxLength: 100, useDialog2: false, passwordMode: false);
                                }),
                              getPlanetMainMenuTile('Citadel Treasury', 'treasury', planet.citadelLevel < 1, .9, planet.citadelLevel >= 1 ? 1.0 : .7, 'L1', formatQuantity(planet.treasury)),
                              getPlanetMainMenuTile('Combat Computer', 'combatcomputer', planet.citadelLevel < 2, .9, planet.citadelLevel >= 2 ? 1.0 : .7, 'L2', planet.combatComputerPct.toString() + '%', () {
                                game.customWidgetOverlay = SetNumberWithSliderWidget(
                                  title: 'COMBAT COMPUTER SETTINGS',
                                  width: app.stageContentWidth * .65,
                                  height: app.stageContentHeight * .5,
                                  sliderMin: 0,
                                  sliderMax: 100,
                                  sliderLabel: '% LAUNCH ON SECTOR ENTRY (2:1). REST STAY FOR LANDING (3:1).',
                                  startValue: planet.combatComputerPct,
                                  img: 'assets/images/combatcomputer.png',
                                  callbackFn: (btn, cnt, cnt2, cnt3) {
                                    game.actionInProgress = true;
                                    planet.combatComputerPct = cnt;

                                    game.actionInProgress = true;
                                    app.galaxyManager.setCombatComputerPct(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, planet.combatComputerPct, (result) {
                                      game.actionInProgress = false;
                                      game.showFlushbarMessage(context, 'SAVE COMPLETE...');

                                      app.notifier.rebuildStage();
                                    });
                                  },
                                );
                                game.showingCustomWidgetOverlay = true;
                                app.notifier.rebuildGameScreen();
                              }),
                              getPlanetMainMenuTile('Fighter Production', 'fighters', planet.citadelLevel < 2, .9, planet.citadelLevel >= 2 ? 1.0 : .7, 'L2', planet.fighterProductionEnabled ? 'ENABLED' : 'PAUSED', () {
                                bool enableProduction = !planet.fighterProductionEnabled;
                                String title = enableProduction ? 'ENABLE FIGHTER PRODUCTION?' : 'PAUSE FIGHTER PRODUCTION?';
                                String msg = enableProduction
                                    ? 'Automatic fighter production will resume during Exturn based on assigned colonists and planet fig factors.'
                                    : 'Automatic fighter production will pause during Exturn. Fuel Ore, Organics, and Equipment will continue accumulating normally.';

                                app.showSimpleDialog(title, msg, ['YES', 'NO'], (btn) {
                                  if (btn == 'YES') {
                                    game.actionInProgress = true;
                                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                      app.galaxyManager.setFighterProductionEnabled(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, enableProduction, (result) {
                                        game.actionInProgress = false;

                                        if (result == ProtocolCodes.SUCCESS) {
                                          planet.fighterProductionEnabled = enableProduction;
                                          app.showFlushbarMessage(enableProduction ? 'FIGHTER PRODUCTION ENABLED!' : 'FIGHTER PRODUCTION PAUSED!');
                                        } else {
                                          app.showFlushbarMessage('ERROR UPDATING FIGHTER PRODUCTION!');
                                        }

                                        app.clearBanner();
                                        app.notifier.rebuildStage();
                                      });
                                    });
                                    app.showBanner(enableProduction ? 'ENABLING FIGHTER PRODUCTION...' : 'PAUSING FIGHTER PRODUCTION...');
                                  }
                                },
                                    forceTitleStyle: TextStyle(color: Colors.orange, fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
                                    forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                                    type: 'mediumPortraitDialog');
                              }),
                              if (app.landscapeDisplay)
                                getPlanetMainMenuTile('Ion Cannon', 'ioncannon', planet.citadelLevel < 3, .9, planet.citadelLevel >= 3 ? 1.0 : .7, 'L3', 'SEC: ' + planet.ionCannonSectorPct.toString() + '%\nGRD: ' + planet.ionCannonGroundPct.toString() + '%', () {
                                  game.customWidgetOverlay = SetNumberWithSliderWidget(
                                    title: 'ION CANNON SETTINGS',
                                    width: app.stageContentWidth * .65,
                                    height: app.stageContentHeight * .75,
                                    sliderMin: 0,
                                    sliderMax: 100,
                                    startValue: planet.ionCannonSectorPct,
                                    sliderLabel: sectorFuelCostWithArtifactMsg,
                                    slider2Active: true,
                                    slider2Min: 0,
                                    slider2Max: 100,
                                    start2Value: planet.ionCannonGroundPct,
                                    slider2Label: groundFuelCostWithArtifactMsg,
                                    img: 'assets/images/ioncannon.png',
                                    callbackFn: (btn, cnt, cnt2, cnt3) {
                                      game.actionInProgress = true;
                                      planet.ionCannonSectorPct = cnt;
                                      planet.ionCannonGroundPct = cnt2;

                                      game.actionInProgress = true;
                                      app.galaxyManager.setIonCannonMode(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, planet.ionCannonSectorPct, planet.ionCannonGroundPct, (result) {
                                        game.actionInProgress = false;
                                        game.showFlushbarMessage(context, 'SAVE COMPLETE...');

                                        app.notifier.rebuildStage();
                                      });
                                    },
                                  );
                                  game.showingCustomWidgetOverlay = true;
                                  app.notifier.rebuildGameScreen();
                                }),
                            ],
                          ),
                        ),
                        if (app.portraitDisplay)
                          Container(
                            width: app.displayWidth * .6,
                            child: Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                getPlanetMainMenuTile('Citadel Security', 'securityvault', true, .9, 0.0, '', ''),
                                getPlanetMainMenuTile('Ion Cannon', 'ioncannon', planet.citadelLevel < 3, .9, planet.citadelLevel >= 3 ? 1.0 : .7, 'L3', 'SEC: ' + planet.ionCannonSectorPct.toString() + '%\nGRD: ' + planet.ionCannonGroundPct.toString() + '%', () {
                                  game.customWidgetOverlay = SetNumberWithSliderWidget(
                                    title: 'ION CANNON SETTINGS',
                                    width: app.stageContentWidth * .65,
                                    height: app.stageContentHeight * .75,
                                    sliderMin: 0,
                                    sliderMax: 100,
                                    startValue: planet.ionCannonSectorPct,
                                    sliderLabel: '% FUEL SECTOR DEFENSE (3 FUEL/DMG)',
                                    slider2Active: true,
                                    slider2Min: 0,
                                    slider2Max: 100,
                                    start2Value: planet.ionCannonGroundPct,
                                    slider2Label: '% FUEL GROUND DEFENSE (1 FUEL/DMG)',
                                    img: 'assets/images/ioncannon.png',
                                    callbackFn: (btn, cnt, cnt2, cnt3) {
                                      game.actionInProgress = true;
                                      planet.ionCannonSectorPct = cnt;
                                      planet.ionCannonGroundPct = cnt2;

                                      game.actionInProgress = true;
                                      app.galaxyManager.setIonCannonMode(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, planet.ionCannonSectorPct, planet.ionCannonGroundPct, (result) {
                                        game.actionInProgress = false;
                                        game.showFlushbarMessage(context, 'SAVE COMPLETE...');

                                        app.notifier.rebuildStage();
                                      });
                                    },
                                  );
                                  game.showingCustomWidgetOverlay = true;
                                  app.notifier.rebuildGameScreen();
                                }),
                                getPlanetMainMenuTile('Planet Worm Drive', 'planetarywormdrive', planet.citadelLevel < 4, .9, planet.citadelLevel >= 4 ? 1.0 : .7, 'L4', '', () {
                                  app.showCalculatorEntryDialog('ENTER SECTOR #:', '', true, 6, 999999, (btn, val) {
                                    if (btn == 'DONE') {
                                      int sn = int.parse(val);
                                      int fromSectorNumber = planetSector.sectorNumber;
                                      if (!game.isSectorExplored(sn)) {
                                        app.showFlushbarMessage('YOU CAN ONLY MOVE THE PLANET TO SECTORS YOU HAVE VISITED.');
                                      } else if (sn == fromSectorNumber) {
                                        app.showFlushbarMessage('YOU ARE ALREADY IN THIS SECTOR!');
                                      } else if (game.isSectorExplored(sn)) {
                                        game.actionInProgress = true;
                                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                          app.galaxyManager.getShortestPath(game.activeGalaxyID, fromSectorNumber, sn, game.player.currentShip.hasQuantumTunneler, (pathResult) {
                                            if (pathResult == 'NONE' || pathResult.isEmpty) {
                                              game.actionInProgress = false;
                                              app.clearBanner();
                                              app.showSimpleMessageDialog('WARNING', 'There is no direct path to sector $sn. You cannot warp the planet there.');
                                            } else {
                                              int sp = pathResult.split('_').length;
                                              int fuelCost = sp * game.galaxy.getIntProperty('fuelPerWormDrivePlanetJump');
                                              int turnsNeeded = game.galaxy.getIntProperty('turnsPerPlanetWormJump');

                                              bool enoughFuel = planet.fuel >= fuelCost;
                                              bool enoughTurns = game.player.turnsLeft >= turnsNeeded;

                                              if (planet.fuel < fuelCost) {
                                                game.actionInProgress = false;
                                                app.clearBanner();
                                                app.showSimpleMessageDialog('WARNING', 'This jump requires ' + formatQuantity(fuelCost) + ' fuel. You do not have enough fuel on the planet to complete the jump.');
                                              } else if (game.player.turnsLeft < turnsNeeded) {
                                                game.actionInProgress = false;
                                                app.clearBanner();
                                                app.showSimpleMessageDialog('WARNING', 'This jump requires ' + turnsNeeded.toString() + ' turns. You do not have enough turns remaining to complete the jump.');
                                              } else {
                                                app.galaxyManager.doesPlayerHaveFighterBeaconInSector(game.activeGalaxyID, sn, (result) {
                                                  game.actionInProgress = false;
                                                  app.clearBanner();
                                                  String errorMessage = 'No locating beam found for sector $sn.\nYou cannot blind jump with a planet!';
                                                  String allSetMessage = 'Sector $sn is $sp hops away from here.\nThis jump will cost ${formatQuantity(fuelCost)} fuel ore & $turnsNeeded turns.\n\nLocating beam pinpointed, WormDrive Locked.\nAll Systems Ready, shall we engage?';

                                                  List<String> buttons = result == 'Y' ? ['YES', 'NO'] : ['CLOSE'];

                                                  app.showSimpleDialog(
                                                    'CONFIRM PLANET MOVE',
                                                    result == 'Y' ? allSetMessage : errorMessage,
                                                    buttons,
                                                    (btn) {
                                                      if (btn == 'YES') {
                                                        game.actionInProgress = true;

                                                        int toSectorNumber = sn;

                                                        if (enoughFuel && enoughTurns) {
                                                          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                                            app.galaxyManager.movePlanetAndShipsOnPlanet(game.activeGalaxyID, planet.planetID, fromSectorNumber, toSectorNumber, fuelCost, turnsNeeded, (result) async {
                                                              game.actionInProgress = false;

                                                              if (result == ProtocolCodes.SUCCESS) {
                                                                // PLANET MOVED SUCCESSFULLY
                                                                game.player.turnsLeft -= turnsNeeded;
                                                                planet.fuel -= fuelCost;
                                                                planet.sectorNumber = toSectorNumber;
                                                                Sector destinationSector = await game.synchronizePlanetMove(planet.planetID, fromSectorNumber, toSectorNumber);

                                                                if (mounted) {
                                                                  setState(() {
                                                                    planetSector = destinationSector;
                                                                  });
                                                                }

                                                                app.showFlushbarMessage('PLANET WARP SUCCESSFUL!');
                                                              } else {
                                                                app.showFlushbarMessage('ERROR MOVING PLANET');
                                                              }

                                                              app.clearBanner();
                                                            });
                                                          });
                                                        }

                                                        app.showBanner('WARPING PLANET...');
                                                      }
                                                    },
                                                    type: 'mediumLandscapeDialog',
                                                    topLeftImage: result == 'N' ? 'assets/images/warningicon.png' : '',
                                                    topRightImage: result == 'N' ? 'assets/images/warningicon.png' : '',
                                                    forceTitleStyle: TextStyle(color: Colors.orange, fontSize: TextStyles.MEDIUM_FONT_SIZE),
                                                  );
                                                });
                                              }
                                            }
                                          }, allowRedSectors: true);
                                        });
                                        app.showBanner('SCANNING SECTOR FOR FIGHTER BEACON...');
                                      }
                                    }
                                  });
                                }),
                              ],
                            ),
                          ),
                        Container(
                          width: app.displayWidth * .6,
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.center,
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              getPlanetMainMenuTile('Citadel Security', 'securityvault', true, .9, 0.0, '', ''),
                              if (app.landscapeDisplay)
                                getPlanetMainMenuTile('Planet Worm Drive', 'planetarywormdrive', planet.citadelLevel < 4, .9, planet.citadelLevel >= 4 ? 1.0 : .7, 'L4', '', () {
                                  app.showCalculatorEntryDialog('ENTER SECTOR #:', '', true, 6, 999999, (btn, val) {
                                    if (btn == 'DONE') {
                                      int sn = int.parse(val);
                                      int fromSectorNumber = planetSector.sectorNumber;
                                      if (!game.isSectorExplored(sn)) {
                                        app.showFlushbarMessage('YOU CAN ONLY MOVE THE PLANET TO SECTORS YOU HAVE VISITED.');
                                      } else if (sn == fromSectorNumber) {
                                        app.showFlushbarMessage('YOU ARE ALREADY IN THIS SECTOR!');
                                      } else if (game.isSectorExplored(sn)) {
                                        game.actionInProgress = true;
                                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                          app.galaxyManager.getShortestPath(game.activeGalaxyID, fromSectorNumber, sn, game.player.currentShip.hasQuantumTunneler, (pathResult) {
                                            if (pathResult == 'NONE' || pathResult.isEmpty) {
                                              game.actionInProgress = false;
                                              app.clearBanner();
                                              app.showSimpleMessageDialog('WARNING', 'There is no direct path to sector $sn. You cannot warp the planet there.');
                                            } else {
                                              int sp = pathResult.split('_').length;
                                              int fuelCost = sp * game.galaxy.getIntProperty('fuelPerWormDrivePlanetJump');
                                              int turnsNeeded = game.galaxy.getIntProperty('turnsPerPlanetWormJump');

                                              bool enoughFuel = planet.fuel >= fuelCost;
                                              bool enoughTurns = game.player.turnsLeft >= turnsNeeded;

                                              if (planet.fuel < fuelCost) {
                                                game.actionInProgress = false;
                                                app.clearBanner();
                                                app.showSimpleMessageDialog('WARNING', 'This jump requires ' + formatQuantity(fuelCost) + ' fuel. You do not have enough fuel on the planet to complete the jump.');
                                              } else if (game.player.turnsLeft < turnsNeeded) {
                                                game.actionInProgress = false;
                                                app.clearBanner();
                                                app.showSimpleMessageDialog('WARNING', 'This jump requires ' + turnsNeeded.toString() + ' turns. You do not have enough turns remaining to complete the jump.');
                                              } else {
                                                app.galaxyManager.doesPlayerHaveFighterBeaconInSector(game.activeGalaxyID, sn, (result) {
                                                  game.actionInProgress = false;
                                                  app.clearBanner();
                                                  String errorMessage = 'No locating beam found for sector $sn.\nYou cannot blind jump with a planet!';
                                                  String allSetMessage = 'Sector $sn is $sp hops away from here.\nThis jump will cost ${formatQuantity(fuelCost)} fuel ore & $turnsNeeded turns.\n\nLocating beam pinpointed, WormDrive Locked.\nAll Systems Ready, shall we engage?';

                                                  List<String> buttons = result == 'Y' ? ['YES', 'NO'] : ['CLOSE'];

                                                  app.showSimpleDialog(
                                                    'CONFIRM PLANET MOVE',
                                                    result == 'Y' ? allSetMessage : errorMessage,
                                                    buttons,
                                                    (btn) {
                                                      if (btn == 'YES') {
                                                        game.actionInProgress = true;

                                                        int toSectorNumber = sn;

                                                        if (enoughFuel && enoughTurns) {
                                                          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                                            app.galaxyManager.movePlanetAndShipsOnPlanet(game.activeGalaxyID, planet.planetID, fromSectorNumber, toSectorNumber, fuelCost, turnsNeeded, (result) async {
                                                              game.actionInProgress = false;

                                                              if (result == ProtocolCodes.SUCCESS) {
                                                                // PLANET MOVED SUCCESSFULLY
                                                                game.player.turnsLeft -= turnsNeeded;
                                                                planet.fuel -= fuelCost;
                                                                planet.sectorNumber = toSectorNumber;
                                                                Sector destinationSector = await game.synchronizePlanetMove(planet.planetID, fromSectorNumber, toSectorNumber);

                                                                if (mounted) {
                                                                  setState(() {
                                                                    planetSector = destinationSector;
                                                                  });
                                                                }

                                                                app.showFlushbarMessage('PLANET WARP SUCCESSFUL!');
                                                              } else {
                                                                app.showFlushbarMessage('ERROR MOVING PLANET');
                                                              }

                                                              app.clearBanner();
                                                            });
                                                          });
                                                        }

                                                        app.showBanner('WARPING PLANET...');
                                                      }
                                                    },
                                                    type: 'mediumLandscapeDialog',
                                                    topLeftImage: result == 'N' ? 'assets/images/warningicon.png' : '',
                                                    topRightImage: result == 'N' ? 'assets/images/warningicon.png' : '',
                                                    forceTitleStyle: TextStyle(color: Colors.orange, fontSize: TextStyles.MEDIUM_FONT_SIZE),
                                                  );
                                                });
                                              }
                                            }
                                          }, allowRedSectors: true);
                                        });
                                        app.showBanner('SCANNING SECTOR FOR FIGHTER BEACON...');
                                      }
                                    }
                                  });
                                }),
                              getPlanetMainMenuTile('Shielding System', 'planetaryshieldingsystem', planet.citadelLevel < 5, .9, planet.citadelLevel >= 5 ? 1.0 : .7, 'L5', formatQuantity(planet.planetaryShields), () {
                                int planetaryShields = planet.planetaryShields;
                                String msg = 'It takes 10 ship shields to make 1 planetary shield.\n\n'
                                    'An invader must defeat planetary shields at about 20:1 odds against him.\n\n'
                                    'At 200 planetary shields, your Ion Cannon is protected from photon missile attack.';
                                app.showSimpleDialog(
                                  'PLANETARY SHIELDS: $planetaryShields',
                                  msg,
                                  ['OK'],
                                  (btn) {},
                                  forceTitleStyle: TextStyle(color: Colors.orange, fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
                                  forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                                  type: 'mediumPortraitDialog',
                                );
                              }),
                              getPlanetMainMenuTile('Tractor Beam', 'tractorbeam', planet.citadelLevel < 6, .9, planet.citadelLevel >= 6 ? 1.0 : .7, 'L6', planet.tractorBeamEnabled ? 'ENABLED' : '', () {
                                String enableMsg = 'The Tractor Beam prevents an enemy trader from moving or warping out of the sector, at a cost of 500 Fuel Ore per attempt.\n\n'
                                    'Once the planet is drained of fuel, the beam fails and the trader gets free, but each failed attempt gives the Ion Cannon another opportunity to blast the invader with a sector shot.';
                                String disabledMsg = 'Disabling the Tractor Beam will allow enemy traders to move or warp out of the sector. Remember, each activation of the beam costs 500 Fuel Ore.';

                                if (!planet.tractorBeamEnabled) {
                                  app.showSimpleDialog('ENABLE TRACTOR BEAM?', enableMsg, ['YES', 'NO'], (btn) {
                                    if (btn == 'YES') {
                                      game.actionInProgress = true;
                                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                        app.galaxyManager.toggleTractorBeam(game.activeGalaxyID, planet.sectorNumber, planet.planetID, 'ON', (result) {
                                          game.actionInProgress = false;
                                          if (result == ProtocolCodes.SUCCESS) {
                                            planet.tractorBeamEnabled = true;
                                            app.showFlushbarMessage('TRACTOR BEAM ENABLED!');
                                          } else {
                                            app.showFlushbarMessage('ERROR ENABLING TRACTOR BEAM!');
                                          }

                                          app.clearBanner();
                                        });
                                      });
                                      app.showBanner('ENABLING TRACTOR BEAM...');
                                    }
                                  },
                                      forceTitleStyle: TextStyle(color: Colors.orange, fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
                                      forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                                      type: 'mediumPortraitDialog');
                                } else if (planet.tractorBeamEnabled) {
                                  app.showSimpleDialog('DISABLE TRACTOR BEAM?', disabledMsg, ['YES', 'NO'], (btn) {
                                    if (btn == 'YES') {
                                      game.actionInProgress = true;
                                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                        app.galaxyManager.toggleTractorBeam(game.activeGalaxyID, planet.sectorNumber, planet.planetID, 'OFF', (result) {
                                          game.actionInProgress = false;
                                          if (result == ProtocolCodes.SUCCESS) {
                                            planet.tractorBeamEnabled = false;
                                            app.showFlushbarMessage('TRACTOR BEAM DISABLED!');
                                          } else {
                                            app.showFlushbarMessage('ERROR DISABLING TRACTOR BEAM!');
                                          }

                                          app.clearBanner();
                                        });
                                      });
                                      app.showBanner('DISABLING TRACTOR BEAM...');
                                    }
                                  }, forceTitleStyle: TextStyle(color: Colors.orange, fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE), type: 'mediumPortraitDialog');
                                }
                              }),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }

  Future upgradeCitadel() async {
    if (game.actionInProgress) {
      return;
    }

    app.showSimpleDialog('CONFIRM', 'UPGRADE CITADEL TO LEVEL ' + (planet.citadelLevel + 1).toString() + '?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        upgradeCitadelConfirmed();
      }
    });
  }

  Future upgradeCitadelConfirmed() async {
    game.actionInProgress = true;
    app.showBanner('UPGRADING CITADEL...'); // NOTE: showBanner schedules a rebuildAll in the queue

    app.galaxyManager.upgradeCitadel(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, (result) {
      game.actionInProgress = false;

      PlanetClassLevel pcl = planet.planetClass.getPlanetClassLevel(planet.citadelLevel + 1);

      if (result == ProtocolCodes.SUCCESS) {
        if (!game.citadelsWithAccessGrantedThisSession.contains(planet.planetID)) {
          game.citadelsWithAccessGrantedThisSession.add(planet.planetID);
        }
        planet.fuel -= pcl.fuel;
        planet.organics -= pcl.organics;
        planet.equipment -= pcl.equipment;

        planet.citadelUpgrading = true;
        planet.citadelUpgradeDaysRemaining = pcl.daysToConstruct * 1.0; // citadels can upgrade in fractional amounts if exturns are set to more than once per day

        if (planet.owningPlayerID == 0 && planet.owningCorporationID == 0) {
          planet.owningPlayerID = game.activePlayerID;
        }

        game.player.experience += 5 * (planet.citadelLevel + 1);

        game.showFlushbarMessage(context, 'UPGRADE STARTED!');
      } else if (result == ProtocolCodes.ALREADY_UPGRADING) {
        game.showFlushbarMessage(context, 'CITADEL IS ALREADY BEING UPGRADED.');
      } else if (result == ProtocolCodes.NOT_ENOUGH_COLONISTS) {
        game.showFlushbarMessage(context, 'NOT ENOUGH COLONISTS TO UPGRADE.');
      } else if (result == ProtocolCodes.NOT_ENOUGH_FUEL) {
        game.showFlushbarMessage(context, 'NOT ENOUGH FUEL TO UPGRADE.');
      } else if (result == ProtocolCodes.NOT_ENOUGH_ORGANICS) {
        game.showFlushbarMessage(context, 'NOT ENOUGH ORGANICS TO UPGRADE.');
      } else if (result == ProtocolCodes.NOT_ENOUGH_EQUIPMENT) {
        game.showFlushbarMessage(context, 'NOT ENOUGH EQUIPMENT TO UPGRADE.');
      } else if (result == 'MAXLEVELREACHED') {
        game.showFlushbarMessage(context, 'CITADEL CANNOT BE UPGRADED ANY FURTHER.');
      } else {
        game.showFlushbarMessage(context, 'UNABLE TO UPGRADE.');
      }

      app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
    });
  }

  static const Map<int, int> _rushCostPerLevel = {
    1: 25000,
    2: 75000,
    3: 200000,
    4: 500000,
    5: 1000000,
    6: 2500000,
  };

  String _formatCredits(int amount) {
    return formatQuantity(amount);
  }

  List<Widget> _buildRushButton() {
    int upgradeLevel = planet.citadelLevel + 1;
    int rushCost = _rushCostPerLevel[upgradeLevel] ?? 0;
    Ship ship = game.player.currentShip;
    bool canAfford = ship.credits >= rushCost;
    bool alreadyRushed = planet.citadelRushedToday;
    bool isPlanetOwner = planet.owningPlayerID == game.player.playerID || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID);
    bool canRush = canAfford && !alreadyRushed && !game.actionInProgress && isPlanetOwner;

    String rushDisabledMsg = '';
    if (alreadyRushed) {
      rushDisabledMsg = 'ALREADY RUSHED TODAY. WAIT FOR NEXT EXTURN.';
    } else if (!canAfford) {
      rushDisabledMsg = 'NOT ENOUGH CREDITS. YOU NEED ' + _formatCredits(rushCost) + ' CR.';
    } else if (!isPlanetOwner) {
      rushDisabledMsg = 'YOU ARE NOT THE OWNER.';
    }

    return [
      SizedBox(height: app.standardPadding),
      AppButtonWidget(
        'RUSH (-1 DAY) ' + _formatCredits(rushCost) + ' CR',
        width: app.standardButtonWidth,
        height: app.standardButtonHeight,
        disabled: !canRush,
        disabledClickMsg: rushDisabledMsg,
        clickFn: () {
          if (game.actionInProgress) {
            return;
          }
          rushCitadel(rushCost);
        },
      ),
    ];
  }

  Future rushCitadel(int cost) async {
    if (game.actionInProgress) {
      return;
    }

    app.showSimpleDialog('CONFIRM', 'RUSH CITADEL CONSTRUCTION FOR ' + _formatCredits(cost) + ' CREDITS?\n\nTHIS WILL REDUCE CONSTRUCTION TIME BY 1 DAY.', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        rushCitadelConfirmed();
      }
    });
  }

  Future rushCitadelConfirmed() async {
    game.actionInProgress = true;
    app.showBanner('RUSHING CITADEL CONSTRUCTION...');

    app.galaxyManager.rushCitadel(game.activeGalaxyID, planetSector.sectorNumber, planet.planetID, (result) {
      game.actionInProgress = false;

      int upgradeLevel = planet.citadelLevel + 1;
      int rushCost = _rushCostPerLevel[upgradeLevel] ?? 0;

      if (result == ProtocolCodes.SUCCESS) {
        game.player.currentShip.credits -= rushCost;
        planet.citadelUpgradeDaysRemaining -= 1.0;
        planet.citadelRushedToday = true;

        if (planet.citadelUpgradeDaysRemaining <= 0) {
          planet.citadelUpgradeDaysRemaining = 0;
          planet.citadelUpgrading = false;
          planet.citadelLevel++;
          game.showFlushbarMessage(context, 'CITADEL UPGRADE COMPLETE!');
        } else {
          game.showFlushbarMessage(context, 'CONSTRUCTION RUSHED! ' + planet.citadelUpgradeDaysRemaining.toString() + ' DAYS REMAINING.');
        }
      } else if (result == 'ALREADYRUSHED') {
        game.showFlushbarMessage(context, 'ALREADY RUSHED TODAY. WAIT FOR NEXT EXTURN.');
      } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
        game.showFlushbarMessage(context, 'NOT ENOUGH CREDITS.');
      } else if (result == 'NOTUPGRADING') {
        game.showFlushbarMessage(context, 'CITADEL IS NOT CURRENTLY UPGRADING.');
      } else {
        game.showFlushbarMessage(context, 'UNABLE TO RUSH CONSTRUCTION.');
      }

      app.clearBanner();
    });
  }

  Widget getDefensesMainWidget() {
    double colSize = app.displayWidth * .3;
    double colSpacing = 5;

    bool managingPlanet = game.displayArgs.containsKey('managingplanet') && game.player.currentShip.currentPlanetID != planet.planetID;

    Widget defensesPanel = Container(
      width: (colSize * 2) + (colSpacing),
      alignment: Alignment.topCenter,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: managingPlanet ? MainAxisAlignment.center : MainAxisAlignment.start,
            children: [
              if (!managingPlanet)
                Container(
                  padding: EdgeInsets.all(0),
                  margin: EdgeInsets.all(0),
                  alignment: Alignment.topCenter,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    mainAxisSize: MainAxisSize.max,
                    children: [
                      Container(
                        color: Colors.blue.withOpacity(.5),
                        width: colSize,
                        child: Text('SHIP', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                      ),
                      SizedBox(height: app.standardPadding),
                      Container(
                        width: colSize,
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            getMoveGoodsLocationWidget('shipfighters', 'Fighters', 'assets/images/fighters.png'),
                            getMoveGoodsLocationWidget('shipshields', 'Shields', 'assets/images/shield.png'),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              if (!managingPlanet) SizedBox(width: colSpacing),
              Container(
                padding: EdgeInsets.all(0),
                margin: EdgeInsets.all(0),
                alignment: Alignment.topCenter,
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  mainAxisSize: MainAxisSize.max,
                  children: [
                    Container(
                      color: Colors.blue.withOpacity(.5),
                      width: colSize,
                      child: Text('PLANET', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                    ),
                    SizedBox(height: app.standardPadding),
                    Container(
                      width: colSize,
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          getMoveGoodsLocationWidget('planetfighters', 'Fighters', 'assets/images/fighters.png'),
                          getMoveGoodsLocationWidget('planetshields', 'Shields', 'assets/images/shield.png'),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 3),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              AppButtonWidget(
                movingAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  if (game.actionInProgress) {
                    return;
                  }

                  movingAllMode = !movingAllMode;
                  setState(() {});
                },
              ),
            ],
          ),
        ],
      ),
    );

    Widget infoPanel = Container(
      width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .25,
      padding: EdgeInsets.all(app.standardPadding * 1.25),
      decoration: BoxDecoration(
        color: Colors.black54,
        border: Border.all(color: Colors.blue.withOpacity(.3), width: 1.0),
        borderRadius: BorderRadius.circular(4.0),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Text(
            'DEFENSE INFO & WARNINGS',
            style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.blue[300], fontWeight: FontWeight.bold),
          ),
          SizedBox(height: app.standardPadding),
          Text(
            '• Planetary shields absorb ' + game.galaxy.getIntProperty('planetarySheildDefenseStrength').toString() + ' damage each.',
            style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.white),
          ),
          SizedBox(height: app.standardPadding * 0.5),
          Text(
            '• Takes ' + game.galaxy.getIntProperty('planetaryShieldConversionRatio').toString() + ' regular (ship) shields to create one planetary shield.',
            style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.white),
          ),
          SizedBox(height: app.standardPadding * 0.75),
          Text(
            '• Citadel Level 2 is required for fighters to defend.',
            style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.orangeAccent),
          ),
          SizedBox(height: app.standardPadding * 0.5),
          Text(
            '• Citadel Level 5 is required to activate planetary shields.',
            style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.orangeAccent),
          ),
        ],
      ),
    );

    if (app.portraitDisplay) {
      return Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          defensesPanel,
          SizedBox(height: app.standardPadding * 1.5),
          infoPanel,
        ],
      );
    } else {
      return Row(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          defensesPanel,
          SizedBox(width: app.standardPadding * 2),
          infoPanel,
        ],
      );
    }
  }

  Widget getTradeAgreementWidget() {
    if (planetSector.port != null) {
      Port port = planetSector.port!;

      double col1Size = (port.numberOfGoodsBuying == 0 ? 1 : port.numberOfGoodsBuying) * (app.displayWidth * .15);
      double col2Size = (port.numberOfGoodsSelling == 0 ? 1 : port.numberOfGoodsSelling) * (app.displayWidth * .15); // we add one for "credits"
      double colSpacing = 5;

      Widget tradeAgreementPanel = Container(
        width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .64,
        alignment: Alignment.topCenter,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  padding: EdgeInsets.all(0),
                  margin: EdgeInsets.all(0),
                  alignment: Alignment.topCenter,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    mainAxisSize: MainAxisSize.max,
                    children: [
                      Container(
                        color: Colors.blue.withOpacity(.5),
                        width: col1Size,
                        child: Text('TO PORT', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      ),
                      SizedBox(height: app.standardPadding),
                      Container(
                        width: col1Size,
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            if (port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) getTradeAgreementGoodsWidget('fuel', true, false),
                            if (port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) getTradeAgreementGoodsWidget('organics', true, false),
                            if (port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) getTradeAgreementGoodsWidget('equipment', true, false),
                            if (port.numberOfGoodsBuying == 0)
                              Center(
                                child: Text('PORT IS NOT\nBUYING ANY GOODS', textAlign: TextAlign.center, style: TextStyles.TEXT_SMALL),
                              ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
                SizedBox(width: colSpacing),
                Container(
                  padding: EdgeInsets.all(0),
                  margin: EdgeInsets.all(0),
                  alignment: Alignment.topCenter,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    mainAxisSize: MainAxisSize.max,
                    children: [
                      Container(
                        color: Colors.blue.withOpacity(.5),
                        width: col2Size,
                        child: Text('FROM PORT', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      ),
                      SizedBox(height: app.standardPadding),
                      Container(
                        width: col2Size,
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.center,
                          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                          children: [
                            if (port.fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) getTradeAgreementGoodsWidget('fuel', false, false),
                            if (port.organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) getTradeAgreementGoodsWidget('organics', false, false),
                            if (port.equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) getTradeAgreementGoodsWidget('equipment', false, false),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
            SizedBox(height: app.standardPadding * 2),
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Text(
                      planet.tradeAgreementActive ? 'Trade Agreement is Active' : 'Trade Agreement is Not Active',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(
                        color: planet.tradeAgreementActive ? Colors.green : Colors.red,
                      ),
                    ),
                    SizedBox(height: app.standardPadding),
                    AppButtonWidget(
                      planet.tradeAgreementActive ? 'Deactivate' : 'Activate',
                      width: app.displayWidth * .3,
                      height: app.displayWidth * .3 * .15,
                      disabled: !planet.tradeAgreementActive && planetSector.port == null,
                      disabledClickMsg: 'SECTOR HAS NO PORT',
                      clickFn: () {
                        if (game.actionInProgress) {
                          return;
                        }

                        bool previousTradeAgreementActive = planet.tradeAgreementActive;
                        planet.tradeAgreementActive = !previousTradeAgreementActive;

                        game.actionInProgress = true;
                        app.galaxyManager.setTradeAgreementDetails(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, planet.fuelTradePct, planet.organicsTradePct, planet.equipmentTradePct, planet.tradeAgreementActive, (result) {
                          game.actionInProgress = false;

                          if (result == ProtocolCodes.SUCCESS) {
                            game.showFlushbarMessage(context, 'SAVED...');
                          } else {
                            planet.tradeAgreementActive = previousTradeAgreementActive;
                            game.showFlushbarMessage(context, 'UNABLE TO SAVE TRADE AGREEMENT');
                          }

                          app.notifier.rebuildStage();
                        }, planet.fuelBuyWeight, planet.organicsBuyWeight, planet.equipmentBuyWeight);
                      },
                    ),
                  ],
                ),
              ],
            ),
          ],
        ),
      );

      Widget infoPanel = Container(
        width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .26,
        padding: EdgeInsets.all(app.standardPadding * 1.25),
        decoration: BoxDecoration(
          color: Colors.black54,
          border: Border.all(color: Colors.blue.withOpacity(.3), width: 1.0),
          borderRadius: BorderRadius.circular(4.0),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Text(
              'TRADE AGREEMENT INFO',
              style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.blue[300], fontWeight: FontWeight.bold),
            ),
            SizedBox(height: app.standardPadding),
            Text(
              '• Tap a commodity above to set the percentage of daily production you want to sell to the port.',
              style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.white),
            ),
            SizedBox(height: app.standardPadding * 0.75),
            Text(
              '• Set the percentage of proceeds to be automatically spent buying goods from the port.',
              style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.white),
            ),
            SizedBox(height: app.standardPadding * 0.75),
            Text(
              '• Leftover proceeds are returned as credits to the Citadel Treasury, if one exists.',
              style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.white),
            ),
          ],
        ),
      );

      if (app.portraitDisplay) {
        return Column(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            tradeAgreementPanel,
            SizedBox(height: app.standardPadding * 1.5),
            infoPanel,
          ],
        );
      } else {
        return Row(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            tradeAgreementPanel,
            SizedBox(width: app.standardPadding * 2),
            infoPanel,
          ],
        );
      }
    } else {
      return Center(
        child: Text('NO PORT FOUND. AGREEMENT DISABLED.', style: TextStyles.DISPLAY_TEXT_MEDIUM),
      );
    }
  }

  Widget getSurfaceShipWidget(Ship ship, double shipSize) {
    double baseShipSize = app.displayHeight * .2;

    double finalShipSizeRatio = shipSize / baseShipSize;

    return Container(
      decoration: BoxDecoration(
        border: Border.all(width: 1.0, color: ship.shipID == game.player.currentShipID ? Colors.white24 : Colors.transparent),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Text(ship.shipName.toUpperCase(), style: TextStyles.TEXT_SMALL.copyWith(fontSize: TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio, fontWeight: FontWeight.bold)),
          SizedBox(height: app.standardPadding * .25),
          MouseRegion(
            cursor: ship.shipID == game.player.currentShipID ? SystemMouseCursors.basic : SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                if (ship.shipID != game.player.currentShipID) {
                  app.showCustomWidgetDialog(ShipContactWidget(ship, key: ValueKey('ship_contact_${ship.shipID}')), app.stageContentWidth * .9, app.stageContentHeight * .9);
                }
              },
              child: Container(
                width: shipSize * 1.5,
                margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Container(
                      width: shipSize,
                      height: shipSize,
                      child: Stack(
                        children: [
                          Container(
                            width: shipSize,
                            height: shipSize,
                            decoration: BoxDecoration(
                              border: Border.all(width: 1.0, color: Colors.white54),
                            ),
                            child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                          ),
                          if (ship.towingShipID > 0)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: 0,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.link, color: Constants.RANDOM_COLORS[ship.towingShipID % Constants.RANDOM_COLORS.length], size: TextStyles.LARGE_FONT_SIZE),
                              ),
                            ),
                          if (ship.beingTowedByShipID > 0)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: 0,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.link, color: Constants.RANDOM_COLORS[ship.shipID % Constants.RANDOM_COLORS.length], size: TextStyles.LARGE_FONT_SIZE),
                              ),
                            ),
                          if (ship.piloted)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: shipSize * .7,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.person, color: Colors.white, size: TextStyles.MEDIUM_FONT_SIZE),
                              ),
                            ),
                        ],
                      ),
                    ),
                    SizedBox(height: app.standardPadding * .5),
                    Text(
                      ship.owningPlayerID == game.activePlayerID
                          ? ship.piloted
                              ? '[YOUR SHIP]'
                              : '[YOUR SHIP - EMPTY]'
                          : ship.owningPlayerName.isNotEmpty
                              ? ship.owningPlayerName.toUpperCase()
                              : '[EMPTY]',
                      textAlign: TextAlign.center,
                      style: TextStyles.TEXT_SMALL.copyWith(fontSize: TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio),
                    ),
                    if (ship.owningCorporationName.isNotEmpty)
                      Text(
                        '[' + ship.owningCorporationName.toUpperCase() + ']',
                        textAlign: TextAlign.center,
                        style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(fontSize: TextStyles.XXS_FONT_SIZE * finalShipSizeRatio),
                      ),
                    SizedBox(height: app.standardPadding * .5),
                    Text(
                      '(' + ship.shipClass.name.toUpperCase() + ')',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(fontSize: TextStyles.XXS_FONT_SIZE * finalShipSizeRatio),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget getSurfaceShipsWidget() {
    List<Widget> row1Ships = [];
    List<Widget> row2Ships = [];

    double shipSize = app.displayHeight * .2;

    List<Ship> shipsOnSurface = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectorshipsoverride']! : game.currentSectorShips.where((s) => s.currentPlanetID == planet.planetID).toList();

    int shipsPerRow = (shipsOnSurface.length / 2.0).ceil();

    if (shipsPerRow > 5) {
      shipSize = shipSize * (5 / shipsPerRow);
    }

    if (shipsOnSurface.length <= 14) {
      for (int i = 0; i < 7 && i < shipsOnSurface.length; i++) {
        row1Ships.add(getSurfaceShipWidget(shipsOnSurface[i], shipSize));
      }

      for (int i = 7; i < 14 && i < shipsOnSurface.length; i++) {
        row2Ships.add(getSurfaceShipWidget(shipsOnSurface[i], shipSize));
      }
    } else {
      for (int i = 0; i < shipsPerRow && i < shipsOnSurface.length; i++) {
        row1Ships.add(getSurfaceShipWidget(shipsOnSurface[i], shipSize));
      }

      for (int i = shipsPerRow; i < (shipsPerRow * 2) && i < shipsOnSurface.length; i++) {
        row2Ships.add(getSurfaceShipWidget(shipsOnSurface[i], shipSize));
      }
    }

    return Container(
      width: app.displayWidth * .9,
      height: app.displayHeight * .8,
      alignment: Alignment.center,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (Widget w in row1Ships) w,
            ],
          ),
          if (row2Ships.isNotEmpty)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (Widget w in row2Ships) w,
              ],
            ),
        ],
      ),
    );
  }

  void doPhotonMissileTimerUpdate([bool updateState = true]) {
    if (!mounted) {
      return;
    }

    if (game.currentSector.photonMissileDisruptionInEffect) {
      setState(() {});

      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });
    } else {
      if (updateState) {
        setState(() {});
      }

      Future.delayed(Duration(milliseconds: 5000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate(false);
      });
    }
  }

  void showPlanetBonusesDialog() {
    String msg = 'Planetary bonuses can be permanently unlocked by landing your ship (or claiming the planet) while carrying specialized crew:\n';
    msg += '\n• Medical Officer: Halves colonist death rates, accelerates population growth below optimal production levels, and slows growth once optimal production is reached.';
    if (planet.medicalBonus) {
      msg += ' (STATUS: ACTIVE)';
    } else {
      msg += ' (STATUS: INACTIVE - Land here with a Medical Officer to activate)';
    }
    msg += '\n\n• Operations Expert: Increases commodity production by 10% each Exturn.';
    if (planet.productionBonus) {
      msg += ' (STATUS: ACTIVE)';
    } else {
      msg += ' (STATUS: INACTIVE - Land here with an Operations Expert to activate)';
    }
    app.showSimpleMessageDialog('PLANETARY BONUSES', msg, type: 'fullScreen');
  }

  @override
  Widget build(BuildContext context) {
    Ship ship = game.player.currentShip;

    orbitting = ship.currentPlanetID == 0;
    bool landedOnPlanet = ship.currentPlanetID == planet.planetID;
    bool managingPlanet = game.displayArgs.containsKey('managingplanet');

    if (managingPlanet) {
      orbitting = false;
      landedOnPlanet = true;
    }

    double planetImgSize = app.stageContentWidth * .075;

    bool canLand = game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentPortID == 0 && game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToLand') && !game.player.currentShip.isBeingTowed;

    bool canSeePlanetStats = landedOnPlanet || ship.hasPlanetScanner || game.activePlayerID == planet.owningPlayerID || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID) || managingPlanet;
    bool isPlanetOwner = planet.owningPlayerID == game.activePlayerID || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID);

    List<Ship> shipsOnPlanet = game.currentSectorShips.where((s) => s.currentPlanetID == planet.planetID).toList();

    double shipSize = app.standardPadding * 3;
    if (shipsOnPlanet.length > 4) {
      shipSize = shipSize * (4 / shipsOnPlanet.length);
    }

    double sw = shipSize;
    double sh = sw;
    double sp = sw * .25;

    double tw = (shipsOnPlanet.length * sw) + ((shipsOnPlanet.length - 1) * sp);
    double sl = (planetImgSize * .5) - (tw * .5);
    double st = (shipSize * .8) - (sh * .5);

    List<Widget> shipOnPlanetWidgets = [];
    if (game.player.currentShip.hasPlanetScanner) {
      for (int i = 0; i < shipsOnPlanet.length; i++) {
        shipOnPlanetWidgets.add(
          Positioned(
            left: sl + (i * shipSize) + (i * sp),
            bottom: st,
            width: sw,
            height: sh,
            child: Container(
              width: sw,
              height: sh,
              decoration: BoxDecoration(
                color: Colors.black38,
                border: Border.all(width: 1.0, color: Colors.white54),
              ),
              child: Image.asset(shipsOnPlanet[i].shipClass.getImage(shipsOnPlanet[i].originalOwnerName, false), fit: BoxFit.fill),
            ),
          ),
        );
      }
    }

    return Stack(
      children: [
        Container(
          width: app.displayWidth,
          height: app.displayHeight,
          padding: app.portraitDisplay ? EdgeInsets.fromLTRB(0, app.displayWidth * .005, 0, app.displayWidth * .005) : EdgeInsets.all(app.displayWidth * .005),
          child: SingleChildScrollView(
            child: Container(
              width: app.displayWidth,
              constraints: BoxConstraints(minHeight: app.displayHeight),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  if (!landedOnPlanet)
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Text(
                          managingPlanet
                              ? 'MANAGING'
                              : (planet.planetID == ship.currentPlanetID
                                  ? '<LANDED>'
                                  : game.landingAttemptInProgress
                                      ? '<LANDING...>'
                                      : game.launchAttemptInProgress
                                          ? '<TAKING OFF...>'
                                          : '<IN ORBIT>'),
                          style: TextStyles.DISPLAY_TITLE,
                        ),
                        Text(
                          planet.planetName,
                          style: TextStyles.DISPLAY_TITLE,
                        ),
                        Text(
                            managingPlanet
                                ? 'MANAGING'
                                : (planet.planetID == ship.currentPlanetID
                                    ? '<LANDED>'
                                    : game.landingAttemptInProgress
                                        ? '<LANDING...>'
                                        : game.launchAttemptInProgress
                                            ? '<TAKING OFF...>'
                                            : '<IN ORBIT>'),
                            style: TextStyles.DISPLAY_TITLE),
                      ],
                    ),
                  if (landedOnPlanet)
                    Row(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Icon(Icons.edit, color: Colors.transparent, size: 24),
                        Padding(
                          padding: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                          child: Text(
                            planet.planetName.toUpperCase() + ' - ' + (game.displaySubMode == '' ? 'MAIN MENU' : displaySubMenuNameMap[game.displaySubMode]!.toUpperCase()),
                            style: TextStyles.DISPLAY_TITLE,
                          ),
                        ),
                        MouseRegion(
                          cursor: isPlanetOwner && (game.displaySubMode == 'planetstats' || game.displaySubMode == '') ? SystemMouseCursors.click : SystemMouseCursors.basic,
                          child: GestureDetector(
                            onTap: () {
                              if (isPlanetOwner && (game.displaySubMode == 'planetstats' || game.displaySubMode == '')) {
                                app.showTextEntryDialog('RENAME PLANET:', planet.planetName, true, (btn, val) {
                                  if (btn == 'DONE' && val.isNotEmpty) {
                                    val = val.trim();

                                    if (val == planet.planetName) {
                                      return;
                                    }

                                    game.actionInProgress = true;

                                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                      app.galaxyManager.renamePlanet(game.activeGalaxyID, game.player.currentShipID, planetSector.sectorNumber, planet.planetID, val, (result) {
                                        game.actionInProgress = false;

                                        if (result == ProtocolCodes.NAME_ALREADY_EXISTS) {
                                          app.showFlushbarMessage('PLANET NAME ALREADY EXISTS. CHOOSE ANOTHER NAME.');
                                        } else if (result == ProtocolCodes.SUCCESS) {
                                          planet.planetName = val;
                                        }

                                        app.clearBanner();
                                      });
                                    });

                                    app.showBanner('RENAMING PLANET...');
                                  }
                                });
                              }
                            },
                            child: Icon(Icons.edit, color: isPlanetOwner && (game.displaySubMode == 'planetstats' || game.displaySubMode == '') ? Colors.white : Colors.transparent, size: 24),
                          ),
                        ),
                      ],
                    ),
                  if (landedOnPlanet && !managingPlanet && game.displaySubMode == '' && planet.owningPlayerName.isNotEmpty) Text('OWNING PLAYER: ' + planet.owningPlayerName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_XSMALL),
                  if (landedOnPlanet && !managingPlanet && game.displaySubMode == '' && planet.owningCorporationID > 0 && planet.owningCorporationName.isNotEmpty)
                    Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Text('OWNING CORPORATION: ' + planet.owningCorporationName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_XSMALL),
                        if (planet.hasCustomLogo)
                          Padding(
                            padding: EdgeInsets.only(left: app.standardPadding),
                            child: CorporationLogoWidget(
                              galaxyID: game.activeGalaxyID,
                              corporationID: planet.owningCorporationID,
                              hasCustomLogo: planet.hasCustomLogo,
                              customLogoRevision: planet.customLogoRevision,
                              size: TextStyles.XS_FONT_SIZE * 2,
                            ),
                          ),
                      ],
                    ),
                  if (managingPlanet) Text('SECTOR: #' + planet.sectorNumber.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL),
                  SizedBox(height: app.standardPadding * 2),
                  if (!landedOnPlanet || (landedOnPlanet && game.displaySubMode == 'planetstats'))
                    Container(
                      width: app.displayWidth * .99,
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Container(
                            width: app.displayWidth * .3,
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.start,
                              children: [
                                Text('CLASS ' + planet.planetClass.classKey.toUpperCase(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                MouseRegion(
                                  cursor: canLand ? SystemMouseCursors.click : SystemMouseCursors.basic,
                                  child: GestureDetector(
                                    onTap: () {
                                      if (canLand) {
                                        game.landShip(planet);
                                      } else {
                                        // we are already on this planet, so just change the view
                                      }
                                    },
                                    child: Stack(
                                      clipBehavior: Clip.none,
                                      children: [
                                        Container(
                                          child: SizedBox(
                                            width: planetImgSize,
                                            height: planetImgSize,
                                            child: Image.asset(planet.planetClass.image, fit: BoxFit.fill),
                                          ),
                                        ),
                                        if (planet.planetID > 0 && ((planet.owningPlayerID > 0 && planet.owningPlayerID == game.player.playerID) || (planet.owningCorporationID > 0 && game.player.corporationID == planet.owningCorporationID)))
                                          Positioned(
                                            left: (planetImgSize * .3),
                                            top: (planetImgSize * .3),
                                            width: (planetImgSize * .4),
                                            height: (planetImgSize * .4),
                                            child: Container(
                                              width: (planetImgSize * .4),
                                              height: (planetImgSize * .4),
                                              child: Image.asset('assets/images/whitekey.png', fit: BoxFit.fill),
                                            ),
                                          ),
                                        for (Widget w in shipOnPlanetWidgets) w,
                                        if (canLand)
                                          Positioned(
                                            top: planetImgSize * .25,
                                            left: planetImgSize * .75,
                                            width: planetImgSize * .5,
                                            height: planetImgSize * .75,
                                            child: SizedBox(
                                              width: planetImgSize * .5,
                                              height: planetImgSize * .75,
                                              child: Column(
                                                mainAxisAlignment: MainAxisAlignment.start,
                                                children: [
                                                  SizedBox(
                                                    width: planetImgSize * .5,
                                                    height: planetImgSize * .5,
                                                    child: Image.asset('assets/images/landingpad.png', fit: BoxFit.fill),
                                                  ),
                                                  Text('LAND', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                                                ],
                                              ),
                                            ),
                                          ),
                                        if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                                          Positioned(
                                            left: (planetImgSize * .5) - (planetImgSize * .2),
                                            bottom: 0,
                                            width: (planetImgSize * .4),
                                            height: (planetImgSize * .4),
                                            child: Container(
                                              width: (planetImgSize * .4),
                                              height: (planetImgSize * .4),
                                              child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                                            ),
                                          ),
                                        if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                                          Positioned(
                                            left: (planetImgSize * .4) - (planetImgSize * .1),
                                            bottom: planetImgSize * .3,
                                            width: (planetImgSize * .2),
                                            height: (planetImgSize * .2),
                                            child: Container(
                                              width: (planetImgSize * .2),
                                              height: (planetImgSize * .2),
                                              child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                                            ),
                                          ),
                                        if (planet.planetID > 0 && planet.isHomeworld)
                                          Positioned(
                                            left: 0,
                                            top: planetImgSize * -.05,
                                            width: (planetImgSize * .5),
                                            height: (planetImgSize * .5),
                                            child: Container(
                                              width: (planetImgSize * .5),
                                              height: (planetImgSize * .5),
                                              child: Image.asset('assets/images/homeworldicon.png', fit: BoxFit.fill),
                                            ),
                                          ),
                                      ],
                                    ),
                                  ),
                                ),
                                Text(planet.planetClass.className.toUpperCase(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
                                SizedBox(height: app.standardPadding * .5),
                                if (planet.sectorNumber != 1 && canSeePlanetStats) Text('CITADEL LEVEL: ' + planet.citadelLevel.toString(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                if (planet.citadelLevel > 0 && canSeePlanetStats) Text('"' + Constants.CITADEL_LEVEL_NAME_MAP[planet.citadelLevel]!.toUpperCase() + '"', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                if (planet.citadelUpgrading && canSeePlanetStats) Text('UPGRADING!', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.blue) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue)),
                                if (planet.citadelUpgrading && canSeePlanetStats)
                                  Text('DAYS REMAINING: ' + planet.citadelUpgradeDaysRemaining.toString(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.blue) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue)),
                                if (planet.sectorNumber != 1 && canSeePlanetStats) Text('PLANETARY SHIELDS: ' + formatQuantity(planet.planetaryShields), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                if (planet.sectorNumber != 1 && canSeePlanetStats) Text('FIGHTERS: ' + formatQuantity(planet.fighters), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                if (managingPlanet) Text('SECTOR: #' + planet.sectorNumber.toString(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                if (canSeePlanetStats && planet.sectorNumber != 1)
                                  Padding(
                                    padding: EdgeInsets.only(top: app.standardPadding * .5),
                                    child: MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        behavior: HitTestBehavior.opaque,
                                        onTap: showPlanetBonusesDialog,
                                        child: SizedBox(
                                          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
                                          height: app.standardButtonHeight,
                                          child: IgnorePointer(
                                            child: AppButtonWidget(
                                              'PLANET BONUSES (${(planet.medicalBonus ? 1 : 0) + (planet.productionBonus ? 1 : 0)}) 🛈',
                                              width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
                                              height: app.standardButtonHeight,
                                              fontSize: TextStyles.XS_FONT_SIZE,
                                            ),
                                          ),
                                        ),
                                      ),
                                    ),
                                  ),
                              ],
                            ),
                          ),
                          Container(
                            width: app.displayWidth * .6,
                            child: Column(
                              children: planet.sectorNumber == 1
                                  ? [
                                      getTerraStatsWidget(),
                                    ]
                                  : [
                                      getPlanetStatsTableWidget(),
                                      SizedBox(height: app.standardPadding * 1),
                                      if (canSeePlanetStats) getCurrentProductionTableWidget(),
                                      //SizedBox(height: app.standardPadding * 1),
                                      if (canSeePlanetStats) getFighterProductionTable(),
                                    ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  if (landedOnPlanet && game.displaySubMode == '') getPlanetMainMenu(),
                  if (landedOnPlanet && game.displaySubMode == 'surfaceships') getSurfaceShipsWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'manageplanetinventory') getManagePlanetInventoryMainWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'colonists') getMoveColonistsMainWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'goods') getMoveGoodsMainWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'citadel') getCitadelMainMenuWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'treasury') getTreasuryMainWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'defenses') getDefensesMainWidget(),
                  if (landedOnPlanet && game.displaySubMode == 'tradeagreement') getTradeAgreementWidget(),
                  SizedBox(height: app.standardPadding * 5),
                ],
              ),
            ),
          ),
        ),
        if (planetSector.photonMissileDisruptionInEffect)
          Positioned(
            right: 10,
            top: 5,
            width: app.displayWidth * .3,
            height: app.displayWidth * .03,
            child: IgnorePointer(
              child: Container(
                width: app.displayWidth * .3,
                height: app.displayWidth * .025,
                color: Colors.red.withOpacity(1),
                padding: EdgeInsets.all(app.standardPadding * .5),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.end,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayWidth * .025,
                      height: app.displayWidth * .025,
                      child: Image.asset('assets/images/photonmissile.png', fit: BoxFit.fill),
                    ),
                    Text(
                      '  PHOTON MISSILE IN EFFECT (' + planetSector.photonMissileDisruptionSecondsRemaining.toString() + 's)',
                      textAlign: TextAlign.right,
                      style: TextStyles.DISPLAY_TEXT_XSMALL,
                    ),
                  ],
                ),
              ),
            ),
          ),
        if (managingPlanet)
          Positioned(
            left: 10,
            top: 5,
            width: app.displayWidth * .15,
            height: app.displayWidth * .03,
            child: IgnorePointer(
              child: Container(
                width: app.displayWidth * .15,
                height: app.displayWidth * .025,
                color: Colors.red.withOpacity(1),
                padding: EdgeInsets.all(app.standardPadding * .5),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Text(
                      'MANAGING PLANET',
                      textAlign: TextAlign.right,
                      style: TextStyles.DISPLAY_TEXT_XSMALL,
                    ),
                  ],
                ),
              ),
            ),
          ),
        if (planet.npc && game.player.currentShip.currentPlanetID > 0)
          Positioned(
            left: 10,
            top: 5,
            width: app.displayWidth * .4,
            height: app.displayWidth * .03,
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleMessageDialog('NEUTRAL PLANETS', 'Neutral planets are self-governed, sovereign planets that may not be attacked, claimed, or colonized by players.\n\n(Developer: they often contain NPC characters and/or story elements for quests!)');
                },
                child: Container(
                  width: app.displayWidth * .4,
                  height: app.displayWidth * .025,
                  padding: EdgeInsets.all(app.standardPadding * .5),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Text(
                        '*** NEUTRAL PLANET *** 🛈',
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_MEDIUM,
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class ManageClaimWidget extends StatefulWidget {
  late Planet planet;

  ManageClaimWidget(this.planet);

  @override
  State<ManageClaimWidget> createState() => _ManageClaimWidgetState();
}

class _ManageClaimWidgetState extends State<ManageClaimWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  int owningPlayerID = 0;
  int owningCorporationID = 0;

  String owningPlayerName = '';
  String owningCorporationName = '';

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      owningPlayerID = widget.planet.owningPlayerID;
      owningCorporationID = widget.planet.owningCorporationID;

      owningPlayerName = widget.planet.owningPlayerName;
      owningCorporationName = widget.planet.owningCorporationName;

      firstLoad = false;
    }
  }

  bool _isSameCorpAsClaimant(Ship ship) {
    return game.player.corporationID > 0 && ship.owningCorporationID == game.player.corporationID;
  }

  String? _getPlanetClaimBlockMessage() {
    if (owningPlayerID <= 0 && owningCorporationID <= 0) {
      return null;
    }

    bool takingOwnership = (owningPlayerID > 0 && widget.planet.owningPlayerID != owningPlayerID) || (owningCorporationID > 0 && widget.planet.owningCorporationID != owningCorporationID);
    if (!takingOwnership) {
      return null;
    }

    for (Ship ship in game.currentSectorShips) {
      if (!ship.piloted || ship.currentPlanetID != widget.planet.planetID) {
        continue;
      }
      if (ship.owningPlayerID == game.player.playerID || _isSameCorpAsClaimant(ship)) {
        continue;
      }
      if (widget.planet.owningPlayerID > 0 && ship.owningPlayerID == widget.planet.owningPlayerID) {
        return 'THE PLANET OWNER (' + widget.planet.owningPlayerName.toUpperCase() + ') HAS A SHIP ON THE SURFACE IN ' + ship.shipName.toUpperCase() + '.\n\nYOU MUST DEFEAT OR REMOVE THEM BEFORE YOU CAN CLAIM THIS PLANET.';
      }
      return 'ANOTHER PLAYER HAS A SHIP ON THE SURFACE (' + ship.shipName.toUpperCase() + ').\n\nCLEAR HOSTILE SHIPS FROM THE PLANET BEFORE CLAIMING OWNERSHIP.';
    }

    return null;
  }

  Future savePlanetClaim() async {
    String? blockMsg = _getPlanetClaimBlockMessage();
    if (blockMsg != null) {
      app.showSimpleMessageDialog('CANNOT CLAIM', blockMsg);
      return;
    }

    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.savePlanetClaim(game.activeGalaxyID, widget.planet.sectorNumber, widget.planet.planetID, owningPlayerID > 0, owningCorporationID > 0, (result) async {
        game.actionInProgress = false;

        if (result == ProtocolCodes.PLANET_OWNER_ON_PLANET) {
          app.showSimpleMessageDialog('CANNOT CLAIM', 'THE PLANET OWNER HAS A SHIP ON THE SURFACE. DEFEAT OR REMOVE THEM BEFORE CLAIMING OWNERSHIP.');
        } else if (result == ProtocolCodes.HOSTILE_SHIPS_ON_PLANET) {
          app.showSimpleMessageDialog('CANNOT CLAIM', 'HOSTILE SHIPS REMAIN ON THE PLANET SURFACE. CLEAR THEM BEFORE CLAIMING OWNERSHIP.');
        } else if (result != ProtocolCodes.FAILURE) {
          String OPN = widget.planet.owningPlayerName; // Original Player Name OPN (Owner before change)
          int OPID = widget.planet.owningPlayerID;
          String NPN = owningPlayerName; // New Player Name NPN (Owner after change)
          String PN = widget.planet.planetName; // Planet Name
          List<String> changeOwnerMessages = [
            'Hey there, $OPN! Just thought I\'d let you know that your planetary defenses on $PN were about as effective as a blackhole with no mass. Better luck next time! -Cheers, $NPN',
            'Greetings, $OPN! $NPN here. I couldn\'t help but notice you left $PN wide open for the taking. I went ahead and claimed it for myself. No need to thank me, just doing my civic duty. Toodles!',
            'Ahoy $OPN! This is your pal $NPN reaching out to say I just captured $PN, and your space troops stationed there scattered like cats in a cucumber field. Anywho, no hard feelings eh? Until next time!',
            'Hey $OPN! Heard you used to own $PN! $NPN here. Too bad I own it now. But look on the bright side - at least you have one less planet to defend! Always looking on the positive side, that\'s me! Tata for now!',
            'Hiya $OPN! $NPN dropping in with a quick status update. I now possess $PN, and your former bases here are as empty as a blackhole\'s pantry. Welp, toodles! Good luck out there!',
            'My friend $OPN! How could you be so careless with $PN? Taking it from you was as easy as stealing candy from a baby cosmic horror. Better buck up that defense! Your amigo, $NPN',
            '$OPN, $NPN here. Just stopped by to let you know I claimed $PN from your flimsy claws. Maybe you should invest in better security systems next time, hmm? No need to respond, I\'ll be busy reveling in my new planet. Buh-bye now!',
            'Greetings $OPN! This is your old pal $NPN. I regret to inform you that $PN is now under my dominion. Your forces guarding it were about as intimidating as a quark in a particle accelerator. Better luck next time! Cheerio!',
            '$OPN, take a seat, because I have some bad news. $NPN here. I just seized control of $PN from you. Don\'t take it too hard - your whole empire is probably as strong as a noodle in a blackhole anyway. Toodles!',
            'Hey $OPN, I visited $PN and it was so welcoming, I decided to stay forever! Your security was like a sleeping cat - didn\'t even twitch when I took over. Warm regards, your new neighbor, $NPN.',
            'Greetings $OPN! Just hosted a surprise takeover party at $PN. You weren\'t there, but don\'t worry, I\'ll send you the postcard! Party on, $NPN.',
            'Knock, knock $OPN! Who\'s there? Not your troops at $PN, that\'s for sure. They left the door wide open, so I let myself in. Thanks for the hospitality! Cheers, $NPN.',
            'Psst, $OPN, your guards at $PN were playing hide and seek. I found them all... hiding in fear! Now, who\'s \'It\'? Spoiler: It\'s me, $NPN!',
            'Dear $OPN, I swung by $PN and guess what? It was \'Take Your Planet to a New Owner Day\'. Thanks for participating! Yours truly, $NPN.',
            'Hey $OPN, I just set a new high score at \'Capture the Planet\' on $PN. Your defense was like a bonus level - easy and fun! Game on, $NPN.',
            'Hello $OPN, just an FYI: I found a \'Lost Planet\' sign next to $PN. Don\'t worry, I\'ve given it a new home. Lost and found, right? Best, $NPN.',
            'Yo $OPN! I was playing Galactic Monopoly and just landed on $PN - decided to buy it. Your defenses were like free parking! Thanks for the space, $NPN.',
            'To $OPN, did a bit of cosmic housekeeping at $PN and, well, I sort of moved in. Your defenses were like dust bunnies under a couch - easily swept aside. Thanks for the easy cleanup, $NPN.'
          ];

          bool newOwner = widget.planet.owningPlayerID != owningPlayerID || widget.planet.owningCorporationID != owningCorporationID;

          game.player.alignment += int.parse(result.split('|')[1]);
          game.player.experience += int.parse(result.split('|')[2]);

          if (owningPlayerID > 0 || owningCorporationID > 0) {
            widget.planet.owningPlayerID = owningPlayerID;
            widget.planet.owningPlayerName = owningPlayerName;
            widget.planet.owningCorporationID = owningCorporationID;
            widget.planet.owningCorporationName = owningCorporationName;

            if (!game.citadelsWithAccessGrantedThisSession.contains(widget.planet.planetID)) {
              game.citadelsWithAccessGrantedThisSession.add(widget.planet.planetID);
            }

            // 'PERSONAL' or 'CORPORATE'
            String msg = changeOwnerMessages[Random().nextInt(changeOwnerMessages.length)];
            String subject = 'Planet ' + PN;
            bool claimedFromAnotherPlayer = newOwner && OPID > 0 && OPID != game.activePlayerID;
            if (claimedFromAnotherPlayer) sendEmailAboutPlanet(OPID, OPN, subject, msg);

            widget.planet.activateCrewBonuses(game.player, game.player.currentShip);

            if (newOwner) {
              widget.planet.citadelPassword = '';
            }

            List<Planet>? planets = SectorumApp.instance.game.operationsData.containsKey('planets') ? SectorumApp.instance.game.operationsData['planets']! : null;
            if (planets != null) {
              if (planets.where((p) => p.planetID == widget.planet.planetID).isEmpty) {
                planets.add(widget.planet);
              }
            }
          } else {
            // releasing
            game.citadelsWithAccessGrantedThisSession.remove(widget.planet.planetID);
            widget.planet.owningPlayerID = 0;
            widget.planet.owningCorporationID = 0;
            widget.planet.owningPlayerName = '';
            widget.planet.owningCorporationName = '';
            widget.planet.citadelPassword = '';

            List<Planet>? planets = SectorumApp.instance.game.operationsData.containsKey('planets') ? SectorumApp.instance.game.operationsData['planets']! : null;
            if (planets != null) {
              planets.removeWhere((p) => p.planetID == widget.planet.planetID);
            }
          }

          game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);
          Planet? refreshedPlanet = game.currentSector.getPlanetByID(widget.planet.planetID);
          if (refreshedPlanet != null) {
            widget.planet = refreshedPlanet;
          }

          app.closeDialog();
          app.notifier.rebuildAll();
        }

        app.clearBanner();
      });
    });

    app.showBanner('SAVING CLAIM...');
  }

  void sendEmailAboutPlanet(originalOwnerID, originalOwnerName, subject, msg) {
    app.galaxyManager.sendEmail(game.activeGalaxyID, originalOwnerName, '', subject, msg, (result) {
      if (result != ProtocolCodes.FAILURE) {
        List<String> eids = result.split(',');

        for (int i = 0; i < eids.length; i++) {
          String str = eids[i];

          Email email = Email();
          email.emailID = int.parse(str);
          email.galaxyID = game.activeGalaxyID;
          email.currentInboxID = game.activePlayerID;
          email.folder = 'sent';
          email.fromPlayerID = game.activePlayerID;
          email.toPlayerID = originalOwnerID;
          email.toPlayerName = originalOwnerName;
          email.toCorporationName = '';
          email.fromPlayerName = game.player.playerName;
          email.subject = subject;
          email.text = msg;
          email.sendDate = DateTime.now();
          email.opened = true;
          if (game.playerEmails == null) {
            game.playerEmails = [];
          }
          game.playerEmails!.add(email);
        }
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.stageContentWidth * (app.portraitDisplay ? .95 : .8),
      height: app.stageContentHeight * .8,
      padding: EdgeInsets.all(app.standardPadding * 10),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              SizedBox(
                width: app.standardPadding * 5,
                height: app.standardPadding * 5,
                child: Image.asset('assets/images/map/class' + widget.planet.planetClassKey + '.png', fit: BoxFit.fill),
              ),
              Text(widget.planet.owningPlayerID == game.player.playerID ? 'MANAGE CLAIM' : 'CLAIM PLANET', style: TextStyles.DISPLAY_TITLE),
              SizedBox(
                width: app.standardPadding * 5,
                height: app.standardPadding * 5,
                child: Image.asset('assets/images/map/class' + widget.planet.planetClassKey + '.png', fit: BoxFit.fill),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 5),
          Container(
            child: Center(
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Text('PLANET NAME: ' + widget.planet.planetName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_LARGE),
                  Text('OWNED BY: ' + (owningPlayerID > 0 ? owningPlayerName.toUpperCase() : 'NONE'), style: TextStyles.DISPLAY_TEXT_LARGE),
                  Text('CORPORATION: ' + (owningCorporationID > 0 ? owningCorporationName.toUpperCase() : 'NONE'), style: TextStyles.DISPLAY_TEXT_LARGE),
                ],
              ),
            ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Expanded(
            child: Container(
              child: Center(
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    AppButtonWidget(
                      'NONE ' + (owningPlayerID == 0 && owningCorporationID == 0 ? ' 🗸' : ''),
                      width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      clickFn: () {
                        owningPlayerID = 0;
                        owningCorporationID = 0;
                        owningPlayerName = '';
                        owningCorporationName = '';

                        setState(() {});
                      },
                    ),
                    SizedBox(width: app.standardPadding),
                    AppButtonWidget(
                      'PERSONAL' + (owningPlayerID > 0 && owningCorporationID == 0 ? ' 🗸' : ''),
                      width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      clickFn: () {
                        owningPlayerID = game.activePlayerID;
                        owningCorporationID = 0;
                        owningPlayerName = game.player.playerName;
                        owningCorporationName = '';

                        setState(() {});
                      },
                    ),
                    SizedBox(width: app.standardPadding),
                    AppButtonWidget(
                      'CORPORATE' + (owningCorporationID > 0 ? ' 🗸' : ''),
                      width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      disabled: game.player.corporationID == 0,
                      disabledClickMsg: 'YOU DO NOT BELONG TO A CORPORATION',
                      clickFn: () {
                        owningPlayerID = 0;
                        owningCorporationID = game.player.corporationID;
                        owningPlayerName = '';
                        owningCorporationName = game.player.corporationName;

                        setState(() {});
                      },
                    ),
                  ],
                ),
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget('SAVE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: () {
                savePlanetClaim();
              }),
              SizedBox(width: app.standardPadding),
              AppButtonWidget('CLOSE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: () {
                app.closeDialog();
              }),
            ],
          ),
        ],
      ),
    );
  }
}
