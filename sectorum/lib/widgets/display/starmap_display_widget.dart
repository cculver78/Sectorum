import 'dart:collection';
import 'dart:convert';
import 'dart:math';
import 'dart:ui' as ui;

import 'package:flame/components.dart';
import 'package:flame/extensions.dart';
import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/models/pve_known_objective.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/resource_manager.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/canvas_util.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/probe_launch_selector_widget.dart';
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';
import 'package:sectorum/widgets/colony_route_edit_dialog.dart';
import 'package:sectorum/widgets/trade_route_edit_dialog.dart';

Rect starmapNoteRect(Rect sectorRect) {
  return Rect.fromLTWH(
    sectorRect.left - (sectorRect.width * .1),
    sectorRect.bottom,
    sectorRect.width * 1.2,
    sectorRect.width * .4,
  );
}

class StarmapDisplayWidget extends StatefulWidget {
  @override
  State<StarmapDisplayWidget> createState() => _StarmapDisplayWidgetState();
}

class _StarmapDisplayWidgetState extends State<StarmapDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  TransformationController mapController = TransformationController();
  MapPainter mapPainter = MapPainter();
  FocusNode pageFocusNode = FocusNode();

  int lastCurrentSectorNumber = 0;
  int lastMapPointerDownMs = 0;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      game.resetTradeRouteArgs();

      if (!ResourceManager.resourcesLoaded) {}

      if (game.displayArgs.containsKey('focusonsectornumber')) {
        Future.delayed(Duration(milliseconds: 250), () {
          Rect vsdRect = mapPainter.getRectForSector(mapPainter.vsdMap[game.displayArgs['focusonsectornumber']!]!, 0.0, 0.0);

          double newXOffset = (app.displayWidth * .5) - vsdRect.center.dx;
          double newYOffset = (app.display2Height * .5) - vsdRect.center.dy;

          game.mapOffsetX = newXOffset;
          game.mapOffsetY = newYOffset;

          refreshMap();
        });
      }

      if (game.operationsData.isEmpty || game.operationsDataOutOfDate) {
        game.loadOperationsData(() {
          refreshMap();
        });
      }

      if (game.player.corporationID > 0) {
        if (!game.operationsData.containsKey('corpPlanets')) {
          app.galaxyManager.getCorporationPlanets(game.activeGalaxyID, game.player.corporationID, (result) {
            if (result != ProtocolCodes.FAILURE) {
              List<Planet> corpPlanets = [];
              for (dynamic d in jsonDecode(result)) {
                corpPlanets.add(Planet.fromJson(d));
              }
              game.operationsData['corpPlanets'] = corpPlanets;
              refreshMap();
            }
          });
        }

        if (!game.operationsData.containsKey('corpFighters') || !game.operationsData.containsKey('corpMines') || game.operationsDataOutOfDate) {
          app.galaxyManager.getCorpFightersAndMines(game.activeGalaxyID, 0, game.player.corporationID, (result) {
            if (result != ProtocolCodes.FAILURE) {
              List<SectorItem> corpFighters = [];
              List<SectorItem> corpMines = [];
              for (dynamic d in jsonDecode(result)) {
                SectorItem si = SectorItem.fromJson(d);
                if (si.itemKey == 'fighters') {
                  corpFighters.add(si);
                } else if (si.itemKey == 'itemSentryMine' || si.itemKey == 'itemTrackingMine') {
                  corpMines.add(si);
                }
              }
              game.operationsData['corpFighters'] = corpFighters;
              game.operationsData['corpMines'] = corpMines;
              refreshMap();
            }
          });
        }
      }

      if (game.mapNotes == null) {
        app.galaxyManager.getMapNotes(game.activeGalaxyID, (result) {
          if (result != ProtocolCodes.FAILURE) {
            game.mapNotes = {};

            List<dynamic> list = jsonDecode(result);

            for (dynamic d in list) {
              MapNote mapNote = MapNote.fromJson(d);

              game.mapNotes![mapNote.sectorNumber] = mapNote;
            }

            refreshMap();
          }
        });
      }

      firstLoad = false;
    }

    if (game.mapZoomFactor < 0) {
      game.mapZoomFactor = 2;
    }

    game.centerMapOnShipFn = centerOnShip;
  }

  void zoomIn() {
    double oldZoom = game.mapZoomFactor;
    game.mapZoomFactor += 1;

    if (game.mapZoomFactor > 10) {
      game.mapZoomFactor = 10;
    }

    // we use the zoom ratio to also move the offset factors to keep center of screen in the middle
    double zoomIncreaseRatio = game.mapZoomFactor / oldZoom;
    game.mapOffsetX *= zoomIncreaseRatio;
    game.mapOffsetY *= zoomIncreaseRatio;

    mapPainter = MapPainter();
    setState(() {});
  }

  void zoomOut() {
    double oldZoom = game.mapZoomFactor;
    if (game.mapZoomFactor <= 2) {
      game.mapZoomFactor *= .5;
    } else {
      game.mapZoomFactor -= 1;
    }

    if (game.mapZoomFactor < .1) {
      game.mapZoomFactor = .1;
    }

    // we use the zoom ratio to also move the offset factors to keep center of screen in the middle
    double zoomIncreaseRatio = game.mapZoomFactor / oldZoom;
    game.mapOffsetX *= zoomIncreaseRatio;
    game.mapOffsetY *= zoomIncreaseRatio;

    mapPainter = MapPainter();
    setState(() {});
  }

  void moveMap(bool left, bool up, bool right, bool down) {
    if (left) {
      game.mapOffsetX += app.displayWidth * .1;
    } else if (right) {
      game.mapOffsetX += app.displayWidth * -.1;
    } else if (up) {
      game.mapOffsetY += app.displayWidth * .1;
    } else if (down) {
      game.mapOffsetY += app.displayWidth * -.1;
    }

    mapPainter = MapPainter();
    setState(() {});
  }

  void centerMap() {
    if (!mounted) {
      return;
    }

    game.mapOffsetX = 0;
    game.mapOffsetY = 0;
    game.mapZoomFactor = 2;

    mapPainter = MapPainter();
    setState(() {});
  }

  void centerOnShip() {
    if (!mounted) {
      return;
    }

    if (!mapPainter.vsdMap.containsKey(game.player.currentSectorNumber)) {
      return;
    }

    Rect vsdRect = mapPainter.getRectForSector(mapPainter.vsdMap[game.player.currentSectorNumber]!, 0.0, 0.0);

    game.mapOffsetX = (app.displayWidth * .5) - vsdRect.center.dx;
    game.mapOffsetY = (app.display2Height * .5) - vsdRect.center.dy;

    mapPainter = MapPainter();
    setState(() {});
  }

  void findNoteOnMap() {
    int sectorNumber = 0;
    app.showTextEntryDialog('ENTER NOTE TO FIND:', '', false, (btn, val) {
      if (btn == 'DONE') {
        if (val.isNotEmpty) {
          game.mapNotes!.forEach((key, value) {
            if (value.notes.toLowerCase().contains(val.toLowerCase())) {
              sectorNumber = key;
            }
          });

          if (sectorNumber > 0) {
            Rect vsdRect = mapPainter.getRectForSector(mapPainter.vsdMap[sectorNumber]!, 0.0, 0.0);

            double newXOffset = (app.displayWidth * .5) - vsdRect.center.dx;
            double newYOffset = (app.display2Height * .5) - vsdRect.center.dy;

            game.mapOffsetX = newXOffset;
            game.mapOffsetY = newYOffset;

            refreshMap();
          } else {
            app.showFlushbarMessage('NOTE NOT FOUND');
          }
        }
      }
    });
  }

  void showStarmapLegendDialog() {
    app.showSimpleDialog(
      'STARMAP LEGEND & HELP',
      'SECTOR ASSETS INDICATORS\n'
      '-------------------------\n'
      'When zoomed in, sectors with your assets or corporate assets display small color-coded shapes with black borders in their top-left corner:\n\n'
      '• CIRCLE (Left): Planet present\n'
      '• SQUARE (Middle): Deployed Fighters present\n'
      '• DIAMOND (Right): Deployed Mines present\n\n'
      'INDICATOR COLORS:\n'
      '• GREEN: Personal assets\n'
      '• BLUE: Corporate assets\n'
      '• CYAN: Both personal and corporate assets\n\n'
      'MAP NAVIGATION:\n'
      '• Drag to pan the starmap.\n'
      '• Use scroll wheel or +/- buttons to zoom.\n'
      '• Tap a sector to view details, dock, land, or lock wormdrive.',
      ['CLOSE'],
      (btn) {
        app.closeDialog();
      },
      type: 'mediumLandscapeDialog',
    );
  }

  void lightRectClicked(int sectorNumber, Rect sectorRect) {
    MapNote mapNote = MapNote();

    if (game.mapNotes != null) {
      if (game.mapNotes!.containsKey(sectorNumber)) {
        mapNote = game.mapNotes![sectorNumber]!;
      } else {
        mapNote = MapNote();
        mapNote.galaxyID = game.activeGalaxyID;
        mapNote.sectorNumber = sectorNumber;
        mapNote.playerID = game.activePlayerID;

        game.mapNotes![sectorNumber] = mapNote;
      }
    }

    if (mapNote.goodSector) {
      mapNote.goodSector = false;
      mapNote.warningSector = true;
    } else if (mapNote.warningSector) {
      mapNote.warningSector = false;
      mapNote.badSector = true;
    } else if (mapNote.badSector) {
      mapNote.badSector = false;
    } else {
      mapNote.goodSector = true;
    }

    if (!mapNote.goodSector && !mapNote.warningSector && !mapNote.badSector && mapNote.notes.isEmpty) {
      if (mapNote.mapNoteID > 0) {
        app.galaxyManager.deleteMapNote(mapNote.mapNoteID, mapNote.galaxyID, (_) {});
      }
      game.mapNotes!.remove(sectorNumber);
    } else {
      app.galaxyManager.saveMapNote(mapNote.mapNoteID, mapNote.galaxyID, mapNote.sectorNumber, mapNote.goodSector, mapNote.warningSector, mapNote.badSector, mapNote.notes, (result) {
        if (result != 'FAILURE') {
          int? newID = int.tryParse(result);
          if (newID != null) {
            mapNote.mapNoteID = newID;
          }
        }
      });
    }

    if (game.autopilotStartSector > 0) {
      calculateAutopilotPath(game.autopilotEndSector);
    }

    refreshMap();
  }

  void noteTextRectClicked(int sectorNumber, Rect sectorRect) {
    MapNote mapNote = MapNote();

    if (game.mapNotes != null) {
      if (game.mapNotes!.containsKey(sectorNumber)) {
        mapNote = game.mapNotes![sectorNumber]!;
      } else {
        mapNote = MapNote();
        mapNote.galaxyID = game.activeGalaxyID;
        mapNote.sectorNumber = sectorNumber;
        mapNote.playerID = game.activePlayerID;

        game.mapNotes![sectorNumber] = mapNote;
      }

      app.showTextEntryDialog('NOTE FOR SECTOR #' + sectorNumber.toString() + ':', mapNote.notes, false, (btn, val) {
        if (btn == 'DONE') {
          mapNote.notes = val.trim();

          if (!mapNote.goodSector && !mapNote.warningSector && !mapNote.badSector && mapNote.notes.isEmpty) {
            if (mapNote.mapNoteID > 0) {
              app.galaxyManager.deleteMapNote(mapNote.mapNoteID, mapNote.galaxyID, (_) {});
            }
            game.mapNotes!.remove(sectorNumber);
          } else {
            app.galaxyManager.saveMapNote(mapNote.mapNoteID, mapNote.galaxyID, mapNote.sectorNumber, mapNote.goodSector, mapNote.warningSector, mapNote.badSector, mapNote.notes, (result) {
              if (result != 'FAILURE') {
                int? newID = int.tryParse(result);
                if (newID != null) {
                  mapNote.mapNoteID = newID;
                }
              }
            });
          }

          refreshMap();
        }
      });
    }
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
              game.display = 'sector';
              game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
            }
          });
        } else {
          game.display = 'sector';
          game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
        }
      });
    } else {
      game.display = 'sector';
      game.moveShip(game.currentSectorNumber, sectorNumber, false, false, null);
    }
  }

  void sectorClicked(int sectorNumber, Rect sectorRect) {
    if (game.actionInProgress) {
      return;
    }

    if (game.mapMode == 'standard') {
      if (game.currentSectorNumber == sectorNumber) {
        // Check if the player is already in the clicked location.
        if (game.inCasino) {
          game.display = 'casino';
        } else {
          game.display = 'sector';
        }
        game.clearAutopilot();
        refreshMap();
        app.notifier.rebuildGameScreen();
      } else if (game.currentSector.hasWarpTo(sectorNumber)) {
        if (game.autopilotStartSector > 0) {
          game.clearAutopilot();
          refreshMap();
          return;
        }

        // Check if the sector has a warp to the clicked sector.
        if (game.player.currentShip.currentPortID > 0) {
          app.showSimpleDialog('WARNING', 'You cannot warp while docked at a port. Would you like to disembark first?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.attemptDisembark(game.currentSector, game.currentSector.port!, () {
                app.showFlushbarMessage('SHIP DISEMBARKED!');
              });
            }
          });
        } else if (game.player.currentShip.currentPlanetID > 0) {
          app.showSimpleDialog('WARNING', 'You cannot warp while on a planet. Would you like to launch first?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.attemptLaunch(false, () {
                app.showFlushbarMessage('SHIP LAUNCHED!');
              });
            }
          });
          return;
        } else if (game.player.currentShip.isBeingTowed) {
          app.showFlushbarMessage('YOU CANNOT MOVE WHILE BEING TOWED.');
          return;
        } else {
          if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
            app.showSimpleDialog(
                'CONFIRM',
                game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                    ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                    : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
                ['YES', 'NO'], (btn) {
               if (btn == 'YES') {
                doNavSentinelOrMoveShip(sectorNumber);
              }
            });
          } else {
            doNavSentinelOrMoveShip(sectorNumber);
          }
        }
      } else if (!game.player.currentShip.hasWormDrive) {
        if (game.autopilotStartSector > 0) {
          game.clearAutopilot();
          refreshMap();
          return;
        }

        if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
          app.showSimpleDialog(
              'CONFIRM',
              game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                  ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                  : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
              ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              // we are moving a non-adjacent sector
              app.showSimpleDialog('CONFIRM', 'Initialize autopilot?', ['YES', 'NO'], (btn) {
                if (btn == 'YES') {
                  calculateAutopilotPath(sectorNumber);
                }
              });
            }
          });
        } else {
          // we are moving a non-adjacent sector
          app.showSimpleDialog('CONFIRM', 'Initialize autopilot?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              calculateAutopilotPath(sectorNumber);
            }
          });
        }
      } else {
        // we are moving a non-adjacent sector and we DO have a worm drive
        if (game.autopilotStartSector > 0) {
          game.clearAutopilot();
          refreshMap();
          return;
        }

        if (game.player.currentShip.currentPortID > 0) {
          app.showSimpleDialog('WARNING', 'You cannot warp while docked at a port. Would you like to disembark first?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.attemptDisembark(game.currentSector, game.currentSector.port!, () {
                app.showFlushbarMessage('SHIP DISEMBARKED!');
              });
            }
          });
          return;
        } else if (game.player.currentShip.currentPlanetID > 0) {
          app.showSimpleDialog('WARNING', 'You cannot warp while on a planet. Would you like to launch first?', ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              game.attemptLaunch(false, () {
                app.showFlushbarMessage('SHIP LAUNCHED!');
              });
            }
          });
          return;
        } else if (game.player.currentShip.isTowingShip) {
          // can't use worm drive when towing a ship

          if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
            app.showSimpleDialog(
                'CONFIRM',
                game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                    ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                    : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
                ['YES', 'NO'], (btn) {
              if (btn == 'YES') {
                // we are moving a non-adjacent sector
                app.showSimpleDialog('CONFIRM', 'Initialize autopilot?', ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    calculateAutopilotPath(sectorNumber);
                  }
                });
              }
            });
          } else {
            // we are moving a non-adjacent sector
            app.showSimpleDialog('CONFIRM', 'Initialize autopilot?', ['YES', 'NO'], (btn) {
              if (btn == 'YES') {
                calculateAutopilotPath(sectorNumber);
              }
            });
          }

          return;
        } else if (game.player.currentShip.isBeingTowed) {
          app.showFlushbarMessage('YOU CANNOT WARP WHILE BEING TOWED.');
          return;
        }

        // we can use both autopilot and worm drive

        if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
          app.showSimpleDialog(
              'CONFIRM',
              game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                  ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                  : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
              ['YES', 'NO'], (btn) {
            if (btn == 'YES') {
              app.showSimpleDialog('CONFIRM', 'Start wormdrive or autopilot?' + (game.player.currentShip.fuelHolds == 0 ? '\n(not enough fuel for wormdrive)' : ''), [game.player.currentShip.fuelHolds == 0 ? 'WORMDRIVEDISABLED' : 'WORMDRIVE', 'AUTOPILOT', 'CANCEL'], (btn) {
                if (btn == 'WORMDRIVE') {
                  attemptWormDriveMove(sectorNumber);
                } else if (btn == 'AUTOPILOT') {
                  calculateAutopilotPath(sectorNumber);
                }
              });
            }
          });
        } else {
          app.showSimpleDialog('CONFIRM', 'Start wormdrive or autopilot?' + (game.player.currentShip.fuelHolds == 0 ? '\n(not enough fuel for wormdrive)' : ''), [game.player.currentShip.fuelHolds == 0 ? 'WORMDRIVEDISABLED' : 'WORMDRIVE', 'AUTOPILOT', 'CANCEL'], (btn) {
            if (btn == 'WORMDRIVE') {
              attemptWormDriveMove(sectorNumber);
            } else if (btn == 'AUTOPILOT') {
              calculateAutopilotPath(sectorNumber);
            }
          });
        }
      }
    } else if (game.mapMode == 'buildpath') {
      VisitedSectorData vsdFrom = game.getVisitedSectorDataForSector(game.autopilotPath.last)!;

      if (vsdFrom.warps.contains(sectorNumber)) {
        game.autopilotPath.add(sectorNumber);
        refreshMap();
      } else {
        if (game.autopilotStartSector > 0) {
          game.clearAutopilot();
          refreshMap();
          return;
        }
      }
    } else if (game.mapMode == 'traderouteselectstartsector') {
      if (game.newTradeRouteEligibleStartSectors.contains(sectorNumber)) {
        List<Ship> eligibleShips = [];

        for (Ship ship in game.player.ships.values) {
          if (ship.tradeRoutePath.isEmpty && !ship.piloted && ship.currentSectorNumber == sectorNumber && game.player.currentShipID != ship.shipID) {
            eligibleShips.add(ship);
          }
        }

        if (eligibleShips.length > 1) {
          app.showCustomWidgetDialog(
              ScrollableCenterContentWidget(
                  'SELECT SHIP',
                  null,
                  Container(
                    width: app.displayWidth * .6,
                    height: app.display2Height * .8,
                    padding: EdgeInsets.all(app.standardPadding * 2),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        for (Ship ship in eligibleShips)
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                game.mapMode = 'traderoutebuildpath';
                                game.tradeRouteStartSector = sectorNumber;
                                game.tradeRoutePath.add(sectorNumber);

                                game.tradeRouteActiveShipID = ship.shipID;
                                app.closeDialog();
                              },
                              child: Container(
                                margin: EdgeInsets.only(bottom: app.standardPadding),
                                child: Row(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Container(
                                      width: app.standardPadding * 8,
                                      height: app.standardPadding * 8,
                                      decoration: BoxDecoration(
                                        border: Border.all(width: 1.0, color: Colors.white54),
                                      ),
                                      child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                                    ),
                                    SizedBox(width: app.standardPadding),
                                    Text(ship.shipName + '\n(' + ship.shipClass.name + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                    Expanded(child: SizedBox()),
                                    Text(ship.totalHolds.toString() + ' HOLDS\n(' + ship.effectiveTurnsPerWarp.toString() + ' TPW)', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                  ],
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  app.displayWidth * .6,
                  app.display2Height * .8,
                  'CLOSE', () {
                app.closeDialog();
              }),
              app.displayWidth * .6,
              app.display2Height * .8);
        } else {
          game.mapMode = 'traderoutebuildpath';
          game.tradeRouteStartSector = sectorNumber;
          game.tradeRoutePath.add(sectorNumber);

          game.tradeRouteActiveShipID = eligibleShips.first.shipID;
        }
      } else {
        game.mapMode = 'traderoute';
        game.resetTradeRouteArgs();
      }

      refreshMap();
    } else if (game.mapMode == 'traderoutebuildpath') {
      VisitedSectorData vsdFrom = game.getVisitedSectorDataForSector(game.tradeRoutePath.last)!;

      if (vsdFrom.warps.contains(sectorNumber)) {
        game.tradeRoutePath.add(sectorNumber);
        refreshMap();
      } else {}
    } else if (game.mapMode == 'traderoute' || game.mapMode == 'selectexistingtraderoute') {
      List<Ship> shipsOnRoute = [];

      for (Ship ship in game.player.ships.values) {
        if (ship.tradeRoutePathList.contains(sectorNumber)) {
          shipsOnRoute.add(ship);
        }
      }

      if (shipsOnRoute.isNotEmpty) {
        if (shipsOnRoute.length > 1) {
          app.showCustomWidgetDialog(
              ScrollableCenterContentWidget(
                  'SELECT SHIP',
                  null,
                  Container(
                    width: app.displayWidth * .6,
                    height: app.display2Height * .8,
                    padding: EdgeInsets.all(app.standardPadding * 2),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        for (Ship ship in shipsOnRoute)
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                game.tradeRouteActiveShipID = ship.shipID;
                                app.closeDialog();
                                Future.delayed(Duration(milliseconds: 150), () {
                                  // give dlg chance to close before opening next one
                                  editTradeRoute(ship, ship.tradeRouteName, ship.tradeRouteGoodsAllocation, ship.tradeRoutePath);
                                });
                              },
                              child: Container(
                                margin: EdgeInsets.only(bottom: app.standardPadding),
                                child: Row(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Container(
                                      width: app.standardPadding * 8,
                                      height: app.standardPadding * 8,
                                      decoration: BoxDecoration(
                                        border: Border.all(width: 1.0, color: Colors.white54),
                                      ),
                                      child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                                    ),
                                    SizedBox(width: app.standardPadding),
                                    Text(ship.shipName + '\n(' + ship.shipClass.name + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                    Expanded(child: SizedBox()),
                                    Text(ship.tradeRouteName + '\n' + ship.tradeRoutePath.replaceAll('_', '-'), textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                  ],
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  app.displayWidth * .6,
                  app.display2Height * .8,
                  'CLOSE', () {
                app.closeDialog();
              }),
              app.displayWidth * .6,
              app.display2Height * .8);
        } else if (shipsOnRoute.length == 1) {
          Ship ship = shipsOnRoute.first;
          game.tradeRouteActiveShipID = ship.shipID;

          if (game.mapMode == 'selectexistingtraderoute') {
            game.mapMode = 'traderoutebuildpath';

            int firstSector = ship.tradeRoutePathList.first;

            game.tradeRouteStartSector = firstSector;
            ship.tradeRoutePath = firstSector.toString();
            ship.tradeRoutePathList = [firstSector];

            game.tradeRoutePath.clear();
            game.tradeRoutePath.add(firstSector);

            refreshMap();
          } else {
            editTradeRoute(ship, ship.tradeRouteName, ship.tradeRouteGoodsAllocation, ship.tradeRoutePath);
          }
        }
      } else {
        game.resetTradeRouteArgs();
        refreshMap();
      }
    } else if (game.mapMode == 'colonyrouteselectstartsector') {
      // Colony routes always start at sector 1 (Terra)
      if (game.newColonyRouteEligibleStartSectors.contains(sectorNumber)) {
        List<Ship> eligibleShips = [];

        for (Ship ship in game.player.ships.values) {
          if (ship.colonyRoutePath.isEmpty && !ship.piloted && ship.currentSectorNumber == sectorNumber && game.player.currentShipID != ship.shipID) {
            eligibleShips.add(ship);
          }
        }

        if (eligibleShips.length > 1) {
          app.showCustomWidgetDialog(
              ScrollableCenterContentWidget(
                  'SELECT SHIP',
                  null,
                  Container(
                    width: app.displayWidth * .6,
                    height: app.display2Height * .8,
                    padding: EdgeInsets.all(app.standardPadding * 2),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        for (Ship ship in eligibleShips)
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                game.mapMode = 'colonyroutebuildpath';
                                game.colonyRouteStartSector = sectorNumber;
                                game.colonyRoutePath.add(sectorNumber);

                                game.colonyRouteActiveShipID = ship.shipID;
                                app.closeDialog();
                              },
                              child: Container(
                                margin: EdgeInsets.only(bottom: app.standardPadding),
                                child: Row(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Container(
                                      width: app.standardPadding * 8,
                                      height: app.standardPadding * 8,
                                      decoration: BoxDecoration(
                                        border: Border.all(width: 1.0, color: Colors.white54),
                                      ),
                                      child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                                    ),
                                    SizedBox(width: app.standardPadding),
                                    Text(ship.shipName + '\n(' + ship.shipClass.name + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                    Expanded(child: SizedBox()),
                                    Text(ship.totalHolds.toString() + ' HOLDS\n(' + ship.effectiveTurnsPerWarp.toString() + ' TPW)', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                  ],
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  app.displayWidth * .6,
                  app.display2Height * .8,
                  'CLOSE', () {
                app.closeDialog();
              }),
              app.displayWidth * .6,
              app.display2Height * .8);
        } else {
          game.mapMode = 'colonyroutebuildpath';
          game.colonyRouteStartSector = sectorNumber;
          game.colonyRoutePath.add(sectorNumber);

          game.colonyRouteActiveShipID = eligibleShips.first.shipID;
        }
      } else {
        game.mapMode = 'colonyroute';
        game.resetColonyRouteArgs();
      }

      refreshMap();
    } else if (game.mapMode == 'colonyroutebuildpath') {
      VisitedSectorData vsdFrom = game.getVisitedSectorDataForSector(game.colonyRoutePath.last)!;

      if (vsdFrom.warps.contains(sectorNumber)) {
        game.colonyRoutePath.add(sectorNumber);
        refreshMap();
      }
    } else if (game.mapMode == 'colonyroute') {
      List<Ship> shipsOnRoute = [];

      for (Ship ship in game.player.ships.values) {
        if (ship.colonyRoutePathList.contains(sectorNumber)) {
          shipsOnRoute.add(ship);
        }
      }

      if (shipsOnRoute.isNotEmpty) {
        if (shipsOnRoute.length == 1) {
          Ship ship = shipsOnRoute.first;
          game.colonyRouteActiveShipID = ship.shipID;
          editColonyRoute(ship, ship.colonyRouteName, ship.colonyRoutePath, ship.colonyRoutePlanetID);
        } else {
          app.showCustomWidgetDialog(
              ScrollableCenterContentWidget(
                  'SELECT SHIP',
                  null,
                  Container(
                    width: app.displayWidth * .6,
                    height: app.display2Height * .8,
                    padding: EdgeInsets.all(app.standardPadding * 2),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        for (Ship ship in shipsOnRoute)
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                game.colonyRouteActiveShipID = ship.shipID;
                                app.closeDialog();
                                Future.delayed(Duration(milliseconds: 150), () {
                                  editColonyRoute(ship, ship.colonyRouteName, ship.colonyRoutePath, ship.colonyRoutePlanetID);
                                });
                              },
                              child: Container(
                                margin: EdgeInsets.only(bottom: app.standardPadding),
                                child: Row(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Container(
                                      width: app.standardPadding * 8,
                                      height: app.standardPadding * 8,
                                      decoration: BoxDecoration(
                                        border: Border.all(width: 1.0, color: Colors.white54),
                                      ),
                                      child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                                    ),
                                    SizedBox(width: app.standardPadding),
                                    Text(ship.shipName + '\n(' + ship.shipClass.name + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                    Expanded(child: SizedBox()),
                                    Text(ship.colonyRouteName + '\n' + ship.colonyRoutePath.replaceAll('_', '-'), textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                  ],
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  app.displayWidth * .6,
                  app.display2Height * .8,
                  'CLOSE', () {
                app.closeDialog();
              }),
              app.displayWidth * .6,
              app.display2Height * .8);
        }
      } else {
        game.resetColonyRouteArgs();
        refreshMap();
      }
    }
  }

  void calculateAutopilotPath(int toSectorNumber) {
    game.autopilotStartSector = game.currentSectorNumber;
    game.autopilotEndSector = toSectorNumber;
    game.autopilotPath = game.getShortestPathBetweenSectors(game.currentSectorNumber, toSectorNumber, false, false);
    game.autopilotPath.insert(0, game.currentSectorNumber);

    int sp = game.getShortestPathLengthBetweenSectors(game.currentSectorNumber, toSectorNumber, false, true);

    if (sp == 0) {
      app.showSimpleMessageDialog('WARNING', 'There is no direct path to this sector. You cannot use the autopilot to make this trip.');
    }

    refreshMap();
  }

  List<int> getUnvisitedWarpsFrom(int sectorNumber) {
    VisitedSectorData? vsd = game.getVisitedSectorDataForSector(sectorNumber);

    if (vsd == null) {
      return [];
    }

    return vsd.warps.where((warp) => !game.isSectorExplored(warp)).toList();
  }

  int findNearestFrontierSector([int targetSectorNumber = 0]) {
    if (targetSectorNumber > 0) {
      for (VisitedSectorData vsd in game.visitedSectorData.values) {
        if (vsd.warps.contains(targetSectorNumber)) {
          if (vsd.sectorNumber == game.currentSectorNumber || game.getShortestPathLengthBetweenSectors(game.currentSectorNumber, vsd.sectorNumber, false, false) > 0) {
            return vsd.sectorNumber;
          }
        }
      }
    }

    Set<int> checked = {game.currentSectorNumber};
    Queue<int> queue = Queue<int>();
    queue.add(game.currentSectorNumber);

    while (queue.isNotEmpty) {
      int sectorNumber = queue.removeFirst();

      if (getUnvisitedWarpsFrom(sectorNumber).isNotEmpty && (sectorNumber == game.currentSectorNumber || game.getShortestPathLengthBetweenSectors(game.currentSectorNumber, sectorNumber, false, false) > 0)) {
        return sectorNumber;
      }

      VisitedSectorData? vsd = game.getVisitedSectorDataForSector(sectorNumber);

      if (vsd != null) {
        for (int warp in vsd.warps) {
          if (!checked.contains(warp) && game.isSectorExplored(warp)) {
            checked.add(warp);
            queue.add(warp);
          }
        }
      }
    }

    return 0;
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

  void startExploreTowardUnknownSector(int targetSectorNumber) {
    int frontierSectorNumber = findNearestFrontierSector(targetSectorNumber);

    if (frontierSectorNumber == 0) {
      app.showSimpleMessageDialog('EXPLORE', 'No unexplored frontier sectors were found on your current starmap.');
      return;
    }

    if (frontierSectorNumber == game.currentSectorNumber) {
      List<int> unvisitedWarps = getUnvisitedWarpsFrom(frontierSectorNumber);

      if (unvisitedWarps.contains(targetSectorNumber)) {
        confirmUnexploredWarp(targetSectorNumber);
      } else if (unvisitedWarps.isNotEmpty) {
        confirmUnexploredWarp(unvisitedWarps.first);
      } else {
        app.showSimpleMessageDialog('EXPLORE', 'No unexplored warps are available from this sector.');
      }

      return;
    }

    game.autopilotStartSector = 0;
    game.autopilotEndSector = 0;
    game.autopilotPath.clear();

    calculateAutopilotPath(frontierSectorNumber);

    if (game.isAutopilotPathValid()) {
      String targetText = targetSectorNumber > 0 ? ' toward Sector #' + targetSectorNumber.toString() : '';
      app.showSimpleDialog(
        'EXPLORE',
        'Autopilot target set to frontier Sector #' + frontierSectorNumber.toString() + targetText + '. Engage autopilot to travel through known space, then choose an unexplored warp from the frontier.',
        ['OK'],
        (_) {},
        type: 'mediumLandscapeDialog',
        forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : null,
      );
    }
  }

  void nextUnexploredSectorClicked() {
    startExploreTowardUnknownSector(0);
  }

  bool isValidSectorNumber(int sectorNumber) {
    int maxSectorNumber = game.galaxy.getIntProperty('numberOfSectors', 1000);

    return sectorNumber >= 1 && sectorNumber <= maxSectorNumber;
  }

  void showInvalidSectorNumberMessage(int sectorNumber) {
    int maxSectorNumber = game.galaxy.getIntProperty('numberOfSectors', 1000);

    app.showFlushbarMessage('INVALID SECTOR #' + sectorNumber.toString() + '. ENTER A SECTOR BETWEEN 1 AND ' + maxSectorNumber.toString() + '.');
  }

  void attemptWormDriveMove(int sectorNumber) {
    game.actionInProgress = true;
    app.showBanner('SCANNING SECTOR...');

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.getShortestPath(game.activeGalaxyID, game.currentSectorNumber, sectorNumber, game.player.currentShip.hasQuantumTunneler, (pathResult) {
        if (pathResult == 'NONE' || pathResult.isEmpty) {
          game.actionInProgress = false;
          app.clearBanner();
          app.showSimpleMessageDialog('WARNING', 'There is no direct path to this sector. You cannot complete the jump.');
        } else {
          List<int> pathList = pathResult.split('_').map(int.parse).toList();
          int sp = pathList.length;
          int fuelCost = sp * game.galaxy.getIntProperty("fuelPerWormDriveJump");

          if (game.player.currentShip.hasInventory('crewNavigator')) {
            fuelCost = (fuelCost * .5).floor();
          }

          if (game.player.currentShip.hasInventory('artifactNebularPrism')) {
            fuelCost = (fuelCost * .5).floor();
          }

          if (game.player.currentShip.fuelHolds < fuelCost) {
            game.actionInProgress = false;
            app.clearBanner();
            app.showSimpleMessageDialog('WARNING', 'This jump requires ' + fuelCost.toString() + ' fuel. You do not have enough fuel holds to complete the jump.');
            return;
          }

          if (game.player.currentShip.hasInventory('crewNavigator')) {
            game.actionInProgress = false;
            app.clearBanner();
            String allSetMessage = "Sector $sectorNumber is $sp hops away from here and will cost " + fuelCost.toString() + " fuel ore.\n\nYour Navigator has locked the WormDrive.\nAll Systems Ready, shall we engage?";

            app.showSimpleDialog(
              'CONFIRM WORM DRIVE',
              allSetMessage,
              ['YES', 'NO'],
              (btn) {
                if (btn == 'YES') {
                  bool enoughFuel = game.player.currentShip.fuelHolds >= fuelCost;
                  bool enoughTurns = game.player.turnsLeft >= game.player.currentShip.turnsNeededToWarp;

                  if (enoughFuel && enoughTurns) {
                    game.moveShip(game.currentSectorNumber, sectorNumber, true, false, null, preferredPath: pathList);
                  } else {
                    if (!enoughFuel) {
                      app.showFlushbarMessage('NOT ENOUGH FUEL ORE');
                    }
                    if (!enoughTurns) {
                      app.showFlushbarMessage('NOT ENOUGH TURNS');
                    }
                  }
                }
              },
              type: 'mediumLandscapeDialog',
              forceTitleStyle: TextStyle(color: Colors.orange, fontSize: TextStyles.MEDIUM_FONT_SIZE),
            );
          } else {
            app.galaxyManager.doesPlayerHaveWormDriveBeaconInSector(game.activeGalaxyID, sectorNumber, (result) {
              game.actionInProgress = false;
              app.clearBanner();

              String warningMessage = "Sector $sectorNumber is $sp hops away from here and will cost " + fuelCost.toString() + " fuel ore.\n\n*** WARNING ***\nYou have no fighters in sector $sectorNumber.\nJump blind?";
              String allSetMessage = "Sector $sectorNumber is $sp hops away from here and will cost " + fuelCost.toString() + " fuel ore.\n\nLocating beacon pinpointed, WormDrive Locked.\nAll Systems Ready, shall we engage?";

              app.showSimpleDialog(
                'CONFIRM WORM DRIVE',
                result == 'Y' ? allSetMessage : warningMessage,
                ['YES', 'NO'],
                (btn) {
                  if (btn == 'YES') {
                    bool enoughFuel = game.player.currentShip.fuelHolds >= fuelCost;
                    bool enoughTurns = game.player.turnsLeft >= game.player.currentShip.turnsNeededToWarp;

                    if (enoughFuel && enoughTurns) {
                      game.moveShip(game.currentSectorNumber, sectorNumber, true, false, null, preferredPath: pathList);
                    } else {
                      if (!enoughFuel) {
                        app.showFlushbarMessage('NOT ENOUGH FUEL ORE');
                      }
                      if (!enoughTurns) {
                        app.showFlushbarMessage('NOT ENOUGH TURNS');
                      }
                    }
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
  }

  Future refreshMap() async {
    mapPainter = MapPainter();
    setState(() {});
  }

  Future selectAutopilotTargetSector() async {
    app.showCalculatorEntryDialog('ENTER SECTOR #:', '', true, 6, 999999, (btn, val) {
      if (btn == 'DONE') {
        int sn = int.parse(val);

        if (!isValidSectorNumber(sn)) {
          showInvalidSectorNumberMessage(sn);
        } else if (sn == game.currentSectorNumber) {
          app.showFlushbarMessage('YOU ARE ALREADY IN THIS SECTOR!');
        } else if (game.isSectorExplored(sn)) {
          if (game.player.currentShip.hasWormDrive && game.player.currentShip.fuelHolds > 0) {
            app.showSimpleDialog('CONFIRM', 'Use wormdrive or autopilot?', ['WORMDRIVE', 'AUTOPILOT', 'CANCEL'], (btn) {
              if (btn == 'WORMDRIVE') {
                attemptWormDriveMove(sn);
              } else if (btn == 'AUTOPILOT') {
                game.autopilotStartSector = 0;
                game.autopilotEndSector = 0;
                game.autopilotPath.clear();

                calculateAutopilotPath(sn);
              }
            });
          } else {
            game.autopilotStartSector = 0;
            game.autopilotEndSector = 0;
            game.autopilotPath.clear();

            calculateAutopilotPath(sn);
          }
        } else {
          app.showSimpleDialog(
            'EXPLORE UNKNOWN SECTOR',
            'Sector #' + sn.toString() + ' is uncharted. The nav computer can only autopilot through known space, but it can take you to the nearest frontier. Exploration may lead to hostile or hazardous sectors.\n\nExplore toward this sector?',
            ['YES', 'NO'],
            (btn) {
              if (btn == 'YES') {
                startExploreTowardUnknownSector(sn);
              }
            },
            type: 'mediumLandscapeDialog',
            forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : null,
          );
        }
      }
    });
  }

  Future executeAutopilotRouteClicked() async {
    if (game.isAutopilotPathValid()) {
      if (game.player.currentShip.currentPortID > 0) {
        app.showSimpleDialog('WARNING', 'You cannot warp while docked at a port. Would you like to disembark first?', ['YES', 'NO'], (btn) {
          if (btn == 'YES') {
            game.attemptDisembark(game.currentSector, game.currentSector.port!, () {
              app.showFlushbarMessage('SHIP DISEMBARKED!');
            });
          }
        });
        return;
      } else if (game.player.currentShip.currentPlanetID > 0) {
        app.showSimpleDialog('WARNING', 'You cannot warp while on a planet. Would you like to launch first?', ['YES', 'NO'], (btn) {
          if (btn == 'YES') {
            game.attemptLaunch(false, () {
              app.showFlushbarMessage('SHIP LAUNCHED!');
            });
          }
        });
        return;
      } else {
        app.showSimpleDialog('CONFIRM', 'Engage autopilot? Autopilot will disengage if enemy mines, fighters, ion cannons, or navhaz are found.\n\nEXPRESS: Skip over planets, ports and enemy ships.\nSTANDARD: Stop for planets, ports and enemy ships.', ['EXPRESS', 'STANDARD', 'CANCEL'], (btn) {
          if (btn == 'EXPRESS' || btn == 'STANDARD') {
            game.engageAutopilot(btn.toLowerCase(), (result) {
              centerOnShip();
            });
          }
        }, forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : null);
      }
    } else {
      app.showFlushbarMessage('INVALID AUTOPILOT PATH');
    }
  }

  void newTradeRouteClicked() {
    List<Ship> eligibleShips = [];
    int assignedRouteCount = 0;
    int pilotedCount = 0;
    int currentShipCount = 0;

    for (Ship ship in game.player.ships.values) {
      if (ship.tradeRoutePath.isEmpty && !ship.piloted && game.player.currentShipID != ship.shipID) {
        eligibleShips.add(ship);
      } else if (ship.tradeRoutePath.isNotEmpty) {
        assignedRouteCount++;
      } else if (game.player.currentShipID == ship.shipID) {
        currentShipCount++;
      } else if (ship.piloted) {
        pilotedCount++;
      }
    }

    if (eligibleShips.isNotEmpty) {
      game.mapMode = 'traderouteselectstartsector';

      game.newTradeRouteEligibleStartSectors.clear();

      for (Ship ship in eligibleShips) {
        game.newTradeRouteEligibleStartSectors.add(ship.currentSectorNumber);
      }

      app.showFlushbarMessage('CLICK A HIGHLIGHTED SECTOR TO SELECT AN UNMANNED SHIP');
    } else {
      app.showSimpleDialog(
        'NO ELIGIBLE SHIPS',
        'Trade routes require one of your ships to be unmanned, not your current ship, and not already assigned to a route.\n\n'
        'Current ship: $currentShipCount\n'
        'Piloted ships: $pilotedCount\n'
        'Already on routes: $assignedRouteCount',
        ['OK'],
        (_) {},
      );
    }

    refreshMap();
  }

  bool currentShipHasProbe() {
    Ship ship = game.player.currentShip;

    return ship.hasInventory('itemSubspaceProbeMini') ||
        ship.hasInventory('itemSubspaceProbeCarbon') ||
        ship.hasInventory('itemSubspaceProbeNitro') ||
        ship.hasInventory('itemSubspaceProbeBlade');
  }

  String getMapModeStatusText() {
    if (game.mapMode == 'traderoute') {
      return 'TRADE ROUTE MODE: CLICK NEW TO SELECT AN UNMANNED SHIP, OR EDIT TO CHANGE A ROUTE';
    } else if (game.mapMode == 'traderouteselectstartsector') {
      return 'TRADE ROUTE MODE: CLICK A HIGHLIGHTED SECTOR TO SELECT A SHIP';
    } else if (game.mapMode == 'traderoutebuildpath') {
      return 'TRADE ROUTE MODE: CLICK ADJACENT SECTORS, THEN SAVE';
    } else if (game.mapMode == 'selectexistingtraderoute') {
      return 'TRADE ROUTE MODE: CLICK A HIGHLIGHTED ROUTE START TO EDIT';
    } else if (game.mapMode == 'colonyroute') {
      return 'COLONY ROUTE MODE: CLICK NEW TO SELECT AN UNMANNED SHIP';
    } else if (game.mapMode == 'colonyrouteselectstartsector') {
      return 'COLONY ROUTE MODE: CLICK A HIGHLIGHTED SECTOR TO SELECT A SHIP';
    } else if (game.mapMode == 'colonyroutebuildpath') {
      return 'COLONY ROUTE MODE: CLICK ADJACENT SECTORS, THEN SAVE';
    } else if (game.mapMode == 'selectexistingcolonyroutestart') {
      return 'COLONY ROUTE MODE: CLICK A HIGHLIGHTED ROUTE START TO EDIT';
    }

    return '';
  }

  void saveTradeRoute() {
    if (game.mapMode == 'traderoutebuildpath') {
      Ship ship = game.player.getShipByID(game.tradeRouteActiveShipID);

      editTradeRoute(ship, 'TradeRoute ' + game.tradeRoutePath.join('-'), ship.tradeRouteGoodsAllocation.isNotEmpty ? ship.tradeRouteGoodsAllocation : '34_33_33', game.tradeRoutePath.join('_'));
    }
  }

  void selectExistingRouteClicked() {
    List<Ship> eligibleShips = [];

    for (Ship ship in game.player.ships.values) {
      if (ship.tradeRoutePath.isNotEmpty && !ship.piloted && game.player.currentShipID != ship.shipID) {
        game.newTradeRouteEligibleStartSectors.add(ship.tradeRoutePathList.first);
      }
    }

    if (game.newTradeRouteEligibleStartSectors.isNotEmpty) {
      game.mapMode = 'selectexistingtraderoute';
    } else {
      app.showFlushbarMessage('YOU HAVE NO TRADE ROUTES AVAILABLE TO EDIT');
    }

    refreshMap();
  }

  void editTradeRoute(Ship ship, String tradeRouteName, String goodsAllocation, String tradeRoutePath) {
    game.tradeRouteActiveShipID = ship.shipID;

    app.showCustomWidgetDialog(
      TradeRouteEditDialog(ship, tradeRouteName, goodsAllocation, tradeRoutePath, (btn) {
        if (btn == 'SAVE') {
          game.tradeRouteActiveShipID = 0;
          game.tradeRoutePath = [];
          game.mapMode = 'traderoute';
          refreshMap();
        } else if (btn == 'DELETE') {
          game.tradeRouteActiveShipID = 0;
          game.tradeRoutePath = [];
          game.mapMode = 'traderoute';
          refreshMap();
        }
      }),
      app.displayWidth * .9,
      app.screenHeight * .9,
    );
  }

  void newColonyRouteClicked() {
    List<Ship> eligibleShips = [];

    for (Ship ship in game.player.ships.values) {
      if (ship.colonyRoutePath.isEmpty && !ship.piloted && game.player.currentShipID != ship.shipID) {
        eligibleShips.add(ship);
      }
    }

    if (eligibleShips.isNotEmpty) {
      game.mapMode = 'colonyrouteselectstartsector';

      game.newColonyRouteEligibleStartSectors.clear();

      for (Ship ship in eligibleShips) {
        game.newColonyRouteEligibleStartSectors.add(ship.currentSectorNumber);
      }
    } else {
      app.showFlushbarMessage('YOU HAVE NO SHIPS AVAILABLE TO CHARTER A COLONY ROUTE');
    }

    refreshMap();
  }

  void saveColonyRouteFromPath() {
    if (game.mapMode == 'colonyroutebuildpath') {
      Ship ship = game.player.getShipByID(game.colonyRouteActiveShipID);

      editColonyRoute(ship, 'ColonyRoute ' + game.colonyRoutePath.join('-'), game.colonyRoutePath.join('_'), 0);
    }
  }

  void editColonyRoute(Ship ship, String colonyRouteName, String colonyRoutePath, int colonyRoutePlanetID) {
    game.colonyRouteActiveShipID = ship.shipID;

    // Get eligible planets in the destination sector
    List<Planet> eligiblePlanets = [];
    if (colonyRoutePath.isNotEmpty) {
      List<String> pathParts = colonyRoutePath.split('_');
      int destSectorNumber = int.parse(pathParts.last);

      // Check operations data for player's planets in the destination sector
      List<Planet>? allPlanets = game.operationsData['planets'] as List<Planet>?;
      if (allPlanets != null) {
        for (Planet p in allPlanets) {
          if (p.sectorNumber == destSectorNumber && (p.owningPlayerID == game.activePlayerID || (p.owningCorporationID > 0 && p.owningCorporationID == game.player.corporationID))) {
            eligiblePlanets.add(p);
          }
        }
      }
    }

    app.showCustomWidgetDialog(
      ColonyRouteEditDialog(ship, colonyRouteName, colonyRoutePath, colonyRoutePlanetID, eligiblePlanets, (btn) {
        if (btn == 'SAVE') {
          game.colonyRouteActiveShipID = 0;
          game.colonyRoutePath = [];
          game.mapMode = 'colonyroute';
          refreshMap();
        } else if (btn == 'DELETE') {
          game.colonyRouteActiveShipID = 0;
          game.colonyRoutePath = [];
          game.mapMode = 'colonyroute';
          refreshMap();
        }
      }),
      app.displayWidth * .9,
      app.screenHeight * .9,
    );
  }

  @override
  Widget build(BuildContext context) {
    mapPainter = MapPainter();

    if (lastCurrentSectorNumber == 0) {
      lastCurrentSectorNumber = game.currentSectorNumber;
    } else {
      if (lastCurrentSectorNumber != game.currentSectorNumber) {
        lastCurrentSectorNumber = game.currentSectorNumber;
        mapPainter = MapPainter();
      }
    }

    return Listener(
      onPointerSignal: (PointerSignalEvent event) {
        if (event is PointerScrollEvent) {
          if (event.scrollDelta.dy < 0) {
            zoomIn();
          } else if (event.scrollDelta.dy > 0) {
            zoomOut();
          }
        }
      },
      onPointerMove: (event) {
        game.mapOffsetX += event.delta.dx;
        game.mapOffsetY += event.delta.dy;
        mapPainter = MapPainter();
        setState(() {});
      },
      onPointerDown: (event) {
        lastMapPointerDownMs = event.timeStamp.inMilliseconds;
      },
      onPointerUp: (event) {
        int mapPointerUpMs = event.timeStamp.inMilliseconds;
        int msDiff = mapPointerUpMs - lastMapPointerDownMs;

        if (msDiff < 150) {
          Offset offset = event.localPosition;

          double btnSize = app.standardPadding * 9;
          double topPadding = app.standardPadding;

          // right buttons
          if (offset.dx > (app.displayWidth - btnSize)) {
            return;
          }

          // left buttons (the left side has top padding for the AP label)
          if (game.autopilotStartSector > 0) {
            // when ap menu is open, the entire left side is off limits
            if (offset.dx < btnSize) {
              return;
            }
          } else {
            if (offset.dx < btnSize && offset.dy < (btnSize + topPadding)) {
              return;
            }
          }

          // bottom buttons
          // quest button
          if (offset.dx < btnSize && offset.dy > (app.display2Height - btnSize)) {
            return;
          }

          // trade routes
          if (game.mapMode.contains('traderoute')) {
            if (offset.dx > (app.displayWidth - (btnSize * 2.5)) && offset.dy > (app.display2Height - btnSize)) {
              return;
            }
          }

          for (int key in mapPainter.vsdRects.keys) {
            if (!game.isSectorExplored(key)) {
              continue;
            }
            Rect rect = mapPainter.vsdRects[key] != null ? mapPainter.vsdRects[key]! : Rect.zero;

            Rect lightRect = Rect.fromLTWH(rect.right - (rect.width * .22), rect.top - (rect.width * .22), rect.width * .44, rect.width * .44);
            Rect notesRect = starmapNoteRect(rect);

            if (lightRect.containsPoint(Vector2(offset.dx, offset.dy))) {
              lightRectClicked(key, rect);
            } else if (notesRect.containsPoint(Vector2(offset.dx, offset.dy)) && game.mapNotes != null && game.mapNotes!.containsKey(key)) {
              MapNote mapNote = game.mapNotes![key]!;

              if (mapNote.goodSector || mapNote.warningSector || mapNote.badSector || mapNote.notes.isNotEmpty) {
                noteTextRectClicked(key, rect);
              } else {
                sectorClicked(key, rect);
              }
            } else if (rect.containsPoint(Vector2(offset.dx, offset.dy))) {
              sectorClicked(key, rect);
            }
          }
        }
      },
      child: RawKeyboardListener(
        focusNode: pageFocusNode,
        autofocus: true,
        onKey: (rke) {
          bool isKeyDown = rke is RawKeyDownEvent;

          if (isKeyDown) {
            String k = rke.logicalKey.keyLabel;
            k = k.toLowerCase();

            if (k == 'numpad add' || k == '=' || k == 'page down' || k == '+') {
              zoomIn();
            } else if (k == 'numpad subtract' || k == '-' || k == 'page up') {
              zoomOut();
            } else if (k == 'arrow right' || k == 'numpad 6' || k == 'd') {
              moveMap(false, false, true, false);
            } else if (k == 'arrow left' || k == 'numpad 4' || k == 'a') {
              moveMap(true, false, false, false);
            } else if (k == 'arrow up' || k == 'numpad 8' || k == 'w') {
              moveMap(false, true, false, false);
            } else if (k == 'arrow down' || k == 'numpad 2' || k == 's') {
              moveMap(false, false, false, true);
            }

            pageFocusNode.requestFocus();
          }
        },
        child: Container(
          width: app.displayWidth,
          height: app.display2Height,
          padding: EdgeInsets.all(app.displayWidth * .005),
          child: Stack(
            children: [
              if (ResourceManager.resourcesLoaded)
                Positioned(
                  top: 0,
                  left: 0,
                  width: app.displayWidth,
                  height: app.display2Height,
                  child: Container(
                    width: app.displayWidth,
                    height: app.display2Height,
                    child: RepaintBoundary(
                      child: CustomPaint(
                        painter: mapPainter,
                      ),
                    ),
                  ),
                ),
              Positioned(
                top: 0,
                left: 0,
                width: app.displayWidth,
                height: app.standardPadding * 5,
                child: Container(
                  width: app.displayWidth,
                  height: app.standardPadding * 5,
                  alignment: Alignment.center,
                  child: Text(game.galaxy.galaxyName.toUpperCase() + ' STAR MAP', style: TextStyles.STAGE_HEADER),
                ),
              ),
              if (game.mapMode == 'mapnotes')
                Positioned(
                  bottom: 0,
                  left: 0,
                  width: app.displayWidth,
                  height: app.standardPadding * 5,
                  child: Container(
                    width: app.displayWidth,
                    height: app.standardPadding * 5,
                    alignment: Alignment.center,
                    child: Text('MAP NOTE MODE', style: TextStyles.STAGE_HEADER.copyWith(color: Colors.yellow)),
                  ),
                ),
              if (getMapModeStatusText().isNotEmpty)
                Positioned(
                  bottom: app.standardPadding * 5.5,
                  left: 0,
                  width: app.displayWidth,
                  height: app.standardPadding * 5,
                  child: Container(
                    width: app.displayWidth,
                    height: app.standardPadding * 5,
                    alignment: Alignment.center,
                    color: Colors.black.withOpacity(.65),
                    child: FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text(
                        getMapModeStatusText(),
                        textAlign: TextAlign.center,
                        style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.yellow),
                      ),
                    ),
                  ),
                ),
              if (!ResourceManager.resourcesLoaded)
                Positioned(
                  top: 0,
                  left: 0,
                  width: app.displayWidth,
                  height: app.display2Height,
                  child: Container(
                    width: app.displayWidth,
                    height: app.display2Height,
                    child: Center(
                      child: Text('LOADING MAP RESOURCES...', style: TextStyles.DISPLAY_TEXT_LARGE),
                    ),
                  ),
                ),
              Positioned(
                left: app.portraitDisplay ? 0 : -4.75 * app.standardPadding,
                top: app.standardPadding * .5,
                width: app.weaponsArrayWidth,
                height: app.display2Height - (app.standardPadding * 3),
                child: Container(
                  width: app.weaponsArrayWidth,
                  height: app.display2Height,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      Text('AUTOPILOT:', style: TextStyles.DISPLAY_TEXT_XXSMALL),
                      AppButtonWidget(
                        'AUTOPILOT TARGET',
                        width: app.standardPadding * 8,
                        height: app.standardPadding * 8,
                        tooltip: game.autopilotEndSector > 0 ? 'CLEAR AUTOPILOT' : 'SET AUTOPILOT TARGET',
                        widgetContent: SizedBox(
                          width: app.standardPadding * 3,
                          height: app.standardPadding * 3,
                          child: Image.asset(game.autopilotEndSector > 0 ? 'assets/images/icon_minus.png' : 'assets/images/icon_numbers.png', fit: BoxFit.fill),
                        ),
                        clickFn: () {
                          game.mapMode = 'standard';

                          if (game.autopilotStartSector > 0) {
                            game.clearAutopilot();
                            game.resetTradeRouteArgs();
                            refreshMap();
                          } else {
                            game.resetTradeRouteArgs();
                            selectAutopilotTargetSector();
                          }
                        },
                      ),
                      SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector == 0)
                        AppButtonWidget(
                          'NEXT UNEXPLORED',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: 'NEXT UNEXPLORED SECTOR',
                          widgetContent: SizedBox(
                            width: app.standardPadding * 3,
                            height: app.standardPadding * 3,
                            child: Image.asset('assets/images/icon_question.png', fit: BoxFit.fill),
                          ),
                          clickFn: nextUnexploredSectorClicked,
                        ),
                      if (game.autopilotStartSector == 0) SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector > 0)
                        AppButtonWidget(
                          'USE GREEN SECTORS',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: game.autopilotUsingGreen ? 'AVOID GREEN MAP NOTES' : 'ALLOW GREEN MAP NOTES',
                          widgetContent: Stack(
                            children: [
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset('assets/images/greencircle.png', fit: BoxFit.fill),
                              ),
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset(game.autopilotUsingGreen ? 'assets/images/icon_circle_outlined.png' : 'assets/images/icon_block.png', fit: BoxFit.fill),
                              ),
                            ],
                          ),
                          clickFn: () {
                            game.autopilotUsingGreen = !game.autopilotUsingGreen;
                            calculateAutopilotPath(game.autopilotEndSector);
                            refreshMap();
                          },
                        ),
                      SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector > 0)
                        AppButtonWidget(
                          'USE YELLOW SECTORS',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: game.autopilotUsingYellow ? 'AVOID YELLOW MAP NOTES' : 'ALLOW YELLOW MAP NOTES',
                          widgetContent: Stack(
                            children: [
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset('assets/images/yellowcircle.png', fit: BoxFit.fill),
                              ),
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset(game.autopilotUsingYellow ? 'assets/images/icon_circle_outlined.png' : 'assets/images/icon_block.png', fit: BoxFit.fill),
                              ),
                            ],
                          ),
                          clickFn: () {
                            game.autopilotUsingYellow = !game.autopilotUsingYellow;
                            calculateAutopilotPath(game.autopilotEndSector);
                            refreshMap();
                          },
                        ),
                      SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector > 0)
                        AppButtonWidget(
                          'USE RED SECTORS',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: game.autopilotUsingRed ? 'AVOID RED MAP NOTES' : 'ALLOW RED MAP NOTES',
                          widgetContent: Stack(
                            children: [
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset('assets/images/redcircle.png', fit: BoxFit.fill),
                              ),
                              SizedBox(
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Image.asset(game.autopilotUsingRed ? 'assets/images/icon_circle_outlined.png' : 'assets/images/icon_block.png', fit: BoxFit.fill),
                              ),
                            ],
                          ),
                          clickFn: () {
                            game.autopilotUsingRed = !game.autopilotUsingRed;
                            calculateAutopilotPath(game.autopilotEndSector);
                            refreshMap();
                          },
                        ),
                      SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector > 0)
                        AppButtonWidget(
                          'BUILD AUTOPILOT PATH',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: 'BUILD AUTOPILOT PATH',
                          widgetContent: SizedBox(
                            width: app.standardPadding * 3,
                            height: app.standardPadding * 3,
                            child: Image.asset('assets/images/icon_build.png', fit: BoxFit.fill),
                          ),
                          clickFn: () {
                            game.mapMode = 'buildpath';
                            game.autopilotPath.clear();
                            game.autopilotPath.add(game.autopilotStartSector);
                            refreshMap();

                            app.showFlushbarMessage('CLICK THE NEXT SECTOR IN THE AUTOPILOT PATH');
                          },
                        ),
                      SizedBox(height: app.standardPadding),
                      if (game.autopilotStartSector > 0)
                        AppButtonWidget(
                          'ENGAGE AUTOPILOT',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: 'ENGAGE AUTOPILOT',
                          widgetContent: SizedBox(
                            width: app.standardPadding * 3,
                            height: app.standardPadding * 3,
                            child: Image.asset('assets/images/icon_play_circle.png', fit: BoxFit.fill),
                          ),
                          disabled: !game.isAutopilotPathValid(),
                          disabledClickMsg: 'AUTOPILOT PATH IS INVALID',
                          clickFn: executeAutopilotRouteClicked,
                        ),
                      Expanded(child: SizedBox()),
                      Text('QUESTS:', style: TextStyles.DISPLAY_TEXT_XXSMALL),
                      if (game.autopilotStartSector == 0)
                        AppButtonWidget(
                          'SHOW QUESTS',
                          width: app.standardPadding * 8,
                          height: app.standardPadding * 8,
                          tooltip: game.mapShowingQuests ? 'HIDE QUESTS' : 'SHOW QUESTS',
                          widgetContent: Container(
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            alignment: Alignment.center,
                            color: game.mapShowingQuests ? Colors.blue.withOpacity(.5) : Colors.transparent,
                            child: SizedBox(
                              width: app.standardPadding * 4,
                              height: app.standardPadding * 4,
                              child: SizedBox(
                                width: app.standardPadding * 4,
                                height: app.standardPadding * 4,
                                child: Image.asset('assets/images/menu_starmap_icon.png', fit: BoxFit.fill),
                              ),
                            ),
                          ),
                          clickFn: () {
                            game.mapShowingQuests = !game.mapShowingQuests;
                            refreshMap();
                          },
                        ),
                    ],
                  ),
                ),
              ),
              Positioned(
                right: app.standardPadding * .35,
                top: app.standardPadding * .5,
                width: app.weaponsArrayWidth * 3,
                height: app.display2Height,
                child: SizedBox(
                  width: app.weaponsArrayWidth * 3,
                  height: app.display2Height,
                  child: FittedBox(
                    alignment: Alignment.topRight,
                    fit: BoxFit.scaleDown,
                    child: SizedBox(
                      width: app.weaponsArrayWidth * 3,
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        mainAxisAlignment: MainAxisAlignment.start,
                        crossAxisAlignment: CrossAxisAlignment.end,
                        children: [
                          AppButtonWidget(
                            'ZOOM IN',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'ZOOM IN',
                            widgetContent: Icon(Icons.add, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            clickFn: zoomIn,
                          ),
                          SizedBox(height: app.standardPadding * 2),
                          AppButtonWidget(
                            'ZOOM OUT',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'ZOOM OUT',
                            widgetContent: Icon(Icons.remove, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            clickFn: zoomOut,
                          ),
                          SizedBox(height: app.standardPadding * 2),
                          AppButtonWidget(
                            'HELP / LEGEND',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'MAP LEGEND & HELP',
                            widgetContent: Icon(Icons.help_outline, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            clickFn: showStarmapLegendDialog,
                          ),
                          SizedBox(height: app.standardPadding * 2),
                          AppButtonWidget(
                            'CENTER MAP',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'CENTER MAP',
                            widgetContent: Icon(Icons.filter_center_focus, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            clickFn: centerMap,
                          ),
                          SizedBox(height: app.standardPadding),
                          AppButtonWidget(
                            'CENTER ON SHIP',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'CENTER ON SHIP',
                            widgetContent: Icon(Icons.rocket, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            clickFn: centerOnShip,
                          ),
                          SizedBox(height: app.standardPadding),
                          AppButtonWidget(
                            'FIND NOTE',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'FIND NOTE',
                            widgetContent: Icon(Icons.search, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                            disabled: false,
                            disabledClickMsg: 'IN DEVELOPMENT',
                            clickFn: findNoteOnMap,
                          ),
                          SizedBox(height: app.standardPadding),
                          AppButtonWidget(
                            'LAUNCH PROBE',
                            width: app.standardPadding * 8,
                            height: app.standardPadding * 8,
                            tooltip: 'LAUNCH SUBSPACE PROBE',
                            disabled: !currentShipHasProbe(),
                            disabledClickMsg: 'REQUIRES SUBSPACE PROBE',
                            widgetContent: SizedBox(
                              width: app.standardPadding * 3,
                              height: app.standardPadding * 3,
                              child: Image.asset('assets/images/subspaceprobenitro.png', fit: BoxFit.fill),
                            ),
                            clickFn: () {
                              app.showCustomWidgetDialog(
                                ProbeLaunchSelectorWidget(),
                                app.displayWidth * .8,
                                app.stageContentHeight * .8,
                                false,
                              );
                            },
                          ),
                          SizedBox(height: app.standardPadding * 2),
                          // right bottom buttons
                          Row(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              Text('COLONY ROUTES:', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_XXSMALL),
                            ],
                          ),
                          Row(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              if (game.mapMode.contains('colonyroute') && game.mapMode != 'colonyroutebuildpath')
                                AppButtonWidget(
                                  'NEW COLONY ROUTE',
                                  width: app.standardPadding * 8,
                                  height: app.standardPadding * 8,
                                  tooltip: 'NEW COLONY ROUTE',
                                  widgetContent: SizedBox(
                                    width: app.standardPadding * 3,
                                    height: app.standardPadding * 3,
                                    child: Image.asset('assets/images/icon_new_label.png', fit: BoxFit.fill),
                                  ),
                                  clickFn: newColonyRouteClicked,
                                ),
                              if (game.mapMode.contains('colonyroute') && game.mapMode != 'colonyroutebuildpath') SizedBox(width: app.standardPadding),
                              if (game.mapMode == 'colonyroutebuildpath')
                                AppButtonWidget(
                                  'SAVE COLONY ROUTE',
                                  width: app.standardPadding * 8,
                                  height: app.standardPadding * 8,
                                  tooltip: 'SAVE COLONY ROUTE',
                                  widgetContent: SizedBox(
                                    width: app.standardPadding * 3,
                                    height: app.standardPadding * 3,
                                    child: Image.asset('assets/images/icon_save.png', fit: BoxFit.fill),
                                  ),
                                  clickFn: saveColonyRouteFromPath,
                                ),
                              if (game.mapMode == 'colonyroutebuildpath') SizedBox(width: app.standardPadding),
                              AppButtonWidget(
                                game.mapMode.contains('colonyroute') ? 'EXIT COLONY ROUTES' : 'COLONY ROUTES',
                                width: app.standardPadding * 8,
                                height: app.standardPadding * 8,
                                tooltip: game.mapMode.contains('colonyroute') ? 'EXIT COLONY ROUTES' : 'COLONY ROUTES',
                                widgetContent: SizedBox(
                                  width: app.standardPadding * 3,
                                  height: app.standardPadding * 3,
                                  child: Icon(game.mapMode.contains('colonyroute') ? Icons.close : Icons.groups, color: Colors.white, size: app.standardPadding * 3),
                                ),
                                clickFn: () {
                                  game.clearAutopilot(false);

                                  game.resetColonyRouteArgs(false);

                                  if (game.mapMode.contains('colonyroute')) {
                                    game.mapMode = 'standard';
                                  } else {
                                    game.mapMode = 'colonyroute';
                                  }

                                  refreshMap();
                                },
                              ),
                            ],
                          ),
                          SizedBox(height: app.standardPadding),
                          Row(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              Text('TRADE ROUTES:', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_XXSMALL),
                            ],
                          ),
                          Row(
                            mainAxisAlignment: MainAxisAlignment.end,
                            children: [
                              if (game.mapMode.contains('traderoute') && game.mapMode != 'traderoutebuildpath')
                                AppButtonWidget(
                                  'NEW TRADE ROUTE',
                                  width: app.standardPadding * 8,
                                  height: app.standardPadding * 8,
                                  tooltip: 'NEW TRADE ROUTE',
                                  widgetContent: SizedBox(
                                    width: app.standardPadding * 3,
                                    height: app.standardPadding * 3,
                                    child: Image.asset('assets/images/icon_new_label.png', fit: BoxFit.fill),
                                  ),
                                  clickFn: newTradeRouteClicked,
                                ),
                              if (game.mapMode.contains('traderoute') && game.mapMode != 'traderoutebuildpath') SizedBox(width: app.standardPadding),
                              if (game.mapMode.contains('traderoute') && game.mapMode != 'traderoutebuildpath')
                                AppButtonWidget(
                                  'EDIT TRADE ROUTE',
                                  width: app.standardPadding * 8,
                                  height: app.standardPadding * 8,
                                  tooltip: 'EDIT TRADE ROUTE',
                                  widgetContent: SizedBox(
                                    width: app.standardPadding * 3,
                                    height: app.standardPadding * 3,
                                    child: Image.asset('assets/images/icon_edit_road.png', fit: BoxFit.fill),
                                  ),
                                  clickFn: selectExistingRouteClicked,
                                ),
                              if (game.mapMode.contains('traderoute') && game.mapMode != 'traderoutebuildpath') SizedBox(width: app.standardPadding),
                              if (game.mapMode == 'traderoutebuildpath')
                                AppButtonWidget(
                                  'SAVE TRADE ROUTE',
                                  width: app.standardPadding * 8,
                                  height: app.standardPadding * 8,
                                  tooltip: 'SAVE TRADE ROUTE',
                                  widgetContent: SizedBox(
                                    width: app.standardPadding * 3,
                                    height: app.standardPadding * 3,
                                    child: Image.asset('assets/images/icon_save.png', fit: BoxFit.fill),
                                  ),
                                  clickFn: saveTradeRoute,
                                ),
                              if (game.mapMode == 'traderoutebuildpath') SizedBox(width: app.standardPadding),
                              AppButtonWidget(
                                game.mapMode.contains('traderoute') ? 'EXIT TRADE ROUTES' : 'TRADE ROUTES',
                                width: app.standardPadding * 8,
                                height: app.standardPadding * 8,
                                tooltip: game.mapMode.contains('traderoute') ? 'EXIT TRADE ROUTES' : 'TRADE ROUTES',
                                widgetContent: SizedBox(
                                  width: app.standardPadding * 3,
                                  height: app.standardPadding * 3,
                                  child: Image.asset(game.mapMode.contains('traderoute') ? 'assets/images/icon_minus.png' : 'assets/images/icon_currency_exchange.png', fit: BoxFit.fill),
                                ),
                                clickFn: () {
                                  game.clearAutopilot(false);

                                  game.resetTradeRouteArgs(false);

                                  if (game.mapMode.contains('traderoute')) {
                                    game.mapMode = 'standard';
                                  } else {
                                    game.mapMode = 'traderoute';
                                  }

                                  refreshMap();
                                },
                              ),
                            ],
                          ),
                          SizedBox(height: app.standardPadding * 3),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class MapPainter extends CustomPainter {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Random coordinateRnd = Random();

  double sectorWidth = 0;
  static double sectorHeight = 0;

  static double sectorSpacing = SectorumApp.instance.standardPadding * 2;

  Map<int, VisitedSectorData> vsdMap = {};
  Map<int, Rect> vsdRects = {};
  List<int> vsdsThatAreVisible = [];
  List<int> drawnTerritories = [];

  static Paint sectorBorderPaint = Paint()
    ..color = Colors.white54
    ..style = PaintingStyle.stroke
    ..strokeWidth = 0.5;

  static Paint sectorBorderPaintBolder = Paint()
    ..color = Colors.white
    ..style = PaintingStyle.stroke
    ..strokeWidth = 4;

  static Paint sectorBorderPaintBold = Paint()
    ..color = Colors.white
    ..style = PaintingStyle.stroke
    ..strokeWidth = 2;

  static Paint sectorBorderNewPaintBold = Paint()
    ..color = Colors.yellow
    ..style = PaintingStyle.stroke
    ..strokeWidth = 2;

  static Paint sectorBorderPaintStardock = Paint()
    ..color = Colors.pink
    ..style = PaintingStyle.stroke
    ..strokeWidth = 2;

  static Paint sectorBorderPaintStardockBold = Paint()
    ..color = Colors.pink
    ..style = PaintingStyle.stroke
    ..strokeWidth = 3;

  static Paint sectorBorderPaintDanger = Paint()
    ..color = Colors.red
    ..style = PaintingStyle.stroke
    ..strokeWidth = 2.0;

  static Paint twoWayWarpPaint = Paint()
    ..color = Colors.white54
    ..style = PaintingStyle.stroke
    ..strokeWidth = 1;

  static Paint oneWapWarpPaint = Paint()
    ..color = Colors.red
    ..style = PaintingStyle.stroke
    ..strokeWidth = .5;

  static Paint wormholePaint = Paint()
    ..color = Colors.pink
    ..style = PaintingStyle.stroke
    ..strokeWidth = .5;

  static Paint blackPaint = Paint()..color = Colors.black;

  static Paint autopilotStrokePaint = Paint()
    ..color = Colors.purpleAccent
    ..style = PaintingStyle.stroke
    ..strokeWidth = 4;

  static Paint autopilotFillPaint = Paint()
    ..color = Colors.purpleAccent
    ..style = PaintingStyle.fill;

  static Paint tradeRouteStrokePaint = Paint()
    ..color = Colors.greenAccent
    ..style = PaintingStyle.stroke
    ..strokeWidth = 4;

  static TextPaint dataLabelPaintStatic = TextPaint(
    style: TextStyles.DISPLAY_TEXT_MEDIUM,
  );

  static TextPaint dataLabelPaintStaticRed = TextPaint(
    style: TextStyles.DISPLAY_TEXT_MEDIUM,
  );

  static TextPaint sectorNumberTextPaint = TextPaint(
    style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontWeight: FontWeight.bold),
  );

  static TextPaint sectorNumberTextLabelPaint = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL,
  );

  static TextPaint territoryLabelPaint = TextPaint(
    style: TextStyles.DISPLAY_TEXT_SMALL,
  );

  static TextPaint dataLabelPaint = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL,
  );

  static TextPaint dataLabelPaintBold = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontWeight: FontWeight.bold),
  );

  static TextPaint dataLabelPaintBlue = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue),
  );

  static TextPaint dataLabelPaintRed = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.red),
  );

  static TextPaint dataLabelPaintGreen = TextPaint(
    style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.green),
  );

  Rect viewportRect = Rect.zero;

  @override
  void paint(Canvas canvas, Size size) {
    coordinateRnd = Random(game.galaxy.galaxyID);

    sectorWidth = app.standardPadding * 4 * game.mapZoomFactor;
    sectorHeight = sectorWidth;
    sectorSpacing = sectorWidth;

    vsdMap.clear();
    vsdRects.clear();
    vsdsThatAreVisible.clear();
    drawnTerritories.clear();

    territoryLabelPaint = TextPaint(
      style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontSize: (TextStyles.SMALL_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    dataLabelPaint = TextPaint(
      style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontSize: (TextStyles.XS_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    dataLabelPaintBold = TextPaint(
      style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontWeight: FontWeight.bold, fontSize: (TextStyles.XS_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    dataLabelPaintBlue = TextPaint(
      style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.blue, fontSize: (TextStyles.XS_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    dataLabelPaintRed = TextPaint(
      style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.red, fontSize: (TextStyles.XS_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    dataLabelPaintGreen = TextPaint(
      style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.green, fontSize: (TextStyles.XS_FONT_SIZE * (game.mapZoomFactor / 4.0))),
    );

    sectorNumberTextPaint = TextPaint(
      style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontWeight: FontWeight.bold),
    );

    dataLabelPaintStatic = TextPaint(
      style: TextStyles.DISPLAY_TEXT_MEDIUM,
    );

    dataLabelPaintStaticRed = TextPaint(
      style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red),
    );

    // first get sector configs
    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      vsdMap[vsd.sectorNumber] = vsd;
      vsdRects[vsd.sectorNumber] = drawSector(canvas, vsd, false);
    }

    // draw territory circles and labels
    int middleCol = game.galaxy.middleCol;
    int middleRow = game.galaxy.middleRow;

    int pl = middleCol - 7; // protected left col
    int pr = middleCol + 7;
    int pt = middleRow - 7;
    int pb = middleRow + 7;

    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      if (vsd.territoryID > 0) {
        drawTerritoryBoundaries(canvas, vsd, vsdRects);
      } else {
        int col = vsd.sectorCoord.x as int;
        int row = vsd.sectorCoord.y as int;

        // the middle of the galaxy is the center of a 5x5 box (imperial space); then we go another 5 on either side for protected space
        if (col >= pl && col <= pr && row >= pt && row <= pb) {
          drawTerritoryBoundaries(canvas, vsd, vsdRects);
        }
      }
    }

    // next draw warps
    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      drawWarps(canvas, vsd, vsdMap, vsdRects, false);
    }

    // now draw sector content
    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      drawSector(canvas, vsd, true);
    }

    if (game.autopilotStartSector > 0) {
      drawAutopilotCircle(canvas, game.autopilotStartSector, vsdRects);
      drawAutopilotCircle(canvas, game.autopilotEndSector, vsdRects);

      for (int i = 0; i < game.autopilotPath.length - 1; i++) {
        drawAutopilotPath(canvas, game.autopilotPath[i], game.autopilotPath[i + 1], vsdRects);
      }

      if (game.mapMode == 'buildpath') {
        drawSectorEntryEndPathCircle(canvas);
      }

      if (game.autopilotPath.isNotEmpty) {
        if (!game.isAutopilotPathValid()) {
          dataLabelPaintStaticRed.render(canvas, 'AUTOPILOT PATH: ' + game.autopilotPath.join(', ') + ' [INVALID PATH]', Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        } else {
          dataLabelPaintStatic.render(canvas, 'AUTOPILOT PATH: ' + game.autopilotPath.join(', '), Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        }
      }
    }

    if (game.mapMode == 'traderoutebuildpath') {
      drawAutopilotCircle(canvas, game.tradeRouteStartSector, vsdRects);

      for (int i = 0; i < game.tradeRoutePath.length - 1; i++) {
        drawAutopilotPath(canvas, game.tradeRoutePath[i], game.tradeRoutePath[i + 1], vsdRects);
      }

      if (game.tradeRoutePath.isNotEmpty) {
        if (game.tradeRoutePath.length <= 1) {
          dataLabelPaintStaticRed.render(canvas, 'TRADEROUTE PATH: ' + game.tradeRoutePath.join(', ') + ' [INVALID PATH]', Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        } else {
          dataLabelPaintStatic.render(canvas, 'TRADEROUTE PATH: ' + game.tradeRoutePath.join(', '), Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        }
      }
    }

    if (game.mapMode.contains('traderoute')) {
      int routeNumber = 0;
      for (Ship ship in game.player.ships.values) {
        if (ship.tradeRoutePathList.isNotEmpty) {
          Color color = Constants.RANDOM_COLORS[routeNumber % Constants.RANDOM_COLORS.length];

          Paint ptFill = Paint()
            ..style = PaintingStyle.fill
            ..color = color;

          Paint ptStroke = Paint()
            ..style = PaintingStyle.stroke
            ..strokeWidth = 4
            ..color = color;

          for (int i = 0; i < ship.tradeRoutePathList.length - 1; i++) {
            drawAutopilotCircle(
              canvas,
              ship.tradeRoutePathList[i],
              vsdRects,
              ptFill,
              routeNumber * sectorWidth * .1,
            );

            drawAutopilotCircle(
              canvas,
              ship.tradeRoutePathList[i + 1],
              vsdRects,
              ptFill,
              routeNumber * sectorWidth * .1,
            );

            drawAutopilotPath(
              canvas,
              ship.tradeRoutePathList[i],
              ship.tradeRoutePathList[i + 1],
              vsdRects,
              ptStroke,
              routeNumber * sectorWidth * .1,
            );
          }

          routeNumber++;
        }
      }

      for (Ship ship in game.player.ships.values) {
        if (ship.tradeRoutePathList.isNotEmpty) {
          dataLabelPaint.render(canvas, ship.tradeRouteName.toUpperCase(), Vector2(vsdRects[ship.tradeRoutePathList.first]!.center.dx + (sectorWidth * .25), vsdRects[ship.tradeRoutePathList.first]!.center.dy), anchor: Anchor.centerLeft);
          dataLabelPaint.render(canvas, ship.tradeRouteName.toUpperCase(), Vector2(vsdRects[ship.tradeRoutePathList.last]!.center.dx + (sectorWidth * .25), vsdRects[ship.tradeRoutePathList.last]!.center.dy), anchor: Anchor.centerLeft);
        }
      }
    }

    if (game.mapMode == 'colonyroutebuildpath') {
      drawAutopilotCircle(canvas, game.colonyRouteStartSector, vsdRects);

      for (int i = 0; i < game.colonyRoutePath.length - 1; i++) {
        drawAutopilotPath(canvas, game.colonyRoutePath[i], game.colonyRoutePath[i + 1], vsdRects);
      }

      if (game.colonyRoutePath.isNotEmpty) {
        if (game.colonyRoutePath.length <= 1) {
          dataLabelPaintStaticRed.render(canvas, 'COLONY ROUTE PATH: ' + game.colonyRoutePath.join(', ') + ' [INVALID PATH]', Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        } else {
          dataLabelPaintStatic.render(canvas, 'COLONY ROUTE PATH: ' + game.colonyRoutePath.join(', '), Vector2(0, app.display2Height - (app.standardPadding * 1.5)), anchor: Anchor.bottomLeft);
        }
      }
    }

    if (game.mapMode.contains('colonyroute')) {
      int routeNumber = 0;
      for (Ship ship in game.player.ships.values) {
        if (ship.colonyRoutePathList.isNotEmpty) {
          Color color = Constants.RANDOM_COLORS[(routeNumber + 5) % Constants.RANDOM_COLORS.length];

          Paint ptFill = Paint()
            ..style = PaintingStyle.fill
            ..color = color;

          Paint ptStroke = Paint()
            ..style = PaintingStyle.stroke
            ..strokeWidth = 4
            ..color = color;

          for (int i = 0; i < ship.colonyRoutePathList.length - 1; i++) {
            drawAutopilotCircle(
              canvas,
              ship.colonyRoutePathList[i],
              vsdRects,
              ptFill,
              routeNumber * sectorWidth * .1,
            );

            drawAutopilotCircle(
              canvas,
              ship.colonyRoutePathList[i + 1],
              vsdRects,
              ptFill,
              routeNumber * sectorWidth * .1,
            );

            drawAutopilotPath(
              canvas,
              ship.colonyRoutePathList[i],
              ship.colonyRoutePathList[i + 1],
              vsdRects,
              ptStroke,
              routeNumber * sectorWidth * .1,
            );
          }

          routeNumber++;
        }
      }

      for (Ship ship in game.player.ships.values) {
        if (ship.colonyRoutePathList.isNotEmpty) {
          dataLabelPaint.render(canvas, ship.colonyRouteName.toUpperCase(), Vector2(vsdRects[ship.colonyRoutePathList.first]!.center.dx + (sectorWidth * .25), vsdRects[ship.colonyRoutePathList.first]!.center.dy), anchor: Anchor.centerLeft);
          dataLabelPaint.render(canvas, ship.colonyRouteName.toUpperCase(), Vector2(vsdRects[ship.colonyRoutePathList.last]!.center.dx + (sectorWidth * .25), vsdRects[ship.colonyRoutePathList.last]!.center.dy), anchor: Anchor.centerLeft);
        }
      }
    }

    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      drawWarps(canvas, vsd, vsdMap, vsdRects, true);
    }

    if (game.mapShowingQuests) {
      drawQuestData(canvas);
    }

    drawSpecialPortLabels(canvas, size);

    //dataLabelPaintStatic.render(canvas, 'X:' + game.mapOffsetX.toString() + ' Y:' + game.mapOffsetY.toString() + ' Z:' + game.mapZoomFactor.toString(), Vector2(app.displayWidth * .95, app.display2Height * .95), anchor: Anchor.bottomRight);
  }

  void drawBackgroundSpecialEffects(Canvas canvas) {}

  Rect drawSector(Canvas canvas, VisitedSectorData vsd, bool renderSprite) {
    Rect sectorRect = vsdRects.containsKey(vsd.sectorNumber) ? vsdRects[vsd.sectorNumber]! : getRectForSector(vsd);

    if (vsd.portDisposition == 9) {
      vsdRects[vsd.sectorNumber] = sectorRect;
      return sectorRect;
    }

    // NOTE: hideSectorsOffCamera disabled - causes visual "popping" artifacts when panning near screen edges
    {
      vsdsThatAreVisible.add(vsd.sectorNumber);

      if (renderSprite) {
        ResourceManager.getSprite('space0').renderRect(canvas, sectorRect);

        // Draw PVE Objective if known
        PveKnownObjective? knownObj;
        for (var obj in game.knownObjectives) {
          if (obj.sectorNumber == vsd.sectorNumber && obj.state == 'active') {
            knownObj = obj;
            break;
          }
        }

        if (knownObj != null) {
          double objSize = sectorRect.width * 0.45;
          Rect objRect = Rect.fromLTWH(
            sectorRect.center.dx - (objSize * 0.5),
            sectorRect.center.dy - (objSize * 0.5),
            objSize,
            objSize,
          );
          String spriteKey = knownObj.itemKey == 'itemPirateNest' ? 'pirateflag' : 'warningiconred';
          ResourceManager.getSprite(spriteKey).renderRect(canvas, objRect);
        }

        if (vsd.sectorNumber == game.player.currentSectorNumber) {
          if (vsd.portClassification == 'STARDOCK') {
            canvas.drawRect(sectorRect, sectorBorderPaintBolder);
            canvas.drawRect(sectorRect, sectorBorderPaintStardock);
          } else {
            canvas.drawRect(game.newMapSectors.contains(game.player.currentSectorNumber) ? CanvasUtil.getResizedRect(sectorRect, 1.1) : sectorRect, sectorBorderPaintBold);
          }
        } else {
          double escalation = game.sectorEscalation[vsd.sectorNumber] ?? 0.0;
          if (knownObj != null) {
            canvas.drawRect(sectorRect, sectorBorderPaintDanger);
          } else if (escalation > 0) {
            Color escColor = Color.lerp(Colors.white38, Colors.redAccent, (escalation / 10.0).clamp(0.0, 1.0))!;
            Paint borderPaint = Paint()
              ..color = escColor
              ..style = PaintingStyle.stroke
              ..strokeWidth = 0.5 + (escalation * 0.15);
            canvas.drawRect(sectorRect, borderPaint);
          } else if (vsd.portClassification == 'STARDOCK') {
            canvas.drawRect(sectorRect, sectorBorderPaintStardock);
          } else {
            canvas.drawRect(sectorRect, sectorBorderPaint);
          }
        }

        if (game.newMapSectors.contains(vsd.sectorNumber)) {
          canvas.drawRect(sectorRect, sectorBorderNewPaintBold);
        }

        if (game.newTradeRouteEligibleStartSectors.contains(vsd.sectorNumber)) {
          canvas.drawRect(sectorRect, tradeRouteStrokePaint);
        }

        if (game.mapMode == 'selectexistingtraderoute') {
          if (game.newTradeRouteEligibleStartSectors.contains(vsd.sectorNumber)) {
            canvas.drawRect(sectorRect, tradeRouteStrokePaint);
          }
        }

        if (game.newColonyRouteEligibleStartSectors.contains(vsd.sectorNumber)) {
          canvas.drawRect(sectorRect, tradeRouteStrokePaint);
        }

        if (game.mapZoomFactor > .5) {
          // top row
          if (vsd.portType > 0) {
            Port port = Port();
            port.portType = vsd.portType;

            double portSize = sectorRect.width * .2;
            Rect portSpriteRect = Rect.fromLTWH(sectorRect.center.dx - (portSize * .5), sectorRect.top + 1, portSize, portSize);
            ResourceManager.getSprite(port.sprite).renderRect(canvas, portSpriteRect);

            if (game.mapZoomFactor > 1.5) {
              dataLabelPaint.render(canvas, vsd.portClassification, Vector2(sectorRect.center.dx, sectorRect.top + 1 + portSize + 1), anchor: Anchor.topCenter);
            }
          }

          // bottom row
          if (vsd.planets.length > 1) {
            double planetSize = sectorRect.width * .2;
            double planetSpacing = 1;
            int planetCount = (vsd.planets.length / 2).floor();
            double w = (planetCount * planetSize) + ((planetCount - 1) * planetSpacing);
            double leftX = sectorRect.center.dx - (w * .5);
            double topY = sectorRect.bottom - (planetSize * 1.5);

            for (int i = 0; i < planetCount; i++) {
              String planetClass = vsd.planets[i * 2];
              String planetDisposition = vsd.planets[(i * 2) + 1];

              Rect prect = Rect.fromLTWH(leftX + (i * planetSize) + (i * planetSpacing), topY, planetSize, planetSize);

              ResourceManager.getSprite(Constants.PLANET_CLASS_SPRITE_MAP[planetClass]!).renderRect(canvas, prect);

              if (game.mapZoomFactor > 1.5) {
                if (planetDisposition == ProtocolCodes.FAILURE) {
                  dataLabelPaint.render(canvas, planetClass, Vector2(prect.center.dx, prect.bottom), anchor: Anchor.topCenter);
                } else if (planetDisposition == ProtocolCodes.SUCCESS) {
                  dataLabelPaintBlue.render(canvas, planetClass, Vector2(prect.center.dx, prect.bottom), anchor: Anchor.topCenter);
                } else if (planetDisposition == '2') {
                  dataLabelPaintRed.render(canvas, planetClass, Vector2(prect.center.dx, prect.bottom), anchor: Anchor.topCenter);
                }
              }
            }
          }

          // sides
          if (vsd.warps.isNotEmpty) {
            double y = sectorRect.top;

            for (int wto in vsd.warps) {
              TextPaint p = game.isSectorExplored(wto) ? dataLabelPaintGreen : dataLabelPaintRed;
              p.render(canvas, wto.toString(), Vector2(sectorRect.left - 1, y), anchor: Anchor.topRight);
              y += sectorHeight * .15;
            }
          }

          // tracked ships
          if (game.operationsData.isNotEmpty && game.operationsData.containsKey('trackedships')) {
            double shipSize = sectorRect.width * .2;

            double leftX = sectorRect.right - shipSize;
            double topY = sectorRect.top + (sectorRect.width * .15); // account for the map note light circle

            for (Ship trackedShip in game.operationsData['trackedships']!) {
              if (trackedShip.currentSectorNumber == vsd.sectorNumber) {
                Rect shipRect = Rect.fromLTWH(leftX, topY, shipSize, shipSize);

                ResourceManager.getSprite(trackedShip.shipClass.key).renderRect(canvas, shipRect);
                canvas.drawRect(shipRect, sectorBorderPaint);

                topY += shipSize + 2;
              }
            }
          }

          // map notes
          if (game.mapNotes != null && game.mapNotes!.containsKey(vsd.sectorNumber)) {
            MapNote mapNote = game.mapNotes![vsd.sectorNumber]!;

            if (game.autopilotPath.isNotEmpty) {
              Paint? crossPaint;

              if (mapNote.badSector && !game.autopilotUsingRed) {
                crossPaint = Paint()
                  ..style = PaintingStyle.stroke
                  ..strokeWidth = sectorRect.width * .05
                  ..color = Colors.red;
              }

              if (crossPaint == null && mapNote.warningSector && !game.autopilotUsingYellow) {
                crossPaint = Paint()
                  ..style = PaintingStyle.stroke
                  ..strokeWidth = sectorRect.width * .05
                  ..color = Colors.yellow;
              }

              if (crossPaint == null && mapNote.goodSector && !game.autopilotUsingGreen) {
                crossPaint = Paint()
                  ..style = PaintingStyle.stroke
                  ..strokeWidth = sectorRect.width * .05
                  ..color = Colors.green;
              }

              if (crossPaint != null) {
                canvas.drawLine(Offset(sectorRect.left, sectorRect.top), Offset(sectorRect.right, sectorRect.bottom), crossPaint);
                canvas.drawLine(Offset(sectorRect.left, sectorRect.bottom), Offset(sectorRect.right, sectorRect.top), crossPaint);
              }
            }

            double lightSize = sectorRect.width * .25;

            if (mapNote.goodSector || mapNote.warningSector || mapNote.badSector) {
              Paint pnt = mapNote.goodSector
                  ? (Paint()..color = Colors.green)
                  : mapNote.warningSector
                      ? (Paint()..color = Colors.yellow)
                      : (Paint()..color = Colors.red);

              canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, pnt);
              canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, sectorBorderPaint);
            } else {
              canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, Paint()..color = Colors.grey.withOpacity(.2));
              canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, sectorBorderPaint);
            }

            if (mapNote.notes.isNotEmpty) {
              Rect notesRect = starmapNoteRect(sectorRect);
              canvas.drawRect(notesRect, blackPaint);
              canvas.drawRect(notesRect, sectorBorderPaint);

              List<String> noteArr = [];

              for (int i = 0; i < 20; i++) {
                int start = i * 30;
                int end = start + 30;

                if (mapNote.notes.length > start) {
                  if (mapNote.notes.length > end) {
                    noteArr.add(mapNote.notes.substring(start, start + 30));
                  } else {
                    noteArr.add(mapNote.notes.substring(start));
                  }
                }
              }

              for (int i = 0; i < noteArr.length; i++) {
                dataLabelPaint.render(canvas, noteArr[i], Vector2(sectorRect.center.dx, notesRect.top + (sectorRect.width * .05) + (i * sectorRect.width * .1)), anchor: Anchor.topCenter);
              }
            } else if (mapNote.goodSector || mapNote.warningSector || mapNote.badSector) {
              Rect notesRect = starmapNoteRect(sectorRect);
              canvas.drawRect(notesRect, Paint()..color = Colors.grey.withOpacity(.15));
              canvas.drawRect(notesRect, sectorBorderPaint);
            }
          } else {
            double lightSize = sectorRect.width * .25;

            canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, Paint()..color = Colors.grey.withOpacity(.15));
            canvas.drawCircle(Offset(sectorRect.right, sectorRect.top), lightSize * .5, sectorBorderPaint);
          }

          drawAssetIndicators(canvas, sectorRect, vsd.sectorNumber);
        }

        sectorNumberTextPaint.render(
          canvas,
          vsd.sectorNumber.toString(),
          Vector2(sectorRect.center.dx, sectorRect.center.dy),
          anchor: Anchor.center,
        );

        if (game.autopilotStartSector == vsd.sectorNumber || game.autopilotEndSector == vsd.sectorNumber) {
          canvas.drawRect(CanvasUtil.getResizedRect(sectorRect, 1.75), autopilotStrokePaint);
        }
      }
    }

    return sectorRect;
  }

  void drawAssetIndicators(Canvas canvas, Rect sectorRect, int sectorNumber) {
    double dotRadius = sectorRect.width * 0.055;
    double dotY = sectorRect.top + sectorRect.width * 0.15;

    void drawIndicator(Offset center, Color color, String type) {
      final borderPaint = Paint()..color = Colors.black..style = PaintingStyle.fill;
      final fillPaint = Paint()..color = color..style = PaintingStyle.fill;

      if (type == 'circle') {
        canvas.drawCircle(center, dotRadius + 1.0, borderPaint);
        canvas.drawCircle(center, dotRadius, fillPaint);
      } else if (type == 'square') {
        canvas.drawRect(Rect.fromCircle(center: center, radius: dotRadius + 1.0), borderPaint);
        canvas.drawRect(Rect.fromCircle(center: center, radius: dotRadius), fillPaint);
      } else if (type == 'diamond') {
        Path getDiamondPath(double r) {
          return Path()
            ..moveTo(center.dx, center.dy - r)
            ..lineTo(center.dx + r, center.dy)
            ..lineTo(center.dx, center.dy + r)
            ..lineTo(center.dx - r, center.dy)
            ..close();
        }
        canvas.drawPath(getDiamondPath(dotRadius + 1.0), borderPaint);
        canvas.drawPath(getDiamondPath(dotRadius), fillPaint);
      }
    }

    bool hasPersPlanet = game.operationsData.containsKey('planets') &&
        (game.operationsData['planets'] as List<Planet>).any((p) => p.sectorNumber == sectorNumber);
    bool hasCorpPlanet = game.operationsData.containsKey('corpPlanets') &&
        (game.operationsData['corpPlanets'] as List<Planet>).any((p) => p.sectorNumber == sectorNumber);
    if (hasPersPlanet || hasCorpPlanet) {
      Color color = (hasPersPlanet && hasCorpPlanet)
          ? Colors.cyanAccent
          : hasPersPlanet ? Colors.lightGreenAccent : Colors.lightBlueAccent;
      drawIndicator(Offset(sectorRect.left + sectorRect.width * 0.15, dotY), color, 'circle');
    }

    bool hasPersFighters = game.operationsData.containsKey('fighters') &&
        (game.operationsData['fighters'] as List<SectorItem>).any((f) => f.sectorNumber == sectorNumber);
    bool hasCorpFighters = game.operationsData.containsKey('corpFighters') &&
        (game.operationsData['corpFighters'] as List<SectorItem>).any((f) => f.sectorNumber == sectorNumber);
    if (hasPersFighters || hasCorpFighters) {
      Color color = (hasPersFighters && hasCorpFighters)
          ? Colors.cyanAccent
          : hasPersFighters ? Colors.lightGreenAccent : Colors.lightBlueAccent;
      drawIndicator(Offset(sectorRect.left + sectorRect.width * 0.27, dotY), color, 'square');
    }

    bool hasPersMines = game.operationsData.containsKey('mines') &&
        (game.operationsData['mines'] as List<SectorItem>).any((m) => m.sectorNumber == sectorNumber);
    bool hasCorpMines = game.operationsData.containsKey('corpMines') &&
        (game.operationsData['corpMines'] as List<SectorItem>).any((m) => m.sectorNumber == sectorNumber);
    if (hasPersMines || hasCorpMines) {
      Color color = (hasPersMines && hasCorpMines)
          ? Colors.cyanAccent
          : hasPersMines ? Colors.lightGreenAccent : Colors.lightBlueAccent;
      drawIndicator(Offset(sectorRect.left + sectorRect.width * 0.39, dotY), color, 'diamond');
    }
  }

  Rect getRectForSector(VisitedSectorData vsd, [double? offsetXOverride, double? offsetYOfferide]) {
    int nCol = (vsd.sectorCoord.x as int) - 50000;
    int nRow = (vsd.sectorCoord.y as int) - 50000;

    double displayCenterX = app.displayWidth * .5; // the top left of the display is 0,0 for the canvas
    double displayCenterY = app.display2Height * .5;

    double sectorCenterX = displayCenterX + (nCol * sectorWidth) + nCol * sectorSpacing;
    double sectorCenterY = displayCenterY + (nRow * sectorHeight) + nRow * sectorSpacing;

    double sectorLeft = sectorCenterX - (sectorWidth * .5);
    double sectorTop = sectorCenterY - (sectorHeight * .5);

    sectorLeft += offsetXOverride ?? game.mapOffsetX;
    sectorTop += offsetYOfferide ?? game.mapOffsetY;

    double randomOffsetLeft = (coordinateRnd.nextDouble() * sectorWidth * .5) - (sectorWidth * 1);
    double randomOffsetTop = (coordinateRnd.nextDouble() * sectorWidth * .5) - (sectorWidth * 1);

    return Rect.fromLTWH(sectorLeft + randomOffsetLeft, sectorTop + randomOffsetTop, sectorWidth, sectorHeight);
  }

  void drawTerritoryBoundaries(Canvas canvas, VisitedSectorData vsd, Map<int, Rect> vsdRects) {
    Rect vsdRect = vsdRects[vsd.sectorNumber]!;

    bool homeSector = vsd.territoryID >= 1000;

    // we are either in a territory or protected space if we are in this function
    Color color = vsd.territoryID == 0 ? Colors.grey : Constants.RANDOM_COLORS[vsd.territoryID - 1 - (homeSector ? 1000 : 0)];

    int territoryID = vsd.territoryID - (homeSector ? 1000 : 0);

    canvas.drawCircle(
        vsdRect.center,
        vsdRect.width * 2,
        Paint()
          ..color = color.withOpacity(.1)
          ..style = PaintingStyle.fill);
    canvas.drawCircle(
        vsdRect.center,
        vsdRect.width * 2,
        Paint()
          ..color = color.withOpacity(.35)
          ..strokeWidth = 1.0
          ..style = PaintingStyle.stroke);

    if (!drawnTerritories.contains(territoryID) || homeSector || (vsd.sectorNumber % 5 == 0)) {
      String territoryName = 'IMPERIAL SPACE';

      if (territoryID > 1) {
        territoryName = game.alienClassesByType[territoryID]!.alienClassName.toUpperCase() + ' SPACE';
      } else if (territoryID == 0) {
        territoryName = 'PROTECTED SPACE';
      }

      drawnTerritories.add(territoryID);
      territoryLabelPaint.render(canvas, territoryName, vsdRect.center.translate(vsdRect.width * -1.25, vsdRect.height * -1.25).toVector2(), anchor: Anchor.center);
    }
  }

  void drawWarps(Canvas canvas, VisitedSectorData fromVsd, Map<int, VisitedSectorData> vsdMap, Map<int, Rect> vsdRects, bool topLevelMode) {
    if (fromVsd.portDisposition == 9) {
      return;
    }
    Rect fromRect = vsdRects[fromVsd.sectorNumber]!;

    for (int w in fromVsd.warps) {
      if (vsdMap.containsKey(w)) {
        if (!topLevelMode) {
          Rect toRect = vsdRects[w]!;

          Offset fromCenter = fromRect.center;
          Offset toCenter = toRect.center;

          Offset fromOffset = fromCenter;
          Offset toOffset = toCenter;

          /*
            // this code allows you to have points end on corners and edges rather than the center
          if (fromCenter.dx < toCenter.dx) {
            fromOffset = Offset(fromRect.right, fromOffset.dy);
          } else if (fromCenter.dx > toCenter.dx) {
            fromOffset = Offset(fromRect.left, fromOffset.dy);
          }

          if (fromCenter.dy < toCenter.dy) {
            fromOffset = Offset(fromOffset.dx, fromRect.bottom);
          } else if (fromCenter.dy > toCenter.dy) {
            fromOffset = Offset(fromOffset.dx, fromRect.top);
          }

          if (toCenter.dx < fromCenter.dx) {
            toOffset = Offset(toRect.right, toOffset.dy);
          } else if (toCenter.dx > fromCenter.dx) {
            toOffset = Offset(toRect.left, toOffset.dy);
          }

          if (toCenter.dy < fromCenter.dy) {
            toOffset = Offset(toOffset.dx, toRect.bottom);
          } else if (toCenter.dy > fromCenter.dy) {
            toOffset = Offset(toOffset.dx, toRect.top);
          }*/

          bool oneWayLink = false;

          VisitedSectorData toVsd = vsdMap[w]!;

          if (toVsd.portDisposition == 9) {
            continue;
          }

          if (!vsdsThatAreVisible.contains(fromVsd.sectorNumber) && !vsdsThatAreVisible.contains(toVsd.sectorNumber)) {
            continue;
          }

          if (toVsd.warps.contains(fromVsd.sectorNumber) || toVsd.wormhole == fromVsd.sectorNumber) {
            oneWayLink = false;
          } else {
            oneWayLink = true;
          }

          canvas.drawLine(fromOffset, toOffset, oneWayLink ? oneWapWarpPaint : twoWayWarpPaint);
        }
      }
    }

    if (topLevelMode && fromVsd.warps.isNotEmpty) {
      // we haven't travelled the warp yet, but we may mark it as existing
    }
  }

  void drawAutopilotCircle(Canvas canvas, int sn, Map<int, Rect> vsdRects, [Paint? forcePaint, double extraXOffset = 0]) {
    Rect fromRect = vsdRects[sn]!;

    Offset fromCenter = fromRect.center;
    Offset fromOffset = fromCenter;

    canvas.drawCircle(Offset(fromOffset.dx + extraXOffset, fromOffset.dy), fromRect.width * .2, forcePaint ?? autopilotFillPaint);
  }

  void drawQuestData(Canvas canvas) {
    if (game.operationsData.containsKey('quests')) {
      for (Quest q in game.operationsData['quests']!) {
        if (q.questKey == 'caprica' && !q.completed && q.questData != 'claimed' && !q.questData.contains('completed') && !q.questData.contains('FOUND CAPRICA')) {
          String questData = q.questData;
          List<String> qdArr = questData.split('|');
          if (qdArr.length < 2 || qdArr[0].isEmpty || qdArr[1].isEmpty) {
            continue;
          }

          String locStr = qdArr[0];
          locStr = FunEncryption.doFunDecrypt(locStr);
          locStr = locStr.split('').reversed.join('');
          List<String> locStrArr = locStr.split('-');
          if (locStrArr.length < 4) {
            continue;
          }

          String colStr = locStrArr[1];
          String rowStr = locStrArr[3];

          int? capColRel = colStr.startsWith('N') ? int.tryParse(colStr.substring(1)) : int.tryParse(colStr);
          int? capRowRel = rowStr.startsWith('N') ? int.tryParse(rowStr.substring(1)) : int.tryParse(rowStr);
          if (capColRel == null || capRowRel == null) {
            continue;
          }
          if (colStr.startsWith('N')) {
            capColRel *= -1;
          }
          if (rowStr.startsWith('N')) {
            capRowRel *= -1;
          }

          int capCol = 50000 + capColRel;
          int capRow = 50000 + capRowRel;

          String snStr = qdArr[1];
          List<String> snArr = snStr.split(',');

          int colLeft = -1;
          int colRight = -1;
          int rowTop = -1;
          int rowBottom = -1;

          int totalCols = ((game.galaxy.maxRings * 5) * 2) + 5;
          int totalRows = totalCols;

          double colPct = 0.0;
          double rowPct = 0.0;

          if (snArr.length == 2) {
            colPct = .7;
          } else if (snArr.length == 3) {
            colPct = .7;
            rowPct = .7;
          } else if (snArr.length == 4) {
            colPct = .5;
            rowPct = .7;
          } else if (snArr.length == 5) {
            colPct = .5;
            rowPct = .5;
          } else if (snArr.length == 6) {
            colPct = .3;
            rowPct = .5;
          } else if (snArr.length >= 7) {
            colPct = .3;
            rowPct = .3;
          }

          if (colPct > 0 || rowPct > 0) {
            // this would only be for the 1st clue
            colLeft = capCol - (totalCols * colPct * .5).floor();
            colRight = capCol + (totalCols * colPct * .5).floor();

            VisitedSectorData vsdTopLeft = VisitedSectorData(0, 0);
            vsdTopLeft.sectorCoord = Point(colLeft, 50000 - totalRows);
            Rect rectTopLeft = getRectForSector(vsdTopLeft);

            VisitedSectorData vsdBottomRight = VisitedSectorData(0, 0);
            vsdBottomRight.sectorCoord = Point(colRight, 50000 + totalRows);
            Rect rectBottomRight = getRectForSector(vsdBottomRight);

            Rect capricaRect = Rect.fromLTRB(rectTopLeft.left, rectTopLeft.top, rectBottomRight.right, rectBottomRight.bottom);
            canvas.drawRect(capricaRect, Paint()..color = Colors.grey.withOpacity(.3));

            sectorNumberTextPaint.render(canvas, 'CAPRICA SEARCH COLS', Vector2(capricaRect.center.dx, capricaRect.center.dy), anchor: Anchor.center);

            if (rowPct > 0) {
              rowTop = capRow - (totalRows * rowPct * .5).floor();
              rowBottom = capRow + (totalRows * rowPct * .5).floor();

              vsdTopLeft = VisitedSectorData(0, 0);
              vsdTopLeft.sectorCoord = Point(50000 - totalCols, rowTop);
              Rect rectTopLeft = getRectForSector(vsdTopLeft);

              vsdBottomRight = VisitedSectorData(0, 0);
              vsdBottomRight.sectorCoord = Point(50000 + totalCols, rowBottom);
              Rect rectBottomRight = getRectForSector(vsdBottomRight);

              Rect capricaRect = Rect.fromLTRB(rectTopLeft.left, rectTopLeft.top, rectBottomRight.right, rectBottomRight.bottom);
              canvas.drawRect(capricaRect, Paint()..color = Colors.grey.withOpacity(.3));

              sectorNumberTextPaint.render(canvas, 'CAPRICA SEARCH ROWS', Vector2(capricaRect.center.dx, capricaRect.center.dy), anchor: Anchor.center);
            }
          } else {
            VisitedSectorData vsdTopLeft = VisitedSectorData(0, 0);
            vsdTopLeft.sectorCoord = Point(50000 - totalCols, 50000 - totalRows);
            Rect rectTopLeft = getRectForSector(vsdTopLeft);

            VisitedSectorData vsdBottomRight = VisitedSectorData(0, 0);
            vsdBottomRight.sectorCoord = Point(50000 + totalCols, 50000 + totalRows);
            Rect rectBottomRight = getRectForSector(vsdBottomRight);

            Rect capricaRect = Rect.fromLTRB(rectTopLeft.left, rectTopLeft.top, rectBottomRight.right, rectBottomRight.bottom);
            canvas.drawRect(capricaRect, Paint()..color = Colors.grey.withOpacity(.3));

            sectorNumberTextPaint.render(canvas, 'CAPRICA SEARCH REGION', Vector2(capricaRect.center.dx, capricaRect.center.dy), anchor: Anchor.center);
          }
        }
      }
    }
  }

  void drawAutopilotPath(Canvas canvas, int fromSn, int toSn, Map<int, Rect> vsdRects, [Paint? forcePaint, double extraXOffset = 0]) {
    Rect fromRect = vsdRects[fromSn]!;
    Rect toRect = vsdRects[toSn]!;

    Offset fromCenter = fromRect.center;
    Offset toCenter = toRect.center;

    Offset fromOffset = fromCenter;
    Offset toOffset = toCenter;

    canvas.drawCircle(Offset(fromOffset.dx + extraXOffset, fromOffset.dy), fromRect.width * .2, forcePaint ?? autopilotFillPaint);
    canvas.drawCircle(Offset(toOffset.dx + extraXOffset, toOffset.dy), toRect.width * .2, forcePaint ?? autopilotFillPaint);

    canvas.drawLine(Offset(fromOffset.dx + extraXOffset, fromOffset.dy), Offset(toOffset.dx + extraXOffset, toOffset.dy), forcePaint ?? autopilotStrokePaint);
  }

  void drawSectorEntryEndPathCircle(Canvas canvas) {
    Rect endRect = vsdRects[game.autopilotPath.last]!;

    Offset fromCenter = endRect.center;
    Offset fromOffset = fromCenter;

    canvas.drawCircle(fromOffset, endRect.width * .3, sectorBorderPaintBold);
  }

  void drawSpecialPortLabels(Canvas canvas, Size size) {
    for (VisitedSectorData vsd in game.visitedSectorData.values) {
      if (vsd.portType > 0 &&
          vsd.portType != Constants.PORT_TYPE_STANDARD &&
          vsd.portType != Constants.PORT_TYPE_STARDOCK &&
          vsd.sectorNumber != 1) {
        
        Rect? sectorRect = vsdRects[vsd.sectorNumber];
        if (sectorRect == null) continue;

        String labelText = '';
        Color themeColor = Colors.cyan;

        if (vsd.portType == Constants.PORT_TYPE_REPO_DEPOT) {
          labelText = 'REPO DEPOT';
          themeColor = Colors.orange;
        } else if (vsd.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE) {
          labelText = 'ARTIFACT EXCHANGE';
          themeColor = Colors.lightBlueAccent;
        } else if (vsd.portType == Constants.PORT_TYPE_VOID_MARKET) {
          labelText = 'VOID MARKET';
          themeColor = Colors.purpleAccent;
        } else if (vsd.portType == Constants.PORT_TYPE_CLASS_0) {
          labelText = 'SPACEPORT';
          themeColor = Colors.cyanAccent;
        } else {
          labelText = 'PORT';
          themeColor = Colors.greenAccent;
        }

        drawPromotedTag(canvas, sectorRect, labelText, themeColor, size);
      }
    }
  }

  void drawPromotedTag(Canvas canvas, Rect sectorRect, String text, Color themeColor, Size size) {
    double fontSize = (10 * game.mapZoomFactor).clamp(8.0, 13.0);

    TextPainter textPainter = TextPainter(
      text: TextSpan(
        text: text,
        style: TextStyle(
          color: Colors.white,
          fontSize: fontSize,
          fontWeight: FontWeight.bold,
          fontFamily: 'Outfit',
        ),
      ),
      textDirection: ui.TextDirection.ltr,
    );
    textPainter.layout();

    double padX = 6.0;
    double padY = 3.0;
    double capsuleWidth = textPainter.width + (padX * 2);
    double capsuleHeight = textPainter.height + (padY * 2);

    double targetX = sectorRect.center.dx;
    double targetY = sectorRect.top;

    double arrowHeight = 5.0;
    double arrowWidth = 8.0;

    Rect capsuleRect = Rect.fromLTWH(
      targetX - (capsuleWidth / 2),
      targetY - arrowHeight - capsuleHeight,
      capsuleWidth,
      capsuleHeight,
    );

    // Optimize: Only render if visible on screen
    Rect screenRect = Rect.fromLTWH(0, 0, size.width, size.height);
    if (!screenRect.overlaps(capsuleRect.inflate(4))) {
      return;
    }

    Offset tip = Offset(targetX, targetY);
    Path tagPath = getPathForTag(capsuleRect, tip, arrowWidth);

    // 1. Draw glow shadow
    Rect glowRect = capsuleRect.inflate(1.5);
    Path glowPath = getPathForTag(glowRect, Offset(targetX, targetY + 1), arrowWidth + 3);
    canvas.drawPath(
      glowPath,
      Paint()
        ..color = themeColor.withOpacity(0.25)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 3.0,
    );

    // 2. Draw background
    canvas.drawPath(
      tagPath,
      Paint()
        ..color = const Color.fromARGB(245, 10, 10, 25)
        ..style = PaintingStyle.fill,
    );

    // 3. Draw border outline
    canvas.drawPath(
      tagPath,
      Paint()
        ..color = themeColor
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1.2,
    );

    // 4. Paint text
    textPainter.paint(
      canvas,
      Offset(
        capsuleRect.left + padX,
        capsuleRect.top + padY,
      ),
    );
  }

  Path getPathForTag(Rect rect, Offset tip, double arrowWidth) {
    Path path = Path();
    double r = 6.0;

    path.moveTo(rect.left + r, rect.top);
    path.lineTo(rect.right - r, rect.top);
    path.arcToPoint(Offset(rect.right, rect.top + r), radius: Radius.circular(r));

    path.lineTo(rect.right, rect.bottom - r);
    path.arcToPoint(Offset(rect.right - r, rect.bottom), radius: Radius.circular(r));

    path.lineTo(rect.center.dx + (arrowWidth / 2), rect.bottom);
    path.lineTo(tip.dx, tip.dy);
    path.lineTo(rect.center.dx - (arrowWidth / 2), rect.bottom);

    path.lineTo(rect.left + r, rect.bottom);
    path.arcToPoint(Offset(rect.left, rect.bottom - r), radius: Radius.circular(r));

    path.lineTo(rect.left, rect.top + r);
    path.arcToPoint(Offset(rect.left + r, rect.top), radius: Radius.circular(r));

    path.close();
    return path;
  }

  @override
  bool shouldRepaint(CustomPainter oldDelegate) {
    return true;
  }
}
