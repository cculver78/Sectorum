import 'package:flutter/material.dart';
import 'package:flutter_html/flutter_html.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/pubdev/property_change_notifier/property_change_notifier.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/console_widget.dart';
import 'package:sectorum/widgets/dialog_widget.dart';
import 'package:sectorum/widgets/display/casino_display_widget.dart';
import 'package:sectorum/widgets/display/corporation_display_widget.dart';
import 'package:sectorum/widgets/display/database_display_widget.dart';
import 'package:sectorum/widgets/display/feedback_display_widget.dart';
import 'package:sectorum/widgets/display/communications_display_widget.dart';
import 'package:sectorum/widgets/display/leaderboard_display_widget.dart';
import 'package:sectorum/widgets/display/logbook_display_widget.dart';
import 'package:sectorum/widgets/display/news_display_widget.dart';
import 'package:sectorum/widgets/display/operations_display_widget.dart';
import 'package:sectorum/widgets/display/planet_display_widget.dart';
import 'package:sectorum/widgets/display/port_display_widget.dart';
import 'package:sectorum/widgets/display/profile_display_widget.dart';
import 'package:sectorum/widgets/display/roadmap_display_widget.dart';
import 'package:sectorum/widgets/display/sector_display_widget.dart';
import 'package:sectorum/widgets/display/ship_display_widget.dart';
import 'package:sectorum/widgets/display/sql_display_widget.dart';
import 'package:sectorum/widgets/display/starmap_display_widget.dart';
import 'package:sectorum/widgets/error_log_widget.dart';
import 'package:sectorum/widgets/mfd/nav_mfd_widget.dart';
import 'package:sectorum/widgets/mfd/status_mfd_widget.dart';
import 'package:sectorum/widgets/mfd/shipops_mfd_widget.dart';
import 'package:sectorum/widgets/red_matter_countdown_widget.dart';
import 'package:sectorum/widgets/safe_overlay_content.dart';
import 'package:sectorum/widgets/stage/weapons_array_widget.dart';
import 'package:sectorum/widgets/blorp_flash_widget.dart';

class StageWidget extends StatefulWidget {
  const StageWidget({super.key});

  @override
  State<StageWidget> createState() => _StageWidgetState();
}

class _StageWidgetState extends State<StageWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Widget getDisplayWidget() {
    if (game.display == 'sector') {
      return SectorDisplayWidget();
    } else if (game.display == 'port') {
      return PortDisplayWidget();
    } else if (game.display == 'planet') {
      return PlanetDisplayWidget();
    } else if (game.display == 'profile') {
      return ProfileDisplayWidget();
    } else if (game.display == 'ship') {
      return ShipDisplayWidget();
    } else if (game.display == 'operations') {
      return OperationsDisplayWidget();
    } else if (game.display == 'corporation') {
      return CorporationDisplayWidget();
    } else if (game.display == 'roadmap') {
      return RoadmapDisplayWidget();
    } else if (game.display == 'news') {
      return NewsDisplayWidget();
    } else if (game.display == 'database') {
      return DatabaseDisplayWidget();
    } else if (game.display == 'logbook') {
      return LogbookDisplayWidget();
    } else if (game.display == 'feedback') {
      return FeedbackDisplayWidget();
    } else if (game.display == 'communications') {
      return CommunicationsDisplayWidget();
    } else if (game.display == 'leaderboard') {
      return LeaderboardDisplayWidget();
    } else if (game.display == 'starmap') {
      return StarmapDisplayWidget();
    } else if (game.display == 'casino') {
      return CasinoDisplayWidget();
    } else if (game.display == 'sql') {
      if (app.user.loginID == 'mike' || app.user.loginID == 'chuck') {
        return SqlDisplayWidget();
      }
    }

