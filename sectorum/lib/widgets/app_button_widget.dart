import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:flutter/material.dart';

class AppButtonWidget extends StatefulWidget {
  String text;
  double width = 486;
  double height = 174;
  bool disabled;
  bool active;
  Color textColor = Colors.white;
  double fontSize = 42;
  FontWeight fontWeight = FontWeight.normal;
  Function? clickFn;
  String disabledClickMsg = '';
  Function? disabledClickFn;
  String screen = '';
  TextAlign? textAlign;
  String subText = '';
  Color subTextColor = Colors.white60;
  Color? forceBgColor;
  Widget? widgetContent;
  bool useTextShadows = true;
  Color borderColor = Colors.white;
  EdgeInsets margin = const EdgeInsets.all(0);
  bool showTextOverWidgetContent = false;
  String tooltip = '';

  AppButtonWidget(
    this.text, {
    this.width = 486,
    this.active = false,
    this.disabled = false,
    this.height = 0,
    this.textColor = Colors.white,
    this.fontSize = 0,
    this.fontWeight = FontWeight.normal,
    this.clickFn,
    this.disabledClickMsg = '',
    this.disabledClickFn,
    this.screen = '',
    this.textAlign,
    this.subText = '',
    this.subTextColor = Colors.white60,
    this.forceBgColor,
    this.widgetContent,
    this.useTextShadows = true,
    this.borderColor = Colors.white,
    this.margin = const EdgeInsets.all(0),
    this.showTextOverWidgetContent = false,
    this.tooltip = '',
  }) {
    if (height == 0) {
      height = width * .5;
    } else {}

    if (fontSize == 0) {
      fontSize = 12 * SectorumApp.instance.fontSizeRatio;
    }

    if (SectorumApp.instance.portraitDisplay) {
      fontSize *= .2;
    }
  }

  @override
  State<AppButtonWidget> createState() => _AppButtonWidgetState();
}

class _AppButtonWidgetState extends State<AppButtonWidget> {
  bool hovering = false;

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;

    // Auto-tooltip: show the text label on hover when in image mode (icons only, no visible text)
    bool isImageOnlyMode = widget.widgetContent != null && !widget.showTextOverWidgetContent;
    String effectiveTooltip = widget.tooltip.isNotEmpty
        ? widget.tooltip
        : (isImageOnlyMode ? widget.text.replaceAll('\n', ' ') : '');

    double borderRadius = 5 * (widget.fontSize / 20);
    double borderThickness = 2 * (widget.fontSize / 20);

    String buttonTexture = 'buttontexturelandscape.png';

    if (widget.height / widget.width > .75) {
      buttonTexture = 'buttontexturesquare.png';
    }

