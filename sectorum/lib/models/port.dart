import 'package:sectorum/constants.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';

class Port extends Entity {
  int portID = 0;
  int galaxyID = 0;
  int sectorNumber = 0;
  String portName = '';
  int portType = 0;
  String portClassification = '';
  int owningPlayerID = 0;
  int fuelMarketType = 0;
  int organicsMarketType = 0;
  int equipmentMarketType = 0;
  int holdsMarketType = 0;
  int fightersMarketType = 0;
  int shieldsMarketType = 0;
  int creditsOnPort = 0;
  int robbableCredits = 0;
  int ownerProfitCredits = 0;
  int fuelOnPort = 0;
  int organicsOnPort = 0;
  int equipmentOnPort = 0;
  int fuelPriceVariance = 0;
  int organicsPriceVariance = 0;
  int equipmentPriceVariance = 0;
  int currentShipID = 0;
  int lastShipID = 0;
  int lastPlayerToSteal = 0;
  int fuelMaxHolds = 0;
  int organicsMaxHolds = 0;
  int equipmentMaxHolds = 0;
  double productivityPct = 0.0;
  double pendingUpgrades = 0.0;
  double pendingFuelUpgrades = 0.0;
  double pendingOrganicsUpgrades = 0.0;
  double pendingEquipmentUpgrades = 0.0;
  double portBuildDaysRemaining = 0.0;
  int portSecurityLevel = 0;
  int portDefenseLevel = 0;
  String mercs = '';

  List<Inventory> inventory = [];

  int numberOfShipsAtPort = 0;

  // pulled in from some queries
  String owningPlayerName = '';
  int fuelPrice = 0;
  int organicsPrice = 0;
  int equipmentPrice = 0;
  int fightersPrice = 0;
  int shieldsPrice = 0;
  int holdsPrice = 0;
  int fuelBuyPrice = 0;
  int fuelSellPrice = 0;
  int organicsBuyPrice = 0;
  int organicsSellPrice = 0;
  int equipmentBuyPrice = 0;
  int equipmentSellPrice = 0;
  int fuelPreviewQuantity = 0;
  int fuelPreviewTotal = 0;
  int organicsPreviewQuantity = 0;
  int organicsPreviewTotal = 0;
  int equipmentPreviewQuantity = 0;
  int equipmentPreviewTotal = 0;

  bool get isValid => portID > 0;
  int get portValue => getPortValue();
  String get image => getImage();
  String get sprite => getSprite();

