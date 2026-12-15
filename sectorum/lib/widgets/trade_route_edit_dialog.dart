import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class TradeRouteEditDialog extends StatefulWidget {
  late Ship ship;

  String tradeRouteName = '';
  String tradeRouteGoodsAllocation = '';
  String tradeRoutePath = '';

  Function(String) callbackFn;

  TradeRouteEditDialog(this.ship, this.tradeRouteName, this.tradeRouteGoodsAllocation, this.tradeRoutePath, this.callbackFn);

  @override
  State<TradeRouteEditDialog> createState() => _TradeRouteEditDialogState();
}

class _TradeRouteEditDialogState extends State<TradeRouteEditDialog> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  TextFieldWidget routeNameTfw = TextFieldWidget();

  bool firstLoad = true;

  int number = -99999;
  int number2 = -99999;
  int number3 = -99999;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      routeNameTfw = TextFieldWidget(defaultText: widget.tradeRouteName);

      if (number == -99999) {
        number = int.parse(widget.tradeRouteGoodsAllocation.split('_')[0]);
      }

      if (number2 == -99999) {
        number2 = int.parse(widget.tradeRouteGoodsAllocation.split('_')[1]);
      }

      if (number3 == -99999) {
        number3 = int.parse(widget.tradeRouteGoodsAllocation.split('_')[2]);
      }

      firstLoad = false;
    }
  }

  Future saveTradeRoute() async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.saveTradeRoute(game.activeGalaxyID, widget.ship.shipID, routeNameTfw.text, number.toString() + '_' + number2.toString() + '_' + number3.toString(), widget.tradeRoutePath, (result) {
        game.actionInProgress = false;

        if (result == ProtocolCodes.SUCCESS) {
          widget.ship.tradeRouteName = routeNameTfw.text;
          widget.ship.tradeRouteGoodsAllocation = number.toString() + '_' + number2.toString() + '_' + number3.toString();
          widget.ship.tradeRoutePath = widget.tradeRoutePath;

          if (widget.ship.tradeRoutePath.isNotEmpty) {
            widget.ship.tradeRoutePathList.clear();
            List<String> sarr = widget.ship.tradeRoutePath.split('_');
            for (String str in sarr) {
              widget.ship.tradeRoutePathList.add(int.parse(str));
            }
          }

          if (widget.ship.lastRouteResult.isEmpty) {
            game.player.currentShip.credits -= (widget.ship.totalHolds * 50);
          }

          widget.ship.lastRouteResult = 'N/A';

          game.operationsDataOutOfDate = true;
          widget.callbackFn('SAVE');
          app.closeDialog();
        } else {
          app.showFlushbarMessage('UNABLE TO SAVE TRADE ROUTE');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SAVING TRADE ROUTE...');
  }

  Future deleteTradeRoute() async {
    app.showSimpleDialog('CONFIRM', 'Delete trade route?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        game.actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.deleteTradeRoute(game.activeGalaxyID, widget.ship.shipID, (result) {
            game.actionInProgress = false;

            if (result == ProtocolCodes.SUCCESS) {
              widget.ship.tradeRouteName = '';
              widget.ship.tradeRoutePath = '';
              widget.ship.tradeRouteGoodsAllocation = '';
              widget.ship.lastRouteEarnings = 0;
              widget.ship.lastRouteResult = '';
              widget.ship.tradeRoutePathList.clear();

              game.operationsDataOutOfDate = true;

              widget.callbackFn('DELETE');
              app.closeDialog();
            } else {
              app.showFlushbarMessage('UNABLE TO DELETE TRADE ROUTE');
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
          Text('EDIT - ' + widget.tradeRouteName, style: TextStyles.DISPLAY_TITLE),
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
                Text('ROUTE: ' + (widget.ship.tradeRoutePath.isNotEmpty ? widget.ship.tradeRoutePath.replaceAll('_', '-') : widget.tradeRoutePath).replaceAll('_', '-'), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                Text('ROUNDTRIP: ' + (((widget.tradeRoutePath.split('_').length * 2) - 2) * widget.ship.turnsNeededToWarp).toString() + ' TURNS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          ),
          Container(
            width: app.displayWidth * .7,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                (widget.ship.lastRouteResult.isEmpty) ? Text('STARTUP COST: \$' + (widget.ship.totalHolds * 50).toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM) : Text('STARTUP COST: PAID', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          ),
          SizedBox(height: app.standardPadding * 4),
          Text('ROUTE NAME:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding * 1),
          Container(width: app.displayWidth * .6, height: app.standardPadding * 3, child: routeNameTfw),
          SizedBox(height: app.standardPadding * 4),
          Text('FUEL ALLOCATION %:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Container(
                width: app.displayWidth * .9 * .1,
                height: app.displayWidth * .9 * .06,
                alignment: Alignment.centerRight,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        number = 0;
                      });
                    },
                    child: Container(
                      width: app.displayWidth * .9 * .035,
                      height: app.displayWidth * .9 * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: Colors.purple,
                        border: Border.all(width: 1.0, color: Colors.white),
                        borderRadius: BorderRadius.circular(2),
                      ),
                      child: Icon(
                        Icons.refresh,
                        color: Colors.white,
                        size: 24 * app.fontSizeRatio,
                      ),
                    ),
                  ),
                ),
              ),
              Container(
                width: app.displayWidth * .45,
                height: app.screenHeight * .06,
                child: Slider(
                  min: 0.0,
                  max: 100.0,
                  activeColor: Colors.purple,
                  inactiveColor: Colors.purple.shade100,
                  thumbColor: Colors.pink,
                  divisions: 100,
                  value: number * 1.0,
                  onChanged: (value) {
                    setState(() {
                      number = value.floor();
                    });
                  },
                ),
              ),
              Container(
                width: app.displayWidth * .9 * .075,
                height: app.displayWidth * .9 * .05,
                child: Center(
                  child: Text(number.toString() + '%', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Text('ORGANICS ALLOCATION %:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Container(
                width: app.displayWidth * .9 * .1,
                height: app.displayWidth * .9 * .06,
                alignment: Alignment.centerRight,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        number2 = 0;
                      });
                    },
                    child: Container(
                      width: app.displayWidth * .9 * .035,
                      height: app.displayWidth * .9 * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: Colors.purple,
                        border: Border.all(width: 1.0, color: Colors.white),
                        borderRadius: BorderRadius.circular(2),
                      ),
                      child: Icon(
                        Icons.refresh,
                        color: Colors.white,
                        size: 24 * app.fontSizeRatio,
                      ),
                    ),
                  ),
                ),
              ),
              Container(
                width: app.displayWidth * .45,
                height: app.screenHeight * .06,
                child: Slider(
                  min: 0.0,
                  max: 100.0,
                  activeColor: Colors.purple,
                  inactiveColor: Colors.purple.shade100,
                  thumbColor: Colors.pink,
                  divisions: 100,
                  value: number2 * 1.0,
                  onChanged: (value) {
                    setState(() {
                      number2 = value.floor();
                    });
                  },
                ),
              ),
              Container(
                width: app.displayWidth * .9 * .075,
                height: app.displayWidth * .9 * .05,
                child: Center(
                  child: Text(number2.toString() + '%', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Text('EQUIPMENT ALLOCATION %:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Container(
                width: app.displayWidth * .9 * .1,
                height: app.displayWidth * .9 * .06,
                alignment: Alignment.centerRight,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        number3 = 0;
                      });
                    },
                    child: Container(
                      width: app.displayWidth * .9 * .035,
                      height: app.displayWidth * .9 * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: Colors.purple,
                        border: Border.all(width: 1.0, color: Colors.white),
                        borderRadius: BorderRadius.circular(2),
                      ),
                      child: Icon(
                        Icons.refresh,
                        color: Colors.white,
                        size: 24 * app.fontSizeRatio,
                      ),
                    ),
                  ),
                ),
              ),
              Container(
                width: app.displayWidth * .45,
                height: app.screenHeight * .06,
                child: Slider(
                  min: 0.0,
                  max: 100.0,
                  activeColor: Colors.purple,
                  inactiveColor: Colors.purple.shade100,
                  thumbColor: Colors.pink,
                  divisions: 100,
                  value: number3 * 1.0,
                  onChanged: (value) {
                    setState(() {
                      number3 = value.floor();
                    });
                  },
                ),
              ),
              Container(
                width: app.displayWidth * .9 * .075,
                height: app.displayWidth * .9 * .05,
                child: Center(
                  child: Text(number3.toString() + '%', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                'SAVE',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                disabled: ((number + number2 + number3) > 100) || (widget.ship.lastRouteResult.isEmpty && game.player.currentShip.credits < (widget.ship.totalHolds * 50)),
                disabledClickMsg: (number + number2 + number3) > 100 ? 'ALLOCATION % MUST BE LESS THAN 100%' : 'YOU DO NOT HAVE ENOUGH CREDITS TO START THIS TRADE ROUTE',
                clickFn: saveTradeRoute,
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'RESET',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                clickFn: () {
                  number = 34;
                  number2 = 33;
                  number3 = 33;
                  setState(() {});
                },
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'DELETE',
                width: app.screenWidth * .1,
                height: app.screenWidth * .1 * .25,
                clickFn: deleteTradeRoute,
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
