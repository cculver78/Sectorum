import 'package:http/http.dart';
import 'package:sectorum/utils/json_util.dart';

class ShipClass {
  static const Set<String> shipImageKeys = {
    'dreadnought',
    'escapepod',
    'executiveleviathan',
    'galacticfreighter',
    'galacticmarauder',
    'gravitron',
    'huntsman',
    'imperialcruiser',
    'imperialsovereign',
    'nebulasprinter',
    'novavanguard',
    'pioneercarrier',
    'pulseexplorer',
    'rocketcruiser',
    'ship',
    'ships',
    'starstrider',
    'terransentry',
    'titancargo',
    'wayfarer',
  };

  int shipClassID = 0;
  int galaxyID = 0;
  String name = '';
  String key = '';
  int basicHoldCost = 0;
  int mainDriveCost = 0;
  int computerCost = 0;
  int shipHullCost = 0;
  int shipBaseCost = 0;
  int minHolds = 0;
  int maxHolds = 0;
  int maxFighters = 0;
  int maxShields = 0;
  int turnsPerWarp = 0;
  double offensiveOdds = 0.0;
  int maxMines = 0;
  int maxMarkerBeacons = 0;
  int maxBloomMissiles = 0;
  int maxFightersPerAttack = 0;
  int maxTransporterRange = 0;
  bool longRangeScan = false;
  bool wormDrive = false;
  bool planetScanner = false;
  bool photonMissiles = false;
  bool canTow = true;
  bool defaultEscapePod = true;
  bool purchasable = true;
  bool stealthCapable = false;
  int maxRedMatterDevices = 0;

  bool get isValid => shipClassID > 0;

  static ShipClass fromJson(Map<String, dynamic> map) {
    ShipClass sc = ShipClass();

    sc.shipClassID = JsonUtil.getIntValue('shipClassID', map);
    sc.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    sc.name = JsonUtil.getStringValue('name', map);
    sc.key = JsonUtil.getStringValue('key', map);
    sc.basicHoldCost = JsonUtil.getIntValue('basicHoldCost', map);
    sc.mainDriveCost = JsonUtil.getIntValue('mainDriveCost', map);
    sc.computerCost = JsonUtil.getIntValue('computerCost', map);
    sc.shipHullCost = JsonUtil.getIntValue('shipHullCost', map);
    sc.shipBaseCost = JsonUtil.getIntValue('shipBaseCost', map);
    sc.minHolds = JsonUtil.getIntValue('minHolds', map);
    sc.maxHolds = JsonUtil.getIntValue('maxHolds', map);
    sc.maxFighters = JsonUtil.getIntValue('maxFighters', map);
    sc.maxShields = JsonUtil.getIntValue('maxShields', map);
    sc.turnsPerWarp = JsonUtil.getIntValue('turnsPerWarp', map);
    sc.offensiveOdds = JsonUtil.getDoubleValue('offensiveOdds', map);
    sc.maxMines = JsonUtil.getIntValue('maxMines', map);
    sc.maxMarkerBeacons = JsonUtil.getIntValue('maxMarkerBeacons', map);
    sc.maxBloomMissiles = JsonUtil.getIntValue('maxBloomMissiles', map);
    sc.maxFightersPerAttack = JsonUtil.getIntValue('maxFightersPerAttack', map);
    sc.maxTransporterRange = JsonUtil.getIntValue('maxTransporterRange', map);
    sc.longRangeScan = JsonUtil.getBoolValue('longRangeScan', map);
    sc.wormDrive = JsonUtil.getBoolValue('wormDrive', map);
    sc.planetScanner = JsonUtil.getBoolValue('planetScanner', map);
    sc.photonMissiles = JsonUtil.getBoolValue('photonMissiles', map);
    sc.defaultEscapePod = JsonUtil.getBoolValue('defaultEscapePod', map);
    sc.purchasable = JsonUtil.getBoolValue('purchasable', map);
    sc.stealthCapable = JsonUtil.getBoolValue('stealthCapable', map);
    sc.maxRedMatterDevices = JsonUtil.getIntValue('maxRedMatterDevices', map);

    // todo: this should be a table-driven value
    if (sc.key == 'escapepod') {
      sc.canTow = false;
    }

    return sc;
  }

  int getInventoryItemMax(String itemKey) {
    String singlePurchaseItems = 'itemGravityScanner, itemSpectrographicScanner, itemPlanetScanner, itemGravityScanner, itemShipScanner, itemWormDrive, itemEscapePod, itemQuantumTunneler, itemNavSentinel';

    if (itemKey == 'itemBloomMissile') {
      return maxBloomMissiles;
    } else if (itemKey == 'itemMarkerBeacon') {
      return maxMarkerBeacons;
    } else if (singlePurchaseItems.contains(itemKey)) {
      return 1;
    } else if (itemKey == 'itemSentryMine' || itemKey == 'itemTrackingMine') {
      return maxMines;
    } else if (itemKey == 'itemRedMatterDevice') {
      return maxRedMatterDevices;
    }

    return 0;
  }

  bool isShipClassAllowedToHaveItem(String itemKey) {
    // A FEW ITEMS ARE CLASS RESTRICTED
    if (itemKey == 'itemPhotonMissile') {
      return photonMissiles;
    } else if (itemKey == 'itemGravityScanner') {
      return longRangeScan || key == 'escapepod';
    } else if (itemKey == 'itemSpectrographicScanner') {
      return longRangeScan;
    } else if ((itemKey == 'itemSentryMine' || itemKey == 'itemTrackingMine') && maxMines == 0) {
      return false;
    } else if (itemKey == 'itemWormDrive') {
      return wormDrive;
    } else if (itemKey == 'itemEscapePod') {
      return defaultEscapePod;
    } else {
      return true;
    }
  }

  String getImage(String originalOwnerName, bool rare) {
    String img = (key.isNotEmpty ? key : 'ship');

    if (key == 'trainingdrone') {
      img = 'galacticmarauder';
    }

    // Scraps (Service Drone Theta) - the ship IS the drone, show scraps image
    if (originalOwnerName.contains('Service Drone')) {
      return 'assets/images/npcs/scraps.png';
    }

    if (originalOwnerName.startsWith('Alien (') && originalOwnerName.endsWith(')')) {
      img = originalOwnerName.replaceAll('Alien (', '');
      img = img.replaceAll(')', '');
      img = img.toLowerCase() + '_common';

      return 'assets/images/aliens/' + img + '.png';
    }

    if (!shipImageKeys.contains(img)) {
      img = 'ship';
    }

    return 'assets/images/ships/' + img + '.png';
  }
}
