import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet_class.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/json_util.dart';

class Planet extends Entity {
  int planetID = 0;
  int galaxyID = 0;
  int sectorNumber = 0;
  String planetName = '';
  String planetClassKey = 'M';
  int owningPlayerID = 0;
  int lastOfficialOwningPlayerID = 0;
  int owningCorporationID = 0;

  int colonistsOnFuel = 0;
  int colonistsOnOrganics = 0;
  int colonistsOnEquipment = 0;
  int unassignedColonists = 0;
  int maxColonists = 0;
  int fuel = 0;
  int organics = 0;
  int equipment = 0;
  int fighters = 0;

  int citadelLevel = 0;
  String citadelPassword = '';
  int planetaryShields = 0;
  int treasury = 0;
  bool citadelUpgrading = false;
  double citadelUpgradeDaysRemaining = 0;
  int combatComputerPct = 0; // % of planet fighters launched as sector interceptors on hostile warp-in (defensiveFighterOdds); remainder defend landing at groundDefensiveFighterOdds
  int ionCannonSectorPct = 100;
  int ionCannonGroundPct = 100;
  bool fighterProductionEnabled = true;
  DateTime redMatterDeviceExplodes = DateTime(2000, 1, 1);
  int redMatterDeviceDeployedBy = 0;
  int fuelTradePct = 0;
  int organicsTradePct = 0;
  int equipmentTradePct = 0;
  int fuelBuyWeight = 0;
  int organicsBuyWeight = 0;
  int equipmentBuyWeight = 0;
  bool tradeAgreementActive = false;
  bool tradeAgreementLastRun = false;
  bool isHomeworld = false;
  String alienClassKey = "";
  bool medicalBonus = false;
  bool productionBonus = false;
  bool npc = false; // npc planets are story planets; or for events; they may not be attacked or claimed
  bool citadelRushedToday = false;

  List<Inventory> inventory = [];

  String owningPlayerName = "";
  String owningCorporationName = "";
  int numberOfShipsOnPlanet = 0;

  bool hasCustomLogo = false;
  int customLogoRevision = 0;

  bool tractorBeamEnabled = false;

  PlanetClass planetClass = PlanetClass();

  bool requiresAlienHomeworldLandingWarning(AlienClass? alienClass, Player player) {
    return isHomeworld &&
        alienClassKey.isNotEmpty &&
        alienClass != null &&
        alienClass.classDislikesPlayer(player, true);
  }

  bool get isTerra => sectorNumber == 1 && planetName.toUpperCase() == 'TERRA';

  int get totalColonists => colonistsOnFuel + colonistsOnOrganics + colonistsOnEquipment + unassignedColonists;

  bool isOwnedBy(Player player) {
    return (owningPlayerID > 0 && owningPlayerID == player.playerID) ||
        (owningCorporationID > 0 && owningCorporationID == player.corporationID);
  }

  bool activateCrewBonuses(Player player, Ship ship) {
    if (!isOwnedBy(player)) {
      return false;
    }

    bool bonusesChanged = false;

    if (!medicalBonus && ship.hasInventory('crewMedicalOfficer')) {
      medicalBonus = true;
      bonusesChanged = true;
    }

    if (!productionBonus && ship.hasInventory('crewOperationsExpert')) {
      productionBonus = true;
      bonusesChanged = true;
    }

    return bonusesChanged;
  }

