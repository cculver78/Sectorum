import 'dart:async';
import 'dart:convert';
import 'dart:math';
import 'package:flame/extensions.dart';
import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/corporation.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/models/tavern_wall_message.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/bounty_list_widget.dart';
import 'package:sectorum/widgets/compose_email_widget.dart';
import 'package:sectorum/widgets/post_bounty_widget.dart';
import 'package:sectorum/widgets/port_info_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';
import 'package:sectorum/widgets/ship_tile_widget.dart';
import 'package:sectorum/widgets/transact_item_with_count_widget.dart';

bool canUseWholePortDockTarget(Ship ship, Port port, int turnsLeft, int turnsToPort) {
  bool portCanAcceptShip = port.currentShipID == 0 ||
      port.portType == Constants.PORT_TYPE_STARDOCK ||
      port.portType == Constants.PORT_TYPE_CLASS_0 ||
      port.portType == Constants.PORT_TYPE_REPO_DEPOT ||
      port.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE;

  return ship.currentPortID == 0 &&
      turnsLeft >= turnsToPort &&
      portCanAcceptShip &&
      !ship.disabled &&
      !ship.isBeingTowed &&
      ship.currentPlanetID == 0 &&
      port.portBuildDaysRemaining == 0 &&
      !ship.cloaked;
}

String getPortGoodsCapacityStatus(
  int amountOnPort,
  int maxGoods,
  bool portIsBuyingGood,
  bool portIsSellingGood,
) {
  if (portIsSellingGood && amountOnPort <= 0) {
    return 'EMPTY';
  }
  if (portIsBuyingGood && maxGoods > 0 && amountOnPort >= maxGoods) {
    return 'FULL';
  }
  return '';
}

class WholePortDockTarget extends StatelessWidget {
  final VoidCallback onDock;

  const WholePortDockTarget({required this.onDock, super.key});

  @override
  Widget build(BuildContext context) {
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: onDock,
      ),
    );
  }
}

class PortDisplayWidget extends StatefulWidget {
  @override
  State<PortDisplayWidget> createState() => _PortDisplayWidgetState();
}

class _PortDisplayWidgetState extends State<PortDisplayWidget> {
  static const int maxPortNameLength = 24;

  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  Port port = Port();

  double offerQuantity = 0.0;
  double offerPercentage = 100.0;
  bool offerInProgress = false;
  Timer? _tradeQuoteTimer;
  int _quotedQuantity = 0;
  int _quotedTotal = 0;
  int _quotedAverage = 0;
  String _quoteVersion = '';
  String _quoteUnavailableMessage = '';
  bool _quoteLoading = false;
  int _quoteRequestSequence = 0;

  Map<String, String> stardockMenuTitles = {
    'dockedships': 'DOCKED SHIPS',
    'casino': 'The Hard Luck\nCasino',
    'bank': 'Beetleguse\nSavings',
    'hardwareemporium': 'Circuit\nEmporium',
    'policestation': 'Imperial\nPolice HQ',
    'shipyards': 'Imperial\nShipyards',
    'shipyardsequipment': 'Buy Fighters/Shields/Holds',
    'shipyardsships': 'Buy/Sell Ships',
    'tavern': 'The Rebel\nAndroid',
    'buyinggoods': 'Buy Equipment',
    'sellinggoods': 'Sell Equipment',
  };

  bool firstLoad = true;

  @override
  void dispose() {
    _tradeQuoteTimer?.cancel();
    super.dispose();
  }

  void _clearDisplayedTradeQuote() {
    _quotedQuantity = 0;
    _quotedTotal = 0;
    _quotedAverage = 0;
    _quoteVersion = '';
    _quoteUnavailableMessage = '';
  }

  void _scheduleTradeQuote(String goodsType, int quantity, bool buyingFromPort, bool usesMarginalPricing) {
    _tradeQuoteTimer?.cancel();
    _quoteRequestSequence++;
    int requestSequence = _quoteRequestSequence;
    _clearDisplayedTradeQuote();

    if (!usesMarginalPricing || quantity < 1) {
      _quoteLoading = false;
      return;
    }

    _quoteLoading = true;
    _tradeQuoteTimer = Timer(const Duration(milliseconds: 250), () {
      app.galaxyManager.getPortTradeQuote(
        game.activeGalaxyID,
        game.player.currentShipID,
        game.currentSector.portID,
        game.currentSectorNumber,
        goodsType,
        quantity,
        buyingFromPort,
        (quoteResult) {
          if (!mounted || requestSequence != _quoteRequestSequence) {
            return;
          }

          List<String> quote = quoteResult.split('|');
          bool full = quoteResult.startsWith(ProtocolCodes.FULL_QUOTE);
          bool reduced = quoteResult.startsWith(ProtocolCodes.REDUCED_QUOTE);
          setState(() {
            _quoteLoading = false;
            if (!full && !reduced) {
              _clearDisplayedTradeQuote();
              _quoteUnavailableMessage = 'CURRENT PRICE IS TEMPORARILY UNAVAILABLE';
              return;
            }

            int quotedMaximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
            _quotedQuantity = quotedMaximum;
            _quotedTotal = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
            _quotedAverage = quote.length > 4 ? int.tryParse(quote[4]) ?? 0 : 0;
            _quoteVersion = quote.length > (reduced ? 8 : 7) ? quote[reduced ? 8 : 7] : '';
            if (reduced && quotedMaximum == 0) {
              String reason = quote.length > 5 ? quote[5] : '';
              _quoteUnavailableMessage = reason == 'SHIP_CREDIT_LIMIT'
                  ? 'NOT ENOUGH CREDITS TO BUY 1 UNIT'
                  : reason == 'PORT_INVENTORY_LIMIT'
                      ? 'PORT HAS NO INVENTORY AVAILABLE'
                      : reason == 'SHIP_CARGO_SPACE_LIMIT'
                          ? 'SHIP HAS NO EMPTY CARGO HOLDS'
                          : reason == 'PORT_CAPACITY_LIMIT'
                              ? 'PORT HAS NO OPEN CARGO HOLDS'
                              : 'NO QUANTITY IS CURRENTLY AVAILABLE';
            }
            if (reduced && quotedMaximum > 0 && quotedMaximum < offerQuantity) {
              offerQuantity = quotedMaximum.toDouble();
            }
          });
        },
      );
    });
  }

  bool get canRenameCurrentPort =>
      game.displaySubMode == '' &&
      game.currentSector.hasPort &&
      game.currentSector.port != null &&
      port.portID == game.currentSector.port!.portID &&
      port.portType == Constants.PORT_TYPE_STANDARD &&
      port.owningPlayerID == game.activePlayerID;

  bool isValidPortName(String name) {
    return name.isNotEmpty && name.length <= maxPortNameLength && RegExp(r'^[a-zA-Z0-9 \-#_]+$').hasMatch(name);
  }

  void showRenamePortDialog() {
    app.showTextEntryDialog('RENAME PORT:', port.portName, true, (btn, val) {
      if (btn != 'DONE') {
        return;
      }

      val = val.trim();

      if (val.isEmpty) {
        app.showFlushbarMessage('PORT NAME CANNOT BE BLANK.');
        return;
      }

      if (val.length > maxPortNameLength) {
        app.showFlushbarMessage('PORT NAME MUST BE ' + maxPortNameLength.toString() + ' CHARACTERS OR LESS.');
        return;
      }

      if (!isValidPortName(val)) {
        app.showFlushbarMessage('INVALID CHARACTERS IN PORT NAME.');
        return;
      }

      if (val == port.portName) {
        return;
      }

      game.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.renamePort(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, port.portID, val, (result) async {
          game.actionInProgress = false;

          if (result == 'NAMEALREADYEXISTS') {
            app.showFlushbarMessage('PORT NAME ALREADY EXISTS. CHOOSE ANOTHER NAME.');
          } else if (result == ProtocolCodes.SUCCESS) {
            game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);

            if (game.currentSector.hasPort && game.currentSector.port != null && game.currentSector.port!.portID == port.portID) {
              port = game.currentSector.port!;
              port.portName = val;
            }

            List<Port>? ports = game.operationsData.containsKey('ports') ? game.operationsData['ports']! : null;
            if (ports != null) {
              for (Port p in ports) {
                if (p.portID == port.portID) {
                  p.portName = val;
                }
              }
            }

            app.showFlushbarMessage('PORT RENAMED.');
            app.notifier.rebuildAll();
          } else {
            app.showFlushbarMessage('PORT NAME WAS NOT SAVED.');
          }

          app.clearBanner();
        });
      });

