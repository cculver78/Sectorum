import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/galaxy_log.dart';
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
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';

class LogbookDisplayWidget extends StatefulWidget {
  @override
  State<LogbookDisplayWidget> createState() => _LogbookDisplayWidgetState();
}

class _LogbookDisplayWidgetState extends State<LogbookDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;
  DateTime? selectedSearchDate;
  int selectedDay = 1;
  String displayType = "AllLogs";

  bool loadingLogs = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (game.gameLogMessages == null || game.gameLogMessages!.isEmpty) {
        DateFormat df = DateFormat('yyyy-MM-dd HH:mm:ss');
        DateTime now = DateTime.now();
        now = now.subtract(Duration(days: 1));
        String defaultSearchDate = df.format(now);

        searchGalaxyLog(defaultSearchDate, "AllLogs"); // Default to all logs for the last 1 day
      }

      firstLoad = false;
    }
  }

  bool isDifferentDate(GalaxyLog currentLog, GalaxyLog previousLog) {
    return currentLog.logDate.day != previousLog.logDate.day || currentLog.logDate.month != previousLog.logDate.month || currentLog.logDate.year != previousLog.logDate.year;
  }

  Future searchGalaxyLog(String dateString, String displayType) async {
    loadingLogs = true;

    app.galaxyManager.searchGalaxyLog(game.activeGalaxyID, dateString, displayType, (result) {
      if (result != '0') {
        loadingLogs = false;
        parseGalaxyLogResult(result);
        setState(() {});
      }
    });

    setState(() {});
  }

  void parseGalaxyLogResult(result) {
    List<String> excludedMessages = [
      ' arrives... in style.',
      ' has joined the',
      ' cruises in, starship engines',
      ' has entered the galaxy',
      ' emerges from hyperspace',
      ' arrives, cloaked',
      ' appears, altering',
      ' drifts in, riding',
      ' warps into the fray',
      ' materializes from the quantum',
      ' drops out of warp',
      ' slips through a rift',
      ' descends like a comet',
      ' boots up their warp drive',
      ' floats in, surrounded',
      ' teleports into the system',
      ' glides in on a wave',
      ' has arrived, and the stars',
      ' streaks across the cosmic',
      ' rises from the stellar',
      ' makes a textbook'
    ];

    List<dynamic> list = jsonDecode(result);

    game.gameLogMessages = [];

    for (var d in list) {
      GalaxyLog glog = GalaxyLog.fromJson(d);

      bool skip = false;

      for (String str in excludedMessages) {
        if (glog.message.contains(str)) {
          skip = true;
          break;
        }
      }

      if (game.gameLogMessages!.where((lg) => lg.galaxyLogID == glog.galaxyLogID).isNotEmpty) {
        skip = true;
      }

      if (!skip) {
        game.gameLogMessages!.add(glog);
      }
    }

    game.gameLogMessages!.sort((a, b) => b.logDate.compareTo(a.logDate));
  }

  @override
  Widget build(BuildContext context) {
    DateFormat df = DateFormat('yyyy-MM-dd HH:mm:ss');
    DateTime now = DateTime.now();
    now = now.subtract(Duration(days: 1));
    String defaultSearchDate = df.format(now);

    DateFormat shortDf = DateFormat('MM/dd/yyyy h:mm:ss a');

    if (game.gameLogMessages != null && game.gameLogMessages!.isNotEmpty) {
      game.lastGameLogMessageSeen = game.gameLogMessages!.first.galaxyLogID;
    }

    return Container(
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Expanded(
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    MouseRegion(
                      cursor: SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          setState(() {
                            displayType = "MyLogs";
                            now = now.subtract(Duration(days: selectedDay));
                            String searchDate = df.format(now);
                            searchGalaxyLog(searchDate, displayType);
                          });
                        },
                        child: Text(
                          'MY LOGS',
                          style: TextStyle(
                            fontWeight: displayType == "MyLogs" ? FontWeight.bold : FontWeight.normal,
                            decoration: displayType == "MyLogs" ? TextDecoration.underline : TextDecoration.none,
                            color: Colors.white,
                          ),
                        ),
                      ),
                    ),
                    Text(' / ', style: TextStyle(color: Colors.white)),
                    MouseRegion(
                      cursor: SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          setState(() {
                            displayType = "AllLogs";
                            now = now.subtract(Duration(days: selectedDay));
                            String searchDate = df.format(now);
                            searchGalaxyLog(searchDate, displayType);
                          });
                        },
                        child: Text(
                          'ALL LOGS',
                          style: TextStyle(
                            fontWeight: displayType == "AllLogs" ? FontWeight.bold : FontWeight.normal,
                            decoration: displayType == "AllLogs" ? TextDecoration.underline : TextDecoration.none,
                            color: Colors.white,
                          ),
                        ),
                      ),
                    ),
                    Text('     DAYS: ', style: TextStyle(color: Colors.white)),
                    for (int day in [1, 3, 7])
                      MouseRegion(
                        cursor: SystemMouseCursors.click,
                        child: GestureDetector(
                          onTap: () {
                            setState(() {
                              selectedDay = day;
                              now = now.subtract(Duration(days: selectedDay));
                              String searchDate = df.format(now);
                              searchGalaxyLog(searchDate, displayType);
                            });
                          },
                          child: Text(
                            '$day ',
                            style: TextStyle(
                              fontWeight: selectedDay == day ? FontWeight.bold : FontWeight.normal,
                              decoration: selectedDay == day ? TextDecoration.underline : TextDecoration.none,
                              color: Colors.white,
                            ),
                          ),
                        ),
                      ),
                  ],
                ),
              ),
              Align(
                alignment: Alignment.center,
                child: Text('LOGBOOK', style: TextStyles.STAGE_HEADER),
              ),
              Expanded(
                child: Align(
                  alignment: Alignment.centerRight,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        now = now.subtract(Duration(days: selectedDay));
                        String searchDate = df.format(now);
                        searchGalaxyLog(searchDate, displayType);
                      },
                      child: Icon(Icons.refresh, size: app.portraitDisplay ? TextStyles.XXL_FONT_SIZE : TextStyles.LARGE_FONT_SIZE, color: Colors.white),
                    ),
                  ),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: loadingLogs
                ? Text('LOADING...', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM)
                : (game.gameLogMessages != null && game.gameLogMessages!.isNotEmpty)
                    ? ListView.builder(
                        itemCount: game.gameLogMessages!.length,
                        itemBuilder: (context, index) {
                          GalaxyLog log = game.gameLogMessages![index];
                          return Padding(
                            padding: EdgeInsets.all(app.standardPadding * .5),
                            child: Text(
                              shortDf.format(log.logDate.toLocal()) + ': ' + log.message.replaceAll('__QT__', '\"'),
                              style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE, fontWeight: FontWeight.bold, color: (index + 1).isOdd ? Colors.blue : Colors.red),
                            ),
                          );
                        },
                      )
                    : Center(child: Text('NO MESSAGES FOUND.', style: TextStyles.TEXT_SMALL)),
          ),
        ],
      ),
    );
  }
}
