import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/bounty.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class BountyListWidget extends StatefulWidget {
  bool targetBlue = false;
  bool targetRed = false;

  BountyListWidget(this.targetBlue, this.targetRed);

  @override
  State<BountyListWidget> createState() => _BountyListWidgetState();
}

class _BountyListWidgetState extends State<BountyListWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool loadingBounties = false;
  bool firstLoad = true;
  int hoveredBountyRow = 0;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (bounties.isEmpty) {
        loadingBounties = true;

        Future.delayed(Duration(milliseconds: 50), () {
          app.galaxyManager.getActiveBounties(game.activeGalaxyID, widget.targetRed, widget.targetBlue, (result) {
            loadingBounties = false;

            setState(() {});
          });
        });
      }

      firstLoad = true;
    }
  }

  List<Bounty> get bounties => getBounties();

  List<Bounty> getBounties() {
    if (widget.targetRed) {
      return game.redBounties;
    } else {
      return game.blueBounties;
    }
  }

  Future refreshBounties() async {
    loadingBounties = true;

    Future.delayed(Duration(milliseconds: 50), () {
      app.galaxyManager.getActiveBounties(game.activeGalaxyID, widget.targetRed, widget.targetBlue, (result) {
        loadingBounties = false;

        setState(() {});
      });
    });
  }

  Widget getBountyListHeaderRow() {
    double rowWidth = app.displayWidth * .9;
    double rowHeight = app.display2Height * .05;

    double rankWidth = rowWidth * .05;
    double typeWidth = rowWidth * .175;
    double postedByWidth = rowWidth * .175;
    double targetWidth = rowWidth * .175;
    double rewardWidth = rowWidth * .15;
    double daysRemainingWidth = rowWidth * .1;
    double hasInfoWidth = rowWidth * .1;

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
          Container(
            width: typeWidth,
            child: Text('TYPE', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Container(
            width: postedByWidth,
            child: Text('POSTED BY', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Container(
            width: targetWidth,
            child: Text('TARGET', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Container(
            width: rewardWidth,
            child: Text('REWARD', textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Expanded(child: SizedBox()),
          Container(
            width: daysRemainingWidth,
            child: Text('DAYS REM', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Container(
            width: hasInfoWidth,
            child: Text('DETAILS?', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
          ),
          Container(width: marginWidth),
        ],
      ),
    );
  }

  List<Widget> getBountyRows() {
    Color oddRowColor = Color.fromARGB(255, 95, 132, 96);
    Color evenRowColor = Color.fromARGB(255, 65, 106, 67);

    Color oddRowColorHover = Color.fromARGB(255, 47, 76, 48);
    Color evenRowColorHover = Color.fromARGB(255, 47, 76, 48);

    Color claimedRowColor = Color.fromARGB(255, 212, 62, 132);
    Color claimedRowColorHover = Color.fromARGB(255, 199, 24, 106);

    double rowWidth = app.displayWidth * .9;
    double rowHeight = app.display2Height * .05;

    double rankWidth = rowWidth * .05;
    double typeWidth = rowWidth * .175;
    double postedByWidth = rowWidth * .175;
    double targetWidth = rowWidth * .175;
    double rewardWidth = rowWidth * .15;
    double daysRemainingWidth = rowWidth * .1;
    double hasInfoWidth = rowWidth * .1;

    double marginWidth = rowWidth * .025;

    List<Widget> widgets = [];

    int bountiesAdded = 0;

    for (Bounty bounty in bounties) {
      if (bounty.closed) {
        continue;
      }

      bool bountyCompleted = bounty.completed;
      bool bountyClaimedByPlayer = bountyCompleted && bounty.rewardReservedForPlayerID == game.activePlayerID;

      bountiesAdded++;

      String type = '';

      if (bounty.bountyType == Constants.BOUNTY_TYPE_KILL) {
        type = 'KILL PLAYER';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_POD_OR_KILL) {
        type = 'POD/KILL PLAYER';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_ROB_CREDITS) {
        type = 'ROB CREDITS';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_STEAL_INVENTORY) {
        type = 'STEAL INVENTORY';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PORT) {
        type = 'DESTROY PORT';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PLANET) {
        type = 'DESTROY PLANET';
      }
      if (bounty.bountyType == Constants.BOUNTY_TYPE_CLAIM_PLANET) {
        type = 'CLAIM PLANET';
      }

      int daysRemaining = -1;

      int expms = bounty.expireDate.millisecondsSinceEpoch;
      int nowms = DateTime.now().millisecondsSinceEpoch;

      if (expms > nowms) {
        daysRemaining = ((expms - nowms) / 1000 / 60 / 60 / 24).floor();
      }

      widgets.add(
        MouseRegion(
          cursor: SystemMouseCursors.click,
          onEnter: (event) {
            hoveredBountyRow = bounty.bountyID;
            setState(() {});
          },
          onExit: (event) {
            hoveredBountyRow = 0;
            setState(() {});
          },
          child: GestureDetector(
            onTap: () {
              if (bountyCompleted) {
                app.showSimpleDialog('CONFIRM', 'CLAIM BOUNTY FOR \$' + bounty.reward.toString() + '?', ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.claimBounty(game.activeGalaxyID, bounty.bountyID, (result) {
                        game.actionInProgress = false;

                        if (result == ProtocolCodes.SUCCESS) {
                          game.player.currentShip.credits += bounty.reward;
                          bounties.removeWhere((b) => b.bountyID == bounty.bountyID);
                          app.showFlushbarMessage('BOUNTY CLAIMED!');

                          app.galaxyManager.doesPlayerHaveActiveUnclaimedBounties(game.activeGalaxyID, (result) {
                            game.unclaimedBounty = result == ProtocolCodes.SUCCESS;
                          });
                        }

                        app.clearBanner();
                        setState(() {});
                      });
                    });

                    app.showBanner('CLAIMING BOUNTY...');
                  }
                }, useDialog2: true);
              } else if (bounty.offeringPlayerID == game.activePlayerID && !bounty.completed) {
                app.showSimpleDialog('CONFIRM', 'WITHDRAW THIS BOUNTY?', ['YES', 'NO'], (btn) {
                  if (btn == 'YES') {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.withdrawBounty(game.activeGalaxyID, bounty.bountyID, (result) {
                        game.actionInProgress = false;

                        if (result == ProtocolCodes.SUCCESS) {
                          game.player.currentShip.credits += bounty.reward;
                          bounties.removeWhere((b) => b.bountyID == bounty.bountyID);
                          app.showFlushbarMessage('BOUNTY WITHDRAWN!');
                        }

                        app.clearBanner();
                        setState(() {});
                      });
                    });

                    app.showBanner('WITHDRAWING BOUNTY...');
                  }
                }, useDialog2: true);
              } else {
                viewBountyDetail(bounty);
              }
            },
            child: Container(
              width: app.displayWidth * .9,
              height: rowHeight,
              margin: EdgeInsets.only(bottom: 1),
              decoration: BoxDecoration(
                color: hoveredBountyRow == bounty.bountyID
                    ? (bountyCompleted
                        ? claimedRowColorHover
                        : bountiesAdded.isEven
                            ? evenRowColorHover
                            : oddRowColorHover)
                    : (bountyCompleted
                        ? claimedRowColor
                        : bountiesAdded.isEven
                            ? evenRowColor
                            : oddRowColor),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Container(
                    width: rankWidth,
                    child: bountyCompleted ? Icon(Icons.star, size: TextStyles.SMALL_FONT_SIZE, color: Colors.white) : Text(bountiesAdded.toString() + '.', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: typeWidth,
                    child: Text(type, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: postedByWidth,
                    child: Text(bounty.offeringPlayerName.toUpperCase(), textAlign: TextAlign.left, style: (bounty.offeringPlayerID == game.activePlayerID ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontWeight: FontWeight.bold) : TextStyles.DISPLAY_TEXT_SMALL)),
                  ),
                  Container(
                    width: targetWidth,
                    child: Text(bounty.targetName.toUpperCase(), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: rewardWidth,
                    child: Text('\$' + bounty.reward.toString(), textAlign: TextAlign.right, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Expanded(child: SizedBox()),
                  Container(
                    width: daysRemainingWidth,
                    child: Text(daysRemaining >= 0 ? daysRemaining.toString() : '-', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(
                    width: hasInfoWidth,
                    child: Text(bounty.details.isNotEmpty ? 'YES' : '-', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                  ),
                  Container(width: marginWidth),
                ],
              ),
            ),
          ),
        ),
      );

      if (bountyCompleted) {
        widgets.add(
          Container(
            width: app.displayWidth * .9,
            height: rowHeight * .5,
            margin: EdgeInsets.only(bottom: 1),
            color: hoveredBountyRow == bounty.bountyID ? claimedRowColorHover : claimedRowColor,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text('*** BOUNTY COMPLETED BY: ' + bounty.rewardReservedForPlayerName.toUpperCase() + ' ***', style: TextStyles.DISPLAY_TEXT_SMALL),
              ],
            ),
          ),
        );
      }
    }

    return widgets;
  }

  Future viewBountyDetail(Bounty bounty) async {
    String type = '';

    if (bounty.bountyType == Constants.BOUNTY_TYPE_KILL) {
      type = 'KILL PLAYER';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_POD_OR_KILL) {
      type = 'POD/KILL PLAYER';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_ROB_CREDITS) {
      type = 'ROB CREDITS';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_STEAL_INVENTORY) {
      type = 'STEAL INVENTORY';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PORT) {
      type = 'DESTROY PORT';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_DESTROY_PLANET) {
      type = 'DESTROY PLANET';
    }
    if (bounty.bountyType == Constants.BOUNTY_TYPE_CLAIM_PLANET) {
      type = 'CLAIM PLANET';
    }

    int daysRemaining = -1;

    int expms = bounty.expireDate.millisecondsSinceEpoch;
    int nowms = DateTime.now().millisecondsSinceEpoch;

    if (expms > nowms) {
      daysRemaining = ((expms - nowms) / 1000 / 60 / 60 / 24).floor();
    }

    String str = '';
    str += 'TYPE: ' + type + '\n';
    str += 'POSTED BY: ' + bounty.offeringPlayerName.toUpperCase() + '\n';
    str += 'TARGET: ' + bounty.targetName.toUpperCase() + '\n';
    str += 'REWARD: \$' + bounty.reward.toString() + '\n';
    str += 'DAYS REMAINING: ' + (daysRemaining >= 0 ? daysRemaining.toString() : '-') + '\n\n';
    str += 'DETAILS: ' + (bounty.details.isNotEmpty ? bounty.details : '-') + '\n';

    app.showSimpleDialog(widget.targetRed ? 'RED BOUNTY' : 'BLUE BOUNTY', str, ['CLOSE'], (_) {}, type: 'largePortraitDialog', useDialog2: true);
  }

  @override
  Widget build(BuildContext context) {
    double padding = app.standardPadding * 5;

    double mainWidth = (app.stageContentWidth * .8) - (padding * 2);
    double mainHeight = app.stageContentHeight * .625 - (padding * 2);

    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .8,
      //color: Colors.red,
      padding: EdgeInsets.fromLTRB(padding, padding, padding, padding * .25),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            width: (app.stageContentWidth * .8) - (padding * 2),
            height: app.stageContentHeight * .05,
            //color: Colors.red,
            child: Text('ACTIVE BOUNTIES ON ' + (widget.targetRed ? 'RED' : 'BLUE'), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TITLE),
          ),
          SizedBox(height: app.standardPadding),
          getBountyListHeaderRow(),
          SizedBox(height: app.standardPadding * .5),
          loadingBounties
              ? Container(
                  height: app.standardPadding * 20,
                  alignment: Alignment.center,
                  child: Text('LOADING BOUNTIES...', style: TextStyles.DISPLAY_TEXT_LARGE),
                )
              : Container(
                  width: mainWidth,
                  height: mainHeight,
                  //color: Colors.red,
                  child: SingleChildScrollView(
                    child: Container(
                      width: mainWidth,
                      height: mainHeight * 10,
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.start,
                        children: getBountyRows(),
                      ),
                    ),
                  ),
                ),
          Container(
            width: mainWidth,
            height: app.stageContentHeight * .1,
            //color: Colors.green,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                AppButtonWidget(
                  'REFRESH',
                  width: app.stageContentWidth * .1,
                  height: app.stageContentWidth * .1 * .4,
                  margin: EdgeInsets.all(app.standardPadding),
                  disabled: game.actionInProgress,
                  clickFn: () {
                    refreshBounties();
                  },
                ),
                SizedBox(width: app.standardPadding),
                AppButtonWidget(
                  'CLOSE',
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
