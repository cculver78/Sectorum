import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/corporation.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/galaxy_log.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/models/pve_known_objective.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/pubdev/property_change_notifier/property_change_notifier.dart';
import 'package:sectorum/resource_manager.dart';
import 'package:sectorum/screens/home_screen.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/ifile_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/banner_widget.dart';
import 'package:sectorum/widgets/header/header_widget.dart';
import 'package:sectorum/widgets/menu/menu_widget.dart';
import 'package:sectorum/widgets/quests/quest_widget.dart';
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';
import 'package:sectorum/widgets/stage/stage_widget.dart';

class GameScreen extends StatefulWidget {
  const GameScreen({super.key});

  @override
  State<GameScreen> createState() => _GameScreenState();
}

class _GameScreenState extends State<GameScreen> {
  SectorumApp app = SectorumApp.instance;

  bool initComplete = false;
  bool loadingGalaxy = true;
  bool loadError = false;
  double lastDimensionsKey = 0.0;

  SectorumGame get game => SectorumApp.instance.game;

  @override
  void initState() {
    super.initState();

    if (!initComplete) {
      app.gameScreenStreamController.stream.listen(gameScreenStreamControllerListener);
      app.notifier.addListener(onNotifierChanged);
      initComplete = true;
    }
  }

  @override
  void dispose() {
    app.notifier.removeListener(onNotifierChanged);
    super.dispose();
  }

