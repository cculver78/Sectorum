import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class DeployItemWithCountWidget extends StatefulWidget {
  String title = '';
  String text = '';
  double width = 0;
  double height = 0;
  bool showSlider = true;
  int sliderMin = 0;
  int sliderMax = 0;
  bool showOwnershipButtons = false;
  bool showOffenseDefenseButtons = false;
  bool showModeButtons = false;
  String defaultOwnership = 'personal';
  String defaultMode = 'defensive';
  String img = '';
  String deployButtonName = 'DEPLOY';
  bool showWarpList = false;
  List<int> warps = [];
  Function(String, int, String, String, int)? deployCallbackFn;

  DeployItemWithCountWidget({
    this.title = '',
    this.text = '',
    this.width = 0,
    this.height = 0,
    this.showSlider = true,
    this.sliderMin = 0,
    this.sliderMax = 0,
    this.showOwnershipButtons = false,
    this.showModeButtons = false,
    this.defaultOwnership = 'personal',
    this.defaultMode = 'defensive',
    this.img = '',
    this.deployButtonName = 'DEPLOY',
    this.showWarpList = false,
    this.warps = const [],
    this.deployCallbackFn,
  });

  @override
  State<DeployItemWithCountWidget> createState() => _DeployItemWithCountWidgetState();
}

