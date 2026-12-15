import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ConsoleWidget extends StatefulWidget {
  @override
  State<ConsoleWidget> createState() => _ConsoleWidgetState();
}

class _ConsoleWidgetState extends State<ConsoleWidget> {
  SectorumApp app = SectorumApp.instance;

  @override
  Widget build(BuildContext context) {
    return Stack(
      children: [
        Container(
          width: app.stageContentWidth,
          height: app.stageContentHeight,
          color: Colors.black,
          padding: EdgeInsets.all(app.standardPadding),
          child: SingleChildScrollView(
            child: Container(
              width: app.stageContentWidth,
              height: app.stageContentHeight * 20,
              child: Text(app.consoleLog, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
            ),
          ),
        ),
        Positioned(
          top: app.standardPadding,
          right: app.standardPadding * 12,
          child: AppButtonWidget(
            'HIDE CONSOLE',
            width: app.standardPadding * 15,
            height: app.standardPadding * 3,
            clickFn: () {
              app.showingConsole = false;
              app.notifier.rebuildAll();
            },
          ),
        ),
        Positioned(
          top: app.standardPadding,
          right: app.standardPadding,
          child: AppButtonWidget(
            'CLEAR LOG',
            width: app.standardPadding * 10,
            height: app.standardPadding * 3,
            clickFn: () {
              app.clearLog();
              setState(() {});
            },
          ),
        ),
      ],
    );
  }
}
