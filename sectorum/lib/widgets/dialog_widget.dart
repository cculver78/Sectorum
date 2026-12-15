import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/dialog_args.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class DialogWidget extends StatefulWidget {
  bool isDialog2 = false;

  DialogWidget({super.key, this.isDialog2 = false});

  @override
  State<DialogWidget> createState() => _DialogWidgetState();
}

class _DialogWidgetState extends State<DialogWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool textFieldInitialized = false;
  TextFieldWidget textField = TextFieldWidget();
  String textValue = '';

  String currentHoverOver = '';

  FocusNode calcFocusNode = FocusNode();

  DialogArgs get args => widget.isDialog2 ? app.dialogArgs2 : app.dialogArgs;

  @override
  void initState() {
    super.initState();

    if (args.textEntryMode) {
      if (!textFieldInitialized) {
        textFieldInitialized = true;

        textField = TextFieldWidget(
          defaultText: args.textEntryValue,
          centerText: args.centerText,
          numbersOnly: args.numbersOnly,
          maxLength: args.maxLength,
          password: args.textEntryPasswordMode,
          onSubmitText: (value) {
            onSubmit('DONE', value);
          },
        );
      }
    }
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (args.calculatorMode) {
      textValue = args.textEntryValue;
      calcFocusNode.requestFocus();
    }
  }

  Future onSubmit(String btn, String text) async {
    DialogArgs dlg = args;
    dlg.textEntryValue = text.trim();

    if (dlg.textEntryMode && dlg.textEntryRequired) {
      if (text.trim().isEmpty) {
        if (dlg.textEntryMode) {
          textField.requestFocus();
        }
        game.showFlushbarMessage(context, 'FIELD IS REQURIED');
      } else {
        if ((dlg.numbersOnly || dlg.calculatorMode) && dlg.minValue != -9999999) {
          int? ival = int.tryParse(text.trim());

          if (ival != null) {
            if (ival < dlg.minValue) {
              game.showFlushbarMessage(context, 'MIN VALUE IS ' + dlg.minValue.toString());
              return;
            }
          } else {
            // we should never get here; the ui should only allow numbers to be entered in first place
          }
        }

        if ((dlg.numbersOnly || dlg.calculatorMode) && dlg.maxValue > 0) {
          int? ival = int.tryParse(text.trim());

          if (ival != null) {
            if (ival > dlg.maxValue) {
              game.showFlushbarMessage(context, 'VALUE CANNOT EXCEED ' + dlg.maxValue.toString());
              return;
            }
          } else {
            // we should never get here; the ui should only allow numbers to be entered in first place
          }
        }

        dlg.callbackFn(btn);
      }
    } else {
      if ((dlg.numbersOnly || dlg.calculatorMode) && dlg.minValue != -9999999) {
        int? ival = int.tryParse(text.trim());

        if (ival != null) {
          if (ival < dlg.minValue) {
            game.showFlushbarMessage(context, 'MIN VALUE IS ' + dlg.minValue.toString());
            return;
          }
        } else {
          // we should never get here; the ui should only allow numbers to be entered in first place
        }
      }

      if ((dlg.numbersOnly || dlg.calculatorMode) && dlg.maxValue > 0) {
        int? ival = int.tryParse(text.trim());

        if (ival != null) {
          if (ival > dlg.maxValue) {
            game.showFlushbarMessage(context, 'VALUE CANNOT EXCEED ' + dlg.maxValue.toString());
            return;
          }
        } else {
          // we should never get here; the ui should only allow numbers to be entered in first place
        }
      }

      dlg.callbackFn(btn);
    }
  }

  /// Maps main keyboard and numpad digit keys; [keyLabel] alone is unreliable (numpad is not "1".."9").
  static String? _digitCharFromLogicalKey(LogicalKeyboardKey key) {
    if (key == LogicalKeyboardKey.digit0 || key == LogicalKeyboardKey.numpad0) return '0';
    if (key == LogicalKeyboardKey.digit1 || key == LogicalKeyboardKey.numpad1) return '1';
    if (key == LogicalKeyboardKey.digit2 || key == LogicalKeyboardKey.numpad2) return '2';
    if (key == LogicalKeyboardKey.digit3 || key == LogicalKeyboardKey.numpad3) return '3';
    if (key == LogicalKeyboardKey.digit4 || key == LogicalKeyboardKey.numpad4) return '4';
    if (key == LogicalKeyboardKey.digit5 || key == LogicalKeyboardKey.numpad5) return '5';
    if (key == LogicalKeyboardKey.digit6 || key == LogicalKeyboardKey.numpad6) return '6';
    if (key == LogicalKeyboardKey.digit7 || key == LogicalKeyboardKey.numpad7) return '7';
    if (key == LogicalKeyboardKey.digit8 || key == LogicalKeyboardKey.numpad8) return '8';
    if (key == LogicalKeyboardKey.digit9 || key == LogicalKeyboardKey.numpad9) return '9';
    return null;
  }

  @override
  Widget build(BuildContext context) {
    double width = app.stageContentWidth * .5;
    double height = width;
    String bgImage = 'infoframelarge.png';
    double cornerImageSize = 0;

    DialogArgs dlg = args;

    if (dlg.customWidth > 0) {
      width = dlg.customWidth;
    }

    if (dlg.customHeight > 0) {
      height = dlg.customHeight;
    }

    if (dlg.smallSquareDialog) {
      width = app.stageHeight * .4;
      height = width;
    }

    if (dlg.mediumSquareDialog) {
      width = app.stageHeight * .6;
      height = width;
    }

    if (dlg.largeSquareDialog) {
      width = app.stageHeight * .85;
      height = width;
    }

    if (dlg.smallLandscapeDialog) {
      width = app.stageContentWidth * .5;
      height = app.portraitDisplay ? (width * .8) : width * (86 / 183);
      bgImage = 'infoframelandscape.png';
    }

    if (dlg.mediumLandscapeDialog) {
      width = app.stageContentWidth * .65;
      height = width * (86 / 183);
      bgImage = 'infoframelandscape.png';
    }

    if (dlg.largeLandscapeDialog) {
      width = app.stageContentWidth * .8;
      height = width * (86 / 183);
      bgImage = 'infoframelandscape.png';
    }

    if (dlg.fullScreen) {
      width = app.stageContentWidth * .9;
      height = app.stageContentHeight * .9;
    }

    if (app.portraitDisplay) {
      width = app.stageContentWidth * .9;

      if (height < app.stageContentHeight * .4) {
        //height = app.stageContentHeight * .4;
      }

      bgImage = 'infoframelarge.png';
    }

    cornerImageSize = height * .25;
    if (cornerImageSize > app.screenWidth * .04) {
      cornerImageSize = app.screenWidth * .04;
    }

    if (app.portraitDisplay) {
      if (width <= app.stageContentWidth * .5) {
        width = app.stageContentWidth * .666;
      } else {
        width = app.stageContentWidth * .9;
      }

      if (height < app.stageContentHeight * .4) {
        height = app.stageContentHeight * .5;
      } else if (height < app.stageContentHeight * .7) {
        height = app.stageContentHeight * .7;
      } else {
        height = app.stageContentHeight * .9;
      }

      cornerImageSize *= 1.5;
    }

    double smallHeight = app.stageContentHeight * .4;
    double currentRatio = smallHeight / height;

    List<String> calculatorButtons = dlg.calculatorButtons;
    int calculatorRows = (calculatorButtons.length / 3.0).ceil();

    TextStyle headerTextStyle = args.forceTitleStyle ?? (app.portraitDisplay ? TextStyles.TEXT_LARGE : TextStyles.TEXT_MEDIUM);
    TextStyle textTextStyle = app.portraitDisplay ? TextStyles.TEXT_LARGE : TextStyles.TEXT_MEDIUM;

    if (dlg.smallLandscapeDialog || dlg.smallPortraitDialog || dlg.smallSquareDialog) {
      if (dlg.title.isNotEmpty) {
        if (dlg.title.length > 100) {
          headerTextStyle = args.forceTitleStyle ?? TextStyles.TEXT_SMALL.copyWith(fontSize: TextStyles.SMALL_FONT_SIZE);
        } else if (dlg.title.length > 50) {
          headerTextStyle = args.forceTitleStyle ?? TextStyles.TEXT_SMALL;
        }
      }

      if (dlg.text.isNotEmpty || dlg.smallPortraitDialog || dlg.smallSquareDialog) {
        if (dlg.text.length > 175) {
          textTextStyle = TextStyles.TEXT_SMALL;
        }
      }
    } else {
      if (dlg.title.length > 100) {
        headerTextStyle = args.forceTitleStyle ?? TextStyles.TEXT_SMALL.copyWith(fontSize: TextStyles.SMALL_FONT_SIZE);
      }
    }

    if (dlg.calculatorMode) {
      if (dlg.maxValue > 0 && calculatorButtons.contains(' ')) {
        int idx = calculatorButtons.indexOf(' ');
        calculatorButtons[idx] = '»';
      }
    }

    double titleHeight = height * .2;

    if (dlg.textEntryMode) {
      if (!dlg.smallLandscapeDialog) {
        titleHeight = height * .3;
      }
    }

    int buttonRows = (dlg.buttons.length / 6).ceil();
    double buttonAreaHeight = height * .15 * buttonRows;
    double buttonBottom = app.standardPadding + (app.standardPadding * 2 * currentRatio);
    double contentTop = app.portraitDisplay ? ((app.standardPadding * 2) + (height * .125)) : (app.standardPadding) + (height * .2) + app.standardPadding;
    double contentHeight = height - contentTop - buttonAreaHeight - buttonBottom - (app.standardPadding * 3);

    if (contentHeight < height * .18) {
      contentHeight = height * .18;
    }

    return Container(
      width: width,
      height: height,
      decoration: BoxDecoration(
        image: DecorationImage(image: AssetImage('assets/images/$bgImage'), fit: BoxFit.fill),
      ),
      child: dlg.customWidget != null
          ? Center(child: dlg.customWidget)
          : Container(
              width: width - (app.standardPadding * 2),
              height: height - (app.standardPadding * 2),
              margin: EdgeInsets.all(app.standardPadding),
              child: Stack(
                children: [
                  if (dlg.topLeftImage.isNotEmpty)
                    Positioned(
                      left: app.standardPadding * 3 * (dlg.fullSize ? 2 : 1),
                      top: app.standardPadding * 3 * (dlg.fullSize ? 2 : 1),
                      width: cornerImageSize,
                      height: cornerImageSize,
                      child: Container(
                        width: cornerImageSize,
                        height: cornerImageSize,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: args.imageBorderColor ?? Colors.transparent),
                        ),
                        child: Image.asset(dlg.topLeftImage, fit: BoxFit.fill),
                      ),
                    ),
                  if (dlg.topRightImage.isNotEmpty)
                    Positioned(
                      right: app.standardPadding * 3 * (dlg.fullSize ? 2 : 1),
                      top: app.standardPadding * 3 * (dlg.fullSize ? 2 : 1),
                      width: cornerImageSize,
                      height: cornerImageSize,
                      child: Container(
                        width: cornerImageSize,
                        height: cornerImageSize,
                        decoration: BoxDecoration(
                          border: Border.all(width: 1.0, color: args.imageBorderColor ?? Colors.transparent),
                        ),
                        child: Image.asset(dlg.topRightImage, fit: BoxFit.fill),
                      ),
                    ),
                  Positioned(
                    left: 0,
                    top: app.portraitDisplay ? app.standardPadding : app.standardPadding * 3,
                    width: width - (app.standardPadding * 2),
                    height: titleHeight,
                    child: SizedBox(
                      width: width - (app.standardPadding * 2),
                      height: titleHeight,
                      child: Center(
                        child: Text(dlg.title, textAlign: TextAlign.center, style: headerTextStyle),
                      ),
                    ),
                  ),
                  if (dlg.text.isNotEmpty)
                    Positioned(
                      left: app.standardPadding * 5,
                      top: contentTop,
                      width: width - (app.standardPadding * 12),
                      height: contentHeight,
                      child: Container(
                        width: width - (app.standardPadding * 12),
                        height: contentHeight,
                        alignment: dlg.contentAlignment ?? Alignment.center,
                        child: SingleChildScrollView(
                          child: Text(dlg.text, textAlign: dlg.contentTextAlign ?? TextAlign.center, style: dlg.forceTextStyle != null ? dlg.forceTextStyle : textTextStyle),
                        ),
                      ),
                    ),
                  if (dlg.textEntryMode)
                    Positioned(
                      left: app.standardPadding * 5,
                      top: (app.standardPadding * 3) + titleHeight + app.standardPadding,
                      width: width - (app.standardPadding * 12),
                      height: height * .3,
                      child: SizedBox(
                        width: width - (app.standardPadding * 12),
                        height: height * .3,
                        child: Center(
                          child: textField,
                        ),
                      ),
                    ),
                  if (dlg.calculatorMode)
                    Positioned(
                      left: app.standardPadding * 5,
                      top: (app.standardPadding * 3) + (height * .15) + app.standardPadding,
                      width: width - (app.standardPadding * 12),
                      height: height * .1,
                      child: Container(
                        width: width - (app.standardPadding * 12),
                        height: height * .08,
                        decoration: BoxDecoration(
                          color: Colors.white,
                        ),
                        child: Center(
                          child: Text(
                            textValue,
                            style: TextStyle(
                              color: Colors.black,
                              fontSize: TextStyles.LARGE_FONT_SIZE,
                            ),
                          ),
                        ),
                      ),
                    ),
                  if (dlg.calculatorMode)
                    Positioned(
                      right: app.standardPadding * 5,
                      top: (app.standardPadding * 3) + (height * .15) + app.standardPadding,
                      width: height * .1,
                      height: height * .1,
                      child: Container(
                        width: height * .1,
                        height: height * .1,
                        child: Center(
                          child: SizedBox(
                            width: height * .07,
                            height: height * .07,
                            child: Icon(Icons.clear, color: Colors.grey[850], size: TextStyles.XL_FONT_SIZE),
                          ),
                        ),
                      ),
                    ),
                  if (dlg.calculatorMode)
                    Positioned(
                      right: app.standardPadding * 5,
                      top: (app.standardPadding * 3) + (height * .15) + app.standardPadding,
                      width: height * .1,
                      height: height * .1,
                      child: MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            textValue = '';
                            setState(() {});
                          },
                          child: Container(
                            width: height * .1,
                            height: height * .1,
                            color: Colors.transparent,
                          ),
                        ),
                      ),
                    ),
                  if (dlg.calculatorMode)
                    Positioned(
                      left: app.standardPadding * 5,
                      top: (app.standardPadding * 3) + (height * .15) + app.standardPadding + (height * .1) + app.standardPadding,
                      width: width - (app.standardPadding * 12),
                      height: height * .45,
                      child: RawKeyboardListener(
                        focusNode: calcFocusNode,
                        autofocus: true,
                        onKey: (rke) {
                          if (rke is! RawKeyDownEvent) {
                            return;
                          }

                          final LogicalKeyboardKey key = rke.logicalKey;

                          // Main Enter and numpad Enter — must use same btn string as the DONE button ('DONE'),
                          // or callbacks that check `if (btn == 'DONE')` never run (keyboard looked like cancel).
                          if (key == LogicalKeyboardKey.enter || key == LogicalKeyboardKey.numpadEnter) {
                            onSubmit('DONE', dlg.calculatorMode ? textValue : dlg.textEntryValue);
                            return;
                          }

                          if (key == LogicalKeyboardKey.backspace) {
                            if (textValue.isNotEmpty) {
                              textValue = textValue.substring(0, textValue.length - 1);
                            }
                            setState(() {});
                            return;
                          }

                          String? digit = _digitCharFromLogicalKey(key);
                          if (digit == null) {
                            // Fallback: IME / odd layouts where label is a single digit
                            String k = key.keyLabel;
                            if (k.length == 1 && int.tryParse(k) != null) {
                              digit = k;
                            } else if (k == 'Done') {
                              onSubmit('DONE', dlg.calculatorMode ? textValue : dlg.textEntryValue);
                              return;
                            }
                          }

                          if (digit != null && textValue.length < dlg.maxLength) {
                            textValue += digit;
                          }

                          setState(() {});
                        },
                        child: Container(
                          width: width,
                          height: height * .45,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                            children: [
                              for (int r = 0; r < calculatorRows; r++)
                                Row(
                                  mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                                  children: [
                                    for (int c = 0; c < 3; c++)
                                      if (calculatorButtons[(r * 3) + c] != '_')
                                        MouseRegion(
                                          cursor: calculatorButtons[(r * 3) + c] != '_' && calculatorButtons[(r * 3) + c] != ' ' ? SystemMouseCursors.click : SystemMouseCursors.basic,
                                          onEnter: (event) {
                                            if (currentHoverOver != 'CBUTTON_' + calculatorButtons[(r * 3) + c]) {
                                              currentHoverOver = 'CBUTTON_' + calculatorButtons[(r * 3) + c];
                                              setState(() {});
                                            }
                                          },
                                          onExit: (event) {
                                            currentHoverOver = '';
                                            setState(() {});
                                          },
                                          child: GestureDetector(
                                            onTap: () {
                                              String btn = calculatorButtons[(r * 3) + c];

                                              if (btn != '_' && btn != ' ') {
                                                if (btn == '⌫') {
                                                  if (textValue.isNotEmpty) {
                                                    textValue = textValue.substring(0, textValue.length - 1);
                                                  }
                                                } else if (btn == '»') {
                                                  textValue = dlg.maxValue.toString();
                                                } else {
                                                  if (textValue.length < dlg.maxLength) {
                                                    textValue += btn;
                                                  }
                                                }

                                                setState(() {});
                                              }
                                            },
                                            child: Container(
                                              width: width * .12,
                                              height: width * .12,
                                              decoration: BoxDecoration(
                                                color: currentHoverOver == ('CBUTTON_' + calculatorButtons[(r * 3) + c]) && calculatorButtons[(r * 3) + c] != '_' && calculatorButtons[(r * 3) + c] != ' ' ? Color.fromARGB(255, 211, 7, 247) : Colors.purple,
                                                border: Border.all(width: 1.0, color: Colors.white),
                                              ),
                                              child: Center(
                                                child: Text(calculatorButtons[(r * 3) + c], style: TextStyles.DISPLAY_TEXT_LARGE),
                                              ),
                                            ),
                                          ),
                                        ),
                                  ],
                                ),
                            ],
                          ),
                        ),
                      ),
                    ),
                  Positioned(
                    left: app.standardPadding * 5,
                    bottom: buttonBottom,
                    width: width - (app.standardPadding * 12),
                    height: buttonAreaHeight,
                    child: Container(
                      //color: Colors.green,
                      child: Column(
                        children: [
                          for (int x = 0; x < ((dlg.buttons.length / 6).ceil()); x++)
                            Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                for (int z = (x * 6); z < ((x * 6) + 6) && z < dlg.buttons.length; z++)
                                  MouseRegion(
                                    cursor: dlg.buttons[z].contains('DISABLED') ? SystemMouseCursors.basic : SystemMouseCursors.click,
                                    onEnter: (event) {
                                      if (currentHoverOver != 'BUTTON_' + dlg.buttons[z]) {
                                        currentHoverOver = 'BUTTON_' + dlg.buttons[z];
                                        setState(() {});
                                      }
                                    },
                                    onExit: (event) {
                                      currentHoverOver = '';
                                      setState(() {});
                                    },
                                    child: GestureDetector(
                                      onTap: () {
                                        if (dlg.buttons[z].contains('DISABLED')) {
                                          return;
                                        }

                                        String btn = dlg.buttons[z].replaceAll('[RED]', '').replaceAll('[GREEN]', '');

                                        if (dlg.textEntryMode) {
                                          dlg.textEntryValue = textField.text.trim();
                                        }

                                        if (btn.toLowerCase() == 'cancel' || btn.toLowerCase() == 'close') {
                                          dlg.callbackFn(btn);
                                        } else if (btn.toLowerCase() == 'confirm' || btn.toLowerCase() == 'done' || btn.toLowerCase() == 'ok' || btn.toLowerCase() == 'enter') {
                                          onSubmit(btn, dlg.calculatorMode ? textValue : dlg.textEntryValue);
                                        } else if (btn.toLowerCase() == 'clear') {
                                          if (dlg.textEntryMode) {
                                            textField.reset();
                                            setState(() {});
                                          } else if (dlg.calculatorMode) {
                                            textValue = '';
                                            setState(() {});
                                          } else {
                                            dlg.callbackFn(btn);
                                          }
                                        } else {
                                          dlg.callbackFn(btn);
                                        }
                                      },
                                      child: Container(
                                        padding: app.portraitDisplay && dlg.buttons.length > 4 ? EdgeInsets.all(app.standardPadding * .25) : EdgeInsets.all(app.standardPadding * .5),
                                        margin: app.portraitDisplay && dlg.buttons.length > 4 ? EdgeInsets.all(app.standardPadding * .25) : EdgeInsets.all(app.standardPadding * .5),

                                        decoration: BoxDecoration(
                                          color: dlg.buttons[z].contains('DISABLED')
                                              ? Color.fromARGB(255, 146, 170, 190)
                                              : (currentHoverOver == ('BUTTON_' + dlg.buttons[z])
                                                  ? (dlg.buttons[z].contains('[RED]')
                                                      ? const Color.fromARGB(255, 179, 49, 40)
                                                      : (dlg.buttons[z].contains('[GREEN]') ? Constants.BUTTON_COLOR_LIGHT : Color.fromARGB(255, 2, 107, 192)))
                                                  : (dlg.buttons[z].contains('[RED]')
                                                      ? Colors.red
                                                      : (dlg.buttons[z].contains('[GREEN]') ? Constants.BUTTON_COLOR : Colors.blue))),
                                          border: Border.all(width: 1.0, color: Colors.white),
                                        ),
                                        child: Text(dlg.buttons[z].replaceAll('DISABLED', '').replaceAll('[RED]', '').replaceAll('[GREEN]', ''), style: app.portraitDisplay && dlg.buttons.length <= 4 ? TextStyles.TEXT_LARGE : TextStyles.TEXT_MEDIUM),
                                      ),
                                    ),
                                  ),
                              ],
                            ),
                        ],
                      ),
                    ),
                  )
                ],
              ),
            ),
    );
  }
}
