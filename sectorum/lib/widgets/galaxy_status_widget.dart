import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class GalaxyStatusWidget extends StatefulWidget {
  @override
  State<GalaxyStatusWidget> createState() => _GalaxyStatusWidgetState();
}

class _GalaxyStatusWidgetState extends State<GalaxyStatusWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  TextFieldWidget messageTfw = TextFieldWidget();
  TextFieldWidget alertTfw = TextFieldWidget();

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      alertTfw = TextFieldWidget(defaultText: game.galaxy.alertMessage == 'EMPTY' ? '' : game.galaxy.alertMessage);
      firstLoad = false;
    }
  }

  Future sendData(int galaxyID) async {
    game.actionInProgress = true;

    String msg = messageTfw.text;
    String alert = alertTfw.text;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.updateGalaxyStatus(galaxyID, game.galaxy.locked, game.galaxy.closed, msg.isEmpty ? 'EMPTY' : msg, alert.isEmpty ? 'EMPTY' : alert, (result) {
        game.actionInProgress = false;

        if (result == '1') {
          app.showFlushbarMessage('STATUS SAVED!');
          app.closeDialog();
        } else {
          app.showFlushbarMessage('UNABLE TO SET STATUS');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SAVING STATUS...');
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .8,
      child: Center(
        child: Container(
          width: app.stageContentWidth * .6,
          height: app.stageContentHeight * .6,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Text('GALAXY STATUS', style: TextStyles.DISPLAY_TEXT_LARGE),
              Expanded(
                child: Container(
                  width: app.stageContentWidth * .4,
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            game.galaxy.locked = !game.galaxy.locked;
                            setState(() {});
                          },
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.start,
                            crossAxisAlignment: CrossAxisAlignment.center,
                            children: [
                              SizedBox(
                                width: app.stageContentWidth * .04,
                                height: (app.stageContentWidth * .04) * (212 / 238),
                                child: Image.asset(game.galaxy.locked ? 'assets/images/fancycheckboxon.png' : 'assets/images/fancycheckboxoff.png', fit: BoxFit.fill),
                              ),
                              Text('LOCKED TO NEW LOGINS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                            ],
                          ),
                        ),
                      ),
                      SizedBox(height: app.standardPadding * 2),
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            game.galaxy.closed = !game.galaxy.closed;
                            setState(() {});
                          },
                          child: Row(
                            mainAxisAlignment: MainAxisAlignment.start,
                            crossAxisAlignment: CrossAxisAlignment.center,
                            children: [
                              SizedBox(
                                width: app.stageContentWidth * .04,
                                height: (app.stageContentWidth * .04) * (212 / 238),
                                child: Image.asset(game.galaxy.closed ? 'assets/images/fancycheckboxon.png' : 'assets/images/fancycheckboxoff.png', fit: BoxFit.fill),
                              ),
                              Text('CLOSED FOR MAINTENANCE', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                            ],
                          ),
                        ),
                      ),
                      SizedBox(height: app.standardPadding * 5),
                      Text('TEXT MESSAGE TO SEND TO PLAYERS:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      messageTfw,
                      SizedBox(height: app.standardPadding * 2),
                      Text('STATIC ALERT MESSAGE:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                      alertTfw,
                    ],
                  ),
                ),
              ),
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  AppButtonWidget(
                    'THIS GALAXY',
                    width: app.stageContentWidth * .1,
                    height: app.stageContentWidth * .025,
                    clickFn: () {
                      sendData(game.activeGalaxyID);
                    },
                  ),
                  SizedBox(width: app.standardPadding),
                  AppButtonWidget(
                    'ALL GALAXIES',
                    width: app.stageContentWidth * .1,
                    height: app.stageContentWidth * .025,
                    clickFn: () {
                      sendData(0);
                    },
                  ),
                  SizedBox(width: app.standardPadding),
                  AppButtonWidget(
                    'CANCEL',
                    width: app.stageContentWidth * .1,
                    height: app.stageContentWidth * .025,
                    clickFn: () {
                      app.closeDialog();
                    },
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
