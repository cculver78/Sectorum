import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class RoadmapDisplayWidget extends StatefulWidget {
  @override
  State<RoadmapDisplayWidget> createState() => _RoadmapDisplayWidgetState();
}

class _RoadmapDisplayWidgetState extends State<RoadmapDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  List<String> votesCast = [];

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
      app.galaxyManager.getRoadmapVotes((result) {
        if (result != '0') {
          List<dynamic> list = jsonDecode(result);
          setState(() {
            for (var d in list) {
              votesCast.add(d.toString());
            }
          });
        }
      });
    }
  }

  Widget getVotingRow(String topic) {
    return Container(
      margin: EdgeInsets.fromLTRB(app.standardPadding * 10, app.standardPadding, app.standardPadding, app.standardPadding),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          MouseRegion(
            cursor: votesCast.contains(topic) ? SystemMouseCursors.basic : SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                if (votesCast.contains(topic)) {
                  return;
                }

                game.actionInProgress = true;

                Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                  app.galaxyManager.logRoadmapVote(topic, (result) {
                    game.actionInProgress = false;

                    if (result == '1') {
                      setState(() {
                         votesCast.add(topic);
                      });
                      app.showFlushbarMessage('VOTE RECORDED!');
                    } else if (result == 'ALREADY_VOTED') {
                      setState(() {
                         votesCast.add(topic);
                      });
                      app.showFlushbarMessage('ALREADY VOTED FOR THIS ITEM!');
                    }

                    app.clearBanner();
                  });
                });

                app.showBanner('LOGGING VOTE...');
              },
              child: Container(
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: Image.asset(votesCast.contains(topic) ? 'assets/images/fancycheckboxon.png' : 'assets/images/fancycheckboxoff.png', fit: BoxFit.fill),
              ),
            ),
          ),
          SizedBox(width: app.standardPadding * 2),
          Container(
            width: app.displayWidth * .7,
            child: Text(topic, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.displayWidth,
      height: app.display2Height,
      padding: EdgeInsets.all(app.displayWidth * .005),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('ROADMAP', style: TextStyles.STAGE_HEADER),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: app.displayWidth,
            height: app.display2Height * .8,
            child: SingleChildScrollView(
              child: Container(
                width: app.displayWidth,
                height: app.display2Height * 5,
                padding: EdgeInsets.fromLTRB(app.standardPadding * 5, app.standardPadding, app.standardPadding * 5, app.standardPadding),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('The Sectorum Roadmap will evolve over time. This page let\'s you see what we are working on, and also let\'s you vote for the items you want to see most! Make sure to get your voice heard!', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    SizedBox(height: app.standardPadding),
                    getVotingRow('More Aliens / Random Aliens'),
                    getVotingRow('NPC ports, like where Lenny the repo man sells things he repo\'d, etc (Lenny\'s Repo Depot)'),
                    getVotingRow('Radar jammer - prevent showing up on density scans, or spectro scans, or comm officer abilities'),
                    getVotingRow('Labs? We might want a research station at the stardock to help players that want to pursue an artifact career.'),
                    getVotingRow('Ways to speed up citadel construction'),
                    getVotingRow('Ships need their special abilities (Ex: Gravitron - tractor beam similar to citadel 6)'),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
