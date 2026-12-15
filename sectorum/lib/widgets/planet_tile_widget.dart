import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';
import 'package:sectorum/widgets/display/planet_display_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';

class PlanetTileWidget extends StatelessWidget {
  late Planet planet;
  double planetSize = 0;
  bool showSectorNumber = false;
  bool showOwningPlayerName = false;

  PlanetTileWidget(this.planet, this.planetSize, {this.showSectorNumber = false, this.showOwningPlayerName = false});

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;

    return Container(
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          SizedBox(height: app.standardPadding * .25),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () async {
                if (game.sectorOverride.sectorNumber == planet.sectorNumber) {
                  game.display = 'planet';
                  game.displayArgs['planetid'] = planet.planetID;
                  game.displayArgs['usesectoroverride'] = true;
                  app.notifier.rebuildAll();
                } else {
                  game.actionInProgress = true;

                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () async {
                    game.displayArgs.clear();
                    game.display = 'planet';
                    game.displayArgs['planetid'] = planet.planetID;
                    game.displayArgs['usesectoroverride'] = true;
                    game.displayArgs['planet'] = planet;
                    game.displayArgs['managingplanet'] = true;
                    game.displayArgs['sectoroverride'] = await app.galaxyManager.getSector(game.activeGalaxyID, planet.sectorNumber);
                    game.displayArgs['sectorshipsoverride'] = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, planet.sectorNumber, true, true, true);

                    game.actionInProgress = false;
                    app.clearBanner();
                  });

                  app.showBanner('LOADING PLANET DATA...');

                  app.notifier.rebuildAll();
                }
              },
              child: Container(
                clipBehavior: Clip.none,
                width: planetSize,
                margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Stack(
                      clipBehavior: Clip.none,
                      children: [
                        SizedBox(
                          width: planetSize,
                          height: planetSize,
                          child: Image.asset(planet.planetClass.image, fit: BoxFit.fill),
                        ),
                        if (planet.planetID > 0 && game.player.currentShip.currentPlanetID == planet.planetID)
                          SizedBox(
                            width: planetSize,
                            height: planetSize,
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.start,
                              children: [
                                Container(
                                  width: planetSize * .2,
                                  height: planetSize * .2,
                                  decoration: BoxDecoration(
                                    border: Border.all(width: 1.0, color: Colors.white54),
                                  ),
                                  child: Image.asset(game.player.currentShip.shipClass.getImage(game.player.currentShip.originalOwnerName, false), fit: BoxFit.fill),
                                ),
                              ],
                            ),
                          ),
                        if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                          Positioned(
                            left: (planetSize * .5) - (planetSize * .2),
                            bottom: 0,
                            width: (planetSize * .4),
                            height: (planetSize * .4),
                            child: Container(
                              width: (planetSize * .4),
                              height: (planetSize * .4),
                              child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                            ),
                          ),
                        if (planet.planetID > 0 && planet.redMatterDeviceDeployedBy > 0)
                          Positioned(
                            left: (planetSize * .4) - (planetSize * .1),
                            bottom: planetSize * .3,
                            width: (planetSize * .2),
                            height: (planetSize * .2),
                            child: Container(
                              width: (planetSize * .2),
                              height: (planetSize * .2),
                              child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                            ),
                          ),
                      ],
                    ),
                    SizedBox(height: app.standardPadding * .5),
                    Text(
                      planet.planetName.toUpperCase(),
                      textAlign: TextAlign.center,
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                    ),
                    Text(
                      planet.planetClass.className.toUpperCase(),
                      textAlign: TextAlign.center,
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                    ),
                    SizedBox(height: app.standardPadding * .5),
                    if (showSectorNumber)
                      Text(
                        'SECTOR #' + planet.sectorNumber.toString(),
                        textAlign: TextAlign.center,
                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                      ),
                    if (planet.citadelLevel > 0 || planet.citadelUpgrading) ...[
                      Text(
                        'CITADEL LEVEL: ' + planet.citadelLevel.toString() + (planet.citadelUpgrading ? ' +' : ''),
                        textAlign: TextAlign.center,
                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                      ),
                      if (planet.citadelLevel > 0)
                        Text(
                          'TREASURY: ' + NumberFormat("#,##0", "en_US").format(planet.treasury),
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                        ),
                    ],
                    SizedBox(height: app.standardPadding * 4),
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