    Widget result = MouseRegion(
      cursor: widget.disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      onEnter: (_) {
        if (!widget.disabled) {
          setState(() {
            hovering = true;
          });
        }
      },
      onExit: (_) {
        if (hovering) {
          setState(() {
            hovering = false;
          });
        }
      },
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTapDown: (_) {
          if (!widget.disabled) {
            setState(() {
              hovering = true;
            });
          }
        },
        onTapUp: (_) {
          if (hovering) {
            setState(() {
              hovering = false;
            });
          }
        },
        onTapCancel: () {
          if (hovering) {
            setState(() {
              hovering = false;
            });
          }
        },
        onTap: () {
          if (app.game.galaxy.isValid) {
            if (app.versionMismatch && !app.user.isAdmin) {
              app.showFlushbarMessage('CLIENT VERSION MISMATCH. LOG OUT. CLEAR YOUR CACHE. AND REFRESH.');
              return;
            }

            if (app.game.galaxy.closed && !app.user.isAdmin) {
              app.returnToHomeScreen(app.game.activeGalaxyID, app.game.activePlayerID, context);
              Future.delayed(Duration(milliseconds: 750), () {
                app.showFlushbarMessage('GALAXY IS CLOSED. TRY AGAIN LATER.');
              });
              return;
            }
          }

          if (app.game.player.playerArrivalMessage.isNotEmpty) {
            app.game.player.clearPlayerArrivalMessage();
            app.galaxyManager.clearPlayerArrivalMessage(app.game.activeGalaxyID, (_) {});
          }

          if (widget.disabled) {
            if (widget.disabledClickFn != null) {
              widget.disabledClickFn!();
              if (widget.disabledClickMsg.isNotEmpty) {
                app.showFlushbarMessage(widget.disabledClickMsg);
              }
            } else {
              if (widget.disabledClickMsg.isNotEmpty) {
                app.showFlushbarMessage(widget.disabledClickMsg);
              }
            }
          } else {
            //app.playTapSoundEffect();
            if (widget.clickFn != null) {
              widget.clickFn!();
            }
          }
        },
        child: Stack(
          clipBehavior: Clip.none,
          children: [
            // disabled version
            Container(
              clipBehavior: Clip.none,
              width: widget.width,
              height: widget.height,
              margin: widget.margin,
              decoration: BoxDecoration(
                color: widget.forceBgColor != null ? widget.forceBgColor : Constants.BUTTON_COLOR_DISABLED,
                border: Border.all(width: borderThickness, color: widget.borderColor),
                borderRadius: BorderRadius.circular(borderRadius),
              ),
              child: Stack(
                children: [
                  Positioned(
                    left: 0,
                    top: 0,
                    width: widget.width,
                    height: widget.height,
                    child: Opacity(
                      opacity: 1,
                      child: SizedBox(
                        width: widget.width,
                        height: widget.height,
                        child: Image.asset('assets/images/' + buttonTexture, fit: BoxFit.fill),
                      ),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: widget.width - 4,
                      height: widget.height - 4,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.black),
                      ),
                    ),
                  ),
                  Center(
                    child: Container(
                      width: widget.width - 8,
                      height: widget.height - 8,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                      ),
                    ),
                  ),
                  if (widget.widgetContent != null)
                    Center(
                      child: widget.widgetContent,
                    ),
                  if (widget.widgetContent == null || widget.showTextOverWidgetContent)
                    Center(
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Text(
                            widget.text,
                            textAlign: widget.textAlign,
                            style: TextStyle(
                              fontFamily: Constants.GAME_FONT,
                              color: widget.textColor,
                              fontSize: widget.fontSize,
                              fontWeight: widget.fontWeight,
                              shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                            ),
                          ),
                          if (widget.subText.isNotEmpty)
                            Text(
                              widget.subText,
                              textAlign: widget.textAlign,
                              style: TextStyle(
                                fontFamily: Constants.GAME_FONT,
                                color: widget.subTextColor,
                                fontSize: (widget.fontSize * .75),
                                shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                              ),
                            ),
                        ],
                      ),
                    ),
                ],
              ),
            ),
            // non-disabled version and hovered over
            if (!widget.disabled)
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: Container(
                  width: widget.width,
                  height: widget.height,
                  margin: widget.margin,
                  decoration: BoxDecoration(
                    color: widget.forceBgColor ?? Constants.BUTTON_COLOR_DARK,
                    border: Border.all(width: borderThickness, color: widget.borderColor),
                    borderRadius: BorderRadius.circular(borderRadius),
                  ),
                  child: Stack(
                    children: [
                      Positioned(
                        left: 0,
                        top: 0,
                        width: widget.width,
                        height: widget.height,
                        child: Opacity(
                          opacity: 1,
                          child: SizedBox(
                            width: widget.width,
                            height: widget.height,
                            child: Image.asset('assets/images/' + buttonTexture, fit: BoxFit.fill),
                          ),
                        ),
                      ),
                      Center(
                        child: Container(
                          width: widget.width - 4,
                          height: widget.height - 4,
                          decoration: BoxDecoration(
                            border: Border.all(width: 1.0, color: Colors.black),
                          ),
                        ),
                      ),
                      Center(
                        child: Container(
                          width: widget.width - 8,
                          height: widget.height - 8,
                          decoration: BoxDecoration(
                            border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                          ),
                        ),
                      ),
                      if (widget.widgetContent != null)
                        Center(
                          child: widget.widgetContent,
                        ),
                      if (widget.widgetContent == null || widget.showTextOverWidgetContent)
                        Center(
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              Text(
                                widget.text,
                                textAlign: widget.textAlign,
                                style: TextStyle(
                                  fontFamily: Constants.GAME_FONT,
                                  color: widget.textColor,
                                  fontSize: widget.fontSize,
                                  fontWeight: widget.fontWeight,
                                  shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                                ),
                              ),
                              if (widget.subText.isNotEmpty)
                                Text(
                                  widget.subText,
                                  textAlign: widget.textAlign,
                                  style: TextStyle(
                                    fontFamily: Constants.GAME_FONT,
                                    color: widget.subTextColor,
                                    fontSize: (widget.fontSize * .75),
                                    shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                                  ),
                                ),
                            ],
                          ),
                        ),
                    ],
                  ),
                ),
              ),
            // not disabled and not hovered over (the typical default state)
            if (!widget.disabled && !hovering)
              Container(
                width: widget.width,
                height: widget.height,
                margin: widget.margin,
                decoration: BoxDecoration(
                  color: widget.forceBgColor != null ? widget.forceBgColor : Constants.BUTTON_COLOR,
                  border: Border.all(width: borderThickness, color: widget.borderColor),
                  borderRadius: BorderRadius.circular(borderRadius),
                ),
                child: Stack(
                  children: [
                    Positioned(
                      left: 0,
                      top: 0,
                      width: widget.width,
                      height: widget.height,
                      child: Opacity(
                        opacity: 1,
                        child: SizedBox(
                          width: widget.width,
                          height: widget.height,
                          child: Image.asset('assets/images/' + buttonTexture, fit: BoxFit.fill),
                        ),
                      ),
                    ),
                    Center(
                      child: Container(
                        width: widget.width - 4,
                        height: widget.height - 4,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.black),
                        ),
                      ),
                    ),
                    Center(
                      child: Container(
                        width: widget.width - 8,
                        height: widget.height - 8,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: Colors.white.withAlpha(100)),
                        ),
                      ),
                    ),
                    if (widget.widgetContent != null)
                      Center(
                        child: widget.widgetContent,
                      ),
                    if (widget.widgetContent == null || widget.showTextOverWidgetContent)
                      Center(
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Text(
                              widget.text,
                              textAlign: widget.textAlign,
                              style: TextStyle(
                                fontFamily: Constants.GAME_FONT,
                                color: widget.textColor,
                                fontSize: widget.fontSize,
                                fontWeight: widget.fontWeight,
                                shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                              ),
                            ),
                            if (widget.subText.isNotEmpty)
                              Text(
                                widget.subText,
                                textAlign: widget.textAlign,
                                style: TextStyle(
                                  fontFamily: Constants.GAME_FONT,
                                  color: widget.subTextColor,
                                  fontSize: (widget.fontSize * .75),
                                  shadows: widget.useTextShadows ? Decorations.TEXT_SHADOW : [],
                                ),
                              ),
                          ],
                        ),
                      ),
                  ],
                ),
              ),
          ],
        ),
      ),
    );

    if (effectiveTooltip.isNotEmpty) {
      return Tooltip(
        message: effectiveTooltip,
        waitDuration: Duration(milliseconds: 500),
        child: result,
      );
    }
    return result;
  }
}
