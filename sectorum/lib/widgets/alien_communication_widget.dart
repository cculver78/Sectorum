import 'dart:async';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/hail_status.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class AlienCommunicationWidget extends StatefulWidget {
  late Ship alienShip;
  late AlienClass alienClass;
  bool startWithAlienHail = false;

  AlienCommunicationWidget(this.alienShip, this.alienClass, this.startWithAlienHail);

  static bool handleIncomingHail(int sourceShipID, int sourcePlayerID, String sourceName, String text) {
    return _AlienCommunicationWidgetState.handleIncomingHail(sourceShipID, sourcePlayerID, sourceName, text);
  }

  @override
  State<AlienCommunicationWidget> createState() => _AlienCommunicationWidgetState();
}

class _AlienCommunicationWidgetState extends State<AlienCommunicationWidget> {
  static _AlienCommunicationWidgetState? _activeState;

  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool waitingForResponse = false;

  List<String> chatLog = [];

  bool firstLoad = true;
  final TextEditingController messageController = TextEditingController();
  final ScrollController chatScrollController = ScrollController();

  // Conversation tracking
  int conversationTurn = 0;
  bool greetingSent = false;
  double scrambleIntensity = 0.6;
  Timer? _replyTimeoutTimer;
  int _hailRequestToken = 0;
  DateTime? _possibleLateReplyAt;

  bool get _isAlienContact => widget.alienClass.isValid;
  String get _contactName => _isAlienContact
      ? '${widget.alienClass.alienClassName} SHIP'
      : (widget.alienShip.shipName.isNotEmpty ? widget.alienShip.shipName : widget.alienShip.owningPlayerName);

  // Convenience helpers for relationship checks
  bool get _isTradeAlly => game.player.tradeAllies.contains(widget.alienClass.alienClassKey);
  bool get _isEnemy => game.player.enemyAliens.contains(widget.alienClass.alienClassKey);
  bool get _likesPlayer => widget.alienClass.classLikesPlayer(game.player);
  bool get _dislikesPlayer => widget.alienClass.classDislikesPlayer(game.player, _likesPlayer);
  bool get _hasAlienOnBoard => game.player.currentShip.hasAlienOnBoard(widget.alienClass.alienClassName);
  bool get _hasFullTranslation =>
      !_isAlienContact ||
      game.player.currentShip.hasInventory('crewCommunicationsOfficer') ||
      _hasAlienOnBoard ||
      game.player.currentShip.hasInventory('artifactMindMelder');
  bool get _isAggressive => widget.alienClass.isAggressive;
  bool get _isPassive => widget.alienClass.isPassive;
  String get _alignment => widget.alienClass.alignment;
  String get _alienName => _isAlienContact ? widget.alienClass.alienClassName : _contactName;

  @override
  void initState() {
    super.initState();
    _activeState = this;
  }

  @override
  void dispose() {
    _replyTimeoutTimer?.cancel();
    if (identical(_activeState, this)) {
      _activeState = null;
    }
    messageController.dispose();
    chatScrollController.dispose();
    super.dispose();
  }

  static bool handleIncomingHail(int sourceShipID, int sourcePlayerID, String sourceName, String text) {
    final state = _activeState;
    if (state == null || !state.mounted) {
      return false;
    }

    final expectedShipName = state.widget.alienShip.shipName.toLowerCase();
    final normalizedSourceName = sourceName.toLowerCase();
    bool matchesOpenAlien;
    if (sourceShipID > 0) {
      matchesOpenAlien = state.widget.alienShip.shipID == sourceShipID;
    } else if (sourcePlayerID > 0) {
      matchesOpenAlien = state.widget.alienShip.owningPlayerID == sourcePlayerID;
    } else {
      matchesOpenAlien = expectedShipName.isNotEmpty && normalizedSourceName.contains(expectedShipName);
    }
    if (!matchesOpenAlien) {
      return false;
    }

    state._receiveAiReply(text);
    return true;
  }

