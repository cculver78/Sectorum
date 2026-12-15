import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class Bounty extends Entity {
  int bountyID = 0;
  int galaxyID = 0;
  int bountySource = 0;
  int bountyType = 0;
  int offeringPlayerID = 0;
  String targetName = '';
  int targetPlayerID = 0;
  int targetPortID = 0;
  int targetPlanetID = 0;
  int targetAmount = 0;
  int reward = 0;
  String details = '';
  DateTime datePosted = DateTime(2000, 1, 1);
  DateTime expireDate = DateTime(2000, 1, 1);
  DateTime dateEarned = DateTime(2000, 1, 1);
  bool completed = false;
  int rewardReservedForPlayerID = 0;
  bool closed = false;
  String offeringPlayerName = '';
  String rewardReservedForPlayerName = '';

  static Bounty fromJson(Map<String, dynamic> map) {
    Bounty bounty = Bounty();

    bounty.bountyID = JsonUtil.getIntValue('bountyID', map);
    bounty.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    bounty.bountySource = JsonUtil.getIntValue('bountySource', map);
    bounty.bountyType = JsonUtil.getIntValue('bountyType', map);
    bounty.offeringPlayerID = JsonUtil.getIntValue('offeringPlayerID', map);
    bounty.targetName = JsonUtil.getStringValue('targetName', map);
    bounty.targetPlayerID = JsonUtil.getIntValue('targetPlayerID', map);
    bounty.targetPortID = JsonUtil.getIntValue('targetPortID', map);
    bounty.targetPlanetID = JsonUtil.getIntValue('targetPlanetID', map);
    bounty.targetAmount = JsonUtil.getIntValue('targetAmount', map);
    bounty.reward = JsonUtil.getIntValue('reward', map);
    bounty.details = JsonUtil.getStringValue('details', map);
    bounty.datePosted = JsonUtil.getDateTimeValue('datePosted', map);
    bounty.expireDate = JsonUtil.getDateTimeValue('expireDate', map);
    bounty.dateEarned = JsonUtil.getDateTimeValue('dateEarned', map);
    bounty.completed = JsonUtil.getBoolValue('completed', map);
    bounty.rewardReservedForPlayerID = JsonUtil.getIntValue('rewardReservedForPlayerID', map);
    bounty.closed = JsonUtil.getBoolValue('closed', map);
    bounty.offeringPlayerName = JsonUtil.getStringValue('offeringPlayerName', map);
    bounty.rewardReservedForPlayerName = JsonUtil.getStringValue('rewardReservedForPlayerName', map);

    return bounty;
  }
}
