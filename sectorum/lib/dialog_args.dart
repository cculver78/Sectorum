import 'package:flutter/material.dart';

class DialogArgs {
  bool smallSquareDialog = false;
  bool mediumSquareDialog = false;
  bool largeSquareDialog = false;

  bool smallPortraitDialog = false;
  bool mediumPortraitDialog = false;
  bool largePortraitDialog = false;

  bool smallLandscapeDialog = false;
  bool mediumLandscapeDialog = false;
  bool largeLandscapeDialog = false;

  bool fullScreen = false;

  bool fullSize = false;

  double customWidth = 0;
  double customHeight = 0;

  String title = '';
  String text = '';
  String textEntryValue = '';
  bool numbersOnly = false;
  bool centerText = false;
  TextStyle? forceTitleStyle;
  TextStyle? forceTextStyle;
  Alignment? contentAlignment;
  TextAlign? contentTextAlign;

  bool textEntryMode = false;
  bool singleLineTextEntryMode = false;
  bool multilineTextEntryMode = false;
  bool textEntryRequired = false;
  bool textEntryPasswordMode = false;
  int maxLength = 100;
  int maxValue = 0;
  int minValue = -9999999;
  bool calculatorMode = false;
  List<String> calculatorButtons = '1,2,3,4,5,6,7,8,9, ,0,⌫'.split(',');

  String topRightImage = '';
  String topLeftImage = '';
  Color? imageBorderColor;

  bool allowCancelWithEscape = false;

  Widget? customWidget;

  List<String> buttons = [];
  Function(String) callbackFn = (_) {};
}
