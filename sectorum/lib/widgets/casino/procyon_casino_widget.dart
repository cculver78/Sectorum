import 'dart:math';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/casino/procyon_ai_rules.dart';
import 'package:sectorum/widgets/casino/procyon_turn_guard.dart';

class ProcyonCasinoWidget extends StatefulWidget {
  @override
  State<ProcyonCasinoWidget> createState() => _ProcyonCasinoWidgetState();
}

class _ProcyonCasinoWidgetState extends State<ProcyonCasinoWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  double btnw = 0;
  double btnh = 0;

  double cardWidth = 0;
  double cardHeight = 0;

  double boardWidth = 0;
  double boardHeight = 0;

  bool helpModeOn = false;

  int currentTurnKey = 0;
  bool cardBeingDragged = false;
  int currentDraggedCard = 0;
  int currentDragCardType = 0;
  int currentDragTypeOver = 0;
  bool cardPlayedForTurn = false;
  bool waitingForStackPick = false;
  List<int> highlightedStacks = [];
  int followUpStackToEmpty = 0;

  bool gameOver = false;
  bool gameEndTriggered = false;
  bool settlementInProgress = false;

  bool aiTurnInProgress = false;
  final ProcyonTurnGuard turnGuard = ProcyonTurnGuard();

  int P1KEY = 26532; // ALWAYS THE AI ("top")
  int P2KEY = 79341; // ALWAYS THE PLAYER ("bottom")

  List<int> parr = [26532, 79341];
  List<String> colorArray = ['r', 'b', 'e', 'l', 'd', 'u', '', 'e'];
  List<int> ctypes = [1, 2, 3, 4, 5, 6, 7, 8, 9, -99];

  Map<int, int> scores = {};
  Map<int, List<int>> scorePileCards = {};
  Map<int, List<int>> decks = {};
  Map<int, List<int>> hands = {};
  Map<int, List<int>> cardsOnBoard = {};
  Map<int, int> pointsInStacks = {};
  int supernovas = 0;
  int commanderBadgeOwner = 0;

  Map<int, Rect> cardRects = {};

  bool animationInProgress = false;
  double animationLeft = -1000;
  double animationTop = -1000;
  double animationHeight = 0;
  double animationWidth = 0;
  String animationImage = 'assets/images/spacer.png';
  int animationDuration = 150;
  int cardBeingAnimated = 0;
  int stackBeingAnimated = 0;
  bool badgeAnimationInProgress = false;
  int animateBadgeToPlayerKey = 0;
  int smokeEffectOnCard = 0;

  //////////////////////////////////////////////////////////////////////////////////
  /// STANDARD LOGIC
  //////////////////////////////////////////////////////////////////////////////////

  @override
  void dispose() {
    turnGuard.reset();
    super.dispose();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      P1KEY = game.rnd.nextInt(999999);
      P2KEY = game.rnd.nextInt(999999);

      if (P1KEY == P2KEY) {
        P2KEY += game.rnd.nextInt(55555);
      }

      parr[0] = P1KEY;
      parr[1] = P2KEY;

      ProcyonCardData.P1KEY = P1KEY;
      ProcyonCardData.P2KEY = P2KEY;

      firstLoad = false;
    }
  }

  Future startGameClicked() async {
    int minWager = 100;
    int maxWager = min(game.player.currentShip.credits, procyonMaximumWager);

    if (minWager > maxWager) {
      app.showSimpleDialog('WARNING!', 'YOU DO NOT HAVE ENOUGH CREDITS TO PLAY THIS GAME. THE MINIMUM BID IS \$' + minWager.toString() + '. GO SEE THE CASHIER ABOUT A LOAN, OR MAYBE GO TO THE BANK.', ['OK'], (_) {});
      return;
    }

    app.showCalculatorEntryDialog('ENTER WAGER:\n(MIN \$' + minWager.toString() + ' / MAX \$' + maxWager.toString() + ')', '', true, maxWager.toString().length, maxWager, (btn, val) {
      if (btn == 'DONE') {
        int wager = val.isNotEmpty ? int.parse(val) : 0;

        if (wager > 0) {
          if (wager >= minWager) {
            game.actionInProgress = true;

            Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
              app.galaxyManager.startCasinoGame(game.activeGalaxyID, 'procyon', wager, (result) {
                game.actionInProgress = false;

                if (result != ProtocolCodes.FAILURE) {
                  game.casinoGameStarted = true;
                  game.casinoGameFinished = false;
                  game.player.casinoGameData = result;
                  game.player.casinoGameStarted = DateTime.now();
                  game.player.activeCasinoGame = 'procyon';
                  game.currentCasinoWager = wager;
                  game.player.currentShip.credits -= wager;
                  game.player.experience += 1;

                  initGameState();
                  setState(() {});

                  app.showFlushbarMessage('GAME STARTED! ' + (currentTurnKey == P1KEY ? 'HOUSE STARTS FIRST!' : 'PLAYER STARTS FIRST!'));

                  if (currentTurnKey == P1KEY) {
                    startAiTurn(true);
                  }
                } else {
                  app.showFlushbarMessage('UNABLE TO START GAME. CHECK THE WAGER LIMITS AND CONNECTION.');
                }

                app.clearBanner();
              });
            });

            app.showBanner('PLACING WAGER...');
          } else {
            app.showFlushbarMessage('MINIMUM BET IS \$100');
          }
        } else {
          app.showFlushbarMessage('MINIMUM BET IS \$100');
        }
      }
    }, false, minWager);

    setState(() {});
  }

  Future practiceGameClicked() async {
    game.casinoGameStarted = true;
    game.casinoGameFinished = false;
    game.player.casinoGameData = 'START';
    game.player.casinoGameStarted = DateTime.now();
    game.player.activeCasinoGame = 'procyon';
    game.currentCasinoWager = 0;
    game.player.currentShip.credits -= 0;
    game.player.experience += 0;

    initGameState();
    setState(() {});

    app.showFlushbarMessage('GAME STARTED! ' + (currentTurnKey == P1KEY ? 'HOUSE STARTS FIRST!' : 'PLAYER STARTS FIRST!'));

    if (currentTurnKey == P1KEY) {
      startAiTurn(true);
    }
  }

  Future execCasinoCommand(
    String arg1,
    Function(String) callbackFn, {
    String arg2 = '',
    String arg3 = '',
    String arg4 = '',
    String arg5 = '',
  }) async {
    game.actionInProgress = true;

    app.galaxyManager.casinoCommand(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, 'procyon', arg1, arg2, arg3, arg4, arg5, (result) {
      game.actionInProgress = false;

      if (result == ProtocolCodes.FAILURE) {
        app.showFlushbarMessage('ERROR RUNNING CASINO COMMAND');
      } else {
        callbackFn(result);
      }

      app.notifier.rebuildGameScreen();
    });

    app.notifier.rebuildGameScreen();
  }

  //////////////////////////////////////////////////////////////////////////////////
  /// GAME SPECIFIC LOGIC
  //////////////////////////////////////////////////////////////////////////////////

  // types
  // 1:ninja, x5, 1,1,1,1,2 (2nd goes after raiders and enforcers)
  // 2:iccrate, x7, 1,1,2,2,3,3,4 (imperial credit crates)
  // 3:enforcer, x4, 1,1,2,2 (1x goes after crates and commanders)
  // 4:vanguard, x4, 2,3,3,4 (1x goes after crates)
  // 5:bountyhunter, x6, 1,1,1,1,2,2, (3x goes after vanguards)
  // 6:raider, x3, 1,2,3 (1x goes after enforcers)
  // 7:miner, x10, 1,1,1,1,1,1,2,2,2,3 (4th takes pile)
  // 8:commander, x5, 2,2,2,2,2 (gives players +1 hand size when controlled)
  // 9:supernova, x6, - (game trigger - 9 ends game, 3 collects cards)

  List<String> types = 'ninja,iccrate,enforcer,vanguard,bountyhunter,raider,miner,commander,supernova'.split(',');

  void initGameState() {
    turnGuard.reset();
    decks = {};

    for (int i = 0; i < 2; i++) {
      decks[parr[i]] = [11, 11, 11, 11, 12, 21, 21, 22, 22, 23, 23, 24, 31, 31, 32, 32, 42, 43, 43, 44, 51, 51, 51, 51, 52, 52, 61, 62, 63, 71, 71, 71, 71, 71, 71, 72, 72, 72, 73, 82, 82, 82, 82, 82, 90, 90, 90, 90, 90, 90];
      decks[parr[i]]!.shuffle(game.rnd);
      //decks[parr[i]] = decks[parr[i]]!.reversed.toList();

      for (int x = 0; x < decks[parr[i]]!.length; x++) {
        decks[parr[i]]![x] = decks[parr[i]]![x] + (i == 0 ? 100 : 200);
      }

      hands[parr[i]] = [];
      scores[parr[i]] = 0;
      scorePileCards[parr[i]] = [];
    }

    for (int i = 0; i < 5; i++) {
      for (int i = 0; i < 2; i++) {
        drawCardFromDeck(parr[i]);
      }
    }

    for (int t in ctypes) {
      cardsOnBoard[t] = [];
      pointsInStacks[t] = 0;
    }
    cardsOnBoard[-99] = [];
    pointsInStacks[-99] = 0;

    currentTurnKey = parr[game.rnd.nextInt(2)];

    commanderBadgeOwner = 0;
    supernovas = 0;

    cardBeingDragged = false;
    currentDraggedCard = 0;
    currentDragCardType = 0;
    currentDragTypeOver = 0;
    cardPlayedForTurn = false;
    waitingForStackPick = false;
    highlightedStacks = [];
    followUpStackToEmpty = 0;

    gameOver = false;
    gameEndTriggered = false;
    settlementInProgress = false;

    aiTurnInProgress = false;

    animationInProgress = false;
    animationLeft = -1000;
    animationTop = -1000;
    animationHeight = 0;
    animationWidth = 0;
    animationImage = 'assets/images/spacer.png';
    animationDuration = 150;
    cardBeingAnimated = 0;
    stackBeingAnimated = 0;
    badgeAnimationInProgress = false;
    animateBadgeToPlayerKey = 0;
    smokeEffectOnCard = 0;
  }

  //////////////////////////////////////////////////////////////////////////////////
  /// UTILS
  //////////////////////////////////////////////////////////////////////////////////

  void sumStackPoints() {
    List<int> types = [1, 2, 3, 4, 5, 6, 7, 8, 9, -99];

    for (int type in types) {
      int totalPts = 0;
      for (int card in cardsOnBoard[type]!) {
        ProcyonCardData pcd = ProcyonCardData(card);
        totalPts += pcd.cardValue;
      }
      pointsInStacks[type] = totalPts;
    }
  }

  void sumScores() {
    for (int pkey in parr) {
      int totalScore = 0;
      for (int card in scorePileCards[pkey]!) {
        ProcyonCardData pcd = ProcyonCardData(card);
        totalScore += pcd.cardValue;
      }
      scores[pkey] = totalScore + (commanderBadgeOwner == pkey ? 1 : 0);
    }
  }

  Point getHandCardPt(int pnum, int col) {
    double top = pnum == 1 ? 0 : boardHeight - cardHeight - app.standardPadding;
    double left = (col * cardWidth) + (col * app.standardPadding);

    return Point(left, top);
  }

  double getSlotLeft(double col) {
    return (app.standardPadding * 2) + ((col - 1) * cardWidth) + ((col - 1) * (app.standardPadding * 4));
  }

  double getSlotTop(int row) {
    return row == 1 ? (cardHeight - (app.standardPadding * .5)) : (boardHeight * .475);
  }

  bool handContainsCardType(int cardType, [int pkey = 0]) {
    pkey = pkey == 0 ? currentTurnKey : pkey;

    for (int card in hands[pkey]!) {
      ProcyonCardData pcd = ProcyonCardData(card);

      if (pcd.cardType == cardType) {
        return true;
      }
    }

    return false;
  }

  /// Checks if the opponent's hand contains a card of the given type.
  /// Used by the AI to gain a house edge in the casino.
  bool enemyHandContainsCardType(int cardType, [int pkey = 0]) {
    pkey = pkey == 0
        ? currentTurnKey == P1KEY
            ? P2KEY
            : P1KEY
        : pkey;

    for (int card in hands[pkey]!) {
      ProcyonCardData pcd = ProcyonCardData(card);

      if (pcd.cardType == cardType) {
        return true;
      }
    }

    return false;
  }

  /// Returns a score penalty when the AI detects the player has a counter card.
  /// 70% chance of -6 penalty (house edge), 30% chance of no adjustment.
  double getHouseEdgeAdjustment() {
    return game.rnd.nextInt(10) < procyonHouseEdgeRollThreshold ? procyonHouseEdgeScorePenalty : 0;
  }

  bool cardsOnBoardForType(int cardType) {
    return cardsOnBoard[cardType]!.isNotEmpty;
  }

  bool canAcceptPlayerDrop(int payloadCard, int stackType) {
    return canAcceptProcyonPlayerDrop(
      isPlayerTurn: currentTurnKey == P2KEY,
      cardBeingDragged: cardBeingDragged,
      cardPlayedForTurn: cardPlayedForTurn,
      waitingForStackPick: waitingForStackPick,
      gameEndTriggered: gameEndTriggered,
      gameOver: gameOver,
      aiTurnInProgress: aiTurnInProgress,
      animationInProgress: animationInProgress,
      turnCompletionClaimed: turnGuard.completionClaimed,
      playerHandContainsCard: hands[P2KEY]?.contains(payloadCard) ?? false,
      payloadCard: payloadCard,
      draggedCard: currentDraggedCard,
      stackType: stackType,
      draggedCardType: currentDragCardType,
    );
  }

  //////////////////////////////////////////////////////////////////////////////////
  /// UI
  //////////////////////////////////////////////////////////////////////////////////

  List<Widget> getPlayerCardRowWidgets(pkey) {
    List<Widget> widgets = [];

    List<int> hand = hands[pkey]!;

    double left = 0;
    double top = 0;

    Point deckPt = getHandCardPt(pkey == P1KEY ? 1 : 2, 0);

    cardRects[pkey == P1KEY ? 100 : 200] = Rect.fromLTWH(deckPt.x as double, deckPt.y as double, cardWidth, cardHeight);

    widgets.add(
      Positioned(
        left: deckPt.x as double,
        top: deckPt.y as double,
        width: cardWidth,
        height: cardHeight,
        child: getCardWidget(0, pkey, true, true),
      ),
    );

    bool smokeEffectDrawn = false;

    for (int i = 0; i < hand.length; i++) {
      int card = hand[i];

      Point cardPt = getHandCardPt(pkey == P1KEY ? 1 : 2, i + 1);

      cardRects[card] = Rect.fromLTWH(cardPt.x as double, cardPt.y as double, cardWidth, cardHeight);

      widgets.add(
        Positioned(
          left: cardPt.x as double,
          top: cardPt.y as double,
          width: cardWidth,
          height: cardHeight,
          child: getCardWidget(card, pkey, true, pkey == P1KEY),
        ),
      );

      if (card == smokeEffectOnCard && !smokeEffectDrawn) {
        smokeEffectDrawn = true;
        widgets.add(
          Positioned(
            left: cardPt.x as double,
            top: cardPt.y as double,
            width: cardWidth,
            height: cardHeight,
            child: Container(
              width: cardWidth,
              height: cardHeight,
              child: Center(
                child: Container(
                  width: cardWidth * .75,
                  height: cardWidth * .75,
                  child: Image.asset('assets/images/casino/procyon/smokeeffect.png', fit: BoxFit.fill),
                ),
              ),
            ),
          ),
        );
      }
    }

    return widgets;
  }

  List<Widget> getPlayerScoreWidget(pkey) {
    List<Widget> widgets = [];

    cardRects[pkey == P1KEY ? 1000 : 2000] = Rect.fromLTWH(boardWidth - cardWidth, pkey == P1KEY ? 0 : boardHeight - cardHeight - app.standardPadding, cardWidth, cardHeight);

    widgets.add(
      Positioned(
        right: 0,
        top: pkey == P1KEY ? 0 : boardHeight - cardHeight - app.standardPadding,
        width: cardWidth,
        height: cardHeight,
        child: Container(
          width: cardWidth,
          height: cardHeight,
          child: getCardWidget(-1, pkey, false, false),
        ),
      ),
    );

    return widgets;
  }

  List<Widget> getPlayerRowWidgets(int pkey) {
    List<Widget> widgets = [];

    for (Widget w in getPlayerCardRowWidgets(pkey)) {
      widgets.add(w);
    }

    for (Widget w in getPlayerScoreWidget(pkey)) {
      widgets.add(w);
    }

    return widgets;
  }

  String getImageForCard(int card, [int pkey = 0]) {
    int pnum = pkey > 0
        ? (pkey == P1KEY ? 1 : 2)
        : card > 0
            ? int.parse(card.toString()[0])
            : 0;
    int type = card > 0 ? int.parse(card.toString()[1]) : 0;
    int val = card > 0 ? int.parse(card.toString()[2]) : 0;

    String cardName = card > 0 ? types[type - 1] : 'cardback';
    String color = pnum == 1 ? colorArray[0] + colorArray[2] + colorArray[4] : colorArray[1] + colorArray[3] + colorArray[5] + colorArray[7];

    return 'assets/images/casino/procyon/' + cardName + color + '.png';
  }

  Widget getCardWidget(int card, int pkey, bool handCard, bool hide) {
    int type = card > 0 ? int.parse(card.toString()[1]) : 0;
    int val = card > 0 ? int.parse(card.toString()[2]) : 0;

    if (pkey == P1KEY && handCard) {
      hide = true;
    }

    bool isDraggable = pkey == P2KEY &&
        handCard &&
        card > 0 &&
        currentTurnKey == P2KEY &&
        !cardPlayedForTurn &&
        !waitingForStackPick &&
        !gameEndTriggered &&
        !gameOver &&
        !aiTurnInProgress &&
        !animationInProgress &&
        !turnGuard.completionClaimed;

    return Stack(
      children: [
        Draggable<int>(
          data: card,
          maxSimultaneousDrags: isDraggable ? 1 : 0,
          onDragStarted: () {
            app.dismissActiveFlushbar();
            cardBeingDragged = true;
            currentDraggedCard = card;
            currentDragCardType = type;
            currentDragTypeOver = 0;

            setState(() {});
          },
          onDragEnd: (_) {
            cardBeingDragged = false;
            currentDraggedCard = 0;
            currentDragCardType = 0;
            currentDragTypeOver = 0;

            setState(() {});
          },
          feedback: Material(
            color: Colors.transparent,
            child: getCardWithPointsWidget(
                card,
                cardWidth * 1.1,
                cardHeight * 1.1,
                hide,
                card > 0
                    ? 0
                    : pkey == P1KEY
                        ? 1
                        : 2),
          ),
          childWhenDragging: Opacity(
            opacity: .3,
            child: getCardWithPointsWidget(
                card,
                cardWidth,
                cardHeight,
                hide,
                card > 0
                    ? 0
                    : pkey == P1KEY
                        ? 1
                        : 2),
          ),
          child: MouseRegion(
            cursor: isDraggable ? SystemMouseCursors.click : SystemMouseCursors.basic,
            child: Opacity(
              opacity: cardBeingAnimated == card && card != 0 ? .3 : 1.0,
              child: getCardWithPointsWidget(
                  card,
                  cardWidth,
                  cardHeight,
                  hide,
                  card > 0
                      ? 0
                      : pkey == P1KEY
                          ? 1
                          : 2),
            ),
          ),
        ),
        if (card <= 0)
          IgnorePointer(
            ignoring: true,
            child: Container(
              width: cardWidth,
              height: cardHeight,
              child: Center(
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: [
                    Text('(' + (card == 0 ? decks[pkey]!.length.toString() : scorePileCards[pkey]!.length.toString()) + ')', style: TextStyles.DISPLAY_TEXT_MEDIUM),
                    if (card != 0) Text(scores[pkey]!.toString() + 'PTS', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.yellow)),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }

  Widget getCardWithPointsWidget(int card, double width, double height, bool hide, [int pnum = 0]) {
    pnum = card > 0 ? int.parse(card.toString()[0]) : pnum;
    int type = card > 0 ? int.parse(card.toString()[1]) : 0;
    int val = card > 0 ? int.parse(card.toString()[2]) : 0;

    String img = getImageForCard(
        hide ? 0 : card,
        pnum == 1
            ? P1KEY
            : pnum == 2
                ? P2KEY
                : 0);

    return Stack(
      children: [
        Container(
          width: width,
          height: height,
          child: Image.asset(img, fit: BoxFit.fill),
        ),
        if (card > 0 && !hide)
          Positioned(
            left: app.standardPadding * .5,
            bottom: app.standardPadding,
            width: app.standardPadding * 1.5,
            height: app.standardPadding * 1.5,
            child: Container(
              width: app.standardPadding * 1.5,
              height: app.standardPadding * 1.5,
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: pnum == 1 ? Colors.red : Colors.blue,
                borderRadius: BorderRadius.circular(app.standardPadding * .55),
                border: Border.all(width: .5, color: Colors.white),
              ),
              child: Text(val.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL),
            ),
          ),
        if (card > 0 && !hide)
          Positioned(
            right: app.standardPadding * .5,
            bottom: app.standardPadding,
            width: app.standardPadding * 1.5,
            height: app.standardPadding * 1.5,
            child: Container(
              width: app.standardPadding * 1.5,
              height: app.standardPadding * 1.5,
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: pnum == 1 ? Colors.red : Colors.blue,
                borderRadius: BorderRadius.circular(app.standardPadding * .55),
                border: Border.all(width: .5, color: Colors.white),
              ),
              child: Text(val.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL),
            ),
          ),
      ],
    );
  }

  List<Widget> getCardStackWidgets(int type, double slot, int row, int splayedCount, int maxCount) {
    List<Widget> widgets = [];

    List<int> cardsInStack = cardsOnBoard[type]!;

    for (int i = splayedCount - 1; i >= 0; i--) {
      double left = getSlotLeft(slot) + (i * app.standardPadding);
      double top = getSlotTop(row) + (i * app.standardPadding);

      bool highlightStack = i == 0 && cardBeingDragged && (maxCount == 0 || cardsInStack.length < maxCount) && currentDragCardType == type;

      widgets.add(
        Positioned(
          left: left,
          top: top,
          width: cardWidth,
          height: cardHeight,
          child: Container(
            decoration: BoxDecoration(
              border: Border.all(width: 2.0, color: highlightStack ? (currentDragTypeOver == type ? Colors.blue : Colors.white) : Colors.transparent),
            ),
            child: Opacity(
              opacity: .25,
              child: Container(
                width: cardWidth,
                height: cardHeight,
                child: Image.asset('assets/images/casino/procyon/cardwhiteborder.png', fit: BoxFit.fill),
              ),
            ),
          ),
        ),
      );

      widgets.add(
        Positioned(
          left: left - (cardWidth * .5),
          top: top - (cardWidth * .5),
          width: cardWidth * 2,
          height: cardHeight * 2,
          child: Container(
            child: Opacity(
              opacity: .25,
              child: DragTarget<int>(
                onWillAccept: (card) {
                  return card != null &&
                      i == 0 &&
                      (maxCount == 0 || cardsInStack.length < maxCount) &&
                      canAcceptPlayerDrop(card, type);
                },
                onAccept: (card) {
                  if (i == 0 &&
                      (maxCount == 0 || cardsInStack.length < maxCount) &&
                      canAcceptPlayerDrop(card, type)) {
                    cardDroppedInSlot(card, type);
                  }
                },
                onMove: (_) {
                  if (currentDragTypeOver != type) {
                    currentDragTypeOver = type;
                    setState(() {});
                  }
                },
                onLeave: (_) {
                  if (currentDragTypeOver > 0) {
                    currentDragTypeOver = 0;
                    setState(() {});
                  }
                },
                builder: (BuildContext context, List<Object?> candidateData, List<dynamic> rejectedData) {
                  return Container(
                    width: cardWidth * 2,
                    height: cardHeight * 2,
                    color: Colors.transparent,
                  );
                },
              ),
            ),
          ),
        ),
      );
    }

    double left = getSlotLeft(slot);
    double top = getSlotTop(row);

    String cardName = types[type - 1];

    cardRects[type] = Rect.fromLTWH(left, top, cardWidth, cardHeight);

    widgets.add(
      Positioned(
        left: left,
        top: top,
        width: cardWidth,
        height: cardHeight,
        child: IgnorePointer(
          ignoring: true,
          child: Opacity(
              opacity: .3,
              child: Container(
                width: cardWidth,
                height: cardHeight,
                child: Image.asset('assets/images/casino/procyon/' + cardName + 'white.png', fit: BoxFit.fill),
              )),
        ),
      ),
    );

    if (cardsInStack.isNotEmpty) {
      widgets.add(
        Positioned(
          left: left - (app.standardPadding * 3),
          top: top + app.standardPadding,
          width: app.standardPadding * 3,
          height: app.standardPadding * 2,
          child: Container(
            width: app.standardPadding * 3,
            height: app.standardPadding,
            alignment: Alignment.topRight,
            child: Text('(' + cardsInStack.length.toString() + ')', style: TextStyles.DISPLAY_TEXT_XSMALL),
          ),
        ),
      );

      widgets.add(
        Positioned(
          left: left - (app.standardPadding * 3),
          top: top + app.standardPadding * 3,
          width: app.standardPadding * 3,
          height: app.standardPadding * 2,
          child: Container(
            width: app.standardPadding * 3,
            height: app.standardPadding,
            alignment: Alignment.topRight,
            child: Text('(' + pointsInStacks[type]!.toString() + ')', style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
          ),
        ),
      );
    }

    if (stackBeingAnimated != type) {
      for (int i = cardsInStack.length - 1; i >= 0; i--) {
        int card = cardsInStack[i];

        String img = getImageForCard(card);

        double left = splayedCount > 1 ? getSlotLeft(slot) + (i * app.standardPadding) : getSlotLeft(slot);
        double top = splayedCount > 1 ? getSlotTop(row) + (i * app.standardPadding) : getSlotTop(row);

        widgets.add(
          Positioned(
            left: left + (splayedCount == 1 ? i * 3 : 0),
            top: top + (splayedCount == 1 ? i * 3 : 0),
            width: cardWidth,
            height: cardHeight,
            child: IgnorePointer(
              ignoring: true,
              child: Container(
                width: cardWidth,
                height: cardHeight,
                decoration: waitingForStackPick && highlightedStacks.contains(type) ? Decorations.YELLOW_BOX_HIGHLIGHT : BoxDecoration(),
                child: getCardWithPointsWidget(card, cardWidth, cardHeight, false),
              ),
            ),
          ),
        );
      }

      if (waitingForStackPick && highlightedStacks.contains(type) && cardsOnBoardForType(type)) {
        widgets.add(
          Positioned(
            left: left,
            top: top,
            width: cardWidth,
            height: cardHeight,
            child: MouseRegion(
              cursor: currentTurnKey == P2KEY && !gameEndTriggered && !gameOver ? SystemMouseCursors.click : SystemMouseCursors.basic,
              child: GestureDetector(
                onTap: () {
                  if (currentTurnKey == P2KEY &&
                      waitingForStackPick &&
                      highlightedStacks.contains(type) &&
                      !turnGuard.completionClaimed &&
                      !gameEndTriggered &&
                      !gameOver) {
                    stackChosen(type, turnToken: turnGuard.token);
                  }
                },
                child: Container(
                  width: cardWidth,
                  height: cardHeight,
                  color: Colors.transparent,
                ),
              ),
            ),
          ),
        );
      }
    }

    if (helpModeOn) {
      Map<int, String> descs = {
        1: 'ASSASSINS: Hunts Enforcers and Raiders. Req 2x. Goes to Supernova Pile.',
        2: 'IC CRATES: Imperial credits from colonies.',
        3: 'ENFORCERS: Collect IC Crates from colonies or gains favor of Supreme Commanders.',
        4: 'PIRATES: Steals IC Crates from Imperial colonies.',
        5: 'BOUNTY HUNTERS: Hunts Pirates. Req 3x. Goes to Supernova Pile.',
        6: 'RAIDERS: Hunts Enforcers.',
        7: 'MINERS: Digs deep for latinum and keeps credits to themselves. Req 4x.',
        8: 'COMMANDERS: Controls political power. +1pt and +1 card draw when badge is claimed. Lose random card when badge lost.',
        9: 'SUPERNOVAS: Trigger supernovas. Collects Bounty Hunters and Assassins from Supernova Pile. Req 3x. 9 Supernovas ends game.',
      };

      double xoff = 0;
      double yoff = 0;

      if (type == 6) {
        xoff = -1 * app.standardPadding * 3;
        yoff = -1 * app.standardPadding * 3;
      }

      widgets.add(Positioned(
        left: left + xoff,
        top: top + (cardHeight * .75) + yoff,
        width: cardWidth * 2.5,
        height: app.standardPadding * 6,
        child: Container(
          width: cardWidth * 2.5,
          height: app.standardPadding * 6,
          padding: EdgeInsets.all(2),
          decoration: BoxDecoration(
            color: Colors.black,
            border: Border.all(width: 1.0, color: Colors.white),
          ),
          alignment: Alignment.topLeft,
          child: Text(descs[type]!, textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_XXSMALL),
        ),
      ));
    }

    return widgets;
  }

  List<Widget> getSupernovaHoldingStack() {
    List<Widget> widgets = [];

    if (helpModeOn) {
      return widgets;
    }

    double radians = 90 * pi / 180;

    cardRects[-99] = Rect.fromLTWH(getSlotLeft(4), getSlotTop(2) + (cardHeight - (cardHeight * .5)), cardWidth * .66, cardHeight * .66);

    widgets.add(
      Positioned(
        left: getSlotLeft(4),
        top: getSlotTop(2) + (cardHeight - (cardHeight * .5)),
        width: cardWidth * .66,
        height: cardHeight * .66,
        child: Transform.rotate(
          angle: radians,
          child: Container(
            width: cardWidth * .66,
            height: cardHeight * .66,
            decoration: highlightedStacks.contains(-99) ? Decorations.YELLOW_BOX_HIGHLIGHT : BoxDecoration(),
            child: Opacity(
              opacity: .25,
              child: Container(
                child: Image.asset('assets/images/casino/procyon/cardwhiteborder.png', fit: BoxFit.fill),
              ),
            ),
          ),
        ),
      ),
    );

    for (int i = cardsOnBoard[-99]!.length - 1; i >= 0; i--) {
      int card = cardsOnBoard[-99]![i];

      widgets.add(
        Positioned(
          left: getSlotLeft(4),
          top: getSlotTop(2) + (cardHeight - (cardHeight * .5)),
          width: cardWidth * .66,
          height: cardHeight * .66,
          child: Transform.rotate(
            angle: radians,
            child: getCardWithPointsWidget(card, cardWidth * .66, cardHeight * .66, false),
          ),
        ),
      );
    }

    if (cardsOnBoardForType(-99)) {
      widgets.add(
        Positioned(
          left: getSlotLeft(4),
          top: getSlotTop(2) + cardHeight + app.standardPadding,
          width: app.standardPadding * 3,
          height: app.standardPadding * 2,
          child: Container(
            width: app.standardPadding * 3,
            height: app.standardPadding,
            alignment: Alignment.topRight,
            child: Text('(' + cardsOnBoard[-99]!.length.toString() + ')', style: TextStyles.DISPLAY_TEXT_XSMALL),
          ),
        ),
      );

      widgets.add(
        Positioned(
          left: getSlotLeft(4) + (app.standardPadding * 3),
          top: getSlotTop(2) + cardHeight + app.standardPadding,
          width: app.standardPadding * 3,
          height: app.standardPadding * 2,
          child: Container(
            width: app.standardPadding * 3,
            height: app.standardPadding,
            alignment: Alignment.topRight,
            child: Text('(' + pointsInStacks[-99]!.toString() + ')', style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
          ),
        ),
      );

      if (waitingForStackPick && highlightedStacks.contains(-99)) {
        widgets.add(
          Positioned(
            left: getSlotLeft(4),
            top: getSlotTop(2) + (cardHeight - (cardHeight * .5)),
            width: cardWidth * .66,
            height: cardHeight * .66,
            child: Transform.rotate(
              angle: radians,
              child: MouseRegion(
                cursor: currentTurnKey == P2KEY && !turnGuard.completionClaimed && !gameEndTriggered && !gameOver
                    ? SystemMouseCursors.click
                    : SystemMouseCursors.basic,
                child: GestureDetector(
                  onTap: () {
                    if (currentTurnKey == P2KEY &&
                        waitingForStackPick &&
                        highlightedStacks.contains(-99) &&
                        !turnGuard.completionClaimed &&
                        !gameEndTriggered &&
                        !gameOver) {
                      if (cardsOnBoardForType(-99)) {
                        stackChosen(-99, turnToken: turnGuard.token);
                      }
                    }
                  },
                  child: Container(
                    width: cardWidth * .66,
                    height: cardHeight * .66,
                    color: Colors.transparent,
                  ),
                ),
              ),
            ),
          ),
        );
      }
    }

    return widgets;
  }

  Widget getArrowWidget(double left, double topPct, double angle, double width, double height, bool curveLeft, bool curveRight, bool straight) {
    double radians = angle * pi / 180;

    return Positioned(
      left: left,
      top: boardHeight * topPct,
      width: width,
      height: height,
      child: Transform.rotate(
        angle: radians,
        child: Opacity(
          opacity: .7,
          child: Container(
            width: width,
            height: height,
            child: Image.asset(
                'assets/images/casino/procyon/' +
                    (curveLeft
                        ? 'arrowcurveleft.png'
                        : curveRight
                            ? 'arrowcurveright.png'
                            : 'arrowstraightleft.png'),
                fit: BoxFit.fill),
          ),
        ),
      ),
    );
  }

  List<Widget> getSupernovaCounters(int type) {
    List<Widget> widgets = [];

    double imgSize = type == 0 ? cardWidth * .35 : cardWidth * .2;

    if (type == 0) {
      for (int i = 0; i < 3; i++) {
        cardRects[-111 * (i + 1)] = Rect.fromLTWH(getSlotLeft(3) - imgSize - (app.standardPadding * 2), getSlotTop(2) + (i * cardWidth * .35) + (i * app.standardPadding * .5) + app.standardPadding, imgSize, imgSize);

        double sz = imgSize;

        if (supernovas > i) {
          // sz *= 1.25;
        }

        widgets.add(
          Positioned(
            left: getSlotLeft(3) - sz - (app.standardPadding * 2),
            top: getSlotTop(2) + (i * cardWidth * .35) + (i * app.standardPadding * .5) + app.standardPadding,
            width: sz,
            height: sz,
            child: Container(
              width: sz,
              height: sz,
              child: Image.asset(supernovas > i ? 'assets/images/casino/procyon/supernovacounter.png' : 'assets/images/casino/procyon/supernovacounterwhite.png', fit: BoxFit.fill),
            ),
          ),
        );

        if (i == 2) {
          widgets.add(
            Positioned(
              left: getSlotLeft(3) - sz - (app.standardPadding * 2) + sz,
              top: getSlotTop(2) + (i * cardWidth * .35) + (i * app.standardPadding * .5) + app.standardPadding + 5,
              width: sz,
              height: sz,
              child: Container(
                width: sz,
                height: sz,
                child: Text('!!', style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.red, shadows: Decorations.TEXT_WHITE_SHADOW_TIGHT)),
              ),
            ),
          );

          if (gameEndTriggered) {
            widgets.add(Positioned(
              left: getSlotLeft(3) - (sz * 1.4) - (app.standardPadding * 2),
              top: getSlotTop(2) + (i * cardWidth * .35) + (i * app.standardPadding * .5) + app.standardPadding - sz,
              width: sz * 2,
              height: sz * 2,
              child: Container(
                width: sz * 2,
                height: sz * 2,
                child: Image.asset('assets/images/casino/procyon/fireballexploding.png', fit: BoxFit.fill),
              ),
            ));
          }
        }
      }
    } else if (type == 1) {
      widgets.add(
        Positioned(
          left: getSlotLeft(1) + (cardWidth * .5) + app.standardPadding + app.standardPadding - (imgSize * .5),
          top: getSlotTop(2) + cardHeight + (app.standardPadding) + (imgSize * .5),
          width: imgSize,
          height: imgSize,
          child: Container(
            width: imgSize,
            height: imgSize,
            child: Image.asset('assets/images/casino/procyon/supernovacounterwhite.png', fit: BoxFit.fill),
          ),
        ),
      );
    } else if (type == 2) {
      widgets.add(
        Positioned(
          left: getSlotLeft(5) + (cardWidth * .5) + app.standardPadding - (imgSize * .5),
          top: getSlotTop(2) + cardHeight + (app.standardPadding) + (imgSize * .5),
          width: imgSize,
          height: imgSize,
          child: Container(
            width: imgSize,
            height: imgSize,
            child: Image.asset('assets/images/casino/procyon/supernovacounterwhite.png', fit: BoxFit.fill),
          ),
        ),
      );
    } else if (type == 3) {
      widgets.add(
        Positioned(
          left: getSlotLeft(4) + (cardWidth * .33) - (imgSize * .5),
          top: getSlotTop(2) + (cardHeight) - (imgSize * 1.75),
          width: imgSize,
          height: imgSize,
          child: Container(
            width: imgSize,
            height: imgSize,
            child: Image.asset('assets/images/casino/procyon/supernovacounterwhite.png', fit: BoxFit.fill),
          ),
        ),
      );
    }

    return widgets;
  }

  Future animateCardToLocation(
    String img,
    Rect startRect,
    Rect endRect,
    Function callbackFn, {
    int? turnToken,
  }) async {
    if (turnToken != null && !turnGuard.isCurrent(turnToken)) {
      return;
    }

    animationLeft = startRect.left;
    animationTop = startRect.top;
    animationWidth = startRect.width;
    animationHeight = startRect.height;
    animationImage = img;

    setState(() {});

    Future.delayed(Duration(milliseconds: 20), () {
      if (turnToken != null && !turnGuard.isCurrent(turnToken)) {
        return;
      }

      animationLeft = endRect.left;
      animationTop = endRect.top;
      animationWidth = endRect.width;
      animationHeight = endRect.height;
      animationInProgress = true;

      setState(() {});

      Future.delayed(Duration(milliseconds: animationDuration + 50), () {
        if (turnToken != null && !turnGuard.isCurrent(turnToken)) {
          return;
        }

        animationLeft = startRect.left;
        animationTop = startRect.top;
        animationWidth = startRect.width;
        animationHeight = startRect.height;
        animationInProgress = false;
        animationImage = 'assets/images/spacer.png';

        callbackFn();
      });
    });
  }

  Widget getCommanderBadgeWidget() {
    double imgSize = cardWidth * .7;

    double left = 0;
    double top = 0;

    if (commanderBadgeOwner == 0) {
      left = getSlotLeft(8) + cardWidth + app.standardPadding;
      top = getSlotTop(1) + (cardHeight * .5) - (imgSize * .5);
    } else if (commanderBadgeOwner == P1KEY) {
      left = getSlotLeft(6);
      top = (cardHeight * .5) - (imgSize * .5);
    } else if (commanderBadgeOwner == P2KEY) {
      left = getSlotLeft(6);
      top = boardHeight - (cardHeight * .5) - (imgSize * .5);
    }

    return Positioned(
      left: left,
      top: top,
      width: imgSize * 2,
      height: imgSize,
      child: Opacity(
        opacity: badgeAnimationInProgress ? 0 : 1,
        child: Stack(
          children: [
            Container(
              width: imgSize,
              height: imgSize,
              child: Image.asset('assets/images/casino/procyon/commanderbadge.png', fit: BoxFit.fill),
            ),
            Container(
              width: imgSize * 2,
              height: imgSize,
              margin: EdgeInsets.only(left: imgSize * .95),
              child: Center(
                child: Text('1PT\n1CARD', textAlign: TextAlign.left, style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.yellow)),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget getCurrentTurnMarker() {
    double imgSize = cardWidth * .5;

    return Positioned(
      left: boardWidth - (cardWidth * 2),
      top: currentTurnKey == P1KEY ? ((cardHeight * .5) - (imgSize * .5)) : (boardHeight - (cardHeight * .5) - (imgSize * .5)),
      width: imgSize,
      height: imgSize,
      child: Container(
        width: imgSize,
        height: imgSize,
        child: Image.asset('assets/images/casino/procyon/' + (currentTurnKey == P1KEY ? 'turn1' : 'turn2') + '.png', fit: BoxFit.fill),
      ),
    );
  }

  Widget getHelpWidget() {
    return Positioned(
      right: 0,
      top: boardHeight * .5,
      width: app.standardPadding * 5,
      height: app.standardPadding * 5,
      child: MouseRegion(
        cursor: SystemMouseCursors.click,
        child: GestureDetector(
          onTap: () {
            helpModeOn = !helpModeOn;
            setState(() {});
          },
          child: Container(
            width: app.standardPadding * 5,
            height: app.standardPadding * 5,
            color: Colors.transparent,
            child: Center(
              child: Image.asset('assets/images/help.png', fit: BoxFit.fill),
            ),
          ),
        ),
      ),
    );
  }

  Widget getGameBoardWidget() {
    return Container(
      width: boardWidth,
      height: boardHeight,
      clipBehavior: Clip.none,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          getHelpWidget(),
          getArrowWidget(getSlotLeft(1.25), .25, -10, cardWidth * 1.25, cardHeight * 1.25, false, true, false),
          getArrowWidget(getSlotLeft(2.75), .2, -180, cardWidth * 1.75, cardHeight * 1.25, false, false, true),
          getArrowWidget(getSlotLeft(4.75), .2, 0, cardWidth * 1.75, cardHeight * 1.25, false, false, true),
          getArrowWidget(getSlotLeft(6.75), .2, -180, cardWidth * 1.75, cardHeight * 1.25, false, false, true),
          getArrowWidget(getSlotLeft(5.75), .38, 100, cardWidth * 1, cardHeight * 1, true, false, false),
          getArrowWidget(getSlotLeft(5.75), .45, -180, cardWidth * 1.75, cardHeight * 1.25, false, false, true),
          getArrowWidget(getSlotLeft(6.25), .38, -100, cardWidth * 1, cardHeight * 1, false, true, false),
          getCurrentTurnMarker(),
          for (Widget w in getCardStackWidgets(5, 1, 2, 3, 3)) w,
          for (Widget w in getCardStackWidgets(4, 2, 1, 1, 0)) w,
          for (Widget w in getCardStackWidgets(9, 3, 2, 3, 3)) w,
          for (Widget w in getCardStackWidgets(2, 4, 1, 1, 0)) w,
          for (Widget w in getCardStackWidgets(1, 5, 2, 2, 2)) w,
          for (Widget w in getCardStackWidgets(3, 6, 1, 1, 0)) w,
          for (Widget w in getCardStackWidgets(8, 8, 1, 1, 0)) w,
          for (Widget w in getCardStackWidgets(6, 7, 2, 1, 0)) w,
          for (Widget w in getCardStackWidgets(7, 8, 2, 4, 4)) w,
          for (Widget w in getSupernovaCounters(0)) w,
          for (Widget w in getSupernovaCounters(1)) w,
          for (Widget w in getSupernovaCounters(2)) w,
          for (Widget w in getSupernovaCounters(3)) w,
          for (Widget w in getSupernovaHoldingStack()) w,
          getCommanderBadgeWidget(),
          getCurrentTurnMarker(),
          for (Widget w in getPlayerRowWidgets(P1KEY)) w,
          for (Widget w in getPlayerRowWidgets(P2KEY)) w,
          AnimatedPositioned(
            duration: Duration(milliseconds: animationInProgress ? animationDuration : 0),
            left: animationLeft,
            top: animationTop,
            width: animationWidth,
            height: animationHeight,
            child: IgnorePointer(
              ignoring: true,
              child: Opacity(
                opacity: animationInProgress ? 1.0 : 0,
                child: AnimatedContainer(
                  duration: Duration(milliseconds: animationInProgress ? animationDuration : 0),
                  width: animationWidth,
                  height: animationHeight,
                  child: Image.asset(animationImage, fit: BoxFit.fill),
                ),
              ),
            ),
          ),
          // badge animation
          AnimatedPositioned(
            duration: Duration(milliseconds: 250),
            left: animateBadgeToPlayerKey == 0
                ? getSlotLeft(8) + cardWidth + app.standardPadding
                : animateBadgeToPlayerKey == P1KEY
                    ? 2
                    : getSlotLeft(6),
            top: animateBadgeToPlayerKey == 0
                ? getSlotTop(1) + (cardHeight * .5) - (cardWidth * .7 * .5)
                : animateBadgeToPlayerKey == P1KEY
                    ? (cardHeight * .5) - (cardWidth * .7 * .5)
                    : boardHeight - (cardHeight * .5) - (cardWidth * .7 * .5),
            width: cardWidth * .7,
            height: cardWidth * .7,
            child: IgnorePointer(
              ignoring: true,
              child: Opacity(
                opacity: badgeAnimationInProgress ? 1.0 : 0,
                child: Container(
                  width: cardWidth * .7,
                  height: cardWidth * .7,
                  child: Image.asset('assets/images/casino/procyon/commanderbadge.png', fit: BoxFit.fill),
                ),
              ),
            ),
          ),
          if (gameOver)
            Positioned(
              left: 0,
              top: 0,
              width: boardWidth,
              height: boardHeight,
              child: Container(
                width: boardWidth,
                height: boardHeight,
                color: Colors.black87,
                child: Center(
                  child: Container(
                    width: boardWidth,
                    height: boardHeight * .5,
                    decoration: BoxDecoration(
                      color: Color.fromARGB(255, 240, 63, 8),
                      border: Border.all(width: 1.0, color: Colors.white),
                      image: DecorationImage(
                        image: AssetImage('assets/images/casino/procyon/cardtablebackground.png'),
                        fit: BoxFit.fitWidth,
                      ),
                    ),
                    padding: EdgeInsets.all(app.standardPadding * 5),
                    child: Center(
                      child: Column(
                        children: [
                          Row(
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              scores[P2KEY]! > scores[P1KEY]!
                                  ? Text('PLAYER WINS! PLAYER EARNS \$' + (game.currentCasinoWager * 2).toString() + ' IMPERIAL CREDITS!', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM)
                                  : scores[P1KEY]! > scores[P2KEY]!
                                      ? Text('HOUSE WINS!\nPLAYER HAS LOST \$' + game.currentCasinoWager.toString() + ' IMPERIAL CREDITS!', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM)
                                      : Text('THE GAME IS TIED! THE HOUSE WINS TIES...\nPLAYER HAS LOST \$' + game.currentCasinoWager.toString() + ' IMPERIAL CREDITS!', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                            ],
                          ),
                          SizedBox(height: app.standardPadding * 5),
                          AppButtonWidget(
                            'CLICK HERE TO PLAY AGAIN',
                            width: app.displayWidth * .25,
                            height: app.displayWidth * .25 * .2,
                            disabled: settlementInProgress,
                            disabledClickMsg: 'WAITING FOR THE PREVIOUS GAME TO SETTLE...',
                            clickFn: () {
                              gameOver = false;
                              gameEndTriggered = false;
                              supernovas = 0;

                              for (int t in ctypes) {
                                cardsOnBoard[t] = [];
                                pointsInStacks[t] = 0;
                              }
                              cardsOnBoard[-99] = [];
                              pointsInStacks[-99] = 0;

                              for (int i = 0; i < 2; i++) {
                                decks[parr[i]] = [];

                                hands[parr[i]] = [];
                                scores[parr[i]] = 0;
                                scorePileCards[parr[i]] = [];
                              }

                              startGameClicked();
                            },
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }

  /////////////////////////////////////////////////////////////////////////////
  /// ACTIONS
  /////////////////////////////////////////////////////////////////////////////

  void completeCurrentTurn({required int turnToken, bool addPause = false}) {
    if (!turnGuard.claimCompletion(turnToken)) {
      return;
    }

    int playerKey = currentTurnKey;
    drawCard(
      playerKey,
      addPause,
      true,
      () => advanceTurn(true, turnToken),
      turnToken: turnToken,
    );
    setState(() {});
  }

  void advanceTurn(bool addPause, int turnToken) {
    if (!turnGuard.isCurrent(turnToken)) {
      return;
    }

    if (addPause) {
      Future.delayed(Duration(milliseconds: 250), () {
        advanceTurn(false, turnToken);
      });
      return;
    }

    if (!turnGuard.advance(turnToken)) {
      return;
    }

    cardBeingDragged = false;
    currentDraggedCard = 0;
    currentDragCardType = 0;
    currentDragTypeOver = 0;
    cardPlayedForTurn = false;
    waitingForStackPick = false;
    highlightedStacks = [];
    followUpStackToEmpty = 0;

    aiTurnInProgress = false;
    animationInProgress = false;
    cardBeingAnimated = 0;
    stackBeingAnimated = 0;

    badgeAnimationInProgress = false;
    animateBadgeToPlayerKey = 0;
    smokeEffectOnCard = 0;

    if (currentTurnKey == P1KEY) {
      currentTurnKey = P2KEY;
      cardPlayedForTurn = false;

      if (hands[currentTurnKey]!.isEmpty) {
        gameEndTriggered = true;
        int endingTurnToken = turnGuard.token;

        // show animations?

        Future.delayed(Duration(milliseconds: 500), () {
          doGameOver(endingTurnToken);
        });

        setState(() {});
        return;
      }
    } else {
      currentTurnKey = P1KEY;

      if (hands[currentTurnKey]!.isEmpty) {
        gameEndTriggered = true;
        int endingTurnToken = turnGuard.token;

        // show animations?

        Future.delayed(Duration(milliseconds: 500), () {
          doGameOver(endingTurnToken);
        });

        setState(() {});
        return;
      }

      startAiTurn(true);
    }

    setState(() {});
  }

  void drawCard(
    int pkey,
    bool addPause,
    bool withAnimation,
    Function callbackFn, {
    required int turnToken,
  }) {
    if (!turnGuard.isCurrent(turnToken)) {
      return;
    }

    if (addPause) {
      Future.delayed(Duration(milliseconds: 250), () {
        drawCard(pkey, false, withAnimation, callbackFn, turnToken: turnToken);
      });
      return;
    }

    final int? reservedCard = reserveProcyonCard(decks[pkey]!);
    if (reservedCard == null) {
      callbackFn();
      return;
    }
    final int card = reservedCard;

    if (withAnimation) {
      Point cardPt = getHandCardPt(pkey == P1KEY ? 1 : 2, commanderBadgeOwner == pkey ? 5 : 4);

      Rect lastCardRect = Rect.fromLTWH(cardPt.x as double, cardPt.y as double, cardWidth, cardHeight);
      lastCardRect = lastCardRect.shift(Offset((1 * app.standardPadding) + cardWidth, 0));

      animateCardToLocation(
        pkey == P1KEY ? getImageForCard(0, P1KEY) : getImageForCard(card, pkey),
        cardRects[pkey == P1KEY ? 100 : 200]!,
        lastCardRect,
        () {
          if (!turnGuard.isCurrent(turnToken)) {
            return;
          }

          hands[pkey]!.add(card);
          callbackFn();
        },
        turnToken: turnToken,
      );
    } else {
      hands[pkey]!.add(card);

      callbackFn();
    }
  }

  void cardDroppedInSlot(int card, int stackType) {
    if (!canAcceptPlayerDrop(card, stackType)) {
      return;
    }

    int turnToken = turnGuard.token;
    List<int> cardsInStack = cardsOnBoard[stackType]!;
    cardsInStack.insert(0, card);
    hands[P2KEY]!.remove(card);
    cardPlayedForTurn = true;

    sumStackPoints();

    // types
    // 1:ninja, x5, 1,1,1,1,2 (2nd goes after raiders and enforcers)
    // 2:iccrate, x7, 1,1,2,2,3,3,4 (imperial credit crates)
    // 3:enforcer, x4, 1,1,2,2 (1x goes after crates and commanders)
    // 4:vanguard, x4, 2,3,3,4 (1x goes after crates)
    // 5:bountyhunter, x6, 1,1,1,1,2,2, (3x goes after vanguards)
    // 6:raider, x3, 1,2,3 (1x goes after enforcers)
    // 7:miner, x10, 1,1,1,1,1,1,2,2,2,3 (4th takes pile)
    // 8:commander, x5, 2,2,2,2,2 (gives players +1 hand size when controlled)
    // 9:supernova, x6, - (game trigger - 9 ends game, 3 collects cards)

    bool drawCardImmediately = false;
    int emptyStackImmediately = 0;

    if (stackType == 1) {
      if (cardsInStack.length == 2) {
        if (cardsOnBoard[3]!.isEmpty && cardsOnBoard[6]!.isEmpty) {
          emptyStackImmediately = 1;
          drawCardImmediately = true;
        } else if (cardsOnBoard[3]!.isNotEmpty && cardsOnBoard[6]!.isNotEmpty) {
          waitingForStackPick = true;
          highlightedStacks = [3, 6];
          followUpStackToEmpty = 1;
        } else if (cardsOnBoard[3]!.isNotEmpty) {
          waitingForStackPick = true;
          highlightedStacks = [3];
          followUpStackToEmpty = 1;
        } else if (cardsOnBoard[6]!.isNotEmpty) {
          waitingForStackPick = true;
          highlightedStacks = [6];
          followUpStackToEmpty = 1;
        }
      } else {
        drawCardImmediately = true;
      }
    } else if (stackType == 2) {
      drawCardImmediately = true;
    } else if (stackType == 3) {
      if (cardsOnBoard[2]!.isEmpty && cardsOnBoard[8]!.isEmpty) {
        drawCardImmediately = true;
      } else if (cardsOnBoard[2]!.isNotEmpty && cardsOnBoard[8]!.isNotEmpty) {
        waitingForStackPick = true;
        highlightedStacks = [2, 8];
      } else if (cardsOnBoard[2]!.isNotEmpty) {
        waitingForStackPick = true;
        highlightedStacks = [2];
      } else if (cardsOnBoard[8]!.isNotEmpty) {
        waitingForStackPick = true;
        highlightedStacks = [8];
      }
    } else if (stackType == 4) {
      if (cardsOnBoard[2]!.isNotEmpty) {
        waitingForStackPick = true;
        highlightedStacks = [2];
      } else {
        drawCardImmediately = true;
      }
    } else if (stackType == 5) {
      if (cardsInStack.length == 3) {
        if (cardsOnBoardForType(4)) {
          waitingForStackPick = true;
          highlightedStacks = [4];
          followUpStackToEmpty = 5;
        } else {
          emptyStackImmediately = 5;
          drawCardImmediately = true;
        }
      } else {
        drawCardImmediately = true;
      }
    } else if (stackType == 6) {
      if (cardsOnBoard[3]!.isNotEmpty) {
        waitingForStackPick = true;
        highlightedStacks = [3];
      } else {
        drawCardImmediately = true;
      }
    } else if (stackType == 7) {
      if (cardsInStack.length == 4) {
        waitingForStackPick = true;
        highlightedStacks = [7];
      } else {
        drawCardImmediately = true;
      }
    } else if (stackType == 8) {
      drawCardImmediately = true;
    } else if (stackType == 9) {
      if (cardsInStack.length == 3) {
        if (cardsOnBoardForType(-99)) {
          waitingForStackPick = true;
          highlightedStacks = [-99];
          followUpStackToEmpty = 9;
        } else {
          emptyStackImmediately = 9;
        }
      } else {
        drawCardImmediately = true;
      }
    }

    if (emptyStackImmediately != 0) {
      if (cardsOnBoardForType(emptyStackImmediately)) {
        stackChosen(emptyStackImmediately, turnToken: turnToken);
      } else {
        completeCurrentTurn(turnToken: turnToken, addPause: true);
      }
    } else {
      if (drawCardImmediately) {
        Future.delayed(Duration(milliseconds: 150), () {
          completeCurrentTurn(turnToken: turnToken, addPause: true);
        });
      }
    }

    setState(() {});
  }

  Future stackChosen(
    int stackType, {
    int? turnToken,
  }) async {
    final int activeTurnToken = turnToken ?? turnGuard.token;
    if (!turnGuard.isCurrent(activeTurnToken) || stackBeingAnimated != 0 || animationInProgress) {
      return;
    }

    if (cardsOnBoard[stackType]!.isNotEmpty) {
      int topCard = cardsOnBoard[stackType]!.first;

      waitingForStackPick = false;
      stackBeingAnimated = stackType;

      Rect startRect = cardRects[stackType]!;
      Rect endRect = cardRects[currentTurnKey == P1KEY ? 1000 : 2000]!;

      if (stackType == 1 || stackType == 5) {
        endRect = cardRects[-99]!;
      } else if (stackType == 9) {
        endRect = cardRects[(supernovas + 1) * -111]!;
      } else {
        endRect = endRect.shift(Offset(-2 * app.standardPadding, 0));
      }

      if (stackType == 8) {
        badgeAnimationInProgress = true;
        animateBadgeToPlayerKey = currentTurnKey;

        bool drawCommanderCard = commanderBadgeOwner != currentTurnKey;

        int discardRandomCardFromPlayer = 0;
        if (commanderBadgeOwner != currentTurnKey && commanderBadgeOwner != 0) {
          discardRandomCardFromPlayer = commanderBadgeOwner;
        }

        commanderBadgeOwner = currentTurnKey;

        Future.delayed(Duration(milliseconds: 255), () {
          if (!turnGuard.isCurrent(activeTurnToken)) {
            return;
          }

          badgeAnimationInProgress = false;

          if (drawCommanderCard) {
            drawCard(currentTurnKey, false, true, () {}, turnToken: activeTurnToken);
          }

          if (discardRandomCardFromPlayer > 0 && hands[discardRandomCardFromPlayer]!.isNotEmpty) {
            smokeEffectOnCard = hands[discardRandomCardFromPlayer]![game.rnd.nextInt(hands[discardRandomCardFromPlayer]!.length)];

            Future.delayed(Duration(milliseconds: 250), () {
              if (!turnGuard.isCurrent(activeTurnToken)) {
                return;
              }

              hands[discardRandomCardFromPlayer]!.remove(smokeEffectOnCard);
              smokeEffectOnCard = 0;
              setState(() {});
            });
          }
        });
      }

      animateCardToLocation(getImageForCard(topCard), startRect, endRect, () {
        if (!turnGuard.isCurrent(activeTurnToken)) {
          return;
        }

        waitingForStackPick = false;
        stackBeingAnimated = 0;

        if (stackType == 9) {
          supernovas++;
        }

        if (stackType == 1 || stackType == 5) {
          for (int card in cardsOnBoard[stackType]!) {
            cardsOnBoard[-99]!.insert(0, card);
          }
        } else {
          for (int card in cardsOnBoard[stackType]!) {
            scorePileCards[currentTurnKey]!.insert(0, card);
          }
        }

        cardsOnBoard[stackType]!.clear();

        sumStackPoints();
        sumScores();

        if (stackType == 9) {
          if (supernovas == 3) {
            gameEndTriggered = true;

            // show animations?

            Future.delayed(Duration(milliseconds: 500), () {
              doGameOver(activeTurnToken);
            });

            setState(() {});
            return;
          }
        }

        Future.delayed(Duration(milliseconds: 100), () {
          if (!turnGuard.isCurrent(activeTurnToken)) {
            return;
          }

          aiTurnInProgress = false;

          if (followUpStackToEmpty != 0) {
            int nextStackToEmpty = followUpStackToEmpty;
            followUpStackToEmpty = 0;

            if (cardsOnBoardForType(nextStackToEmpty)) {
              stackChosen(nextStackToEmpty, turnToken: activeTurnToken);
            } else {
              completeCurrentTurn(turnToken: activeTurnToken);
            }
          } else {
            completeCurrentTurn(turnToken: activeTurnToken);
          }
        });
      }, turnToken: activeTurnToken);
    } else {
      Future.delayed(Duration(milliseconds: 100), () {
        if (!turnGuard.isCurrent(activeTurnToken)) {
          return;
        }

        aiTurnInProgress = false;

        if (followUpStackToEmpty != 0) {
          int nextStackToEmpty = followUpStackToEmpty;
          followUpStackToEmpty = 0;

          if (cardsOnBoardForType(nextStackToEmpty)) {
            stackChosen(nextStackToEmpty, turnToken: activeTurnToken);
          } else {
            completeCurrentTurn(turnToken: activeTurnToken);
          }
        } else {
          completeCurrentTurn(turnToken: activeTurnToken);
        }
      });
    }
  }

  void drawCardFromDeck(int pnum) {
    if (!hands.containsKey(pnum)) {
      hands[pnum] = [];
    }

    hands[pnum]!.add(decks[pnum]!.removeAt(0));
  }

  void doGameOver(int turnToken) {
    if (!turnGuard.isCurrent(turnToken)) {
      return;
    }

    turnGuard.reset();
    bool playerWins = scores[P2KEY]! > scores[P1KEY]!;
    bool tieScore = scores[P1KEY]! == scores[P2KEY]!;

    gameOver = true;
    game.casinoGameFinished = true;
    highlightedStacks.clear();

    if (game.currentCasinoWager > 0) {
      settlementInProgress = true;

      if (playerWins) {
        app.galaxyManager.playerEndsCasinoGame(game.activeGalaxyID, game.player.currentShipID, 'procyon', game.currentCasinoWager * 2, (result) {
          settlementInProgress = false;
          if (result == ProtocolCodes.SUCCESS) {
            game.player.currentShip.credits += game.currentCasinoWager * 2;
            game.player.experience += 4;
          } else {
            app.showFlushbarMessage('UNABLE TO SETTLE PROCYON GAME. CREDITS WERE NOT AWARDED.');
          }
          if (mounted) {
            setState(() {});
          }
        });
      } else {
        app.galaxyManager.playerEndsCasinoGame(game.activeGalaxyID, game.player.currentShipID, 'procyon', tieScore ? 0 : -game.currentCasinoWager, (result) {
          settlementInProgress = false;
          if (result != ProtocolCodes.SUCCESS) {
            app.showFlushbarMessage('UNABLE TO SETTLE PROCYON GAME.');
          }
          if (mounted) {
            setState(() {});
          }
        });
      }
    }

    setState(() {});
  }

  /////////////////////////////////////////////////////////////////////////////
  /// AI
  /////////////////////////////////////////////////////////////////////////////
  Future startAiTurn(bool addPause) async {
    if (currentTurnKey != P1KEY || aiTurnInProgress || gameEndTriggered || gameOver) {
      return;
    }

    int turnToken = turnGuard.token;
    aiTurnInProgress = true;

    if (addPause) {
      Future.delayed(Duration(milliseconds: 250), () {
        runAiTurn(turnToken);
      });
      setState(() {});
      return;
    }

    runAiTurn(turnToken);
  }

  void runAiTurn(int turnToken) {
    if (!turnGuard.isCurrent(turnToken) || currentTurnKey != P1KEY || !aiTurnInProgress || gameEndTriggered || gameOver) {
      return;
    }

    calculateAiMove((aiMove) {
      if (!turnGuard.isCurrent(turnToken) || currentTurnKey != P1KEY || !aiTurnInProgress) {
        return;
      }

      // animate from hand to board
      Rect startRect = cardRects[aiMove.cardToPlay]!;
      Rect endRect = cardRects[aiMove.slotToPlayIn]!;
      cardBeingAnimated = aiMove.cardToPlay;

      animateCardToLocation(getImageForCard(aiMove.cardToPlay), startRect, endRect, () {
        if (!turnGuard.isCurrent(turnToken) || currentTurnKey != P1KEY || !aiTurnInProgress || !hands[P1KEY]!.contains(aiMove.cardToPlay)) {
          return;
        }

        cardBeingAnimated = 0;
        cardsOnBoard[aiMove.slotToPlayIn]!.insert(0, aiMove.cardToPlay);
        hands[P1KEY]!.remove(aiMove.cardToPlay);

        sumStackPoints();

        // choose a pile
        if (aiMove.slotToTake != 0) {
          Future.delayed(Duration(milliseconds: 150), () {
            if (!turnGuard.isCurrent(turnToken)) {
              return;
            }

            followUpStackToEmpty = aiMove.followUpStackToEmpty;

            if (cardsOnBoardForType(aiMove.slotToTake)) {
              stackChosen(aiMove.slotToTake, turnToken: turnToken);
            } else {
              if (cardsOnBoardForType(followUpStackToEmpty)) {
                stackChosen(followUpStackToEmpty, turnToken: turnToken);
              } else {
                completeCurrentTurn(turnToken: turnToken, addPause: true);
              }
            }
          });
        } else {
          // just place the card and go
          Future.delayed(Duration(milliseconds: 150), () {
            if (!turnGuard.isCurrent(turnToken)) {
              return;
            }

            if (aiMove.followUpStackToEmpty != 0) {
              if (cardsOnBoardForType(aiMove.followUpStackToEmpty)) {
                stackChosen(aiMove.followUpStackToEmpty, turnToken: turnToken);
              } else {
                completeCurrentTurn(turnToken: turnToken, addPause: true);
              }
            } else {
              completeCurrentTurn(turnToken: turnToken, addPause: true);
            }
          });
        }
      }, turnToken: turnToken);
    });
  }

  Future calculateAiMove(Function(ProcyonAiMove) callbackFn) async {
    List<int> hand = hands[P1KEY]!;

    List<ProcyonAiMove> aiMoves = [];

    for (int card in hand) {
      ProcyonCardData cardData = ProcyonCardData(card);

      List<int> cardsInStack = cardsOnBoard[cardData.cardType]!;
      int pointsInStack = pointsInStacks[cardData.cardType]!;
      int pointsInStackWithCard = pointsInStack + cardData.cardValue;

      bool aiWinning = scores[P1KEY]! >= scores[P2KEY]!;

      // types
      // 1:ninja, x5, 1,1,1,1,2 (2nd goes after raiders and enforcers)
      // 2:iccrate, x7, 1,1,2,2,3,3,4 (imperial credit crates)
      // 3:enforcer, x4, 1,1,2,2 (1x goes after crates and commanders)
      // 4:vanguard, x4, 2,3,3,4 (1x goes after crates)
      // 5:bountyhunter, x6, 1,1,1,1,2,2, (3x goes after vanguards)
      // 6:raider, x3, 1,2,3 (1x goes after enforcers)
      // 7:miner, x10, 1,1,1,1,1,1,2,2,2,3 (4th takes pile)
      // 8:commander, x5, 2,2,2,2,2 (gives players +1 hand size when controlled)
      // 9:supernova, x6, - (game trigger - 9 ends game, 3 collects cards)

      if (cardData.cardType == 1) {
        if (cardsInStack.length == 1) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, cardsOnBoardForType(3) ? 3 : 0, pointsInStacks[3]! * 1.0, 1));
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, cardsOnBoardForType(6) ? 6 : 0, pointsInStacks[6]! * 1.0, 1));
        } else {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
              1 + (enemyHandContainsCardType(1) ? getHouseEdgeAdjustment() : (handContainsCardType(1) ? 5 : 0)), 0));
        }
      } else if (cardData.cardType == 2) {
        aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
            handContainsCardType(4) || handContainsCardType(3)
                ? cardData.cardValue + 2 + (enemyHandContainsCardType(4) || enemyHandContainsCardType(3) ? getHouseEdgeAdjustment() : (handContainsCardType(4) || handContainsCardType(3) ? 5 : 0))
                : 0, 0));
      } else if (cardData.cardType == 3) {
        if (cardsOnBoardForType(2)) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 2,
              (pointsInStacks[2]! * 1.0) + (enemyHandContainsCardType(6) ? getHouseEdgeAdjustment() : (handContainsCardType(6) ? 5 : 0)), 0));
        }

        if (cardsOnBoardForType(8)) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 8,
              (pointsInStacks[8]! * 1.0) + (commanderBadgeOwner == P2KEY ? 5 : 2) + (enemyHandContainsCardType(6) ? getHouseEdgeAdjustment() : (handContainsCardType(6) ? 5 : 0)), 0));
        }

        aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
            (enemyHandContainsCardType(6) ? getHouseEdgeAdjustment() : 0), 0));
      } else if (cardData.cardType == 4) {
        if (cardsOnBoardForType(2)) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 2, pointsInStacks[2]! * 2.0, 0));
        }

        aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0, 0, 0));
      } else if (cardData.cardType == 5) {
        if (cardsInStack.length == 2) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, cardsOnBoardForType(4) ? 4 : 0, pointsInStacks[4]! * 1.5, 5));
        } else if (cardsInStack.length == 1) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
              (enemyHandContainsCardType(5) ? getHouseEdgeAdjustment() : (handContainsCardType(5) ? 5 : 2)), 0));
        } else {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0, 1, 0));
        }
      } else if (cardData.cardType == 6) {
        aiMoves.add(ProcyonAiMove(card, cardData.cardType, cardsOnBoardForType(3) ? 3 : 0,
            (pointsInStacks[3]! * 1.0) + (enemyHandContainsCardType(1) ? getHouseEdgeAdjustment() * .5 : 2), 0));
      } else if (cardData.cardType == 7) {
        if (cardsInStack.length == 3) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 7, pointsInStackWithCard * 1.0, 0));
        } else if (cardsInStack.length == 2) {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
              (handContainsCardType(7) ? pointsInStackWithCard * 1.0 : 0) + (enemyHandContainsCardType(7) ? getHouseEdgeAdjustment() : (handContainsCardType(7) ? 5 : 0)), 0));
        } else {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0, 1, 0));
        }
      } else if (cardData.cardType == 8) {
        aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0,
            (handContainsCardType(3) ? pointsInStackWithCard * 1.0 : 1) + (enemyHandContainsCardType(3) ? getHouseEdgeAdjustment() : (handContainsCardType(3) ? 5 : 0)), 0));
      } else if (cardData.cardType == 9) {
        int ptsInHoldingStack = pointsInStacks[-99]!;
        bool wouldWinWithPtsInHoldingStack = (scores[P1KEY]! + ptsInHoldingStack) >= scores[P2KEY]!;

        if (cardsInStack.length == 3) {
          continue;
        } else if (cardsInStack.length == 2) {
          // this will claim the stack
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, -99, ((ptsInHoldingStack * 1.0) + (supernovas > 0 ? (aiWinning || wouldWinWithPtsInHoldingStack ? 999 : -999) : 0)), 9));
        } else if (cardsInStack.length == 1) {
          // put 2nd on stack, and risk setting up opponent
          aiMoves.add(ProcyonAiMove(
              card,
              cardData.cardType,
              0,
              scoreSecondProcyonSupernova(
                holdingStackPoints: ptsInHoldingStack,
                collectedSupernovas: supernovas,
                houseIsWinning: aiWinning,
                houseWouldWinWithHoldingStack: wouldWinWithPtsInHoldingStack,
                playerHasSupernova: enemyHandContainsCardType(9),
              ),
              0));
        } else {
          aiMoves.add(ProcyonAiMove(card, cardData.cardType, 0, (ptsInHoldingStack * 2) + (supernovas > 0 ? (aiWinning ? (supernovas * 2) : (supernovas * -2)) : 0), 0));
        }
      }
    }

    aiMoves.shuffle();

    ProcyonAiMove chosenMove = aiMoves.first;
    double highestScore = -9999;

    for (ProcyonAiMove aiMove in aiMoves) {
      if (aiMove.score > highestScore) {
        chosenMove = aiMove;
        highestScore = aiMove.score;
      }
    }

    callbackFn(chosenMove);
  }

  @override
  Widget build(BuildContext context) {
    btnw = app.displayWidth * .2;
    btnh = app.displayWidth * .175 * .25;

    cardWidth = app.standardPadding * 8;
    cardHeight = cardWidth * (102 / 70);

    boardWidth = app.displayWidth * .95;
    boardHeight = app.display2Height * .785;

    return Container(
      width: app.displayWidth * .95,
      height: app.display2Height * .8,
      decoration: BoxDecoration(
        border: Border.all(color: Colors.white54, width: 4.0),
        borderRadius: BorderRadius.all(Radius.circular(app.standardPadding)),
      ),
      child: Container(
        clipBehavior: Clip.none,
        width: app.displayWidth * .95,
        height: app.display2Height * .8,
        decoration: BoxDecoration(
          border: Border.all(color: Colors.black87, width: 8.0),
          borderRadius: BorderRadius.all(Radius.circular(app.standardPadding)),
          image: DecorationImage(
            image: AssetImage('assets/images/bluestarbackground.png'),
            fit: BoxFit.fill,
          ),
        ),
        alignment: Alignment.center,
        child: game.casinoGameStarted
            ? getGameBoardWidget()
            : Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  AppButtonWidget(
                    'START GAME',
                    width: btnw,
                    height: btnh,
                    clickFn: startGameClicked,
                  ),
                  SizedBox(height: app.standardPadding),
                  AppButtonWidget(
                    'PRACTICE GAME',
                    width: btnw,
                    height: btnh,
                    clickFn: practiceGameClicked,
                  ),
                ],
              ),
      ),
    );
  }
}

class ProcyonCardData {
  static int P1KEY = 26532; // ALWAYS THE AI ("top")
  static int P2KEY = 79341; // ALWAYS THE PLAYER ("bottom")

  int playerKey = 0;
  int playerNumber = 0;
  int cardType = 0;
  int cardValue = 0;

  ProcyonCardData(int card) {
    playerNumber = card > 0 ? int.parse(card.toString()[0]) : 0;
    cardType = card > 0 ? int.parse(card.toString()[1]) : 0;
    cardValue = card > 0 ? int.parse(card.toString()[2]) : 0;

    playerKey = playerNumber == 1 ? P1KEY : P2KEY;
  }
}

class ProcyonAiMove {
  int cardToPlay = 0;
  int slotToPlayIn = 0;
  int slotToTake = 0;
  double score = 0;
  int followUpStackToEmpty = 0;

  ProcyonAiMove(this.cardToPlay, this.slotToPlayIn, this.slotToTake, this.score, this.followUpStackToEmpty);
}