  static Port fromJson(Map<String, dynamic> map) {
    Port port = Port();

    port.portID = JsonUtil.getIntValue('portID', map);
    port.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    port.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    port.portName = JsonUtil.getStringValue('portName', map);
    port.portType = JsonUtil.getIntValue('portType', map);
    port.portClassification = JsonUtil.getStringValue('portClassification', map);
    port.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    port.fuelMarketType = JsonUtil.getIntValue('fuelMarketType', map);
    port.organicsMarketType = JsonUtil.getIntValue('organicsMarketType', map);
    port.equipmentMarketType = JsonUtil.getIntValue('equipmentMarketType', map);
    port.holdsMarketType = JsonUtil.getIntValue('holdsMarketType', map);
    port.fightersMarketType = JsonUtil.getIntValue('fightersMarketType', map);
    port.shieldsMarketType = JsonUtil.getIntValue('shieldsMarketType', map);
    port.creditsOnPort = JsonUtil.getIntValue('creditsOnPort', map);
    port.robbableCredits = JsonUtil.getIntValue('robbableCredits', map);
    port.ownerProfitCredits = JsonUtil.getIntValue('ownerProfitCredits', map);
    port.fuelOnPort = JsonUtil.getIntValue('fuelOnPort', map);
    port.organicsOnPort = JsonUtil.getIntValue('organicsOnPort', map);
    port.equipmentOnPort = JsonUtil.getIntValue('equipmentOnPort', map);
    port.fuelPriceVariance = JsonUtil.getIntValue('fuelPriceVariance', map);
    port.organicsPriceVariance = JsonUtil.getIntValue('organicsPriceVariance', map);
    port.equipmentPriceVariance = JsonUtil.getIntValue('equipmentPriceVariance', map);
    port.fuelMaxHolds = JsonUtil.getIntValue('fuelMaxHolds', map);
    port.organicsMaxHolds = JsonUtil.getIntValue('organicsMaxHolds', map);
    port.equipmentMaxHolds = JsonUtil.getIntValue('equipmentMaxHolds', map);
    port.productivityPct = JsonUtil.getDoubleValue('productivityPct', map);
    port.currentShipID = JsonUtil.getIntValue('currentShipID', map);
    port.lastShipID = JsonUtil.getIntValue('lastShipID', map);
    port.lastPlayerToSteal = JsonUtil.getIntValue('lastPlayerToSteal', map);
    port.numberOfShipsAtPort = JsonUtil.getIntValue('numberOfShipsAtPort', map);
    port.pendingUpgrades = JsonUtil.getDoubleValue('pendingUpgrades', map);
    port.pendingFuelUpgrades = JsonUtil.getDoubleValue('pendingFuelUpgrades', map);
    port.pendingOrganicsUpgrades = JsonUtil.getDoubleValue('pendingOrganicsUpgrades', map);
    port.pendingEquipmentUpgrades = JsonUtil.getDoubleValue('pendingEquipmentUpgrades', map);
    port.portBuildDaysRemaining = JsonUtil.getDoubleValue('portBuildDaysRemaining', map);
    port.portSecurityLevel = JsonUtil.getIntValue('portSecurityLevel', map);
    port.portDefenseLevel = JsonUtil.getIntValue('portDefenseLevel', map);
    port.fuelPrice = JsonUtil.getIntValue('fuelPrice', map);
    port.organicsPrice = JsonUtil.getIntValue('organicsPrice', map);
    port.equipmentPrice = JsonUtil.getIntValue('equipmentPrice', map);
    port.fightersPrice = JsonUtil.getIntValue('fightersPrice', map);
    port.shieldsPrice = JsonUtil.getIntValue('shieldsPrice', map);
    port.holdsPrice = JsonUtil.getIntValue('holdsPrice', map);
    port.fuelBuyPrice = JsonUtil.getIntValue('fuelBuyPrice', map);
    port.fuelSellPrice = JsonUtil.getIntValue('fuelSellPrice', map);
    port.organicsBuyPrice = JsonUtil.getIntValue('organicsBuyPrice', map);
    port.organicsSellPrice = JsonUtil.getIntValue('organicsSellPrice', map);
    port.equipmentBuyPrice = JsonUtil.getIntValue('equipmentBuyPrice', map);
    port.equipmentSellPrice = JsonUtil.getIntValue('equipmentSellPrice', map);
    port.fuelPreviewQuantity = JsonUtil.getIntValue('fuelPreviewQuantity', map);
    port.fuelPreviewTotal = JsonUtil.getIntValue('fuelPreviewTotal', map);
    port.organicsPreviewQuantity = JsonUtil.getIntValue('organicsPreviewQuantity', map);
    port.organicsPreviewTotal = JsonUtil.getIntValue('organicsPreviewTotal', map);
    port.equipmentPreviewQuantity = JsonUtil.getIntValue('equipmentPreviewQuantity', map);
    port.equipmentPreviewTotal = JsonUtil.getIntValue('equipmentPreviewTotal', map);
    port.mercs = JsonUtil.getStringValue('mercs', map);

    if (map.containsKey('inventory')) {
      dynamic dlist = map['inventory'];

      for (dynamic d in dlist) {
        port.inventory.add(Inventory.fromJson(d));
      }
    }

    // this value is brought in from extended queries
    port.owningPlayerName = JsonUtil.getStringValue('owningPlayerName', map);

    Entity.populateFromJson(port, map);

    return port;
  }

  bool get hasShip => currentShipID > 0;

  int getHoldsPrice() {
    // Special-port prices are server-authoritative. The base-price fallback
    // keeps older or partial sector snapshots from reintroducing the legacy
    // client-side daily variance calculation.
    return holdsPrice > 0 ? holdsPrice : SectorumApp.instance.game.galaxy.getIntProperty('holdsBasePrice');
  }

  int getFightersPrice() {
    return fightersPrice > 0 ? fightersPrice : SectorumApp.instance.game.galaxy.getIntProperty('fightersBasePrice');
  }

  int getShieldsPrice() {
    return shieldsPrice > 0 ? shieldsPrice : SectorumApp.instance.game.galaxy.getIntProperty('shieldsBasePrice');
  }

