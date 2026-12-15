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
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class FeedbackDisplayWidget extends StatefulWidget {
  @override
  State<FeedbackDisplayWidget> createState() => _FeedbackDisplayWidgetState();
}

class _FeedbackDisplayWidgetState extends State<FeedbackDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  bool feedbackListMode = false;
  List<int> feedbackDeleted = []; // to avoid grabbing entire feedback list again, we just hide the deleted values until we leave the page (it sucks but it's admin-only)

  TextFieldWidget tfw = TextFieldWidget(
    maxLength: 1000,
    maxLines: 10,
    enterKeyAction: TextInputAction.newline,
    hintText: 'FOUND A BUG? WANT A NEW FEATURE? OR JUST SAW SOMETHING COOL? TELL US EVERYTHING, OR JUST SAY HI! WE READ ALL OF THESE!',
  );

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (app.user.isAdmin) {
        if (game.feedbackList == '' && game.feedbackList == '0' && game.feedbackList == '[]') {
          app.galaxyManager.getFeedback((result) {
            game.actionInProgress = false;

            game.feedbackList = result;
            setState(() {});
          });
        }
      }

      firstLoad = false;
    }
  }

  bool validateAdmin() {
    return app.user.isAdmin;
  }

  bool tryDebugCommand() {
    if (tfw.text == 'Nappy1-Dander-Yard') {
      Settings.debugMode = true;
      tfw.reset();
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text == 'sectorum.debug.off') {
      Settings.debugMode = false;
      tfw.reset();
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text == 'show.console') {
      tfw.reset();
      app.showingConsole = true;
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text == 'hide.console') {
      tfw.reset();
      app.showingConsole = false;
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text == 'clear.console') {
      app.clearLog();
      return true;
    } else if (tfw.text == 'enable.log.http') {
      Settings.logHttp = true;
      tfw.reset();
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text == 'disable.log.http') {
      Settings.logHttp = false;
      tfw.reset();
      app.notifier.rebuildAll();
      return true;
    } else if (tfw.text.toLowerCase().startsWith('rp')) {
      List<String> tfwa = tfw.text.split('.');
      if (tfwa.length == 2 && tfwa[0].toLowerCase() == 'rp') {
        if (Settings.debugMode && app.user.isAdmin) {
          app.showTextEntryDialog('PN', '', true, (btn, val) {
            if (btn == 'DONE') {
              app.galaxyManager.rezPlayer(game.activeGalaxyID, val, (_) {});
            }
          });
        }
        tfw.reset();
        app.notifier.rebuildAll();
        return true;
      }
    }

    return false;
  }

  Future submitFeedback() async {
    if (tfw.text.isEmpty) {
      app.showFlushbarMessage('TEXT IS REQUIRED');
      tfw.requestFocus();
      return;
    } else if (tfw.text.length > 1000) {
      app.showFlushbarMessage('FEEDBACK CANNOT EXCEED 1000 CHARACTERS');
      tfw.requestFocus();
      return;
    }

    if (tryDebugCommand()) {
      return;
    }

    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.postFeedback(game.activeGalaxyID, tfw.text.trim(), (result) {
        game.actionInProgress = false;

        if (result == '1') {
          tfw.reset();
          app.showFlushbarMessage('THANK YOU! FEEDBACK SUBMITTED!');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SUBMITTING FEEDBACK...');
  }

  Future sendQuickMailMessage(Player toPlayer) async {
    app.showCustomWidgetDialog(ComposeEmailWidget(null, '', toPlayer.playerName), app.displayWidth * .9, app.screenHeight * .8);
  }

  List<Widget> getFeedbackListRows() {
    List<Widget> widgets = [];

    if (game.feedbackList != '' && game.feedbackList != '0' && game.feedbackList != '[]') {
      var list = jsonDecode(game.feedbackList);

      int cnt = 0;

      for (var fb in list) {
        int fbid = JsonUtil.getIntValue('FeedbackID', fb);

        if (feedbackDeleted.contains(fbid)) {
          continue;
        }

        cnt++;

        widgets.add(
          Container(
            margin: EdgeInsets.only(bottom: app.standardPadding),
            decoration: BoxDecoration(
              color: Colors.black,
              border: Border(bottom: BorderSide(width: 1.0, color: Colors.white54)),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: app.standardPadding * 3,
                  child: Text(cnt.toString() + '.', style: TextStyles.DISPLAY_TEXT_SMALL),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayWidth * .2,
                  child: Text(JsonUtil.getStringValue('LoginID', fb) + ' (' + JsonUtil.getStringValue('PlayerName', fb) + ')', style: TextStyles.DISPLAY_TEXT_SMALL),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayWidth * .1,
                  child: Text(JsonUtil.getStringValue('CreatedDate', fb), style: TextStyles.DISPLAY_TEXT_SMALL),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayWidth * .5,
                  child: Text(JsonUtil.getStringValue('Feedback', fb), style: TextStyles.DISPLAY_TEXT_SMALL),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayWidth * .1,
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            Player toPlayer = Player();
                            toPlayer.playerName = JsonUtil.getStringValue('PlayerName', fb);
                            sendQuickMailMessage(toPlayer);
                          },
                          child: SizedBox(
                            width: app.standardPadding * 3,
                            height: app.standardPadding * 3,
                            child: Image.asset('assets/images/icon_reply.png', fit: BoxFit.fill),
                          ),
                        ),
                      ),
                      SizedBox(width: app.standardPadding),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            game.actionInProgress = true;

                            app.galaxyManager.deleteFeedback(fbid, (result) {
                              game.actionInProgress = false;

                              if (result == '1') {
                                app.showFlushbarMessage('FEEDBACK DELETED');
                                feedbackDeleted.add(fbid);
                              }

                              app.clearBanner();
                            });

                            app.showBanner('DELETING FEEDBACK...');
                          },
                          child: SizedBox(
                            width: app.standardPadding * 3,
                            height: app.standardPadding * 3,
                            child: Image.asset('assets/images/icon_delete.png', fit: BoxFit.fill),
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        );
      }
    } else {
      widgets.add(Text('NO FEEDBACK FOUND', style: TextStyles.DISPLAY_TEXT_MEDIUM));
    }

    return widgets;
  }

  @override
  Widget build(BuildContext context) {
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
              Icon(Icons.refresh, color: Colors.transparent),
              Text(feedbackListMode ? 'FEEDBACK LIST' : 'FEEDBACK', style: TextStyles.STAGE_HEADER),
              MouseRegion(
                cursor: feedbackListMode ? SystemMouseCursors.click : SystemMouseCursors.basic,
                child: GestureDetector(
                  onTap: () {
                    game.actionInProgress = true;

                    app.galaxyManager.getFeedback((result) {
                      game.actionInProgress = false;

                      game.feedbackList = result;
                      app.clearBanner();
                    });

                    app.showBanner('GATHERING FEEDBACK...');
                  },
                  child: Icon(Icons.refresh, color: feedbackListMode ? Colors.white : Colors.transparent),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          if (feedbackListMode)
            Expanded(
              child: Container(
                width: app.displayWidth,
                padding: EdgeInsets.fromLTRB(app.standardPadding, app.standardPadding, app.standardPadding, app.standardPadding),
                color: Colors.black87,
                child: SingleChildScrollView(
                  child: Container(
                    width: app.displayWidth,
                    child: Column(
                      children: getFeedbackListRows(),
                    ),
                  ),
                ),
              ),
            ),
          if (!feedbackListMode)
            Expanded(
              child: Container(
                width: app.displayWidth,
                padding: EdgeInsets.fromLTRB(app.displayWidth * .1, app.standardPadding, app.displayWidth * .1, app.standardPadding),
                child: tfw,
              ),
            ),
          SizedBox(height: app.standardPadding),
          Container(
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                if (app.user.isAdmin)
                  AppButtonWidget(
                    feedbackListMode ? 'GIVE FEEDBACK' : 'GET FEEDBACK',
                    width: app.stageContentWidth * .15,
                    height: app.stageContentWidth * .15 * .25,
                    clickFn: () {
                      feedbackListMode = !feedbackListMode;
                      setState(() {});
                    },
                  ),
                if (app.user.isAdmin) SizedBox(width: app.standardPadding),
                if (!feedbackListMode)
                  AppButtonWidget(
                    'SUBMIT',
                    width: app.stageContentWidth * .15,
                    height: app.stageContentWidth * .15 * .25,
                    clickFn: () {
                      submitFeedback();
                    },
                  ),
                if (!feedbackListMode) SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'CANCEL',
                  width: app.stageContentWidth * .15,
                  height: app.stageContentWidth * .15 * .25,
                  clickFn: () {
                    game.display = 'sector';
                    app.notifier.rebuildAll();
                  },
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
