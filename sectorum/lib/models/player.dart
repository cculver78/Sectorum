import 'package:sectorum/models/corporation.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/models/achievement.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/json_util.dart';
import 'dart:math';

class Player extends Entity {
  int playerID = 0;
  int galaxyID = 0;
  int userID = 0;
  String playerName = '';
  int currentShipID = 0;
  int bankCredits = 0;
  int currentSectorNumber = 0;
  int lastSectorNumber = 0;
  int corporationID = 0;
  int turnsLeft = 0;
  int killCount = 0;
  int deathCount = 0;
  String eventsSeen = '';
  bool freeNameChangeUsed = false;
  int alignment = 0;
  int experience = 0;
  int currentLevel = 0;
  bool dead = false;
  bool commissioned = false;
  String playerArrivalMessage = '';
  String activeCasinoGame = "";
  DateTime casinoGameStarted = DateTime(2000, 1, 1);
  String casinoGameData = "";
  int outstandingLoanBalance = 0;
  int loanDaysOutstanding = 0;
  int lifetimeLoansTaken = 0;
  bool wantedByMafia = false;
  bool npc = false;
  bool isAlien = false;
  String alienClass = '';
  String tradeAllies = '';
  String homeworldsReached = '';
  String enemyAliens = '';
  String achievements = '';
  int artifactsCollected = 0;
  int adventuresExplored = 0;
  String questName = '';
  int questsCompleted = 0;
  int homeworldsDefeated = 0;
  bool discoveredCaprica = false;
  bool showTips = false;
  int loginStreak = 0;

  // below this line are non-database variables
  String corporationName = ''; // brought in by some queries, even without the corp object
  DateTime lastActivity = DateTime(2000, 1, 1);

  List<String> achievementsArr = [];
  int achievementsCount = 0;

  Map<int, Ship> ships = {};
  Corporation? corporation;

  bool get isValid => playerID > 0;
  Ship get currentShip => getCurrentShip();
  PlayerLevel get playerLevel => getPlayerLevel();
  PlayerLevel get nextPlayerLevel => getNextPlayerLevel();
  bool get isGood => alignment >= 100;
  bool get isEvil => alignment <= -100;
  bool get isNeutral => alignment > -100 && alignment < 100;

  bool isInCorporation(int corpID, String corpName) {
    if (corpID > 0 && corporationID == corpID) {
      return true;
    }

    if (corpID > 0 && corporation != null && corporation!.corporationID == corpID) {
      return true;
    }

    String normalizedCorpName = corpName.trim().toLowerCase();
    if (normalizedCorpName.isEmpty) {
      return false;
    }

    if (corporationName.trim().toLowerCase() == normalizedCorpName) {
      return true;
    }

    return corporation != null && corporation!.corporationName.trim().toLowerCase() == normalizedCorpName;
  }

  bool ownsShip(Ship ship) {
    return (ship.owningPlayerID > 0 && ship.owningPlayerID == playerID) ||
        (ship.owningCorporationID > 0 && ship.owningCorporationID == corporationID);
  }

  static Map<int, PlayerLevel> goodPlayerMap = {};
  static Map<int, PlayerLevel> badPlayerMap = {};

  Ship getCurrentShip() {
    if (currentShipID > 0 && ships.containsKey(currentShipID)) {
      return ships[currentShipID]!;
    } else {
      return Ship.empty;
    }
  }

  void removeShipByID(int shipID) {
    ships.remove(shipID);
  }

  /// Stranded in an escape pod with no other operational ships (disabled hulks don't count).
  bool qualifiesForPityShip(Ship currentShip) {
    if (!currentShip.isValid || currentShip.shipClassKey != 'escapepod') {
      return false;
    }

    for (Ship s in ships.values) {
      if (s.shipID == currentShip.shipID) {
        continue;
      }
      if (s.disabled) {
        continue;
      }
      if (s.currentSectorNumber < 0) {
        continue;
      }
      return false;
    }

    return true;
  }

  Ship getShipByID(int shipID) {
    if (ships.containsKey(shipID)) {
      return ships[shipID]!;
    } else {
      return Ship();
    }
  }

  Ship mergeShipFromServer(Ship serverShip) {
    Ship? existingShip = ships[serverShip.shipID];
    if (existingShip == null) {
      ships[serverShip.shipID] = serverShip;
      return serverShip;
    }

    existingShip.mergeServerSnapshot(serverShip);
    return existingShip;
  }

  bool mergeShipsFromServer(List<Ship> serverShips, {required bool responseIsStale}) {
    if (responseIsStale) {
      return false;
    }

    Set<int> serverShipIDs = {};

    for (Ship serverShip in serverShips) {
      serverShipIDs.add(serverShip.shipID);
      mergeShipFromServer(serverShip);
    }

    ships.removeWhere((shipID, _) => !serverShipIDs.contains(shipID));
    return true;
  }