    return Container();
  }

  Widget getMfdWidget(int number) {
    String name = '';

    if (number == 1) {
      name = game.mfd1;
    } else if (number == 2) {
      name = game.mfd2;
    } else if (number == 3) {
      name = game.mfd3;
    }

    if (name == 'nav') {
      return NavMfdWidget();
    } else if (name == 'ops') {
      return ShipOpsMfdWidget();
    } else if (name == 'status') {
      return StatusMfdWidget();
    }

    return Container();
  }

  Future setPassword() async {
    app.showTextEntryDialog('SET SHIP PASSWORD:', '', true, (btn, val) {
      if (btn == 'DONE') {
        if (val.trim().isNotEmpty) {
          if (Settings.logAccountCreation) {
            print('SET SHIP PASSWORD:');
            print('PW: ' + val);
            print('SEED: ' + game.player.playerID.toString());
          }

          val = Encryption.hashString(val.trim(), game.player.playerID.toString());

          if (Settings.logAccountCreation) {
            print('PW HASHED: ' + val);
          }

          game.actionInProgress = true;

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.setShipPassword(game.activeGalaxyID, game.player.currentShipID, val, (result) {
              game.actionInProgress = false;
              if (result == ProtocolCodes.SUCCESS) {
                game.player.currentShip.password = 'LOCKED';
                app.showFlushbarMessage('PASSWORD SET!');
              } else {
                app.showFlushbarMessage('UNABLE TO SET PASSWORD');
              }

              app.clearBanner();
            });
          });

          app.showBanner('SETTING PASSWORD FOR SHIP...');
        }
      }
    }, maxLength: 10, useDialog2: false, passwordMode: false);
  }

  Widget getSideMfdTop() {
    if (game.activeMfd == 1 || game.activeMfd == 3) {
      return Container(
        width: app.mfd2Width,
        height: app.mfd2Height,
        decoration: BoxDecoration(
          color: Colors.purple.withOpacity(.33),
          border: Border.all(width: 2.0, color: Colors.purple),
          image: DecorationImage(
            image: AssetImage('assets/images/buttontexturelandscape.png'),
            fit: BoxFit.fill,
          ),
        ),
        child: Center(
          child: Text('SHIP OPS', style: TextStyles.DISPLAY_TEXT_LARGE),
        ),
      );
    } else {
      return Container(
        width: app.mfd2Width,
        height: app.mfd2Height,
        decoration: BoxDecoration(
          color: Colors.green.withOpacity(.33),
          border: Border.all(width: 2.0, color: Colors.green),
          image: DecorationImage(
            image: AssetImage('assets/images/buttontexturelandscape.png'),
            fit: BoxFit.fill,
          ),
        ),
        child: Center(
          child: Text('NAV COMPUTER', style: TextStyles.DISPLAY_TEXT_LARGE),
        ),
      );
    }
  }

  Widget getSideMfdBottom() {
    if (game.activeMfd == 1 || game.activeMfd == 2) {
      return Container(
        width: app.mfd3Width,
        height: app.mfd3Height,
        decoration: BoxDecoration(
          color: Colors.blue.withOpacity(.33),
          border: Border.all(width: 2.0, color: Colors.blue),
          image: DecorationImage(
            image: AssetImage('assets/images/buttontexturelandscape.png'),
            fit: BoxFit.fill,
          ),
        ),
        child: Center(
          child: Text('QUICK INFO', style: TextStyles.DISPLAY_TEXT_LARGE),
        ),
      );
    } else {
      return Container(
        width: app.mfd3Width,
        height: app.mfd3Height,
        decoration: BoxDecoration(
          color: Colors.green.withOpacity(.33),
          border: Border.all(width: 2.0, color: Colors.green),
          image: DecorationImage(
            image: AssetImage('assets/images/buttontexturelandscape.png'),
            fit: BoxFit.fill,
          ),
        ),
        child: Center(
          child: Text('NAV COMPUTER', style: TextStyles.DISPLAY_TEXT_LARGE),
        ),
      );
    }
  }

  Widget getCockpitMessageBar() {
    double left = app.portraitDisplay ? app.standardPadding : app.stageContentWidth * .012;
    double width = app.portraitDisplay ? app.stageContentWidth - (app.standardPadding * 2) : app.stageContentWidth * .976;
    double height = app.portraitDisplay ? app.stageContentHeight * .028 : app.stageContentHeight * .055;
    double top = app.portraitDisplay
        ? app.stageContentHeight - height - (app.standardPadding * .5)
        : app.stageContentHeight * .942;

    return Positioned(
      left: left,
      top: top,
      width: width,
      height: height,
      child: IgnorePointer(
        ignoring: true,
        child: Container(
          width: width,
          height: height,
          padding: EdgeInsets.symmetric(horizontal: app.standardPadding * 1.5),
          decoration: BoxDecoration(
            color: Colors.black.withOpacity(app.statusBarMessage.isEmpty ? .18 : .68),
            border: Border.all(width: 1.0, color: Colors.cyanAccent.withOpacity(app.statusBarMessage.isEmpty ? .18 : .65)),
            boxShadow: app.statusBarMessage.isEmpty
                ? []
                : [
                    BoxShadow(
                      color: Colors.cyanAccent.withOpacity(.18),
                      blurRadius: 8,
                      spreadRadius: 1,
                    ),
                  ],
          ),
          child: Align(
            alignment: Alignment.centerLeft,
            child: Text(
              app.statusBarMessage,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(
                color: app.statusBarMessage.isEmpty ? Colors.transparent : Colors.white,
              ),
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    String bigViews = 'communications,leaderboard,roadmap,news,database,starmap,casino,operations,sql';

    bool useBigViewport = bigViews.contains(game.display);

    String warningText = '';

    if (game.player.currentShip.password.isEmpty) {
      warningText = 'WARNING! YOUR SHIP DOES NOT HAVE A PASSWORD! CLICK TO SET!';
    } else if (game.player.currentShip.fighters == 0 && game.player.currentShip.shipClass.maxFighters > 0) {
      warningText = 'WARNING! YOUR SHIP HAS NO FIGHTERS!';
    } else if (game.player.currentShip.shipClass.key == 'escapepod') {
      warningText = 'WARNING! YOU ARE CURRENTLY IN AN ESCAPE POD!';
    } else if (!game.player.currentShip.hasInventory('itemEscapePod')) {
      warningText = 'WARNING! YOU DO NOT HAVE AN ESCAPE POD!';
    }

    return PropertyChangeConsumer<Notifier, String>(
      properties: [Notifier.REBUILD_GAME_SCREEN_BOTTOM, Notifier.REBUILD_STAGE, Notifier.REBUILD_ALL],
      builder: (context, notifier, properties) {
        Widget cockpitContent = Stack(
          children: [
              SizedBox(
                width: app.stageContentWidth,
                height: app.stageContentHeight,
                child: IndexedStack(
                  index: useBigViewport ? 1 : 0,
                  children: [
                    Container(
                      width: app.stageContentWidth,
                      height: app.stageContentHeight * 2,
                      decoration: BoxDecoration(
                        image: DecorationImage(
                          image: AssetImage(app.portraitDisplay ? 'assets/images/guioverlay1portrait.png' : 'assets/images/guioverlay1.png'),
                          fit: BoxFit.fill,
                        ),
                      ),
                    ),
                    Container(
                      width: app.stageContentWidth,
                      height: app.stageContentHeight * 2,
                      decoration: BoxDecoration(
                        image: DecorationImage(
                          image: AssetImage(app.portraitDisplay ? 'assets/images/guioverlay2portrait.png' : 'assets/images/guioverlay2.png'),
                          fit: BoxFit.fill,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
              Positioned(
                // central screenwidget
                left: app.displayLeft,
                top: app.displayTop,
                width: app.displayWidth,
                height: useBigViewport ? app.display2Height : app.displayHeight,
                child: Container(
                  width: app.displayWidth,
                  height: useBigViewport ? app.display2Height : app.displayHeight,
                  //color: Colors.red.withOpacity(1),
                  child: getDisplayWidget(),
                ),
              ),
              if (warningText.isNotEmpty)
                Positioned(
                  left: 0,
                  top: (app.displayTop - app.standardPadding) * .5,
                  width: app.stageContentWidth,
                  height: (app.displayTop - app.standardPadding) * .5,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (game.player.currentShip.password.isEmpty) {
                          setPassword();
                        } else if (game.player.currentShip.fighters == 0 && game.player.currentShip.shipClass.maxFighters > 0) {
                          app.showSimpleMessageDialog('WARNING', 'Your ship has no fighters to defend itself. You are extremely vulnerable to attacks. Buy fighters at a port or Stardock.');
                        } else if (game.player.currentShip.shipClass.key == 'escapepod') {
                          app.showSimpleMessageDialog('WARNING', 'You are in an Escape Pod. If you get blown up now you are dead.\n\nWhen you are dead, you are out of the game until the next Exturn, which is at midnight EST.');
                        } else if (!game.player.currentShip.hasInventory('itemEscapePod')) {
                          app.showSimpleMessageDialog('WARNING', 'You do not have an Escape Pod. If you get blown up now you are dead.\n\nWhen you are dead, you are out of the game until the next Exturn, which is at midnight EST.');
                        }
                      },
                      child: Container(
                        width: app.stageContentWidth,
                        height: (app.displayTop - app.standardPadding) * .5,
                        decoration: BoxDecoration(
                          color: Colors.red,
                          border: Border.all(width: 1.0, color: Colors.white),
                        ),
                        child: Center(
                          child: Container(
                            width: app.stageContentWidth * .7,
                            child: Text(warningText, style: TextStyles.DISPLAY_TEXT_MEDIUM, textAlign: TextAlign.center),
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              if ((game.galaxy.alertMessage.isNotEmpty && game.galaxy.alertMessage != 'EMPTY') || game.exturnWarningActive || game.galaxy.exturnWarningActive)
                Positioned(
                  left: 0,
                  top: 0,
                  width: app.stageContentWidth,
                  height: app.displayTop - app.standardPadding,
                  child: Container(
                    width: app.stageContentWidth,
                    height: app.displayTop - app.standardPadding,
                    decoration: BoxDecoration(
                      color: Colors.red,
                      border: Border.all(width: 1.0, color: Colors.white),
                    ),
                    child: Center(
                      child: Container(
                        width: app.stageContentWidth * .7,
                        child: Text((game.exturnWarningActive || game.galaxy.exturnWarningActive) ? 'GALAXY EXTURN STARTS IN 1 MINUTE! PLEASE WAIT UNTIL EXTURN IS COMPLETE BEFORE MAKING MORE MOVES!' : game.galaxy.alertMessage, style: TextStyles.DISPLAY_TEXT_LARGE),
                      ),
                    ),
                  ),
                ),
              if (app.versionMismatch)
                Positioned(
                  left: 0,
                  top: 0,
                  width: app.stageContentWidth,
                  height: app.displayTop - app.standardPadding,
                  child: Container(
                    width: app.stageContentWidth,
                    height: app.displayTop - app.standardPadding,
                    decoration: BoxDecoration(
                      color: Colors.red,
                      border: Border.all(width: 1.0, color: Colors.white),
                    ),
                    child: Center(
                      child: Container(
                        width: app.stageContentWidth * .7,
                        child: Text('YOUR CLIENT IS OUT OF DATE. LOG OUT. CLEAR YOUR CACHE. AND REFRESH.', style: TextStyles.DISPLAY_TEXT_LARGE),
                      ),
                    ),
                  ),
                ),
              if (game.display.isNotEmpty && game.displaySubMode.isNotEmpty && !game.showingCustomWidgetOverlay && !game.showingCustomWidgetOverlay2)
                Positioned(
                  left: app.portraitDisplay ? 0 : app.displayLeft - (app.menuWidth * .11),
                  top: app.displayTop + app.displayHeight * .1,
                  height: app.displayHeight * .8,
                  width: app.portraitDisplay ? app.screenWidth * .06 : app.menuWidth * .1,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        String citadelMenus = 'treasury,combatcomputer,ioncannon,planetarywormdrive,planetaryshieldingsystem,tractorbeam,securityvault';
                        String portMenus = 'buyinggoods,sellinggoods,hardwareemporium,shipyards,bank,dockedships';
                        String corporationMenus = 'managecorporation';

                        if (citadelMenus.contains(game.displaySubMode)) {
                          game.displaySubMode = 'citadel';
                        } else if (corporationMenus.contains(game.displaySubMode)) {
                          game.displaySubMode = '';
                        } else if (portMenus.contains(game.displaySubMode)) {
                          game.displaySubMode = '';
                        } else {
                          game.displaySubMode = '';
                        }

                        app.notifier.rebuildGameScreen();
                      },
                      child: SizedBox(
                        height: app.displayHeight * .8,
                        width: app.portraitDisplay ? app.screenWidth * .06 : app.menuWidth * .1,
                        child: Image.asset('assets/images/tallbackarrow.png', fit: BoxFit.fill),
                      ),
                    ),
                  ),
                ),
              //if (!app.showingDebugMenu)
              if (app.landscapeDisplay)
                Positioned(
                  left: 0,
                  top: app.stageContentHeight * .33 - (app.displayHeight * .125 * .5),
                  height: app.displayHeight * .125,
                  width: app.displayHeight * .1 * .5,
                  child: Container(
                    height: app.displayHeight * .125,
                    width: app.displayHeight * .1 * .5,
                    decoration: BoxDecoration(
                      color: Color.fromARGB(255, 46, 110, 48),
                      borderRadius: BorderRadius.horizontal(right: Radius.circular(app.displayHeight * .1 * .1)),
                      border: Border.all(color: Colors.white60, width: 1.0),
                    ),
                    child: Center(
                      child: Icon(app.hideMenuAndHeaderMode ? Icons.arrow_forward_outlined : Icons.arrow_back_outlined, color: Colors.white, size: TextStyles.SMALL_FONT_SIZE),
                    ),
                  ),
                ),
              //if (!app.showingDebugMenu)
              if (app.landscapeDisplay)
                Positioned(
                  left: 0,
                  top: app.stageContentHeight * .66 - (app.displayHeight * .125 * .5),
                  height: app.displayHeight * .125,
                  width: app.displayHeight * .1 * .5,
                  child: Container(
                    height: app.displayHeight * .125,
                    width: app.displayHeight * .1 * .5,
                    decoration: BoxDecoration(
                      color: Color.fromARGB(255, 46, 110, 48),
                      borderRadius: BorderRadius.horizontal(right: Radius.circular(app.displayHeight * .1 * .1)),
                      border: Border.all(color: Colors.white60, width: 1.0),
                    ),
                    child: Center(
                      child: Icon(app.hideMenuAndHeaderMode ? Icons.arrow_forward_outlined : Icons.arrow_back_outlined, color: Colors.white, size: TextStyles.SMALL_FONT_SIZE),
                    ),
                  ),
                ),
              if (app.landscapeDisplay)
                Positioned(
                  left: 0,
                  top: app.displayTop,
                  height: useBigViewport ? app.display2Height : (app.displayHeight + app.standardPadding * 12),
                  width: app.displayLeft * .5,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (app.showingDebugMenu) {
                          app.showingDebugMenu = false;
                          app.notifier.rebuildAll();
                          return;
                        }
                        app.hideMenuAndHeaderMode = !app.hideMenuAndHeaderMode;
                        double sw = MediaQuery.of(context).size.width;
                        double sh = MediaQuery.of(context).size.height;
                        app.initScreen(sw, sh);
                        app.notifier.rebuildAll();
                      },
                      child: Container(
                        height: useBigViewport ? app.display2Height : (app.displayHeight + app.standardPadding * 12),
                        width: app.displayLeft * .5,
                        color: Colors.transparent,
                      ),
                    ),
                  ),
                ),
              if (!useBigViewport && app.landscapeDisplay)
                Positioned(
                  right: 0,
                  top: app.weaponsArrayTop,
                  width: app.weaponsArrayWidth,
                  height: app.weaponsArrayHeight,
                  child: Container(
                    clipBehavior: Clip.none,
                    width: app.weaponsArrayWidth,
                    height: app.weaponsArrayHeight,
                    //color: Colors.red,
                    child: WeaponsArrayWidget(),
                  ),
                ),
              if (!useBigViewport && app.landscapeDisplay)
                Positioned(
                  left: app.mfd1Left,
                  top: app.mfd1Top,
                  width: app.mfd1Width,
                  height: app.mfd1Height,
                  child: SizedBox(
                    width: app.mfd1Width,
                    height: app.mfd1Height,
                    child: getMfdWidget(1),
                  ),
                ),
              if (!useBigViewport && app.landscapeDisplay)
                Positioned(
                  //ship ops MFD widget
                  left: app.mfd2Left,
                  top: app.mfd2Top,
                  width: app.mfd2Width,
                  height: app.mfd2Height,
                  child: SizedBox(
                    width: app.mfd2Width,
                    height: app.mfd2Height,
                    child: getMfdWidget(2),
                  ),
                ),
              if (!useBigViewport && app.landscapeDisplay)
                Positioned(
                  //status MFD widget
                  left: app.mfd3Left,
                  top: app.mfd3Top,
                  width: app.mfd3Width,
                  height: app.mfd3Height,
                  child: SizedBox(
                    width: app.mfd3Width,
                    height: app.mfd3Height,
                    child: getMfdWidget(3),
                  ),
                ),
              if (app.portraitDisplay && !useBigViewport) // portrait main mfd
                Positioned(
                  left: app.mfd1Left,
                  top: app.mfd1Top,
                  width: app.mfd1Width,
                  height: app.mfd1Height,
                  child: SizedBox(
                    width: app.mfd1Width,
                    height: app.mfd1Height,
                    child: getMfdWidget(game.activeMfd),
                  ),
                ),
              if (app.portraitDisplay && !useBigViewport) // portrait side mfd top
                Positioned(
                  left: app.mfd2Left,
                  top: app.mfd2Top,
                  width: app.mfd2Width,
                  height: app.mfd2Height,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (game.activeMfd == 1 || game.activeMfd == 3) {
                          game.activeMfd = 2;
                        } else {
                          game.activeMfd = 1;
                        }

                        app.notifier.rebuildAll();
                      },
                      child: Container(
                        width: app.mfd2Width,
                        height: app.mfd2Height,
                        child: getSideMfdTop(),
                      ),
                    ),
                  ),
                ),
              if (app.portraitDisplay && !useBigViewport) // portrait side mfd bottom
                Positioned(
                  left: app.mfd3Left,
                  top: app.mfd3Top,
                  width: app.mfd3Width,
                  height: app.mfd3Height,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (game.activeMfd == 1 || game.activeMfd == 2) {
                          game.activeMfd = 3;
                        } else {
                          game.activeMfd = 1;
                        }

                        app.notifier.rebuildAll();
                      },
                      child: Container(
                        width: app.mfd3Width,
                        height: app.mfd3Height,
                        child: getSideMfdBottom(),
                      ),
                    ),
                  ),
                ),
              Positioned(
                right: 0,
                top: app.hideMenuAndHeaderMode ? app.displayTop - (app.standardPadding * 4) : 0,
                child: Builder(
                  builder: (context) {
                    int maxTurnBank = game.galaxy.getIntProperty('maxTurnBank');
                    int turnsPerDay = game.galaxy.getIntProperty('turnsPerDay');
                    int intervalMinutes = game.galaxy.getIntProperty('turnRegenIntervalMinutes');
                    int ticksPerDay = intervalMinutes > 0 ? (1440 ~/ intervalMinutes) : 48;
                    int turnsPerTick = ticksPerDay > 0 ? (turnsPerDay ~/ ticksPerDay) : 31;
                    
                    int minutesUntilTick = 30;
                    if (game.galaxy.nextTickDate.year != 3000) {
                      int diffInMinutes = game.galaxy.nextTickDate.difference(DateTime.now()).inMinutes;
                      if (diffInMinutes < 0) {
                         // if the tick date is in the past, we calculate the next tick based on the interval
                         // this handles the case where the client hasn't updated the tick date yet
                         if (intervalMinutes > 0) {
                            int minutesPast = -diffInMinutes;
                            int minutesIntoInterval = minutesPast % intervalMinutes;
                            minutesUntilTick = intervalMinutes - minutesIntoInterval;
                         } else {
                            minutesUntilTick = 0;
                         }
                      } else {
                         minutesUntilTick = diffInMinutes;
                      }
                      
                      // add 1 minute to account for the fact that 0 minutes means "less than 1 minute"
                      minutesUntilTick += 1; 
                    } else {
                       // Fallback to old logic if nextTickDate is missing
                       int minuteOfDay = DateTime.now().hour * 60 + DateTime.now().minute;
                       minutesUntilTick = intervalMinutes > 0 ? (intervalMinutes - (minuteOfDay % intervalMinutes)) : 30;
                       if (minutesUntilTick == intervalMinutes) minutesUntilTick = 0;
                    }
                    
                    String statusText = 'STATUS: FLYING';
                    if (game.player.currentShip.currentPortID > 0) {
                      statusText = 'STATUS: DOCKED';
                    } else if (game.player.currentShip.currentPlanetID > 0) {
                      statusText = 'STATUS: LANDED';
                    } else if (game.landingAttemptInProgress) {
                      statusText = 'STATUS: LANDING';
                    } else if (game.dockingAttemptInProgress) {
                      statusText = 'STATUS: DOCKING';
                    } else if (game.disembarkingAttemptInProgress) {
                      statusText = 'STATUS: DISEMBARKING';
                    } else if (game.launchAttemptInProgress) {
                      statusText = 'STATUS: TAKING OFF';
                    }

                    String turnText = 'TURNS: ${game.player.turnsLeft}/$maxTurnBank (+$turnsPerTick in ${minutesUntilTick}m)';
                    if (game.player.loginStreak >= 1) {
                      turnText += '  🔥${game.player.loginStreak}';
                    }

                    String creditsText = 'CREDITS: \$${StringUtil.formatQuantity(game.player.currentShip.credits)}';
                    
                    return Container(
                      color: Colors.black54,
                      padding: EdgeInsets.symmetric(horizontal: app.standardPadding, vertical: 5),
                      child: app.portraitDisplay
                          ? Column(
                              crossAxisAlignment: CrossAxisAlignment.end,
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Text('$statusText  |  $turnText', style: TextStyles.TEXT_MEDIUM),
                                Text(creditsText, style: TextStyles.TEXT_MEDIUM.copyWith(color: Colors.amberAccent, fontWeight: FontWeight.bold)),
                              ],
                            )
                          : Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Text('$statusText  |  $turnText', style: TextStyles.TEXT_SMALL),
                                SizedBox(width: app.standardPadding * 2),
                                Container(
                                  padding: EdgeInsets.symmetric(horizontal: app.standardPadding, vertical: 2),
                                  decoration: BoxDecoration(
                                    color: Colors.amber.withOpacity(.14),
                                    border: Border.all(color: Colors.amberAccent.withOpacity(.7)),
                                    borderRadius: BorderRadius.circular(3),
                                  ),
                                  child: Text(creditsText, style: TextStyles.TEXT_SMALL.copyWith(color: Colors.amberAccent, fontWeight: FontWeight.bold)),
                                ),
                              ],
                            ),
                    );
                  },
                ),
              ),
              Positioned(
                left: app.standardPadding * 2,
                top: 2,
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset(app.connectionUp ? 'assets/images/connectionup.png' : 'assets/images/connectiondown.png', fit: BoxFit.fill),
                ),
              ),
              if (game.actionInProgress)
                Positioned(
                  left: app.standardPadding * 2,
                  top: app.portraitDisplay ? (app.standardPadding * 7) : (app.standardPadding * 5),
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: SizedBox(
                    width: app.standardPadding * 3,
                    height: app.standardPadding * 3,
                    child: Image.asset('assets/images/hourglass.png', fit: BoxFit.fill),
                  ),
                ),
              if (game.unclaimedBounty)
                Positioned(
                  left: app.standardPadding * 6,
                  top: app.standardPadding,
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: SizedBox(
                    width: app.standardPadding * 3,
                    height: app.standardPadding * 3,
                    child: Image.asset('assets/images/policepostbounty.png', fit: BoxFit.fill),
                  ),
                ),
              if (app.hideMenuAndHeaderMode)
                Positioned(
                  left: app.displayWidth * .05,
                  top: app.standardPadding,
                  width: app.displayWidth * .15,
                  height: (app.displayWidth * .15) * (50 / 120),
                  child: SizedBox(
                    width: app.displayWidth * .15,
                    height: (app.displayWidth * .15) * (50 / 120),
                    child: Image.asset('assets/images/logo.png', fit: BoxFit.fill),
                  ),
                ),
              if (game.player.currentShip.currentPlanetID > 0 && game.currentSector.getPlanetByID(game.player.currentShip.currentPlanetID) != null && game.currentSector.getPlanetByID(game.player.currentShip.currentPlanetID)!.redMatterDeviceDeployedBy > 0)
                RedMatterCountdownWidget(game.currentSector.getPlanetByID(game.player.currentShip.currentPlanetID)!),
              getCockpitMessageBar(),
              if (game.showingCustomWidgetOverlay)
                GestureDetector(
                  onTap: () {},
                  child: Container(
                    key: const ValueKey('custom_overlay_bg'),
                    color: Colors.black87,
                  ),
                ),
              if (game.showingCustomWidgetOverlay)
                Center(
                  key: const ValueKey('custom_overlay_content'),
                  child: GestureDetector(
                    onTap: () {},
                    child: SafeOverlayContent(
                      source: 'custom overlay',
                      child: game.customWidgetOverlay,
                      onClose: () {
                        game.showingCustomWidgetOverlay = false;
                        game.customWidgetOverlay = null;
                        app.notifier.rebuildAll();
                      },
                    ),
                  ),
                ),
              if (app.showingDialog)
                GestureDetector(
                  onTap: () {},
                  child: Container(
                    key: const ValueKey('dialog_overlay_bg'),
                    color: Colors.black87,
                  ),
                ),
              if (app.showingDialog)
                Container(
                  key: const ValueKey('dialog_overlay_container'),
                  child: Center(
                    child: GestureDetector(
                      onTap: () {},
                      child: SafeOverlayContent(
                        source: 'dialog',
                        child: DialogWidget(key: const ValueKey('dialog_widget')),
                        onClose: () => app.closeDialog(),
                      ),
                    ),
                  ),
                ),
              if (game.showingCustomWidgetOverlay2)
                GestureDetector(
                  onTap: () {},
                  child: Container(
                    key: const ValueKey('custom_overlay2_bg'),
                    color: Colors.black87,
                  ),
                ),
              if (game.showingCustomWidgetOverlay2)
                Center(
                  key: const ValueKey('custom_overlay2_content'),
                  child: GestureDetector(
                    onTap: () {},
                    child: SafeOverlayContent(
                      source: 'secondary custom overlay',
                      child: game.customWidgetOverlay2,
                      onClose: () {
                        game.showingCustomWidgetOverlay2 = false;
                        game.customWidgetOverlay2 = null;
                        app.notifier.rebuildAll();
                      },
                    ),
                  ),
                ),
              if (app.showingDialog2)
                GestureDetector(
                  onTap: () {},
                  child: Container(
                    key: const ValueKey('dialog2_overlay_bg'),
                    color: Colors.black87,
                  ),
                ),
              if (app.showingDialog2)
                Container(
                  key: const ValueKey('dialog2_overlay_container'),
                  child: Center(
                    child: GestureDetector(
                      onTap: () {},
                      child: SafeOverlayContent(
                        source: 'secondary dialog',
                        child: DialogWidget(key: const ValueKey('dialog2_widget'), isDialog2: true),
                        onClose: () => app.closeDialog(true),
                      ),
                    ),
                  ),
                ),
              if (app.showingConsole) ConsoleWidget(),
              if (app.showingErrorLog) ErrorLogWidget(),
              if (game.showingBlorpFlash)
                BlorpFlashWidget(onComplete: () {
                  game.showingBlorpFlash = false;
                  app.notifier.rebuildGameScreen();
                }),
          ], // inner Stack children
        );   // inner Stack (cockpitContent)

        if (app.shouldStretchCockpit) {
          return Container(
            padding: EdgeInsets.all(0),
            width: app.stageWidth,
            height: app.stageHeight,
            child: FittedBox(
              fit: BoxFit.fill,
              child: SizedBox(
                width: app.stageContentWidth,
                height: app.stageContentHeight,
                child: cockpitContent,
              ),
            ),
          );
        } else {
          return Container(
            padding: EdgeInsets.all(0),
            alignment: Alignment.topLeft,
            width: app.stageWidth,
            height: app.stageHeight,
            child: Stack(
              children: [
                // Left gutter — only rendered when there are actual ultrawide gutters.
                if (app.stageContentOffsetX > 0)
                  Positioned(
                    left: 0,
                    top: 0,
                    width: app.stageContentOffsetX,
                    height: app.stageHeight,
                    child: Container(color: Colors.black),
                  ),
                // Right gutter
                if (app.stageContentOffsetX > 0)
                  Positioned(
                    left: app.stageContentOffsetX + app.stageContentWidth,
                    top: 0,
                    width: app.stageContentOffsetX,
                    height: app.stageHeight,
                    child: Container(color: Colors.black),
                  ),
                // Content area — letterboxed when stageContentOffsetX > 0
                Positioned(
                  left: app.stageContentOffsetX,
                  top: app.stageContentOffsetY,
                  width: app.stageContentWidth,
                  height: app.stageContentHeight,
                  child: cockpitContent,
                ),
              ],
            ),
          );
        }
      },
    );
  }
}
