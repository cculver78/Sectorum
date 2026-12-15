import 'package:sectorum/constants.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/game_stats.dart';
import 'package:sectorum/utils/json_util.dart';

class Galaxy extends Entity {
  int galaxyID = 0;
  String galaxyName = '';
  bool bigBangComplete = false;
  int cols = 0;
  int rows = 0;
  int maxRings = 0;
  int maxAchievements = 0;
  bool readyForJoin = false;
  int turnsPerDay = 1440;
  int seed = 0;
  int eliminationMode = Constants.ELIMINATION_MODE_STANDARD;
  int dataVersion = 1;
  double age = 0.0;
  String version = '1.0';
  bool privateGame = false;
  String password = '';
  String description = '';
  bool locked = false; // locked to new logins
  bool closed = false; // galaxy closed / everyone is kicked out
  String alertMessage = '';
  String gameStats = '';
  bool gameOver = false;
  bool exturnWarningActive = false;
  DateTime nextTickDate = DateTime(3000, 1, 1);

  int ownerUserID = 0;
  bool isPrivateHosted = false;
  String privateHostedStatus = '';
  bool lockedForBilling = false;
  String hostedPlanKey = '';
  String ownerUsername = '';

  Map<String, String> properties = {};
  Map<String, String> propertyTypes = {};

  // these come from updating statistics run every minute or so
  int activePlayers = 0;
  int totalPlayers = 0;

  GameStats parsedGameStats = GameStats('');

  bool get isValid => galaxyID > 0;
  bool get pvpEnabled => getIntProperty('pvpEnabled', 1) == 1;
  int get gravityScannerTurnCost => 0;
  int get middleCol => (cols / 2).floor();
  int get middleRow => (rows / 2).floor();

  static Galaxy fromJson(Map<String, dynamic> map) {
    Galaxy g = Galaxy();

    g.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    g.galaxyName = JsonUtil.getStringValue('galaxyName', map);
    g.cols = JsonUtil.getIntValue('cols', map);
    g.rows = JsonUtil.getIntValue('rows', map);
    g.maxRings = JsonUtil.getIntValue('maxRings', map);
    g.maxAchievements = JsonUtil.getIntValue('maxAchievements', map);
    g.bigBangComplete = JsonUtil.getBoolValue('bigBangComplete', map);
    g.readyForJoin = JsonUtil.getBoolValue('readyForJoin', map);
    g.turnsPerDay = JsonUtil.getIntValue('turnsPerDay', map);
    g.seed = JsonUtil.getIntValue('seed', map);
    g.eliminationMode = JsonUtil.getIntValue('eliminationMode', map);
    g.activePlayers = JsonUtil.getIntValue('activePlayers', map);
    g.totalPlayers = JsonUtil.getIntValue('totalPlayers', map);
    g.dataVersion = JsonUtil.getIntValue('dataVersion', map);
    g.age = JsonUtil.getDoubleValue('age', map);
    g.version = JsonUtil.getStringValue('version', map);
    g.privateGame = JsonUtil.getBoolValue('privateGame', map);
    g.description = JsonUtil.getStringValue('description', map);
    g.locked = JsonUtil.getBoolValue('locked', map);
    g.closed = JsonUtil.getBoolValue('closed', map);
    g.alertMessage = JsonUtil.getStringValue('alertMessage', map);
    g.gameStats = JsonUtil.getStringValue('gameStats', map);
    g.gameOver = JsonUtil.getBoolValue('gameOver', map);
    g.exturnWarningActive = JsonUtil.getBoolValue('exturnWarningActive', map);
    g.nextTickDate = JsonUtil.getDateTimeValue('NextTickDate', map); // PascalCase from C# property

    g.ownerUserID = JsonUtil.getIntValue('ownerUserID', map);
    g.isPrivateHosted = JsonUtil.getBoolValue('isPrivateHosted', map);
    g.privateHostedStatus = JsonUtil.getStringValue('privateHostedStatus', map);
    g.lockedForBilling = JsonUtil.getBoolValue('lockedForBilling', map);
    g.hostedPlanKey = JsonUtil.getStringValue('hostedPlanKey', map);
    g.ownerUsername = JsonUtil.getStringValue('ownerUsername', map);

    g.parsedGameStats = GameStats(g.gameStats);

    if (map.containsKey('properties')) {
      dynamic d = map['properties'];

      for (String key in d.keys) {
        g.properties[key] = JsonUtil.getStringValue(key, d);
      }
    }

    if (map.containsKey('propertyTypes')) {
      dynamic d = map['propertyTypes'];

      for (String key in d.keys) {
        g.propertyTypes[key] = JsonUtil.getStringValue(key, d);
      }
    }

    Entity.populateFromJson(g, map);

    return g;
  }

  String getStringProperty(String key, [String defaultValue = ""]) {
    if (properties.containsKey(key)) {
      return properties[key]!;
    } else {
      return defaultValue;
    }
  }

  int getIntProperty(String key, [int defaultValue = 0]) {
    if (properties.containsKey(key)) {
      return int.parse(properties[key]!);
    } else {
      return defaultValue;
    }
  }

  double getDoubleProperty(String key, [double defaultValue = 0.0]) {
    if (properties.containsKey(key)) {
      return double.parse(properties[key]!);
    } else {
      return defaultValue;
    }
  }

  List<String> getItemKeyList() {
    List<String> items = [];

    for (String key in properties.keys) {
      if (key.toLowerCase().startsWith('item')) {
        items.add(key);
      }
    }

    return items;
  }
}
