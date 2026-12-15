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
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class NewsDisplayWidget extends StatefulWidget {
  @override
  State<NewsDisplayWidget> createState() => _NewsDisplayWidgetState();
}

class _NewsDisplayWidgetState extends State<NewsDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
    }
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
              Text('NEWS', style: TextStyles.STAGE_HEADER),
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
              ),
            ),
          ),
        ],
      ),
    );
  }
}