  static Player fromJson(Map<String, dynamic> map) {
    Player p = Player();

    p.playerID = JsonUtil.getIntValue('playerID', map);
    p.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    p.userID = JsonUtil.getIntValue('userID', map);
    p.playerName = JsonUtil.getStringValue('playerName', map);
    p.currentShipID = JsonUtil.getIntValue('currentShipID', map);
    p.bankCredits = JsonUtil.getIntValue('bankCredits', map);
    p.currentSectorNumber = JsonUtil.getIntValue('currentSectorNumber', map);
    p.lastSectorNumber = JsonUtil.getIntValue('lastSectorNumber', map);
    p.corporationID = JsonUtil.getIntValue('corporationID', map);
    p.turnsLeft = JsonUtil.getIntValue('turnsLeft', map);
    p.killCount = JsonUtil.getIntValue('killCount', map);
    p.deathCount = JsonUtil.getIntValue('deathCount', map);
    p.eventsSeen = JsonUtil.getStringValue('eventsSeen', map);
    p.freeNameChangeUsed = JsonUtil.getBoolValue('freeNameChangeUsed', map);
    p.alignment = JsonUtil.getIntValue('alignment', map);
    p.experience = JsonUtil.getIntValue('experience', map);
    p.currentLevel = JsonUtil.getIntValue('currentLevel', map);
    p.dead = JsonUtil.getBoolValue('dead', map);
    p.commissioned = JsonUtil.getBoolValue('commissioned', map);
    p.playerArrivalMessage = JsonUtil.getStringValue('playerArrivalMessage', map);
    p.activeCasinoGame = JsonUtil.getStringValue('activeCasinoGame', map);
    p.casinoGameStarted = JsonUtil.getDateTimeValue('casinoGameStarted', map);
    p.casinoGameData = JsonUtil.getStringValue('casinoGameData', map);
    p.outstandingLoanBalance = JsonUtil.getIntValue('outstandingLoanBalance', map);
    p.loanDaysOutstanding = JsonUtil.getIntValue('loanDaysOutstanding', map);
    p.lifetimeLoansTaken = JsonUtil.getIntValue('lifetimeLoansTaken', map);
    p.wantedByMafia = JsonUtil.getBoolValue('wantedByMafia', map);
    p.npc = JsonUtil.getBoolValue('npc', map);
    p.isAlien = JsonUtil.getBoolValue('isAlien', map);
    p.alienClass = JsonUtil.getStringValue('alienClass', map);
    p.tradeAllies = JsonUtil.getStringValue('tradeAllies', map);
    p.homeworldsReached = JsonUtil.getStringValue('homeworldsReached', map);
    p.enemyAliens = JsonUtil.getStringValue('enemyAliens', map);
    p.artifactsCollected = JsonUtil.getIntValue('artifactsCollected', map);
    p.adventuresExplored = JsonUtil.getIntValue('adventuresExplored', map);
    p.achievements = JsonUtil.getStringValue('achievements', map);
    p.achievementsCount = p.achievements.length - p.achievements.replaceAll('Y', '').length;
    p.achievementsArr = p.achievements.split(',');
    p.questName = JsonUtil.getStringValue('questName', map);
    p.questsCompleted = JsonUtil.getIntValue('questsCompleted', map);
    p.homeworldsDefeated = JsonUtil.getIntValue('homeworldsDefeated', map);
    p.discoveredCaprica = JsonUtil.getBoolValue('discoveredCaprica', map);
    p.showTips = JsonUtil.getBoolValue('showTips', map);
    p.loginStreak = JsonUtil.getIntValue('loginStreak', map);

    if (map.containsKey('lastActivity')) {
      p.lastActivity = JsonUtil.getDateTimeValue('lastActivity', map);
    }

    if (map.containsKey('corporationName')) {
      p.corporationName = JsonUtil.getStringValue('corporationName', map);
    }

    if (map.containsKey('ships')) {
      dynamic d = map['ships'];

      for (var k in d.keys) {
        Ship ship = Ship.fromJson(d[k]);
        p.ships[ship.shipID] = ship;
      }
    }

    if (map.containsKey('corporation')) {
      if (map['corporation'] != null) {
        p.corporation = Corporation.fromJson(map['corporation']);
      }
    }

    Entity.populateFromJson(p, map);

    return p;
  }

  bool hasSeenEvent(String evt) {
    return eventsSeen.toLowerCase().split(',').contains(evt.toLowerCase());
  }

  void addEventToPlayer(String evt) {
    if (eventsSeen.isNotEmpty) {
      eventsSeen += ',';
    }

    eventsSeen += evt;
  }

  void clearPlayerArrivalMessage() {
    playerArrivalMessage = '';
  }

