import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class ProbeLaunchSelectorWidget extends StatefulWidget {
  @override
  State<ProbeLaunchSelectorWidget> createState() => _ProbeLaunchSelectorWidgetState();
}

class _ProbeLaunchSelectorWidgetState extends State<ProbeLaunchSelectorWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  String probeSelection = '';
  int inventoryIDSelection = 0;
  int startSector = 0;

  Future launchProbe() async {
    if (probeSelection != '' && inventoryIDSelection > 0 && startSector > 0) {
      app.showSimpleDialog(
        'CONFIRM',
        'LAUNCH ' + StringUtil.formatVariableNameForDisplay(probeSelection).replaceAll('Item ', '').toUpperCase() + '\nINTO SECTOR #' + startSector.toString() + '?',
        ['YES', 'NO'],
        (btn) {
          if (btn == 'YES') {
            app.closeDialog(); // close dialog level 1, the probe menu dialog

            Future.delayed(Duration(milliseconds: 150), () {
              game.launchSubspaceProbe(inventoryIDSelection, startSector);
            });
          }
        },
        topLeftImage: 'assets/images/' + StringUtil.formatVariableNameForDisplay(probeSelection).toLowerCase().replaceAll('item', '').replaceAll(' ', '') + '.png',
        topRightImage: 'assets/images/' + StringUtil.formatVariableNameForDisplay(probeSelection).toLowerCase().replaceAll('item', '').replaceAll(' ', '') + '.png',
        useDialog2: true,
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    double bw = app.portraitDisplay ? app.standardButtonWidth * .675 : app.mfd2Width * .2;
    double bh = app.portraitDisplay ? bw * .45 : bw * .65;

    Player player = game.player;
    Ship ship = game.player.currentShip;
    //ShipClass shipClass = ship.shipClass;

    List<String> probes = ['itemSubspaceProbeMini', 'itemSubspaceProbeCarbon', 'itemSubspaceProbeNitro', 'itemSubspaceProbeBlade'];

    bool hasItem = ship.hasInventory('itemSubspaceProbeMini') || ship.hasInventory('itemSubspaceProbeCarbon') || ship.hasInventory('itemSubspaceProbeNitro') || ship.hasInventory('itemSubspaceProbeBlade');
    int usageTurns = game.galaxy.getIntProperty('turnsToLaunchSubspaceProbe');

    Map<String, String> probeDesc = {
      'itemSubspaceProbeMini': '5 Jumps Max\n',
      'itemSubspaceProbeCarbon': '5 New Sectors\n',
      'itemSubspaceProbeNitro': '10 New Sectors\nWormhole Capable',
      'itemSubspaceProbeBlade': '20 New Sectors\nWormhole Capable',
    };

    return Container(
      width: app.displayWidth * .8,
      height: app.stageContentHeight * .8,
      padding: EdgeInsets.fromLTRB(0, app.standardPadding * 5, 0, app.standardPadding * 5),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Text('LAUNCH SUBSPACE PROBE', style: TextStyles.DISPLAY_TEXT_LARGE),
          SizedBox(height: app.standardPadding),
          Container(
            alignment: Alignment.center,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                for (String probe in probes)
                  Opacity(
                    opacity: ship.getInventoryCount(probe) > 0 ? 1.0 : .2,
                    child: MouseRegion(
                      cursor: ship.getInventoryCount(probe) > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                      child: GestureDetector(
                        onTap: () {
                          if (ship.getInventoryCount(probe) > 0) {
                            int invID = ship.getInventoryItem(probe).inventoryID;

                            if (invID > 0) {
                              inventoryIDSelection = invID;
                              probeSelection = probe;

                              setState(() {});
                            }
                          }
                        },
                        child: Container(
                          padding: EdgeInsets.all(app.standardPadding * 2),
                          decoration: BoxDecoration(
                            border: Border.all(color: probe == probeSelection ? Colors.blue : Colors.transparent, width: 1.0),
                          ),
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              SizedBox(
                                width: app.displayWidth * .1,
                                height: app.displayWidth * .1,
                                child: Image.asset('assets/images/' + StringUtil.formatVariableNameForDisplay(probe).toLowerCase().replaceAll('item', '').replaceAll(' ', '') + '.png', fit: BoxFit.fill),
                              ),
                              SizedBox(height: app.standardPadding),
                              Text(StringUtil.formatVariableNameForDisplay(probe).replaceAll('Item Subspace Probe ', ''), style: TextStyles.DISPLAY_TEXT_SMALL),
                              SizedBox(height: app.standardPadding),
                              Text(probeDesc[probe]!, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                              SizedBox(height: app.standardPadding),
                              Text('(' + ship.getInventoryCount(probe).toString() + ')', style: TextStyles.DISPLAY_TEXT_SMALL),
                            ],
                          ),
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
          SizedBox(height: app.standardPadding),
          Text('LAUNCH SECTOR:', style: TextStyles.DISPLAY_TEXT_LARGE),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              for (Warp w in game.currentSector.warps)
                Container(
                  margin: EdgeInsets.only(right: app.standardPadding),
                  child: AppButtonWidget(
                    ' ' + w.sectorNumberTo.toString() + ' ' + (startSector == w.sectorNumberTo ? '🗸' : ''),
                    width: game.currentSector.warps.length > 5 ? app.narrowButtonWidth * .8 : app.narrowButtonWidth,
                    height: app.narrowButtonHeight,
                    forceBgColor: startSector == w.sectorNumberTo
                        ? Colors.blue
                        : !game.visitedSectorData.containsKey(w.sectorNumberTo)
                            ? Colors.red
                            : game.newMapSectors.contains(w.sectorNumberTo)
                                ? Colors.yellow
                                : null,
                    clickFn: () {
                      startSector = w.sectorNumberTo;
                      setState(() {});
                    },
                  ),
                ),
            ],
          ),
          Expanded(child: SizedBox(height: app.standardPadding)),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                'LAUNCH',
                width: bw,
                height: bh * .75,
                disabled: probeSelection.isEmpty || inventoryIDSelection == 0 || startSector == 0,
                disabledClickMsg: 'PICK A PROBE AND A START SECTOR',
                clickFn: () {
                  launchProbe();
                },
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CANCEL',
                width: bw,
                height: bh * .75,
                clickFn: () {
                  app.closeDialog();
                },
              ),
            ],
          ),
        ],
      ),
    );
  }
}
