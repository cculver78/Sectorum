import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ScrollableCenterContentWidget extends StatelessWidget {
  SectorumApp app = SectorumApp.instance;

  String title = '';
  String? content;
  Widget? widgetContent;

  double width = 0;
  double height = 0;

  double? scrollableHeight;
  double? contentPadding;
  TextAlign? contentTextAlign;
  TextStyle? contentTextStyle;

  String buttonText = 'CLOSE';

  Function clickFn;

  ScrollableCenterContentWidget(
    this.title,
    this.content,
    this.widgetContent,
    this.width,
    this.height,
    this.buttonText,
    this.clickFn, {
    this.scrollableHeight,
    this.contentTextAlign,
    this.contentTextStyle,
  });

  @override
  Widget build(BuildContext context) {
    double innerWidth = width - (app.standardPadding * 6);
    scrollableHeight = scrollableHeight ?? app.displayHeight * 5;
    contentPadding = contentPadding ?? app.standardPadding * 8;
    contentTextAlign = contentTextAlign ?? TextAlign.center;
    contentTextStyle = contentTextStyle ?? TextStyles.DISPLAY_TEXT_XSMALL;

    return Container(
      width: width,
      height: height,
      padding: EdgeInsets.all(app.standardPadding * 3),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Container(
            width: innerWidth,
            height: app.standardPadding * 5,
            alignment: Alignment.center,
            child: Text(title, style: TextStyles.DISPLAY_TEXT_LARGE),
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: innerWidth,
            height: height - (app.standardPadding * 20),
            padding: EdgeInsets.fromLTRB(contentPadding!, 0, contentPadding!, 0),
            child: SingleChildScrollView(
              child: Container(
                width: innerWidth,
                height: scrollableHeight,
                child: content != null ? Text(content!, textAlign: contentTextAlign, style: contentTextStyle) : widgetContent!,
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: innerWidth,
            height: app.standardPadding * 5,
            alignment: Alignment.center,
            child: AppButtonWidget(buttonText, width: app.standardPadding * 15, height: app.standardPadding * 4, clickFn: () {
              clickFn();
            }),
          ),
        ],
      ),
    );
  }
}
