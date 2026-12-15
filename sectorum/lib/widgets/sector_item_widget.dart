import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';

class SectorItemWidget extends StatefulWidget {
  late SectorItem si;

  bool clickable = false;
  Function? clickFn;

  SectorItemWidget(this.si, this.clickable, this.clickFn);

  @override
  State<SectorItemWidget> createState() => _SectorItemWidgetState();
}

class _SectorItemWidgetState extends State<SectorItemWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool get isCorporate => widget.si.itemData.contains('corporate');

  String get ownerLabel {
    if (isCorporate) {
      return widget.si.owningCorporationName.isNotEmpty ? widget.si.owningCorporationName.toUpperCase() : 'CORPORATE';
    }
    return widget.si.owningPlayerName.toUpperCase();
  }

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
          //color: Colors.blue,
          margin: EdgeInsets.only(right: app.standardPadding),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              SizedBox(
                width: app.standardPadding * 13,
                height: app.standardPadding * 13,
                child: Image.asset(
                    widget.si.itemKey == 'fighters'
                        ? 'assets/images/fighters.png'
                        : widget.si.itemKey == 'itemSentryMine'
                            ? 'assets/images/sentrymine.png'
                            : 'assets/images/trackingmine.png',
                    fit: BoxFit.fill),
              ),
              Text('SECTOR #' + widget.si.sectorNumber.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              Text('(' + widget.si.itemData.toUpperCase().replaceAll('PERSONAL|', '') + ')',
                  style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(
                    fontSize: app.portraitDisplay ? TextStyles.MEDIUM_FONT_SIZE : TextStyles.SMALL_FONT_SIZE,
                    color: widget.si.itemData.toUpperCase().contains("OFFENSIVE")
                        ? Colors.red
                        : widget.si.itemData.toUpperCase().contains("DEFENSIVE")
                            ? Colors.blue
                            : widget.si.itemData.toUpperCase().contains("TOLL")
                                ? Colors.green
                                : Colors.grey, // Default color
                  )),
              Text('($ownerLabel)', textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.grey) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.grey)),
              Text('COUNT: ${widget.si.itemCount}', style: (app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL).copyWith(color: Colors.orangeAccent)),
              SizedBox(height: app.standardPadding * 4),
            ],
          ),
        ),
      ),
    );
  }
}
