import 'dart:math';

import 'package:sectorum/constants.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/models/warp.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/json_util.dart';

class Sector extends Entity {
  int sectorID = 0;
  int galaxyID = 0;
  int sectorNumber = 0;
  String sectorName = '';
  int sectorType = 1;
  int col = 0;
  int row = 0;
  int territoryID = 0;
  bool homeSector = false;
  bool hasPort = false;
  int portType = 0;
  String portClassification = '';
  int portID = 0;
  bool eligibleForExTurn = false;
  DateTime photonMissileDisruptionEnds = DateTime.fromMillisecondsSinceEpoch(0);
  double navHaz = 0;
  String adventureType = '';
  int seed1 = 0;
  int seed2 = 0;
  int seed3 = 0;
  int ring = 0;
  bool safeZone = false;

  bool get isSpecialPortOrSpaceport {
    return portType == Constants.PORT_TYPE_REPO_DEPOT ||
        portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE ||
        portType == Constants.PORT_TYPE_VOID_MARKET ||
        portType == Constants.PORT_TYPE_CLASS_0;
  }

  // temp variables or variables that are loaded in some other api call
  bool nearbyAdventure = false;
  bool nearbyShip = false;
  List<Warp> warps = [];
  List<Planet> planets = [];
  List<SectorItem> sectorItems = [];
  List<Ship> ships = [];
  Port? port;
  bool navHazExplored = false;

  Sector();

  static Sector get empty => Sector();
  bool get isValid => sectorID > 0;
  List<SectorItem> get beacons => getBeaconSectorItems();
  List<SectorItem> get mines => getMineSectorItems();
  List<SectorItem> get sentryMines => getSentryMines();
  List<SectorItem> get trackingMines => getTrackingMines();
  List<SectorItem> get customSectorItems => getCustomSectorItems();
  List<SectorItem> get pveObjectives => getPveObjectives();
  List<SectorItem> get fighters => getFighters();
  bool get photonMissileDisruptionInEffect => isPhotonMissileDisruptionInEffect();
  int get photonMissileDisruptionSecondsRemaining => getPhotonMissileDisruptionSecondsRemaining();
  bool get isImperialSpace => territoryID == 1;
  bool get isProtectedSpace => ring == 1;

  Planet? getPlanetByID(int planetID) {
    for (Planet p in planets) {
      if (p.planetID == planetID) {
        return p;
      }
    }

    return null;
  }

  Planet? getPlanetByName(String planetName) {
    for (Planet p in planets) {
      if (p.planetName.toLowerCase() == planetName.toLowerCase()) {
        return p;
      }
    }

    return null;
  }

  bool hasPlanet(int planetID) {
    for (Planet p in planets) {
      if (p.planetID == planetID) {
        return true;
      }
    }

    return false;
  }

  bool hasWarpTo(int sectorNumberTo) {
    return warps.where((w) => w.sectorNumberTo == sectorNumberTo).isNotEmpty;
  }

  void removePlanet(int planetID) {
    planets.removeWhere((p) => p.planetID == planetID);
  }

  void replacePlanet(int planetID, Planet newPlanet) {
    int idx = planets.indexWhere((p) => p.planetID == planetID);

    if (idx >= 0) {
      planets[idx] = newPlanet;
    }
  }

  static Sector fromJson(Map<String, dynamic> map) {
    Sector s = Sector();

    s.sectorID = JsonUtil.getIntValue('sectorID', map);
    s.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    s.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    s.sectorName = JsonUtil.getStringValue('sectorName', map);
    s.sectorType = JsonUtil.getIntValue('sectorType', map);
    s.col = JsonUtil.getIntValue('col', map);
    s.row = JsonUtil.getIntValue('row', map);
    s.territoryID = JsonUtil.getIntValue('territoryID', map);
    s.homeSector = JsonUtil.getBoolValue('homeSector', map);
    s.hasPort = JsonUtil.getBoolValue('hasPort', map);
    s.portType = JsonUtil.getIntValue('portType', map);
    s.portClassification = JsonUtil.getStringValue('portClassification', map);
    s.portID = JsonUtil.getIntValue('portID', map);
    s.eligibleForExTurn = JsonUtil.getBoolValue('eligibleForExTurn', map);
    s.photonMissileDisruptionEnds = JsonUtil.getDateTimeValue('photonMissileDisruptionEnds', map);
    s.navHaz = JsonUtil.getDoubleValue('navHaz', map);
    s.adventureType = JsonUtil.getStringValue('adventureType', map);
    s.navHazExplored = JsonUtil.getBoolValue('navHazExplored', map);
    s.ring = JsonUtil.getIntValue('ring', map);
    s.safeZone = JsonUtil.getBoolValue('safeZone', map);

    String seed1Str = JsonUtil.getStringValue('seed1Str', map);
    String seed2Str = JsonUtil.getStringValue('seed2Str', map);
    String seed3Str = JsonUtil.getStringValue('seed3Str', map);

    if (seed1Str.isNotEmpty && seed1Str != '0') {
      s.seed1 = int.parse(FunEncryption.doFunDecrypt(seed1Str));
    }

    if (seed2Str.isNotEmpty && seed2Str != '0') {
      s.seed2 = int.parse(FunEncryption.doFunDecrypt(seed2Str));
    }

    if (seed3Str.isNotEmpty && seed3Str != '0') {
      s.seed3 = int.parse(FunEncryption.doFunDecrypt(seed3Str));
    }

    if (map.containsKey('planets')) {
      var list = map['planets'];

      if (list != null) {
        for (dynamic d in list) {
          s.planets.add(Planet.fromJson(d));
        }
      }
    }

    if (map.containsKey('sectorItems')) {
      var list = map['sectorItems'];

      if (list != null) {
        for (dynamic d in list) {
          s.sectorItems.add(SectorItem.fromJson(d));
        }
      }
    }

    if (map.containsKey('port')) {
      var d = map['port'];

      if (d != null) {
        s.port = Port.fromJson(d);
      }
    }

    if (map.containsKey('warps')) {
      var list = map['warps'];

      if (list != null) {
        for (dynamic d in list) {
          s.warps.add(Warp.fromJson(d));
        }
      }
    }

    if (map.containsKey('ships')) {
      var list = map['ships'];

      if (list != null) {
        for (dynamic d in list) {
          s.ships.add(Ship.fromJson(d));
        }
      }
    }

    Entity.populateFromJson(s, map);

    return s;
  }

