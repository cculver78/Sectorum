import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_html/flutter_html.dart';
import 'dart:math';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/pve_known_objective.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_action_result.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/adventure/adventure_widget.dart';
import 'package:sectorum/widgets/alien_communication_widget.dart';
import 'package:sectorum/widgets/battle_report_widget.dart';
import 'package:sectorum/widgets/deploy_item_with_count_widget.dart';
import 'package:sectorum/widgets/set_number_with_slider_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';

class SectorDisplayWidget extends StatefulWidget {
  @override
  State<SectorDisplayWidget> createState() => _SectorDisplayWidgetState();
}

class _SectorDisplayWidgetState extends State<SectorDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  final ScrollController _sectorScrollController = ScrollController();

  bool firstLoad = true;
  int warpMousedOver = 0;

  @override
  void dispose() {
    _sectorScrollController.dispose();
    super.dispose();
  }

  Future<void> _refreshPveMapData() async {
    try {
      String result = await app.galaxyManager.getPlayerKnownObjectives(game.activeGalaxyID);
      if (result.isEmpty || result == ProtocolCodes.FAILURE) return;

      Map<String, dynamic> payload = jsonDecode(result);
      game.knownObjectives = (payload['objectives'] as List)
          .map((item) => PveKnownObjective.fromJson(item))
          .toList();
      game.sectorEscalation = (payload['escalation'] as Map<String, dynamic>).map(
        (key, value) => MapEntry(int.parse(key), (value as num).toDouble()),
      );
    } catch (e) {
      print('Failed to refresh PVE map data: $e');
    }
  }

  @override
  void didChangeDependencies() async {
    super.didChangeDependencies();

    if (firstLoad) {
      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });

      firstLoad = false;
    }
  }

  int getNumberOfItemsInSector() {
    Sector sector = game.currentSector;

    int cnt = 1 + max(1, sector.planets.length); // always show a port and either the planets or the "no planets found" tile
    cnt += getVisibleShipsInSpace().length;
    cnt += sector.pveObjectives.length;
    cnt += getVisibleMineSectorItems().length;
    cnt += sector.fighters.length;
    cnt += sector.beacons.length;
    cnt += sector.adventureType.isNotEmpty ? 1 : 0;
    cnt += getVisibleCustomSectorItems().length;
    return cnt;
  }

  bool _isHostilePveShip(Ship s) {
    if (s.isPirateShip || s.owningPlayerName.startsWith('NPC ')) return true;
    if (s.isAlienPilotedShip()) return s.getAlienClassForShip().classDislikesPlayer(game.player, true);
    if (s.owningPlayerName.startsWith('Alien (')) return true; // fallback for unrecognized alien classes
    return false;
  }

  bool get _hasVisiblePveThreat {
    return game.currentSector.pveObjectives.isNotEmpty ||
        game.currentSectorShips.any((s) => _isHostilePveShip(s));
  }

  String get _pveThreatLabel {
    if (game.currentSector.pveObjectives.isNotEmpty) {
      return 'HOSTILE OBJECTIVE';
    }

    if (game.currentSectorShips.any((s) => _isHostilePveShip(s))) {
      return 'HOSTILE CONTACTS';
    }

    return '';
  }

  List<Ship> getVisibleShipsInSpace() {
    List<Ship> ships = [...game.currentSectorShips];
    ships.removeWhere((s) => s.hiddenUntil.isAfter(DateTime.now()));
    ships.removeWhere((s) => s.currentPortID != 0 || s.currentPlanetID != 0 || s.cloaked || (s.owningPlayerID == game.activePlayerID && s.piloted));
    return ships;
  }

  List<SectorItem> getVisibleMineSectorItems() {
    List<SectorItem> visibleMines = [];

    for (SectorItem si in game.currentSector.mines) {
      if (si.itemKey == 'itemTrackingMine') {
        if (si.itemData == 'personal' && si.owningPlayerID != game.activePlayerID) {
          continue;
        }

        if (si.itemData == 'corporate' && si.owningCorporationID != game.player.corporationID) {
          continue;
        }
      }

      visibleMines.add(si);
    }

    return visibleMines;
  }

  List<SectorItem> getVisibleCustomSectorItems() {
    List<SectorItem> visibleCustomSectorItems = [];

    for (SectorItem si in game.currentSector.customSectorItems) {
      if (si.itemData == 'caprica') {
        bool isQuestFinished = false;

        if (game.player.discoveredCaprica) {
          isQuestFinished = true;
        } else if (game.player.hasQuest('caprica')) {
          Quest quest = game.player.getQuest('caprica')!;
          if (quest.completed || quest.questData == 'claimed' || quest.questData.contains('completed') || quest.questData.contains('FOUND CAPRICA')) {
            isQuestFinished = true;
          }
        }

        if (isQuestFinished) {
          continue;
        }
      }

      visibleCustomSectorItems.add(si);
    }

    return visibleCustomSectorItems;
  }

  double getImgSize() {
    int cnt = getNumberOfItemsInSector();
    double portraitMultiplier = app.portraitDisplay ? 1.25 : 1;

    if (cnt <= 5) {
      return app.stageContentWidth * .1 * portraitMultiplier;
    } else if (cnt <= 9) {
      return app.stageContentWidth * .08 * portraitMultiplier;
    } else if (cnt <= 12) {
      return app.stageContentWidth * .065 * portraitMultiplier;
    } else if (cnt <= 16) {
      return app.stageContentWidth * .055 * portraitMultiplier;
    }

    return app.stageContentWidth * .045 * portraitMultiplier;
  }

  TextStyle getLabelTextStyle() {
    int cnt = getNumberOfItemsInSector();

    if (cnt <= 6) {
      return app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM;
    } else if (cnt <= 12) {
      return app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL;
    }

    return app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL;
  }

  bool _canManageSectorItem(SectorItem si) {
    return si.owningPlayerID == game.activePlayerID || (si.itemData.contains('corporate') && si.owningCorporationID == game.player.corporationID);
  }

  bool _isCorporateSectorItem(SectorItem si) {
    return si.itemData.contains('corporate');
  }

  String _sectorItemOwnerLabel(SectorItem si) {
    if (_isCorporateSectorItem(si)) {
      return (si.owningCorporationName.isNotEmpty ? si.owningCorporationName : 'CORPORATE').toUpperCase();
    }
    return si.owningPlayerName.toUpperCase();
  }

  String _sectorItemOwnerDialogLine(SectorItem si) {
    return _isCorporateSectorItem(si) ? 'OWNING CORPORATION: ${_sectorItemOwnerLabel(si)}' : 'OWNING PLAYER: ${_sectorItemOwnerLabel(si)}';
  }

  Widget getPortWidget() {
    Sector sector = game.currentSector;

    Port port = sector.hasPort ? sector.port! : Port();
    double imgSize = getImgSize();

    List<Widget> shipsAtPortWidgets = [];

    List<Ship> shipsAtPort = game.currentSectorShips.where((s) => port.portID > 0 && s.currentPortID == port.portID && s.shipID != game.player.currentShipID).toList();
    double sw = imgSize * .15 * (app.portraitDisplay ? 1.25 : 1);
    if (shipsAtPort.length > 5) {
      sw = sw * (5 / shipsAtPort.length);
    }
    double sh = sw;
    double sp = sw * .25;

    double tw = (shipsAtPort.length * sw) + ((shipsAtPort.length - 1) * sp);
    double sl = (imgSize * .5) - (tw * .5);
    double st = (imgSize * .8) - (sh * .5);

    for (int i = 0; i < shipsAtPort.length; i++) {
      shipsAtPortWidgets.add(
        Positioned(
          left: sl + (i * sw) + (i * sp),
          top: st,
          width: sw,
          height: sh,
          child: Container(
            width: sw,
            height: sh,
            decoration: BoxDecoration(
              border: Border.all(width: 1.0, color: Colors.white54),
            ),
            child: Image.asset(shipsAtPort[i].shipClass.getImage(shipsAtPort[i].originalOwnerName, false), fit: BoxFit.fill),
          ),
        ),
      );
    }

    return Column(
      children: [
        Text('PORT', style: getLabelTextStyle()),
        SizedBox(height: app.standardPadding * .25),
        MouseRegion(
          cursor: port.isValid ? SystemMouseCursors.click : SystemMouseCursors.basic,
          child: GestureDetector(
            onTap: () {
              if (port.isValid) {
                game.display = 'port';
                game.displaySubMode = '';
                game.displayArgs.clear();
                game.displayArgs['portid'] = port.portID;

                app.notifier.rebuildStage();
              }
            },
            child: Container(
              width: imgSize * 1.75,
              margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Container(
                    width: imgSize,
                    height: imgSize,
                    child: Stack(
                      clipBehavior: Clip.none,
                      children: [
                        Container(
                          width: imgSize,
                          height: imgSize,
                          child: Image.asset(port.isValid ? (port.portType == Constants.PORT_TYPE_STARDOCK ? 'assets/images/map/stardockhex.png' : port.portType == Constants.PORT_TYPE_REPO_DEPOT ? 'assets/images/port_repodepot.png' : port.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE ? 'assets/images/port_artifactexchange.png' : port.portType == Constants.PORT_TYPE_VOID_MARKET ? 'assets/images/port_voidmarket.png' : 'assets/images/map/spacestation.png') : 'assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                        ),
                        if (port.portID > 0 && game.player.currentShip.currentPortID == port.portID)
                          SizedBox(
                            width: imgSize,
                            height: imgSize,
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.start,
                              children: [
                                Container(
                                  width: imgSize * .2,
                                  height: imgSize * .2,
                                  decoration: BoxDecoration(
                                    border: Border.all(width: 1.0, color: Colors.white54),
                                  ),
                                  child: Image.asset(game.player.currentShip.shipClass.getImage(game.player.currentShip.originalOwnerName, false), fit: BoxFit.fill),
                                ),
                              ],
                            ),
                          ),
                        for (Widget w in shipsAtPortWidgets) w,
                        if (game.activePlayerID == port.lastPlayerToSteal)
                          Positioned(
                            left: (imgSize * .55),
                            top: (imgSize * .1) * -1,
                            width: app.displayWidth * .1,
                            height: app.displayWidth * .1,
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.start,
                              children: [
                                SizedBox(
                                  width: imgSize * .4,
                                  height: imgSize * .4,
                                  child: Image.asset('assets/images/pirateflag.png', fit: BoxFit.fill),
                                ),
                                Text('WANTED', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                              ],
                            ),
                          ),
                        if (port.portID > 0 && port.owningPlayerID > 0 && port.owningPlayerID == game.player.playerID)
                          Positioned(
                            left: (imgSize * .3),
                            top: (imgSize * .3),
                            width: (imgSize * .4),
                            height: (imgSize * .4),
                            child: Container(
                              width: (imgSize * .4),
                              height: (imgSize * .4),
                              child: Image.asset('assets/images/whitekey.png', fit: BoxFit.fill),
                            ),
                          ),
                      ],
                    ),
                  ),
                  SizedBox(height: app.standardPadding * .5),
                  Text(
                    port.isValid ? port.portName.toUpperCase() : 'NO PORT FOUND',
                    textAlign: TextAlign.center,
                    style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                  ),
                  if (port.isValid)
                    Text(
                      port.portClassification,
                      textAlign: TextAlign.center,
                      style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                    ),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  List<Widget> getPlanetWidgets() {
    Sector sector = game.currentSector;

    double imgSize = getImgSize();

    if (sector.planets.isNotEmpty) {
      List<Widget> planetWidgets = [];

      for (Planet p in sector.planets) {
        List<Ship> shipsOnPlanet = game.currentSectorShips.where((s) => s.currentPlanetID == p.planetID && s.shipID != game.player.currentShipID).toList();

        double shipSize = app.standardPadding * 3;
        if (shipsOnPlanet.length > 4) {
          shipSize = shipSize * (4 / shipsOnPlanet.length);
        }

        double sw = shipSize;
        double sh = sw;
        double sp = sw * .25;

        double tw = (shipsOnPlanet.length * sw) + ((shipsOnPlanet.length - 1) * sp);
        double sl = (imgSize * .5) - (tw * .5);
        double st = (imgSize * .8) - (sh * .5);

        List<Widget> shipOnPlanetWidgets = [];

        if (game.player.currentShip.hasPlanetScanner) {
          for (int i = 0; i < shipsOnPlanet.length; i++) {
            shipOnPlanetWidgets.add(
              Positioned(
                left: sl + (i * shipSize) + (i * sp),
                top: st,
                width: sw,
                height: sh,
                child: Container(
                  width: sw,
                  height: sh,
                  decoration: BoxDecoration(
                    color: Colors.black38,
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset(shipsOnPlanet[i].shipClass.getImage(shipsOnPlanet[i].originalOwnerName, false), fit: BoxFit.fill),
                ),
              ),
            );
          }
        }

        planetWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Text('PLANET', style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    game.display = 'planet';
                    game.displayArgs.clear();
                    game.displayArgs['planetid'] = p.planetID;

                    app.notifier.rebuildStage();
                  },
                  child: Container(
                    clipBehavior: Clip.none,
                    width: imgSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Stack(
                          clipBehavior: Clip.none,
                          children: [
                            SizedBox(
                              width: imgSize,
                              height: imgSize,
                              child: Image.asset(p.planetClass.image, fit: BoxFit.fill),
                            ),
                            for (Widget w in shipOnPlanetWidgets) w,
                            SizedBox(
                              width: imgSize,
                              height: imgSize,
                              child: Column(
                                children: [
                                  SizedBox(height: imgSize * .2),
                                  if (!p.isPlanetSafeForPlayer(game.player))
                                    SizedBox(
                                      width: imgSize * .4,
                                      height: imgSize * .4,
                                      child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                                    ),
                                  if (p.owningPlayerName.isNotEmpty) Text(p.owningPlayerName, softWrap: false, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                  if (p.owningCorporationName.isNotEmpty) Text('[' + p.owningCorporationName + ']', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                                ],
                              ),
                            ),
                            if (p.planetID > 0 && game.player.currentShip.currentPlanetID == p.planetID)
                              SizedBox(
                                width: imgSize,
                                height: imgSize,
                                child: Column(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  children: [
                                    Container(
                                      width: imgSize * .2,
                                      height: imgSize * .2,
                                      decoration: BoxDecoration(
                                        border: Border.all(width: 1.0, color: Colors.white54),
                                      ),
                                      child: Image.asset(game.player.currentShip.shipClass.getImage(game.player.currentShip.originalOwnerName, false), fit: BoxFit.fill),
                                    ),
                                  ],
                                ),
                              ),
                            if (p.planetID > 0 && ((p.owningPlayerID > 0 && p.owningPlayerID == game.player.playerID) || (p.owningCorporationID > 0 && game.player.corporationID == p.owningCorporationID)))
                              Positioned(
                                left: (imgSize * .3),
                                top: (imgSize * .3),
                                width: (imgSize * .4),
                                height: (imgSize * .4),
                                child: Container(
                                  clipBehavior: Clip.none,
                                  width: (imgSize * .4),
                                  height: (imgSize * .4),
                                  child: Image.asset('assets/images/whitekey.png', fit: BoxFit.fill),
                                ),
                              ),
                            if (p.planetID > 0 && p.redMatterDeviceDeployedBy > 0)
                              Positioned(
                                left: (imgSize * .5) - (imgSize * .2),
                                bottom: 0,
                                width: (imgSize * .4),
                                height: (imgSize * .4),
                                child: Container(
                                  width: (imgSize * .4),
                                  height: (imgSize * .4),
                                  child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                                ),
                              ),
                            if (p.planetID > 0 && p.redMatterDeviceDeployedBy > 0)
                              Positioned(
                                left: (imgSize * .4) - (imgSize * .1),
                                bottom: imgSize * .3,
                                width: (imgSize * .2),
                                height: (imgSize * .2),
                                child: Container(
                                  width: (imgSize * .2),
                                  height: (imgSize * .2),
                                  child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                                ),
                              ),
                            if (p.planetID > 0 && p.isHomeworld)
                              Positioned(
                                left: imgSize * .6,
                                top: imgSize * -.05,
                                width: (imgSize * .5),
                                height: (imgSize * .5),
                                child: Container(
                                  width: (imgSize * .5),
                                  height: (imgSize * .5),
                                  child: Image.asset('assets/images/homeworldicon.png', fit: BoxFit.fill),
                                ),
                              ),
                            if (p.planetID > 0 && p.tractorBeamEnabled)
                              Positioned(
                                left: imgSize * .65,
                                top: imgSize * .65,
                                width: (imgSize * .3),
                                height: (imgSize * .3),
                                child: Container(
                                  width: (imgSize * .3),
                                  height: (imgSize * .3),
                                  child: Image.asset('assets/images/tractorbeam.png', fit: BoxFit.fill),
                                ),
                              ),
                            if (p.planetID > 0 && p.tractorBeamEnabled)
                              Positioned(
                                left: imgSize * .65,
                                top: imgSize * .65,
                                width: (imgSize * .3),
                                height: (imgSize * .3),
                                child: Center(
                                  child: Container(
                                    width: (imgSize * .15),
                                    height: (imgSize * .15),
                                    child: Image.asset(p.fuel >= 500 || (!p.isPlanetSafeForPlayer(game.player) && !game.player.currentShip.hasPlanetScanner) ? 'assets/images/warningiconred.png' : 'assets/images/warningicon.png', fit: BoxFit.fill),
                                  ),
                                ),
                              ),
                          ],
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        Text(
                          p.planetName.toUpperCase(),
                          textAlign: TextAlign.center,
                          softWrap: false,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                        ),
                        Text(
                          p.planetClass.className.toUpperCase(),
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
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

      return planetWidgets;
    } else {
      return [
        MouseRegion(
          cursor: game.player.currentShip.hasInventory('itemBloomMissile') && game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToFireBloomMissile') && !game.currentSector.isImperialSpace && !game.currentSector.safeZone ? SystemMouseCursors.click : SystemMouseCursors.basic,
          child: GestureDetector(
            onTap: () {
              if (game.player.currentShip.hasInventory('itemBloomMissile') && game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToFireBloomMissile') && !game.currentSector.isImperialSpace && !game.currentSector.safeZone) {
                app.showSimpleDialog('CONFIRM', 'LAUNCH BLOOM MISSILE?', ['LAUNCH', 'CANCEL'], (btn) {
                  if (btn == 'LAUNCH') {
                    game.fireBloomMissile();
                  }
                }, topLeftImage: 'assets/images/bloommissile.png', topRightImage: 'assets/images/bloommissile.png');
              }
            },
            child: Column(
              children: [
                Text('PLANETS', style: getLabelTextStyle()),
                SizedBox(height: app.standardPadding * .5),
                Container(
                  width: imgSize * 1.75,
                  margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Container(
                        width: imgSize,
                        height: imgSize,
                        child: Image.asset('assets/images/map/unchartedspace.png', fit: BoxFit.fill),
                      ),
                      SizedBox(height: app.standardPadding * .5),
                      Text(
                        'NO PLANETS FOUND',
                        textAlign: TextAlign.center,
                        style: TextStyles.TEXT_SMALL,
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      ];
    }
  }

  List<Widget> getBeaconWidgets() {
    Sector sector = game.currentSector;

    double imgSize = getImgSize();

    List<SectorItem> beacons = sector.beacons;

    if (beacons.isNotEmpty) {
      List<Widget> beaconWidgets = [];

      for (SectorItem si in beacons) {
        beaconWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text('BEACON', style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    app.showSimpleDialog(si.owningPlayerName.toUpperCase(), si.itemData, ['CLOSE', 'DESTROY' + (game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToDestroyMarkerBeacon') ? '' : 'DISABLED')], (btn) {
                      if (btn == 'DESTROY') {
                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                          app.galaxyManager.destroySectorItem(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, si.sectorItemID, (result) {
                            if (result != ProtocolCodes.FAILURE) {
                              game.currentSector.removeSectorItem(si.sectorItemID);
                              game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToDestroyMarkerBeacon');

                              int _beaconTurns = game.galaxy.getIntProperty('turnsToDestroyMarkerBeacon');
                              game.showFlushbarMessage(context, 'BEACON DESTROYED! (' + _beaconTurns.toString() + ' TURN' + (_beaconTurns == 1 ? '' : 'S') + ' USED)');
                            } else {
                              game.showFlushbarMessage(context, 'UNABLE TO DESTROY BEACON.');
                            }

                            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                          });
                        });

                        app.showBanner('DESTROYING BEACON...'); // NOTE: showBanner schedules a rebuildAll in the queue
                      }
                    }, topLeftImage: 'assets/images/markerbeacon.png', topRightImage: 'assets/images/markerbeacon.png');
                  },
                  child: Container(
                    width: imgSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: imgSize,
                          height: imgSize,
                          padding: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                          child: Image.asset('assets/images/markerbeacon.png', fit: BoxFit.fill),
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        Text(
                          'B' + si.sectorItemID.toString(),
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                        ),
                        Text(
                          '(' + si.owningPlayerName.toUpperCase() + ')',
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XXSMALL,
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

      return beaconWidgets;
    } else {
      return [];
    }
  }

  List<Widget> getMineWidgets() {
    double imgSize = getImgSize();

    List<SectorItem> mines = getVisibleMineSectorItems();

    if (game.player.turnsLeft < game.galaxy.getIntProperty('turnsToRecoverMines')) {}

    if (mines.isNotEmpty) {
      List<Widget> mineWidgets = [];

      for (SectorItem si in mines) {
        mineWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text(si.itemKey == 'itemSentryMine' ? 'SENTRY MINES' : 'TRACKING MINES', style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    app.showSimpleDialog(
                        si.itemKey == 'itemSentryMine' ? 'SENTRY MINES' : 'TRACKING MINES',
                        _sectorItemOwnerDialogLine(si) +
                            '\nOWNERSHIP: ' +
                            si.itemData.toUpperCase() +
                            '\nCOUNT: ' +
                            si.itemCount.toString(),
                        _canManageSectorItem(si)
                            ? (game.player.currentShip.getInventoryCount(si.itemKey) >= game.player.currentShip.shipClass.maxMines ? ['RECOVERDISABLED', 'MANAGE', 'CLOSE'] : ['RECOVER', 'MANAGE', 'CLOSE'])
                            : ['CLOSE'], (btn) {
                      if (btn == 'RECOVER') {
                        game.actionInProgress = true;

                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                          app.galaxyManager.recoverMines(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, si.sectorItemID, (result) {
                            game.actionInProgress = false;

                            if (result != ProtocolCodes.FAILURE) {
                              int inventoryID = int.parse(result);

                              int freeSlots = (game.player.currentShip.shipClass.maxMines - (si.itemKey == 'itemSentryMine' ? game.player.currentShip.sentryMineCount : game.player.currentShip.trackingMineCount));
                              int amountToRecover = si.itemCount > freeSlots ? freeSlots : si.itemCount;

                              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
                              if (inv.isValid) {
                                // we already have some of this item on the ship
                                si.itemCount -= amountToRecover;
                                inv.count += amountToRecover;
                              } else {
                                si.itemCount -= amountToRecover;
                                inv = Inventory.createInventoryItem(si.itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID, '', false);
                                inv.inventoryID = inventoryID;
                                inv.count = amountToRecover;
                                game.player.currentShip.inventory.add(inv);
                              }

                              if (si.itemCount == 0) {
                                game.currentSector.removeSectorItem(si.sectorItemID);
                              }

                              game.operationsDataOutOfDate = true;

                              game.showFlushbarMessage(context, amountToRecover.toString() + ' MINES RECOVERED!');
                            } else {
                              game.showFlushbarMessage(context, 'UNABLE TO RECOVER MINES.');
                            }

                            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                          });
                        });

                        app.showBanner('RECOVERING MINES...'); // NOTE: showBanner schedules a rebuildAll in the queue
                      } else if (btn == 'MANAGE') {
                        Future.delayed(Duration(milliseconds: 50), () {
                          app.showCustomWidgetDialog(
                            DeployItemWithCountWidget(
                              title: si.itemKey == 'itemSentryMine' ? 'MANAGE SENTRY MINES' : 'MANAGE TRACKING MINES',
                              width: app.stageContentWidth * .65,
                              height: app.stageContentHeight * .65,
                              showSlider: false,
                              sliderMin: 0,
                              sliderMax: 0,
                              showOwnershipButtons: true,
                              defaultOwnership: si.itemData,
                              deployButtonName: 'SAVE',
                              img: si.itemKey == 'itemSentryMine' ? 'assets/images/sentrymine.png' : 'assets/images/trackingmine.png',
                              deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                                si.itemData = ownership;
                                if (ownership == 'corporate') {
                                  si.owningCorporationID = game.player.corporationID;
                                  si.owningCorporationName = game.player.corporationName;
                                } else {
                                  si.owningCorporationID = 0;
                                  si.owningCorporationName = '';
                                }

                                app.galaxyManager.updateSectorItemData(game.activeGalaxyID, si.sectorNumber, si.sectorItemID, ownership, '_', (_) {
                                  game.operationsDataOutOfDate = true;
                                });
                              },
                            ),
                            app.screenWidth * .5,
                            app.screenHeight * .4,
                          );
                        });
                      } else if (btn == 'ATTACK') {
                        game.attackFighters(si);
                      }
                    }, topLeftImage: si.itemKey == 'itemSentryMine' ? 'assets/images/sentrymine.png' : 'assets/images/trackingmine.png', topRightImage: si.itemKey == 'itemSentryMine' ? 'assets/images/sentrymine.png' : 'assets/images/trackingmine.png');
                  },
                  child: Container(
                    width: imgSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: imgSize,
                          height: imgSize,
                          child: Image.asset(si.itemKey == 'itemSentryMine' ? 'assets/images/sentrymine.png' : 'assets/images/trackingmine.png', fit: BoxFit.fill),
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        Text(
                          si.itemCount.toString(),
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                        ),
                        Text(
                          '(' + _sectorItemOwnerLabel(si) + ')',
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL,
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

      return mineWidgets;
    } else {
      return [];
    }
  }

  List<Widget> getShipWidgets() {
    List<Ship> ships = getVisibleShipsInSpace();

    double shipSize = getImgSize();

    bool otherShipsInSpace = ships.isNotEmpty;

    if (otherShipsInSpace) {
      List<Widget> shipWidgets = [];

      for (Ship ship in ships) {
        List<Widget> statusWidgets = [];

        if (ship.hasInventory('artifactGravitySphere')) {
          statusWidgets.add(
            Container(
              width: shipSize * .175,
              height: shipSize * .175,
              decoration: BoxDecoration(
                border: Border.all(width: 1.0, color: Colors.orangeAccent),
              ),
              child: Image.asset('assets/images/artifacts/artifactgravitysphere.png', fit: BoxFit.fill),
            ),
          );
        }

        if (ship.hasInventory('artifactQuantumKey')) {
          statusWidgets.add(
            Container(
              width: shipSize * .175,
              height: shipSize * .175,
              decoration: BoxDecoration(
                border: Border.all(width: 1.0, color: Colors.orangeAccent),
              ),
              child: Image.asset('assets/images/artifacts/artifactquantumkey.png', fit: BoxFit.fill),
            ),
          );
        }

        shipWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text(ship.shipName.toUpperCase(), style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    app.showCustomWidgetDialog(ShipContactWidget(ship, key: ValueKey('ship_contact_${ship.shipID}')), app.stageContentWidth * .9, app.stageContentHeight * .9);
                  },
                  child: Container(
                    width: shipSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: shipSize,
                          height: shipSize,
                          child: Stack(
                            children: [
                              Container(
                                width: shipSize,
                                height: shipSize,
                                decoration: BoxDecoration(
                                  color: Colors.black38,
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
                                    child: Icon(
                                      Icons.link,
                                      color: Constants.RANDOM_COLORS[ship.towingShipID % Constants.RANDOM_COLORS.length],
                                      size: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.LARGE_FONT_SIZE,
                                      shadows: Decorations.TEXT_SHADOW,
                                    ),
                                  ),
                                ),
                              if (ship.beingTowedByShipID > 0)
                                Positioned(
                                  left: (shipSize * .5) - (shipSize * .4 * .5),
                                  top: 0,
                                  child: SizedBox(
                                    width: shipSize * .4,
                                    height: shipSize * .4,
                                    child: Icon(
                                      Icons.link,
                                      color: Constants.RANDOM_COLORS[ship.towingShipID % Constants.RANDOM_COLORS.length],
                                      size: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.LARGE_FONT_SIZE,
                                      shadows: Decorations.TEXT_SHADOW,
                                    ),
                                  ),
                                ),
                              if (ship.piloted && !ship.disabled)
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
                                        child: Icon(Icons.person, color: Colors.white, size: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
                                      ),
                                    ),
                                  ),
                                ),
                              if (ship.isAlienPilotedShip() && (game.player.tradeAllies.contains(ship.getAlienClassForShip().alienClassKey) || ship.getAlienClassForShip().classLikesPlayer(game.player)))
                                Positioned(
                                  left: shipSize - app.standardPadding * 3,
                                  top: shipSize - app.standardPadding * 3,
                                  width: app.standardPadding * 3,
                                  height: app.standardPadding * 3,
                                  child: Tooltip(
                                    message: 'FRIENDLY: This alien ship belongs to a friendly species.',
                                    child: GestureDetector(
                                      behavior: HitTestBehavior.opaque,
                                      onTap: () {
                                        app.showFlushbarMessage('FRIENDLY: This alien ship belongs to a friendly species.');
                                      },
                                      child: Container(
                                        width: app.standardPadding * 3,
                                        height: app.standardPadding * 3,
                                        child: Image.asset('assets/images/cartoonheart.png', fit: BoxFit.fill),
                                      ),
                                    ),
                                  ),
                                ),
                              if (ship.isAlienPilotedShip() && ship.getAlienClassForShip().classDislikesPlayer(game.player, false))
                                Positioned(
                                  left: shipSize - app.standardPadding * 3,
                                  top: shipSize - app.standardPadding * 3,
                                  width: app.standardPadding * 3,
                                  height: app.standardPadding * 3,
                                  child: Builder(
                                    builder: (context) {
                                      final isHostile = ship.getAlienClassForShip().classDislikesPlayer(game.player, true);
                                      final msg = isHostile
                                          ? 'HOSTILE: This alien ship belongs to a hostile species.'
                                          : 'DISLIKES PLAYER: This alien ship belongs to a species that dislikes you.';
                                      return Tooltip(
                                        message: msg,
                                        child: GestureDetector(
                                          behavior: HitTestBehavior.opaque,
                                          onTap: () {
                                            app.showFlushbarMessage(msg);
                                          },
                                          child: Container(
                                            width: app.standardPadding * 3,
                                            height: app.standardPadding * 3,
                                            child: Image.asset(isHostile ? 'assets/images/warningiconred.png' : 'assets/images/warningicon.png', fit: BoxFit.fill),
                                          ),
                                        ),
                                      );
                                    }
                                  ),
                                ),
                              Positioned(
                                right: 0,
                                top: 0,
                                width: shipSize * .2,
                                height: shipSize,
                                child: Container(
                                  width: shipSize * .2,
                                  height: shipSize,
                                  child: Column(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    children: statusWidgets,
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        if ((ship.disabled || !ship.owningPlayerName.toUpperCase().startsWith('ALIEN')) && ship.owningCorporationID <= 0)
                          Text(
                            ship.disabled ? '[DISABLED]' : (ship.owningPlayerID == game.activePlayerID ? '[YOUR SHIP]' : ship.owningPlayerName.toUpperCase()),
                            textAlign: TextAlign.center,
                            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                          ),
                        if (ship.owningCorporationID > 0 && !ship.disabled)
                          Text(
                            '[' + (ship.owningCorporationName.isNotEmpty ? ship.owningCorporationName.toUpperCase() : 'CORPORATE') + ']',
                            textAlign: TextAlign.center,
                            style: app.portraitDisplay ? TextStyles.TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL,
                          ),
                        SizedBox(height: app.standardPadding * .5),
                        if (!ship.owningPlayerName.toUpperCase().startsWith('ALIEN'))
                          Text(
                            '(' + ship.shipClass.name.toUpperCase() + ')',
                            textAlign: TextAlign.center,
                            style: app.portraitDisplay ? TextStyles.TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL,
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

      return shipWidgets;
    } else {
      return [];
    }
  }

  List<Widget> getFighterWidgets() {
    Sector sector = game.currentSector;

    double imgSize = getImgSize();

    List<SectorItem> fighters = sector.fighters;

    if (fighters.isNotEmpty) {
      List<Widget> mineWidgets = [];

      for (SectorItem si in fighters) {
        mineWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text('FIGHTERS', style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    app.showSimpleDialog(
                        'FIGHTERS',
                        _sectorItemOwnerDialogLine(si) +
                            '\nOWNERSHIP: ' +
                            si.itemData.split('|')[0].toUpperCase() +
                            '\nMODE: ' +
                            si.itemData.split('|')[1].toUpperCase() +
                            '\nCOUNT: ' +
                            si.itemCount.toString(),
                        _canManageSectorItem(si) ? ['RECOVER', 'MANAGE', 'CLOSE'] : ((si.itemData.contains('personal') && si.owningPlayerID != game.activePlayerID) || (si.itemData.contains('corporate') && si.owningCorporationID != game.player.corporationID) ? ['ATTACK', 'CLOSE'] : ['CLOSE']), (btn) {
                      if (btn == 'RECOVER') {
                        int maxFightersToRecover = game.player.currentShip.shipClass.maxFighters - game.player.currentShip.fighters;
                        if (maxFightersToRecover > si.itemCount) {
                          maxFightersToRecover = si.itemCount;
                        }

                        if (maxFightersToRecover <= 0) {
                          app.showFlushbarMessage('YOUR SHIP IS ALREADY AT MAXIMUM FIGHTER CAPACITY.');
                          return;
                        }

                        if (game.player.turnsLeft < game.galaxy.getIntProperty('turnsToRecoverFighters')) {
                          int _recoverTurns = game.galaxy.getIntProperty('turnsToRecoverFighters');
                          app.showFlushbarMessage('NOT ENOUGH TURNS (REQUIRES ' + _recoverTurns.toString() + ')');
                          return;
                        }

                        game.customWidgetOverlay = SetNumberWithSliderWidget(
                          title: 'RECOVER FIGHTERS',
                          width: app.stageContentWidth * .65,
                          height: app.stageContentHeight * .5,
                          sliderMin: 0,
                          sliderMax: maxFightersToRecover,
                          sliderLabel: '# FIGHTERS TO RECOVER:',
                          startValue: 0,
                          sliderDisabled: false,
                          minCombinedTotal: 1,
                          img: 'assets/images/fighters.png',
                          doneButtonName: 'RECOVER',
                          callbackFn: (btn, cnt, cnt2, cnt3) {
                            if (btn == 'RECOVER' && cnt > 0) {
                              game.actionInProgress = true;

                              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                app.galaxyManager.recoverFighters(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, si.sectorItemID, cnt, (result) {
                                  game.actionInProgress = false;

                                  if (result != ProtocolCodes.FAILURE) {
                                    game.player.currentShip.fighters += cnt;

                                    si.itemCount -= cnt;

                                    if (si.itemCount == 0) {
                                      game.currentSector.removeSectorItem(si.sectorItemID);
                                    }

                                    game.operationsDataOutOfDate = true;

                                    game.showFlushbarMessage(context, cnt.toString() + ' FIGHTERS RECOVERED!');
                                  } else {
                                    game.showFlushbarMessage(context, 'UNABLE TO RECOVER FIGHTERS.');
                                  }

                                  app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                                });
                              });

                              app.showBanner('RECOVERING FIGHTERS...');
                            }
                          },
                        );

                        game.showingCustomWidgetOverlay = true;
                        app.notifier.rebuildAll();
                      } else if (btn == 'MANAGE') {
                        Future.delayed(Duration(milliseconds: 50), () {
                          app.showCustomWidgetDialog(
                            DeployItemWithCountWidget(
                              title: 'MANAGE FIGHTERS',
                              width: app.stageContentWidth * .65,
                              height: app.stageContentHeight * .65,
                              showSlider: false,
                              sliderMin: 0,
                              sliderMax: 0,
                              showOwnershipButtons: true,
                              showModeButtons: true,
                              defaultOwnership: si.itemData.split('|')[0],
                              defaultMode: si.itemData.split('|')[1],
                              deployButtonName: 'SAVE',
                              img: 'assets/images/fighters.png',
                              deployCallbackFn: (btn, cnt, mode, ownership, targetSector) {
                                si.itemData = ownership + '|' + mode;

                                app.galaxyManager.updateSectorItemData(game.activeGalaxyID, si.sectorNumber, si.sectorItemID, ownership, mode, (_) {
                                  game.operationsDataOutOfDate = true;
                                });
                              },
                            ),
                            app.screenWidth * .5,
                            app.screenHeight * .5,
                          );
                        });
                      } else if (btn == 'ATTACK') {
                        game.attackFighters(si);
                      }
                    }, topLeftImage: 'assets/images/fighters.png', topRightImage: 'assets/images/fighters.png');
                  },
                  child: Container(
                    width: imgSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    //color: Colors.green,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: imgSize,
                          height: imgSize,
                          child: Image.asset('assets/images/fighters.png', fit: BoxFit.fill),
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        Text(
                          si.itemCount.toString(),
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
                        ),
                        Text(
                          '(' + si.itemData.split('|')[1].toUpperCase() + ')',
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XXSMALL,
                        ),
                        Text(
                          '(' + _sectorItemOwnerLabel(si) + ')',
                          textAlign: TextAlign.center,
                          style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XXSMALL,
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

      return mineWidgets;
    } else {
      return [];
    }
  }

  List<Widget> getAdventureWidgets() {
    Sector sector = game.currentSector;

    double imgSize = getImgSize();

    List<Widget> widgets = [];

    if (sector.adventureType.isNotEmpty) {
      widgets.add(
        Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Text(Constants.ADVENTURE_TYPE_NAMES[sector.adventureType]!.toUpperCase(), style: getLabelTextStyle()),
            SizedBox(height: app.standardPadding * .25),
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showCustomWidgetDialog(AdventureWidget(sector.adventureType), app.stageContentWidth * .8, app.stageContentHeight * .9);
                },
                child: Container(
                  width: imgSize * 1.75,
                  margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                  //color: Colors.green,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Container(
                        width: imgSize,
                        height: imgSize,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.white54),
                        ),
                        child: Image.asset('assets/images/adventures/' + sector.adventureType + '.png', fit: BoxFit.fill),
                      ),
                      SizedBox(height: app.standardPadding * .5),
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      );
    }

    return widgets;
  }

  List<Widget> getCustomSectorItemWidgets() {
    double imgSize = getImgSize();

    List<SectorItem> customSectorItems = getVisibleCustomSectorItems();

    if (customSectorItems.isNotEmpty) {
      List<Widget> customWidgets = [];

      for (SectorItem si in customSectorItems) {
        String name = si.getCustomItemName(game);
        String img = si.getCustomItemImage(game);

        customWidgets.add(
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text(name.toUpperCase(), style: getLabelTextStyle()),
              SizedBox(height: app.standardPadding * .25),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    si.customItemOnClick(game);
                  },
                  child: Container(
                    width: imgSize * 1.75,
                    margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        Container(
                          width: imgSize,
                          height: imgSize,
                          decoration: BoxDecoration(
                            border: Border.all(width: 1.0, color: Colors.white54),
                          ),
                          child: Image.asset(img, fit: BoxFit.fill),
                        ),
                        SizedBox(height: app.standardPadding * .5),
                        if (si.getSectorDisplayInfo(game).isNotEmpty)
                          Text(
                            si.getSectorDisplayInfo(game),
                            textAlign: TextAlign.center,
                            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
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

      return customWidgets;
    } else {
      return [];
    }
  }

  List<Widget> getPveObjectiveWidgets() {
    Sector sector = game.currentSector;
    double imgSize = getImgSize();

    List<Widget> widgets = [];

    for (SectorItem si in sector.pveObjectives) {
      widgets.add(
        Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Text(si.pveObjectiveName.toUpperCase(), style: getLabelTextStyle()),
            SizedBox(height: app.standardPadding * .25),
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  String objectiveName = si.pveObjectiveName.toUpperCase();
                  int attackTurns = game.galaxy.getIntProperty('turnsToAttack');
                  int fuelCost = max(1, game.galaxy.getIntProperty('pveObjectiveFuelPerAttack', 1));
                  app.showSimpleDialog(
                    objectiveName,
                    'Hostile forces are using this sector as a fortified threat hub.\n\nSTRUCTURE INTEGRITY: ${si.itemCount}\n\n'
                        'Each attack requires fighters, $fuelCost fuel, and $attackTurns turns. The base returns fire against your shields and fighters. '
                        'Clearing it pays PvE credits and XP.',
                    ['ATTACK', 'CLOSE'],
                    (btn) {
                      if (btn == 'ATTACK') {
                        app.galaxyManager.destroySectorItem(game.activeGalaxyID, game.activePlayerID, game.currentSectorNumber, game.player.currentShipID, si.sectorItemID, (result) async {
                          bool attackApplied = false;
                          if (result.startsWith('DAMAGED|')) {
                            List<String> resultParts = result.split('|');
                            si.itemCount = int.parse(resultParts[2]);
                            int shieldsLost = resultParts.length > 3 ? int.parse(resultParts[3]) : 0;
                            int fightersLost = resultParts.length > 4 ? int.parse(resultParts[4]) : 0;
                            app.showFlushbarMessage(
                              '$objectiveName DAMAGED. INTEGRITY: ${si.itemCount}. RETURN FIRE: $shieldsLost SHIELDS / $fightersLost FIGHTERS LOST.',
                            );
                            attackApplied = true;
                          } else if (result == ProtocolCodes.SUCCESS || result.startsWith('CLEARED')) {
                            game.currentSector.removeSectorItem(si.sectorItemID);
                            if (result.startsWith('CLEARED|')) {
                              List<String> resultParts = result.split('|');
                              int shieldsLost = resultParts.length > 4 ? int.parse(resultParts[4]) : 0;
                              int fightersLost = resultParts.length > 5 ? int.parse(resultParts[5]) : 0;
                              app.showFlushbarMessage(
                                '$objectiveName CLEARED. PVE BOUNTY PAID. RETURN FIRE: $shieldsLost SHIELDS / $fightersLost FIGHTERS LOST.',
                              );
                              attackApplied = true;
                            } else {
                              app.showFlushbarMessage('$objectiveName IS ALREADY CLEARED.');
                            }
                          } else if (result == 'NOFIGHTERS') {
                            app.showFlushbarMessage('YOU NEED FIGHTERS TO ATTACK A HOSTILE BASE.');
                          } else if (result == 'NOFUEL') {
                            app.showFlushbarMessage('YOU NEED AT LEAST $fuelCost FUEL TO ATTACK A HOSTILE BASE.');
                          } else {
                            app.showFlushbarMessage('UNABLE TO ATTACK OBJECTIVE.');
                          }

                          if (attackApplied) {
                            game.player.turnsLeft -= attackTurns;
                            await game.refreshOwnedShipFromServer(game.player.currentShipID);
                          }

                          _refreshPveMapData().whenComplete(app.notifier.rebuildStage);
                        });
                      }
                    },
                  );
                },
                child: Container(
                  width: imgSize * 1.75,
                  margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Container(
                        width: imgSize,
                        height: imgSize,
                        decoration: BoxDecoration(
                          border: Border.all(width: 2.0, color: Colors.redAccent),
                        ),
                        child: Image.asset(si.pveObjectiveImage, fit: BoxFit.fill),
                      ),
                      SizedBox(height: app.standardPadding * .5),
                      Text('THREAT HUB', textAlign: TextAlign.center, style: TextStyles.TEXT_SMALL.copyWith(color: Colors.redAccent)),
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      );
    }

    return widgets;
  }

  Widget getSectorContentWidget() {
    List<Widget> things = [
      getPortWidget(),
      for (Widget w in getPlanetWidgets()) w,
      for (Widget w in getShipWidgets()) w,
      for (Widget w in getPveObjectiveWidgets()) w,
      for (Widget w in getMineWidgets()) w,
      for (Widget w in getFighterWidgets()) w,
      for (Widget w in getBeaconWidgets()) w,
      for (Widget w in getAdventureWidgets()) w,
      for (Widget w in getCustomSectorItemWidgets()) w,
    ];

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        if (_hasVisiblePveThreat)
          Container(
            margin: EdgeInsets.only(top: app.standardPadding, bottom: app.standardPadding),
            padding: EdgeInsets.all(app.standardPadding * .5),
            decoration: BoxDecoration(
              border: Border.all(width: 1.0, color: Colors.redAccent),
              color: Colors.black.withOpacity(.35),
            ),
            child: Text(_pveThreatLabel, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.redAccent)),
          ),
        Container(
          width: app.stageContentWidth * (app.portraitDisplay ? .98 : .94),
          margin: EdgeInsets.only(top: _hasVisiblePveThreat ? app.standardPadding : app.standardPadding * 2),
          child: Wrap(
            alignment: WrapAlignment.center,
            runAlignment: WrapAlignment.start,
            crossAxisAlignment: WrapCrossAlignment.start,
            runSpacing: app.portraitDisplay ? app.standardPadding * 2 : app.standardPadding * 3,
            children: things,
          ),
        ),
      ],
    );
  }

  bool isThereAnAlienThatDislikesPlayer() {
    game.sectorBusinessCheckSectorNumber = game.currentSectorNumber;

    if (game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentSectorNumber == game.currentSectorNumber) {
      for (Ship ship in game.currentSectorShips) {
        if (ship.isAlienPilotedShip()) {
          AlienClass alienClass = ship.getAlienClassForShip();

          if (alienClass.classDislikesPlayer(game.player, true)) {
            return true;
          }
        }
      }
    }

    return false;
  }

  bool isThereAnAlienThatIsNeutralToPlayer() {
    game.sectorBusinessCheckSectorNumber = game.currentSectorNumber;

    if (game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentSectorNumber == game.currentSectorNumber) {
      for (Ship ship in game.currentSectorShips) {
        if (ship.isAlienPilotedShip()) {
          AlienClass alienClass = ship.getAlienClassForShip();

          if (!alienClass.classLikesPlayer(game.player) && !alienClass.classDislikesPlayer(game.player, true)) {
            return true;
          }
        }
      }
    }

    return false;
  }

  bool isThereAnAlienThatLikesPlayer() {
    game.sectorBusinessCheckSectorNumber = game.currentSectorNumber;

    if (game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentSectorNumber == game.currentSectorNumber) {
      for (Ship ship in game.currentSectorShips) {
        if (ship.isAlienPilotedShip()) {
          AlienClass alienClass = ship.getAlienClassForShip();

          if (alienClass.classLikesPlayer(game.player)) {
            return true;
          }
        }
      }
    }

    return false;
  }

  bool isTherePirateShipInSector() {
    game.sectorBusinessCheckSectorNumber = game.currentSectorNumber;

    if (game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentSectorNumber == game.currentSectorNumber) {
      for (Ship ship in game.currentSectorShips) {
        if (ship.isPirateShip) {
          return true;
        }
      }
    }

    return false;
  }

  bool isTherePoliceShipInSector() {
    game.sectorBusinessCheckSectorNumber = game.currentSectorNumber;

    if (game.player.currentShip.currentPortID == 0 && game.player.currentShip.currentPlanetID == 0 && game.player.currentShip.currentSectorNumber == game.currentSectorNumber) {
      for (Ship ship in game.currentSectorShips) {
        if (ship.isPoliceShip) {
          return true;
        }
      }
    }

    return false;
  }

  Future doHostileAttack(Ship attackingShip) async {
    game.attackShip(attackingShip.shipID, game.player.currentShipID, attackingShip.fighters, true, (result) {
      if (result == ProtocolCodes.FAILURE) {
        app.showFlushbarMessage('HOSTILE SHIP UNABLE TO ATTACK');
        app.notifier.rebuildAll();
        return;
      }

      List<String> rarr = result.split(Constants.TW_SEPARATOR);

      String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
      ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

      String attackReport = rarr[0];
      String attackerResult = sar.attackerResult;
      String defenderResult = sar.defenderResult;
      bool attackerDefeated = attackerResult == 'KILLED' || attackerResult == 'PODDED' || attackerResult == 'DISABLED' || attackerResult == 'DESTROYED';
      bool defenderDefeated = defenderResult == 'KILLED' || defenderResult == 'PODDED' || defenderResult == 'DISABLED' || defenderResult == 'DESTROYED';
      String outcomeTitle = defenderDefeated && !attackerDefeated
          ? 'YOU WERE DEFEATED'
          : attackerDefeated && !defenderDefeated
              ? 'ATTACKER DEFEATED'
              : attackerDefeated && defenderDefeated
                  ? 'MUTUAL DAMAGE'
                  : 'BOTH SIDES SURVIVED';
      Color outcomeColor = defenderDefeated && !attackerDefeated
          ? Colors.red
          : attackerDefeated && !defenderDefeated
              ? Colors.green
              : Colors.orange;

      game.customWidgetOverlay = BattleReportWidget(
        title: 'YOU HAVE BEEN ATTACKED!',
        width: app.stageContentWidth * .85,
        height: app.stageContentHeight * .85,
        reportData: attackReport,
        sectorEntryReport: true,
        img: 'assets/images/launchship.png',
        buttons: const ['DONE'],
        outcomeTitle: outcomeTitle,
        outcomeColor: outcomeColor,
        viewReportCompleteFn: (btn) async {
          if (btn == 'DONE') {
            if (defenderResult == 'SAFE') {
              // get updated ship
              Ship updatedDefenderShip = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
              game.player.ships[game.player.currentShipID] = updatedDefenderShip;

              if (attackerResult == 'SAFE') {
                // whether other ship was scanned or not, we do not know updated data until we rescan it
              } else {
                // attacker was destroyed or podded, so remove them from the ship list
                game.currentSectorShips.removeWhere((s) => s.shipID == attackingShip.shipID);
                game.currentSector.navHaz += 3;
                if (game.currentSector.navHaz > 100) {
                  game.currentSector.navHaz = 100;
                }
              }
            } else if (defenderResult == 'PODDED') {
              game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
              game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
              game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
            } else if (defenderResult == 'KILLED') {
              game.gameOver = true;
              app.user.galaxies.remove(game.activeGalaxyID);
              if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
                app.user.galaxies.add(game.activeGalaxyID * -1);
              }
              app.closePopups();
            }

            app.notifier.rebuildAll();
          }
        },
      );
      game.showingCustomWidgetOverlay = true;
      app.notifier.rebuildAll();
    });
  }

  void showHostileAttackCountdown(Ship attackingShip) {
    int delayMs = game.galaxy.getIntProperty('alienActionDelayMs');
    int seconds = (delayMs / 1000).ceil();
    String hostileName = attackingShip.isPirateShip
        ? attackingShip.owningPlayerName.toUpperCase()
        : 'THE ${attackingShip.getAlienClassForShip().alienClassName.toUpperCase()}';

    app.showFlushbarMessage(
      '$hostileName IS PREPARING TO ATTACK IN APPROXIMATELY $seconds SECOND${seconds == 1 ? '' : 'S'} — WARP AWAY NOW TO FLEE!',
    );

    for (int remaining = seconds; remaining > 0; remaining--) {
      Future.delayed(Duration(seconds: seconds - remaining), () {
        if (mounted && game.currentSectorShips.any((s) => s.shipID == attackingShip.shipID)) {
          app.showBanner('HOSTILE ATTACK IN $remaining...');
        }
      });
    }
    Future.delayed(Duration(milliseconds: delayMs), () {
      if (mounted && game.currentSectorShips.any((s) => s.shipID == attackingShip.shipID)) {
        app.clearBanner();
      }
    });
  }

  void doSectorEntryBusiness() {
// let popups open or close (150ms is enough), before deciding whether to continue
    // we do NOT do alien attacks while popups are on the screen
    Future.delayed(Duration(milliseconds: 500), () {
      if (!app.arePopupsOrDialogsOnScreen()) {
        if (isTherePirateShipInSector()) {
          int sectorNumberBeforeFuture = game.currentSectorNumber;
          Ship warningShip = game.currentSectorShips.firstWhere((ship) => ship.isPirateShip, orElse: () => Ship());
          bool pirateWillAttack = game.rnd.nextInt(100) >= 50;
          if (pirateWillAttack && warningShip.isValid && game.alienAttackSectorNumber != sectorNumberBeforeFuture && !game.player.currentShip.hasInventory('crewDiplomat') && !game.currentSector.isImperialSpace && !game.currentSector.safeZone) {
            game.alienAttackSectorNumber = sectorNumberBeforeFuture;
            showHostileAttackCountdown(warningShip);
          }

          Future.delayed(Duration(milliseconds: game.galaxy.getIntProperty('alienActionDelayMs')), () {
            // make sure we are still on the screen and that new popups haven't come back on
            if (mounted && !app.arePopupsOrDialogsOnScreen()) {
              // make sure that if we ARE still on the screen, that our sector number is the same as the sector number that triggered the future,
              // and that it hasn't already attacked from another future triggered for this sector
              if (game.sectorBusinessCheckSectorNumber == sectorNumberBeforeFuture && sectorNumberBeforeFuture != game.alienLastAttackedInSectorNumber) {
                game.alienLastAttackedInSectorNumber = sectorNumberBeforeFuture;

                List<String> shipsToMove = [];

                Ship firstPirateShip = Ship();
                List<Ship> pirateShips = [];

                for (Ship ship in game.currentSectorShips) {
                  if (ship.isPirateShip) {
                    pirateShips.add(ship);
                  }
                }

                if (pirateShips.isNotEmpty) {
                  firstPirateShip = pirateShips.first;
                  if (!pirateWillAttack) {
                    shipsToMove.addAll(pirateShips.map((ship) => ship.shipID.toString()));
                  }
                }

                if (shipsToMove.isNotEmpty) {
                  app.galaxyManager.alienShipsWarpedAway(game.activeGalaxyID, game.currentSectorNumber, shipsToMove.join('_'), (result) {
                    if (result == ProtocolCodes.SUCCESS) {
                      game.currentSectorShips.removeWhere((s) => shipsToMove.contains(s.shipID.toString()));
                      app.showFlushbarMessage(firstPirateShip.shipName.toUpperCase() + ' SHIP WARPS AWAY!');
                      app.notifier.rebuildAll();
                    }
                  });
                } else if (firstPirateShip.isValid &&
                    !game.player.currentShip.hasInventory('crewDiplomat') &&
                    !game.currentSector.isImperialSpace &&
                    !game.currentSector.safeZone) {
                  doHostileAttack(firstPirateShip);
                }
              }
            }
          });
        } else if (isTherePoliceShipInSector()) {
          int sectorNumberBeforeFuture = game.currentSectorNumber;

          Future.delayed(Duration(milliseconds: game.galaxy.getIntProperty('alienActionDelayMs')), () {
            // make sure we are still on the screen and that new popups haven't come back on
            if (mounted && !app.arePopupsOrDialogsOnScreen()) {
              // make sure that if we ARE still on the screen, that our sector number is the same as the sector number that triggered the future,
              // and that it hasn't already attacked from another future triggered for this sector
              if (game.sectorBusinessCheckSectorNumber == sectorNumberBeforeFuture && sectorNumberBeforeFuture != game.alienLastAttackedInSectorNumber) {
                game.alienLastAttackedInSectorNumber = sectorNumberBeforeFuture;

                List<String> shipsToMove = [];

                Ship firstPoliceShip = Ship();

                for (Ship ship in game.currentSectorShips) {
                  if (ship.isPoliceShip) {
                    firstPoliceShip = ship;

                    if (!game.player.isEvil) {
                      // If the player is not evil, police move 25% of the time
                      if (game.rnd.nextInt(100) < 25) {
                        shipsToMove.add(ship.shipID.toString());
                      }
                    }
                    // If the player is evil, do nothing (police will not move)
                  }
                }

                if (shipsToMove.isNotEmpty) {
                  app.galaxyManager.alienShipsWarpedAway(game.activeGalaxyID, game.currentSectorNumber, shipsToMove.join('_'), (result) {
                    if (result == ProtocolCodes.SUCCESS) {
                      game.currentSectorShips.removeWhere((s) => shipsToMove.contains(s.shipID.toString()));
                      app.showFlushbarMessage(firstPoliceShip.shipName.toUpperCase() + ' SHIP WARPS AWAY!');
                      app.notifier.rebuildAll();
                    }
                  });
                }
              }
            }
          });
        } else {
          // once the aliens have attacked, we don't keep attacking
          if (game.currentSectorNumber != game.alienLastAttackedInSectorNumber) {
            // if alien already attacked us in this sector, don't attack again during a rebuild
            if (isThereAnAlienThatDislikesPlayer()) {
              int sectorNumberBeforeFuture = game.currentSectorNumber;
              Ship warningShip = game.currentSectorShips.firstWhere(
                (ship) => ship.isAlienPilotedShip() && ship.getAlienClassForShip().classDislikesPlayer(game.player, true),
                orElse: () => Ship(),
              );
              int hostileActionRoll = game.rnd.nextInt(100);
              int attackThreshold = game.player.currentShip.hasInventory('crewCaptain') ? 25 : 50;
              if (hostileActionRoll < attackThreshold && warningShip.isValid && game.alienAttackSectorNumber != sectorNumberBeforeFuture && !game.player.currentShip.hasInventory('crewDiplomat') && !game.player.currentShip.hasInventory('artifactCosmicResonator') && !game.currentSector.isImperialSpace && !game.currentSector.safeZone) {
                game.alienAttackSectorNumber = sectorNumberBeforeFuture;
                showHostileAttackCountdown(warningShip);
              }

              Future.delayed(Duration(milliseconds: game.galaxy.getIntProperty('alienActionDelayMs')), () {
                // make sure we are still on the screen and that new popups haven't come back on
                if (mounted && !app.arePopupsOrDialogsOnScreen()) {
                  // make sure that if we ARE still on the screen, that our sector number is the same as the sector number that triggered the future,
                  // and that it hasn't already attacked from another future triggered for this sector
                  if (game.sectorBusinessCheckSectorNumber == sectorNumberBeforeFuture && sectorNumberBeforeFuture != game.alienLastAttackedInSectorNumber) {
                    game.alienLastAttackedInSectorNumber = sectorNumberBeforeFuture;

                    // ships that don't like you will fire 50% of the time, move 25% of the time, and hail you 20% of the time
                    int rnd = hostileActionRoll;

                    if (rnd < (game.player.currentShip.hasInventory('crewCaptain') ? 25 : 50)) {
                      int attackingShipID = 0;
                      Ship attackingShip = Ship();

                      for (Ship ship in game.currentSectorShips) {
                        if (ship.isAlienPilotedShip()) {
                          AlienClass alienClass = ship.getAlienClassForShip();

                          if (alienClass.classDislikesPlayer(game.player, true)) {
                            attackingShipID = ship.shipID;
                            attackingShip = ship;
                          }
                        }
                      }

                      if (attackingShipID > 0) {
                        if (!game.player.currentShip.hasInventory('crewDiplomat') && !game.currentSector.isImperialSpace && !game.currentSector.safeZone) {
                          if (!game.player.currentShip.hasInventory('artifactCosmicResonator')) {
                            doHostileAttack(attackingShip);
                          }
                        }
                      }
                    } else if (rnd < (game.player.currentShip.hasInventory('crewCaptain') ? 50 : 75)) {
                      List<String> shipsToMove = [];

                      Ship firstAlienShip = Ship();

                      for (Ship ship in game.currentSectorShips) {
                        if (ship.isAlienPilotedShip()) {
                          AlienClass alienClass = ship.getAlienClassForShip();

                          if (!alienClass.classLikesPlayer(game.player) && !alienClass.classDislikesPlayer(game.player, true)) {
                            int movePct = 40;

                            if (alienClass.isPassive) {
                              movePct = 45;
                            } else if (alienClass.isAggressive) {
                              movePct = 35;
                            }

                            if (!alienClass.wandersMap) {
                              movePct += 10;
                            }

                            if (game.rnd.nextInt(100) < movePct) {
                              firstAlienShip = ship;
                              shipsToMove.add(ship.shipID.toString());
                            }
                          }
                        }
                      }

                      if (shipsToMove.isNotEmpty) {
                        app.galaxyManager.alienShipsWarpedAway(game.activeGalaxyID, game.currentSectorNumber, shipsToMove.join('_'), (result) {
                          if (result == ProtocolCodes.SUCCESS) {
                            game.currentSectorShips.removeWhere((s) => shipsToMove.contains(s.shipID.toString()));
                            app.showFlushbarMessage('THE ' + firstAlienShip.getAlienClassForShip().alienClassName.toUpperCase() + ' SHIP WARPS AWAY!');
                            app.notifier.rebuildAll();
                          }
                        });
                      }
                    } else {
                      Ship firstAlienShip = Ship();

                      for (Ship ship in game.currentSectorShips) {
                        if (ship.isAlienPilotedShip()) {
                          AlienClass alienClass = ship.getAlienClassForShip();

                          if (alienClass.classDislikesPlayer(game.player, true)) {
                            firstAlienShip = ship;
                          }
                        }
                      }

                      if (game.rnd.nextInt(100) < 20 && firstAlienShip.shipID > 0) {
                        app.showCustomWidgetDialog(AlienCommunicationWidget(firstAlienShip, firstAlienShip.getAlienClassForShip(), true), app.stageContentWidth * .8, app.stageContentHeight * .8, true);
                      }
                    }
                  }
                }
              });
            } else if (isThereAnAlienThatIsNeutralToPlayer()) {
              int sectorNumberBeforeFuture = game.currentSectorNumber;

              Future.delayed(Duration(milliseconds: game.galaxy.getIntProperty('alienActionDelayMs')), () {
                // make sure we are still on the screen and that new popups haven't come back on
                if (mounted && !app.arePopupsOrDialogsOnScreen()) {
                  // make sure that if we ARE still on the screen, that our sector number is the same as the sector number that triggered the future,
                  // and that it hasn't already attacked from another future triggered for this sector
                  if (game.sectorBusinessCheckSectorNumber == sectorNumberBeforeFuture && sectorNumberBeforeFuture != game.alienLastAttackedInSectorNumber) {
                    game.alienLastAttackedInSectorNumber = sectorNumberBeforeFuture;

                    List<String> shipsToMove = [];

                    Ship firstAlienShip = Ship();

                    for (Ship ship in game.currentSectorShips) {
                      if (ship.isAlienPilotedShip()) {
                        AlienClass alienClass = ship.getAlienClassForShip();

                        if (!alienClass.classLikesPlayer(game.player) && !alienClass.classDislikesPlayer(game.player, true)) {
                          int movePct = 15;

                          if (alienClass.isPassive) {
                            movePct = 20;
                          } else if (alienClass.isAggressive) {
                            movePct = 10;
                          }

                          if (!alienClass.wandersMap) {
                            movePct += 10;
                          }

                          if (game.rnd.nextInt(100) < movePct) {
                            shipsToMove.add(ship.shipID.toString());
                            firstAlienShip = ship;
                          }
                        }
                      }
                    }

                    if (shipsToMove.isNotEmpty) {
                      app.galaxyManager.alienShipsWarpedAway(game.activeGalaxyID, game.currentSectorNumber, shipsToMove.join('_'), (result) {
                        if (result == ProtocolCodes.SUCCESS) {
                          game.currentSectorShips.removeWhere((s) => shipsToMove.contains(s.shipID.toString()));
                          app.showFlushbarMessage('THE ' + firstAlienShip.getAlienClassForShip().alienClassName.toUpperCase() + ' SHIP WARPS AWAY!');
                          app.notifier.rebuildAll();
                        }
                      });
                    } else {
                      if (game.rnd.nextInt(100) < 20) {
                        if (!firstAlienShip.isValid) {
                          for (Ship ship in game.currentSectorShips) {
                            if (ship.isAlienPilotedShip()) {
                              AlienClass alienClass = ship.getAlienClassForShip();

                              if (!alienClass.classLikesPlayer(game.player) && !alienClass.classDislikesPlayer(game.player, true)) {
                                firstAlienShip = ship;
                                break;
                              }
                            }
                          }
                        }
                        if (firstAlienShip.shipID > 0) {
                          app.showCustomWidgetDialog(AlienCommunicationWidget(firstAlienShip, firstAlienShip.getAlienClassForShip(), true), app.stageContentWidth * .8, app.stageContentHeight * .8, true);
                        }
                      }
                    }
                  }
                }
              });
            } else if (isThereAnAlienThatLikesPlayer()) {
              int sectorNumberBeforeFuture = game.currentSectorNumber;

              Future.delayed(Duration(milliseconds: game.galaxy.getIntProperty('alienActionDelayMs')), () {
                // make sure we are still on the screen and that new popups haven't come back on
                if (mounted && !app.arePopupsOrDialogsOnScreen()) {
                  // make sure that if we ARE still on the screen, that our sector number is the same as the sector number that triggered the future,
                  // and that it hasn't already attacked from another future triggered for this sector
                  if (game.sectorBusinessCheckSectorNumber == sectorNumberBeforeFuture && sectorNumberBeforeFuture != game.alienLastAttackedInSectorNumber) {
                    game.alienLastAttackedInSectorNumber = sectorNumberBeforeFuture;

                    List<String> shipsToMove = [];

                    Ship firstAlienShip = Ship();

                    for (Ship ship in game.currentSectorShips) {
                      if (ship.isAlienPilotedShip()) {
                        AlienClass alienClass = ship.getAlienClassForShip();

                        firstAlienShip = ship;

                        if (alienClass.classLikesPlayer(game.player)) {
                          int movePct = 15;

                          if (alienClass.isPassive) {
                            movePct = 20;
                          } else if (alienClass.isAggressive) {
                            movePct = 10;
                          }

                          if (!alienClass.wandersMap) {
                            movePct += 10;
                          }

                          if (game.rnd.nextInt(100) < movePct) {
                            shipsToMove.add(ship.shipID.toString());
                          }
                        }
                      }
                    }

                    shipsToMove = [];

                    if (shipsToMove.isNotEmpty) {
                      app.galaxyManager.alienShipsWarpedAway(game.activeGalaxyID, game.currentSectorNumber, shipsToMove.join('_'), (result) {
                        if (result == ProtocolCodes.SUCCESS) {
                          game.currentSectorShips.removeWhere((s) => shipsToMove.contains(s.shipID.toString()));
                          app.showFlushbarMessage('THE ' + firstAlienShip.getAlienClassForShip().alienClassName.toUpperCase() + ' SHIP WARPS AWAY!');
                          app.notifier.rebuildAll();
                        }
                      });
                    } else {
                      if (game.rnd.nextInt(100) < 20) {
                        if (!firstAlienShip.isValid) {
                          for (Ship ship in game.currentSectorShips) {
                            if (ship.isAlienPilotedShip()) {
                              AlienClass alienClass = ship.getAlienClassForShip();

                              if (alienClass.classLikesPlayer(game.player)) {
                                firstAlienShip = ship;
                                break;
                              }
                            }
                          }
                        }

                        if (firstAlienShip.shipID > 0) {
                          app.showCustomWidgetDialog(AlienCommunicationWidget(firstAlienShip, firstAlienShip.getAlienClassForShip(), true), app.stageContentWidth * .8, app.stageContentHeight * .8, true);
                        }
                      }
                    }
                  }
                }
              });
            }
          }
        }
      }
    });
  }

  void doPhotonMissileTimerUpdate([bool updateState = true]) {
    if (!mounted) {
      return;
    }

    if (game.currentSector.photonMissileDisruptionInEffect) {
      setState(() {});

      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });
    } else {
      if (updateState) {
        setState(() {});
      }

      Future.delayed(Duration(milliseconds: 5000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate(false);
      });
    }
  }

  List<Widget> getWarpWidgets(Sector sector) {
    List<Widget> widgets = [];

    int turnsNeeded = game.player.currentShip.turnsNeededToWarp;
    int fuelNeeded = game.player.currentShip.stealthModeEnabled ? game.galaxy.getIntProperty('stealthMovementFuelCost') : 0;
    bool canWarp = game.player.turnsLeft >= turnsNeeded;

    for (Warp warp in sector.warps) {
      String warpSectorNumber = warp.getOtherSectorNumber(game.currentSectorNumber).toString();

      Color bgColor = Constants.BUTTON_COLOR;
      Color bgColorDark = bgColor.withAlpha(100);

      if (!game.isSectorExplored(warp.sectorNumberTo)) {
        bgColor = Colors.red;
        bgColorDark = bgColor.withAlpha(100);
      } else if (warp.warpType == Constants.WARP_TYPE_WORMHOLE) {
        bgColor = Colors.blue;
        bgColorDark = bgColor.withAlpha(100);
      }

      widgets.add(
        MouseRegion(
          cursor: canWarp ? SystemMouseCursors.click : SystemMouseCursors.basic,
          onEnter: (event) {
            if (canWarp) {
              warpMousedOver = warp.warpID;
              setState(() {});
            }
          },
          onExit: (event) {
            warpMousedOver = 0;
            setState(() {});
          },
          child: GestureDetector(
            onTap: () async {
              if (canWarp) {
                if (game.currentSector.isThereAnActiveEnemyTractorBeam(game.player)) {
                  app.showSimpleDialog(
                      'CONFIRM',
                      game.currentSector.getActiveEnemyTractorBeamCount(game.player) == 1
                          ? 'There is 1 tractor beam active in this sector. You may be fired upon by ion cannons. Continue move attempt?'
                          : 'There are ' + game.currentSector.getActiveEnemyTractorBeamCount(game.player).toString() + ' tractor beams active in this sector. You may be fired upon by ion cannons. Continue move attempt?',
                      ['YES', 'NO'], (btn) {
                    if (btn == 'YES') {
                      warpShip(warp);
                    }
                  });
                } else {
                  // Nav Sentinel check - real-time server scan
                  if (game.player.currentShip.hasInventory('itemNavSentinel') &&
                      (game.player.currentShip.hasInventory('itemGravityScanner') || game.player.currentShip.hasInventory('itemSpectrographicScanner'))) {
                    int destSector = warp.getOtherSectorNumber(game.currentSectorNumber);
                    await app.galaxyManager.navSentinelScan(game.activeGalaxyID, game.player.currentShip.shipID, destSector, (result) {
                      if (result != null && result.startsWith('DANGER')) {
                        // Format: DANGER|hasSpectro|fighterCount|mineCount|navHaz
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
                          warningMsg = 'NAV SENTINEL ALERT — Sector #$destSector:\n• ${threats.join('\n• ')}\n\nProceed with caution?';
                        } else {
                          warningMsg = 'NAV SENTINEL ALERT — Anomaly detected in Sector #$destSector.\n\nProceed?';
                        }

                        app.showSimpleDialog('NAV SENTINEL', warningMsg, ['YES', 'NO'], (btn) {
                          if (btn == 'YES') {
                            warpShip(warp);
                          }
                        });
                      } else {
                        // CLEAR or failure - proceed normally
                        warpShip(warp);
                      }
                    });
                  } else {
                    warpShip(warp);
                  }
                }
              } else {
                app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING');
              }
            },
            child: Container(
              width: app.portraitDisplay ? app.mediumButtonWidth * .5 : app.mfd1Width * .13,
              height: app.portraitDisplay ? app.mediumButtonHeight * 1 : app.mfd1Height * 0.15,
              margin: app.portraitDisplay ? EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0) : EdgeInsets.fromLTRB(game.currentSector.warps.indexOf(warp) % 5 == 0 ? 0 : app.standardPadding, app.standardPadding, app.standardPadding, app.standardPadding),
              decoration: BoxDecoration(
                color: game.player.turnsLeft > 0 && !game.actionInProgress ? (warpMousedOver == warp.warpID ? bgColorDark : bgColor) : Constants.BUTTON_COLOR_DISABLED,
                border: warp.warpType == Constants.WARP_TYPE_STANDARD ? Border.all(width: 1.0, color: Colors.white) : Border.all(width: 1.0, color: Colors.red),
                borderRadius: BorderRadius.circular(2.0),
              ),
              child: Stack(
                clipBehavior: Clip.hardEdge,
                children: [
                  Positioned.fill(
                    child: Image.asset('assets/images/buttontexturesquare.png', fit: BoxFit.fill),
                  ),
                  Center(
                    child: Container(
                      width: double.infinity,
                      height: double.infinity,
                      margin: EdgeInsets.all(2),
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.black),
                      ),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: double.infinity,
                      height: double.infinity,
                      margin: EdgeInsets.all(4),
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                      ),
                    ),
                  ),
                  Center(
                    child: Text(
                      warp.warpType == Constants.WARP_TYPE_WORMHOLE ? '*$warpSectorNumber' : warpSectorNumber,
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : (warpSectorNumber.toString().length > 4 ? TextStyles.DISPLAY_TEXT_XXSMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                      textAlign: TextAlign.center,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  Widget getWarpListWidget(Sector sector) {
    List<Widget> warps = getWarpWidgets(sector);

    if (warps.length > 5) {
      return Column(
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              for (int i = 0; i < 5; i++) warps[i],
            ],
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              for (int i = 5; i < warps.length; i++) warps[i],
            ],
          ),
        ],
      );
    } else {
      return Row(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          for (Widget w in warps) w,
        ],
      );
    }
  }

  Future warpShip(Warp warp) async {
    if (game.actionInProgress) {
      return;
    }

    int fromSn = game.currentSectorNumber;
    int toSn = warp.getOtherSectorNumber(game.currentSectorNumber);

    game.moveShip(fromSn, toSn, false, false, null);
  }

  @override
  Widget build(BuildContext context) {
    int cnt = getNumberOfItemsInSector();

    game.newMapSectors.remove(game.currentSectorNumber);

    // this is the business that happens when a player enters the sector and is looking at the screen; they may seen an alien, and it may warp away, it may attack the player, it may
    // try to communicate, or rob the player, etc...; because there are so many places a ship can move (auto pilot, from star map, launching from a planet, etc..., we aren't always
    // on "this" screen after a move; in order to keep complexity down and have the sector entry business checks all throughout the code, we only run it when the player is
    // actually at the sector display screen, and no popup is on top; so they can move to a sector from the star map, and nothing will happen; but as soon as they come to this
    // screen, we will check for entry business. note that if the player LEAVES the screen, or another popup comes up, the check will not go forward; and another check will go
    // forward when he player finally comes back to the screen and stays on it.
    // NOTE: THIS MEANS THAT A PLAYER CAN ABUSE THE SYSTEM BY ONLY MOVING FROM THE STARMAP; IF WE SEE THAT HAPPENING TOO MUCH, WE WILL REWORK THINGS
    doSectorEntryBusiness();

    return Stack(
      fit: StackFit.expand,
      children: [
        Padding(
          padding: EdgeInsets.all(app.displayWidth * .005),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Text('SECTOR #' + game.currentSectorNumber.toString(), style: TextStyles.DISPLAY_TITLE),
              if (game.sectorEscalation.containsKey(game.currentSectorNumber) && game.sectorEscalation[game.currentSectorNumber]! > 0)
                Padding(
                  padding: EdgeInsets.only(top: app.standardPadding),
                  child: Text(
                    'Regional Escalation: ' + game.sectorEscalation[game.currentSectorNumber]!.toStringAsFixed(1),
                    style: TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.redAccent, fontWeight: FontWeight.bold),
                  ),
                ),
              SizedBox(height: app.displayHeight * (cnt > 5 ? .025 : .05)),
              Expanded(
                child: Scrollbar(
                  controller: _sectorScrollController,
                  thumbVisibility: true,
                  child: SingleChildScrollView(
                    controller: _sectorScrollController,
                    padding: EdgeInsets.only(
                      bottom: app.portraitDisplay ? app.standardPadding * 5 : app.standardPadding,
                    ),
                    child: Center(
                      child: getSectorContentWidget(),
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
        if (app.portraitDisplay)
          Positioned(
            left: 0,
            bottom: 0,
            width: app.displayWidth,
            height: app.standardPadding * 4,
            child: Container(
              width: app.displayWidth,
              height: app.standardPadding * 5,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  for (Widget w in getWarpWidgets(game.currentSector)) w,
                ],
              ),
            ),
          ),
        if (game.currentSector.navHaz > 0)
          Positioned(
            left: 5,
            top: 5,
            child: Container(
              width: app.displayHeight * .4,
              height: app.displayHeight * .35,
              alignment: Alignment.topLeft,
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  MouseRegion(
                    cursor: game.navHazExplored.contains(game.currentSectorNumber) || game.currentSector.navHazExplored ? SystemMouseCursors.basic : SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (game.navHazExplored.contains(game.currentSectorNumber) || game.currentSector.navHazExplored) {
                          app.showFlushbarMessage('YOU HAVE ALREADY EXPLORED THE NAVHAZ IN THIS SECTOR TODAY. YOU MAY TRY AGAIN TOMORROW.');
                        } else {
                          app.showCustomWidgetDialog(AdventureWidget('navhaz'), app.stageContentWidth * .8, app.stageContentHeight * .9);
                        }
                      },
                      child: SizedBox(
                        width: app.portraitDisplay ? app.displayWidth * .125 : app.displayHeight * .2,
                        height: app.portraitDisplay ? app.displayWidth * .125 : app.displayHeight * .2,
                        child: Image.asset('assets/images/spacedebris.png', fit: BoxFit.fill),
                      ),
                    ),
                  ),
                  Text('NavHaz: ' + (game.currentSector.navHaz > 100 ? '100.0' : game.currentSector.navHaz.toStringAsFixed(1)) + '%' + (game.navHazExplored.contains(game.currentSectorNumber) || game.currentSector.navHazExplored ? ' (🗸)' : ''),
                      style: app.portraitDisplay ? TextStyles.MFD_TEXT_MEDIUM : TextStyles.MFD_TEXT_SMALL.copyWith(color: Colors.redAccent)),
                ],
              ),
            ),
          ),
        if (game.currentSector.photonMissileDisruptionInEffect)
          Positioned(
            left: 5,
            top: game.currentSector.navHaz > 0 ? (app.displayHeight * .3) : 5,
            width: app.displayWidth * .3,
            height: app.displayWidth * .03,
            child: IgnorePointer(
              child: Container(
                width: app.displayWidth * .3,
                height: app.displayWidth * .025,
                color: Colors.red.withOpacity(1),
                padding: EdgeInsets.all(app.standardPadding),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayWidth * .04,
                      height: app.displayWidth * .04,
                      child: Image.asset('assets/images/photonmissile.png', fit: BoxFit.fill),
                    ),
                    Text(
                      '  PHOTON MISSILE IN EFFECT (' + game.currentSector.photonMissileDisruptionSecondsRemaining.toString() + 's)',
                      textAlign: TextAlign.left,
                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL,
                    ),
                  ],
                ),
              ),
            ),
          ),
        if (game.currentSector.isImperialSpace)
          Positioned(
            right: 5,
            top: 5,
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleMessageDialog('IMPERIAL SPACE',
                      'Imperial space regions are protected by Imperial Police at all times. Players may not deploy mines, attack other players, or undertake any combat actions in these zones. Likewise, may not leave abandoned ships in Imperial Space overnight!\n\nAdditionally, players with negative alignments or more than 99 fighters abord their ship are not welcome to stay in Imperial Space overnight, and will be towed. We do not want trouble around Terra!',
                      type: 'largeLandscapeDialog');
                },
                child: Container(
                  color: Colors.transparent,
                  child: Text('*** IMPERIAL SPACE *** 🛈', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ),
          ),
        if (game.currentSector.isProtectedSpace)
          Positioned(
            right: 5,
            top: 5,
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleMessageDialog('PROTECTED SPACE', 'Regions close to Imperial Space are patrolled by Imperial Police. Mine limits in these sectors are 10% of normal. And all deployed mines and fighters in these sectors are cleared out at Exturn.',
                      type: 'largeLandscapeDialog');
                },
                child: Container(
                  color: Colors.transparent,
                  child: Text('*** PROTECTED SPACE *** 🛈', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ),
          ),
        if (game.currentSector.safeZone)
          Positioned(
            right: 5,
            top: 5,
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleMessageDialog('SAFE ZONE',
                      'Safe zones are regions of space that are considered neutral by all species, and no agressions may be taken there. Players may not deploy mines, attack other players, or undertake any combat actions in these zones. Players may also not build, buy, or claim any planets or ports here.',
                      type: 'largeLandscapeDialog');
                },
                child: Container(
                  color: Colors.transparent,
                  child: Text('*** SAFE ZONE *** 🛈', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
            ),
          ),
        if (!game.currentSector.isImperialSpace && !game.currentSector.safeZone && game.player.currentShip.stealthModeEnabled)
          Positioned(
            left: 5,
            top: 5,
            child: Text('*** STEALTH MODE ENABLED ***' + (game.player.currentShip.stealthModeEnabled && game.player.currentShip.fuelHolds < game.galaxy.getIntProperty('stealthMovementFuelCost') ? '\n*** NOT ENOUGH FUEL ***' : ''),
                style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: game.player.currentShip.stealthModeEnabled && game.player.currentShip.fuelHolds < game.galaxy.getIntProperty('stealthMovementFuelCost') ? Colors.orange : Colors.white)),
          ),
        if (game.currentSectorShips.where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != game.activePlayerID && s.hasInventory('artifactGravitySphere')).isNotEmpty)
          Positioned(
            left: 5,
            bottom: app.portraitDisplay ? app.standardPadding * 2 : -8,
            child: Text('*** GRAVITY SPHERE PRESENT - MOVEMENT COSTS 25% REMAINING FUEL ***', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.orange)),
          ),
        if (game.currentSectorShips.where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != game.activePlayerID && (game.player.corporationID == 0 || s.owningCorporationID != game.player.corporationID) && s.hasInventory('artifactQuantumKey')).isNotEmpty)
          Positioned(
            left: 5,
            bottom: app.portraitDisplay ? app.standardPadding * 5 : 5,
            child: Text('*** QUANTUM KEY PRESENT - MOVEMENT COSTS 25% REMAINING CREDITS ***', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.orange)),
          ),
        if (game.currentSector.planets.length > game.galaxy.getIntProperty('maxPlanetsPerSector'))
          Positioned(
            right: 5,
            top: 5,
            child: Text('*** PLANET MAX EXCEEDED! ***', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
          ),
        if (game.currentSector.nearbyAdventure || game.currentSector.nearbyShip)
          Positioned(
            left: 5,
            bottom: 5,
            child: Container(
              width: app.displayWidth * .3,
              height: app.standardPadding * 3,
              color: Colors.black54,
              alignment: Alignment.centerLeft,
              child: Text(
                  game.currentSector.nearbyAdventure && game.currentSector.nearbyShip
                      ? '*** NEARBY ADVENTURE / SHIP DETECTED'
                      : game.currentSector.nearbyAdventure
                          ? '*** NEARBY ADVENTURE DETECTED!'
                          : '*** NEARBY SHIP DETECTED!',
                  style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
            ),
          ),
      ],
    );
  }
}
