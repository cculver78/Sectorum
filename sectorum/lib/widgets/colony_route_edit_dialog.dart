import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class ColonyRouteEditDialog extends StatefulWidget {
  late Ship ship;

  String colonyRouteName = '';
  String colonyRoutePath = '';
  int colonyRoutePlanetID = 0;
  List<Planet> eligiblePlanets = [];

  Function(String) callbackFn;

  ColonyRouteEditDialog(this.ship, this.colonyRouteName, this.colonyRoutePath, this.colonyRoutePlanetID, this.eligiblePlanets, this.callbackFn);

  @override
  State<ColonyRouteEditDialog> createState() => _ColonyRouteEditDialogState();
}

class _ColonyRouteEditDialogState extends State<ColonyRouteEditDialog> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  TextFieldWidget routeNameTfw = TextFieldWidget();

  bool firstLoad = true;
  int selectedPlanetID = 0;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      routeNameTfw = TextFieldWidget(defaultText: widget.colonyRouteName);
      selectedPlanetID = widget.colonyRoutePlanetID;

      if (selectedPlanetID == 0 && widget.eligiblePlanets.isNotEmpty) {
        selectedPlanetID = widget.eligiblePlanets.first.planetID;
      }

      firstLoad = false;
    }
  }

  Future saveColonyRoute() async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.saveColonyRoute(game.activeGalaxyID, widget.ship.shipID, routeNameTfw.text, widget.colonyRoutePath, selectedPlanetID, (result) {
        game.actionInProgress = false;

        if (result == ProtocolCodes.SUCCESS) {
          widget.ship.colonyRouteName = routeNameTfw.text;
          widget.ship.colonyRoutePath = widget.colonyRoutePath;
          widget.ship.colonyRoutePlanetID = selectedPlanetID;

          if (widget.ship.colonyRoutePath.isNotEmpty) {
            widget.ship.colonyRoutePathList.clear();
            List<String> sarr = widget.ship.colonyRoutePath.split('_');
            for (String str in sarr) {
              widget.ship.colonyRoutePathList.add(int.parse(str));
            }
          }

          if (widget.ship.lastColonyRouteResult.isEmpty) {
            game.player.currentShip.credits -= (widget.ship.totalHolds * 50);
          }

          widget.ship.lastColonyRouteResult = 'N/A';

          game.operationsDataOutOfDate = true;
          widget.callbackFn('SAVE');
          app.closeDialog();
        } else {
          app.showFlushbarMessage('UNABLE TO SAVE COLONY ROUTE');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SAVING COLONY ROUTE...');
  }

  Future deleteColonyRoute() async {
    app.showSimpleDialog('CONFIRM', 'Delete colony route?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        game.actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.deleteColonyRoute(game.activeGalaxyID, widget.ship.shipID, (result) {
            game.actionInProgress = false;

            if (result == ProtocolCodes.SUCCESS) {
              widget.ship.colonyRouteName = '';
              widget.ship.colonyRoutePath = '';
              widget.ship.colonyRoutePlanetID = 0;
              widget.ship.lastColonyRouteColonists = 0;
              widget.ship.lastColonyRouteResult = '';
              widget.ship.colonyRoutePathList.clear();

              game.operationsDataOutOfDate = true;

              widget.callbackFn('DELETE');
              app.closeDialog();
            } else {
              app.showFlushbarMessage('UNABLE TO DELETE COLONY ROUTE');
            }

            app.clearBanner();
          });
        });

        app.showBanner('DELETING ROUTE...');
      }
    }, useDialog2: true);
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.displayWidth * .9,
      height: app.screenHeight * .9,
      padding: EdgeInsets.all(app.standardPadding * 5),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Text('EDIT - ' + widget.colonyRouteName, style: TextStyles.DISPLAY_TITLE),
          SizedBox(height: app.standardPadding * 1),
          Container(
            width: app.displayWidth * .7,
            height: app.standardPadding * 6,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              children: [
                Container(
                  width: app.standardPadding * 6,
                  height: app.standardPadding * 6,
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset(widget.ship.shipClass.getImage(widget.ship.originalOwnerName, false), fit: BoxFit.fill),
                ),
                SizedBox(width: app.standardPadding * 2),
                Text(widget.ship.shipName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                SizedBox(width: app.standardPadding * 2),
                Text('(' + widget.ship.shipClass.name.toUpperCase() + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                Expanded(child: SizedBox()),
                Text(widget.ship.totalHolds.toString() + ' HOLDS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          ),
          SizedBox(height: app.standardPadding * 1),
          Container(
            width: app.displayWidth * .7,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text('ROUTE: ' + (widget.ship.colonyRoutePath.isNotEmpty ? widget.ship.colonyRoutePath.replaceAll('_', '-') : widget.colonyRoutePath).replaceAll('_', '-'), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                Text('ROUNDTRIP: ' + (((widget.colonyRoutePath.split('_').length * 2) - 2) * widget.ship.turnsNeededToWarp).toString() + ' TURNS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          ),
          Container(
            width: app.displayWidth * .7,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                (widget.ship.lastColonyRouteResult.isEmpty) ? Text('STARTUP COST: \$' + (widget.ship.totalHolds * 50).toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM) : Text('STARTUP COST: PAID', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          ),
          SizedBox(height: app.standardPadding * 4),
          Text('ROUTE NAME:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding * 1),
          Container(width: app.displayWidth * .6, height: app.standardPadding * 3, child: routeNameTfw),
          SizedBox(height: app.standardPadding * 4),
          Text('TARGET PLANET:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding * 1),
          if (widget.eligiblePlanets.isNotEmpty)
            Container(
              width: app.displayWidth * .6,
              child: Column(
                children: [
                  for (Planet planet in widget.eligiblePlanets)
                    MouseRegion(
                      cursor: SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          setState(() {
                            selectedPlanetID = planet.planetID;
                          });
                        },
                        child: Container(
                          margin: EdgeInsets.only(bottom: app.standardPadding),
                          padding: EdgeInsets.all(app.standardPadding),
                          decoration: BoxDecoration(
                            color: selectedPlanetID == planet.planetID ? Colors.green.shade900 : Colors.black54,
                            border: Border.all(width: 1.0, color: selectedPlanetID == planet.planetID ? Colors.greenAccent : Colors.white54),
                            borderRadius: BorderRadius.circular(4),
                          ),
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                            children: [
                              Text(planet.planetName.toUpperCase() + ' (CLASS ' + planet.planetClassKey.toUpperCase() + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                              Text('SECTOR ' + planet.sectorNumber.toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                            ],
                          ),
                        ),
                      ),
                    ),
                ],
              ),
            ),
          if (widget.eligiblePlanets.isEmpty)
            Text('NO ELIGIBLE PLANETS IN DESTINATION SECTOR', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          Expanded(child: SizedBox()),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                'SAVE',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                disabled: selectedPlanetID == 0 || (widget.ship.lastColonyRouteResult.isEmpty && game.player.currentShip.credits < (widget.ship.totalHolds * 50)),
                disabledClickMsg: selectedPlanetID == 0 ? 'SELECT A TARGET PLANET' : 'YOU DO NOT HAVE ENOUGH CREDITS TO START THIS COLONY ROUTE',
                clickFn: saveColonyRoute,
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'DELETE',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                clickFn: deleteColonyRoute,
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CLOSE',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                clickFn: () {
                  widget.callbackFn('CLOSE');
                  app.closeDialog();
                },
              ),
            ],
          ),
        ],
      ),
    );
  }
}
