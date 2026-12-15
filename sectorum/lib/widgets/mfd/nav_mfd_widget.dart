import 'package:flutter/material.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/battle_report_widget.dart';

class NavMfdWidget extends StatefulWidget {
  @override
  State<NavMfdWidget> createState() => _NavMfdWidgetState();
}

class _NavMfdWidgetState extends State<NavMfdWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  final ScrollController scrollController = ScrollController();

  @override
  void dispose() {
    scrollController.dispose();
    super.dispose();
  }

  int warpMousedOver = 0;

  List<Widget> getSectorLevelWidgets(Sector sector) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    bool isInSpace = game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0;

    if (isInSpace) {
      List<Widget> navButtonWidgets = getNavButtonWidgets();

      List<Widget> widgets = [
        if (app.landscapeDisplay) Text('CURRENT SECTOR: ' + game.player.currentSectorNumber.toString(), style: TextStyles.MFD_TEXT_SMALL),
        if (isInSpace && !app.portraitDisplay) Text('COST TO WARP: ' + game.player.currentShip.turnsNeededToWarp.toString(), style: TextStyles.MFD_TEXT_SMALL),
        if (game.player.currentShip.isBeingTowed) Text('BEING TOWED - SHIP CANNOT MOVE ON ITS OWN', style: TextStyles.MFD_TEXT_SMALL),
        if (isInSpace) SizedBox(height: app.standardPadding * (app.portraitDisplay ? 1 : 2)),
        if (isInSpace)
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: navButtonWidgets,
          ),
        if (isInSpace) SizedBox(height: app.standardPadding * (app.portraitDisplay ? 1 : 2)),
        if (isInSpace && !game.player.currentShip.isBeingTowed && !app.portraitDisplay) Text('WARPS:', style: TextStyles.MFD_TEXT_SMALL),
        if (isInSpace && !game.player.currentShip.isBeingTowed) getWarpListWidget(sector),
      ];

      return widgets;
    } else {
      // we are in sector view, while at a port or on a planet
      List<Widget> widgets = [
        if (app.landscapeDisplay) Text('CURRENT SECTOR: ' + game.player.currentSectorNumber.toString(), style: TextStyles.MFD_TEXT_SMALL),
        if (app.landscapeDisplay) SizedBox(height: app.standardPadding),
        if (app.landscapeDisplay) Text(game.player.currentShip.currentPortID > 0 ? 'DOCKED' : 'LANDED', style: TextStyles.MFD_TEXT_SMALL),
        if (app.landscapeDisplay) SizedBox(height: app.standardPadding),
        if (game.player.currentShip.currentPortID > 0)
          AppButtonWidget(
            app.portraitDisplay ? 'PORT VIEW' : 'PORT\nVIEW',
            width: bw,
            height: bh,
            fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
            textAlign: TextAlign.center,
            widgetContent: game.mfdImageMode
                ? Container(
                    width: bh * .6,
                    height: bh * .6,
                    padding: EdgeInsets.only(top: app.standardPadding * .25),
                    decoration: BoxDecoration(
                      border: Border.all(width: 1.0, color: Colors.white54),
                    ),
                    child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                  )
                : null,
            clickFn: () {
              game.display = 'port';
              game.displaySubMode = '';
              game.displayArgs.clear();
              game.displayArgs['portid'] = game.player.currentShip.currentPortID;
              app.notifier.rebuildGameScreen();
            },
          ),
        if (game.player.currentShip.currentPlanetID > 0)
          AppButtonWidget(
            app.portraitDisplay ? 'PLANET VIEW' : 'PLANET\nVIEW',
            width: bw,
            height: bh,
            fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
            textAlign: TextAlign.center,
            widgetContent: game.mfdImageMode
                ? Container(
                    width: bh * .6,
                    height: bh * .6,
                    padding: EdgeInsets.only(top: app.standardPadding * .25),
                    decoration: BoxDecoration(
                      border: Border.all(width: 1.0, color: Colors.white54),
                    ),
                    child: Image.asset('assets/images/map/classm.png', fit: BoxFit.fill),
                  )
                : null,
            clickFn: () {
              game.display = 'planet';
              game.displaySubMode = '';
              game.displayArgs.clear();
              game.displayArgs['planetid'] = game.player.currentShip.currentPlanetID;
              app.notifier.rebuildGameScreen();
            },
          ),
      ];

      return widgets;
    }
  }

  List<Widget> getNavButtonWidgets() {
    List<Widget> widgets = [];

    addActivateStealthModeButton(widgets);
    addNextUnexploredSectorButton(widgets);
    addActivateCelestialCompassButton(widgets);

    return widgets;
  }

  void addActivateCloakingDeviceButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    bool hasItem = ship.hasInventory('itemCloakingDevice');
    int usageTurns = game.galaxy.getIntProperty('turnsToDeployCloakingDevice');

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'CLOAK' : 'ACTIVATE\nCLOAKING\nDEVICE',
        width: app.narrowButtonWidth * .8,
        height: app.narrowButtonHeight,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: !hasItem || player.turnsLeft < usageTurns || ship.isBeingTowed,
        disabledClickMsg: !hasItem
            ? 'REQUIRES CLOAKING DEVICE'
            : player.turnsLeft < usageTurns
                ? 'NOT ENOUGH TURNS'
                : ship.isBeingTowed
                    ? 'YOU CANNOT CLOAK WHILE BEING TOWED'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/cloakingdevice.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          String message = 'ACTIVATE CLOAKING DEVICE?';

          if (game.currentSector.isImperialSpace) {
            if (game.player.isEvil) {
              message = 'You are an evil player. Activating the cloaking device may have dire consequences in Imperial Space.\n\nDo you wish to proceed?';
            } else if (game.player.currentShip.fighters > 99) {
              message = 'You are too heavily armed. Activating the cloaking device will get you towed out of Imperial Space.\n\nDo you wish to proceed?';
            }
          }

          app.showSimpleDialog('CONFIRM', message, ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              executeCloaking();
            }
          });
        },
      ),
    );
  }

  void addActivateStealthModeButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    bool hasItem = shipClass.stealthCapable;

    if (!hasItem) {
      return;
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? (ship.stealthModeEnabled ? 'END STEALTH' : 'STEALTH MODE') : (ship.stealthModeEnabled ? 'DEACTIVATE\nSTEALTH\nMODE' : 'ACTIVATE\nSTEALTH\nMODE'),
        width: app.narrowButtonWidth * .8,
        height: app.narrowButtonHeight,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: ship.stealthModeEnabled ? false : (!hasItem || ship.isTowingShip || ship.isBeingTowed || game.currentSector.isImperialSpace),
        disabledClickMsg: !hasItem
            ? 'SHIP IS NOT STEALTH CAPABLE'
            : game.currentSector.isImperialSpace
                ? 'YOU CANNOT ACTIVATE STEALTH MODE IN IMPERIAL SPACE'
                : ship.isTowingShip || ship.isBeingTowed
                    ? 'YOU CANNOT ENTER STEALTH MODE WHILE TOWING OR BEING TOWED'
                    : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/cloakingdevice.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          String message = ship.stealthModeEnabled ? 'Deactivate Stealth Mode? ' : 'Activate Stealth Mode?\n\nStealth movement costs an additional ' + game.galaxy.getStringProperty('stealthMovementFuelCost') + ' fuel.';

          app.showSimpleDialog('CONFIRM', message, ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              if (ship.stealthModeEnabled) {
                setStealthMode(false);
              } else {
                setStealthMode(true);
              }
            }
          });
        },
      ),
    );
  }

  void addNextUnexploredSectorButton(List<Widget> widgets) {
    Sector sector = game.currentSector;
    List<Warp> unexploredWarps = sector.warps.where((warp) => !game.isSectorExplored(warp.sectorNumberTo)).toList();

    if (unexploredWarps.isEmpty) {
      return;
    }

    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'EXPLORE' : 'NEXT\nUNEXPLORED',
        width: app.narrowButtonWidth * .8,
        height: app.narrowButtonHeight,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        tooltip: 'NEXT UNEXPLORED SECTOR',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/icon_question.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          int targetSectorNumber = unexploredWarps.first.sectorNumberTo;
          confirmUnexploredWarp(targetSectorNumber);
        },
      ),
    );
  }

  void confirmUnexploredWarp(int sectorNumber) {
    if (game.unexploredWarpWarningAccepted) {
      doNavSentinelOrMoveShip(sectorNumber);
      return;
    }

    app.showSimpleDialog(
      'EXPLORE',
      'Sector #' + sectorNumber.toString() + ' is uncharted. You may encounter hostile ships, fighters, mines, ion cannons, planets, ports, or navigation hazards.\n\nWarp into the unknown?',
      ['YES', 'NO'],
      (btn) {
        if (btn == 'YES') {
          game.unexploredWarpWarningAccepted = true;
          doNavSentinelOrMoveShip(sectorNumber);
        }
      },
      type: 'mediumLandscapeDialog',
      forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : null,
    );
  }

  void doNavSentinelOrMoveShip(int sectorNumber) {
    if (game.player.currentShip.hasInventory('itemNavSentinel') &&
        (game.player.currentShip.hasInventory('itemGravityScanner') || game.player.currentShip.hasInventory('itemSpectrographicScanner'))) {
      app.galaxyManager.navSentinelScan(game.activeGalaxyID, game.player.currentShip.shipID, sectorNumber, (result) {
        if (result != null && result.startsWith('DANGER')) {
          List<String> parts = result.split('|');
          bool hasSpectro = parts.length > 1 && parts[1] == '1';
          int fighterCount = parts.length > 2 ? int.tryParse(parts[2]) ?? 0 : 0;
          int mineCount = parts.length > 3 ? int.tryParse(parts[3]) ?? 0 : 0;
          double navHaz = parts.length > 4 ? double.tryParse(parts[4]) ?? 0 : 0;

          String warningMsg;
          if (hasSpectro) {
            List<String> threats = [];
            if (fighterCount > 0) threats.add('Enemy fighters ($fighterCount)');
            if (mineCount > 0) threats.add('Sentry mines ($mineCount)');
            if (navHaz > 0) threats.add('Navigation hazard (${navHaz.toStringAsFixed(1)}%)');
            warningMsg = 'NAV SENTINEL ALERT — Sector #$sectorNumber:\n• ${threats.join('\n• ')}\n\nProceed with caution?';
          } else {
            warningMsg = 'NAV SENTINEL ALERT — Anomaly detected in Sector #$sectorNumber.\n\nProceed?';
          }

          app.showSimpleDialog('NAV SENTINEL', warningMsg, ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
            }
          });
        } else {
          game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
        }
      });
    } else {
      game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
    }
  }

  void addActivateCelestialCompassButton(List<Widget> widgets) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    bool hasItem = ship.hasInventory('artifactCelestialCompass');

    if (!hasItem) {
      return;
    }

    widgets.add(
      AppButtonWidget(
        app.portraitDisplay ? 'COMPASS' : 'ACTIVATE\nCELESTIAL\nCOMPASS',
        width: app.narrowButtonWidth * .8,
        height: app.narrowButtonHeight,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * .5, app.standardPadding * .5),
        disabled: (!hasItem || ship.isTowingShip || ship.isBeingTowed),
        disabledClickMsg: !hasItem
            ? 'YOU DO NOT HAVE A CELESTIAL COMPASS'
            : ship.isTowingShip || ship.isBeingTowed
                ? 'YOU CANNOT USE THE COMPASS WHILE TOWING OR BEING TOWED'
                : '',
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .9,
                height: bh * .9,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                child: Image.asset('assets/images/cloakingdevice.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          String message = 'ENTER SECTOR NUMBER TO WARP TO: ';

          app.showCalculatorEntryDialog('ENTER SECTOR #:', '', true, 6, 999999, (btn, val) {
            if (btn == 'DONE') {
              int sn = int.parse(val);

              if (sn == game.currentSectorNumber) {
                app.showFlushbarMessage('YOU ARE ALREADY IN THIS SECTOR!');
              } else if (game.isSectorExplored(sn)) {
                game.moveShip(game.currentSectorNumber, sn, false, false, null, usingCompass: true);
              } else {
                app.showFlushbarMessage('UNKNOWN SECTOR! YOU CAN ONLY WARP TO SECTORS YOU HAVE VISITED.');
              }
            }
          });
        },
      ),
    );
  }

  void executeCloaking() {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.activateCloakingDevice(game.activeGalaxyID, game.player.currentShip.shipID, (result) {
        game.actionInProgress = false;

        int inventoryID = int.tryParse(result) ?? 0;

        if (inventoryID > 0) {
          game.player.currentShip.cloaked = true;
          game.player.currentShip.daysCloaked = 0.0;

          game.player.currentShip.spendInventoryByID(inventoryID, 1);

          app.clearBanner();
          app.showBanner('CLOAK SUCCESSFUL! YOU CANNOT TAKE ANY ACTIONS WHILE CLOAKED.');
        } else {
          app.showFlushbarMessage('UNABLE TO CLOAK.');
          app.clearBanner();
        }
      });
    });

    app.showBanner('ACTIVATING CLOAKING DEVICE...');
  }

  void setStealthMode(bool enabled) {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.setStealthMode(game.activeGalaxyID, game.player.currentShip.shipID, enabled, (result) {
        game.actionInProgress = false;

        if (result != ProtocolCodes.FAILURE) {
          game.player.currentShip.stealthModeEnabled = enabled;

          app.showFlushbarMessage(enabled ? 'STEALTH MODE ACTIVATED. MOVEMENT NOW COSTS 5 FUEL' : 'STEALTH MODE DEACTIVATED');
        } else {
          app.showFlushbarMessage('UNABLE TO SET MODE.');
        }

        app.clearBanner();
      });
    });

    app.showBanner(enabled ? 'ACTIVATING STEALTH MODE...' : 'DEACTIVATING STEALTH MODE...');
  }

  List<Widget> getPortLevelWidgets(Sector sector) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (game.player.currentShip.currentPlanetID > 0 && game.display == 'port') {
      return [
        AppButtonWidget(
          app.portraitDisplay ? 'SECTOR VIEW' : 'SECTOR\nVIEW',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
          textAlign: TextAlign.center,
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .6,
                  height: bh * .6,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            game.display = 'sector';
            game.displaySubMode = '';
            game.displayArgs.clear();
            app.notifier.rebuildGameScreen();
          },
        ),
      ];
    } else if (game.display != 'port') {
      return [
        if (app.landscapeDisplay) SizedBox(height: app.standardPadding),
        if (app.landscapeDisplay) Text('DOCKED', style: TextStyles.DISPLAY_TEXT_SMALL),
        if (app.landscapeDisplay) SizedBox(height: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'PORT VIEW' : 'PORT\nVIEW',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
          textAlign: TextAlign.center,
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .6,
                  height: bh * .6,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            game.display = 'port';
            game.displaySubMode = '';
            game.displayArgs.clear();
            game.displayArgs['portid'] = game.player.currentShip.currentPortID;
            app.notifier.rebuildGameScreen();
          },
        ),
      ];
    }

    if (sector.port == null) {
      return [];
    }

    Port port = sector.port!;

    bool shipDocked = port.portID == game.player.currentShip.currentPortID;
    bool showSectorViewButton = game.display == 'port' || game.display == 'planet';
    bool shipCanDock = true;

    String disabledClickMessage = '';

    if (port.portID == 0) {
      shipCanDock = false;
    }

    if (game.player.currentShip.isAtPort || game.player.currentShip.currentPlanetID > 0) {
      shipCanDock = false;
    }

    if (port.portType == Constants.PORT_TYPE_STANDARD && port.currentShipID != 0) {
      shipCanDock = false;
      disabledClickMessage = 'ANOTHER SHIP HAS ALREADY DOCKED AT THIS PORT';
    }

    if (port.portType == Constants.PORT_TYPE_VOID_MARKET && game.player.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD) {
      shipCanDock = false;
      disabledClickMessage = 'WRONG FREQUENCY, CLEANHANDS';
    }

    if (game.player.turnsLeft < game.galaxy.getIntProperty('turnsToPort')) {
      shipCanDock = false;
      disabledClickMessage = 'NOT ENOUGH TURNS REMAINING';
    }

    if (port.portBuildDaysRemaining > 0) {
      shipCanDock = false;
    }

    List<Widget> widgets = [
      if (app.landscapeDisplay) Text('CURRENT SECTOR: ' + game.player.currentSectorNumber.toString(), style: TextStyles.MFD_TEXT_SMALL),
      if (app.landscapeDisplay) Text(shipDocked ? 'COST TO DISEMBARK: 1' : 'COST TO DOCK: 1', style: TextStyles.MFD_TEXT_SMALL),
      if (game.player.currentShip.isBeingTowed) Text('BEING TOWED - SHIP CANNOT MOVE ON ITS OWN', style: TextStyles.MFD_TEXT_SMALL),
      SizedBox(height: app.standardPadding),
      Row(
        children: [
          if (!game.player.currentShip.isBeingTowed)
            AppButtonWidget(
              game.dockingAttemptInProgress
                  ? 'DOCKING...'
                  : game.disembarkingAttemptInProgress
                      ? 'DISEMBARKING...'
                      : shipDocked
                          ? 'DISEMBARK'
                          : 'DOCK',
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
              textAlign: TextAlign.center,
              disabled: shipDocked ? game.player.turnsLeft < game.galaxy.getIntProperty('turnsToDisembark') : !shipCanDock,
              disabledClickMsg: shipDocked ? 'NOT ENOUGH TURNS REMAINING' : disabledClickMessage,
              widgetContent: game.mfdImageMode
                  ? Container(
                      width: bh * .9,
                      height: bh * .9,
                      child: Stack(
                        children: [
                          Container(
                            padding: EdgeInsets.only(top: app.standardPadding * .25),
                            child: Image.asset('assets/images/landingpad.png', fit: BoxFit.fill),
                          ),
                          Container(
                            width: bh * .5,
                            height: bh * .5,
                            padding: EdgeInsets.only(top: app.standardPadding * .25),
                            child: Image.asset(shipDocked || game.disembarkingAttemptInProgress ? 'assets/images/uparrowwhite.png' : 'assets/images/downarrowwhite.png', fit: BoxFit.fill),
                          ),
                        ],
                      ),
                    )
                  : null,
              clickFn: () {
                if (shipDocked) {
                  if (!game.disembarkingAttemptInProgress) {
                    game.attemptDisembark(sector, sector.port!, () {});
                  }
                } else if (shipCanDock) {
                  if (!game.dockingAttemptInProgress) {
                    attemptDocking(sector, sector.port!);
                  }
                }
              },
            ),
          if (showSectorViewButton && !game.player.currentShip.isBeingTowed) SizedBox(width: app.standardPadding),
          if (showSectorViewButton)
            AppButtonWidget(
              app.portraitDisplay ? 'SECTOR VIEW' : 'SECTOR\nVIEW',
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
              textAlign: TextAlign.center,
              widgetContent: game.mfdImageMode
                  ? Container(
                      width: bh * .6,
                      height: bh * .6,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white54),
                      ),
                      child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                    )
                  : null,
              clickFn: () {
                game.display = 'sector';
                game.displaySubMode = '';
                game.displayArgs.clear();
                app.notifier.rebuildGameScreen();
              },
            ),
        ],
      ),
    ];

    return widgets;
  }

  Future attemptDocking(Sector sector, Port port) async {
    game.dockingAttemptInProgress = true;

    app.galaxyManager.dockShip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.currentSector.portID, (result) {
      if (result.startsWith('DOCKSUCCESSFUL')) {
        if (port.lastShipID != game.player.currentShipID) {
          if (port.lastShipID == 0) {
            game.player.experience += 10;
          } else {
            game.player.experience += 2;
          }
        }

        List<String> rarr = result.split('|');
        port.fuelPrice = int.parse(rarr[1]);
        port.organicsPrice = int.parse(rarr[2]);
        port.equipmentPrice = int.parse(rarr[3]);

        port.currentShipID = game.player.currentShipID;
        game.player.currentShip.currentPortID = port.portID;
        game.getCurrentSectorShip(game.player.currentShipID).currentPortID = port.portID;
        game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToPort');

        if (game.player.currentShip.isTowingShip) {
          Ship towedShip = game.player.currentShip.towedShip;
          if (towedShip.isValid) {
            towedShip.currentPortID = port.portID;
          }
          towedShip = game.getCurrentSectorShip(game.player.currentShip.towingShipID);
          if (towedShip.isValid) {
            towedShip.currentPortID = port.portID;
          }
        }

        game.dockingAttemptInProgress = false;

        if (game.player.qualifiesForPityShip(game.player.currentShip)) {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');

          if (port.portType == Constants.PORT_TYPE_STARDOCK) {
            app.showSimpleMessageDialog('PITY SHIP', 'Our dock stewards have noticed you limping back to the Stardock in an Escape Pod. Open Imperial Shipyards and claim your FREE Pulse Explorer — no credits required.');
          } else {
            int stardock = game.stardockSectorNumber;
            String hint = stardock > 0 ? ' The nearest Stardock is in sector #$stardock.' : '';
            app.showSimpleMessageDialog('STARDOCK NEEDED', 'You are in an Escape Pod with no other flyable ships. Only a Stardock can grant a free replacement Pulse Explorer.$hint Use your gravity scanner and the starmap to reach a Stardock.');
          }
        } else if (port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.trackerAttached) {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');

          int trackerRemovalPrice = game.galaxy.getIntProperty('itemTrackerRemoval');

          if (game.player.currentShip.credits >= trackerRemovalPrice) {
            app.showSimpleDialog('WARNING', 'Our dock stewards have noticed a tracker attached to your hull! How ugly. Would you like it removed?', ['YES', 'NO'], (btn) {
              if (btn == 'YES') {
                game.actionInProgress = true;

                app.galaxyManager.removeTrackingMine(game.activeGalaxyID, game.player.currentShipID, (result) {
                  game.actionInProgress = false;

                  if (result == ProtocolCodes.SUCCESS) {
                    game.player.currentShip.trackerAttached = false;
                    game.player.currentShip.trackerOwningPlayerID = 0;
                    game.player.currentShip.trackerOwningCorporationID = 0;
                    game.player.currentShip.credits -= game.galaxy.getIntProperty('itemTrackerRemoval');

                    app.showFlushbarMessage('ALL CLEAR!');
                  }

                  app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                });

                app.showBanner('REMOVING TRACKER...');
              } else {
                app.showSimpleMessageDialog('', 'Ok. Maybe later. You can also get it removed by buying the Tracker Removal Kit from Circuit Emporium.');
              }
            });
          } else {
            app.showSimpleMessageDialog('WARNING', 'Our dock stewards have noticed a tracker attached to your hull! How ugly. Unfortunately, you do not have enough credits to remove it!');
          }
        } else {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');
        }

        app.notifier.rebuildAll();
      } else if (result == 'PORTOCCUPIED') {
        game.showFlushbarMessage(context, 'UNABLE TO PORT. PORT OCCUPIED.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else if (result == 'INBATTLE') {
        game.showFlushbarMessage(context, 'YOUR SHIP IS IN BATTLE. YOU CANNOT DOCK.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else if (result == 'WRONGFREQUENCY') {
        game.showFlushbarMessage(context, 'A BURST OF STATIC ROLLS ACROSS YOUR COMMS: "WRONG FREQUENCY, CLEANHANDS. MOVE ALONG."');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else {
        game.showFlushbarMessage(context, 'UNABLE TO DOCK.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      }
    });

    app.notifier.rebuildStage();
  }

  List<Widget> getPlanetWidgets(Sector sector) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .8 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    if (game.player.currentShip.currentPortID > 0 && game.display == 'planet') {
      return [
        AppButtonWidget(
          app.portraitDisplay ? 'SECTOR VIEW' : 'SECTOR\nVIEW',
          width: bw,
          height: bh,
          fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
          textAlign: TextAlign.center,
          widgetContent: game.mfdImageMode
              ? Container(
                  width: bh * .6,
                  height: bh * .6,
                  padding: EdgeInsets.only(top: app.standardPadding * .25),
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                )
              : null,
          clickFn: () {
            game.display = 'sector';
            game.displaySubMode = '';
            game.displayArgs.clear();
            app.notifier.rebuildGameScreen();
          },
        ),
      ];
    } else if (game.display != 'planet') {
      return [];
    }

    bool showSectorViewButton = game.display == 'port' || game.display == 'planet';

    bool showLandLaunchButton = true;

    if (game.player.currentShip.currentPlanetID > 0) {
      if (game.display == 'planet') {
        if (game.displayArgs['planetid'] != game.player.currentShip.currentPlanetID) {
          showLandLaunchButton = false;
        }
      } else {
        showLandLaunchButton = false;
      }
    }

    List<Widget> widgets = [
      Text('CURRENT SECTOR: ' + game.player.currentSectorNumber.toString(), style: TextStyles.MFD_TEXT_SMALL),
      Text(game.player.currentShip.currentPlanetID > 0 ? '' : 'COST TO LAND: 1', style: TextStyles.MFD_TEXT_SMALL),
      if (game.player.currentShip.isBeingTowed) Text('BEING TOWED - SHIP CANNOT MOVE ON ITS OWN', style: TextStyles.MFD_TEXT_SMALL),
      SizedBox(height: app.standardPadding),
      Row(
        children: [
          if (!game.player.currentShip.isBeingTowed && showLandLaunchButton)
            AppButtonWidget(
              game.landingAttemptInProgress
                  ? 'LANDING...'
                  : game.launchAttemptInProgress
                      ? 'TAKING OFF...'
                      : game.player.currentShip.currentPlanetID > 0
                          ? 'TAKE OFF'
                          : 'LAND',
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
              textAlign: TextAlign.center,
              disabled: game.player.currentShip.currentPlanetID > 0 ? game.player.turnsLeft < game.galaxy.getIntProperty('turnsToLaunch') : game.player.turnsLeft < game.galaxy.getIntProperty('turnsToLand'),
              widgetContent: game.mfdImageMode
                  ? Container(
                      width: bh * .9,
                      height: bh * .9,
                      child: Stack(
                        children: [
                          Container(
                            padding: EdgeInsets.only(top: app.standardPadding * .25),
                            child: Image.asset('assets/images/map/classm.png', fit: BoxFit.fill),
                          ),
                          Container(
                            width: bh * .5,
                            height: bh * .5,
                            padding: EdgeInsets.only(top: app.standardPadding * .25),
                            child: Image.asset(game.player.currentShip.currentPlanetID > 0 || game.launchAttemptInProgress ? 'assets/images/uparrowwhite.png' : 'assets/images/downarrowwhite.png', fit: BoxFit.fill),
                          ),
                        ],
                      ),
                    )
                  : null,
              clickFn: () {
                if (game.player.currentShip.currentPlanetID > 0) {
                  if (!game.launchAttemptInProgress) {
                    game.attemptLaunch(true);
                  }
                } else {
                  if (!game.landingAttemptInProgress) {
                    game.landShip(game.currentSector.getPlanetByID(game.displayArgs['planetid']!)!);
                  }
                }
              },
            ),
          if (showSectorViewButton && !game.player.currentShip.isBeingTowed) SizedBox(width: app.standardPadding),
          if (showSectorViewButton)
            AppButtonWidget(
              app.portraitDisplay ? 'SECTOR VIEW' : 'SECTOR\nVIEW',
              width: bw,
              height: bh,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
              textAlign: TextAlign.center,
              widgetContent: game.mfdImageMode
                  ? Container(
                      width: bh * .6,
                      height: bh * .6,
                      padding: EdgeInsets.only(top: app.standardPadding * .25),
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white54),
                      ),
                      child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                    )
                  : null,
              clickFn: () {
                game.display = 'sector';
                game.displaySubMode = '';
                game.displayArgs.clear();
                app.notifier.rebuildGameScreen();
              },
            ),
        ],
      ),
    ];

    return widgets;
  }

  //////////////////////////////////////////////////
  ////////////// SECTOR DISPLAY
  //////////////////////////////////////////////////

  List<Widget> getWarpWidgets(Sector sector) {
    List<Widget> widgets = [];

    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    int turnsNeeded = game.player.currentShip.turnsNeededToWarp;
    int fuelNeeded = game.player.currentShip.stealthModeEnabled ? game.galaxy.getIntProperty('stealthMovementFuelCost') : 0;
    bool canWarp = game.player.turnsLeft >= turnsNeeded;

    for (Warp warp in sector.warps) {
      String warpSectorNumber = warp.getOtherSectorNumber(game.currentSectorNumber).toString();

      Color bgColor = Constants.BUTTON_COLOR;
      Color bgColorDark = bgColor.withAlpha(100);

      if (!game.isSectorExplored(warp.sectorNumberTo)) {
        bgColor = Colors.red;
        bgColorDark = bgColor.withAlpha(100);
      } else if (game.newMapSectors.contains(warp.sectorNumberTo)) {
        bgColor = Colors.yellow;
        bgColorDark = bgColor.withAlpha(100);
      } else if (warp.warpType == Constants.WARP_TYPE_WORMHOLE) {
        bgColor = Colors.blue;
        bgColorDark = bgColor.withAlpha(100);
      }

      widgets.add(
        MouseRegion(
          cursor: canWarp ? SystemMouseCursors.click : SystemMouseCursors.basic,
          onEnter: (event) {
            if (canWarp) {
              warpMousedOver = warp.warpID;
              setState(() {});
            }
          },
          onExit: (event) {
            warpMousedOver = 0;
            setState(() {});
          },
          child: GestureDetector(
            onTap: () async {
              if (canWarp) {
                if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
                  app.showSimpleDialog(
                      'CONFIRM',
                      game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                          ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                          : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
                      ['YES', 'NO'], (btn) {
                    if (btn == 'YES') {
                      warpShip(warp);
                    }
                  });
                } else {
                  warpShip(warp);
                }
              } else {
                app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING');
              }
            },
            child: Container(
              width: app.mfd1Width * .13,
              height: app.mfd1Height * 0.15,
              margin: EdgeInsets.fromLTRB(game.currentSector.warps.indexOf(warp) % 5 == 0 ? 0 : app.standardPadding, app.standardPadding, app.standardPadding, app.standardPadding),
              decoration: BoxDecoration(
                color: game.player.turnsLeft > 0 && !game.actionInProgress ? (warpMousedOver == warp.warpID ? bgColorDark : bgColor) : Constants.BUTTON_COLOR_DISABLED,
                border: warp.warpType == Constants.WARP_TYPE_STANDARD ? Border.all(width: 1.0, color: Colors.white) : Border.all(width: 1.0, color: Colors.red),
                borderRadius: BorderRadius.circular(2.0),
              ),
              child: Stack(
                children: [
                  Positioned(
                    left: 0,
                    top: 0,
                    width: bw,
                    height: bh,
                    child: SizedBox(
                      width: bw,
                      height: app.mfd1Height * 0.15,
                      child: Image.asset('assets/images/buttontexturesquare.png', fit: BoxFit.fill),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: bw - 4,
                      height: bh - 4,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.black),
                      ),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: bw - 8,
                      height: bh - 8,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                      ),
                    ),
                  ),
                  Center(
                    child: Text(
                      warp.warpType == Constants.WARP_TYPE_WORMHOLE ? '*$warpSectorNumber' : warpSectorNumber,
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : (warpSectorNumber.toString().length > 4 ? TextStyles.DISPLAY_TEXT_XXSMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                      textAlign: TextAlign.center,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  Widget getWarpListWidget(Sector sector) {
    List<Widget> warps = getWarpWidgets(sector);

    if (warps.length > 5) {
      return Column(
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              for (int i = 0; i < 5; i++) warps[i],
            ],
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              for (int i = 5; i < warps.length; i++) warps[i],
            ],
          ),
        ],
      );
    } else {
      return Row(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          for (Widget w in warps) w,
        ],
      );
    }
  }

  Future warpShip(Warp warp) async {
    if (game.actionInProgress) {
      return;
    }

    int fromSn = game.currentSectorNumber;
    int toSn = warp.getOtherSectorNumber(game.currentSectorNumber);

    game.moveShip(fromSn, toSn, false, false, null);
  }

  List<Widget> getReturnToMainDisplayWidget() {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    return [
      AppButtonWidget(
        app.portraitDisplay ? 'SECTOR VIEW' : 'SECTOR\nVIEW',
        width: bw,
        height: bh,
        fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XXS_FONT_SIZE * app.fontSizeRatio),
        textAlign: TextAlign.center,
        widgetContent: game.mfdImageMode
            ? Container(
                width: bh * .6,
                height: bh * .6,
                padding: EdgeInsets.only(top: app.standardPadding * .25),
                decoration: BoxDecoration(
                  border: Border.all(width: 1.0, color: Colors.white54),
                ),
                child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
              )
            : null,
        clickFn: () {
          game.display = 'sector';
          game.displaySubMode = '';
          game.displayArgs.clear();
          app.notifier.rebuildGameScreen();
        },
      ),
    ];
  }

  @override
  Widget build(BuildContext context) {
    bool mfdAvailable = false;

    if (game.display == 'sector' || game.display == 'port') {
      mfdAvailable = true;
    } else if (game.display == 'planet') {
      if (game.displayArgs['usesectoroverride'] != null) {
        mfdAvailable = false;
      } else {
        mfdAvailable = true;
      }
    }

    Sector sector = game.currentSector;
    return Container(
      width: app.mfd1Width,
      height: app.mfd1Height,
      padding: EdgeInsets.all(app.mfd1Width * .025),
      decoration: BoxDecoration(
        color: Color.fromARGB(255, 15, 14, 14),
        border: Border.all(width: 1.0, color: Colors.green),
      ),
      child: Scrollbar(
        controller: scrollController,
        thumbVisibility: true,
        child: SingleChildScrollView(
          controller: scrollController,
          child: Container(
            width: app.mfd1Width,
          height: app.portraitDisplay ? app.mfd1Height * 2 : (game.display == 'sector' && !game.player.currentShip.isAtPort ? (game.currentSector.warps.length > 5 ? app.mfd1Height * 2 : app.mfd1Height - (app.standardPadding * 3)) : app.mfd1Height - (app.standardPadding * 3)),
          child: mfdAvailable
              ? Stack(
                  children: [
                    Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('NAV COMPUTER', style: app.portraitDisplay ? TextStyles.MFD_TEXT_LARGE : TextStyles.MFD_TEXT_MEDIUM),
                        SizedBox(height: app.standardPadding),
                        if (game.display == 'port' || game.player.currentShip.isAtPort)
                          for (Widget w in getPortLevelWidgets(sector)) w,
                        if (game.display == 'sector' && !game.player.currentShip.isAtPort)
                          for (Widget w in getSectorLevelWidgets(sector)) w,
                        if (game.display == 'planet')
                          for (Widget w in getPlanetWidgets(sector)) w,
                      ],
                    ),
                    if (app.landscapeDisplay)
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
                )
              : Center(
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      // for (Widget w in getReturnToMainDisplayWidget()) w,
                    ],
                  ),
                ),
        ),
      ),
    ),
    );
  }
}
