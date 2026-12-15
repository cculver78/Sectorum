import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class SetNumberWithSliderWidget extends StatefulWidget {
  String title = '';
  double width = 0;
  double height = 0;

  String sliderLabel = '';
  int sliderMin = 0;
  int sliderMax = 0;
  int startValue = 0;
  bool sliderDisabled = false;

  bool slider2Active = false;
  String slider2Label = '';
  int slider2Min = 0;
  int slider2Max = 0;
  int start2Value = 0;
  bool slider2Disabled = false;

  bool slider3Active = false;
  String slider3Label = '';
  int slider3Min = 0;
  int slider3Max = 0;
  int start3Value = 0;
  bool slider3Disabled = false;

  int maxCombinedTotal = 0;
  int minCombinedTotal = 0;

  String img = '';
  String doneButtonName = 'DONE';
  Function(String, int, int, int)? callbackFn;
  bool usingCustomWidgetOverlay2 = false;

  SetNumberWithSliderWidget({
    this.title = '',
    this.width = 0,
    this.height = 0,
    this.sliderLabel = '',
    this.sliderMin = 0,
    this.sliderMax = 0,
    this.startValue = 0,
    this.sliderDisabled = false,
    this.slider2Active = false,
    this.slider2Label = '',
    this.slider2Min = 0,
    this.slider2Max = 0,
    this.start2Value = 0,
    this.slider2Disabled = false,
    this.slider3Active = false,
    this.slider3Label = '',
    this.slider3Min = 0,
    this.slider3Max = 0,
    this.start3Value = 0,
    this.slider3Disabled = false,
    this.maxCombinedTotal = 0,
    this.minCombinedTotal = 0,
    this.img = '',
    this.doneButtonName = 'DONE',
    this.callbackFn,
    this.usingCustomWidgetOverlay2 = false,
  });

  @override
  State<SetNumberWithSliderWidget> createState() => _SetNumberWithSliderWidgetState();
}

