// Quest Information
// Update QuestManager.cs to add new quests
// hand them out with QuestWidget(questKey)
// UpdateQuestOnAction in QuestManager.cs when events happen that should update quest progress
// evaluateQuests(operationsData['quests'], operationsData, currentSectorNumber); will check for quest completion, add this in dart where needed
// Update evaluateQuest in quest.dart and EvaluateQuests in QuestManager.cs to check for quest completion
// Update RewardQuest in QuestManager to hand out new rewards
// Update rewardQuest in quest.dart to hand out new rewards if server verifies reward

import 'dart:convert';
import 'package:flame/game.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/widgets/quests/quest_widget.dart';

class Quest extends Entity {
  int questID = 0;
  int galaxyID = 0;
  int playerID = 0;
  String questKey = "";
  String questName = "";
  String questImage = "";
  int questType = 0;
  DateTime createDate = DateTime(2000, 1, 1);
  bool accepted = false;
  bool completed = false;
  int xp = 0;
  int alignment = 0;
  String description = "";
  String inProgressDescription = '';
  String completedDescription = '';
  String reward = "";
  int difficultyLevel = 0;
  String startLocation = "";
  String endLocation = "";
  int requiredLevel = 0;
  String questData = "";

  static Quest fromJson(Map<String, dynamic> map) {
    Quest quest = Quest();

    quest.questID = JsonUtil.getIntValue('questID', map);
    quest.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    quest.playerID = JsonUtil.getIntValue('playerID', map);
    quest.questKey = JsonUtil.getStringValue('questKey', map);
    quest.questName = JsonUtil.getStringValue('questName', map);
    quest.questImage = JsonUtil.getStringValue('questImage', map);
    quest.questType = JsonUtil.getIntValue('questType', map);
    quest.createDate = JsonUtil.getDateTimeValue('createDate', map);
    quest.active = JsonUtil.getBoolValue('active', map);
    quest.accepted = JsonUtil.getBoolValue('accepted', map);
    quest.completed = JsonUtil.getBoolValue('completed', map);
    quest.xp = JsonUtil.getIntValue('xp', map);
    quest.alignment = JsonUtil.getIntValue('alignment', map);
    quest.description = JsonUtil.getStringValue('description', map);
    quest.inProgressDescription = JsonUtil.getStringValue('inProgressDescription', map);
    quest.completedDescription = JsonUtil.getStringValue('completedDescription', map);
    quest.reward = JsonUtil.getStringValue('reward', map);
    quest.difficultyLevel = JsonUtil.getIntValue('difficultyLevel', map);
    quest.startLocation = JsonUtil.getStringValue('startLocation', map);
    quest.endLocation = JsonUtil.getStringValue('endLocation', map);
    quest.requiredLevel = JsonUtil.getIntValue('requiredLevel', map);
    quest.questData = JsonUtil.getStringValue('questData', map);

    return quest;
  }

  String get fullQuestImagePath {
    if (questImage.startsWith('assets/')) {
      return questImage;
    }
    if (questImage.contains('/')) {
      return 'assets/images/$questImage';
    }
    return 'assets/images/quests/$questImage';
  }

  bool evaluateQuest(galaxyID, playerID, int currentSectorNumber) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;

    // Check quest requirements here
    // If requirements are met, return true
    // No need to assign any rewards yet since server hasn't verified
    if (questKey == 'tutorialpart1' && completed == false) {
      // If visitedsectordata contains sectors 1 through 10
      for (int i = 1; i <= 10; i++) {
        bool found = false;
        for (VisitedSectorData vsd in SectorumApp.instance.game.visitedSectorData.values) {
          if (vsd.sectorNumber == i) {
            found = true;
            break;
          }
        }

        if (!found) {
          return false;
        }
      }
      return true;
    } else if (questKey == 'tutorialpart2' && completed == false) {
      int soldCount = int.tryParse(questData) ?? 0;
      if (soldCount >= 10) {
        return true;
      }

      // Fallback for legacy data format (list of ports)
      if (questData.contains("||")) {
        List<String> ports = questData.split("||");
        if (ports.length >= 5) {
          return true;
        }
      }
    } else if (questKey == 'tutorialpart3' && completed == false) {
      if (questData.contains('completed')) {
        return true;
      }
      
      // Fallback for legacy check
      if (!(game.operationsData['planets']?.isEmpty ?? true)) {
        return true;
      }
    } else if (questKey == 'tutorialpart4' && completed == false) {
      if (questData.contains('completed')) {
        return true;
      }
    } else if (questKey == 'tutorialpart5' && completed == false) {
      if (questData.contains('completed')) {
        return true;
      }
    } else if (questKey == 'caprica' && !completed) {
      if (questData.contains('FOUND CAPRICA') || questData.contains('completed')) {
        SectorumApp.instance.showSimpleMessageDialog('WELCOME TO CAPRICA', 'Caprica fills the forward viewport: blue oceans, green continents, and the lights of Terran cities shining through the night. Across the galaxy, humanity celebrates the return of its long-lost world. You do not need to land to complete this discovery; donations for your ship repairs are already pouring in.');
        return true;
      } else if (game.currentSector.getPlanetByName('Caprica') != null) {
        SectorumApp.instance.showSimpleMessageDialog('WELCOME TO CAPRICA', 'Caprica fills the forward viewport: blue oceans, green continents, and the lights of Terran cities shining through the night. Across the galaxy, humanity celebrates the return of its long-lost world. You do not need to land to complete this discovery; donations for your ship repairs are already pouring in.');
        return true;
      }
    } else if (questKey == 'repomanloaner' && !completed) {
      if (game.player.outstandingLoanBalance == 0) {
        return true;
      }
    }

