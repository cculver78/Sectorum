import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class PlayerListSelectorWidget extends StatefulWidget {
  String title = 'PLAYERS';
  late Function(Player) callbackFn;
  bool includeSelf = true;
  bool isDialog2 = false;
  bool redPlayersOnly = false;
  bool bluePlayersOnly = false;

  bool showIcon = true;
  IconData? customIcon;
  List<Player>? customPlayerList = [];
  String? customIconClickConfirmMsg;
  bool allowCustomClickOnSelf = false;
  bool hideIconForSelf = true;
  bool allowClicks = true;
  bool showLastActivity = false;

  PlayerListSelectorWidget(
    this.includeSelf,
    this.isDialog2,
    this.callbackFn, {
    this.title = 'PLAYERS',
    this.redPlayersOnly = false,
    this.bluePlayersOnly = false,
    this.customPlayerList,
    this.showIcon = true,
    this.customIcon,
    this.customIconClickConfirmMsg,
    this.allowCustomClickOnSelf = false,
    this.hideIconForSelf = true,
    this.allowClicks = true,
    this.showLastActivity = false,
  });

  @override
  State<PlayerListSelectorWidget> createState() => _PlayerListSelectorWidgetState();
}

class _PlayerListSelectorWidgetState extends State<PlayerListSelectorWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool loadingPlayers = false;

  void didChangeDependencies() {
    super.didChangeDependencies();

    if (widget.customPlayerList == null) {
      if (game.allPlayers.isEmpty) {
        loadingPlayers = true;

        Future.delayed(Duration(milliseconds: 50), () {
          app.galaxyManager.getPlayerList(game.activeGalaxyID, (result) {
            loadingPlayers = false;

            setState(() {});
          });
        });
      }
    }
  }

  List<Widget> getPlayerRows() {
    List<Widget> widgets = [];

    int playersAdded = 0;

    List<Player> playerList = widget.customPlayerList ?? game.allPlayers;

    DateFormat df = DateFormat('MM/dd/yyyy h:mm:ss a');

    for (Player p in playerList) {
      if (widget.customPlayerList == null) {
        if (!p.active || p.userID == 1 || (!widget.includeSelf && p.playerID == game.activePlayerID)) {
          continue;
        }
      }

      if (widget.redPlayersOnly && p.alignment >= 0) {
        continue;
      }

      if (widget.bluePlayersOnly && p.alignment < 0) {
        continue;
      }

      playersAdded++;

      PlayerLevel lvl = p.playerLevel;

      widgets.add(
        MouseRegion(
          cursor: widget.allowClicks ? SystemMouseCursors.click : SystemMouseCursors.basic,
          child: GestureDetector(
            onTap: () {
              if (!widget.allowClicks) {
                return;
              }

              if (widget.customIconClickConfirmMsg != null && widget.customIconClickConfirmMsg!.isNotEmpty) {
                if (p.playerID == game.activePlayerID && !widget.allowCustomClickOnSelf) {
                  return;
                }

                app.showSimpleDialog('CONFIRM', widget.customIconClickConfirmMsg!.replaceAll('*', p.playerName.toUpperCase()), ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    widget.callbackFn(p);
                    app.closeDialog(true);
                  }
                }, useDialog2: true);
              } else {
                widget.callbackFn(p);
                app.closeDialog(true);
              }
            },
            child: Container(
              padding: EdgeInsets.all(app.standardPadding * .5),
              decoration: BoxDecoration(
                color: playersAdded.isEven ? const Color.fromARGB(255, 66, 87, 67) : const Color.fromARGB(255, 34, 112, 37),
                border: Border(
                  bottom: BorderSide(width: 1.0, color: Colors.white12),
                ),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(playersAdded.toString() + '. ', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                        Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(p.playerName.trim() + (p.playerID == game.activePlayerID ? ' (SELF)' : ''), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                            Text('LVL: ' + lvl.level.toString() + ' ALGN: ' + p.alignment.toString() + (p.corporationID > 0 ? ' (' + p.corporationName + ')' : ''), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
                            if (widget.showLastActivity) Text('LAST ACTIVITY: ' + df.format(p.lastActivity.toLocal()), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
                          ],
                        ),
                      ],
                    ),
                  ),
                  if (widget.showIcon && (!widget.hideIconForSelf || p.playerID != game.activePlayerID))
                    Container(
                      margin: EdgeInsets.only(right: app.standardPadding * 3),
                      child: Icon(widget.customIcon ?? Icons.add, color: Colors.white, size: TextStyles.XL_FONT_SIZE),
                    ),
                ],
              ),
            ),
          ),
        ),
      );
    }

    if (playersAdded == 0) {
      widgets.add(Text(
          widget.redPlayersOnly
              ? 'NO RED PLAYERS FOUND'
              : widget.bluePlayersOnly
                  ? 'NO BLUE PLAYERS FOUND'
                  : 'NO PLAYERS FOUND',
          style: TextStyles.DISPLAY_TEXT_SMALL));
    }

    return widgets;
  }

  @override
  Widget build(BuildContext context) {
    double dlgWidth = app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .4;
    double dlgHeight = app.stageContentHeight * .8;

    return Container(
      width: dlgWidth,
      height: dlgHeight,
      padding: EdgeInsets.all(app.standardPadding * 3),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            width: dlgWidth,
            height: dlgHeight * .075,
            alignment: Alignment.centerLeft,
            decoration: BoxDecoration(
              border: Border(
                bottom: BorderSide(width: 1.0, color: Colors.white54),
              ),
            ),
            child: Text(
                widget.title +
                    (widget.redPlayersOnly
                        ? ' (RED ONLY)'
                        : widget.bluePlayersOnly
                            ? ' (BLUE ONLY)'
                            : ''),
                style: TextStyles.DISPLAY_TEXT_MEDIUM),
          ),
          SizedBox(height: app.standardPadding),
          Stack(
            children: [
              Container(
                width: dlgWidth - (app.standardPadding * 6),
                height: dlgHeight - (app.standardPadding * 8) - (dlgHeight * .075),
                child: SingleChildScrollView(
                  child: Container(
                    width: dlgWidth - (app.standardPadding * 6),
                    height: dlgHeight * 10,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: loadingPlayers
                          ? [
                              Text('LOADING PLAYERS...', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                            ]
                          : getPlayerRows(),
                    ),
                  ),
                ),
              ),
              Positioned(
                left: 0,
                bottom: 0,
                width: dlgWidth - (app.standardPadding * 6),
                height: app.standardPadding * 4,
                child: AppButtonWidget(
                  'CLOSE',
                  clickFn: () {
                    app.closeDialog(widget.isDialog2);
                  },
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
