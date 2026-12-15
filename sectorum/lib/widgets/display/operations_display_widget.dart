import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/planet_tile_widget.dart';
import 'package:sectorum/widgets/port_item_widget.dart';
import 'package:sectorum/widgets/quests/quest_widget.dart';
import 'package:sectorum/widgets/sector_item_widget.dart';
import 'package:sectorum/widgets/ship_tile_widget.dart';

class OperationsDisplayWidget extends StatefulWidget {
  @override
  State<OperationsDisplayWidget> createState() => _OperationsDisplayWidgetState();
}

class _OperationsDisplayWidgetState extends State<OperationsDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  ScrollController planetScrollController = ScrollController();

  String sectorsSubTab = 'EXPLORED';

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;

      if (game.operationsData.isEmpty) {
        game.loadOperationsData(() {
          setState(() {});
        });
      }
    }
  }

  Widget getTabWidget(String tabKey, [String? labelText]) {
    String displayLabel = labelText ?? tabKey;
    bool isActive = tabKey == game.activeOperationsTab;
    return MouseRegion(
      cursor: isActive ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          if (!isActive) {
            game.activeOperationsTab = tabKey;
            setState(() {});
          }
        },
        child: Container(
          padding: EdgeInsets.all(2),
          decoration: BoxDecoration(
            color: isActive ? Colors.blueAccent : const Color.fromARGB(255, 17, 76, 123),
            border: Border.all(width: 1.0, color: Colors.white),
          ),
          child: Text(displayLabel, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM_SMALL),
        ),
      ),
    );
  }

  Widget getQuestsWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<Quest> quests = game.operationsData.containsKey('quests') ? game.operationsData['quests']! : [];

    // Sort quests: Active first, then non-completed, then completed, with claimed last
    quests.sort((a, b) {
      if (a.questData.toString() == 'claimed' && b.questData.toString() != 'claimed') return 1;
      if (a.questData.toString() != 'claimed' && b.questData.toString() == 'claimed') return -1;
      if (a.active && !b.active) return -1;
      if (!a.active && b.active) return 1;
      if (!a.completed && b.completed) return -1;
      if (a.completed && !b.completed) return 1;
      return 0;
    });

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: GridView.builder(
          controller: planetScrollController,
          gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
            crossAxisCount: app.portraitDisplay ? 3 : 7, // Number of columns
            crossAxisSpacing: 15, // Horizontal space between tiles
            mainAxisSpacing: 15, // Vertical space between tiles
            childAspectRatio: 1, // Aspect ratio of each tile
          ),
          itemCount: quests.length,
          itemBuilder: (context, index) {
            Quest quest = quests[index];

            String descToUse = quest.description;

            if (quest.completed) {
              if (quest.completedDescription.isNotEmpty) {
                descToUse = quest.completedDescription;
              }
            } else if (quest.accepted) {
              if (quest.inProgressDescription.isNotEmpty) {
                descToUse = quest.inProgressDescription;
              }
            }

            String formattedQuestDescription = descToUse.replaceAll(r'\n', '\n');
            return MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  List<String> buttons = ['Close'];

                  if (quest.completed == true && quest.questData != 'claimed') {
                    buttons.add('Claim Reward');
                  }

                  app.showSimpleDialog(
                    quest.questName,
                    formattedQuestDescription,
                    buttons,
                    type: 'largeLandscapeDialog',
                    contentAlignment: Alignment.center,
                    (btn) {
                      if (btn == 'Close') {
                        app.closeDialog();
                      } else if (btn == 'Claim Reward') {
                        quest.rewardQuest(game.activeGalaxyID, game.activePlayerID);
                      }
                    },
                  );
                },
                child: Card(
                  color: Colors.black,
                  shape: RoundedRectangleBorder(
                    side: BorderSide(
                      color: quest.active
                          ? Colors.red
                          : (quest.completed && quest.questData == 'claimed')
                              ? Colors.white54
                              : Colors.green,
                      width: 2,
                    ),
                    borderRadius: BorderRadius.circular(4),
                  ), // Default border for non-active quests
                  child: Container(
                    width: app.standardPadding * 6,
                    height: app.standardPadding * 8,
                    padding: EdgeInsets.all(app.standardPadding),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: <Widget>[
                        Expanded(
                          child: Container(
                            decoration: BoxDecoration(
                              border: Border.all(width: 1.0, color: Colors.white),
                            ),
                            child: Image.asset(quest.fullQuestImagePath, fit: BoxFit.fill),
                          ),
                        ),
                        Padding(
                          padding: EdgeInsets.all(2.0),
                          child: Text(
                            quest.questName,
                            textAlign: TextAlign.center,
                            softWrap: false,
                            style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                          ),
                        ),
                        Text(
                            quest.questData.toString() == 'claimed'
                                ? 'CLAIMED'
                                : quest.completed.toString() == 'true'
                                    ? (quest.questData != 'claimed' ? 'COMPLETED\nCLAIM REWARD!' : 'COMPLETED')
                                    : quest.active.toString() == 'true'
                                        ? 'ACTIVE'
                                        : 'INACTIVE',
                            textAlign: TextAlign.center,
                            style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),

                        // Add other quest details here
                      ],
                    ),
                  ),
                ),
              ),
            );
          },
        ),
      ),
    );
  }

  Widget getShipsWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<Ship> ships = [...game.player.ships.values.toList()];
    ships.removeWhere((s) => s.currentSectorNumber == -1);

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Container(
            width: tabWidth,
            height: tabHeight * 5,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (int x = 0; x < 20; x++)
                  Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      for (int i = x * 5; i < ships.length && i < (x * 5) + 5; i++) ShipTileWidget(ships[i], app.standardPadding * 10, showSectorNumber: true, showOwningPlayerName: false),
                    ],
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getMinesWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<SectorItem> mines = game.operationsData.containsKey('mines') ? game.operationsData['mines']! : [];

    List<Widget> mineRows = [];

    for (int x = 0; x < 20; x++) {
      List<Widget> mineWidgets = [];

      for (int i = x * 7; i < mines.length && i < (x * 7) + 7; i++) {
        SectorItem si = mines[i];

        mineWidgets.add(
          SectorItemWidget(si, true, () {
            game.display = 'starmap';
            game.displayArgs['focusonsectornumber'] = si.sectorNumber;

            app.notifier.rebuildAll();
          }),
        );
      }

      mineRows.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: mineWidgets,
        ),
      );
    }

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: mineRows,
          ),
        ),
      ),
    );
  }

  Widget getFightersWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<SectorItem> fighters = game.operationsData.containsKey('fighters') ? game.operationsData['fighters']! : [];

    List<Widget> fighterRows = [];

    for (int x = 0; x < 20; x++) {
      List<Widget> fighterWidgets = [];

      for (int i = x * 7; i < fighters.length && i < (x * 7) + 7; i++) {
        SectorItem si = fighters[i];

        fighterWidgets.add(
          SectorItemWidget(si, true, () {
            game.display = 'starmap';
            game.displayArgs['focusonsectornumber'] = si.sectorNumber;

            app.notifier.rebuildAll();
          }),
        );
      }

      fighterRows.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: fighterWidgets,
        ),
      );
    }

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: fighterRows,
          ),
        ),
      ),
    );
  }

  Widget getPortsWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    int currentPlayerID = game.player.playerID;
    List<Port> playerPorts = game.operationsData.containsKey('ports') ? game.operationsData['ports']! : [];
    List<Widget> portRows = [];

    int portsPerRow = app.portraitDisplay ? 3 : 7;

    for (int x = 0; x < 20; x++) {
      List<Widget> portWidgets = [];

      for (int i = x * portsPerRow; i < playerPorts.length && i < (x * portsPerRow) + portsPerRow; i++) {
        Port port = playerPorts[i];

        portWidgets.add(
          PortItemWidget(port, true, () {
            game.display = 'starmap';
            game.displayArgs['focusonsectornumber'] = port.sectorNumber;

            app.notifier.rebuildAll();
          }),
        );
      }
      portRows.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: portWidgets,
        ),
      );
    }

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: portRows,
          ),
        ),
      ),
    );
  }

  Widget getPlanetsWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<Planet>? planets = game.operationsData.containsKey('planets') ? game.operationsData['planets']! : null;
    if (planets != null) {
      planets.sort((a, b) {
        int comp = a.sectorNumber.compareTo(b.sectorNumber);
        if (comp != 0) return comp;
        return a.planetName.compareTo(b.planetName);
      });
    }

    int planetsPerRow = app.portraitDisplay ? 3 : 6;

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Container(
            width: tabWidth,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: game.operationsData.isEmpty || planets == null
                  ? [
                      Text('RETRIEVING DATA...', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    ]
                  : planets.isEmpty
                      ? [
                          Text('NO PLANETS FOUND', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                        ]
                      : [
                          for (int x = 0; x < 200; x++)
                            Row(
                              mainAxisAlignment: MainAxisAlignment.start,
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                for (int i = x * planetsPerRow; i < planets.length && i < (x * planetsPerRow) + planetsPerRow; i++) PlanetTileWidget(planets[i], app.standardPadding * 16, showSectorNumber: true),
                              ],
                            ),
                        ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getTrackersWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<Ship>? trackedShips = game.operationsData.containsKey('trackedships') ? game.operationsData['trackedships']! : null;

    if (trackedShips != null) {
      trackedShips.removeWhere((s) => s.currentSectorNumber == -1);
    }

    int shipsPerRow = app.portraitDisplay ? 3 : 5;

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Container(
            width: tabWidth,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (int x = 0; x < 20; x++)
                  Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      for (int i = x * shipsPerRow; trackedShips != null && i < trackedShips.length && i < (x * shipsPerRow) + shipsPerRow; i++)
                        ShipTileWidget(
                          trackedShips[i],
                          app.standardPadding * 10,
                          showSectorNumber: true,
                          showOwningPlayerName: true,
                          clickFn: () {
                            game.display = 'starmap';
                            game.displayArgs['focusonsectornumber'] = trackedShips[i].currentSectorNumber;

                            app.notifier.rebuildAll();
                          },
                        ),
                    ],
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getTradeRoutesWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    List<Ship> shipsWithTradeRoutes = game.player.ships.values.where((s) => s.tradeRoutePath.isNotEmpty).toList();

    shipsWithTradeRoutes.removeWhere((s) => s.currentSectorNumber == -1);

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Scrollbar(
        controller: planetScrollController,
        child: SingleChildScrollView(
          controller: planetScrollController,
          scrollDirection: Axis.vertical,
          child: Container(
            width: tabWidth,
            //color: Colors.green,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                for (int x = 0; x < 20; x++)
                  Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      for (int i = x * 5; shipsWithTradeRoutes.isNotEmpty && i < shipsWithTradeRoutes.length && i < (x * 5) + 5; i++)
                        ShipTileWidget(
                          shipsWithTradeRoutes[i],
                          app.standardPadding * 10,
                          showSectorNumber: true,
                          showOwningPlayerName: false,
                          showTradeRouteInfo: true,
                          clickFn: () {
                            game.display = 'starmap';
                            game.displayArgs['focusonsectornumber'] = shipsWithTradeRoutes[i].currentSectorNumber;

                            app.notifier.rebuildAll();
                          },
                        ),
                    ],
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getOperationsWidget() {
    if (game.activeOperationsTab == 'QUESTS') {
      return getQuestsWidget();
    } else if (game.activeOperationsTab == 'SHIPS') {
      return getShipsWidget();
    } else if (game.activeOperationsTab == 'PLANETS') {
      return getPlanetsWidget();
    } else if (game.activeOperationsTab == 'PORTS') {
      return getPortsWidget();
    } else if (game.activeOperationsTab == 'FIGHTERS') {
      return getFightersWidget();
    } else if (game.activeOperationsTab == 'MINES') {
      return getMinesWidget();
    } else if (game.activeOperationsTab == 'TRADE ROUTES') {
      return getTradeRoutesWidget();
    } else if (game.activeOperationsTab == 'SECTORS') {
      return getSectorsWidget();
    } else {
      return getTrackersWidget();
    }
  }

  Widget getSectorsWidget() {
    double tabWidth = app.displayWidth - (app.standardPadding * 2);
    double tabHeight = app.display2Height * .85 - (app.standardPadding * 2);

    // Get explored sectors
    List<int> sectors = game.visitedSectorData.keys.toList();
    sectors.sort();

    // Determine number of columns based on screen width
    int cols = app.portraitDisplay ? 5 : 10;

    // Calculate percentage
    int totalSectors = game.galaxy.getIntProperty('numberOfSectors', 1000);
    double percentage = totalSectors > 0 ? (sectors.length / totalSectors) * 100 : 0;

    return Container(
      width: tabWidth,
      height: tabHeight,
      child: Column(
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              // Explored sectors count display
              Container(
                padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 2, vertical: app.standardPadding * 0.5),
                decoration: BoxDecoration(
                  color: Colors.black54,
                  border: Border.all(color: Colors.white),
                  borderRadius: BorderRadius.circular(4),
                ),
                child: Text(
                  'EXPLORED: ${sectors.length} / $totalSectors',
                  style: TextStyles.DISPLAY_TEXT_SMALL,
                ),
              ),
              SizedBox(width: app.standardPadding * 2),
              // Galaxy explored percentage display
              Container(
                padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 2, vertical: app.standardPadding * 0.5),
                decoration: BoxDecoration(
                  color: Colors.black54,
                  border: Border.all(color: Colors.green),
                  borderRadius: BorderRadius.circular(4),
                ),
                child: Text(
                  '${percentage.toStringAsFixed(1)}% EXPLORED',
                  style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.green),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: Container(
              width: tabWidth,
              padding: EdgeInsets.all(app.standardPadding),
              decoration: BoxDecoration(
                color: Colors.black54,
                border: Border.all(color: Colors.white24),
              ),
              child: sectors.isEmpty
                  ? Center(child: Text('NO SECTORS EXPLORED YET', style: TextStyles.DISPLAY_TEXT_MEDIUM))
                  : Scrollbar(
                      controller: planetScrollController,
                      child: GridView.builder(
                        controller: planetScrollController,
                        gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
                          crossAxisCount: cols,
                          mainAxisExtent: 30, // Fixed height for rows
                        ),
                        itemCount: sectors.length,
                        itemBuilder: (context, index) {
                          return Center(
                            child: Text(
                              sectors[index].toString(),
                              style: TextStyle(
                                fontFamily: 'monospace',
                                fontSize: TextStyles.MEDIUM_FONT_SIZE,
                                color: Colors.white,
                              ),
                            ),
                          );
                        },
                      ),
                    ),
            ),
          ),
        ],
      ),
    );
  }


  @override
  Widget build(BuildContext context) {
    int totalFighters = 0;
    if (game.operationsData.containsKey('fighters')) {
      for (SectorItem f in game.operationsData['fighters'] as List<SectorItem>) {
        totalFighters += f.itemCount;
      }
    }

    int totalMines = 0;
    if (game.operationsData.containsKey('mines')) {
      for (SectorItem m in game.operationsData['mines'] as List<SectorItem>) {
        totalMines += m.itemCount;
      }
    }

    return Container(
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Icon(Icons.refresh, color: Colors.transparent, size: app.portraitDisplay ? TextStyles.XL_FONT_SIZE : TextStyles.LARGE_FONT_SIZE),
              Text('OPERATIONS', style: TextStyles.STAGE_HEADER),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    game.operationsData.clear();
                    game.loadOperationsData(() {
                      setState(() {});
                    });
                    setState(() {});
                  },
                  child: Container(
                    clipBehavior: Clip.none,
                    child: Stack(
                      clipBehavior: Clip.none,
                      children: [
                        Icon(Icons.refresh, color: game.operationsDataOutOfDate ? Colors.red : Colors.white, size: app.portraitDisplay ? TextStyles.XL_FONT_SIZE : TextStyles.LARGE_FONT_SIZE),
                        if (!game.operationsDataOutOfDate)
                          Positioned(
                            top: app.standardPadding * 3,
                            right: 0,
                            child: Text('*** OPERATIONS DATA DOES\nNOT AUTO-REFRESH', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL),
                          ),
                        if (game.operationsDataOutOfDate)
                          Positioned(
                            top: app.standardPadding * 3,
                            right: 0,
                            child: Text('*** OPERATIONS DATA MAY\nBE OUT OF DATE', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.red)),
                          ),
                      ],
                    ),
                  ),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Container(
            alignment: Alignment.topCenter,
            width: app.displayWidth,
            height: app.standardPadding * 3,
            color: Colors.transparent,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                getTabWidget('SHIPS'),
                SizedBox(width: app.standardPadding),
                getTabWidget('PLANETS'),
                SizedBox(width: app.standardPadding),
                getTabWidget('PORTS'),
                SizedBox(width: app.standardPadding),
                getTabWidget('FIGHTERS', 'FIGHTERS ($totalFighters)'),
                SizedBox(width: app.standardPadding),
                getTabWidget('MINES', 'MINES ($totalMines)'),
                SizedBox(width: app.standardPadding),
                getTabWidget('TRACKERS'),
                SizedBox(width: app.standardPadding),
                getTabWidget('TRADE ROUTES'),
                SizedBox(width: app.standardPadding),
                getTabWidget('QUESTS', 'QUESTS' + (game.operationsData.containsKey('quests') && game.operationsData['quests']!.where((q) => q.completed && q.questData != 'claimed').isNotEmpty ? ' ★' : '')),
                SizedBox(width: app.standardPadding),
                getTabWidget('SECTORS'),
              ],
            ),
          ),
          Container(
            alignment: Alignment.topCenter,
            width: app.displayWidth,
            height: app.display2Height * .85,
            padding: EdgeInsets.all(app.standardPadding),
            decoration: BoxDecoration(
              color: Colors.black87,
              border: Border.all(width: 1.0, color: Colors.blueAccent),
            ),
            child: getOperationsWidget(),
          ),
        ],
      ),
    );
  }
}