  List<SectorItem> getCustomSectorItems() {
    List<SectorItem> customs = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'custom') {
        customs.add(si);
      }
    }

    return customs;
  }

  List<SectorItem> getPveObjectives() {
    List<SectorItem> objectives = [];

    for (SectorItem si in sectorItems) {
      if (si.isActivePveObjective) {
        objectives.add(si);
      }
    }

    return objectives;
  }

  List<SectorItem> getBeaconSectorItems() {
    List<SectorItem> beacons = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'itemMarkerBeacon') {
        beacons.add(si);
      }
    }

    return beacons;
  }

  List<SectorItem> getMineSectorItems() {
    List<SectorItem> mines = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'itemSentryMine' || si.itemKey == 'itemTrackingMine') {
        mines.add(si);
      }
    }

    return mines;
  }

  List<SectorItem> getSentryMines() {
    List<SectorItem> mines = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'itemSentryMine') {
        mines.add(si);
      }
    }

    return mines;
  }

  List<SectorItem> getTrackingMines() {
    List<SectorItem> mines = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'itemTrackingMine') {
        mines.add(si);
      }
    }

    return mines;
  }

  List<SectorItem> getFighters() {
    List<SectorItem> fighters = [];

    for (SectorItem si in sectorItems) {
      if (si.itemKey == 'fighters') {
        fighters.add(si);
      }
    }

    return fighters;
  }

  void removeSectorItem(int sectorItemID) {
    sectorItems.removeWhere((si) => si.sectorItemID == sectorItemID);
  }

  bool isPhotonMissileDisruptionInEffect() {
    return DateTime.now().millisecondsSinceEpoch < photonMissileDisruptionEnds.millisecondsSinceEpoch;
  }

  int getPhotonMissileDisruptionSecondsRemaining() {
    int diff = photonMissileDisruptionEnds.millisecondsSinceEpoch - DateTime.now().millisecondsSinceEpoch;

    if (diff < 0) {
      return 0;
    }

    double seconds = diff / 1000;

    return seconds.floor();
  }

  bool isThereAnActiveEnemyTractorBeam(Player player) {
    for (Planet p in planets) {
      if (p.tractorBeamEnabled && p.owningPlayerID != player.playerID && (p.owningCorporationID == 0 || p.owningCorporationID != player.corporationID)) {
        return true;
      }
    }

    return false;
  }

  int getActiveEnemyTractorBeamCount(Player player) {
    int cnt = 0;

    for (Planet p in planets) {
      if (p.tractorBeamEnabled && p.owningPlayerID != player.playerID && (p.owningCorporationID == 0 || p.owningCorporationID != player.corporationID)) {
        cnt++;
      }
    }

    return cnt;
  }

  String getPlanetVisitedSectorDataString(Player player) {
    String str = "";

    if (planets.isNotEmpty) {
      for (Planet p in planets) {
        if ((p.owningPlayerID > 0 && p.owningPlayerID == player.playerID) || (p.owningCorporationID > 0 && p.owningCorporationID == player.corporationID)) {
          str += p.planetClassKey + '1';
        } else if ((p.owningPlayerID > 0 && p.owningPlayerID != player.playerID) || (p.owningCorporationID > 0 && p.owningCorporationID != player.corporationID)) {
          str += p.planetClassKey + '2';
        } else {
          str += p.planetClassKey + '0';
        }
      }
    } else {
      str = "_";
    }

    return str;
  }

  VisitedSectorData createVisitedSectorData(Player player) {
    VisitedSectorData vsd = VisitedSectorData(galaxyID, player.playerID);
    vsd.sectorNumber = sectorNumber;
    vsd.sectorCoord = Point(col, row);

    if (hasPort) {
      if ((port!.owningPlayerID > 0 && port!.owningPlayerID == player.playerID)) {
        vsd.portTypeAndDisposition = port!.portType.toString() + '1';
        vsd.portDisposition = 1;
      } else if ((port!.owningPlayerID > 0 && port!.owningPlayerID != player.playerID)) {
        vsd.portTypeAndDisposition = port!.portType.toString() + '2';
        vsd.portDisposition = 2;
      } else {
        vsd.portTypeAndDisposition = port!.portType.toString() + '0';
        vsd.portDisposition = 0;
      }

      vsd.portType = port!.portType;

      vsd.portClassification = port!.portClassification.trim();
    } else {
      vsd.portTypeAndDisposition = '_';
      vsd.portClassification = '_';

      vsd.portType = 0;
      vsd.portDisposition = 0;
    }

    vsd.planets = getPlanetVisitedSectorDataString(player);

    vsd.territoryID = (homeSector ? 1000 : 0) + territoryID;

    for (Warp w in warps) {
      vsd.warps.add(w.sectorNumberTo);

      if (w.warpType == Constants.WARP_TYPE_WORMHOLE) {
        vsd.wormhole = w.sectorNumberTo;
      }
    }

    return vsd;
  }
}