  void onNotifierChanged() {
    if (mounted) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        game.checkHoloPrediction(context);
      });
    }
  }

  @override
  void didChangeDependencies() async {
    super.didChangeDependencies();

    // Precache guioverlay images to prevent lag when switching between screens
    precacheImage(const AssetImage('assets/images/guioverlay1.png'), context);
    precacheImage(const AssetImage('assets/images/guioverlay2.png'), context);
    precacheImage(const AssetImage('assets/images/guioverlay1portrait.png'), context);
    precacheImage(const AssetImage('assets/images/guioverlay2portrait.png'), context);

    double sw = MediaQuery.of(context).size.width;
    double sh = MediaQuery.of(context).size.height;
    app.onHomeScreen = false;
    app.showingDebugMenu = false;

    lastDimensionsKey = app.initScreen(sw, sh);

    if (!game.galaxy.isValid) {
      Future.delayed(const Duration(milliseconds: 500), () async {
        IFileUtil fileUtil = app.getFileUtil();

        String versionSuffix = '_' + Constants.APP_VERSION.replaceAll('.', '_');
        String galaxyFile = 'sectorum_gx' + game.activeGalaxyID.toString() + '_' + game.activeGalaxyDataVersion.toString() + versionSuffix + '.json';

        if (await fileUtil.doesFileExist(galaxyFile)) {
          game.galaxy = await app.galaxyManager.reloadGalaxy(game.activeGalaxyID, false, '');

          Galaxy gx = await app.galaxyManager.getGalaxyFromFile(galaxyFile);
          game.galaxy.properties = gx.properties;
          game.galaxy.propertyTypes = gx.propertyTypes;
        } else {
          game.galaxy = await app.galaxyManager.reloadGalaxy(game.activeGalaxyID, true, galaxyFile); // make sure our version is always the newest
        }

        if ((game.galaxy.locked || game.galaxy.closed) && !app.user.isAdmin) {
          app.closeStreams();
          Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
          Future.delayed(Duration(milliseconds: 750), () {
            app.showFlushbarMessage('GALAXY IS CLOSED. TRY AGAIN LATER.');
          });
          return;
        }

        String shipClassFile = 'sectorum_gx' + game.galaxy.galaxyID.toString() + '_' + game.galaxy.dataVersion.toString() + versionSuffix + '_shipclasses.json';
        if (await fileUtil.doesFileExist(shipClassFile)) {
          game.shipClasses = await app.galaxyManager.getShipClassesFromFile(shipClassFile);
        } else {
          game.shipClasses = await app.galaxyManager.getShipClasses(game.activeGalaxyID, shipClassFile);
        }

        String planetClassFile = 'sectorum_gx' + game.galaxy.galaxyID.toString() + '_' + game.galaxy.dataVersion.toString() + versionSuffix + '_planetclasses.json';
        if (await fileUtil.doesFileExist(planetClassFile)) {
          game.planetClasses = await app.galaxyManager.getPlanetClassesFromFile(planetClassFile);
        } else {
          game.planetClasses = await app.galaxyManager.getPlanetClasses(game.activeGalaxyID, planetClassFile);
        }

        String alienClassFile = 'sectorum_gx' + game.galaxy.galaxyID.toString() + '_' + game.galaxy.dataVersion.toString() + versionSuffix + '_alienclasses.json';
        // Homeworld locations can change without a galaxy data-version bump.
        // Always refresh this small class set so communications never use stale coordinates.
        game.alienClasses = await app.galaxyManager.getAlienClasses(game.activeGalaxyID, alienClassFile);
        if (game.alienClasses.isEmpty && await fileUtil.doesFileExist(alienClassFile)) {
          game.alienClasses = await app.galaxyManager.getAlienClassesFromFile(alienClassFile);
        }

        game.alienClassesByType = {};
        for (AlienClass alienClass in game.alienClasses.values) {
          game.alienClassesByType[alienClass.alienClassType] = alienClass;
        }

        Player p = await app.galaxyManager.getPlayer(game.activeGalaxyID);

        if (p.isValid) {
          game.player = p;
          game.activePlayerID = p.playerID;

          // clear any pre-existing player messages that were queued while they were away (the data is loaded with the player)
          await app.galaxyManager.clearPlayerMessages(game.activeGalaxyID, game.activePlayerID);

          await app.galaxyManager.doesPlayerHaveActiveUnclaimedBounties(game.activeGalaxyID, (result) {
            game.unclaimedBounty = result == '1';
          });

          app.galaxyManager.getPlayerShareholderInvites(game.activeGalaxyID, (result) {
            if (result != '0') {
              game.invites.clear();

              List<dynamic> list = jsonDecode(result);

              for (dynamic d in list) {
                game.invites.add(Corporation.fromJson(d));
              }

              app.notifier.rebuildMenu();
            }
          });

          app.galaxyManager.playerHasUnreadEmail(game.activeGalaxyID, (result) {
            if (result == 'Y') {
              game.newSubspaceMail = true;
              app.notifier.rebuildMenu();
            }
          });

          if (game.player.currentShip.isValid) {
            game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
            game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
          }

          if (game.visitedSectorData.isEmpty) {
            String vsdStr = await app.galaxyManager.getVisitedSectorData(game.activeGalaxyID);

            if (vsdStr.isNotEmpty) {
              List<String> vsdStrArr = vsdStr.split('|');

              for (String str in vsdStrArr) {
                VisitedSectorData vsd = VisitedSectorData(game.activeGalaxyID, game.activePlayerID);
                vsd.importString(str);
                game.visitedSectorData[vsd.sectorNumber] = vsd;
              }
            }
          }

          try {
            String objectivesStr = await app.galaxyManager.getPlayerKnownObjectives(game.activeGalaxyID);
            if (objectivesStr.isNotEmpty && objectivesStr != ProtocolCodes.FAILURE) {
              var payload = jsonDecode(objectivesStr);
              game.knownObjectives = (payload['objectives'] as List)
                  .map((item) => PveKnownObjective.fromJson(item))
                  .toList();
              game.sectorEscalation = (payload['escalation'] as Map<String, dynamic>).map(
                (key, value) => MapEntry(int.parse(key), (value as num).toDouble()),
              );
            }
          } catch (e) {
            print("Failed to load PVE known objectives: $e");
          }

          game.loadOperationsData(() {
            setState(() {});
          });

          if (game.mapNotes == null) {
            app.galaxyManager.getMapNotes(game.activeGalaxyID, (result) {
              if (result != '0') {
                game.mapNotes = {};

                List<dynamic> list = jsonDecode(result);

                for (dynamic d in list) {
                  MapNote mapNote = MapNote.fromJson(d);

                  game.mapNotes![mapNote.sectorNumber] = mapNote;
                }
              }
            });
          }

          if (!game.currentSector.isValid) {
            loadError = true;
          }

          loadingGalaxy = false;

          if (game.player.currentShip.currentPlanetID > 0) {
            game.display = 'planet';
            game.displayArgs['planetid'] = game.player.currentShip.currentPlanetID;
          } else if (game.player.currentShip.currentPortID > 0) {
            game.display = 'port';
            game.displaySubMode = '';

            game.displayArgs['portid'] = game.player.currentShip.currentPlanetID;
          }

          if (p.currentShip.sectorEntryReport != '' && !p.currentShip.sectorEntryReport.contains('NOENTRYREPORT')) {
            game.showSectorEntryReport(p.currentShip.sectorEntryReport);
          } else if (!game.player.hasSeenEvent('intro')) {
            StoryEvents storyEvents = StoryEvents();
            String intro = storyEvents.createIntroPart1(game.player.currentShip.shipName);
            String intro2 = storyEvents.createIntroPart2(game.player.playerName);
            app.showSimpleDialog('WAKE-UP CALL', intro, ['OK'], (_) {
              app.showSimpleDialog('RECLAIMING DESTINY', intro2, ['OK'], (_) {
                app.galaxyManager.addEventToPlayer(game.activeGalaxyID, 'intro', (_) {
                  game.player.addEventToPlayer('intro');
                  if (game.player.outstandingLoanBalance > 0) {
                    String lennyNotice = "Hey there, pilot! Lenny Loomis here from the Repo Depot.\n\n"
                        "Glad you like the ship. Just a friendly reminder: you owe me 50,000 credits for this loaner. "
                        "I expect it paid back in full within 3 days. My repo men aren't known for their patience. "
                        "Don't make me send them.\n\n"
                        "You can clear the debt at Stardock's casino bank. Good luck out there!";
                    app.showSimpleDialog("LENNY'S LOAN NOTICE", lennyNotice, ['OK'], (_) {
                      app.showCustomWidgetDialog(QuestWidget("tutorialpart1"), app.stageContentWidth * .8, app.stageContentHeight * .9);
                    }, type: app.portraitDisplay ? 'fullScreen' : 'largeLandscapeDialog', forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM);
                  } else {
                    app.showCustomWidgetDialog(QuestWidget("tutorialpart1"), app.stageContentWidth * .8, app.stageContentHeight * .9);
                  }
                });
              }, type: app.portraitDisplay ? 'fullScreen' : 'largeLandscapeDialog', forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM);
            }, type: app.portraitDisplay ? 'fullScreen' : 'largeLandscapeDialog', forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM);
          } else if (p.playerArrivalMessage.isNotEmpty) {
            Future.delayed(Duration(milliseconds: 150), () {
              app.showSimpleDialog('LOST TRANSMISSION', p.playerArrivalMessage.replaceAll("___TW___", "\n\n"), ['OK'], (_) {});
              p.clearPlayerArrivalMessage();
            });
            app.galaxyManager.clearPlayerArrivalMessage(game.activeGalaxyID, (_) {});
          } else {
            await newsSinceLastLogin(true);
          }

          game.startMessageMonitor();

          Future.delayed(const Duration(seconds: 1), () {
            if (mounted) {
              game.checkHoloPrediction(context);
            }
          });

          app.notifier.rebuildAll();
        } else {
          loadError = true;
        }

        ResourceManager.loadResources(false, () {});
      });
    }
  }

  Future gameScreenStreamControllerListener(Map<String, dynamic> params) async {
    String action = params['action'] as String;

    if (!mounted || action == '' || params.isEmpty) {
      return;
    }

    if (action == Constants.LOG_OUT_MESSAGE) {
      app.game = SectorumGame();
      app.user = SectorumUser();
      app.activeUserID = 0;
      app.galaxyManager.resetGalaxyManager();

      app.closeStreams();
      // app.soundManager.stopAllSounds();
      // app.soundManager.stopBackgroundMusic();

      Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => HomeScreen()));
    } else if (action == Constants.SHOW_FLUSHBAR_MESSAGE) {
      String message = params['message'].toString();
      app.showStatusBarMessage(
        message,
        duration: Settings.debugMode ? 750 : SectorumGame.getFlushbarDuration(message),
      );
    }
  }

  bool isDifferentDate(GalaxyLog currentLog, GalaxyLog previousLog) {
    return currentLog.logDate.day != previousLog.logDate.day || currentLog.logDate.month != previousLog.logDate.month || currentLog.logDate.year != previousLog.logDate.year;
  }

  Future<void> newsSinceLastLogin(bool showDialog) async {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;

    await app.galaxyManager.newsSinceLastLogin(game.activeGalaxyID, (result) {
      if (!showDialog) {
        return;
      }

      if (result != '0' && result != '[]') {
        List<dynamic> newsList = jsonDecode(result);
        List<GalaxyLog> logs = newsList.map<GalaxyLog>((json) => GalaxyLog.fromJson(json)).toList();

        List<Widget> logWidgets = [];
        for (int i = 0; i < logs.length; i++) {
          GalaxyLog log = logs[i];

          // Add a separator for new dates
          if (i > 0 && isDifferentDate(log, logs[i - 1])) {
            logWidgets.add(Divider(color: Colors.white));
          }

          // Add the log entry
          logWidgets.add(
            RichText(
              text: TextSpan(
                children: <TextSpan>[
                  TextSpan(
                    text: "${DateFormat('yyyy-MM-dd h:mm:ss a').format(log.logDate.toLocal())} - ",
                    style: TextStyle(color: Colors.yellow),
                  ),
                  TextSpan(
                    text: "${log.message}\n",
                    style: TextStyle(color: Colors.white),
                  ),
                ],
              ),
            ),
          );
        }

        Widget logMessagesWidget = SingleChildScrollView(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: logWidgets,
          ),
        );

        Widget scrollableContent = ScrollableCenterContentWidget(
          'NEWS SINCE LAST LOGIN',
          null,
          Padding(
            padding: EdgeInsets.symmetric(horizontal: 20.0),
            child: logMessagesWidget,
          ),
          app.displayWidth * .9,
          app.stageContentHeight * .9,
          'CLOSE',
          () => app.closeDialog(),
        );

        app.showCustomWidgetDialog(
          scrollableContent,
          app.displayWidth * .9,
          app.stageContentHeight * .9,
        );
      } else {
        // only HERE can we be sure that tips are ok to show (nothing else popped up from sector messages, news, etc...)
        if (game.player.showTips && !app.viewedTips) {
          game.showTips();
        }
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: PropertyChangeProvider<Notifier, String>(
        value: app.notifier,
        child: PropertyChangeConsumer<Notifier, String>(
          properties: [Notifier.REBUILD_ALL, Notifier.REBUILD_GAME_SCREEN],
          builder: (context, notifier, properties) {
            return Stack(
              children: [
                Container(
                  decoration: BoxDecoration(
                    image: DecorationImage(
                      image: AssetImage(app.portraitDisplay ? 'assets/images/bluestarbackgroundportrait.png' : 'assets/images/bluestarbackground.png'),
                      fit: BoxFit.fill,
                    ),
                  ),
                  child: Column(
                    children: [
                      HeaderWidget(),
                      Row(
                        children: [
                          if (loadingGalaxy)
                            SizedBox(
                              width: app.screenWidth,
                              height: app.screenHeight - app.headerHeight,
                              child: Center(
                                child: Text(
                                  'LOADING GALAXY...',
                                  style: TextStyles.TEXT_XL,
                                ),
                              ),
                            ),
                          if (!loadingGalaxy && loadError)
                            SizedBox(
                              width: app.screenWidth,
                              height: app.screenHeight - app.headerHeight,
                              child: Center(
                                child: Text(
                                  'ERROR LOADING GALAXY!',
                                  style: TextStyles.TEXT_XL,
                                ),
                              ),
                            ),
                          if (!loadingGalaxy && !loadError && app.landscapeDisplay) MenuWidget(),
                          if (!loadingGalaxy && !loadError) StageWidget(),
                        ],
                      ),
                    ],
                  ),
                ),
                Positioned(
                  right: 2,
                  top: 2,
                  width: app.screenWidth * .5,
                  height: app.standardPadding * 5,
                  child: Container(
                    width: app.screenWidth * .5,
                    height: app.standardPadding * 5,
                    alignment: Alignment.topRight,
                    child: Text('SERVER VERSION ' + app.serverVersion + ' | PAGE VERSION ' + Constants.APP_VERSION + (app.versionMismatch ? '\nYOUR CLIENT MAY BE OUT OF DATE! CLEAR YOUR CACHE AND REFRESH!' : ''),
                        textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: app.serverVersion != Constants.APP_VERSION ? Colors.red : Colors.white54, fontSize: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : TextStyles.XXS_FONT_SIZE))),
                  ),
                ),
                if (game.player.currentShip.cloaked)
                  Container(
                    color: Colors.black87,
                  ),
                if (game.player.currentShip.cloaked)
                  Center(
                    child: Container(
                      width: app.screenWidth,
                      height: app.screenHeight * .3,
                      padding: EdgeInsets.all(app.standardPadding),
                      decoration: BoxDecoration(
                        color: Colors.green,
                        border: Border(
                          top: BorderSide(width: 6.0, color: Colors.white),
                          bottom: BorderSide(width: 6.0, color: Colors.white),
                        ),
                      ),
                      child: Center(
                        child: Column(
                          children: [
                            Text('SHIP CLOAKED', style: TextStyles.DISPLAY_TEXT_LARGE.copyWith(fontSize: 80)),
                            SizedBox(height: app.standardPadding * 4),
                            Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                AppButtonWidget('LEAVE GALAXY', width: app.screenWidth * .2, height: app.screenWidth * .15 * .35, fontSize: TextStyles.XL_FONT_SIZE, forceBgColor: Colors.purple, clickFn: () {
                                  app.galaxyManager.clearPlayerMessages(app.game.activeGalaxyID, app.game.activePlayerID);
                                  app.game = SectorumGame();
                                  app.galaxyManager.resetGalaxyManager();

                                  app.closePopups();

                                  app.closeStreams();
                                  Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
                                }),
                                SizedBox(width: app.standardPadding * 2),
                                AppButtonWidget('UNCLOAK', width: app.screenWidth * .2, height: app.screenWidth * .15 * .35, fontSize: TextStyles.XL_FONT_SIZE, forceBgColor: Colors.purple, clickFn: () {
                                  game.actionInProgress = true;

                                  app.galaxyManager.deactivateCloakingDevice(game.activeGalaxyID, game.player.currentShipID, (result) {
                                    game.player.currentShip.cloaked = false;
                                    game.actionInProgress = false;

                                    app.showFlushbarMessage('CLOAK DEACTIVATED!');

                                    app.clearBanner();
                                  });

                                  app.showBanner('DE-CLOAKING...');
                                }),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                if (game.gameOver)
                  Container(
                    color: Colors.black87,
                  ),
                if (game.gameOver)
                  Center(
                    child: Container(
                      width: app.screenWidth,
                      height: app.screenHeight * .4,
                      padding: EdgeInsets.all(app.standardPadding),
                      decoration: BoxDecoration(
                        color: Colors.green,
                        border: Border(
                          top: BorderSide(width: 6.0, color: Colors.white),
                          bottom: BorderSide(width: 6.0, color: Colors.white),
                        ),
                      ),
                      child: Center(
                        child: Column(
                          children: [
                            Text('YOU HAVE BEEN KILLED!', style: TextStyles.DISPLAY_TEXT_LARGE.copyWith(fontSize: 80)),
                            SizedBox(height: app.standardPadding * 4),
                            if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) Text('YOU CAN LOG BACK IN AFTER THE NEXT EXTURN!', style: TextStyles.DISPLAY_TEXT_LARGE),
                            if (game.galaxy.eliminationMode == Constants.ELIMINATION_MODE_HARDCORE) Text('YOU ARE PERMANENTLY DEAD. WE ARE SORRY.', style: TextStyles.DISPLAY_TEXT_LARGE),
                            SizedBox(height: app.standardPadding * 4),
                            Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                AppButtonWidget('LEAVE GALAXY', width: app.screenWidth * .2, height: app.screenWidth * .15 * .35, fontSize: TextStyles.XL_FONT_SIZE, forceBgColor: Colors.purple, clickFn: () {
                                  app.galaxyManager.clearPlayerMessages(app.game.activeGalaxyID, app.game.activePlayerID);
                                  app.game = SectorumGame();
                                  app.galaxyManager.resetGalaxyManager();

                                  app.closePopups();

                                  app.closeStreams();
                                  Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
                                }),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                if (app.showingBanner) BannerWidget(app.bannerData),
                if (app.showingBanner)
                  Positioned(
                    left: 0,
                    top: app.headerHeight,
                    width: app.screenWidth,
                    height: app.screenHeight - app.headerHeight,
                    child: GestureDetector(
                      onTap: () {
                        if (app.bannerData.clearable) {
                          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                        }
                      },
                      child: Container(
                        width: app.screenWidth,
                        height: app.screenHeight - app.headerHeight,
                        color: Colors.transparent,
                      ),
                    ),
                  ),
              ],
            );
          },
        ),
      ),
    );
  }
}
