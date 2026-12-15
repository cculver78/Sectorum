import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/string_util.dart';

class StatusMfdWidget extends StatefulWidget {
  @override
  State<StatusMfdWidget> createState() => _StatusMfdWidgetState();
}

class _StatusMfdWidgetState extends State<StatusMfdWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  String getNameForKey(String key) {
    if (key.contains('DAMAGED')) {
      key = key.replaceAll('DAMAGED', '');
    }
    return key.isNotEmpty ? StringUtil.formatVariableNameForDisplay(key.startsWith('item') ? key.substring(4) : key) : '';
  }

  int getInventoryCountForKey(String key) {
    int cnt = 0;
    bool damaged = key.contains('DAMAGED');
    if (damaged) {
      key = key.replaceAll('DAMAGED', '');
    }
    cnt = damaged ? game.player.currentShip.getInventoryCount(key, true, true) : game.player.currentShip.getInventoryCount(key);
    return cnt;
  }

  String toTitleCase(String text) {
    if (text.isEmpty) {
      return '';
    }

    if (text.contains('(')) {
      return text;
    }

    return text.split(' ').map((word) {
      final String lowerCase = word.toLowerCase();
      return lowerCase.replaceRange(0, 1, lowerCase[0].toUpperCase());
    }).join(' ');
  }

  String getInventoryGroup(String itemKey) {
    final key = itemKey.toLowerCase();
    if (key.startsWith('item')) return 'HARDWARE';
    if (key.startsWith('crew')) return 'CREW ROSTER';
    if (key.startsWith('artifact')) return 'ARTIFACTS';
    if (key.startsWith('tradegood')) return 'TRADE GOODS';
    return 'MISCELLANEOUS CARGO';
  }

  Widget buildInventoryGroupHeader(String title) {
    return Padding(
      padding: EdgeInsets.only(top: app.standardPadding * .5),
      child: Text(
        title,
        style: TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.cyanAccent),
      ),
    );
  }

  Widget buildRow(String title, dynamic value, [Color? color]) {
    color ??= Colors.greenAccent;

    double width = app.mfd3Width * 0.36; //default width value if pages arent set manually
    if (game.mfd3Page == 1) {
      width = app.mfd3Width * 0.36;
    } else if (game.mfd3Page == 2) {
      width = app.mfd3Width * 0.33;
    } else if (game.mfd3Page == 3) {
      width = app.mfd3Width * 0.48;
    }

    if (app.portraitDisplay) {
      width *= 2.5;
    }

    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: width,
          child: Text(
            title,
            style: app.portraitDisplay ? TextStyles.MFD_TEXT_MEDIUM.copyWith(color: Colors.purpleAccent) : TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.purpleAccent),
            textAlign: TextAlign.left,
          ),
        ),
        Text(
          ': ',
          style: app.portraitDisplay ? TextStyles.MFD_TEXT_MEDIUM.copyWith(color: Colors.greenAccent) : TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.greenAccent),
        ),
        Expanded(
          child: Text(
            value.toString(),
            style: app.portraitDisplay ? TextStyles.MFD_TEXT_MEDIUM.copyWith(color: color) : TextStyles.MFD_TEXT_SMALL.copyWith(color: color),
            textAlign: TextAlign.left,
          ),
        ),
      ],
    );
  }

  Future setPassword() async {
    app.showTextEntryDialog('SET SHIP PASSWORD:', '', true, (btn, val) {
      if (btn == 'DONE') {
        if (val.trim().isNotEmpty) {
          if (Settings.logAccountCreation) {
            print('SET SHIP PASSWORD:');
            print('PW: ' + val);
            print('SEED: ' + game.player.playerID.toString());
          }

          val = Encryption.hashString(val.trim(), game.player.playerID.toString());

          if (Settings.logAccountCreation) {
            print('PW HASHED: ' + val);
          }

          game.actionInProgress = true;

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.setShipPassword(game.activeGalaxyID, game.player.currentShipID, val, (result) {
              game.actionInProgress = false;
              if (result == '1') {
                game.player.currentShip.password = 'LOCKED';
                app.showFlushbarMessage('PASSWORD SET!');
              } else {
                app.showFlushbarMessage('UNABLE TO SET PASSWORD');
              }

              app.clearBanner();
            });
          });

          app.showBanner('SETTING PASSWORD FOR SHIP...');
        }
      }
    }, maxLength: 10, useDialog2: false, passwordMode: false);
  }

  Future clearPassword() async {
    app.showSimpleDialog('CONFIRM', 'CLEAR SHIP PASSWORD?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        game.actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.setShipPassword(game.activeGalaxyID, game.player.currentShipID, 'CLEAR', (result) {
            game.actionInProgress = false;

            if (result == '1') {
              game.player.currentShip.password = '';
              app.showFlushbarMessage('PASSWORD CLEARED!');
            } else {
              app.showFlushbarMessage('UNABLE TO CLEAR PASSWORD');
            }

            app.clearBanner();
          });
        });

        app.showBanner('CLEARING SHIP PASSWORD...');
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    Player player = game.player;
    Ship ship = game.player.currentShip;
    ShipClass shipClass = ship.shipClass;

    List<Widget> childrenWidgets = [];

    String headerText = (game.mfd3Page == 1)
        ? 'QUICK INFO'
        : (game.mfd3Page == 2)
            ? 'SHIP DATA'
            : 'SHIP INVENTORY';

    childrenWidgets.add(
      Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(headerText, style: app.portraitDisplay ? TextStyles.MFD_TEXT_LARGE : TextStyles.MFD_TEXT_MEDIUM),
          Padding(
            // Keep the lock clear of the automatic scrollbar on the right edge.
            padding: EdgeInsets.only(right: app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  if (ship.password.isEmpty) {
                    setPassword();
                  } else {
                    clearPassword();
                  }
                },
                child: Icon(ship.password.isNotEmpty ? Icons.lock_outline_rounded : Icons.lock_open_rounded, color: ship.password.isNotEmpty ? Colors.green : Colors.red, size: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
              ),
            ),
          ),
        ],
      ),
    );

    childrenWidgets.add(SizedBox(height: 10)); // You can adjust the height as needed
    int reduction = ship.turnsPerWarpReduction;

    if (game.mfd3Page == 1) {
      childrenWidgets.addAll([
        buildRow('Stardock', game.stardockSectorNumber == 0 ? 'Undiscovered' : 'Sector ${game.stardockSectorNumber}'),
        buildRow('Trader Name', player.playerName),
        buildRow('Rank', '${player.playerLevel.title} (${player.isEvil ? 'Evil' : (player.isGood ? 'Good' : 'Neutral')})', player.isEvil ? Colors.red : (player.isGood ? Colors.blue : Colors.grey)),
        if (player.commissioned) buildRow('Commissioned', 'YES', Colors.blue),
        buildRow('Level', player.playerLevel.level),
        buildRow('Alignment', player.alignment, player.isEvil ? Colors.red : (player.isGood ? Colors.blue : Colors.grey)),
        buildRow('Corporation', player.corporationID == 0 ? 'None' : player.corporationName),
        buildRow('Current Exp', player.experience),
        buildRow('Next Level In', (player.nextPlayerLevel.experience - player.experience)),
        buildRow('Turns Remaining', player.turnsLeft),
        buildRow('Credits', player.currentShip.credits),
        buildRow('Bank', player.bankCredits),
        if (game.player.outstandingLoanBalance > 0) buildRow('Loans', '\$' + game.player.outstandingLoanBalance.toString() + (game.player.outstandingLoanBalance > 0 ? ' (' + game.player.loanDaysOutstanding.toString() + 'D' + (game.player.loanDaysOutstanding >= 3 ? '!' : '') + ')' : '')),
      ]);
    } else if (game.mfd3Page == 2) {
      childrenWidgets.addAll([
        buildRow('Name', ship.shipName),
        buildRow('Class', shipClass.name),
        buildRow('Turns Per Warp', (shipClass.turnsPerWarp - reduction).toString() + (ship.towingShipID > 0 ? ' (' + (ship.turnsPerWarpWithTow - reduction).toString() + ')' : ''), ship.towingShipID > 0 ? Colors.red : null),
        buildRow('Shields', ship.shields.toString() + ' / ' + shipClass.maxShields.toString()),
        buildRow('Fighters', ship.fighters.toString() + ' / ' + shipClass.maxFighters.toString()),
        buildRow('Total Holds', ship.totalHolds.toString() + ' / ' + shipClass.maxHolds.toString()),
        buildRow('Empty Holds', ship.emptyHolds),
        buildRow('Fuel Holds', ship.fuelHolds),
        buildRow('Organic Holds', ship.organicsHolds),
        buildRow('Equipment Holds', ship.equipmentHolds),
        buildRow('Colonist Holds', ship.colonistHolds),
        if (ship.towingShipID > 0) buildRow('Towing Ship', game.getCurrentSectorShip(ship.towingShipID).shipName),
        if (ship.beingTowedByShipID > 0) buildRow('Towed By Ship', game.getCurrentSectorShip(ship.beingTowedByShipID).shipName),
      ]);
    } else if (game.mfd3Page == 3) {
      Ship ship = game.player.currentShip;
      Map<String, String> itemsMap = {};
      Map<String, String> itemKeysMap = {};
      Map<String, String> itemGroupsMap = {};

      for (Inventory inv in ship.inventory) {
        String itemKey = inv.itemKey;
        String mapKey = itemKey.toLowerCase().startsWith('crew') ? inv.inventoryID.toString() : itemKey;

        if (!itemsMap.containsKey(mapKey)) {
          itemKeysMap[mapKey] = itemKey;
          itemGroupsMap[mapKey] = getInventoryGroup(itemKey);
          if (itemKey.startsWith('tradegood')) {
            if (game.alienClasses.containsKey(itemKey.replaceAll('tradegood', '').toLowerCase())) {
              AlienClass alienClass = game.alienClasses[itemKey.replaceAll('tradegood', '').toLowerCase()]!;

              String name = alienClass.artifactName + ' (' + alienClass.alienClassName + ')';
              itemsMap[mapKey] = name;
            }
          } else {
            String name = inv.mixedCaseFormattedName;

            if (itemKey.toLowerCase().startsWith('crew')) {
              // we are going to append the crew member's last name
              String crewName = inv.itemDetails.split('|').first;

              name += ' (' + StringUtil.capitalizeFirstCharacter(crewName.split(' ').last) + ')';
            }

            itemsMap[mapKey] = name;
          }
        }
      }

      const groupOrder = ['HARDWARE', 'CREW ROSTER', 'ARTIFACTS', 'TRADE GOODS', 'MISCELLANEOUS CARGO'];
      var sortedKeys = itemsMap.keys.toList(growable: false)..sort((k1, k2) {
        final groupComparison = groupOrder.indexOf(itemGroupsMap[k1]!).compareTo(groupOrder.indexOf(itemGroupsMap[k2]!));
        if (groupComparison != 0) return groupComparison;
        final nameComparison = itemsMap[k1]!.toLowerCase().compareTo(itemsMap[k2]!.toLowerCase());
        return nameComparison != 0 ? nameComparison : k1.compareTo(k2);
      });

      String? currentGroup;
      sortedKeys.forEach((k) {
        String itemKey = itemKeysMap[k]!;
        final group = itemGroupsMap[k]!;
        if (group != currentGroup) {
          currentGroup = group;
          childrenWidgets.add(buildInventoryGroupHeader(group));
        }
        int invMax = ship.shipClass.getInventoryItemMax(itemKey);
        int invCount;
        if (itemKey.toLowerCase().startsWith('crew')) {
          invCount = ship.getInventoryItemByID(int.parse(k)).count;
        } else {
          invCount = ship.getInventoryCount(itemKey);
        }

        childrenWidgets.add(buildRow(toTitleCase(itemsMap[k]!), (invMax == 1 && invCount > invMax ? invMax.toString() : invCount.toString()) + (invMax > 0 ? (' / ' + invMax.toString()) : '')));
      });
    }

    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          game.mfd3Page++;
          if (game.mfd3Page > 3) {
            game.mfd3Page = 1;
          }
          setState(() {});
        },
        child: Stack(
          children: [
            // Existing container
            Container(
              width: app.portraitDisplay ? app.mfd1Width : app.mfd3Width,
              height: app.portraitDisplay ? app.mfd1Height : app.mfd3Height,
              padding: EdgeInsets.all(app.mfd3Width * .025),
              decoration: BoxDecoration(
                color: Color.fromARGB(255, 15, 14, 14),
                border: Border.all(width: 1.0, color: Colors.blue),
              ),
              child: SingleChildScrollView(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: childrenWidgets,
                ),
              ),
            ),
            // Page indicator
            Positioned(
              bottom: 8,
              right: 8,
              child: Text('Page ${game.mfd3Page} / 3', style: TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.white)),
            ),
          ],
        ),
      ),
    );
  }
}
