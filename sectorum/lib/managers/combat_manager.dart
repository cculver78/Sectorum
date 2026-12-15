import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_action_result.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/battle_report_widget.dart';

/// Manages combat operations.
class CombatManager {
  final SectorumGame game;

  CombatManager(this.game);

  int alienAttackSectorNumber = 0;
  int alienLastAttackedInSectorNumber = 0;

  SectorumApp get app => SectorumApp.instance;

  bool isBadCombatResult(String result) => result == 'KILLED' || result == 'PODDED' || result == 'DISABLED' || result == 'DESTROYED';

  String getCombatOutcomeTitle(String attackerResult, String defenderResult, {String attackerLabel = 'YOU', String defenderLabel = 'ENEMY'}) {
    if (attackerResult.isEmpty && defenderResult.isEmpty) {
      return '';
    }

    bool attackerLost = isBadCombatResult(attackerResult);
    bool defenderLost = isBadCombatResult(defenderResult);

    if (attackerLost && defenderLost) {
      return 'MUTUAL DESTRUCTION';
    }

    if (defenderLost) {
      return 'VICTORY: $defenderLabel DEFEATED';
    }

    if (attackerLost) {
      return 'DEFEAT: $attackerLabel DEFEATED';
    }

    return 'STALEMATE: BOTH SIDES SURVIVED';
  }

  Color getCombatOutcomeColor(String attackerResult, String defenderResult) {
    bool attackerLost = isBadCombatResult(attackerResult);
    bool defenderLost = isBadCombatResult(defenderResult);

    if (attackerLost && !defenderLost) {
      return Colors.red;
    }

    if (defenderLost && !attackerLost) {
      return Colors.green;
    }

    return Colors.orange;
  }