  int getAmountOfGoodOnPort(String goodsType) {
    goodsType = goodsType.toLowerCase();

    if (goodsType == 'fuel') {
      return fuelOnPort;
    } else if (goodsType == 'equipment') {
      return equipmentOnPort;
    } else if (goodsType == 'organics') {
      return organicsOnPort;
    }

    return 0;
  }

  int getPortValue() {
    int value = 0;

    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;
    Galaxy galaxy = game.galaxy;

    value += 10000; // base price
    value += fuelOnPort * galaxy.getIntProperty('fuelBasePrice');
    value += organicsOnPort * galaxy.getIntProperty('organicsBasePrice');
    value += equipmentOnPort * galaxy.getIntProperty('equipmentBasePrice');
    value += creditsOnPort;

    value += fuelMaxHolds;
    value += organicsMaxHolds;
    value += equipmentMaxHolds;

    // at 10% productivity, the average port (with 10K max goods) produces 1000 goods per day
    // with an average price of $50/good, that means a port makes $50K goods per day
    // we use "1 week's output" as the cost for productivity

    value += (35000 * productivityPct).floor();

    return value;
  }

  String getSprite() {
    if (portType == Constants.PORT_TYPE_STANDARD) {
      return 'spacestation';
    } else if (portType == Constants.PORT_TYPE_CLASS_0) {
      return 'spacestation';
    } else if (portType == Constants.PORT_TYPE_STARDOCK) {
      return 'stardockhex';
    } else {
      return 'spacestation';
    }
  }

  String getImage() {
    if (portType == Constants.PORT_TYPE_STANDARD) {
      return 'assets/images/map/spacestation.png';
    } else if (portType == Constants.PORT_TYPE_CLASS_0) {
      return 'assets/images/map/spacestation.png';
    } else if (portType == Constants.PORT_TYPE_STARDOCK) {
      return 'assets/images/map/stardockhex.png';
    } else {
      return 'assets/images/map/spacestation.png';
    }
  }

  int getInventoryCount([String itemKey = '', bool countDamaged = false, bool damagedOnly = false]) {
    int cnt = 0;

    if (itemKey.isEmpty) {
      return inventory.length;
    } else {
      for (Inventory inv in inventory) {
        if (inv.itemKey.toLowerCase() == itemKey.toLowerCase()) {
          if (countDamaged) {
            if (damagedOnly) {
              return inv.damagedCount;
            } else {
              return inv.totalCount;
            }
          } else {
            return inv.count;
          }
        }
      }
    }

    return cnt;
  }

  bool hasInventory(String itemKey, [bool countDamaged = false]) {
    return getInventoryCount(itemKey) > 0;
  }

  bool hasAlienOnPort(String alienClassKey) {
    for (Inventory inv in inventory) {
      if (inv.itemDetails.endsWith(alienClassKey)) {
        return true;
      }
    }

    return false;
  }

  Inventory getInventoryItemByID(int inventoryID) {
    for (Inventory inv in inventory) {
      if (inv.inventoryID == inventoryID) {
        return inv;
      }
    }

    return Inventory();
  }

  Inventory getInventoryItem(String itemKey, [bool includeDamaged = false]) {
    for (Inventory inv in inventory) {
      if (inv.itemKey.toLowerCase() == itemKey.toLowerCase()) {
        if (inv.totalCount > 0) {
          if (includeDamaged) {
            return inv;
          } else {
            if (inv.count > 0) {
              return inv;
            }
          }
        }
      }
    }

    return Inventory();
  }

  void removeInventory(int inventoryID) {
    Inventory inv = getInventoryItemByID(inventoryID);

    if (inv.isValid) {
      inventory.remove(inv);
    }
  }

  void spendInventoryByID(int inventoryID, int amt) {
    Inventory inv = getInventoryItemByID(inventoryID);

    if (inv.isValid) {
      inv.count -= amt;

      if (inv.totalCount == 0) {
        removeInventory(inv.inventoryID);
      }
    }
  }

  void spendInventoryByKey(String itemKey, int amt) {
    Inventory inv = getInventoryItem(itemKey);
    inv.count -= amt;

    if (inv.totalCount == 0) {
      removeInventory(inv.inventoryID);
    }
  }

  int get numberOfGoodsBuying => (fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0) + (organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0) + (equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0);
  int get numberOfGoodsSelling => (fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0) + (organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0) + (equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0);
}