class _SetNumberWithSliderWidgetState extends State<SetNumberWithSliderWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  int number = -99999;
  int number2 = -99999;
  int number3 = -99999;

  @override
  Widget build(BuildContext context) {
    double padding = widget.width * .05;

    if (number == -99999) {
      number = widget.startValue;
    }

    if (number2 == -99999) {
      number2 = widget.start2Value;
    }

    if (number3 == -99999) {
      number3 = widget.start3Value;
    }

    double width = app.portraitDisplay ? app.screenWidth * .9 : widget.width;

    int activeSliders = 1 + (widget.slider2Active ? 1 : 0) + (widget.slider3Active ? 1 : 0);
    double minHeight;
    double requestedHeight;
    if (app.portraitDisplay) {
      double portraitMinFraction = activeSliders == 1 ? 0.6 : (activeSliders == 2 ? 0.7 : 0.8);
      minHeight = app.screenHeight * portraitMinFraction;
      requestedHeight = widget.height > 0 ? widget.height : minHeight;
    } else {
      double minHeightFraction = activeSliders == 1 ? 0.5 : (activeSliders == 2 ? 0.65 : 0.75);
      minHeight = app.stageContentHeight * minHeightFraction;
      requestedHeight = widget.height > 0 ? (widget.height - 10) : minHeight;
    }
    double height = math.max(requestedHeight, minHeight);

    return Container(
      width: width,
      height: height,
      padding: EdgeInsets.all(app.portraitDisplay ? padding * 2 : padding),
      decoration: BoxDecoration(
        image: app.portraitDisplay ? DecorationImage(image: AssetImage('assets/images/infoframelarge.png'), fit: BoxFit.fill) : DecorationImage(image: AssetImage('assets/images/infoframelarge.png'), fit: BoxFit.fill),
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
              Expanded(
                child: Padding(
                  padding: EdgeInsets.symmetric(horizontal: app.standardPadding),
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(
                      widget.title,
                      maxLines: 1,
                      textAlign: TextAlign.center,
                      style: TextStyles.DISPLAY_TEXT_LARGE,
                    ),
                  ),
                ),
              ),
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  height: app.portraitDisplay ? app.screenWidth * .075 : app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          if (widget.sliderLabel.isNotEmpty)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text(widget.sliderLabel, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              SizedBox(width: width * .025),
              Container(
                width: width * .1,
                height: width * .1,
                alignment: Alignment.centerRight,
                child: MouseRegion(
                  cursor: widget.sliderDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      if (widget.sliderDisabled) {
                        return;
                      }

                      setState(() {
                        number = widget.sliderMin;
                      });
                    },
                    child: Container(
                      width: app.portraitDisplay ? width * .05 : width * .035,
                      height: app.portraitDisplay ? width * .05 : width * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: widget.sliderDisabled ? Colors.grey[400] : Colors.purple,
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
                  min: widget.sliderMin * 1.0,
                  max: widget.sliderMax * 1.0,
                  activeColor: widget.sliderDisabled ? Colors.grey[400] : Colors.purple,
                  inactiveColor: widget.sliderDisabled ? Colors.grey[400] : Colors.purple.shade100,
                  thumbColor: widget.sliderDisabled ? Colors.grey : Colors.pink,
                  divisions: widget.sliderMax > widget.sliderMin
                      ? (widget.sliderMax - widget.sliderMin > 100 ? 100 : widget.sliderMax - widget.sliderMin)
                      : null,
                  value: number * 1.0,
                  onChanged: widget.sliderDisabled || widget.sliderMax <= widget.sliderMin
                      ? null
                      : (value) {
                          setState(() {
                            number = value.floor();
                          });
                        },
                ),
              ),
              Container(
                width: width * .1,
                height: width * .1,
                alignment: Alignment.centerLeft,
                child: Text(number.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
              ),
              Container(
                width: width * .125,
                height: width * .1,
                alignment: Alignment.centerLeft,
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.start,
                  children: [
                    MouseRegion(
                      cursor: widget.sliderDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          if (widget.sliderDisabled) {
                            return;
                          }

                          app.showCalculatorEntryDialog('ENTER AMOUNT (MIN: ' + widget.sliderMin.toString() + ' / MAX: ' + widget.sliderMax.toString() + '):', '', true, widget.sliderMax.toString().length, widget.sliderMax, (btn, value) {
                            if (btn.toLowerCase() == 'done') {
                              number = int.parse(value);
                              setState(() {});
                            }
                          }, widget.usingCustomWidgetOverlay2, widget.sliderMin);
                        },
                        child: Container(
                          width: app.portraitDisplay ? width * .05 : width * .035,
                          height: app.portraitDisplay ? width * .05 : width * .035,
                          alignment: Alignment.center,
                          decoration: BoxDecoration(
                            color: widget.sliderDisabled ? Colors.grey[400] : Colors.purple,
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
                    SizedBox(width: app.standardPadding),
                    MouseRegion(
                      cursor: widget.sliderDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          if (widget.sliderDisabled) {
                            return;
                          }

                          number = widget.sliderMax;
                          setState(() {});
                        },
                        child: Container(
                          width: app.portraitDisplay ? width * .05 : width * .035,
                          height: app.portraitDisplay ? width * .05 : width * .035,
                          alignment: Alignment.center,
                          decoration: BoxDecoration(
                            color: widget.sliderDisabled ? Colors.grey[400] : Colors.purple,
                            border: Border.all(width: 1.0, color: Colors.white),
                            borderRadius: BorderRadius.circular(2),
                          ),
                          child: Icon(
                            Icons.last_page,
                            color: Colors.white,
                            size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
          if (widget.slider2Active && widget.slider2Label.isNotEmpty)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text(widget.slider2Label, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          if (widget.slider2Active)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                SizedBox(width: width * .025),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerRight,
                  child: MouseRegion(
                    cursor: widget.slider2Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        setState(() {
                          number2 = 0;
                        });
                      },
                      child: Container(
                        width: app.portraitDisplay ? width * .05 : width * .035,
                        height: app.portraitDisplay ? width * .05 : width * .035,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(
                          color: widget.slider2Disabled ? Colors.grey[400] : Colors.purple,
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
                    max: widget.slider2Max * 1.0,
                    activeColor: widget.slider2Disabled ? Colors.purple[50] : Colors.purple,
                    inactiveColor: widget.slider2Disabled ? Colors.grey[400] : Colors.purple.shade100,
                    thumbColor: widget.slider2Disabled ? Colors.grey : Colors.pink,
                    divisions: widget.slider2Max > 100 ? 100 : widget.slider2Max,
                    value: number2 * 1.0,
                    onChanged: (value) {
                      setState(() {
                        if (widget.slider2Disabled) {
                          return;
                        }

                        number2 = value.floor();
                      });
                    },
                  ),
                ),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: Text(number2.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                Container(
                  width: width * .125,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    children: [
                      MouseRegion(
                        cursor: widget.slider2Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            if (widget.slider2Disabled) {
                              return;
                            }

                            app.showCalculatorEntryDialog('ENTER AMOUNT (MAX: ' + widget.slider2Max.toString() + '):', '', true, widget.slider2Max.toString().length, widget.slider2Max, (btn, value) {
                              if (btn.toLowerCase() == 'done') {
                                number2 = int.parse(value);
                                setState(() {});
                              }
                            }, widget.usingCustomWidgetOverlay2);
                          },
                          child: Container(
                            width: app.portraitDisplay ? width * .05 : width * .035,
                            height: app.portraitDisplay ? width * .05 : width * .035,
                            alignment: Alignment.center,
                            decoration: BoxDecoration(
                              color: widget.slider2Disabled ? Colors.grey[400] : Colors.purple,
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
                      SizedBox(width: app.standardPadding),
                      MouseRegion(
                        cursor: widget.slider2Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            if (widget.slider2Disabled) {
                              return;
                            }

                            number2 = widget.slider2Max;
                            setState(() {});
                          },
                          child: Container(
                            width: app.portraitDisplay ? width * .05 : width * .035,
                            height: app.portraitDisplay ? width * .05 : width * .035,
                            alignment: Alignment.center,
                            decoration: BoxDecoration(
                              color: widget.slider2Disabled ? Colors.grey[400] : Colors.purple,
                              border: Border.all(width: 1.0, color: Colors.white),
                              borderRadius: BorderRadius.circular(2),
                            ),
                            child: Icon(
                              Icons.last_page,
                              color: Colors.white,
                              size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          if (widget.slider3Active && widget.slider3Label.isNotEmpty)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text(widget.slider3Label, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
              ],
            ),
          if (widget.slider3Active)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                SizedBox(width: width * .025),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerRight,
                  child: MouseRegion(
                    cursor: widget.slider3Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        setState(() {
                          number3 = 0;
                        });
                      },
                      child: Container(
                        width: app.portraitDisplay ? width * .05 : width * .035,
                        height: app.portraitDisplay ? width * .05 : width * .035,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(
                          color: widget.slider3Disabled ? Colors.grey[400] : Colors.purple,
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
                    max: widget.slider3Max * 1.0,
                    activeColor: widget.slider3Disabled ? Colors.purple[50] : Colors.purple,
                    inactiveColor: widget.slider3Disabled ? Colors.grey[400] : Colors.purple.shade100,
                    thumbColor: widget.slider3Disabled ? Colors.grey : Colors.pink,
                    divisions: widget.slider3Max > 100 ? 100 : widget.slider3Max,
                    value: number3 * 1.0,
                    onChanged: (value) {
                      setState(() {
                        if (widget.slider3Disabled) {
                          return;
                        }

                        number3 = value.floor();
                      });
                    },
                  ),
                ),
                Container(
                  width: width * .1,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: Text(number3.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
                Container(
                  width: width * .125,
                  height: width * .1,
                  alignment: Alignment.centerLeft,
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.start,
                    children: [
                      MouseRegion(
                        cursor: widget.slider3Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            if (widget.slider3Disabled) {
                              return;
                            }

                            app.showCalculatorEntryDialog('ENTER AMOUNT (MAX: ' + widget.slider3Max.toString() + '):', '', true, widget.slider3Max.toString().length, widget.slider3Max, (btn, value) {
                              if (btn.toLowerCase() == 'done') {
                                number3 = int.parse(value);
                                setState(() {});
                              }
                            }, widget.usingCustomWidgetOverlay2);
                          },
                          child: Container(
                            width: app.portraitDisplay ? width * .05 : width * .035,
                            height: app.portraitDisplay ? width * .05 : width * .035,
                            alignment: Alignment.center,
                            decoration: BoxDecoration(
                              color: widget.slider3Disabled ? Colors.grey[400] : Colors.purple,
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
                      SizedBox(width: app.standardPadding),
                      MouseRegion(
                        cursor: widget.slider3Disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            if (widget.slider3Disabled) {
                              return;
                            }

                            number3 = widget.slider3Max;
                            setState(() {});
                          },
                          child: Container(
                            width: app.portraitDisplay ? width * .05 : width * .035,
                            height: app.portraitDisplay ? width * .05 : width * .035,
                            alignment: Alignment.center,
                            decoration: BoxDecoration(
                              color: widget.slider3Disabled ? Colors.grey[400] : Colors.purple,
                              border: Border.all(width: 1.0, color: Colors.white),
                              borderRadius: BorderRadius.circular(2),
                            ),
                            child: Icon(
                              Icons.last_page,
                              color: Colors.white,
                              size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          Expanded(child: SizedBox()),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                widget.doneButtonName,
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                disabled: (widget.maxCombinedTotal > 0 && (number + number2 + number3) > widget.maxCombinedTotal) || (widget.minCombinedTotal > 0 && (number + number2 + number3) < widget.minCombinedTotal),
                clickFn: () {
                  if (widget.usingCustomWidgetOverlay2) {
                    game.customWidgetOverlay2 = null;
                    game.showingCustomWidgetOverlay2 = false;
                  } else {
                    game.customWidgetOverlay = null;
                    game.showingCustomWidgetOverlay = false;
                  }

                  app.notifier.rebuildGameScreen();

                  if (widget.callbackFn != null) {
                    widget.callbackFn!(widget.doneButtonName, number, number2, number3);
                  }
                },
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CANCEL',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  if (widget.usingCustomWidgetOverlay2) {
                    game.customWidgetOverlay2 = null;
                    game.showingCustomWidgetOverlay2 = false;
                  } else {
                    game.customWidgetOverlay = null;
                    game.showingCustomWidgetOverlay = false;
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
