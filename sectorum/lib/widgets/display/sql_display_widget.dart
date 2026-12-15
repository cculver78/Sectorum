import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/achievement.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';

class SqlDisplayWidget extends StatefulWidget {
  @override
  State<SqlDisplayWidget> createState() => _SqlDisplayWidgetState();
}

class _SqlDisplayWidgetState extends State<SqlDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  bool runningSql = false;
  String sqlResult = '';

  final ScrollController controller = ScrollController();
  final ScrollController controller2 = ScrollController();

  TextFieldWidget tfw = TextFieldWidget(
    bgColor: Colors.transparent,
  );

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      tfw = TextFieldWidget(
        maxLines: 3,
        maxLength: 1000,
        bgColor: Colors.transparent,
        cursorColor: Colors.white,
        enterKeyAction: TextInputAction.newline,
        textStyle: TextStyle(
          color: Colors.white,
          fontFamily: 'SpaceMono',
          fontSize: TextStyles.SMALL_FONT_SIZE,
        ),
      );
      firstLoad = true;
    }
  }

  Future runSql() async {
    if (tfw.text.isNotEmpty) {
      runningSql = true;
      app.galaxyManager.runSQL(tfw.text.trim(), (result) {
        runningSql = false;

        if (result != '0') {
          sqlResult = result;
        } else {
          sqlResult = '';
          app.showFlushbarMessage('ERROR RUNNING SQL');
        }

        setState(() {});
      });

      setState(() {});
    } else {
      app.showFlushbarMessage('ENTER SQL');
    }
  }

  String getResultString() {
    String results = '';

    int rowIdxWidth = 7;
    int colMinWidth = 20;

    Map<String, int> widthByCol = {};

    if (sqlResult != '' && sqlResult != '0') {
      var list = jsonDecode(sqlResult);

      if (list != null && list.isNotEmpty) {
        List<String> headers = [];

        for (var row in list) {
          for (var key in row.keys) {
            headers.add(key);
            widthByCol[key] = key.length;

            if (key.length < colMinWidth) {
              widthByCol[key] = colMinWidth;
            }
          }

          break;
        }

        results += '#             '.substring(0, rowIdxWidth); // the idx col

        for (String str in headers) {
          results += (str.toUpperCase() + '                             ').substring(0, widthByCol[str]!) + ' ';
        }

        results += '\n';

        int idx = 1;

        for (var row in list) {
          results += (idx.toString() + '.            ').substring(0, rowIdxWidth);

          for (var key in row.keys) {
            if (row[key].toString().isNotEmpty) {
              results += (row[key].toString() + '                                ').substring(0, widthByCol[key]!) + ' ';
            } else {
              results += '                                              '.substring(0, widthByCol[key]!) + ' ';
            }
          }

          results += '\n';

          if (idx % 10 == 0) {
            results += '\n';
          }

          idx++;
        }
      }
    }

    return results;
  }

  @override
  Widget build(BuildContext context) {
    double headerWidth = app.displayWidth * .9;
    double headerHeight = app.display2Height * .05;

    double mainWidth = app.displayWidth * .9;
    double mainHeight = app.display2Height - headerHeight - app.display2Height * .2;

    return Container(
      width: app.displayWidth,
      height: app.display2Height,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Stack(
        children: [
          Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Text('SQL QUERY TOOL', style: TextStyles.STAGE_HEADER),
                ],
              ),
              Container(
                width: app.screenWidth,
                height: 1,
                color: Colors.white54,
                margin: EdgeInsets.all(2),
              ),
              Container(
                width: app.screenWidth,
                height: app.standardPadding * 10,
                padding: EdgeInsets.all(2),
                margin: EdgeInsets.all(2),
                color: Colors.black87,
                alignment: Alignment.topCenter,
                child: tfw,
              ),
              Container(
                width: app.screenWidth,
                height: 1,
                color: Colors.white54,
                margin: EdgeInsets.all(2),
              ),
              SizedBox(height: app.standardPadding),
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  AppButtonWidget(
                    'RUN SQL',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    clickFn: runSql,
                  ),
                  SizedBox(width: app.standardPadding),
                  AppButtonWidget(
                    'CLEAR SQL',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    clickFn: () {
                      tfw.reset();
                    },
                  ),
                ],
              ),
              SizedBox(height: app.standardPadding),
              Container(
                width: app.screenWidth,
                height: 1,
                color: Colors.white54,
                margin: EdgeInsets.all(2),
              ),
              SizedBox(height: 2),
              Container(
                width: app.screenWidth,
                height: app.screenHeight * .43,
                padding: EdgeInsets.all(2),
                //margin: EdgeInsets.all(2),
                color: Colors.black87,
                alignment: Alignment.topCenter,
                child: Scrollbar(
                  controller: controller2,
                  child: SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    controller: controller2,
                    child: SingleChildScrollView(
                      controller: controller,
                      child: Container(
                        width: app.screenWidth * 10,
                        height: app.screenHeight * 50,
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: runningSql
                              ? [
                                  Text(
                                    'RUNNING SQL...',
                                    style: TextStyle(
                                      color: Colors.white,
                                      fontFamily: 'SpaceMono',
                                      fontSize: TextStyles.XS_FONT_SIZE,
                                    ),
                                  ),
                                ]
                              : sqlResult.isEmpty || sqlResult == '[]'
                                  ? [
                                      Text(
                                        'NO RESULTS',
                                        style: TextStyle(
                                          color: Colors.white,
                                          fontFamily: 'SpaceMono',
                                          fontSize: TextStyles.XS_FONT_SIZE,
                                        ),
                                      ),
                                    ]
                                  : [
                                      Text(
                                        getResultString(),
                                        softWrap: false,
                                        style: TextStyle(
                                          color: Colors.white,
                                          fontFamily: 'SpaceMono',
                                          fontSize: TextStyles.XS_FONT_SIZE,
                                        ),
                                      ),
                                    ],
                        ),
                      ),
                    ),
                  ),
                ),
              ),
              Container(
                width: app.screenWidth,
                height: 1,
                color: Colors.white54,
              ),
            ],
          ),
        ],
      ),
    );
  }
}
