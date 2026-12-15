import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';

class Inventory extends Entity {
  int inventoryID = 0;
  int galaxyID = 0;
  int shipID = 0;
  int planetID = 0;
  int portID = 0;
  int owningPlayerID = 0;
  String itemKey = '';
  String itemDetails = '';
  int count = 0;
  int damagedCount = 0;

  bool get isValid => inventoryID > 0;
  int get totalCount => count + damagedCount;
  String get formattedName => StringUtil.formatVariableNameForDisplay(itemKey).toUpperCase().replaceAll('ITEM ', '').replaceAll('CREW ', '').replaceAll('ARTIFACT ', '');
  String get mixedCaseFormattedName => StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Item ', '').replaceAll('Crew ', '').replaceAll('Artifact ', '');
  String get image => getImageName();
  String get inventoryItemName => getInventoryItemName();
  String get inventoryItemNameUpper => getInventoryItemName(true);

  static Inventory fromJson(Map<String, dynamic> map) {
    Inventory inv = Inventory();

    inv.inventoryID = JsonUtil.getIntValue('inventoryID', map);
    inv.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    inv.shipID = JsonUtil.getIntValue('shipID', map);
    inv.planetID = JsonUtil.getIntValue('planetID', map);
    inv.portID = JsonUtil.getIntValue('portID', map);
    inv.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    inv.itemKey = JsonUtil.getStringValue('itemKey', map);
    inv.itemDetails = JsonUtil.getStringValue('itemDetails', map);
    inv.count = JsonUtil.getIntValue('count', map);
    inv.damagedCount = JsonUtil.getIntValue('damagedCount', map);

    return inv;
  }

  static Inventory createInventoryItem(String itemKey, int galaxyID, int shipID, int planetID, int portID, int owningPlayerID, [String itemDetails = '', bool damaged = false]) {
    Inventory inv = Inventory();
    inv.itemKey = itemKey;
    inv.itemDetails = itemDetails;
    inv.galaxyID = galaxyID;
    inv.shipID = shipID;
    inv.planetID = planetID;
    inv.portID = portID;
    inv.owningPlayerID = owningPlayerID;
    inv.count = 1;
    inv.damagedCount = 0;

    return inv;
  }

  void decrementCount(int amount, [bool damagedFirst = true]) {
    if (damagedFirst) {
      // sell of damaged items first
      if (amount > damagedCount) {
        amount -= damagedCount;
        damagedCount = 0;
      } else {
        damagedCount -= amount;
        amount = 0;
      }

      // if any left to sell, sell of working items
      if (amount > 0) {
        if (amount > count) {
          amount -= count;
          count = 0;
        } else {
          count -= amount;
          amount = 0;
        }
      }
    } else {
      // sell of working items first
      if (amount > count) {
        amount -= count;
        count = 0;
      } else {
        count -= amount;
        amount = 0;
      }

      // if any left to sell, sell of working items
      if (amount > 0) {
        if (amount > damagedCount) {
          amount -= damagedCount;
          damagedCount = 0;
        } else {
          damagedCount -= amount;
          amount = 0;
        }
      }
    }
  }

  String getImageName() {
    String name = StringUtil.formatVariableNameForDisplay(itemKey);

    if (itemKey.startsWith('item')) {
      return 'assets/images/' + name.toLowerCase().replaceAll('item', '').replaceAll(' ', '') + '.png';
    } else if (itemKey.startsWith('tradegood')) {
      return 'assets/images/aliens/' + itemKey.replaceAll('tradegood', '') + '_tradegood.png';
    } else if (itemKey.toLowerCase().startsWith('crew')) {
      List<String> idArr = itemDetails.split('|');
      if (idArr.length > 2 && idArr[2].isNotEmpty) {
        return 'assets/images/aliens/' + idArr[2] + '_portrait.png';
      }
      return 'assets/images/' + itemKey.toLowerCase() + '.png';
    } else if (itemKey.startsWith('artifact')) {
      return 'assets/images/artifacts/' + itemKey + '.png';
    } else {
      return 'assets/images/' + itemKey.toLowerCase() + '.png';
    }
  }

  String getInventoryItemName([bool upperCase = false]) {
    SectorumGame game = SectorumApp.instance.game;

    String name = '';

    if (itemKey.startsWith('tradegood')) {
      name = itemKey.replaceAll('tradegood', '');

      AlienClass ac = game.alienClasses[name]!;

      name = ac.artifactName + ' (' + ac.alienClassName + ')';
    } else if (itemKey.startsWith('crew')) {
      String crewName = itemDetails.split('|').last;

      name = itemKey.substring(4) + ' (' + StringUtil.capitalizeFirstCharacter(crewName.split(' ').last) + ')';
    } else if (itemKey.startsWith('artifact')) {
      name = StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Artifact ', '');
    } else if (itemKey.startsWith('item')) {
      name = StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Item ', '');
    } else {
      name = StringUtil.formatVariableNameForDisplay(itemKey);
    }

    if (upperCase) {
      name = name.toUpperCase();
    }

    return name;
  }
}
