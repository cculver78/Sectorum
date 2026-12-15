import 'package:sectorum/utils/json_util.dart';

class ShipActionResult {
  int sectorNumber = 0;
  int shipID = 0;

  bool podded = false;
  bool killed = false;

  bool disabled = false;
  bool destroyed = false;

  int turnsLeft = -1;
  int fuelHolds = -1;

  int lastSectorNumber = -1;
  int sectorEntryStatus = -1;
  int stoppingSector = -1;
  int tollDemanded = -1;

  String attackerResult = '';
  String defenderResult = '';

  int portID = 0;
  int planetID = 0;
  int targetShipID = 0;

  bool actionTerminated = false;
  bool actionSuccess = false;
  bool cargoCacheRetrieved = false;
  int raidCooldownSecondsRemaining = 0;
  String discoveredHomeworldKey = '';
  String data = '';

  ShipActionResult(this.shipID, this.sectorNumber);

  static ShipActionResult fromJson(Map<String, dynamic> map) {
    ShipActionResult sar = ShipActionResult(0, 0);

    sar.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    sar.shipID = JsonUtil.getIntValue('shipID', map);

    sar.podded = JsonUtil.getBoolValue('podded', map);
    sar.killed = JsonUtil.getBoolValue('killed', map);

    sar.disabled = JsonUtil.getBoolValue('disabled', map);
    sar.destroyed = JsonUtil.getBoolValue('destroyed', map);

    sar.turnsLeft = JsonUtil.getIntValue('turnsLeft', map);
    sar.fuelHolds = JsonUtil.getIntValue('fuelHolds', map);

    sar.sectorEntryStatus = JsonUtil.getIntValue('sectorEntryStatus', map);
    sar.stoppingSector = JsonUtil.getIntValue('stoppingSector', map);
    sar.lastSectorNumber = JsonUtil.getIntValue('lastSectorNumber', map);
    sar.tollDemanded = JsonUtil.getIntValue('tollDemanded', map);

    sar.attackerResult = JsonUtil.getStringValue('attackerResult', map);
    sar.defenderResult = JsonUtil.getStringValue('defenderResult', map);

    sar.portID = JsonUtil.getIntValue('portID', map);
    sar.planetID = JsonUtil.getIntValue('planetID', map);
    sar.targetShipID = JsonUtil.getIntValue('targetShipID', map);

    sar.actionTerminated = JsonUtil.getBoolValue('actionTerminated', map);
    sar.actionSuccess = JsonUtil.getBoolValue('actionSuccess', map);
    sar.cargoCacheRetrieved = JsonUtil.getBoolValue('cargoCacheRetrieved', map);
    sar.raidCooldownSecondsRemaining = JsonUtil.getIntValue('raidCooldownSecondsRemaining', map);
    sar.discoveredHomeworldKey = JsonUtil.getStringValue('discoveredHomeworldKey', map);
    sar.data = JsonUtil.getStringValue('data', map);

    return sar;
  }
}
