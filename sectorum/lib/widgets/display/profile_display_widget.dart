import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/achievement.dart';
import 'package:sectorum/models/alien_class.dart';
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
import 'package:sectorum/settings.dart';

class ProfileDisplayWidget extends StatefulWidget {
  @override
  State<ProfileDisplayWidget> createState() => _ProfileDisplayWidgetState();
}

class _ProfileDisplayWidgetState extends State<ProfileDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
    }
  }

  Widget getPropertyRow(String label, String value) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: app.displayWidth * .25,
          alignment: Alignment.centerLeft,
          child: Text(
            label,
            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
          ),
        ),
        Container(
          width: app.displayWidth * .2,
          alignment: Alignment.centerLeft,
          child: Text(
            value,
            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
          ),
        ),
      ],
    );
  }

  Widget getSettingRow(String label, String value, Color valueColor, VoidCallback onTap) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.start,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: app.displayWidth * .25,
          alignment: Alignment.centerLeft,
          child: Text(
            label,
            style: app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL,
          ),
        ),
        Container(
          width: app.displayWidth * .2,
          alignment: Alignment.centerLeft,
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: onTap,
              child: Text(
                value,
                style: (app.portraitDisplay ? TextStyles.TEXT_MEDIUM : TextStyles.TEXT_SMALL).copyWith(
                  color: valueColor,
                  decoration: TextDecoration.underline,
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }

  Future showTip() async {
    String tip = Constants.GAME_TIPS[game.rnd.nextInt(Constants.GAME_TIPS.length)];

    tip += '\n\nTIPS: ' + (game.player.showTips ? 'ENABLED' : 'DISABLED');

    app.showSimpleDialog('TIPS FROM THE UNIVERSE', tip, game.player.showTips ? ['OK', 'NEXT TIP', 'HIDE TIPS'] : ['OK', 'NEXT TIP', 'ENABLE TIPS'], (btn) {
      if (btn == 'ENABLE TIPS') {
        game.player.showTips = true;

        app.galaxyManager.setTipPreference(game.activeGalaxyID, true, (_) {});
      } else if (btn == 'HIDE TIPS') {
        game.player.showTips = false;

        app.galaxyManager.setTipPreference(game.activeGalaxyID, false, (_) {});
      } else if (btn == 'NEXT TIP') {
        showTip();
      }
    }, type: 'mediumLandscapeDialog', topLeftImage: 'assets/images/help.png', topRightImage: 'assets/images/help.png');
  }

  AlienClass? getAlienClassByKey(String key) {
    String normalizedKey = key.trim().toLowerCase();
    if (normalizedKey.isEmpty) {
      return null;
    }

    for (MapEntry<String, AlienClass> entry in game.alienClasses.entries) {
      if (entry.key.toLowerCase() == normalizedKey || entry.value.alienClassKey.toLowerCase() == normalizedKey) {
        return entry.value;
      }
    }

    return null;
  }

  String formatAlienProgress(String keys) {
    List<String> names = [];

    for (String key in keys.split(',')) {
      AlienClass? alienClass = getAlienClassByKey(key);
      if (alienClass != null) {
        names.add(alienClass.alienClassName);
      }
    }

    if (names.isEmpty) {
      return 'NONE';
    }

    return '${names.join(', ')} (${names.length}/10)';
  }

  @override
  Widget build(BuildContext context) {
    String tradeAlliesList = formatAlienProgress(game.player.tradeAllies);
    String homeworldsReached = formatAlienProgress(game.player.homeworldsReached);

    String friendlyAliens = '';
    String enemyAliens = '';

    for (AlienClass alienClass in game.alienClasses.values) {
      if (alienClass.classLikesPlayer(game.player)) {
        if (friendlyAliens != '') {
          friendlyAliens += ', ';
        }
        friendlyAliens += alienClass.alienClassName;
      } else if (alienClass.classDislikesPlayer(game.player, true)) {
        if (enemyAliens != '') {
          enemyAliens += ', ';
        }
        enemyAliens += alienClass.alienClassName;
      }
    }

    if (friendlyAliens.isEmpty) {
      friendlyAliens = 'NONE';
    }

    if (enemyAliens.isEmpty) {
      enemyAliens = 'NONE';
    }

    return Stack(
      children: [
        Container(
          width: app.displayWidth,
          height: app.displayHeight,
          padding: EdgeInsets.all(app.displayWidth * .005),
          child: SingleChildScrollView(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Text('PROFILE: ${game.player.playerName.toUpperCase()}, ' + game.player.playerLevel.title.toUpperCase(), style: TextStyles.STAGE_HEADER),
                    SizedBox(width: app.standardPadding),
                    MouseRegion(
                      cursor: SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          app.showSimpleDialog(
                              'CHANGE PLAYER NAME', 'CHANGING PLAYER NAMES CAN ONLY BE DONE AT A STARDOCK, BY PURCHASING THE RE-REGISTER NAME ITEM AT THE STORE. YOUR FIRST RENAME IS FREE. AFTER THAT, IT COSTS \$' + game.galaxy.getStringProperty('itemReregisterName') + '.', ['OK'], (_) {});
                        },
                        child: Icon(Icons.edit, color: Colors.white, size: app.portraitDisplay ? 16 : 24),
                      ),
                    ),
                  ],
                ),
                SizedBox(height: app.standardPadding),
                Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Container(
                      width: app.displayWidth * .45,
                      child: Column(
                        children: [
                          getPropertyRow('TURNS REMAINING:', game.player.turnsLeft.toString()),
                          getPropertyRow('BANK BALANCE:', game.player.bankCredits.toString()),
                          getPropertyRow('ALIGNMENT:', game.player.alignment.toString()),
                          getPropertyRow('XP\'s:', game.player.experience.toString()),
                          getPropertyRow('LEVEL:', game.player.playerLevel.level.toString()),
                          getPropertyRow('TITLE:', game.player.playerLevel.title.toUpperCase().toString()),
                          getPropertyRow('CORPORATION:', game.player.corporationName.isNotEmpty ? game.player.corporationName : 'NONE'),
                          SizedBox(height: app.standardPadding),
                          getPropertyRow('CURRENT SHIP:', game.player.currentShip.shipName.toUpperCase()),
                          getPropertyRow('SHIP CREDITS:', game.player.currentShip.credits.toString()),
                          getPropertyRow('CURRENT SECTOR:', game.player.currentSectorNumber.toString()),
                          getPropertyRow('LAST SECTOR:', game.player.lastSectorNumber.toString()),
                          SizedBox(height: app.standardPadding),
                          getSettingRow(
                            'STRETCH UI (21:9):',
                            Settings.stretchUi ? 'ENABLED' : 'DISABLED',
                            Settings.stretchUi ? Colors.green : Colors.red,
                            () {
                              setState(() {
                                Settings.stretchUi = !Settings.stretchUi;
                                Settings.save();
                                app.notifier.rebuildAll();
                              });
                            },
                          ),
                        ],
                      ),
                    ),
                    Container(
                      width: app.displayWidth * .45,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          getPropertyRow('FRIENDLY ALIENS:', friendlyAliens),
                          getPropertyRow('ENEMY ALIENS:', enemyAliens),
                          getPropertyRow('TRADE ALLIES:', tradeAlliesList),
                          getPropertyRow('HOMEWORLDS REACHED:', homeworldsReached),
                          SizedBox(height: app.standardPadding),
                          Text('ACHIEVEMENTS (TROPHIES)', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline)),
                          for (Achievement ach in game.player.getCurrentAchievementsList()) getPropertyRow(ach.name.toUpperCase(), ach.current + ' / ' + ach.goal + ' (' + ach.progressPct + ') ' + (ach.completed ? '🗸' : '')),
                        ],
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
        Positioned(
          top: app.standardPadding,
          right: app.standardPadding,
          width: app.standardPadding * 2.5,
          height: app.standardPadding * 2.5,
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                showTip();
              },
              child: Container(
                width: app.standardPadding * 2.5,
                height: app.standardPadding * 2.5,
                child: Image.asset('assets/images/help.png', fit: BoxFit.fill),
              ),
            ),
          ),
        ),
      ],
    );
  }
}