  void giveAlignmentAndExperience(int aamt, int eamt) {
    giveAlignment(aamt);
    giveExperience(eamt);
  }

  void giveAlignment(int amt) {
    alignment += amt;
  }

  void giveExperience(int amt) {
    experience += amt;
  }

  PlayerLevel getNextPlayerLevel() {
    return getPlayerLevel(playerLevel.level + 1);
  }

  PlayerLevel getPlayerLevel([int levelNumber = 0]) {
    if (goodPlayerMap.isEmpty) {
      String good =
          '1,Recruit,0|2,Private,4|3,Corporal,8|4,Sergeant,16|5,Lieutenant,32|6,Captain,64|7,Major,128|8,Colonel,256|9,Brigadier,512|10,General,1024|11,Marshal,2048|12,Commander,4096|13,Admiral,8192|14,Vice Admiral,16384|15,Rear Admiral,32768|16,Fleet Admiral,65536|17,Galactic Admiral,131072|18,Galactic Commander,262144|19,Galactic President,524288|20,Galactic Leader,1048576|21,Galactic Hero,2097152|22,Galactic Legend,4194304|23,Good Trans-Dimensional Being,999999999';

      String bad =
          '1,Troublemaker 3rd Class,0|2,Troublemaker 2nd Class,4|3,Troublemaker 1st Class,8|4,Threat 3rd Class,16|5,Threat 2nd Class,32|6,Threat 1st Class,64|7,Outlaw 3rd Class,128|8,Outlaw 2nd Class,256|9,Outlaw 1st Class,512|10,Outlaw Mastermind,1024|11,Bandit,2048|12,Criminal,4096|13,Raider,8192|14,Famous Raider,16384|15,Infamous Raider,32768|16,Dread Raider,65536|17,Galactic Menace,131072|18,Foe of the State,262144|19,Foe of the People,524288|20,Foe of Humankind,1048576|21,Wicked Tyrant,2097152|22,Ultimate Evil,4194304|23,Evil Cosmic Horror,999999999';

      List<String> goodArr = good.split('|');
      for (String str in goodArr) {
        List<String> arr = str.split(',');

        int lvl = int.parse(arr[0]);
        String title = arr[1];
        int xp = int.parse(arr[2]);

        goodPlayerMap[lvl] = PlayerLevel(lvl, title, xp);
      }

      List<String> badArr = bad.split('|');
      for (String str in badArr) {
        List<String> arr = str.split(',');

        int lvl = int.parse(arr[0]);
        String title = arr[1];
        int xp = int.parse(arr[2]);

        badPlayerMap[lvl] = PlayerLevel(lvl, title, xp);
      }
    }

    if (isGood || isNeutral) {
      if (levelNumber > 0) {
        if (goodPlayerMap.containsKey(levelNumber)) {
          return goodPlayerMap[levelNumber]!;
        }
      } else {
        for (int lvl = 22; lvl >= 1; lvl--) {
          if (goodPlayerMap.containsKey(lvl)) {
            PlayerLevel pl = goodPlayerMap[lvl]!;

            if (experience >= pl.experience) {
              return pl;
            }
          }
        }
      }
    } else {
      if (levelNumber > 0) {
        if (badPlayerMap.containsKey(levelNumber)) {
          return badPlayerMap[levelNumber]!;
        }
      } else {
        for (int lvl = 22; lvl >= 1; lvl--) {
          if (badPlayerMap.containsKey(lvl)) {
            PlayerLevel pl = badPlayerMap[lvl]!;

            if (experience >= pl.experience) {
              return pl;
            }
          }
        }
      }
    }

    return PlayerLevel(0, '', 0);
  }

  int getMaxLoanForPlayer() {
    double cashAssets = (currentShip.credits + bankCredits - outstandingLoanBalance) * 1.0;
    double shipAssets = (currentShip.shipClass.shipBaseCost * 0.5);
    double totalAssets = cashAssets + shipAssets;

    double maxLoan = (totalAssets * .3) - outstandingLoanBalance;

    if (maxLoan < 0) {
      maxLoan = 0;
    }

    // 10K cash assets, 1.5K loan
    // 11.5K cash - 1.5K = 10K cash assets, 3K loan max - 1.5k = 1.5K max loan

    return maxLoan.floor();
  }

