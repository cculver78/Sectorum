import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/corporation_logo_widget.dart';

class SpectrographicScannerWidget extends StatelessWidget {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  late Sector scannedSector;
  List<String> actionButtons;
  Function(String)? actionCallbackFn;
  int turnsUsed;

  double rowHeight = 0;
  double colSm = 0;
  double colMd = 0;
  double colLg = 0;

  SpectrographicScannerWidget(this.scannedSector, {this.actionButtons = const [], this.actionCallbackFn, this.turnsUsed = 0});

  List<Widget> getNavHazRows(int cnt) {
    List<Widget> widgets = [];

    if (scannedSector.navHaz == 0) {
      return [];
    }

    cnt++;

    widgets.add(
      Container(
        padding: EdgeInsets.fromLTRB(0, app.standardPadding, 0, app.standardPadding),
        decoration: BoxDecoration(
          color: cnt.isOdd ? Colors.white10 : Colors.green.withOpacity(.1),
          border: Border(top: BorderSide(width: 1.0, color: Colors.white24)),
        ),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: colSm,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
              child: Text(
                cnt.toString() + '. ',
                textAlign: TextAlign.center,
                style: TextStyles.DISPLAY_TEXT_SMALL,
              ),
            ),
            Container(
              width: colSm,
              height: colSm,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
              decoration: BoxDecoration(
                border: Border.all(width: 1.0, color: Colors.white54),
              ),
              child: Image.asset('assets/images/adventures/navhaz.png', fit: BoxFit.fill),
            ),
            Container(
              width: colMd,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
              child: Text(
                'NAVHAZ',
                textAlign: TextAlign.left,
                style: TextStyles.DISPLAY_TEXT_SMALL,
              ),
            ),
            Container(
              width: colMd,
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
              child: Text(
                scannedSector.navHaz.toStringAsFixed(1) + '%',
                textAlign: TextAlign.left,
                style: TextStyles.DISPLAY_TEXT_SMALL,
              ),
            ),
            Container(),
          ],
        ),
      ),
    );

    return widgets;
  }

  List<Widget> getPortRows(int cnt) {
    if (scannedSector.port != null) {
      cnt++;

      return [
        Container(
          padding: EdgeInsets.fromLTRB(0, app.standardPadding, 0, app.standardPadding),
          decoration: BoxDecoration(
            color: cnt.isOdd ? Colors.white10 : Colors.green.withOpacity(.1),
            border: Border(top: BorderSide(width: 1.0, color: Colors.white24)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    width: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      cnt.toString() + '. ',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colSm,
                    height: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      scannedSector.port!.portName.toString(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      scannedSector.port!.portClassification,
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  if (app.landscapeDisplay)
                    Expanded(
                      child: Container(
                        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'SHIPS DOCKED: ' + scannedSector.port!.numberOfShipsAtPort.toString(),
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            Text(
                              'OWNING PLAYER: NONE',
                              softWrap: true,
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
              if (app.portraitDisplay)
                Container(
                  margin: EdgeInsets.all(app.standardPadding),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'SHIPS DOCKED: ' + scannedSector.port!.numberOfShipsAtPort.toString(),
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      Text(
                        'OWNING PLAYER: NONE',
                        softWrap: true,
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                    ],
                  ),
                ),
            ],
          ),
        ),
      ];
    }

    return [];
  }

  List<Widget> getPlanetRows(int cnt) {
    List<Widget> planets = [];

    for (Planet p in scannedSector.planets) {
      cnt++;

      planets.add(
        Container(
          padding: EdgeInsets.fromLTRB(0, app.standardPadding, 0, app.standardPadding),
          decoration: BoxDecoration(
            color: cnt.isOdd ? Colors.white10 : Colors.green.withOpacity(.1),
            border: Border(top: BorderSide(width: 1.0, color: Colors.white24)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    width: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      cnt.toString() + '. ',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colSm,
                    height: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Image.asset(p.planetClass.image, fit: BoxFit.fill),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      p.planetName.toUpperCase(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      'CLASS ' + p.planetClassKey.toUpperCase(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  if (app.landscapeDisplay)
                    Expanded(
                      child: Container(
                        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'OWNING PLAYER: ' + (p.owningPlayerID > 0 ? p.owningPlayerName.toUpperCase() : 'NONE'),
                              softWrap: true,
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            if (p.owningCorporationID > 0)
                              Row(
                                children: [
                                  Text(
                                    'OWNING CORPORATION: ' + p.owningCorporationName.toUpperCase(),
                                    softWrap: true,
                                    textAlign: TextAlign.left,
                                    style: TextStyles.DISPLAY_TEXT_XSMALL,
                                  ),
                                  if (p.hasCustomLogo)
                                    Padding(
                                      padding: EdgeInsets.only(left: app.standardPadding),
                                      child: CorporationLogoWidget(
                                        galaxyID: game.activeGalaxyID,
                                        corporationID: p.owningCorporationID,
                                        hasCustomLogo: p.hasCustomLogo,
                                        customLogoRevision: p.customLogoRevision,
                                        size: TextStyles.XS_FONT_SIZE * 2,
                                      ),
                                    ),
                                ],
                              ),
                            Text(
                              'SHIPS ON GROUND: ' + p.numberOfShipsOnPlanet.toString(),
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            Text(
                              'CITADEL LEVEL: ' + p.citadelLevel.toString(),
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            if (p.citadelLevel >= 1)
                              Text(
                                'VAULT: YES',
                                textAlign: TextAlign.left,
                                style: TextStyles.DISPLAY_TEXT_XSMALL,
                              ),
                            if (p.citadelLevel >= 2)
                              Text(
                                'FIGHTERS: YES',
                                textAlign: TextAlign.left,
                                style: TextStyles.DISPLAY_TEXT_XSMALL,
                              ),
                            if (p.citadelLevel >= 3)
                              Text(
                                'ION CANNONS: YES',
                                textAlign: TextAlign.left,
                                style: TextStyles.DISPLAY_TEXT_XSMALL,
                              ),
                            if (p.citadelLevel >= 5)
                              Text(
                                'PLANETARY SHIELDS: YES',
                                textAlign: TextAlign.left,
                                style: TextStyles.DISPLAY_TEXT_XSMALL,
                              ),
                            if (p.citadelLevel >= 6)
                              Text(
                                'TRACTOR BEAM: YES',
                                textAlign: TextAlign.left,
                                style: TextStyles.DISPLAY_TEXT_XSMALL,
                              ),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
              if (app.portraitDisplay)
                Container(
                  margin: EdgeInsets.all(app.standardPadding),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'OWNING PLAYER: ' + (p.owningPlayerID > 0 ? p.owningPlayerName.toUpperCase() : 'NONE'),
                        softWrap: true,
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      if (p.owningCorporationID > 0)
                        Row(
                          children: [
                            Text(
                              'OWNING CORPORATION: ' + p.owningCorporationName.toUpperCase(),
                              softWrap: true,
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            if (p.hasCustomLogo)
                              Padding(
                                padding: EdgeInsets.only(left: app.standardPadding),
                                child: CorporationLogoWidget(
                                  galaxyID: game.activeGalaxyID,
                                  corporationID: p.owningCorporationID,
                                  hasCustomLogo: p.hasCustomLogo,
                                  customLogoRevision: p.customLogoRevision,
                                  size: TextStyles.XS_FONT_SIZE * 2,
                                ),
                              ),
                          ],
                        ),
                      Text(
                        'SHIPS ON GROUND: ' + p.numberOfShipsOnPlanet.toString(),
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      Text(
                        'CITADEL LEVEL: ' + p.citadelLevel.toString(),
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      if (p.citadelLevel >= 1)
                        Text(
                          'VAULT: YES',
                          textAlign: TextAlign.left,
                          style: TextStyles.DISPLAY_TEXT_XSMALL,
                        ),
                      if (p.citadelLevel >= 2)
                        Text(
                          'FIGHTERS: YES',
                          textAlign: TextAlign.left,
                          style: TextStyles.DISPLAY_TEXT_XSMALL,
                        ),
                      if (p.citadelLevel >= 3)
                        Text(
                          'ION CANNONS: YES',
                          textAlign: TextAlign.left,
                          style: TextStyles.DISPLAY_TEXT_XSMALL,
                        ),
                      if (p.citadelLevel >= 5)
                        Text(
                          'PLANETARY SHIELDS: YES',
                          textAlign: TextAlign.left,
                          style: TextStyles.DISPLAY_TEXT_XSMALL,
                        ),
                      if (p.citadelLevel >= 6)
                        Text(
                          'TRACTOR BEAM: YES',
                          textAlign: TextAlign.left,
                          style: TextStyles.DISPLAY_TEXT_XSMALL,
                        ),
                    ],
                  ),
                ),
            ],
          ),
        ),
      );
    }

    return planets;
  }

  List<Widget> getShipRows(int cnt) {
    List<Widget> ships = [];

    for (Ship ship in scannedSector.ships) {
      cnt++;

      ships.add(
        Container(
          padding: EdgeInsets.fromLTRB(0, app.standardPadding, 0, app.standardPadding),
          decoration: BoxDecoration(
            color: cnt.isOdd ? Colors.white10 : Colors.green.withOpacity(.1),
            border: Border(top: BorderSide(width: 1.0, color: Colors.white24)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    width: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      cnt.toString() + '. ',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colSm,
                    height: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    decoration: BoxDecoration(
                      border: Border.all(width: 1.0, color: Colors.white54),
                    ),
                    child: Image.asset(ship.shipClass.getImage(ship.originalOwnerName, false), fit: BoxFit.fill),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      ship.shipName.toUpperCase(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      ship.shipClass.name.toUpperCase(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  if (app.landscapeDisplay)
                    Expanded(
                      child: Container(
                        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'OWNING PLAYER: ' + (ship.owningPlayerID > 0 ? ship.owningPlayerName.toUpperCase() : 'NONE'),
                              softWrap: true,
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            Text(
                              'LOCATION: ' +
                                  ((ship.currentPlanetID == 0 && ship.currentPortID == 0)
                                      ? 'IN SPACE'
                                      : ship.currentPortID > 0
                                          ? 'AT PORT'
                                          : ship.currentPlanetID > 0
                                              ? (scannedSector.getPlanetByID(ship.currentPlanetID)?.planetName.toUpperCase() ?? 'ON PLANET')
                                              : 'UNKNOWN'),
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
              if (app.portraitDisplay)
                Container(
                  margin: EdgeInsets.all(app.standardPadding),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'OWNING PLAYER: ' + (ship.owningPlayerID > 0 ? ship.owningPlayerName.toUpperCase() : 'NONE'),
                        softWrap: true,
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      Text(
                        'LOCATION: ' +
                            ((ship.currentPlanetID == 0 && ship.currentPortID == 0)
                                ? 'IN SPACE'
                                : ship.currentPortID > 0
                                    ? 'AT PORT'
                                    : ship.currentPlanetID > 0
                                        ? (scannedSector.getPlanetByID(ship.currentPlanetID)?.planetName.toUpperCase() ?? 'ON PLANET')
                                        : 'UNKNOWN'),
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                    ],
                  ),
                ),
            ],
          ),
        ),
      );
    }

    return ships;
  }

  List<Widget> getSectorItems(int cnt) {
    List<Widget> sectorItems = [];

    for (SectorItem si in scannedSector.sectorItems) {
      cnt++;

      sectorItems.add(
        Container(
          padding: EdgeInsets.fromLTRB(0, app.standardPadding, 0, app.standardPadding),
          decoration: BoxDecoration(
            color: cnt.isOdd ? Colors.white10 : Colors.green.withOpacity(.1),
            border: Border(top: BorderSide(width: 1.0, color: Colors.white24)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    width: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      cnt.toString() + '. ',
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colSm,
                    height: colSm,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Image.asset(si.itemKey == 'fighters' ? 'assets/images/fighters.png' : si.isPveObjective ? si.pveObjectiveImage : si.image, fit: BoxFit.fill),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      si.isPveObjective ? si.pveObjectiveName.toUpperCase() : StringUtil.formatVariableNameForDisplay(si.itemKey).replaceAll('ITEM ', '').toUpperCase() + (si.itemCount > 1 ? '(S)' : ''),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  Container(
                    width: colMd,
                    margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                    child: Text(
                      si.isPveObjective ? 'INTEGRITY: ' + si.itemCount.toString() : 'COUNT: ' + si.itemCount.toString(),
                      textAlign: TextAlign.left,
                      style: TextStyles.DISPLAY_TEXT_SMALL,
                    ),
                  ),
                  if (app.landscapeDisplay)
                    Expanded(
                      child: Container(
                        margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding * 5, 0),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'OWNING PLAYER: ' + si.owningPlayerName.toUpperCase(),
                              softWrap: true,
                              textAlign: TextAlign.left,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            if (si.owningCorporationID > 0)
                              Row(
                                children: [
                                  Text(
                                    'OWNING CORPORATION: ' + si.owningCorporationName.toUpperCase(),
                                    textAlign: TextAlign.left,
                                    softWrap: true,
                                    style: TextStyles.DISPLAY_TEXT_XSMALL,
                                  ),
                                  if (si.hasCustomLogo)
                                    Padding(
                                      padding: EdgeInsets.only(left: app.standardPadding),
                                      child: CorporationLogoWidget(
                                        galaxyID: game.activeGalaxyID,
                                        corporationID: si.owningCorporationID,
                                        hasCustomLogo: si.hasCustomLogo,
                                        customLogoRevision: si.customLogoRevision,
                                        size: TextStyles.XS_FONT_SIZE * 2,
                                      ),
                                    ),
                                ],
                              ),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
              if (app.portraitDisplay)
                Container(
                  margin: EdgeInsets.all(app.standardPadding),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'OWNING PLAYER: ' + si.owningPlayerName.toUpperCase(),
                        softWrap: true,
                        textAlign: TextAlign.left,
                        style: TextStyles.DISPLAY_TEXT_XSMALL,
                      ),
                      if (si.owningCorporationID > 0)
                        Row(
                          children: [
                            Text(
                              'OWNING CORPORATION: ' + si.owningCorporationName.toUpperCase(),
                              textAlign: TextAlign.left,
                              softWrap: true,
                              style: TextStyles.DISPLAY_TEXT_XSMALL,
                            ),
                            if (si.hasCustomLogo)
                              Padding(
                                padding: EdgeInsets.only(left: app.standardPadding),
                                child: CorporationLogoWidget(
                                  galaxyID: game.activeGalaxyID,
                                  corporationID: si.owningCorporationID,
                                  hasCustomLogo: si.hasCustomLogo,
                                  customLogoRevision: si.customLogoRevision,
                                  size: TextStyles.XS_FONT_SIZE * 2,
                                ),
                              ),
                          ],
                        ),
                    ],
                  ),
                ),
            ],
          ),
        ),
      );
    }

    return sectorItems;
  }

  @override
  Widget build(BuildContext context) {
    double padding = app.portraitDisplay ? app.standardPadding * 2 : app.standardPadding * 5;

    double dlgWidth = app.portraitDisplay ? app.stageContentWidth * .99 : app.stageContentWidth * .8;
    double dlgHeight = app.portraitDisplay ? app.stageContentHeight * .95 : app.stageContentHeight * .8;

    colSm = padding;
    colMd = colSm * 4;
    colLg = colSm * 7;

    int itemCount = 0;

    List<Widget> navHazRows = getNavHazRows(itemCount);
    itemCount += navHazRows.length;

    List<Widget> portRows = getPortRows(itemCount);
    itemCount += portRows.length;

    List<Widget> planetRows = getPlanetRows(itemCount);
    itemCount += planetRows.length;

    List<Widget> sectorItems = getSectorItems(itemCount);
    itemCount += sectorItems.length;

    List<Widget> shipRows = getShipRows(itemCount);
    itemCount += shipRows.length;

    return Container(
      width: dlgWidth,
      height: app.portraitDisplay ? app.stageContentHeight * .95 : app.stageContentHeight * .8,
      padding: EdgeInsets.fromLTRB(padding, padding, padding, padding),
      child: Container(
        width: dlgWidth - (padding * 2),
        height: dlgHeight - (padding * 2),
        //color: Colors.blue,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Text('SPECTROGRAPHIC SCAN - SECTOR ' + scannedSector.sectorNumber.toString() + (turnsUsed > 0 ? ' (' + turnsUsed.toString() + ' TURN' + (turnsUsed == 1 ? '' : 'S') + ' USED)' : ''), style: TextStyles.DISPLAY_TITLE),
            SizedBox(height: app.standardPadding * 2),
            Container(
              width: dlgWidth - (padding * 2),
              height: (dlgHeight * .8) - (padding * 2) - (app.standardPadding * 2) - (TextStyles.LARGE_FONT_SIZE * 2),
              //color: Colors.red,
              child: SingleChildScrollView(
                child: Container(
                  width: dlgWidth - (padding * 2),
                  height: app.stageContentHeight * 2,
                  padding: EdgeInsets.fromLTRB(padding, 0, padding, 0),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    children: [
                      for (Widget w in navHazRows) w,
                      for (Widget w in portRows) w,
                      for (Widget w in planetRows) w,
                      for (Widget w in sectorItems) w,
                      for (Widget w in shipRows) w,
                      if (portRows.isEmpty && planetRows.isEmpty && sectorItems.isEmpty && shipRows.isEmpty)
                        Container(
                          margin: EdgeInsets.only(top: app.stageContentHeight * .15),
                          child: Text('NOTHING DETECTED IN THIS SECTOR!', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        ),
                    ],
                  ),
                ),
              ),
            ),
            Container(
              width: dlgWidth - (padding * 2),
              height: (app.stageContentHeight * .1),
              //color: Colors.green,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  if (actionButtons.isNotEmpty)
                    for (String btnLabel in actionButtons)
                      Padding(
                        padding: EdgeInsets.symmetric(horizontal: app.standardPadding),
                        child: AppButtonWidget(
                          btnLabel,
                          width: app.stageContentWidth * .15,
                          height: app.stageContentWidth * .15 * .25,
                          clickFn: () {
                            app.closeDialog();
                            if (actionCallbackFn != null) {
                              Future.delayed(Duration(milliseconds: 150), () {
                                actionCallbackFn!(btnLabel);
                              });
                            }
                          },
                        ),
                      ),
                  if (actionButtons.isEmpty)
                    AppButtonWidget(
                      'DONE',
                      width: app.stageContentWidth * .15,
                      height: app.stageContentWidth * .15 * .25,
                      clickFn: () {
                        app.closeDialog();
                      },
                    ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
