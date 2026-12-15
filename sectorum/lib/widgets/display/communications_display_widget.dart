import 'dart:convert';
import 'dart:ui';

import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/message.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';
import 'package:sectorum/widgets/player_list_selector_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class CommunicationsDisplayWidget extends StatefulWidget {
  @override
  State<CommunicationsDisplayWidget> createState() => _CommunicationsDisplayWidgetState();
}

class _CommunicationsDisplayWidgetState extends State<CommunicationsDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  TextFieldWidget chatTf = TextFieldWidget();
  ScrollController chatScrollController = ScrollController();

  String buttonMousedOver = '';

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (game.playerEmails == null) {
        app.galaxyManager.loadPlayerEmails(game.activeGalaxyID, (result) {
          setState(() {});
        });
      }

      firstLoad = false;

      chatTf = TextFieldWidget(
        textStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
        bgColor: Colors.blue[800]!.withOpacity(.1),
        cursorColor: Colors.white,
        enterKeyAction: TextInputAction.done,
        onSubmitText: (str) {
          if (game.globalRadioMode) {
            sendChatMessage(chatTf.text, -1, 'ALL');
          } else {
            sendChatMessage(chatTf.text, game.currentPMPlayerID, game.currentPMPlayerName);
          }
        },
      );

      Future.delayed(Duration(milliseconds: 150), () {
        if (!mounted) {
          return;
        }

        chatScrollController.jumpTo(chatScrollController.position.maxScrollExtent);
        monitorChatLog();
      });
    }
  }

  Future monitorChatLog() async {
    if (!mounted) {
      return;
    }

    // get every chat message since the last seen message
    app.galaxyManager.getChatMessages(game.activeGalaxyID, game.lastChatMessageSeen, (result) {
      var list = jsonDecode(result);

      game = SectorumApp.instance.game;

      for (dynamic d in list) {
        ChatMessage cm = ChatMessage.fromJSON(d);

        if (game.globalChatMessages.where((m) => m.msgID == cm.msgID).isNotEmpty) {
          continue;
        }

        if (game.privateChatMessages.where((m) => m.msgID == cm.msgID).isNotEmpty) {
          continue;
        }

        if (cm.toPlayerID == -1) {
          game.globalChatMessages.add(cm);
        } else {
          game.privateChatMessages.add(cm);
        }

        if (cm.msgID > game.lastChatMessageSeen) {
          game.lastChatMessageSeen = cm.msgID;
        }

        if (game.globalChatMessages.length > 100) {
          game.globalChatMessages.removeRange(0, (game.globalChatMessages.length - 100));
        }

        if (game.privateChatMessages.length > 100) {
          game.privateChatMessages.removeRange(0, (game.privateChatMessages.length - 100));
        }
      }

      if (!mounted) {
        // return before we do any UI state work
        return;
      }

      chatScrollController.jumpTo(chatScrollController.position.maxScrollExtent);
      setState(() {});
    });

    Future.delayed(Duration(milliseconds: 1000), () {
      if (!mounted) {
        return;
      }

      monitorChatLog();
    });
  }

  Future sendChatMessage(String str, int toPlayerID, String toPlayerName) async {
    if (str.isEmpty) {
      return;
    }

    if (!game.globalRadioMode && game.currentPMPlayerID <= 0) {
      app.showFlushbarMessage('YOU MUST CHOOSE A RECIPIENT');
      chatTf.requestFocus();
      return;
    }

    ChatMessage msg = ChatMessage();

    DateFormat dfTime = DateFormat('HH:mm:ss');

    msg.msgID = game.lastChatMessageSeen + 1; // give the message a temp id until we get a new one
    msg.fromPlayerID = game.activePlayerID;
    msg.toPlayerID = toPlayerID;
    msg.fromPlayerName = game.player.playerName;
    msg.toPlayerName = toPlayerName;
    msg.text = str;
    msg.createDateString = dfTime.format(DateTime.now());

    if (toPlayerID == -1) {
      game.globalChatMessages.add(msg);
    } else {
      game.privateChatMessages.add(msg);
    }

    setState(() {});
    chatTf.reset();
    chatTf.requestFocus();
    chatScrollController.jumpTo(chatScrollController.position.maxScrollExtent);

    app.galaxyManager.sendChatMessage(game.activeGalaxyID, game.activePlayerID, toPlayerID, str, (result) {
      if (result != '0') {
        msg.msgID = int.parse(result);
        game.lastChatMessageSeen = msg.msgID;
      }
    });
  }

  Future refreshEmails() async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.loadPlayerEmails(game.activeGalaxyID, (result) {
        game.actionInProgress = false;
        app.clearBanner();
      });
    });

    app.showBanner('REFRESHING...');
  }

  Future composeEmail() async {
    app.showCustomWidgetDialog(ComposeEmailWidget(null), app.displayWidth * .9, app.screenHeight * .8);
  }

  Future displayEmail(Email email) async {
    app.showCustomWidgetDialog(ComposeEmailWidget(email), app.displayWidth * .9, app.screenHeight * .8);

    if (!email.opened) {
      email.opened = true;
      app.galaxyManager.setEmailOpenStatus(game.activeGalaxyID, email.emailID, true, (_) {});
    }
  }

  Future deleteEmail(int emailID) async {
    app.showSimpleDialog('CONFIRM', 'DELETE THIS EMAIL?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        app.galaxyManager.deleteEmail(game.activeGalaxyID, emailID, (_) {});
        game.playerEmails!.removeWhere((e) => e.emailID == emailID);
        setState(() {});
      }
    });
  }

  List<Widget> getEmailWidgets() {
    List<Widget> widgets = [];

    double widgetWidth = app.displayWidth * .47;
    double widgetHeight = app.display2Height * .775;
    double emailHeight = app.standardPadding * 7;

    TextStyle subjectStyle = TextStyle(color: Colors.white, fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE, fontWeight: FontWeight.bold);
    TextStyle dateStyle = TextStyle(color: Colors.white, fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE);
    TextStyle fromStyle = TextStyle(color: Colors.white, fontSize: app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : TextStyles.XS_FONT_SIZE);
    TextStyle timeStyle = TextStyle(color: Colors.white, fontSize: app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : TextStyles.XS_FONT_SIZE);
    TextStyle contentStyle = TextStyle(color: Colors.white, fontSize: app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : TextStyles.XS_FONT_SIZE).copyWith(fontStyle: FontStyle.italic);

    int emailsAdded = 0;

    if (game.playerEmails != null) {
      for (int i = game.playerEmails!.length - 1; i >= 0; i--) {
        Email email = game.playerEmails![i];

        if (game.inboxMode && (email.toPlayerID != game.activePlayerID || email.folder != 'inbox')) {
          continue;
        }

        if (!game.inboxMode && (email.fromPlayerID != game.activePlayerID || email.folder != 'sent')) {
          continue;
        }

        emailsAdded++;

        DateFormat dfDate = DateFormat('MM/dd/yyyy');
        DateFormat dfTime = DateFormat('h:mm:ss a');

        widgets.add(
          Stack(
            children: [
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    displayEmail(email);
                  },
                  child: Container(
                    width: widgetWidth,
                    height: emailHeight,
                    padding: EdgeInsets.fromLTRB(app.standardPadding * 2, app.standardPadding * .25, app.standardPadding * 4, app.standardPadding * .25),
                    decoration: BoxDecoration(
                      border: Border(
                        bottom: BorderSide(width: 1.0, color: Colors.white54),
                      ),
                      color: (emailsAdded.isOdd ? Colors.black : Color.fromARGB(255, 51, 51, 51)),
                    ),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      children: [
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(email.subject.length > 30 ? email.subject.substring(0, 30) + '...' : email.subject, style: subjectStyle),
                            Text(dfDate.format(email.sendDate.toLocal()), style: dateStyle),
                          ],
                        ),
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            if (game.inboxMode) Text('FROM: ' + email.fromPlayerName.toUpperCase(), style: fromStyle),
                            if (!game.inboxMode) Text('TO: ' + email.toPlayerName.toUpperCase(), style: fromStyle),
                            Text(dfTime.format(email.sendDate.toLocal()), style: timeStyle),
                          ],
                        ),
                        Row(
                          mainAxisAlignment: MainAxisAlignment.start,
                          children: [
                            Expanded(
                              child: Text(email.text.replaceAll('\n', ' ').length > 50 ? email.text.replaceAll('\n', ' ').substring(0, 50) + '...' : email.text.replaceAll('\n', ' '), style: contentStyle),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              if (game.inboxMode && !email.opened)
                Positioned(
                  left: 1,
                  top: 1,
                  width: app.standardPadding * 1.9,
                  height: app.standardPadding * 1.9,
                  child: Opacity(
                    opacity: .7,
                    child: SizedBox(
                      width: app.standardPadding * 1.9,
                      height: app.standardPadding * 1.9,
                      child: Image.asset('assets/images/unopenedmail.png', fit: BoxFit.fill),
                    ),
                  ),
                ),
              Positioned(
                right: app.standardPadding * 4,
                bottom: app.standardPadding * 1.5,
                width: app.standardPadding * 1.9,
                height: app.standardPadding * 1.9,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      deleteEmail(email.emailID);
                    },
                    child: SizedBox(
                      width: app.standardPadding * 1.9,
                      height: app.standardPadding * 1.9,
                      child: Icon(Icons.delete, color: Colors.white, size: app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : TextStyles.MEDIUM_FONT_SIZE),
                    ),
                  ),
                ),
              ),
            ],
          ),
        );
      }
    }

    for (int i = 0; i < 10; i++) {
      widgets.add(Container(
        width: widgetWidth,
        height: emailHeight,
        decoration: BoxDecoration(
          border: Border(
            bottom: BorderSide(width: 1.0, color: Colors.white54),
          ),
        ),
      ));
    }

    return widgets;
  }

  Widget getEmailWidget() {
    double widgetWidth = app.displayWidth * .47;
    double widgetHeight = app.display2Height * .775;
    double headerHeight = app.display2Height * .075;
    double mainHeight = app.display2Height * .625;
    double footerHeight = widgetHeight - headerHeight - mainHeight - 5;

    return Container(
      width: widgetWidth,
      height: widgetHeight,
      decoration: BoxDecoration(
        color: Colors.black87,
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            height: headerHeight,
            padding: EdgeInsets.all(app.standardPadding * .5),
            decoration: BoxDecoration(
              color: Colors.green,
              border: Border.all(color: Colors.white, width: 1.0),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Container(
                  child: Row(
                    children: [
                      Text('SUBSPACE MAIL', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(width: app.standardPadding),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: refreshEmails,
                          child: Icon(
                            Icons.refresh,
                            color: Colors.white,
                            size: TextStyles.MEDIUM_FONT_SIZE,
                            shadows: Decorations.TEXT_SHADOW_TIGHT,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                Container(
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            setState(() {
                              game.inboxMode = true;
                            });
                          },
                          child: Text('INBOX', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline, fontWeight: game.inboxMode ? FontWeight.bold : FontWeight.normal)),
                        ),
                      ),
                      Text(' / ', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            setState(() {
                              game.inboxMode = false;
                            });
                          },
                          child: Text('SENT', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline, fontWeight: game.inboxMode ? FontWeight.normal : FontWeight.bold)),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          //Container(height: app.standardPadding * .25, color: Colors.white),
          Container(
            height: mainHeight,
            decoration: BoxDecoration(
              border: Border.all(color: Colors.white, width: 1.0),
            ),
            child: SingleChildScrollView(
              child: Container(
                width: widgetWidth,
                height: app.display2Height * 5,
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  children: getEmailWidgets(),
                ),
              ),
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            onEnter: (event) {
              buttonMousedOver = 'composeemail';
              setState(() {});
            },
            onExit: (event) {
              buttonMousedOver = '';
              setState(() {});
            },
            child: GestureDetector(
              onTap: composeEmail,
              child: Container(
                height: footerHeight,
                decoration: BoxDecoration(
                  border: Border.all(
                    color: Colors.white,
                    width: 1.0,
                  ),
                  color: buttonMousedOver == 'composeemail' ? Constants.BUTTON_COLOR_DARK : Constants.BUTTON_COLOR,
                ),
                child: Stack(
                  children: [
                    Center(
                      child: Container(
                        width: widgetWidth - 4,
                        height: footerHeight - 4,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.black),
                        ),
                      ),
                    ),
                    Center(
                      child: Container(
                        width: widgetWidth - 8,
                        height: footerHeight - 8,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                        ),
                      ),
                    ),
                    Center(
                      child: Text('COMPOSE NEW', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  List<Widget> getChatLog() {
    double widgetWidth = app.displayWidth * .47;

    List<Widget> widgets = [];

    int colors = Constants.RANDOM_COLORS.length;

    List<int> cidsSeen = [];

    List<ChatMessage> msgsToDislay = game.globalRadioMode ? game.globalChatMessages : game.privateChatMessages;

    for (ChatMessage cm in msgsToDislay) {
      if (!game.globalRadioMode) {
        if (game.currentPMPlayerID <= 0) {
          // if we haven't picked a recipient yet, the PM is blank
          continue;
        } else {
          // the recipient must be in one of the two ends of the PM
          if (cm.toPlayerID != game.currentPMPlayerID && cm.fromPlayerID != game.currentPMPlayerID) {
            continue;
          }
        }
      }

      if (cidsSeen.contains(cm.msgID)) {
        continue;
      }

      cidsSeen.add(cm.msgID);

      Color msgColor = Constants.RANDOM_COLORS[cm.fromPlayerID % colors];

      String txt = cm.text;

      widgets.add(
        MouseRegion(
          cursor: game.globalRadioMode && cm.fromPlayerID != game.activePlayerID ? SystemMouseCursors.click : SystemMouseCursors.basic,
          child: GestureDetector(
            onTap: () {
              if (game.globalRadioMode && cm.fromPlayerID != game.activePlayerID) {
                game.currentPMPlayerID = cm.fromPlayerID;
                game.currentPMPlayerName = cm.fromPlayerName;
                game.globalRadioMode = false;
                setState(() {});
                chatTf.requestFocus();
              }
            },
            child: Container(
              width: widgetWidth * .95,
              margin: EdgeInsets.only(bottom: 5),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    mainAxisAlignment: MainAxisAlignment.start,
                    children: [
                      Text(cm.fromPlayerName + ':', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: msgColor)),
                      Text(cm.createDateString, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.grey)),
                    ],
                  ),
                  SizedBox(width: app.standardPadding),
                  Text(txt, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: msgColor)),
                ],
              ),
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  Widget getRadioWidget() {
    double widgetWidth = app.displayWidth * .47;
    double widgetHeight = app.display2Height * .775;
    double headerHeight = app.display2Height * .075;
    double mainHeight = app.display2Height * .55;
    double textBoxHeight = app.display2Height * .075;
    double footerHeight = widgetHeight - headerHeight - mainHeight - textBoxHeight - 5;

    if (!game.globalRadioMode) {
      // leave us room for an extra line for the recipient
      mainHeight -= textBoxHeight;
    }

    return Container(
      width: widgetWidth,
      height: widgetHeight,
      decoration: BoxDecoration(
        color: Colors.black87,
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            height: headerHeight,
            padding: EdgeInsets.all(app.standardPadding * .5),
            decoration: BoxDecoration(
              color: Colors.green,
              border: Border.all(color: Colors.white, width: 1.0),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Container(
                  child: Row(
                    children: [
                      Text('SUBSPACE RADIO', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_MEDIUM),
                    ],
                  ),
                ),
                Container(
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            setState(() {
                              game.globalRadioMode = true;
                            });
                          },
                          child: Text('GLOBAL', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline, fontWeight: game.globalRadioMode ? FontWeight.bold : FontWeight.normal)),
                        ),
                      ),
                      Text(' / ', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            setState(() {
                              game.globalRadioMode = false;
                            });
                          },
                          child: Text('PRIVATE', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline, fontWeight: game.globalRadioMode ? FontWeight.normal : FontWeight.bold)),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          //Container(height: app.standardPadding * .25, color: Colors.white),
          Container(
            height: mainHeight,
            decoration: BoxDecoration(
              border: Border.all(color: Colors.white, width: 1.0),
            ),
            child: SingleChildScrollView(
              controller: chatScrollController,
              child: Container(
                width: widgetWidth,
                height: app.display2Height * 5,
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.end,
                  children: getChatLog(),
                ),
              ),
            ),
          ),
          if (!game.globalRadioMode)
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  app.showCustomWidgetDialog(
                    PlayerListSelectorWidget(false, true, (p) {
                      if (!p.isValid) {
                        return;
                      }

                      game.currentPMPlayerID = p.playerID;
                      game.currentPMPlayerName = p.playerName;
                      setState(() {});
                    }),
                    app.displayWidth * .4,
                    app.stageContentHeight * .8,
                    true,
                  );
                },
                child: Container(
                  height: textBoxHeight,
                  decoration: BoxDecoration(
                    border: Border.all(
                      color: Colors.white,
                      width: 1.0,
                    ),
                    color: Colors.blue[800]!.withOpacity(.1),
                  ),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Container(
                        margin: const EdgeInsets.only(left: 2),
                        child: Icon(Icons.people, color: Colors.white, size: app.portraitDisplay ? TextStyles.XL_FONT_SIZE : TextStyles.LARGE_FONT_SIZE),
                      ),
                      SizedBox(width: app.standardPadding),
                      SizedBox(
                        width: widgetWidth * .8,
                        height: app.standardPadding * 3,
                        child: Text(game.currentPMPlayerName.isNotEmpty ? game.currentPMPlayerName : '[CHOOSE RECIPIENT]', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          Container(
            height: textBoxHeight,
            decoration: BoxDecoration(
              border: Border.all(
                color: Colors.white,
                width: 1.0,
              ),
              color: Colors.blue[800]!.withOpacity(.1),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Container(
                  margin: const EdgeInsets.only(left: 2),
                  width: app.standardPadding,
                  child: Text('> ', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                ),
                SizedBox(
                  width: widgetWidth * .95,
                  height: app.standardPadding * 3,
                  child: chatTf,
                ),
              ],
            ),
          ),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            onEnter: (event) {
              buttonMousedOver = 'sendmessage';
              setState(() {});
            },
            onExit: (event) {
              buttonMousedOver = '';
              setState(() {});
            },
            child: GestureDetector(
              onTap: () {
                if (game.globalRadioMode) {
                  sendChatMessage(chatTf.text, -1, 'ALL');
                } else {
                  sendChatMessage(chatTf.text, game.currentPMPlayerID, game.currentPMPlayerName);
                }
              },
              child: Container(
                height: footerHeight,
                decoration: BoxDecoration(
                  border: Border.all(
                    color: Colors.white,
                    width: 1.0,
                  ),
                  color: buttonMousedOver == 'sendmessage' ? Constants.BUTTON_COLOR_DARK : Constants.BUTTON_COLOR,
                ),
                child: Stack(
                  children: [
                    Center(
                      child: Container(
                        width: widgetWidth - 4,
                        height: footerHeight - 4,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.black),
                        ),
                      ),
                    ),
                    Center(
                      child: Container(
                        width: widgetWidth - 8,
                        height: footerHeight - 8,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                        ),
                      ),
                    ),
                    Center(
                      child: Text('SEND MESSAGE', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                    ),
                  ],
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
    if (!mounted) {
      return Container();
    }

    if (game.newSubspaceMail || game.newSubspaceRadioMessage) {
      game.newSubspaceMail = false;
      game.newSubspaceRadioMessage = false;

      Future.delayed(Duration(milliseconds: 150), () {
        app.notifier.rebuildMenu();
      });
    }

    return Container(
      width: app.displayWidth,
      height: app.display2Height,
      padding: EdgeInsets.all(app.displayWidth * .02),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('COMMUNICATIONS', style: TextStyles.STAGE_HEADER),
              SizedBox(width: app.standardPadding),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: Container(
              //color: Colors.red,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  getEmailWidget(),
                  getRadioWidget(),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
