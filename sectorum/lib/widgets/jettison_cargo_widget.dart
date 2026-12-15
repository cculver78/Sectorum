import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class JettisonCargoWidget extends StatefulWidget {
  @override
  State<JettisonCargoWidget> createState() => _JettisonCargoWidgetState();
}

class _JettisonCargoWidgetState extends State<JettisonCargoWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Widget getJettisonWidget(String name, String key, int invID, String img, int amount) {
    bool showBorder = key.toLowerCase().startsWith('crew') || key.contains('tradegood') || key.contains('artifact');
    if (key.toLowerCase().contains('crew')) {
      Inventory crewInventory = game.player.currentShip.getInventoryItemByID(invID);
      List<String> sarr = crewInventory.itemDetails.split('|');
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

    return Container(
      //padding: EdgeInsets.only(top: app.standardPadding),
      clipBehavior: Clip.none,
      child: Row(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Container(
            width: app.standardPadding * 12,
            height: app.standardPadding * 8,
            clipBehavior: Clip.none,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Text(name, textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
                Container(
                  width: app.standardPadding * 4,
                  height: app.standardPadding * 4,
                  decoration: BoxDecoration(
                    border: Border.all(color: showBorder ? Colors.white : Colors.transparent, width: 1.0),
                  ),
                  child: Image.asset(img, fit: BoxFit.fill),
                ),
              ],
            ),
          ),
          SizedBox(width: app.standardPadding),
          SizedBox(
            width: app.portraitDisplay ? app.standardPadding * 3 : app.standardPadding * 6,
            height: app.standardPadding * 3,
            child: Text('(' + amount.toString() + ')', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
          ),
          SizedBox(width: app.portraitDisplay ? app.standardPadding * 1 : app.standardPadding * 3),
          AppButtonWidget('ALL', width: app.standardPadding * 8, height: app.standardPadding * 3, disabled: amount == 0, clickFn: () {
            jettisonCargo(name, key, invID, amount, true);
          }),
          SizedBox(width: app.standardPadding),
          AppButtonWidget('SOME', width: app.standardPadding * 8, height: app.standardPadding * 3, disabled: amount == 0, clickFn: () {
            jettisonCargo(name, key, invID, amount, false);
          }),
        ],
      ),
    );
  }

  Future jettisonCargo(String name, String key, int invID, int maxAmount, bool allMode) async {
    Inventory inv = invID > 0 ? game.player.currentShip.getInventoryItemByID(invID) : Inventory();

    if (allMode) {
      app.showSimpleDialog('CONFIRM', 'JETTISON ' + name.toUpperCase() + ' (' + maxAmount.toString() + ')?', ['YES', 'NO'], (btn) {
        if (btn == 'YES') {
          game.jettisonCargo(key, invID, maxAmount, () {
            setState(() {});
          });
        }
      }, useDialog2: true);
    } else {
      app.showCalculatorEntryDialog('AMOUNT TO JETTISON:', '', true, 9, maxAmount, (btn, val) {
        if (btn == 'DONE') {
          int amt = int.parse(val);

          if (amt <= maxAmount) {
            game.jettisonCargo(key, invID, amt, () {
              setState(() {});
            });
          }
        }
      }, true);
    }
  }

  @override
  Widget build(BuildContext context) {
    Ship ship = game.player.currentShip;

    return Container(
      width: app.stageContentWidth * .8,
      height: app.portraitDisplay ? app.stageContentHeight * .9 : app.stageContentHeight * .8,
      padding: app.portraitDisplay ? EdgeInsets.fromLTRB(0, app.displayWidth * .1, 0, app.displayWidth * .1) : EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('JETTISON CARGO', style: TextStyles.STAGE_HEADER),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: app.stageContentWidth * .725,
            height: app.portraitDisplay ? app.stageContentHeight * .65 : app.stageContentHeight * .625,
            alignment: Alignment.topCenter,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceEvenly,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: app.portraitDisplay ? app.stageContentWidth * .725 : app.stageContentWidth * .35,
                  height: app.portraitDisplay ? app.stageContentHeight * .65 : app.stageContentHeight * .625,
                  color: Colors.black12,
                  child: SingleChildScrollView(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('GOODS/CARGO:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        SizedBox(height: app.standardPadding),
                        getJettisonWidget('Fuel', 'fuel', 0, 'assets/images/fuel.png', ship.fuelHolds),
                        getJettisonWidget('Organics', 'organics', 0, 'assets/images/organics.png', ship.organicsHolds),
                        getJettisonWidget('Equipment', 'equipment', 0, 'assets/images/equipment.png', ship.equipmentHolds),
                        getJettisonWidget('Shields', 'shields', 0, 'assets/images/shield.png', ship.shields),
                        getJettisonWidget('Fighters', 'fighters', 0, 'assets/images/fighters.png', ship.fighters),
                        getJettisonWidget('Colonists', 'colonists', 0, 'assets/images/colonist.png', ship.colonistHolds),
                        Container(
                          width: app.stageContentWidth * .30,
                          margin: EdgeInsets.only(left: app.standardPadding * 6),
                          alignment: Alignment.topLeft,
                          child: Text('(JETTISONING COLONISTS HURTS ALIGNMENT!!!!)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.red) : TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.red)),
                        ),
                        if (app.portraitDisplay) SizedBox(height: app.standardPadding * 3),
                        if (app.portraitDisplay) Text('SHIP INVENTORY:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                        if (app.portraitDisplay)
                          for (Inventory inv in ship.inventory)
                            if (inv.mixedCaseFormattedName != 'Escape Pod') // Replace 'escapePod' with the actual key or name used for the escape pod
                              getJettisonWidget(inv.mixedCaseFormattedName, inv.itemKey, inv.inventoryID, inv.image, inv.count),
                      ],
                    ),
                  ),
                ),
                if (app.landscapeDisplay)
                  Container(
                    width: app.stageContentWidth * .35,
                    height: app.stageContentHeight * .625,
                    color: Colors.black12,
                    child: SingleChildScrollView(
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.start,
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text('SHIP INVENTORY:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                          SizedBox(height: app.standardPadding),
                          for (Inventory inv in ship.inventory)
                            if (inv.mixedCaseFormattedName != 'Escape Pod') // Replace 'escapePod' with the actual key or name used for the escape pod
                              getJettisonWidget(inv.mixedCaseFormattedName, inv.itemKey, inv.inventoryID, inv.image, inv.count),
                        ],
                      ),
                    ),
                  ),
              ],
            ),
          ),
          SizedBox(height: app.portraitDisplay ? app.standardPadding * 2 : app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (game.activeCasinoGame.isNotEmpty) SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CEASE JETTISON OPERATIONS',
                width: app.wideButtonWidth,
                height: app.wideButtonHeight,
                clickFn: () {
                  app.closeDialog();
                  app.notifier.rebuildAll();
                },
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
        ],
      ),
    );
  }
}
