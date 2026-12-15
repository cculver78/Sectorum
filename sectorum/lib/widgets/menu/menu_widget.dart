import 'dart:math';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/pubdev/property_change_notifier/property_change_notifier.dart';
import 'package:sectorum/screens/game_screen.dart';
import 'package:sectorum/server.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/galaxy_status_widget.dart';
import 'package:sectorum/widgets/server_status_widget.dart';

class MenuWidget extends StatefulWidget {
  const MenuWidget({super.key});

  @override
  State<MenuWidget> createState() => _MenuWidgetState();
}

class _MenuWidgetState extends State<MenuWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  String hoveringOver = '';

  // Static const to avoid recreating on every getMenuButton() call
  static const Map<String, String> _buttonIcons = {
    'MAIN DISPLAY': 'menu_home_icon.png',
    'SHIP': 'menu_ship_icon.png',
    'OPERATIONS': 'menu_operations_icon.png',
    'STARMAP': 'menu_starmap_icon.png',
    'CORPORATION': 'menu_corporation_icon.png',
    'COMMUNICATIONS': 'menu_communications_icon.png',
    'COMMS': 'menu_communications_icon.png',
    'LOGBOOK': 'menu_logbook_icon.png',
    'PROFILE': 'menu_profile_icon.png',
    'LEADERBOARD': 'menu_leaderboard_icon.png',
    'DATABASE': 'menu_database_icon.png',
    'NEWS DISABLED': 'menu_news_icon.png',
    'ROADMAP DISABLED': 'menu_roadmap_icon.png',
    'FEEDBACK': 'menu_feedback_icon.png',
    'DEBUG MENU': 'menu_debug_icon.png',
  };

  Widget getMenuButton(String text, [bool debugButton = false]) {
    double bw = app.menuWidth - (app.standardPadding * 2);
    double bh = app.menuHeight * .06;

    if (debugButton) {
      bw = bw * .48;
    }

    if (app.portraitDisplay) {
      bw = app.menuWidth * .2;
      bh = app.menuHeight * .4;
    }



    return MouseRegion(
      cursor: text.contains('DISABLED') ? SystemMouseCursors.basic : SystemMouseCursors.click,
      onEnter: (event) {
        if (hoveringOver != 'BTN_' + text) {
          hoveringOver = 'BTN_' + text;
          setState(() {});
        }
      },
      onExit: (event) {
        hoveringOver = '';
        setState(() {});
      },
      child: GestureDetector(
        onTap: () {
          if (app.showingDialog || game.showingCustomWidgetOverlay || game.showingCustomWidgetOverlay2 || text.isEmpty || (app.versionMismatch && !app.user.isAdmin)) {
            app.showFlushbarMessage('CLIENT VERSION MISMATCH. LOG OUT. CLEAR YOUR CACHE. AND REFRESH.');
            return;
          }

          if (text.contains('DISABLED')) {
            return;
          }

          if (game.galaxy.closed && !app.user.isAdmin) {
            app.returnToHomeScreen(game.activeGalaxyID, game.activePlayerID, context);
          }

          if (app.showingConsole) {
            app.showingConsole = false;
          }

          if (game.player.playerArrivalMessage.isNotEmpty) {
            game.player.clearPlayerArrivalMessage();
            app.galaxyManager.clearPlayerArrivalMessage(game.activeGalaxyID, (_) {});
          }

          if (text == 'DEBUG MENU') {
            if (app.hideMenuAndHeaderMode) {
              app.hideMenuAndHeaderMode = false;
              double sw = MediaQuery.of(context).size.width;
              double sh = MediaQuery.of(context).size.height;
              app.initScreen(sw, sh);
            }
            app.showingDebugMenu = true;
          } else if (text == 'CLOSE DEBUG MENU') {
            app.showingDebugMenu = false;
          } else if (text == 'DEBUG 1') {
            // for testing
            game.exturnWarningActive = true;
          } else if (text == 'DEBUG 2') {
            // for testing
          } else if (text == 'GALAXY STATUS') {
            app.showCustomWidgetDialog(GalaxyStatusWidget(), app.stageContentWidth * .8, app.stageContentHeight * .8);
          } else if (text == 'SERVER STATUS') {
            app.showCustomWidgetDialog(ServerStatusWidget(), app.stageContentWidth * .8, app.stageContentHeight * .8);
          } else if (text == 'SQL') {
            if (app.user.loginID == 'mike' || app.user.loginID == 'chuck') {
              game.display = 'sql';
              game.displaySubMode = '';
            }
          } else if (text == 'ADD NPC SHIP') {
            app.showSimpleDialog('ADD NPC SHIP', 'SELECT THE TYPE OF SHIP YOU WISH TO ADD:', ['ALIEN', 'POLICE', 'PIRATE', 'CANCEL'], (btn) {
              game.actionInProgress = true;

              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                app.galaxyManager.executeAdminDebugMenuCommand(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, text.replaceAll(' ', '').replaceAll('\n', '').toLowerCase(), btn, (result) async {
                  game.actionInProgress = false;
                  if (result.startsWith('1')) {
                    game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.currentSectorNumber, true, true, true);
                  }

                  app.clearBanner();
                });
              });

              app.showBanner('EXECUTING DEBUG COMMAND...');
            });
          } else if (text == 'ASSUME PLAYER') {
            app.showTextEntryDialog('USER LOGIN ID:', '', true, (btn, userLoginID) {
              if (btn == 'DONE') {
                if (userLoginID.isNotEmpty) {
                  //user.sessionGUID + Constants.TW_SEPARATOR + user.userID + Constants.TW_SEPARATOR + newPlayer.playerID;
                  game.actionInProgress = true;

                  Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                    app.galaxyManager.assumePlayer(game.activeGalaxyID, userLoginID, (result) {
                      game.actionInProgress = false;

                      if (result != '0') {
                        List<String> rarr = result.split(Constants.TW_SEPARATOR);

                        String newSessionGUID = rarr[0];
                        String newUserID = rarr[1];
                        String newPlayerID = rarr[2];

                        SectorumUser user = SectorumUser();
                        user.userID = int.parse(newUserID);
                        user.loginID = userLoginID;
                        user.isAdmin = true;
                        user.sessionGUID = newSessionGUID;

                        app.user = user;
                        app.activeUserID = user.userID;

                        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                          app.galaxyManager.playerLaunchedGalaxy(game.activeGalaxyID, (result) {
                            app.game.actionInProgress = false;

                            int gid = game.activeGalaxyID;
                            int gv = game.activeGalaxyDataVersion;

                            app.game = SectorumGame();
                            app.game.activeGalaxyID = gid;
                            app.game.activeGalaxyDataVersion = gv;

                            app.closeStreams();
                            Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const GameScreen()));
                          });
                        });

                        app.showBanner('LAUNCHING GALAXY...');

                        return;
                      }

                      app.clearBanner();
                    });
                  });

                  app.showBanner('ASSUMING PLAYER...');
                }
              }
            });
          } else if (text == 'JUMP TO SECTOR #') {
            app.showNumericEntryDialog('JUMP TO SECTOR #:', '', true, 9, 0, (btn, val) {
              if (game.player.currentShip.cloaked) {
                return;
              }

              if (game.player.currentShip.currentPortID > 0) {
                app.showFlushbarMessage('DISEMBARK FIRST.');
                return;
              }

              if (game.player.currentShip.currentPlanetID > 0) {
                app.showFlushbarMessage('LAUNCH FIRST.');
                return;
              }

              if (game.player.currentShip.towingShipID > 0) {
                app.showFlushbarMessage('RELEASE TOW FIRST.');
                return;
              }

              if (game.player.currentShip.beingTowedByShipID > 0) {
                app.showFlushbarMessage('BREAK TOW FIRST.');
                return;
              }

              if (btn == 'DONE') {
                game.actionInProgress = true;

                int sectorNumber = int.parse(val);

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.placeShip(game.activeGalaxyID, game.player.currentShipID, sectorNumber, (result) async {
                    game.actionInProgress = false;

                    if (result != '0') {
                      game.player.lastSectorNumber = game.player.currentSectorNumber;
                      game.player.currentSectorNumber = sectorNumber;

                      game.player.currentShip.lastSectorNumber = game.player.currentSectorNumber;
                      game.player.currentShip.currentSectorNumber = sectorNumber;
                      game.player.currentShip.currentPlanetID = 0;
                      game.player.currentShip.currentPortID = 0;
                      game.player.currentShip.sectorEntryStatus = 1;
                      game.player.currentShip.sectorEntryReport = "";
                      game.player.currentShip.failedOfferCount = 0;
                      game.player.currentShip.failedOfferPortID = 0;

                      game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, sectorNumber);
                      game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, sectorNumber, true, true, true);

                      game.doSectorVisitedDataUpdate(game.currentSector);

                      game.display = 'sector';
                      game.displaySubMode = '';
                      game.displayArgs.clear();

                      app.showFlushbarMessage('SHIP MOVED!');
                    } else {
                      app.showFlushbarMessage('UNABLE TO MOVE SHIP.');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('MOVING SHIP...');
              }
            });
          } else if (text == 'CHECK EXTURN') {
            game.actionInProgress = true;
            app.showBanner('CHECKING EXTURN LOG...');
            
            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              SectorumApp.instance.galaxyManager.checkExturn(game.activeGalaxyID).then((logContent) {
                game.actionInProgress = false;
                app.clearBanner();
                
                // Convert escaped newlines to actual newlines
                String formattedLog = logContent
                    .replaceAll('\\r\\n', '\n')
                    .replaceAll('\\n', '\n')
                    .replaceAll('\\r', '\n');
                
                // Show log content in a scrollable custom widget
                app.showCustomWidgetDialog(
                  _ExturnLogWidget(logContent: formattedLog),
                  app.stageContentWidth * .85,
                  app.stageContentHeight * .85,
                );
              });
            });
          } else if (text == 'ERROR LOG') {
            app.showingErrorLog = true;
            app.notifier.rebuildAll();
          } else if (text == 'GIVE INVENTORY\nITEM') {
            app.showTextEntryDialog('INV ITEM NAME:', '', true, (btn, itemKey) {
              if (btn == 'DONE') {
                app.showTextEntryDialog('ITEM NAME: ' + itemKey + '\n\nINV ITEM DETAILS:\nCREW=crewName + "|" + crewDescription + "|" + crewRace\nARTIFACT = name + "|" + description + "|" + power + "|" + powerDescription;\n\nENTER ITEM DETAILS:', '', false, (btn, itemDetails) {
                  if (btn == 'DONE') {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.executeAdminDebugMenuCommand(
                          game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, text.replaceAll(' ', '').replaceAll('\n', '').toLowerCase(), itemKey + '____DEBUG____' + (itemDetails.isEmpty ? 'NONE' : itemDetails.replaceAll('|', '[PIPE]')), (result) async {
                        game.actionInProgress = false;

                        if (result.startsWith('1')) {
                          List<Ship> ships = await app.galaxyManager.getPlayerShips(game.activeGalaxyID);

                          game.player.ships.clear();

                          for (Ship ship in ships) {
                            game.player.ships[ship.shipID] = ship;
                          }
                        }

                        app.clearBanner();
                      });
                    });

                    app.showBanner('ADDING...');
                  }
                }, maxLength: 500, dialogType: 'mediumLandscapeDialog');
              }
            });
          } else if (text.startsWith('GIVE ') || text.startsWith('TAKE ') || text.contains('DEBUG') || text == 'MAKE GOD' || text == 'RUN EXTURN' || text.startsWith('ADD ') || text == 'MAP SECTORS 1-10' || text.contains('CREATE') || text.contains('FILL') || text.contains('HOUSEKEEPING')) {
            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
            app.bannerData.message = 'EXECUTING DEBUG COMMAND...';
            app.bannerData.duration = 0;
            app.showingBanner = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.executeAdminDebugMenuCommand(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, text.replaceAll(' ', '').replaceAll('\n', '').toLowerCase(), '', (result) async {
                if (result.startsWith('1')) {
                  if (text == 'GIVE CREDITS') {
                    game.player.currentShip.credits += 1000000;
                  } else if (text == 'GIVE XPS') {
                    game.player.experience += 1000;
                  } else if (text == 'GIVE ALIGNMENT') {
                    game.player.alignment += 100;
                  } else if (text == 'TAKE ALIGNMENT') {
                    game.player.alignment -= 100;
                  } else if (text == 'GIVE TURNS') {
                    game.player.turnsLeft += 1000;
                  } else if (text == 'GIVE EQUIPMENT' || text == 'GIVE ALL CREW' || text == 'GIVE FIGS_SHIELDS_HOLDS' || text == 'GIVE COLONISTS' || text == 'GIVE FUEL_ORE_EQUIP' || text == 'MAKE GOD') {
                    List<Ship> ships = await app.galaxyManager.getPlayerShips(game.activeGalaxyID);

                    game.player.ships.clear();

                    for (Ship ship in ships) {
                      game.player.ships[ship.shipID] = ship;
                    }

                    if (text == 'MAKE GOD') {
                      game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.currentSectorNumber, true, true, true);
                    }
                  } else if (text == 'FILL PLANET') {
                    game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);
                  } else if (text == 'CREATE DEFENDER L1') {
                    game.showFlushbarMessage(context, 'EXTURN COMPLETED');
                  } else if (text == 'ADD NAVHAZ') {
                    game.currentSector.navHaz += 5.0;
                  } else if (text == 'MAP SECTORS 1-10') {
                    String vsdStr = await app.galaxyManager.getVisitedSectorData(game.activeGalaxyID);

                    if (vsdStr.isNotEmpty) {
                      List<String> vsdStrArr = vsdStr.split('|');

                      for (String str in vsdStrArr) {
                        VisitedSectorData vsd = VisitedSectorData(game.activeGalaxyID, game.activePlayerID);
                        vsd.importString(str);
                        game.visitedSectorData[vsd.sectorNumber] = vsd;
                      }
                    }
                  } else if (text == 'ADD CITADEL LEVEL') {
                    Planet? planet = game.currentSector.getPlanetByID(game.player.currentShip.currentPlanetID);
                    if (planet != null) {
                      if (planet.citadelLevel < 6) {
                        planet.citadelLevel++;
                      }
                    }
                  } else if (text == 'ADD ADVENTURE') {
                    game.currentSector.adventureType = result.split('_')[1];
                  }
                }

                app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                app.showingBanner = false;

                app.notifier.rebuildGameScreen();
              });
            });
          } else if (text == 'MAIN DISPLAY') {
            game.display = 'sector';
            game.displaySubMode = '';
          } else if (text == 'SHOW CONSOLE') {
            app.showingConsole = true;
            app.notifier.rebuildAll();
          } else if (text == 'HIDE CONSOLE') {
            app.showingConsole = false;
            app.notifier.rebuildAll();
          } else {
            if (game.activeCasinoGame.isNotEmpty && game.casinoGameStarted && !game.casinoGameFinished) {
              if (text == 'CASINO') {
                return;
              }

              app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
                if (btn == 'YES') {
                  app.game.leaveCasino();

                  game.display = text.toLowerCase();
                  game.displaySubMode = '';

                  if (game.display == 'communications') {
                    game.newSubspaceMail = false;
                    game.newSubspaceRadioMessage = false;
                  }

                  app.notifier.rebuildAll();
                }
              });
            } else {
              if (text != 'CASINO') {
                game.clearAutopilot();
                game.resetTradeRouteArgs();
                game.leaveCasino();
              }

              game.display = text == 'COMMS' ? 'communications' : text.toLowerCase();
              game.displaySubMode = '';

              if (game.display == 'communications') {
                game.newSubspaceMail = false;
                game.newSubspaceRadioMessage = false;
              } else {
                DateTime twoMinutesAgo = DateTime.now();
                twoMinutesAgo = twoMinutesAgo.subtract(Duration(minutes: 2));

                if (game.lastEmailCheck.millisecondsSinceEpoch < twoMinutesAgo.millisecondsSinceEpoch) {
                  game.lastEmailCheck = DateTime.now();

                  app.galaxyManager.playerHasUnreadEmail(game.activeGalaxyID, (result) {
                    if (result == 'Y') {
                      game.newSubspaceMail = true;
                      app.notifier.rebuildMenu();
                    }
                  });
                }
              }
            }
          }

          app.notifier.rebuildAll();
        },
        child: Stack(
          children: [
            Container(
              width: bw,
              height: bh,
              margin: EdgeInsets.only(top: app.standardPadding * .5),
              decoration: BoxDecoration(
                color: (hoveringOver == ('BTN_' + text)) ? Constants.BUTTON_COLOR_DARK : Constants.BUTTON_COLOR,
                border: Border.all(width: 1.0, color: Colors.white),
              ),
              child: Stack(
                children: [
                  if (!text.contains('DISABLED'))
                    Positioned(
                      left: 0,
                      top: 0,
                      width: bw,
                      height: bh,
                      child: Opacity(
                        opacity: .85,
                        child: Container(
                          color: const Color(0xFF3A7D42),
                          width: bw,
                          height: bh,
                          child: Image.asset('assets/images/buttontexturelandscape.png', fit: BoxFit.fill),
                        ),
                      ),
                    ),
                  Center(
                    child: Container(
                      width: bw - 4,
                      height: bh - 4,
                      decoration: BoxDecoration(
                        color: text.contains('DISABLED') ? Colors.grey[700] : Colors.transparent,
                        border: Border.all(width: 1.0, color: Colors.black),
                      ),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: bw - 8,
                      height: bh - 8,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                      ),
                    ),
                  ),
                  Container(
                    width: bw,
                    height: bh,
                    padding: EdgeInsets.all(app.standardPadding * .5),
                    child: Center(
                      child: app.hideMenuAndHeaderMode
                          ? Image.asset('assets/images/' + _buttonIcons[text]!, fit: BoxFit.fitWidth)
                          : Text(text.replaceAll('DISABLED', ''),
                              textAlign: TextAlign.center,
                              style: (debugButton
                                  ? TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: (text.contains('DISABLED') ? Colors.white54 : Colors.white))
                                  : text.length > 15
                                      ? TextStyles.TEXT_SMALL.copyWith(color: (text.contains('DISABLED') ? Colors.white54 : Colors.white))
                                      : TextStyles.TEXT_MEDIUM.copyWith(color: (text.contains('DISABLED') ? Colors.white54 : Colors.white)))),
                    ),
                  ),
                ],
              ),
            ),
            if (text == 'CORPORATION' && game.invites.isNotEmpty)
              Positioned(
                right: 5,
                top: 10,
                width: app.standardPadding * 4,
                height: app.standardPadding * 4,
                child: Container(
                  width: app.standardPadding * 4,
                  height: app.standardPadding * 4,
                  child: Icon(
                    Icons.email,
                    color: Colors.yellow,
                    size: TextStyles.LARGE_FONT_SIZE,
                    shadows: Decorations.TEXT_SHADOW_TIGHT,
                  ),
                ),
              ),
            if ((text == 'COMMUNICATIONS' || text == 'COMMS') && game.newSubspaceMail)
              Positioned(
                right: 5,
                top: 10,
                width: app.standardPadding * 4,
                height: app.standardPadding * 4,
                child: Container(
                  width: app.standardPadding * 4,
                  height: app.standardPadding * 4,
                  child: Icon(
                    Icons.email,
                    color: Colors.yellow,
                    size: TextStyles.LARGE_FONT_SIZE,
                    shadows: Decorations.TEXT_SHADOW_TIGHT,
                  ),
                ),
              ),
            if ((text == 'COMMUNICATIONS' || text == 'COMMS') && game.newSubspaceRadioMessage)
              Positioned(
                right: 5,
                top: 10,
                width: app.standardPadding * 4,
                height: app.standardPadding * 4,
                child: Container(
                  width: app.standardPadding * 4,
                  height: app.standardPadding * 4,
                  child: Icon(
                    Icons.chat_rounded,
                    color: Colors.yellow,
                    size: TextStyles.LARGE_FONT_SIZE,
                    shadows: Decorations.TEXT_SHADOW_TIGHT,
                  ),
                ),
              ),
            if (text == 'OPERATIONS' && game.operationsData.containsKey('quests') && game.operationsData['quests']!.where((q) => q.completed && q.questData != 'claimed').isNotEmpty)
              Positioned(
                right: 5,
                top: 10,
                width: app.standardPadding * 4,
                height: app.standardPadding * 4,
                child: Container(
                  width: app.standardPadding * 4,
                  height: app.standardPadding * 4,
                  child: Icon(
                    Icons.star,
                    color: Colors.yellow,
                    size: TextStyles.LARGE_FONT_SIZE,
                    shadows: Decorations.TEXT_SHADOW_TIGHT,
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    app.user.isSuperAdmin = true;
    return PropertyChangeConsumer<Notifier, String>(
      properties: [Notifier.REBUILD_GAME_SCREEN_BOTTOM, Notifier.REBUILD_MENU],
      builder: (context, notifier, properties) {
        return SizedBox(
          width: app.menuWidth,
          height: app.menuHeight,
          child: Stack(
            children: [
              Container(
                width: app.menuWidth,
                height: app.menuHeight,
                padding: app.portraitDisplay ? EdgeInsets.all(0) : EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, app.standardPadding), // note the first button has top padding so the padding will be equal all around
                decoration: BoxDecoration(
                  color: Color.fromARGB(255, 26, 54, 27),
                  image: app.hideMenuAndHeaderMode
                      ? DecorationImage(
                          image: AssetImage('assets/images/spacer.png'),
                        )
                      : DecorationImage(
                          image: AssetImage('assets/images/menubackground1.png'),
                          fit: BoxFit.fill,
                        ),
                ),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: app.showingDebugMenu
                      ? [
                          Container(
                            width: app.menuWidth - (app.standardPadding * 2),
                            height: app.menuHeight - (app.standardPadding * 2),
                            child: SingleChildScrollView(
                              child: Container(
                                width: app.menuWidth,
                                height: app.portraitDisplay ? app.screenHeight * 2 : app.menuHeight * 4,
                                child: Column(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  crossAxisAlignment: CrossAxisAlignment.center,
                                  children: [
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE CREDITS', true),
                                        getMenuButton('GIVE XPS', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE ALIGNMENT', true),
                                        getMenuButton('TAKE ALIGNMENT', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE FUEL_ORE_EQUIP', true),
                                        getMenuButton('GIVE WEAPONS', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE COLONISTS', true),
                                        getMenuButton('GIVE FIGS_SHIELDS_HOLDS', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE EQUIPMENT', true),
                                        getMenuButton(app.user.isSuperAdmin ? 'DEBUG 1' : '----------DISABLED', true),
                                      ],
                                    ),
                                    if (app.user.isSuperAdmin)
                                      Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          getMenuButton('DEBUG 2', true),
                                          getMenuButton('MAKE GOD', true),
                                        ],
                                      ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton(app.user.isSuperAdmin ? 'SERVER DEBUG 1' : '----------DISABLED', true),
                                        getMenuButton('MAP SECTORS 1-10', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton(app.showingConsole ? 'HIDE CONSOLE' : 'SHOW CONSOLE', true),
                                        getMenuButton('ADD NAVHAZ', true),
                                      ],
                                    ),
                                    if (app.user.isSuperAdmin)
                                      Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          getMenuButton('CHECK EXTURN', true),
                                          getMenuButton('RUN EXTURN', true),
                                        ],
                                      ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('CREATE DEFENDER L1', true),
                                        getMenuButton('CREATE DEFENDER L1', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GALAXY STATUS', true),
                                        getMenuButton('JUMP TO SECTOR #', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('ADD CITADEL LEVEL', true),
                                        getMenuButton('GIVE TURNS', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('FILL PLANET', true),
                                        getMenuButton(game.currentSector.ring == 0 ? 'ADD ADVENTUREDISABLED' : 'ADD ADVENTURE', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('ERROR LOG', true),
                                        getMenuButton('SYSTEM LOG', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton(app.user.isSuperAdmin ? 'DO HOUSEKEEPING' : '----------DISABLED', true),
                                        getMenuButton('CREATE DIS-SHIP', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE ALL CREW', true),
                                        getMenuButton('SERVER STATUS', true),
                                      ],
                                    ),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        getMenuButton('GIVE INVENTORY\nITEM', true),
                                        getMenuButton('ADD NPC SHIP', true),
                                      ],
                                    ),
                                    if ((app.user.loginID == 'mike' || app.user.loginID == 'chuck') && app.user.isSuperAdmin)
                                      Row(
                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                        children: [
                                          getMenuButton('ASSUME PLAYER', true),
                                          getMenuButton('SQL', true),
                                        ],
                                      ),
                                    SizedBox(height: app.standardPadding * 2),
                                    getMenuButton('CLOSE DEBUG MENU', true),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ]
                      : app.portraitDisplay
                          ? [
                              Row(
                                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                                children: [
                                  getMenuButton(game.inCasino ? 'CASINO' : 'MAIN DISPLAY'),
                                  getMenuButton('SHIP'),
                                  getMenuButton('OPERATIONS'),
                                  getMenuButton('STARMAP'),
                                  getMenuButton('CORPORATION'),
                                ],
                              ),
                              Row(
                                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                                children: [
                                  getMenuButton('COMMS'),
                                  getMenuButton('LOGBOOK'),
                                  getMenuButton('PROFILE'),
                                  getMenuButton('LEADERBOARD'),
                                  (Settings.debugMode && app.user.isAdmin) ? getMenuButton('DEBUG MENU') : getMenuButton('DATABASE'),
                                ],
                              ),
                            ]
                          : [
                              getMenuButton(game.inCasino ? 'CASINO' : 'MAIN DISPLAY'),
                              getMenuButton('SHIP'),
                              getMenuButton('OPERATIONS'),
                              getMenuButton('STARMAP'),
                              getMenuButton('CORPORATION'),
                              getMenuButton('COMMUNICATIONS'),
                              getMenuButton('LOGBOOK'),
                              getMenuButton('PROFILE'),
                              getMenuButton('LEADERBOARD'),
                              getMenuButton('DATABASE'),
                              Expanded(child: SizedBox()),
                              getMenuButton('NEWS DISABLED'),
                              getMenuButton('ROADMAP DISABLED'),
                              getMenuButton('FEEDBACK'),
                              if (Settings.debugMode && app.user.isAdmin) getMenuButton('DEBUG MENU'),
                            ],
                ),
              ),
              if (app.showingDialog || game.showingCustomWidgetOverlay || game.showingCustomWidgetOverlay2) Container(color: Colors.black87),
            ],
          ),
        );
      },
    );
  }
}

/// Scrollable widget for displaying the exturn log
class _ExturnLogWidget extends StatelessWidget {
  final String logContent;
  
  const _ExturnLogWidget({required this.logContent});
  
  @override
  Widget build(BuildContext context) {
    final app = SectorumApp.instance;
    
    return Container(
      padding: EdgeInsets.all(app.standardPadding * 2),
      child: Column(
        children: [
          // Header
          Text(
            'EXTURN LOG (LAST 5 DAYS)',
            style: TextStyles.DISPLAY_TEXT_MEDIUM,
          ),
          SizedBox(height: app.standardPadding),
          // Scrollable content
          Expanded(
            child: Container(
              width: double.infinity,
              padding: EdgeInsets.all(app.standardPadding),
              decoration: BoxDecoration(
                color: Colors.black54,
                border: Border.all(color: Colors.white24),
                borderRadius: BorderRadius.circular(4),
              ),
              child: SingleChildScrollView(
                child: SelectableText(
                  logContent,
                  style: TextStyle(
                    fontFamily: 'monospace',
                    fontSize: TextStyles.SMALL_FONT_SIZE,
                    color: Colors.white,
                    height: 1.4,
                  ),
                ),
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          // Close button
          GestureDetector(
            onTap: () {
              app.closeDialog();
            },
            child: Container(
              padding: EdgeInsets.symmetric(
                horizontal: app.standardPadding * 3,
                vertical: app.standardPadding,
              ),
              decoration: BoxDecoration(
                color: Colors.blue,
                border: Border.all(color: Colors.white),
              ),
              child: Text('CLOSE', style: TextStyles.TEXT_MEDIUM),
            ),
          ),
        ],
      ),
    );
  }
}
