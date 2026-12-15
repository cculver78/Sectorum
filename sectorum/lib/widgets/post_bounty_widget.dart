import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/player_list_selector_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class PostBountyWidget extends StatefulWidget {
  bool targetBlue = false;
  bool targetRed = false;

  PostBountyWidget(this.targetBlue, this.targetRed);

  @override
  State<PostBountyWidget> createState() => _PostBountyWidgetState();
}

class _PostBountyWidgetState extends State<PostBountyWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = false;

  int bountySource = 0;
  int bountyType = Constants.BOUNTY_TYPE_KILL;

  TextFieldWidget rewardTfw = TextFieldWidget(defaultText: '0');
  TextFieldWidget targetNameTfw = TextFieldWidget();
  TextFieldWidget expireDaysTfw = TextFieldWidget(
    numbersOnly: true,
    defaultText: '0',
  );
  TextFieldWidget jobDetailsTfw = TextFieldWidget(
    maxLines: 5,
    maxLength: 2500,
    textStyle: TextStyle(fontSize: TextStyles.SMALL_FONT_SIZE, color: Colors.black),
  );

  @override
  void didChangeDependencies() async {
    super.didChangeDependencies();

    bountySource = widget.targetRed ? Constants.BOUNTY_SOURCE_POLICE : Constants.BOUNTY_SOURCE_UNDERGROUND;

    if (firstLoad) {
      rewardTfw = TextFieldWidget(defaultText: '0');
      targetNameTfw = TextFieldWidget();
      expireDaysTfw = TextFieldWidget(
        numbersOnly: true,
        defaultText: '0',
      );
      jobDetailsTfw = TextFieldWidget(
        maxLines: 5,
        maxLength: 2500,
        textStyle: TextStyle(fontSize: TextStyles.SMALL_FONT_SIZE, color: Colors.black),
      );

      firstLoad = false;
    }
  }

  Widget getBountyTypeRow(int type, String label, bool disabled) {
    return Container(
      margin: EdgeInsets.fromLTRB(0, app.standardPadding * .25, app.standardPadding, app.standardPadding * .25),
      width: app.displayWidth * .45,
      child: Opacity(
        opacity: disabled ? .5 : 1.0,
        child: Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            MouseRegion(
              cursor: bountyType == type || disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  if (bountyType == type || disabled) {
                    return;
                  }

                  bountyType = type;

                  setState(() {});
                },
                child: Container(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset(bountyType == type ? 'assets/images/fancycheckboxon.png' : 'assets/images/fancycheckboxoff.png', fit: BoxFit.fill),
                ),
              ),
            ),
            SizedBox(width: app.standardPadding * 2),
            Container(
              width: app.displayWidth * .3,
              child: Text(label, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
            ),
          ],
        ),
      ),
    );
  }

  Future selectToPlayer() async {
    app.showCustomWidgetDialog(
      PlayerListSelectorWidget(false, true, (p) {
        if (!p.isValid) {
          return;
        }

        targetNameTfw.updateText(p.playerName);
      }, redPlayersOnly: widget.targetRed, bluePlayersOnly: widget.targetBlue),
      app.displayWidth * .4,
      app.stageContentHeight * .8,
      true,
    );
  }

  Future submitBounty() async {
    int reward = rewardTfw.text.isNotEmpty ? int.parse(rewardTfw.text) : 0;

    if (reward <= 0) {
      app.showFlushbarMessage('YOU MUST POST A REWARD >= \$0');
      return;
    } else if (reward > game.player.currentShip.credits) {
      app.showFlushbarMessage('YOU DO NOT HAVE ENOUGH CREDITS TO POST THAT REWARD');
      return;
    } else if (targetNameTfw.text.isEmpty) {
      app.showFlushbarMessage('YOU MUST NAME A TARGET FOR THIS BOUNTY');
      return;
    } else if (expireDaysTfw.text.isNotEmpty && int.parse(expireDaysTfw.text) < 0) {
      app.showFlushbarMessage('EXPIRATION DAYS MUST BE GREATER THAN OR EQUAL TO 0');
      return;
    }

    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.postBounty(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, widget.targetRed ? Constants.BOUNTY_SOURCE_POLICE : Constants.BOUNTY_SOURCE_UNDERGROUND, bountyType, reward, targetNameTfw.text.trim(),
          expireDaysTfw.text.isEmpty ? 0 : int.parse(expireDaysTfw.text), jobDetailsTfw.text, (result) {
        game.actionInProgress = false;

        if (result == ProtocolCodes.SUCCESS) {
          game.player.currentShip.credits -= reward;
          app.showFlushbarMessage('BOUNTY POSTED!');
          app.closeDialog();
        } else if (result == 'INVALIDTARGET') {
          app.showFlushbarMessage('INVALID TARGET FOR BOUNTY');
        } else {
          app.showFlushbarMessage('UNABLE TO POST BOUNTY');
        }

        app.clearBanner();
      });
    });

    app.showBanner('POSTING BOUNTY...');
  }

  @override
  Widget build(BuildContext context) {
    double padding = app.standardPadding * 5;

    String targetTitle = 'TARGET RED PLAYER NAME:';

    if (bountyType == Constants.BOUNTY_TYPE_ROB_CREDITS || bountyType == Constants.BOUNTY_TYPE_STEAL_INVENTORY || bountyType == Constants.BOUNTY_TYPE_DESTROY_PORT) {
      targetTitle = 'TARGET RED PORT SECTOR NUMBER:';
    } else if (bountyType == Constants.BOUNTY_TYPE_DESTROY_PLANET) {
      targetTitle = 'TARGET RED PLANET NAME:';
    }

    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .8,
      padding: EdgeInsets.fromLTRB(padding, padding, padding, padding),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            width: (app.stageContentWidth * .8) - (padding * 2),
            height: app.stageContentHeight * .05,
            //color: Colors.red,
            child: Text('POST BOUNTY - ' + (widget.targetBlue ? 'TAGET BLUE' : 'TARGET RED'), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TITLE),
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: Container(
              width: (app.stageContentWidth * .8) - (padding * 3),
              //color: Colors.green,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text('BOUNTY TYPE:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(height: app.standardPadding),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_KILL, 'KILL PLAYER', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_POD_OR_KILL, 'POD OR KILL PLAYER', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_ROB_CREDITS, 'STEAL CREDITS FROM PORT', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_STEAL_INVENTORY, 'STEAL INVENTORY FROM PORT', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_DESTROY_PORT, 'DESTROY PORT', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_DESTROY_PLANET, 'DESTROY PLANET', false),
                      getBountyTypeRow(Constants.BOUNTY_TYPE_CLAIM_PLANET, 'CLAIM PLANET', false),
                      Expanded(child: SizedBox()),
                      Text('REWARD (\$\$):', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(height: app.standardPadding),
                      Row(
                        children: [
                          SizedBox(width: app.stageContentWidth * .15, height: app.standardPadding * 3, child: rewardTfw),
                          SizedBox(width: app.standardPadding),
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                app.showNumericEntryDialog('ENTER REWARD:', rewardTfw.text != '' ? rewardTfw.text : '0', true, game.player.currentShip.credits.toString().length, game.player.currentShip.credits, (btn, val) {
                                  if (btn == 'DONE') {
                                    if (int.parse(val) <= game.player.currentShip.credits) {
                                      rewardTfw.updateText(val);
                                    }
                                  }
                                }, true);
                              },
                              child: Icon(Icons.edit, size: TextStyles.XL_FONT_SIZE, color: Colors.white),
                            ),
                          ),
                        ],
                      ),
                      SizedBox(height: app.standardPadding * 4),
                    ],
                  ),
                  Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(targetTitle, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(height: app.standardPadding),
                      Row(
                        children: [
                          SizedBox(width: app.stageContentWidth * .2, height: app.standardPadding * 3, child: targetNameTfw),
                          SizedBox(width: app.standardPadding),
                          if (targetTitle.contains('PLAYER'))
                            SizedBox(
                              width: app.standardPadding * 3,
                              height: app.standardPadding * 3,
                              child: MouseRegion(
                                cursor: SystemMouseCursors.click,
                                child: GestureDetector(
                                  onTap: selectToPlayer,
                                  child: Icon(Icons.people, size: TextStyles.XL_FONT_SIZE, color: Colors.white),
                                ),
                              ),
                            ),
                        ],
                      ),
                      SizedBox(height: app.standardPadding * 3),
                      Text('EXPIRE DAYS:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(height: app.standardPadding),
                      SizedBox(width: app.stageContentWidth * .15, height: app.standardPadding * 3, child: expireDaysTfw),
                      Expanded(child: SizedBox()),
                      Text('JOB DETAILS (OPTIONAL):', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      SizedBox(height: app.standardPadding),
                      SizedBox(width: app.stageContentWidth * .3, height: app.displayHeight * .4, child: jobDetailsTfw),
                    ],
                  ),
                ],
              ),
            ),
          ),
          Container(
            width: (app.stageContentWidth * .8) - (padding * 2),
            height: (app.stageContentHeight * .1),
            //color: Colors.green,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                AppButtonWidget(
                  'SUBMIT BOUNTY',
                  width: app.stageContentWidth * .1,
                  height: app.stageContentWidth * .1 * .4,
                  margin: EdgeInsets.all(app.standardPadding),
                  disabled: game.actionInProgress,
                  clickFn: submitBounty,
                ),
                SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'CANCEL',
                  width: app.stageContentWidth * .1,
                  height: app.stageContentWidth * .1 * .4,
                  margin: EdgeInsets.all(app.standardPadding),
                  disabled: game.actionInProgress,
                  clickFn: () {
                    app.closeDialog();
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