    return false;
  }

  void rewardQuest(galaxyID, playerID) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;
    Player player = app.game.player;
    Ship ship = player.currentShip;
    String rewardMessage = "";

    app.galaxyManager.rewardQuest(galaxyID, questID, (result) {
      if (result != '0' && !result.contains('rewarderror')) {
        List<String> rewardParts = result.split(Constants.TW_SEPARATOR);
        int quantity = int.parse(rewardParts[0]);
        String rewardType = rewardParts[1];

        if (rewardType.startsWith("item")) {
          var inv = ship.getInventoryItem(rewardType, true);
          if (inv.isValid) {
            inv.count += 1;
          } else {
            inv = Inventory.createInventoryItem(rewardType, galaxyID, ship.shipID, 0, 0, playerID);
            inv.count = 1;
            int inventoryID = int.parse(rewardParts[2]);
            inv.inventoryID = inventoryID;
            ship.inventory.add(inv);
          }
        } else if (rewardType == "credits") {
          if (player.currentShip.hasInventory("artifactFortunesBeacon")) {
            quantity = (quantity * 1.1).toInt();
          }
          player.currentShip.credits += quantity;
        } else if (rewardType == "colonists") {
          player.currentShip.colonistHolds += quantity;
        } else if (rewardType == "organics") {
          player.currentShip.organicsHolds += quantity;
        } else if (rewardType == "fuel") {
          player.currentShip.fuelHolds += quantity;
        } else if (rewardType == "equipment") {
          player.currentShip.equipmentHolds += quantity;
        } else {
          // rewardnotfound
        }

        questData = "claimed";

        if (questKey == 'tutorialpart1') {
          app.showCustomWidgetDialog(QuestWidget("tutorialpart2"), app.stageContentWidth * .8, app.stageContentHeight * .9);
        } else if (questKey == 'tutorialpart2') {
          app.showCustomWidgetDialog(QuestWidget("tutorialpart3"), app.stageContentWidth * .8, app.stageContentHeight * .9);
        } else if (questKey == 'tutorialpart3') {
          app.showCustomWidgetDialog(QuestWidget("tutorialpart4"), app.stageContentWidth * .8, app.stageContentHeight * .9);
        } else if (questKey == 'tutorialpart4') {
          app.showCustomWidgetDialog(QuestWidget("tutorialpart5"), app.stageContentWidth * .8, app.stageContentHeight * .9);
        } else if (questKey == 'tutorialpart5') {
          rewardMessage = "Congratulations, pilot! You have completed the First Flight tutorial campaign and upgraded your vessel! Your ship is now fully prepared to traverse the deeper, more dangerous sectors of Sectorum.";
          app.showSimpleMessageDialog("Quest $questName Complete", rewardMessage);
        } else if (questKey == 'repomanloaner') {
          rewardMessage = "Congratulations! You have paid off Lenny Loomis' 50,000 credit debt! The ship is now officially yours to keep, free and clear.";
          app.showSimpleMessageDialog("Quest $questName Complete", rewardMessage);
        } else {
          if (questKey == 'caprica') {
            player.discoveredCaprica = true;
          }

          rewardMessage = "You have been rewarded with $quantity $rewardType!";
          app.showSimpleMessageDialog("Quest $questName Complete", rewardMessage);
        }

        game.refreshQuests();
      }
    });
  }
}
