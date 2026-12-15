import 'package:flutter/material.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';

class PortItemWidget extends StatefulWidget {
  late Port port;

  bool clickable;
  Function? clickFn;

  PortItemWidget(this.port, this.clickable, this.clickFn);

  @override
  State<PortItemWidget> createState() => _PortWidgetState();
}

class _PortWidgetState extends State<PortItemWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  @override
  Widget build(BuildContext context) {
    return MouseRegion(
      cursor: widget.clickable ? SystemMouseCursors.click : SystemMouseCursors.basic,
      child: GestureDetector(
        onTap: () {
          if (widget.clickFn != null) {
            widget.clickFn!();
          }
        },
        child: Container(
          width: app.standardPadding * 14.5,
          margin: EdgeInsets.only(right: app.standardPadding),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              SizedBox(
                width: app.standardPadding * 13,
                height: app.standardPadding * 13,
                child: Image.asset('assets/images/port.png', fit: BoxFit.fill),
              ),
              Text('Sector: ${widget.port.sectorNumber}', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              Text('Classification: ${widget.port.portClassification.trim()}', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              SizedBox(height: app.standardPadding * 4),
            ],
          ),
        ),
      ),
    );
  }
}
