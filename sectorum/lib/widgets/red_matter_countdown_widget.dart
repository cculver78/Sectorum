import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';

class RedMatterCountdownWidget extends StatefulWidget {
  Planet planet = Planet();

  RedMatterCountdownWidget(this.planet);

  @override
  State<RedMatterCountdownWidget> createState() => _RedMatterCountdownWidgetState();
}

class _RedMatterCountdownWidgetState extends State<RedMatterCountdownWidget> {
  SectorumApp app = SectorumApp.instance;

  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      Future.delayed(Duration(milliseconds: 500), () {
        if (!mounted) {
          return;
        }

        updateTimer();
      });

      firstLoad = false;
    }
  }

  void updateTimer() {
    if (!mounted) {
      return;
    }

    setState(() {});

    Future.delayed(Duration(milliseconds: 500), () {
      if (!mounted) {
        return;
      }

      DateTime dt = widget.planet.redMatterDeviceExplodes;
      DateTime now = DateTime.now();

      int diffMs = dt.millisecondsSinceEpoch - now.millisecondsSinceEpoch;
      if (diffMs <= 0) {
        return;
      }

      updateTimer();
    });
  }

  @override
  Widget build(BuildContext context) {
    double widgetWidth = app.displayLeft;
    double widgetHeight = app.weaponsArrayHeight;

    DateTime dt = widget.planet.redMatterDeviceExplodes;
    DateTime now = DateTime.now();

    int diffMs = dt.millisecondsSinceEpoch - now.millisecondsSinceEpoch;
    if (diffMs <= 0) {
      return SizedBox();
    }

    DateTime diffDt = DateTime.fromMillisecondsSinceEpoch(diffMs);
    DateFormat df = DateFormat('mm:ss');

    return Positioned(
      left: 0,
      top: app.weaponsArrayTop,
      width: widgetWidth,
      height: widgetHeight,
      child: Container(
        width: widgetWidth,
        height: widgetHeight,
        clipBehavior: Clip.none,
        child: Center(
          child: Stack(
            clipBehavior: Clip.none,
            children: [
              Container(
                width: widgetWidth * .7,
                height: widgetHeight * .7,
                padding: EdgeInsets.all(app.standardPadding),
                decoration: BoxDecoration(
                  color: Colors.red,
                  border: Border.all(width: 1.0, color: Colors.white),
                ),
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Text('RED MATTER\nDEVICE COUNTDOWN!', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                    SizedBox(height: app.standardPadding * 2),
                    SizedBox(
                      width: widgetWidth * .3,
                      height: widgetWidth * .3,
                      child: Image.asset('assets/images/redmatterdevice.png', fit: BoxFit.fill),
                    ),
                    SizedBox(height: app.standardPadding),
                    Text(
                      df.format(diffDt),
                      textAlign: TextAlign.left,
                      style: TextStyle(
                        fontSize: TextStyles.XL_FONT_SIZE,
                        color: diffDt.millisecondsSinceEpoch < 15000 && (diffDt.millisecondsSinceEpoch / 1000).floor().isEven ? Colors.pink : Colors.white,
                        shadows: Decorations.TEXT_SHADOW_TIGHT_BLACK,
                        fontFamily: 'Digital-7',
                      ),
                    ),
                  ],
                ),
              ),
              Positioned(
                left: app.standardPadding * -1,
                top: app.standardPadding * -1,
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                ),
              ),
              Positioned(
                left: (widgetWidth * .7) + (app.standardPadding * 1) - (app.standardPadding * 3),
                top: app.standardPadding * -1,
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                ),
              ),
              Positioned(
                left: app.standardPadding * -1,
                bottom: app.standardPadding * -1,
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                ),
              ),
              Positioned(
                left: (widgetWidth * .7) + (app.standardPadding * 1) - (app.standardPadding * 3),
                bottom: app.standardPadding * -1,
                width: app.standardPadding * 3,
                height: app.standardPadding * 3,
                child: SizedBox(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Image.asset('assets/images/warningicon.png', fit: BoxFit.fill),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
