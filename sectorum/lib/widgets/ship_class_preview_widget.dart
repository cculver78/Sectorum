import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ShipClassPreviewWidget extends StatelessWidget {
  SectorumApp app = SectorumApp.instance;

  late ShipClass shipClass;

  ShipClassPreviewWidget(this.shipClass);

  TableRow buildShipPreviewTableRow(String label1, String value1, String label2, String value2, [Color label1Color = Colors.white, Color value1Color = Colors.white, Color label2Color = Colors.white, Color value2Color = Colors.white]) {
    String boolStringToYesNo(String boolString) {
      return boolString == 'true' ? 'Yes' : 'No';
    }

    // Convert values if they are "true" or "false" strings, otherwise just use toString()
    String convertValue(dynamic value) {
      if (value is String && (value == 'true' || value == 'false')) {
        return boolStringToYesNo(value);
      } else {
        return value.toString();
      }
    }

    return TableRow(
      children: [
        Padding(
          padding: EdgeInsets.only(right: 8.0), // Add some padding between the label and value
          child: Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text(label1, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: label1Color, fontWeight: FontWeight.bold) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: label1Color, fontWeight: FontWeight.bold)),
              SizedBox(width: 4), // Adjust spacing between label and value as needed
              Text(convertValue(value1), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: value1Color) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: value1Color)),
            ],
          ),
        ),
        Padding(
          padding: EdgeInsets.only(right: 8.0), // Add some padding between the label and value
          child: Row(
            mainAxisAlignment: MainAxisAlignment.start,
            children: [
              Text(label2, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: label2Color, fontWeight: FontWeight.bold) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: label2Color, fontWeight: FontWeight.bold)),
              SizedBox(width: 4), // Adjust spacing between label and value as needed
              Text(convertValue(value2), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: value2Color) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: value2Color)),
            ],
          ),
        ),
      ],
    );
  }

  String formatNumber(int number) {
    final formatter = NumberFormat('#,###');
    return formatter.format(number);
  }

  Widget getDetailsWidget() {
    return Expanded(
      child: Container(
        // height: app.portraitDisplay ? app.stageContentWidth * .7 : app.displayHeight * .6, // REMOVED to allow dynamic sizing
        child: SingleChildScrollView(
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('SHIP COSTS:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontWeight: FontWeight.bold)),
              Table(
                defaultVerticalAlignment: TableCellVerticalAlignment.middle,
                children: [
                  buildShipPreviewTableRow('Ship Base Cost:', formatNumber(shipClass.shipBaseCost), '', ''),
                  buildShipPreviewTableRow('Ship Hull Cost:', formatNumber(shipClass.shipHullCost), 'Computer Cost:', formatNumber(shipClass.computerCost)),
                  buildShipPreviewTableRow('Main Drive Cost:', formatNumber(shipClass.mainDriveCost), 'Base Hold Cost:', formatNumber(shipClass.basicHoldCost)),
                  TableRow(children: [SizedBox(height: 8.0), SizedBox(height: 8.0)]), // Blank line
                  TableRow(
                    children: [
                      TableCell(
                        verticalAlignment: TableCellVerticalAlignment.middle,
                        child: Padding(
                          padding: EdgeInsets.symmetric(vertical: 4.0), // Adjust the padding as needed
                          child: Text('CAPABILITIES:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontWeight: FontWeight.bold)),
                        ),
                      ),
                      TableCell(child: SizedBox.shrink()), // Empty cell for the second column
                    ],
                  ),
                  buildShipPreviewTableRow('Initial Holds:', shipClass.minHolds.toString(), 'Maximum Holds:', shipClass.maxHolds.toString()),
                  buildShipPreviewTableRow('Max Fighters:', formatNumber(shipClass.maxFighters), 'Max Figs Per Attack:', formatNumber(shipClass.maxFightersPerAttack)),
                  buildShipPreviewTableRow('Offensive Odds:', shipClass.offensiveOdds.toString() + ':1', 'Defensive Odds:', shipClass.offensiveOdds.toString() + ':1'),
                  buildShipPreviewTableRow('Maximum Shields:', formatNumber(shipClass.maxShields), 'Photon Missiles:', shipClass.photonMissiles.toString()),
                  buildShipPreviewTableRow('Mine Max:', shipClass.maxMines.toString(), 'Beacon Max:', shipClass.maxMarkerBeacons.toString()),
                  buildShipPreviewTableRow('Long Range Scan:', shipClass.longRangeScan.toString(), 'Worm Drive:', shipClass.wormDrive.toString()),
                  buildShipPreviewTableRow('Planet Scanner:', shipClass.planetScanner.toString(), 'Transport Range:', shipClass.maxTransporterRange.toString()),
                  buildShipPreviewTableRow('Bloom Max:', shipClass.maxBloomMissiles.toString(), 'Escape Pod:', shipClass.defaultEscapePod.toString(), Colors.white, Colors.white, shipClass.defaultEscapePod ? Colors.white : Colors.orange, shipClass.defaultEscapePod ? Colors.white : Colors.orange),
                  buildShipPreviewTableRow('Stealth Capable:', shipClass.stealthCapable.toString(), 'Turns Per Warp:', shipClass.turnsPerWarp.toString()),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.displayHeight * 2.25,
      height: app.displayHeight * 2.50,
      padding: EdgeInsets.fromLTRB(app.standardPadding * 6, app.standardPadding * 4, app.standardPadding * 6, app.standardPadding * 4),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          SizedBox(height: app.standardPadding),
          Text(shipClass.name, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
          SizedBox(height: app.standardPadding * 1),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SizedBox(width: app.standardPadding * 2),
              if (app.landscapeDisplay) getDetailsWidget(),
              Container(
                width: app.portraitDisplay ? app.stageContentWidth * .2 : app.displayHeight * .6,
                height: app.portraitDisplay ? app.stageContentWidth * .2 : app.displayHeight * .6,
                decoration: BoxDecoration(
                  border: Border.all(width: 1.0, color: Colors.white),
                  image: DecorationImage(
                    image: AssetImage('assets/images/bluestarbackgroundsquare.png'),
                    fit: BoxFit.fill,
                  ),
                ),
                child: Center(
                  child: Container(
                    width: app.displayHeight * .6,
                    height: app.displayHeight * .6,
                    child: Image.asset(shipClass.getImage('', false), fit: BoxFit.fill),
                  ),
                ),
              ),
            ],
          ),
          if (app.portraitDisplay) getDetailsWidget(),
          SizedBox(height: app.standardPadding * 4),
          Expanded(
            child: Container(
              child: SingleChildScrollView(
                child: Text(Constants.SHIP_DESCRIPTIONS[shipClass.name] ?? 'No description available for ' + shipClass.name + '.', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              ),
            ),
          ),
          AppButtonWidget(
            'DONE',
            width: app.displayHeight * .2,
            clickFn: () {
              app.closeDialog();
            },
          ),
          SizedBox(height: app.standardPadding * 2),
        ],
      ),
    );
  }
}
