import 'package:flame/game.dart';
import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/game_stats.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:flutter_html/flutter_html.dart';
import 'dart:async';
import 'package:flutter_widget_from_html_core/flutter_widget_from_html_core.dart';
import 'package:fwfh_webview/fwfh_webview.dart';

class DatabaseDisplayWidget extends StatefulWidget {
  DatabaseDisplayWidget({Key? key}) : super(key: key);

  @override
  _DatabaseDisplayWidgetState createState() => _DatabaseDisplayWidgetState();
}

class _DatabaseDisplayWidgetState extends State<DatabaseDisplayWidget> {
  SectorumApp app = SectorumApp.instance;

  @override
  void initState() {
    super.initState();
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.displayWidth,
      height: app.display2Height,
      child: HtmlWidget(
        '<iframe src="' + SectorumApp.GAMEMANUAL_URL + '"></iframe>',
        factoryBuilder: () => WeirdWebWidgetFactory(),
        customStylesBuilder: (element) {
          Map<String, String> styles = {};

          styles['height'] = app.display2Height.toString() + 'px';

          return styles;
        },
      ),
    );
  }
}

class WeirdWebWidgetFactory extends WidgetFactory with WebViewFactory {}
