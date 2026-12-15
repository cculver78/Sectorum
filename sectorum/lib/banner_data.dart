import 'package:flutter/material.dart';

class BannerData {
  String message = '';
  String headerMsg = '';
  TextAlign textAlign = TextAlign.center;
  int duration = 2000;
  bool largeBanner = false;
  double fontSize = 36;
  Function? clickFn;
  Color glassColor = Colors.transparent;
  double glassOpacity = .87;
  Color backgroundColor = Colors.black;
  Color textColor = Colors.white;
  double bannerWidthPct = 1.0;
  bool clearable = true; // if true, can be dismissed with a click
}
