import 'dart:async';
import 'dart:convert';
import 'dart:math';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_action_result.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/alien_communication_widget.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/cloak_decloak_pulse.dart';
import 'package:sectorum/widgets/corporation_logo_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';

class _ShipTransferOperation {
  final String itemKey;
  final int amount;
  final int sourceInventoryID;

  const _ShipTransferOperation(this.itemKey, this.amount, [this.sourceInventoryID = 0]);
}

class ShipContactWidget extends StatefulWidget {
  late Ship enemyShip;

  ShipContactWidget(this.enemyShip, {super.key});

  @override
  State<ShipContactWidget> createState() => _ShipContactWidgetState();
}

class _ShipContactWidgetState extends State<ShipContactWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool attackSetupMode = false;
  int attackFighters = 0;
  String raidType = 'heavy';

  bool attackResultsMode = false;
  bool isRaid = false;
  String attackResults = '';
  String attackerResult = '';
  String defenderResult = '';

  String invSelectItemHoveredOver = '';

  bool transferInventoryMode = false;
  bool transferInventoryMoveAllMode = false;
  bool transferringInProgress = false;
  bool transferRightInProgress = true; // your ship to enemy ship

  bool tradeMode = false;

  bool dragInProgress = false;
  String dragOver = '';

  bool isBadCombatResult(String result) => result == 'KILLED' || result == 'PODDED' || result == 'DISABLED' || result == 'DESTROYED';

  String getContactInventoryGroup(String itemKey) {
    final key = itemKey.toLowerCase();
    if (key.startsWith('item')) return 'HARDWARE';
    if (key.startsWith('crew')) return 'CREW ROSTER';
    if (key.startsWith('artifact')) return 'ARTIFACTS';
    if (key.startsWith('tradegood')) return 'TRADE GOODS';
    return 'MISCELLANEOUS CARGO';
  }

  List<Widget> getContactInventoryRows(Ship ship, TextStyle style) {
    const groupOrder = ['HARDWARE', 'CREW ROSTER', 'ARTIFACTS', 'TRADE GOODS', 'MISCELLANEOUS CARGO'];
    final sortedInventory = List<Inventory>.from(ship.inventory)
      ..sort((left, right) {
        final groupComparison = groupOrder.indexOf(getContactInventoryGroup(left.itemKey)).compareTo(groupOrder.indexOf(getContactInventoryGroup(right.itemKey)));
        if (groupComparison != 0) return groupComparison;
        return left.inventoryItemNameUpper.compareTo(right.inventoryItemNameUpper);
      });

    final rows = <Widget>[];
    String? currentGroup;
    for (final inv in sortedInventory) {
      final group = getContactInventoryGroup(inv.itemKey);
      if (group != currentGroup) {
        currentGroup = group;
        rows.add(Text(group, style: style.copyWith(color: Colors.cyanAccent, fontWeight: FontWeight.bold)));
      }
      rows.add(Text(inv.inventoryItemNameUpper + ': ' + inv.count.toString(), style: style));
    }
    return rows;
  }

  Timer? raidCooldownTimer;

  List<String> getShipTransferParts(Object? data) {
    return data.toString().split('_');
  }

  int getShipTransferSourceShipID(List<String> parts) {
    if (parts.isEmpty) {
      return 0;
    }

    return int.tryParse(parts[0]) ?? 0;
  }

  bool isShipTransferFromShip(List<String> parts, Ship ship) {
    return getShipTransferSourceShipID(parts) == ship.shipID;
  }

  bool isShipTransferItemTransferrable(String itemKey, List<String> transferrableItems) {
    return transferrableItems.contains(itemKey) || itemKey.contains('tradegood') || itemKey.toLowerCase().contains('crew') || itemKey.startsWith('artifact');
  }

  bool canAcceptShipTransfer(List<String> transferParts, Ship ship, List<String> transferrableItems) {
    if (game.actionInProgress || transferParts.length < 4 || isShipTransferFromShip(transferParts, ship)) {
      return false;
    }

    String itemKey = transferParts[1];
    return isShipTransferItemTransferrable(itemKey, transferrableItems) && canShipReceiveTransferItem(ship, itemKey);
  }

  bool canShipReceiveTransferItem(Ship ship, String itemKey) {
    if (itemKey == 'credit') {
      return true;
    } else if (itemKey == 'fuel' || itemKey == 'organics' || itemKey == 'equipment' || itemKey == 'colonist') {
      return ship.emptyHolds > 0;
    } else if (itemKey == 'hold') {
      return ship.totalHolds < ship.shipClass.maxHolds;
    } else if (itemKey == 'fighter') {
      return ship.fighters < ship.shipClass.maxFighters;
    } else if (itemKey == 'shield') {
      return ship.shields < ship.shipClass.maxShields;
    } else if (itemKey.startsWith('item') || itemKey.startsWith('tradegood') || itemKey.toLowerCase().startsWith('crew') || itemKey.startsWith('artifact')) {
      if (!ship.shipClass.isShipClassAllowedToHaveItem(itemKey)) {
        return false;
      }

      int maxAllowed = ship.shipClass.getInventoryItemMax(itemKey);
      return maxAllowed == 0 || ship.getInventoryCount(itemKey) < maxAllowed;
    }

    return false;
  }

  @override
  void initState() {
    super.initState();
    startRaidCooldown(widget.enemyShip.raidCooldownSecondsRemaining);
  }

  void startRaidCooldown(int secondsRemaining) {
    raidCooldownTimer?.cancel();
    widget.enemyShip.raidCooldownSecondsRemaining = max(0, secondsRemaining);

    if (widget.enemyShip.raidCooldownSecondsRemaining == 0) {
      return;
    }

    raidCooldownTimer = Timer.periodic(Duration(seconds: 1), (timer) {
      if (!mounted) {
        timer.cancel();
        return;
      }

      setState(() {
        widget.enemyShip.raidCooldownSecondsRemaining = max(0, widget.enemyShip.raidCooldownSecondsRemaining - 1);
        if (widget.enemyShip.raidCooldownSecondsRemaining == 0) {
          timer.cancel();
        }
      });
    });
  }

  String getTowDisabledClickMessage() {
    if (widget.enemyShip.piloted) {
      return 'YOU MAY ONLY TOW UNMANNED VESSELS';
    }

    if (!game.player.currentShip.shipClass.canTow) {
      return 'YOUR SHIP CLASS CANNOT TOW OTHER VESSELS';
    }

    return 'NEITHER SHIP MAY BE TOWED BY A SHIP, OR TOWING A SHIP';
  }

  @override
  void dispose() {
    raidCooldownTimer?.cancel();
    super.dispose();
  }

  void showServerResponseError(String action, String result, Object error, StackTrace stackTrace) {
    app.log(action.toUpperCase() + ' RESPONSE ERROR: ' + error.toString() + '\nRESULT: ' + result + '\n' + stackTrace.toString());

    isRaid = action == 'raid';
    attackResultsMode = true;
    attackSetupMode = false;
    attackFighters = 0;
    attackResults = 'SERVER RESPONSE ERROR.\n\nThe server returned a response this panel could not display. Please close this panel and try again.';
    attackerResult = 'SAFE';
    defenderResult = 'SAFE';
  }

  void parseShipActionResult(String action, String result) {
    try {
      List<String> rarr = result.split(Constants.TW_SEPARATOR);

      if (result == 'SHIPWARPEDAWAY') {
        attackResults = 'SHIP WARPED AWAY BEFORE THE ' + action.toUpperCase() + ' COMMENCED!';
        attackerResult = 'SAFE';
        defenderResult = 'SAFE';
        return;
      } else if (result == ProtocolCodes.NO_TARGET) {
        attackResults = 'NO VALID TARGET.';
        attackerResult = 'SAFE';
        defenderResult = 'SAFE';
        return;
      } else if (result == ProtocolCodes.IN_BATTLE) {
        attackResults = 'ONE OR BOTH SHIPS ARE ALREADY ENGAGED IN BATTLE.';
        attackerResult = 'SAFE';
        defenderResult = 'SAFE';
        return;
      } else if (result == 'NOSTEALABLERESOURCES') {
        attackResults = 'TARGET SHIP HAS NO STEALABLE RESOURCES.';
        attackerResult = 'SAFE';
        defenderResult = 'SAFE';
        return;
      }

      if (rarr.length < 2) {
        throw FormatException('Missing ship action result payload.');
      }

      attackResults = rarr[0];

      String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
      ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

      attackerResult = sar.attackerResult;
      defenderResult = sar.defenderResult;
      if (action == 'raid' && sar.raidCooldownSecondsRemaining > 0) {
        startRaidCooldown(sar.raidCooldownSecondsRemaining);
      }
    } catch (error, stackTrace) {
      showServerResponseError(action, result, error, stackTrace);
    }
  }

  Future<void> refreshCapturedShipAfterCombat() async {
    Ship capturedShip = await app.galaxyManager.getShipInSector(
      game.activeGalaxyID,
      game.currentSectorNumber,
      widget.enemyShip.shipID,
    );
    if (!capturedShip.isValid || capturedShip.owningPlayerID != game.activePlayerID) {
      return;
    }

    widget.enemyShip.mergeServerSnapshot(capturedShip);
    for (Ship sectorShip in game.currentSectorShips) {
      if (sectorShip.shipID == capturedShip.shipID && !identical(sectorShip, widget.enemyShip)) {
        sectorShip.mergeServerSnapshot(capturedShip);
      }
    }
    game.player.ships[capturedShip.shipID] = widget.enemyShip;
  }

  String getAttackOutcomeTitle() {
    bool attackerLost = isBadCombatResult(attackerResult);
    bool defenderLost = isBadCombatResult(defenderResult);

    if (attackerLost && defenderLost) {
      return 'MUTUAL DAMAGE';
    }

    if (defenderLost) {
      return 'ENEMY DEFEATED';
    }

    if (attackerLost) {
      return 'YOU WERE DEFEATED';
    }

    return 'BOTH SIDES SURVIVED';
  }

  Color getAttackOutcomeColor() {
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

  List<Widget> getButtonOptionsRow() {
    Ship ship = game.player.currentShip;

    bool alienShip = widget.enemyShip.owningPlayerName.startsWith('Alien (');
    String alienSpecies = widget.enemyShip.owningPlayerName.replaceAll('Alien (', '').replaceAll(')', '').toLowerCase();
    AlienClass alienClass = alienShip ? game.alienClasses[alienSpecies]! : AlienClass();

    List<Widget> widgets = [];

    double bw = app.stageContentWidth * .08;
    double bh = bw * .4;

    bool shipsAreTogether = ship.currentSectorNumber == widget.enemyShip.currentSectorNumber && ship.currentPortID == widget.enemyShip.currentPortID && ship.currentPlanetID == widget.enemyShip.currentPlanetID;
    bool isNewAccount = game.player.experience < game.galaxy.getIntProperty('newAccountExperienceLevel') && !Settings.debugMode;

    bool isEnemyShipPirate = widget.enemyShip.isPirateShip;
    bool isEnemyShipPolice = widget.enemyShip.isPoliceShip;
    bool playerOwnsContactShip = game.player.ownsShip(widget.enemyShip);
    bool isTrainingDrone = widget.enemyShip.shipName.contains('Training Drone') || widget.enemyShip.originalOwnerName.contains('Malfunctioning Drone');
    bool isKnownNpcShip = widget.enemyShip.isAlienPilotedShip() ||
        isEnemyShipPirate ||
        isEnemyShipPolice ||
        isTrainingDrone ||
        widget.enemyShip.owningPlayerName.contains('Karen') ||
        widget.enemyShip.owningPlayerName.contains('Service Drone') ||
        widget.enemyShip.owningPlayerName.contains('Tinfoil Tom') ||
        widget.enemyShip.owningPlayerName.contains('Blorp form Alpha Centauri');
    bool pveBlocksShipCombat = !game.galaxy.pvpEnabled && !isKnownNpcShip && widget.enemyShip.owningPlayerID != game.player.playerID;

    if (attackSetupMode) {
      widgets.add(
        AppButtonWidget(
          'ATTACK',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress || game.player.currentShip.fighters <= 0 || pveBlocksShipCombat,
          disabledClickMsg: game.actionInProgress
              ? ''
              : pveBlocksShipCombat
                  ? 'YOU CANNOT ATTACK OTHER PLAYERS IN A PVE GALAXY.'
                  : game.player.currentShip.fighters <= 0
                      ? 'YOU HAVE NO FIGHTERS'
                      : '',
          clickFn: () {
            app.showSimpleDialog(
              'CONFIRM ATTACK',
              'Attack ' + (widget.enemyShip.shipName.toLowerCase().startsWith('the') ? '' : 'the ') + widget.enemyShip.shipName + '?',
              ['YES', 'NO'],
              (btn) {
                if (btn == 'YES') {
                  attackResults = '';
                  attackerResult = '';
                  defenderResult = '';

                  game.attackShip(game.player.currentShipID, widget.enemyShip.shipID, attackFighters, false, (result) async {
                    if (result != ProtocolCodes.FAILURE) {
                      isRaid = false;
                      attackResultsMode = true;
                      attackSetupMode = false;
                      attackFighters = 0;
                      parseShipActionResult('attack', result);
                      if (defenderResult == 'DISABLED') {
                        await refreshCapturedShipAfterCombat();
                      }

                      setState(() {});
                    } else {
                      setState(() {});
                      app.showFlushbarMessage('UNABLE TO ATTACK SHIP.');
                    }
                  });

                  setState(() {});
                }
              },
              topLeftImage: 'assets/images/warningicon.png',
              topRightImage: 'assets/images/warningicon.png',
              type: '',
              useDialog2: true,
            );
          },
        ),
      );

      widgets.add(
        AppButtonWidget(
          widget.enemyShip.raidCooldownSecondsRemaining > 0 ? 'RAID (${widget.enemyShip.raidCooldownSecondsRemaining ~/ 60}:${(widget.enemyShip.raidCooldownSecondsRemaining % 60).toString().padLeft(2, '0')})' : 'RAID',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress || pveBlocksShipCombat || widget.enemyShip.raidCooldownSecondsRemaining > 0,
          disabledClickMsg: widget.enemyShip.raidCooldownSecondsRemaining > 0 ? 'YOUR CREW NEEDS TIME TO REGROUP BEFORE RAIDING THIS TARGET AGAIN.' : (pveBlocksShipCombat ? 'YOU CANNOT RAID OTHER PLAYERS IN A PVE GALAXY.' : ''),
          clickFn: () {
            double raiderOdds = game.player.currentShip.getRaidOdds(widget.enemyShip, raidType);

            app.showSimpleDialog(
              'CONFIRM RAID',
              'Raid ' + (widget.enemyShip.shipName.toLowerCase().startsWith('the') ? '' : 'the ') + widget.enemyShip.shipName + '? You have ' + (raiderOdds * 100).round().toString() + '% chance of success.',
              ['YES', 'NO'],
              (btn) {
                if (btn == 'YES') {
                  game.raidShip(game.player.currentShipID, widget.enemyShip.shipID, raidType, false, (result) async {
                    if (result != ProtocolCodes.FAILURE) {
                      isRaid = true;
                      attackResultsMode = true;
                      attackSetupMode = false;
                      attackFighters = 0;
                      parseShipActionResult('raid', result);

                      setState(() {});
                    } else {
                      setState(() {});
                      app.showFlushbarMessage('UNABLE TO RAID SHIP.');
                    }
                  });

                  setState(() {});
                }
              },
              topLeftImage: 'assets/images/warningicon.png',
              topRightImage: 'assets/images/warningicon.png',
              type: '',
              useDialog2: true,
            );
          },
        ),
      );

      widgets.add(
        AppButtonWidget(
          'CANCEL',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            attackSetupMode = false;
            setState(() {});
          },
        ),
      );
    } else if (attackResultsMode) {
      widgets.add(
        AppButtonWidget(
          'DONE',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          clickFn: () {
            if (attackerResult == 'SAFE') {
              if (defenderResult == 'SAFE') {
                attackResultsMode = false;
                isRaid = false;

                setState(() {});
              } else {
                app.closePopups();
              }
            } else if (attackerResult == 'PODDED') {
              app.closePopups();
            } else if (attackerResult == 'KILLED') {
              game.gameOver = true;
              app.user.galaxies.remove(game.activeGalaxyID);
              if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
                app.user.galaxies.add(game.activeGalaxyID * -1);
              }
              app.closePopups();
            } else {
              app.showFlushbarMessage('UNKNOWN RESULT FROM ATTACK');
              app.closePopups();
            }
          },
        ),
      );
    } else if (transferInventoryMode) {
      widgets.add(
        AppButtonWidget(
          transferInventoryMoveAllMode ? 'MOVE: ALL' : 'MOVE: SOME',
          width: app.standardButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            transferInventoryMoveAllMode = !transferInventoryMoveAllMode;
            setState(() {});
          },
        ),
      );

      widgets.add(
        AppButtonWidget(
          transferRightInProgress ? 'ALL CONTENTS →' : '← ALL CONTENTS',
          width: app.standardButtonWidth * 1.3,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            Ship fromShip = transferRightInProgress ? game.player.currentShip : widget.enemyShip;
            Ship toShip = transferRightInProgress ? widget.enemyShip : game.player.currentShip;
            String dirLabel = transferRightInProgress ? 'TO ${widget.enemyShip.shipName.toUpperCase()}' : 'TO ${game.player.currentShip.shipName.toUpperCase()}';

            app.showSimpleDialog('CONFIRM MASS TRANSFER', 'Transfer ALL available contents from ${fromShip.shipName.toUpperCase()} $dirLabel?', ['YES', 'NO'], (btn) {
              if (btn == 'YES') {
                massTransferAllContents(fromShip, toShip);
              }
            }, useDialog2: true);
          },
        ),
      );

      widgets.add(
        AppButtonWidget(
          transferRightInProgress ? '→' : '←',
          width: app.xnarrowButtonWidth * .5,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            transferRightInProgress = !transferRightInProgress;
            setState(() {});
          },
        ),
      );

      widgets.add(
        AppButtonWidget(
          'DONE',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            transferInventoryMode = false;
            setState(() {});
          },
        ),
      );
    } else if (tradeMode) {
      widgets.add(
        AppButtonWidget(
          'DONE',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            tradeMode = false;
            setState(() {});
          },
        ),
      );
    } else {
      if (alienShip) {
        widgets.add(
          AppButtonWidget(
            'TRADE',
            width: app.narrowButtonWidth,
            height: app.narrowButtonHeight,
            margin: EdgeInsets.all(app.standardPadding),
            disabled: game.actionInProgress || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID,
            clickFn: () {
              tradeMode = true;
              setState(() {});
            },
          ),
        );
      }

      widgets.add(
        AppButtonWidget(
          'SCAN',
          width: app.xnarrowButtonWidth,
          height: app.xnarrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress || widget.enemyShip.scanned || !ship.hasShipScanner || game.player.turnsLeft < game.galaxy.getIntProperty('turnsToScanShips') || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID,
          clickFn: () {
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.scanShip(game.activeGalaxyID, ship.shipID, widget.enemyShip.shipID, (result) {
                game.actionInProgress = false;

                if (result != ProtocolCodes.FAILURE) {
                  game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToScanShips');

                  dynamic map = jsonDecode(result);
                  Ship scannedShip = Ship.fromJson(map);
                  game.currentSectorShips.firstWhere((s) => s.shipID == scannedShip.shipID, orElse: () => Ship()).copyInScanResults(scannedShip);
                  widget.enemyShip.copyInScanResults(scannedShip);

                  app.showingBanner = false;
                  app.notifier.rebuildAll();
                  setState(() {});

                  app.showFlushbarMessage('SCAN SUCCESSFUL!');
                } else {
                  app.showFlushbarMessage('UNABLE TO SCAN SHIP.');

                  app.showingBanner = false;
                  app.notifier.rebuildAll();
                }
              });
            });

            app.showBanner('SCANNING...');
          },
        ),
      );

      if (!isEnemyShipPirate && !ship.disabled) {
        widgets.add(
          AppButtonWidget(
            'HAIL',
            width: app.xnarrowButtonWidth,
            height: app.xnarrowButtonHeight,
            margin: EdgeInsets.all(app.standardPadding),
            disabled: game.actionInProgress || game.player.currentShip.currentSectorNumber != widget.enemyShip.currentSectorNumber || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID || widget.enemyShip.disabled,
            clickFn: () {
              if (widget.enemyShip.isNpcShip) {
                app.showCustomWidgetDialog(AlienCommunicationWidget(widget.enemyShip, widget.enemyShip.getAlienClassForShip(), false), app.stageContentWidth * .8, app.stageContentHeight * .8, true);
              } else {
                app.showTextEntryDialog('HAIL ' + (widget.enemyShip.shipName.toLowerCase().startsWith('the') ? '' : 'THE ') + widget.enemyShip.shipName.toUpperCase() + ':', '[MESSAGE]', true, (btn, txt) {
                  if (btn == 'DONE') {
                    if (txt != '[MESSAGE]') {
                      app.galaxyManager.sendHail(game.activeGalaxyID, game.player.currentShipID, widget.enemyShip.shipID, txt, (_) {});
                    }
                  }
                }, maxLength: 100, useDialog2: true);
              }
            },
          ),
        );
      }

      if ((!isEnemyShipPirate && !isEnemyShipPolice) || playerOwnsContactShip) {
        bool corpShipBlocksTransfer = widget.enemyShip.owningCorporationID > 0 && widget.enemyShip.password.isNotEmpty && widget.enemyShip.owningCorporationID != game.player.corporationID;
        String transferDisabledMessage = '';
        if (isNewAccount) {
          transferDisabledMessage = 'FRAUD PROTECTION. NEW ACCOUNTS CANNOT TRANSFER GOODS BETWEEN SHIPS.';
        } else if (corpShipBlocksTransfer) {
          transferDisabledMessage = 'CORPORATE SHIPS WITH PASSWORDS MUST BE BOARDED BEFORE INVENTORY CAN BE TRANSFERRED.';
        }
        widgets.add(
          AppButtonWidget(
            'TRANSFER',
            width: app.narrowButtonWidth,
            height: app.narrowButtonHeight,
            margin: EdgeInsets.all(app.standardPadding),
            disabled: game.actionInProgress || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID || isNewAccount || corpShipBlocksTransfer,
            disabledClickMsg: transferDisabledMessage,
            clickFn: () {
              transferInventoryMode = true;
              setState(() {});
            },
          ),
        );
      }

      bool canAttackInImperialSpace = game.currentSector.isImperialSpace && widget.enemyShip.owningPlayerAlignment <= game.galaxy.getIntProperty('robStealAlignmentThreshold');

      bool samePlanet = game.player.currentShip.currentPlanetID > 0 && game.player.currentShip.currentPlanetID == widget.enemyShip.currentPlanetID;
      bool isCitadelProtected = game.player.currentShip.inCitadelOnCurrentPlanet || widget.enemyShip.inCitadelOnCurrentPlanet;
      bool canFightOnPlanet = samePlanet && !isCitadelProtected;
      bool canFightInOpenSpace = game.player.currentShip.currentPortID == 0 &&
          game.player.currentShip.currentPlanetID == 0 &&
          widget.enemyShip.currentPortID == 0 &&
          widget.enemyShip.currentPlanetID == 0;

      widgets.add(
        AppButtonWidget(
          app.portraitDisplay ? 'ATT/RD' : 'ATTACK / RAID',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress ||
              game.player.turnsLeft < game.galaxy.getIntProperty('turnsToAttack') ||
              !(canFightInOpenSpace || canFightOnPlanet) ||
              (game.player.currentShip.currentSectorNumber != widget.enemyShip.currentSectorNumber) ||
              game.player.currentShip.isBeingTowed ||
              game.player.currentShip.isTowingShip ||
              (game.player.currentShip.currentPlanetID > 0 && !canFightOnPlanet) ||
              widget.enemyShip.shipID == game.player.currentShipID ||
              widget.enemyShip.disabled ||
              (!isTrainingDrone && game.currentSector.safeZone) ||
              (!isTrainingDrone && game.currentSector.isImperialSpace && !canAttackInImperialSpace), // No attack in fedspace unless owner is evil
          disabledClickMsg: game.player.turnsLeft < game.galaxy.getIntProperty('turnsToAttack')
              ? 'YOU DO NOT HAVE ENOUGH TURNS LEFT TO ATTACK/RAID'
              : samePlanet && isCitadelProtected
                  ? 'YOU CANNOT ATTACK/RAID OTHER SHIPS WHILE INSIDE A CITADEL'
                  : 'YOU CANNOT ATTACK/RAID OTHER SHIPS WHILE TOWING OR BEING TOWED, IN A CITADEL, AT A PORT, OR IN IMPERIAL SPACE (RULE APPLIES TO GOOD PLAYERS ONLY). PLANET COMBAT REQUIRES BOTH SHIPS TO BE ON THE SAME PLANET.',
          clickFn: () {
            attackSetupMode = true;

            setState(() {});
          },
        ),
      );

      if (((!isEnemyShipPirate && !isEnemyShipPolice) || playerOwnsContactShip) && !ship.disabled) {
        widgets.add(
          AppButtonWidget(
            'BOARD',
            width: app.narrowButtonWidth,
            height: app.narrowButtonHeight,
            margin: EdgeInsets.all(app.standardPadding),
            disabled: game.actionInProgress || widget.enemyShip.piloted || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID || widget.enemyShip.disabled || game.player.currentShip.isTowingShip,
            disabledClickMsg: widget.enemyShip.piloted
                ? 'YOU MAY ONLY BOARD EMPTY VESSELS'
                : !shipsAreTogether
                    ? 'SHIPS ARE NOT IN SAME SECTOR'
                    : widget.enemyShip.disabled
                        ? 'YOU CANNOT BOARD DISABLED VESSELS. YOU CAN ONLY TOW THEM.'
                        : game.player.currentShip.isTowingShip
                            ? 'YOU CANNOT BOARD SHIPS WHILE TOWING ANOTHER SHIP.'
                            : '',
            clickFn: () {
              void completeBoarding(int claimAsCorporate, {bool clearPassword = false}) {
                game.boardShip(game.player.currentShip, widget.enemyShip, '', clearPassword ? 'CLEAR' : '', claimAsCorporate, (result) {
                  if (result == ProtocolCodes.SUCCESS) {
                    app.closeDialog();
                    if (clearPassword) {
                      app.showFlushbarMessage('WARNING: THIS SHIP HAS NO PASSWORD. SET ONE TO PROTECT THE VESSEL.');
                    }
                  }
                });
              }

              void proceedWithPasswordBoarding(int claimAsCorporate) {
                bool sameCorpBypass = widget.enemyShip.owningCorporationID > 0 && widget.enemyShip.owningCorporationID == game.player.corporationID;
                bool personalOwnerBypass = widget.enemyShip.owningCorporationID == 0 && widget.enemyShip.owningPlayerID == game.player.playerID;
                if (widget.enemyShip.password.isNotEmpty && !sameCorpBypass && !personalOwnerBypass) {
                  app.showTextEntryDialog('ENTER SHIP PASSWORD:', '', true, (btn, val) {
                    if (btn == 'DONE' && val.trim().isNotEmpty) {
                      String oldPassword = Encryption.hashString(val.trim(), widget.enemyShip.owningPlayerID.toString()); // the password to get in

                      app.galaxyManager.validateShipBoardPassword(game.activeGalaxyID, widget.enemyShip.shipID, game.currentSectorNumber, oldPassword, (validationResult) {
                        if (validationResult == ProtocolCodes.SUCCESS) {
                          game.boardShip(game.player.currentShip, widget.enemyShip, oldPassword, 'CLEAR', claimAsCorporate, (result) {
                            if (result == ProtocolCodes.SUCCESS) {
                              app.closeDialog();
                              app.showFlushbarMessage('WARNING: THIS SHIP HAS NO PASSWORD. SET ONE TO PROTECT THE VESSEL.');
                            }
                          });
                        } else {
                          if (validationResult == ProtocolCodes.INVALID_PASSWORD) {
                            app.showFlushbarMessage('INVALID PASSWORD');
                          } else {
                            app.showFlushbarMessage('UNABLE TO BOARD SHIP');
                          }
                        }
                      });
                    }
                  }, maxLength: 10, useDialog2: true, passwordMode: true);
                } else {
                  app.showSimpleDialog('CONFIRM', 'SWITCH VESSELS?', ['YES', 'NO'], (btn) {
                    if (btn == 'YES') {
                      completeBoarding(claimAsCorporate);
                    }
                  });
                }
              }

              bool personallyOwned = widget.enemyShip.owningCorporationID == 0 && widget.enemyShip.owningPlayerID == game.player.playerID;
              bool corporateOwned = widget.enemyShip.owningCorporationID > 0 && widget.enemyShip.owningCorporationID == game.player.corporationID;
              if (personallyOwned || corporateOwned) {
                String ownerDescription = corporateOwned
                    ? 'the ' + (widget.enemyShip.owningCorporationName.isNotEmpty ? widget.enemyShip.owningCorporationName : 'current') + ' corporation'
                    : game.player.playerName + ' personally';
                bool canChangeClaim = game.player.corporationID > 0;
                String claimButton = corporateOwned ? 'CLAIM PERSONAL' : 'CLAIM CORPORATE';
                List<String> buttons = ['BOARD'];
                if (canChangeClaim) {
                  buttons.add(claimButton);
                }
                buttons.add('CANCEL');
                app.showSimpleDialog(
                  'BOARD VESSEL',
                  'This vessel belongs to $ownerDescription. No password is required because you are an authorized owner.\n\nBoard keeps its current ownership and password. Changing ownership clears the password.',
                  buttons,
                  (btn) {
                    if (btn == 'BOARD') {
                      completeBoarding(corporateOwned ? 1 : 0);
                    } else if (btn == claimButton) {
                      completeBoarding(corporateOwned ? 0 : 1, clearPassword: true);
                    }
                  },
                );
              } else if (game.player.corporationID > 0) {
                app.showSimpleDialog('CLAIM VESSEL', 'Would you like to claim this ship as PERSONAL or CORPORATE?', ['PERSONAL', 'CORPORATE'], (btn) {
                  if (btn != 'PERSONAL' && btn != 'CORPORATE') {
                    return;
                  }
                  app.closeDialog();
                  int claimAsCorporate = btn == 'CORPORATE' ? 1 : 0;
                  proceedWithPasswordBoarding(claimAsCorporate);
                }, useDialog2: false);
              } else {
                proceedWithPasswordBoarding(0);
              }
            },
          ),
        );
      }

      if (game.player.currentShip.towingShipID == 0) {
        if (game.player.currentShip.beingTowedByShipID > 0) {
          widgets.add(
            AppButtonWidget(
              'BREAK TOW',
              width: app.narrowButtonWidth,
              height: app.narrowButtonHeight,
              margin: EdgeInsets.all(app.standardPadding),
              disabled: game.actionInProgress || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID,
              clickFn: () {
                app.showSimpleDialog('CONFIRM', 'BREAK TOW?', ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    game.breakTow((result) {
                      if (result == ProtocolCodes.SUCCESS) {
                        app.closeDialog();
                      }
                    });
                  }
                });
              },
            ),
          );
        } else {
          if ((!isEnemyShipPirate && !isEnemyShipPolice) || widget.enemyShip.disabled) {
            widgets.add(
              AppButtonWidget(
                'TOW',
                width: app.xnarrowButtonWidth,
                height: app.xnarrowButtonHeight,
                margin: EdgeInsets.all(app.standardPadding),
                disabled: game.actionInProgress ||
                    !shipsAreTogether ||
                    widget.enemyShip.shipID == game.player.currentShipID ||
                    game.player.currentShip.beingTowedByShipID > 0 ||
                    game.player.currentShip.towingShipID > 0 ||
                    widget.enemyShip.beingTowedByShipID > 0 ||
                    widget.enemyShip.towingShipID > 0 ||
                    widget.enemyShip.piloted ||
                    !game.player.currentShip.shipClass.canTow,
                disabledClickMsg: getTowDisabledClickMessage(),
                clickFn: () {
                  String password = '';
                  bool sameCorpBypass = widget.enemyShip.owningCorporationID > 0 && widget.enemyShip.owningCorporationID == game.player.corporationID;

                  if (!widget.enemyShip.disabled && widget.enemyShip.password.isNotEmpty && !sameCorpBypass) {
                    app.showTextEntryDialog('ENTER SHIP PASSWORD:', '', true, (btn, val) {
                      if (btn == 'DONE' && val.trim().isNotEmpty) {
                        val = Encryption.hashString(val.trim(), widget.enemyShip.owningPlayerID.toString());

                        game.towShip(game.player.currentShip, widget.enemyShip, val, (result) {
                          if (result == ProtocolCodes.SUCCESS) {
                            app.closeDialog();
                          }
                        });
                      }
                    }, maxLength: 10, useDialog2: true, passwordMode: true);
                  } else {
                    app.showSimpleDialog('CONFIRM', 'TOW VESSEL?', ['YES', 'NO'], (btn) {
                      if (btn == 'YES') {
                        game.towShip(game.player.currentShip, widget.enemyShip, '', (result) {
                          if (result == ProtocolCodes.SUCCESS) {
                            app.closeDialog();
                          }
                        });
                      }
                    });
                  }
                },
              ),
            );
          }
        }
      } else {
        if (game.player.currentShip.towingShipID == widget.enemyShip.shipID)
          widgets.add(
            AppButtonWidget(
              'RELEASE',
              width: app.narrowButtonWidth,
              height: app.narrowButtonHeight,
              margin: EdgeInsets.all(app.standardPadding),
              disabled: game.actionInProgress || !shipsAreTogether || widget.enemyShip.shipID == game.player.currentShipID,
              clickFn: () {
                app.showSimpleDialog('CONFIRM', 'RELEASE TOW?', ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    game.releaseTow((result) {
                      if (result == ProtocolCodes.SUCCESS) {
                        app.closeDialog();
                      }
                    });
                  }
                });
              },
            ),
          );
      }

      if (app.user.isAdmin) {
        widgets.add(
          AppButtonWidget(
            'RST-PW',
            width: app.narrowButtonWidth,
            height: app.narrowButtonHeight,
            margin: EdgeInsets.all(app.standardPadding),
            disabled: !app.user.isAdmin,
            clickFn: () {
              app.galaxyManager.clearShipPassword(game.activeGalaxyID, widget.enemyShip.owningPlayerID, widget.enemyShip.shipID, (result) {
                if (result == ProtocolCodes.SUCCESS) {
                  app.showFlushbarMessage('PASSWORD RESET');
                }
              });
            },
          ),
        );
      }

      widgets.add(
        AppButtonWidget(
          'CLOSE',
          width: app.narrowButtonWidth,
          height: app.narrowButtonHeight,
          margin: EdgeInsets.all(app.standardPadding),
          disabled: game.actionInProgress,
          clickFn: () {
            app.closeDialog();
          },
        ),
      );
    }

    return widgets;
  }

  List<Widget> getAttackResultWidgets() {
    List<String> lines = attackResults.split('\\n');

    List<Widget> widgets = [];

    for (String str in lines) {
      bool firstLine = str == lines[0];

      double fontSize = app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE;
      Color color = Colors.white;
      TextDecoration textDecoration = TextDecoration.none;

      if ((str.contains('---') && !str.contains('----------------')) || str.startsWith('x')) {
        if (str.startsWith('x')) {
          str = str.substring(1);
        }

        color = Colors.orange;
      }

      if (str.contains('DESTROYED') || str.contains('IS KILLED')) {
        color = getAttackOutcomeColor();
      }

      if (firstLine) {
        textDecoration = TextDecoration.underline;
      }

      TextStyle textStyle = TextStyles.DISPLAY_TEXT_SMALL.copyWith(
        color: color,
        fontSize: fontSize,
        decoration: textDecoration,
      );

      if (app.portraitDisplay)
        textStyle = TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(
          color: color,
          fontSize: fontSize,
          decoration: textDecoration,
        );

      widgets.add(
        Container(
          margin: EdgeInsets.only(left: str.contains('---') && !str.contains('----------------') ? app.standardPadding * 3 : 0),
          child: Text(!str.contains('----------------') ? str.replaceAll('---', '') : str, style: textStyle),
        ),
      );
    }

    return widgets;
  }

  Widget? getInventorySelectWidget(String key, String name, String img, int count, int otherShipCount, int otherShipMaxCount, Ship ship, Ship otherShip, Inventory? inv) {
    if (count == 0) {
      return null;
    }

    double shipContactWidth = app.stageContentWidth * .9;

    double imgSize = app.portraitDisplay ? shipContactWidth * .1 : shipContactWidth * .05;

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

    bool otherShipCanHaveItem = otherShip.shipClass.isShipClassAllowedToHaveItem(key) && (otherShipMaxCount == 0 || otherShipCount < otherShipMaxCount);
    bool isNewAccount = game.player.experience < game.galaxy.getIntProperty('newAccountExperienceLevel') && !Settings.debugMode;
    bool playerOwnsSourceShip = game.player.ownsShip(ship);

    return Container(
      color: invSelectItemHoveredOver == (key + '_' + ship.shipID.toString()) && !isNewAccount ? Colors.black38 : Colors.transparent,
      child: MouseRegion(
        cursor: playerOwnsSourceShip && otherShipCanHaveItem && !isNewAccount ? SystemMouseCursors.click : SystemMouseCursors.basic,
        onEnter: (event) {
          if (playerOwnsSourceShip && otherShipCanHaveItem && invSelectItemHoveredOver != (key + '_' + ship.shipID.toString())) {
            invSelectItemHoveredOver = key + '_' + ship.shipID.toString();
            setState(() {});
          }
        },
        onExit: (event) {
          invSelectItemHoveredOver = '';
          setState(() {});
        },
        child: GestureDetector(
          onTapDown: (_) {
            if (!playerOwnsSourceShip && otherShipCanHaveItem) {
              app.showFlushbarMessage('NOT YOUR SHIP');
              return;
            }

            if (!otherShip.shipClass.isShipClassAllowedToHaveItem(key)) {
              app.showFlushbarMessage('OTHER SHIP IS NOT ALLOWED TO HAVE THIS ITEM');
            } else if (otherShipMaxCount > 0 && otherShipCount >= otherShipMaxCount) {
              app.showFlushbarMessage('OTHER SHIP CANNOT HAVE ANY MORE OF THIS ITEM');
            }
          },
          child: Draggable(
            maxSimultaneousDrags: playerOwnsSourceShip && otherShipCanHaveItem && !isNewAccount ? 1 : 0,
            data: ship.shipID.toString() + '_' + key + '_' + name + '_' + count.toString() + '_' + (inv?.inventoryID ?? 0).toString(),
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
                      'COUNT: $count',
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
                    'COUNT: $count',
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

  Widget getShipInventoryWidget(String label, Ship ship) {
    double padding = app.standardPadding * 5;

    double shipContactWidth = app.stageContentWidth * .9;

    double mainContentHeight = (app.stageContentHeight * .825) - (padding * 2) - (app.standardPadding * 2) - (TextStyles.LARGE_FONT_SIZE * 2);

    if (app.portraitDisplay) {
      mainContentHeight *= .9;
    }

    Ship otherShip = ship.shipID == game.player.currentShip.shipID ? widget.enemyShip : game.player.currentShip;

    List<String> transferrableItems =
        'credit,fuel,organics,equipment,hold,fighter,shield,colonist,tradegood,artifact,crew,itemSubspaceProbeMini,itemSubspaceProbeCarbon,itemSubspaceProbeNitro,itemSubspaceProbeBlade,itemBloomMissile,itemSentryMine,itemMarkerBeacon,itemRedMatterDevice,itemPhotonMissile,itemCloakingDevice,itemMineDisruptor,itemBumperStickerSol'
            .split(',');

    List<Inventory> sortedInventory = List.from(ship.inventory);
    sortedInventory.sort((a, b) => a.formattedName.compareTo(b.formattedName));

    List<Widget?> invSelectWidgets = [
      getInventorySelectWidget('credit', 'CREDITS', '', ship.credits, otherShip.credits, 0, ship, otherShip, null),
      getInventorySelectWidget('fuel', 'FUEL', '', ship.fuelHolds, otherShip.fuelHolds, otherShip.emptyHolds, ship, otherShip, null),
      getInventorySelectWidget('organics', 'ORGANICS', '', ship.organicsHolds, otherShip.organicsHolds, otherShip.emptyHolds, ship, otherShip, null),
      getInventorySelectWidget('equipment', 'EQUIPMENT', '', ship.equipmentHolds, otherShip.equipmentHolds, otherShip.emptyHolds, ship, otherShip, null),
      getInventorySelectWidget('hold', 'EMPTY HOLDS', '', ship.emptyHolds, otherShip.emptyHolds, otherShip.shipClass.maxHolds, ship, otherShip, null),
      getInventorySelectWidget('fighter', 'FIGHTERS', '', ship.fighters, otherShip.fighters, otherShip.shipClass.maxFighters, ship, otherShip, null),
      getInventorySelectWidget('shield', 'SHIELDS', '', ship.shields, otherShip.shields, otherShip.shipClass.maxShields, ship, otherShip, null),
      getInventorySelectWidget('colonist', 'COLONISTS', '', ship.colonistHolds, otherShip.colonistHolds, otherShip.emptyHolds, ship, otherShip, null),
      for (Inventory inv in sortedInventory)
        if (transferrableItems.contains(inv.itemKey) || transferrableItems.where((ti) => inv.itemKey.toLowerCase().startsWith(ti.toLowerCase())).isNotEmpty)
          getInventorySelectWidget(inv.itemKey, inv.formattedName.toUpperCase(), '', inv.count, otherShip.getInventoryCount(inv.itemKey), otherShip.shipClass.getInventoryItemMax(inv.itemKey), ship, otherShip, inv),
    ];

    invSelectWidgets.removeWhere((isw) => isw == null);

    return DragTarget(onWillAccept: (data) {
      List<String> transferParts = getShipTransferParts(data);
      return canAcceptShipTransfer(transferParts, ship, transferrableItems);
    }, onAccept: (data) {
      List<String> transferParts = getShipTransferParts(data);
      if (!canAcceptShipTransfer(transferParts, ship, transferrableItems)) {
        return;
      }

      int sourceInventoryID = transferParts.length > 4 ? (int.tryParse(transferParts[4]) ?? 0) : 0;

      if (transferInventoryMoveAllMode || int.parse(transferParts[3]) == 1) {
        transferInventory(transferParts[1], int.parse(transferParts[3]), otherShip, ship, sourceInventoryID);
      } else {
        app.showCalculatorEntryDialog('AMOUNT TO TRANSFER:', '', true, transferParts[3].length, int.parse(transferParts[3]), (btn, val) {
          if (btn == 'DONE') {
            if (int.parse(val) > 0) {
              transferInventory(transferParts[1], int.parse(val), otherShip, ship, sourceInventoryID);
            }
          }
        }, true);
      }
    }, onMove: (details) {
      List<String> transferParts = getShipTransferParts(details.data);
      if (canAcceptShipTransfer(transferParts, ship, transferrableItems) && dragOver != ship.shipID.toString()) {
        dragOver = ship.shipID.toString();
        setState(() {});
      }
    }, onLeave: (data) {
      List<String> transferParts = getShipTransferParts(data);
      if (!isShipTransferFromShip(transferParts, ship)) {
        dragOver = '';
        setState(() {});
      }
    }, builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
      return Container(
        width: app.portraitDisplay ? shipContactWidth * .4 : (shipContactWidth * .4) - (padding * 2),
        height: mainContentHeight,
        decoration: BoxDecoration(
          color: dragOver == ship.shipID.toString() ? Colors.black87 : Colors.black54,
          border: Border.all(width: 1.0, color: Colors.white, strokeAlign: BorderSide.strokeAlignOutside),
        ),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: app.portraitDisplay ? shipContactWidth * .4 : (shipContactWidth * .4) - (padding * 2),
              padding: EdgeInsets.symmetric(vertical: app.standardPadding),
              decoration: BoxDecoration(
                color: Colors.green,
                border: Border(
                  bottom: BorderSide(width: 1.0, color: Colors.white),
                ),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  SizedBox(width: app.standardPadding * .5),
                  Container(
                    width: app.portraitDisplay ? app.stageContentWidth * .05 : app.stageContentHeight * .05,
                    height: app.portraitDisplay ? app.stageContentWidth * .05 : app.stageContentHeight * .05,
                    decoration: BoxDecoration(
                      border: Border.all(width: 1.0, color: Colors.white),
                      color: Colors.blueGrey[600],
                    ),
                    child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                  ),
                  SizedBox(width: app.standardPadding),
                  Text(label, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                  Expanded(child: SizedBox()),
                  if (ship == widget.enemyShip && !ship.scanned) Text('[NOT SCANNED]', style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
            Expanded(
              child: Container(
                width: app.portraitDisplay ? (shipContactWidth * .4) : (shipContactWidth * .4) - (padding * 2),
                child: SingleChildScrollView(
                  child: Container(
                    width: app.portraitDisplay ? (shipContactWidth * .4) : (shipContactWidth * .4) - (padding * 2),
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
            ),
          ],
        ),
      );
    });
  }

  Future<bool> transferInventory(String itemKey, int amountToTransfer, Ship fromShip, Ship toShip, [int sourceInventoryID = 0]) async {
    Completer<bool> transferCompleted = Completer<bool>();
    game.actionInProgress = true;
    transferringInProgress = true;
    transferRightInProgress = fromShip.shipID == game.player.currentShipID;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.transferInventoryBetweenShips(game.activeGalaxyID, fromShip.shipID, toShip.shipID, toShip.owningPlayerID, itemKey, amountToTransfer, sourceInventoryID, (result) {
        game.actionInProgress = false;
        transferringInProgress = false;

        if (result != ProtocolCodes.FAILURE && int.tryParse(result) != null) {
          if (itemKey == "credit") {
            fromShip.credits -= amountToTransfer;
            toShip.credits += amountToTransfer;
          } else if (itemKey == "fuel") {
            int holdsToMove = min(toShip.emptyHolds, amountToTransfer);
            fromShip.fuelHolds -= holdsToMove;
            toShip.fuelHolds += holdsToMove;
          } else if (itemKey == "organics") {
            int holdsToMove = min(toShip.emptyHolds, amountToTransfer);
            fromShip.organicsHolds -= holdsToMove;
            toShip.organicsHolds += holdsToMove;
          } else if (itemKey == "equipment") {
            int holdsToMove = min(toShip.emptyHolds, amountToTransfer);
            fromShip.equipmentHolds -= holdsToMove;
            toShip.equipmentHolds += holdsToMove;
          } else if (itemKey == "colonist") {
            int holdsToMove = min(toShip.emptyHolds, amountToTransfer);
            fromShip.colonistHolds -= holdsToMove;
            toShip.colonistHolds += holdsToMove;
          } else if (itemKey == "hold") {
            int holdsToMove = min(toShip.shipClass.maxHolds - toShip.totalHolds, amountToTransfer);
            fromShip.totalHolds -= holdsToMove;
            toShip.totalHolds += holdsToMove;
          } else if (itemKey == "fighter") {
            int amountToMove = min(toShip.shipClass.maxFighters - toShip.fighters, amountToTransfer);
            fromShip.fighters -= amountToMove;
            toShip.fighters += amountToMove;
          } else if (itemKey == "shield") {
            int amountToMove = min(toShip.shipClass.maxShields - toShip.shields, amountToTransfer);
            fromShip.shields -= amountToMove;
            toShip.shields += amountToMove;
          } else if (itemKey.startsWith("item") || itemKey.startsWith('tradegood') || itemKey.toLowerCase().startsWith('crew') || itemKey.startsWith('artifact')) {
            Inventory fromInv = sourceInventoryID > 0 ? fromShip.getInventoryItemByID(sourceInventoryID) : fromShip.getInventoryItem(itemKey, false);
            if (!fromInv.isValid) {
              app.showFlushbarMessage('TRANSFER COMPLETE. REOPEN SHIP CONTACT TO REFRESH INVENTORY.');
              app.notifier.rebuildAll();
              app.clearBanner();
              setState(() {});
              transferCompleted.complete(true);
              return;
            }

            fromInv.count -= amountToTransfer;
            if (fromInv.count == 0) {
              fromShip.removeInventory(fromInv.inventoryID);
            }

            Inventory toInv = Inventory();
            if (!itemKey.toLowerCase().startsWith('crew')) {
              toInv = toShip.getInventoryItem(itemKey, false);
            }
            if (toInv.isValid) {
              // we had one of these on the toship
              toInv.count += amountToTransfer;
            } else {
              toInv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, toShip.shipID, 0, 0, toShip.owningPlayerID);
              toInv.inventoryID = int.parse(result);
              toInv.count = amountToTransfer;
              toInv.itemDetails = fromInv.itemDetails;
              toShip.inventory.add(toInv);
            }
          }

          app.showFlushbarMessage('TRANSFER COMPLETE');
        } else {
          app.showFlushbarMessage('UNABLE TO TRANSFER INVENTORY');
        }

        setState(() {});
        app.notifier.rebuildAll();
        app.clearBanner();
        transferCompleted.complete(result != ProtocolCodes.FAILURE && int.tryParse(result) != null);
      });
    });

    setState(() {});
    return transferCompleted.future;
  }

  Future massTransferAllContents(Ship fromShip, Ship toShip) async {
    List<String> transferrableItemKeys =
        'itemSubspaceProbeMini,itemSubspaceProbeCarbon,itemSubspaceProbeNitro,itemSubspaceProbeBlade,itemBloomMissile,itemSentryMine,itemMarkerBeacon,itemRedMatterDevice,itemPhotonMissile,itemCloakingDevice,itemMineDisruptor,itemBumperStickerSol'
            .split(',');

    List<_ShipTransferOperation> operations = [];
    int availableHolds = toShip.emptyHolds;

    if (fromShip.fuelHolds > 0 && availableHolds > 0) {
      int amount = min(fromShip.fuelHolds, availableHolds);
      operations.add(_ShipTransferOperation('fuel', amount));
      availableHolds -= amount;
    }
    if (fromShip.organicsHolds > 0 && availableHolds > 0) {
      int amount = min(fromShip.organicsHolds, availableHolds);
      operations.add(_ShipTransferOperation('organics', amount));
      availableHolds -= amount;
    }
    if (fromShip.equipmentHolds > 0 && availableHolds > 0) {
      int amount = min(fromShip.equipmentHolds, availableHolds);
      operations.add(_ShipTransferOperation('equipment', amount));
      availableHolds -= amount;
    }
    if (fromShip.colonistHolds > 0 && availableHolds > 0) {
      int amount = min(fromShip.colonistHolds, availableHolds);
      operations.add(_ShipTransferOperation('colonist', amount));
    }

    Map<String, int> plannedInventoryCounts = {};
    for (Inventory inv in List.from(fromShip.inventory)) {
      String normalizedItemKey = inv.itemKey.toLowerCase();
      bool isTransferrable = transferrableItemKeys.any((itemKey) => normalizedItemKey.startsWith(itemKey.toLowerCase())) ||
          inv.itemKey.startsWith('tradegood') ||
          normalizedItemKey.startsWith('crew') ||
          inv.itemKey.startsWith('artifact');

      if (isTransferrable && inv.count > 0 && toShip.shipClass.isShipClassAllowedToHaveItem(inv.itemKey)) {
        int maxAllowed = toShip.shipClass.getInventoryItemMax(inv.itemKey);
        int currentCount = toShip.getInventoryCount(inv.itemKey) + (plannedInventoryCounts[inv.itemKey] ?? 0);
        int canReceive = maxAllowed == 0 ? inv.count : min(inv.count, maxAllowed - currentCount);
        if (canReceive > 0) {
          operations.add(_ShipTransferOperation(inv.itemKey, canReceive, inv.inventoryID));
          plannedInventoryCounts[inv.itemKey] = (plannedInventoryCounts[inv.itemKey] ?? 0) + canReceive;
        }
      }
    }

    // Credits go last so a later inventory failure cannot leave contents on a
    // ship after its operating funds have already moved.
    if (fromShip.credits > 0) {
      operations.add(_ShipTransferOperation('credit', fromShip.credits));
    }

    if (operations.isEmpty) {
      app.showFlushbarMessage('NOTHING TO TRANSFER');
      return;
    }

    app.showBanner('TRANSFERRING ALL CONTENTS...');

    int completedOperations = 0;
    for (_ShipTransferOperation operation in operations) {
      bool transferred = await transferInventory(operation.itemKey, operation.amount, fromShip, toShip, operation.sourceInventoryID);
      if (!transferred) {
        if (completedOperations > 0) {
          app.showFlushbarMessage('MASS TRANSFER PARTIALLY COMPLETED ($completedOperations/${operations.length}). REOPEN SHIP CONTACT TO REVIEW THE REMAINING CONTENTS.');
        } else {
          app.showFlushbarMessage('MASS TRANSFER STOPPED BEFORE ANY TRANSFER WAS CONFIRMED. REOPEN SHIP CONTACT TO VERIFY BOTH SHIPS.');
        }
        return;
      }
      completedOperations++;
    }

    app.showFlushbarMessage('MASS TRANSFER COMPLETE');
    setState(() {});
  }

  Future buyTradeGood(String itemName, String itemKey, int price, int amt) async {
    app.showSimpleDialog('CONFIRM', 'Buy ' + itemName + ' for \$' + price.toString() + '?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        game.actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.buyShipInventoryItem(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, itemKey, amt, (result) {
            game.actionInProgress = false;

            if (result != ProtocolCodes.FAILURE && result != "0") {
              int inventoryID = int.parse(result);

              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);

              if (inv.isValid) {
                inv.count += amt;
              } else {
                inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
                inv.count = amt;
                inv.inventoryID = inventoryID;

                game.player.currentShip.inventory.add(inv);
              }

              game.player.currentShip.credits -= price;
              widget.enemyShip.hasAlienTradeGood = false;

              app.galaxyManager.alienTradeGoodPurchased(game.activeGalaxyID, game.player.currentShipID, widget.enemyShip.shipID, (_) {});

              app.showFlushbarMessage('PURCHASE SUCCESSFUL!');
            } else {
              app.showFlushbarMessage('UNABLE TO BUY ITEM');
            }

            setState(() {});
            app.clearBanner();
          });
        });

        app.showBanner('BUYING ' + itemName.toUpperCase() + '...');
      }
    }, useDialog2: true);
  }

  Future sellTradeGood(String itemName, String itemKey, int price, int amt) async {
    app.showSimpleDialog('CONFIRM', 'Sell ' + itemName + ' for \$' + price.toString() + '?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        game.actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          Inventory inv = game.player.currentShip.getInventoryItem(itemKey);

          int inventoryID = inv.inventoryID;

          app.galaxyManager.sellShipInventoryItem(game.activeGalaxyID, game.player.currentShipID, inventoryID, price, amt, (result) {
            game.actionInProgress = false;

            if (result != ProtocolCodes.FAILURE && result != "0") {
              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
              inv.count -= amt;

              if (inv.count == 0) {
                game.player.currentShip.removeInventory(inv.inventoryID);
              }

              game.player.currentShip.credits += price;

              bool newTradeAlly = false;
              String newTradeAllyMessage = '';

              if (!game.player.tradeAllies.contains(itemKey.replaceAll('tradegood', ''))) {
                newTradeAlly = true;

                newTradeAllyMessage += ' YOU ARE NOW TRADE ALLIES WITH THE ' + game.alienClasses[itemKey.replaceAll('tradegood', '')]!.alienClassName.toUpperCase() + '!';

                if (game.player.tradeAllies != '') {
                  game.player.tradeAllies += ',';
                }
                game.player.tradeAllies += itemKey.replaceAll('tradegood', '');
              }

              app.showFlushbarMessage('SALE COMPLETE!' + newTradeAllyMessage);
            } else {
              app.showFlushbarMessage('UNABLE TO SELL ITEM');
            }
            setState(() {});
            app.clearBanner();
          });
        });

        app.showBanner('SELLING ' + itemName.toUpperCase() + '...');
      }
    }, useDialog2: true);
  }

  Widget getTradeBoxWidget(AlienClass alienClass, bool buyMode) {
    int buyPrice = 10000;
    int sellPrice = 25000;

    return Container(
      width: app.portraitDisplay ? app.stageContentWidth * .22 : app.stageContentWidth * .15,
      color: Colors.black26,
      padding: app.portraitDisplay ? EdgeInsets.all(app.standardPadding * .15) : EdgeInsets.all(app.standardPadding * .5),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          SizedBox(
            height: TextStyles.MEDIUM_SMALL_FONT_SIZE * 2.4,
            child: Align(
              alignment: Alignment.topCenter,
              child: Text(alienClass.artifactName, maxLines: 2, overflow: TextOverflow.ellipsis, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM_SMALL),
            ),
          ),
          SizedBox(height: app.standardPadding * .5),
          Container(
            width: app.portraitDisplay ? app.stageContentWidth * .18 : app.stageContentWidth * .10,
            height: app.portraitDisplay ? app.stageContentWidth * .18 : app.stageContentWidth * .10,
            decoration: BoxDecoration(
              border: Border.all(color: Colors.white, width: 1.0),
            ),
            child: Image.asset('assets/images/aliens/' + alienClass.alienClassKey + '_tradegood.png', fit: BoxFit.fill),
          ),
          SizedBox(height: app.standardPadding * .5),
          Text(buyMode ? '\$' + buyPrice.toString() : '\$' + sellPrice.toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM_SMALL),
          SizedBox(height: app.standardPadding * .5),
          AppButtonWidget(
            buyMode
                ? app.portraitDisplay
                    ? 'BUY'
                    : 'BUY THIS'
                : app.portraitDisplay
                    ? 'SELL'
                    : 'SELL THIS',
            width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
            height: app.standardButtonHeight,
            disabled: buyMode ? (game.player.currentShip.credits < buyPrice) || !widget.enemyShip.hasAlienTradeGood : !game.player.currentShip.hasInventory('tradegood' + alienClass.alienClassKey),
            disabledClickMsg: buyMode ? (!widget.enemyShip.hasAlienTradeGood ? 'SHIP DOES NOT CURRENTLY HAVE THIS GOOD' : 'YOU DO NOT HAVE ENOUGH CREDITS') : 'YOU DO NOT HAVE THIS ITEM IN YOUR INVENTORY',
            clickFn: () {
              if (buyMode) {
                buyTradeGood(alienClass.artifactName, 'tradegood' + alienClass.alienClassKey, 10000, 1);
              } else {
                sellTradeGood(alienClass.artifactName, 'tradegood' + alienClass.alienClassKey, 25000, 1);
              }
            },
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    double padding = app.standardPadding * 5;

    if (attackFighters == 0) {
      if (game.player.currentShip.fighters < game.player.currentShip.shipClass.maxFightersPerAttack) {
        attackFighters = game.player.currentShip.fighters;
      } else {
        attackFighters = game.player.currentShip.shipClass.maxFightersPerAttack;
      }
    }

    int maxFighters = game.player.currentShip.fighters < game.player.currentShip.shipClass.maxFightersPerAttack ? game.player.currentShip.fighters : game.player.currentShip.shipClass.maxFightersPerAttack;

    double shipContactWidth = app.stageContentWidth * .9;
    double shipContactHeight = app.stageContentHeight * .9;

    double mainContentHeight = (app.stageContentHeight * .825) - (padding * 2) - (app.standardPadding * 2) - (TextStyles.LARGE_FONT_SIZE * 2);

    if (app.portraitDisplay) {
      mainContentHeight *= .9;
    }

    bool alienShip = widget.enemyShip.owningPlayerName.startsWith('Alien (');
    String alienSpecies = widget.enemyShip.owningPlayerName.replaceAll('Alien (', '').replaceAll(')', '').toLowerCase();
    AlienClass alienClass = alienShip ? game.alienClasses[alienSpecies]! : AlienClass();
    
    // Add logic to detect Karen
    bool isKaren = widget.enemyShip.owningPlayerName.contains('Karen');
    
    // Add logic to detect Scraps (Service Drone Theta)
    bool isScraps = widget.enemyShip.owningPlayerName.contains('Service Drone');
    bool isTom = widget.enemyShip.owningPlayerName.contains('Tinfoil Tom');
    bool isBlorp = widget.enemyShip.owningPlayerName.contains('Blorp form Alpha Centauri');

    String artifactBuyers = '';
    String artifactSellers = '';

    if (alienShip) {
      List<String> buyers = alienClass.artifactBuyers.split(',');
      for (String str in buyers) {
        if (artifactBuyers.isNotEmpty) {
          artifactBuyers += ', ';
        }
        artifactBuyers += game.alienClasses[str]!.alienClassName;
      }

      List<String> sellers = alienClass.artifactsWanted.split(',');
      for (String str in sellers) {
        if (artifactSellers.isNotEmpty) {
          artifactSellers += ', ';
        }
        artifactSellers += game.alienClasses[str]!.artifactName + ' (' + game.alienClasses[str]!.alienClassName + ')';
      }
    }

    double raiderOdds = game.player.currentShip.getRaidOdds(widget.enemyShip, raidType);

    List<Widget> buttonOptions = getButtonOptionsRow();

    return Container(
      width: shipContactWidth,
      height: shipContactHeight,
      padding: app.portraitDisplay ? EdgeInsets.fromLTRB(0, padding, 0, 0) : EdgeInsets.fromLTRB(padding * 2, padding, padding * 2, padding),
      child: Container(
        width: shipContactWidth - (padding * 4),
        height: shipContactHeight - (padding * 2),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Text('SHIP CONTACT - ' + widget.enemyShip.shipName.toUpperCase(), style: TextStyles.DISPLAY_TITLE),
            SizedBox(height: app.standardPadding * 2),
            if (transferInventoryMode)
              Expanded(
                child: Container(
                  width: app.portraitDisplay ? shipContactWidth : shipContactWidth - (padding * 2),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      getShipInventoryWidget('YOUR SHIP', game.player.currentShip),
                      Container(
                        width: (shipContactWidth * .2) - (padding * 2),
                        child: Center(
                          child: transferringInProgress ? Image.asset(transferRightInProgress ? 'assets/images/transferringright.gif' : 'assets/images/transferringleft.gif', fit: BoxFit.fitWidth) : Container(),
                        ),
                      ),
                      getShipInventoryWidget(widget.enemyShip.shipName.toUpperCase(), widget.enemyShip),
                    ],
                  ),
                ),
              ),
            if (!transferInventoryMode)
              Expanded(
                child: Container(
                  width: app.portraitDisplay ? shipContactWidth : shipContactWidth - (padding * 2),
                  child: SingleChildScrollView(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                      if (!attackResultsMode) ...[
                        Row(
                        mainAxisAlignment: MainAxisAlignment.start,
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                        if (app.portraitDisplay) SizedBox(width: padding - 1),
                        Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Container(
                              width: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                              height: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                              decoration: BoxDecoration(
                                color: Colors.black26,
                                border: Border.all(color: Colors.white54, width: 1.0),
                              ),
                              child: Image.asset(widget.enemyShip.shipClass.getImage(widget.enemyShip.originalOwnerName, false), fit: BoxFit.fill),
                            ),
                            if (app.portraitDisplay && (alienShip || isKaren) && !isScraps) SizedBox(height: 2),
                            if (app.portraitDisplay && (alienShip || isKaren) && !isScraps)
                              Container(
                                width: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                                height: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                                decoration: BoxDecoration(
                                  color: Colors.black26,
                                  border: Border.all(color: Colors.white54, width: 1.0),
                                ),
                                child: CloakDecloakPulse(
                                  enabled: isTom,
                                  child: Image.asset(
                                    isScraps
                                      ? 'assets/images/npcs/scraps.png'
                                      : isKaren 
                                        ? 'assets/images/npcs/karen.png' 
                                        : isTom
                                          ? 'assets/images/npcs/tom.png'
                                          : isBlorp
                                            ? 'assets/images/npcs/blorp.png'
                                            : 'assets/images/aliens/' + alienSpecies + '_portrait.png', 
                                    fit: BoxFit.fill
                                  ),
                                ),
                              ),
                          ],
                        ),
                        SizedBox(width: padding),
                        if (app.portraitDisplay && alienShip)
                          Container(
                            width: app.portraitDisplay ? app.stageContentWidth * .55 : app.stageContentHeight * .5,
                            height: app.portraitDisplay ? app.stageContentHeight * .125 : app.stageContentHeight * .2,
                            //margin: EdgeInsets.only(right: app.displayWidth * .05),
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.start,
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text('TRADE GOOD:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                Row(
                                  children: [
                                    Container(
                                      width: app.standardPadding * 3,
                                      height: app.standardPadding * 3,
                                      decoration: BoxDecoration(
                                        border: Border.all(color: Colors.white54, width: 1.0),
                                      ),
                                      child: Image.asset('assets/images/aliens/' + alienSpecies + '_tradegood.png', fit: BoxFit.fill),
                                    ),
                                    SizedBox(width: app.standardPadding),
                                    Text(alienClass.artifactName, style: TextStyles.DISPLAY_TEXT_SMALL),
                                  ],
                                ),
                                SizedBox(height: app.standardPadding),
                                Text('TRADE GOOD WANTED BY:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                Text(artifactBuyers, style: TextStyles.DISPLAY_TEXT_SMALL),
                                SizedBox(height: app.standardPadding),
                                Text('WANTS TRADE GOODS:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                Text(artifactSellers, softWrap: true, overflow: TextOverflow.ellipsis, style: TextStyles.DISPLAY_TEXT_SMALL),
                              ],
                            ),
                          ),
                        if (app.landscapeDisplay)
                          Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: (alienShip || isKaren || isScraps)
                                ? [
                                    Row(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                      if (!isScraps)
                                        Container(
                                          width: app.stageContentHeight * .2,
                                          height: app.stageContentHeight * .2,
                                          margin: EdgeInsets.only(right: app.standardPadding),
                                          decoration: BoxDecoration(
                                            color: Colors.black26,
                                            border: Border.all(color: Colors.white54, width: 1.0),
                                          ),
                                          child: CloakDecloakPulse(
                                            enabled: isTom,
                                            child: Image.asset(
                                              isScraps
                                                ? 'assets/images/npcs/scraps.png'
                                                : isKaren 
                                                  ? 'assets/images/npcs/karen.png' 
                                                  : isTom
                                                    ? 'assets/images/npcs/tom.png'
                                                    : 'assets/images/aliens/' + alienSpecies + '_portrait.png', 
                                              fit: BoxFit.fill
                                            ),
                                          ),
                                        ),
                                        if (alienShip)
                                        Container(
                                          width: app.stageContentHeight * .5,
                                          height: app.stageContentHeight * .2,
                                          //margin: EdgeInsets.only(right: app.displayWidth * .05),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text('TRADE GOOD:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Row(
                                                children: [
                                                  Container(
                                                    width: app.standardPadding * 3,
                                                    height: app.standardPadding * 3,
                                                    decoration: BoxDecoration(
                                                      border: Border.all(color: Colors.white54, width: 1.0),
                                                    ),
                                                    child: Image.asset('assets/images/aliens/' + alienSpecies + '_tradegood.png', fit: BoxFit.fill),
                                                  ),
                                                  SizedBox(width: app.standardPadding),
                                                  Text(alienClass.artifactName, style: TextStyles.DISPLAY_TEXT_SMALL),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding),
                                              Text('TRADE GOOD WANTED BY:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Text(artifactBuyers, style: TextStyles.DISPLAY_TEXT_SMALL),
                                              SizedBox(height: app.standardPadding),
                                              Text('WANTS TRADE GOODS:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Text(artifactSellers, style: TextStyles.DISPLAY_TEXT_SMALL),
                                            ],
                                          ),
                                        ),
                                        if (alienShip)
                                        Column(
                                          mainAxisAlignment: MainAxisAlignment.start,
                                          children: [
                                            Text('CURRENT SECTOR: ' + widget.enemyShip.currentSectorNumber.toString(), maxLines: 1, textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM_SMALL),
                                            if (widget.enemyShip.disabled) Text('SHIP IS DISABLED!', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
                                            if (widget.enemyShip.disabled)
                                              SizedBox(
                                                width: app.standardPadding * 3,
                                                height: app.standardPadding * 3,
                                                child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                                              ),
                                          ],
                                        ),
                                        if (isKaren || isScraps)
                                          Expanded(
                                            child: Column(
                                              crossAxisAlignment: CrossAxisAlignment.start,
                                              children: [
                                                Container(
                                                  child: Row(
                                                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                    children: [
                                                      Text('SHIP NAME: ' + widget.enemyShip.shipName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                    ],
                                                  ),
                                                ),
                                                Text('TYPE: ' + (isScraps ? 'REPAIR DROID' : widget.enemyShip.shipClass.name.toUpperCase()), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                SizedBox(height: app.standardPadding),
                                                Container(
                                                  child: Row(
                                                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                    children: [
                                                      Text('OWNER: ' + widget.enemyShip.owningPlayerName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                      if (widget.enemyShip.disabled) Text('SHIP IS DISABLED!', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
                                                    ],
                                                  ),
                                                ),
                                                Container(
                                                  child: Row(
                                                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                    children: [
                                                      Row(
                                                        children: [
                                                          Text('CORPORATION: ' + (widget.enemyShip.owningCorporationName.isNotEmpty ? widget.enemyShip.owningCorporationName.toUpperCase() : 'NONE'), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                          if (widget.enemyShip.hasCustomLogo && widget.enemyShip.owningCorporationID > 0)
                                                            Padding(
                                                              padding: EdgeInsets.only(left: app.standardPadding),
                                                              child: CorporationLogoWidget(
                                                                galaxyID: game.activeGalaxyID,
                                                                corporationID: widget.enemyShip.owningCorporationID,
                                                                hasCustomLogo: widget.enemyShip.hasCustomLogo,
                                                                customLogoRevision: widget.enemyShip.customLogoRevision,
                                                                size: TextStyles.MEDIUM_FONT_SIZE * 1.5,
                                                              ),
                                                            ),
                                                        ],
                                                      ),
                                                      if (widget.enemyShip.disabled)
                                                        SizedBox(
                                                          width: app.standardPadding * 3,
                                                          height: app.standardPadding * 3,
                                                          child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                                                        ),
                                                    ],
                                                  ),
                                                ),
                                              ],
                                            ),
                                          ),
                                      ],
                                    ),
                                  ]
                                : [
                                    Container(
                                      width: app.displayWidth * .8,
                                      child: Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          Text('SHIP NAME: ' + widget.enemyShip.shipName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                        ],
                                      ),
                                    ),
                                    Text('TYPE: ' + (isScraps ? 'REPAIR DROID' : widget.enemyShip.shipClass.name.toUpperCase()), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                    SizedBox(height: app.standardPadding),
                                    Container(
                                      width: app.displayWidth * .8,
                                      child: Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          Text('OWNER: ' + widget.enemyShip.owningPlayerName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                          if (widget.enemyShip.disabled) Text('SHIP IS DISABLED!', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
                                        ],
                                      ),
                                    ),
                                    Container(
                                      width: app.displayWidth * .8,
                                      child: Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          Row(
                                            children: [
                                              Text('CORPORATION: ' + (widget.enemyShip.owningCorporationName.isNotEmpty ? widget.enemyShip.owningCorporationName.toUpperCase() : 'NONE'), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                              if (widget.enemyShip.hasCustomLogo && widget.enemyShip.owningCorporationID > 0)
                                                Padding(
                                                  padding: EdgeInsets.only(left: app.standardPadding),
                                                  child: CorporationLogoWidget(
                                                    galaxyID: game.activeGalaxyID,
                                                    corporationID: widget.enemyShip.owningCorporationID,
                                                    hasCustomLogo: widget.enemyShip.hasCustomLogo,
                                                    customLogoRevision: widget.enemyShip.customLogoRevision,
                                                    size: TextStyles.MEDIUM_FONT_SIZE * 1.5,
                                                  ),
                                                ),
                                            ],
                                          ),
                                          if (widget.enemyShip.disabled)
                                            SizedBox(
                                              width: app.standardPadding * 3,
                                              height: app.standardPadding * 3,
                                              child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                                            ),
                                        ],
                                      ),
                                    ),
                                  ],
                          ),
                      ],
                    ),
                    if (app.portraitDisplay)
                      Container(
                        padding: EdgeInsets.only(left: padding - 1),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: alienShip
                              ? [
                                  Row(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      if (app.landscapeDisplay)
                                        Container(
                                          width: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                                          height: app.portraitDisplay ? app.stageContentWidth * .1 : app.stageContentHeight * .2,
                                          margin: EdgeInsets.only(right: app.standardPadding),
                                          decoration: BoxDecoration(
                                            color: Colors.black26,
                                            border: Border.all(color: Colors.white54, width: 1.0),
                                          ),
                                          child: CloakDecloakPulse(
                                            enabled: isTom,
                                            child: Image.asset(
                                              isScraps
                                                ? 'assets/images/npcs/scraps.png'
                                                : isKaren 
                                                  ? 'assets/images/npcs/karen.png' 
                                                  : isTom
                                                    ? 'assets/images/npcs/tom.png'
                                                    : 'assets/images/aliens/' + alienSpecies + '_portrait.png', 
                                              fit: BoxFit.fill
                                            ),
                                          ),
                                        ),
                                      if (app.landscapeDisplay && alienShip)
                                        Container(
                                          width: app.stageContentHeight * .5,
                                          height: app.portraitDisplay ? app.stageContentHeight * .125 : app.stageContentHeight * .2,
                                          //margin: EdgeInsets.only(right: app.displayWidth * .05),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text('TRADE GOOD:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Row(
                                                children: [
                                                  Container(
                                                    width: app.standardPadding * 3,
                                                    height: app.standardPadding * 3,
                                                    decoration: BoxDecoration(
                                                      border: Border.all(color: Colors.white54, width: 1.0),
                                                    ),
                                                    child: Image.asset('assets/images/aliens/' + alienSpecies + '_tradegood.png', fit: BoxFit.fill),
                                                  ),
                                                  SizedBox(width: app.standardPadding),
                                                  Text(alienClass.artifactName, style: TextStyles.DISPLAY_TEXT_SMALL),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding),
                                              Text('TRADE GOOD WANTED BY:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Text(artifactBuyers, style: TextStyles.DISPLAY_TEXT_SMALL),
                                              SizedBox(height: app.standardPadding),
                                              Text('WANTS TRADE GOODS:', style: TextStyles.DISPLAY_TEXT_SMALL),
                                              Text(artifactSellers, style: TextStyles.DISPLAY_TEXT_SMALL),
                                            ],
                                          ),
                                        ),
                                      if (app.landscapeDisplay && alienShip)
                                        Column(
                                          mainAxisAlignment: MainAxisAlignment.start,
                                          children: [
                                            Text('CURRENT SECTOR: ' + widget.enemyShip.currentSectorNumber.toString(), maxLines: 1, textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_MEDIUM_SMALL),
                                            if (widget.enemyShip.disabled) Text('SHIP IS DISABLED!', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
                                            if (widget.enemyShip.disabled)
                                              SizedBox(
                                                width: app.standardPadding * 3,
                                                height: app.standardPadding * 3,
                                                child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                                              ),
                                          ],
                                        ),
                                    ],
                                  ),
                                ]
                              : [
                                  Container(
                                    width: app.displayWidth * .8,
                                    child: Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        Text('SHIP NAME: ' + widget.enemyShip.shipName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                      ],
                                    ),
                                  ),
                                  Text('TYPE: ' + (isScraps ? 'REPAIR DROID' : widget.enemyShip.shipClass.name.toUpperCase()), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                  SizedBox(height: app.standardPadding),
                                  Container(
                                    width: app.displayWidth * .8,
                                    child: Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        Text('OWNER: ' + widget.enemyShip.owningPlayerName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                        if (widget.enemyShip.disabled) Text('SHIP IS DISABLED!', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
                                      ],
                                    ),
                                  ),
                                  Container(
                                    width: app.displayWidth * .8,
                                    child: Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        Row(
                                          children: [
                                            Text('CORPORATION: ' + (widget.enemyShip.owningCorporationName.isNotEmpty ? widget.enemyShip.owningCorporationName.toUpperCase() : 'NONE'), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                            if (widget.enemyShip.hasCustomLogo && widget.enemyShip.owningCorporationID > 0)
                                              Padding(
                                                padding: EdgeInsets.only(left: app.standardPadding),
                                                child: CorporationLogoWidget(
                                                  galaxyID: game.activeGalaxyID,
                                                  corporationID: widget.enemyShip.owningCorporationID,
                                                  hasCustomLogo: widget.enemyShip.hasCustomLogo,
                                                  customLogoRevision: widget.enemyShip.customLogoRevision,
                                                  size: TextStyles.MEDIUM_FONT_SIZE * 1.5,
                                                ),
                                              ),
                                          ],
                                        ),
                                        if (widget.enemyShip.disabled)
                                          SizedBox(
                                            width: app.standardPadding * 3,
                                            height: app.standardPadding * 3,
                                            child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                                          ),
                                      ],
                                    ),
                                  ),
                                ],
                        ),
                      ),
                      SizedBox(height: app.standardPadding * 2),
                    ],
                    tradeMode
                        ? Row(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              if (app.portraitDisplay) SizedBox(width: app.standardPadding * 3),
                              getTradeBoxWidget(alienClass, true),
                              SizedBox(width: app.standardPadding * 4),
                              Expanded(
                                child: SingleChildScrollView(
                                  scrollDirection: Axis.horizontal,
                                  child: Row(
                                    children: [
                                      for (String str in alienClass.artifactsWanted.split(','))
                                        Container(
                                          margin: app.portraitDisplay ? EdgeInsets.only(right: 5) : EdgeInsets.only(right: app.standardPadding * 2),
                                          child: getTradeBoxWidget(game.alienClasses[str]!, false),
                                        ),
                                    ],
                                  ),
                                ),
                              ),
                            ],
                          )
                        : attackSetupMode
                            ? Row(
                                mainAxisAlignment: MainAxisAlignment.center,
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Container(
                                    width: app.portraitDisplay ? app.stageContentWidth * .25 : app.stageContentWidth * .2,
                                    height: app.stageContentHeight * .3,
                                    color: Colors.black12,
                                    padding: app.portraitDisplay ? EdgeInsets.all(0) : EdgeInsets.all(5),
                                    child: Column(
                                      mainAxisAlignment: MainAxisAlignment.start,
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Text('YOUR SHIP:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                        SizedBox(height: app.standardPadding),
                                        Text('FIGHTERS: ' + game.player.currentShip.fighters.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('SHIELDS: ' + game.player.currentShip.shields.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('MAX FIGHTERS PER ATTACK: ' + game.player.currentShip.shipClass.maxFightersPerAttack.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('OFFENSIVE ODDS: ' + game.player.currentShip.shipClass.offensiveOdds.toString() + (game.player.currentShip.hasInventory('crewTacticalOfficer') ? ' (+0.5)' : ''), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('ESCAPE POD: ' + (game.player.currentShip.hasEscapePod ? 'YES' : 'NO'), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('TURNS PER WARP: ' + game.player.currentShip.shipClass.turnsPerWarp.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                      ],
                                    ),
                                  ),
                                  Container(
                                    width: app.portraitDisplay ? app.stageContentWidth * .25 : app.stageContentWidth * .2,
                                    height: app.stageContentHeight * .3,
                                    padding: app.portraitDisplay ? EdgeInsets.all(0) : EdgeInsets.all(5),
                                    color: Colors.black12,
                                    margin: app.portraitDisplay ? EdgeInsets.fromLTRB(2, 0, 2, 0) : EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                                    child: Column(
                                      mainAxisAlignment: MainAxisAlignment.start,
                                      children: [
                                        Row(
                                          mainAxisAlignment: MainAxisAlignment.center,
                                          children: [
                                            Text('ATTACK OPTIONS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                          ],
                                        ),
                                        SizedBox(height: app.standardPadding * 2),
                                        MouseRegion(
                                          cursor: game.player.currentShip.fighters > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                                          child: GestureDetector(
                                            onTap: () {
                                              if (game.actionInProgress) {
                                                return;
                                              }

                                              if (game.player.currentShip.fighters > 0) {
                                                game.customWidgetOverlay2 = SetNumberWithSliderWidget(
                                                  title: 'SET FIGHTERS (MAX: ' + maxFighters.toString() + ')',
                                                  width: app.stageContentWidth * .65,
                                                  height: app.stageContentHeight * .5,
                                                  sliderMin: 1,
                                                  sliderMax: maxFighters,
                                                  sliderLabel: 'FIGHTERS:',
                                                  startValue: attackFighters,
                                                  img: 'assets/images/fighters.png',
                                                  usingCustomWidgetOverlay2: true,
                                                  callbackFn: (btn, cnt, cnt2, cnt3) {
                                                    if (btn == 'DONE') {
                                                      attackFighters = cnt;
                                                      setState(() {});
                                                    }
                                                  },
                                                );
                                                game.showingCustomWidgetOverlay2 = true;
                                                app.notifier.rebuildGameScreen();
                                              } else {
                                                app.showFlushbarMessage('YOU HAVE NO FIGHTERS.');
                                              }
                                            },
                                            child: Container(
                                              child: Column(
                                                children: [
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.center,
                                                    children: [
                                                      Text('FIGHTERS: ' + attackFighters.toString() + ' ', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                      Text('(✎)', style: TextStyles.DISPLAY_TEXT_SMALL),
                                                    ],
                                                  ),
                                                  SizedBox(height: app.standardPadding),
                                                  SizedBox(
                                                    width: app.stageContentHeight * .05,
                                                    height: app.stageContentHeight * .05,
                                                    child: Image.asset('assets/images/fighters.png', fit: BoxFit.fill),
                                                  ),
                                                ],
                                              ),
                                            ),
                                          ),
                                        ),
                                        SizedBox(height: app.standardPadding * 2),
                                        Row(
                                          mainAxisAlignment: MainAxisAlignment.center,
                                          children: [
                                            Text('RAID OPTIONS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                          ],
                                        ),
                                        SizedBox(height: app.standardPadding * 2),
                                        MouseRegion(
                                          cursor: SystemMouseCursors.click,
                                          child: GestureDetector(
                                            onTap: () {
                                              if (game.actionInProgress) {
                                                return;
                                              }

                                              app.showSimpleDialog(
                                                'RAID TYPE:',
                                                'Choose how heavy the raid will be. Lighter raids have better odds of success.',
                                                ['HEAVY', 'LIGHT', 'PETTY'],
                                                (btn) {
                                                  raidType = btn.toLowerCase();
                                                  setState(() {});
                                                },
                                                topLeftImage: 'assets/images/pirateflag.png',
                                                topRightImage: 'assets/images/pirateflag.png',
                                                useDialog2: true,
                                              );
                                            },
                                            child: Container(
                                              color: Colors.transparent,
                                              child: Row(
                                                mainAxisAlignment: MainAxisAlignment.center,
                                                children: [
                                                  Text((raiderOdds * 100).round().toString() + '% (' + raidType.toUpperCase() + ') ', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                  Text('(✎)', style: TextStyles.DISPLAY_TEXT_SMALL),
                                                ],
                                              ),
                                            ),
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                  Container(
                                    width: app.portraitDisplay ? app.stageContentWidth * .25 : app.stageContentWidth * .2,
                                    height: app.stageContentHeight * .3,
                                    color: Colors.black12,
                                    padding: app.portraitDisplay ? EdgeInsets.all(0) : EdgeInsets.all(5),
                                    child: Column(
                                      mainAxisAlignment: MainAxisAlignment.start,
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Text('ENEMY SHIP:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                        SizedBox(height: app.standardPadding),
                                        Text('FIGHTERS: ' + (widget.enemyShip.scanned ? widget.enemyShip.fighters.toString() : 'UNKNOWN'), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('SHIELDS: ' + (widget.enemyShip.scanned ? widget.enemyShip.shields.toString() : 'UNKNOWN'), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('MAX FIGHTERS PER ATTACK: ' + widget.enemyShip.shipClass.maxFightersPerAttack.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('OFFENSIVE ODDS: ' + widget.enemyShip.shipClass.offensiveOdds.toString() + (widget.enemyShip.hasInventory('crewTacticalOfficer') ? ' (+0.5)' : ''), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('ESCAPE POD: ' + (widget.enemyShip.scanned ? (widget.enemyShip.hasEscapePod ? 'YES' : 'NO') : 'UNKNOWN'), style: TextStyles.DISPLAY_TEXT_SMALL),
                                        Text('TURNS PER WARP: ' + widget.enemyShip.shipClass.turnsPerWarp.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                                      ],
                                    ),
                                  ),
                                ],
                              )
                            : attackResultsMode
                                ? Row(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Container(
                                        width: app.portraitDisplay ? shipContactWidth : shipContactWidth - (padding * 2),
                                        height: mainContentHeight,
                                        color: Colors.black12,
                                        padding: EdgeInsets.all(app.standardPadding * 2),
                                        child: LayoutBuilder(
                                          builder: (context, constraints) {
                                            return SingleChildScrollView(
                                              child: SizedBox(
                                                width: constraints.maxWidth,
                                                height: app.stageContentHeight * 5,
                                                child: Column(
                                                  mainAxisAlignment: MainAxisAlignment.start,
                                                  crossAxisAlignment: CrossAxisAlignment.start,
                                                  children: [
                                                    Text(isRaid ? 'RAID RESULTS:' : 'ATTACK RESULTS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                                    if (!isRaid) ...[
                                                      SizedBox(height: app.standardPadding),
                                                      Container(
                                                        width: double.infinity,
                                                        padding: EdgeInsets.symmetric(vertical: app.standardPadding * .5, horizontal: app.standardPadding),
                                                        decoration: BoxDecoration(
                                                          color: getAttackOutcomeColor().withOpacity(.18),
                                                          border: Border.all(color: getAttackOutcomeColor(), width: 2),
                                                        ),
                                                        alignment: Alignment.center,
                                                        child: Text(
                                                          getAttackOutcomeTitle(),
                                                          textAlign: TextAlign.center,
                                                          style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: getAttackOutcomeColor(), fontWeight: FontWeight.bold),
                                                        ),
                                                      ),
                                                    ],
                                                    SizedBox(height: app.standardPadding),
                                                    for (Widget w in getAttackResultWidgets()) w,
                                                  ],
                                                ),
                                              ),
                                            );
                                          },
                                        ),
                                      ),
                                    ],
                                  )
                                : Row(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      // class stats
                                      Container(
                                        width: app.portraitDisplay ? app.stageContentWidth * .35 : app.stageContentWidth * .275,
                                        height: app.portraitDisplay ? app.stageContentHeight * .35 : app.stageContentHeight * .27,
                                        margin: app.portraitDisplay ? EdgeInsets.only(left: padding * .25) : EdgeInsets.all(0),
                                        color: Colors.black12,
                                        padding: EdgeInsets.all(5),
                                        child: Column(
                                          mainAxisAlignment: MainAxisAlignment.start,
                                          crossAxisAlignment: CrossAxisAlignment.start,
                                          children: [
                                            Text('SHIP CLASS STATS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                            Text('MAX FIGHTERS: ' + widget.enemyShip.shipClass.maxFighters.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('MAX SHIELDS: ' + widget.enemyShip.shipClass.maxShields.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('MAX FIGHTERS PER ATTACK: ' + widget.enemyShip.shipClass.maxFightersPerAttack.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('OFFENSIVE ODDS: ' + widget.enemyShip.shipClass.offensiveOdds.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            SizedBox(height: app.standardPadding),
                                            Text('PHOTON MISSILES: ' + (widget.enemyShip.shipClass.photonMissiles ? 'YES' : 'NO'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('LONG RANGE SCAN: ' + (widget.enemyShip.shipClass.longRangeScan ? 'YES' : 'NO'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('PLANET SCAN: ' + (widget.enemyShip.shipClass.planetScanner ? 'YES' : 'NO'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('WORM DRIVE: ' + (widget.enemyShip.shipClass.wormDrive ? 'YES' : 'NO'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                            Text('TURNS TO WARP: ' + widget.enemyShip.shipClass.turnsPerWarp.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                          ],
                                        ),
                                      ),
                                      if (app.landscapeDisplay) Expanded(child: Container()),
                                      if (app.portraitDisplay) SizedBox(width: padding * .5),
                                      // ship stats
                                      Container(
                                        width: app.portraitDisplay ? app.stageContentWidth * .35 : app.stageContentWidth * .4,
                                        height: app.portraitDisplay ? app.stageContentHeight * .35 : app.stageContentHeight * .27,
                                        color: Colors.black12,
                                        padding: EdgeInsets.all(5),
                                        child: SingleChildScrollView(
                                          child: Container(
                                            width: app.stageContentWidth * .4,
                                            height: app.stageContentHeight * 2,
                                            child: Row(
                                              crossAxisAlignment: CrossAxisAlignment.start,
                                              children: [
                                                Column(
                                                  mainAxisAlignment: MainAxisAlignment.start,
                                                  crossAxisAlignment: CrossAxisAlignment.start,
                                                  children: [
                                                    Text('SHIP STATS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
                                                    Text('FIGHTERS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.fighters.toString() : 'UNKNOWN'),
                                                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    Text('SHIELDS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.shields.toString() : 'UNKNOWN'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    SizedBox(height: app.standardPadding),
                                                    Text('HOLDS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.totalHolds.toString() : 'UNKNOWN'),
                                                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    Text('FUEL: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.fuelHolds.toString() : 'UNKNOWN'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    Text('ORGANICS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.organicsHolds.toString() : 'UNKNOWN'),
                                                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    Text('EQUIPMENT: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.equipmentHolds.toString() : 'UNKNOWN'),
                                                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    Text('COLONISTS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.colonistHolds.toString() : 'UNKNOWN'),
                                                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    SizedBox(height: app.standardPadding),
                                                    Text('CREDITS: ' + (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip) ? widget.enemyShip.credits.toString() : 'UNKNOWN'), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                    if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                                                    if (app.portraitDisplay)
                                                      Column(
                                                        mainAxisAlignment: MainAxisAlignment.start,
                                                        crossAxisAlignment: CrossAxisAlignment.start,
                                                        children: [
                                                          widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip)
                                                              ? (widget.enemyShip.inventory.isNotEmpty ? Container() : Text('NO INVENTORY FOUND', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL))
                                                              : Text('INVENTORY: UNKNOWN', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                          if (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip))
                                                            ...getContactInventoryRows(widget.enemyShip, app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                                                        ],
                                                      ),
                                                  ],
                                                ),
                                                if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 10),
                                                if (app.landscapeDisplay)
                                                  Column(
                                                    mainAxisAlignment: MainAxisAlignment.start,
                                                    crossAxisAlignment: CrossAxisAlignment.start,
                                                    children: [
                                                      Text('SHIP STATS:', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold, color: Colors.transparent, shadows: [])),
                                                      widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip)
                                                          ? (widget.enemyShip.inventory.isNotEmpty ? Container() : Text('NO INVENTORY FOUND', style: TextStyles.DISPLAY_TEXT_SMALL))
                                                          : Text('INVENTORY: UNKNOWN', style: TextStyles.DISPLAY_TEXT_SMALL),
                                                      if (widget.enemyShip.scanned || game.player.ownsShip(widget.enemyShip))
                                                        ...getContactInventoryRows(widget.enemyShip, TextStyles.DISPLAY_TEXT_SMALL),
                                                    ],
                                                  ),
                                              ],
                                            ),
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                    ],
                  ),
                 ),
                ),
              ),
            Container(
              width: shipContactWidth - (padding),
              padding: EdgeInsets.only(top: app.standardPadding, bottom: app.standardPadding),
              child: Align(
                alignment: Alignment.topCenter,
                child: Wrap(
                  alignment: WrapAlignment.center,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  spacing: 0.0,
                  runSpacing: 4.0,
                  children: buttonOptions,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
