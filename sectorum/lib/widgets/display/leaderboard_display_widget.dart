import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/achievement.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';

class LeaderboardDisplayWidget extends StatefulWidget {
  @override
  State<LeaderboardDisplayWidget> createState() => _LeaderboardDisplayWidgetState();
}

class _LeaderboardDisplayWidgetState extends State<LeaderboardDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  bool loadingPlayers = false;
  String currentSort = 'xp';
  bool ascendingSort = false; // sorts from top xp to least to start

  String lastSortBuild = '';
  List<Player> lastPlayerList = [];

  int hoveredPlayerRow = 0;

  String hoverDetails = '';

  /* ACHIEVEMENT ORDER (from database proc)
  --SELECT * FROM #totalassets
  --SELECT * FROM #playerlevel
  --SELECT * FROM #tradeallies
  --SELECT * FROM #homeworldsreached
  --SELECT * FROM #planetsowned
  --SELECT * FROM #portsowned
	--SELECT * FROM #artifactscollected
	--SELECT * FROM #adventuresexplored  
  --SELECT * FROM #homeworldsdefeated
  */

  List<String> achievementOrder = 'totalassets,playerlevel,tradeallies,homeworldsreached,planetsowned,portsowned,artifactscollected,adventuresexplored,homeworldsdefeated,discoveredcaprica'.split(',');
  List<String> achievementTitles = 'Total Assets,Player Level,Trade Allies,Homeworlds Reached,Planets Owned,Ports Owned,Artifacts Collected,Adventures Explored,Homeworlds Defeated,Discovered Caprica'.split(',');
  List<String> achievementGoals = '\$10M,20,10,10,50,50,10,25,1,1'.split(',');

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (game.allPlayers.isEmpty) {
        loadingPlayers = true;

        refreshLeaderboard();
      }

      firstLoad = true;
    }
  }

  Future refreshLeaderboard() async {
    loadingPlayers = true;

    Future.delayed(Duration(milliseconds: 50), () {
      app.galaxyManager.getPlayerList(game.activeGalaxyID, (result) {
        loadingPlayers = false;

        setState(() {});
      });
    });
  }

  Future sendQuickMailMessage(Player toPlayer) async {
    app.showCustomWidgetDialog(ComposeEmailWidget(null, '', toPlayer.playerName), app.displayWidth * .9, app.screenHeight * .8);
  }

  Future sendQuickChatMessage(Player toPlayer) async {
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
  }

  Widget getLeaderboardHeaderRow() {
    double rowWidth = app.displayWidth * .9;
    double rowHeight = app.display2Height * .065;

    double rankWidth = rowWidth * .05;
    double nameWidth = rowWidth * .2;
    double badgeWidth = rowWidth * .05;
    double alignmentWidth = rowWidth * .1;
    double levelWidth = rowWidth * .075;
    double titleWidth = rowWidth * .1;
    double xpWidth = rowWidth * .075;
    double achievementsWidth = rowWidth * .15;
    double mailWidth = rowWidth * .05;
    double chatWidth = rowWidth * .05;
    double marginWidth = rowWidth * .025;

    return Container(
      width: app.displayWidth * .9,
      height: rowHeight,
      color: Color.fromARGB(255, 98, 161, 99),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Container(
            width: rankWidth,
            child: Text('#', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'playername' ? !ascendingSort : true;
                  currentSort = 'playername';
                });
              },
              child: Container(
                width: nameWidth,
                child: Text('PLAYER NAME' + (currentSort == 'playername' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'badge' ? !ascendingSort : true;
                  currentSort = 'badge';
                });
              },
              child: Container(
                width: badgeWidth,
                padding: EdgeInsets.all(app.standardPadding * .5),
                child: Image.asset('assets/images/blueredbadge.png', fit: BoxFit.fitHeight),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'align' ? !ascendingSort : true;
                  currentSort = 'align';
                });
              },
              child: Container(
                width: levelWidth,
                child: Text('ALIGN' + (currentSort == 'align' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'level' ? !ascendingSort : true;
                  currentSort = 'level';
                });
              },
              child: Container(
                width: levelWidth,
                child: Text('LVL' + (currentSort == 'level' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'title' ? !ascendingSort : true;
                  currentSort = 'title';
                });
              },
              child: Container(
                width: titleWidth,
                child: Text('TITLE' + (currentSort == 'title' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'xp' ? !ascendingSort : true;
                  currentSort = 'xp';
                });
              },
              child: Container(
                width: levelWidth,
                child: Text('XP\'s' + (currentSort == 'xp' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                setState(() {
                  ascendingSort = currentSort == 'trophies' ? !ascendingSort : true;
                  currentSort = 'trophies';
                });
              },
              child: Container(
                width: achievementsWidth,
                child: Text('TROPHIES' + (currentSort == 'trophies' ? (' ' + (ascendingSort ? '↑' : '↓')) : ''), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          Expanded(
            child: Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                Text('[ TROPHIES: ' + game.completedAchievementsCount.toString() + ' / ' + game.galaxy.maxAchievements.toString() + ' ]', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.yellow)),
              ],
            ),
          ),
          Container(width: marginWidth),
        ],
      ),
    );
  }

  List<Widget> getLeaderboardRows() {
    Color oddRowColor = Color.fromARGB(255, 95, 132, 96);
    Color evenRowColor = Color.fromARGB(255, 65, 106, 67);

    Color oddRowColorHover = Color.fromARGB(255, 47, 76, 48);
    Color evenRowColorHover = Color.fromARGB(255, 47, 76, 48);

    double rowWidth = app.displayWidth * .9;
    double rowHeight = app.display2Height * .065;

    double rankWidth = rowWidth * .05;
    double nameWidth = rowWidth * .2;
    double badgeWidth = rowWidth * .05;
    double alignmentWidth = rowWidth * .1;
    double levelWidth = rowWidth * .075;
    double titleWidth = rowWidth * .1;
    double xpWidth = rowWidth * .075;
    double achievementsWidth = rowWidth * .15;
    double mailWidth = rowWidth * .05;
    double chatWidth = rowWidth * .05;
    double marginWidth = rowWidth * .025;

    List<Widget> widgets = [];

    int playersAdded = 0;

    String newSortBuild = currentSort + '_' + (ascendingSort ? 'true' : 'false');

    if (lastPlayerList.isEmpty || newSortBuild != lastSortBuild) {
      lastSortBuild = newSortBuild;

      lastPlayerList = [...game.allPlayers];

      bool sorted = true;

      do {
        sorted = true;

        for (int i = 0; i < (lastPlayerList.length - 1); i++) {
          Player p1 = lastPlayerList[i];
          Player p2 = lastPlayerList[i + 1];

          bool swap = false;

          if (currentSort == 'playername') {
            if (ascendingSort) {
              swap = p1.playerName.compareTo(p2.playerName) > 0;
            } else {
              swap = p1.playerName.compareTo(p2.playerName) < 0;
            }
          } else if (currentSort == 'badge' || currentSort == 'align') {
            if (ascendingSort) {
              swap = p1.alignment < p2.alignment;
            } else {
              swap = p1.alignment > p2.alignment;
            }
          } else if (currentSort == 'level') {
            if (ascendingSort) {
              swap = p1.playerLevel.level > p2.playerLevel.level;
            } else {
              swap = p2.playerLevel.level > p1.playerLevel.level;
            }
          } else if (currentSort == 'title') {
            if (ascendingSort) {
              swap = p1.playerLevel.title.compareTo(p2.playerLevel.title) > 0;
            } else {
              swap = p1.playerLevel.title.compareTo(p2.playerLevel.title) < 0;
            }
          } else if (currentSort == 'xp') {
            if (ascendingSort) {
              swap = p1.experience > p2.experience;
            } else {
              swap = p1.experience < p2.experience;
            }
          } else if (currentSort == 'trophies') {
            if (ascendingSort) {
              swap = p1.achievementsCount > p2.achievementsCount;
            } else {
              swap = p1.achievementsCount < p2.achievementsCount;
            }
          }

          if (swap) {
            sorted = false;

            lastPlayerList[i] = p2;
            lastPlayerList[i + 1] = p1;
          }
        }
      } while (!sorted);
    }

    for (Player p in lastPlayerList) {
      if (!p.active) {
        continue;
      }

      if (p.playerID == game.activePlayerID) {
        // the "active" player's ach list is always current
        p.achievements = game.player.getAchievementListInDatabaseFormat();
        p.achievementsArr = p.achievements.split(',');
      }

      playersAdded++;

      widgets.add(
        MouseRegion(
          onEnter: (event) {
            if (hoveredPlayerRow != p.playerID) {
              hoveredPlayerRow = p.playerID;

              hoverDetails = getHoverDetailsForPlayer(p);

              setState(() {});
            }
          },
          onExit: (event) {
            hoveredPlayerRow = 0;
            hoverDetails = '';
            setState(() {});
          },
          child: Opacity(
            opacity: p.dead ? .5 : 1.0,
            child: Container(
              width: app.displayWidth * .9,
              height: rowHeight,
              margin: EdgeInsets.only(bottom: 1),
              decoration: BoxDecoration(
                color: hoveredPlayerRow == p.playerID ? (playersAdded.isEven ? evenRowColorHover : oddRowColorHover) : (playersAdded.isEven ? evenRowColor : oddRowColor),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Container(
                    width: rankWidth,
                    child: Text(playersAdded.toString() + '.', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: nameWidth,
                    child: Text(p.playerName + (p.dead ? ' 💀' : ''), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: badgeWidth,
                    padding: EdgeInsets.all(app.standardPadding * .5),
                    child: Image.asset(
                        p.isGood
                            ? 'assets/images/goodbadge.png'
                            : p.isEvil
                                ? 'assets/images/evilbadge.png'
                                : 'assets/images/neutralbadge.png',
                        fit: BoxFit.fitHeight),
                  ),
                  Container(
                    width: levelWidth,
                    child: Text(
                        p.isGood
                            ? 'GOOD'
                            : p.isEvil
                                ? 'EVIL'
                                : 'NEUTRAL',
                        textAlign: TextAlign.center,
                        style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: levelWidth,
                    child: Text(p.playerLevel.level.toString(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: titleWidth,
                    child: Text(p.playerLevel.title, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: levelWidth,
                    child: Text(p.experience.toString(), textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: achievementsWidth,
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.center,
                      children: [
                        for (int i = 0; i < achievementOrder.length; i++)
                          (i < p.achievementsArr.length && p.achievementsArr[i].isNotEmpty)
                              ? Icon(p.achievementsArr[i].contains('Y') ? Icons.star : Icons.star_border, color: p.achievementsArr[i].contains('Y') ? Colors.yellow : Colors.white12, size: TextStyles.SMALL_FONT_SIZE)
                              : Icon(Icons.star_border, color: Colors.white12, size: TextStyles.SMALL_FONT_SIZE),
                      ],
                    ),
                  ),
                  Expanded(child: SizedBox()),
                  MouseRegion(
                    cursor: p.playerID != game.activePlayerID ? SystemMouseCursors.click : SystemMouseCursors.basic,
                    child: GestureDetector(
                      onTap: () {
                        if (p.playerID == game.activePlayerID) {
                          return;
                        }

                        sendQuickMailMessage(p);
                      },
                      child: Container(
                        width: mailWidth,
                        child: Icon(Icons.mail, color: p.playerID == game.activePlayerID ? Colors.grey : Colors.white, size: TextStyles.SMALL_FONT_SIZE),
                      ),
                    ),
                  ),
                  MouseRegion(
                    cursor: p.playerID != game.activePlayerID ? SystemMouseCursors.click : SystemMouseCursors.basic,
                    child: GestureDetector(
                      onTap: () {
                        if (p.playerID == game.activePlayerID) {
                          return;
                        }

                        sendQuickChatMessage(p);
                      },
                      child: Container(
                        width: chatWidth,
                        child: Icon(Icons.chat, color: p.playerID == game.activePlayerID ? Colors.grey : Colors.white, size: TextStyles.SMALL_FONT_SIZE),
                      ),
                    ),
                  ),
                  Container(width: marginWidth),
                ],
              ),
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  String getHoverDetailsForPlayer(Player p) {
    String str = '';

    if (p.dead) {
      str += '*** PLAYER IS DEAD! ***\n';
    }

    for (int i = 0; i < p.achievementsArr.length; i++) {
      if (i < p.achievementsArr.length) {
        String ach = p.achievementsArr[i];

        if (ach.isEmpty) {
          continue;
        }

        String title = achievementTitles[i];
        String goal = achievementGoals[i];

        ach = ach.replaceAll('Y', '').replaceAll('N', '');

        if (i == 0) {
          ach = TextStyles.MONEY_FORMATTER.format(int.parse(ach.substring(1)));
        }

        if (str != '') {
          str += '\n';
        }

        str += title + ': ' + ach + '/' + goal;
      }
    }

    return str;
  }

  @override
  Widget build(BuildContext context) {
    double headerWidth = app.displayWidth * .9;
    double headerHeight = app.display2Height * .05;

    double mainWidth = app.displayWidth * .9;
    double mainHeight = app.display2Height - headerHeight - app.display2Height * .2;

    return Container(
      width: app.displayWidth,
      height: app.display2Height,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Stack(
        children: [
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Icon(Icons.refresh, size: TextStyles.LARGE_FONT_SIZE, color: Colors.transparent),
                  Text('LEADERBOARD', style: TextStyles.STAGE_HEADER),
                  MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        refreshLeaderboard();
                      },
                      child: Icon(Icons.refresh, size: TextStyles.LARGE_FONT_SIZE, color: Colors.white),
                    ),
                  ),
                ],
              ),
              SizedBox(height: app.standardPadding),
              getLeaderboardHeaderRow(),
              SizedBox(height: app.standardPadding * .5),
              //Container(width: headerWidth, height: 4, color: Colors.white),
              SizedBox(height: app.standardPadding * .5),
              loadingPlayers
                  ? Container(
                      height: app.standardPadding * 20,
                      alignment: Alignment.center,
                      child: Text('LOADING LEADERBOARDS...', style: TextStyles.DISPLAY_TEXT_LARGE),
                    )
                  : Container(
                      width: mainWidth,
                      height: mainHeight,
                      child: SingleChildScrollView(
                        child: Container(
                          width: mainWidth,
                          height: mainHeight * 10,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: getLeaderboardRows(),
                          ),
                        ),
                      ),
                    ),
            ],
          ),
          if (hoverDetails.isNotEmpty)
            Positioned(
              bottom: 5,
              right: 0,
              width: app.portraitDisplay ? app.displayWidth * .4 : app.displayWidth * .2,
              height: app.portraitDisplay ? app.displayWidth * .4 : app.displayWidth * .2,
              child: Container(
                width: app.displayWidth,
                height: app.standardPadding * 2,
                alignment: Alignment.topRight,
                padding: EdgeInsets.all(app.standardPadding),
                color: Colors.black54,
                child: Text(hoverDetails, textAlign: TextAlign.right, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.white) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.white)),
              ),
            ),
        ],
      ),
    );
  }
}
