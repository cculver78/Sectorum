import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ErrorLogWidget extends StatefulWidget {
  @override
  State<ErrorLogWidget> createState() => _ErrorLogWidgetState();
}

class _ErrorLogWidgetState extends State<ErrorLogWidget> {
  SectorumApp app = SectorumApp.instance;

  bool firstLoad = true;

  @override
  void didChangeDependencies() async {
    super.didChangeDependencies();

    if (firstLoad) {
      if (app.errorLog.isEmpty) {
        loadErrorLog();
      }

      firstLoad = false;
    }
  }

  Future loadErrorLog() async {
    DateTime dt = DateTime.now();
    dt = dt.add(Duration(hours: 24));
    String endDate = dt.month.toString() + '.' + dt.day.toString() + '.' + dt.year.toString();

    dt = dt.subtract(Duration(hours: 48));
    String startDate = dt.month.toString() + '.' + dt.day.toString() + '.' + dt.year.toString();

    app.galaxyManager.getErrorLog(startDate, endDate, (result) {
      app.errorLog = result;

      setState(() {});
    });
  }

  String getErrorLogString() {
    String str = '';

    if (app.errorLog.isNotEmpty) {
      if (app.errorLog != '0') {
        var list = jsonDecode(app.errorLog);

        List<String> logs = [];

        for (dynamic d in list) {
          String log = JsonUtil.getStringValue('ErrorDate', d);
          log += ':\n';
          log += 'GalaxyID: ' + JsonUtil.getIntValue('GalaxyID', d).toString() + '\n';
          log += 'UserID: ' + JsonUtil.getIntValue('UserID', d).toString() + '\n';
          log += 'PlayerID: ' + JsonUtil.getIntValue('PlayerID', d).toString() + '\n';
          log += 'URL: ' + JsonUtil.getStringValue('URL', d) + '\n';
          log += 'Error Message: ' + JsonUtil.getStringValue('ErrorMessage', d) + '\n';
          log += 'Stack Trace: ' + JsonUtil.getStringValue('StackTrace', d) + '\n';

          logs.add(log);
        }

        str = logs.join('\n\n');
      } else {
        str = '0';
      }
    }

    return str;
  }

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
              child: Text(app.errorLog.isEmpty ? 'LOADING...' : getErrorLogString(), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL),
            ),
          ),
        ),
        Positioned(
          top: app.standardPadding,
          right: app.standardPadding,
          child: AppButtonWidget(
            'HIDE LOG',
            width: app.standardPadding * 15,
            height: app.standardPadding * 3,
            clickFn: () {
              app.showingErrorLog = false;
              app.notifier.rebuildAll();
            },
          ),
        ),
        Positioned(
          top: app.standardPadding,
          right: app.standardPadding * 17,
          child: AppButtonWidget(
            'REFRESH LOG',
            width: app.standardPadding * 15,
            height: app.standardPadding * 3,
            clickFn: () {
              app.errorLog = '';
              loadErrorLog();
              setState(() {});
            },
          ),
        ),
      ],
    );
  }
}
