import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/dialog_args.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';

class WeaponsArrayWidget extends StatefulWidget {
  @override
  State<WeaponsArrayWidget> createState() => _WeaponsArrayWidgetState();
}

class _WeaponsArrayWidgetState extends State<WeaponsArrayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  int lastSectorVisited = 0;
  Map<String, dynamic> animationParams = {};
  bool launchInProgress = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
  }

  Widget getWeaponsArrayWidget(String type) {
    Ship ship = game.player.currentShip;

    String img = '';
    String name = '';
    int amt = 0;
    bool itemClickable = true;
    String question = '';
    int turnsNeeded = 0;
    bool showDeployWithCountDialog = false;
    String deployButtonName = 'DEPLOY';
    bool showWarpButtons = false;
    bool showOwnershipButtons = false;
    Inventory? inv;
    String customDisabledMsg = '';

    if (type == 'itemBloomMissile') {
      name = 'Bloom Missiles';
      amt = ship.getInventoryCount(type);
      question = 'FIRE BLOOM MISSILE?';
      turnsNeeded = game.galaxy.getIntProperty('turnsToFireBloomMissile');
      img = type.replaceAll('item', '').toLowerCase() + '.png';
      if (game.currentSector.isImperialSpace || game.currentSector.safeZone || game.player.currentShip.currentPlanetID > 0 || game.player.currentShip.currentPortID > 0) {
        itemClickable = false;
        customDisabledMsg = 'CANNOT FIRE BLOOM MISSILES IN IMPERIAL SPACE OR SAFE ZONES, ON PLANETS OR AT PORTS.';
      }
    } else if (type == 'itemRedMatterDevice') {
      name = 'Red Matter Device';
      amt = ship.getInventoryCount(type);
      question = 'DEPLOY RED MATTER DEVICE ON THIS PLANET? THIS WILL DESTROY THE PLANET AND ALL ITS INHABITANTS!';
      turnsNeeded = game.galaxy.getIntProperty('turnsToDeployRedMatterDevice');
      img = type.replaceAll('item', '').toLowerCase() + '.png';

      if (amt == 0 || ship.currentPlanetID == 0 || game.currentSector.isImperialSpace || game.currentSector.safeZone || game.currentSector.getPlanetByID(ship.currentPlanetID) == null || game.currentSector.getPlanetByID(ship.currentPlanetID)!.npc) {
        itemClickable = false;
      }

      inv = ship.getInventoryItem('itemRedMatterDevice');

      itemClickable = false;
      customDisabledMsg = 'CANNOT DEPLOY RED MATTER DEVICES IN IMPERIAL SPACE OR SAFE ZONES, OR ON NEUTRAL PLANETS.';
    } else if (type == 'itemCloakingDevice') {
      name = 'Cloaking Devices';
      amt = ship.getInventoryCount(type);
      if (game.player.isEvil && game.currentSector.isImperialSpace) {
        question = 'You are an evil player. Activating the cloaking device may have dire consequences in Imperial Space.\n\nDo you wish to proceed?';
      } else if (game.player.currentShip.fighters > 99 && game.currentSector.isImperialSpace) {
        question = 'You are too heavily armed. Activating the cloaking device will get you towed out of Imperial Space.\n\nDo you wish to proceed?';
      } else {
        question = 'ACTIVATE CLOAKING DEVICE?';
      }
      turnsNeeded = game.galaxy.getIntProperty('turnsToDeployCloakingDevice');
      img = type.replaceAll('item', '').toLowerCase() + '.png';
    } else if (type == 'itemPhotonMissile') {
      name = 'Photon Missiles';
      amt = ship.getInventoryCount(type);
      question = 'LAUNCH PHOTON MISSILES??';
      turnsNeeded = game.galaxy.getIntProperty('turnsToLaunchPhotonMissile');
      img = type.replaceAll('item', '').toLowerCase() + '.png';
      showDeployWithCountDialog = true;
      deployButtonName = 'LAUNCH';
      showWarpButtons = true;

      if (game.currentSector.isImperialSpace || game.currentSector.safeZone || game.player.currentShip.currentPlanetID > 0 || game.player.currentShip.currentPortID > 0) {
        itemClickable = false;
        customDisabledMsg = 'CANNOT LAUNCH PHOTON MISSILES IN IMPERIAL SPACE OR SAFE ZONES, OR WHILE ON PLANETS OR AT PORTS.';
      }

      img = type.replaceAll('item', '').toLowerCase() + '.png';
    } else if (type == 'itemMarkerBeacon') {
      name = 'Marker Beacons';
      amt = ship.getInventoryCount(type);
      question = 'DEPLOY MARKER BEACON?';
      turnsNeeded = game.galaxy.getIntProperty('turnsToDeployMarkerBeacon');
      img = type.replaceAll('item', '').toLowerCase() + '.png';
    } else if (type == 'itemMineDisruptor') {
      name = 'Mine Disruptors';
      amt = ship.getInventoryCount(type);
      question = 'FIRE MINE DISRUPTORS?';
      turnsNeeded = game.galaxy.getIntProperty('turnsToFireMineDistruptor');
      img = type.replaceAll('item', '').toLowerCase() + '.png';
      showDeployWithCountDialog = true;
      deployButtonName = 'FIRE';
      showWarpButtons = true;
      showOwnershipButtons = false;

      if (game.currentSector.isImperialSpace || game.currentSector.safeZone || game.player.currentShip.currentPlanetID > 0 || game.player.currentShip.currentPortID > 0) {
        itemClickable = false;
        customDisabledMsg = 'CANNOT FIRE MINE DISRUPTERS IN IMPERIAL SPACE OR SAFE ZONES, OR WHILE ON PLANETS OR AT PORTS.';
      }
    }

    if (game.player.turnsLeft < turnsNeeded || amt == 0 || ship.isAtPort) {
      itemClickable = false;
    }

    return MouseRegion(
      cursor: itemClickable ? SystemMouseCursors.click : SystemMouseCursors.basic,
      child: GestureDetector(
        onTap: () {
          if (itemClickable) {
            if (game.actionInProgress) {
              return;
            }

            if (type == 'itemMarkerBeacon') {
              // this item has it's own confirmation screen
              launchItemIntoSector(type, 1);
            } else if (showDeployWithCountDialog) {
              List<int> warpButtons = [];

              for (Warp w in game.currentSector.warps) {
                warpButtons.add(w.sectorNumberTo);
              }

              game.customWidgetOverlay = DeployItemWithCountWidget(
                title: question + ' (MAX: ' + ship.getInventoryCount(type).toString() + ')',
                width: app.stageContentWidth * .65,
                height: app.stageContentHeight * .65,
                sliderMin: 0,
                sliderMax: ship.getInventoryCount(type),
                showOwnershipButtons: showOwnershipButtons,
                img: 'assets/images/' + img,
                deployButtonName: deployButtonName,
                showWarpList: showWarpButtons,
                warps: warpButtons,
                deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                  if (btn == deployButtonName) {
                    if (type == 'itemMineDisruptor') {
                      game.fireMineDisruptors(cnt, ownership, targetSector);
                    } else if (type == 'itemPhotonMissile') {
                      game.launchPhotonMissiles(cnt, ownership, targetSector);
                    }

                    game.showingCustomWidgetOverlay = false;
                  }
                },
              );
              game.showingCustomWidgetOverlay = true;
              app.notifier.rebuildGameScreen();
            } else {
              app.showSimpleDialog('CONFIRM', question, ['YES', 'NO'], (btn) {
                if (btn == 'YES') {
                  if (type == 'itemRedMatterDevice') {
                    game.deployRedMatterDevice(game.currentSector.getPlanetByID(ship.currentPlanetID)!, inv!);
                  } else if (type == 'itemCloakingDevice') {
                    game.actionInProgress = true;
                    app.showBanner('ACTIVATING CLOAKING DEVICE...');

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
                          app.clearBanner();
                          app.showFlushbarMessage('UNABLE TO CLOAK.');
                        }
                      });
                    });
                  } else {
                    launchItemIntoSector(type, 1);
                  }
                }
              }, topLeftImage: 'assets/images/' + img, topRightImage: 'assets/images/' + img);
            }
          } else {
            if (ship.isAtPort) {
              game.showFlushbarMessage(context, 'YOU CANNOT TAKE THIS ACTION AT PORT.');
            } else if (amt == 0) {
              game.showFlushbarMessage(context, 'YOU DO NOT HAVE ANY ' + name.toUpperCase() + '. YOU CAN BUY THEM AT THE STARDOCK!');
            } else if (game.player.turnsLeft < turnsNeeded) {
              game.showFlushbarMessage(context, 'NOT ENOUGH TURNS TO PERFORM THIS ACTION.');
            } else if (customDisabledMsg.isNotEmpty) {
              game.showFlushbarMessage(context, customDisabledMsg);
            }
          }
        },
        child: Container(
          width: app.weaponsArrayWidth * .9,
          child: Opacity(
            opacity: itemClickable ? 1.0 : .62,
            child: Container(
              width: app.weaponsArrayWidth * .82,
              padding: EdgeInsets.symmetric(
                horizontal: app.standardPadding,
                vertical: app.standardPadding * .65,
              ),
              decoration: BoxDecoration(
                color: Colors.black.withAlpha(220),
                border: Border.all(color: itemClickable ? Colors.cyanAccent.withAlpha(160) : Colors.white24, width: 1.0),
              ),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    amt.toString(),
                    textAlign: TextAlign.center,
                    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontWeight: FontWeight.bold),
                  ),
                  SizedBox(height: app.standardPadding * .25),
                  FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(
                      name.toUpperCase(),
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_XXSMALL,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Future launchItemIntoSector(String itemKey, int cnt) async {
    if (game.actionInProgress) {
      return;
    }

    if (itemKey == 'itemBloomMissile') {
      game.fireBloomMissile();
    } else if (itemKey == 'itemMarkerBeacon') {
      game.deployBeacon();
    } else if (itemKey == 'itemMineDisruptor') {
    } else {
      app.notifier.rebuildGameScreen();
    }
  }

  @override
  Widget build(BuildContext context) {
    if (lastSectorVisited != game.currentSectorNumber) {
      lastSectorVisited = game.currentSectorNumber;
    }

    return Container(
      clipBehavior: Clip.none,
      width: app.weaponsArrayWidth,
      height: app.weaponsArrayHeight,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          Container(
            width: app.weaponsArrayWidth,
            height: app.weaponsArrayHeight,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.spaceEvenly,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                getWeaponsArrayWidget('itemBloomMissile'),
                getWeaponsArrayWidget('itemRedMatterDevice'),
                getWeaponsArrayWidget('itemCloakingDevice'),
                getWeaponsArrayWidget('itemPhotonMissile'),
                getWeaponsArrayWidget('itemMineDisruptor'),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
