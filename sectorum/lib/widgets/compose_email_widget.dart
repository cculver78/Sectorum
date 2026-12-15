import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/player_list_selector_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class ComposeEmailWidget extends StatefulWidget {
  Email? email;
  bool readOnlyMode = false;

  String defaultFromPlayerName = '';
  String defaultToPlayerName = '';

  ComposeEmailWidget(this.email, [this.defaultFromPlayerName = '', this.defaultToPlayerName = '']) {
    readOnlyMode = email != null;
  }

  @override
  State<ComposeEmailWidget> createState() => _ComposeEmailWidgetState();
}

class _ComposeEmailWidgetState extends State<ComposeEmailWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  bool replyMode = false;
  final ScrollController messageScrollController = ScrollController();

  TextFieldWidget tfwTo = TextFieldWidget();
  TextFieldWidget tfwSubject = TextFieldWidget();
  TextFieldWidget tfwContent = TextFieldWidget(
    maxLines: 9,
    enterKeyAction: TextInputAction.newline,
    maxLength: 4000,
  );

  @override
  void dispose() {
    messageScrollController.dispose();
    super.dispose();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      tfwTo = TextFieldWidget(
        defaultText: widget.defaultToPlayerName.isNotEmpty ? widget.defaultToPlayerName : '',
      );

      firstLoad = false;
    }
  }

  Future selectToPlayer() async {
    app.showCustomWidgetDialog(
      PlayerListSelectorWidget(false, true, (p) {
        if (!p.isValid) {
          return;
        }

        String toTxt = tfwTo.text;

        if (!toTxt.toLowerCase().contains(p.playerName.toLowerCase())) {
          if (toTxt.isNotEmpty) {
            toTxt += ';';
          }

          toTxt += p.playerName;
        }

        tfwTo.updateText(toTxt);
      }),
      app.displayWidth * .4,
      app.stageContentHeight * .8,
      true,
    );
  }

  Future sendEmail() async {
    String to = tfwTo.text;
    String subject = tfwSubject.text;
    String content = tfwContent.text;

    if (to.trim().isEmpty) {
      app.showFlushbarMessage('"TO" FIELD IS REQUIRED');
      return;
    }

    if (subject.trim().isEmpty) {
      app.showFlushbarMessage('"SUBJECT" FIELD IS REQUIRED');
      return;
    }

    if (content.trim().isEmpty) {
      app.showFlushbarMessage('"MESSAGE" FIELD IS REQUIRED');
      return;
    }

    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.sendEmail(game.activeGalaxyID, to, '', subject, content, (result) {
        game.actionInProgress = false;

        if (result != '0') {
          List<String> eids = result.split(',');

          for (int i = 0; i < eids.length; i++) {
            String str = eids[i];

            Email email = Email();
            email.emailID = int.parse(str);
            email.galaxyID = game.activeGalaxyID;
            email.currentInboxID = game.activePlayerID;
            email.folder = 'sent';
            email.fromPlayerID = game.activePlayerID;
            email.toPlayerID = (to.toLowerCase().trim() == game.player.playerName.toLowerCase().trim() ? game.activePlayerID : 0);
            email.toPlayerName = to.split(';')[i];
            email.toCorporationName = '';
            email.fromPlayerName = game.player.playerName;
            email.subject = subject;
            email.text = content;
            email.sendDate = DateTime.now();
            email.opened = true;
            if (game.playerEmails == null) {
              game.playerEmails = [];
            }
            game.playerEmails!.add(email);
          }

          app.closeDialog();
          app.notifier.rebuildAll();

          app.showFlushbarMessage('MAIL SENT!');
        } else {
          app.showFlushbarMessage('UNABLE TO SEND MAIL');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SENDING MAIL...');
  }

  Future deleteEmail(int emailID) async {
    app.showSimpleDialog('CONFIRM', 'DELETE THIS EMAIL?', ['YES', 'NO'], (btn) {
      if (btn == 'YES') {
        app.galaxyManager.deleteEmail(game.activeGalaxyID, emailID, (_) {});
        game.playerEmails!.removeWhere((e) => e.emailID == emailID);
        app.closeDialog();
      }
    }, useDialog2: true);
  }

  void startReply() {
    replyMode = true;
  }

  @override
  Widget build(BuildContext context) {
    DateFormat df = DateFormat('yyyy-MM-dd HH:mm:ss');

    return Container(
      width: app.displayWidth * .9,
      height: app.screenHeight * .8,
      padding: app.portraitDisplay ? EdgeInsets.fromLTRB(app.standardPadding * 3, app.standardPadding * 5, app.standardPadding * 3, app.standardPadding * 5) : EdgeInsets.fromLTRB(app.standardPadding * 10, app.standardPadding * 5, app.standardPadding * 10, app.standardPadding * 5),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Container(
            width: app.displayWidth * .9,
            alignment: Alignment.center,
            child: Text('COMPOSE SUBSPACE MAIL', style: TextStyles.DISPLAY_TITLE),
          ),
          SizedBox(height: app.standardPadding * 3),
          if (widget.readOnlyMode) Text('FROM:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          if (widget.readOnlyMode) SizedBox(height: app.standardPadding),
          if (widget.readOnlyMode)
            Container(
              width: app.displayWidth * .9,
              padding: EdgeInsets.all(app.standardPadding),
              decoration: BoxDecoration(
                color: const Color.fromARGB(255, 33, 68, 34),
                border: Border.all(width: 1.0, color: Colors.white54),
              ),
              alignment: Alignment.topLeft,
              child: Text(widget.email!.fromPlayerName + ' (' + df.format(widget.email!.sendDate) + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
            ),
          if (widget.readOnlyMode) SizedBox(height: app.standardPadding * 2),
          Text('TO:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding),
          widget.readOnlyMode
              ? Container(
                  width: app.portraitDisplay ? app.displayWidth * .75 : app.displayWidth * .9,
                  padding: EdgeInsets.all(app.standardPadding),
                  decoration: BoxDecoration(
                    color: const Color.fromARGB(255, 33, 68, 34),
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  alignment: Alignment.topLeft,
                  child: Text(widget.email!.toPlayerName, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                )
              : Container(
                  width: app.portraitDisplay ? app.displayWidth * .75 : app.displayWidth * .9,
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      SizedBox(
                        width: app.portraitDisplay ? app.displayWidth * .65 : app.displayWidth * .6,
                        child: tfwTo,
                      ),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: selectToPlayer,
                          child: Icon(Icons.people, size: TextStyles.XL_FONT_SIZE * 2, color: Colors.white),
                        ),
                      ),
                    ],
                  ),
                ),
          SizedBox(height: app.standardPadding * 2),
          Text('SUBJECT:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding),
          widget.readOnlyMode
              ? Container(
                  width: app.displayWidth * .9,
                  padding: EdgeInsets.all(app.standardPadding),
                  decoration: BoxDecoration(
                    color: const Color.fromARGB(255, 33, 68, 34),
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  alignment: Alignment.topLeft,
                  child: Text(widget.email!.subject, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                )
              : tfwSubject,
          SizedBox(height: app.standardPadding * 2),
          Text('MESSAGE:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: widget.readOnlyMode
                ? Container(
                    width: app.displayWidth * .9,
                    padding: EdgeInsets.all(app.standardPadding),
                    decoration: BoxDecoration(
                      color: const Color.fromARGB(255, 33, 68, 34),
                      border: Border.all(width: 1.0, color: Colors.white54),
                    ),
                    alignment: Alignment.topLeft,
                    child: Scrollbar(
                      controller: messageScrollController,
                      thumbVisibility: true,
                      child: SingleChildScrollView(
                        controller: messageScrollController,
                        child: Text(
                          widget.email!.text.replaceAll('\\n', '\n'),
                          style: TextStyles.DISPLAY_TEXT_MEDIUM,
                        ),
                      ),
                    ),
                  )
                : Container(
                    width: app.displayWidth * .9,
                    child: tfwContent,
                  ),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: replyMode
                ? [
                    AppButtonWidget(
                      'SEND REPLY',
                      width: app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      clickFn: sendEmail,
                    ),
                    SizedBox(width: app.standardPadding),
                    AppButtonWidget(
                      'CANCEL REPLY',
                      width: app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      clickFn: () {
                        replyMode = false;
                        widget.readOnlyMode = true;

                        setState(() {});
                      },
                    ),
                  ]
                : widget.readOnlyMode
                    ? [
                        if (!widget.email!.fromPlayerName.contains(game.player.playerName))
                          AppButtonWidget(
                            'REPLY',
                            width: app.standardButtonWidth,
                            height: app.standardButtonHeight,
                            clickFn: () {
                              replyMode = true;
                              widget.readOnlyMode = false;

                              tfwTo = TextFieldWidget(
                                defaultText: widget.email!.fromPlayerName,
                              );
                              tfwSubject = TextFieldWidget(defaultText: widget.email!.replySubject);
                              tfwContent = TextFieldWidget(
                                maxLines: 9,
                                enterKeyAction: TextInputAction.newline,
                                maxLength: 4000,
                                defaultText: '\n---------------------------\n' + widget.email!.text,
                              );

                              setState(() {});
                            },
                          ),
                        SizedBox(width: app.standardPadding),
                        AppButtonWidget(
                          'DELETE',
                          width: app.standardButtonWidth,
                          height: app.standardButtonHeight,
                          clickFn: () {
                            deleteEmail(widget.email!.emailID);
                          },
                        ),
                        SizedBox(width: app.standardPadding),
                        AppButtonWidget(
                          'CLOSE',
                          width: app.standardButtonWidth,
                          height: app.standardButtonHeight,
                          clickFn: () {
                            app.closeDialog();
                          },
                        ),
                      ]
                    : [
                        AppButtonWidget(
                          'SEND',
                          width: app.standardButtonWidth,
                          height: app.standardButtonHeight,
                          clickFn: sendEmail,
                        ),
                        SizedBox(width: app.standardPadding),
                        AppButtonWidget(
                          'CANCEL',
                          width: app.standardButtonWidth,
                          height: app.standardButtonHeight,
                          clickFn: () {
                            app.closeDialog();
                          },
                        ),
                      ],
          ),
        ],
      ),
    );
  }
}
