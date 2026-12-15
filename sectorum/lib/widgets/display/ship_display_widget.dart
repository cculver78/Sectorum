import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ShipDisplayWidget extends StatefulWidget {
  @override
  State<ShipDisplayWidget> createState() => _ShipDisplayWidgetState();
}

class _ShipDisplayWidgetState extends State<ShipDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
    }
  }

  Widget getPropertyRow(String label, String value, bool leftCol) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: app.displayWidth * (leftCol ? .15 : .2) * (app.portraitDisplay ? 1.25 : 1),
          alignment: Alignment.centerLeft,
          child: Text(
            label,
            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
          ),
        ),
        Container(
          width: app.displayWidth * .15 * (app.portraitDisplay ? .8 : 1),
          alignment: Alignment.centerLeft,
          child: Text(
            value,
            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
          ),
        ),
      ],
    );
  }

  List<Widget> getInventoryRows() {
    List<Widget> widgets = [];

    Ship ship = game.player.currentShip;
    List<String> itemsSeen = [];

    // Create a list to hold item data temporarily
    List<Map<String, String>> tempItems = [];

    for (Inventory inv in ship.inventory) {
      String itemKey = inv.itemKey;

      if (!itemsSeen.contains(itemKey)) {
        itemsSeen.add(itemKey);

        String name = inv.formattedName;

        if (name.startsWith('TRADEGOOD')) {
          name = name.replaceAll('TRADEGOOD', '');

          if (app.game.alienClasses.containsKey(name.toLowerCase())) {
            AlienClass alienClass = app.game.alienClasses[name.toLowerCase()]!;
            name = alienClass.artifactName + ' (' + alienClass.alienClassName + ')';
          }
        }

        String count = ship.getInventoryCount(inv.itemKey).toString();

        // Check for special items to display "EQUIPPED" instead of "1"
        if (['GRAVITY SCANNER', 'PLANET SCANNER', 'WORM DRIVE', 'SHIP SCANNER', 'SPECTROGRAPHIC SCANNER', 'QUANTUM TUNNELER'].contains(name)) {
          count = 'EQUIPPED';
        }

        // Add item data to the temporary list
        tempItems.add({'name': name, 'count': count});
      }
    }

    // Sort the items alphabetically by name but keep "EQUIPPED" items first
    tempItems.sort((a, b) {
      if (a['count'] == 'EQUIPPED' && b['count'] != 'EQUIPPED') return -1;
      if (a['count'] != 'EQUIPPED' && b['count'] == 'EQUIPPED') return 1;
      return a['name']!.compareTo(b['name']!);
    });

    // Create widgets based on the sorted list
    for (var item in tempItems) {
      String name = item['name']!;

      if (name.toUpperCase() == 'UNION VOUCHER') {
        widgets.add(
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Container(
                width: app.displayWidth * 0.2 * (app.portraitDisplay ? 1.25 : 1),
                alignment: Alignment.centerLeft,
                child: Text(
                  'UNION VOUCHER:',
                  style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                ),
              ),
              Container(
                width: app.displayWidth * .15 * (app.portraitDisplay ? .8 : 1),
                alignment: Alignment.centerLeft,
                child: AppButtonWidget(
                  'REDEEM',
                  width: app.displayWidth * 0.12 * (app.portraitDisplay ? 0.8 : 1),
                  height: app.portraitDisplay ? 24.0 : 20.0,
                  margin: const EdgeInsets.all(0),
                  disabled: game.actionInProgress,
                  clickFn: () {
                    redeemUnionVoucher();
                  },
                ),
              ),
            ],
          )
        );
      } else {
        widgets.add(getPropertyRow(name.toUpperCase() + ':', item['count']!, false));
      }
    }

    return widgets;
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

  void viewSpecs() {
    game.showShipPreview(game.player.currentShip.shipClass);
  }

  Future redeemUnionVoucher() async {
    game.actionInProgress = true;
    app.showBanner('REDEEMING UNION VOUCHER...');

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.redeemUnionVoucher(game.activeGalaxyID, (result) async {
        game.actionInProgress = false;
        app.clearBanner();

        if (result.startsWith('SUCCESS_')) {
          String msg = result.replaceFirst('SUCCESS_', '');
          app.showSimpleDialog('SUCCESS', msg, ['OK'], (_) {});

          game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
          app.notifier.rebuildAll();
          setState(() {});
        } else if (result == 'TOOSOON') {
          app.showSimpleDialog(
            'TOO SOON',
            'You cannot redeem this voucher yet! Come back tomorrow (Day 2 of your registration) to claim your shift completed bonus.',
            ['OK'],
            (_) {}
          );
        } else if (result == 'NOVOUCHER') {
          app.showFlushbarMessage('NO UNION VOUCHER FOUND IN INVENTORY.');
        } else if (result == 'NOSHIP') {
          app.showFlushbarMessage('YOU MUST BE PILOTING A SHIP TO REDEEM A VOUCHER.');
        } else {
          app.showFlushbarMessage('UNABLE TO REDEEM VOUCHER: ' + result);
        }
      });
    });
  }


  @override
  Widget build(BuildContext context) {
    Ship ship = game.player.currentShip;

    DateFormat df = DateFormat('MMMM dd, yyyy hh:mm a');

    return Container(
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('SHIP: ${ship.shipName.toUpperCase()}', style: TextStyles.STAGE_HEADER),
              SizedBox(width: app.standardPadding),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    app.showSimpleDialog(
                        'RE-NAMING SHIPS', 'RENAMING A SHIP CAN ONLY BE DONE AT A STARDOCK, BY PURCHASING THE RE-REGISTER SHIP ITEM AT THE STORE. YOUR FIRST RE-REGISTRATION IS FREE. AFTER THAT, IT COSTS \$' + game.galaxy.getStringProperty('itemReregisterShip') + '.', ['OK'], (_) {});
                  },
                  child: const Icon(Icons.edit, color: Colors.white, size: 24),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: app.displayWidth * .9,
            height: app.portraitDisplay ? app.displayHeight * .8 : app.displayHeight * .675,
            child: SingleChildScrollView(
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    width: app.displayWidth * .35,
                    child: Column(
                      children: [
                        //getPropertyRow('DATE BUILT:', df.format(ship.createdDate).toUpperCase(), true),
                        getPropertyRow('SHIP TYPE:', ship.shipClass.name.toUpperCase(), true),
                        //getPropertyRow('SHIP MAKE:', 'UNKNOWN', true),
                        getPropertyRow('SECTOR:', ship.currentSectorNumber.toString(), true),
                        SizedBox(height: app.standardPadding),
                        getPropertyRow('SHIELDS:', ship.shields.toString(), true),
                        getPropertyRow('FIGHTERS:', ship.fighters.toString(), true),
                        SizedBox(height: app.standardPadding),
                        getPropertyRow('FUEL:', ship.fuelHolds.toString(), true),
                        getPropertyRow('ORGANICS:', ship.organicsHolds.toString(), true),
                        getPropertyRow('EQUIPMENT:', ship.equipmentHolds.toString(), true),
                        getPropertyRow('COLONISTS:', ship.colonistHolds.toString(), true),
                        getPropertyRow('EMPTY HOLDS:', ship.emptyHolds.toString(), true),
                        getPropertyRow('TOTAL HOLDS:', ship.totalHolds.toString(), true),
                      ],
                    ),
                  ),
                  //SizedBox(width: app.displayWidth * .04),
                  Container(
                    width: app.displayWidth * .35,
                    child: Column(
                      children: [
                        for (Widget w in getInventoryRows()) w,
                      ],
                    ),
                  ),
                  //SizedBox(width: app.displayWidth * .04),
                  Container(
                    width: app.displayWidth * .2,
                    height: app.displayWidth * .2,
                    decoration: BoxDecoration(
                      border: Border.all(width: 1.0, color: Colors.white54),
                    ),
                    child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                  ),
                ],
              ),
            ),
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                'SHIP SPECS',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: viewSpecs,
              ),
              SizedBox(width: app.standardPadding),
              if (ship.password.isNotEmpty)
                AppButtonWidget(
                  'CLEAR PASSWORD',
                  width: app.standardButtonWidth,
                  height: app.standardButtonHeight,
                  clickFn: clearPassword,
                ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                ship.password.isNotEmpty ? 'PASSWORD: SET 🔑' : 'PASSWORD: NOT SET',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: setPassword,
              ),
            ],
          ),
        ],
      ),
    );
  }
}