      app.showBanner('RENAMING PORT...');
    }, maxLength: maxPortNameLength);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (game.currentSector.hasPort) {
      port = game.currentSector.port!;
    }

    if (firstLoad) {
      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });

      // Auto-dock at Repo Depot
      if (game.currentSector.hasPort && 
          game.currentSector.port!.portType == Constants.PORT_TYPE_REPO_DEPOT &&
          !game.player.currentShip.isAtPort &&
          game.player.currentShip.currentPlanetID == 0 &&
          game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToPort') &&
          !game.player.currentShip.disabled &&
          !game.player.currentShip.cloaked &&
          game.currentSector.port!.portBuildDaysRemaining == 0) {
        Future.delayed(Duration(milliseconds: 100), () {
          if (mounted && !game.actionInProgress) {
            attemptDocking(game.currentSector, game.currentSector.port!);
          }
        });
      }

      // Auto-dock at Artifact Exchange
      if (game.currentSector.hasPort && 
          game.currentSector.port!.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE &&
          !game.player.currentShip.isAtPort &&
          game.player.currentShip.currentPlanetID == 0 &&
          game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToPort') &&
          !game.player.currentShip.disabled &&
          !game.player.currentShip.cloaked &&
          game.currentSector.port!.portBuildDaysRemaining == 0) {
        Future.delayed(Duration(milliseconds: 100), () {
          if (mounted && !game.actionInProgress) {
            attemptDocking(game.currentSector, game.currentSector.port!);
          }
        });
      }

      firstLoad = false;
    }
  }

  bool canShipDock(Port port, Player player, Galaxy galaxy) {
    if (port.portID == 0) return false;
    if (player.currentShip.isAtPort || player.currentShip.currentPlanetID > 0) return false;
    if (port.portType == Constants.PORT_TYPE_STANDARD && port.currentShipID != 0) return false;
    if (port.portType == Constants.PORT_TYPE_VOID_MARKET && player.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD) return false;
    if (player.turnsLeft < galaxy.getIntProperty('turnsToPort')) return false;
    if (port.portBuildDaysRemaining > 0 || player.currentShip.isBeingTowed) return false;
    return true;
  }

  Widget getGoodsTableWidget({double? availableWidth, double? availableHeight, bool includePortArtwork = true}) {
    bool shipCanDock = canShipDock(port, game.player, game.galaxy);

    double portImgSize = app.stageContentWidth * .1;
    double horizontalPadding = app.portraitDisplay ? app.displayWidth * .015 : app.displayWidth * .05;
    double artworkWidth = includePortArtwork && app.landscapeDisplay ? portImgSize + app.standardPadding : 0;
    double tableWidth = availableWidth != null
        ? max(1.0, availableWidth - artworkWidth)
        : (app.displayWidth - (horizontalPadding * 2));
    double colWidth = availableWidth != null ? max(1.0, (tableWidth - 10.0) / 6.0) : (app.portraitDisplay ? app.screenWidth * .145 : app.displayHeight * .25);
    double defaultRowHeight = app.displayHeight * .2;
    double rowHeight = availableWidth != null
        ? min(defaultRowHeight, max(app.standardPadding * 4, (availableHeight ?? defaultRowHeight * 4) * .2))
        : defaultRowHeight;
    double buttonMargin = availableWidth != null ? min(app.standardPadding, colWidth * .1) : app.standardPadding;
    double configuredButtonWidth = app.standardButtonWidth > 0 ? app.standardButtonWidth : colWidth * .8;
    double configuredButtonHeight = app.thinButtonHeight > 0 ? app.thinButtonHeight : (app.standardButtonHeight > 0 ? app.standardButtonHeight : 30);
    double buttonWidth = availableWidth != null ? max(1.0, min(configuredButtonWidth, colWidth - buttonMargin)) : configuredButtonWidth;
    double buttonHeight = availableWidth != null ? min(configuredButtonHeight, max(app.standardPadding * 2, rowHeight * .65)) : configuredButtonHeight;

    return Padding(
      padding: availableWidth != null ? EdgeInsets.zero : EdgeInsets.fromLTRB(horizontalPadding, 0, horizontalPadding, 0),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Table(
            defaultVerticalAlignment: TableCellVerticalAlignment.middle,
            columnWidths: {
              0: FixedColumnWidth(colWidth),
              1: FixedColumnWidth(1.0),
              2: FixedColumnWidth(colWidth),
              3: FixedColumnWidth(1.0),
              4: FixedColumnWidth(colWidth),
              5: FixedColumnWidth(1.0),
              6: FixedColumnWidth(colWidth),
              7: FixedColumnWidth(1.0),
              8: FixedColumnWidth(colWidth),
              9: FixedColumnWidth(1.0),
              10: FixedColumnWidth(colWidth),
            },
            children: port.portType == Constants.PORT_TYPE_STANDARD
                ? [
                    getGoodsTableHeaderRow(),
                    getGoodsTableRow('fuel', 'Fuel', port.fuelOnPort, port.fuelMaxHolds, port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.fuelSellPrice : port.fuelBuyPrice, game.player.currentShip.fuelHolds, port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER,
                        port.fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER, true, false, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                    getGoodsTableRow('organics', 'Organics', port.organicsOnPort, port.organicsMaxHolds, port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.organicsSellPrice : port.organicsBuyPrice, game.player.currentShip.organicsHolds,
                        port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER, port.organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER, false, false, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                    getGoodsTableRow('equipment', 'Equipment', port.equipmentOnPort, port.equipmentMaxHolds, port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.equipmentSellPrice : port.equipmentBuyPrice, game.player.currentShip.equipmentHolds,
                        port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER, port.equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER, false, true, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                  ]
                : [
                    getGoodsTableHeaderRow(),
                    getGoodsTableRow('hold', 'Holds', -1, 0, getPortEquipmentPrice('hold'), game.player.currentShip.totalHolds, false, true, true, false, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                    getGoodsTableRow('shield', 'Shields', -1, 0, getPortEquipmentPrice('shield'), game.player.currentShip.shields, false, true, false, false, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                    getGoodsTableRow('fighter', 'Fighters', -1, 0, getPortEquipmentPrice('fighter'), game.player.currentShip.fighters, false, true, false, true, rowHeight: rowHeight, buttonWidth: buttonWidth, buttonHeight: buttonHeight, buttonMargin: buttonMargin),
                  ],
          ),
          if (includePortArtwork && app.landscapeDisplay) SizedBox(width: app.standardPadding),
          if (includePortArtwork && app.landscapeDisplay)
            MouseRegion(
              cursor: shipCanDock ? SystemMouseCursors.click : SystemMouseCursors.basic,
              child: GestureDetector(
                onTap: () {
                  if (game.actionInProgress) {
                    return;
                  }

                  if (game.player.currentShip.isBeingTowed) {
                    app.showFlushbarMessage('YOU CANNOT TAKE THIS ACTION WHILE YOU ARE BEING TOWED.');
                    return;
                  }

                  if (game.player.currentShip.isAtPort) {
                    app.showFlushbarMessage('YOU ARE ALREADY AT PORT.');
                    return;
                  }

                  if (game.player.currentShip.currentPlanetID > 0) {
                    app.showFlushbarMessage('YOU ARE ALREADY ON A PLANET.');
                    return;
                  }

                  if (port.portType == Constants.PORT_TYPE_STANDARD && port.currentShipID != 0) {
                    app.showFlushbarMessage('ANOTHER SHIP HAS ALREADY DOCKED AT THIS PORT.');
                    return;
                  }

                  if (game.player.turnsLeft < game.galaxy.getIntProperty('turnsToPort')) {
                    app.showFlushbarMessage('NOT ENOUGH TURNS LEFT.');
                    return;
                  }

                  if (port.portBuildDaysRemaining > 0) {
                    app.showFlushbarMessage('PORT IS UNDER CONSTRUCTION.');
                    return;
                  }

                  if (!game.player.currentShip.isAtPort) {
                    attemptDocking(game.currentSector, port);
                  }
                },
                child: Stack(
                  clipBehavior: Clip.none,
                  children: [
                    Column(
                      children: [
                        Container(
                          width: portImgSize,
                          height: portImgSize,
                          decoration: BoxDecoration(
                            border: Border.all(width: 1.0, color: Colors.white54),
                          ),
                          child: Image.asset('assets/images/map/spacestation.png', fit: BoxFit.fill),
                        ),
                      ],
                    ),
                    if (port.portID > 0 && port.currentShipID == game.player.currentShipID)
                      Positioned(
                        top: 0,
                        left: (portImgSize * .5) - (app.stageContentWidth * .1 * .4 * .5),
                        child: SizedBox(
                          width: portImgSize * .4,
                          height: portImgSize * .4,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              Container(
                                width: portImgSize * .2,
                                height: portImgSize * .2,
                                decoration: BoxDecoration(
                                  border: Border.all(width: 1.0, color: Colors.white54),
                                ),
                                child: Image.asset(game.player.currentShip.shipClass.getImage(game.player.currentShip.originalOwnerName, false), fit: BoxFit.fill),
                              ),
                            ],
                          ),
                        ),
                      ),
                    if (port.portID > 0 && port.currentShipID > 0 && port.currentShipID != game.player.currentShipID)
                      Positioned(
                        bottom: app.standardPadding * -1,
                        left: (portImgSize * .5) - (app.stageContentWidth * .1 * .2 * .5),
                        child: SizedBox(
                          width: portImgSize * .2,
                          height: portImgSize * .2,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              Container(
                                width: portImgSize * .2,
                                height: portImgSize * .2,
                                decoration: BoxDecoration(
                                  border: Border.all(width: 1.0, color: Colors.white54),
                                ),
                                child: Image.asset(game.getCurrentSectorShip(port.currentShipID).shipClass.getImage(game.getCurrentSectorShip(port.currentShipID).originalOwnerName, false), fit: BoxFit.fill),
                              ),
                            ],
                          ),
                        ),
                      ),
                    if (game.activePlayerID == port.lastPlayerToSteal)
                      Positioned(
                        left: (portImgSize * .65),
                        top: (portImgSize * .1) * -1,
                        width: app.displayWidth * .1,
                        height: app.displayWidth * .1,
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          children: [
                            SizedBox(
                              width: portImgSize * .4,
                              height: portImgSize * .4,
                              child: Image.asset('assets/images/pirateflag.png', fit: BoxFit.fill),
                            ),
                            Text('WANTED', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                    if (shipCanDock)
                      Positioned(
                        top: portImgSize * .66,
                        left: portImgSize * .25,
                        width: portImgSize * .5,
                        height: portImgSize * .75,
                        child: SizedBox(
                          width: portImgSize * .5,
                          height: portImgSize * .75,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              SizedBox(
                                width: portImgSize * .5,
                                height: portImgSize * .5,
                                child: Image.asset('assets/images/landingpad.png', fit: BoxFit.fill),
                              ),
                              Text('DOCK', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                            ],
                          ),
                        ),
                      ),
                    if (port.portBuildDaysRemaining > 0)
                      Positioned(
                        top: portImgSize * .66,
                        left: portImgSize * .25,
                        width: portImgSize * .5,
                        height: portImgSize * .75,
                        child: SizedBox(
                          width: portImgSize * .5,
                          height: portImgSize * .75,
                          child: Column(
                            mainAxisAlignment: MainAxisAlignment.start,
                            children: [
                              SizedBox(
                                width: portImgSize * .5,
                                height: portImgSize * .5,
                                child: Image.asset('assets/images/underconstruction.png', fit: BoxFit.fill),
                              ),
                            ],
                          ),
                        ),
                      ),
                    if (port.owningPlayerName.isNotEmpty)
                      Positioned(
                        top: portImgSize * 1.45,
                        left: 0,
                        width: portImgSize,
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.start,
                          children: [
                            Text('OWNER:\n' + port.owningPlayerName.toUpperCase(), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                    if (port.portID > 0 && port.owningPlayerID > 0 && port.owningPlayerID == game.player.playerID)
                      Positioned(
                        left: (portImgSize * .3),
                        top: (portImgSize * .3),
                        width: (portImgSize * .4),
                        height: (portImgSize * .4),
                        child: Container(
                          width: (portImgSize * .4),
                          height: (portImgSize * .4),
                          child: Image.asset('assets/images/whitekey.png', fit: BoxFit.fill),
                        ),
                      ),
                  ],
                ),
              ),
            ),
        ],
      ),
    );
  }

  TableRow getGoodsTableHeaderRow() {
    return TableRow(
      decoration: BoxDecoration(
        border: Border(
          bottom: BorderSide(
            width: 1.0,
            color: Colors.transparent,
          ),
        ),
      ),
      children: [
        Center(),
        Container(),
        SizedBox(),
        Container(),
        Center(
          child: Text('ON PORT', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
        ),
        Container(),
        Center(
          child: Text('MAX', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
        ),
        Container(),
        Center(
          child: Text('UNIT PRICE', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_XSMALL),
        ),
        Container(),
        Center(),
      ],
    );
  }

  TableRow getGoodsTableRow(String goodsType, String goodsName, int amountOnPort, int maxGoods, int portPrice, int amountOnShip, bool portIsBuyingGood, bool portIsSellingGood, bool firstRow, bool lastRow,
      {double? rowHeight, double? buttonWidth, double? buttonHeight, double? buttonMargin}) {
    Color borderColor = Colors.white54;

    Player player = game.player;
    Ship ship = player.currentShip;
    ShipClass shipClass = ship.shipClass;

    bool playerCanBuy = true;
    bool playerCanSell = true;

    String disabledBuyMessage = '';
    String disabledSellMessage = '';

    if (!ship.isAtPort) {
      playerCanBuy = false;
      playerCanSell = false;
      disabledBuyMessage = 'SHIP NOT DOCKED. ';
      disabledSellMessage = disabledBuyMessage;
    }

    if (!ship.isAtPort && player.turnsLeft < game.galaxy.getIntProperty('turnsToPort')) {
      playerCanBuy = false;
      playerCanSell = false;
      disabledBuyMessage += 'NOT ENOUGH TURNS TO DOCK. ';
      disabledSellMessage += disabledBuyMessage;
    }

    if (port.portType == Constants.PORT_TYPE_STANDARD) {
      // fuel, org, equip
      if (amountOnPort == 0) {
        playerCanBuy = false;
        disabledBuyMessage += 'NO PRODUCT AVAILABLE. ';
      } else if (ship.emptyHolds == 0) {
        playerCanBuy = false;
        disabledBuyMessage += 'NO EMPTY HOLDS. ';
      }

      if (amountOnShip == 0) {
        playerCanSell = false;
        disabledSellMessage += 'NONE ON SHIP TO SELL. ';
      }

      if (maxGoods > 0 && amountOnPort >= maxGoods) {
        playerCanSell = false;
        disabledSellMessage += 'PORT CAPACITY REACHED. ';
      }
    } else if (port.portType == Constants.PORT_TYPE_CLASS_0) {
      if (amountOnShip == 0) {
        playerCanSell = false;
        disabledSellMessage += 'NONE ON SHIP TO SELL. ';
      }

      if (goodsType == 'hold') {
        if (ship.totalHolds >= shipClass.maxHolds) {
          playerCanBuy = false;
          disabledBuyMessage += 'MAX HOLDS REACHED. ';
        }
      }

      if (goodsType == 'shield') {
        if (ship.shields >= shipClass.maxShields) {
          playerCanBuy = false;
          disabledBuyMessage += 'MAX SHIELDS REACHED. ';
        }
      }

      if (goodsType == 'fighter') {
        if (ship.fighters >= shipClass.maxFighters) {
          playerCanBuy = false;
          disabledBuyMessage += 'MAX FIGHTERS REACHED. ';
        }
      }
    }

    TextStyle dataTextStyle = app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL;
    double effectiveRowHeight = rowHeight ?? app.displayHeight * .2;
    double effectiveButtonWidth = buttonWidth ?? (app.standardButtonWidth > 0 ? app.standardButtonWidth : 100);
    double effectiveButtonHeight = buttonHeight ?? (app.thinButtonHeight > 0 ? app.thinButtonHeight : 30);
    double effectiveButtonMargin = buttonMargin ?? app.standardPadding;
    String capacityStatus = port.portType == Constants.PORT_TYPE_STANDARD
        ? getPortGoodsCapacityStatus(
            amountOnPort,
            maxGoods,
            portIsBuyingGood,
            portIsSellingGood,
          )
        : '';

    return TableRow(
      decoration: BoxDecoration(
        border: Border(
          bottom: BorderSide(
            width: 1.0,
            color: lastRow ? Colors.transparent : borderColor,
          ),
        ),
      ),
      children: [
        Center(
          child: Column(
            children: [
              Text(goodsName.toUpperCase(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              Text(portIsBuyingGood ? '(BUYING)' : '(SELLING)', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXXSMALL),
            ],
          ),
        ),
        Container(
          width: 1.0,
          height: effectiveRowHeight,
          decoration: BoxDecoration(
            border: Border(
              left: BorderSide(width: 1.0, color: borderColor),
            ),
          ),
        ),
        SizedBox(
          width: effectiveRowHeight * (app.portraitDisplay ? .5 : 1.0),
          height: effectiveRowHeight * (app.portraitDisplay ? .5 : 1.0),
          child: Center(
            child: SizedBox(
              width: effectiveRowHeight * .75 * (app.portraitDisplay ? .5 : 1.0),
              height: effectiveRowHeight * .75 * (app.portraitDisplay ? .5 : 1.0),
              child: Stack(
                alignment: Alignment.center,
                children: [
                  Positioned.fill(
                    child: Image.asset('assets/images/' + goodsType + '.png', fit: BoxFit.fitHeight),
                  ),
                  if (capacityStatus.isNotEmpty)
                    Positioned(
                      left: 0,
                      right: 0,
                      bottom: 0,
                      child: Container(
                        color: Colors.red.shade800,
                        padding: EdgeInsets.symmetric(vertical: 1),
                        child: Text(
                          capacityStatus,
                          maxLines: 1,
                          textAlign: TextAlign.center,
                          style: TextStyles.DISPLAY_TEXT_XXXSMALL.copyWith(color: Colors.white, fontWeight: FontWeight.bold),
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ),
        ),
        Container(
          width: 1.0,
          height: effectiveRowHeight,
          decoration: BoxDecoration(
            border: Border(
              left: BorderSide(width: 1.0, color: borderColor),
            ),
          ),
        ),
        Center(
          child: Column(
            children: [
              if (port.portType == Constants.PORT_TYPE_STANDARD) Text(amountOnPort.toString(), style: dataTextStyle) else Text('-', style: dataTextStyle),
            ],
          ),
        ),
        Container(
          width: 1.0,
          height: effectiveRowHeight,
          decoration: BoxDecoration(
            border: Border(
              left: BorderSide(width: 1.0, color: borderColor),
            ),
          ),
        ),
        Center(
          child: Column(
            children: [
              if (port.portType == Constants.PORT_TYPE_STANDARD) Text(maxGoods.toString(), style: dataTextStyle) else Text('-', style: dataTextStyle),
            ],
          ),
        ),
        Container(
          width: 1.0,
          height: effectiveRowHeight,
          decoration: BoxDecoration(
            border: Border(
              left: BorderSide(width: 1.0, color: borderColor),
            ),
          ),
        ),
        Center(
          child: Column(
            children: [
              Text('\$' + portPrice.toString(), style: dataTextStyle),
            ],
          ),
        ),
        Container(
          width: 1.0,
          height: effectiveRowHeight,
          decoration: BoxDecoration(
            border: Border(
              left: BorderSide(width: 1.0, color: borderColor),
            ),
          ),
        ),
        Container(
          margin: EdgeInsets.only(left: effectiveButtonMargin),
          child: portIsSellingGood
              ? AppButtonWidget(
                  'BUY',
                  width: effectiveButtonWidth,
                  height: effectiveButtonHeight,
                  fontSize: (app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : 12) * app.fontSizeRatio,
                  forceBgColor: game.player.currentShip.isAtPort ? null : Colors.grey,
                  disabled: !playerCanBuy,
                  disabledClickMsg: disabledBuyMessage,
                  clickFn: () {
                    if (game.actionInProgress) {
                      return;
                    }

                    if (game.player.currentShip.isAtPort) {
                      beginTransaction(true, goodsType, goodsName);
                    } else {
                      app.showSimpleDialog('CONFIRM', 'DOCK AT PORT?', ['YES', 'NO'], (btn) {
                        if (btn == 'YES') {
                          attemptDocking(game.currentSector, game.currentSector.port!);
                        }
                      }, topLeftImage: 'assets/images/map/spacestation.png', topRightImage: 'assets/images/map/spacestation.png');
                    }
                  },
                )
              : AppButtonWidget(
                  'SELL',
                  width: effectiveButtonWidth,
                  height: effectiveButtonHeight,
                  fontSize: (app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : 12) * app.fontSizeRatio,
                  forceBgColor: game.player.currentShip.isAtPort ? null : Colors.grey,
                  disabled: !playerCanSell,
                  disabledClickMsg: disabledSellMessage,
                  clickFn: () {
                    if (game.actionInProgress) {
                      return;
                    }

                    if (ship.isAtPort) {
                      beginTransaction(false, goodsType, goodsName);
                    } else {
                      app.showSimpleDialog('CONFIRM', 'DOCK AT PORT?', ['YES', 'NO'], (btn) {
                        if (btn == 'YES') {
                          attemptDocking(game.currentSector, game.currentSector.port!);
                        }
                      }, topLeftImage: 'assets/images/map/spacestation.png', topRightImage: 'assets/images/map/spacestation.png');
                    }
                  },
                ),
        ),
      ],
    );
  }

  Future beginTransaction(bool buyFromPort, String goodsType, String goodsName) async {
    _tradeQuoteTimer?.cancel();
    _quoteRequestSequence++;
    _clearDisplayedTradeQuote();
    _quoteLoading = false;
    offerPercentage = 100.0;
    offerQuantity = 0.0;
    offerInProgress = false;

    if (buyFromPort) {
      // buying from port
      game.displaySubMode = 'buyinggoods';
      game.displayArgs['goodstype'] = goodsType;
      game.displayArgs['goodsname'] = goodsName;

      if (port.portType == Constants.PORT_TYPE_CLASS_0 || port.getAmountOfGoodOnPort(goodsType) > 0) {
        offerQuantity = 1.0;
      }
    } else {
      // selling to port
      game.displaySubMode = 'sellinggoods';
      game.displayArgs['goodstype'] = goodsType;
      game.displayArgs['goodsname'] = goodsName;

      if (game.player.currentShip.getAmountOfGoodOnShip(goodsType) > 0) {
        offerQuantity = 1.0;
      }
    }

    bool usesMarginalPricing = port.portType == Constants.PORT_TYPE_STANDARD &&
        (goodsType == 'fuel' || goodsType == 'organics' || goodsType == 'equipment');
    _scheduleTradeQuote(goodsType, offerQuantity.floor(), buyFromPort, usesMarginalPricing);
    app.notifier.rebuildStage();
  }

  int getPortEquipmentPrice(String goodsType) {
    if (goodsType == 'hold') {
      int holdsPrice = port.getHoldsPrice();

      // The server's holdsPrice already includes the cargo-specialist
      // discount. Apply the fallback discount only when the response did not
      // include an authoritative special-port price.
      if (port.holdsPrice == 0 && game.player.currentShip.hasInventory('crewCargoSpecialist')) {
        holdsPrice = (holdsPrice * .9).floor();
      }

      return holdsPrice;
    } else if (goodsType == 'shield') {
      return port.getShieldsPrice();
    } else if (goodsType == 'fighter') {
      return port.getFightersPrice();
    }

    return 0;
  }

  Future attemptDocking(Sector sector, Port port) async {
    if (game.actionInProgress) {
      return;
    }

    game.dockingAttemptInProgress = true;
    game.actionInProgress = true;

    app.galaxyManager.dockShip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.currentSector.portID, (result) async {
      game.actionInProgress = false;

      if (result.startsWith('DOCKSUCCESSFUL')) {
        port.currentShipID = game.player.currentShipID;
        game.player.currentShip.currentPortID = port.portID;
        game.getCurrentSectorShip(game.player.currentShipID).currentPortID = port.portID;
        game.player.turnsLeft -= game.galaxy.getIntProperty('turnsToPort');

        List<String> rarr = result.split('|');
        port.fuelPrice = int.parse(rarr[1]);
        port.organicsPrice = int.parse(rarr[2]);
        port.equipmentPrice = int.parse(rarr[3]);

        if (game.player.currentShip.isTowingShip) {
          Ship towedShip = game.player.currentShip.towedShip;
          if (towedShip.isValid) {
            towedShip.currentPortID = port.portID;
          }
        }

        game.dockingAttemptInProgress = false;

        if (game.player.qualifiesForPityShip(game.player.currentShip)) {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');

          if (port.portType == Constants.PORT_TYPE_STARDOCK) {
            app.showSimpleMessageDialog('PITY SHIP', 'Our dock stewards have noticed you limping back to the Stardock in an Escape Pod. Open Imperial Shipyards and claim your FREE Pulse Explorer — no credits required.');
          } else {
            int stardock = game.stardockSectorNumber;
            String hint = stardock > 0 ? ' The nearest Stardock is in sector #$stardock.' : '';
            app.showSimpleMessageDialog('STARDOCK NEEDED', 'You are in an Escape Pod with no other flyable ships. Only a Stardock can grant a free replacement Pulse Explorer.$hint Use your gravity scanner and the starmap to reach a Stardock.');
          }
        } else if (port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.trackerAttached) {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');

          int trackerRemovalPrice = game.galaxy.getIntProperty('itemTrackerRemoval');

          if (game.player.currentShip.credits >= trackerRemovalPrice) {
            app.showSimpleDialog('WARNING', 'Our dock stewards have noticed a tracker attached to your hull! How ugly. Would you like it removed?', ['YES', 'NO'], (btn) {
              if (btn == 'YES') {
                game.actionInProgress = true;

                app.galaxyManager.removeTrackingMine(game.activeGalaxyID, game.player.currentShipID, (result) {
                  game.actionInProgress = false;

                  if (result == ProtocolCodes.SUCCESS) {
                    game.player.currentShip.trackerAttached = false;
                    game.player.currentShip.trackerOwningPlayerID = 0;
                    game.player.currentShip.trackerOwningCorporationID = 0;
                    game.player.currentShip.credits -= game.galaxy.getIntProperty('itemTrackerRemoval');

                    app.showFlushbarMessage('ALL CLEAR!');
                  }

                  app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                });

                app.showBanner('REMOVING TRACKER...');
              } else {
                app.showSimpleMessageDialog('', 'Ok. Maybe later. You can also get it removed by buying the Tracker Removal Kit from Circuit Emporium.');
              }
            });
          } else {
            app.showSimpleMessageDialog('WARNING', 'Our dock stewards have noticed a tracker attached to your hull! How ugly. Unfortunately, you do not have enough credits to remove it!');
          }
        } else {
          game.showFlushbarMessage(context, 'DOCK SUCCESSFUL!');
        }

        app.notifier.rebuildAll();
      } else if (result == ProtocolCodes.PORT_OCCUPIED) {
        game.showFlushbarMessage(context, 'UNABLE TO PORT. PORT OCCUPIED.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else if (result == 'INBATTLE') {
        game.showFlushbarMessage(context, 'YOUR SHIP IS IN BATTLE. YOU CANNOT DOCK.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else if (result == 'WRONGFREQUENCY') {
        game.showFlushbarMessage(context, 'A BURST OF STATIC ROLLS ACROSS YOUR COMMS: "WRONG FREQUENCY, CLEANHANDS. MOVE ALONG."');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      } else {
        game.showFlushbarMessage(context, 'UNABLE TO DOCK.');
        game.dockingAttemptInProgress = false;
        app.notifier.rebuildAll();
      }
    });

    app.notifier.rebuildStage();
  }

  Widget getGoodsTransactionWidget() {
    bool buyingFromPort = game.displaySubMode == 'buyinggoods';
    String goodsType = game.displayArgs['goodstype']!;
    String goodsName = game.displayArgs['goodsname']!;
    Port port = game.currentSector.port!;

    double bw = app.mfd1Width * .6;
    double bh = bw * .15;

    int amountAvailable = 0;
    //double sliderMin = 0;
    double sliderMax = 0;
    bool validOffer = false;
    int maxGoodsAllowed = 0;
    int amountOnPort = 0;

    if (buyingFromPort) {
      if (port.portType == Constants.PORT_TYPE_STANDARD) {
        amountAvailable = goodsType == 'fuel'
            ? port.fuelOnPort
            : goodsType == 'organics'
                ? port.organicsOnPort
                : port.equipmentOnPort;
      } else {
        amountAvailable = 99999;
      }
      amountOnPort = amountAvailable;
    } else {
      amountAvailable = goodsType == 'fuel'
          ? game.player.currentShip.fuelHolds
          : goodsType == 'organics'
              ? game.player.currentShip.organicsHolds
              : game.player.currentShip.equipmentHolds;

      if (port.portType == Constants.PORT_TYPE_STANDARD) {
        maxGoodsAllowed = goodsType == 'fuel'
            ? port.fuelMaxHolds
            : goodsType == 'organics'
                ? port.organicsMaxHolds
                : port.equipmentMaxHolds;
      } else {
        maxGoodsAllowed = 99999;
      }

      if (port.portType == Constants.PORT_TYPE_STANDARD) {
        amountOnPort = goodsType == 'fuel'
            ? port.fuelOnPort
            : goodsType == 'organics'
                ? port.organicsOnPort
                : port.equipmentOnPort;
      } else {
        amountOnPort = 0;
      }
    }

    int portPrice = 0;

    if (goodsType == 'fuel') {
      portPrice = (buyingFromPort ? port.fuelBuyPrice : port.fuelSellPrice);
    } else if (goodsType == 'organics') {
      portPrice = (buyingFromPort ? port.organicsBuyPrice : port.organicsSellPrice);
    } else if (goodsType == 'equipment') {
      portPrice = (buyingFromPort ? port.equipmentBuyPrice : port.equipmentSellPrice);
    } else if (goodsType == 'hold') {
      portPrice = getPortEquipmentPrice('hold');
    } else if (goodsType == 'shield') {
      portPrice = getPortEquipmentPrice('shield');
    } else if (goodsType == 'fighter') {
      portPrice = getPortEquipmentPrice('fighter');
    }

    int emptyHolds = game.player.currentShip.emptyHolds;
    double totalPrice = offerQuantity * portPrice * (offerPercentage / 100);
    bool usesMarginalPricing = port.portType == Constants.PORT_TYPE_STANDARD &&
        (goodsType == 'fuel' || goodsType == 'organics' || goodsType == 'equipment');

    TextStyle completeTransactionStyle = TextStyles.DISPLAY_TEXT_MEDIUM;

    if (buyingFromPort) {
      // Standard commodity affordability is determined from the authoritative
      // marginal quote. The one-unit display price is not a valid bulk total.
      validOffer = (usesMarginalPricing || totalPrice <= game.player.currentShip.credits) && offerQuantity > 0;
      sliderMax = (emptyHolds < amountAvailable ? emptyHolds : amountAvailable) * 1.0;

      // Invalidate offer if requesting more than port has on-hand (standard ports, trade goods only)
      if (port.portType == Constants.PORT_TYPE_STANDARD && (goodsType == 'fuel' || goodsType == 'organics' || goodsType == 'equipment')) {
        validOffer &= offerQuantity <= amountAvailable;
      }

      if (goodsType == 'hold') {
        validOffer &= (offerQuantity + game.player.currentShip.totalHolds) <= game.player.currentShip.shipClass.maxHolds;
        sliderMax = (game.player.currentShip.shipClass.maxHolds - game.player.currentShip.totalHolds) * 1.0;
      } else if (goodsType == 'shield') {
        validOffer &= (offerQuantity + game.player.currentShip.shields) <= game.player.currentShip.shipClass.maxShields;
        sliderMax = (game.player.currentShip.shipClass.maxShields - game.player.currentShip.shields) * 1.0;
      } else if (goodsType == 'fighter') {
        validOffer &= (offerQuantity + game.player.currentShip.fighters) <= game.player.currentShip.shipClass.maxFighters;
        sliderMax = (game.player.currentShip.shipClass.maxFighters - game.player.currentShip.fighters) * 1.0;
      }

      completeTransactionStyle = (!usesMarginalPricing && totalPrice > game.player.currentShip.credits) || (port.portType == Constants.PORT_TYPE_STANDARD && offerQuantity > amountAvailable && (goodsType == 'fuel' || goodsType == 'organics' || goodsType == 'equipment'))
          ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)
          : TextStyles.DISPLAY_TEXT_MEDIUM;
    } else {
      validOffer = offerQuantity > 0;
      sliderMax = amountAvailable * 1.0;

      int roomLeft = maxGoodsAllowed - amountOnPort;

      if (sliderMax > roomLeft) {
        sliderMax = roomLeft * 1.0;
      }

      completeTransactionStyle = port.portType == Constants.PORT_TYPE_STANDARD || totalPrice <= port.creditsOnPort
          ? TextStyles.DISPLAY_TEXT_MEDIUM
          : TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red);
    }

    double maxToShowOnSlider = sliderMax;
    if (usesMarginalPricing) {
      maxToShowOnSlider = min(
        maxToShowOnSlider,
        game.galaxy.getIntProperty('portTradeLimit', 10000).toDouble(),
      );
    }
    bool quantityControlsDisabled = maxToShowOnSlider <= 0;
    if (quantityControlsDisabled && offerQuantity != 0) {
      offerQuantity = 0;
    } else if (offerQuantity > maxToShowOnSlider) {
      offerQuantity = maxToShowOnSlider;
    }
    int selectedQuantity = offerQuantity.floor();
    bool quoteReady = !usesMarginalPricing ||
        (!_quoteLoading && _quotedQuantity == selectedQuantity);
    if (usesMarginalPricing) {
      validOffer &= quoteReady;
    }
    double quantityControlHeight = app.portraitDisplay ? app.displayHeight * .08 : app.displayHeight * .1;
    double width = app.displayWidth;

    return Column(
      mainAxisAlignment: MainAxisAlignment.start,
      children: [
        Text(
          (buyingFromPort ? 'BUYING ' : 'SELLING ') + goodsName.toUpperCase(),
          style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM,
        ),
        SizedBox(height: app.standardPadding),
        Container(
          width: app.portraitDisplay ? app.displayWidth * .125 : app.displayHeight * .1,
          height: app.portraitDisplay ? app.displayWidth * .125 : app.displayHeight * .1,
          child: Image.asset('assets/images/' + goodsType + '.png', fit: BoxFit.fill),
        ),
        Text(
          buyingFromPort
              ? '${StringUtil.formatQuantity(amountAvailable)} AVAILABLE ON PORT  •  ${StringUtil.formatQuantity(emptyHolds)} EMPTY SHIP HOLDS'
              : '${StringUtil.formatQuantity(amountAvailable)} AVAILABLE ON SHIP  •  ${StringUtil.formatQuantity(max(0, maxGoodsAllowed - amountOnPort))} OPEN PORT HOLDS',
          textAlign: TextAlign.center,
          maxLines: 2,
          overflow: TextOverflow.ellipsis,
          style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
        ),
        SizedBox(height: app.portraitDisplay ? app.standardPadding * 4 : app.standardPadding * 2),
        Text(
          buyingFromPort ? '[QUANTITY TO BUY:]' : '[QUANTITY TO SELL:]',
          style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM,
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            Container(
              width: app.portraitDisplay ? width * .13 : min(48.0, width * .07),
              height: app.portraitDisplay ? width * .15 : width * .05,
              alignment: Alignment.center,
              child: MouseRegion(
                cursor: quantityControlsDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    if (game.actionInProgress || quantityControlsDisabled) {
                      return;
                    }

                    setState(() {
                      offerQuantity = 1;
                      _scheduleTradeQuote(goodsType, 1, buyingFromPort, usesMarginalPricing);
                    });
                  },
                  child: Container(
                    width: app.portraitDisplay ? width * .05 : width * .035,
                    height: app.portraitDisplay ? width * .05 : width * .035,
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      color: quantityControlsDisabled ? Colors.grey : Colors.purple,
                      border: Border.all(width: 1.0, color: Colors.white),
                      borderRadius: BorderRadius.circular(2),
                    ),
                    child: Icon(
                      Icons.refresh,
                      color: Colors.white,
                      size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                    ),
                  ),
                ),
              ),
            ),
            Expanded(
              child: SizedBox(
                height: quantityControlHeight,
                child: quantityControlsDisabled
                  ? Text(
                      buyingFromPort ? 'MAX REACHED' : 'NOTHING AVAILABLE',
                      textAlign: TextAlign.center,
                      style: completeTransactionStyle.copyWith(color: Colors.grey[300]),
                    )
                  : Slider(
                      min: 1.0,
                      max: maxToShowOnSlider,
                      activeColor: Colors.purple,
                      inactiveColor: Colors.purple.shade100,
                      thumbColor: Colors.pink,
                      divisions: max(1, min(100, maxToShowOnSlider.floor())),
                      value: max(1.0, min(offerQuantity, maxToShowOnSlider)),
                      onChanged: (value) {
                        if (game.actionInProgress) {
                          return;
                        }

                        setState(() {
                          offerQuantity = max(1, value.floor()).toDouble();
                          _scheduleTradeQuote(goodsType, offerQuantity.floor(), buyingFromPort, usesMarginalPricing);
                        });
                      },
                    ),
              ),
            ),
            Container(
              width: app.portraitDisplay ? width * .12 : min(64.0, width * .09),
              alignment: Alignment.center,
              child: Text(
                selectedQuantity.toString(),
                textAlign: TextAlign.center,
                style: completeTransactionStyle,
              ),
            ),
            Container(
              width: app.portraitDisplay ? width * .13 : min(48.0, width * .07),
              height: app.displayHeight * .1,
              alignment: app.portraitDisplay ? Alignment.centerLeft : Alignment.bottomLeft,
              //padding: EdgeInsets.only(bottom: app.portraitDisplay ? app.standardPadding * 3 : 0),
              child: MouseRegion(
                cursor: quantityControlsDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    if (game.actionInProgress || quantityControlsDisabled) {
                      return;
                    }

                    app.showCalculatorEntryDialog('ENTER AMOUNT (MAX: ' + maxToShowOnSlider.toInt().toString() + '):', '', true, maxToShowOnSlider.toInt().toString().length, maxToShowOnSlider.floor(), (btn, value) {
                      if (btn.toLowerCase() == 'done') {
                        offerQuantity = max(1.0, min(double.parse(value), maxToShowOnSlider)).toDouble();
                        _scheduleTradeQuote(goodsType, offerQuantity.floor(), buyingFromPort, usesMarginalPricing);
                        setState(() {});
                      }
                    });
                  },
                  child: Container(
                    width: app.portraitDisplay ? width * .05 : width * .035,
                    height: app.portraitDisplay ? width * .05 : width * .035,
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      color: quantityControlsDisabled ? Colors.grey : Colors.purple,
                      border: Border.all(width: 1.0, color: Colors.white),
                      borderRadius: BorderRadius.circular(2),
                    ),
                    child: Icon(
                      Icons.numbers,
                      color: Colors.white,
                      size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                    ),
                  ),
                ),
              ),
            ),
            Container(
              width: app.portraitDisplay ? width * .13 : min(48.0, width * .07),
              height: app.displayHeight * .1,
              alignment: app.portraitDisplay ? Alignment.centerLeft : Alignment.bottomLeft,
              child: MouseRegion(
                cursor: quantityControlsDisabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    if (game.actionInProgress || quantityControlsDisabled) {
                      return;
                    }

                    setState(() {
                      offerQuantity = maxToShowOnSlider;
                      _scheduleTradeQuote(goodsType, offerQuantity.floor(), buyingFromPort, usesMarginalPricing);
                    });
                  },
                  child: Container(
                    width: app.portraitDisplay ? width * .05 : width * .035,
                    height: app.portraitDisplay ? width * .05 : width * .035,
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      color: quantityControlsDisabled ? Colors.grey : Colors.purple,
                      border: Border.all(width: 1.0, color: Colors.white),
                      borderRadius: BorderRadius.circular(2),
                    ),
                    child: Icon(
                      Icons.vertical_align_top,
                      color: Colors.white,
                      size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
        SizedBox(height: app.standardPadding),
        Text(
          usesMarginalPricing
              ? _quoteLoading
                  ? 'CALCULATING CURRENT TOTAL…'
                  : quoteReady
                      ? (buyingFromPort ? 'YOU PAY ' : 'YOU RECEIVE ') +
                          '\$${StringUtil.formatQuantity(_quotedTotal)}  •  \$${StringUtil.formatQuantity(_quotedAverage)} / UNIT'
                      : _quoteUnavailableMessage.isNotEmpty
                          ? _quoteUnavailableMessage
                          : 'CURRENT PRICE IS TEMPORARILY UNAVAILABLE'
              : (buyingFromPort ? 'YOU PAY ' : 'YOU RECEIVE ') +
                  '\$${StringUtil.formatQuantity(totalPrice.floor())}',
          textAlign: TextAlign.center,
          style: (app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM).copyWith(
            color: quoteReady ? Colors.amberAccent : Colors.white70,
          ),
        ),
        SizedBox(height: app.standardPadding * 2),
        Wrap(
          alignment: WrapAlignment.center,
          spacing: bw * .1,
          runSpacing: app.standardPadding,
          children: [
            AppButtonWidget(
              port.portType == Constants.PORT_TYPE_STANDARD ? (buyingFromPort ? 'PURCHASE GOODS' : 'SELL GOODS') : 'PURCHASE ' + goodsName.toUpperCase(),
              width: app.wideButtonWidth,
              height: app.wideButtonHeight,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XS_FONT_SIZE * app.fontSizeRatio),
              disabled: !validOffer || offerInProgress,
              clickFn: () {
                if (game.actionInProgress) {
                  return;
                }

                if (buyingFromPort) {
                  if (usesMarginalPricing) {
                    makeBuyFromPortOffer(goodsType, selectedQuantity, _quotedTotal, true, app.galaxyManager.newEconomicRequestID(), _quoteVersion);
                  } else {
                    makeBuyFromPortOffer(goodsType, selectedQuantity, totalPrice.floor());
                  }
                } else {
                  if (usesMarginalPricing) {
                    makeSellToPortOffer(goodsType, selectedQuantity, _quotedTotal, true, app.galaxyManager.newEconomicRequestID(), _quoteVersion);
                  } else {
                    makeSellToPortOffer(goodsType, selectedQuantity, totalPrice.floor());
                  }
                }
              },
            ),
            AppButtonWidget(
              'CANCEL TRANSACTION',
              width: app.wideButtonWidth,
              height: app.wideButtonHeight,
              fontSize: app.portraitDisplay ? (TextStyles.LARGE_FONT_SIZE * app.fontSizeRatio) : (TextStyles.XS_FONT_SIZE * app.fontSizeRatio),
              clickFn: () {
                game.displaySubMode = '';
                setState(() {});
              },
            ),
          ],
        ),
      ],
    );
  }

  String _getReducedQuoteExplanation(String reason) {
    const explanations = {
      'SHIP_CREDIT_LIMIT': 'Your ship does not have enough credits for the requested amount.',
      'PORT_INVENTORY_LIMIT': 'The port does not have enough inventory for the requested amount.',
      'SHIP_CARGO_SPACE_LIMIT': 'Your ship does not have enough empty cargo holds for the requested amount.',
      'SHIP_CARGO_QUANTITY_LIMIT': 'Your ship cannot carry the requested amount.',
      'PORT_CAPACITY_LIMIT': 'The port does not have enough room for the requested amount.',
      'CONFIGURED_TRADE_LIMIT': 'The requested amount exceeds the maximum size of a single trade.',
      'QUOTE_STATE_CHANGED': 'The port inventory or price changed while the quote was being checked.',
    };

    return explanations[reason] ?? 'The requested amount is not currently available.';
  }

  String _getReducedQuoteMessage(String reason, int maximum, int total, bool buyingFromPort) {
    String action = buyingFromPort ? 'buy' : 'sell';
    return '${_getReducedQuoteExplanation(reason)}\n\nYou can $action up to $maximum units for \$$total.\n\nNo cargo or credits moved.';
  }

  void _showRefreshedTradeQuote(String result) {
    List<String> quote = result.split('|');
    int maximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
    int total = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
    int average = quote.length > 4 ? int.tryParse(quote[4]) ?? 0 : 0;
    String version = quote.length > 8 ? quote[8] : '';

    setState(() {
      offerQuantity = maximum.toDouble();
      _quotedQuantity = maximum;
      _quotedTotal = total;
      _quotedAverage = average;
      _quoteVersion = version;
      _quoteLoading = false;
      _quoteUnavailableMessage = '';
    });
    game.showFlushbarMessage(
      context,
      'THE PRICE CHANGED. THE CURRENT TOTAL IS \$${StringUtil.formatQuantity(total)}. REVIEW AND SUBMIT AGAIN.',
    );
  }

  Future makeSellToPortOffer(String goodsType, int quantity, int totalPrice, [bool quoteConfirmed = false, String requestID = '', String quoteVersion = '']) async {
    if (offerInProgress) {
      return;
    }

    if (game.actionInProgress) {
      return;
    }

    if (quantity == 0) {
      game.showFlushbarMessage(context, 'YOU MUST SELL AT LEAST 1 ITEM.');
      return;
    }

    if (!quoteConfirmed) {
      game.actionInProgress = true;
      app.galaxyManager.getPortTradeQuote(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, goodsType, quantity, false, (quoteResult) {
        game.actionInProgress = false;
        List<String> quote = quoteResult.split('|');
        if (quoteResult.startsWith(ProtocolCodes.FULL_QUOTE) || quoteResult.startsWith(ProtocolCodes.REDUCED_QUOTE)) {
          int maximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
          int total = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
          String reason = quote.length > 5 ? quote[5] : 'LIMIT';
          bool reduced = quoteResult.startsWith(ProtocolCodes.REDUCED_QUOTE);
          String currentQuoteVersion = quote.length > (reduced ? 8 : 7) ? quote[reduced ? 8 : 7] : '';
          if (reduced) {
            app.showSimpleDialog('REDUCED QUOTE', _getReducedQuoteMessage(reason, maximum, total, false), ['SELL MAX', 'CANCEL'], (btn) {
              if (btn == 'SELL MAX' && maximum > 0) {
                makeSellToPortOffer(goodsType, maximum, total, true, app.galaxyManager.newEconomicRequestID(), currentQuoteVersion);
              }
            });
          } else {
            makeSellToPortOffer(goodsType, quantity, total, true, app.galaxyManager.newEconomicRequestID(), currentQuoteVersion);
          }
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO GET A CURRENT PORT QUOTE.');
        }
      });
      return;
    }

    offerInProgress = true;
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.makeSellToPortOffer(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, goodsType, quantity, totalPrice, (result) {
        game.actionInProgress = false;

        app.bannerData.clearable = true;

        if (result.startsWith(ProtocolCodes.REDUCED_QUOTE)) {
          List<String> quote = result.split('|');
          int maximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
          int total = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
          String reason = quote.length > 5 ? quote[5] : 'LIMIT';
          app.showSimpleDialog('REDUCED QUOTE', _getReducedQuoteMessage(reason, maximum, total, false), ['SELL MAX', 'CANCEL'], (btn) {
            if (btn == 'SELL MAX' && maximum > 0) {
              makeSellToPortOffer(goodsType, maximum, total);
            }
          });
        } else if (result.startsWith(ProtocolCodes.PRICE_CHANGED)) {
          _showRefreshedTradeQuote(result);
        } else if (result == '-999') {
          app.showFlushbarMessage('OFFER REJECTED!');
        } else if (result == ProtocolCodes.INSUFFICIENT_PORT_ROOM) {
          game.showFlushbarMessage(context, 'OFFER REJECTED! THE PORT DOES NOT HAVE ENOUGH ROOM.');
        } else if (result == ProtocolCodes.FAILURE) {
          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        } else if (result.startsWith('OFFERACCEPTED')) {
          app.showFlushbarMessage('OFFER ACCEPTED!');

          List<String> accepted = result.split('|');
          int settledQuantity = accepted.length > 3 ? int.tryParse(accepted[3]) ?? quantity : quantity;
          int settledTotal = accepted.length > 4 ? int.tryParse(accepted[4]) ?? totalPrice : totalPrice;
          game.player.alignment += int.parse(accepted[1]);
          game.player.experience += int.parse(accepted[2]);

          if (goodsType == 'fuel') {
            port.fuelOnPort += settledQuantity;
            game.player.currentShip.fuelHolds -= settledQuantity;
            game.player.currentShip.credits += settledTotal;
          } else if (goodsType == 'equipment') {
            port.equipmentOnPort += settledQuantity;
            game.player.currentShip.equipmentHolds -= settledQuantity;
            game.player.currentShip.credits += settledTotal;
          } else if (goodsType == 'organics') {
            port.organicsOnPort += settledQuantity;
            game.player.currentShip.organicsHolds -= settledQuantity;
            game.player.currentShip.credits += settledTotal;
          }
          game.displaySubMode = '';

          game.evaluateQuests(game.operationsData['quests'], goodsType == 'organics');
          setState(() {});
        } else if (int.tryParse(result) != null) {
          int priceWantedByPort = int.tryParse(result)!;
          app.bannerData.duration = 5000;

          int portPrice = 0;

          if (goodsType == 'fuel') {
            portPrice = port.fuelSellPrice;
          } else if (goodsType == 'organics') {
            portPrice = port.organicsSellPrice;
          } else if (goodsType == 'equipment') {
            portPrice = port.equipmentSellPrice;
          } else if (goodsType == 'hold') {
            portPrice = getPortEquipmentPrice('hold');
          } else if (goodsType == 'shield') {
            portPrice = getPortEquipmentPrice('shield');
          } else if (goodsType == 'fighter') {
            portPrice = getPortEquipmentPrice('fighter');
          }

          double askPriceRatio = priceWantedByPort / (portPrice * offerQuantity);

          offerPercentage = (askPriceRatio * 100).ceilToDouble();

          app.showFlushbarMessage('OFFER REJECTED. PORT OFFERS \$' + priceWantedByPort.toString() + '.');
        }

        offerInProgress = false;
        app.clearBanner();
      }, requestID.isEmpty ? null : requestID, quoteVersion);
    });

    app.showBanner('SUBMITTING SELL OFFER...'); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  void _applySuccessfulPortPurchase(String goodsType, int quantity, int totalPrice) {
    Ship ship = game.player.currentShip;
    if (goodsType == 'fuel') {
      port.fuelOnPort -= quantity;
      ship.fuelHolds += quantity;
    } else if (goodsType == 'organics') {
      port.organicsOnPort -= quantity;
      ship.organicsHolds += quantity;
    } else if (goodsType == 'equipment') {
      port.equipmentOnPort -= quantity;
      ship.equipmentHolds += quantity;
    } else if (goodsType == 'hold') {
      ship.totalHolds += quantity;
    } else if (goodsType == 'shield') {
      ship.shields += quantity;
    } else if (goodsType == 'fighter') {
      ship.fighters += quantity;
    }

    ship.credits -= totalPrice;
    if (port.portType != Constants.PORT_TYPE_STANDARD) {
      port.creditsOnPort += totalPrice;
      return;
    }

    if (port.owningPlayerID == 0 || port.owningPlayerID != game.player.playerID) {
      int funding = (totalPrice * game.galaxy.getDoubleProperty('robberyFundingPct', 5.0) / 100).floor();
      int cap = game.galaxy.getIntProperty('robberyCashCap', 100000);
      port.robbableCredits = min(cap, port.robbableCredits + funding);
    }
  }

  Future makeBuyFromPortOffer(String goodsType, int quantity, int totalPrice, [bool quoteConfirmed = false, String requestID = '', String quoteVersion = '']) async {
    if (offerInProgress) {
      return;
    }

    if (game.actionInProgress) {
      return;
    }

    if (quantity == 0) {
      game.showFlushbarMessage(context, 'YOU MUST BUY AT LEAST 1 ITEM.');
      return;
    }

    if (!quoteConfirmed) {
      game.actionInProgress = true;
      app.galaxyManager.getPortTradeQuote(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, goodsType, quantity, true, (quoteResult) {
        game.actionInProgress = false;
        List<String> quote = quoteResult.split('|');
        if (quoteResult.startsWith(ProtocolCodes.FULL_QUOTE) || quoteResult.startsWith(ProtocolCodes.REDUCED_QUOTE)) {
          int maximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
          int total = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
          String reason = quote.length > 5 ? quote[5] : 'LIMIT';
          bool reduced = quoteResult.startsWith(ProtocolCodes.REDUCED_QUOTE);
          String currentQuoteVersion = quote.length > (reduced ? 8 : 7) ? quote[reduced ? 8 : 7] : '';
          if (reduced) {
            app.showSimpleDialog('REDUCED QUOTE', _getReducedQuoteMessage(reason, maximum, total, true), ['BUY MAX', 'CANCEL'], (btn) {
              if (btn == 'BUY MAX' && maximum > 0) {
                makeBuyFromPortOffer(goodsType, maximum, total, true, app.galaxyManager.newEconomicRequestID(), currentQuoteVersion);
              }
            });
          } else {
            makeBuyFromPortOffer(goodsType, quantity, total, true, app.galaxyManager.newEconomicRequestID(), currentQuoteVersion);
          }
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO GET A CURRENT PORT QUOTE.');
        }
      });
      return;
    }

    if (totalPrice > game.player.currentShip.credits) {
      game.showFlushbarMessage(context, 'YOU DO NOT HAVE ENOUGH CREDITS FOR THIS OFFER.');
      return;
    }

    offerInProgress = true;
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.makeBuyFromPortOffer(game.activeGalaxyID, game.player.currentShipID, game.currentSector.portID, game.currentSectorNumber, goodsType, quantity, totalPrice, (result) {
        app.bannerData.clearable = true;
        game.actionInProgress = false;
        offerInProgress = false;

        if (result.startsWith(ProtocolCodes.REDUCED_QUOTE)) {
          List<String> quote = result.split('|');
          int maximum = quote.length > 2 ? int.tryParse(quote[2]) ?? 0 : 0;
          int total = quote.length > 3 ? int.tryParse(quote[3]) ?? 0 : 0;
          String reason = quote.length > 5 ? quote[5] : 'LIMIT';
          app.showSimpleDialog('REDUCED QUOTE', _getReducedQuoteMessage(reason, maximum, total, true), ['BUY MAX', 'CANCEL'], (btn) {
            if (btn == 'BUY MAX' && maximum > 0) {
              makeBuyFromPortOffer(goodsType, maximum, total);
            }
          });
        } else if (result.startsWith(ProtocolCodes.PRICE_CHANGED)) {
          _showRefreshedTradeQuote(result);
        } else if (result.startsWith('-999|')) {
          game.showFlushbarMessage(context, 'OFFER REJECTED.');
        } else if (result == ProtocolCodes.FAILURE) {
          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        } else if (result == ProtocolCodes.INSUFFICIENT_ROOM) {
          game.showFlushbarMessage(context, 'OFFER REJECTED! YOUR SHIP DOES NOT HAVE ENOUGH ROOM.');
        } else if (result == ProtocolCodes.INSUFFICIENT_PORT_ROOM) {
          game.showFlushbarMessage(context, 'OFFER REJECTED! THE PORT DOES NOT HAVE ENOUGH ROOM.');
        } else if (result == ProtocolCodes.INSUFFICIENT_CREDITS) {
          game.showFlushbarMessage(context, 'OFFER REJECTED! YOU DO NOT HAVE ENOUGH CREDITS.');
        } else if (result == ProtocolCodes.INSUFFICIENT_QUANTITY) {
          game.showFlushbarMessage(context, 'OFFER REJECTED! THE PORT DOES NOT HAVE ENOUGH QUANTITY.');
        } else if (result.startsWith('OFFERACCEPTED')) {
          game.showFlushbarMessage(context, 'OFFER ACCEPTED!');

          List<String> accepted = result.split('|');
          int settledQuantity = accepted.length > 3 ? int.tryParse(accepted[3]) ?? quantity : quantity;
          int settledTotal = accepted.length > 4 ? int.tryParse(accepted[4]) ?? totalPrice : totalPrice;
          game.player.alignment += int.parse(accepted[1]);
          game.player.experience += int.parse(accepted[2]);

          _applySuccessfulPortPurchase(goodsType, settledQuantity, settledTotal);
          game.displaySubMode = '';

          final bool refreshQuestsFromServer = goodsType == 'hold' || goodsType == 'shield' || goodsType == 'fighter';
          game.evaluateQuests(game.operationsData['quests'], refreshQuestsFromServer);
          setState(() {});
        } else if (int.tryParse(result) != null) {
          int priceWantedByPort = int.tryParse(result)!;
          app.bannerData.duration = 5000;

          int portPrice = 0;

          if (goodsType == 'fuel') {
            portPrice = port.fuelBuyPrice;
          } else if (goodsType == 'organics') {
            portPrice = port.organicsBuyPrice;
          } else if (goodsType == 'equipment') {
            portPrice = port.equipmentBuyPrice;
          } else if (goodsType == 'hold') {
            portPrice = getPortEquipmentPrice('hold');
          } else if (goodsType == 'shield') {
            portPrice = getPortEquipmentPrice('shield');
          } else if (goodsType == 'fighter') {
            portPrice = getPortEquipmentPrice('fighter');
          }

          double askPriceRatio = priceWantedByPort / (portPrice * offerQuantity);

          offerPercentage = (askPriceRatio * 100).ceilToDouble();

          if (offerPercentage > 200) {
            offerPercentage = 200;
          }

          game.showFlushbarMessage(context, 'OFFER REJECTED! PORT DEMANDS \$' + priceWantedByPort.toString() + '.');
        }

        app.clearBanner();
      }, requestID.isEmpty ? null : requestID, quoteVersion);
    });

    app.showBanner('SUBMITTING PURCHASE OFFER...'); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  Widget getStardockMainMenu() {
    return Container(
      clipBehavior: Clip.none,
      width: app.displayWidth,
      height: app.portraitDisplay ? app.displayHeight * .5 : app.displayHeight * .75,
      alignment: Alignment.topCenter,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              getStardockMainMenuTile('The Hard Luck\nCasino', 'casino'),
              getStardockMainMenuTile('Beetleguse\nSavings', 'bank'),
              getStardockMainMenuTile('Circuit\nEmporium', 'hardwareemporium'),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              getStardockMainMenuTile('Imperial\nPolice HQ', 'policestation', game.player.alignment < 100, 'YOU MUST HAVE ALIGNMENT 100 OR BETTER TO ENTER POLICE HQ'),
              getStardockMainMenuTile('Imperial\nShipyards', 'shipyards'),
              getStardockMainMenuTile('The Rebel\nAndroid', 'tavern'),
            ],
          ),
        ],
      ),
    );
  }

  Widget getStardockMainMenuTile(String name, String key, [bool disabled = false, String disabledMsg = '']) {
    stardockMenuTitles[key] = name;

    return MouseRegion(
      cursor: disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          if (game.actionInProgress) {
            return;
          }

          if (disabled) {
            app.showFlushbarMessage(disabledMsg);
            return;
          }

          if (key == 'casino') {
            game.clearCasinoGame();
            game.display = 'casino';
            game.inCasino = true;
          } else {
            game.displaySubMode = key;
          }

          app.notifier.rebuildGameScreen();
        },
        child: Container(
          width: app.displayHeight * .4 * (app.portraitDisplay ? .55 : 1),
          height: app.displayHeight * .35 * (app.portraitDisplay ? .6 : 1),
          child: Opacity(
            opacity: disabled ? .6 : 1.0,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                SizedBox(
                  width: app.displayHeight * .25 * (app.portraitDisplay ? .6 : 1),
                  height: app.displayHeight * .25 * (app.portraitDisplay ? .6 : 1),
                  child: Image.asset('assets/images/' + key + '.png', fit: BoxFit.fill),
                ),
                Text(name, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getMenuTile(String label, String img, Function clickFn, [bool disabled = false, String disabledMsg = '']) {
    return MouseRegion(
      cursor: disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          if (game.actionInProgress) {
            return;
          }

          if (disabled) {
            app.showFlushbarMessage(disabledMsg);
            return;
          }

          clickFn();
        },
        child: Container(
          width: app.displayHeight * .4,
          height: app.displayHeight * .35,
          child: Opacity(
            opacity: disabled ? .6 : 1.0,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                SizedBox(
                  width: app.displayHeight * .25,
                  height: app.displayHeight * .25,
                  child: Image.asset(img, fit: BoxFit.fill),
                ),
                Text(label, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getStardockLocationMenu() {
    Widget w = Container();

    if (game.displaySubMode == 'hardwareemporium') {
      w = getHardwardEmporiumWidget();
    } else if (game.displaySubMode == 'shipyards') {
      w = getShipyardsMenu();
    } else if (game.displaySubMode == 'shipyardsequipment') {
      w = getShipyardsEquipmentWidget();
    } else if (game.displaySubMode == 'shipyardsships') {
      w = getShipyardsWidget();
    } else if (game.displaySubMode == 'buyinggoods' || game.displaySubMode == 'sellinggoods') {
      w = getGoodsTransactionWidget();
    } else if (game.displaySubMode == 'bank') {
      w = getBankWidget();
    } else if (game.displaySubMode == 'policestation') {
      w = getPoliceHQWidget();
    } else if (game.displaySubMode == 'tavern') {
      w = getTavernWidget();
    } else if (game.displaySubMode == 'dockedships') {
      w = getDockedShipsWidget();
    }

    return ClipRect(
      child: Container(
        width: app.displayWidth,
        height: app.portraitDisplay ? app.displayHeight * .765 : app.displayHeight * .8,
        alignment: Alignment.topCenter,
        child: w,
      ),
    );
  }

  Widget getHardwardEmporiumWidget() {
    List<String> col1Items = [];
    List<String> col2Items = [];

    List<String> itemKeys = game.galaxy.getItemKeyList();
    itemKeys.sort();

    if (app.portraitDisplay) {
      col1Items.addAll(itemKeys);
    } else {
      int half = (itemKeys.length / 2).ceil();

      for (int i = 0; i < half; i++) {
        col1Items.add(itemKeys[i]);
      }

      for (int i = half; i < itemKeys.length; i++) {
        col2Items.add(itemKeys[i]);
      }
    }

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        height: app.displayHeight * 4,
        alignment: Alignment.topCenter,
        child: Row(
          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
          children: [
            getHardwareEmporiumHardwareList(col1Items),
            if (app.landscapeDisplay) getHardwareEmporiumHardwareList(col2Items),
          ],
        ),
      ),
    );
  }

  void showItemPreview(String itemName, String itemDescription, String img) {
    app.showCustomWidgetDialog(
      Container(
        width: app.portraitDisplay ? app.screenWidth * .9 : app.displayHeight * 1.3,
        height: app.portraitDisplay ? app.screenWidth * .9 : app.displayHeight * 1.2,
        padding: EdgeInsets.all(app.standardPadding * 2),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            SizedBox(height: app.standardPadding),
            Text(itemName, style: app.portraitDisplay ? TextStyles.TEXT_XL : TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: app.portraitDisplay ? app.standardPadding * 5 : app.standardPadding),
            SizedBox(
              width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .6,
              height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .6,
              child: Image.asset(img, fit: BoxFit.fill),
            ),
            SizedBox(height: app.portraitDisplay ? app.standardPadding * 5 : app.standardPadding),
            Text(itemDescription, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_SMALL),
            Expanded(child: SizedBox()),
            AppButtonWidget('DONE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: () {
              app.closeDialog();
            }),
            SizedBox(height: app.standardPadding * 2),
          ],
        ),
      ),
      app.displayHeight * 1.3,
      app.displayHeight * 1.2,
    );
  }

  Widget getHardwareEmporiumHardwareList(List<String> items) {
    Map<String, String> itemNameMap = {};
    Map<String, String> itemImageMap = {};

    for (String key in items) {
      String name = StringUtil.formatVariableNameForDisplay(key);
      if (name.startsWith('Item ')) {
        name = name.replaceAll('Item ', '');
      }

      itemNameMap[key] = name;
      itemImageMap[key] = name.toLowerCase().replaceAll(' ', '') + '.png';
    }

    List<String> nonSellableItems = 'itemTrackerRemoval,itemTransportUpgrade,itemTavernAnnouncement,itemReregisterShip,itemReregisterName'.toLowerCase().split(',');
    List<String> hiddenItems = ''.split(','); // things we just don't want user to be able to buy

    items.removeWhere((item) => hiddenItems.contains(item));

    Player player = game.player;
    Ship ship = game.player.currentShip;

    List<Widget> itemRows = [];

    for (String itemKey in items) {
      String img = 'assets/images/' + itemImageMap[itemKey]!;
      String itemName = itemNameMap[itemKey]!;
      int price = game.galaxy.getIntProperty(itemKey);

      if (itemKey == 'itemReregisterShip' && !game.player.currentShip.freeNameChangeUsed) {
        price = 0;
      }

      if (itemKey == 'itemReregisterName' && !game.player.freeNameChangeUsed) {
        price = 0;
      }

      if (itemKey == 'itemCloakingDevice' && game.player.currentShip.hasInventory('crewCaptain')) {
        price = (price * .5).floor();
      }

      Map<String, String> itemDescriptions = {
        'Red Matter Device': 'Obliterate planets or yourself - talk about versatile!',
        'Marker Beacon': 'For when you want to be found, but not too easily.',
        'Cloaking Device': 'Hide and seek champion of the galaxy!\nBecome invisible when activated.',
        'Bloom Missile': 'Real estate development at the speed of light.',
        'Subspace Probe Mini': 'The budget hyperspace scout - saving on CPU power so you can afford it. 5 hop max. Completely random.',
        'Subspace Probe Carbon': 'The capable hyperspace scout - just don\'t expect it\nto win any fights. 5 new sectors.',
        'Subspace Probe Nitro': 'The smart hyperspace scout. 10 new sectors. Wormhole capable.',
        'Subspace Probe Blade': 'The ultimate hyperspace scout for luxury buyers.\n20 new sectors. Wormhole capable.',
        'Planet Scanner': 'Avoid Ion Cannon surprises and know if a planet\nis friend or foe!',
        'Tracking Mine': 'Silent but clingy - a perfect trap for your nosy\ncompetitors.',
        'Sentry Mine': 'The only explosives that come with a \'Do Not Disturb\'\nsign for friends!',
        'Spectrographic Scanner': 'See the galaxy without the pesky space travel.',
        'Gravity Scanner': 'It won\'t show you the enemy, but it\'ll show you\nwhere not to go.',
        'Escape Pod': 'Your \'Plan B\' for when \'Plan A\' turns into \'Plan OMG!\'',
        'Mine Disruptor': 'Turns a minefield into a walk in the park...\nwithout the mines.',
        'Photon Missile': 'Why destroy when you can simply disarm with style?',
        'Reregister Name': 'Because \'Captain Crunch\' was already taken,\nand you need a do-over.',
        'Reregister Ship': 'When your ship name says \'I was young and foolish,\'\nit\'s time for a rebrand.',
        'Ship Scanner': 'Because in space, it\'s not stalking, it\'s strategic\nawareness!',
        'Tracker Removal': 'The only time you\'ll pay to get rid of followers!',
        'Worm Drive': 'Travel so fast, you\'ll beat your own goodbye wave.',
        'Quantum Tunneler': 'Making sure your shortcut doesn\'t become a\nshort circuit!',
        'Nav Sentinel': 'Warns before you warp into danger.\nRequires a Gravity or Spectrographic Scanner.',
      };

      itemRows.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  String itemDescription = itemDescriptions[itemName] ?? 'Description not available';
                  showItemPreview(itemName, itemDescription, img);
                },
                child: SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
                  height: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
                  child: Image.asset(img, fit: BoxFit.fill),
                ),
              ),
            ),
            SizedBox(width: app.standardPadding),
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () {
                  String itemDescription = itemDescriptions[itemName] ?? 'Description not available';
                  showItemPreview(itemName, itemDescription, img);
                },
                child: Container(
                  width: app.portraitDisplay ? app.screenWidth * .2 : app.displayHeight * .4,
                  height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
                  alignment: Alignment.centerLeft,
                  child: Text(itemName, textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                ),
              ),
            ),
            SizedBox(width: app.standardPadding),
            Container(
              width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .2,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: Text(price.toString(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            SizedBox(width: app.standardPadding),
            Container(
              width: app.displayHeight * .175,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: AppButtonWidget(
                'BUY',
                width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
                disabled: player.currentShip.credits < price ||
                    (ship.shipClass.getInventoryItemMax(itemKey) > 0 && ship.getInventoryCount(itemKey, true) >= ship.shipClass.getInventoryItemMax(itemKey)) ||
                    !ship.shipClass.isShipClassAllowedToHaveItem(itemKey) ||
                    (itemKey == 'itemTrackerRemoval' && !ship.trackerAttached) ||
                    (itemKey == 'itemNavSentinel' && (!ship.hasInventory('itemGravityScanner') && !ship.hasInventory('itemSpectrographicScanner'))) ||
                    (itemKey == 'itemGravityScanner' && ship.hasInventory('itemSpectrographicScanner')),
                disabledClickMsg: player.currentShip.credits < price
                    ? 'NOT ENOUGH CREDITS'
                    : (ship.shipClass.getInventoryItemMax(itemKey) > 0 && ship.getInventoryCount(itemKey, true) >= ship.shipClass.getInventoryItemMax(itemKey))
                        ? 'CANNOT HAVE ANY MORE OF THIS ITEM'
                        : !ship.shipClass.isShipClassAllowedToHaveItem(itemKey)
                            ? 'SHIP CLASS IS NOT ALLOWED TO HAVE THIS ITEM'
                            : (itemKey == 'itemTrackerRemoval' && !ship.trackerAttached)
                                ? 'YOU DO NOT HAVE ANY TRACKING MINES ATTACHED TO YOUR HULL'
                                : (itemKey == 'itemNavSentinel' && (!ship.hasInventory('itemGravityScanner') && !ship.hasInventory('itemSpectrographicScanner')))
                                    ? 'REQUIRES GRAVITY OR SPECTROGRAPHIC SCANNER'
                                    : (itemKey == 'itemGravityScanner' && ship.hasInventory('itemSpectrographicScanner'))
                                        ? 'YOU ALREADY HAVE A SPECTROGRAPHIC SCANNER'
                                        : '',
                clickFn: () {
                  if (game.actionInProgress) {
                    return;
                  }

                  buyInventoryItem(itemKey, itemNameMap[itemKey]!, 'assets/images/' + itemImageMap[itemKey]!, price);
                },
              ),
            ),
            Container(
              width: app.displayHeight * .175,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: nonSellableItems.contains(itemKey.toLowerCase())
                  ? Container()
                  : AppButtonWidget(
                      'SELL',
                      width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
                      disabled: ship.getInventoryCount(itemKey) == 0,
                      clickFn: () {
                        if (game.actionInProgress) {
                          return;
                        }

                        sellInventoryItem(itemKey, itemNameMap[itemKey]!, 'assets/images/' + itemImageMap[itemKey]!, 0, (price / 2.0).floor());
                      },
                    ),
            ),
          ],
        ),
      );
    }

    return Container(
      width: app.portraitDisplay ? app.displayWidth * .8 : app.displayWidth * .45,
      height: app.displayHeight * 3,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: itemRows,
      ),
    );
  }

  // State for repo depot items
  Map<String, int> repoItems = {};
  bool repoItemsLoaded = false;

  Widget getRepoDepotWidget() {
    if (!repoItemsLoaded) {
      repoItemsLoaded = true;
      app.galaxyManager.getRepoItems(game.activeGalaxyID).then((items) {
        if (mounted) {
          setState(() {
            repoItems = items;
          });
        }
      });
    }

    if (repoItems.isEmpty) {
      return Container(
        width: app.displayWidth,
        padding: EdgeInsets.all(app.standardPadding * 4),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            SizedBox(height: app.standardPadding * 2),
            Text('"Get \'em while they\'re... slightly used!"', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding * 4),
            Text('NO ITEMS CURRENTLY IN STOCK', style: TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: app.standardPadding),
            Text('Check back later - Deadbeats stay deadbeating like its a subscription service.', style: TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
      );
    }

    List<String> itemKeys = repoItems.keys.toList();
    itemKeys.sort();

    List<String> col1Items = [];
    List<String> col2Items = [];

    if (app.portraitDisplay) {
      col1Items.addAll(itemKeys);
    } else {
      int half = (itemKeys.length / 2).ceil();

      for (int i = 0; i < half; i++) {
        col1Items.add(itemKeys[i]);
      }

      for (int i = half; i < itemKeys.length; i++) {
        col2Items.add(itemKeys[i]);
      }
    }

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        height: app.displayHeight * 4,
        alignment: Alignment.topCenter,
        child: Column(
          children: [
            SizedBox(height: app.standardPadding),
            Text('"Get \'em while they\'re... slightly used!"', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding),
            Text('ALL ITEMS 25% OFF MARKET VALUE!', style: TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: app.standardPadding * 2),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceEvenly,
              children: [
                getRepoDepotItemList(col1Items),
                if (app.landscapeDisplay) getRepoDepotItemList(col2Items),
              ],
            ),
          ],
        ),
      ),
    );
  }

  Widget getRepoDepotItemList(List<String> items) {
    Map<String, String> itemNameMap = {};
    Map<String, String> itemImageMap = {};

    for (String key in items) {
      String name = StringUtil.formatVariableNameForDisplay(key);
      if (name.startsWith('Item ')) {
        name = name.replaceAll('Item ', '');
      }

      itemNameMap[key] = name;
      itemImageMap[key] = name.toLowerCase().replaceAll(' ', '') + '.png';
    }

    Player player = game.player;
    Ship ship = game.player.currentShip;

    List<Widget> itemRows = [];

    for (String itemKey in items) {
      String img = 'assets/images/' + itemImageMap[itemKey]!;
      String itemName = itemNameMap[itemKey]!;
      int marketPrice = game.galaxy.getIntProperty(itemKey);
      int repoPrice = (marketPrice * 0.75).floor();
      int stockCount = repoItems[itemKey] ?? 0;

      itemRows.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            SizedBox(
              width: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
              height: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
              child: Image.asset(img, fit: BoxFit.fill),
            ),
            SizedBox(width: app.standardPadding),
            Container(
              width: app.portraitDisplay ? app.screenWidth * .2 : app.displayHeight * .35,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: Text(itemName, textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
            ),
            SizedBox(width: app.standardPadding),
            Container(
              width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .15,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('\$' + repoPrice.toString(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                  Text('(x' + stockCount.toString() + ')', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XXSMALL),
                ],
              ),
            ),
            SizedBox(width: app.standardPadding),
            Container(
              width: app.displayHeight * .175,
              height: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
              alignment: Alignment.centerLeft,
              child: AppButtonWidget(
                'BUY',
                width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
                disabled: player.currentShip.credits < repoPrice ||
                    (ship.shipClass.getInventoryItemMax(itemKey) > 0 && ship.getInventoryCount(itemKey, true) >= ship.shipClass.getInventoryItemMax(itemKey)) ||
                    !ship.shipClass.isShipClassAllowedToHaveItem(itemKey) ||
                    stockCount <= 0,
                disabledClickMsg: player.currentShip.credits < repoPrice
                    ? 'NOT ENOUGH CREDITS'
                    : (ship.shipClass.getInventoryItemMax(itemKey) > 0 && ship.getInventoryCount(itemKey, true) >= ship.shipClass.getInventoryItemMax(itemKey))
                        ? 'CANNOT HAVE ANY MORE OF THIS ITEM'
                        : !ship.shipClass.isShipClassAllowedToHaveItem(itemKey)
                            ? 'SHIP CLASS IS NOT ALLOWED TO HAVE THIS ITEM'
                            : stockCount <= 0
                                ? 'OUT OF STOCK'
                                : '',
                clickFn: () {
                  if (game.actionInProgress) {
                    return;
                  }

                  buyRepoItem(itemKey, itemNameMap[itemKey]!, 'assets/images/' + itemImageMap[itemKey]!, repoPrice, stockCount);
                },
              ),
            ),
          ],
        ),
      );
    }

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.portraitDisplay ? app.displayWidth * .8 : app.displayWidth * .45,
        height: app.displayHeight * 3,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.start,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: itemRows,
        ),
      ),
    );
  }

  Future buyRepoItem(String itemKey, String itemName, String img, int price, int stockCount) async {
    if (game.actionInProgress) {
      return;
    }

    int maxAmountToBuy = price > 0 ? (game.player.currentShip.credits / price).floor() : 1;

    // Limit by stock
    if (maxAmountToBuy > stockCount) {
      maxAmountToBuy = stockCount;
    }

    // Limit by ship capacity
    if (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) > 0) {
      int totalOnShip = game.player.currentShip.getInventoryCount(itemKey);
      if (maxAmountToBuy > (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) - totalOnShip)) {
        maxAmountToBuy = (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) - totalOnShip);
      }
    }

    if (maxAmountToBuy <= 0) {
      app.showFlushbarMessage('CANNOT BUY ANY MORE OF THIS ITEM');
      return;
    }

    game.customWidgetOverlay = TransactItemWithCountWidget(
      title: 'BUY ' + itemName.toUpperCase() + '\n(MAX: ' + maxAmountToBuy.toString() + '/\$' + price.toString() + ')',
      width: app.portraitDisplay ? app.stageContentWidth * .9 : app.stageContentWidth * .65,
      height: app.stageContentHeight * .55,
      sliderMin: 0,
      sliderMax: maxAmountToBuy,
      img: img,
      itemPrice: price,
      transactMode: 'BUY',
      transactCallbackFn: (btn, cnt) {
        buyRepoItemConfirmed(itemKey, itemName, cnt, price);
      },
    );
    game.showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  Future buyRepoItemConfirmed(String itemKey, String itemName, int amountToBuy, int price) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.buyRepoItem(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.player.currentShip.currentPortID, itemKey, amountToBuy, (result) {
        game.actionInProgress = false;

        if (result == ProtocolCodes.INCORRECT_PRICE) {
          game.showFlushbarMessage(context, 'INCORRECT PRICE FOR ITEM.');
        } else if (result == ProtocolCodes.INVALID_ITEM_FOR_CLASS) {
          game.showFlushbarMessage(context, 'INVALID ITEM FOR THIS SHIP CLASS.');
        } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
          game.showFlushbarMessage(context, 'NOT ENOUGH CREDITS TO PURCHASE THIS ITEM.');
        } else if (result == 'MAXITEMSREACHED') {
          game.showFlushbarMessage(context, 'THIS SHIP CANNOT BUY ANY MORE OF THIS ITEM.');
        } else if (result == ProtocolCodes.ITEM_OUT_OF_STOCK) {
          game.showFlushbarMessage(context, 'ITEM IS OUT OF STOCK.');
        } else if (result == ProtocolCodes.INVALID_PORT_TYPE) {
          game.showFlushbarMessage(context, 'THIS IS NOT A REPO DEPOT.');
        } else if (result != ProtocolCodes.FAILURE && !result.startsWith('DB')) {
          // Parse result: inventoryID|amountBought
          List<String> parts = result.split('|');
          int inventoryID = int.parse(parts[0]);
          int amountBought = parts.length > 1 ? int.parse(parts[1]) : amountToBuy;

          Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);

          if (inv.isValid) {
            inv.count += amountBought;
          } else {
            inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID, '');
            inv.count = amountBought;
            inv.inventoryID = inventoryID;

            game.player.currentShip.inventory.add(inv);
          }

          game.player.currentShip.credits -= (price * amountBought);

          // Update local repo stock
          if (repoItems.containsKey(itemKey)) {
            repoItems[itemKey] = repoItems[itemKey]! - amountBought;
            if (repoItems[itemKey]! <= 0) {
              repoItems.remove(itemKey);
            }
          }

          game.showFlushbarMessage(context, 'PURCHASE SUCCESSFUL!');
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO BUY ITEM.');
        }

        app.clearBanner();
      });
    });

    app.showBanner('BUYING ' + itemName.toUpperCase() + (amountToBuy > 1 ? '(S)' : '') + '...');
  }

  // State for artifact exchange items
  List<Map<String, dynamic>> artifactExchangeItems = [];
  bool artifactExchangeItemsLoaded = false;
  List<Map<String, dynamic>> itemRecoveries = [];
  bool itemRecoveriesLoaded = false;

  bool voidMarketDataLoaded = false;
  Map<String, dynamic> voidMarketData = {};

  Widget getArtifactExchangeWidget() {
    if (!artifactExchangeItemsLoaded) {
      artifactExchangeItemsLoaded = true;
      app.galaxyManager.getArtifactExchangeInventory(game.activeGalaxyID, game.player.currentShipID).then((items) {
        if (mounted) {
          setState(() {
            artifactExchangeItems = items;
          });
        }
      });
    }

    if (!itemRecoveriesLoaded) {
      itemRecoveriesLoaded = true;
      app.galaxyManager.getItemRecoveries(game.activeGalaxyID, game.player.currentShipID).then((items) {
        if (mounted) setState(() => itemRecoveries = items);
      });
    }

    if (artifactExchangeItems.isEmpty && itemRecoveries.isEmpty) {
      return Container(
        width: app.displayWidth,
        padding: EdgeInsets.all(app.standardPadding * 4),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            SizedBox(height: app.standardPadding * 2),
            Text('"The ancient one turns its many eyes toward you..."', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding * 4),
            Text('YOU CARRY NOTHING OF INTEREST', style: TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: app.standardPadding),
            Text('Return when you possess relics of power.', style: TextStyles.DISPLAY_TEXT_SMALL),
          ],
        ),
      );
    }

    List<Widget> artifactRows = [];

    for (Map<String, dynamic> artifact in artifactExchangeItems) {
      String itemKey = artifact['itemKey'] as String;
      int inventoryID = artifact['inventoryID'] as int;
      int sellPrice = artifact['sellPrice'] as int;
      int count = artifact['count'] as int;
      String artifactName = StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Artifact ', '');
      String img = 'assets/images/artifacts/' + itemKey + '.png';

      artifactRows.add(
        Container(
          margin: EdgeInsets.only(bottom: app.standardPadding),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              SizedBox(
                width: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
                height: app.portraitDisplay ? app.screenWidth * .075 : app.displayHeight * .125,
                child: Image.asset(img, fit: BoxFit.fill),
              ),
              SizedBox(width: app.standardPadding),
              Container(
                width: app.portraitDisplay ? app.screenWidth * .25 : app.displayHeight * .35,
                alignment: Alignment.centerLeft,
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(artifactName.toUpperCase(), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                    if (count > 1) Text('x' + count.toString(), textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XXSMALL),
                  ],
                ),
              ),
              SizedBox(width: app.standardPadding),
              Container(
                width: app.portraitDisplay ? app.screenWidth * .15 : app.displayHeight * .2,
                alignment: Alignment.centerLeft,
                child: Text('\$' + NumberFormat('#,##0').format(sellPrice), textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
              ),
              SizedBox(width: app.standardPadding),
              Container(
                width: app.displayHeight * .175,
                alignment: Alignment.centerLeft,
                child: AppButtonWidget(
                  'SELL',
                  width: app.portraitDisplay ? app.screenWidth * .1 : app.displayHeight * .125,
                  clickFn: () {
                    if (game.actionInProgress) {
                      return;
                    }

                    app.showSimpleDialog(
                      'SELL ARTIFACT',
                      'Sell ' + artifactName.toUpperCase() + ' for \$' + NumberFormat('#,##0').format(sellPrice) + '?',
                      ['SELL', 'CANCEL'],
                      (btn) {
                        if (btn == 'SELL') {
                          sellArtifactConfirmed(inventoryID, itemKey, artifactName, sellPrice);
                        }
                      },
                      topLeftImage: img,
                      topRightImage: img,
                    );
                  },
                ),
              ),
            ],
          ),
        ),
      );
    }

    List<Widget> recoveryRows = itemRecoveries.map((recovery) {
      int recoveryID = recovery['RecoveryID'] as int;
      String itemKey = recovery['ItemKey'] as String;
      String details = recovery['ItemDetails'] as String? ?? '';
      int price = recovery['RecoveryPrice'] as int;
      String displayName = itemKey.toLowerCase().startsWith('crew') && details.contains('|')
          ? details.split('|').first
          : StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Artifact ', '');
      return Container(
        margin: EdgeInsets.only(bottom: app.standardPadding),
        child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
          Expanded(child: Text(displayName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_SMALL)),
          Text('\$${NumberFormat('#,##0').format(price)}', style: TextStyles.DISPLAY_TEXT_SMALL),
          SizedBox(width: app.standardPadding),
          AppButtonWidget('RECOVER', clickFn: () async {
            if (game.actionInProgress) return;
            game.actionInProgress = true;
            String result = await app.galaxyManager.purchaseItemRecovery(game.activeGalaxyID, game.player.currentShipID, recoveryID);
            game.actionInProgress = false;
            if (result.startsWith(ProtocolCodes.SUCCESS)) {
              game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
              setState(() { itemRecoveries.removeWhere((r) => r['RecoveryID'] == recoveryID); });
              app.showFlushbarMessage('LOST ITEM RECOVERED.');
            } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
              app.showFlushbarMessage('YOU DO NOT HAVE ENOUGH CREDITS.');
            } else {
              app.showFlushbarMessage('UNABLE TO RECOVER ITEM.');
            }
          }),
        ]),
      );
    }).toList();

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        alignment: Alignment.topCenter,
        child: Column(
          children: [
            SizedBox(height: app.standardPadding),
            Text('"The ancient one turns its many eyes toward you..."', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding),
            Text('SELL YOUR ARTIFACTS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: app.standardPadding * 2),
            Container(
              width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .7,
              child: Column(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: artifactRows,
              ),
            ),
            if (recoveryRows.isNotEmpty) ...[
              SizedBox(height: app.standardPadding * 3),
              Text('RECOVER LOST CREW & ARTIFACTS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
              Text('Recovered items remain available for seven days.', style: TextStyles.DISPLAY_TEXT_SMALL),
              SizedBox(height: app.standardPadding),
              Container(width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .7, child: Column(children: recoveryRows)),
            ],
          ],
        ),
      ),
    );
  }

  Future sellArtifactConfirmed(int inventoryID, String itemKey, String artifactName, int sellPrice) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.sellArtifact(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.player.currentShip.currentPortID, inventoryID, (result) {
        game.actionInProgress = false;

        if (result != ProtocolCodes.FAILURE && result.startsWith(ProtocolCodes.SUCCESS)) {
          List<String> parts = result.split('|');
          int creditsEarned = parts.length > 1 ? int.parse(parts[1]) : sellPrice;

          // Update local ship credits
          game.player.currentShip.credits += creditsEarned;

          // Remove the artifact from local inventory
          Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
          if (inv.isValid) {
            inv.decrementCount(1);
            if (inv.totalCount == 0) {
              game.player.currentShip.inventory.removeWhere((i) => i.inventoryID == inventoryID);
            }
          }

          // Reload the exchange inventory
          artifactExchangeItemsLoaded = false;

          game.operationsDataOutOfDate = true;
          game.showFlushbarMessage(context, 'ARTIFACT SOLD FOR \$' + NumberFormat('#,##0').format(creditsEarned) + '!');
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO SELL ARTIFACT.');
        }

        app.clearBanner();
      });
    });

    app.showBanner('SELLING ' + artifactName.toUpperCase() + '...');
  }

  Widget getVoidMarketWidget() {
    if (game.player.alignment > Constants.VOID_MARKET_ALIGNMENT_THRESHOLD) {
      return Container(
        width: app.displayWidth,
        padding: EdgeInsets.all(app.standardPadding * 4),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            SizedBox(height: app.standardPadding * 2),
            Text('A burst of static rolls across your comms.', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding),
            Text('“Wrong frequency, cleanhands. Move along.”', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red)),
            SizedBox(height: app.standardPadding * 4),
            AppButtonWidget(
              'LEAVE',
              width: app.standardButtonWidth,
              height: app.thinButtonHeight,
              fontSize: (app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : 12) * app.fontSizeRatio,
              clickFn: () {
                app.galaxyManager.launchShip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, 0, (result) {
                  game.player.currentShip.currentPortID = 0;
                  app.notifier.rebuildAll();
                });
              },
            ),
          ],
        ),
      );
    }

    if (!voidMarketDataLoaded) {
      voidMarketDataLoaded = true;
      app.galaxyManager.voidMarketGetData(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber).then((result) {
        if (mounted && result != ProtocolCodes.FAILURE && result.isNotEmpty && !result.startsWith('ERROR')) {
          setState(() {
            voidMarketData = jsonDecode(result);
          });
        }
      });
    }

    if (voidMarketData.isEmpty) {
      return Container(
        padding: EdgeInsets.all(app.standardPadding * 4),
        child: Text('CONNECTING TO THE VOID...', style: TextStyles.DISPLAY_TEXT_SMALL),
      );
    }

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        alignment: Alignment.topCenter,
        child: Column(
          children: [
            SizedBox(height: app.standardPadding),
            Container(
              width: app.portraitDisplay ? app.displayWidth * .4 : app.displayWidth * .15,
              height: app.portraitDisplay ? app.displayWidth * .4 : app.displayWidth * .15,
              child: Image.asset('assets/images/void_market_interior.png', fit: BoxFit.contain),
            ),
            SizedBox(height: app.standardPadding),
            Text('THE VOID MARKET', style: TextStyles.DISPLAY_TEXT_LARGE),
            SizedBox(height: app.standardPadding),
            Text('Where the shadows speak and the cleanhands weep.', style: TextStyles.DISPLAY_TEXT_SMALL),
            SizedBox(height: app.standardPadding * 2),
            if (voidMarketData['tips'] != null && (voidMarketData['tips'] as List).isNotEmpty)
              Container(
                margin: EdgeInsets.symmetric(horizontal: app.standardPadding * 2),
                padding: EdgeInsets.all(app.standardPadding),
                decoration: BoxDecoration(border: Border.all(color: Colors.grey)),
                child: Column(
                  children: [
                    Text('LATEST RUMORS', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    SizedBox(height: app.standardPadding),
                    for (var tip in voidMarketData['tips'])
                      Padding(
                        padding: EdgeInsets.only(bottom: app.standardPadding),
                        child: Text('"${tip['message']}" - ${tip['sourceName']}', style: TextStyles.DISPLAY_TEXT_SMALL),
                      ),
                  ],
                ),
              ),
            SizedBox(height: app.standardPadding * 2),
            AppButtonWidget(
              'LEAVE TIP (\$${Constants.VOID_MARKET_TIP_FEE})',
              width: app.standardButtonWidth * 2,
              height: app.thinButtonHeight,
              fontSize: (app.portraitDisplay ? TextStyles.LARGE_FONT_SIZE : 12) * app.fontSizeRatio,
              clickFn: () {
                app.showTextEntryDialog('LEAVE A RUMOR', '', true, (btn, text) {
                  if (btn == 'SAVE') {
                    game.actionInProgress = true;
                    app.galaxyManager.voidMarketLeaveTip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, text, true).then((result) {
                      game.actionInProgress = false;
                      if (result == ProtocolCodes.SUCCESS) {
                        game.player.currentShip.credits -= Constants.VOID_MARKET_TIP_FEE;
                        voidMarketDataLoaded = false;
                        app.notifier.rebuildStage();
                      } else {
                        app.showFlushbarMessage('NOT ENOUGH CREDITS');
                      }
                    });
                  }
                }, maxLength: Constants.VOID_MARKET_TIP_MAX_LENGTH);
              },
            ),
          ],
        ),
      ),
    );
  }

  Future buyInventoryItem(String itemKey, String itemName, String img, int price) async {
    if (game.actionInProgress) {
      return;
    }

    int maxAmountToBuy = price > 0 ? (game.player.currentShip.credits / price).floor() : 1;

    if (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) > 0) {
      int totalOnShip = game.player.currentShip.getInventoryCount(itemKey);

      if (itemKey == 'itemSentryMine' || itemKey == 'itemTrackingMine') {
        totalOnShip = game.player.currentShip.getInventoryCount(itemKey);
      }

      if (maxAmountToBuy > (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) - totalOnShip)) {
        maxAmountToBuy = (game.player.currentShip.shipClass.getInventoryItemMax(itemKey) - totalOnShip);
      }
    }

    if (maxAmountToBuy <= 0) {
      app.showFlushbarMessage('CANNOT BUY ANY MORE OF THIS ITEM');
      return;
    }

    List<String> restrictedItems = 'itemTrackerRemoval,itemTransportUpgrade,itemTavernAnnouncement,itemReregisterShip,itemReregisterName'.toLowerCase().split(',');
    bool restrictedItem = restrictedItems.contains(itemKey.toLowerCase());

    if (itemKey == 'itemReregisterShip') {
      reRegisterShip();
    } else if (itemKey == 'itemReregisterName') {
      reRegisterName();
    } else {
      game.customWidgetOverlay = TransactItemWithCountWidget(
        title: 'BUY ' + itemName.toUpperCase() + (restrictedItem ? '' : '\n(MAX: ' + maxAmountToBuy.toString() + '/\$' + price.toString() + ')'),
        width: app.portraitDisplay ? app.stageContentWidth * .9 : app.stageContentWidth * .65,
        height: app.stageContentHeight * .55,
        sliderMin: 0,
        sliderMax: restrictedItem ? 1 : maxAmountToBuy,
        img: img,
        itemPrice: price,
        transactMode: 'BUY',
        transactCallbackFn: (btn, cnt) {
          buyInventoryItemConfirmed(itemKey, itemName, '', cnt, price, false);
        },
      );
      game.showingCustomWidgetOverlay = true;
      app.notifier.rebuildGameScreen();
    }
  }

  Future buyInventoryItemConfirmed(String itemKey, String itemName, String itemDetails, int amountToBuy, int price, bool hireMode) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      if (itemKey == 'itemTrackerRemoval') {
        app.galaxyManager.removeTrackingMine(game.activeGalaxyID, game.player.currentShipID, (result) {
          game.actionInProgress = false;

          if (result == ProtocolCodes.SUCCESS) {
            game.player.currentShip.trackerAttached = false;
            game.player.currentShip.trackerOwningPlayerID = 0;
            game.player.currentShip.trackerOwningCorporationID = 0;
            game.player.currentShip.credits -= game.galaxy.getIntProperty('itemTrackerRemoval');
          }

          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        });
      } else {
        app.galaxyManager.buyInventoryItem(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.player.currentShip.currentPortID, itemKey, itemDetails, amountToBuy, (result) {
          game.actionInProgress = false;

          if (result == ProtocolCodes.INCORRECT_PRICE) {
            game.showFlushbarMessage(context, 'INCORRECT PRICE FOR ITEM.');
          } else if (result == ProtocolCodes.INVALID_ITEM_FOR_CLASS) {
            game.showFlushbarMessage(context, 'INVALID ITEM FOR THIS SHIP CLASS.');
          } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
            game.showFlushbarMessage(context, 'NOT ENOUGH CREDITS TO PURCHASE THIS ITEM.');
          } else if (result == 'MAXITEMSREACHED') {
            game.showFlushbarMessage(context, 'THIS SHIP CANNOT BUY ANY MORE OF THIS ITEM.');
          } else if (result != ProtocolCodes.FAILURE) {
            int inventoryID = int.parse(result);

            Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);

            if (inv.isValid) {
              inv.count += amountToBuy;
            } else {
              inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID, hireMode ? itemDetails : '');
              inv.count = amountToBuy;
              inv.inventoryID = inventoryID;

              game.player.currentShip.inventory.add(inv);
            }

            game.player.currentShip.credits -= (price * amountToBuy);

            if (hireMode) {
              port.mercs = port.mercs.replaceAll('|0', '|' + game.activePlayerID.toString()); // this will stop us from buying anything else
            }

            game.showFlushbarMessage(context, hireMode ? 'HIRE SUCCESSFUL!' : 'PURCHASE SUCCESSFUL!');
          } else {
            game.showFlushbarMessage(context, hireMode ? 'UNABLE TO HIRE MERC.' : 'UNABLE TO BUY ITEM.');
          }

          game.evaluateQuests(game.operationsData['quests'], true);
          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        });
      }
    });

    app.showBanner((hireMode ? 'HIRING ' : 'BUYING ') + itemName.toUpperCase() + (amountToBuy > 1 ? '(S)' : '') + '...'); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  Future sellInventoryItem(String itemKey, String itemName, String img, int inventoryID, int price) async {
    if (game.actionInProgress) {
      return;
    }

    Inventory inv = inventoryID > 0 ? game.player.currentShip.getInventoryItemByID(inventoryID) : game.player.currentShip.getInventoryItem(itemKey);

    if (inv.isValid && inv.totalCount > 0) {
      game.customWidgetOverlay = TransactItemWithCountWidget(
        title: 'SELL ' + itemName + ' ' + (app.portraitDisplay ? '\n' : '') + '(MAX: ' + inv.totalCount.toString() + '/\$' + price.toString() + ')',
        width: app.portraitDisplay ? app.stageContentWidth * .9 : app.stageContentWidth * .65,
        height: app.stageContentHeight * .55,
        sliderMin: 0,
        sliderMax: inv.totalCount,
        img: img,
        itemPrice: price,
        transactMode: 'SELL',
        transactCallbackFn: (btn, cnt) {
          sellInventoryItemConfirmed(itemName, inv.inventoryID, cnt, price);
        },
      );
      game.showingCustomWidgetOverlay = true;
      app.notifier.rebuildGameScreen();
    } else {
      game.showFlushbarMessage(context, 'INVALID INVENTORY ITEM.');
    }
  }

  Future sellInventoryItemConfirmed(String itemName, int inventoryID, int amountToSell, int price) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.sellInventoryItem(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, game.player.currentShip.currentPortID, inventoryID, amountToSell, (result) {
        game.actionInProgress = false;

        if (result == ProtocolCodes.INVALID_ITEM) {
          game.showFlushbarMessage(context, 'INVALID ITEM.');
        } else if (result == ProtocolCodes.INVALID_QUANTITY) {
          game.showFlushbarMessage(context, 'INVALID QUANTITY.');
        } else if (result == ProtocolCodes.SUCCESS) {
          Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
          inv.decrementCount(amountToSell);

          if (inv.totalCount == 0) {
            game.player.currentShip.removeInventory(inventoryID);
          }

          game.player.currentShip.credits += (price * amountToSell);
          game.showFlushbarMessage(context, 'ITEM SOLD');
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO SELL ITEM.');
        }

        app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
      });
    });

    app.showBanner('SELLING ' + itemName.toUpperCase() + (amountToSell > 1 ? '(S)' : '') + '...'); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  void reRegisterShip() {
    app.showTextEntryDialog('ENTER NEW NAME FOR SHIP:', game.player.currentShip.shipName, true, (btn, val) {
      if (btn == 'DONE') {
        if (val.toLowerCase() != game.player.currentShip.shipName.toLowerCase()) {
          game.actionInProgress = true;

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.reRegisterShip(game.activeGalaxyID, game.player.currentShipID, val, (result) {
              game.actionInProgress = false;

              if (result == ProtocolCodes.NAME_ALREADY_EXISTS) {
                app.showFlushbarMessage('NAME ALREADY TAKEN');
              } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
                app.showFlushbarMessage('NOT ENOUGH CREDITS');
              } else if (result == ProtocolCodes.SUCCESS) {
                game.player.currentShip.shipName = val;

                if (game.player.currentShip.freeNameChangeUsed) {
                  game.player.currentShip.credits -= game.galaxy.getIntProperty('itemReregisterShip');
                } else {
                  game.player.currentShip.freeNameChangeUsed = true;
                }
                app.showFlushbarMessage('SHIP RE-REGISTERED!');
              } else {
                app.showFlushbarMessage('UNABLE TO RE-REGISTER SHIP');
              }

              app.clearBanner();
            });
          });

          app.showBanner('RE-REGISTERING SHIP...');
        } else {
          app.showFlushbarMessage('SHIP NAME MUST BE DIFFERENT');
        }
      }
    });
  }

  void reRegisterName() {
    app.showTextEntryDialog('ENTER NEW PLAYER NAME:', game.player.playerName, true, (btn, val) {
      if (btn == 'DONE') {
        if (val.toLowerCase() != game.player.playerName.toLowerCase()) {
          game.actionInProgress = true;

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.reRegisterName(game.activeGalaxyID, game.player.currentShipID, val, (result) {
              game.actionInProgress = false;

              if (result == ProtocolCodes.NAME_ALREADY_EXISTS) {
                app.showFlushbarMessage('NAME ALREADY TAKEN');
              } else if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
                app.showFlushbarMessage('NOT ENOUGH CREDITS');
              } else if (result == ProtocolCodes.SUCCESS) {
                game.player.playerName = val;

                if (game.player.freeNameChangeUsed) {
                  game.player.currentShip.credits -= game.galaxy.getIntProperty('itemReregisterName');
                } else {
                  game.player.freeNameChangeUsed = true;
                }
                app.showFlushbarMessage('PLAYER NAME RE-REGISTERED!');
              } else {
                app.showFlushbarMessage('UNABLE TO RE-REGISTER SHIP');
              }

              app.clearBanner();
            });
          });

          app.showBanner('RE-REGISTERING PLAYER...');
        } else {
          app.showFlushbarMessage('PLAYER NAME MUST BE DIFFERENT');
        }
      }
    });
  }

  Widget getPityShipBanner() {
    if (!game.player.qualifiesForPityShip(game.player.currentShip)) {
      return SizedBox.shrink();
    }

    ShipClass? pulseExplorer;
    for (ShipClass sc in game.shipClasses.values) {
      if (sc.key == 'pulseexplorer') {
        pulseExplorer = sc;
        break;
      }
    }

    if (pulseExplorer == null || !pulseExplorer.isValid) {
      return SizedBox.shrink();
    }

    return Container(
      width: app.displayWidth * .95,
      margin: EdgeInsets.only(bottom: app.standardPadding),
      padding: EdgeInsets.all(app.standardPadding),
      decoration: BoxDecoration(
        border: Border.all(color: Colors.orange, width: 2),
      ),
      child: Column(
        children: [
          Text('ESCAPE POD RELIEF', style: TextStyles.DISPLAY_TEXT_MEDIUM, textAlign: TextAlign.center),
          SizedBox(height: app.standardPadding * .5),
          Text('Claim a FREE Pulse Explorer (10 holds, 10 fighters, 10 shields). No credits or trade-in required.', style: TextStyles.DISPLAY_TEXT_SMALL, textAlign: TextAlign.center),
          SizedBox(height: app.standardPadding),
          AppButtonWidget(
            'CLAIM FREE PULSE EXPLORER',
            width: app.wideButtonWidth,
            height: app.standardButtonHeight,
            clickFn: () => buyShip(pulseExplorer!),
          ),
        ],
      ),
    );
  }

  Widget getShipyardsWidget() {
    List<String> col1Items = [];
    List<String> col2Items = [];

    List<ShipClass> shipClasses = game.shipClasses.values.toList();

    shipClasses.removeWhere((sc) => !sc.purchasable || sc.key == 'escapepod'); // escape pods are ship inventory items, but we need them as ship classes for when a player ends up in one

    List<String> shipClassNames = [];
    for (ShipClass sc in shipClasses) {
      shipClassNames.add(sc.name);
    }
    shipClassNames.sort();

    int half = (shipClassNames.length / 2).ceil();

    if (app.portraitDisplay) {
      col1Items.addAll(shipClassNames);
    } else {
      for (int i = 0; i < half; i++) {
        col1Items.add(shipClassNames[i]);
      }

      for (int i = half; i < shipClassNames.length; i++) {
        col2Items.add(shipClassNames[i]);
      }
    }

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        height: app.displayHeight * 4,
        alignment: Alignment.topCenter,
        child: Column(
          children: [
            getPityShipBanner(),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceEvenly,
              children: [
                getShipsForPurchaseList(col1Items),
                if (app.landscapeDisplay) getShipsForPurchaseList(col2Items),
              ],
            ),
          ],
        ),
      ),
    );
  }

  Widget getShipyardsMenu() {
    return Container(
      clipBehavior: Clip.none,
      width: app.displayWidth,
      height: app.portraitDisplay ? app.displayHeight * .5 : app.displayHeight * .75,
      alignment: Alignment.topCenter,
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceEvenly,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          getMenuTile(
            'Buy Fighters/\nShields/Holds',
            'assets/images/shipyards.png',
            () {
              game.displaySubMode = 'shipyardsequipment';
              app.notifier.rebuildGameScreen();
            },
          ),
          getMenuTile(
            'Buy/Sell\nShips',
            'assets/images/shipyards.png',
            () {
              game.displaySubMode = 'shipyardsships';
              app.notifier.rebuildGameScreen();
            },
          ),
        ],
      ),
    );
  }

  Widget getShipyardsEquipmentWidget() {
    double colWidth = app.portraitDisplay ? app.screenWidth * .145 : app.displayHeight * .25;

    return SingleChildScrollView(
      scrollDirection: Axis.vertical,
      child: Container(
        width: app.displayWidth,
        height: app.displayHeight,
        alignment: Alignment.topCenter,
        padding: app.portraitDisplay
            ? EdgeInsets.fromLTRB(app.displayWidth * .015, 0, app.displayWidth * .015, 0)
            : EdgeInsets.fromLTRB(app.displayWidth * .05, 0, app.displayWidth * .05, 0),
        child: Table(
          defaultVerticalAlignment: TableCellVerticalAlignment.middle,
          columnWidths: {
            0: FixedColumnWidth(colWidth),
            1: FixedColumnWidth(1.0),
            2: FixedColumnWidth(colWidth),
            3: FixedColumnWidth(1.0),
            4: FixedColumnWidth(colWidth),
            5: FixedColumnWidth(1.0),
            6: FixedColumnWidth(colWidth),
            7: FixedColumnWidth(1.0),
            8: FixedColumnWidth(colWidth),
            9: FixedColumnWidth(1.0),
            10: FixedColumnWidth(colWidth),
          },
          children: [
            getGoodsTableHeaderRow(),
            getGoodsTableRow('hold', 'Holds', -1, 0, getPortEquipmentPrice('hold'), game.player.currentShip.totalHolds, false, true, true, false),
            getGoodsTableRow('shield', 'Shields', -1, 0, getPortEquipmentPrice('shield'), game.player.currentShip.shields, false, true, false, false),
            getGoodsTableRow('fighter', 'Fighters', -1, 0, getPortEquipmentPrice('fighter'), game.player.currentShip.fighters, false, true, false, true),
          ],
        ),
      ),
    );
  }

  Widget getShipsForPurchaseList(List<String> shipNames) {
    Player player = game.player;

    Map<String, int> shipCostMap = {};
    Map<String, ShipClass> shipClassNameMap = {};

    List<String> nonBuyableShips = 'Escape Pod'.split(',');

    for (String shipName in shipNames) {
      if (nonBuyableShips.contains(shipName)) {
        continue;
      }

      ShipClass sc = game.shipClasses.values.firstWhere((sc) => sc.name == shipName, orElse: () => ShipClass());
      if (!sc.purchasable) {
        continue;
      }

      int shipBaseCost = sc.shipBaseCost;

      if (player.qualifiesForPityShip(player.currentShip) && sc.key == 'pulseexplorer') {
        shipBaseCost = 0;
      }

      shipCostMap[shipName] = shipBaseCost;
      shipClassNameMap[shipName] = sc;
    }

    return Container(
      width: app.portraitDisplay ? app.displayWidth * .9 : app.displayWidth * .45,
      height: app.displayHeight * 3,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (String shipName in shipNames)
            Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      ShipClass sc = shipClassNameMap[shipName]!;
                      game.showShipPreview(sc);
                    },
                    child: Container(
                      width: app.displayHeight * .1,
                      height: app.displayHeight * .1,
                      decoration: BoxDecoration(
                        border: Border.all(width: 1.0, color: Colors.white54),
                      ),
                      child: Image.asset('assets/images/ships/' + shipClassNameMap[shipName]!.key + '.png', fit: BoxFit.fill),
                    ),
                  ),
                ),
                SizedBox(width: app.standardPadding),
                MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      ShipClass sc = shipClassNameMap[shipName]!;
                      game.showShipPreview(sc);
                    },
                    child: Container(
                      width: app.portraitDisplay ? app.screenWidth * .3 : app.displayHeight * .6,
                      height: app.displayHeight * .125,
                      alignment: Alignment.centerLeft,
                      child: Text(shipName, textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL),
                    ),
                  ),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayHeight * .2,
                  height: app.displayHeight * .125,
                  alignment: Alignment.centerLeft,
                  child: Text(
                    shipCostMap[shipName]! == 0 && player.qualifiesForPityShip(player.currentShip) && shipClassNameMap[shipName]!.key == 'pulseexplorer' ? 'FREE' : shipCostMap[shipName]!.toString(),
                    textAlign: TextAlign.left,
                    style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                  ),
                ),
                SizedBox(width: app.standardPadding),
                Container(
                  width: app.displayHeight * .175,
                  height: app.displayHeight * .125,
                  alignment: Alignment.centerLeft,
                  child: AppButtonWidget(
                    'BUY',
                    width: app.portraitDisplay ? app.narrowButtonWidth : app.narrowButtonWidth,
                    height: app.portraitDisplay ? app.thinButtonHeight : app.thinButtonHeight * .7,
                    disabled: ((player.currentShip.credits + (player.currentShip.shipClass.shipBaseCost * .5)) < shipCostMap[shipName]!) ||
                        (!game.player.commissioned && shipName == 'Imperial Sovereign') ||
                        (shipName == 'Executive Leviathan' && (game.player.corporationID == 0 || game.player.corporation?.owningPlayerID != game.activePlayerID)) ||
                        !shipClassNameMap[shipName]!.purchasable,
                    disabledClickMsg: ((player.currentShip.credits + (player.currentShip.shipClass.shipBaseCost * .5)) < shipCostMap[shipName]!)
                        ? 'NOT ENOUGH CREDITS'
                        : (!game.player.commissioned && shipName == 'Imperial Sovereign')
                            ? 'ONLY COMMISSIONED OFFICERS CAN BUY THIS SHIP'
                            : (shipName == 'Executive Leviathan' && (game.player.corporation?.owningPlayerID != game.activePlayerID))
                                ? 'ONLY CORPORATION OWNERS CAN BUY EXECUTIVE LEVIATHAN'
                                : !shipClassNameMap[shipName]!.purchasable
                                    ? 'THIS SHIP CANNOT BE PURCHASED'
                                    : '',
                    clickFn: () {
                      if (game.actionInProgress) {
                        return;
                      }

                      buyShip(shipClassNameMap[shipName]!);
                    },
                  ),
                ),
              ],
            ),
        ],
      ),
    );
  }

  Future buyShip(ShipClass shipClass) async {
    if (game.actionInProgress) {
      return;
    }

    if (shipClass.key == 'imperialsovereign' && !game.player.commissioned) {
      game.showFlushbarMessage(context, 'YOU ARE NOT A COMMISSIONED OFFICER');
      return;
    }

    if (shipClass.key == 'executiveleviathan' && (game.player.corporationID == 0 || game.player.corporation?.owningPlayerID != game.activePlayerID)) {
      game.showFlushbarMessage(context, 'YOU DO NOT OWN A CORPORATION');
      return;
    }

    if (!shipClass.purchasable) {
      game.showFlushbarMessage(context, 'THIS SHIP CLASS CANNOT BE PURCHASED');
      return;
    }

    String msg = '';
    List<String> buttons = [];
    int tradeInValue = (game.player.currentShip.shipClass.shipBaseCost * .5).floor();

    msg = 'CURRENT CREDITS: \$' + game.player.currentShip.credits.toString();

    int shipBaseCost = shipClass.shipBaseCost;

    if (game.player.qualifiesForPityShip(game.player.currentShip) && shipClass.key == 'pulseexplorer') {
      shipBaseCost = 0;
    }

    msg += '\nPRICE: \$' + shipBaseCost.toString();

    if (game.player.currentShip.credits >= shipBaseCost) {
      buttons.add('BUY');
    } else {
      buttons.add('BUYDISABLED');
    }

    msg += '\nTRADE-IN: \$' + tradeInValue.toString();

    if (game.player.currentShip.credits + tradeInValue >= shipBaseCost) {
      buttons.add('BUY WITH TRADE-IN');
    } else {
      buttons.add('BUY WITH TRADE-INDISABLED');
    }

    buttons.add('NO');

    app.showSimpleDialog('CONFIRM', msg, buttons, (btn) {
      if (btn == 'BUY' || btn == 'BUY WITH TRADE-IN') {
        bool withTradeIn = btn == 'BUY WITH TRADE-IN';
        app.showSimpleDialog('TRANSFER ITEMS', 'Transfer cargo and inventory to new ship?', ['YES', 'NO'], (transferBtn) {
          if (transferBtn == 'YES') {
            buyShipConfirmed(shipClass, withTradeIn, true);
          } else if (transferBtn == 'NO') {
            buyShipConfirmed(shipClass, withTradeIn, false);
          }
        }, useDialog2: true);
      }
    }, topLeftImage: shipClass.getImage('', false), topRightImage: shipClass.getImage('', false), imageBorderColor: Colors.white54);
  }

  Future buyShipConfirmed(ShipClass newShipClass, bool withTradeIn, bool transferItems) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.buyShip(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, newShipClass.key, withTradeIn, transferItems, (result) async {
        game.actionInProgress = false;
        app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue

        int shipBaseCost = newShipClass.shipBaseCost;

        if (game.player.qualifiesForPityShip(game.player.currentShip) && newShipClass.key == 'pulseexplorer') {
          shipBaseCost = 0;
        }

        if (result == ProtocolCodes.NOT_ENOUGH_CREDITS) {
          game.showFlushbarMessage(context, 'NOT ENOUGH CREDITS!');
        } else if (result != ProtocolCodes.FAILURE) {
          if (withTradeIn) {
            int tradeInAmount = (game.player.currentShip.shipClass.shipBaseCost * .5).floor();
            game.player.currentShip.credits += tradeInAmount;
            game.player.currentShip.credits -= shipBaseCost;
            game.player.currentShip.piloted = false;
            game.currentSectorShips.where((s) => s.shipID == game.player.currentShipID).toList()[0].piloted = false;

            // remove the old ship
            game.currentSectorShips.removeWhere((s) => s.shipID == game.player.currentShipID);
            game.player.removeShipByID(game.player.currentShipID);
          } else {
            // The non-trade-in purchase leaves the existing ship commanded. Refresh
            // it from the server because credits/cargo may have moved to the parked
            // replacement according to the transfer-items choice.
            Ship ship = await app.galaxyManager.getPlayerShip(game.activeGalaxyID, game.player.currentShipID);
            game.player.ships[ship.shipID] = ship;
            int idx = game.currentSectorShips.indexWhere((s) => s.shipID == game.player.currentShipID);
            game.currentSectorShips[idx] = ship;
          }

          dynamic d = jsonDecode(result);
          Ship newShip = Ship.fromJson(d);
          port.currentShipID = withTradeIn ? newShip.shipID : game.player.currentShipID;

          game.player.ships[newShip.shipID] = newShip;
          if (withTradeIn) {
            game.player.currentShipID = newShip.shipID;
          }
          game.currentSectorShips.add(newShip);
          game.operationsDataOutOfDate = true;
        } else {
          game.showFlushbarMessage(context, 'UNABLE TO BUY SHIP.');
        }

        app.notifier.rebuildGameScreen();
      });
    });

    app.showBanner('BUYING ' + newShipClass.name.toUpperCase() + '...', 0, false); // NOTE: showBanner schedules a rebuildAll in the queue
  }

  Widget getDockedShipsWidget() {
    List<List<Widget>> shipRows = [];

    double shipSize = app.portraitDisplay ? app.displayWidth * .15 : app.displayHeight * .2;

    List<Ship> shipsAtPort = game.currentSectorShips.where((s) => port.portID > 0 && s.currentPortID == port.portID).toList();

    int shipsPerRow = app.portraitDisplay ? 3 : (shipsAtPort.length / 2.0).ceil();

    if (shipsPerRow > 4) {
      shipSize = shipSize * (4 / shipsPerRow);
    }

    if (shipsAtPort.length <= 14 && app.landscapeDisplay) {
      List<Widget> shipRow = [];
      for (int i = 0; i < 7 && i < shipsAtPort.length; i++) {
        shipRow.add(ShipTileWidget(shipsAtPort[i], shipSize, showOwningPlayerName: true, showBorderAroundPilotedShip: true));
      }
      shipRows.add(shipRow);

      shipRow = [];
      for (int i = 7; i < 14 && i < shipsAtPort.length; i++) {
        shipRow.add(ShipTileWidget(shipsAtPort[i], shipSize, showOwningPlayerName: true, showBorderAroundPilotedShip: true));
      }
      shipRows.add(shipRow);
    } else {
      List<Widget> shipRow = [];
      for (int i = 0; i < shipsPerRow && i < shipsAtPort.length; i++) {
        shipRow.add(ShipTileWidget(shipsAtPort[i], shipSize, showOwningPlayerName: true, showBorderAroundPilotedShip: true));
      }
      shipRows.add(shipRow);

      shipRow = [];
      for (int i = shipsPerRow; i < (shipsPerRow * 2) && i < shipsAtPort.length; i++) {
        shipRow.add(ShipTileWidget(shipsAtPort[i], shipSize, showOwningPlayerName: true, showBorderAroundPilotedShip: true));
      }
      shipRows.add(shipRow);

      shipRow = [];
      for (int i = shipsPerRow * 2; i < (shipsPerRow * 3) && i < shipsAtPort.length; i++) {
        shipRow.add(ShipTileWidget(shipsAtPort[i], shipSize, showOwningPlayerName: true, showBorderAroundPilotedShip: true));
      }
      shipRows.add(shipRow);
    }

    return Container(
      width: app.displayWidth * .9,
      height: app.displayHeight * .8,
      alignment: Alignment.center,
      child: SingleChildScrollView(
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            for (List<Widget> shipRow in shipRows)
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  for (Widget w in shipRow) w,
                ],
              ),
          ],
        ),
      ),
    );
  }

  /// Maps [grantcommission] server responses to a player-visible flushbar (see [ProtocolCodes] GRANTCOMMISSION_*).
  String _messageForGrantCommissionResult(String result) {
    switch (result) {
      case ProtocolCodes.GRANTCOMMISSION_NO_PLAYER:
        return 'COMMISSION DENIED: COULD NOT LOAD YOUR PLAYER ON THE SERVER. TRY RE-ENTERING THE GALAXY.';
      case ProtocolCodes.GRANTCOMMISSION_NO_SHIP:
        return 'COMMISSION DENIED: NO CURRENT SHIP ON RECORD. SWITCH SHIP OR RE-DOCK.';
      case ProtocolCodes.GRANTCOMMISSION_NO_SECTOR:
        return 'COMMISSION DENIED: SERVER COULD NOT LOAD THIS SECTOR FOR YOUR POSITION.';
      case ProtocolCodes.GRANTCOMMISSION_NOT_DOCKED:
        return 'COMMISSION DENIED: SERVER DOES NOT SEE YOU DOCKED HERE (SECTOR/PORT OUT OF SYNC). LEAVE PORT AND DOCK AGAIN.';
      case ProtocolCodes.GRANTCOMMISSION_NOT_STARDOCK:
        return 'COMMISSION DENIED: IMPERIAL COMMISSION IS ONLY GRANTED AT A STARDOCK (GALACTIC HUB).';
      case ProtocolCodes.GRANTCOMMISSION_LOW_ALIGNMENT:
        return 'COMMISSION DENIED: YOUR ALIGNMENT IS BELOW 500 ON THE SERVER.';
      case ProtocolCodes.SESSION_EXPIRED:
        return 'COMMISSION DENIED: SESSION EXPIRED. PLEASE LOG IN AGAIN.';
      case ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE:
        return 'COMMISSION DENIED: NO SERVER CONNECTION.';
      case ProtocolCodes.FAILURE:
        return 'COMMISSION DENIED: SERVER ERROR OR GENERIC FAILURE.';
      default:
        return 'COMMISSION DENIED: UNEXPECTED RESPONSE ($result).';
    }
  }

  Widget getPoliceHQWidget() {
    return Container(
      width: app.displayWidth * .9,
      height: app.displayHeight * .8,
      alignment: Alignment.center,
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          getMenuTile('ACTIVE\nBOUNTY LIST', 'assets/images/policebountylist.png', () {
            app.showCustomWidgetDialog(BountyListWidget(false, true), app.stageContentWidth * .8, app.stageContentHeight * .8);
          }),
          SizedBox(width: app.standardPadding * 4),
          getMenuTile('POST\nNEW BOUNTY', 'assets/images/policepostbounty.png', () {
            app.showCustomWidgetDialog(PostBountyWidget(false, true), app.stageContentWidth * .8, app.stageContentHeight * .8);
          }),
          SizedBox(width: app.standardPadding * 4),
          getMenuTile(game.player.commissioned ? 'COMMISSIONED\nOFFICER!' : 'APPLY FOR\nCOMMISSION', game.player.commissioned ? 'assets/images/borderedbadge2.png' : 'assets/images/borderedbadge1.png', () {
            attemptCommission();
          }),
        ],
      ),
    );
  }

  void attemptCommission() async {
    // Make this method async to await the getCommissionStatusText result
    if (game.player.commissioned || game.player.alignment < 500) {
      String text = 'You are already a commissioned officer!';

      if (game.player.alignment < 500) {
        text = 'The Command Marshal eyes you with a steely gaze and deems you unprepared for the honor.\n\n"Adhere to the statutes of the galaxy and vanquish greater threats!\n\nYou need 500 alignment before we\'ll even consider your application."';
      }

      app.showSimpleDialog('WARNING!', text, ['OK'], (_) {}, type: 'mediumLandscapeDialog');
    } else {
      game.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.grantCommission(game.activeGalaxyID, (result) {
          game.actionInProgress = false;

          // Check the result and return the appropriate widget
          if (result == ProtocolCodes.SUCCESS) {
            game.player.commissioned = true;
            if (game.player.alignment < 1000) {
              game.player.alignment = 1000;
            }

            app.showSimpleDialog('RESULTS!', 'Congratulations on joining the Imperial elite!\n\nContinue performing good deeds and vanquishing evil, and you\'ll have a bright future ahead of you.', ['OK'], (_) {}, type: 'mediumLandscapeDialog');
          } else {
            app.showFlushbarMessage(_messageForGrantCommissionResult(result));
          }

          app.clearBanner();
        });
      });

      app.showBanner('APPLYING FOR COMMISSION...');
    }
  }

  Future sendQuickMailMessage(int playerID, String playerName) async {
    app.showCustomWidgetDialog(ComposeEmailWidget(null, '', playerName), app.displayWidth * .9, app.screenHeight * .8, false);
  }

  Future sendQuickChatMessage(int playerID, String playerName) async {
    app.showTextEntryDialog('SEND MESSAGE TO ' + playerName.toUpperCase() + ':', '[MESSAGE]', true, (btn, txt) {
      if (btn == 'DONE') {
        if (txt != '[MESSAGE]') {
          ChatMessage msg = ChatMessage();

          DateFormat dfTime = DateFormat('HH:mm:ss');

          msg.msgID = game.lastChatMessageSeen + 1; // give the message a temp id until we get a new one
          msg.fromPlayerID = game.activePlayerID;
          msg.toPlayerID = playerID;
          msg.fromPlayerName = game.player.playerName;
          msg.toPlayerName = playerName;
          msg.text = txt;
          msg.createDateString = dfTime.format(DateTime.now());

          game.privateChatMessages.add(msg);

          game.currentPMPlayerID = playerID;
          game.currentPMPlayerName = playerName;
          game.globalRadioMode = false;

          app.galaxyManager.sendChatMessage(game.activeGalaxyID, game.activeGalaxyID, playerID, txt, (result) {
            if (result != ProtocolCodes.FAILURE) {
              app.showFlushbarMessage('MESSAGE SENT');
            }
          });
        }
      }
    }, maxLength: 100, useDialog2: true);
  }

  List<Widget> getTavernMessageWidgets() {
    List<Widget> widgets = [];

    double msgWidth = app.displayWidth * .3;

    // first add the pen message widget
    //widgets.add();

    bool foundMessages = false;

    if (game.tavernWallMessages.containsKey(port.portID)) {
      if (game.tavernWallMessages[port.portID]!.containsKey(Constants.TAVERN_SOURCE_NORMAL)) {
        if (game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL]!.isNotEmpty) {
          foundMessages = true;

          List<TavernWallMessage> messages = game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL]!;

          double currentY = app.standardPadding * 2;
          double maxY = currentY;

          for (int i = 0; i < messages.length; i += 2) {
            TavernWallMessage msg1 = messages[i];
            TavernWallMessage? msg2 = (i + 1) < messages.length ? messages[i + 1] : null;

            for (int x = 1; x <= (msg2 != null ? 2 : 1); x++) {
              TavernWallMessage msg = x == 1 ? msg1 : msg2!;

              double msgHeight = (msg.message.length / 40.0) * app.standardPadding * 3;
              if (msgHeight < app.standardPadding * 3) {
                msgHeight = app.standardPadding * 3;
              }
              msgHeight += app.standardPadding * 7; // room for the "from" field and date
              double left = (app.displayWidth * .1 * game.rnd.nextDouble()) + (app.displayWidth * .4 * (x - 1));
              double top = currentY - app.standardPadding + (app.standardPadding * 4 * game.rnd.nextDouble());

              widgets.add(
                Positioned(
                  left: left,
                  top: top,
                  width: msgWidth,
                  height: msgHeight,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        if (msg.postingPlayerID == game.activePlayerID) {
                          app.showSimpleDialog('CONFIRM', 'DELETE WALL MESSAGE?', ['YES', 'NO'], (btn) {
                            if (btn == 'YES') {
                              app.galaxyManager.deleteTavernWallMessage(game.activeGalaxyID, msg.tavernWallMessageID, (_) {});
                              messages.removeWhere((m) => m.tavernWallMessageID == msg.tavernWallMessageID);
                              setState(() {});
                            }
                          });
                        } else {
                          app.showSimpleDialog('MESSAGING', 'CONTACT ' + msg.postedByPlayerName.toUpperCase() + '?', ['EMAIL', 'DM', 'CLOSE'], (btn) {
                            if (btn == 'EMAIL') {
                              sendQuickMailMessage(msg.postingPlayerID, msg.postedByPlayerName);
                            } else if (btn == 'DM') {
                              sendQuickChatMessage(msg.postingPlayerID, msg.postedByPlayerName);
                            }
                          });
                        }
                      },
                      child: Container(
                        width: msgWidth,
                        height: msgHeight,
                        decoration: BoxDecoration(
                          color: Colors.black87,
                          border: Border.all(width: 1.0, color: Colors.white),
                        ),
                        alignment: Alignment.topLeft,
                        // padding: EdgeInsets.all(app.standardPadding),
                        child: Stack(
                          children: [
                            Opacity(
                              opacity: .3,
                              child: Container(
                                width: app.displayWidth * .6,
                                height: app.displayHeight * .4,
                                child: Image.asset('assets/images/notebookpaper.png', fit: BoxFit.fitWidth),
                              ),
                            ),
                            Container(
                              padding: EdgeInsets.fromLTRB(app.standardPadding, app.standardPadding, app.standardPadding * 3, app.standardPadding),
                              child: Column(
                                mainAxisAlignment: MainAxisAlignment.start,
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(msg.message, style: TextStyles.DISPLAY_TEXT_SMALL),
                                  Expanded(child: SizedBox()),
                                  Text('-' + msg.postedByPlayerName, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(fontStyle: FontStyle.italic)),
                                  Text(' ' + msg.datePosted.toIso8601String(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(fontStyle: FontStyle.italic)),
                                ],
                              ),
                            ),
                            if (msg.postingPlayerID == game.activePlayerID)
                              Positioned(
                                top: 1,
                                right: 1,
                                width: app.standardPadding * 3,
                                height: app.standardPadding * 3,
                                child: Container(
                                  width: app.standardPadding * 3,
                                  height: app.standardPadding * 3,
                                  child: Icon(Icons.delete, size: TextStyles.MEDIUM_FONT_SIZE, color: Colors.white),
                                ),
                              ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
              );

              if ((top + msgHeight + (app.standardPadding * 2)) > maxY) {
                maxY = top + msgHeight + (app.standardPadding * 2);
              }
            }

            currentY = maxY;
          }
        }
      }
    }

    if (!foundMessages) {
      widgets.add(
        Positioned(
          left: app.displayWidth * .1,
          top: app.displayHeight * .2,
          width: app.displayWidth * .6,
          height: app.displayHeight * .4,
          child: Container(
            width: app.displayWidth * .6,
            height: app.displayHeight * .4,
            child: Center(
              child: Text('NO MESSAGES. BE THE FIRST TO POST!', style: TextStyles.DISPLAY_TEXT_LARGE),
            ),
          ),
        ),
      );
    }

    return widgets;
  }

  Widget getTavernWidget() {
    if (!game.tavernWallMessages.containsKey(port.portID)) {
      app.galaxyManager.getTavernWallMessages(game.activeGalaxyID, port.portID, Constants.TAVERN_SOURCE_NORMAL, (result) {
        if (result != ProtocolCodes.FAILURE) {
          if (result.isNotEmpty) {
            game.tavernWallMessages[port.portID] = {};
            game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL] = [];

            var list = jsonDecode(result);

            for (dynamic d in list) {
              game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL]!.add(TavernWallMessage.fromJson(d));
            }

            game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL]!.reverse();

            setState(() {});
          }
        }
      });

      // if player belogns to the underground..
      if (game.player.alignment <= -100) {
        app.galaxyManager.getTavernWallMessages(game.activeGalaxyID, port.portID, Constants.TAVERN_SOURCE_UNDERGROUND, (result) {
          if (result.isNotEmpty) {
            game.tavernWallMessages[port.portID] = {};
            game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_UNDERGROUND] = [];

            var list = jsonDecode(result);

            for (dynamic d in list) {
              game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_UNDERGROUND]!.add(TavernWallMessage.fromJson(d));
            }

            game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_UNDERGROUND]!.reverse();

            setState(() {});
          }
        });
      }
    }

    List<String> mercs = port.mercs.split(Constants.TW_SEPARATOR);

    List<Widget> mercWidgets = [];

    bool playerAlreadyPurchased = false;

    for (String str in mercs) {
      if (str.isNotEmpty) {
        List<String> sarr = str.split('|');

        String name = sarr[0];
        String role = sarr[1];
        String itemKey = role.replaceAll('Crew', 'crew');
        String desc = sarr[2];
        String race = sarr[3];
        String priceStr = sarr[4];
        int price = int.parse(priceStr);
        String purchasedBy = sarr[5];

        if (purchasedBy != ProtocolCodes.FAILURE) {
          if (purchasedBy == game.activePlayerID.toString()) {
            playerAlreadyPurchased = true;
          }

          continue;
        }

        mercWidgets.add(
          MouseRegion(
            cursor: game.player.currentShip.credits >= price ? SystemMouseCursors.click : SystemMouseCursors.basic,
            child: GestureDetector(
              onTap: () {
                if (game.player.currentShip.credits < price) {
                  app.showFlushbarMessage('YOU DO NOT HAVE ENOUGH CREDITS');
                  return;
                }

                app.showSimpleDialog(
                  'CONFIRM',
                  'Hire ' + name + ' for ' + TextStyles.MONEY_FORMATTER.format(price) + '?\n\nSpecies: ' + StringUtil.formatVariableNameForDisplay(race) + '\n\n' + StringUtil.formatVariableNameForDisplay(role, true) + ': ' + Constants.CREW_ROLE_DESCRIPTIONS[role.replaceAll('Crew', 'crew')]!,
                  ['YES', 'NO'],
                  (btn) {
                    if (btn == 'YES') {
                      List<String> sarr = port.mercs.split('|');
                      for (String str in sarr) {
                        if (str.contains(name)) {
                          if (str.endsWith('0')) {
                            str = str.replaceAll('|0', '|' + game.activePlayerID.toString());
                          }
                        }
                      }

                      buyInventoryItemConfirmed(itemKey, name, name + '|' + desc + '|' + race, 1, price, true);
                    }
                  },
                  topLeftImage: 'assets/images/aliens/' + race + '_portrait.png',
                  topRightImage: 'assets/images/aliens/' + race + '_portrait.png',
                  imageBorderColor: Colors.white54,
                  type: 'mediumLandscapeDialog',
                );
              },
              child: Container(
                color: Colors.blue.withOpacity(.25),
                margin: EdgeInsets.fromLTRB(app.standardPadding, 0, app.standardPadding, 0),
                padding: EdgeInsets.all(app.standardPadding * .5),
                child: Column(
                  children: [
                    Container(
                      width: app.standardPadding * 3,
                      height: app.standardPadding * 3,
                      decoration: BoxDecoration(
                        border: Border.all(color: Colors.white54, width: 1.0),
                      ),
                      child: Image.asset('assets/images/aliens/' + race + '_portrait.png', fit: BoxFit.fill),
                    ),
                    Text(name, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL),
                    Text(StringUtil.formatVariableNameForDisplay(role, true), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XXSMALL),
                    Text('\$' + priceStr,
                        style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: game.player.currentShip.credits >= price ? Colors.white : Colors.red) : TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: game.player.currentShip.credits >= price ? Colors.white : Colors.red)),
                  ],
                ),
              ),
            ),
          ),
        );
      }
    }

    return Stack(
      clipBehavior: Clip.none,
      children: [
        Container(
          width: app.displayWidth * .9,
          height: app.displayHeight * .8,
          alignment: Alignment.center,
          child: SingleChildScrollView(
            child: Container(
              width: app.displayWidth * .9,
              height: app.displayHeight * 20,
              child: Stack(
                children: getTavernMessageWidgets(),
              ),
            ),
          ),
        ),
        Positioned(
          right: app.standardPadding * -1,
          top: app.standardPadding * -1,
          width: app.displayWidth * .1,
          height: app.displayWidth * .1,
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () {
                app.showTextEntryDialog('NEW TAVERN MESSAGE', '', true, (btn, txt) {
                  if (btn == 'DONE') {
                    game.actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.postTavernWallMessage(game.activeGalaxyID, port.portID, Constants.TAVERN_SOURCE_NORMAL, txt.trim(), (result) {
                        game.actionInProgress = false;

                        if (result == ProtocolCodes.FAILURE) {
                          app.showFlushbarMessage('UNABLE TO POST MESSAGE');
                        } else {
                          int twmid = int.parse(result);

                          TavernWallMessage message = TavernWallMessage();
                          message.tavernWallMessageID = twmid;
                          message.galaxyID = game.activeGalaxyID;
                          message.tavernPortID = port.portID;
                          message.tavernSource = Constants.TAVERN_SOURCE_NORMAL;
                          message.postingPlayerID = game.activePlayerID;
                          message.message = txt;
                          message.datePosted = DateTime.now();
                          message.postedByPlayerName = game.player.playerName;

                          if (!game.tavernWallMessages.containsKey(port.portID)) {
                            game.tavernWallMessages[port.portID] = {};
                          }

                          if (!game.tavernWallMessages[port.portID]!.containsKey(Constants.TAVERN_SOURCE_NORMAL)) {
                            game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL] = [];
                          }

                          game.tavernWallMessages[port.portID]![Constants.TAVERN_SOURCE_NORMAL]!.insert(0, message);

                          app.showFlushbarMessage('MESSAGE POSTED!');
                        }

                        app.clearBanner();
                      });
                    });

                    app.showBanner('POSTING MESSAGE...');
                  }
                }, maxLength: 1000);
              },
              child: Container(
                width: app.displayWidth * .1,
                height: app.displayWidth * .1,
                child: Image.asset('assets/images/writeletter.png', fit: BoxFit.fill),
              ),
            ),
          ),
        ),
        if (mercWidgets.isNotEmpty && !playerAlreadyPurchased)
          Positioned(
            right: 0,
            bottom: 0,
            child: Container(
              color: Colors.black54,
              padding: EdgeInsets.all(app.standardPadding * .5),
              child: Column(
                children: [
                  Text('MERCENARIES FOR HIRE:', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL),
                  SizedBox(height: app.standardPadding * .5),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: mercWidgets,
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }

  Widget getBankWidget() {
    return Container(
      width: app.displayWidth * .9,
      height: app.displayHeight * .8,
      alignment: Alignment.center,
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text(game.player.currentShip.shipName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_LARGE),
              Container(
                width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                child: Stack(
                  children: [
                    Center(
                      child: Container(
                        width: app.displayHeight * .46,
                        height: app.displayHeight * .46,
                        child: Image.asset(game.player.currentShip.shipClass.getImage(game.player.currentShip.originalOwnerName, false), fit: BoxFit.fill),
                      ),
                    ),
                    Container(
                      width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                      height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                      child: Image.asset('assets/images/stardockoptionblank.png', fit: BoxFit.fill),
                    ),
                  ],
                ),
              ),
              SizedBox(height: app.standardPadding * 1.5),
              Text('\$' + game.player.currentShip.credits.toString(), style: TextStyles.DISPLAY_TEXT_LARGE),
            ],
          ),
          SizedBox(width: app.standardPadding * 4),
          Container(
            width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
            height: app.portraitDisplay ? app.displayWidth * .4 : app.displayHeight * .6,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                MouseRegion(
                  cursor: game.player.currentShip.credits > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                  child: GestureDetector(
                    onTap: () {
                      if (game.actionInProgress) {
                        return;
                      }

                      if (game.player.currentShip.credits > 0) {
                        app.showCalculatorEntryDialog('CREDITS TO TRANSFER:', '', false, game.player.currentShip.credits.toString().length, game.player.currentShip.credits, (btn, amt) {
                          if (btn.toLowerCase() == 'done') {
                            int amtToTransfer = int.parse(amt);

                            if (amtToTransfer > 0) {
                              game.actionInProgress = true;

                              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                app.galaxyManager.transactWithBank(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, port.portID, 'DEPOSIT', amtToTransfer, 0, (result) {
                                  game.actionInProgress = false;

                                  if (result == ProtocolCodes.SUCCESS) {
                                    game.player.currentShip.credits -= amtToTransfer;
                                    game.player.bankCredits += amtToTransfer;
                                    game.showFlushbarMessage(context, 'DEPOSIT COMPLETE!');
                                  } else {
                                    game.showFlushbarMessage(context, 'UNABLE TO DEPOSIT CREDITS.');
                                  }

                                  app.clearBanner();
                                });
                              });

                              app.showBanner('TRANSFERRING CREDITS...');
                            }
                          }
                        });
                      } else {
                        game.showFlushbarMessage(context, 'YOU HAVE NO CREDITS TO DEPOSIT.');
                      }
                    },
                    child: Container(
                      child: Column(
                        children: [
                          Container(
                            width: app.portraitDisplay ? app.displayWidth * .1 : app.displayHeight * .25,
                            height: app.portraitDisplay ? app.displayWidth * .1 * (440 / 600) : app.displayHeight * .25 * (440 / 600),
                            child: Image.asset('assets/images/rightarrowwhite.png', fit: BoxFit.fill),
                          ),
                          Text('DEPOSIT', style: TextStyles.DISPLAY_TEXT_SMALL),
                        ],
                      ),
                    ),
                  ),
                ),
                SizedBox(height: app.standardPadding * 4),
                MouseRegion(
                  cursor: game.player.bankCredits > 0 ? SystemMouseCursors.click : SystemMouseCursors.basic,
                  child: GestureDetector(
                    onTap: () {
                      if (game.actionInProgress) {
                        return;
                      }

                      if (game.player.bankCredits > 0) {
                        app.showCalculatorEntryDialog('CREDITS TO WITHDRAW:', '', false, game.player.bankCredits.toString().length, game.player.bankCredits, (btn, amt) {
                          if (btn.toLowerCase() == 'done') {
                            int amtToTransfer = int.parse(amt);

                            if (amtToTransfer > 0) {
                              game.actionInProgress = true;

                              Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                                app.galaxyManager.transactWithBank(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, port.portID, 'WITHDRAW', amtToTransfer, 0, (result) {
                                  game.actionInProgress = false;

                                  if (result == ProtocolCodes.SUCCESS) {
                                    game.player.currentShip.credits += amtToTransfer;
                                    game.player.bankCredits -= amtToTransfer;
                                    game.showFlushbarMessage(context, 'WITHDRAWAL COMPLETE!');
                                  } else {
                                    game.showFlushbarMessage(context, 'UNABLE TO WITHDRAW CREDITS.');
                                  }

                                  app.clearBanner();
                                });
                              });

                              app.showBanner('TRANSFERRING CREDITS...');
                            }
                          }
                        });
                      } else {
                        game.showFlushbarMessage(context, 'YOU HAVE NO CREDITS TO WITHDRAW.');
                      }
                    },
                    child: Container(
                      child: Column(
                        children: [
                          Container(
                            width: app.portraitDisplay ? app.displayWidth * .1 : app.displayHeight * .25,
                            height: app.portraitDisplay ? app.displayWidth * .1 * (440 / 600) : app.displayHeight * .25 * (440 / 600),
                            child: Image.asset('assets/images/leftarrowwhite.png', fit: BoxFit.fill),
                          ),
                          Text('WITHDRAW', style: TextStyles.DISPLAY_TEXT_SMALL),
                        ],
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
          SizedBox(width: app.standardPadding * 4),
          Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('GALACTIC BANK', style: TextStyles.DISPLAY_TEXT_LARGE),
              Container(
                width: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                height: app.portraitDisplay ? app.displayWidth * .25 : app.displayHeight * .5,
                child: Image.asset('assets/images/bank.png', fit: BoxFit.fill),
              ),
              SizedBox(height: app.standardPadding * 1.5),
              Text('\$' + game.player.bankCredits.toString(), style: TextStyles.DISPLAY_TEXT_LARGE),
            ],
          ),
        ],
      ),
    );
  }

  void doPhotonMissileTimerUpdate([bool updateState = true]) {
    if (!mounted) {
      return;
    }

    if (game.currentSector.photonMissileDisruptionInEffect) {
      setState(() {});

      Future.delayed(Duration(milliseconds: 1000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate();
      });
    } else {
      if (updateState) {
        setState(() {});
      }

      Future.delayed(Duration(milliseconds: 5000), () {
        if (!mounted) {
          return;
        }

        doPhotonMissileTimerUpdate(false);
      });
    }
  }

  Ship? getOtherDockedShipForStatus() {
    if (port.currentShipID <= 0 || port.currentShipID == game.player.currentShipID || port.portType == Constants.PORT_TYPE_STARDOCK || game.displaySubMode != '' || game.player.currentShip.isAtPort) {
      return null;
    }

    Ship dockedShip = game.getCurrentSectorShip(port.currentShipID);
    return dockedShip.isValid ? dockedShip : null;
  }

  Future<void> showPortInfo(Ship? dockedShip) async {
    try {
      Sector refreshedSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.currentSectorNumber);
      if (refreshedSector.hasPort && refreshedSector.port != null && refreshedSector.port!.portID == port.portID) {
        game.currentSector = refreshedSector;
        port = refreshedSector.port!;
      }
    } catch (_) {
      // The locally loaded port remains usable if a refresh is temporarily unavailable.
    }

    double dialogWidth = app.stageContentWidth > 0 ? app.stageContentWidth * .7 : 640;
    double dialogHeight = app.stageContentHeight > 0 ? app.stageContentHeight * .7 : 480;

    app.showCustomWidgetDialog(
      PortInfoWidget(
        port: port,
        isAtPort: game.player.currentShip.isAtPort,
        isOwner: game.activePlayerID == port.owningPlayerID,
        showGeneralDetails: game.displaySubMode == '',
        dockedShip: dockedShip,
      ),
      dialogWidth,
      dialogHeight,
    );
  }

  bool get useDockedPortShell =>
      game.player.currentShip.isAtPort &&
      game.displaySubMode == '' &&
      (port.portType == Constants.PORT_TYPE_STANDARD || port.portType == Constants.PORT_TYPE_CLASS_0);

  bool get useUndockedPortShell =>
      !game.player.currentShip.isAtPort &&
      game.displaySubMode == '' &&
      (port.portType == Constants.PORT_TYPE_STANDARD || port.portType == Constants.PORT_TYPE_CLASS_0);

  Widget getUndockedPortLayout(Ship? dockedShip) {
    double padding = app.standardPadding > 0 ? app.standardPadding : 8;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Expanded(
          child: LayoutBuilder(
            builder: (context, constraints) {
              return getGoodsTableWidget(
                availableWidth: constraints.maxWidth,
                availableHeight: constraints.maxHeight,
              );
            },
          ),
        ),
        SizedBox(height: padding),
        PortStatusBar(
          port: port,
          isAtPort: false,
          isOwner: game.activePlayerID == port.owningPlayerID,
          showGeneralDetails: true,
          dockedShip: dockedShip,
          onInfoTap: () {
            showPortInfo(dockedShip);
          },
        ),
      ],
    );
  }

  Widget getDockedPortLayout() {
    return LayoutBuilder(
      builder: (context, constraints) {
        bool useColumns = !app.portraitDisplay && constraints.maxWidth >= 760;
        double padding = app.standardPadding > 0 ? app.standardPadding : 8;

        Widget goodsTable = LayoutBuilder(
          builder: (context, centerConstraints) {
            return getGoodsTableWidget(
              availableWidth: centerConstraints.maxWidth,
              availableHeight: centerConstraints.maxHeight,
              includePortArtwork: false,
            );
          },
        );

        PortMetricsPanel metrics = PortMetricsPanel(
          port: port,
          isAtPort: true,
          isOwner: game.activePlayerID == port.owningPlayerID,
          showGeneralDetails: true,
          dockedShip: getOtherDockedShipForStatus(),
        );

        if (useColumns) {
          return Row(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Expanded(flex: 72, child: goodsTable),
              SizedBox(width: padding),
              Expanded(flex: 28, child: metrics),
            ],
          );
        }

        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Expanded(child: goodsTable),
            SizedBox(height: padding),
            SizedBox(height: constraints.maxHeight * .30, child: metrics),
          ],
        );
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    double shipSize = app.standardPadding * 4;
    double stardockImgWidth = app.displayWidth * .6;
    List<Ship> shipsAtPort = game.currentSectorShips.where((s) => s.currentPortID == port.portID).toList();
    Ship? dockedShip = getOtherDockedShipForStatus();
    double sw = shipSize;
    double sh = sw;
    double sp = sw * .25;

    double tw = (shipsAtPort.length * sw) + ((shipsAtPort.length - 1) * sp);
    double sl = (stardockImgWidth * .5) - (tw * .5);
    double st = (stardockImgWidth * .3) - (sh * .5);

    List<Widget> shipsAtPortWidgets = [];

    for (int i = 0; i < shipsAtPort.length; i++) {
      shipsAtPortWidgets.add(
        Positioned(
          left: sl + (i * shipSize) + (i * sp),
          top: st,
          width: sw,
          height: sh,
          child: Container(
            width: sw,
            height: sh,
            decoration: BoxDecoration(
              color: Colors.black38,
              border: Border.all(width: 1.0, color: Colors.white54),
            ),
            child: Image.asset(shipsAtPort[i].shipClass.getImage(shipsAtPort[i].originalOwnerName, false), fit: BoxFit.fill),
          ),
        ),
      );
    }

    return LayoutBuilder(
      builder: (context, viewportConstraints) {
        double viewportWidth = viewportConstraints.hasBoundedWidth ? viewportConstraints.maxWidth : app.displayWidth;
        double viewportHeight = viewportConstraints.hasBoundedHeight ? viewportConstraints.maxHeight : app.displayHeight;

        return Stack(
      clipBehavior: Clip.hardEdge,
      children: [
        // Keep the full-window dock target behind interactive controls such as
        // Port Info. Empty viewport areas still fall through and dock.
        if (canUseWholePortDockTarget(game.player.currentShip, port, game.player.turnsLeft, game.galaxy.getIntProperty('turnsToPort')))
          Positioned.fill(
            child: WholePortDockTarget(
              onDock: () {
                if (!game.actionInProgress && !game.dockingAttemptInProgress) {
                  attemptDocking(game.currentSector, port);
                }
              },
            ),
          ),
        Container(
          width: viewportWidth,
          height: viewportHeight,
          padding: EdgeInsets.fromLTRB(app.standardPadding, app.standardPadding, app.standardPadding, 0),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              if (game.displaySubMode == '')
                Row(
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Expanded(
                      child: Text(
                        (game.player.currentShip.currentPortID > 0
                            ? '<DOCKED>'
                            : game.dockingAttemptInProgress
                                ? '<DOCKING...>'
                                : game.disembarkingAttemptInProgress
                                    ? '<DISEMBARKING...>'
                                    : '<NOT DOCKED>'),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyles.DISPLAY_TITLE,
                      ),
                    ),
                    Expanded(
                      flex: 2,
                      child: Text(
                        port.portName + ' - ' + port.portClassification,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        textAlign: TextAlign.center,
                        style: TextStyles.DISPLAY_TITLE,
                      ),
                    ),
                    Expanded(
                      child: Text(
                        (game.player.currentShip.currentPortID > 0
                            ? '<DOCKED>'
                            : game.dockingAttemptInProgress
                                ? '<DOCKING...>'
                                : game.disembarkingAttemptInProgress
                                    ? '<DISEMBARKING...>'
                                    : '<NOT DOCKED>'),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        textAlign: TextAlign.right,
                        style: TextStyles.DISPLAY_TITLE,
                      ),
                    ),
                  ],
                ),
              if (port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.isAtPort && game.displaySubMode != '')
                Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Text(
                      stardockMenuTitles[game.displaySubMode]!.toUpperCase().replaceAll('\n', ' '),
                      style: TextStyles.DISPLAY_TITLE,
                    ),
                  ],
                ),
              if (game.displaySubMode == '' && !useDockedPortShell) SizedBox(height: app.standardPadding),
              // stardock
              if (game.displaySubMode == '' && port.portType == Constants.PORT_TYPE_STARDOCK && !game.player.currentShip.isAtPort)
                Expanded(
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: MouseRegion(
                      cursor: game.player.turnsLeft < game.galaxy.getIntProperty('turnsToPort') || port.portBuildDaysRemaining > 0 || game.player.currentShip.isBeingTowed || game.player.currentShip.currentPlanetID > 0 ? SystemMouseCursors.basic : SystemMouseCursors.click,
                      child: GestureDetector(
                        onTap: () {
                          if (game.actionInProgress) {
                            return;
                          }

                          if (port.portBuildDaysRemaining > 0 || game.player.currentShip.isBeingTowed || game.player.currentShip.currentPlanetID > 0) {
                            return;
                          }

                          if (game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToPort')) {
                            attemptDocking(game.currentSector, game.currentSector.port!);
                          }
                        },
                        child: Stack(
                          children: [
                            Container(
                              width: app.portraitDisplay ? app.displayWidth * .8 : app.displayWidth * .6,
                              height: app.portraitDisplay ? app.displayWidth * .6 : app.displayHeight * .7,
                              child: Image.asset('assets/images/stardock.png', fit: app.portraitDisplay ? BoxFit.fitWidth : BoxFit.fitHeight),
                            ),
                            for (Widget w in shipsAtPortWidgets) w,
                            if (!game.player.currentShip.isAtPort && game.player.currentShip.currentPlanetID == 0 && game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToPort') && !game.player.currentShip.isBeingTowed)
                              Positioned(
                                right: app.portraitDisplay ? 0 : app.displayWidth * .1,
                                top: app.portraitDisplay ? app.standardPadding * 5 : 20,
                                width: app.portraitDisplay ? app.displayWidth * .2 : app.displayWidth * .1,
                                height: app.portraitDisplay ? app.displayWidth * .2 : app.displayWidth * .1,
                                child: Column(
                                  mainAxisAlignment: MainAxisAlignment.start,
                                  children: [
                                    SizedBox(
                                      width: app.portraitDisplay ? app.displayWidth * .1 : app.displayWidth * .1 * .5,
                                      height: app.portraitDisplay ? app.displayWidth * .1 : app.displayWidth * .1 * .5,
                                      child: Image.asset('assets/images/landingpad.png', fit: BoxFit.fill),
                                    ),
                                    Text('DOCK', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_SMALL),
                                  ],
                                ),
                              ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
              if (port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.isAtPort && game.displaySubMode == '') getStardockMainMenu(),
              if (port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.isAtPort && game.displaySubMode != '') Expanded(child: getStardockLocationMenu()),
              // Repo Depot
              if (port.portType == Constants.PORT_TYPE_REPO_DEPOT && game.player.currentShip.isAtPort) Expanded(child: getRepoDepotWidget()),
              // Artifact Exchange
              if (port.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE && game.player.currentShip.isAtPort) Expanded(child: getArtifactExchangeWidget()),
              // Void Market
              if (port.portType == Constants.PORT_TYPE_VOID_MARKET && game.player.currentShip.isAtPort) Expanded(child: getVoidMarketWidget()),
              // Docked standard and Class-0 ports use the bounded goods-and-metrics shell.
              if (useDockedPortShell) Expanded(child: getDockedPortLayout()),
              // Keep the undocked goods table and status controls inside the port viewport.
              if (useUndockedPortShell) Expanded(child: getUndockedPortLayout(dockedShip)),
              // class-0 and standard ports (excluding stardock, repo depot, artifact exchange, and void market)
              if (port.portType != Constants.PORT_TYPE_STARDOCK && port.portType != Constants.PORT_TYPE_REPO_DEPOT && port.portType != Constants.PORT_TYPE_ARTIFACT_EXCHANGE && port.portType != Constants.PORT_TYPE_VOID_MARKET && (game.displaySubMode == 'buyinggoods' || game.displaySubMode == 'sellinggoods')) getGoodsTransactionWidget(),
              if (!useDockedPortShell &&
                  !useUndockedPortShell &&
                  port.portType != Constants.PORT_TYPE_STARDOCK &&
                  port.portType != Constants.PORT_TYPE_REPO_DEPOT &&
                  port.portType != Constants.PORT_TYPE_ARTIFACT_EXCHANGE &&
                  port.portType != Constants.PORT_TYPE_VOID_MARKET &&
                  game.displaySubMode == '')
                getGoodsTableWidget(),
              if (!useDockedPortShell &&
                  !useUndockedPortShell &&
                  game.displaySubMode != 'buyinggoods' &&
                  game.displaySubMode != 'sellinggoods' &&
                  !(port.portType == Constants.PORT_TYPE_STARDOCK && game.player.currentShip.isAtPort))
                Container(
                  margin: EdgeInsets.only(top: app.portraitDisplay ? app.standardPadding * 10 : app.standardPadding * 2),
                  child: PortStatusBar(
                    port: port,
                    isAtPort: game.player.currentShip.isAtPort,
                    isOwner: game.activePlayerID == port.owningPlayerID,
                    showGeneralDetails: game.displaySubMode == '',
                    dockedShip: dockedShip,
                    onInfoTap: () {
                      showPortInfo(dockedShip);
                    },
                  ),
                ),
            ],
          ),
        ),
        if (game.currentSector.photonMissileDisruptionInEffect)
          Positioned(
            right: 10,
            top: 5,
            width: app.displayWidth * .3,
            height: app.displayWidth * .03,
            child: IgnorePointer(
              child: Container(
                width: app.displayWidth * .3,
                height: app.displayWidth * .025,
                color: Colors.red.withOpacity(1),
                padding: EdgeInsets.all(app.standardPadding),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.end,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    SizedBox(
                      width: app.displayWidth * .04,
                      height: app.displayWidth * .04,
                      child: Image.asset('assets/images/photonmissile.png', fit: BoxFit.fill),
                    ),
                    Text(
                      '  PHOTON MISSILE IN EFFECT (' + game.currentSector.photonMissileDisruptionSecondsRemaining.toString() + 's)',
                      textAlign: TextAlign.right,
                      style: TextStyles.DISPLAY_TEXT_XSMALL,
                    ),
                  ],
                ),
              ),
            ),
          ),
        if (app.portraitDisplay &&
            game.player.currentShip.currentPortID == 0 &&
            game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToPort') &&
            (port.currentShipID == 0 || port.portType == Constants.PORT_TYPE_STARDOCK || port.portType == Constants.PORT_TYPE_CLASS_0 || port.portType == Constants.PORT_TYPE_REPO_DEPOT || port.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE) &&
            !game.player.currentShip.disabled &&
            port.portBuildDaysRemaining == 0 &&
            !game.player.currentShip.cloaked)
          Positioned(
            right: app.standardPadding,
            bottom: app.standardPadding,
            width: app.standardButtonWidth,
            height: app.standardButtonHeight,
            child: Container(
              width: app.standardButtonWidth,
              height: app.standardButtonHeight,
              child: AppButtonWidget(
                'DOCK',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  attemptDocking(game.currentSector, port);
                },
              ),
            ),
          ),
        if (!useDockedPortShell && app.portraitDisplay && game.player.currentShip.currentPortID == port.portID && game.player.turnsLeft >= game.galaxy.getIntProperty('turnsToDisembark'))
          Positioned(
            right: app.standardPadding,
            bottom: app.standardPadding,
            width: app.standardButtonWidth,
            height: app.standardButtonHeight,
            child: Container(
              width: app.standardButtonWidth,
              height: app.standardButtonHeight,
              child: AppButtonWidget(
                'DISEMBARK',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  game.attemptDisembark(game.currentSector, port, () {});
                },
              ),
            ),
          ),
        if (canRenameCurrentPort && app.portraitDisplay)
          Positioned(
            right: app.standardPadding,
            bottom: app.standardPadding + app.standardButtonHeight + app.standardPadding,
            width: app.standardButtonWidth,
            height: app.standardButtonHeight,
            child: AppButtonWidget(
              'RENAME',
              width: app.standardButtonWidth,
              height: app.standardButtonHeight,
              clickFn: () {
                showRenamePortDialog();
              },
            ),
          ),
        ],
      );
      },
    );
  }
}
