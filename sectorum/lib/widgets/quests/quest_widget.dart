import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class QuestWidget extends StatefulWidget {
  final String questKey;
  final VoidCallback? onClose;

  QuestWidget(this.questKey, {this.onClose});

  @override
  _QuestWidgetState createState() => _QuestWidgetState();
}

class _QuestWidgetState extends State<QuestWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;
  Quest? quest;
  bool questAccepted = false;
  bool isLoading = true;
  bool firstLoad = true;
  bool createAttempted = false;
  bool loadFailed = false;
  String loadFailureMessage = '';
  int fetchRetryCount = 0;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
  
      fetchOrCreateQuest(widget.questKey);
    }
  }

  void refreshQuests() {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;
    app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (result) {
      if (result != '0') {
        var list = jsonDecode(result);

        List<Quest> quests = [];

        for (dynamic d in list) {
          quests.add(Quest.fromJson(d));
        }

        game.operationsData['quests'] = quests;
      }
    });
  }

  void updateQuest(dynamic description) {
    String formattedQuestDescription = StringUtil.strongUnescape(description['description']);
    setState(() {
      quest = Quest.fromJson(description);
      quest?.description = formattedQuestDescription;
      isLoading = false;
      loadFailed = false;
      loadFailureMessage = '';
    });
  }

  void failQuestLoad(String message) {
    if (!mounted) {
      return;
    }

    setState(() {
      isLoading = false;
      loadFailed = true;
      loadFailureMessage = message;
    });
  }

  void processQuestResult(String result, String questKey) {
    List<dynamic> questsData;
    try {
      dynamic decoded = jsonDecode(result);
      if (decoded is! List<dynamic>) {
        failQuestLoad('Unable to read quest data from the server.');
        return;
      }

      questsData = decoded;
    } catch (_) {
      failQuestLoad('Unable to read quest data from the server.');
      return;
    }

    var matchedQuest = questsData.firstWhere(
      (q) => (q['questKey'] ?? '').toString().toLowerCase() == questKey.toLowerCase(),
      orElse: () => null,
    );
    if (matchedQuest != null) {
      updateQuest(matchedQuest);
    } else if (!createAttempted) {
      createNewQuest(questKey);
    } else if (fetchRetryCount < 2) {
      fetchRetryCount++;
      Future.delayed(const Duration(milliseconds: 250), () {
        if (mounted) {
          app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (retryResult) {
            if (retryResult != '0') {
              processQuestResult(retryResult, questKey);
            } else {
              failQuestLoad('Unable to load quest data from the server.');
            }
          });
        }
      });
    } else {
      failQuestLoad('Quest data is not available yet.');
    }
  }

  void createNewQuest(String questKey) {
    createAttempted = true;
    app.galaxyManager.assignNewQuest(game.activeGalaxyID, game.activePlayerID, questKey, (result) {
      if (result != '0') {
        app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (result) {
          if (result != '0') {
            processQuestResult(result, questKey);
          } else {
            // failed to get quest
            if (fetchRetryCount < 2) {
              fetchRetryCount++;
              Future.delayed(const Duration(milliseconds: 250), () {
                if (mounted) {
                  app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (retryResult) {
                    if (retryResult != '0') {
                      processQuestResult(retryResult, questKey);
                    } else {
                      failQuestLoad('Unable to load quest data from the server.');
                    }
                  });
                }
              });
            } else {
              failQuestLoad('Unable to load quest data from the server.');
            }
          }
        });
      } else {
        app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (retryResult) {
          if (retryResult != '0') {
            processQuestResult(retryResult, questKey);
          } else {
            failQuestLoad('Unable to create the quest. Please reopen the game or try the Operations screen.');
          }
        });
      }
    });
    refreshQuests();
  }

  void fetchOrCreateQuest(String questKey) {

    createAttempted = false;
    fetchRetryCount = 0;
    app.galaxyManager.getQuestsForPlayer(game.activeGalaxyID, game.activePlayerID, (result) {
      if (result != '0') {
        processQuestResult(result, questKey);
      } else {
        failQuestLoad('Unable to load quest data from the server.');
      }
    });
  }

  Widget _buildActionButtons() {
    bool hasAccepted = quest!.accepted || questAccepted;
    bool canReject = quest!.questType != Constants.QUEST_TYPE_TUTORIAL && quest!.questData != 'forceaccept';

    return Row(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        if (!hasAccepted)
          _acceptButton(),
        if (hasAccepted)
          _closeButton(),
        if (canReject) ...[
          SizedBox(width: app.standardPadding),
          _rejectButton(),
        ],
      ],
    );
  }

  Widget _closeButton() {
    return AppButtonWidget(
      'CLOSE',
      width: app.wideButtonWidth,
      height: app.wideButtonHeight,
      clickFn: () {
        app.closePopups();
        widget.onClose?.call();
      },
    );
  }

  Widget _acceptButton() {
    return AppButtonWidget(
      'ACCEPT',
      width: app.wideButtonWidth,
      height: app.wideButtonHeight,
      clickFn: () => _handleAcceptQuest(),
    );
  }

  Widget _rejectButton() {
    return AppButtonWidget(
      'REJECT',
      width: app.wideButtonWidth,
      height: app.wideButtonHeight,
      clickFn: () => _handleRejectQuest(),
    );
  }

  Future<void> _handleRejectQuest() async {
    if (quest != null && quest!.questID > 0) {
      app.galaxyManager.deleteQuestByID(game.activeGalaxyID, game.activePlayerID, quest!.questID, (_) {
        game.player.removeQuestByID(quest!.questID);
      });
    }

    app.closePopups();
    widget.onClose?.call();
  }

  Future<void> _handleAcceptQuest() async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.acceptQuest(game.activeGalaxyID, quest!.questID, (result) {
        game.actionInProgress = false;

        questAccepted = true;
        game.operationsDataOutOfDate = true;
        refreshQuests();
        app.closePopups();
        app.clearBanner();

        Future.delayed(Duration(milliseconds: 150), () {
          if (!mounted) {
            return;
          }
          widget.onClose?.call();
        });
      });
    });

    app.showBanner('UPDATING QUEST LOG...');
  }

  @override
  Widget build(BuildContext context) {
    if (isLoading) {
      return CircularProgressIndicator();
    }

    if (quest == null) {
      return Container(
        width: app.stageContentWidth * .8,
        height: app.stageContentHeight * .9,
        padding: EdgeInsets.all(app.standardPadding * 4),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Text(
              loadFailed ? 'QUEST UNAVAILABLE' : 'QUEST NOT FOUND',
              style: TextStyles.DISPLAY_TEXT_LARGE,
              textAlign: TextAlign.center,
            ),
            SizedBox(height: app.standardPadding * 2),
            Text(
              loadFailed ? loadFailureMessage : 'The requested quest could not be found.',
              style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM,
              textAlign: TextAlign.center,
            ),
            SizedBox(height: app.standardPadding * 3),
            AppButtonWidget(
              'CLOSE',
              width: app.wideButtonWidth,
              height: app.wideButtonHeight,
              clickFn: () {
                app.closePopups();
                widget.onClose?.call();
              },
            ),
          ],
        ),
      );
    }

    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .9,
      padding: EdgeInsets.all(app.standardPadding * 4),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Text(
            quest!.questName,
            style: TextStyles.DISPLAY_TEXT_LARGE,
            textAlign: TextAlign.center,
          ),
          SizedBox(height: app.portraitDisplay ? app.standardPadding * 3 : app.standardPadding),
          Container(
            width: app.stageContentWidth * .1,
            height: app.stageContentWidth * .1,
            decoration: BoxDecoration(
              border: Border.all(width: 1.0, color: Colors.white54),
            ),
            child: Image.asset(quest!.fullQuestImagePath, fit: BoxFit.fill),
          ),
          SizedBox(height: app.portraitDisplay ? app.standardPadding * 3 : app.standardPadding),
          Text(
            quest!.completed
                ? (quest!.completedDescription.isNotEmpty ? quest!.completedDescription : quest!.description)
                : quest!.accepted
                    ? (quest!.inProgressDescription.isNotEmpty ? quest!.inProgressDescription : quest!.description)
                    : quest!.description,
            style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM,
            textAlign: TextAlign.center,
          ),
          Expanded(child: SizedBox(height: app.standardPadding)),
          _buildActionButtons(),
        ],
      ),
    );
  }
}
