import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/corporation_logo_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';
import 'package:sectorum/widgets/cloak_decloak_pulse.dart';

class ShipTileWidget extends StatelessWidget {
  late Ship ship;
  double shipSize = 0;
  bool showSectorNumber = false;
  bool showOwningPlayerName = false;
  bool showBorderAroundPilotedShip = false;
  bool showTradeRouteInfo = false;

  Function? clickFn;

  ShipTileWidget(this.ship, this.shipSize, {this.showSectorNumber = false, this.showOwningPlayerName = false, this.showBorderAroundPilotedShip = false, this.clickFn, this.showTradeRouteInfo = false});

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;

    double baseShipSize = app.displayHeight * .2;

    double finalShipSizeRatio = shipSize / baseShipSize;
    bool isTom = ship.originalOwnerName.contains('Tinfoil Tom') || ship.owningPlayerName.contains('Tinfoil Tom');

    return Container(
      decoration: showBorderAroundPilotedShip
          ? BoxDecoration(
              border: Border.all(width: 1.0, color: ship.shipID == game.player.currentShipID ? Colors.white24 : Colors.transparent),
            )
          : BoxDecoration(),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Text(ship.shipName.length > 15 ? ship.shipName.substring(0, 15).toUpperCase() : ship.shipName.toUpperCase(),
              style: TextStyles.TEXT_SMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE * finalShipSizeRatio : TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio, fontWeight: FontWeight.bold)),
          SizedBox(height: app.standardPadding * .25),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                if (clickFn != null) {
                  clickFn!();
                } else {
                  app.showCustomWidgetDialog(ShipContactWidget(ship, key: ValueKey('ship_contact_${ship.shipID}')), app.stageContentWidth * .9, app.stageContentHeight * .9);
                }
              },
              child: Container(
                width: shipSize * 1.5,
                margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Container(
                      width: shipSize,
                      height: shipSize,
                      child: CloakDecloakPulse(
                        enabled: isTom,
                        child: Stack(
                          children: [
                          Container(
                            width: shipSize,
                            height: shipSize,
                            decoration: BoxDecoration(
                              border: Border.all(width: 1.0, color: Colors.white54),
                            ),
                            child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                          ),
                          if (ship.disabled)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: 0,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Image.asset('assets/images/disabledicon.png', fit: BoxFit.fill),
                              ),
                            ),
                          if (ship.towingShipID > 0)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: 0,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.link, color: Constants.RANDOM_COLORS[ship.towingShipID % Constants.RANDOM_COLORS.length], size: TextStyles.LARGE_FONT_SIZE),
                              ),
                            ),
                          if (ship.beingTowedByShipID > 0)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: 0,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.link, color: Constants.RANDOM_COLORS[ship.shipID % Constants.RANDOM_COLORS.length], size: TextStyles.LARGE_FONT_SIZE),
                              ),
                            ),
                          if (ship.piloted)
                            Positioned(
                              left: ((shipSize * .5) - (shipSize * .4 * .5)) + 2,
                              top: shipSize * .7,
                              child: SizedBox(
                                width: shipSize * .4,
                                height: shipSize * .4,
                                child: Icon(Icons.person, color: Colors.black, size: TextStyles.MEDIUM_FONT_SIZE),
                              ),
                            ),
                          if (ship.piloted)
                            Positioned(
                              left: (shipSize * .5) - (shipSize * .4 * .5),
                              top: shipSize * .7,
                              child: Tooltip(
                                message: 'PILOTED: This vessel is currently piloted.',
                                child: GestureDetector(
                                  behavior: HitTestBehavior.opaque,
                                  onTap: () {
                                    app.showFlushbarMessage('PILOTED: This vessel is currently piloted.');
                                  },
                                  child: SizedBox(
                                    width: shipSize * .4,
                                    height: shipSize * .4,
                                    child: Icon(Icons.person, color: Colors.white, size: TextStyles.MEDIUM_FONT_SIZE),
                                  ),
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    SizedBox(height: app.standardPadding * .5),
                    if (showOwningPlayerName && ship.owningCorporationID <= 0)
                      Text(
                        ship.owningPlayerID == game.activePlayerID
                            ? '[YOUR SHIP]'
                            : ship.owningPlayerName.isNotEmpty
                                ? ship.owningPlayerName.toUpperCase()
                                : '[UNOWNED]',
                        textAlign: TextAlign.center,
                        style: TextStyles.TEXT_SMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE * finalShipSizeRatio : TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio),
                      ),
                    if (ship.owningCorporationID > 0 && showOwningPlayerName)
                      Row(
                        mainAxisSize: MainAxisSize.min,
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Text(
                            '[' + (ship.owningCorporationName.isNotEmpty ? ship.owningCorporationName.toUpperCase() : 'CORPORATE') + ']',
                            textAlign: TextAlign.center,
                            style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio : TextStyles.XXS_FONT_SIZE * finalShipSizeRatio),
                          ),
                          if (ship.hasCustomLogo && ship.owningCorporationID > 0)
                            Padding(
                              padding: EdgeInsets.only(left: app.standardPadding * .5),
                              child: CorporationLogoWidget(
                                galaxyID: game.activeGalaxyID,
                                corporationID: ship.owningCorporationID,
                                hasCustomLogo: ship.hasCustomLogo,
                                customLogoRevision: ship.customLogoRevision,
                                size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : TextStyles.XXS_FONT_SIZE) * finalShipSizeRatio * 2,
                              ),
                            ),
                        ],
                      ),
                    SizedBox(height: app.standardPadding * .5),
                    Text(
                      '(' + ship.shipClass.name.toUpperCase() + ')',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE * finalShipSizeRatio : TextStyles.XXS_FONT_SIZE * finalShipSizeRatio),
                    ),
                    if (showSectorNumber) SizedBox(height: app.standardPadding),
                    if (showSectorNumber) Text('SECTOR #' + ship.currentSectorNumber.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                    if (showTradeRouteInfo)
                      Container(
                        margin: EdgeInsets.only(top: app.standardPadding),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.center,
                          children: [
                            SizedBox(height: app.standardPadding),
                            Text(ship.tradeRouteName, textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                            SizedBox(height: app.standardPadding),
                            Text('Last Run:', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                            Text(ship.lastRouteResult.isNotEmpty ? ship.lastRouteResult : 'N/A', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                            SizedBox(height: app.standardPadding),
                            Text('Last Earnings:', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                            Text('\$' + ship.lastRouteEarnings.toString(), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
