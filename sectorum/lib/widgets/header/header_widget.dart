import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_html/flutter_html.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/dialog_args.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/pubdev/property_change_notifier/property_change_notifier.dart';
import 'package:sectorum/screens/home_screen.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:gif/gif.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/menu/menu_widget.dart';
import 'package:sectorum/widgets/player_list_selector_widget.dart';

class HeaderWidget extends StatefulWidget {
  const HeaderWidget({super.key});

  @override
  State<HeaderWidget> createState() => _HeaderWidgetState();
}

class _HeaderWidgetState extends State<HeaderWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Future<void> logOut() async {
    if (app.versionMismatch) {
      completeLogOut();
    } else if (app.game.currentSector.isImperialSpace && (app.game.player.isEvil || app.game.player.currentShip.fighters > 99)) {
      List<String> buttons = ['CONFIRM', 'CANCEL'];
      String msg = '';

      if (app.game.player.currentShip.fighters > 99) {
        msg = 'You are too heavily armed. You will be towed from Imperial Space overnight if you do this.\n\nAre you sure you want to log out?';
      } else if (app.game.player.isEvil) {
        msg = 'As an evil player, you will face consequences for logging out in Imperial Space.\n\nAre you sure you want to proceed?';
      }
      app.showSimpleDialog('WARNING', msg, buttons, (btn) {
        if (btn == 'CONFIRM') {
          // The actions performed after confirming the dialog
          checkCloakBeforeLogOut();
        }
      }, type: 'largeLandscapeDialog');
    } else {
      // The actions performed if the player is good or has less than 100 fighters in Imperial space
      if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
        app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
          if (btn == 'YES') {
            checkCloakBeforeLogOut();
          }
        });
      } else {
        checkCloakBeforeLogOut();
      }
    }
  }

  void checkCloakBeforeLogOut() {
    var ship = app.game.player.currentShip;
    int usageTurns = app.game.galaxy.getIntProperty('turnsToDeployCloakingDevice');
    bool canCloak = ship.hasInventory('itemCloakingDevice') &&
        !ship.cloaked &&
        !ship.isBeingTowed &&
        app.game.player.turnsLeft >= usageTurns;

    if (canCloak) {
      app.showSimpleDialog('ACTIVATE CLOAKING?', 'You have a cloaking device. Would you like to activate it before logging out?', ['YES', 'NO'], (btn) {
        if (btn == 'YES') {
          executeCloakingThenLogOut();
        } else {
          completeLogOut();
        }
      });
    } else {
      completeLogOut();
    }
  }

  void executeCloakingThenLogOut() {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.activateCloakingDevice(game.activeGalaxyID, game.player.currentShip.shipID, (result) {
        game.actionInProgress = false;

        int inventoryID = int.tryParse(result) ?? 0;

        if (inventoryID > 0) {
          game.player.currentShip.cloaked = true;
          game.player.currentShip.daysCloaked = 0.0;
          game.player.currentShip.spendInventoryByID(inventoryID, 1);

          app.clearBanner();
          app.showFlushbarMessage('CLOAK ACTIVATED!');

          Future.delayed(Duration(milliseconds: 500), () {
            completeLogOut();
          });
        } else {
          app.showFlushbarMessage('UNABLE TO CLOAK. LOGGING OUT ANYWAY.');
          app.clearBanner();
          Future.delayed(Duration(milliseconds: 500), () {
            completeLogOut();
          });
        }
      });
    });

    app.showBanner('ACTIVATING CLOAKING DEVICE...');
  }

  void completeLogOut() {
    app.galaxyManager.playerLeftGalaxy(app.game.activeGalaxyID, (_) {});
    app.galaxyManager.clearPlayerMessages(app.game.activeGalaxyID, app.game.activePlayerID);
    app.game = SectorumGame();
    app.user = SectorumUser();
    app.activeUserID = 0;
    app.galaxyManager.resetGalaxyManager();
    app.closePopups();
    app.closeStreams();
    Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
  }

  Future<void> leaveGalaxy() async {
    if (app.game.currentSector.isImperialSpace && (app.game.player.isEvil || app.game.player.currentShip.fighters > 99)) {
      List<String> buttons = ['CONFIRM', 'CANCEL'];
      String msg = '';
      if (app.game.player.currentShip.fighters > 99) {
        msg = 'You are too heavily armed. You will be towed from Imperial Space overnight if you do this.\n\nAre you sure you want to leave?';
      } else if (app.game.player.isEvil) {
        msg = 'As an evil player, you will face consequences for staying overnight in Imperial Space.\n\nAre you sure you want to leave?';
      }

      app.showSimpleDialog('WARNING', msg, buttons, (btn) {
        if (btn == 'CONFIRM') {
          // The actions performed after confirming the dialog
          checkCloakBeforeLeaveGalaxy();
        }
      }, type: 'largeLandscapeDialog');
    } else {
      if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
        app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
          if (btn == 'YES') {
            checkCloakBeforeLeaveGalaxy();
          }
        });
      } else {
        checkCloakBeforeLeaveGalaxy();
      }
    }
  }

  void checkCloakBeforeLeaveGalaxy() {
    var ship = app.game.player.currentShip;
    int usageTurns = app.game.galaxy.getIntProperty('turnsToDeployCloakingDevice');
    bool canCloak = ship.hasInventory('itemCloakingDevice') &&
        !ship.cloaked &&
        !ship.isBeingTowed &&
        app.game.player.turnsLeft >= usageTurns;

    if (canCloak) {
      app.showSimpleDialog('ACTIVATE CLOAKING?', 'You have a cloaking device. Would you like to activate it before leaving?', ['YES', 'NO'], (btn) {
        if (btn == 'YES') {
          executeCloakingThenLeaveGalaxy();
        } else {
          completeLeaveGalaxy();
        }
      });
    } else {
      completeLeaveGalaxy();
    }
  }

  void executeCloakingThenLeaveGalaxy() {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.activateCloakingDevice(game.activeGalaxyID, game.player.currentShip.shipID, (result) {
        game.actionInProgress = false;

        int inventoryID = int.tryParse(result) ?? 0;

        if (inventoryID > 0) {
          game.player.currentShip.cloaked = true;
          game.player.currentShip.daysCloaked = 0.0;
          game.player.currentShip.spendInventoryByID(inventoryID, 1);

          app.clearBanner();
          app.showFlushbarMessage('CLOAK ACTIVATED!');

          Future.delayed(Duration(milliseconds: 500), () {
            completeLeaveGalaxy();
          });
        } else {
          app.showFlushbarMessage('UNABLE TO CLOAK. LEAVING ANYWAY.');
          app.clearBanner();
          Future.delayed(Duration(milliseconds: 500), () {
            completeLeaveGalaxy();
          });
        }
      });
    });

    app.showBanner('ACTIVATING CLOAKING DEVICE...');
  }

  void completeLeaveGalaxy() {
    app.galaxyManager.playerLeftGalaxy(app.game.activeGalaxyID, (_) {});
    app.galaxyManager.clearPlayerMessages(app.game.activeGalaxyID, app.game.activePlayerID);
    app.game = SectorumGame();
    app.galaxyManager.resetGalaxyManager();
    app.closePopups();
    app.closeStreams();
    Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
  }

  Future sendQuickChatMessage(Player toPlayer) async {
    app.closeDialog();

    Future.delayed(Duration(milliseconds: 200), () {
      app.showTextEntryDialog('SEND DM TO ' + toPlayer.playerName.toUpperCase() + ':', '[MESSAGE]', true, (btn, txt) {
        if (btn == 'DONE') {
          if (txt != '[MESSAGE]') {
            ChatMessage msg = ChatMessage();

            DateFormat dfTime = DateFormat('HH:mm:ss');

            msg.msgID = game.lastChatMessageSeen + 1; // give the message a temp id until we get a new one
            msg.fromPlayerID = game.activePlayerID;
            msg.toPlayerID = toPlayer.playerID;
            msg.fromPlayerName = game.player.playerName;
            msg.toPlayerName = toPlayer.playerName;
            msg.text = txt;
            msg.createDateString = dfTime.format(DateTime.now());

            game.privateChatMessages.add(msg);

            game.currentPMPlayerID = toPlayer.playerID;
            game.currentPMPlayerName = toPlayer.playerName;
            game.globalRadioMode = false;

            app.galaxyManager.sendChatMessage(game.activeGalaxyID, game.activeGalaxyID, toPlayer.playerID, txt, (result) {
              if (result != '0') {
                app.showFlushbarMessage('MESSAGE SENT');
              }
            });
          }
        }
      }, maxLength: 100, useDialog2: true);
    });
  }

  void showActivePlayerList() {
    app.closePopups();

    Future.delayed(Duration(milliseconds: app.arePopupsOrDialogsOnScreen() ? 150 : 0), () {
      app.game.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.getActivePlayerList(app.game.activeGalaxyID, (result) {
          app.game.actionInProgress = false;

          List<Player> activePlayers = [];

          var list = jsonDecode(result);

          for (dynamic d in list) {
            activePlayers.add(Player.fromJson(d));
          }

          if (activePlayers.isNotEmpty) {
            app.showCustomWidgetDialog(
              PlayerListSelectorWidget(
                false,
                false,
                (p) {
                  if (!p.isValid) {
                    return;
                  }

                  if (p.playerID == app.game.activePlayerID) {
                    return;
                  }

                  sendQuickChatMessage(p);
                },
                customPlayerList: activePlayers,
                showLastActivity: true,
                customIcon: Icons.chat,
              ),
              app.displayWidth * .4,
              app.stageContentHeight * .8,
              false,
            );
          }

          app.clearBanner();
        });
      });

      app.showBanner('LOADING ACTIVE PLAYERS...');
    });
  }

  @override
  Widget build(BuildContext context) {
    TextStyle nonLinkStyle = app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL;
    TextStyle linkStyle = app.portraitDisplay ? TextStyles.TEXT_MEDIUM_UNDERLINED : TextStyles.TEXT_SMALL_UNDERLINED;

    return PropertyChangeConsumer<Notifier, String>(
      properties: [Notifier.REBUILD_HEADER],
      builder: (context, notifier, properties) {
        return Stack(
          children: [
            Opacity(
              opacity: .5,
              child: Container(
                width: app.screenWidth,
                height: app.portraitDisplay ? app.headerHeight - app.menuHeight : app.headerHeight,
                child: Gif(
                  autostart: Autostart.loop,
                  fps: 15,
                  image: AssetImage('assets/images/stars2.gif'),
                  fit: BoxFit.fill,
                ),
              ),
            ),
            Column(
              children: [
                Container(
                  width: app.screenWidth,
                  height: app.portraitDisplay ? app.headerHeight - app.menuHeight : app.headerHeight,
                  decoration: const BoxDecoration(
                    image: DecorationImage(
                      image: AssetImage('assets/images/headerbackground.png'),
                      fit: BoxFit.fill,
                    ),
                  ),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Container(
                        padding: EdgeInsets.all(app.standardPadding),
                        height: app.headerHeight * (app.portraitDisplay ? .45 : .66) - (app.portraitDisplay ? app.standardPadding * 2 : 0),
                        color: Colors.black12,
                        child: Image.asset('assets/images/logo.png', fit: BoxFit.fill),
                      ),
                      //Expanded(child: SizedBox()),
                      Container(
                        color: Colors.black54,
                        child: Container(
                          padding: EdgeInsets.all(app.portraitDisplay ? 0 : app.standardPadding),
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                            children: [
                              Row(
                                mainAxisAlignment: MainAxisAlignment.start,
                                children: [
                                  SizedBox(width: 5),
                                  Text(
                                    'GALAXY: ' + app.game.galaxy.galaxyName.toUpperCase(),
                                    style: linkStyle,
                                  ),
                                  SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    Text(
                                      'AGE: ' + (app.game.galaxy.getIntProperty('exturnsPerDay') == 1 ? app.game.galaxy.age.toStringAsFixed(0) : app.game.galaxy.age.toStringAsFixed(2)) + 'D',
                                      style: linkStyle,
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: showActivePlayerList,
                                        child: Text(
                                          'ACTIVE TRADERS: ' + app.game.galaxy.activePlayers.toString(),
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          app.game.display = 'leaderboard';
                                          app.closePopups();
                                        },
                                        child: Text(
                                          'TOTAL TRADERS: ' + app.game.galaxy.totalPlayers.toString(),
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
                                            app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
                                              if (btn == 'YES') {
                                                app.game.leaveCasino();

                                                app.game.display = 'profile';
                                                app.closePopups();
                                                app.game.displaySubMode = '';

                                                app.notifier.rebuildAll();
                                              }
                                            });
                                          } else {
                                            app.game.display = 'profile';
                                            app.closePopups();
                                          }
                                        },
                                        child: Text(
                                          'TRADER: ${app.game.player.playerName.toUpperCase()}',
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: app.game.player.corporationID == 0 ? SystemMouseCursors.basic : SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          if (app.game.player.corporationID == 0) {
                                            return;
                                          }

                                          if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
                                            app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
                                              if (btn == 'YES') {
                                                app.game.leaveCasino();

                                                app.game.display = 'corporation';
                                                app.game.displaySubMode = 'managecorporation';
                                                app.closePopups();

                                                app.notifier.rebuildAll();
                                              }
                                            });
                                          } else {
                                            app.game.display = 'corporation';
                                            app.game.displaySubMode = 'managecorporation';
                                            app.closePopups();
                                          }
                                        },
                                        child: Text(
                                          'CORPORATION: ${app.game.player.corporation != null ? (app.game.player.corporation!.corporationName.length > 15 ? app.game.player.corporation!.corporationName.substring(0, 15).toUpperCase() : app.game.player.corporation!.corporationName.toUpperCase()) : 'NONE'}',
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
                                            app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
                                              if (btn == 'YES') {
                                                app.game.leaveCasino();

                                                app.game.display = 'ship';
                                                app.closePopups();

                                                app.notifier.rebuildAll();
                                              }
                                            });
                                          } else {
                                            app.game.display = 'ship';
                                            app.closePopups();
                                          }
                                        },
                                        child: Text(
                                          'SHIP: ${app.game.player.currentShip.shipName.toUpperCase()}',
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  if (app.landscapeDisplay) SizedBox(width: app.standardPadding * 2),
                                  if (app.landscapeDisplay)
                                    MouseRegion(
                                      cursor: SystemMouseCursors.click,
                                      child: GestureDetector(
                                        onTap: () {
                                          if (app.game.activeCasinoGame.isNotEmpty && app.game.casinoGameStarted && !app.game.casinoGameFinished) {
                                            app.showSimpleDialog('WARNING!', 'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?', ['YES', 'NO'], (btn) {
                                              if (btn == 'YES') {
                                                app.game.leaveCasino();

                                                app.game.display = 'sector';
                                                app.closePopups();

                                                app.notifier.rebuildAll();
                                              }
                                            });
                                          } else {
                                            app.game.display = 'sector';
                                            app.closePopups();
                                          }
                                        },
                                        child: Text(
                                          'SECTOR: ${app.game.player.currentSectorNumber}',
                                          style: linkStyle,
                                        ),
                                      ),
                                    ),
                                  // NOTE: Port link removed - functionality disabled
                                ],
                              ),
                              Row(
                                mainAxisAlignment: MainAxisAlignment.end,
                                children: [
                                  MouseRegion(
                                    cursor: SystemMouseCursors.click,
                                    child: GestureDetector(
                                      onTap: () {
                                        // view profile
                                      },
                                      child: Text(
                                        app.user.loginID.toUpperCase(),
                                        style: linkStyle,
                                      ),
                                    ),
                                  ),
                                  Text(
                                    ' | ',
                                    style: nonLinkStyle,
                                  ),
                                  MouseRegion(
                                    cursor: SystemMouseCursors.click,
                                    child: GestureDetector(
                                      onTap: leaveGalaxy,
                                      child: Text(
                                        'LEAVE GALAXY',
                                        style: linkStyle,
                                      ),
                                    ),
                                  ),
                                  Text(
                                    ' | ',
                                    style: nonLinkStyle,
                                  ),
                                  MouseRegion(
                                    cursor: SystemMouseCursors.click,
                                    child: GestureDetector(
                                      onTap: logOut,
                                      child: Text(
                                        'LOG OUT',
                                        style: linkStyle,
                                      ),
                                    ),
                                  ),
                                  SizedBox(width: 5),
                                ],
                              ),
                            ],
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                if (app.portraitDisplay)
                  Container(
                    width: app.screenWidth,
                    height: app.menuHeight,
                    color: Colors.black,
                    child: MenuWidget(),
                  ),
              ],
            ),
          ],
        );
      },
    );
  }
}
