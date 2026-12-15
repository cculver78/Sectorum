import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';

class Ship extends Entity {
  int shipID = 0;
  int galaxyID = 0;
  int owningPlayerID = 0;
  String shipClassKey = 'galacticmarauder';
  int shipMake = 0;
  String shipName = 'SHIP';
  int currentSectorNumber = 0;
  int lastSectorNumber = 0;
  int sectorEntryStatus = 0;
  String sectorEntryReport = '';
  String landingEntryReport = '';
  int totalHolds = 0;
  int fighters = 0;
  int shields = 0;

  List<Inventory> inventory = [];

  int currentPortID = 0;
  DateTime dockDate = DateTime(2000, 1, 1);
  int failedOfferPortID = 0;
  int failedOfferCount = 0;
  int portCount = 0;
  int currentPlanetID = 0;
  int landingCount = 0;
  int killCount = 0;
  int fuelHolds = 0;
  int organicsHolds = 0;
  int equipmentHolds = 0;
  int colonistHolds = 0;
  int credits = 0;
  bool trackerAttached = false;
  int trackerOwningPlayerID = 0;
  int trackerOwningCorporationID = 0;
  bool cloaked = false;
  bool inCitadelOnCurrentPlanet = false;
  double daysCloaked = 0.0;
  bool freeNameChangeUsed = false;
  bool piloted = true;
  String password = '';
  String seed = '';
  int towingShipID = 0;
  int beingTowedByShipID = 0;
  bool disabled = false;
  String originalOwnerName = '';
  String tradeRouteName = '';
  String tradeRouteGoodsAllocation = '34/33/33';
  String tradeRoutePath = '';
  String lastRouteResult = '';
  int lastRouteEarnings = 0;
  bool stealthModeEnabled = false;
  bool hasAlienTradeGood = false;

  String colonyRouteName = '';
  String colonyRoutePath = '';
  int colonyRoutePlanetID = 0;
  String lastColonyRouteResult = '';
  int lastColonyRouteColonists = 0;

  /// these are not "table" variables; they are brought in by joins and views
  String owningPlayerName = '';
  int owningPlayerAlignment = 0;
  int owningPlayerExperience = 0;
  String owningCorporationName = '';
  int owningCorporationID = 0;
  bool owningPlayerIsNpc = false;
  bool owningPlayerIsAlien = false;
  int raidCooldownSecondsRemaining = 0;

  bool hasCustomLogo = false;
  int customLogoRevision = 0;

  // temp variables used only on client side
  bool scanned = false;
  List<int> tradeRoutePathList = [];
  List<int> colonyRoutePathList = [];
  DateTime hiddenUntil = DateTime(2000, 1, 1);

  Ship();

  static Ship get empty => Ship();
  ShipClass get shipClass => getShipClass();
  bool get isValid => shipID > 0;
  bool get isAtPort => currentPortID > 0;
  int get emptyHolds => totalHolds - fuelHolds - organicsHolds - equipmentHolds - colonistHolds;
  int get usedHolds => fuelHolds + organicsHolds + equipmentHolds + colonistHolds;
  bool get hasGravityScanner => hasInventory('itemGravityScanner') || hasInventory('itemSpectrographicScanner');
  bool get hasSpectrographicScanner => hasInventory('itemSpectrographicScanner');
  bool get hasPlanetScanner => hasInventory('itemPlanetScanner');
  bool get hasWormDrive => hasInventory('itemWormDrive');
  bool get hasQuantumTunneler => hasInventory('itemQuantumTunneler');
  int get mineCount => getInventoryCount('itemSentryMine') + getInventoryCount('itemTrackingMine');
  int get sentryMineCount => getInventoryCount('itemSentryMine');
  int get trackingMineCount => getInventoryCount('itemTrackingMine');
  int get maxCombatRating => shipClass.maxFighters + shipClass.maxShields;
  int get combatRating => fighters + shields;
  bool get hasShipScanner => hasInventory('itemShipScanner');
  bool get hasEscapePod => hasInventory('itemEscapePod');
  bool get isBeingTowed => beingTowedByShipID > 0;
  bool get isTowingShip => towingShipID > 0;
  int get turnsPerWarpWithTow => getTurnsPerWarpWithTow();
  int get turnsPerWarpReduction => getTurnsPerWarpReduction();
  int get effectiveTurnsPerWarp => shipClass.turnsPerWarp - turnsPerWarpReduction;
  int get turnsNeededToWarp => isTowingShip ? turnsPerWarpWithTow : effectiveTurnsPerWarp;
  Ship get towedShip => getTowedShip();
  String get formalName => shipName.toLowerCase().startsWith('the ') ? shipName : 'The ' + shipName;
  bool get isPirateShip => shipName.toLowerCase().startsWith('the ') && owningPlayerName.toLowerCase().startsWith('pirate (');
  bool get isPoliceShip => shipClassKey.toLowerCase().startsWith('imperialcruise') && owningPlayerName.toLowerCase().startsWith('police (');
  bool get isNpcShip => owningPlayerIsNpc || owningPlayerIsAlien;

