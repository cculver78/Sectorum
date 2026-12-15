import 'dart:convert';

import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/quests/quest_widget.dart';

class SectorItem extends Entity {
  int sectorItemID = 0;
  int galaxyID = 0;
  int sectorNumber = 0;
  String itemKey = "";
  int owningPlayerID = 0;
  int owningCorporationID = 0;
  int itemCount = 0;
  int damagedCount = 0;
  String itemData = "";
  String owningPlayerName = '';
  String owningCorporationName = '';
  DateTime deployDate = DateTime.fromMicrosecondsSinceEpoch(0);

  bool hasCustomLogo = false;
  int customLogoRevision = 0;

  bool get isAllDamaged => damagedCount == itemCount;
  String get image => getImage();

  String get itemName => StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Item ', '');
  bool get isPveObjective => itemKey == 'itemPirateNest' || itemKey == 'itemAlienOutpost';
  bool get isPirateNest => itemKey == 'itemPirateNest';
  bool get isAlienOutpost => itemKey == 'itemAlienOutpost';
  bool get isActivePveObjective {
    if (!isPveObjective) {
      return false;
    }

    try {
      dynamic state = jsonDecode(itemData);
      return state is! Map || !state.containsKey('state') || state['state'] == 'active';
    } catch (_) {
      return true;
    }
  }

  String get pveObjectiveName => isPirateNest
      ? 'Pirate Nest'
      : isAlienOutpost
          ? 'Alien Outpost'
          : itemName;

  String get pveObjectiveImage => isPirateNest ? 'assets/images/pirateflag.png' : 'assets/images/warningiconred.png';

  static SectorItem fromJson(Map<String, dynamic> map) {
    SectorItem si = SectorItem();

    si.sectorItemID = JsonUtil.getIntValue('sectorItemID', map);
    si.galaxyID = JsonUtil.getIntValue('galaxyID', map);

    si.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    si.itemKey = JsonUtil.getStringValue('itemKey', map);
    si.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    si.owningCorporationID = JsonUtil.getIntValue('owningCorporationID', map);

    si.itemCount = JsonUtil.getIntValue('itemCount', map);
    si.damagedCount = JsonUtil.getIntValue('damagedCount', map);
    si.itemData = JsonUtil.getStringValue('itemData', map);
    si.owningPlayerName = JsonUtil.getStringValue('owningPlayerName', map);
    si.owningCorporationName = JsonUtil.getStringValue('owningCorporationName', map);
    si.deployDate = JsonUtil.getDateTimeValue('deployDate', map);

    si.hasCustomLogo = JsonUtil.getBoolValue('hasCustomLogo', map);
    si.customLogoRevision = JsonUtil.getIntValue('customLogoRevision', map);

    return si;
  }

  String getImage() {
    return 'assets/images/' + itemName.replaceAll(' ', '').toLowerCase() + '.png';
  }

  String getCustomItemName(SectorumGame game) {
    if (itemKey == 'custom') {
      String customItemKey = itemData;

      if (customItemKey == 'caprica') {
        if (game.player.hasQuest('caprica')) {
          return 'Map Fragment';
        } else {
          return 'Mysterious Tablet';
        }
      }

      return 'UNKNOWN';
    } else {
      return 'UNKNOWN';
    }
  }

  String getCustomItemImage(SectorumGame game) {
    if (itemKey == 'custom') {
      return 'assets/images/quests/startablet.png';
    } else {
      return 'assets/images/quests/unknown.png';
    }
  }

  String getSectorDisplayInfo(SectorumGame game) {
    if (itemKey == 'custom') {
      String customItemKey = itemData;

      if (customItemKey == 'caprica') {
        return '?';
      }

      return '';
    } else {
      return '';
    }
  }

  void customItemOnClick(SectorumGame game) {
    Player player = game.player;

    String customItemKey = itemData;

    if (customItemKey == 'caprica') {
      if (game.player.hasQuest('caprica')) {
        Quest quest = player.getQuest('caprica')!;

        if (quest.questData.isEmpty) {
          game.app.showCustomWidgetDialog(QuestWidget('caprica'), game.app.stageContentWidth * .8, game.app.stageContentHeight * .9);
        } else if (quest.questData.contains('FOUND CAPRICA') || quest.questData.contains('completed') || quest.questData.contains('claimed') || quest.completed) {
          game.app.showSimpleMessageDialog('CAPRICA MAP FRAGMENT', 'You have already found Caprica!');
        } else {
          List<String> qdArr = quest.questData.split('|');

          if (qdArr.length > 1) {
            String sectorNumbersFound = qdArr[1];

            if (sectorNumbersFound.contains(game.currentSectorNumber.toString())) {
              game.app.showSimpleMessageDialog('CAPRICA MAP FRAGMENT', 'You have already examined this map fragment! Keep searching for more to narrow your search for Caprica!');
            } else {
              if (sectorNumbersFound.length < 3) {
                game.app.showSimpleMessageDialog('CAPRICA MAP FRAGMENT', 'You come across another map fragment floating in space, leading to the location of Caprica! With more clues, your search narrows. Go to the Starmap to see what you\'ve found!');
              } else {
                game.app.showSimpleMessageDialog('CAPRICA MAP FRAGMENT', 'You come across another map fragment floating in space, leading to the location of Caprica! You are very close to discovering Caprica! Go to the Starmap to see what you\'ve found!');
              }
              quest.questData += ',' + game.currentSectorNumber.toString();
              game.app.galaxyManager.updateQuestData(game.activeGalaxyID, quest.questID, quest.questData, (_) {});
            }
          } else {
            // questData has no pipe separator yet — show the quest dialog so the player can start collecting clues
            game.app.showCustomWidgetDialog(QuestWidget('caprica'), game.app.stageContentWidth * .8, game.app.stageContentHeight * .9);
          }
        }
      } else {
        game.app.showCustomWidgetDialog(QuestWidget('caprica'), game.app.stageContentWidth * .8, game.app.stageContentHeight * .9);
      }
    }
  }
}