class _DeployItemWithCountWidgetState extends State<DeployItemWithCountWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  String ownershipSelection = '';
  String modeSelection = '';
  int targetSector = 0;

  int deployCount = 0;

  @override
  Widget build(BuildContext context) {
    double padding = widget.width * .05;

    if (ownershipSelection.isEmpty) {
      ownershipSelection = widget.defaultOwnership;
      modeSelection = widget.defaultMode;
    }

    double width = app.portraitDisplay ? app.screenWidth * .9 : widget.width;
    double height = app.portraitDisplay ? app.screenHeight * .7 : widget.height - 10;

    return Container(
      width: width,
      height: height,
      padding: EdgeInsets.all(app.portraitDisplay ? padding * 2 : padding),
      decoration: BoxDecoration(
        image: DecorationImage(image: AssetImage('assets/images/infoframelarge.png'), fit: BoxFit.fill),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: widget.img.isNotEmpty ? MainAxisAlignment.spaceBetween : MainAxisAlignment.center,
            children: [
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  height: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
              Text(widget.title, style: TextStyles.DISPLAY_TEXT_LARGE),
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  height: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
            ],
          ),
          if (widget.text.isNotEmpty) SizedBox(height: app.standardPadding),
          if (widget.text.isNotEmpty) Text(widget.text, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
          if (app.portraitDisplay) SizedBox(height: app.standardPadding * 5),
          if (widget.showSlider)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Container(
                  width: width * .15,
                  height: width * .1,
                  alignment: Alignment.centerRight,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        setState(() {
                          deployCount = 0;
                        });
                      },
                      child: Container(
                        width: app.portraitDisplay ? width * .05 : width * .035,
                        height: app.portraitDisplay ? width * .05 : width * .035,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(
                          color: Colors.purple,
                          border: Border.all(width: 1.0, color: Colors.white),
                          borderRadius: BorderRadius.circular(2),
                        ),
                        child: Icon(
                          Icons.refresh,
                          color: Colors.white,
                          size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                        ),
                      ),
                    ),
                  ),
                ),
                Container(
                  width: width * .5,
                  height: width * .1,
                  child: Slider(
                    min: 0.0,
                    max: widget.sliderMax * 1.0,
                    activeColor: Colors.purple,
                    inactiveColor: Colors.purple.shade100,
                    thumbColor: Colors.pink,
                    divisions: widget.sliderMax > 100 ? 100 : widget.sliderMax,
                    value: deployCount * 1.0,
                    onChanged: (value) {
                      setState(() {
                        deployCount = value.floor();
                      });
                    },
                  ),
                ),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: Text(deployCount.toString(), style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        app.showCalculatorEntryDialog('ENTER AMOUNT (MAX: ' + widget.sliderMax.toString() + '):', '', true, widget.sliderMax.toString().length, widget.sliderMax, (btn, value) {
                          if (btn.toLowerCase() == 'done') {
                            deployCount = int.parse(value);
                            setState(() {});
                          }
                        });
                      },
                      child: Container(
                        width: app.portraitDisplay ? width * .05 : width * .035,
                        height: app.portraitDisplay ? width * .05 : width * .035,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(
                          color: Colors.purple,
                          border: Border.all(width: 1.0, color: Colors.white),
                          borderRadius: BorderRadius.circular(2),
                        ),
                        child: Icon(
                          Icons.numbers,
                          color: Colors.white,
                          size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                        ),
                      ),
                    ),
                  ),
                ),
              ],
            ),
          if (widget.showOwnershipButtons)
            Container(
              margin: EdgeInsets.only(top: app.portraitDisplay ? app.standardPadding * 8 : 0),
              child: Column(
                children: [
                  Text('OWNERSHIP:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                  if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      AppButtonWidget(
                        'PERSONAL' + (ownershipSelection == 'personal' ? ' 🗸' : ''),
                        width: app.wideButtonWidth,
                        height: app.standardButtonHeight,
                        forceBgColor: ownershipSelection == 'personal' ? Colors.blue : null,
                        clickFn: () {
                          ownershipSelection = 'personal';
                          setState(() {});
                        },
                      ),
                      SizedBox(width: app.standardPadding),
                      AppButtonWidget(
                        'CORPORATE' + (ownershipSelection == 'corporate' ? ' 🗸' : ''),
                        width: app.wideButtonWidth,
                        height: app.standardButtonHeight,
                        forceBgColor: ownershipSelection == 'corporate' ? Colors.blue : null,
                        clickFn: () {
                          ownershipSelection = 'corporate';
                          setState(() {});
                        },
                      ),
                    ],
                  ),
                ],
              ),
            ),
          if (widget.showModeButtons)
            Container(
              margin: EdgeInsets.only(top: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 2),
              child: Column(
                children: [
                  Text('MODE:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                  if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      AppButtonWidget(
                        'OFFENSIVE' + (modeSelection == 'offensive' ? ' 🗸' : ''),
                        width: app.standardButtonWidth,
                        height: app.standardButtonHeight,
                        forceBgColor: modeSelection == 'offensive' ? Colors.blue : null,
                        clickFn: () {
                          modeSelection = 'offensive';
                          setState(() {});
                        },
                      ),
                      SizedBox(width: app.standardPadding),
                      AppButtonWidget(
                        'DEFENSIVE' + (modeSelection == 'defensive' ? ' 🗸' : ''),
                        width: app.standardButtonWidth,
                        height: app.standardButtonHeight,
                        forceBgColor: modeSelection == 'defensive' ? Colors.blue : null,
                        clickFn: () {
                          modeSelection = 'defensive';
                          setState(() {});
                        },
                      ),
                      SizedBox(width: app.standardPadding),
                      AppButtonWidget(
                        'TOLL (\$' + game.galaxy.getIntProperty('tollFighterTollAmount').toString() + ')' + (modeSelection == 'toll' ? ' 🗸' : ''),
                        width: app.standardButtonWidth,
                        height: app.standardButtonHeight,
                        forceBgColor: modeSelection == 'toll' ? Colors.blue : null,
                        clickFn: () {
                          modeSelection = 'toll';
                          setState(() {});
                        },
                      ),
                    ],
                  ),
                ],
              ),
            ),
          if (widget.showWarpList)
            Container(
              margin: EdgeInsets.only(top: app.standardPadding * 2),
              child: SizedBox(
                child: Column(
                  children: [
                    Text('TARGET SECTOR:', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                    Row(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        for (int sn in widget.warps)
                          Container(
                            margin: EdgeInsets.only(right: app.standardPadding),
                            child: AppButtonWidget(
                              ' ' + sn.toString() + ' ' + (targetSector == sn ? '🗸' : ''),
                              width: widget.warps.length > 5 ? app.narrowButtonWidth * .8 : app.narrowButtonWidth,
                              height: app.narrowButtonHeight,
                              forceBgColor: targetSector == sn ? Colors.blue : null,
                              clickFn: () {
                                targetSector = sn;
                                setState(() {});
                              },
                            ),
                          ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          Expanded(child: SizedBox()),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                widget.deployButtonName,
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                disabled: (widget.showSlider && deployCount == 0) || (widget.showWarpList && targetSector == 0),
                clickFn: () {
                  if (game.customWidgetOverlay != null) {
                    game.customWidgetOverlay = null;
                    game.showingCustomWidgetOverlay = false;
                  } else {
                    app.closeDialog();
                  }

                  app.notifier.rebuildGameScreen();

                  if (widget.deployCallbackFn != null) {
                    widget.deployCallbackFn!(widget.deployButtonName, deployCount, modeSelection, ownershipSelection, targetSector);
                  }
                },
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CANCEL',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  if (game.customWidgetOverlay != null) {
                    game.customWidgetOverlay = null;
                    game.showingCustomWidgetOverlay = false;
                  } else {
                    app.closeDialog();
                  }

                  app.notifier.rebuildGameScreen();
                },
              ),
            ],
          ),
        ],
      ),
    );
  }
}