  bool isHostileToPlayer(Player player) {
    if (owningPlayerID == player.playerID || (player.corporationID > 0 && owningCorporationID == player.corporationID)) return false;
    if (isPirateShip) return true;
    if (isAlienPilotedShip()) return getAlienClassForShip().classDislikesPlayer(player, true);
    if (isNpcShip) return false;
    return true;
  }

  void relocateToSector(int destinationSectorNumber) {
    if (currentSectorNumber != destinationSectorNumber) {
      lastSectorNumber = currentSectorNumber;
    }

    currentSectorNumber = destinationSectorNumber;
    currentPortID = 0;
    currentPlanetID = 0;
    inCitadelOnCurrentPlanet = false;
    dockDate = DateTime(2000, 1, 1);
    landingEntryReport = '';
    sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
    sectorEntryReport = '';
  }

  // Preserve this object's identity and transient UI state while refreshing
  // server fields. Citadel state survives only while attached to the same planet.
  void mergeServerSnapshot(Ship snapshot) {
    if (identical(this, snapshot)) {
      return;
    }

    int previousPlanetID = currentPlanetID;
    bool preserveCitadelState = inCitadelOnCurrentPlanet && previousPlanetID != 0 && snapshot.currentPlanetID == previousPlanetID;
    bool tradeRoutePathChanged = tradeRoutePath != snapshot.tradeRoutePath;
    bool colonyRoutePathChanged = colonyRoutePath != snapshot.colonyRoutePath;

    galaxyID = snapshot.galaxyID;
    owningPlayerID = snapshot.owningPlayerID;
    shipClassKey = snapshot.shipClassKey;
    shipMake = snapshot.shipMake;
    shipName = snapshot.shipName;
    currentSectorNumber = snapshot.currentSectorNumber;
    lastSectorNumber = snapshot.lastSectorNumber;
    sectorEntryStatus = snapshot.sectorEntryStatus;
    sectorEntryReport = snapshot.sectorEntryReport;
    landingEntryReport = snapshot.landingEntryReport;
    totalHolds = snapshot.totalHolds;
    fighters = snapshot.fighters;
    shields = snapshot.shields;

    inventory
      ..clear()
      ..addAll(snapshot.inventory);

    currentPortID = snapshot.currentPortID;
    dockDate = snapshot.dockDate;
    failedOfferPortID = snapshot.failedOfferPortID;
    failedOfferCount = snapshot.failedOfferCount;
    portCount = snapshot.portCount;
    currentPlanetID = snapshot.currentPlanetID;
    inCitadelOnCurrentPlanet = preserveCitadelState;
    landingCount = snapshot.landingCount;
    killCount = snapshot.killCount;
    fuelHolds = snapshot.fuelHolds;
    organicsHolds = snapshot.organicsHolds;
    equipmentHolds = snapshot.equipmentHolds;
    colonistHolds = snapshot.colonistHolds;
    credits = snapshot.credits;
    trackerAttached = snapshot.trackerAttached;
    trackerOwningPlayerID = snapshot.trackerOwningPlayerID;
    trackerOwningCorporationID = snapshot.trackerOwningCorporationID;
    cloaked = snapshot.cloaked;
    daysCloaked = snapshot.daysCloaked;
    freeNameChangeUsed = snapshot.freeNameChangeUsed;
    piloted = snapshot.piloted;
    password = snapshot.password;
    seed = snapshot.seed;
    towingShipID = snapshot.towingShipID;
    beingTowedByShipID = snapshot.beingTowedByShipID;
    disabled = snapshot.disabled;
    originalOwnerName = snapshot.originalOwnerName;
    tradeRouteName = snapshot.tradeRouteName;
    tradeRouteGoodsAllocation = snapshot.tradeRouteGoodsAllocation;
    tradeRoutePath = snapshot.tradeRoutePath;
    if (tradeRoutePathChanged) {
      tradeRoutePathList
        ..clear()
        ..addAll(snapshot.tradeRoutePathList);
    }
    lastRouteResult = snapshot.lastRouteResult;
    lastRouteEarnings = snapshot.lastRouteEarnings;
    stealthModeEnabled = snapshot.stealthModeEnabled;
    hasAlienTradeGood = snapshot.hasAlienTradeGood;
    colonyRouteName = snapshot.colonyRouteName;
    colonyRoutePath = snapshot.colonyRoutePath;
    if (colonyRoutePathChanged) {
      colonyRoutePathList
        ..clear()
        ..addAll(snapshot.colonyRoutePathList);
    }
    colonyRoutePlanetID = snapshot.colonyRoutePlanetID;
    lastColonyRouteResult = snapshot.lastColonyRouteResult;
    lastColonyRouteColonists = snapshot.lastColonyRouteColonists;
    owningPlayerName = snapshot.owningPlayerName;
    owningPlayerAlignment = snapshot.owningPlayerAlignment;
    owningPlayerExperience = snapshot.owningPlayerExperience;
    owningCorporationName = snapshot.owningCorporationName;
    owningCorporationID = snapshot.owningCorporationID;
    owningPlayerIsNpc = snapshot.owningPlayerIsNpc;
    owningPlayerIsAlien = snapshot.owningPlayerIsAlien;
    raidCooldownSecondsRemaining = snapshot.raidCooldownSecondsRemaining;
    hasCustomLogo = snapshot.hasCustomLogo;
    customLogoRevision = snapshot.customLogoRevision;
    active = snapshot.active;
    consistencyCheck = snapshot.consistencyCheck;
  }

