import 'dart:convert';

import 'package:another_flushbar/flushbar_route.dart';
import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/corporation.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/planet_class.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/player_list_selector_widget.dart';
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';
import 'package:sectorum/widgets/corporation_logo_widget.dart';
import 'package:sectorum/widgets/pve_corporation_objectives_widget.dart';

class CorporationDisplayWidget extends StatefulWidget {
  @override
  State<CorporationDisplayWidget> createState() => _CorporationDisplayWidgetState();
}

class SectorPlanetsListWidget extends StatefulWidget {
  final Map<int, List<Map<String, dynamic>>> sectorToPlanetsMap;

  SectorPlanetsListWidget(this.sectorToPlanetsMap);

  @override
  State<SectorPlanetsListWidget> createState() => _SectorPlanetsListWidgetState();
}

class _SectorPlanetsListWidgetState extends State<SectorPlanetsListWidget> {
  String sortKey = 'name';
  bool ascending = true;

  void sortBy(String key) {
    setState(() {
      if (sortKey == key) {
        ascending = !ascending;
      } else {
        sortKey = key;
        ascending = true;
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    List<Planet> planets = [];
    for (List<Map<String, dynamic>> sectorPlanets in widget.sectorToPlanetsMap.values) {
      planets.addAll(sectorPlanets.map(Planet.fromJson));
    }

    planets.sort((left, right) {
      int comparison;
      switch (sortKey) {
        case 'sector':
          comparison = left.sectorNumber.compareTo(right.sectorNumber);
          break;
        case 'type':
          comparison = '${left.planetClassKey} ${left.planetClass.className}'.toLowerCase().compareTo('${right.planetClassKey} ${right.planetClass.className}'.toLowerCase());
          break;
        case 'citadel':
          comparison = left.citadelLevel.compareTo(right.citadelLevel);
          break;
        case 'treasury':
          comparison = left.treasury.compareTo(right.treasury);
          break;
        case 'name':
        default:
          comparison = left.planetName.toLowerCase().compareTo(right.planetName.toLowerCase());
          break;
      }

      if (comparison != 0) return ascending ? comparison : -comparison;

      return left.planetName.toLowerCase().compareTo(right.planetName.toLowerCase()) != 0
          ? left.planetName.toLowerCase().compareTo(right.planetName.toLowerCase())
          : (left.sectorNumber != right.sectorNumber
              ? left.sectorNumber.compareTo(right.sectorNumber)
              : left.planetID.compareTo(right.planetID));
    });

    List<Widget> widgets = [buildHeaderRow()];

    for (Planet planet in planets) {
      widgets.add(_buildPlanetInfo(planet, planet.planetClass.className));
    }

    return ListView(
      children: widgets,
    );
  }

  Widget buildHeaderRow() {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        _buildSortHeader('SECTOR', 'sector', 10),
        _buildSortHeader('PLANET NAME', 'name', 20),
        _buildSortHeader('TYPE', 'type', 15),
        _buildSortHeader('CITADEL LEVEL', 'citadel', 15),
        _buildSortHeader('TREASURY', 'treasury', 15),
      ],
    );
  }

  Widget _buildSortHeader(String label, String key, int flex) {
    final bool active = sortKey == key;
    final String arrow = active ? (ascending ? ' ▲' : ' ▼') : '';
    return Expanded(
      flex: flex,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => sortBy(key),
        child: Padding(
          padding: EdgeInsets.symmetric(vertical: SectorumApp.instance.standardPadding * .5),
          child: Text('$label$arrow', style: active ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.cyanAccent) : TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
      ),
    );
  }

  Widget _buildPlanetInfo(Planet planet, String planetClassName) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;
    int sectorNumber = planet.sectorNumber;
    String planetName = planet.planetName;
    String planetType = planet.planetClassKey;
    int citadelLevel = planet.citadelLevel;
    int treasury = planet.treasury;

    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () async {
          app.closeDialog();
          if (game.sectorOverride != null && game.sectorOverride.sectorNumber == sectorNumber) {
            game.display = 'planet';
            game.displaySubMode = '';
            game.displayArgs['planetid'] = planet.planetID;
            game.displayArgs['usesectoroverride'] = true;
            app.notifier.rebuildAll();
          } else {
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () async {
              game.displayArgs.clear();
              game.display = 'planet';
              game.displaySubMode = '';
              game.displayArgs['planetid'] = planet.planetID;
              game.displayArgs['usesectoroverride'] = true;
              game.displayArgs['planet'] = planet;
              game.displayArgs['managingplanet'] = true;
              game.displayArgs['sectoroverride'] = await app.galaxyManager.getSector(game.activeGalaxyID, sectorNumber);
              game.displayArgs['sectorshipsoverride'] = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, sectorNumber, true, true, true);

              game.actionInProgress = false;
              app.clearBanner();
            });

            app.showBanner('LOADING PLANET DATA...');
            app.notifier.rebuildAll();
          }
        },
        child: Padding(
          padding: EdgeInsets.symmetric(vertical: app.standardPadding * .5),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Expanded(flex: 10, child: Text('$sectorNumber', style: TextStyles.DISPLAY_TEXT_SMALL)),
              Expanded(flex: 20, child: Text(planetName, style: TextStyles.DISPLAY_TEXT_SMALL)),
              Expanded(flex: 15, child: Text(planetType + ' ($planetClassName)', style: TextStyles.DISPLAY_TEXT_SMALL)),
              Expanded(
                flex: 15,
                child: Text(
                  citadelLevel.toString() + (planet.citadelUpgrading ? ' +' : ''),
                  style: TextStyles.DISPLAY_TEXT_SMALL,
                ),
              ),
              Expanded(
                flex: 15,
                child: Text(
                  '\$ ${NumberFormat("#,##0", "en_US").format(treasury)}',
                  style: TextStyles.DISPLAY_TEXT_SMALL,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class SectorFightersListWidget extends StatelessWidget {
  final Map<int, List<Map<String, dynamic>>> sectorToFightersMap;

  SectorFightersListWidget(this.sectorToFightersMap);

  Widget buildHeaderRow() {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        Expanded(
          flex: 12,
          child: Text('SECTOR', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
        Expanded(
          flex: 8,
          child: Text('COUNT', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
        Expanded(
          flex: 16,
          child: Text('MODE', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    List<int> sortedSectors = sectorToFightersMap.keys.toList()..sort();

    sortedSectors.add(0);

    return ListView.builder(
      itemCount: sortedSectors.length,
      itemBuilder: (context, index) {
        if (index == 0) {
          return buildHeaderRow();
        }
        int sectorNumber = sortedSectors[index - 1];
        Map<String, int> fighterTypesCount = {'offensive': 0, 'defensive': 0, 'toll': 0};

        for (var fighter in sectorToFightersMap[sectorNumber]!) {
          int itemCount = (fighter['ItemCount'] as num).toInt();

          if (fighter['ItemData'].contains('offensive')) {
            fighterTypesCount['offensive'] = fighterTypesCount['offensive']! + itemCount;
          } else if (fighter['ItemData'].contains('defensive')) {
            fighterTypesCount['defensive'] = fighterTypesCount['defensive']! + itemCount;
          } else if (fighter['ItemData'].contains('toll')) {
            fighterTypesCount['toll'] = fighterTypesCount['toll']! + itemCount;
          }
        }

        List<Widget> rowChildren = [
          Expanded(
            flex: 3,
            child: Text('Sector: $sectorNumber', style: TextStyles.DISPLAY_TEXT_SMALL),
          )
        ];

        void addFighterType(String type, int count) {
          rowChildren.add(Expanded(
            flex: 2,
            child: Text('$count', style: TextStyles.DISPLAY_TEXT_SMALL),
          ));
          rowChildren.add(Expanded(
            flex: 4,
            child: Text(type, style: TextStyles.DISPLAY_TEXT_SMALL),
          ));
        }

        if (fighterTypesCount['offensive']! > 0) {
          addFighterType('Offensive', fighterTypesCount['offensive']!);
        }
        if (fighterTypesCount['defensive']! > 0) {
          addFighterType('Defensive', fighterTypesCount['defensive']!);
        }
        if (fighterTypesCount['toll']! > 0) {
          addFighterType('Toll', fighterTypesCount['toll']!);
        }

        return Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: rowChildren,
        );
      },
    );
  }
}

class SectorMinesListWidget extends StatelessWidget {
  final Map<int, List<Map<String, dynamic>>> sectorToMinesMap;

  SectorMinesListWidget(this.sectorToMinesMap);

  @override
  Widget build(BuildContext context) {
    List<int> sortedSectors = sectorToMinesMap.keys.toList()..sort();
    List<Widget> widgets = [buildHeaderRow()];

    for (int sectorNumber in sortedSectors) {
      Map<String, int> minesTypesCount = {'Tracking': 0, 'Sentry': 0};

      sectorToMinesMap[sectorNumber]?.forEach((mine) {
        if (mine['ItemData'] == 'corporate') {
          int itemCount = (mine['ItemCount'] as num?)?.toInt() ?? 0;
          String itemKey = mine['ItemKey'].toString();

          if (itemKey.contains('itemTrackingMine')) {
            minesTypesCount['Tracking'] = minesTypesCount['Tracking']! + itemCount;
          } else if (itemKey.contains('itemSentryMine')) {
            minesTypesCount['Sentry'] = minesTypesCount['Sentry']! + itemCount;
          }
        }
      });

      minesTypesCount.forEach((type, count) {
        if (count > 0) {
          widgets.add(_buildMineInfo(type, count, sectorNumber));
        }
      });
    }

    return ListView(
      children: widgets,
    );
  }

  Widget buildHeaderRow() {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        Expanded(
          flex: 12,
          child: Text('SECTOR', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
        Expanded(
          flex: 8,
          child: Text('COUNT', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
        Expanded(
          flex: 16,
          child: Text('TYPE', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.left),
        ),
      ],
    );
  }

  Widget _buildMineInfo(String type, int count, int sectorNumber) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        Expanded(flex: 12, child: Text('Sector: $sectorNumber', style: TextStyles.DISPLAY_TEXT_SMALL)),
        Expanded(flex: 8, child: Text('$count', style: TextStyles.DISPLAY_TEXT_SMALL)),
        Expanded(flex: 16, child: Text(type, style: TextStyles.DISPLAY_TEXT_SMALL)),
      ],
    );
  }
}

class _CorporationDisplayWidgetState extends State<CorporationDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  String? corporationsListError;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
    }

    Future.delayed(Duration(milliseconds: 150), () async {
      game.invites.clear();

      app.galaxyManager.getPlayerShareholderInvites(game.activeGalaxyID, (result) {
        if (result != ProtocolCodes.FAILURE) {
          List<dynamic> list = jsonDecode(result);

          for (dynamic d in list) {
            game.invites.add(Corporation.fromJson(d));
          }

          setState(() {});
        }
      });
    });
  }

  Future sendQuickMailMessage(owningPlayerName) async {
    app.showCustomWidgetDialog(ComposeEmailWidget(null, '', owningPlayerName), app.displayWidth * .9, app.screenHeight * .8);
  }

  Future formCorporation() async {
    app.showSimpleDialog('FORM CORPORATION', 'FORMING A NEW CORP WILL COST \$100 REGISTRATION FEE.  ', ['PAY', 'CANCEL'], (btn) {
      if (btn == 'PAY') {
        if (game.player.currentShip.credits < 100) {
          app.showFlushbarMessage('INSUFFICIENT FUNDS');
          return;
        } else {
          app.showTextEntryDialog('ENTER NAME FOR NEW CORPORATION', '[NEW-CORPORATION-NAME]', true, (btn, val) {
            if (btn == 'DONE') {
              if (val.trim().isNotEmpty) {
                game.actionInProgress = true;

                val = val.trim();

                if (val == '[NEW-CORPORATION-NAME]') {
                  return;
                }

                app.galaxyManager.formCorporation(game.activeGalaxyID, val, (result) {
                  game.actionInProgress = false;

                  if (result == ProtocolCodes.NAME_ALREADY_USED) {
                    game.showFlushbarMessage(context, 'NAME ALREADY TAKEN. CHOOSE ANOTHER.');
                  } else if (result != ProtocolCodes.FAILURE) {
                    int corpID = int.parse(result);

                    Corporation c = Corporation();
                    c.corporationID = corpID;
                    c.galaxyID = game.activeGalaxyID;
                    c.owningPlayerID = game.activePlayerID;
                    c.corporationName = val;
                    c.owningPlayerName = game.player.playerName;

                    game.player.corporationID = corpID;
                    game.player.corporation = c;
                    game.player.corporationName = val;
                    app.showFlushbarMessage('CORPORATION FORMED!');
                    game.player.currentShip.credits -= 100;
                  } else {
                    app.showFlushbarMessage('UNABLE TO FORM CORPORATION.');
                  }

                  app.notifier.rebuildAll();
                });
              }
            }
          });
        }
      }
    });
  }

  Future showCorporationMembers() async {
    if (game.corporationMembers == null) {
      app.showFlushbarMessage('UNABLE TO DISPLAY CORPORATION MEMBERS');
      return;
    }

    app.showCustomWidgetDialog(
      PlayerListSelectorWidget(
        false,
        false,
        (p) {
          if (!p.isValid) {
            return;
          }

          if (p.playerID != game.activePlayerID && game.player.corporation!.owningPlayerID == game.activePlayerID) {
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.leaveCorporation(game.activeGalaxyID, game.player.corporation!.corporationID, p.playerID, (result) {
                game.actionInProgress = false;

                if (result == ProtocolCodes.SUCCESS) {
                  game.corporationMembers!.removeWhere((pl) => pl.playerID == p.playerID);
                  app.showFlushbarMessage('MEMBER REMOVED');
                }

                app.clearBanner();
              });
            });

            app.showBanner('EXPELLING MEMBER...');
          }
        },
        title: 'MEMBERS',
        customPlayerList: game.corporationMembers!,
        showIcon: game.player.corporation!.owningPlayerID == game.activePlayerID,
        customIcon: game.player.corporation!.owningPlayerID == game.activePlayerID ? Icons.remove : null,
        customIconClickConfirmMsg: game.player.corporation!.owningPlayerID == game.activePlayerID ? 'EXPEL *?' : null,
      ),
      app.displayWidth * .4,
      app.stageContentHeight * .8,
      false,
    );
  }

  Future changeCeo() async {
    if (game.corporationMembers == null) {
      app.showFlushbarMessage('UNABLE TO DISPLAY CORPORATION MEMBERS');
      return;
    }

    app.showCustomWidgetDialog(
      PlayerListSelectorWidget(
        false,
        false,
        (p) {
          if (!p.isValid) {
            return;
          }

          if (p.playerID != game.activePlayerID && game.player.corporation!.owningPlayerID == game.activePlayerID) {
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.electNewCeo(game.activeGalaxyID, game.player.corporationID, p.playerID, (result) {
                game.actionInProgress = false;

                if (result == ProtocolCodes.SUCCESS) {
                  game.player.corporation!.owningPlayerID = p.playerID;
                  game.player.corporation!.owningPlayerName = p.playerName;
                  app.showFlushbarMessage('NEW CEO ELECTED!');
                }

                app.clearBanner();
              });
            });

            app.showBanner('ELECTING NEW CEO...');
          }

          app.closeDialog(false);
        },
        title: 'ELECT NEW CEO:',
        customPlayerList: game.corporationMembers!,
        showIcon: game.player.corporation!.owningPlayerID == game.activePlayerID,
        customIcon: game.player.corporation!.owningPlayerID == game.activePlayerID ? Icons.approval : null,
        customIconClickConfirmMsg: game.player.corporation!.owningPlayerID == game.activePlayerID ? 'ELECT *?' : null,
      ),
      app.displayWidth * .4,
      app.stageContentHeight * .8,
      false,
    );
  }

  void viewCorporations({bool forceRefresh = false}) {
    game.displaySubMode = 'viewcorporations';

    if (forceRefresh) {
      game.corporationsList = null;
      corporationsListError = null;
    }

    if (game.corporationsList == null) {
      app.showBanner('LOADING CORPORATIONS...');
      game.actionInProgress = true;

      app.galaxyManager.getCorporationsList(game.activeGalaxyID, (result) {
        game.actionInProgress = false;

        if (result != ProtocolCodes.FAILURE) {
          List<dynamic> decodedList = jsonDecode(result) as List<dynamic>;
          game.corporationsList = decodedList.map((data) => CorporationListing.fromJson(data as Map<String, dynamic>)).toList()
            ..sort((a, b) => a.corporationName.toLowerCase().compareTo(b.corporationName.toLowerCase()));
          corporationsListError = null;
        } else {
          game.corporationsList = [];
          corporationsListError = 'UNABLE TO LOAD CORPORATIONS';
          app.showFlushbarMessage('UNABLE TO LOAD CORPORATIONS');
        }

        app.clearBanner();
        app.notifier.rebuildGameScreen();
      });
    } else {
      app.notifier.rebuildGameScreen();
    }
  }

  Widget corporationListingLogo(CorporationListing listing, double size) {
    return CorporationLogoWidget(
      galaxyID: game.activeGalaxyID,
      corporationID: listing.corporationID,
      hasCustomLogo: listing.hasCustomLogo,
      customLogoRevision: listing.customLogoRevision,
      size: size,
      fallback: Image.asset('assets/images/managecorporation.png', fit: BoxFit.fill),
    );
  }

  Widget corporationCeoMailButton(CorporationListing listing, {bool closeDetailFirst = false}) {
    bool canMail = listing.ceoPlayerID > 0 && listing.ceoPlayerID != game.activePlayerID;
    return MouseRegion(
      cursor: canMail ? SystemMouseCursors.click : SystemMouseCursors.basic,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: canMail
            ? () {
                if (closeDetailFirst) {
                  app.closeDialog(true);
                  Future.delayed(Duration(milliseconds: 150), () => sendQuickMailMessage(listing.ceoName));
                } else {
                  sendQuickMailMessage(listing.ceoName);
                }
              }
            : null,
        child: Padding(
          padding: EdgeInsets.all(app.standardPadding),
          child: Icon(Icons.mail, color: canMail ? Colors.white : Colors.grey, size: TextStyles.MEDIUM_FONT_SIZE),
        ),
      ),
    );
  }

  void showCorporationListingDetails(CorporationListing listing) {
    double logoSize = app.portraitDisplay ? app.displayWidth * .18 : app.displayHeight * .16;
    double buttonHeight = app.displayHeight * .06;
    app.showCustomWidgetDialog(
      Container(
        padding: EdgeInsets.all(app.standardPadding * 3),
        decoration: BoxDecoration(color: Colors.black87, border: Border.all(color: Colors.white54)),
        child: Column(
          mainAxisSize: MainAxisSize.max,
          children: [
            SizedBox(
              width: logoSize,
              height: logoSize,
              child: corporationListingLogo(listing, logoSize),
            ),
            SizedBox(height: app.standardPadding * 2),
            Text(listing.corporationName.toUpperCase(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Flexible(child: Text('CEO: ${listing.ceoName}', style: TextStyles.DISPLAY_TEXT_SMALL)),
                corporationCeoMailButton(listing, closeDetailFirst: true),
              ],
            ),
            Text('${listing.members.length} MEMBER${listing.members.length == 1 ? '' : 'S'}', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding),
            Text('PLAYERS', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding),
            Expanded(
              child: Container(
                width: double.infinity,
                decoration: BoxDecoration(color: Colors.black26, border: Border.all(color: Colors.white24)),
                child: ListView.separated(
                  padding: EdgeInsets.all(app.standardPadding),
                  itemCount: listing.members.length,
                  separatorBuilder: (_, __) => Divider(color: Colors.white24),
                  itemBuilder: (context, index) {
                    CorporationListingMember member = listing.members[index];
                    return Padding(
                      padding: EdgeInsets.symmetric(vertical: app.standardPadding * .5),
                      child: Text(
                        member.playerName + (member.isCeo ? ' (CEO)' : ''),
                        textAlign: TextAlign.center,
                        style: TextStyles.DISPLAY_TEXT_SMALL,
                      ),
                    );
                  },
                ),
              ),
            ),
            SizedBox(height: app.standardPadding),
            AppButtonWidget(
              'CLOSE',
              width: app.displayWidth * .18,
              height: buttonHeight,
              clickFn: () => app.closeDialog(true),
            ),
          ],
        ),
      ),
      app.portraitDisplay ? app.displayWidth * .85 : app.displayWidth * .55,
      app.stageContentHeight * .8,
      true,
    );
  }

  Widget corporationListingTile(CorporationListing listing, double tileWidth) {
    double logoSize = tileWidth * .48;
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () => showCorporationListingDetails(listing),
        child: Container(
          padding: EdgeInsets.all(app.standardPadding * 2),
          decoration: BoxDecoration(
            color: Colors.black26,
            border: Border.all(color: Colors.white54),
            borderRadius: BorderRadius.circular(6),
          ),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              SizedBox(width: logoSize, height: logoSize, child: corporationListingLogo(listing, logoSize)),
              SizedBox(height: app.standardPadding),
              Text(listing.corporationName.toUpperCase(), textAlign: TextAlign.center, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyles.DISPLAY_TEXT_SMALL),
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Flexible(child: Text('CEO: ${listing.ceoName}', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyles.DISPLAY_TEXT_XSMALL)),
                  corporationCeoMailButton(listing),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget corporationListingsGrid() {
    return LayoutBuilder(
      builder: (context, constraints) {
        int columnCount = (constraints.maxWidth / (app.portraitDisplay ? 220 : 280)).floor().clamp(1, 4).toInt();
        double spacing = app.standardPadding * 2;
        double tileWidth = (constraints.maxWidth - (spacing * (columnCount - 1))) / columnCount;
        return GridView.builder(
          padding: EdgeInsets.all(app.standardPadding * 2),
          itemCount: game.corporationsList!.length,
          gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
            crossAxisCount: columnCount,
            crossAxisSpacing: spacing,
            mainAxisSpacing: spacing,
            childAspectRatio: app.portraitDisplay ? .9 : 1.15,
          ),
          itemBuilder: (context, index) => corporationListingTile(game.corporationsList![index], tileWidth),
        );
      },
    );
  }

  Widget getManageCorporationButtonsWidget() {
    bool isCeo = game.player.playerID == game.player.corporation!.owningPlayerID;

    Map<int, List<Map<String, dynamic>>> sectorToPlanetsMap = {};
    Map<int, List<Map<String, dynamic>>> sectorToFightersMap = {};
    Map<int, List<Map<String, dynamic>>> sectorToMinesMap = {};

    return Wrap(
      alignment: WrapAlignment.center,
      spacing: app.standardPadding * 2,
      runSpacing: app.standardPadding * 2,
      children: [
        if (isCeo)
          Container(
            margin: EdgeInsets.all(app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showCustomWidgetDialog(
                    PlayerListSelectorWidget(false, true, (p) {
                      if (!p.isValid) {
                        return;
                      }

                      String val = p.playerName;

                      if (val.isNotEmpty && val.toLowerCase() != game.player.playerName.toLowerCase()) {
                        game.actionInProgress = true;

                        val = val.replaceAll(',', '');
                        val = val.replaceAll('|', '');

                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                          app.galaxyManager.sendShareholderInvite(game.activeGalaxyID, game.player.corporationID, val, (result) {
                            game.actionInProgress = false;

                            if (result == ProtocolCodes.PLAYER_NOT_FOUND) {
                              app.showFlushbarMessage('PLAYER NOT FOUND');
                            } else if (result == ProtocolCodes.PLAYER_ALREADY_IN_CORPORATION) {
                              app.showFlushbarMessage('PLAYER ALREADY IN CORPORATION');
                            } else if (result != ProtocolCodes.FAILURE) {
                              if (game.player.corporation!.invites.isNotEmpty) {
                                game.player.corporation!.invites += ',';
                              }

                              game.player.corporation!.invites += val;

                              app.showFlushbarMessage('INVITE SENT!');
                            }

                            app.clearBanner();
                          });
                        });

                        app.showBanner('SENDING INVITE...');
                      } else {
                        app.showFlushbarMessage('INVALID PLAYER NAME PROVIDED.');
                      }
                    }),
                    app.displayWidth * .4,
                    app.stageContentHeight * .8,
                    true,
                  );
                },
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayHeight * .162,
                      height: app.displayHeight * .162,
                      child: Image.asset('assets/images/recruitshareholder.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text('RECRUIT\nMEMBER', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ],
                ),
              ),
            ),
          ),
        if (isCeo)
          Container(
            margin: EdgeInsets.all(app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  List<String> invites = game.player.corporation!.getInviteNames();

                  List<String> buttons = [];
                  String names = '';

                  for (int i = 0; i < invites.length; i++) {
                    String nm = invites[i];
                    names += (i + 1).toString() + '. ' + nm.toUpperCase() + '\n';
                    buttons.add((i + 1).toString());
                  }
                  buttons.add('CLOSE');

                  if (invites.isNotEmpty) {
                    names += '\n(CLICK INVITE NUMBER TO REMOVE IT.)';
                  } else {
                    names += 'NO INVITES FOUND!';
                  }

                  app.showSimpleDialog(game.player.corporation!.corporationName.toUpperCase() + ' INVITES', names, buttons, (btn) {
                    if (btn != 'CLOSE') {
                      int bn = int.parse(btn);

                      String nm = invites[bn - 1];

                      app.game.actionInProgress = true;

                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                        app.galaxyManager.clearShareholderInvite(game.activeGalaxyID, game.player.corporation!.corporationID, nm, (result) {
                          game.actionInProgress = false;

                          if (result == ProtocolCodes.SUCCESS) {
                            game.player.corporation!.removeInvite(nm);
                            app.showFlushbarMessage('INVITE CLEARED');
                          }

                          app.clearBanner();
                        });
                      });

                      app.showBanner('CLEARING INVITE...');
                    }
                  });
                },
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayHeight * .162,
                      height: app.displayHeight * .162,
                      child: Image.asset('assets/images/recruitshareholder.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text('VIEW\nINVITES', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ],
                ),
              ),
            ),
          ),
        Container(
          margin: EdgeInsets.all(app.standardPadding * 2),
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                if (game.corporationMembers == null) {
                  game.actionInProgress = true;

                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                    app.galaxyManager.getCorporationMembers(game.activeGalaxyID, game.player.corporation!.corporationID, (result) {
                      game.actionInProgress = false;

                      if (result != ProtocolCodes.FAILURE) {
                        List<Player> members = [];

                        var list = jsonDecode(result);

                        for (dynamic d in list) {
                          members.add(Player.fromJson(d));
                        }

                        game.corporationMembers = members;

                        showCorporationMembers();
                      }

                      app.clearBanner();
                    });
                  });

                  app.showBanner('LOADING MEMBERS...');
                } else {
                  showCorporationMembers();
                }
              },
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  SizedBox(
                    width: app.displayHeight * .162,
                    height: app.displayHeight * .162,
                    child: Image.asset('assets/images/viewmembers.png', fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding),
                  Text('VIEW\nMEMBERS', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
          ),
        ),
        if (isCeo)
          Container(
            margin: EdgeInsets.all(app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  if (game.corporationMembers == null) {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.getCorporationMembers(game.activeGalaxyID, game.player.corporation!.corporationID, (result) {
                        game.actionInProgress = false;

                        if (result != ProtocolCodes.FAILURE) {
                          List<Player> members = [];

                          var list = jsonDecode(result);

                          for (dynamic d in list) {
                            members.add(Player.fromJson(d));
                          }

                          game.corporationMembers = members;

                          changeCeo();
                        }

                        app.clearBanner();
                      });
                    });

                    app.showBanner('LOADING MEMBERS...');
                  } else {
                    changeCeo();
                  }
                },
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayHeight * .162,
                      height: app.displayHeight * .162,
                      child: Image.asset('assets/images/ceo.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text('CHANGE\nCEO', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ],
                ),
              ),
            ),
          ),
        if (!isCeo)
          Container(
            margin: EdgeInsets.all(app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleDialog('CONFIRM', 'LEAVE CORPORATION? IF YOU ARE ON A CORPORATE PLANET OWNED BY YOUR CORPORATION, YOU WILL BE EXPELLED.', ['YES', 'NO'], (btn) {
                    game.actionInProgress = true;

                    if (btn == 'YES') {
                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                        app.galaxyManager.leaveCorporation(game.activeGalaxyID, game.player.corporation!.corporationID, game.player.playerID, (result) {
                          game.actionInProgress = false;

                          if (game.player.currentShip.currentPlanetID > 0) {
                            Planet? planet = game.currentSector.getPlanetByID(game.player.currentShip.currentPlanetID);

                            if (planet != null) {
                              if (planet.owningCorporationID == game.player.corporation!.corporationID) {
                                // we are ON a corp planet, so we are expelled
                                game.player.corporationID = 0;
                                game.player.corporationName = '';
                                game.corporationMembers = null;
                                game.corporationPlanets = null;

                                game.launchAttemptInProgress = true;

                                app.galaxyManager.launchShip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.player.currentShip.currentPlanetID, (result) {
                                  if (result == 'LAUNCHSUCCESSFUL') {
                                    game.player.currentShip.currentPlanetID = 0;
                                    game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToLaunch');
                                    game.display = 'planet';
                                    game.displaySubMode = '';

                                    // current sector ships collection is a separate cache object than the current ship (used for display purposes only)
                                    game.currentSectorShips.firstWhere((s) => s.shipID == game.player.currentShipID, orElse: () => Ship()).currentPlanetID = 0;

                                    game.launchAttemptInProgress = false;
                                    app.notifier.rebuildAll();
                                  }
                                });

                                app.notifier.rebuildStage();
                              } else {
                                game.player.corporationID = 0;
                                game.player.corporationName = '';
                              }
                            }
                          } else {
                            game.player.corporationID = 0;
                            game.player.corporationName = '';
                          }

                          game.displaySubMode = '';

                          app.clearBanner();
                        });
                      });

                      app.showBanner('RESIGNING FROM CORPORATION...');
                    }
                  });
                },
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayHeight * .162,
                      height: app.displayHeight * .162,
                      child: Image.asset('assets/images/leavecorporation.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text('LEAVE\nCORPORATION', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ],
                ),
              ),
            ),
          ),
        Container(
          margin: EdgeInsets.all(app.standardPadding * 2),
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                game.actionInProgress = true;
                Map<int, List<Map<String, dynamic>>> sectorToPlanetsMap = {};

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.getCorporationPlanets(game.activeGalaxyID, game.player.corporationID, (result) {
                    game.actionInProgress = false;

                    if (result != ProtocolCodes.FAILURE) {
                      var decodedList = jsonDecode(result) as List<dynamic>;

                      for (var item in decodedList) {
                        if (item['owningCorporationID'] == game.player.corporationID) {
                          int sectorNumber = (item['sectorNumber'] as num).toInt();

                          if (!sectorToPlanetsMap.containsKey(sectorNumber)) {
                            sectorToPlanetsMap[sectorNumber] = [];
                          }

                          sectorToPlanetsMap[sectorNumber]!.add(item);
                        }
                      }

                      // Handle the display of planet details
                    }

                    app.clearBanner();

                    app.showCustomWidgetDialog(
                        ScrollableCenterContentWidget(
                            'Corporate Planets by Sector',
                            null,
                            Padding(
                              padding: EdgeInsets.symmetric(horizontal: 20.0), // Adjust the padding value as needed
                              child: SectorPlanetsListWidget(sectorToPlanetsMap),
                            ),
                            app.displayWidth * .9,
                            app.stageContentHeight * .7,
                            'CLOSE', () {
                          app.closeDialog();
                        }),
                        app.displayWidth * .9,
                        app.stageContentHeight * .7);
                  });
                });

                app.showBanner('LOADING PLANETS...');
              },
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  SizedBox(
                    width: app.displayHeight * .162,
                    height: app.displayHeight * .162,
                    child: Image.asset('assets/images/planets.png', fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding),
                  Text('PLANETS', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
          ),
        ),
        Container(
          margin: EdgeInsets.all(app.standardPadding * 2),
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                app.showCustomWidgetDialog(
                  ScrollableCenterContentWidget(
                    'Corporation Objectives',
                    null,
                    const PveCorporationObjectivesWidget(),
                    app.displayWidth * .9,
                    app.stageContentHeight * .8,
                    'CLOSE', () {
                      app.closeDialog();
                    }
                  ),
                  app.displayWidth * .9,
                  app.stageContentHeight * .8
                );
              },
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  SizedBox(
                    width: app.displayHeight * .162,
                    height: app.displayHeight * .162,
                    child: Image.asset('assets/images/borderedbadge2.png', fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding),
                  Text('OBJECTIVES', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
          ),
        ),
        Container(
          margin: EdgeInsets.all(app.standardPadding * 2),
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.getCorpFightersAndMines(game.activeGalaxyID, 0, game.player.corporationID, (result) {
                    game.actionInProgress = false;

                    if (result != ProtocolCodes.FAILURE) {
                      var decodedList = jsonDecode(result) as List;

                      for (var item in decodedList) {
                        if (item['ItemKey'] == 'fighters' && item['ItemData'].contains('corporate')) {
                          int sectorNumber = item['SectorNumber'];

                          // Initialize the list for the sector if it doesn't exist
                          if (!sectorToFightersMap.containsKey(sectorNumber)) {
                            sectorToFightersMap[sectorNumber] = [];
                          }

                          // Add the fighter item to the corresponding sector list
                          sectorToFightersMap[sectorNumber]!
                              .add({'SectorItemID': item['SectorItemID'], 'ItemCount': item['ItemCount'], 'OwningPlayerName': item['OwningPlayerName'], 'OwningCorporationName': item['OwningCorporationName'], 'DeployDate': item['DeployDate'], 'ItemData': item['ItemData']});
                        }
                      }
                    }

                    app.clearBanner();

                    app.showCustomWidgetDialog(
                        ScrollableCenterContentWidget('Corporate Fighters by Sector', null, SectorFightersListWidget(sectorToFightersMap), app.displayWidth * .5, app.stageContentHeight * .7, 'CLOSE', () {
                          app.closeDialog();
                        }),
                        app.displayWidth * .5,
                        app.stageContentHeight * .7);
                  });
                });

                app.showBanner('LOADING FIGHTERS...');
              },
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  SizedBox(
                    width: app.displayHeight * .162,
                    height: app.displayHeight * .162,
                    child: Image.asset('assets/images/fighters.png', fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding),
                  Text('FIGHTERS', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
          ),
        ),
        Container(
          margin: EdgeInsets.all(app.standardPadding * 2),
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.getCorpFightersAndMines(game.activeGalaxyID, 0, game.player.corporationID, (result) {
                    game.actionInProgress = false;

                    if (result != ProtocolCodes.FAILURE) {
                      var decodedList = jsonDecode(result) as List;

                      for (var item in decodedList) {
                        if (item['ItemKey'].contains('Mine') && item['ItemData'].contains('corporate')) {
                          int sectorNumber = item['SectorNumber'];

                          // Initialize the list for the sector if it doesn't exist
                          if (!sectorToMinesMap.containsKey(sectorNumber)) {
                            sectorToMinesMap[sectorNumber] = [];
                          }

                          sectorToMinesMap[sectorNumber]!.add(item);
                        }
                      }
                    }

                    app.clearBanner();

                    app.showCustomWidgetDialog(
                        ScrollableCenterContentWidget('Corporate Mines by Sector', null, SectorMinesListWidget(sectorToMinesMap), app.displayWidth * .5, app.stageContentHeight * .7, 'CLOSE', () {
                          app.closeDialog();
                        }),
                        app.displayWidth * .5,
                        app.stageContentHeight * .7);
                    });
                  });

                  app.showBanner('LOADING MINES...');
                },
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  SizedBox(
                    width: app.displayHeight * .162,
                    height: app.displayHeight * .162,
                    child: Image.asset('assets/images/mines.png', fit: BoxFit.fill),
                  ),
                  SizedBox(height: app.standardPadding),
                  Text('MINES', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                ],
              ),
            ),
          ),
        ),
        if (isCeo)
          Container(
            margin: EdgeInsets.all(app.standardPadding * 2),
            child: MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showSimpleDialog('WARNING! IRREVERSIBLE ACTION!', 'DISSOLVE ' + game.player.corporation!.corporationName.toUpperCase() + '?', ['YES', 'NO'], (btn) {
                    if (btn == 'YES') {
                      game.actionInProgress = true;

                      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                        app.galaxyManager.dissolveCorporation(game.activeGalaxyID, game.player.corporation!.corporationID, (result) {
                          game.actionInProgress = false;

                          if (result == ProtocolCodes.SUCCESS) {
                            game.corporationDissolved(game.player.corporation!.corporationID);
                          }

                          app.clearBanner();
                        });
                      });

                      app.showBanner('DISSOLVING CORPORATION...');
                    }
                  }, topLeftImage: 'assets/images/warningicon.png', topRightImage: 'assets/images/warningicon.png');
                },
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayHeight * .162,
                      height: app.displayHeight * .162,
                      child: Image.asset('assets/images/dissolve.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text('DISSOLVE\nCORPORATION', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    String title = 'CORPORATION MENU';
    double rowWidth = app.displayWidth * .9;
    double mailWidth = rowWidth * .05;

    if (game.displaySubMode == 'managecorporation') {
      title = game.player.corporation!.corporationName.toUpperCase();
    } else if (game.displaySubMode == 'managecorporationmembers') {
      title = game.player.corporation!.corporationName.toUpperCase() + ' - MEMBERS';
    } else if (game.displaySubMode == 'viewcorporations') {
      title = 'CORP LISTING';
    }

    return Container(
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Stack(
        children: [
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Text(title, style: TextStyles.STAGE_HEADER),
                  if (game.displaySubMode == 'viewcorporations')
                    Padding(
                      padding: EdgeInsets.only(left: app.standardPadding * 2),
                      child: MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () => viewCorporations(forceRefresh: true),
                          child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                        ),
                      ),
                    ),
                ],
              ),
              if (game.displaySubMode.isNotEmpty && game.displaySubMode != 'viewcorporations' && game.player.corporation != null)
                Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Text('CEO: ' + game.player.corporation!.owningPlayerName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_SMALL),
                    MouseRegion(
                      cursor: game.player.corporation!.owningPlayerID != game.activePlayerID ? SystemMouseCursors.click : SystemMouseCursors.basic,
                      child: GestureDetector(
                        onTap: () {
                          if (game.player.corporation!.owningPlayerName == game.player.playerName) {
                            return;
                          }

                          sendQuickMailMessage(game.player.corporation!.owningPlayerName);
                        },
                        child: Container(
                          width: mailWidth,
                          child: Icon(Icons.mail, color: game.player.corporation!.owningPlayerID == game.activePlayerID ? Colors.grey : Colors.white, size: TextStyles.MEDIUM_FONT_SIZE),
                        ),
                      ),
                    ),
                  ],
                ),
              SizedBox(height: app.standardPadding),
              Expanded(
                child: Container(
                  width: app.displayWidth,
                  height: app.displayHeight * .45,
                  //color: Colors.red,
                  child: Center(
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: game.displaySubMode == 'viewcorporations'
                          ? [
                              game.corporationsList == null
                                  ? Text('LOADING DATA...', style: TextStyles.DISPLAY_TEXT_SMALL)
                                  : corporationsListError != null
                                      ? Text(corporationsListError!, style: TextStyles.DISPLAY_TEXT_SMALL)
                                      : game.corporationsList!.isNotEmpty
                                      ? Expanded(child: corporationListingsGrid())
                                      : Text('No corporations available', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL)
                            ]
                          : game.displaySubMode == 'managecorporation'
                              ? [
                                  SingleChildScrollView(
                                    child: Container(
                                      width: app.displayWidth * .9,
                                      child: Column(
                                        mainAxisAlignment: MainAxisAlignment.start,
                                        children: [
                                          getManageCorporationButtonsWidget(),
                                        ],
                                      ),
                                    ),
                                  ),
                                ]
                              : [
                                  SizedBox(width: app.standardPadding * 5),
                                  if (game.player.corporationID == 0)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          formCorporation();
                                        },
                                        child: Column(
                                          mainAxisAlignment: MainAxisAlignment.center,
                                          children: [
                                            SizedBox(
                                              width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                              height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                              child: Image.asset('assets/images/formcorporation.png', fit: BoxFit.fill),
                                            ),
                                            SizedBox(height: app.standardPadding),
                                            Text('FORM\nCORPORATION', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                          ],
                                        ),
                                      ),
                                    ),
                                  if (game.player.corporationID > 0)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          game.displaySubMode = 'managecorporation';
                                          app.notifier.rebuildGameScreen();
                                        },
                                        child: Column(
                                          mainAxisAlignment: MainAxisAlignment.center,
                                          children: [
                                            SizedBox(
                                              width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                              height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                              child: CorporationLogoWidget(
                                                galaxyID: game.activeGalaxyID,
                                                corporationID: game.player.corporation!.corporationID,
                                                // Always resolve the player's corporation logo publicly. The server
                                                // is authoritative and the widget falls back on a genuine miss.
                                                hasCustomLogo: true,
                                                customLogoRevision: game.player.corporation!.customLogoRevision,
                                                size: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                                fallback: Image.asset('assets/images/managecorporation.png', fit: BoxFit.fill),
                                              ),
                                            ),
                                            SizedBox(height: app.standardPadding),
                                            Text('VIEW\n' + game.player.corporation!.corporationName.toUpperCase(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                          ],
                                        ),
                                      ),
                                    ),
                                  SizedBox(width: app.standardPadding * 10),
                                  MouseRegion(
                                    cursor: SystemMouseCursors.click,
                                    child: GestureDetector(
                                      onTap: viewCorporations,
                                      child: Column(
                                        mainAxisAlignment: MainAxisAlignment.center,
                                        children: [
                                          SizedBox(
                                            width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                            height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .325,
                                            child: Image.asset('assets/images/corporationslist.png', fit: BoxFit.fill),
                                          ),
                                          SizedBox(height: app.standardPadding),
                                          Text('VIEW\nCORPORATIONS', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                        ],
                                      ),
                                    ),
                                  ),
                                  SizedBox(width: app.standardPadding * 5),
                                ],
                    ),
                  ),
                ),
              ),
            ],
          ),
          if (game.invites.isNotEmpty)
            Positioned(
              top: app.standardPadding * 1,
              right: app.standardPadding * 3,
              width: app.standardPadding * 7,
              height: app.standardPadding * 7 * (14 / 20),
              child: SizedBox(
                width: app.standardPadding * 7,
                height: app.standardPadding * 7 * (14 / 20),
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      Corporation inviteCorp = game.invites[0];

                      app.showSimpleDialog('CORPORATION INVITE', 'YOU HAVE BEEN INVITED TO JOIN ' + inviteCorp.corporationName.toUpperCase() + '. ACCEPT?', ['YES', 'NO'], (btn) {
                        if (btn == 'YES' || btn == 'NO') {
                          // if they hit escape, nothing should happen
                          game.actionInProgress = true;

                          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                            app.galaxyManager.answerShareholderInvite(game.activeGalaxyID, inviteCorp.corporationID, btn == 'YES', (result) {
                              game.actionInProgress = false;

                              if (result == ProtocolCodes.SUCCESS) {
                                game.invites.removeWhere((c) => c.corporationID == inviteCorp.corporationID);
                                inviteCorp.removeInvite(game.player.playerName);

                                if (btn == 'YES') {
                                  game.player.corporationID = inviteCorp.corporationID;
                                  game.player.corporation = inviteCorp;

                                  app.showFlushbarMessage('JOIN COMPLETE!');
                                } else {
                                  app.showFlushbarMessage('INVITE REJECTED.');
                                }
                              }

                              app.clearBanner();
                            });
                          });

                          if (btn == 'YES') {
                            app.showBanner('JOINING ' + inviteCorp.corporationName.toUpperCase() + '...');
                          } else {
                            app.showBanner('REJECTING ' + inviteCorp.corporationName.toUpperCase() + '...');
                          }
                        }
                      });
                    },
                    child: Image.asset('assets/images/emailicon.png', fit: BoxFit.fill),
                  ),
                ),
              ),
            ),
          if (game.invites.isNotEmpty)
            Positioned(
              top: app.standardPadding * .25,
              right: app.standardPadding * 2,
              width: app.standardPadding * 3,
              height: app.standardPadding * 3,
              child: IgnorePointer(
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Icon(
                    Icons.circle,
                    color: Colors.red,
                    size: 28,
                  ),
                ),
              ),
            ),
          if (game.invites.isNotEmpty)
            Positioned(
              top: app.standardPadding * .25,
              right: app.standardPadding * 2,
              width: app.standardPadding * 3,
              height: app.standardPadding * 3,
              child: IgnorePointer(
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Center(
                    child: Text(game.invites.length.toString(), style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}
