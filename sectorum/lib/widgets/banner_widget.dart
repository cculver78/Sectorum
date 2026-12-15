import 'package:flutter/material.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';

class BannerWidget extends StatelessWidget {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  late BannerData bannerData;

  BannerWidget(this.bannerData) {
    if (bannerData.duration > 0) {
      Future.delayed(Duration(milliseconds: bannerData.duration), () {
        app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    double bannerHeight = app.screenHeight * (bannerData.largeBanner ? .4 : .2);
    return Positioned(
      left: 0,
      top: (app.screenHeight * .5) - (bannerHeight * .5),
      width: app.screenWidth,
      height: bannerHeight,
      child: Container(
        decoration: BoxDecoration(
          color: bannerData.backgroundColor,
          border: Border(
            top: BorderSide(color: Colors.white, width: 1.0),
            bottom: BorderSide(color: Colors.white, width: 1.0),
          ),
        ),
        padding: EdgeInsets.all(app.standardPadding),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
          children: [
            if (bannerData.headerMsg.isNotEmpty)
              Text(
                bannerData.headerMsg,
                style: TextStyle(
                  fontSize: app.portraitDisplay ? 28 : 36,
                  color: bannerData.textColor,
                ),
              ),
            if (bannerData.message.isNotEmpty)
              Text(
                bannerData.message,
                style: TextStyle(
                  fontSize: app.portraitDisplay ? 28 : 36,
                  color: bannerData.textColor,
                ),
              ),
          ],
        ),
      ),
    );
  }
}