  ShipClass getShipClass() {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;

    if (game.shipClasses.isNotEmpty) {
      if (game.shipClasses.containsKey(shipClassKey)) {
        return game.shipClasses[shipClassKey]!;
      }
    }

    return ShipClass();
  }

  static Ship fromJson(Map<String, dynamic> map) {
    Ship s = Ship();

    s.shipID = JsonUtil.getIntValue('shipID', map);
    s.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    s.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    s.shipClassKey = JsonUtil.getStringValue('shipClassKey', map);
    s.shipMake = JsonUtil.getIntValue('shipMake', map);
    s.shipName = JsonUtil.getStringValue('shipName', map);
    s.currentSectorNumber = JsonUtil.getIntValue('currentSectorNumber', map);
    s.lastSectorNumber = JsonUtil.getIntValue('lastSectorNumber', map);
    s.sectorEntryStatus = JsonUtil.getIntValue('sectorEntryStatus', map);
    s.sectorEntryReport = JsonUtil.getStringValue('sectorEntryReport', map);
    s.landingEntryReport = JsonUtil.getStringValue('landingEntryReport', map);
    s.totalHolds = JsonUtil.getIntValue('totalHolds', map);
    s.fighters = JsonUtil.getIntValue('fighters', map);
    s.shields = JsonUtil.getIntValue('shields', map);
    s.currentPortID = JsonUtil.getIntValue('currentPortID', map);
    s.dockDate = JsonUtil.getDateTimeValue('dockDate', map);
    s.failedOfferPortID = JsonUtil.getIntValue('failedOfferPortID', map);
    s.failedOfferCount = JsonUtil.getIntValue('failedOfferCount', map);
    s.portCount = JsonUtil.getIntValue('portCount', map);
    s.currentPlanetID = JsonUtil.getIntValue('currentPlanetID', map);
    s.landingCount = JsonUtil.getIntValue('landingCount', map);
    s.killCount = JsonUtil.getIntValue('killCount', map);
    s.fuelHolds = JsonUtil.getIntValue('fuelHolds', map);
    s.organicsHolds = JsonUtil.getIntValue('organicsHolds', map);
    s.equipmentHolds = JsonUtil.getIntValue('equipmentHolds', map);
    s.colonistHolds = JsonUtil.getIntValue('colonistHolds', map);
    s.credits = JsonUtil.getIntValue('credits', map);
    s.trackerAttached = JsonUtil.getBoolValue('trackerAttached', map);
    s.trackerOwningPlayerID = JsonUtil.getIntValue('trackerOwningPlayerID', map);
    s.trackerOwningCorporationID = JsonUtil.getIntValue('trackerOwningCorporationID', map);
    s.cloaked = JsonUtil.getBoolValue('cloaked', map);
    s.inCitadelOnCurrentPlanet = JsonUtil.getBoolValue('inCitadelOnCurrentPlanet', map);
    s.daysCloaked = JsonUtil.getDoubleValue('daysCloaked', map);
    s.freeNameChangeUsed = JsonUtil.getBoolValue('freeNameChangeUsed', map);
    s.piloted = JsonUtil.getBoolValue('piloted', map);
    s.password = JsonUtil.getStringValue('password', map);
    s.seed = JsonUtil.getStringValue('seed', map);
    s.towingShipID = JsonUtil.getIntValue('towingShipID', map);
    s.beingTowedByShipID = JsonUtil.getIntValue('beingTowedByShipID', map);
    s.disabled = JsonUtil.getBoolValue('disabled', map);
    s.originalOwnerName = JsonUtil.getStringValue('originalOwnerName', map);

    s.tradeRouteName = JsonUtil.getStringValue('tradeRouteName', map);
    s.tradeRouteGoodsAllocation = JsonUtil.getStringValue('tradeRouteGoodsAllocation', map);
    s.tradeRoutePath = JsonUtil.getStringValue('tradeRoutePath', map);
    s.lastRouteResult = JsonUtil.getStringValue('lastRouteResult', map);
    s.lastRouteEarnings = JsonUtil.getIntValue('lastRouteEarnings', map);
    s.stealthModeEnabled = JsonUtil.getBoolValue('stealthModeEnabled', map);
    s.hasAlienTradeGood = JsonUtil.getBoolValue('hasAlienTradeGood', map);

    s.colonyRouteName = JsonUtil.getStringValue('colonyRouteName', map);
    s.colonyRoutePath = JsonUtil.getStringValue('colonyRoutePath', map);
    s.colonyRoutePlanetID = JsonUtil.getIntValue('colonyRoutePlanetID', map);
    s.lastColonyRouteResult = JsonUtil.getStringValue('lastColonyRouteResult', map);
    s.lastColonyRouteColonists = JsonUtil.getIntValue('lastColonyRouteColonists', map);

    s.owningPlayerName = JsonUtil.getStringValue('owningPlayerName', map);
    s.owningCorporationName = JsonUtil.getStringValue('owningCorporationName', map);
    s.owningCorporationID = JsonUtil.getIntValue('owningCorporationID', map);
    s.owningPlayerAlignment = JsonUtil.getIntValue('owningPlayerAlignment', map);
    s.owningPlayerExperience = JsonUtil.getIntValue('owningPlayerExperience', map);
    s.owningPlayerIsNpc = JsonUtil.getBoolValue('owningPlayerIsNpc', map);
    s.owningPlayerIsAlien = JsonUtil.getBoolValue('owningPlayerIsAlien', map);
    s.raidCooldownSecondsRemaining = JsonUtil.getIntValue('raidCooldownSecondsRemaining', map);

    s.hasCustomLogo = JsonUtil.getBoolValue('hasCustomLogo', map);
    s.customLogoRevision = JsonUtil.getIntValue('customLogoRevision', map);

    if (s.owningPlayerID == SectorumApp.instance.game.activePlayerID) {
      s.scanned = true;
    }

    if (s.tradeRoutePath.isNotEmpty) {
      List<String> sarr = s.tradeRoutePath.split('_');
      for (String str in sarr) {
        s.tradeRoutePathList.add(int.parse(str));
      }
    }

    if (s.colonyRoutePath.isNotEmpty) {
      List<String> carr = s.colonyRoutePath.split('_');
      for (String str in carr) {
        s.colonyRoutePathList.add(int.parse(str));
      }
    }

    dynamic dlist = map['inventory'];

    for (dynamic d in dlist) {
      s.inventory.add(Inventory.fromJson(d));
    }

    Entity.populateFromJson(s, map);

    return s;
  }