  static Planet fromJson(Map<String, dynamic> map) {
    Planet planet = Planet();

    planet.planetID = JsonUtil.getIntValue('planetID', map);
    planet.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    planet.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    planet.planetName = JsonUtil.getStringValue('planetName', map);
    planet.planetClassKey = JsonUtil.getStringValue('planetClassKey', map);
    planet.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    planet.lastOfficialOwningPlayerID = JsonUtil.getIntValue('lastOfficialOwningPlayerID', map);
    planet.owningCorporationID = JsonUtil.getIntValue('owningCorporationID', map);

    planet.colonistsOnFuel = JsonUtil.getIntValue('colonistsOnFuel', map);
    planet.colonistsOnOrganics = JsonUtil.getIntValue('colonistsOnOrganics', map);
    planet.colonistsOnEquipment = JsonUtil.getIntValue('colonistsOnEquipment', map);
    planet.unassignedColonists = JsonUtil.getIntValue('unassignedColonists', map);
    planet.fuel = JsonUtil.getIntValue('fuel', map);
    planet.organics = JsonUtil.getIntValue('organics', map);
    planet.equipment = JsonUtil.getIntValue('equipment', map);
    planet.fighters = JsonUtil.getIntValue('fighters', map);

    planet.citadelLevel = JsonUtil.getIntValue('citadelLevel', map);
    planet.citadelPassword = JsonUtil.getStringValue('citadelPassword', map);
    planet.planetaryShields = JsonUtil.getIntValue('planetaryShields', map);
    planet.treasury = JsonUtil.getIntValue('treasury', map);
    planet.citadelUpgrading = JsonUtil.getBoolValue('citadelUpgrading', map);
    planet.citadelUpgradeDaysRemaining = JsonUtil.getDoubleValue('citadelUpgradeDaysRemaining', map);
    planet.combatComputerPct = JsonUtil.getIntValue('combatComputerPct', map);
    planet.ionCannonSectorPct = JsonUtil.getIntValue('ionCannonSectorPct', map);
    planet.ionCannonGroundPct = JsonUtil.getIntValue('ionCannonGroundPct', map);
    planet.fighterProductionEnabled = JsonUtil.getBoolValue('fighterProductionEnabled', map, true);
    planet.redMatterDeviceExplodes = JsonUtil.getDateTimeValue('redMatterDeviceExplodes', map);
    planet.redMatterDeviceDeployedBy = JsonUtil.getIntValue('redMatterDeviceDeployedBy', map);
    planet.fuelTradePct = JsonUtil.getIntValue('fuelTradePct', map);
    planet.organicsTradePct = JsonUtil.getIntValue('organicsTradePct', map);
    planet.equipmentTradePct = JsonUtil.getIntValue('equipmentTradePct', map);
    planet.fuelBuyWeight = JsonUtil.getIntValue('fuelBuyWeight', map);
    planet.organicsBuyWeight = JsonUtil.getIntValue('organicsBuyWeight', map);
    planet.equipmentBuyWeight = JsonUtil.getIntValue('equipmentBuyWeight', map);
    planet.tradeAgreementActive = JsonUtil.getBoolValue('tradeAgreementActive', map);
    planet.tradeAgreementLastRun = JsonUtil.getBoolValue('tradeAgreementLastRun', map);
    planet.isHomeworld = JsonUtil.getBoolValue('isHomeworld', map);
    planet.alienClassKey = JsonUtil.getStringValue('alienClassKey', map);
    planet.medicalBonus = JsonUtil.getBoolValue('medicalBonus', map);
    planet.productionBonus = JsonUtil.getBoolValue('productionBonus', map);
    planet.npc = JsonUtil.getBoolValue('npc', map);
    planet.citadelRushedToday = JsonUtil.getBoolValue('citadelRushedToday', map);

    planet.owningPlayerName = JsonUtil.getStringValue('owningPlayerName', map);
    planet.owningCorporationName = JsonUtil.getStringValue('owningCorporationName', map);
    planet.numberOfShipsOnPlanet = JsonUtil.getIntValue('numberOfShipsOnPlanet', map);

    planet.tractorBeamEnabled = JsonUtil.getBoolValue('tractorBeamEnabled', map);

    planet.hasCustomLogo = JsonUtil.getBoolValue('hasCustomLogo', map);
    planet.customLogoRevision = JsonUtil.getIntValue('customLogoRevision', map);

    if (map.containsKey('inventory')) {
      dynamic dlist = map['inventory'];

      for (dynamic d in dlist) {
        planet.inventory.add(Inventory.fromJson(d));
      }
    }

    Entity.populateFromJson(planet, map);

    planet.planetClass = SectorumApp.instance.game.planetClasses[planet.planetClassKey]!;

    return planet;
  }

  int get fuelProduction => planetClass.colonistsNeededForFuel > 0 ? (colonistsOnFuel / planetClass.colonistsNeededForFuel).floor() : 0;
  int get organicsProduction => planetClass.colonistsNeededForOrganics > 0 ? (colonistsOnOrganics / planetClass.colonistsNeededForOrganics).floor() : 0;
  int get equipmentProduction => planetClass.colonistsNeededForEquipment > 0 ? (colonistsOnEquipment / planetClass.colonistsNeededForEquipment).floor() : 0;

  int get fighterProductionFromFuel => planetClass.fuelToMakeFighter > 0 ? (colonistsOnFuel / planetClass.fuelToMakeFighter).floor() : 0;
  int get fighterProductionFromOrganics => planetClass.organicsToMakeFighter > 0 ? (colonistsOnOrganics / planetClass.organicsToMakeFighter).floor() : 0;
  int get fighterProductionFromEquipment => planetClass.equipmentToMakeFighter > 0 ? (colonistsOnEquipment / planetClass.equipmentToMakeFighter).floor() : 0;
  int get fighterProductionTotal {
    double fuelFighters = planetClass.fuelToMakeFighter > 0 ? colonistsOnFuel / planetClass.fuelToMakeFighter : 0;
    double organicsFighters = planetClass.organicsToMakeFighter > 0 ? colonistsOnOrganics / planetClass.organicsToMakeFighter : 0;
    double equipmentFighters = planetClass.equipmentToMakeFighter > 0 ? colonistsOnEquipment / planetClass.equipmentToMakeFighter : 0;
    int total = (fuelFighters + organicsFighters + equipmentFighters).floor();
    return total > planetClass.maxFighterProduction ? planetClass.maxFighterProduction : total;
  }

  bool isPlanetSafeForPlayer(Player player) {
    if (owningPlayerID == 0 && owningCorporationID == 0) {
      return true;
    }

    if (owningPlayerID != 0 && player.playerID == owningPlayerID) {
      return true;
    }

    if (player.isInCorporation(owningCorporationID, owningCorporationName)) {
      return true;
    }

    return false;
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

  bool hasAlienOnPlanet(String alienClassKey) {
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

      if (inv.count < 0) {
        inv.count = 0;
      }

      if (inv.totalCount == 0) {
        removeInventory(inv.inventoryID);
      }
    }
  }

  void spendInventoryByKey(String itemKey, int amt) {
    int remaining = amt;
    List<Inventory> matchingInventory = inventory.where((inv) => inv.itemKey.toLowerCase() == itemKey.toLowerCase() && inv.count > 0).toList();

    for (Inventory inv in matchingInventory) {
      int spendAmount = remaining < inv.count ? remaining : inv.count;
      inv.count -= spendAmount;
      remaining -= spendAmount;

      if (inv.totalCount == 0) {
        removeInventory(inv.inventoryID);
      }

      if (remaining == 0) {
        return;
      }
    }
  }
}