  List<Achievement> getCurrentAchievementsList() {
    List<Achievement> achList = [];

    // total assets
    Achievement ach = Achievement('totalassets', 'Total Assets');
    ach.goal = '\$10M';

    int totalCredits = bankCredits;
    for (Ship ship in ships.values) {
      totalCredits += ship.credits;
      totalCredits += (ship.shipClass.shipBaseCost * .5).floor();
    }
    ach.current = '\$' + totalCredits.toString();
    ach.progressPct = (((totalCredits * 1.0) / (10000000.0)) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = totalCredits >= 10000000;
    achList.add(ach);

    // level
    ach = Achievement('playerlevel', 'Player Level');
    ach.goal = '20';
    ach.current = playerLevel.level.toString();
    ach.progressPct = (((playerLevel.level * 1.0) / 20.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = playerLevel.level >= 20;
    achList.add(ach);

    // trade allies
    ach = Achievement('tradeallies', 'Trade Allies');
    ach.goal = '10';
    ach.current = tradeAllies.isNotEmpty ? tradeAllies.split(',').length.toString() : '0';
    ach.progressPct = (((tradeAllies.split(',').length * 1.0) / 10.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = tradeAllies.split(',').length >= 10;
    achList.add(ach);

    // homeworlds reached
    ach = Achievement('homeworldsreached', 'Homeworlds Reached');
    ach.goal = '10';
    ach.current = homeworldsReached.isNotEmpty ? homeworldsReached.split(',').length.toString() : '0';
    ach.progressPct = (((homeworldsReached.split(',').length * 1.0) / 10.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = homeworldsReached.split(',').length >= 10;
    achList.add(ach);

    // planets owned
    List<Planet>? planets = SectorumApp.instance.game.operationsData.containsKey('planets') ? SectorumApp.instance.game.operationsData['planets']! : null;
    ach = Achievement('planetsowned', 'Planets Owned');
    ach.goal = '50';
    ach.current = (planets != null ? planets.length : 0).toString();
    ach.progressPct = ((((planets != null ? planets.length : 0) * 1.0) / 50.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = (planets != null ? planets.length : 0) >= 50;
    achList.add(ach);

    // ports owned
    List<Port>? ports = SectorumApp.instance.game.operationsData.containsKey('ports') ? SectorumApp.instance.game.operationsData['ports']! : null;
    ach = Achievement('portsowned', 'Ports Owned');
    ach.goal = '50';
    ach.current = (ports != null ? ports.length : 0).toString();
    ach.progressPct = ((((ports != null ? ports.length : 0) * 1.0) / 50.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = (ports != null ? ports.length : 0) >= 50;
    achList.add(ach);

    // artifacts collected
    ach = Achievement('artifactscollected', 'Artifacts Collected');
    ach.goal = '10';
    ach.current = artifactsCollected.toString();
    ach.progressPct = (((artifactsCollected * 1.0) / 10.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = artifactsCollected >= 10;
    achList.add(ach);

    // adventures explored
    ach = Achievement('adventuresexplored', 'Adventures Explored');
    ach.goal = '25';
    ach.current = adventuresExplored.toString();
    ach.progressPct = (((adventuresExplored * 1.0) / 25.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = adventuresExplored >= 25;
    achList.add(ach);

    // homeworlds defeated
    ach = Achievement('homeworldsdefeated', 'Homeworlds Defeated');
    ach.goal = '1';
    ach.current = homeworldsDefeated.toString();
    ach.progressPct = (((homeworldsDefeated * 1.0) / 1.0) * 100.0).toStringAsFixed(1) + '%';
    ach.completed = homeworldsDefeated >= 1;
    achList.add(ach);

    // discovered caprica
    ach = Achievement('discoveredcaprica', 'Discovered Caprica');
    ach.goal = '1';
    ach.current = discoveredCaprica ? '1' : '0';
    ach.progressPct = discoveredCaprica ? '100%' : '0%';
    ach.completed = discoveredCaprica;
    achList.add(ach);

    return achList;
  }

  String getAchievementListInDatabaseFormat() {
    String str = '';

    List<Achievement> achList = getCurrentAchievementsList();

    for (Achievement ach in achList) {
      if (str != '') {
        str += ',';
      }

      str += ach.current + (ach.completed ? 'Y' : 'N');
    }

    return str;
  }

  bool hasQuest(String questKey) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;

    if (game.operationsData.isNotEmpty) {
      if (game.operationsData.containsKey('quests')) {
        for (Quest q in game.operationsData['quests']!) {
          if (q.questKey == questKey) {
            return true;
          }
        }
      }
    }

    return false;
  }

  Quest? getQuest(String questKey) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;

    if (game.operationsData.isNotEmpty) {
      if (game.operationsData.containsKey('quests')) {
        for (Quest q in game.operationsData['quests']!) {
          if (q.questKey == questKey) {
            return q;
          }
        }
      }
    }

    return null;
  }

  void removeQuestByID(int questID) {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = app.game;

    if (game.operationsData.isNotEmpty) {
      if (game.operationsData.containsKey('quests')) {
        game.operationsData['quests']!.removeWhere((q) => q.questID == questID);
      }
    }
  }
}

class PlayerLevel {
  int level = 1;
  String title = '';
  int experience = 0;

  PlayerLevel(this.level, this.title, this.experience);
}