  int getAmountOfGoodOnShip(String goodsType) {
    final goodsMap = {
      'fuel': fuelHolds,
      'equipment': equipmentHolds,
      'organics': organicsHolds,
    };
    return goodsMap[goodsType.toLowerCase()] ?? 0;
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
              cnt += inv.damagedCount;
            } else {
              cnt += inv.totalCount;
            }
          } else {
            cnt += inv.count;
          }
        }
      }
    }

    return cnt;
  }

  bool hasInventory(String itemKey, [bool countDamaged = false]) {
    return getInventoryCount(itemKey) > 0;
  }

  bool hasAlienOnBoard(String alienClassKey) {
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

  void copyInScanResults(Ship scannedShip) {
    totalHolds = scannedShip.totalHolds;
    fighters = scannedShip.fighters;
    shields = scannedShip.shields;

    fuelHolds = scannedShip.fuelHolds;
    organicsHolds = scannedShip.organicsHolds;
    equipmentHolds = scannedShip.equipmentHolds;
    colonistHolds = scannedShip.colonistHolds;

    credits = scannedShip.credits;

    inventory = scannedShip.inventory;

    scanned = true;
  }

  int getTurnsPerWarpReduction() {
    int reduction = 0;
    if (hasInventory('crewChiefEngineer')) reduction++;
    if (hasInventory('artifactNebularPrism')) reduction++;
    return reduction;
  }

  int getTurnsPerWarpWithTow() {
    SectorumGame game = SectorumApp.instance.game;
    int reduction = turnsPerWarpReduction;

    if (towingShipID > 0) {
      Ship? towedShip;

      for (Ship ship in game.player.ships.values) {
        if (ship.shipID == towingShipID) {
          towedShip = ship;
          break;
        }
      }

      if (towedShip == null) {
        for (Ship ship in game.currentSectorShips) {
          if (ship.shipID == towingShipID) {
            towedShip = ship;
            break;
          }
        }
      }

      if (towedShip != null) {
        return shipClass.turnsPerWarp + towedShip.shipClass.turnsPerWarp - reduction;
      } else {
        return shipClass.turnsPerWarp - reduction;
      }
    } else {
      return shipClass.turnsPerWarp - reduction;
    }
  }

  Ship getTowedShip() {
    if (towingShipID > 0) {
      SectorumGame game = SectorumApp.instance.game;

      Ship towedShip = game.player.getShipByID(towingShipID);
      if (!towedShip.isValid) {
        towedShip = game.getCurrentSectorShip(towingShipID);

        return towedShip;
      } else {
        return towedShip;
      }
    } else {
      return Ship();
    }
  }

  bool isAlienPilotedShip() {
    if (piloted && owningPlayerName.startsWith('Alien (') && owningPlayerName.endsWith(')')) {
      String classKey = owningPlayerName.replaceAll('Alien (', '').replaceAll(')', '').toLowerCase();

      if (SectorumApp.instance.game.alienClasses.containsKey(classKey)) {
        return true;
      } else {
        return false;
      }
    }

    return false;
  }

  AlienClass getAlienClassForShip() {
    if (owningPlayerName.startsWith('Alien (') && owningPlayerName.endsWith(')')) {
      String classKey = owningPlayerName.replaceAll('Alien (', '').replaceAll(')', '').toLowerCase();

      if (SectorumApp.instance.game.alienClasses.containsKey(classKey)) {
        return SectorumApp.instance.game.alienClasses[classKey]!;
      } else {
        return AlienClass();
      }
    }

    return AlienClass();
  }

  double getRaidOdds(Ship enemyShip, String raidType) {
    double raiderOdds = SectorumApp.instance.game.galaxy.getDoubleProperty('shipRaidFactor') / 100.0;
    double raidDefenderOdds = raiderOdds;

    if (shipClass.turnsPerWarp < enemyShip.shipClass.turnsPerWarp) {
      raiderOdds *= (enemyShip.shipClass.turnsPerWarp * 1.0) / (shipClass.turnsPerWarp * 1.0);
    } else if (shipClass.turnsPerWarp > enemyShip.shipClass.turnsPerWarp) {
      raiderOdds *= (shipClass.turnsPerWarp * 1.0) / (enemyShip.shipClass.turnsPerWarp * 1.0);
    }

    raiderOdds = raiderOdds / (raiderOdds + raidDefenderOdds);

    double remainingOdds = 1.0 - raiderOdds;

    if (raidType == 'light') {
      raiderOdds += (remainingOdds / 3);
    } else if (raidType == 'petty') {
      raiderOdds += (remainingOdds / 3);
      raiderOdds += (remainingOdds / 3);
    }

    return raiderOdds;
  }
}