  /// Attacks a ship.
  Future attackShip(int attackingShipID, int defendingShipID, int fighters, bool alienAttacking, Function(String) callbackFn) async {
    if (alienAttacking || game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToAttack')) {
      game.gameState.actionInProgress = true;

      Ship attackingShip = game.getCurrentSectorShip(attackingShipID);

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.attackShip(game.activeGalaxyID, attackingShipID, defendingShipID, fighters, alienAttacking, (result) async {
          game.gameState.actionInProgress = false;
          app.showingBanner = false;

          if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.SHIP_WARPED_AWAY && result != ProtocolCodes.NO_TARGET) {
            List<String> rarr = result.split(Constants.TW_SEPARATOR);
            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String attackerResult = sar.attackerResult;
            String defenderResult = sar.defenderResult;
            bool suppressNavHaz = sar.data == 'NONAVHAZ';

            if (alienAttacking) {
              if (defenderResult == 'SAFE') {
                Ship updatedAttackerShip = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
                game.player.ships[game.player.currentShipID] = updatedAttackerShip;

                if (attackerResult == 'SAFE') {
                  // whether attacking ship was scanned or not, we do not know updated data until we rescan it
                } else {
                  if (!suppressNavHaz) {
                    game.currentSector.navHaz += 3;
                    if (game.currentSector.navHaz > 100) {
                      game.currentSector.navHaz = 100;
                    }
                  }
                  game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
                }
              } else if (defenderResult == 'PODDED') {
                game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
                game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
                game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
              } else if (defenderResult == 'KILLED') {
                // gameOver set after player reads results
              }
            } else {
              game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToAttack');

              if (attackerResult == 'SAFE') {
                Ship updatedAttackerShip = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
                game.player.ships[game.player.currentShipID] = updatedAttackerShip;

                if (defenderResult == 'SAFE') {
                  // whether defending ship was scanned or not, we do not know updated data until we rescan it
                } else {
                  if (!suppressNavHaz) {
                    game.currentSector.navHaz += 3;
                    if (game.currentSector.navHaz > 100) {
                      game.currentSector.navHaz = 100;
                    }
                  }
                  game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
                }
              } else if (attackerResult == 'PODDED') {
                game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
                game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
                game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
              } else if (attackerResult == 'KILLED') {
                // gameOver set after player reads results
              }

              await app.galaxyManager.getUpdatedExperienceAndAlignment(game.activeGalaxyID);
            }
          } else if (result == 'NOTARGET') {
            if (!alienAttacking) {
              app.showFlushbarMessage('TARGET WARPED AWAY. OR ONE OR BOTH SHIPS ARE ALREADY ENGAGED IN BATTLE');
            }
          }

          callbackFn(result);
          app.clearBanner();
        });
      });

      app.showBanner(alienAttacking ? 'YOU ARE BEING ATTACKED BY THE ' + attackingShip.getAlienClassForShip().alienClassName.toUpperCase() + '!' : 'ATTACKING...', 0, alienAttacking ? false : true);
    }
  }

  /// Raids a ship.
  Future raidShip(int raidingShipID, int defendingShipID, String raidType, bool alienRaiding, Function(String) callbackFn) async {
    if (!alienRaiding && game.gameState.actionInProgress) {
      return;
    }

    if (alienRaiding || game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToAttack')) {
      game.gameState.actionInProgress = true;

      Ship raidingShip = alienRaiding
          ? game.getCurrentSectorShip(raidingShipID)
          : game.player.getShipByID(raidingShipID);
      if (!raidingShip.isValid) {
        raidingShip = game.getCurrentSectorShip(raidingShipID);
      }
      Ship defendingShip = game.getCurrentSectorShip(defendingShipID);

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.raidShip(game.activeGalaxyID, raidingShipID, defendingShipID, raidType, alienRaiding, (result) async {
          game.gameState.actionInProgress = false;
          app.showingBanner = false;

          if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.SHIP_WARPED_AWAY && result != ProtocolCodes.NO_TARGET) {
            List<String> rarr = result.split(Constants.TW_SEPARATOR);
            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String attackerResult = sar.attackerResult;
            String defenderResult = sar.defenderResult;

            if (alienRaiding) {
            } else {
              game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToAttack');

              String thingsStolen = sar.data;

              if (thingsStolen.isNotEmpty) {
                for (String str in thingsStolen.split('|')) {
                  if (str.isNotEmpty) {
                    List<String> sarr = str.split('_');

                    if (sarr.length == 2) {
                      String thingStolen = sarr[0];
                      int cnt = int.parse(sarr[1]);

                      if (thingStolen == 'credits') {
                        raidingShip.credits += cnt;
                      } else if (thingStolen == 'shields') {
                        raidingShip.shields += cnt;
                      } else if (thingStolen == 'fighters') {
                        raidingShip.fighters += cnt;
                      } else if (thingStolen == 'holds') {
                        raidingShip.totalHolds += cnt;
                      } else if (thingStolen == 'fuel') {
                        raidingShip.fuelHolds += cnt;
                      } else if (thingStolen == 'organics') {
                        raidingShip.organicsHolds += cnt;
                      } else if (thingStolen == 'equipment') {
                        raidingShip.equipmentHolds += cnt;
                      } else if (thingStolen.startsWith('item')) {
                        Inventory inv = raidingShip.getInventoryItem(thingStolen);
                        if (inv.isValid) {
                          inv.count += cnt;
                        } else {
                          Inventory inv = Inventory.createInventoryItem(thingStolen, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.player.playerID);
                          inv.count = cnt;
                          game.player.currentShip.inventory.add(inv);
                        }
                      }

                      if (defendingShip.scanned) {
                        if (thingStolen == 'credits') {
                          defendingShip.credits -= cnt;
                        } else if (thingStolen == 'shields') {
                          defendingShip.shields -= cnt;
                        } else if (thingStolen == 'fighters') {
                          defendingShip.fighters -= cnt;
                        } else if (thingStolen == 'holds') {
                          defendingShip.totalHolds -= cnt;
                        } else if (thingStolen == 'fuel') {
                          defendingShip.fuelHolds -= cnt;
                        } else if (thingStolen == 'organics') {
                          defendingShip.organicsHolds -= cnt;
                        } else if (thingStolen == 'equipment') {
                          defendingShip.equipmentHolds -= cnt;
                        } else if (thingStolen.startsWith('item')) {
                          Inventory inv = defendingShip.getInventoryItem(thingStolen);
                          if (inv.isValid) {
                            inv.count -= cnt;
                            if (inv.count == 0) {
                              defendingShip.removeInventory(inv.inventoryID);
                            }
                          }
                        }
                      }
                    }
                  }
                }
              }

              if (thingsStolen.isNotEmpty) {
                await game.refreshOwnedShipFromServer(raidingShipID);
              }

              await app.galaxyManager.getUpdatedExperienceAndAlignment(game.activeGalaxyID);
            }
          }

          callbackFn(result);
          app.clearBanner();
        });
      });

      app.showBanner(alienRaiding ? 'YOU ARE BEING RAIDED BY THE ' + raidingShip.getAlienClassForShip().alienClassName.toUpperCase() + '!' : 'RAIDING...', 0, alienRaiding ? false : true);
    }
  }

  /// Boards a ship.
  Future boardShip(Ship playerShip, Ship shipToBoard, String oldPassword, String newPassword, Function(String) callbackFn) async {
    game.gameState.actionInProgress = true;

    if (Settings.logAccountCreation) {
      print('BOARD SHIP:');
      print('OLD PASSWORD: ' + oldPassword);
      print('NEW PASSWORD: ' + newPassword);
    }

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.boardShip(game.activeGalaxyID, shipToBoard.shipID, game.currentSectorNumber, oldPassword, newPassword, 0, (result) async {
        game.gameState.actionInProgress = false;

        if (result == 'INVALIDPASSWORD') {
          app.showFlushbarMessage('INVALID PASSWORD');
        } else if (result == '1') {
          int creditsToTransfer = playerShip.credits;
          playerShip.piloted = false;

          for (Ship ship in game.currentSectorShips) {
            if (ship.shipID == playerShip.shipID) {
              ship.piloted = false;
              ship.credits = 0;
            }
          }

          shipToBoard.piloted = true;
          shipToBoard.owningPlayerID = game.player.playerID;
          shipToBoard.password = '';
          shipToBoard.owningPlayerName = game.player.playerName;
          shipToBoard.owningCorporationID = game.player.corporationID;
          shipToBoard.owningCorporationName = game.player.corporationName;
          shipToBoard.credits += creditsToTransfer;
          playerShip.credits = 0;

          List<Ship> ships = await app.galaxyManager.getPlayerShips(game.activeGalaxyID);

          game.player.ships.clear();

          for (Ship ship in ships) {
            game.player.ships[ship.shipID] = ship;
          }

          game.player.currentShipID = shipToBoard.shipID;
        }

        callbackFn(result);
        app.clearBanner();
      });
    });

    app.showBanner('BOARDING SHIP...');
  }

  /// Tows a ship.
  Future towShip(Ship playerShip, Ship shipToTow, String password, Function(String) callbackFn) async {
    game.gameState.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.towShip(game.activeGalaxyID, shipToTow.shipID, game.currentSectorNumber, password, (result) async {
        game.gameState.actionInProgress = false;

        if (result == 'INVALIDPASSWORD') {
          app.showFlushbarMessage('INVALID PASSWORD');
        } else if (result == '1') {
          playerShip.towingShipID = shipToTow.shipID;

          if (shipToTow.disabled) {
            shipToTow.owningPlayerID = game.player.playerID;
            shipToTow.owningPlayerName = game.player.playerName;
            shipToTow.owningCorporationID = game.player.corporationID;
            shipToTow.owningCorporationName = game.player.corporationName;
            shipToTow.password = '';
          }

          game.getCurrentSectorShip(game.player.currentShip.shipID).towingShipID = shipToTow.shipID;
          shipToTow.beingTowedByShipID = playerShip.shipID;
          game.getCurrentSectorShip(shipToTow.shipID).beingTowedByShipID = playerShip.shipID;
          app.showFlushbarMessage('TRACTOR BEAM ENGAGED! YOU MAY NOW TOW THIS SHIP!');
        } else {
          app.showFlushbarMessage('UNABLE TO TOW SHIP');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('LOCKING ON TRACTOR BEAM...');
  }

  /// Releases a towed ship.
  Future releaseTow(Function(String) callbackFn) async {
    game.gameState.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.releaseTow(game.activeGalaxyID, game.player.currentShipID, (result) async {
        game.gameState.actionInProgress = false;

        if (result == '1') {
          game.getCurrentSectorShip(game.player.currentShip.towingShipID).beingTowedByShipID = 0;
          game.player.currentShip.towingShipID = 0;
          game.getCurrentSectorShip(game.player.currentShip.shipID).towingShipID = 0;

          app.showFlushbarMessage('TOW RELEASED!');
        } else {
          app.showFlushbarMessage('UNABLE TO RELEASE TOW');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('RELEASING TOW...');
  }

  /// Breaks free from being towed.
  Future breakTow(Function(String) callbackFn) async {
    game.gameState.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.breakTow(game.activeGalaxyID, game.player.currentShipID, (result) async {
        game.gameState.actionInProgress = false;

        if (result == '1') {
          game.getCurrentSectorShip(game.player.currentShip.beingTowedByShipID).towingShipID = 0;
          game.player.currentShip.beingTowedByShipID = 0;
          game.getCurrentSectorShip(game.player.currentShip.shipID).beingTowedByShipID = 0;

          app.showFlushbarMessage('TOW BROKEN!');
        } else {
          app.showFlushbarMessage('UNABLE TO BREAK TOW');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('BREAKING TOW...');
  }

  /// Attacks a port.
  Future attackPort(Port port) async {
    if (game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToAttackPort')) {
      game.gameState.actionInProgress = true;

      app.showBanner('ATTACKING PORT...');

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.attackPort(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, (result) async {
          game.gameState.actionInProgress = false;

          if (result != ProtocolCodes.FAILURE) {
            game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToAttackPort');

            List<String> rarr = result.split(Constants.TW_SEPARATOR);

            String attackResult = rarr[0];

            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String shipResult = sar.attackerResult;
            String portResult = sar.defenderResult;

            bool shipDestroyed = shipResult == 'KILLED';
            bool shipPodded = shipResult == 'PODDED';

            game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
            game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);

            if (shipPodded) {
              game.gameState.display = 'sector';
              game.gameState.displaySubMode = '';
              game.gameState.displayArgs.clear();

              game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
              game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
              game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
            } else if (shipDestroyed) {
              // gameOver state set when player views landing report
            } else {
              Ship updatedShip = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
              game.player.ships[game.player.currentShipID] = updatedShip;
            }

            await app.galaxyManager.getUpdatedExperienceAndAlignment(game.activeGalaxyID);

            showPortAttackReport(port, result);
          } else {
            app.showFlushbarMessage('UNABLE TO ATTACK PORT.');
          }

          app.clearBanner();
        });
      });
    } else {
      app.showFlushbarMessage('UNABLE TO ATTACK PORT. NOT ENOUGH TURNS REMAINING.');
    }
  }

  /// Fires mine disruptors.
  Future fireMineDisruptors(int cnt, String ownership, int targetSector) async {
    Ship ship = game.player.currentShip;
    int amtOnShip = ship.getInventoryCount('itemMineDisruptor');

    if (game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToFireMineDistruptors') && cnt > 0 && amtOnShip > 0) {
      game.gameState.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.fireMineDisruptors(game.activeGalaxyID, game.player.currentShipID, targetSector, cnt, ownership, (result) {
          game.gameState.actionInProgress = false;

          if (result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('UNABLE TO FIRE DISRUPTORS.');
          } else {
            ship.spendInventoryByKey('itemMineDisruptor', cnt);

            if (result == 'NONE') {
              result = ProtocolCodes.FAILURE;
            }

            app.showFlushbarMessage('MINES FIRED! ' + result + ' SENTRY MINES DESTROYED!');
          }

          app.clearBanner();
        });
      });

      app.showBanner('FIRING MINE DISRUPTERS...');
    }
  }

  /// Launches photon missiles.
  Future launchPhotonMissiles(int cnt, String ownership, int targetSector) async {
    Ship ship = game.player.currentShip;
    int amtOnShip = ship.getInventoryCount('itemPhotonMissile');

    if (game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToLaunchPhotonMissile') && cnt > 0 && amtOnShip > 0) {
      game.gameState.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.launchPhotonMissiles(game.activeGalaxyID, game.player.currentShipID, targetSector, cnt, ownership, (result) {
          game.gameState.actionInProgress = false;

          if (result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('UNABLE TO LAUNCH PHOTON MISSILES.');
          } else {
            ship.spendInventoryByKey('itemPhotonMissile', cnt);
            app.showFlushbarMessage('MISSILES LAUNCHED!');
          }

          app.clearBanner();
        });
      });

      app.showBanner('LAUNCHING PHOTON MISSILES...');
    }
  }

  /// Deploys a red matter device on a planet.
  Future deployRedMatterDevice(Planet planet, Inventory inv) async {
    game.gameState.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.deployRedMatterDevice(game.activeGalaxyID, game.player.currentShipID, planet.sectorNumber, planet.planetID, inv.inventoryID, (result) {
        game.gameState.actionInProgress = false;

        if (result == 'ROOKIE_BLOCK') {
          app.showFlushbarMessage('YOU HAVE A FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT INITIATE ATTACKS.');
        } else if (result == 'ROOKIE_PROTECTED_TARGET') {
          app.showFlushbarMessage('THE PLANET\'S OWNER IS UNDER FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT BE ATTACKED.');
        } else if (result != ProtocolCodes.FAILURE) {
          game.player.turnsLeft -= game.galaxy.getIntProperty("turnsToDeployRedMatterDevice");
          DateTime explosionDt = DateTime.parse(result);

          planet.redMatterDeviceDeployedBy = game.activePlayerID;
          planet.redMatterDeviceExplodes = explosionDt;

          game.player.currentShip.spendInventoryByID(inv.inventoryID, 1);

          app.galaxyManager.getUpdatedExperienceAndAlignment(game.activeGalaxyID);

          app.showFlushbarMessage('RED MATTER DEVICE DEPLOYED. THIS PLANET WILL EXPLODE IN ' + game.galaxy.getIntProperty('redMatterDeviceDelay').toString() + ' MINUTES!!!!!');
        } else {
          app.showFlushbarMessage('UNABLE TO DEPLOY RED MATTER DEVICE');
        }

        app.clearBanner();
      });
    });

    app.showBanner('DEPLOYING RED MATTER DEVICE...');
  }

  /// Fires a bloom missile.
  void fireBloomMissile() {
    Inventory inv = game.player.currentShip.getInventoryItem('itemBloomMissile');
    int turnsNeeded = game.galaxy.getIntProperty('turnsToFireBloomMissile');

    if (inv.isValid && game.player.turnsLeft >= turnsNeeded) {
      game.gameState.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.fireBloomMissile(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, inv.inventoryID, 0, (result) {
          game.gameState.actionInProgress = false;
          if (result == 'NOTENOUGHTORPEDOES') {
            app.showFlushbarMessage('NOT ENOUGH MISSILES.');
          } else if (result == 'NOTENOUGHTURNS') {
            app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING.');
          } else if (result == 'PROTECTEDSPACE') {
            app.showFlushbarMessage('CANNOT FIRE BLOOM MISSILE IN PROTECTED SPACE.');
          } else if (result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('UNABLE TO FIRE BLOOM MISSILE.');
          } else if (result.isNotEmpty) {
            List<String> resultParts = result.split(Constants.TW_SEPARATOR);
            Planet planet = Planet.fromJson(jsonDecode(resultParts[0]));

            game.currentSector.planets.add(planet);
            game.player.turnsLeft -= turnsNeeded;
            game.player.alignment += int.parse(resultParts[1]);
            game.player.experience += int.parse(resultParts[2]);
            double navigationHazardConsumed = 0;
            if (resultParts.length > 3) {
              game.currentSector.navHaz = double.tryParse(resultParts[3]) ?? game.currentSector.navHaz;
            }
            if (resultParts.length > 4) {
              navigationHazardConsumed = double.tryParse(resultParts[4]) ?? 0;
            }

            game.player.currentShip.spendInventoryByID(inv.inventoryID, 1);

            game.map.doSectorVisitedDataUpdate(game.currentSector);

            if (planet.owningCorporationID == 0) {
              game.operationsData['planets']?.add(planet);
            } else if (game.operationsData.containsKey('corpPlanets')) {
              game.operationsData['corpPlanets']?.add(planet);
            } else {
              game.operationsData.remove('corpPlanets');
            }

            String navigationHazardMessage = navigationHazardConsumed > 0 ? ' ${navigationHazardConsumed.toStringAsFixed(1)}% NAVHAZ CLEARED!' : '';
            if (game.currentSector.planets.length > game.galaxy.getIntProperty('maxPlanetsPerSector')) {
              app.showFlushbarMessage('CLASS ' + planet.planetClassKey + ' PLANET CREATED!$navigationHazardMessage THE SECTOR IS TOO CROWDED; A RANDOM PLANET WILL BE DESTROYED AT NEXT EXTURN!');
            } else {
              app.showFlushbarMessage('CLASS ' + planet.planetClassKey + ' PLANET CREATED!$navigationHazardMessage');
            }

            Future.delayed(Duration(milliseconds: 150), () {
              app.showTextEntryDialog('RENAME CLASS ${planet.planetClassKey.toUpperCase()} (${planet.planetClass.className.toUpperCase()}) PLANET:', planet.planetName, true, (btn, val) {
                if (btn == 'DONE' && val.isNotEmpty) {
                  val = val.trim();

                  if (val == planet.planetName) {
                    game.evaluateQuests(game.operationsData['quests'], true);
                    return;
                  }

                  game.gameState.actionInProgress = true;

                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                    app.galaxyManager.renamePlanet(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, planet.planetID, val, (result) {
                      game.gameState.actionInProgress = false;

                      if (result == 'NAMEALREADYEXISTS') {
                        app.showFlushbarMessage('PLANET NAME ALREADY EXISTS. CHOOSE ANOTHER NAME.');
                      } else if (result == '1') {
                        planet.planetName = val;
                        game.evaluateQuests(game.operationsData['quests'], true);
                      }

                      app.clearBanner();
                    });
                  });

                  app.showBanner('RENAMING PLANET...');
                } else {
                  game.evaluateQuests(game.operationsData['quests'], true);
                }
              });
            });
          }

          app.clearBanner();
        });
      });

      app.showBanner('LAUNCHING TORPEDO...');
    }
  }

  /// Shows the port attack report.
  Future showPortAttackReport(Port port, String attackReport) async {
    Ship ship = game.player.currentShip;

    List<String> rarr = attackReport.split(Constants.TW_SEPARATOR);

    String attackResult = rarr[0];

    String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

    List<String> battleButtons = ['DONE'];

    game.gameState.customWidgetOverlay = BattleReportWidget(
      title: 'ATTACK REPORT: ' + port.portName.toUpperCase(),
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: attackResult,
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult, defenderLabel: port.portName.toUpperCase()),
      outcomeColor: getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearLandingReport(game.activeGalaxyID, game.player.currentShipID, (_) {});

          String shipResult = sar.attackerResult;
          String portResult = sar.defenderResult;

          bool shipDestroyed = shipResult == 'KILLED';
          bool portDestroyed = portResult == 'DESTROYED';

          if (shipDestroyed) {
            game.gameState.gameOver = true;
            app.user.galaxies.remove(game.activeGalaxyID);
            if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(game.activeGalaxyID * -1);
            }
            app.galaxyManager.getMapNotes(game.activeGalaxyID, (result) {
              if (result != ProtocolCodes.FAILURE) {
                SectorumGame game = SectorumApp.instance.game;
                game.map.mapNotes = {};

                List<dynamic> list = jsonDecode(result);

                for (dynamic d in list) {
                  MapNote mapNote = MapNote.fromJson(d);
                  game.map.mapNotes![mapNote.sectorNumber] = mapNote;
                }
              }
            });
          }

          if (portDestroyed) {
            game.currentSector.navHaz += 5;
            if (game.currentSector.navHaz > 100) {
              game.currentSector.navHaz = 100;
            }
          }

          app.closePopups();
        }
      },
    );
    game.gameState.showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  /// Shows the landing report.
  Future showLandingReport(Planet planet, String landingReport) async {
    Ship ship = game.player.currentShip;

    List<String> rarr = landingReport.split(Constants.TW_SEPARATOR);
    String landingResult = rarr[0];
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(rarr[1].replaceAll('[QUOTE]', '"')));

    List<String> battleButtons = ['DONE'];

    game.gameState.customWidgetOverlay = BattleReportWidget(
      title: 'LANDING REPORT: ' + planet.planetName.toUpperCase(),
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: landingResult,
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult, defenderLabel: planet.planetName.toUpperCase()),
      outcomeColor: getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearLandingReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
          ship.landingEntryReport = '';

          bool shipDestroyed = sar.killed;

          if (shipDestroyed) {
            game.gameState.gameOver = true;
            app.user.galaxies.remove(game.activeGalaxyID);
            if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(game.activeGalaxyID * -1);
            }
          }

          app.closePopups();
        }
      },
    );
    game.gameState.showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  /// Shows the sector entry report.
  Future showSectorEntryReport(String entryReport) async {
    if (entryReport.isEmpty) {
      return;
    }

    List<String> rarr = entryReport.split(Constants.TW_SEPARATOR);
    entryReport = rarr[0];

    if (rarr.length == 1) {
      app.showSimpleDialog(
        'SHIP ACTION REPORT',
        entryReport.replaceAll('\\n', '\n'),
        ['OK'],
        (_) {
          app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
          game.player.currentShip.sectorEntryReport = '';
          app.closeDialog();
        },
        type: 'largeLandscapeDialog',
        forceTextStyle: TextStyles.DISPLAY_TEXT_SMALL,
        contentAlignment: Alignment.topCenter,
      );
      return;
    }

    String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

    bool shipDestroyed = sar.destroyed;
    bool shipDisabled = sar.disabled;
    bool shipPodded = sar.podded;

    int sectorEntryStatus = shipDestroyed || shipPodded ? 0 : sar.sectorEntryStatus;
    int lastSector = game.player.lastSectorNumber;
    int entrySector = game.player.currentSectorNumber;

    Ship ship = game.player.currentShip;

    bool shipCanMove = game.player.turnsLeft >= ship.turnsNeededToWarp;

    List<String> battleButtons = [];

    if (sar.actionTerminated) {
      battleButtons.add('DONE');
    } else if (shipPodded) {
      battleButtons.add('DONE');
    } else if (shipDestroyed) {
      battleButtons.add('DONE');
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR) {
      battleButtons.add('DONE');
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL) {
      battleButtons.add('STAY IN SECTOR');
      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE) {
      bool shipCanMove = game.player.turnsLeft >= ship.turnsNeededToWarp;
      battleButtons.add('ATTACK');
      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE) {
      bool shipCanMove = game.player.turnsLeft >= ship.turnsNeededToWarp;
      int tollDemanded = sar.tollDemanded;
      bool canPayToll = ship.credits >= tollDemanded;
      battleButtons.add('PAY TOLL (\$' + tollDemanded.toString() + ')' + (canPayToll ? '' : 'DISABLED'));
      battleButtons.add('ATTACK');
      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    }

    game.gameState.customWidgetOverlay = BattleReportWidget(
      title: 'SHIP ACTION REPORT' + (shipPodded ? ' (#' + lastSector.toString() + ')' : ' (#' + entrySector.toString() + ')') + ':',
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: entryReport,
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult),
      outcomeColor: getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
          ship.sectorEntryReport = '';

          app.closePopups();

          if (shipPodded) {
            // do nothing - we have reloaded a new location already
          } else if (shipDestroyed || shipDisabled) {
            game.gameState.gameOver = true;
            app.user.galaxies.remove(game.activeGalaxyID);
            if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(game.activeGalaxyID * -1);
            }
          }
        } else if (btn == 'STAY IN SECTOR') {
          app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
          ship.sectorEntryReport = '';
          app.closePopups();
        } else if (btn.startsWith('RETURN TO SECTOR')) {
          game.gameState.actionInProgress = true;
          app.showBanner('RETREATING...');

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.continueShipMove(game.activeGalaxyID, game.player.currentShipID, game.player.currentShip.currentSectorNumber, game.player.currentShip.sectorEntryStatus, 'RETURN TO SECTOR #' + lastSector.toString(), (result) async {
              game.gameState.actionInProgress = false;

              if (result != ProtocolCodes.FAILURE && !result.contains('NOENTRYREPORT')) {
                List<String> rarr = result.split(Constants.TW_SEPARATOR);
                String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
                ShipActionResult updatedSar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

                game.player.turnsLeft = updatedSar.turnsLeft >= 0 ? updatedSar.turnsLeft : game.player.turnsLeft;
                game.player.lastSectorNumber = game.player.currentSectorNumber;
                game.player.currentSectorNumber = updatedSar.sectorNumber;
                game.player.currentShip.lastSectorNumber = game.player.currentShip.currentSectorNumber;
                game.player.currentShip.currentSectorNumber = updatedSar.sectorNumber;
                game.player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                game.player.currentShip.sectorEntryReport = '';

                game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, updatedSar.sectorNumber);
                game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, updatedSar.sectorNumber, true, true, true);
                game.doSectorVisitedDataUpdate(game.currentSector);

                app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
                app.closePopups();
              }

              app.clearBanner();
              app.notifier.rebuildAll();
            });
          });
        } else if (btn == 'ATTACK') {
          app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
          ship.sectorEntryReport = '';
          app.closePopups();
          // Attack logic handled elsewhere
        } else if (btn.startsWith('PAY TOLL')) {
          game.gameState.actionInProgress = true;
          app.showBanner('PAYING TOLL...');

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.continueShipMove(game.activeGalaxyID, game.player.currentShipID, game.player.currentShip.currentSectorNumber, game.player.currentShip.sectorEntryStatus, 'PAY TOLL', (result) async {
              game.gameState.actionInProgress = false;

              if (result != ProtocolCodes.FAILURE) {
                List<String> rarr = result.split(Constants.TW_SEPARATOR);
                String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
                ShipActionResult updatedSar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

                game.player.turnsLeft = updatedSar.turnsLeft >= 0 ? updatedSar.turnsLeft : game.player.turnsLeft;
                game.player.currentShip.fuelHolds = updatedSar.fuelHolds >= 0 ? updatedSar.fuelHolds : game.player.currentShip.fuelHolds;
                int previousSectorNumber = game.currentSectorNumber;
                Ship updatedShip = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
                updatedShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                updatedShip.sectorEntryReport = '';
                game.player.ships[game.player.currentShipID] = updatedShip;

                if (previousSectorNumber != updatedShip.currentSectorNumber) {
                  game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, updatedShip.currentSectorNumber);
                  game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, updatedShip.currentSectorNumber, true, true, true);
                }

                app.galaxyManager.clearSectorEntryReport(game.activeGalaxyID, game.player.currentShipID, (_) {});
                app.closePopups();
              } else {
                app.showFlushbarMessage('UNABLE TO PAY TOLL');
              }

              app.clearBanner();
            });
          });
        }
      },
    );
    game.gameState.showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }
}
