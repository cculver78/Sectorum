import 'dart:convert';

import 'package:flame/game.dart';
import 'package:flutter/material.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/galaxy_log.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/screens/game_screen.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/build_port_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';
import 'package:sectorum/widgets/jettison_cargo_widget.dart';
import 'package:sectorum/widgets/probe_launch_selector_widget.dart';
import 'package:sectorum/widgets/pve_contract_board_widget.dart';
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';
import 'package:sectorum/widgets/spectographic_scanner_widget.dart';

class ShipOpsMfdWidget extends StatefulWidget {
  @override
  State<ShipOpsMfdWidget> createState() => _ShipOpsMfdWidgetState();
}

class _ShipOpsMfdWidgetState extends State<ShipOpsMfdWidget> {
  static const int maxPortNameLength = 24;

  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  void toggleCorporationLogo() {
    bool hasLogo = game.player.corporation!.customLogoAppliedDate != null;
    String action = hasLogo ? 'REMOVE' : 'APPLY';

    app.showSimpleDialog('$action LOGO', '$action CUSTOM LOGO ${hasLogo ? 'FROM' : 'TO'} CORPORATION?', ['YES', 'NO'], (btn) {
      if (btn != 'YES') return;

      game.actionInProgress = true;
      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        void handleResult(String result) {
          game.actionInProgress = false;
          if (result == ProtocolCodes.SUCCESS) {
            game.player.corporation!.customLogoAppliedDate = hasLogo ? null : DateTime.now();
            game.player.corporation!.customLogoUserID = hasLogo ? null : app.activeUserID;
            game.player.corporation!.hasCustomLogo = !hasLogo;
            game.player.corporation!.customLogoRevision++;
            app.showFlushbarMessage('LOGO ${hasLogo ? 'REMOVED' : 'APPLIED'}');
          } else if (!hasLogo && result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('YOU DO NOT HAVE AN APPROVED LOGO');
          }
          app.clearBanner();
          app.notifier.rebuildAll();
        }

        if (hasLogo) {
          app.galaxyManager.removeLogoFromCorporation(game.activeGalaxyID, game.player.corporationID, handleResult);
        } else {
          app.galaxyManager.applyLogoToCorporation(game.activeGalaxyID, game.player.corporationID, handleResult);
        }
      });
      app.showBanner('${hasLogo ? 'REMOVING' : 'APPLYING'} LOGO...');
    });
  }

  bool isValidPortName(String name) {
    return name.isNotEmpty && name.length <= maxPortNameLength && RegExp(r'^[a-zA-Z0-9 \-#_]+$').hasMatch(name);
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

  List<Widget> getTitleWidgets() {
    List<Widget> widgets = [];

    if (game.gameOver) {
      return [];
    }

    if (game.display == 'port') {
      String title = 'PORT OPERATIONS';

      if (game.displaySubMode == '') {
        title = 'PORT OPERATIONS';
      } else if (game.displaySubMode == 'bank') {
        title = 'BANK OPERATIONS';
      }

      widgets.add(
        Text(
          title,
          textAlign: TextAlign.left,
          style: TextStyles.MFD_TEXT_MEDIUM,
        ),
      );

      if (app.landscapeDisplay) {
        widgets.add(
          Text(
            'PORT: ' + (game.currentSector.port != null ? game.currentSector.port!.portName : 'NONE'),
            textAlign: TextAlign.left,
            style: TextStyles.MFD_TEXT_SMALL,
          ),
        );
      }
    } else if (game.display == 'planet') {
      widgets.add(
        Text(
          'PLANET OPERATIONS',
          textAlign: TextAlign.left,
          style: TextStyles.MFD_TEXT_MEDIUM,
        ),
      );

      if (app.landscapeDisplay) {
        widgets.add(
          Text(
            'PLANET: ' +
                (game.displayArgs.containsKey('usesectoroverride')
                    ? game.displayArgs['planet']!.planetName.toUpperCase()
                    : game.currentSector.getPlanetByID(game.displayArgs['planetid']!) != null
                        ? game.currentSector.getPlanetByID(game.displayArgs['planetid']!)!.planetName.toUpperCase()
                        : ''),
            textAlign: TextAlign.left,
            style: TextStyles.MFD_TEXT_SMALL,
          ),
        );
      }
    } else if (game.display == 'sector') {
      widgets.add(
        Text(
          'SECTOR OPERATIONS',
          textAlign: TextAlign.left,
          style: TextStyles.MFD_TEXT_MEDIUM,
        ),
      );

      if (app.landscapeDisplay) {
        widgets.add(
          Text(
            'SECTOR #' + game.currentSectorNumber.toString(),
            textAlign: TextAlign.left,
            style: TextStyles.MFD_TEXT_SMALL,
          ),
        );
      } else {
        widgets.add(SizedBox(height: app.standardPadding * 2));
      }
    }

    return widgets;
  }

  void addDeployMarkerBeacon(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    bool hasMarkerBeacon = ship.hasInventory('itemMarkerBeacon');
    int usageTurns = game.galaxy.getIntProperty('turnsToDeployMarkerBeacon');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'BEACON' : 'DEPLOY\nMARKER\nBEACON',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasMarkerBeacon || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/markerbeacon.png', fit: BoxFit.fill),
              )
            : null,
        disabledClickMsg: game.currentSector.isImperialSpace || game.currentSector.safeZone
            ? 'CANNOT DEPLOY BEACON IN IMPERIAL SPACE OR SAFE ZONES'
            : !hasMarkerBeacon
                ? 'REQUIRES MARKER BEACON'
                : player.turnsLeft < usageTurns
                    ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                    : '',
        clickFn: () {
          game.deployBeacon();
        },
      ),
    );
  }

  void addUseGravityScannerButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (shipClass.isShipClassAllowedToHaveItem('itemGravityScanner')) {
      int usageTurns = game.galaxy.gravityScannerTurnCost;
      //widgets.add(SizedBox(height: app.standardPadding * .5));

      List<String> scannerButtons = [game.currentSectorNumber.toString()];

      for (Warp w in game.currentSector.warps) {
        scannerButtons.add(' ' + w.sectorNumberTo.toString() + ' ' + (game.isSectorExplored(w.sectorNumberTo) ? '' : '[RED]'));
      }

      scannerButtons.add('ALL');

      scannerButtons.add('CANCEL');

      // String prevScanResults = '';

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'GRAVITY' : 'USE\nGRAVITY\nSCANNER',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
          textAlign: TextAlign.center,
          margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
          disabled: !ship.hasGravityScanner || player.turnsLeft < usageTurns,
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .9,
                  height: bh * .9,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  child: Image.asset('assets/images/gravityscanner.png', fit: BoxFit.fill),
                )
              : null,
          disabledClickMsg: !ship.hasGravityScanner
              ? 'REQUIRES GRAVITY SCANNER'
              : player.turnsLeft < usageTurns
                  ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                  : '',
          clickFn: () {
            // Automatically scan ALL sectors
            int sn = 0;
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.runGravityScanner(game.activeGalaxyID, game.player.currentShipID, sn, (result) {
                game.actionInProgress = false;

                if (result != ProtocolCodes.FAILURE) {
                  game.player.turnsLeft -= usageTurns;

                  const int labelWidth = 15;
                  const int anomalyWidth = 11;
                  const int equalsWidth = 3;
                  const int descriptionWidth = 55;
                  String pad(String text, int width) => text.padRight(width);

                  // Define the density table
                  String densityTable = pad('DENSITY TABLE', labelWidth + equalsWidth + descriptionWidth) +
                      '\n' +
                      pad('-', labelWidth + equalsWidth + descriptionWidth).replaceAll(' ', '-') +
                      '\n' +
                      pad('0', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Empty Sector', descriptionWidth) +
                      '\n' +
                      pad('1', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Marker Beacon', descriptionWidth) +
                      '\n' +
                      pad('2', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Tracking Mine', descriptionWidth) +
                      '\n' +
                      pad('5', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Fighter (per Fighter)', descriptionWidth) +
                      '\n' +
                      pad('10', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Sentry Type 1 Mine', descriptionWidth) +
                      '\n' +
                      pad('21', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Navigation Hazard (Per 1%)', descriptionWidth) +
                      '\n' +
                      pad('21', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Destroyed Ship (Due to 1% Nav-Haz)', descriptionWidth) +
                      '\n' +
                      pad('38', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Unmanned Ship', descriptionWidth) +
                      '\n' +
                      pad('40', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Manned Ship or Alien', descriptionWidth) +
                      '\n' +
                      pad('75', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Hostile Objective', descriptionWidth) +
                      '\n' +
                      pad('0-525', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Destroyed Starport (Due to 25% Nav-Haz)', descriptionWidth) +
                      '\n' +
                      pad('100', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Starport', descriptionWidth) +
                      '\n' +
                      pad('0-210', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Destroyed Planet (Due to 10% Nav-Haz)', descriptionWidth) +
                      '\n' +
                      pad('500', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Planet', descriptionWidth) +
                      '\n' +
                      pad('0-105', labelWidth) +
                      pad('=', equalsWidth) +
                      pad('Destroyed Port (Due to 5% Nav-Haz)', descriptionWidth) +
                      '\n' +
                      pad('ANOMALY', anomalyWidth) +
                      pad('=', equalsWidth) +
                      pad('CLOAKED SHIP or TRACKING MINE', descriptionWidth);

                  // Split the result string at each occurrence of '___TW___'
                  List<String> sectorResults = result.split('___TW___');

                  // Filter out the current sector from the results
                  int currentSector = game.currentSectorNumber;
                  sectorResults = sectorResults.where((sectorResult) {
                    var parts = sectorResult.split(',');
                    if (parts.isNotEmpty) {
                      String sectorLabel = parts[0].trim();
                      // Extract sector number from label like "SECTOR #123"
                      int? sectorNum = int.tryParse(sectorLabel.replaceAll(RegExp(r'[^0-9]'), ''));
                      return sectorNum != currentSector;
                    }
                    return true;
                  }).toList();

                  // First, find the maximum length of the sector label plus the colon
                  int maxLabelAndColonLength = sectorResults
                      .map((e) => e.split(',')[0].trim() + ':') // Combine sector label and colon
                      .map((e) => e.length) // Get the length of each
                      .reduce((value, element) => element > value ? element : value); // Find the max length

                  String formattedResult = '';
                  for (String sectorResult in sectorResults) {
                    // Split the sectorResult into sector label and value
                    var parts = sectorResult.split(',');
                    String sectorLabel = parts[0].trim();
                    String sectorValue = parts[1].trim();

                    // Combine the sector label and colon, then pad the combined string to the right
                    String labelAndColon = (sectorLabel + ':').padRight(maxLabelAndColonLength, '  ');

                    // Construct the line with the aligned sector value
                    String line = '$labelAndColon    $sectorValue';

                    // Add the line to the formattedResult, with a newline if it's not the first line
                    if (formattedResult.isNotEmpty) {
                      formattedResult += '\n'; // Ensure each entry is on a new line
                    }
                    formattedResult += line;
                  }

                  // Arrange output with sector results at top, density table below
                  String finalOutput = 'CURRENT SECTOR: #' +
                      currentSector.toString() +
                      '\nSCANNED SECTOR: ALL' +
                      '\n(' + usageTurns.toString() + ' TURN' + (usageTurns == 1 ? '' : 'S') + ' USED)' +
                      '\n\n' +
                      formattedResult +
                      '\n\n' +
                      densityTable;

                  app.showCustomWidgetDialog(
                      ScrollableCenterContentWidget('GRAVITY SCAN RESULTS', finalOutput, null, app.displayWidth * .7, app.stageContentHeight * .7, 'CLOSE', () {
                        app.closeDialog();
                      }, scrollableHeight: app.stageContentHeight * 2, contentTextAlign: TextAlign.left),
                      app.displayWidth * .7,
                      app.stageContentHeight * .7);
                } else {
                  game.showFlushbarMessage(context, 'UNABLE TO COMLETE SCAN.');
                }

                app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
              });
            });

            app.showBanner('SCANNING ALL SECTORS...'); // NOTE: showBanner schedules a rebuildAll in the queue
          },
        ),
      );
    }
  }

  void addUseSpectrographicScannerButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (shipClass.isShipClassAllowedToHaveItem('itemSpectrographicScanner')) {
      int usageTurns = game.galaxy.getIntProperty('turnsToRunSpectrographicScanner');
      //widgets.add(SizedBox(height: app.standardPadding * .5));

      List<String> scannerButtons = [];


      for (Warp w in game.currentSector.warps) {
        scannerButtons.add(' ' + w.sectorNumberTo.toString() + (game.isSectorExplored(w.sectorNumberTo) ? ' [GREEN]' : ' [RED]'));
      }

      scannerButtons.add('CANCEL');

      //String prevScanResults = '';

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'SPECTRO' : 'USE\nSPECTRO\nSCANNER',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
          textAlign: TextAlign.center,
          margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
          disabled: !ship.hasSpectrographicScanner || player.turnsLeft < usageTurns,
          disabledClickMsg: !ship.hasGravityScanner
              ? 'REQUIRES SPECTROGRAPHIC SCANNER'
              : player.turnsLeft < usageTurns
                  ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                  : '',
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .9,
                  height: bh * .9,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  child: Image.asset('assets/images/spectrographicscanner.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            app.showSimpleDialog('SPECTROGRAPHIC SCANNER', 'SELECT SECTOR TO SCAN:', scannerButtons, (btn) {
              if (btn != 'CANCEL') {
                int sn = int.parse(btn.trim());
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.runSpectrographicScanner(game.activeGalaxyID, game.player.currentShipID, sn, (result) {
                    game.actionInProgress = false;

                    try {
                      if (result != ProtocolCodes.FAILURE) {
                        game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToRunSpectrographicScanner');

                        dynamic map = jsonDecode(result);

                        Sector targetSector = Sector.fromJson(map);
                        // Spectrographic scans mark the target sector as visited.
                        game.doSectorVisitedDataUpdate(targetSector);
                        app.clearBanner();

                        app.showCustomWidgetDialog(SpectrographicScannerWidget(targetSector, turnsUsed: game.galaxy.getIntProperty('turnsToRunSpectrographicScanner')), app.portraitDisplay ? app.stageContentWidth * .99 : app.stageContentWidth * .8, app.portraitDisplay ? app.stageContentHeight * .95 : app.stageContentHeight * .8);
                      } else {
                        app.clearBanner();
                      }
                    } catch (e) {
                      print('SPECTRO SCANNER ERROR: $e');
                      app.clearBanner();
                      app.showFlushbarMessage('SCANNER ERROR: $e');
                    }
                  });
                });

                app.showBanner('SCANNING SECTOR #' + sn.toString() + '...'); // NOTE: showBanner schedules a rebuildAll in the queue
              }
            }, type: 'mediumLandscapeDialog', topLeftImage: 'assets/images/gravityscanner.png', topRightImage: 'assets/images/gravityscanner.png');
          },
        ),
      );
    }
  }

  void addDeploySentryMinesButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (shipClass.maxMines > 0) {
      int usageTurns = game.galaxy.getIntProperty('turnsToDeployMines');
      //widgets.add(SizedBox(height: app.standardPadding * .5));

      bool hasSentryMines = ship.sentryMineCount > 0;

      bool hasFighters = ship.fighters > 0;
      bool playerHasMinesInSector = false;
      bool otherPlayersHaveMinesInSector = false;
      int totalMinesInSector = 0;
      int shipMineCount = ship.sentryMineCount;

      String defaultOwnership = 'personal';

      for (SectorItem si in game.currentSector.mines) {
        if (si.itemKey == 'itemSentryMine') {
          if (si.owningPlayerID == game.activePlayerID) {
            playerHasMinesInSector = true;
            defaultOwnership = si.itemData;
          } else {
            otherPlayersHaveMinesInSector = true;
          }

          totalMinesInSector += si.itemCount;
        } else if (si.itemKey == 'itemTrackingMine') {
          totalMinesInSector += si.itemCount;
        }
      }

      int maxSectorMines = game.galaxy.getIntProperty('maxMinesPerSector');
      if (game.currentSector.isProtectedSpace) {
        maxSectorMines = (maxSectorMines * .1).floor();
      }

      int maxDeployableMines = maxSectorMines;
      maxDeployableMines -= totalMinesInSector;

      if (maxDeployableMines > shipMineCount) {
        maxDeployableMines = shipMineCount;
      }

      if (maxDeployableMines < 0) {
        maxDeployableMines = 0;
      }

      //List<String> scannerButtons = [];

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'MINES' : 'DEPLOY\nSENTRY\nMINES',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
          textAlign: TextAlign.center,
          margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
          disabled: !hasSentryMines || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone || game.currentSector.isSpecialPortOrSpaceport || otherPlayersHaveMinesInSector || totalMinesInSector >= maxSectorMines || maxDeployableMines == 0,
          disabledClickMsg: !hasSentryMines
              ? 'YOU HAVE NO SENTRY MINES'
              : player.turnsLeft < usageTurns
                  ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                  : game.currentSector.isImperialSpace
                      ? 'NO USING ARMS IN IMPERIAL SPACE'
                      : game.currentSector.safeZone
                          ? 'NO USING ARMS IN SAFE ZONES'
                          : game.currentSector.isSpecialPortOrSpaceport
                              ? 'NO WEAPON DEPLOYMENT IN SPECIAL PORTS'
                              : otherPlayersHaveMinesInSector
                                  ? 'ANOTHER PLAYER HAS ALREADY DEPLOYED MINES IN THIS SECTOR'
                                  : totalMinesInSector >= maxSectorMines
                                      ? 'THERE IS A MAXMIUM OF ' + maxSectorMines.toString() + ' MINES IN THIS SECTOR (SENTRY/TRACKING)'
                                      : '',
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .9,
                  height: bh * .9,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  child: Image.asset('assets/images/sentrymine.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            game.customWidgetOverlay = DeployItemWithCountWidget(
              title: app.portraitDisplay ? 'DEPLOY (MAX:' + maxDeployableMines.toString() + ')' : 'DEPLOY SENTRY MINES (MAX: ' + maxDeployableMines.toString() + ')',
              text: app.portraitDisplay ? '(MAX ' + maxSectorMines.toString() + ' PER SECTOR)' : '(MAX ' + maxSectorMines.toString() + ' SENTRY/TRACKERS PER SECTOR)',
              width: app.stageContentWidth * .65,
              height: app.stageContentHeight * .75,
              sliderMin: 0,
              sliderMax: maxDeployableMines,
              showOwnershipButtons: true,
              defaultOwnership: defaultOwnership,
              img: 'assets/images/sentrymine.png',
              deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.deployMines(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, 'itemSentryMine', cnt, ownership, (result) {
                    game.actionInProgress = false;

                    if (result == 'NOTENOUGHMINES') {
                      game.showFlushbarMessage(context, 'NOT ENOUGH MINES TO DEPLOY.');
                    } else if (result == 'NOTENOUGHTURNS') {
                      game.showFlushbarMessage(context, 'NOT ENOUGH TURNS LEFT.');
                    } else if (result == 'SECTORMAXREACHED') {
                      game.showFlushbarMessage(context, 'SECTOR MAX MINES EXCEEDED.');
                    } else if (result != ProtocolCodes.FAILURE) {
                      int maxMinesPerSector = game.galaxy.getIntProperty('maxMinesPerSector');
                      if (game.currentSector.isProtectedSpace) {
                        maxMinesPerSector = (maxMinesPerSector * .1).floor();
                      }

                      int freeSlots = maxMinesPerSector - game.currentSector.mines.length;

                      int finalAmountToDeploy = freeSlots < cnt ? freeSlots : cnt;

                      SectorItem si = SectorItem();
                      si.sectorItemID = int.tryParse(result)!;
                      si.galaxyID = game.activeGalaxyID;
                      si.sectorNumber = game.currentSectorNumber;
                      si.itemKey = 'itemSentryMine';
                      si.owningPlayerID = game.activePlayerID;
                      si.owningPlayerName = game.player.playerName;
                      si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                      si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                      si.itemCount = finalAmountToDeploy;
                      si.damagedCount = 0;
                      si.itemData = ownership;
                      si.deployDate = DateTime.now();

                      bool usedExisting = false;

                      for (SectorItem existingSi in game.currentSector.mines) {
                        if (existingSi.owningPlayerID == game.player.playerID && existingSi.itemKey == si.itemKey && existingSi.itemData == ownership && (ownership != 'corporate' || existingSi.owningCorporationID == player.corporationID)) {
                          si = existingSi;
                          si.itemCount += finalAmountToDeploy;
                          si.itemData = ownership;
                          si.owningPlayerName = game.player.playerName;
                          si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                          si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                          usedExisting = true;
                          break;
                        }
                      }

                      if (!usedExisting) {
                        game.currentSector.sectorItems.add(si);
                      }

                      game.player.currentShip.spendInventoryByKey('itemSentryMine', finalAmountToDeploy);

                      player.turnsLeft -= usageTurns;

                      game.showFlushbarMessage(context, 'MINES DEPLOYED! (' + usageTurns.toString() + ' TURN' + (usageTurns == 1 ? '' : 'S') + ' USED)');
                    } else {
                      game.showFlushbarMessage(context, 'UNABLE TO DEPLOY MINES.');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('DEPLOYING MINES...'); // NOTE: showBanner schedules a rebuildAll in the queue
              },
            );
            game.showingCustomWidgetOverlay = true;
            app.notifier.rebuildGameScreen();
          },
        ),
      );
    }
  }

  void addDeployTrackingMinesButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (shipClass.maxMines > 0) {
      int usageTurns = game.galaxy.getIntProperty('turnsToDeployMines');

      bool playerHasMinesInSector = false;
      bool otherPlayersHaveMinesInSector = false;
      int totalMinesInSector = 0;
      int shipMineCount = ship.trackingMineCount;
      String defaultOwnership = 'personal';

      bool hasTrackingMines = ship.trackingMineCount > 0;

      for (SectorItem si in game.currentSector.mines) {
        if (si.itemKey == 'itemSentryMine') {
          totalMinesInSector += si.itemCount;
        } else if (si.itemKey == 'itemTrackingMine') {
          if (si.owningPlayerID == game.activePlayerID) {
            playerHasMinesInSector = true;
            defaultOwnership = si.itemData;
          } else {
            otherPlayersHaveMinesInSector = true;
          }

          totalMinesInSector += si.itemCount;
        }
      }

      int maxSectorMines = game.galaxy.getIntProperty('maxMinesPerSector');
      if (game.currentSector.isProtectedSpace) {
        maxSectorMines = (maxSectorMines * .1).floor();
      }

      int maxDeployableMines = maxSectorMines;
      maxDeployableMines -= totalMinesInSector;

      if (maxDeployableMines > shipMineCount) {
        maxDeployableMines = shipMineCount;
      }

      if (maxDeployableMines < 0) {
        maxDeployableMines = 0;
      }

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'TRACKERS' : 'DEPLOY\nTRACKING\nMINES',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
          textAlign: TextAlign.center,
          margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
          disabled: !hasTrackingMines || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone || game.currentSector.isSpecialPortOrSpaceport || otherPlayersHaveMinesInSector || totalMinesInSector >= maxSectorMines || maxDeployableMines == 0,
          disabledClickMsg: !hasTrackingMines
              ? 'YOU HAVE NO TRACKING MINES'
              : player.turnsLeft < usageTurns
                  ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                  : game.currentSector.isImperialSpace
                      ? 'NO USING ARMS IN IMPERIAL SPACE'
                      : game.currentSector.safeZone
                          ? 'NO USING ARMS IN SAFE ZONES'
                          : game.currentSector.isSpecialPortOrSpaceport
                              ? 'NO WEAPON DEPLOYMENT IN SPECIAL PORTS'
                              : otherPlayersHaveMinesInSector
                                  ? 'ANOTHER PLAYER HAS ALREADY DEPLOYED MINES IN THIS SECTOR'
                                  : totalMinesInSector >= maxSectorMines
                                      ? 'THERE IS A MAXMIUM OF ' + maxSectorMines.toString() + ' MINES IN THIS SECTOR (SENTRY/TRACKING)'
                                      : '',
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .9,
                  height: bh * .9,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  child: Image.asset('assets/images/trackingmine.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            game.customWidgetOverlay = DeployItemWithCountWidget(
              title: app.portraitDisplay ? 'DEPLOY (MAX:' + maxDeployableMines.toString() + ')' : 'DEPLOY TRACKING MINES (MAX: ' + maxDeployableMines.toString() + ')',
              text: app.portraitDisplay ? '(MAX ' + maxSectorMines.toString() + ' PER SECTOR)' : '(MAX ' + maxSectorMines.toString() + ' SENTRY/TRACKERS PER SECTOR)',
              width: app.stageContentWidth * .65,
              height: app.stageContentHeight * .75,
              sliderMin: 0,
              sliderMax: maxDeployableMines,
              showOwnershipButtons: true,
              img: 'assets/images/trackingmine.png',
              deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.deployMines(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, 'itemTrackingMine', cnt, ownership, (result) {
                    game.actionInProgress = false;

                    if (result == 'NOTENOUGHMINES') {
                      game.showFlushbarMessage(context, 'NOT ENOUGH MINES TO DEPLOY.');
                    } else if (result == 'NOTENOUGHTURNS') {
                      game.showFlushbarMessage(context, 'NOT ENOUGH TURNS LEFT.');
                    } else if (result == 'SECTORMAXREACHED') {
                      game.showFlushbarMessage(context, 'SECTOR MAX MINES EXCEEDED.');
                    } else if (result != ProtocolCodes.FAILURE) {
                      int maxMinesPerSector = game.galaxy.getIntProperty('maxMinesPerSector');
                      if (game.currentSector.isProtectedSpace) {
                        maxMinesPerSector = (maxMinesPerSector * .1).floor();
                      }
                      int freeSlots = maxMinesPerSector - game.currentSector.mines.length;

                      int finalAmountToDeploy = freeSlots < cnt ? freeSlots : cnt;

                      SectorItem si = SectorItem();
                      si.sectorItemID = int.tryParse(result)!;
                      si.galaxyID = game.activeGalaxyID;
                      si.sectorNumber = game.currentSectorNumber;
                      si.itemKey = 'itemTrackingMine';
                      si.owningPlayerID = game.activePlayerID;
                      si.owningPlayerName = game.player.playerName;
                      si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                      si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                      si.itemCount = finalAmountToDeploy;
                      si.damagedCount = 0;
                      si.itemData = ownership;
                      si.deployDate = DateTime.now();

                      bool usedExisting = false;

                      for (SectorItem existingSi in game.currentSector.sectorItems) {
                        if (existingSi.owningPlayerID == game.player.playerID && si.itemKey == existingSi.itemKey && existingSi.itemData == ownership && (ownership != 'corporate' || existingSi.owningCorporationID == player.corporationID)) {
                          si = existingSi;
                          si.itemCount += finalAmountToDeploy;
                          si.owningPlayerName = game.player.playerName;
                          si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                          si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                          si.itemData = ownership;
                          usedExisting = true;
                          break;
                        }
                      }

                      if (!usedExisting) {
                        game.currentSector.sectorItems.add(si);
                      }

                      game.player.currentShip.spendInventoryByKey('itemTrackingMine', finalAmountToDeploy);

                      player.turnsLeft -= usageTurns;

                      game.showFlushbarMessage(context, 'MINES DEPLOYED! (' + usageTurns.toString() + ' TURN' + (usageTurns == 1 ? '' : 'S') + ' USED)');
                    } else {
                      game.showFlushbarMessage(context, 'UNABLE TO DEPLOY MINES.');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('DEPLOYING MINES...'); // NOTE: showBanner schedules a rebuildAll in the queue
              },
            );
            game.showingCustomWidgetOverlay = true;
            app.notifier.rebuildGameScreen();
          },
        ),
      );
    }
  }

  void addDeployFightersButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    int usageTurns = game.galaxy.getIntProperty('turnsToDeployFighters');
    //widgets.add(SizedBox(height: app.standardPadding * .5));

    bool hasFighters = ship.fighters > 0;
    bool playerHasFightersInSector = false;
    bool otherPlayersHaveFightersInSector = false;

    String defaultOwnership = 'personal';
    String defaultMode = 'defensive';

    for (SectorItem si in game.currentSector.fighters) {
      if (si.owningPlayerID == game.activePlayerID) {
        playerHasFightersInSector = true;
        defaultOwnership = si.itemData.split('|')[0];
        defaultMode = si.itemData.split('|')[1];
      } else {
        otherPlayersHaveFightersInSector = true;
      }
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'FIGHTERS' : 'DEPLOY\nFIGHTERS',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasFighters || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone || game.currentSector.isSpecialPortOrSpaceport || otherPlayersHaveFightersInSector,
        disabledClickMsg: !hasFighters
            ? 'REQUIRES FIGHTERS ON SHIP'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : game.currentSector.isImperialSpace
                    ? 'NO USING ARMS IN IMPERIAL SPACE'
                    : game.currentSector.safeZone
                        ? 'NO USING ARMS IN SAFE ZONES'
                        : game.currentSector.isSpecialPortOrSpaceport
                            ? 'NO WEAPON DEPLOYMENT IN SPECIAL PORTS'
                            : otherPlayersHaveFightersInSector
                                ? 'ANOTHER PLAYER HAS ALREADY DEPLOYED FIGHTERS IN THIS SECTOR'
                                : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/fighters.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = DeployItemWithCountWidget(
            title: 'DEPLOY FIGHTERS (MAX: ' + ship.fighters.toString() + ')',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .65,
            sliderMin: 0,
            sliderMax: ship.fighters,
            showOwnershipButtons: true,
            showModeButtons: true,
            defaultOwnership: defaultOwnership,
            defaultMode: defaultMode,
            img: 'assets/images/fighters.png',
            deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
              game.actionInProgress = true;

              if (ownership.isEmpty) {
                ownership = 'personal';
              }

              if (mode.isEmpty) {
                mode = 'defensive';
              }

              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.deployFighters(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, 'itemTrackingMine', cnt, ownership, mode, (result) {
                  game.actionInProgress = false;

                  if (result == 'NOTENOUGHFIGHTERS') {
                    game.showFlushbarMessage(context, 'NOT ENOUGH FIGHTERS TO DEPLOY.');
                  } else if (result == 'NOTENOUGHTURNS') {
                    game.showFlushbarMessage(context, 'NOT ENOUGH TURNS LEFT.');
                  } else if (result != ProtocolCodes.FAILURE) {
                    SectorItem si = SectorItem();
                    si.sectorItemID = int.tryParse(result)!;
                    si.galaxyID = game.activeGalaxyID;
                    si.sectorNumber = game.currentSectorNumber;
                    si.itemKey = 'fighters';
                    si.owningPlayerID = game.activePlayerID;
                    si.owningPlayerName = game.player.playerName;
                    si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                    si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                    si.itemCount = cnt;
                    si.damagedCount = 0;
                    si.itemData = ownership + '|' + mode;
                    si.deployDate = DateTime.now();

                    bool usedExisting = false;

                    for (SectorItem existingSi in game.currentSector.fighters) {
                      if (existingSi.owningPlayerID == game.player.playerID && existingSi.itemData == ownership + '|' + mode && (ownership != 'corporate' || existingSi.owningCorporationID == player.corporationID)) {
                        si = existingSi;
                        si.itemCount += cnt;
                        si.itemData = ownership + '|' + mode;
                        si.owningPlayerName = game.player.playerName;
                        si.owningCorporationID = ownership == 'corporate' ? player.corporationID : 0;
                        si.owningCorporationName = ownership == 'corporate' ? player.corporationName : '';
                        usedExisting = true;
                        break;
                      }
                    }

                    if (!usedExisting) {
                      game.currentSector.sectorItems.add(si);
                    }

                    ship.fighters -= cnt;

                    player.turnsLeft -= usageTurns;
                    game.operationsDataOutOfDate = true;

                    game.showFlushbarMessage(context, 'FIGHTERS DEPLOYED! (' + usageTurns.toString() + ' TURN' + (usageTurns == 1 ? '' : 'S') + ' USED)');
                  } else {
                    game.showFlushbarMessage(context, 'UNABLE TO DEPLOY FIGHTERS.');
                  }

                  app.clearBanner();
                });
              });

              app.showBanner('DEPLOYING FIGHTERS...'); // NOTE: showBanner schedules a rebuildAll in the queue
            },
          );
          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildGameScreen();
        },
      ),
    );
  }

  void addFireMineDisruptorsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    bool hasItem = ship.hasInventory('itemMineDisruptor');
    int usageTurns = game.galaxy.getIntProperty('turnsToFireMineDistruptors');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'DISRUPTORS' : 'FIRE\nMINE\nDISRUPTORS',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasItem || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone,
        disabledClickMsg: !hasItem
            ? 'REQUIRES MINE DISRUPTOR'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : game.currentSector.isImperialSpace
                    ? 'CANNOT FIRE MINE DISRUPTORS IN IMPERIAL SPACE'
                    : game.currentSector.safeZone
                        ? 'CANNOT FIRE MINE DISRUPTORS IN SAFE ZONES'
                        : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/minedisruptor.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          List<int> warpButtons = [];

          for (Warp w in game.currentSector.warps) {
            warpButtons.add(w.sectorNumberTo);
          }

          game.customWidgetOverlay = DeployItemWithCountWidget(
            title: 'FIRE MINE DISRUPTORS (MAX: ' + ship.getInventoryCount('itemMineDisruptor').toString() + ')',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .65,
            sliderMin: 0,
            sliderMax: ship.getInventoryCount('itemMineDisruptor'),
            showOwnershipButtons: false,
            img: 'assets/images/minedisruptor.png',
            deployButtonName: 'FIRE',
            showWarpList: true,
            warps: warpButtons,
            deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
              if (btn == 'FIRE') {
                game.fireMineDisruptors(cnt, ownership, targetSector);

                game.showingCustomWidgetOverlay = false;
              }
            },
          );
          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildGameScreen();
        },
      ),
    );
  }

  void addAttackColonistsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (ship.currentPlanetID == 0) {
      return;
    }

    Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);

    if (planet == null || planet.npc) {
      return;
    }

    bool hasFighters = ship.fighters > 0;
    int usageTurns = shipClass.turnsPerWarp;
    int fightersToUse = 0;
    bool pveProtectedPlanet = isPveProtectedPlanet(planet);

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'ATTACK' : 'ATTACK\nCOLONISTS',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasFighters || player.turnsLeft < usageTurns || planet.totalColonists <= 0 || game.currentSector.isImperialSpace || game.currentSector.safeZone || pveProtectedPlanet,
        disabledClickMsg: !hasFighters
            ? 'YOU HAVE NO FIGHTERS'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : planet.totalColonists <= 0
                    ? 'NO COLONISTS TO ATTACK'
                    : game.currentSector.isImperialSpace
                        ? 'NO USING ARMS IN IMPERIAL SPACE'
                        : game.currentSector.safeZone
                            ? 'NO USING ARMS IN SAFE ZONES'
                            : pveProtectedPlanet
                                ? 'This planet is protected from colonist attacks in PvE mode.'
                            : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/attackcolonists.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'ARE YOU ABSOLUTELY CERTAIN, WITHOUT A SHRED OF DOUBT, THAT YOU WANT TO INITIATE AN INTERGALACTIC LASER TAG MATCH WITH THESE UNSUSPECTING COLONISTS?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              app.showCalculatorEntryDialog('HOW MANY FIGHTERS TO USE?\n(MIN: 1 / MAX: ' + player.currentShip.fighters.toInt().toString() + '):', '', true, player.currentShip.fighters.toInt().toString().length, player.currentShip.fighters.floor(), (btn, value) {
                if (btn.toLowerCase() == 'done') {
                  fightersToUse = int.parse(value);
                  setState(() {});
                  if (fightersToUse > 0) {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.attackColonists(game.activeGalaxyID, ship.shipID, planet.sectorNumber, ship.currentPlanetID, fightersToUse, (result) {
                        game.actionInProgress = false;

                        if (result == 'ROOKIE_BLOCK') {
                          app.showFlushbarMessage('YOU HAVE A FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT INITIATE ATTACKS.');
                        } else if (result == 'ROOKIE_PROTECTED_TARGET') {
                          app.showFlushbarMessage('THE PLANET\'S OWNER IS UNDER FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT BE ATTACKED.');
                        } else if (result != ProtocolCodes.FAILURE) {
                          List<String> parts = result.split(Constants.TW_SEPARATOR);
                          int fightersLost = int.parse(parts[0]);
                          int alignmentLost = int.parse(parts[1]);
                          int fuelColonistsLost = int.parse(parts[2]);
                          int organicsColonistsLost = int.parse(parts[3]);
                          int equipColonistsLost = int.parse(parts[4]);
                          int unassignedColonistsLost = int.parse(parts[5]);
                          int totalColonistsLost = fuelColonistsLost + organicsColonistsLost + equipColonistsLost + unassignedColonistsLost;

                          String populationMessage = 'COLONIST POPULATION DECREASED BY ' +
                              totalColonistsLost.toString() +
                              '!' +
                              '\nFIGHTERS LOST: ' +
                              fightersLost.toString() +
                              '\nALIGNMENT LOST: ' +
                              alignmentLost.toString() +
                              '\nFUEL COLONISTS LOST: ' +
                              fuelColonistsLost.toString() +
                              '\nORGANICS COLONISTS LOST: ' +
                              organicsColonistsLost.toString() +
                              '\nEQUIPMENT COLONISTS LOST: ' +
                              equipColonistsLost.toString() +
                              '\nUNASSIGNED COLONISTS LOST: ' +
                              unassignedColonistsLost.toString();

                          Widget scrollablePopulationContent = ScrollableCenterContentWidget(
                              'COLONIST POPULATION DECREASED',
                              null,
                              Padding(
                                padding: EdgeInsets.symmetric(horizontal: 20.0),
                                child: Text(populationMessage, style: TextStyle(color: Colors.white)),
                              ),
                              app.displayWidth * .7,
                              app.stageContentHeight * .5,
                              'CLOSE',
                              () => app.closeDialog());

                          app.showCustomWidgetDialog(scrollablePopulationContent, app.displayWidth * .7, app.stageContentHeight * .5);

                          Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);

                          player.turnsLeft -= usageTurns;
                          player.alignment -= alignmentLost;
                          ship.fighters -= fightersLost;

                          planet!.colonistsOnFuel -= fuelColonistsLost;
                          planet.colonistsOnOrganics -= organicsColonistsLost;
                          planet.colonistsOnEquipment -= equipColonistsLost;
                          planet.unassignedColonists -= unassignedColonistsLost;
                        }
                        app.clearBanner();
                      });
                    });

                    app.showBanner('THINNING POPULATION...');
                  }
                }
              }, false, 1);
            }
          }, topLeftImage: 'assets/images/attackcolonists.png', topRightImage: 'assets/images/attackcolonists.png', type: app.portraitDisplay ? 'fullScreen' : 'mediumLandscapeDialog');
        },
      ),
    );
  }

  void addDeployRedMatterDeviceButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (ship.currentPlanetID == 0) {
      return;
    }

    Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);

    if (planet == null || planet.npc) {
      return;
    }

    bool hasItem = ship.hasInventory('itemRedMatterDevice');
    int usageTurns = game.galaxy.getIntProperty('turnsToDeployRedMatterDevice');
    bool pveProtectedPlanet = isPveProtectedPlanet(planet);

    Inventory inv = ship.getInventoryItem('itemRedMatterDevice');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'DEPLOY RED' : 'DEPLOY RED\nMATTER DEVICE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasItem || player.turnsLeft < usageTurns || planet.redMatterDeviceDeployedBy > 0 || game.currentSector.isImperialSpace || game.currentSector.safeZone || planet.npc || pveProtectedPlanet,
        disabledClickMsg: !hasItem
            ? 'REQUIRES RED MATTER DEVICE'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : planet.redMatterDeviceDeployedBy > 0
                    ? 'RED MATTER DEVICE HAS ALREADY BEEN DEPLOYED ON THIS PLANET'
                    : game.currentSector.isImperialSpace
                        ? 'CANNOT DEPLOY RED MATTER DEVICE IN IMPERIAL SPACE'
                        : game.currentSector.safeZone
                            ? 'CANNOT DEPLOY RED MATTER DEVICE IN SAFE ZONES'
                            : pveProtectedPlanet
                                ? 'This planet is protected from red matter in PvE mode.'
                            : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'DEPLOY RED MATTER DEVICE ON THIS PLANET? THIS WILL DESTROY THE PLANET AND ALL ITS INHABITANTS!', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.deployRedMatterDevice(planet, inv);
            }
          }, topLeftImage: 'assets/images/redmatterdevice.png', topRightImage: 'assets/images/redmatterdevice.png');
        },
      ),
    );
  }

  void addDeactivateRedMatterDeviceButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (ship.currentPlanetID == 0) {
      return;
    }

    Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);

    if (planet == null || planet.npc) {
      return;
    }

    int usageTurns = game.galaxy.getIntProperty('turnsToDeactivateRedMatterDevice');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'DEACTIVATE RED' : 'DEACTIVATE\nRED MATTER\nDEVICE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: game.player.turnsLeft < usageTurns || planet.redMatterDeviceDeployedBy == 0,
        disabledClickMsg: planet.redMatterDeviceDeployedBy == 0 ? 'A RED MATTER DEVICE HAS NOT BEEN DEPLOYED ON THIS PLANET' : 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/icon_block.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'DEACTIVATE RED MATTER DEVICE?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.actionInProgress = true;

              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.deactivateRedMatterDevice(game.activeGalaxyID, ship.shipID, planet.sectorNumber, ship.currentPlanetID, (result) {
                  game.actionInProgress = false;

                  if (result == ProtocolCodes.SUCCESS) {
                    app.showBanner('RED MATTER DEVICE DEACTIVATED! (' + usageTurns.toString() + ' TURN' + (usageTurns == 1 ? '' : 'S') + ' USED)');

                    Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);
                    planet!.redMatterDeviceDeployedBy = 0;
                    planet.redMatterDeviceExplodes = DateTime(2000, 1, 0);

                    game.player.turnsLeft -= usageTurns;

                    app.galaxyManager.getUpdatedExperienceAndAlignment(game.activeGalaxyID);
                  }

                  app.clearBanner();
                });
              });

              app.showBanner('DEACTIVATING RED MATTER DEVICE...');
            }
          }, topLeftImage: 'assets/images/redmatterdevice.png', topRightImage: 'assets/images/redmatterdevice.png');
        },
      ),
    );
  }

  void addLaunchPhotonMissilesButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    if (shipClass.isShipClassAllowedToHaveItem('itemPhotonMissile')) {
      bool hasItem = ship.hasInventory('itemPhotonMissile');
      int usageTurns = game.galaxy.getIntProperty('turnsToLaunchPhotonMissile');

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'PHOTONS' : 'LAUNCH\nPHOTON\nMISSILES',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
          textAlign: TextAlign.center,
          margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
          disabled: !hasItem || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone,
          disabledClickMsg: !hasItem
              ? 'REQUIRES PHOTON MISSILE'
              : player.turnsLeft < usageTurns
                  ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                  : game.currentSector.isImperialSpace
                      ? 'CANNOT LAUNCH PHOTON MISSILES IN IMPERIAL SPACE'
                      : game.currentSector.safeZone
                          ? 'CANNOT LAUNCH PHOTON MISSILES IN SAFE ZONES'
                          : '',
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .9,
                  height: bh * .9,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  child: Image.asset('assets/images/photonmissile.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            List<int> warpButtons = [];

            for (Warp w in game.currentSector.warps) {
              warpButtons.add(w.sectorNumberTo);
            }

            game.customWidgetOverlay = DeployItemWithCountWidget(
              title: 'LAUNCH PHOTON MISSILES (MAX: ' + ship.getInventoryCount('itemPhotonMissile').toString() + ')',
              width: app.stageContentWidth * .65,
              height: app.stageContentHeight * .65,
              sliderMin: 0,
              sliderMax: ship.getInventoryCount('itemPhotonMissile'),
              img: 'assets/images/photonmissile.png',
              deployButtonName: 'LAUNCH',
              showWarpList: true,
              warps: warpButtons,
              deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                if (btn == 'LAUNCH') {
                  game.launchPhotonMissiles(cnt, ownership, targetSector);

                  game.showingCustomWidgetOverlay = false;
                }
              },
            );
            game.showingCustomWidgetOverlay = true;
            app.notifier.rebuildGameScreen();
          },
        ),
      );
    }
  }

  void addFireBloomMissileButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    bool hasItem = ship.hasInventory('itemBloomMissile');
    int usageTurns = game.galaxy.getIntProperty('turnsToFireBloomMissile');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'BLOOMS' : 'FIRE\nBLOOM\nMISSILE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasItem || player.turnsLeft < usageTurns || game.currentSector.isImperialSpace || game.currentSector.safeZone || game.currentSector.isProtectedSpace,
        disabledClickMsg: game.currentSector.isImperialSpace
            ? 'CANNOT FIRE BLOOM MISSILE IN IMPERIAL SPACE'
            : game.currentSector.safeZone
                ? 'CANNOT FIRE BLOOM MISSILE IN SAFE ZONES'
                : game.currentSector.isProtectedSpace
                    ? 'CANNOT FIRE BLOOM MISSILE IN PROTECTED SPACE'
                    : !hasItem
                        ? 'REQUIRES BLOOM MISSILE'
                        : player.turnsLeft < usageTurns
                            ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                            : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/bloommissile.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'FIRE BLOOM MISSILE?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.fireBloomMissile();
            }
          }, topLeftImage: 'assets/images/bloommissile.png', topRightImage: 'assets/images/bloommissile.png');
        },
      ),
    );
  }

  void addLaunchSubspaceProbeButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;

    bool hasItem = ship.hasInventory('itemSubspaceProbeMini') || ship.hasInventory('itemSubspaceProbeCarbon') || ship.hasInventory('itemSubspaceProbeNitro') || ship.hasInventory('itemSubspaceProbeBlade');
    int usageTurns = game.galaxy.getIntProperty('turnsToLaunchSubspaceProbe');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'PROBE' : 'LAUNCH\nPROBE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasItem || player.turnsLeft < usageTurns,
        disabledClickMsg: !hasItem
            ? 'REQUIRES SUBSPACE PROBE'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/subspaceprobenitro.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showCustomWidgetDialog(
            ProbeLaunchSelectorWidget(),
            app.displayWidth * .8,
            app.stageContentHeight * .8,
            false,
          );
        },
      ),
    );
  }

  void addRobCreditsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    int usageTurns = game.galaxy.getIntProperty('turnsToRobSteal');

    Port port = game.currentSector.port!;
    bool standardPort = port.portType == Constants.PORT_TYPE_STANDARD;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'ROB' : 'ROB\nCREDITS',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !standardPort || player.alignment > game.galaxy.getIntProperty('robStealAlignmentThreshold') || port.robbableCredits == 0 || player.turnsLeft < usageTurns,
        disabledClickMsg: !standardPort
            ? 'SPECIAL PORTS CANNOT BE ROBBED'
            : port.robbableCredits == 0
                ? 'PORT HAS NO CREDITS'
                : (player.alignment > game.galaxy.getIntProperty('robStealAlignmentThreshold') ? 'ALIGNMENT MUST BE AT OR BELOW ' + game.galaxy.getIntProperty('robStealAlignmentThreshold').toString() : 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'),
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/robcredits.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: 'ROB CREDITS',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .5,
            sliderMin: 0,
            sliderMax: port.robbableCredits,
            sliderLabel: '# CREDITS TO ROB' + (port.robbableCredits > 0 ? '' : ' (EMPTY)'),
            startValue: 0,
            sliderDisabled: port.robbableCredits == 0,
            minCombinedTotal: 1,
            img: 'assets/images/credit.png',
            doneButtonName: 'ROB',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              if (btn == 'ROB' && cnt > 0) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.robPortCredits(game.activeGalaxyID, game.player.currentShipID, port.portID, game.player.currentSectorNumber, cnt, (result) {
                    game.actionInProgress = false;

                    if (result.startsWith('SUCCESS')) {
                      player.turnsLeft -= game.galaxy.getIntProperty('turnsToRobSteal');
                      port.lastPlayerToSteal = game.activePlayerID;

                      int alignmentChange = int.parse(result.split(Constants.TW_SEPARATOR)[1]);
                      int experienceChange = int.parse(result.split(Constants.TW_SEPARATOR)[2]);
                      player.giveAlignmentAndExperience(alignmentChange, experienceChange);

                      ship.credits += cnt;
                      port.robbableCredits -= cnt;

                      int _robTurns = game.galaxy.getIntProperty('turnsToRobSteal');
                      app.showFlushbarMessage('HEIST COMPLETE! (' + _robTurns.toString() + ' TURN' + (_robTurns == 1 ? '' : 'S') + ' USED)');
                    } else if (result.startsWith('FAIL')) {
                      player.turnsLeft -= game.galaxy.getIntProperty('turnsToRobSteal');
                      port.lastPlayerToSteal = game.activePlayerID;

                      /*

                        return "FAIL"0
                        + Constants.TW_SEPARATOR + alignmentChange 1
                        + Constants.TW_SEPARATOR + experienceChange2
                        + Constants.TW_SEPARATOR + fuelLost3
                        + Constants.TW_SEPARATOR + organicsLost4
                        + Constants.TW_SEPARATOR + equipmentLost5
                        + Constants.TW_SEPARATOR + colonistsLost6
                        + Constants.TW_SEPARATOR + shieldsLost7
                        + Constants.TW_SEPARATOR + fightersLost8
                        + Constants.TW_SEPARATOR + emptyHoldsLost9
                        + Constants.TW_SEPARATOR + creditsLost;10
                        */

                      List<String> farr = result.split(Constants.TW_SEPARATOR);

                      int alignmentChange = int.parse(farr[1]);
                      int experienceChange = int.parse(farr[2]);
                      player.giveAlignmentAndExperience(alignmentChange, experienceChange);

                      ship.fuelHolds -= int.parse(farr[3]);
                      ship.organicsHolds -= int.parse(farr[4]);
                      ship.equipmentHolds -= int.parse(farr[5]);
                      ship.colonistHolds -= int.parse(farr[6]);
                      ship.shields -= int.parse(farr[7]);
                      ship.fighters -= int.parse(farr[8]);
                      ship.totalHolds -= int.parse(farr[9]);
                      ship.credits -= int.parse(farr[10]);

                      if (port.portType == Constants.PORT_TYPE_STANDARD) {
                        port.fuelOnPort += int.parse(farr[3]);
                        port.organicsOnPort += int.parse(farr[4]);
                        port.equipmentOnPort += int.parse(farr[5]);
                        // we don't add colonists back to the port - they are sent home to Terra

                        // standard ports don't sell shields, fighters, or holds, so they immediately sell them and take credits
                        port.robbableCredits += int.parse(farr[6]) * game.galaxy.getIntProperty('holdsBasePrice'); // we sell colonist holds and return the colonists to terra
                        port.robbableCredits += int.parse(farr[7]) * game.galaxy.getIntProperty('shieldsBasePrice');
                        port.robbableCredits += int.parse(farr[8]) * game.galaxy.getIntProperty('fightersBasePrice');
                        port.robbableCredits += int.parse(farr[9]) * game.galaxy.getIntProperty('holdsBasePrice');
                      }

                      port.robbableCredits += int.parse(farr[10]);

                      int _robFailTurns = game.galaxy.getIntProperty('turnsToRobSteal');
                      app.showFlushbarMessage('YOU WERE BUSTED! DO NOT COME BACK! (' + _robFailTurns.toString() + ' TURN' + (_robFailTurns == 1 ? '' : 'S') + ' USED)');
                    } else {
                      app.showFlushbarMessage('UNABLE TO ROB PORT.');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('ROBBING PORT...');
              }
            },
          );

          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addStealHoldsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    int usageTurns = game.galaxy.getIntProperty('turnsToRobSteal');

    Port port = game.currentSector.port!;
    bool standardPort = port.portType == Constants.PORT_TYPE_STANDARD;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'STEAL' : 'STEAL\nHOLDS',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !standardPort || player.alignment > game.galaxy.getIntProperty('robStealAlignmentThreshold') || player.turnsLeft < usageTurns,
        disabledClickMsg: !standardPort
            ? 'SPECIAL PORTS CANNOT BE STOLEN FROM'
            : player.alignment > game.galaxy.getIntProperty('robStealAlignmentThreshold')
            ? 'ALIGNMENT MUST BE AT OR BELOW ' + game.galaxy.getIntProperty('robStealAlignmentThreshold').toString()
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS (REQUIRES ' + usageTurns.toString() + ')'
                : game.currentSector.territoryID == 1
                    ? ''
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/stealholds.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: 'STEAL HOLDS (MAX: ' + ship.emptyHolds.toString() + ')',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .75,
            sliderLabel: 'FUEL TO ROB' + (port.fuelOnPort > 0 ? '' : ' (EMPTY)'),
            sliderMin: 0,
            sliderMax: port.fuelOnPort > 0 ? port.fuelOnPort : 100,
            startValue: 0,
            sliderDisabled: port.fuelOnPort == 0,
            slider2Active: true,
            slider2Label: 'ORGANICS TO ROB' + (port.organicsOnPort > 0 ? '' : ' (EMPTY)'),
            slider2Min: 0,
            slider2Max: port.organicsOnPort > 0 ? port.organicsOnPort : 100,
            start2Value: 0,
            slider2Disabled: port.organicsOnPort == 0,
            slider3Active: true,
            slider3Label: 'EQUIPMENT TO ROB' + (port.equipmentOnPort > 0 ? '' : ' (EMPTY)'),
            slider3Min: 0,
            slider3Max: port.equipmentOnPort > 0 ? port.equipmentOnPort : 100,
            start3Value: 0,
            slider3Disabled: port.equipmentOnPort == 0,
            img: 'assets/images/credit.png',
            maxCombinedTotal: ship.emptyHolds,
            minCombinedTotal: 1,
            doneButtonName: 'STEAL',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              if (btn == 'STEAL' && (cnt > 0 || cnt2 > 0 || cnt3 > 0)) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.stealPortHolds(game.activeGalaxyID, game.player.currentShipID, port.portID, game.player.currentSectorNumber, cnt, cnt2, cnt3, (result) {
                    game.actionInProgress = false;

                    if (result.startsWith('SUCCESS')) {
                      player.turnsLeft -= game.galaxy.getIntProperty('turnsToRobSteal');
                      port.lastPlayerToSteal = game.activePlayerID;

                      int alignmentChange = int.parse(result.split(Constants.TW_SEPARATOR)[1]);
                      int experienceChange = int.parse(result.split(Constants.TW_SEPARATOR)[2]);
                      player.giveAlignmentAndExperience(alignmentChange, experienceChange);

                      ship.fuelHolds += cnt;
                      ship.organicsHolds += cnt2;
                      ship.equipmentHolds += cnt3;

                      port.fuelOnPort -= cnt;
                      port.organicsOnPort -= cnt2;
                      port.equipmentOnPort -= cnt3;

                      int _stealTurns = game.galaxy.getIntProperty('turnsToRobSteal');
                      app.showFlushbarMessage('HEIST COMPLETE! (' + _stealTurns.toString() + ' TURN' + (_stealTurns == 1 ? '' : 'S') + ' USED)');
                    } else if (result.startsWith('FAIL')) {
                      player.turnsLeft -= game.galaxy.getIntProperty('turnsToRobSteal');
                      port.lastPlayerToSteal = game.activePlayerID;

                      /*

                        return "FAIL"0
                        + Constants.TW_SEPARATOR + alignmentChange 1
                        + Constants.TW_SEPARATOR + experienceChange2
                        + Constants.TW_SEPARATOR + fuelLost3
                        + Constants.TW_SEPARATOR + organicsLost4
                        + Constants.TW_SEPARATOR + equipmentLost5
                        + Constants.TW_SEPARATOR + colonistsLost6
                        + Constants.TW_SEPARATOR + emptyHoldsLost7
                        */

                      List<String> farr = result.split(Constants.TW_SEPARATOR);

                      int alignmentChange = int.parse(farr[1]);
                      int experienceChange = int.parse(farr[2]);
                      player.giveAlignmentAndExperience(alignmentChange, experienceChange);

                      ship.fuelHolds -= int.parse(farr[3]);
                      ship.organicsHolds -= int.parse(farr[4]);
                      ship.equipmentHolds -= int.parse(farr[5]);
                      ship.colonistHolds -= int.parse(farr[6]);
                      ship.totalHolds -= int.parse(farr[7]);

                      if (port.portType == Constants.PORT_TYPE_STANDARD) {
                        port.fuelOnPort += int.parse(farr[3]);
                        port.organicsOnPort += int.parse(farr[4]);
                        port.equipmentOnPort += int.parse(farr[5]);

                        port.robbableCredits += int.parse(farr[6]) * game.galaxy.getIntProperty('holdsBasePrice');
                        port.robbableCredits += int.parse(farr[7]) * game.galaxy.getIntProperty('holdsBasePrice');
                      }

                      int _stealFailTurns = game.galaxy.getIntProperty('turnsToRobSteal');
                      app.showFlushbarMessage('YOU WERE BUSTED! DO NOT COME BACK! (' + _stealFailTurns.toString() + ' TURN' + (_stealFailTurns == 1 ? '' : 'S') + ' USED)');
                    } else {
                      app.showFlushbarMessage('UNABLE TO ROB PORT.');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('ROBBING PORT...');
              }
            },
          );

          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addWithdrawPortOwnerProfitButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;
    Player player = game.player;
    Ship ship = player.currentShip;
    Port port = game.currentSector.port!;
    bool isOwner = port.owningPlayerID == player.playerID;
    int maximum = port.ownerProfitCredits;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'PROFIT' : 'WITHDRAW\nPROFIT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !isOwner || maximum <= 0,
        disabledClickMsg: !isOwner ? 'ONLY THE PORT OWNER CAN WITHDRAW PROFIT' : 'NO OWNER PROFIT IS AVAILABLE',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/credit.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: 'WITHDRAW OWNER PROFIT',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .5,
            sliderMin: 0,
            sliderMax: maximum,
            sliderLabel: 'CREDITS TO BANK',
            startValue: 0,
            sliderDisabled: maximum <= 0,
            minCombinedTotal: 1,
            img: 'assets/images/credit.png',
            doneButtonName: 'WITHDRAW',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              if (btn == 'WITHDRAW' && cnt > 0) {
                game.actionInProgress = true;
                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.withdrawPortOwnerProfit(game.activeGalaxyID, ship.shipID, port.portID, game.player.currentSectorNumber, cnt, (result) {
                    game.actionInProgress = false;
                    if (result == ProtocolCodes.SUCCESS) {
                      port.ownerProfitCredits -= cnt;
                      player.bankCredits += cnt;
                      app.showFlushbarMessage('OWNER PROFIT DEPOSITED IN BANK');
                    } else {
                      app.showFlushbarMessage('UNABLE TO WITHDRAW OWNER PROFIT');
                    }
                    app.clearBanner();
                    app.notifier.rebuildGameScreen();
                  });
                });
              }
            },
          );
          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addPendingCommissionHistoryButton(List<Widget> widgets) {
    Player player = game.player;
    Port port = game.currentSector.port!;
    if (port.owningPlayerID != player.playerID) {
      return;
    }

    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;
    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'HISTORY' : 'COMMISSION\nHISTORY',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        clickFn: () {
          app.galaxyManager.getPendingPortCommissionHistory(game.activeGalaxyID, port.portID, (result) {
            if (result == ProtocolCodes.FAILURE || result == ProtocolCodes.SESSION_EXPIRED) {
              app.showFlushbarMessage('UNABLE TO LOAD COMMISSION HISTORY');
              return;
            }

            try {
              List<dynamic> rows = jsonDecode(result);
              String text = rows.isEmpty
                  ? 'No pending commission records.'
                  : rows.take(12).map((dynamic row) {
                      String status = row['resolvedAt'] == null ? 'PENDING' : 'RESOLVED';
                      return '${row['legType']}  \$${row['commissionAmount']}  $status';
                    }).join('\n');
              app.showSimpleDialog('COMMISSION HISTORY', text, ['CLOSE'], (btn) {});
            } catch (e) {
              app.showFlushbarMessage('UNABLE TO READ COMMISSION HISTORY');
            }
          });
        },
      ),
    );
  }

  void addUpgradePortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    int upgradeCost = game.galaxy.getIntProperty('portUpgradeCost');
    Port port = game.currentSector.port!;
    bool standardPort = port.portType == Constants.PORT_TYPE_STANDARD;
    // 20% owner discount
    bool isOwner = port.owningPlayerID == game.player.playerID;
    int baseCost = upgradeCost;
    if (isOwner) {
      upgradeCost = (upgradeCost * 0.80).toInt();
    }
    int maxPortUpgradeDays = game.galaxy.getIntProperty('maxPortUpgradeDays', 30);
    int maxPortUpgradesPerPurchase = game.galaxy.getIntProperty('maxPortUpgradesPerPurchase', 5);
    int pendingUpgradeDays = (port.pendingUpgrades + port.pendingFuelUpgrades + port.pendingOrganicsUpgrades + port.pendingEquipmentUpgrades).ceil();
    int availableUpgradeDays = maxPortUpgradeDays - pendingUpgradeDays;

    int maxUpgrades = (ship.credits / upgradeCost).floor();
    if (maxUpgrades > maxPortUpgradesPerPurchase) {
      maxUpgrades = maxPortUpgradesPerPurchase;
    }
    if (maxUpgrades > availableUpgradeDays) {
      maxUpgrades = availableUpgradeDays;
    }
    if (port.portBuildDaysRemaining > 0) {
      maxUpgrades = 0;
    }
    if (maxUpgrades < 0) {
      maxUpgrades = 0;
    }

    int turnsNeeded = game.galaxy.getIntProperty('turnsToUpgradePort');

    String upgradeTitle = 'UPGRADE PORT (MAX: ' + maxUpgrades.toString() + ' TOTAL @ \$' + upgradeCost.toString() + 'ea)';
    if (isOwner) {
      upgradeTitle = 'UPGRADE PORT (MAX: ' + maxUpgrades.toString() + ' TOTAL @ \$' + upgradeCost.toString() + 'ea — 20% OWNER DISCOUNT)';
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'UPGRADE PORT' : 'UPGRADE\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !standardPort || player.currentShip.credits < upgradeCost || game.player.turnsLeft < turnsNeeded || maxUpgrades <= 0 || port.portBuildDaysRemaining > 0,
        disabledClickMsg: !standardPort
            ? 'SPECIAL PORTS CANNOT BE UPGRADED'
            : player.currentShip.credits < upgradeCost
            ? 'NOT ENOUGH CREDITS (\$' + upgradeCost.toString() + ' NEEDED)'
            : game.player.turnsLeft < turnsNeeded
                ? 'NOT ENOUGH TURNS (REQUIRES ' + turnsNeeded.toString() + ')'
                : port.portBuildDaysRemaining > 0
                    ? 'PORT IS STILL UNDER CONSTRUCTION'
                    : maxUpgrades <= 0
                        ? 'PORT UPGRADE QUEUE FULL (' + maxPortUpgradeDays.toString() + ' DAYS MAX)'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/uparrowgreen.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: upgradeTitle,
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .75,
            sliderMin: 0,
            sliderMax: maxUpgrades,
            sliderLabel: 'FUEL LEVELS',
            startValue: 0,
            sliderDisabled: false,
            slider2Active: true,
            slider2Label: 'ORGANICS LEVELS',
            slider2Min: 0,
            slider2Max: maxUpgrades,
            start2Value: 0,
            slider2Disabled: false,
            slider3Active: true,
            slider3Label: 'EQUIPMENT LEVELS',
            slider3Min: 0,
            slider3Max: maxUpgrades,
            start3Value: 0,
            slider3Disabled: false,
            maxCombinedTotal: maxUpgrades,
            minCombinedTotal: 1,
            img: 'assets/images/credit.png',
            doneButtonName: 'UPGRADE',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              int totalUpgrades = cnt + cnt2 + cnt3;

              if (btn == 'UPGRADE' && totalUpgrades > 0) {
                int totalCost = totalUpgrades * upgradeCost;
                String costLine = 'COST: \$' + totalCost.toString() + ' (\$' + upgradeCost.toString() + 'ea)';
                if (isOwner) {
                  costLine += ' (20% OWNER DISCOUNT)';
                }
                String confirmMessage = 'FUEL LEVELS: ' + cnt.toString() + '\n'
                    'ORGANICS LEVELS: ' + cnt2.toString() + '\n'
                    'EQUIPMENT LEVELS: ' + cnt3.toString() + '\n'
                    'TOTAL UPGRADES: ' + totalUpgrades.toString() + '\n'
                    + costLine + '\n'
                    'TURNS: ' + turnsNeeded.toString();

                app.showSimpleDialog('UPGRADE PORT?', confirmMessage, ['YES', 'NO'], (confirmBtn) {
                  if (confirmBtn != 'YES') {
                    return;
                  }

                  game.actionInProgress = true;

                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                    app.galaxyManager.upgradePort(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, cnt, cnt2, cnt3, (result) {
                      game.actionInProgress = false;

                      if (result.startsWith('SUCCESS')) {
                        Port port = game.currentSector.port!;

                        port.pendingFuelUpgrades += cnt;
                        port.pendingOrganicsUpgrades += cnt2;
                        port.pendingEquipmentUpgrades += cnt3;
                        ship.credits -= totalCost;

                        game.player.alignment += int.parse(result.split('|')[1]);
                        game.player.experience += int.parse(result.split('|')[2]);
                        game.player.turnsLeft -= turnsNeeded;

                        app.showFlushbarMessage('UPGRADE STARTED! PORT WILL APPLY 1 TARGETED LEVEL PER DAY. (' + turnsNeeded.toString() + ' TURN' + (turnsNeeded == 1 ? '' : 'S') + ' USED)');
                      } else {
                        app.showFlushbarMessage('UNABLE TO UPGRADE PORT');
                      }

                      app.clearBanner();
                    });
                  });

                  app.showBanner('UPGRADING...');
                }, type: 'largeLandscapeDialog', contentAlignment: Alignment.topCenter, contentTextAlign: TextAlign.left);
              }
            },
          );

          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addUpgradeSecurityButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (!game.currentSector.hasPort) {
      return;
    }

    Player player = game.player;
    Ship ship = game.player.currentShip;

    int upgradeCost = game.galaxy.getIntProperty('portSecurityUpgradeCost');
    int maxUpgrades = (ship.credits / upgradeCost).floor();

    Port port = game.currentSector.port!;
    bool standardPort = port.portType == Constants.PORT_TYPE_STANDARD;

    if (maxUpgrades > (50 - port.portSecurityLevel)) {
      maxUpgrades = (50 - port.portSecurityLevel);
    }
    if (port.portBuildDaysRemaining > 0) {
      maxUpgrades = 0;
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'UPGRADE SECURITY' : 'UPGRADE\nSECURITY',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !standardPort || player.currentShip.credits < upgradeCost || port.portSecurityLevel >= 50 || port.portBuildDaysRemaining > 0,
        disabledClickMsg: !standardPort
            ? 'SPECIAL PORTS CANNOT BE UPGRADED'
            : player.currentShip.credits < upgradeCost
            ? 'NOT ENOUGH CREDITS (\$' + upgradeCost.toString() + ' NEEDED)'
            : port.portSecurityLevel >= 50
                ? 'MAX SECURITY LEVEL REACHED'
                : port.portBuildDaysRemaining > 0
                    ? 'PORT IS STILL UNDER CONSTRUCTION'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/badge4.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: 'UPGRADE SECURITY (MAX: ' + maxUpgrades.toString() + ' @ \$' + upgradeCost.toString() + 'ea)',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .5,
            sliderMin: 0,
            sliderMax: maxUpgrades,
            sliderLabel: 'LEVELS TO UPGRADE',
            startValue: 0,
            sliderDisabled: false,
            minCombinedTotal: 1,
            img: 'assets/images/credit.png',
            doneButtonName: 'UPGRADE',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              if (btn == 'UPGRADE' && cnt > 0) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.upgradePortSecurity(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, cnt, (result) {
                    game.actionInProgress = false;

                    if (result.startsWith('SUCCESS')) {
                      Port port = game.currentSector.port!;

                      port.portSecurityLevel += cnt;
                      ship.credits -= (cnt * upgradeCost);

                      game.player.alignment += int.parse(result.split('|')[1]);
                      game.player.experience += int.parse(result.split('|')[2]);

                      app.showFlushbarMessage('ADDITIONAL SECURITY HIRED!');
                    } else {
                      app.showFlushbarMessage('UNABLE TO UPGRADE PORT SECURITY');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('UPGRADING...');
              }
            },
          );

          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addUpgradeDefenseButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (!game.currentSector.hasPort) {
      return;
    }

    Player player = game.player;
    Ship ship = game.player.currentShip;

    int upgradeCost = game.galaxy.getIntProperty('portDefenseUpgradeCost');
    int maxUpgrades = (ship.credits / upgradeCost).floor();

    Port port = game.currentSector.port!;
    bool standardPort = port.portType == Constants.PORT_TYPE_STANDARD;

    if (maxUpgrades > (50 - port.portDefenseLevel)) {
      maxUpgrades = (50 - port.portDefenseLevel);
    }
    if (port.portBuildDaysRemaining > 0) {
      maxUpgrades = 0;
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'UPGRADE DEFENSE' : 'UPGRADE\nDEFENSE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !standardPort || player.currentShip.credits < upgradeCost || port.portDefenseLevel >= 50 || port.portBuildDaysRemaining > 0,
        disabledClickMsg: !standardPort
            ? 'SPECIAL PORTS CANNOT BE UPGRADED'
            : player.currentShip.credits < upgradeCost
            ? 'NOT ENOUGH CREDITS (\$' + upgradeCost.toString() + ' NEEDED)'
            : port.portDefenseLevel >= 50
                ? 'MAX DEFENSE LEVEL REACHED'
                : port.portBuildDaysRemaining > 0
                    ? 'PORT IS STILL UNDER CONSTRUCTION'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/fighters.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          game.customWidgetOverlay = SetNumberWithSliderWidget(
            title: 'UPGRADE DEFENSE (MAX: ' + maxUpgrades.toString() + ' @ \$' + upgradeCost.toString() + 'ea)',
            width: app.stageContentWidth * .65,
            height: app.stageContentHeight * .5,
            sliderMin: 0,
            sliderMax: maxUpgrades,
            sliderLabel: '% TO UPGRADE',
            startValue: 0,
            sliderDisabled: false,
            minCombinedTotal: 1,
            img: 'assets/images/credit.png',
            doneButtonName: 'UPGRADE',
            callbackFn: (btn, cnt, cnt2, cnt3) {
              if (btn == 'UPGRADE' && cnt > 0) {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.upgradePortDefense(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, cnt, (result) {
                    game.actionInProgress = false;

                    if (result.startsWith('SUCCESS')) {
                      Port port = game.currentSector.port!;

                      port.portDefenseLevel += cnt;
                      ship.credits -= (cnt * upgradeCost);

                      game.player.alignment += int.parse(result.split('|')[1]);
                      game.player.experience += int.parse(result.split('|')[2]);

                      app.showFlushbarMessage('ADDITIONAL DEFENSE BOTS PURCHASED!');
                    } else {
                      app.showFlushbarMessage('UNABLE TO UPGRADE PORT DEFENSE');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('UPGRADING...');
              }
            },
          );

          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addBuyPortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Ship ship = game.player.currentShip;

    int portValue = game.currentSector.hasPort ? game.currentSector.port!.portValue : 0;

    int turnsNeeded = game.galaxy.getIntProperty('turnsToBuyPort');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'BUY PORT' : 'BUY\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort ||
            (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID > 0) ||
            (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD) ||
            ship.credits < portValue ||
            game.player.turnsLeft < turnsNeeded ||
            game.currentSector.isImperialSpace ||
            game.currentSector.safeZone,
        disabledClickMsg: !game.currentSector.hasPort
            ? 'NO PORT TO BUY'
            : (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID > 0)
                ? 'PORT IS ALREADY OWNED'
                : (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD)
                    ? 'SPECIAL PORTS CANNOT BE OWNED'
                    : ship.credits < portValue
                        ? 'NOT ENOUGH CREDITS (\$' + portValue.toString() + ' NEEDED)'
                        : game.player.turnsLeft < turnsNeeded
                            ? 'NOT ENOUGH TURNS (REQUIRES ' + turnsNeeded.toString() + ')'
                            : game.currentSector.isImperialSpace || game.currentSector.safeZone
                                ? 'CANNOT BUY PORTS IN IMPERIAL SPACE OR SAFE ZONES'
                                : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .65,
                      height: bh * .65,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/handshake.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'BUY ' + game.currentSector.port!.portName.toString() + ' FOR \$' + portValue.toString() + '? THE VALUE OF THIS PORT WILL BE ADDED TO YOUR TOTAL WEALTH.', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.actionInProgress = true;

              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.buyPort(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, (result) {
                  game.actionInProgress = false;

                  if (result.startsWith('SUCCESS')) {
                    Port port = game.currentSector.port!;

                    ship.credits -= port.portValue;
                    port.owningPlayerID = game.activePlayerID;

                    game.player.alignment += int.parse(result.split('|')[1]);
                    game.player.experience += int.parse(result.split('|')[2]);
                    game.player.turnsLeft -= turnsNeeded;

                    List<Port>? ports = SectorumApp.instance.game.operationsData.containsKey('ports') ? SectorumApp.instance.game.operationsData['ports']! : null;
                    if (ports != null) {
                      if (ports.where((p) => p.portID == port.portID).isEmpty) {
                        ports.add(port);
                      }
                    }

                    game.operationsDataOutOfDate = true;

                    app.showFlushbarMessage('PURCHASE COMPLETE! (' + turnsNeeded.toString() + ' TURN' + (turnsNeeded == 1 ? '' : 'S') + ' USED)');

                    app.notifier.rebuildAll();
                  } else {
                    app.showFlushbarMessage('UNABLE TO BUY PORT');
                  }

                  app.clearBanner();
                });
              });

              app.showBanner('BUYING PORT...');
            }
          }, topLeftImage: 'assets/images/map/spacestation.png', topRightImage: 'assets/images/map/spacestation.png');
        },
      ),
    );
  }

  void addSellPortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Ship ship = game.player.currentShip;

    int portValue = game.currentSector.hasPort ? game.currentSector.port!.portValue : 0;
    int saleValue = (portValue * (game.galaxy.getDoubleProperty('portSaleFactor') / 100.0)).floor();

    int turnsNeeded = game.galaxy.getIntProperty('turnsToSellPort');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'SELL PORT' : 'SELL\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort || (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID != game.activePlayerID) || (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD) || game.player.turnsLeft < turnsNeeded,
        disabledClickMsg: !game.currentSector.hasPort
            ? 'NO PORT TO SELL'
            : (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID != game.activePlayerID)
                ? 'YOU DO NOT OWN THIS PORT'
                : (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD)
                    ? 'SPECIAL PORTS CANNOT BE OWNED'
                    : game.player.turnsLeft < turnsNeeded
                        ? 'NOT ENOUGH TURNS (REQUIRES ' + turnsNeeded.toString() + ')'
                        : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .65,
                      height: bh * .65,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/handshakered.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'SELL ' + game.currentSector.port!.portName.toString() + ' FOR \$' + saleValue.toString() + '?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.actionInProgress = true;

              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.sellPort(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, (result) {
                  game.actionInProgress = false;

                  if (result.startsWith('SUCCESS')) {
                    Port port = game.currentSector.port!;

                    ship.credits += saleValue;
                    port.owningPlayerID = 0;
                    game.player.turnsLeft -= turnsNeeded;

                    game.player.alignment += int.parse(result.split('|')[1]);
                    game.player.experience += int.parse(result.split('|')[2]);

                    List<Port>? ports = SectorumApp.instance.game.operationsData.containsKey('ports') ? SectorumApp.instance.game.operationsData['ports']! : null;
                    if (ports != null) {
                      ports.removeWhere((p) => p.portID == port.portID);
                    }

                    game.operationsDataOutOfDate = true;

                    app.showFlushbarMessage('SALE COMPLETE! (' + turnsNeeded.toString() + ' TURN' + (turnsNeeded == 1 ? '' : 'S') + ' USED)');

                    app.notifier.rebuildAll();
                  } else {
                    app.showFlushbarMessage('UNABLE TO SELL PORT');
                  }

                  app.clearBanner();
                });
              });

              app.showBanner('SELLING PORT...');
            }
          }, topLeftImage: 'assets/images/map/spacestation.png', topRightImage: 'assets/images/map/spacestation.png');
        },
      ),
    );
  }

  void addRepairShipsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;
    double repairCostFactor = game.player.currentShip.hasInventory('artifactStellarForge') ? 0.1 : 0.2; // Adjust the factor as needed

    Ship ship = game.player.currentShip;

    // this button only shows up at the stardock shipyards
    // the list of ships will include any ships at port with you and in space (NOT planets)
    List<Ship> disabledShips = game.currentSectorShips.where((s) => s.owningPlayerID == game.activePlayerID && !s.piloted && s.currentPlanetID == 0 && s.disabled).toList();

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'REPAIR' : 'REPAIR\nDISABLED\nSHIPS (' + disabledShips.length.toString() + ')',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort || game.currentSector.port!.portType != Constants.PORT_TYPE_STARDOCK || disabledShips.isEmpty,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/ships/ships.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .65,
                      height: bh * .65,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/icon_build.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showCustomWidgetDialog(
              Container(
                width: app.displayWidth * .8,
                height: app.stageContentHeight * .8,
                padding: EdgeInsets.all(app.standardPadding * 4),
                child: Center(
                  child: Container(
                    width: app.displayWidth * .7,
                    height: app.stageContentHeight * .7,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: app.displayWidth * .7,
                          height: app.stageContentHeight * .1,
                          child: Center(
                            child: Text('REPAIR DISABLED SHIP' + (disabledShips.length > 1 ? '(S)' : ''), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                          ),
                          //color: Colors.red,
                        ),
                        Expanded(
                          child: Container(
                            width: app.displayWidth * .7,
                            //color: Colors.green,
                            child: Center(
                              child: Row(
                                mainAxisAlignment: MainAxisAlignment.center,
                                children: [
                                  for (Ship ship in disabledShips)
                                    MouseRegion(
                                      cursor: game.player.currentShip.credits >= (ship.shipClass.shipBaseCost * repairCostFactor).floor() ? SystemMouseCursors.click : SystemMouseCursors.basic,
                                      child: GestureDetector(
                                        onTap: () {
                                          if (game.player.currentShip.credits < (ship.shipClass.shipBaseCost * repairCostFactor).floor()) {
                                            app.showFlushbarMessage('YOU DO NOT HAVE ENOUGH CREDITS TO REPAIR THIS SHIP');
                                            return;
                                          }

                                          app.showSimpleDialog('CONFIRM', 'REPAIR ' + (ship.shipName.toLowerCase().startsWith('the') ? '' : 'THE ') + ship.shipName.toUpperCase() + ' FOR \$' + (ship.shipClass.shipBaseCost * repairCostFactor).floor().toString() + '?', ['YES', 'NO'], (btn) {
                                            if (btn == 'YES') {
                                              game.actionInProgress = true;

                                              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                                app.galaxyManager.repairShip(game.activeGalaxyID, ship.shipID, game.currentSectorNumber, (result) {
                                                  game.actionInProgress = false;

                                                  if (result == ProtocolCodes.SUCCESS) {
                                                    game.player.currentShip.credits -= (ship.shipClass.shipBaseCost * repairCostFactor).floor();
                                                    ship.disabled = false;

                                                    app.showFlushbarMessage('SHIP REPAIRED!');

                                                    app.closeDialog(false);
                                                  } else {
                                                    app.showFlushbarMessage('UNABLE TO REPAIR SHIP');
                                                  }

                                                  app.clearBanner();
                                                });
                                              });

                                              app.showBanner('REPAIRING SHIP...');
                                            }
                                          }, useDialog2: true);
                                        },
                                        child: Container(
                                          width: app.displayWidth * .3,
                                          height: app.displayHeight * .6,
                                          margin: EdgeInsets.all(app.standardPadding * 2),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.center,
                                            children: [
                                              Text(ship.shipName, style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                              SizedBox(height: app.standardPadding),
                                              Container(
                                                width: app.displayWidth * .075,
                                                height: app.displayWidth * .075,
                                                decoration: BoxDecoration(
                                                  border: Border.all(width: 1.0, color: Colors.white54),
                                                ),
                                                child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false)),
                                              ),
                                              SizedBox(height: app.standardPadding),
                                              Text(ship.shipClass.name.toUpperCase(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                              SizedBox(height: app.standardPadding),
                                              Text('REPAIR COST:\n\$' + (ship.shipClass.shipBaseCost * repairCostFactor).floor().toString(),
                                                  textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: (game.player.currentShip.credits >= (ship.shipClass.shipBaseCost * repairCostFactor).floor()) ? Colors.white : Colors.red)),
                                            ],
                                          ),
                                        ),
                                      ),
                                    ),
                                ],
                              ),
                            ),
                          ),
                        ),
                        Container(
                          width: app.displayWidth * .7,
                          height: app.stageContentHeight * .1,
                          //color: Colors.blue,
                          child: Center(
                            child: Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                AppButtonWidget(
                                  'CLOSE',
                                  width: app.displayWidth * .2,
                                  height: app.displayWidth * .2 * .25,
                                  clickFn: () {
                                    app.closeDialog();
                                  },
                                ),
                              ],
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              app.displayWidth * .8,
              app.stageContentHeight * .8);
        },
      ),
    );
  }

  void addSellShipsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Ship ship = game.player.currentShip;

    // this button only shows up at the stardock shipyards
    // the list of ships will include any ships at port with you and in space (NOT planets)
    List<Ship> unmannedShips = game.currentSectorShips.where((s) => s.owningPlayerID == game.activePlayerID && !s.piloted && s.currentPlanetID == 0).toList();

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'SELL SHIPS' : 'SELL\nUNMANNED\nSHIPS (' + unmannedShips.length.toString() + ')',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort || game.currentSector.port!.portType != Constants.PORT_TYPE_STARDOCK || unmannedShips.isEmpty,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/ships/ships.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .65,
                      height: bh * .65,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/handshakered.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showCustomWidgetDialog(
              Container(
                width: app.displayWidth * .8,
                height: app.stageContentHeight * .8,
                padding: EdgeInsets.all(app.standardPadding * 4),
                child: Center(
                  child: Container(
                    width: app.displayWidth * .7,
                    height: app.stageContentHeight * .7,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: app.displayWidth * .7,
                          height: app.stageContentHeight * .1,
                          child: Center(
                            child: Text('SELL UNMANNED SHIP' + (unmannedShips.length > 1 ? '(S)' : ''), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                          ),
                          //color: Colors.red,
                        ),
                        Expanded(
                          child: Container(
                            width: app.displayWidth * .7,
                            //color: Colors.green,
                            child: Center(
                              child: Row(
                                mainAxisAlignment: MainAxisAlignment.center,
                                children: [
                                  for (Ship ship in unmannedShips)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          final bool hasCargo = ship.usedHolds > 0 || ship.inventory.isNotEmpty;
                                          final String contentsWarning = ship.credits > 0 || hasCargo
                                              ? (ship.credits > 0 ? ' CARRIED CREDITS: \$' + ship.credits.toString() + ' WILL BE ADDED TO THE PAYOUT.' : '') + (hasCargo ? ' REMAINING CARGO OR INVENTORY MAY BE LOST.' : '')
                                              : '';
                                          app.showSimpleDialog('CONFIRM', 'SELL ' + (ship.shipName.toLowerCase().startsWith('the') ? '' : 'THE ') + ship.shipName.toUpperCase() + ' FOR \$' + (ship.shipClass.shipBaseCost * .5).floor().toString() + '?' + contentsWarning, ['YES', 'NO'], (btn) {
                                            if (btn == 'YES') {
                                              game.actionInProgress = true;

                                              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                                app.galaxyManager.sellShip(game.activeGalaxyID, ship.shipID, game.currentSectorNumber, (result) {
                                                  game.actionInProgress = false;

                                                  if (result == ProtocolCodes.SUCCESS) {
                                                    if (game.player.currentShip.towingShipID == ship.shipID) {
                                                      game.player.currentShip.towingShipID = 0;
                                                    }

                                                    game.player.currentShip.credits += (ship.shipClass.shipBaseCost * .5).floor() + ship.credits;
                                                    game.player.removeShipByID(ship.shipID);
                                                    game.currentSectorShips.removeWhere((s) => s.shipID == ship.shipID);
                                                    game.operationsDataOutOfDate = true;

                                                    app.showFlushbarMessage('SHIP SOLD!');

                                                    app.closeDialog(false);
                                                  } else {
                                                    app.showFlushbarMessage('UNABLE TO SELL SHIP');
                                                  }

                                                  app.clearBanner();
                                                });
                                              });

                                              app.showBanner('SELLING SHIP...');
                                            }
                                          }, useDialog2: true);
                                        },
                                        child: Container(
                                          width: app.displayWidth * .3,
                                          height: app.displayHeight * .6,
                                          margin: EdgeInsets.all(app.standardPadding * 2),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.center,
                                            children: [
                                              Text(ship.shipName, style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                              SizedBox(height: app.standardPadding),
                                              Container(
                                                width: app.displayWidth * .075,
                                                height: app.displayWidth * .075,
                                                decoration: BoxDecoration(
                                                  border: Border.all(width: 1.0, color: Colors.white54),
                                                ),
                                                child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false)),
                                              ),
                                              SizedBox(height: app.standardPadding),
                                              Text(ship.shipClass.name.toUpperCase(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                              SizedBox(height: app.standardPadding),
                                              Text('TRADE IN:\n\$' + (ship.shipClass.shipBaseCost * .5).floor().toString(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                                            ],
                                          ),
                                        ),
                                      ),
                                    ),
                                ],
                              ),
                            ),
                          ),
                        ),
                        Container(
                          width: app.displayWidth * .7,
                          height: app.stageContentHeight * .1,
                          //color: Colors.blue,
                          child: Center(
                            child: Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                AppButtonWidget(
                                  'CLOSE',
                                  width: app.displayWidth * .2,
                                  height: app.displayWidth * .2 * .25,
                                  clickFn: () {
                                    app.closeDialog();
                                  },
                                ),
                              ],
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              app.displayWidth * .8,
              app.stageContentHeight * .8);
        },
      ),
    );
  }

  void addRenamePortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'RENAME PORT' : 'RENAME\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort || (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID != game.activePlayerID) || (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD),
        disabledClickMsg: !game.currentSector.hasPort
            ? 'NO PORT TO RENAME'
            : (game.currentSector.hasPort && game.currentSector.port!.owningPlayerID != game.activePlayerID)
                ? 'YOU DO NOT OWN THIS PORT'
                : (game.currentSector.hasPort && game.currentSector.port!.portType != Constants.PORT_TYPE_STANDARD)
                    ? 'SPECIAL PORTS CANNOT BE RENAMED'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .6,
                      height: bh * .6,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/icon_edit_road.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          Port port = game.currentSector.port!;

          app.showTextEntryDialog('RENAME PORT:', port.portName, true, (btn, val) {
            if (btn != 'DONE') {
              return;
            }

            val = val.trim();

            if (val.isEmpty) {
              app.showFlushbarMessage('PORT NAME CANNOT BE BLANK.');
              return;
            }

            if (val.length > maxPortNameLength) {
              app.showFlushbarMessage('PORT NAME MUST BE ' + maxPortNameLength.toString() + ' CHARACTERS OR LESS.');
              return;
            }

            if (!isValidPortName(val)) {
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

                  List<Port>? ports = game.operationsData.containsKey('ports') ? game.operationsData['ports']! : null;
                  if (ports != null) {
                    for (Port p in ports) {
                      if (p.portID == port.portID) {
                        p.portName = val;
                      }
                    }
                  }

                  app.showFlushbarMessage('PORT RENAMED.');
                  app.notifier.rebuildAll();
                } else {
                  app.showFlushbarMessage('PORT NAME WAS NOT SAVED.');
                }

                app.clearBanner();
              });
            });

            app.showBanner('RENAMING PORT...');
          }, maxLength: maxPortNameLength);
        },
      ),
    );
  }

  void addBuildPortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    widgets.add(
      AppButtonWidget(
        'BUILD\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: game.currentSector.hasPort || game.currentSector.isImperialSpace || game.currentSector.safeZone,
        disabledClickMsg: game.currentSector.isImperialSpace
            ? 'CANNOT CREATE A PORT IN IMPERIAL SPACE'
            : game.currentSector.safeZone
                ? 'CANNOT CREATE A PORT IN A SAFE ZONE'
                : game.currentSector.hasPort
                    ? 'A PORT ALREADY EXISTS IN THIS SECTOR'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/icon_build.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showCustomWidgetDialog(BuildPortWidget(game.currentSectorNumber), app.stageContentWidth * .9, app.stageContentHeight * .9);
        },
      ),
    );
  }

  void addDestroyPortButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    int turnsRequired = game.galaxy.getIntProperty('turnsToAttackPort');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'ATTACK' : 'ATTACK\nPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !game.currentSector.hasPort || game.player.turnsLeft < turnsRequired || game.player.currentShip.isTowingShip || game.player.currentShip.isBeingTowed || game.currentSector.isImperialSpace || game.currentSector.safeZone,
        disabledClickMsg: !game.currentSector.hasPort
            ? 'A PORT IS REQUIRED'
            : game.player.turnsLeft < turnsRequired
                ? 'NOT ENOUGH TURNS (REQUIRES ' + turnsRequired.toString() + ')'
                : game.player.currentShip.isTowingShip
                    ? 'YOU CANNOT ATTACK PORTS WHILE TOWING A SHIP'
                    : game.player.currentShip.isBeingTowed
                        ? 'TOWED SHIPS CANNOT ATTACK PORTS'
                        : game.currentSector.isImperialSpace
                            ? 'YOU CANNOT ATTACK PORTS IN IMPERIAL SPACE'
                            : game.currentSector.safeZone
                                ? 'YOU CANNOT ATTACK PORTS IN SAFE ZONES'
                                : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                child: Stack(
                  children: [
                    Container(
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                    ),
                    Container(
                      width: bh * .5,
                      height: bh * .5,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/redx1.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              )
            : null,
        clickFn: () {
          app.showSimpleDialog('CONFIRM', 'ATTACK PORT?\n\nWARNING: PORTS ARE HEAVILY DEFENDED!', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.attackPort(game.currentSector.port!);
            }
          }, topLeftImage: 'assets/images/fighters.png', topRightImage: 'assets/images/fighters.png', contentAlignment: Alignment.center, contentTextAlign: TextAlign.center);
        },
      ),
    );
  }

  void addViewDockedShipsButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (!game.currentSector.hasPort) {
      return;
    }

    if (game.displaySubMode == 'dockedships') {
      return;
    }

    Port port = game.currentSector.port!;

    List<Ship> shipsAtPort = game.currentSectorShips.where((s) => s.currentPortID == port.portID).toList();

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'VIEW SHIPS' : 'VIEW\nDOCKED\nSHIPS (' + shipsAtPort.length.toString() + ')',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: shipsAtPort.isEmpty,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/ships/ships.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.displaySubMode = 'dockedships';
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void addSurfaceShipsWidget(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (game.displaySubMode == 'surfaceships') {
      return;
    }

    Ship ship = game.player.currentShip;

    if (ship.currentPlanetID == 0) {
      return;
    }

    Planet? planet = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectoroverride']!.getPlanetByID(game.displayArgs['planetid']!) : game.currentSector.getPlanetByID(ship.currentPlanetID);

    if (planet == null) {
      return;
    }

    List<Ship> shipsOnSurface = game.displayArgs.containsKey('usesectoroverride') ? game.displayArgs['sectorshipsoverride']! : game.currentSectorShips.where((s) => s.currentPlanetID == planet.planetID).toList();

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'VIEW SHIPS' : 'VIEW\nSURFACE\nSHIPS (' + shipsOnSurface.length.toString() + ')',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: shipsOnSurface.isEmpty,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/ships/ships.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.displaySubMode = 'surfaceships';
          app.notifier.rebuildAll();
        },
      ),
    );
  }

  void getPortReport(int sectorNumber) async {
    if (!game.isSectorExplored(sectorNumber)) {
      app.showFlushbarMessage('UNKNOWN SECTOR! YOU CAN ONLY GET A PORT REPORT FOR A SECTOR YOU HAVE VISITED.');
      return;
    }

    Sector destinationSector = await app.galaxyManager.getSector(game.activeGalaxyID, sectorNumber);

    if (destinationSector.port != null) {
      Port port = destinationSector.port!;
      String portReport = "";
      portReport += "TYPE " + port.portType.toString() + '  (' + port.portClassification + ')\n\n';
      if (port.portClassification == 'CLASS-0') {
        portReport += "HOLDS:".padRight(15) + '\$' + port.holdsPrice.toString() + '\n';
        portReport += "SHIELDS:".padRight(14) + '\$' + port.shieldsPrice.toString() + '\n';
        portReport += "FIGHTERS:".padRight(13) + '\$' + port.fightersPrice.toString();
      } else if (port.portClassification == 'STARDOCK') {
        portReport += 'STARDOCK IS RETAIL HUB OF THE GALAXY\nNOTHING SPECIAL TO REPORT REGARDING PRICES\n\n';
      } else {
        // Define consistent column widths
        const int itemsWidth = 13;
        const int statusWidth = 11;
        const int tradingWidth = 11;
        const int priceWidth = 10;

        portReport = "Items".padRight(itemsWidth) + "Status".padRight(statusWidth) + "Trading".padRight(tradingWidth) + "Price".padRight(priceWidth) + "OnBoard\n";
        portReport += "-------".padRight(itemsWidth) + "-------".padRight(statusWidth) + "---------".padRight(tradingWidth) + "---------".padRight(priceWidth) + "---------\n";

        portReport += "Fuel Ore".padRight(itemsWidth) +
                      (port.fuelMarketType == 1 ? "Buying" : "Selling").padRight(statusWidth) +
                      port.fuelOnPort.toString().padRight(tradingWidth) +
                      ('\$' + port.fuelPrice.toString()).padRight(priceWidth) +
                      game.player.currentShip.fuelHolds.toString() + "\n";

        portReport += "Organics".padRight(itemsWidth) +
                      (port.organicsMarketType == 1 ? "Buying" : "Selling").padRight(statusWidth) +
                      port.organicsOnPort.toString().padRight(tradingWidth) +
                      ('\$' + port.organicsPrice.toString()).padRight(priceWidth) +
                      game.player.currentShip.organicsHolds.toString() + "\n";

        portReport += "Equipment".padRight(itemsWidth) +
                      (port.equipmentMarketType == 1 ? "Buying" : "Selling").padRight(statusWidth) +
                      port.equipmentOnPort.toString().padRight(tradingWidth) +
                      ('\$' + port.equipmentPrice.toString()).padRight(priceWidth) +
                      game.player.currentShip.equipmentHolds.toString() + "\n\n";

        portReport += "TRADE LIQUIDITY:  GUARANTEED";
        portReport += "\nROBBABLE CREDITS:  \$" + port.robbableCredits.toString();
        if (port.owningPlayerID == game.player.playerID) {
          portReport += "\nOWNER PROFIT:  \$" + port.ownerProfitCredits.toString();
        }
      }

      app.showCustomWidgetDialog(
          ScrollableCenterContentWidget('PORT REPORT FOR SECTOR ' + destinationSector.sectorNumber.toString(), portReport, null, app.displayWidth * .7, app.stageContentHeight * .7, 'OK', () {
            app.closeDialog();
          }, scrollableHeight: app.stageContentHeight * 2, contentTextAlign: TextAlign.left, contentTextStyle: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontFamily: 'SpaceMono')),
          app.displayWidth * .7,
          app.stageContentHeight * .7);
    } else {
      app.showSimpleMessageDialog('PORT REPORT FOR SECTOR ' + destinationSector.sectorNumber.toString(), 'No port found.');
    }
  }

  void addPortReportButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;
    int destinationSectorNumber = 0;

    Player player = game.player;
    Ship ship = game.player.currentShip;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'P-REPORT' : 'PORT\nREPORT',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: false,
        disabledClickMsg: 'IN DEVELOPMENT',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showCalculatorEntryDialog('WHICH SECTOR?', '', true, 6, 999999, (btn, value) {
            if (btn.toLowerCase() == 'done') {
              destinationSectorNumber = int.parse(value);
              if (app.game.isSectorExplored(destinationSectorNumber)) {
                getPortReport(destinationSectorNumber);
              } else {
                app.showFlushbarMessage('UNKNOWN SECTOR! YOU CAN ONLY GET A PORT REPORT FOR A SECTOR YOU HAVE VISITED.');
              }
            }
          });
        },
      ),
    );
  }

  void addCelestialEyestoneButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;
    int destinationSectorNumber = 0;

    Player player = game.player;
    Ship ship = game.player.currentShip;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'EYESTONE' : 'CELESTIAL\nEYESTONE',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/cloakingdevice.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          String msg =
              'This profound strategic advantage does come at a significant cost. Utilizing the Celestial Eyestone will require 100 turns.\n\nThis decision should not be taken lightly. The insights gained could be pivotal in your interstellar endeavors and might just tip the scales in your favor.\n\nWill you choose to use the artifact?';
          app.showSimpleDialog('CELESTIAL EYESTONE', msg, ['YES', 'CANCEL'], (btn) {
            if (btn == 'YES') {
              game.actionInProgress = true;
              List<String> planetList = [];
              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.getPlanetsWithCitadelInRange(game.activeGalaxyID, game.player.currentSectorNumber, (result) async {
                  game.actionInProgress = false;

                  if (result != ProtocolCodes.FAILURE) {
                    game.player.turnsLeft -= 100;

                    List<dynamic> planetDataList = jsonDecode(result);
                    List<String> formattedPlanetList = [];

                    for (var planetData in planetDataList) {
                      String planetName = planetData['planetName'];
                      int planetID = planetData['planetID'];
                      int citadelLevel = planetData['citadelLevel'];
                      int sectorNumber = planetData['sectorNumber'];
                      Sector targetSector = await app.galaxyManager.getSector(game.activeGalaxyID, sectorNumber);
                      game.doSectorVisitedDataUpdate(targetSector);
                      game.newMapSectors.add(sectorNumber);
                      game.mapNotes = null;

                      String formattedData = 'Sector: ' + sectorNumber.toString() + '     Level: ' + citadelLevel.toString() + '     Planet: ' + planetName;
                      formattedPlanetList.add(formattedData);
                    }
                    app.clearBanner();

                    String scanMsg = 'There are no citadels within range of your location.';
                    if (formattedPlanetList.isNotEmpty) {
                      scanMsg = 'Your starmap has been updated:\n\n' + formattedPlanetList.join('\n');
                    }
                    app.showSimpleDialog('CELESTIAL EYESTONE', scanMsg, ['OK'], (btn) {}, contentTextAlign: TextAlign.left, type: 'largeLandscapeDialog');
                  } else {
                    app.showFlushbarMessage('THE CELESTIAL EYESTONE FAILED TO REVEAL ANYTHING OF VALUE.');
                  }
                });
              });

              app.showBanner('SCANNING FOR CITADELS');
            }
          }, contentTextAlign: TextAlign.center, type: 'smallLandscapeDialog');
          app.clearBanner();
        },
      ),
    );
  }

  void addJettisonGoods(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (game.player.currentShip.currentPlanetID > 0 || game.player.currentShip.currentPortID > 0) {
      return;
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'JETTISON' : 'JETTISON\nCARGO',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: game.currentSector.isImperialSpace || game.currentSector.safeZone,
        disabledClickMsg: 'NO LITTERING IN IMPERIAL SPACE OR SAFE ZONES!',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/spacedebris.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          app.showCustomWidgetDialog(JettisonCargoWidget(), app.stageContentWidth * .9, app.stageContentHeight * .9);
        },
      ),
    );
  }

  List<Widget> getShipOpsWidgets() {
    List<Widget> widgets = [];

    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    //Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    if (game.display == 'port') {
      if (game.player.currentShip.isAtPort) {
        Port port = game.currentSector.port!;

        if (game.galaxy.getIntProperty('pveThreatLevel', 1) > 0) {
          widgets.add(
            AppButtonWidget(
              app.portraitDisplay ? 'CONTRACTS' : 'PVE\nCONTRACTS',
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
              textAlign: TextAlign.center,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
              clickFn: () => app.showCustomWidgetDialog(
                const PveContractBoardWidget(),
                app.stageContentWidth * .9,
                app.stageContentHeight * .9,
              ),
            ),
          );
        }

        if (port.portType == Constants.PORT_TYPE_STARDOCK) {
          if (game.displaySubMode == '') {
            addViewDockedShipsButton(widgets);
          } else {
            widgets.add(
              AppButtonWidget(
                app.portraitDisplay ? 'STARDOCK' : 'STARDOCK\nMAIN MENU',
                width: bw,
                height: bh,
                fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
                textAlign: TextAlign.center,
                margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
                widgetContent: game.mfdImageMode
                    ? Container(
                        width: bh * .9,
                        height: bh * .9,
                        padding: EdgeInsets.only(top: app.standardPadding * .25),
                        child: Image.asset('assets/images/menu_home_icon.png', fit: BoxFit.fill),
                      )
                    : null,
                clickFn: () {
                  game.displaySubMode = '';
                  app.notifier.rebuildGameScreen();
                },
              ),
            );

            if (game.displaySubMode == 'shipyards') {
              addSellShipsButton(widgets);
              addRepairShipsButton(widgets);
            }
          }
        } else {
          if (port.portBuildDaysRemaining == 0) {
            addRobCreditsButton(widgets);
            addStealHoldsButton(widgets);
            addWithdrawPortOwnerProfitButton(widgets);
            addPendingCommissionHistoryButton(widgets);
            addUpgradePortButton(widgets);
            addBuyPortButton(widgets);
            addSellPortButton(widgets);
            addRenamePortButton(widgets);

            if (port.owningPlayerID == game.activePlayerID) {
              addUpgradeSecurityButton(widgets);
              addUpgradeDefenseButton(widgets);
            }
          }
        }
      }
    } else if (game.display == 'planet') {
      if (ship.currentPlanetID == game.displayArgs['planetid']! || game.displayArgs.containsKey('sectoroverride')) {
        if (game.displaySubMode != '') {
          String label = app.portraitDisplay ? 'PLANET' : 'PLANET MAIN\nMENU';
          String back = '';

          if (game.displaySubMode == 'treasury') {
            label = app.portraitDisplay ? 'CITADEL' : 'CITADEL MAIN MENU';
            back = 'citadel';
          }

          widgets.add(
            AppButtonWidget(
              label,
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
              textAlign: TextAlign.center,
              widgetContent: game.mfdImageMode
                  ? Container(
                      width: bh * .9,
                      height: bh * .9,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      child: Image.asset('assets/images/menu_home_icon.png', fit: BoxFit.fill),
                    )
                  : null,
              clickFn: () {
                game.displaySubMode = back;
                app.notifier.rebuildGameScreen();
              },
            ),
          );
        } else {
          addDeployRedMatterDeviceButton(widgets);
          addDeactivateRedMatterDeviceButton(widgets);
          addAttackColonistsButton(widgets);
          addSurfaceShipsWidget(widgets);
        }
      } else {
        // not yet landed on planet
      }
    } else if (game.display == 'sector') {
      if (game.displaySubMode == '' && ship.currentPortID == 0 && ship.currentPlanetID == 0) {
        addDeployMarkerBeacon(widgets);
        addDeploySentryMinesButton(widgets);
        addDeployTrackingMinesButton(widgets);
        addDeployFightersButton(widgets);

        addUseGravityScannerButton(widgets);
        addUseSpectrographicScannerButton(widgets);
        addFireMineDisruptorsButton(widgets);
        addLaunchPhotonMissilesButton(widgets);

        addFireBloomMissileButton(widgets);
        addLaunchSubspaceProbeButton(widgets);

        if (!game.currentSector.hasPort) {
          addBuildPortButton(widgets);
        } else {
          if (game.currentSector.port!.portBuildDaysRemaining == 0) {
            addDestroyPortButton(widgets);
          }
        }

        addJettisonGoods(widgets);
        addPortReportButton(widgets);

        if (game.player.currentShip.hasInventory('artifactCelestialEyestone')) {
          addCelestialEyestoneButton(widgets);
        }
      }
    } else if (game.display == 'corporation') {
      if (game.displaySubMode != '') {
        widgets.add(
          AppButtonWidget(
            app.portraitDisplay ? 'CORPORATION' : 'CORPORATION\nMAIN MENU',
            width: bw,
            height: bh,
            fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
            textAlign: TextAlign.center,
            margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
            clickFn: () {
              game.displaySubMode = '';
              app.notifier.rebuildGameScreen();
            },
          ),
        );
        if (game.player.corporation != null && game.player.playerID == game.player.corporation!.owningPlayerID) {
          bool hasLogo = game.player.corporation!.customLogoAppliedDate != null;
          widgets.add(
            AppButtonWidget(
              app.portraitDisplay ? (hasLogo ? 'REMOVE LOGO' : 'APPLY LOGO') : (hasLogo ? 'REMOVE\nLOGO' : 'APPLY\nLOGO'),
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio : TextStyles.XXS_FONT_SIZE * app.fontSizeRatio,
              textAlign: TextAlign.center,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
              clickFn: toggleCorporationLogo,
            ),
          );
        }
      }
    }

    return widgets;
  }

  @override
  Widget build(BuildContext context) {
    List shipOpsWidgets = getShipOpsWidgets();

    return Container(
      width: app.portraitDisplay ? app.mfd1Width : app.mfd2Width,
      height: app.portraitDisplay ? app.mfd1Height : app.mfd2Height,
      padding: EdgeInsets.all(app.mfd2Width * .025),
      decoration: BoxDecoration(
        color: Color.fromARGB(255, 15, 14, 14),
        border: Border.all(width: 1.0, color: Colors.purple),
      ),
      child: SingleChildScrollView(
        child: Stack(
          children: [
            Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (Widget w in getTitleWidgets()) w,
                SizedBox(height: app.mfd2Height * .1),
                Row(
                  children: [
                    for (int i = 0; i < 4 && i < shipOpsWidgets.length; i++) shipOpsWidgets[i],
                  ],
                ),
                Row(
                  children: [
                    for (int i = 4; i < 8 && i < shipOpsWidgets.length; i++) shipOpsWidgets[i],
                  ],
                ),
                Row(
                  children: [
                    for (int i = 8; i < 12 && i < shipOpsWidgets.length; i++) shipOpsWidgets[i],
                  ],
                ),
                Row(
                  children: [
                    for (int i = 12; i < 16 && i < shipOpsWidgets.length; i++) shipOpsWidgets[i],
                  ],
                ),
              ],
            ),
            if (shipOpsWidgets.isNotEmpty && app.landscapeDisplay)
              Positioned(
                top: app.standardPadding,
                right: app.standardPadding,
                width: app.mfd2Height * .15,
                height: app.mfd2Height * .15,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      game.mfdImageMode = !game.mfdImageMode;
                      app.notifier.rebuildStage();
                    },
                    child: Container(
                      width: app.mfd2Height * (game.mfdImageMode ? .15 : .125),
                      height: app.mfd2Height * (game.mfdImageMode ? .15 : .125),
                      child: Center(
                        child: SizedBox(
                          width: app.mfd2Height * (game.mfdImageMode ? .15 : .125),
                          height: app.mfd2Height * (game.mfdImageMode ? .15 : .125),
                          child: Image.asset(game.mfdImageMode ? 'assets/images/icon_abc.png' : 'assets/images/icon_image.png', fit: BoxFit.fill),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}
