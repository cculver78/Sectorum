import 'package:sectorum/models/player.dart';
import 'package:sectorum/utils/json_util.dart';

class AlienClass {
  int alienClassID = 0;
  int galaxyID = 0;
  String alienClassKey = '';
  String alienClassName = '';
  int alienClassType = 0;

  int homeworldSectorNumber = 0;
  int homeworldPlanetID = 0;

  bool staysAtHome = false;
  bool staysInTerritory = false;
  bool expandsTerritory = false;
  bool wandersMap = false;

  bool isAggressive = false;
  bool isPassive = false;
  String alignment = 'neutral';

  String homeworldClass = '';
  String homeworldName = '';

  String commonShipClass = '';
  String rareShipClass = '';

  String artifactName = ''; // each alien homeworld will have an artifact you can buy from them and trade to others (for achievements and archaeology careers)
  String artifactBuyers = ''; // the list of aliens wanting this alien's artifact
  String artifactsWanted = ''; // the list of artifacts this alien wants

  bool get isValid => alienClassID > 0;
  String get portraitImage => getPortraitImage();

  static AlienClass fromJson(Map<String, dynamic> map) {
    AlienClass alienClass = AlienClass();

    alienClass.alienClassID = JsonUtil.getIntValue('alienClassID', map);
    alienClass.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    alienClass.alienClassKey = JsonUtil.getStringValue('alienClassKey', map);
    alienClass.alienClassName = JsonUtil.getStringValue('alienClassName', map);
    alienClass.alienClassType = JsonUtil.getIntValue('alienClassType', map);
    alienClass.homeworldSectorNumber = JsonUtil.getIntValue('homeworldSectorNumber', map);
    alienClass.homeworldPlanetID = JsonUtil.getIntValue('homeworldPlanetID', map);
    alienClass.staysAtHome = JsonUtil.getBoolValue('staysAtHome', map);
    alienClass.staysInTerritory = JsonUtil.getBoolValue('staysInTerritory', map);
    alienClass.expandsTerritory = JsonUtil.getBoolValue('expandsTerritory', map);
    alienClass.wandersMap = JsonUtil.getBoolValue('wandersMap', map);
    alienClass.isAggressive = JsonUtil.getBoolValue('isAggressive', map);
    alienClass.isPassive = JsonUtil.getBoolValue('isPassive', map);
    alienClass.alignment = JsonUtil.getStringValue('alignment', map);
    alienClass.homeworldClass = JsonUtil.getStringValue('homeworldClass', map);
    alienClass.homeworldName = JsonUtil.getStringValue('homeworldName', map);
    alienClass.commonShipClass = JsonUtil.getStringValue('commonShipClass', map);
    alienClass.rareShipClass = JsonUtil.getStringValue('rareShipClass', map);
    alienClass.artifactName = JsonUtil.getStringValue('artifactName', map);
    alienClass.artifactBuyers = JsonUtil.getStringValue('artifactBuyers', map);
    alienClass.artifactsWanted = JsonUtil.getStringValue('artifactsWanted', map);

    return alienClass;
  }

  String getPortraitImage() {
    return 'assets/images/aliens/' + alienClassKey + '_portrait.png';
  }

  bool classLikesPlayer(Player player) {
    if (player.currentShip.hasAlienOnBoard(alienClassKey)) {
      return true;
    }

    if (player.currentShip.hasInventory('artifactCosmicResonator')) {
      return true;
    }

    for (String str in artifactsWanted.split(',')) {
      if (player.currentShip.hasInventory('tradegood' + str)) {
        return true;
      }
    }

    // enemy list takes precedence over trade ally status
    if (player.enemyAliens.contains(alienClassKey)) {
      return false;
    }

    if (player.tradeAllies.contains(alienClassKey)) {
      return true;
    }

    if (alignment == 'good') {
      if (player.alignment >= 1000) {
        return true;
      }
    } else if (alignment == 'evil') {
      if (player.alignment <= -1000) {
        return true;
      }
    } else {
      if (player.experience >= 1000) {
        return true;
      }
    }

    return false;
  }

  bool classDislikesPlayer(Player player, bool likePlayerSupercedes) {
    // "like" takes precedence over "dislike"
    if (!classLikesPlayer(player)) {
      if (player.enemyAliens.contains(alienClassKey)) {
        return true;
      }

      if (alignment == 'good') {
        if (player.experience >= 100 && player.alignment <= -100) {
          return true;
        }
      } else if (alignment == 'evil') {
        if (player.experience >= 100 && player.alignment >= 100) {
          return true;
        }
      } else {
        if (player.experience < 100) {
          return true;
        }
      }
    }

    return false;
  }
}