  void _scrollChatToBottom() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (chatScrollController.hasClients) {
        chatScrollController.animateTo(
          chatScrollController.position.maxScrollExtent,
          duration: const Duration(milliseconds: 200),
          curve: Curves.easeOut,
        );
      }
    });
  }

  void _receiveAiReply(String text) {
    String reply = text.trim();
    if (!_hasFullTranslation) {
      reply = scrambleMessage(reply, scrambleIntensity);
      scrambleIntensity = (scrambleIntensity - 0.15).clamp(0.05, 1.0).toDouble();
    }

    final possibleLateReplyAt = _possibleLateReplyAt;
    final couldBeLateReply = possibleLateReplyAt != null &&
        DateTime.now().difference(possibleLateReplyAt) <= hailReplyTimeout;
    _possibleLateReplyAt = null;
    final preserveNewerWait = couldBeLateReply && waitingForResponse;
    if (!preserveNewerWait) {
      _replyTimeoutTimer?.cancel();
    }

    setState(() {
      chatLog.add('ALIEN_$reply');
      if (!preserveNewerWait) {
        waitingForResponse = false;
      }
      conversationTurn++;
    });
    _scrollChatToBottom();
  }

  void _sendPlayerMessage(String text) {
    final message = text.trim();
    if (message.isEmpty || waitingForResponse) {
      return;
    }
    if (message.length > 100) {
      setState(() {
        chatLog.add('SYSTEM_Transmission must be 100 characters or fewer.');
      });
      return;
    }

    final possibleLateReplyAt = _possibleLateReplyAt;
    if (possibleLateReplyAt != null &&
        DateTime.now().difference(possibleLateReplyAt) > hailReplyTimeout) {
      _possibleLateReplyAt = null;
    }
    final requestToken = ++_hailRequestToken;

    setState(() {
      chatLog.add(message);
      waitingForResponse = true;
      greetingSent = true;
      messageController.clear();
    });
    _scrollChatToBottom();

    _replyTimeoutTimer?.cancel();
    _replyTimeoutTimer = Timer(hailReplyTimeout, () {
      if (!mounted || requestToken != _hailRequestToken || !waitingForResponse) {
        return;
      }

      _possibleLateReplyAt = DateTime.now();
      setState(() {
        waitingForResponse = false;
        chatLog.add('SYSTEM_$hailReplyTimeoutMessage');
      });
      _scrollChatToBottom();
    });

    app.galaxyManager.sendHail(
      game.activeGalaxyID,
      game.player.currentShipID,
      widget.alienShip.shipID,
      message,
      (result) {
        if (!mounted || result == ProtocolCodes.SUCCESS) {
          return;
        }
        if (requestToken != _hailRequestToken || !waitingForResponse) {
          return;
        }
        _replyTimeoutTimer?.cancel();
        setState(() {
          waitingForResponse = false;
          chatLog.add('SYSTEM_${hailSendFailureMessage(result)}');
        });
        _scrollChatToBottom();
      },
    );
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      if (widget.startWithAlienHail) {
        Future.delayed(Duration(milliseconds: 1000), () {
          getResponse('ALIENHAIL');
        });
      } else {
        Future.delayed(Duration(milliseconds: 2000), () {
          if (chatLog.isEmpty) {
            chatLog.add('COMMUNICATIONS ESTABLISHED...');
            setState(() {});
          }
        });
      }

      firstLoad = false;
    }
  }

  void chatButtonClicked(String btn) {
    String msg = '';

    List<String> options = [];

    if (btn == 'SEND GREETINGS') {
      options = [
        'Greetings from [SHIPFORMALNAME]. I am Captain [PLAYERNAME].',
        'Hello from [SHIPFORMALNAME]. We are delighted to finally meet. I am Captain [PLAYERNAME]. Who might you be?',
        'We are from [SHIPFORMALNAME]. Identify yourselves. We mean you no harm.',
      ];
    } else if (btn == 'NEED HELP?') {
      options = ['Do you need assistance from us?'];
    } else if (btn == 'WHERE IS HOME?') {
      options = [
        'What part of the galaxy are you from?',
        'Where does your species call home?',
        'Can you tell us where your homeworld is?',
      ];
    } else if (btn == 'TELL ME MORE') {
      options = [
        'Tell us more about your people.',
        'We would like to learn more about The [ALIENCLASSNAME].',
        'What can you tell us about your kind?',
      ];
    } else if (btn == 'WARN ME') {
      options = [
        'Are there any dangers we should know about in this region?',
        'What threats lurk in this part of space?',
        'Can you warn us of any hazards nearby?',
      ];
    }

    if (options.isEmpty) {
      return;
    }

    msg = options[game.rnd.nextInt(options.length)];

    if (msg != '') {
      msg = msg.replaceAll('[SHIPFORMALNAME]', game.player.currentShip.formalName);
      msg = msg.replaceAll('[PLAYERNAME]', game.player.playerName);
      msg = msg.replaceAll('[ALIENCLASSNAME]', _alienName);

      _sendPlayerMessage(msg);
    }
  }

  void getResponse(String btn) {
    String msg = '';

    List<String> options = [];

    if (btn == 'ALIENHAIL') {
      options = _getHailResponse();
    } else if (btn == 'SEND GREETINGS') {
      greetingSent = true;
      options = _getGreetingResponse();
    } else if (btn == 'NEED HELP?') {
      options = _getNeedHelpResponse();
    } else if (btn == 'WHERE IS HOME?') {
      options = _getWhereIsHomeResponse();
    } else if (btn == 'TELL ME MORE') {
      options = _getTellMeMoreResponse();
    } else if (btn == 'WARN ME') {
      options = _getWarnMeResponse();
    }

    if (options.isEmpty) {
      return;
    }

    msg = options[game.rnd.nextInt(options.length)];

    msg = msg.replaceAll('[ALIENCLASSNAME]', _alienName);
    msg = msg.replaceAll('[PLAYERNAME]', game.player.playerName);

    // Apply scramble with decay (skip if player has full translation)
    bool scramble = !_hasFullTranslation;

    if (scramble) {
      msg = scrambleMessage(msg, scrambleIntensity);

      // Decay intensity for next turn
      if (scrambleIntensity > 0.05) {
        scrambleIntensity -= 0.15;
        if (scrambleIntensity < 0.05) scrambleIntensity = 0.05;
      }
    }

    conversationTurn++;

    chatLog.add('ALIEN_' + msg);
    waitingForResponse = false;

    setState(() {});
  }

  // ---------------------------------------------------------------------------
  // Response generators
  // ---------------------------------------------------------------------------

  List<String> _getHailResponse() {
    // Trade ally recognition
    if (_isTradeAlly) {
      return [
        'Captain [PLAYERNAME]! We are The [ALIENCLASSNAME]. Our alliance is remembered. You are welcome in our space.',
        'Ah, [PLAYERNAME] of the trade alliance. The [ALIENCLASSNAME] greet you warmly.',
      ];
    }

    // Enemy or aggressive alien that dislikes you: threat/warning
    if (_isEnemy || (_isAggressive && _dislikesPlayer)) {
      return [
        'Attention, hostile vessel. This is The [ALIENCLASSNAME]. Leave this sector immediately. You will not receive another warning.',
        'We are The [ALIENCLASSNAME]. Your kind is not welcome here, [PLAYERNAME]. Withdraw or face consequences.',
        'Unknown vessel, this is The [ALIENCLASSNAME]. You are trespassing. We are tracking your movements.',
      ];
    }

    // Alien of same class on board
    if (_hasAlienOnBoard) {
      return [
        'We are The [ALIENCLASSNAME]. We detect one of our kind aboard your vessel. Explain yourselves.',
        'Attention. This is The [ALIENCLASSNAME]. One of our people is aboard your ship. We wish to communicate.',
      ];
    }

    // Personality-driven hails
    if (_alignment == 'good') {
      return [
        'We are The [ALIENCLASSNAME]. We come in peace. State your business in this sector.',
        'Greetings. We are The [ALIENCLASSNAME]. We wish to communicate peacefully.',
        'Attention, unknown vessel. This is The [ALIENCLASSNAME]. We extend a hand of friendship.',
      ];
    } else if (_alignment == 'evil') {
      return [
        'We are The [ALIENCLASSNAME]. State your business. Quickly.',
        'This is The [ALIENCLASSNAME]. We have been tracking your vessel. Why are you here?',
        'Vessel, halt. The [ALIENCLASSNAME] demand you identify yourselves.',
      ];
    }

    // Neutral
    return [
      'We are The [ALIENCLASSNAME]. We are hailing you. State your business in this sector.',
      'We are from The [ALIENCLASSNAME] Collective. We have been tracking your vessel. Identify yourselves.',
      'Attention, unknown vessel. This is The [ALIENCLASSNAME]. We wish to communicate.',
    ];
  }

  List<String> _getGreetingResponse() {
    // Trade ally recognition
    if (_isTradeAlly) {
      return [
        'Captain [PLAYERNAME]! The [ALIENCLASSNAME] remember your service well. It is good to see you again.',
        'A friend of The [ALIENCLASSNAME]! We welcome you, [PLAYERNAME]. How can we help?',
      ];
    }

    // Enemy recognition
    if (_isEnemy) {
      return [
        'You dare hail us, [PLAYERNAME]? The [ALIENCLASSNAME] have not forgotten your crimes against our kind.',
        '[PLAYERNAME]. Your name is known to The [ALIENCLASSNAME], and not fondly. State your purpose.',
      ];
    }

    // Alien of same class on board
    if (_hasAlienOnBoard) {
      return [
        'We detect one of our kind aboard your vessel, [PLAYERNAME]. They are... alive? Interesting. We acknowledge your greeting.',
        'One of The [ALIENCLASSNAME] travels with you. This is unexpected. We will hear what you have to say.',
      ];
    }

    // Aggressive alien that dislikes player: escalating threat
    if (_isAggressive && _dislikesPlayer) {
      return [
        'Your greeting means nothing to The [ALIENCLASSNAME]. You are weak. Leave before we change our minds.',
        'The [ALIENCLASSNAME] acknowledge your presence. Do not mistake this for hospitality.',
      ];
    }

    // Personality-driven greeting responses
    if (widget.startWithAlienHail) {
      if (_alignment == 'good') {
        return [
          'We are The [ALIENCLASSNAME]. Your greeting is well received, Captain. You are far from home.',
          'We are The [ALIENCLASSNAME]. Your courtesy is noted. What brings you to this region of space?',
        ];
      } else if (_alignment == 'evil') {
        return [
          'We are The [ALIENCLASSNAME]. Your response has been noted. Do not waste our time.',
          'The [ALIENCLASSNAME] acknowledge you. Speak quickly, human.',
        ];
      } else {
        return [
          'We are The [ALIENCLASSNAME]. We acknowledge your greeting. You are far from home, Captain.',
          'We are from The [ALIENCLASSNAME] Collective. Your response has been noted. What do you want?',
        ];
      }
    } else {
      if (_alignment == 'good') {
        return [
          'We are The [ALIENCLASSNAME]. Thank you for reaching out. We are pleased to make contact.',
          'The [ALIENCLASSNAME] welcome your hail. It is rare to find a courteous vessel in these sectors.',
        ];
      } else if (_alignment == 'evil') {
        return [
          'We are The [ALIENCLASSNAME]. Why have you hailed us? Choose your next words carefully.',
          'We are The [ALIENCLASSNAME]. You are trespassing in our space. Explain yourself.',
        ];
      } else {
        return [
          'We are The [ALIENCLASSNAME]. Why have you hailed us?',
          'We are from The [ALIENCLASSNAME] Collective. You are trespassing in our space.',
        ];
      }
    }
  }

  List<String> _getNeedHelpResponse() {
    // Trade ally
    if (_isTradeAlly) {
      return [
        'As our ally, your concern means much, Captain. We are well, thank you.',
        'The [ALIENCLASSNAME] appreciate your offer, [PLAYERNAME]. We are able, but your loyalty is not forgotten.',
        'You honor the alliance, Captain. We require no assistance at this time.',
      ];
    }

    // Aggressive or evil
    if (_isAggressive || _alignment == 'evil') {
      return [
        'The [ALIENCLASSNAME] do not accept help from lesser species.',
        'Help? From you? The [ALIENCLASSNAME] find that insulting.',
        'We need nothing from the likes of you. Move along.',
      ];
    }

    // Passive or good
    if (_isPassive || _alignment == 'good') {
      return [
        'We appreciate the offer, Captain. Perhaps one day we will call upon you.',
        'Your kindness is noted. The [ALIENCLASSNAME] are managing, but thank you.',
        'That is generous of you. We have no needs at present, but we will remember this.',
      ];
    }

    // Neutral
    return [
      'We are self-sufficient. But your willingness is noted.',
      'The [ALIENCLASSNAME] do not require assistance at this time.',
      'An interesting offer. We will consider it. For now, we are fine.',
    ];
  }

  List<String> _getWhereIsHomeResponse() {
    String homeworldName = widget.alienClass.homeworldName;
    String homeworldClass = widget.alienClass.homeworldClass;
    int homeworldSector = widget.alienClass.homeworldSectorNumber;

    if (widget.alienClass.homeworldPlanetID <= 0 || homeworldSector <= 0) {
      return [
        'Our homeworld $homeworldName is no longer ours. There is no homeworld location we can give you.',
        '$homeworldName was our home once, but it has been lost. The old coordinates no longer lead to our world.',
        'We have no homeworld to welcome you to now, Captain.',
      ];
    }

    // Full reveal: trade ally, alien on board, or Mind Melder
    if (_isTradeAlly || _hasAlienOnBoard || game.player.currentShip.hasInventory('artifactMindMelder')) {
      return [
        'Our homeworld $homeworldName lies in sector $homeworldSector. It is a $homeworldClass world. You would be welcome there, Captain.',
        'We come from $homeworldName, sector $homeworldSector. A $homeworldClass world of great beauty. Visit us sometime.',
        'Our home is $homeworldName in sector $homeworldSector. As a friend, this knowledge is freely given.',
      ];
    }

    // Likes player: partial hints (name and class, no sector)
    if (_likesPlayer) {
      return [
        'We are from a $homeworldClass world called $homeworldName. That is all we will share for now.',
        'Our home is called $homeworldName. It is a $homeworldClass world, far from here. Perhaps you will find it one day.',
        '$homeworldName. A $homeworldClass world. We have said enough.',
      ];
    }

    // Dislikes player: hostile refusal
    if (_dislikesPlayer) {
      return [
        'You would use that knowledge against us. This conversation is over.',
        'The location of our homeworld is not for the likes of you.',
        'Why would The [ALIENCLASSNAME] share such information with an enemy?',
        'That is none of your concern, human. Do not ask again.',
      ];
    }

    // Neutral: vague deflection
    return [
      'Our home is beyond your reach, human.',
      'We come from a place you would not survive.',
      'The [ALIENCLASSNAME] do not share such things lightly. Earn our trust first.',
      'Perhaps one day you will learn where we come from. Today is not that day.',
    ];
  }

  List<String> _getTellMeMoreResponse() {
    // Aggressive alien that dislikes player
    if (_isAggressive && _dislikesPlayer) {
      return [
        'You wish to know about The [ALIENCLASSNAME]? We are the last thing you will see if you remain here.',
        'The [ALIENCLASSNAME] have no interest in sharing our history with trespassers.',
      ];
    }

    if (_alignment == 'good') {
      if (_likesPlayer || _isTradeAlly) {
        return [
          'The [ALIENCLASSNAME] are a peaceful people. We value knowledge, trade, and the bonds of friendship above all.',
          'We have traveled the stars for generations. The [ALIENCLASSNAME] believe in cooperation between species. It is why we speak with you now.',
          'Our kind seeks harmony. The [ALIENCLASSNAME] have libraries that span entire continents. We preserve what we learn.',
        ];
      }
      return [
        'The [ALIENCLASSNAME] are a peaceful people. We seek knowledge and cooperation. That is all you need to know.',
        'We are explorers, like you. The [ALIENCLASSNAME] have been among the stars for a very long time.',
      ];
    } else if (_alignment == 'evil') {
      if (_likesPlayer || _isTradeAlly) {
        return [
          'The [ALIENCLASSNAME] are conquerors. We take what we need. But you... you have earned a measure of respect.',
          'Our kind values strength and cunning. The [ALIENCLASSNAME] do not suffer fools. You are not a fool, Captain.',
        ];
      }
      return [
        'The [ALIENCLASSNAME] do not explain ourselves to lesser species.',
        'You wish to understand The [ALIENCLASSNAME]? We take what we need. That is all you need to know.',
        'Knowledge of our kind is earned, not given.',
      ];
    }

    // Neutral
    if (_likesPlayer || _isTradeAlly) {
      return [
        'The [ALIENCLASSNAME] are traders and wanderers. We go where profit takes us. You seem to understand that.',
        'Our kind values fair exchange. The [ALIENCLASSNAME] remember those who deal honestly with us.',
        'We are a practical people. The [ALIENCLASSNAME] have survived by adapting and trading. We respect others who do the same.',
      ];
    }
    return [
      'The [ALIENCLASSNAME] keep their own counsel. We share little with strangers.',
      'We are The [ALIENCLASSNAME]. That should be enough for now.',
      'In time, perhaps you will learn more about us. For now, we observe.',
    ];
  }

  List<String> _getWarnMeResponse() {
    // Aggressive alien that dislikes player: the danger IS them
    if (_isAggressive && _dislikesPlayer) {
      return [
        'Here is your warning: leave. Now.',
        'The only danger you need to worry about is us, human.',
        'You want a warning? The [ALIENCLASSNAME] are preparing to engage. Is that warning enough?',
      ];
    }

    // Dislikes player: dismissive
    if (_dislikesPlayer) {
      return [
        'Why would we warn you of anything? You are no friend of ours.',
        'The [ALIENCLASSNAME] owe you nothing, least of all a warning.',
      ];
    }

    // Trade ally or likes player: helpful
    if (_isTradeAlly || _likesPlayer) {
      return [
        'Be cautious in the sectors beyond. Not all who wander these stars are as hospitable as The [ALIENCLASSNAME].',
        'Watch for pirates in the outer sectors. And some of the other alien factions... they are not as diplomatic as we are.',
        'A word of advice, Captain. Do not trust everyone you meet out here. The void is full of predators.',
        'The space lanes are not always safe. Travel with caution, and keep your shields charged.',
      ];
    }

    // Neutral
    return [
      'We have no warnings for you. Travel at your own risk.',
      'The [ALIENCLASSNAME] do not concern ourselves with your safety. Be vigilant.',
      'Space is dangerous. That is all the warning we will give.',
    ];
  }

  // ---------------------------------------------------------------------------
  // Scramble with intensity parameter (decay each turn)
  // ---------------------------------------------------------------------------

  String scrambleMessage(String msg, double intensity) {
    String letters = 'abcdefghijklmnopqrstuvwxyz.,ABCDEFGHIJKLMNOPQRSTUVWXYZ.,';
    String newMsg = '';
    int threshold = (intensity * 100).toInt();

    for (int i = 0; i < msg.length; i++) {
      if (game.rnd.nextInt(100) < threshold) {
        String letter = letters[game.rnd.nextInt(letters.length)];
        newMsg += letter;

        if (game.rnd.nextInt(100) < 30) {
          newMsg += letter;
        }

        if (game.rnd.nextInt(100) < 10) {
          newMsg += letter;
        }
      } else {
        newMsg += msg[i];
      }
    }

    return newMsg;
  }

  // ---------------------------------------------------------------------------
  // Chat log display
  // ---------------------------------------------------------------------------

  List<Widget> getChatLogWidgets() {
    List<Widget> widgets = [];

    if (chatLog.isEmpty) {
      widgets.add(Text('Initiating communications with ${_contactName.toLowerCase()}...', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.grey)));
    }

    for (String str in chatLog) {
      final isAlien = str.startsWith('ALIEN_');
      final isSystem = str.startsWith('SYSTEM_');
      widgets.add(Text(
        str.replaceFirst('ALIEN_', '').replaceFirst('SYSTEM_', ''),
        style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: isAlien ? Colors.orange : isSystem ? Colors.redAccent : Colors.white),
      ));
      widgets.add(SizedBox(height: app.standardPadding));
    }

    if (waitingForResponse) {
      widgets.add(Text('Waiting for response ........................', style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.grey)));
    }

    return widgets;
  }

  // ---------------------------------------------------------------------------
  // Build
  // ---------------------------------------------------------------------------

  @override
  Widget build(BuildContext context) {
    Ship ship = game.player.currentShip;

    // Build button list based on conversation state
    List<Widget> buttons = [];

    if (!_isAlienContact) {
      buttons.addAll([
        AppButtonWidget(
          app.portraitDisplay ? 'HELLO' : 'SEND GREETINGS',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () => chatButtonClicked('SEND GREETINGS'),
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'HELP?' : 'NEED HELP?',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () => chatButtonClicked('NEED HELP?'),
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'MORE' : 'TELL ME MORE',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () => chatButtonClicked('TELL ME MORE'),
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'WARN' : 'WARN ME',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () => chatButtonClicked('WARN ME'),
        ),
      ]);
    } else if (!greetingSent) {
      // Pre-greeting: WHERE IS HOME, NEED HELP, HELLO, GOODBYE
      buttons.addAll([
        AppButtonWidget(
          app.portraitDisplay ? 'HOME?' : 'WHERE IS HOME?',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('WHERE IS HOME?');
          },
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'HELP?' : 'NEED HELP?',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('NEED HELP?');
          },
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'HELLO' : 'HELLO!',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('SEND GREETINGS');
          },
        ),
      ]);
    } else {
      // Post-greeting: WHERE IS HOME, NEED HELP, TELL ME MORE, WARN ME
      buttons.addAll([
        AppButtonWidget(
          app.portraitDisplay ? 'HOME?' : 'WHERE IS HOME?',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('WHERE IS HOME?');
          },
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'HELP?' : 'NEED HELP?',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('NEED HELP?');
          },
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'MORE' : 'TELL ME MORE',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('TELL ME MORE');
          },
        ),
        SizedBox(width: app.standardPadding),
        AppButtonWidget(
          app.portraitDisplay ? 'WARN' : 'WARN ME',
          width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
          height: app.standardButtonHeight,
          disabled: waitingForResponse,
          clickFn: () {
            chatButtonClicked('WARN ME');
          },
        ),
      ]);
    }

    // Always add GOODBYE
    buttons.addAll([
      SizedBox(width: app.standardPadding),
      AppButtonWidget(
        app.portraitDisplay ? 'BYE' : 'GOODBYE',
        width: app.portraitDisplay ? app.narrowButtonWidth : app.standardButtonWidth,
        height: app.standardButtonHeight,
        clickFn: () {
          app.closeDialog(true);
          app.notifier.rebuildAll();
        },
      ),
    ]);

    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .8,
      padding: EdgeInsets.all(app.standardPadding * 4),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Flexible(child: Text('COMMUNICATIONS: ${_contactName.toUpperCase()}', style: TextStyles.STAGE_HEADER, textAlign: TextAlign.center)),
            ],
          ),
          Text('SECTOR #' + game.currentSectorNumber.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL),
          SizedBox(height: app.standardPadding * 2),
          Container(
            width: app.stageContentWidth * .75,
            alignment: Alignment.topCenter,
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Container(
                  width: app.stageContentWidth * .1,
                  height: app.stageContentWidth * .1,
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset(widget.alienShip.shipClass.getImage(widget.alienShip.originalOwnerName, false), fit: BoxFit.fill),
                ),
                if (_isAlienContact) SizedBox(width: app.standardPadding * 2),
                if (_isAlienContact) Container(
                  width: app.stageContentWidth * .1,
                  height: app.stageContentWidth * .1,
                  decoration: BoxDecoration(
                    border: Border.all(width: 1.0, color: Colors.white54),
                  ),
                  child: Image.asset(widget.alienClass.getPortraitImage(), fit: BoxFit.fill),
                ),
              ],
            ),
          ),
          SizedBox(height: app.standardPadding),
          Expanded(
            child: Container(
              width: app.stageContentWidth * .6,
              decoration: BoxDecoration(
                color: Colors.black54,
                border: Border.all(width: 1.0, color: Colors.white54),
              ),
              padding: EdgeInsets.all(app.standardPadding),
              child: ListView(
                controller: chatScrollController,
                children: getChatLogWidgets(),
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            children: [
              Expanded(
                child: TextField(
                  controller: messageController,
                  enabled: !waitingForResponse,
                  maxLength: 100,
                  maxLines: 1,
                  textInputAction: TextInputAction.send,
                  onSubmitted: _sendPlayerMessage,
                  style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.white),
                  decoration: InputDecoration(
                    counterText: '',
                    hintText: waitingForResponse ? 'WAITING FOR RESPONSE...' : 'TYPE A CUSTOM HAIL...',
                    hintStyle: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.white54),
                    filled: true,
                    fillColor: Colors.black54,
                    isDense: true,
                    border: OutlineInputBorder(borderSide: BorderSide(color: Colors.white54)),
                    enabledBorder: OutlineInputBorder(borderSide: BorderSide(color: Colors.white54)),
                  ),
                ),
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'SEND',
                width: app.narrowButtonWidth,
                height: app.standardButtonHeight,
                disabled: waitingForResponse,
                clickFn: () => _sendPlayerMessage(messageController.text),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Wrap(
            alignment: WrapAlignment.center,
            spacing: app.standardPadding,
            runSpacing: app.standardPadding,
            children: buttons.where((widget) => widget is! SizedBox).toList(),
          ),
          SizedBox(height: app.standardPadding * 2),
        ],
      ),
    );
  }
}
